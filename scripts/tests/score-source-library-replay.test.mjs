import test from 'node:test';import assert from 'node:assert/strict';
import {mkdtempSync,writeFileSync,rmSync,existsSync} from 'node:fs';import {tmpdir} from 'node:os';import {join} from 'node:path';
import {evaluateReplay,validateReplay,scoreReplay} from '../score-source-library-replay.mjs';import {sha256} from '../reproduce-source-library.mjs';
function fixture(){
 const pages=Array.from({length:44},(_,i)=>({slug:`page-${i}`,script:i<13?'greek':'latin',page_class:{source_class:i<2?'manuscript':'print'}}));
 const refs=pages.map((p,i)=>({slug:p.slug,script:p.script,text_included:true,reference_text:'generated reference',reference_sha256:sha256(Buffer.from('generated reference')),non_canonical:i!==0}));
 const slots=Array.from({length:132},(_,slot)=>({slot,slug:pages[slot%44].slug,script:pages[slot%44].script,repetition:Math.floor(slot/44)+1,status:'NotAttempted'}));
 return {pages,refs,plan:{plannedRequests:132,slots},ledger:structuredClone(slots)};
}
function terminal(f,slot,status='Completed',raw='generated output'){f.ledger[slot]={...f.ledger[slot],status,httpStatus:200,finish_reason:status==='Truncated'?'length':status==='InvalidFinishReason'?'other':'stop',raw_text:raw};}
const scorer=(reference,raw,script)=>({aligned:raw!=='unaligned'&&raw!=='',charAccuracy:raw==='partial'?0.5:1,charAccuracyWindowed:raw==='partial'?0.4:0.9,cer:raw==='partial'?0.5:0,refLen:reference.length});
const evaluate=f=>evaluateReplay(f.plan,f.ledger,f.pages,f.refs,scorer);
test('all132 outcomes remain planned with39Greek slots and correct source/canonical groups',()=>{
 const f=fixture(),r=evaluate(f);assert.equal(r.summary.global.all.planned,132);assert.equal(r.summary.global.greek.planned,39);assert.equal(r.summary.global.greek.pages,13);assert.equal(r.summary.global.greekCanonical.planned,3);assert.equal(r.summary.global.greekNoncanonical.planned,36);assert.equal(r.summary.global.greekManuscript.planned,6);assert.equal(r.summary.global.greekPrint.planned,33);assert.equal(r.summary.global.all.scorableTextualOutputs,0);assert.equal(r.summary.global.all.alignmentAmongScorableOutputs,null);assert.equal(r.summary.global.all.alignmentAmongReferenceAvailablePlanned,0);
});
test('failure, cancellation, truncation and missingtext are not dropped or invented',()=>{
 const f=fixture();terminal(f,0);terminal(f,1,'Truncated','partial');f.ledger[2].status='Failed';f.ledger[3].status='Cancelled';f.ledger[4].status='InFlight';
 const r=evaluate(f),s=r.summary.global.all;assert.equal(s.planned,132);assert.equal(s.scorableTextualOutputs,2);assert.equal(s.alignedOutputs,2);assert.equal(s.alignmentAmongScorableOutputs,1);assert.equal(s.alignmentAmongReferenceAvailablePlanned,2/132);assert.equal(s.finishedStop,1);assert.equal(s.finishedStopAmongPlanned,1/132);assert.equal(s.statusCounts.Failed,1);assert.equal(s.statusCounts.Cancelled,1);assert.equal(s.statusCounts.Truncated,1);assert.equal(s.statusCounts.InFlight,1);assert.equal(s.alignedConditionalObservationAccuracy,0.75);assert.equal(r.rows[2].score,null);assert.equal(r.rows[2].rawTextSha256,null);
});
test('explicit failed finaltext is scored without promoting it to finishedstop',()=>{
 const f=fixture();f.ledger[0]={...f.ledger[0],status:'Failed',raw_text:'partial'};const r=evaluate(f);assert.equal(r.summary.global.all.scorableTextualOutputs,1);assert.equal(r.summary.global.all.finishedStop,0);assert.equal(r.rows[0].status,'Failed');assert.equal(r.rows[0].score.charAccuracy,0.5);
});
test('unaligned explicit emptyfinal and nonemptyfinal count as outputs not conditionalaccuracy',()=>{
 const f=fixture();terminal(f,0,'Completed','');terminal(f,1,'Completed','unaligned');const r=evaluate(f),s=r.summary.global.all;assert.equal(s.scorableTextualOutputs,2);assert.equal(s.alignedOutputs,0);assert.equal(s.alignedConditionalObservationAccuracy,null);assert.equal(s.alignmentAmongScorableOutputs,0);assert.equal(s.finishedStop,2);assert.equal(r.rows[0].rawTextSha256,sha256(Buffer.from('')));
});
test('withheld references stay unscored while textualoutputs remain visibleincoverage',()=>{
 const f=fixture();f.refs[0]={...f.refs[0],text_included:false,reference_text:null};terminal(f,0);terminal(f,1);const r=evaluate(f),s=r.summary.global.all;assert.equal(s.referenceAvailablePlanned,129);assert.equal(s.textualFinalOutputs,2);assert.equal(s.scorableTextualOutputs,1);assert.equal(s.alignmentAmongReferenceAvailablePlanned,1/129);assert.equal(r.rows[0].referenceAccess,'withheld');assert.equal(r.rows[0].score,null);
});
test('selectedGreek39 retains global132rows and separate denominators',()=>{
 const f=fixture();f.plan.selectedSlotIds=f.plan.slots.filter(s=>s.script==='greek').map(s=>s.slot);terminal(f,0);terminal(f,13);const r=evaluate(f);assert.equal(r.rows.length,132);assert.equal(r.summary.global.all.planned,132);assert.equal(r.summary.selected.all.planned,39);assert.equal(r.summary.selected.all.pages,13);assert.equal(r.summary.global.all.finishedStop,2);assert.equal(r.summary.selected.all.finishedStop,1);assert.equal(r.summary.selected.all.finishedStopAmongPlanned,1/39);assert.equal(r.rows[13].selected,false);
});
test('duplicate/missing/mismatchedslots refuse rather than silentlyfilter',()=>{
 for(const mutate of [f=>f.ledger.pop(),f=>f.ledger[1]={...f.ledger[0]},f=>f.ledger[0].slug='unknown',f=>f.ledger[0].repetition=2,f=>f.ledger[0].script='latin',f=>f.plan.slots[1]={...f.plan.slots[0]},f=>f.plan.plannedRequests=131,f=>f.plan.slots[44].repetition=1]){const f=fixture();mutate(f);assert.throws(()=>evaluate(f),/Expected|identity|Duplicate/);}
});
test('unknownstatuses and inconsistentterminalstate refuse',()=>{
 for(const mutate of [f=>f.ledger[0].status='mysterious',f=>terminal(f,0,'Completed'),f=>terminal(f,0,'Truncated')]){
  const f=fixture();mutate(f);if(f.ledger[0].status==='Completed')f.ledger[0].finish_reason='length';if(f.ledger[0].status==='Truncated')delete f.ledger[0].raw_text;assert.throws(()=>evaluate(f),/Unknown|conflicts|lacks/);
 }
});
test('nonfinaltext and nonstringtext refuse',()=>{
 for(const value of ['unexpected',null,{}]){const f=fixture();f.ledger[0].raw_text=value;assert.throws(()=>evaluate(f),/Nonfinal|Invalid explicit/);}
});
test('selectionduplicates unknownorzero scope refuse',()=>{
 for(const ids of [[],[0,0],[132],['0']]){const f=fixture();f.plan.selectedSlotIds=ids;assert.throws(()=>evaluate(f),/selected slot/);}
});
test('private recovered map validates hash and never leaks reference/raw/errors',()=>{
 const f=fixture(),secret='GENERATED_PRIVATE_TEXT';f.refs[0]={...f.refs[0],text_included:false,reference_text:null,reference_sha256:sha256(Buffer.from(secret))};terminal(f,0,'Completed','GENERATED_RAW_TEXT');f.ledger[0].error='GENERATED_ERROR_TEXT';const r=evaluateReplay(f.plan,f.ledger,f.pages,f.refs,scorer,new Map([[f.refs[0].slug,secret]]));assert.equal(r.rows[0].referenceAccess,'private-recovered');const wire=JSON.stringify(r);for(const s of [secret,'GENERATED_RAW_TEXT','GENERATED_ERROR_TEXT','reference_text','raw_text'])assert.equal(wire.includes(s),false);assert.throws(()=>evaluateReplay(f.plan,f.ledger,f.pages,f.refs,scorer,new Map([[f.refs[0].slug,'wrong']])),/Unvalidated/);
});
test('script/page/referenceidentity and duplicateinventories refuse',()=>{
 const f=fixture();f.refs[0].script='latin';assert.throws(()=>evaluate(f),/identity/);const g=fixture();g.pages[1]={...g.pages[0]};assert.throws(()=>evaluate(g),/duplicate/);
});
test('scorer executable is hashpinned before any import or output',async t=>{
 const dir=mkdtempSync(join(tmpdir(),'lt-replay-score-'));t.after(()=>rmSync(dir,{recursive:true,force:true}));const marker=join(dir,'executed'),path=join(dir,'bad.mjs');writeFileSync(path,`import{writeFileSync}from'node:fs';writeFileSync(${JSON.stringify(marker)},'bad');`);await assert.rejects(scoreReplay(dir,path,'missing-plan','missing-ledger',join(dir,'output')),/Unpinned scorer/);assert.equal(existsSync(marker),false);assert.equal(existsSync(join(dir,'output')),false);
});
test('declared selected count/script and record cannot contradict validated scope',()=>{
 for(const mutate of [f=>f.plan.selectedRequests=39,f=>f.plan.onlyScript='greek',f=>f.plan.record=123]){const f=fixture();mutate(f);assert.throws(()=>evaluate(f),/mismatch|Wrong/);}
 const f=fixture();f.plan.selectedSlotIds=f.plan.slots.filter(s=>s.script==='greek').map(s=>s.slot);f.plan.selectedRequests=39;f.plan.onlyScript='greek';f.plan.record=23678708;assert.equal(evaluate(f).summary.selected.all.planned,39);
});
test('declaredscript is exhaustive and cannot select only successful or convenient slots',()=>{
 const f=fixture();f.plan.onlyScript='greek';f.plan.selectedSlotIds=[0];f.plan.selectedRequests=1;assert.throws(()=>evaluate(f),/every matching planned slot/);
 const g=fixture();g.plan.onlyScript='greek';g.plan.selectedSlotIds=g.plan.slots.filter(s=>s.script==='greek').map(s=>s.slot);g.plan.selectedRequests=39;assert.equal(evaluate(g).summary.selected.all.planned,39);
});
test('explicitnull script is unscoped; invalidempty declarations refuse',()=>{
 const f=fixture();f.plan.onlyScript=null;assert.equal(evaluate(f).summary.selected.all.planned,132);
 for(const onlyScript of ['',42]){const g=fixture();g.plan.onlyScript=onlyScript;assert.throws(()=>evaluate(g),/Invalid declared script/);}
});
