#!/usr/bin/env node
// Explicit-file authentication for streaming lifecycle; no ambient credential lookup.
// Separate source pin admits a bounded9000s whole-campaign ceiling only.
import {readFileSync,openSync,readSync,closeSync,fstatSync,constants} from 'node:fs';
import {resolve,isAbsolute,join} from 'node:path';
import {pathToFileURL} from 'node:url';
import {createHash} from 'node:crypto';
import http from 'node:http';
const ORIGINAL=new URL('./run-lmstudio-budget-stream-base.mjs',import.meta.url);
export const ORIGINAL_SHA256='f2a4630072a104f5adc62d82094f1cfcafcd176daba18448c328898542451588';
const digest=bytes=>createHash('sha256').update(bytes).digest('hex');
if(digest(readFileSync(ORIGINAL))!==ORIGINAL_SHA256)throw Error('Frozen original budget driver changed');
const base=await import(ORIGINAL.href);
export class AuthAdmissionError extends base.TraceError{}
const selfSha=()=>digest(readFileSync(new URL(import.meta.url)));
export function readExplicitTokenFile(path,onIdentity=()=>{}){
 if(typeof path!=='string'||!isAbsolute(path))throw new AuthAdmissionError('An explicit absolute owner token-file path is required');
 let fd;try{
  fd=openSync(path,constants.O_RDONLY|constants.O_NOFOLLOW|constants.O_NONBLOCK);const before=fstatSync(fd);
  if(!before.isFile()||before.size<=0||before.size>4096)throw new AuthAdmissionError('Token file must be a bounded nonempty regular file');
  const bytes=Buffer.alloc(4097);let total=0;while(total<bytes.length){const n=readSync(fd,bytes,total,bytes.length-total,null);if(!n)break;total+=n;}
  if(total>4096||total!==before.size)throw new AuthAdmissionError('Token file changed or exceeded its bound');
  const raw=bytes.subarray(0,total);if(raw.subarray(0,3).equals(Buffer.from([239,187,191])))throw new AuthAdmissionError('Token file must contain raw UTF8 without a BOM');
  let token;try{token=new TextDecoder('utf8',{fatal:true}).decode(raw);}catch{throw new AuthAdmissionError('Token file is not valid UTF8');}
  token=token.replace(/\r?\n$/,'');
  if(!/^sk-lm-[a-zA-Z0-9]{8}:[a-zA-Z0-9]{20}$/.test(token))throw new AuthAdmissionError('Token file must contain exactly one raw token line');
  const after=fstatSync(fd);if(after.size!==before.size||after.mtimeMs!==before.mtimeMs||after.ino!==before.ino||after.dev!==before.dev||after.ctimeMs!==before.ctimeMs)throw new AuthAdmissionError('Token file changed during admission');
  onIdentity({dev:after.dev,ino:after.ino,size:after.size,mtimeMs:after.mtimeMs,ctimeMs:after.ctimeMs});return token;
 }catch(error){if(error instanceof AuthAdmissionError)throw error;throw new AuthAdmissionError('Explicit token file could not be admitted');}finally{if(fd!==undefined)closeSync(fd);}
}
export function classify(error,phase){
 const text=String(error?.message??'');let code='UNCLASSIFIED_OPERATION_FAILURE',message='Operation failed; inspect authorized local metadata without exposing credentials.';
 if(/permission denied/i.test(text)&&/system\.manage/.test(text)){code='SDK_SYSTEM_MANAGE_DENIED';message='The explicit SDK identity lacks system.manage permission.';}
 else if(/permission denied|unauthorized|forbidden|authentication/i.test(text)){code='AUTHORIZATION_DENIED';message='The explicitly supplied identity was refused; no credential fallback or retry occurred.';}
 else if(/no model found/i.test(text)){code='MODEL_NOT_FOUND';message='No model matched the owned identifier.';}
 else if(error instanceof AuthAdmissionError){code='EXPLICIT_TOKEN_ADMISSION_REFUSED';message='The explicit owner token-file admission failed.';}
 else if(/deadline|timeout|timed out|abort/i.test(text)){code='OPERATION_DEADLINE_OR_ABORT';message='The bounded operation ended before confirmed completion.';}
 else if(/ECONNREFUSED|connection|websocket/i.test(text)){code='LOCAL_CONNECTION_FAILED';message='The fixed loopback service connection failed.';}
 else if(error instanceof base.TraceError){code='REGISTERED_TRACE_REFUSAL';message='The registered input, transport, runtime or receipt condition was refused.';}
 return {phase,code,errorType:['Error','TypeError','RangeError','AbortError','SyntaxError'].includes(error?.name)?error.name:'Error',message};
}
export function authenticatedOptions(guestOptions,token){return {baseUrl:'ws://127.0.0.1:1234',apiToken:token,verboseErrorMessages:false,logger:guestOptions.logger};}
export function assertNoCredential(value,token){
 const bytes=Buffer.isBuffer(value)?value:Buffer.from(JSON.stringify(value));let normalized=bytes;try{normalized=Buffer.from(JSON.stringify(JSON.parse(bytes)));}catch{}const match=token.match(/^sk-lm-([a-zA-Z0-9]{8}):([a-zA-Z0-9]{20})$/);const needles=[token,...(match?[match[2]]:[])];if(needles.some(secret=>bytes.includes(Buffer.from(secret))||normalized.includes(Buffer.from(secret))))throw new AuthAdmissionError('Credential-bearing response or metadata was refused before persistence');
 return value;
}
export async function authenticatedHttp(token,bytes,milliseconds,signal,requestFactory=http.request){
 return await new Promise((done,reject)=>{
  const request=requestFactory({hostname:'127.0.0.1',port:1234,path:'/v1/chat/completions',method:'POST',headers:{'Content-Type':'application/json','Content-Length':bytes.length,Authorization:'Bearer '+token},signal},response=>{
   const chunks=[];let count=0;response.on('data',chunk=>{count+=chunk.length;if(count>10_000_000){request.destroy(new AuthAdmissionError('Response exceeded the registered bound'));return;}chunks.push(chunk);});
   response.on('error',reject);response.on('end',()=>{try{done({httpStatus:response.statusCode,bytes:assertNoCredential(Buffer.concat(chunks),token)});}catch(error){reject(error);}});
  });
  request.on('error',reject);request.setTimeout(milliseconds,()=>request.destroy(new AuthAdmissionError('HTTP inactivity deadline')));request.end(bytes);
 });
}
export class AuthBudgetTrace extends base.BudgetTrace{
 #token;
 constructor(args,{clientFactory=null,httpPost=authenticatedHttp,...dependencies}={}){
  super(args,dependencies);this.ownerClientFactory=clientFactory;this.ownerHttpPost=httpPost;this.#token=null;this.authDiagnostic=null;this.wrapperSourceSha256=selfSha();
 }
 async guard(phase,operation){try{return await operation();}catch(error){const diagnostic=classify(error,phase);this.authDiagnostic??=diagnostic;throw new base.TraceError(diagnostic.message);}}
 wrapClient(client){
  const guard=(phase,operation)=>this.guard(phase,operation);const token=this.#token;
  return {llm:{
   listLoaded:options=>guard('sdk-list-loaded',async()=>assertNoCredential((await client.llm.listLoaded(options)).map(m=>({identifier:m.identifier})),token)),
   load:(key,options)=>guard('sdk-load',async()=>{
    const model=await client.llm.load(key,options);return {identifier:model.identifier,
     getModelInfo:()=>guard('sdk-model-info',async()=>assertNoCredential(await model.getModelInfo(),token)),
     getLoadConfig:()=>guard('sdk-load-config',async()=>assertNoCredential(await model.getLoadConfig(),token)),
     getContextLength:()=>guard('sdk-context',()=>model.getContextLength())};
   }),
   unload:(identifier,options)=>guard('sdk-unload',()=>client.llm.unload(identifier,options))
  }};
 }
 async prepare(){
  // Crucially, no executable SDK import or credential access precedes the full pinned preflight.
  await super.prepare();this.plan.authentication={mode:'explicit-owner-token-file',ambientCredentialLookup:false,credentialRead:false,wrapperSourceSha256:this.wrapperSourceSha256,originalDriverSha256:ORIGINAL_SHA256};
  if(this.args.execute){
   try{this.#token=readExplicitTokenFile(this.args.tokenFile,identity=>{this.credentialFileIdentity=identity;});}catch(error){this.authDiagnostic=classify(error,'token-file-admission');throw error;}
   this.plan.authentication.credentialRead=true;
   if(!this.save('auth-admission.json',{protocol:'SL-MSS-BUDGET-AUTH-1',mode:'explicit-owner-token-file',explicitFileAdmitted:true,credentialFileIdentity:this.credentialFileIdentity,ambientCredentialLookup:false,sdkEndpoint:'ws://127.0.0.1:1234',httpEndpoint:'http://127.0.0.1:1234/v1/chat/completions',wrapperSourceSha256:this.wrapperSourceSha256,originalDriverSha256:ORIGINAL_SHA256,configSha256:this.args.configSha256}))throw new AuthAdmissionError('Authentication admission receipt failure');
   let factory=this.ownerClientFactory;
   if(!factory){const {LMStudioClient}=await import(pathToFileURL(join(this.config.sdkRoot,'node_modules/@lmstudio/sdk/dist/index.mjs')).href);factory=options=>new LMStudioClient(options);}
   this.makeClient=guestOptions=>{try{return this.wrapClient(factory(authenticatedOptions(guestOptions,this.#token)));}catch(error){const diagnostic=classify(error,'sdk-client-construction');this.authDiagnostic??=diagnostic;throw new base.TraceError(diagnostic.message);}};
   this.post=(body,ms,signal)=>this.guard('http-request',async()=>{assertNoCredential(body,this.#token);const result=await this.ownerHttpPost(this.#token,body,ms,signal);assertNoCredential(result.bytes,this.#token);if([401,403].includes(result.httpStatus))this.authDiagnostic??={phase:'http-response',code:'HTTP_AUTHORIZATION_DENIED',errorType:'HTTPStatus',message:'The fixed loopback endpoint refused the supplied identity; no retry or fallback occurred.'};return result;});
  }
  if(!this.save('plan.json',this.plan))throw new AuthAdmissionError('Authenticated plan receipt failure');
 }
 async command(argv,cap=20000,cleanup=false){return await this.guard(cleanup?'native-cleanup-command':'native-command',async()=>{const result=await super.command(argv,cap,cleanup);return this.#token?assertNoCredential(result,this.#token):result;});}
 async verifyClosure(){const closure=await super.verifyClosure();if(selfSha()!==this.wrapperSourceSha256)throw new AuthAdmissionError('Authentication wrapper changed during collection');return {...closure,authWrapperSourceSha256:this.wrapperSourceSha256,originalDriverSha256:ORIGINAL_SHA256};}
 async run(){
  const summary=await super.run();summary.authenticationMode='explicit-owner-token-file';summary.authWrapperSourceSha256=this.wrapperSourceSha256;summary.authenticationDiagnostic=this.authDiagnostic;
  if(!summary.success&&!this.authDiagnostic)summary.authenticationDiagnostic={phase:'registered-trace',code:'REGISTERED_TRACE_FAILURE',errorType:summary.errorType??'Error',message:'The registered trace did not complete; preserved receipts describe the admitted phase.'};
  const diagnosticSaved=this.save('auth-diagnostic.json',summary.authenticationDiagnostic);if(!diagnosticSaved)summary.success=false;
  summary.receiptErrors=this.receiptErrors;const summarySaved=this.save('summary.json',summary);if(!summarySaved)summary.success=false;
  // An authenticated success requires this final receipt; the base's earlier summary alone is insufficient.
  let completion={protocol:'SL-MSS-BUDGET-AUTH-COMPLETION-1',success:summary.success&&diagnosticSaved&&summarySaved&&!this.receiptErrors.length,authenticatedRun:!!this.args.execute,wrapperSourceSha256:this.wrapperSourceSha256,originalDriverSha256:ORIGINAL_SHA256,summaryReceiptWritten:summarySaved,diagnosticReceiptWritten:diagnosticSaved};
  try{completion.summarySha256=digest(readFileSync(join(this.args.out,'summary.json')));if(diagnosticSaved)completion.authDiagnosticSha256=digest(readFileSync(join(this.args.out,'auth-diagnostic.json')));if(this.args.execute)completion.authAdmissionSha256=digest(readFileSync(join(this.args.out,'auth-admission.json')));}catch{completion.success=false;summary.success=false;}
  if(!this.save('auth-completion.json',completion)){summary.success=false;summary.receiptErrors=this.receiptErrors;this.save('summary.json',summary);}
  this.#token=null;return summary;
 }
}
export async function main(argv=process.argv.slice(2)){
 const args={execute:false};for(let i=0;i<argv.length;i++){const key=argv[i];if(key==='--execute')args.execute=true;else if(['--config','--config-sha256','--out','--wall-seconds','--token-file'].includes(key)){const value=argv[++i];if(!value)throw new AuthAdmissionError('Missing argument');args[{'--config':'config','--config-sha256':'configSha256','--out':'out','--wall-seconds':'wallSeconds','--token-file':'tokenFile'}[key]]=value;}else throw new AuthAdmissionError('Unknown argument');}
 if(!args.config||!args.out||!/^[a-f0-9]{64}$/.test(args.configSha256??''))throw new AuthAdmissionError('Pinned configuration and fresh output required');if(args.execute&&!args.tokenFile)throw new AuthAdmissionError('Explicit owner token-file required for execution');
 args.config=resolve(args.config);args.out=resolve(args.out);args.wallSeconds=args.wallSeconds===undefined?9000:Number(args.wallSeconds);
 const runner=new AuthBudgetTrace(args);const cancel=()=>runner.cancel();process.once('SIGTERM',cancel);process.once('SIGINT',cancel);
 try{const result=await runner.run();console.log(JSON.stringify({success:result.success,plannedRequests:12,statusCounts:result.statusCounts,diagnostic:result.authenticationDiagnostic}));return result.success?0:1;}finally{process.removeListener('SIGTERM',cancel);process.removeListener('SIGINT',cancel);}
}
if(process.argv[1]&&import.meta.url===pathToFileURL(resolve(process.argv[1])).href)main().then(code=>process.exit(code)).catch(error=>{console.error(JSON.stringify(classify(error,'cli-admission')));process.exit(1);});
