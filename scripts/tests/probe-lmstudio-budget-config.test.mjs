import test from 'node:test';
import assert from 'node:assert/strict';
import {executeProbe,omissionConfig,validateReadbacks,PROTOCOL} from '../probe-lmstudio-budget-config.mjs';
import {loadConfig,TraceError} from '../run-lmstudio-budget-trace.mjs';
function fixture({execute=true}={}){
 const calls=[],saved=new Map();let loaded=[];const id='owned-test';
 const model={identifier:id,getModelInfo:async()=>({path:'/models/model.gguf',vision:true}),getLoadConfig:async()=>omissionConfig(),getContextLength:async()=>32768};
 const client={llm:{load:async(key,options)=>{calls.push(['load',key,options]);loaded=[{identifier:id,parallel:1,engineConfigFileEnabled:false}];return model;},unload:async()=>{calls.push(['unload']);loaded=[];}}};
 const runner={args:{execute},now:()=>1000,end:301000,remaining:()=>250000,receiptErrors:[],activeControllers:new Set(),config:{modelRoot:'/models',modelPath:'/models/model.gguf',modelKey:'qwen3-vl-8b-instruct'},validated:false,cancelled:false,
 prepare:async()=>{calls.push(['prepare']);runner.validated=true;},check:()=>{if(runner.cancelled)throw new TraceError('Work cancellation');},save:(name,value)=>{saved.set(name,structuredClone(value));return true;},
 makeClient:()=>{calls.push(['client']);return client;},listed:async()=>{calls.push(['native-list']);return loaded;},sdkListed:async()=>{calls.push(['sdk-list']);return loaded;},
 cleanup:async(c,identifier,attempted)=>{calls.push(['cleanup',identifier,attempted]);if(attempted)await c.llm.unload(identifier);return {identifier,sdkUnloadSucceeded:attempted,sdkOwnedAbsent:true,ownedAbsent:true,verified:true};},
 verifyClosure:async()=>{calls.push(['closure']);return {verified:true};}};
 return {runner,model,client,calls,saved,id,options:{identifier:id,sourceHash:()=> 'fixture-source'}};
}
test('only the privileged empty field is omitted, without mutating frozen config',()=>{
 const original=loadConfig(4096),expected=structuredClone(original);delete expected.engineConfigFileContents;
 assert.deepEqual(omissionConfig(),expected);assert.equal(loadConfig(4096).engineConfigFileContents,'');assert.equal(Object.hasOwn(omissionConfig(),'engineConfigFileContents'),false);
});
test('default preflight never constructs client, lists service or loads',async()=>{
 const f=fixture({execute:false});const r=await executeProbe(f.runner,f.options);
 assert.equal(r.success,true);assert.equal(r.imageRequests,0);assert.deepEqual(f.calls.map(c=>c[0]),['prepare','closure']);assert.equal(r.cleanup,null);assert.equal(r.loadAttempted,false);
});
test('accepted load records exact omission, single slot, native disabled config, and cleanup',async()=>{
 const f=fixture();const r=await executeProbe(f.runner,f.options);assert.equal(r.success,true);assert.equal(r.protocol,PROTOCOL);assert.equal(r.loadSettlementKnown,true);assert.equal(r.imageRequests,0);
 const load=f.calls.find(c=>c[0]==='load');assert.deepEqual(load[2].config,omissionConfig());assert.equal(load[2].ttl,120);assert.equal(load[2].deviceIdentifier,null);assert.equal(load[2].verbose,false);
 assert.deepEqual(f.saved.get('probe-load-admission.json').requestedLoadConfig,omissionConfig());assert.equal(f.saved.get('probe-load-readback.json').backendEnvironmentAbsenceVerified,false);
 assert.ok(f.calls.findIndex(c=>c[0]==='prepare')<f.calls.findIndex(c=>c[0]==='client'));assert.ok(f.calls.some(c=>c[0]==='cleanup'&&c[2]===true));assert.equal(f.runner.activeControllers.size,0);
});
test('foreign native model refuses load and never unloads it',async()=>{
 const f=fixture();f.runner.listed=async()=>[{identifier:'foreign'}];const r=await executeProbe(f.runner,f.options);
 assert.equal(r.success,false);assert.equal(r.loadAttempted,false);assert.ok(!f.calls.some(c=>c[0]==='load'||c[0]==='unload'));assert.equal(f.calls.find(c=>c[0]==='cleanup')[1],f.id);
});
test('foreign SDK model also refuses before load',async()=>{
 const f=fixture();f.runner.sdkListed=async()=>[{identifier:'foreign'}];const r=await executeProbe(f.runner,f.options);assert.equal(r.success,false);assert.ok(!f.calls.some(c=>c[0]==='load'));
});
test('load rejection settles and still cleans scoped identifier with sanitized diagnostic',async()=>{
 const f=fixture();f.client.llm.load=async()=>{throw Error('Permission denied system.manage sensitive-provider-details');};
 const r=await executeProbe(f.runner,f.options);assert.equal(r.success,false);assert.equal(r.loadSettlementKnown,true);assert.equal(r.diagnostic.code,'SDK_SYSTEM_MANAGE_DENIED');assert.ok(!JSON.stringify(r).includes('sensitive-provider-details'));assert.ok(f.calls.some(c=>c[0]==='cleanup'));
});
test('preflight failure never constructs SDK or touches model',async()=>{
 const f=fixture();f.runner.prepare=async()=>{throw Error('private error');};const r=await executeProbe(f.runner,f.options);assert.equal(r.success,false);assert.equal(r.loadAttempted,false);assert.equal(r.cleanup,null);assert.ok(!f.calls.some(c=>c[0]==='client'));
});
for(const [name,mutate] of [
 ['SDK vision missing',f=>f.model.getModelInfo=async()=>({path:'/models/model.gguf',vision:false})],
 ['SDK wrong path',f=>f.model.getModelInfo=async()=>({path:'/other/model.gguf',vision:true})],
 ['SDK wrong context',f=>f.model.getContextLength=async()=>8192],
 ['SDK wrong override echo',f=>f.model.getLoadConfig=async()=>({...omissionConfig(),llamaCppArgumentsOverride:{}})],
 ['SDK wrong parallel count',f=>f.model.getLoadConfig=async()=>({...omissionConfig(),maxParallelPredictions:4})],
 ['SDK nonempty config file',f=>f.model.getLoadConfig=async()=>({...omissionConfig(),engineConfigFileContents:'private'})],
 ['SDK nonempty environment',f=>f.model.getLoadConfig=async()=>({...omissionConfig(),envVars:{PRIVATE:'secret'}})],
 ['native config-file status missing',f=>{let n=0;f.runner.listed=async()=>++n===1?[]:[{identifier:f.id,parallel:1}];}],
 ['native config-file mode true',f=>{let n=0;f.runner.listed=async()=>++n===1?[]:[{identifier:f.id,parallel:1,engineConfigFileEnabled:true}];}],
 ['native parallel count wrong',f=>{let n=0;f.runner.listed=async()=>++n===1?[]:[{identifier:f.id,parallel:4,engineConfigFileEnabled:false}];}],
])test(name+' refuses admission and cleans',async()=>{const f=fixture();mutate(f);const r=await executeProbe(f.runner,f.options);assert.equal(r.success,false);assert.equal(r.loadAcceptedAndReadbacksVerified,undefined);assert.equal(r.cleanup.verified,true);assert.ok(!f.saved.has('probe-load-readback.json'));});
test('load timeout aborts and waits for rejecting settlement, then cleans',async()=>{
 const f=fixture();let aborted=false;f.client.llm.load=async(key,{signal})=>new Promise((resolve,reject)=>signal.addEventListener('abort',()=>{aborted=true;setTimeout(()=>reject(Error('abort')),1);}));
 const r=await executeProbe(f.runner,{...f.options,loadMilliseconds:2,settleMilliseconds:30});assert.equal(aborted,true);assert.equal(r.success,false);assert.equal(r.loadSettlementKnown,true);assert.equal(r.cleanup.verified,true);
});
test('unknown late-load settlement remains failure despite empty cleanup',async()=>{
 const f=fixture();f.client.llm.load=()=>new Promise(()=>{});const r=await executeProbe(f.runner,{...f.options,loadMilliseconds:2,settleMilliseconds:2});assert.equal(r.success,false);assert.equal(r.loadSettlementKnown,false);assert.equal(r.cleanup.verified,true);
});
test('explicit cancellation aborts pending load, settles and cleans',async()=>{
 const f=fixture();f.client.llm.load=async(key,{signal})=>new Promise((resolve,reject)=>{signal.addEventListener('abort',()=>reject(Error('aborted')));setTimeout(()=>{f.runner.cancelled=true;for(const c of f.runner.activeControllers)c.abort();},1);});
 const r=await executeProbe(f.runner,f.options);assert.equal(r.success,false);assert.equal(r.loadSettlementKnown,true);assert.equal(r.cleanup.verified,true);
});
test('cleanup verification failure prevents success',async()=>{
 const f=fixture();f.runner.cleanup=async()=>({verified:false,sdkUnloadSucceeded:true});const r=await executeProbe(f.runner,f.options);assert.equal(r.success,false);
});
test('cleanup exception still performs closure and sanitized result',async()=>{
 const f=fixture();f.runner.cleanup=async()=>{throw Error('private cleanup body');};const r=await executeProbe(f.runner,f.options);assert.equal(r.success,false);assert.equal(r.inputClosure.verified,true);assert.ok(!JSON.stringify(r).includes('private cleanup body'));
});
test('input closure or probe-source drift prevents success',async()=>{
 const f=fixture();f.runner.verifyClosure=async()=>({verified:false});assert.equal((await executeProbe(f.runner,f.options)).success,false);
 const g=fixture();let n=0;assert.equal((await executeProbe(g.runner,{...g.options,sourceHash:()=>String(++n)})).success,false);
});
test('receipt write failure before load prevents dispatch',async()=>{
 const f=fixture();f.runner.save=(name,value)=>name!=='probe-load-admission.json';const r=await executeProbe(f.runner,f.options);assert.equal(r.success,false);assert.equal(r.loadAttempted,false);assert.ok(!f.calls.some(c=>c[0]==='load'));
});
test('final receipt failure cannot return positive result',async()=>{
 const f=fixture();f.runner.save=(name,value)=>name!=='probe-result.json';const r=await executeProbe(f.runner,f.options);assert.equal(r.success,false);
});

test('verified scoped native fallback is accepted without calling image transport',async()=>{
 const f=fixture();f.runner.post=()=>{throw Error('forbidden image transport');};f.runner.cleanup=async(c,identifier,attempted)=>{assert.equal(identifier,f.id);assert.equal(attempted,true);return {verified:true,nativeFallbackSucceeded:true};};
 const r=await executeProbe(f.runner,f.options);assert.equal(r.success,true);assert.equal(r.imageRequests,0);
});
test('late accepted load after timeout is awaited and owned cleanup runs before return',async()=>{
 const f=fixture();let delivered=false,cleanedAfterDelivery=false;
 f.client.llm.load=(key,{signal})=>new Promise(resolve=>signal.addEventListener('abort',()=>setTimeout(()=>{delivered=true;resolve(f.model);},1)));
 f.runner.cleanup=async(c,identifier,attempted)=>{assert.equal(identifier,f.id);assert.equal(attempted,true);cleanedAfterDelivery=delivered;return {verified:true,sdkUnloadSucceeded:true};};
 const r=await executeProbe(f.runner,{...f.options,loadMilliseconds:2,settleMilliseconds:30});
 assert.equal(r.success,false);assert.equal(r.loadSettlementKnown,true);assert.equal(cleanedAfterDelivery,true);
});
