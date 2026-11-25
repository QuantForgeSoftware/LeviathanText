#!/usr/bin/env node
// SL-MSS-BUDGET-TRACE-1, route v2: omit the privileged empty engine-config field.
// Separate prospective amendment; frozen v1 studies remain unchanged. No training.
import {readFileSync,writeFileSync,mkdirSync,existsSync,statSync,createReadStream,openSync,readSync,closeSync,readdirSync,lstatSync} from 'node:fs';
import {resolve,join,isAbsolute} from 'node:path';
import {createHash,randomUUID,randomBytes} from 'node:crypto';
import {pathToFileURL} from 'node:url';
import {execFile} from 'node:child_process';
import http from 'node:http';
import {promisify,isDeepStrictEqual} from 'node:util';
const exec=promisify(execFile);
export const PROTOCOL='SL-MSS-BUDGET-TRACE-1';
export const PROMPT='Transcribe ALL text visible in this image using the appropriate Unicode script. Output ONLY the raw text. No commentary, no translation, no labels, no markdown.';
export const SOURCES=['greek-iliad-1','greek-iliad-13-idomeneus','greek-hero-pneumatica-178','greek-simplicius-in-phys-150','blank-uniform','blank-textured'];
const MAX_IMAGE=40_000_000,MAX_RESPONSE=10_000_000;
export const SEALED_COHORT_SHA256='ba7f9f830aa376b2e5376a3f89987fc12b9d22fcf06d25325416b1c2deac1ed5';
export const sha=bytes=>createHash('sha256').update(bytes).digest('hex');
const hex=s=>typeof s==='string'&&/^[a-f0-9]{64}$/.test(s);
export class TraceError extends Error{}
export async function hashFile(path,maximum=Infinity,check=()=>{}){
 if(!isAbsolute(path)||!statSync(path).isFile()||statSync(path).size>maximum)throw new TraceError('Invalid bounded local input');
 const hash=createHash('sha256');for await(const block of createReadStream(path)){check();hash.update(block);}return hash.digest('hex');
}
function magic(path){const fd=openSync(path,'r');try{const bytes=Buffer.alloc(4);if(readSync(fd,bytes,0,4,0)!==4)throw new TraceError('Short GGUF');return bytes;}finally{closeSync(fd);}}
export function sdkInventory(root){
 const files=[];function walk(path,relative=''){const info=lstatSync(path);if(info.isSymbolicLink())throw new TraceError('SDK symlinks are not admitted');if(info.isDirectory()){for(const name of readdirSync(path).sort())walk(join(path,name),relative?relative+'/'+name:name);}else if(info.isFile())files.push(relative);else throw new TraceError('Unsupported SDK filesystem member');}walk(root);return files.sort();
}
export function loadConfig(tokens){
 if(![4096,8192].includes(tokens))throw new TraceError('Unregistered token budget');
 return {contextLength:32768,maxParallelPredictions:1,gpu:{ratio:'max'},
  llamaCppArgumentsOverride:{enabled:true,disabledParameters:['--image-max-tokens'],overrideParameters:[{key:'--image-max-tokens',value:String(tokens)}],excludeAllConfig:false}};
}
export function clientOptions(){return {baseUrl:'ws://127.0.0.1:1234',clientIdentifier:'guest:lt-budget-'+randomUUID(),clientPasskey:randomBytes(18).toString('base64'),verboseErrorMessages:false,logger:{debug(){},info(){},warn(){},error(){}}};}
function pinnedJson(path,expected,maximum=2_000_000){const bytes=readFileSync(path);if(!hex(expected)||bytes.length>maximum||sha(bytes)!==expected)throw new TraceError('Pinned JSON mismatch');return JSON.parse(bytes);}
export function slots(stimuli,identifiers){
 return [4096,8192].flatMap((tokens,arm)=>[...(arm?[...stimuli].reverse():stimuli)].map(s=>({stimulusId:s.id,sourceSlug:s.sourceSlug,condition:'full',role:s.role,blankFamily:s.blankFamily,mime:s.mime,stage:'budget-trace',imageTokenBudget:tokens,modelIdentifier:identifiers[tokens],status:'NotAttempted'}))).map((row,slot)=>({slot,...row}));
}
export function payload(identifier,item,data){return Buffer.from(JSON.stringify({model:identifier,messages:[{role:'user',content:[{type:'text',text:PROMPT},{type:'image_url',image_url:{url:'data:'+item.mime+';base64,'+data.toString('base64')}}]}],temperature:0,top_p:1,seed:42,max_tokens:16000,stream:false}));}
export async function bounded(operation,milliseconds,onTimeout=()=>{}){
 if(!(milliseconds>0))throw new TraceError('Deadline exhausted');let timer;
 try{return await Promise.race([Promise.resolve().then(operation),new Promise((_,reject)=>{timer=setTimeout(()=>{onTimeout();reject(new TraceError('Operation deadline'));},milliseconds);})]);}
 finally{clearTimeout(timer);}
}
export async function native(args,milliseconds){const r=await exec(args[0],args.slice(1),{timeout:milliseconds,maxBuffer:1_000_000,windowsHide:true});return r.stdout;}
export async function sendHttp(bytes,milliseconds,signal){
 return await new Promise((resolve,reject)=>{
  const request=http.request({hostname:'127.0.0.1',port:1234,path:'/v1/chat/completions',method:'POST',headers:{'Content-Type':'application/json','Content-Length':bytes.length},signal},response=>{
   const chunks=[];let length=0;
   response.on('data',chunk=>{length+=chunk.length;if(length>MAX_RESPONSE){request.destroy(new TraceError('Response exceeds bound'));return;}chunks.push(chunk);});
   response.on('end',()=>resolve({httpStatus:response.statusCode,bytes:Buffer.concat(chunks)}));response.on('error',reject);
  });
  request.on('error',reject);request.setTimeout(milliseconds,()=>request.destroy(new TraceError('HTTP inactivity deadline')));
  request.end(bytes);
 });
}
export class BudgetTrace{
 constructor(args,{makeClient=null,commands=native,post=sendHttp,now=()=>Date.now(),loadMilliseconds=120000,settleMilliseconds=10000,trustedCohortSha256=SEALED_COHORT_SHA256,writer=(p,v)=>writeFileSync(p,JSON.stringify(v,null,2)+'\n')}={}){
  this.trustedCohortSha256=trustedCohortSha256;this.loadMilliseconds=loadMilliseconds;this.settleMilliseconds=settleMilliseconds;this.args=args;this.makeClient=makeClient;this.commands=commands;this.post=post;this.now=now;this.writer=writer;
  this.started=now();this.end=this.started+Math.min(args.wallSeconds??5400,5400)*1000;this.workEnd=this.end-120000;
  this.identifiers={4096:'lt-budget-4096-'+randomUUID().replaceAll('-',''),8192:'lt-budget-8192-'+randomUUID().replaceAll('-','')};
  this.rows=[];this.receiptErrors=[];this.cleanupRecords=[];this.activeControllers=new Set();this.cancelled=false;
 }
 remaining(cleanup=false){return (cleanup?this.end:this.workEnd)-this.now();}
 check(){if(this.cancelled||this.remaining()<=0)throw new TraceError('Work deadline/cancellation');}
 save(name,value){try{this.writer(join(this.args.out,name),value);return true;}catch(error){this.receiptErrors.push({file:name,errorType:error.name});return false;}}
 cancel(){this.cancelled=true;for(const controller of this.activeControllers)controller.abort();}
 async command(argv,cap=20000,cleanup=false){const stdout=await this.commands(argv,Math.min(cap,this.remaining(cleanup)));return stdout;}
 async sdkListed(client,cleanup=false){const models=await bounded(()=>client.llm.listLoaded(),Math.min(15000,this.remaining(cleanup)));if(!Array.isArray(models)||models.some(m=>typeof m.identifier!=='string'))throw new TraceError('Invalid SDK model listing');return models;}
 async listed(cleanup=false){const parsed=JSON.parse(await this.command([this.config.lms,'ps','--json'],20000,cleanup));if(!Array.isArray(parsed))throw new TraceError('Invalid native model listing');return parsed;}
 async prepare(){
  this.config=pinnedJson(this.args.config,this.args.configSha256);
  const c=this.config;if(c.protocol!==PROTOCOL||!isAbsolute(c.lms)||!isAbsolute(c.modelRoot)||c.modelKey!=='qwen3-vl-8b-instruct')throw new TraceError('Wrong registered configuration');
  if(!Number.isFinite(this.args.wallSeconds??5400)||(this.args.wallSeconds??5400)>5400||(this.args.wallSeconds??5400)<=120)throw new TraceError('Invalid campaign budget');
  if(c.cohortSha256!==this.trustedCohortSha256)throw new TraceError('Only the independently decoded sealed cohort is supported');this.cohort=pinnedJson(c.cohortPath,c.cohortSha256);if(this.cohort.protocol!=='SL-MSS-FRAME-1'||this.cohort.stimuli?.length!==12)throw new TraceError('Wrong sealed cohort');
  this.stimuli=SOURCES.map(source=>{const matches=this.cohort.stimuli.filter(s=>s.sourceSlug===source&&s.condition==='full');if(matches.length!==1)throw new TraceError('Missing full stimulus');return matches[0];});
  this.images=new Map();
  for(const s of this.stimuli){this.check();if(!['image/jpeg','image/png'].includes(s.mime)||!Number.isSafeInteger(s.width)||s.width<=0||!Number.isSafeInteger(s.height)||s.height<=0||s.width*s.height>80_000_000||!Number.isSafeInteger(s.encodedBytes)||s.encodedBytes<=0||s.encodedBytes>MAX_IMAGE)throw new TraceError('Image resource/MIME bound');const data=readFileSync(s.path);if(data.length!==s.encodedBytes||sha(data)!==s.sha256||!(s.mime==='image/jpeg'?data.subarray(0,3).equals(Buffer.from([255,216,255])):data.subarray(0,8).equals(Buffer.from([137,80,78,71,13,10,26,10]))))throw new TraceError('Image bytes/MIME mismatch');this.images.set(s.id,data);}
  for(const [path,expected]of[[c.modelPath,c.modelSha256],[c.projectorPath,c.projectorSha256]]){if(!hex(expected)||await hashFile(path,Infinity,()=>this.check())!==expected||!magic(path).equals(Buffer.from('GGUF')))throw new TraceError('Model/projector identity mismatch');}
  if(!hex(c.lmsSha256)||await hashFile(c.lms,100_000_000,()=>this.check())!==c.lmsSha256)throw new TraceError('LM Studio CLI executable changed');const tree=pinnedJson(c.sdkTreePath,c.sdkTreeSha256,10_000_000);if(tree.protocol!=='LMS-SDK-TREE-1'||!isAbsolute(c.sdkRoot)||!Array.isArray(tree.files)||!tree.files.length)throw new TraceError('SDK tree pin required');
  if(new Set(tree.files.map(f=>f.path)).size!==tree.files.length||!isDeepStrictEqual(sdkInventory(c.sdkRoot),tree.files.map(f=>f.path).sort()))throw new TraceError('SDK full file inventory mismatch');this.sdkTree=tree;for(const item of tree.files){if(typeof item.path!=='string'||isAbsolute(item.path)||item.path.split(/[\\/]/).includes('..')||!hex(item.sha256))throw new TraceError('Invalid SDK tree member');const path=resolve(c.sdkRoot,item.path);if(await hashFile(path,20_000_000,()=>this.check())!==item.sha256)throw new TraceError('SDK tree changed');}
  const pkg=JSON.parse(readFileSync(join(c.sdkRoot,'node_modules/@lmstudio/sdk/package.json')));if(pkg.name!=='@lmstudio/sdk'||pkg.version!=='2.1.0')throw new TraceError('Exact SDK2.1.0 required');
  if(!tree.files.some(f=>f.path==='node_modules/@lmstudio/sdk/dist/index.mjs'))throw new TraceError('Unpinned executable SDK entry');
  this.rows=slots(this.stimuli,this.identifiers);
  this.plan={protocol:PROTOCOL,stage:'budget-trace',campaignStartedUtc:new Date(this.started).toISOString(),campaignDeadlineUtc:new Date(this.end).toISOString(),plannedRequests:12,maximumCampaignRequests:12,identifiers:this.identifiers,slots:this.rows,cohortSha256:c.cohortSha256,prompt:PROMPT,promptSha256:sha(Buffer.from(PROMPT)),loadConfigs:{4096:loadConfig(4096),8192:loadConfig(8192)},contextLength:32768,maxParallelPredictions:1,temperature:0,topP:1,seed:42,maxOutputTokens:16000,requestDeadlineSeconds:240,cleanupReserveSeconds:120,modelPath:c.modelPath,modelSha256:c.modelSha256,projectorPath:c.projectorPath,projectorSha256:c.projectorSha256,sdkTreeSha256:c.sdkTreeSha256,lmsExecutableSha256:c.lmsSha256,configSha256:this.args.configSha256,runnerSha256:sha(readFileSync(new URL(import.meta.url))),limits:['Engineering load/cap/grid qualification only; no quality adoption or training.','One visit per full image/budget; model order fixed4096then8192, reverse image order in second arm.','No unsupported request fields, credential fallback, standalone server or global configuration writes.','Immediate absence after aborted/unknown load is not durable late-load exclusion; TTL and independent operator verification remain required.']};
  if(!this.save('plan.json',this.plan)||!this.save('attempts.json',this.rows))throw new TraceError('Preflight receipt failure');this.validated=true;
 }
 async verifyClosure(){
  const c=this.config,check=()=>{if(this.remaining(true)<=0)throw new TraceError('Closure deadline');};
  for(const[path,expected,max]of[[this.args.config,this.args.configSha256,2_000_000],[c.cohortPath,c.cohortSha256,2_000_000],[c.sdkTreePath,c.sdkTreeSha256,10_000_000],[c.modelPath,c.modelSha256,Infinity],[c.projectorPath,c.projectorSha256,Infinity],[c.lms,c.lmsSha256,100_000_000]])if(await hashFile(path,max,check)!==expected)throw new TraceError('Registered input changed after run');
  for(const s of this.stimuli)if(await hashFile(s.path,MAX_IMAGE,check)!==s.sha256)throw new TraceError('Source image changed after run');
  if(!isDeepStrictEqual(sdkInventory(c.sdkRoot),this.sdkTree.files.map(f=>f.path).sort()))throw new TraceError('SDK file inventory changed after run');
  for(const f of this.sdkTree.files)if(await hashFile(resolve(c.sdkRoot,f.path),20_000_000,check)!==f.sha256)throw new TraceError('SDK dependency changed after run');
  if(sha(readFileSync(new URL(import.meta.url)))!==this.plan.runnerSha256)throw new TraceError('Trace source changed during run');
  return {verified:true,cohortSha256:c.cohortSha256,modelSha256:c.modelSha256,projectorSha256:c.projectorSha256,sdkTreeSha256:c.sdkTreeSha256,lmsExecutableSha256:c.lmsSha256};
 }
 async cleanup(client,identifier,loadAttempted){
  const result={identifier,loadAttempted};
  if(loadAttempted){
   try{await bounded(()=>client.llm.unload(identifier,{deviceIdentifier:null}),Math.min(30000,this.remaining(true)));result.sdkUnloadSucceeded=true;}catch(error){result.sdkUnloadErrorType=error.name;try{await this.command([this.config.lms,'unload',identifier],25000,true);result.nativeFallbackSucceeded=true;}catch(e){result.nativeFallbackErrorType=e.name;}}
  }
  try{const models=await this.sdkListed(client,true);result.sdkOwnedAbsent=!models.some(m=>m.identifier===identifier);result.remainingSDKIdentifiers=models.map(m=>m.identifier);}catch(error){result.sdkOwnedAbsent=false;result.sdkVerificationErrorType=error.name;}
  try{const listed=await this.listed(true);result.ownedAbsent=!listed.some(x=>x.identifier===identifier||x.id===identifier);result.remainingIdentifiers=listed.map(x=>x.identifier??x.id);result.verified=result.ownedAbsent&&result.sdkOwnedAbsent;}catch(error){result.verified=false;result.verificationErrorType=error.name;}
  this.cleanupRecords.push(result);this.save('cleanup.json',this.cleanupRecords);return result;
 }
 async arm(tokens,client){
  const id=this.identifiers[tokens];let attempted=false;let failure=null;let loadPromise=null;let loadSettled=true;const loadController=new AbortController();this.activeControllers.add(loadController);
  try{
   this.check();if((await this.listed()).length||(await this.sdkListed(client)).length)throw new TraceError('Service not idle; foreign models untouched');
   const loadStartedUtc=new Date(this.now()).toISOString();if(!this.save('load-'+tokens+'-admission.json',{identifier:id,imageTokenBudget:tokens,loadStartedUtc,logClockLowerBoundUtc:new Date(Math.floor(this.now()/1000)*1000).toISOString(),requestedLoadConfig:loadConfig(tokens)}))throw new TraceError('Preload admission receipt failure');attempted=true;
   loadSettled=false;loadPromise=client.llm.load(this.config.modelKey,{identifier:id,deviceIdentifier:null,config:loadConfig(tokens),ttl:900,verbose:false,signal:loadController.signal});loadPromise.then(()=>{loadSettled=true;},()=>{loadSettled=true;});const model=await bounded(()=>loadPromise,Math.min(this.loadMilliseconds,this.remaining()),()=>loadController.abort());
   const [info,actual,context]=await bounded(()=>Promise.all([model.getModelInfo(),model.getLoadConfig(),model.getContextLength()]),Math.min(20000,this.remaining()));
   const actualPath=info?.path&&(isAbsolute(info.path)?info.path:resolve(this.config.modelRoot,info.path));
   if(actual.envVars&&Object.keys(actual.envVars).length)throw new TraceError('Nonempty inherited environment is not admitted');if(model.identifier!==id||actualPath!==this.config.modelPath||info?.vision!==true||context!==32768||actual.contextLength!==32768||actual.maxParallelPredictions!==1||!['max',1].includes(actual.gpu?.ratio)||actual.engineConfigFileContents||!isDeepStrictEqual(actual.llamaCppArgumentsOverride,loadConfig(tokens).llamaCppArgumentsOverride))throw new TraceError('SDK load override/path/vision/context echo mismatch');
   const nativeLoaded=await this.listed();if(nativeLoaded.length!==1||nativeLoaded[0].identifier!==id||nativeLoaded[0].engineConfigFileEnabled!==false||nativeLoaded[0].parallel!==1)throw new TraceError('Native/SDK serving identity mismatch');
   if(!this.save('load-'+tokens+'.json',{identifier:id,imageTokenBudget:tokens,modelPath:actualPath,contextLength:context,vision:true,overrideEchoMatched:true,engineConfigFileModeDisabled:true,actualConfigIsSDKPublicProjection:true,backendEnvironmentAbsenceVerified:false,loadConfig:loadConfig(tokens),actualSDKModelInfo:info,actualLoadConfig:actual,nativeLoaded,loadCompletedUtc:new Date(this.now()).toISOString()}))throw new TraceError('Load receipt failure');
   for(const row of this.rows.filter(r=>r.imageTokenBudget===tokens)){
    this.check();if(this.remaining()<240000)throw new TraceError('Full request interval unavailable');const item=this.stimuli.find(s=>s.id===row.stimulusId);const data=this.images.get(item.id);const body=payload(id,item,data);const before=this.now();
    try{
     writeFileSync(join(this.args.out,'requests',String(row.slot).padStart(3,'0')+'.json'),body);Object.assign(row,{status:'InFlight',startedUtc:new Date(this.now()).toISOString(),imageSha256:sha(data),requestSha256:sha(body)});
     if(!this.save('attempts.json',this.rows))throw new TraceError('Request admission receipt failure');const controller=new AbortController();this.activeControllers.add(controller);
     let response;try{response=await bounded(()=>this.post(body,Math.min(240000,this.remaining()),controller.signal),Math.min(240000,this.remaining()),()=>controller.abort());}finally{this.activeControllers.delete(controller);}
     row.httpStatus=response.httpStatus;writeFileSync(join(this.args.out,'responses',String(row.slot).padStart(3,'0')+'.json'),response.bytes);row.responseSha256=sha(response.bytes);
     if(response.httpStatus!==200)throw new TraceError('HTTP status refusal');if(response.bytes.length>MAX_RESPONSE)throw new TraceError('Response bound exceeded');const obj=JSON.parse(response.bytes);if(!Array.isArray(obj.choices)||obj.choices.length!==1)throw new TraceError('Invalid response choices');const choice=obj.choices[0];if(typeof choice.message?.content!=='string')throw new TraceError('Missing final string');row.raw_text=choice.message.content;row.finish_reason=choice.finish_reason;row.usage=obj.usage??null;row.status=choice.finish_reason==='stop'?'Completed':choice.finish_reason==='length'?'Truncated':'InvalidFinishReason';
    }catch(error){row.status='Failed';row.errorType=error.name;throw error;}finally{row.elapsedSeconds=(this.now()-before)/1000;if(!this.save('attempts.json',this.rows))throw new TraceError('Attempt receipt failure');}
   }
  }catch(error){failure=error;}finally{if(loadPromise&&!loadSettled){loadController.abort();try{await bounded(()=>loadPromise.then(()=>{},()=>{}),Math.min(this.settleMilliseconds,this.remaining(true)));}catch{}}this.activeControllers.delete(loadController);const clean=await this.cleanup(client,id,attempted);clean.loadSettlementKnown=loadSettled;this.save('cleanup.json',this.cleanupRecords);if(!loadSettled)failure??=new TraceError('Cancelled load settlement unknown; no further dispatch');if(!clean.verified||attempted&&!(clean.sdkUnloadSucceeded||clean.nativeFallbackSucceeded))failure??=new TraceError('Owned cleanup not verified');}
  if(failure)throw failure;
 }
 async run(){
  mkdirSync(this.args.out,{recursive:false});mkdirSync(join(this.args.out,'requests'));mkdirSync(join(this.args.out,'responses'));let failure=null;
  try{await this.prepare();if(this.args.execute){
   let factory=this.makeClient;if(!factory){const {LMStudioClient}=await import(pathToFileURL(join(this.config.sdkRoot,'node_modules/@lmstudio/sdk/dist/index.mjs')).href);factory=opts=>new LMStudioClient(opts);}
   const client=factory(clientOptions());for(const tokens of[4096,8192])await this.arm(tokens,client);
  }}catch(error){failure=error;}
  let closure={verified:false};if(this.validated){try{closure=await this.verifyClosure();}catch(error){failure??=error;closure={verified:false,errorType:error.name};}if(!this.save('input-closure.json',closure))failure??=new TraceError('Closure receipt failure');}
  const summary={protocol:PROTOCOL,execute:!!this.args.execute,success:!failure&&!this.receiptErrors.length&&(!this.args.execute||this.rows.length===12&&this.rows.every(r=>r.status==='Completed')),errorType:failure?.name??null,error:failure instanceof TraceError?failure.message:null,plannedRequests:12,admittedRecords:this.rows.length,statusCounts:Object.fromEntries([...new Set(this.rows.map(r=>r.status))].map(s=>[s,this.rows.filter(r=>r.status===s).length])),elapsedSeconds:(this.now()-this.started)/1000,cleanup:this.cleanupRecords,pendingLoadUnknown:this.cleanupRecords.some(r=>r.loadSettlementKnown===false),inputClosureVerified:closure.verified,receiptErrors:this.receiptErrors,appliedBudgetProven:false,qualityAcceptanceAsserted:false};
  if(!this.save('summary.json',summary))summary.success=false;return summary;
 }
}
export async function main(argv=process.argv.slice(2)){
 const args={execute:false};for(let i=0;i<argv.length;i++){const key=argv[i];if(key==='--execute')args.execute=true;else if(['--config','--config-sha256','--out','--wall-seconds'].includes(key)){const value=argv[++i];if(!value)throw new TraceError('Missing argument');args[{'--config':'config','--config-sha256':'configSha256','--out':'out','--wall-seconds':'wallSeconds'}[key]]=value;}else throw new TraceError('Unknown argument');}
 if(!args.config||!args.out||!hex(args.configSha256))throw new TraceError('Pinned config and fresh output required');args.config=resolve(args.config);args.out=resolve(args.out);args.wallSeconds=args.wallSeconds===undefined?5400:Number(args.wallSeconds);
 const runner=new BudgetTrace(args);const cancel=()=>runner.cancel();process.once('SIGTERM',cancel);process.once('SIGINT',cancel);
 try{const result=await runner.run();console.log(JSON.stringify({success:result.success,plannedRequests:12,statusCounts:result.statusCounts,errorType:result.errorType}));return result.success?0:1;}finally{process.removeListener('SIGTERM',cancel);process.removeListener('SIGINT',cancel);}
}
if(process.argv[1]&&import.meta.url===pathToFileURL(resolve(process.argv[1])).href)main().then(code=>process.exit(code)).catch(error=>{console.error(error.name);process.exit(1);});
