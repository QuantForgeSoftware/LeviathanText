// Generated regression reuse for separately pinned9000s streaming lifecycle.
// Route-v2 regression copy: frozen suite with import and explicit omission assertion only.
import test from 'node:test';import assert from 'node:assert/strict';
import {mkdtempSync,mkdirSync,writeFileSync,readFileSync,rmSync,symlinkSync,readdirSync} from 'node:fs';
import {join} from 'node:path';import {tmpdir} from 'node:os';
import {BudgetTrace,PROTOCOL,PROMPT,SOURCES,sha,loadConfig,clientOptions,bounded} from '../run-lmstudio-budget-stream-base.mjs';
function fixture(t){
 const root=mkdtempSync(join(tmpdir(),'lt-budget-generated-'));t.after(()=>rmSync(root,{recursive:true,force:true}));
 const sdkRoot=join(root,'sdk'),sdk=join(sdkRoot,'node_modules/@lmstudio/sdk');mkdirSync(join(sdk,'dist'),{recursive:true});
 writeFileSync(join(sdk,'package.json'),JSON.stringify({name:'@lmstudio/sdk',version:'2.1.0'}));writeFileSync(join(sdk,'dist/index.mjs'),'// generated, never imported\n');
 const tree={protocol:'LMS-SDK-TREE-1',files:['node_modules/@lmstudio/sdk/package.json','node_modules/@lmstudio/sdk/dist/index.mjs'].map(path=>({path,sha256:sha(readFileSync(join(sdkRoot,path)))}))};
 const treePath=join(root,'tree.json');writeFileSync(treePath,JSON.stringify(tree));const stimuli=[];
 for(const[sourceSlug,i]of SOURCES.map((s,i)=>[s,i])){
  const blank=i>=4,path=join(root,sourceSlug+(blank?'.png':'.jpg')),data=Buffer.concat([blank?Buffer.from([137,80,78,71,13,10,26,10]):Buffer.from([255,216,255]),Buffer.from('generated'+i)]);writeFileSync(path,data);
  for(const condition of['full','roi'])stimuli.push({id:sourceSlug+'--'+condition,sourceSlug,condition,role:i<2?'naturalMSS':i<4?'print':'blank',blankFamily:blank?sourceSlug.slice(6):null,mime:blank?'image/png':'image/jpeg',path,width:12,height:10,encodedBytes:data.length,sha256:sha(data)});
 }
 const cohortPath=join(root,'cohort.json');writeFileSync(cohortPath,JSON.stringify({protocol:'SL-MSS-FRAME-1',stimuli}));const modelPath=join(root,'model.gguf'),projectorPath=join(root,'mmproj.gguf');writeFileSync(modelPath,'GGUFgeneratedmodel');writeFileSync(projectorPath,'GGUFgeneratedprojector');
 writeFileSync(join(root,'fake-lms'),'generated-native-command-not-executed');const config={protocol:PROTOCOL,lms:join(root,'fake-lms'),lmsSha256:sha(readFileSync(join(root,'fake-lms'))),modelRoot:root,modelKey:'qwen3-vl-8b-instruct',cohortPath,cohortSha256:sha(readFileSync(cohortPath)),modelPath,modelSha256:sha(readFileSync(modelPath)),projectorPath,projectorSha256:sha(readFileSync(projectorPath)),sdkRoot,sdkTreePath:treePath,sdkTreeSha256:sha(readFileSync(treePath))};
 const configPath=join(root,'config.json');writeFileSync(configPath,JSON.stringify(config));
 const args={config:configPath,configSha256:sha(readFileSync(configPath)),out:join(root,'run'),execute:true,wallSeconds:5400};
 const state={active:null,loads:[],unloads:[],native:[],requests:[],foreign:false,throwLoad:false,throwUnload:false,throwPost:false,echoDrift:false,vision:true,context:32768};
 const makeClient=opts=>{state.options=opts;return{llm:{
  async load(key,opts){state.loads.push({key,opts});state.active=opts.identifier;if(state.throwLoad)throw Error('generated load failure');if(state.onLoad)state.onLoad();return{identifier:opts.identifier,async getModelInfo(){return{path:config.modelPath,vision:state.vision};},async getLoadConfig(){return{...opts.config,envVars:state.envVars,maxParallelPredictions:state.sdkParallel??opts.config.maxParallelPredictions,llamaCppArgumentsOverride:state.echoDrift?{enabled:false}:opts.config.llamaCppArgumentsOverride};},async getContextLength(){return state.context;}};},
  async listLoaded(){return [...(state.active?[{identifier:state.active}]:[]),...(state.sdkForeign?[{identifier:'foreign-sdk-preserve'}]:[])];},
  async unload(id,opts){state.unloads.push({id,opts});assert.equal(id,state.active);if(state.throwUnload)throw Error('generated unload failure');state.active=null;}
 }}};
 const commands=async(argv,ms)=>{state.native.push({argv,ms});if(argv[1]==='unload'){assert.equal(argv[2],state.active);state.active=null;return'';}assert.equal(argv[1],'ps');return JSON.stringify([...(state.active?[{identifier:state.active,engineConfigFileEnabled:state.nativeEngineFile??false,parallel:state.parallel??1}]:[]),...(state.foreign?[{identifier:'foreign-preserve'}]:[])]);};
 const post=async(bytes,ms,signal)=>{state.requests.push({body:JSON.parse(bytes),ms,signal});if(state.onPost)state.onPost();if(state.throwPost)throw Error('generated transport failure');return{httpStatus:state.http??200,bytes:Buffer.from(JSON.stringify({choices:[{finish_reason:state.finish??'stop',message:{content:'GENERATED_OUTPUT'}}]}))};};
 return{root,args,state,config,makeClient,commands,post,engine(extra={}){return new BudgetTrace(args,{makeClient,commands,post,trustedCohortSha256:config.cohortSha256,...extra});}};
}
test('exact two supported explicit caps preserve ordinary config and suppress duplicate generated key',()=>{
 for(const budget of[4096,8192]){const config=loadConfig(budget);assert.equal(config.contextLength,32768);assert.equal(config.maxParallelPredictions,1);assert.deepEqual(config.gpu,{ratio:'max'});assert.equal(Object.hasOwn(config,'engineConfigFileContents'),false);assert.deepEqual(config.llamaCppArgumentsOverride,{enabled:true,disabledParameters:['--image-max-tokens'],overrideParameters:[{key:'--image-max-tokens',value:String(budget)}],excludeAllConfig:false});}
 assert.throws(()=>loadConfig(16384));
});
test('explicit ephemeral guest auth bypasses SDK environment-token fallback',()=>{const a=clientOptions(),b=clientOptions();assert.equal(a.baseUrl,'ws://127.0.0.1:1234');assert.match(a.clientIdentifier,/^guest:/);assert.ok(a.clientPasskey);assert.notEqual(a.clientPasskey,b.clientPasskey);assert.equal(a.apiToken,undefined);});
test('default/preflight performs no SDK/native/HTTP calls',async t=>{const f=fixture(t);f.args.execute=false;const result=await f.engine().run();assert.equal(result.success,true);assert.equal(f.state.loads.length,0);assert.equal(f.state.native.length,0);assert.equal(f.state.requests.length,0);assert.deepEqual(result.statusCounts,{NotAttempted:12});});
test('two loads twelve exact original-prompt payloads reverse second-arm ordering and owned cleanup',async t=>{const f=fixture(t),r=await f.engine().run();assert.equal(r.success,true);assert.equal(f.state.loads.length,2);assert.equal(f.state.requests.length,12);assert.equal(f.state.unloads.length,2);assert.equal(f.state.active,null);assert.equal(r.appliedBudgetProven,false);assert.equal(r.qualityAcceptanceAsserted,false);assert.deepEqual(r.statusCounts,{Completed:12});
 for(const[arm,load]of f.state.loads.entries()){assert.equal(load.opts.deviceIdentifier,null);assert.equal(load.opts.ttl,900);assert.deepEqual(load.opts.config,loadConfig(arm?8192:4096));assert.equal(load.opts.verbose,false);assert.ok(load.opts.signal instanceof AbortSignal);}
 for(const request of f.state.requests){const b=request.body;assert.equal(b.messages[0].content[0].text,PROMPT);assert.deepEqual([b.temperature,b.top_p,b.seed,b.max_tokens,b.stream],[0,1,42,16000,false]);assert.ok(request.ms<=240000);assert.ok(b.messages[0].content[1].image_url.url.startsWith('data:image/'));}
 const plan=JSON.parse(readFileSync(join(f.args.out,'plan.json')));assert.equal(plan.plannedRequests,12);assert.deepEqual(plan.slots.slice(0,6).map(r=>r.sourceSlug),SOURCES);assert.deepEqual(plan.slots.slice(6).map(r=>r.sourceSlug),[...SOURCES].reverse());
});
test('foreign models are not loaded over or unloaded',async t=>{const f=fixture(t);f.state.foreign=true;const r=await f.engine().run();assert.equal(r.success,false);assert.equal(f.state.loads.length,0);assert.equal(f.state.unloads.length,0);assert.equal(f.state.requests.length,0);assert.equal(f.state.native.some(c=>c.argv[1]==='unload'),false);});
test('failed load still attempts cleanup by predeclared owned identifier',async t=>{const f=fixture(t);f.state.throwLoad=true;const r=await f.engine().run();assert.equal(r.success,false);assert.equal(f.state.loads.length,1);assert.equal(f.state.requests.length,0);assert.equal(f.state.unloads.length,1);assert.equal(f.state.active,null);assert.equal(r.cleanup[0].verified,true);});
test('ignored override or bad context/vision fails before any inference',async t=>{for(const mutate of[f=>f.state.echoDrift=true,f=>f.state.context=4096,f=>f.state.vision=false]){const f=fixture(t);mutate(f);const r=await f.engine().run();assert.equal(r.success,false);assert.equal(f.state.requests.length,0);assert.equal(f.state.unloads.length,1);assert.equal(f.state.active,null);}});
test('unknown HTTP failure stops without retry and preserves full denominator',async t=>{const f=fixture(t);f.state.throwPost=true;const r=await f.engine().run();assert.equal(r.success,false);assert.equal(f.state.requests.length,1);assert.equal(f.state.loads.length,1);assert.deepEqual(r.statusCounts,{Failed:1,NotAttempted:11});assert.equal(f.state.active,null);});
test('auth and redirects fail closed without credential fallback',async t=>{for(const status of[302,401,403]){const f=fixture(t);f.state.http=status;const r=await f.engine().run();assert.equal(r.success,false);assert.equal(f.state.requests.length,1);assert.equal(f.state.active,null);assert.equal(f.state.requests[0].body.apiToken,undefined);}});
test('load receipt failure prevents inference while physical cleanup still runs',async t=>{const f=fixture(t);const writer=(path,value)=>{if(path.endsWith('load-4096.json'))throw Error('generated disk failure');writeFileSync(path,JSON.stringify(value));};const r=await f.engine({writer}).run();assert.equal(r.success,false);assert.equal(f.state.requests.length,0);assert.equal(f.state.unloads.length,1);assert.equal(f.state.active,null);});
test('cleanup receipt failure cannot skip either owned unload',async t=>{const f=fixture(t);const writer=(path,value)=>{if(path.endsWith('cleanup.json'))throw Error('generated disk failure');writeFileSync(path,JSON.stringify(value));};const r=await f.engine({writer}).run();assert.equal(r.success,false);assert.equal(f.state.unloads.length,2);assert.equal(f.state.active,null);});
test('SDK unload failure uses only owned native fallback then verifies absence',async t=>{const f=fixture(t);f.state.throwUnload=true;const r=await f.engine().run();assert.equal(r.success,true);assert.equal(f.state.native.filter(c=>c.argv[1]==='unload').length,2);assert.equal(f.state.active,null);for(const c of f.state.native.filter(c=>c.argv[1]==='unload'))assert.match(c.argv[2],/^lt-budget-/);});
test('input hash or unpinned SDK executable refuses before model/native calls',async t=>{for(const which of['model','sdk']){const f=fixture(t);writeFileSync(which==='model'?f.config.modelPath:join(f.config.sdkRoot,'node_modules/@lmstudio/sdk/dist/index.mjs'),'changed');const r=await f.engine().run();assert.equal(r.success,false);assert.equal(f.state.loads.length,0);assert.equal(f.state.native.length,0);}});
test('cancellation stops new dispatches and joins owned cleanup',async t=>{const f=fixture(t),engine=f.engine();f.state.onPost=()=>engine.cancel();const r=await engine.run();assert.equal(r.success,false);assert.equal(f.state.requests.length,1);assert.equal(f.state.active,null);assert.equal(f.state.loads.length,1);});
test('whole deadline refuses shortened request admission and retains cleanup reserve',async t=>{const f=fixture(t);let time=0;const engine=f.engine({now:()=>time});f.state.onLoad=()=>time=5_100_000;const r=await engine.run();assert.equal(r.success,false);assert.equal(f.state.requests.length,0);assert.equal(f.state.unloads.length,1);assert.equal(f.state.active,null);});
test('bounded operation invokes cancellation at hard timeout',async()=>{let cancelled=false;await assert.rejects(bounded(()=>new Promise(()=>{}),5,()=>cancelled=true));assert.equal(cancelled,true);});

test('aborted load settles before owned cleanup even when completion arrives after timeout',async t=>{
 const f=fixture(t);const makeClient=opts=>{const client=f.makeClient(opts),original=client.llm.load;client.llm.load=(key,options)=>new Promise((resolve,reject)=>{options.signal.addEventListener('abort',()=>setTimeout(()=>original(key,options).then(resolve,reject),2),{once:true});});return client;};
 const result=await new BudgetTrace(f.args,{makeClient,commands:f.commands,post:f.post,trustedCohortSha256:f.config.cohortSha256,loadMilliseconds:5,settleMilliseconds:50}).run();
 assert.equal(result.success,false);assert.equal(f.state.loads.length,1);assert.equal(f.state.requests.length,0);assert.equal(result.cleanup[0].loadSettlementKnown,true);assert.equal(f.state.active,null);
});
test('unknown cancelled-load settlement cannot admit second arm or claim success',async t=>{
 const f=fixture(t);const makeClient=opts=>{const client=f.makeClient(opts);client.llm.load=()=>new Promise(()=>{});return client;};
 const result=await new BudgetTrace(f.args,{makeClient,commands:f.commands,post:f.post,trustedCohortSha256:f.config.cohortSha256,loadMilliseconds:5,settleMilliseconds:5}).run();
 assert.equal(result.success,false);assert.equal(result.cleanup.length,1);assert.equal(result.cleanup[0].loadSettlementKnown,false);assert.equal(f.state.requests.length,0);assert.deepEqual(result.statusCounts,{NotAttempted:12});
});

test('production constructor refuses any cohort except independently decoded frozen digest',async t=>{
 const f=fixture(t);const result=await new BudgetTrace(f.args,{makeClient:f.makeClient,commands:f.commands,post:f.post}).run();assert.equal(result.success,false);assert.equal(f.state.loads.length,0);assert.match(result.error,/sealed cohort/);
});
test('unlisted SDK dependency files or symlink members refuse before execution',async t=>{
 for(const kind of['unlisted','symlink']){const f=fixture(t);const path=join(f.config.sdkRoot,'node_modules/foreign.mjs');if(kind==='symlink')symlinkSync(join(f.config.sdkRoot,'node_modules/@lmstudio/sdk/dist/index.mjs'),path);else writeFileSync(path,'generated injected module');const result=await f.engine().run();assert.equal(result.success,false);assert.equal(f.state.loads.length,0);assert.equal(f.state.native.length,0);}
});
test('postrun image model projector SDK CLI and metadata drift fail after physical cleanup',async t=>{
 for(const what of['image','model','projector','sdk','cli','cohort']){const f=fixture(t);let once=false;f.state.onPost=()=>{if(once)return;once=true;const paths={image:JSON.parse(readFileSync(f.config.cohortPath)).stimuli[0].path,model:f.config.modelPath,projector:f.config.projectorPath,sdk:join(f.config.sdkRoot,'node_modules/@lmstudio/sdk/dist/index.mjs'),cli:f.config.lms,cohort:f.config.cohortPath};writeFileSync(paths[what],'changed after admission');};const result=await f.engine().run();assert.equal(result.success,false,what);assert.equal(result.inputClosureVerified,false,what);assert.equal(f.state.active,null,what);assert.equal(f.state.unloads.length,2,what);}
});
test('postrun unlisted SDK module fails full inventory closure',async t=>{
 const f=fixture(t);f.state.onPost=()=>writeFileSync(join(f.config.sdkRoot,'extra-runtime.mjs'),'generated');const result=await f.engine().run();assert.equal(result.success,false);assert.equal(result.inputClosureVerified,false);assert.equal(f.state.active,null);
});
test('preload admission is required before the SDK receives any load call',async t=>{
 const f=fixture(t);const writer=(path,value)=>{if(path.endsWith('load-4096-admission.json'))throw Error('generated failure');writeFileSync(path,JSON.stringify(value));};const result=await f.engine({writer}).run();assert.equal(result.success,false);assert.equal(f.state.loads.length,0);assert.equal(f.state.requests.length,0);
});
test('actual SDK/native echo and timed admission are retained without generated credentials',async t=>{
 const f=fixture(t),result=await f.engine().run();assert.equal(result.success,true);assert.equal(result.inputClosureVerified,true);
 for(const cap of[4096,8192]){const before=JSON.parse(readFileSync(join(f.args.out,`load-${cap}-admission.json`))),after=JSON.parse(readFileSync(join(f.args.out,`load-${cap}.json`)));assert.equal(before.identifier,after.identifier);assert.ok(Date.parse(before.loadStartedUtc)<=Date.parse(after.loadCompletedUtc));assert.equal(Date.parse(before.logClockLowerBoundUtc)%1000,0);assert.equal(after.actualSDKModelInfo.vision,true);assert.equal(after.actualLoadConfig.contextLength,32768);assert.equal(after.nativeLoaded[0].identifier,after.identifier);assert.equal(JSON.stringify(after).includes(f.state.options.clientPasskey),false);}
});
test('nonempty inherited environment refuses without persisting its credential values',async t=>{
 const f=fixture(t);f.state.envVars={TOKEN:'MUST_NOT_PERSIST'};const result=await f.engine().run();assert.equal(result.success,false);assert.equal(f.state.requests.length,0);assert.equal(f.state.active,null);for(const name of readdirSync(f.args.out).filter(n=>n.endsWith('.json')))assert.equal(readFileSync(join(f.args.out,name),'utf8').includes('MUST_NOT_PERSIST'),false);
});

test('foreign model visible only to explicit SDK endpoint refuses before load',async t=>{const f=fixture(t);f.state.sdkForeign=true;const result=await f.engine().run();assert.equal(result.success,false);assert.equal(f.state.loads.length,0);assert.equal(f.state.unloads.length,0);assert.equal(f.state.requests.length,0);});

test('native config-file status must be explicitly false, not missing or true',async t=>{
 for(const mode of['missing',true]){const f=fixture(t);const original=f.commands;const commands=async(argv,ms)=>{const value=await original(argv,ms);if(argv[1]!=='ps'||!f.state.active)return value;const list=JSON.parse(value);if(mode==='missing')delete list[0].engineConfigFileEnabled;else list[0].engineConfigFileEnabled=true;return JSON.stringify(list);};const result=await f.engine({commands}).run();assert.equal(result.success,false);assert.equal(f.state.requests.length,0);assert.equal(f.state.active,null);}
});

test('both arms request one SDK prediction slot and native or SDK drift refuses inference',async t=>{for(const field of['sdkParallel','parallel']){const f=fixture(t);f.state[field]=4;const result=await f.engine().run();assert.equal(result.success,false);assert.equal(f.state.requests.length,0);assert.equal(f.state.active,null);}});
test('missing native parallel field refuses one-slot qualification',async t=>{const f=fixture(t),original=f.commands;const commands=async(argv,ms)=>{const value=await original(argv,ms);if(argv[1]!=='ps'||!f.state.active)return value;const list=JSON.parse(value);delete list[0].parallel;return JSON.stringify(list);};const result=await f.engine({commands}).run();assert.equal(result.success,false);assert.equal(f.state.requests.length,0);assert.equal(f.state.active,null);});

// The amended route must change exactly this one requested property in both arms.
test('route v2 differs from frozen load requests only by omitted engine config contents',async()=>{
 const {loadConfig:oldLoadConfig}=await import('../run-lmstudio-budget-trace.mjs');
 for(const cap of[4096,8192]){const old=oldLoadConfig(cap),expected=structuredClone(old);delete expected.engineConfigFileContents;assert.deepEqual(loadConfig(cap),expected);assert.equal(oldLoadConfig(cap).engineConfigFileContents,'');}
});
