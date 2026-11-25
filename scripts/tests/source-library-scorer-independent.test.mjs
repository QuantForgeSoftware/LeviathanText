// Generated inventories only: no reference files, providers, models or actual scoring.
import test from 'node:test';
import assert from 'node:assert/strict';
import {validateReplay} from '../score-source-library-replay.mjs';
function fixture(){
 const pages=Array.from({length:44},(_,i)=>({slug:`generated-${i}`,script:i<13?'greek':'latin'}));
 const refs=pages.map(p=>({slug:p.slug,script:p.script}));
 const slots=Array.from({length:132},(_,slot)=>({slot,slug:pages[slot%44].slug,script:pages[slot%44].script,repetition:Math.floor(slot/44)+1,status:'NotAttempted'}));
 return {pages,refs,plan:{plannedRequests:132,slots,onlyScript:'greek',selectedSlotIds:[0],selectedRequests:1},ledger:structuredClone(slots)};
}
test('declared Greek scope cannot cherry-pick one of39 planned Greek observations',()=>{
 const f=fixture();
 assert.throws(()=>validateReplay(f.plan,f.ledger,f.pages,f.refs),/scope|selection|Greek|script/i);
});
test('explicit null script from the unscoped runner means all132 observations',()=>{
 const f=fixture();f.plan.onlyScript=null;f.plan.selectedSlotIds=f.plan.slots.map(s=>s.slot);f.plan.selectedRequests=132;
 assert.equal(validateReplay(f.plan,f.ledger,f.pages,f.refs).selected.size,132);
});
