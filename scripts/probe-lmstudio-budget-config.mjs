#!/usr/bin/env node
// A distinct zero-image diagnostic: omit one privileged empty field; preserve frozen studies.
import {readFileSync,mkdirSync} from 'node:fs';
import {resolve,join,isAbsolute} from 'node:path';
import {pathToFileURL} from 'node:url';
import {createHash,randomUUID} from 'node:crypto';
import {isDeepStrictEqual} from 'node:util';
const digest=bytes=>createHash('sha256').update(bytes).digest('hex');
const AUTH=new URL('./run-lmstudio-budget-trace-auth.mjs',import.meta.url);
export const AUTH_SHA256='2c0af8e3b1dc630b48a0851a4f9b73fe1238b21a1274bc271e88093bf46a7e58';
if(digest(readFileSync(AUTH))!==AUTH_SHA256)throw Error('Frozen authentication helper changed');
const {AuthBudgetTrace,classify}=await import(AUTH.href);
const {loadConfig,clientOptions,bounded,TraceError}=await import('./run-lmstudio-budget-trace.mjs');
export const PROTOCOL='LMSTUDIO-BUDGET-CONFIG-OMISSION-PROBE-1';
const sourceSha=()=>digest(readFileSync(new URL(import.meta.url)));
export function omissionConfig(){const config=loadConfig(4096);delete config.engineConfigFileContents;return config;}
export function validateReadbacks({identifier,model,info,actual,context,nativeLoaded,modelRoot,modelPath}){
 const actualPath=info?.path&&(isAbsolute(info.path)?info.path:resolve(modelRoot,info.path));
 if(model.identifier!==identifier||actualPath!==modelPath||info?.vision!==true||context!==32768||actual.contextLength!==32768||actual.maxParallelPredictions!==1||!['max',1].includes(actual.gpu?.ratio)||actual.engineConfigFileContents||actual.envVars&&Object.keys(actual.envVars).length||!isDeepStrictEqual(actual.llamaCppArgumentsOverride,omissionConfig().llamaCppArgumentsOverride))throw new TraceError('Registered SDK readback refused');
 if(nativeLoaded.length!==1||nativeLoaded[0].identifier!==identifier||nativeLoaded[0].engineConfigFileEnabled!==false||nativeLoaded[0].parallel!==1)throw new TraceError('Registered native readback refused');
 return {identifier,modelPath:actualPath,vision:true,contextLength:context,maxParallelPredictions:1,gpuRatio:actual.gpu.ratio,overrideEchoMatched:true,engineConfigFileModeDisabled:true,actualConfigIsSDKPublicProjection:true,backendEnvironmentAbsenceVerified:false};
}
export async function executeProbe(runner,{identifier='lt-config-probe-'+randomUUID().replaceAll('-',''),loadMilliseconds=120000,settleMilliseconds=10000,sourceHash=sourceSha}={}){
 const initialSource=sourceHash();const result={protocol:PROTOCOL,startedUtc:new Date(runner.now()).toISOString(),execute:!!runner.args.execute,identifier,imageRequests:0,training:false,debugUnchanged:true,probeSourceSha256:initialSource,authWrapperSha256:AUTH_SHA256,mutation:'Omit engineConfigFileContents only; preserve registered 4096-token override and all other load settings.',success:false};
 let client=null,attempted=false,loadPromise=null,settled=true,failure=null,cleanup=null;const controller=new AbortController();
 const save=(name,value)=>{if(!runner.save(name,value))throw new TraceError('Probe receipt failure');};
 try{
  await runner.prepare();runner.check();
  save('probe-plan.json',{...result,requestedLoadConfig:omissionConfig(),wholeDeadlineUtc:new Date(runner.end).toISOString(),cleanupReserveSeconds:120,loadDeadlineSeconds:120,loadSettlementSeconds:10,ttlSeconds:120,plannedImageRequests:0,sourcePinsVerifiedBeforeCredentialAdmission:true});
  if(runner.args.execute){
   client=runner.makeClient(clientOptions());
   if((await runner.listed()).length||(await runner.sdkListed(client)).length)throw new TraceError('Service not idle; foreign models untouched');
   runner.check();runner.activeControllers.add(controller);
   save('probe-load-admission.json',{identifier,loadStartedUtc:new Date(runner.now()).toISOString(),requestedLoadConfig:omissionConfig(),ttlSeconds:120,imageRequests:0});
   attempted=true;settled=false;
   loadPromise=client.llm.load(runner.config.modelKey,{identifier,deviceIdentifier:null,config:omissionConfig(),ttl:120,verbose:false,signal:controller.signal});
   loadPromise.then(()=>{settled=true;},()=>{settled=true;});
   const model=await bounded(()=>loadPromise,Math.min(loadMilliseconds,runner.remaining()),()=>controller.abort());runner.check();
   const [info,actual,context]=await bounded(()=>Promise.all([model.getModelInfo(),model.getLoadConfig(),model.getContextLength()]),Math.min(20000,runner.remaining()));
   const nativeLoaded=await runner.listed();runner.check();
   result.readback=validateReadbacks({identifier,model,info,actual,context,nativeLoaded,modelRoot:runner.config.modelRoot,modelPath:runner.config.modelPath});
   result.loadAcceptedAndReadbacksVerified=true;save('probe-load-readback.json',result.readback);
  }
 }catch(error){failure=error;result.diagnostic=runner.authDiagnostic??classify(error,'no-image-config-probe');}
 finally{
  if(loadPromise&&!settled){controller.abort();try{await bounded(()=>loadPromise.then(()=>{},()=>{}),Math.min(settleMilliseconds,runner.remaining(true)));}catch{}}
  runner.activeControllers.delete(controller);
  if(client){try{cleanup=await runner.cleanup(client,identifier,attempted);}catch(error){failure??=error;result.cleanupDiagnostic=classify(error,'no-image-probe-cleanup');}}
  result.cleanup=cleanup;result.loadAttempted=attempted;result.loadSettlementKnown=settled;
  if(runner.validated){try{result.inputClosure=await runner.verifyClosure();}catch(error){failure??=error;result.closureDiagnostic=classify(error,'no-image-probe-closure');result.inputClosure={verified:false};}}
  try{result.sourceUnchanged=sourceHash()===initialSource;}catch{result.sourceUnchanged=false;}
  result.success=!failure&&result.sourceUnchanged&&result.inputClosure?.verified===true&&!runner.receiptErrors.length&&(!runner.args.execute||result.loadAcceptedAndReadbacksVerified===true&&settled&&cleanup?.verified===true&&(cleanup.sdkUnloadSucceeded===true||cleanup.nativeFallbackSucceeded===true));
  result.closedUtc=new Date(runner.now()).toISOString();result.receiptErrors=runner.receiptErrors;
  if(!runner.save('probe-result.json',result)){result.success=false;result.receiptErrors=runner.receiptErrors;runner.save('probe-result.json',result);}
 }
 return result;
}
export async function main(argv=process.argv.slice(2)){
 const args={execute:false,wallSeconds:300};const map={'--config':'config','--config-sha256':'configSha256','--out':'out','--token-file':'tokenFile'};
 for(let i=0;i<argv.length;i++){const key=argv[i];if(key==='--execute')args.execute=true;else if(map[key]&&argv[i+1])args[map[key]]=argv[++i];else throw new TraceError('Explicit bounded inputs required');}
 if(!args.config||!args.out||!/^[a-f0-9]{64}$/.test(args.configSha256??'')||args.execute&&!args.tokenFile)throw new TraceError('Pinned config and explicit execution credential file required');
 args.config=resolve(args.config);args.out=resolve(args.out);mkdirSync(args.out,{recursive:false,mode:0o700});
 const runner=new AuthBudgetTrace(args,{httpPost:async()=>{throw new TraceError('Image/chat calls are forbidden in this probe');}});
 const cancel=()=>runner.cancel();process.once('SIGINT',cancel);process.once('SIGTERM',cancel);
 try{const result=await executeProbe(runner);console.log(JSON.stringify({success:result.success,execute:result.execute,imageRequests:0,loadAttempted:result.loadAttempted,loadSettlementKnown:result.loadSettlementKnown,cleanupVerified:result.cleanup?.verified??null,diagnostic:result.diagnostic??null}));return result.success?0:1;}finally{process.removeListener('SIGINT',cancel);process.removeListener('SIGTERM',cancel);}
}
if(process.argv[1]&&import.meta.url===pathToFileURL(resolve(process.argv[1])).href)main().then(code=>process.exit(code)).catch(error=>{console.error(JSON.stringify(classify(error,'probe-cli-admission')));process.exit(1);});
