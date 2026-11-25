#!/usr/bin/env node
// Separate prospective SSE timing route. Frozen budget-v1/v2 studies remain unchanged.
import {readFileSync,writeFileSync,mkdirSync} from 'node:fs';
import {join,resolve,isAbsolute} from 'node:path';
import {pathToFileURL} from 'node:url';
import {createHash} from 'node:crypto';
import {isDeepStrictEqual} from 'node:util';
import http from 'node:http';
import {performance} from 'node:perf_hooks';
const digest=bytes=>createHash('sha256').update(bytes).digest('hex');
const AUTH=new URL('./run-lmstudio-budget-stream-auth.mjs',import.meta.url);
const BASE=new URL('./run-lmstudio-budget-stream-base.mjs',import.meta.url);
export const SOURCE_PINS={auth:'6d2e270f9800d52541159922f1a1a1059c1ec859cfc5010f14349c251913bfb6',base:'f2a4630072a104f5adc62d82094f1cfcafcd176daba18448c328898542451588'};
for(const [url,pin]of[[AUTH,SOURCE_PINS.auth],[BASE,SOURCE_PINS.base]])if(digest(readFileSync(url))!==pin)throw Error('Frozen lifecycle helper changed');
const {AuthBudgetTrace,assertNoCredential,classify}=await import(AUTH.href);
const base=await import(BASE.href);
export const PROTOCOL='SL-MSS-BUDGET-STREAM-1';
export const REQUEST_SECONDS=600,MAX_BYTES=10_000_000,MAX_FRAME_BYTES=1_000_000;
export const SOURCE_ORDER=['greek-iliad-1','greek-iliad-13-idomeneus','blank-uniform','blank-textured','greek-hero-pneumatica-178','greek-simplicius-in-phys-150'];
const selfSha=()=>digest(readFileSync(new URL(import.meta.url)));
export class StreamError extends base.TraceError{constructor(code){super('Registered streaming operation refused');this.code=code;}}
const fail=code=>{throw new StreamError(code);};
const termination=error=>({code:error instanceof StreamError?error.code:'TRANSPORT_FAILURE',message:'The bounded stream did not reach admitted terminal closure.'});
// Known credential needles and encodings only; not arbitrary covert-fragment detection.
export function guardStreamValue(value,token){
 assertNoCredential(value,token);const bytes=Buffer.isBuffer(value)?value:Buffer.from(JSON.stringify(value));
 const match=token.match(/^sk-lm-[a-zA-Z0-9]{8}:([a-zA-Z0-9]{20})$/);if(!match)fail('CREDENTIAL_ADMISSION');
 const text=bytes.toString('utf8').replace(/\\+(?:u00([0-9a-f]{2}))?/gi,(whole,h)=>h?String.fromCharCode(parseInt(h,16)):whole).replace(/%([0-9a-f]{2})/gi,(_,h)=>String.fromCharCode(parseInt(h,16)));
 for(const needle of[token,match[1]])if(text.includes(needle)||text.includes(Buffer.from(needle).toString('base64')))fail('CREDENTIAL_ECHO');
 return value;
}
export class SSEDecoder{
 constructor({now=()=>performance.now(),originMs=null,guard=()=>{},maximumBytes=MAX_BYTES,maximumFrameBytes=MAX_FRAME_BYTES}={}){
  this.now=now;this.guard=guard;this.maximumBytes=maximumBytes;this.maximumFrameBytes=maximumFrameBytes;this.started=originMs??now();this.lastObserved=0;
  this.decoder=new TextDecoder('utf-8',{fatal:true});this.buffer='';this.data=[];this.frameBytes=0;this.bytes=0;this.events=0;this.done=false;this.finish=null;this.content='';this.reasoning='';this.id=null;this.model=null;this.usage=null;
  this.timings={firstDataEventMs:null,firstContentDeltaMs:null,lastContentDeltaMs:null,finishReceivedMs:null,doneReceivedMs:null,largestContentGapMs:0};this.contentDeltaCount=0;this.reasoningDeltaCount=0;
 }
 elapsed(){const n=this.now()-this.started;if(!Number.isFinite(n)||n<0||n<this.lastObserved)fail('CLOCK_DRIFT');this.lastObserved=n;return n;}
 push(chunk){
  if(!Buffer.isBuffer(chunk)&&!(chunk instanceof Uint8Array))fail('INVALID_CHUNK');this.bytes+=chunk.length;if(this.bytes>this.maximumBytes)fail('RESPONSE_LIMIT');
  let text;try{text=this.decoder.decode(chunk,{stream:true});}catch{fail('INVALID_UTF8');}this.buffer+=text;this.lines();
  if(Buffer.byteLength(this.buffer)+this.frameBytes>this.maximumFrameBytes)fail('FRAME_LIMIT');
 }
 lines(){let index;while((index=this.buffer.indexOf('\n'))>=0){let line=this.buffer.slice(0,index);this.buffer=this.buffer.slice(index+1);if(line.endsWith('\r'))line=line.slice(0,-1);this.line(line);}}
 line(line){
  this.frameBytes+=Buffer.byteLength(line)+1;if(this.frameBytes>this.maximumFrameBytes)fail('FRAME_LIMIT');
  if(line===''){this.dispatch();this.frameBytes=0;return;}if(line.startsWith(':'))return;
  const index=line.indexOf(':');const field=index<0?line:line.slice(0,index);let value=index<0?'':line.slice(index+1);if(value.startsWith(' '))value=value.slice(1);
  if(field==='data')this.data.push(value);else if(!['event','id','retry'].includes(field))fail('UNSUPPORTED_SSE_FIELD');
 }
 dispatch(){
  if(!this.data.length)return;const data=this.data.join('\n');this.data=[];
  if(this.done)fail('EVENT_AFTER_DONE');const elapsed=this.elapsed();this.timings.firstDataEventMs??=elapsed;this.events++;
  if(data==='[DONE]'){if(this.finish===null)fail('DONE_BEFORE_FINISH');this.done=true;this.timings.doneReceivedMs=elapsed;return;}
  let value;try{value=JSON.parse(data);}catch{fail('MALFORMED_SSE_JSON');}this.guard(value);
  if(!value||typeof value!=='object'||Array.isArray(value)||value.error)fail('INVALID_SSE_EVENT');
  for(const key of['id','model'])if(value[key]!==undefined){if(typeof value[key]!=='string'||!value[key]||value[key].length>1024)fail('INVALID_SSE_IDENTITY');if(this[key]!==null&&this[key]!==value[key])fail('SSE_IDENTITY_DRIFT');this[key]=value[key];}
  if(value.usage!==undefined&&value.usage!==null){if(this.usage!==null||typeof value.usage!=='object'||Array.isArray(value.usage))fail('INVALID_USAGE');for(const key of['prompt_tokens','completion_tokens','total_tokens'])if(!Number.isSafeInteger(value.usage[key])||value.usage[key]<0)fail('INVALID_USAGE');this.usage=value.usage;}
  if(!Array.isArray(value.choices))fail('INVALID_CHOICES');if(value.choices.length===0){if(value.usage===undefined||value.usage===null)fail('EMPTY_CHOICES');return;}
  if(value.choices.length!==1)fail('MULTIPLE_CHOICES');const choice=value.choices[0];if(choice.index!==0||!choice.delta||typeof choice.delta!=='object'||Array.isArray(choice.delta))fail('INVALID_DELTA');
  const delta=choice.delta;if(Object.keys(delta).some(k=>!['role','content','reasoning_content'].includes(k)))fail('UNSUPPORTED_DELTA');
  if(delta.role!==undefined&&delta.role!=='assistant')fail('INVALID_ROLE');
  for(const key of['content','reasoning_content'])if(delta[key]!==undefined&&delta[key]!==null&&typeof delta[key]!=='string')fail('INVALID_TEXT_DELTA');
  const content=delta.content??'',reasoning=delta.reasoning_content??'';
  if(this.finish!==null&&(content||reasoning||choice.finish_reason!=null))fail('CONTENT_AFTER_FINISH');
  if(content){if(this.timings.lastContentDeltaMs!==null)this.timings.largestContentGapMs=Math.max(this.timings.largestContentGapMs,elapsed-this.timings.lastContentDeltaMs);this.timings.firstContentDeltaMs??=elapsed;this.timings.lastContentDeltaMs=elapsed;this.contentDeltaCount++;this.content+=content;}
  if(reasoning){this.reasoningDeltaCount++;this.reasoning+=reasoning;}
  // Bounded early cross-delta check; final full-state guard is authoritative before any persistence.
  this.guard({contentTail:this.content.slice(-1024),reasoningTail:this.reasoning.slice(-1024)});
  if(choice.finish_reason!==undefined&&choice.finish_reason!==null){if(typeof choice.finish_reason!=='string'||!choice.finish_reason)fail('INVALID_FINISH_REASON');this.finish=choice.finish_reason;this.timings.finishReceivedMs=elapsed;}
 }
 end(){try{this.buffer+=this.decoder.decode();}catch{fail('INVALID_UTF8');}this.lines();if(this.buffer.length||this.data.length||this.frameBytes)fail('UNTERMINATED_SSE_FRAME');if(!this.done)fail('MISSING_DONE');if(this.finish===null)fail('MISSING_FINISH');return this.snapshot();}
 snapshot(){return{...this.timings,eventCount:this.events,doneReceived:this.done,finishReason:this.finish,contentDeltaCount:this.contentDeltaCount,reasoningDeltaCount:this.reasoningDeltaCount,contentUTF16CodeUnits:this.content.length,reasoningUTF16CodeUnits:this.reasoning.length,partialText:this.content,partialReasoning:this.reasoning,usage:this.usage,id:this.id,model:this.model,observedBytes:this.bytes};}
}
export function validateResponseIdentity(response,stream,ownedIdentifier){
 if(typeof ownedIdentifier!=='string'||!ownedIdentifier||ownedIdentifier.length>1024)fail('OWNED_IDENTIFIER_MISSING');
 for(const value of[response?.id,stream?.id])if(typeof value!=='string'||!value.trim()||value.length>1024)fail('RESPONSE_ID_MISSING_OR_INVALID');
 for(const value of[response?.model,stream?.model])if(typeof value!=='string'||!value.trim()||value.length>1024)fail('RESPONSE_MODEL_MISSING_OR_INVALID');
 if(response.id!==stream.id||response.model!==stream.model)fail('RESPONSE_IDENTITY_DRIFT');
 if(response.model!==ownedIdentifier)fail('RESPONSE_MODEL_MISMATCH');
 return true;
}
export function streamingPayload(identifier,item,data){const object=JSON.parse(base.payload(identifier,item,data));object.stream=true;return Buffer.from(JSON.stringify(object));}
export async function streamingHttp(token,body,milliseconds,signal,{requestFactory=http.request,now=()=>performance.now(),wallNow=()=>Date.now(),memory=()=>process.memoryUsage().rss}={}){
 if(!Number.isFinite(milliseconds)||milliseconds<=0||milliseconds>REQUEST_SECONDS*1000)fail('INVALID_REQUEST_DEADLINE');
 return await new Promise(resolvePromise=>{
  const started=now(),transportStartedUtc=new Date(wallNow()).toISOString(),raw=[];let settled=false,request,response,deadline,count=0,headersAt=null,firstByteAt=null,httpEndedAt=null,peakClientRSS=memory();
  const elapsed=()=>Math.max(0,now()-started);const observeMemory=()=>{const v=memory();if(Number.isFinite(v))peakClientRSS=Math.max(peakClientRSS,v);};
  const parser=new SSEDecoder({now,originMs:started,guard:value=>guardStreamValue(value,token)});
  const finish=(error=null)=>{
   if(settled)return;settled=true;clearTimeout(deadline);signal?.removeEventListener('abort',abort);observeMemory();
   let state=parser.snapshot(),rawBytes=Buffer.concat(raw),canonicalBytes=Buffer.alloc(0),credentialRefused=false;
   try{guardStreamValue(rawBytes,token);guardStreamValue(state,token);}catch{credentialRefused=true;error=new StreamError('CREDENTIAL_ECHO');state={...parser.timings,eventCount:parser.events,doneReceived:parser.done,finishReason:parser.finish,observedBytes:parser.bytes,partialOutputWithheld:true};rawBytes=null;}
   const admitted=!error&&response?.statusCode===200&&httpEndedAt!==null&&parser.done&&parser.finish!==null;
   if(admitted){const object={id:parser.id,object:'chat.completion',model:parser.model,choices:[{index:0,message:{role:'assistant',content:parser.content,...(parser.reasoning?{reasoning_content:parser.reasoning}:{})},finish_reason:parser.finish}],...(parser.usage?{usage:parser.usage}:{})};canonicalBytes=Buffer.from(JSON.stringify(guardStreamValue(object,token)));}
   observeMemory();
   resolvePromise({httpStatus:response?.statusCode??null,bytes:canonicalBytes,stream:{protocol:'LMSTUDIO-CLIENT-SSE-1',transportStartedUtc,transportSettledUtc:new Date(wallNow()).toISOString(),complete:admitted,transportSettled:true,termination:error?termination(error):null,credentialRefused,headersReceivedMs:headersAt,firstByteReceivedMs:firstByteAt,httpEndedMs:httpEndedAt,transportSettledMs:elapsed(),sampledClientRSSMaxBytes:peakClientRSS,clientRSSOnly:true,clientRSSSampling:"Start, received chunks and settlement; not a true process peak.",receivedBytes:count,retainedBytes:rawBytes?.length??0,rawBytes,...state,interpretation:'Client-observed receipt timings; first content is not an exact server prefill or first-token measurement. RSS is this Node client, not LM Studio/backend/GPU peak.'}});
  };
  const stop=code=>{const error=new StreamError(code);request?.destroy(error);response?.destroy?.();finish(error);};
  const abort=()=>stop('REQUEST_ABORTED');
  if(signal?.aborted){finish(new StreamError('REQUEST_ABORTED'));return;}
  signal?.addEventListener('abort',abort,{once:true});
  deadline=setTimeout(()=>stop('REQUEST_DEADLINE'),milliseconds);
  try{
   guardStreamValue(body,token);
   request=requestFactory({hostname:'127.0.0.1',port:1234,path:'/v1/chat/completions',method:'POST',headers:{'Content-Type':'application/json','Accept':'text/event-stream','Content-Length':body.length,Authorization:'Bearer '+token},signal},incoming=>{
    if(settled){incoming.destroy?.();return;}response=incoming;headersAt=elapsed();
    if(response.statusCode!==200){stop('HTTP_STATUS');return;}
    const type=response.headers?.['content-type'];if(typeof type!=='string'||!/^text\/event-stream(?:\s*;|\s*$)/i.test(type)){stop('INVALID_CONTENT_TYPE');return;}
    response.on('data',chunk=>{if(settled)return;try{observeMemory();firstByteAt??=elapsed();count+=chunk.length;if(count>MAX_BYTES)fail('RESPONSE_LIMIT');raw.push(Buffer.from(chunk));parser.push(chunk);}catch(error){request?.destroy(error);response?.destroy?.();finish(error);}});
    response.on('end',()=>{if(settled)return;httpEndedAt=elapsed();try{parser.end();finish();}catch(error){finish(error);}});
    response.on('aborted',()=>finish(new StreamError('RESPONSE_ABORTED')));
    response.on('error',()=>finish(new StreamError('RESPONSE_ERROR')));
    response.on('close',()=>{if(!settled&&httpEndedAt===null)finish(new StreamError('RESPONSE_CLOSED'));});
   });
   request.on('error',error=>finish(error instanceof StreamError?error:new StreamError(signal?.aborted?'REQUEST_ABORTED':'REQUEST_ERROR')));
   request.setTimeout(milliseconds,()=>stop('INACTIVITY_DEADLINE'));request.end(body);
  }catch(error){finish(error);}
 });
}
export class StreamBudgetTrace extends AuthBudgetTrace{
 constructor(args,dependencies={}){super(args,{httpPost:streamingHttp,...dependencies});this.streamSourceSha256=selfSha();this.requestMilliseconds=REQUEST_SECONDS*1000;this.requestSettleMilliseconds=10000;}
 async prepare(){
  await super.prepare();this.stimuli=SOURCE_ORDER.map(source=>this.stimuli.find(s=>s.sourceSlug===source));
  this.rows=[4096,8192].flatMap(tokens=>this.stimuli.map(s=>({stimulusId:s.id,sourceSlug:s.sourceSlug,condition:'full',role:s.role,blankFamily:s.blankFamily,mime:s.mime,stage:'budget-stream-diagnostic',imageTokenBudget:tokens,modelIdentifier:this.identifiers[tokens],status:'NotAttempted'}))).map((r,slot)=>({slot,...r}));
  Object.assign(this.plan,{protocol:PROTOCOL,stage:'budget-stream-diagnostic',slots:this.rows,sourceOrderEachArm:SOURCE_ORDER,requestDeadlineSeconds:REQUEST_SECONDS,wholeCampaignMaximumSeconds:9000,stream:true,streamRunnerSourceSha256:this.streamSourceSha256,baseLifecycleProtocol:base.PROTOCOL,phases:'Client receipt timings only; use separately guarded server logs for prompt/prefill inference.',limits:[...this.plan.limits.filter(s=>!s.includes('reverse image order')),'One visit per unchanged full frame/budget, manuscripts then blanks then prints in both arms; fixed order, no retry.','Partial/aborted stream is not an admitted final response even if server logs later show stop/DONE.','Maximum output16000 is unchanged; stream:true is the sole wire-payload difference.','All12 complete SSE/HTTP normal stops, source closure and owned cleanup are required for a positive streaming completion.']});
  if(!this.save('plan.json',this.plan)||!this.save('attempts.json',this.rows))throw new base.TraceError('Streaming plan receipt failure');
  mkdirSync(join(this.args.out,'streams'),{mode:0o700});
 }
 async verifyClosure(){const closure=await super.verifyClosure();if(selfSha()!==this.streamSourceSha256)throw new base.TraceError('Streaming runner changed during collection');return{...closure,streamRunnerSourceSha256:this.streamSourceSha256};}
 retainStreamResult(row,result,{outerGateRefused=false}={}){
  const stream=result.stream;if(!stream||stream.protocol!=='LMSTUDIO-CLIENT-SSE-1'||stream.transportSettled!==true||typeof stream.complete!=='boolean'||!Buffer.isBuffer(result.bytes)||result.bytes.length>MAX_BYTES)throw new base.TraceError('Invalid bounded stream result');
  row.httpStatus=result.httpStatus;row.streamComplete=stream.complete&&!outerGateRefused;row.outerGateRefused=outerGateRefused;row.streamTermination=outerGateRefused?{code:'CLIENT_GATE_REFUSAL',message:'The client deadline/cancellation gate refused completion; later terminal evidence is supplemental only.'}:stream.termination;
  row.responseIdentityVerified=false;row.responseIdentityCode='NOT_ADMITTED';let response=null,choice=null;
  if(row.streamComplete&&result.httpStatus===200){
   if(!result.bytes.length)throw new base.TraceError('Missing reconstructed terminal response');response=JSON.parse(result.bytes);choice=response.choices?.[0];
   if(response.choices?.length!==1||typeof choice?.message?.content!=='string'||choice.finish_reason!==stream.finishReason)throw new base.TraceError('Invalid reconstructed terminal response');
   try{validateResponseIdentity(response,stream,row.modelIdentifier);row.responseIdentityVerified=true;row.responseIdentityCode='VERIFIED';}
   catch(error){row.responseIdentityCode=error instanceof StreamError?error.code:'RESPONSE_IDENTITY_REFUSED';row.streamComplete=false;row.streamTermination={code:row.responseIdentityCode,message:'The final stream response lacks the registered owned response identity.'};}
  }
  row.streamTimings={...stream,complete:row.streamComplete,sourceTransportComplete:stream.complete,termination:row.streamTermination,outerGateRefused,responseIdentityVerified:row.responseIdentityVerified,responseIdentityCode:row.responseIdentityCode};delete row.streamTimings.rawBytes;delete row.streamTimings.partialText;delete row.streamTimings.partialReasoning;
  const prefix=String(row.slot).padStart(3,'0');
  if(stream.rawBytes!==null){if(!Buffer.isBuffer(stream.rawBytes)||stream.rawBytes.length>MAX_BYTES)throw new base.TraceError('Invalid stream-byte bound');writeFileSync(join(this.args.out,'streams',prefix+'.sse'),stream.rawBytes);row.sseSha256=base.sha(stream.rawBytes);}
  if(!this.save('streams/'+prefix+'.json',{...row.streamTimings,partialText:stream.partialText??null,partialReasoning:stream.partialReasoning??null,partialOutputOnly:!row.streamComplete}))throw new base.TraceError('Stream receipt failure');
  if(!row.streamComplete||result.httpStatus!==200||!row.responseIdentityVerified){row.status='Failed';return false;}
  writeFileSync(join(this.args.out,'responses',prefix+'.json'),result.bytes);row.responseSha256=base.sha(result.bytes);row.responseFormat='SSE-reconstructed-json';row.finish_reason=choice.finish_reason;row.usage=response.usage??null;row.responseId=response.id;row.responseModel=response.model;
  if(choice.finish_reason!=='stop'){row.status=choice.finish_reason==='length'?'Truncated':'InvalidFinishReason';return false;}
  row.raw_text=choice.message.content;row.status='Completed';return true;
 }
 async arm(tokens,client){
  const identifier=this.identifiers[tokens];let attempted=false,failure=null,loadPromise=null,loadSettled=true;const loadController=new AbortController();this.activeControllers.add(loadController);
  try{
   this.check();if((await this.listed()).length||(await this.sdkListed(client)).length)throw new base.TraceError('Service not idle; foreign models untouched');
   const started=this.now();if(!this.save('load-'+tokens+'-admission.json',{identifier,imageTokenBudget:tokens,loadStartedUtc:new Date(started).toISOString(),logClockLowerBoundUtc:new Date(Math.floor(started/1000)*1000).toISOString(),requestedLoadConfig:base.loadConfig(tokens)}))throw new base.TraceError('Preload receipt failure');
   attempted=true;loadSettled=false;loadPromise=client.llm.load(this.config.modelKey,{identifier,deviceIdentifier:null,config:base.loadConfig(tokens),ttl:900,verbose:false,signal:loadController.signal});loadPromise.then(()=>loadSettled=true,()=>loadSettled=true);
   const model=await base.bounded(()=>loadPromise,Math.min(this.loadMilliseconds,this.remaining()),()=>loadController.abort());
   const [info,actual,context]=await base.bounded(()=>Promise.all([model.getModelInfo(),model.getLoadConfig(),model.getContextLength()]),Math.min(20000,this.remaining()));
   const actualPath=info?.path&&(isAbsolute(info.path)?info.path:resolve(this.config.modelRoot,info.path));
   if(actual.envVars&&Object.keys(actual.envVars).length)throw new base.TraceError('Nonempty inherited environment refused');
   if(model.identifier!==identifier||actualPath!==this.config.modelPath||info?.vision!==true||context!==32768||actual.contextLength!==32768||actual.maxParallelPredictions!==1||!['max',1].includes(actual.gpu?.ratio)||actual.engineConfigFileContents||!isDeepStrictEqual(actual.llamaCppArgumentsOverride,base.loadConfig(tokens).llamaCppArgumentsOverride))throw new base.TraceError('SDK load readback refused');
   const nativeLoaded=await this.listed();if(nativeLoaded.length!==1||nativeLoaded[0].identifier!==identifier||nativeLoaded[0].engineConfigFileEnabled!==false||nativeLoaded[0].parallel!==1)throw new base.TraceError('Native serving readback refused');
   if(!this.save('load-'+tokens+'.json',{identifier,imageTokenBudget:tokens,modelPath:actualPath,contextLength:context,vision:true,overrideEchoMatched:true,engineConfigFileModeDisabled:true,actualConfigIsSDKPublicProjection:true,backendEnvironmentAbsenceVerified:false,loadConfig:base.loadConfig(tokens),actualSDKModelInfo:info,actualLoadConfig:actual,nativeLoaded,loadCompletedUtc:new Date(this.now()).toISOString()}))throw new base.TraceError('Load receipt failure');
   for(const row of this.rows.filter(r=>r.imageTokenBudget===tokens)){
    this.check();if(this.remaining()<this.requestMilliseconds)throw new base.TraceError('Full registered streaming interval unavailable');
    const item=this.stimuli.find(s=>s.id===row.stimulusId),data=this.images.get(item.id),body=streamingPayload(identifier,item,data),started=this.now(),controller=new AbortController();let promise=null,settled=true,settlementWaited=false;
    try{
     writeFileSync(join(this.args.out,'requests',String(row.slot).padStart(3,'0')+'.json'),body);Object.assign(row,{status:'InFlight',startedUtc:new Date(started).toISOString(),imageSha256:base.sha(data),requestSha256:base.sha(body),requestDeadlineSeconds:REQUEST_SECONDS});
     if(!this.save('attempts.json',this.rows))throw new base.TraceError('Streaming request admission receipt failure');
     this.activeControllers.add(controller);settled=false;promise=this.post(body,this.requestMilliseconds,controller.signal);promise.then(()=>settled=true,()=>settled=true);
     let result;
     try{result=await base.bounded(()=>promise,this.requestMilliseconds,()=>controller.abort());}
     catch(error){
      controller.abort();settlementWaited=true;
      try{result=await base.bounded(()=>promise,Math.min(this.requestSettleMilliseconds,this.remaining(true)));}catch{}
      if(result)this.retainStreamResult(row,result,{outerGateRefused:true});
      throw error;
     }
     if(!this.retainStreamResult(row,result))throw new base.TraceError('Stream ended without an admitted normal terminal response');
    }catch(error){if(row.status==='InFlight')row.status='Failed';row.errorType=['Error','AbortError','TypeError','RangeError'].includes(error?.name)?error.name:'Error';throw error;}
    finally{
     if(promise&&!settled&&!settlementWaited){controller.abort();try{await base.bounded(()=>promise.then(()=>{},()=>{}),Math.min(this.requestSettleMilliseconds,this.remaining(true)));}catch{}}
     this.activeControllers.delete(controller);row.requestSettlementKnown=settled;row.elapsedSeconds=(this.now()-started)/1000;
     if(!this.save('attempts.json',this.rows))throw new base.TraceError('Streaming attempt receipt failure');
    }
   }
  }catch(error){failure=error;}
  finally{
   if(loadPromise&&!loadSettled){loadController.abort();try{await base.bounded(()=>loadPromise.then(()=>{},()=>{}),Math.min(this.settleMilliseconds,this.remaining(true)));}catch{}}
   this.activeControllers.delete(loadController);const clean=await this.cleanup(client,identifier,attempted);clean.loadSettlementKnown=loadSettled;this.save('cleanup.json',this.cleanupRecords);
   if(!loadSettled||!clean.verified||attempted&&!(clean.sdkUnloadSucceeded||clean.nativeFallbackSucceeded))failure??=new base.TraceError('Owned streaming cleanup/settlement unverified');
  }
  if(failure)throw failure;
 }
 async run(){
  // Parent performs pinned preflight/authentication, our overridden arms, cleanup and token clearing.
  // Its lifecycle/auth completion is necessary but not sufficient for this distinct stream protocol.
  const lifecycle=await super.run();const streamSummary={...lifecycle,protocol:PROTOCOL,baseLifecycleProtocol:base.PROTOCOL,streamRunnerSourceSha256:this.streamSourceSha256,requestDeadlineSeconds:REQUEST_SECONDS,stream:true,streamCompletionRequired:true,pendingRequestUnknown:this.rows.some(r=>r.requestSettlementKnown===false),success:lifecycle.success&&(!this.args.execute||this.rows.length===12&&this.rows.every(r=>r.status==='Completed'&&r.streamComplete===true&&r.responseIdentityVerified===true&&r.requestSettlementKnown===true)),qualityAcceptanceAsserted:false,appliedBudgetProven:false};
  if(!this.save('stream-summary.json',streamSummary))streamSummary.success=false;
  let completion={protocol:'SL-MSS-BUDGET-STREAM-COMPLETION-1',success:streamSummary.success&&!this.receiptErrors.length,authenticatedRun:!!this.args.execute,streamRunnerSourceSha256:this.streamSourceSha256,baseSourceSha256:SOURCE_PINS.base,authSourceSha256:SOURCE_PINS.auth,receiptErrors:this.receiptErrors};
  try{for(const [key,name]of[['streamSummarySha256','stream-summary.json'],['authCompletionSha256','auth-completion.json'],['planSha256','plan.json'],['attemptsSha256','attempts.json'],['inputClosureSha256','input-closure.json']])completion[key]=digest(readFileSync(join(this.args.out,name)));if(this.args.execute)completion.authAdmissionSha256=digest(readFileSync(join(this.args.out,'auth-admission.json')));}catch{completion.success=false;streamSummary.success=false;if(this.save('stream-summary.json',streamSummary)){try{completion.streamSummarySha256=digest(readFileSync(join(this.args.out,'stream-summary.json')));}catch{}}}
  if(!this.save('stream-completion.json',completion)){streamSummary.success=false;this.save('stream-summary.json',streamSummary);}
  return streamSummary;
 }
}
export async function main(argv=process.argv.slice(2)){
 const args={execute:false};const map={'--config':'config','--config-sha256':'configSha256','--out':'out','--wall-seconds':'wallSeconds','--token-file':'tokenFile'};
 for(let i=0;i<argv.length;i++){const key=argv[i];if(key==='--execute')args.execute=true;else if(map[key]&&argv[i+1])args[map[key]]=argv[++i];else throw new base.TraceError('Explicit bounded arguments required');}
 if(!args.config||!args.out||!/^[a-f0-9]{64}$/.test(args.configSha256??'')||args.execute&&!args.tokenFile)throw new base.TraceError('Pinned config and explicit execution credential required');
 args.config=resolve(args.config);args.out=resolve(args.out);args.wallSeconds=args.wallSeconds===undefined?9000:Number(args.wallSeconds);
 const runner=new StreamBudgetTrace(args),cancel=()=>runner.cancel();process.once('SIGINT',cancel);process.once('SIGTERM',cancel);
 try{const result=await runner.run();console.log(JSON.stringify({success:result.success,protocol:PROTOCOL,plannedRequests:12,statusCounts:result.statusCounts,streamCompletionRequired:true}));return result.success?0:1;}finally{process.removeListener('SIGINT',cancel);process.removeListener('SIGTERM',cancel);}
}
if(process.argv[1]&&import.meta.url===pathToFileURL(resolve(process.argv[1])).href)main().then(code=>process.exit(code)).catch(error=>{console.error(JSON.stringify(classify(error,'stream-cli-admission')));process.exit(1);});
