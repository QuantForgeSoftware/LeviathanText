// GENERATED-ONLY collector -> recording transport -> guarded logs fixture.
// No real SDK import, executable/native command, socket, model or owner credential.
import { mkdirSync, writeFileSync, readFileSync } from 'node:fs';
import { resolve, join } from 'node:path';
import { createHash } from 'node:crypto';
import { EventEmitter } from 'node:events';
import { StreamBudgetTrace, streamingHttp, SOURCE_ORDER } from '../run-lmstudio-budget-stream.mjs';
import { guardLogs } from '../guard-lmstudio-auth-logs.mjs';
const root=resolve(process.argv[2]);mkdirSync(root,{recursive:false});
const sha=b=>createHash('sha256').update(b).digest('hex');
const save=(p,v)=>writeFileSync(p,JSON.stringify(v));
const token='sk-lm-ABCDEFGH:abcdefghijklmnopqrst'; // deliberately generated dummy, never an owner key
const tokenFile=join(root,'generated-dummy-key');writeFileSync(tokenFile,token,{mode:0o600});
const sdkRoot=join(root,'sdk');mkdirSync(join(sdkRoot,'node_modules/@lmstudio/sdk/dist'),{recursive:true});
writeFileSync(join(sdkRoot,'node_modules/@lmstudio/sdk/package.json'),JSON.stringify({name:'@lmstudio/sdk',version:'2.1.0'}));
writeFileSync(join(sdkRoot,'node_modules/@lmstudio/sdk/dist/index.mjs'),'// generated, must never be imported');
const files=['node_modules/@lmstudio/sdk/dist/index.mjs','node_modules/@lmstudio/sdk/package.json'].map(path=>({path,sha256:sha(readFileSync(join(sdkRoot,path)))}));
const tree=join(root,'sdk-tree.json');save(tree,{protocol:'LMS-SDK-TREE-1',files});
const modelPath=join(root,'model.gguf'),projectorPath=join(root,'mmproj.gguf'),lms=join(root,'fake-lms');
writeFileSync(modelPath,'GGUFgenerated model');writeFileSync(projectorPath,'GGUFgenerated projector');writeFileSync(lms,'generated CLI data, not executed');
const cohort={protocol:'SL-MSS-FRAME-1',stimuli:[]};
for(const [i,source]of SOURCE_ORDER.entries()){
 const path=join(root,source+'.png'),bytes=Buffer.concat([Buffer.from([137,80,78,71,13,10,26,10]),Buffer.from('generated'+i)]);writeFileSync(path,bytes);
 for(const condition of['full','roi'])cohort.stimuli.push({id:source+'--'+condition,sourceSlug:source,condition,
  role:i<2?'naturalMSS':i<4?'blank':'print',blankFamily:i>=2&&i<4?source.slice(6):null,mime:'image/png',path,
  width:12,height:10,encodedBytes:bytes.length,sha256:sha(bytes)});
}
const cohortPath=join(root,'cohort.json');save(cohortPath,cohort);const cohortSha256=sha(readFileSync(cohortPath));
const config={protocol:'SL-MSS-BUDGET-TRACE-1',lms,lmsSha256:sha(readFileSync(lms)),modelRoot:root,
 modelKey:'qwen3-vl-8b-instruct',cohortPath,cohortSha256,modelPath,modelSha256:sha(readFileSync(modelPath)),
 projectorPath,projectorSha256:sha(readFileSync(projectorPath)),sdkRoot,sdkTreePath:tree,sdkTreeSha256:sha(readFileSync(tree))};
const configPath=join(root,'config.json');save(configPath,config);const configSha256=sha(readFileSync(configPath));
let clock=Date.parse('2026-11-06T01:00:00Z'),active=null,cap=null,requests=0;const logs=[];
const stamp=ms=>new Date(ms-6*3600000).toISOString().slice(0,19).replace('T',' ');
const clientFactory=()=>({llm:{
 async listLoaded(){return active?[{identifier:active}]:[];},
 async load(key,options){
  if(active||key!==config.modelKey)throw Error('Generated fixture ownership failure');
  active=options.identifier;cap=Number(options.config.llamaCppArgumentsOverride.overrideParameters[0].value);
  logs.push(`[${stamp(clock)}][DEBUG] llama_model_loader: loaded meta data with 30 key-value pairs and 399 tensors from ${modelPath} (version GGUF V3 (latest))\n`,
   'load_hparams: projector: qwen3vl_merger\n','load_hparams: image_size: 768\n','load_hparams: patch_size: 16\n',
   'load_hparams: n_merge: 2\n','load_hparams: image_min_pixels: 8192\n',`load_hparams: image_max_pixels: ${cap*1024} (custom value)\n`,
   `[${stamp(clock+1000)}][DEBUG] load_tensors: loaded 352 tensors from ${projectorPath}\n`);
  clock+=2000;
  return {identifier:active,async getModelInfo(){return{path:modelPath,vision:true};},
   async getLoadConfig(){return options.config;},async getContextLength(){return 32768;}};
 },
 async unload(identifier){if(identifier!==active)throw Error('Generated fixture foreign unload');active=null;}
}});
const commands=async argv=>{
 if(argv[0]!==lms||argv[1]!=='ps')throw Error('Generated fixture forbids executable commands');
 return JSON.stringify(active?[{identifier:active,engineConfigFileEnabled:false,parallel:1}]:[]);
};
const post=async(key,body,milliseconds,signal)=>{
 if(key!==token)throw Error('Generated fixture key branch mismatch');
 const request=JSON.parse(body),source=cohort.stimuli.find(s=>s.condition==='full'&&request.messages[0].content[1].image_url.url.endsWith(readFileSync(s.path).toString('base64')));
 if(!source||request.model!==active)throw Error('Generated fixture request identity mismatch');
 const x=64,y=cap===4096?64:source.role==='print'?96:128,tokens=x*y,parts=[];
 for(let remaining=tokens;remaining>0;remaining-=2048)parts.push(Math.min(2048,remaining));
 logs.push(`[${stamp(clock)}][INFO][${active}] Running chat completion\n`,'preproc_out has 1 entries, grid_x = 0, grid_y = 0, has_overview = 0\n',
  `image_tokens->nx = ${x}\n`,`image_tokens->ny = ${y}\n`,'batch_f32 size = 1\n',...parts.map((n,i)=>`decoding image batch ${i+1}/${parts.length}, n_tokens_batch = ${n}\n`));
 const identity={id:'generated-response-'+requests++,model:active},event=v=>Buffer.from('data: '+JSON.stringify(v)+'\r\n\r\n');
 const raw=Buffer.concat([event({...identity,choices:[{index:0,delta:{role:'assistant'},finish_reason:null}]}),
  event({...identity,choices:[{index:0,delta:{content:'GENERATED ἄ𐅃'},finish_reason:null}]}),
  event({...identity,choices:[{index:0,delta:{},finish_reason:'stop'}]}),Buffer.from('data: [DONE]\r\n\r\n')]);
 const result=await streamingHttp(key,body,milliseconds,signal,{now:()=>0,wallNow:()=>clock,memory:()=>100000000,
  requestFactory:(options,callback)=>{
   if(options.hostname!=='127.0.0.1'||options.port!==1234)throw Error('Generated fixture route mismatch');
   const req=new EventEmitter();req.setTimeout=()=>{};req.destroy=error=>req.emit('error',error);
   req.end=()=>queueMicrotask(()=>{const response=new EventEmitter();response.statusCode=200;response.headers={'content-type':'text/event-stream'};response.destroy=()=>{};
    callback(response);for(let i=0;i<raw.length;i+=7)response.emit('data',raw.subarray(i,i+7));response.emit('end');response.emit('close');});return req;
  }});
 clock+=10000;return result;
};
const out=join(root,'run');
const runner=new StreamBudgetTrace({config:configPath,configSha256,out,execute:true,wallSeconds:9000,tokenFile},
 {clientFactory,commands,httpPost:post,now:()=>clock,trustedCohortSha256:cohortSha256});
const result=await runner.run();
if(!result.success||requests!==12||active!==null)throw Error('Generated collector fixture did not close');
const logsDir=join(root,'generated-logs');mkdirSync(logsDir);writeFileSync(join(logsDir,'generated.1.log'),logs.join(''));
const guardDir=join(root,'safe');guardLogs({tokenFile,authAdmission:join(out,'auth-admission.json'),
 authAdmissionSha256:sha(readFileSync(join(out,'auth-admission.json'))),logsDir,logGlob:'generated.1.log',out:guardDir});
const independent=join(root,'independent.json');save(independent,{command:[lms,'ps','--json'],nativeExitCode:0,
 loadedModels:[],verifiedUtc:new Date(clock+1000).toISOString()});
save(join(root,'handoff.json'),{cohortPath,cohortSha256,configPath,configSha256,run:out,
 guardPath:join(guardDir,'auth-log-boundary.json'),independent,requests,success:true,providerCalls:0,training:false});
console.log(JSON.stringify({success:true,requests,providerCalls:0,generatedOnly:true}));
