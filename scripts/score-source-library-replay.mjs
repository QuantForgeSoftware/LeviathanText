// Offline-only Source Library replay accounting. Never calls a provider or recovers references.
import {readFileSync,writeFileSync,mkdirSync,existsSync} from 'node:fs';
import {join,resolve} from 'node:path';
import {pathToFileURL} from 'node:url';
import {SCORER_SHA256,sha256,readVerifiedInputs,validateReferences,readPrivateReferences} from './reproduce-source-library.mjs';

export const OUTCOME_STATUSES=Object.freeze(['NotAttempted','InFlight','Completed','Failed','Truncated','InvalidFinishReason','Cancelled']);
const parseLines=b=>b.toString('utf8').trim().split(/\r?\n/).map(JSON.parse);
const own=(o,k)=>Object.prototype.hasOwnProperty.call(o,k);
const mean=a=>a.length?a.reduce((s,v)=>s+v,0)/a.length:null;
const ratio=(a,b)=>b?a/b:null;
function uniqueMap(rows,label){const map=new Map();for(const r of rows){if(!r||typeof r.slug!=='string'||!r.slug||map.has(r.slug))throw Error(`Invalid/duplicate ${label} slug`);map.set(r.slug,r);}return map;}
export function validateReplay(plan,ledger,pages,refs){
 const pageMap=uniqueMap(pages,'page'),refMap=uniqueMap(refs,'reference');
 if(pageMap.size!==44||refMap.size!==44||[...pageMap.keys()].some(k=>!refMap.has(k)))throw Error('Expected matching 44-page/reference inventory');
 if(!plan||plan.plannedRequests!==132||!Array.isArray(plan.slots)||plan.slots.length!==132||!Array.isArray(ledger)||ledger.length!==132)throw Error('Expected complete 132-slot plan and ledger');
 const slots=new Map(),attempts=new Map(),pairs=new Set();
 for(const s of plan.slots){
  const page=pageMap.get(s?.slug),ref=refMap.get(s?.slug);
  if(!s||!Number.isInteger(s.slot)||s.slot<0||s.slot>=132||slots.has(s.slot)||!page||!Number.isInteger(s.repetition)||s.repetition<1||s.repetition>3||s.script!==page.script||s.script!==ref.script)throw Error('Invalid plan slot identity');
  const pair=JSON.stringify([s.slug,s.repetition]);if(pairs.has(pair))throw Error('Duplicate planned page repetition');pairs.add(pair);slots.set(s.slot,s);
 }
 for(const r of ledger){
  const s=slots.get(r?.slot);if(!s||attempts.has(r.slot)||['slug','repetition','script'].some(k=>r[k]!==s[k]))throw Error('Invalid/duplicate ledger slot identity');
  if(!OUTCOME_STATUSES.includes(r.status))throw Error('Unknown ledger outcome status');
  if(own(r,'raw_text')&&typeof r.raw_text!=='string')throw Error('Invalid explicit raw text');
  if(['NotAttempted','InFlight'].includes(r.status)&&own(r,'raw_text'))throw Error('Nonfinal outcome contains final text');
  if(['Completed','Truncated','InvalidFinishReason'].includes(r.status)){
   if(typeof r.raw_text!=='string'||r.httpStatus!==200)throw Error('Terminal output lacks text/HTTP success');
   const derived=r.finish_reason==='stop'?'Completed':r.finish_reason==='length'?'Truncated':'InvalidFinishReason';
   if(r.status!==derived)throw Error('Outcome conflicts with finish reason');
  }
  attempts.set(r.slot,r);
 }
 const selected=plan.selectedSlotIds===undefined?[...slots.keys()]:plan.selectedSlotIds;
 if(!Array.isArray(selected)||selected.length===0||new Set(selected).size!==selected.length||selected.some(x=>!Number.isInteger(x)||!slots.has(x)))throw Error('Invalid selected slot scope');
 if(plan.selectedRequests!==undefined&&plan.selectedRequests!==selected.length)throw Error('Selected request count mismatch');
 if(plan.onlyScript!=null){
  if(typeof plan.onlyScript!=='string'||!plan.onlyScript)throw Error('Invalid declared script scope');
  const expected=[...slots.values()].filter(s=>s.script===plan.onlyScript).map(s=>s.slot);
  if(expected.length!==selected.length||selected.some(x=>slots.get(x).script!==plan.onlyScript))throw Error('Selected script scope mismatch: must contain every matching planned slot');
 }
 if(plan.record!==undefined&&plan.record!==23678708)throw Error('Wrong Source Library record');
 return {pageMap,refMap,slots,attempts,selected:new Set(selected)};
}
export function summarizeReplay(rows){
 const available=rows.filter(r=>r.referenceAccess!=='withheld'),text=rows.filter(r=>r.textualFinal),scorable=rows.filter(r=>r.score!==null),aligned=scorable.filter(r=>r.score.aligned),stopped=rows.filter(r=>r.status==='Completed'&&r.finishReasonCategory==='stop');
 const pageCells=new Map();for(const r of aligned){if(!pageCells.has(r.slug))pageCells.set(r.slug,[]);pageCells.get(r.slug).push(r);}
 return {planned:rows.length,pages:new Set(rows.map(r=>r.slug)).size,statusCounts:Object.fromEntries(OUTCOME_STATUSES.map(s=>[s,rows.filter(r=>r.status===s).length])),referenceAvailablePlanned:available.length,textualFinalOutputs:text.length,scorableTextualOutputs:scorable.length,alignedOutputs:aligned.length,alignmentAmongScorableOutputs:ratio(aligned.length,scorable.length),alignmentAmongReferenceAvailablePlanned:ratio(aligned.length,available.length),finishedStop:stopped.length,finishedStopAmongPlanned:ratio(stopped.length,rows.length),alignedConditionalObservationAccuracy:mean(aligned.map(r=>r.score.charAccuracy)),alignedConditionalPageMacroAccuracy:mean([...pageCells.values()].map(c=>mean(c.map(r=>r.score.charAccuracy)))),alignedConditionalObservationWindowedAccuracy:mean(aligned.map(r=>r.score.charAccuracyWindowed)),alignedConditionalPageMacroWindowedAccuracy:mean([...pageCells.values()].map(c=>mean(c.map(r=>r.score.charAccuracyWindowed))))};
}
export function evaluateReplay(plan,ledger,pages,refs,scoreAgainstReference,recovered=new Map()){
 validateReferences(refs);const v=validateReplay(plan,ledger,pages,refs),rows=[];
 for(const [slug,text]of recovered){const r=v.refMap.get(slug);if(!r||r.text_included||typeof text!=='string'||sha256(Buffer.from(text))!==r.reference_sha256)throw Error('Unvalidated private reference map');}
 for(const slot of [...v.slots.keys()].sort((a,b)=>a-b)){
  const r=v.attempts.get(slot),ref=v.refMap.get(r.slug),page=v.pageMap.get(r.slug);const text=ref.text_included?ref.reference_text:recovered.get(r.slug),access=ref.text_included?'published':recovered.has(r.slug)?'private-recovered':'withheld';
  const textualFinal=typeof r.raw_text==='string';const scored=textualFinal&&typeof text==='string'?scoreAgainstReference(text,r.raw_text,r.script==='chinese'?'cjk':r.script):null;
  // Deliberate allowlist: neither reference nor model text/error strings leave this function.
  const score=scored?Object.fromEntries(['aligned','cer','charAccuracy','charAccuracyWindowed','refLen'].map(k=>[k,scored[k]])):null;
  rows.push({slot,slug:r.slug,repetition:r.repetition,script:r.script,status:r.status,selected:v.selected.has(slot),sourceClass:page.page_class.source_class,canonical:ref.non_canonical===false,referenceAccess:access,textualFinal,rawTextSha256:textualFinal?sha256(Buffer.from(r.raw_text)):null,finishReasonCategory:r.finish_reason==='stop'?'stop':r.finish_reason==='length'?'length':r.finish_reason==null?'missing':'other',score});
 }
 const groups=rs=>({all:summarizeReplay(rs),greek:summarizeReplay(rs.filter(r=>r.script==='greek')),greekCanonical:summarizeReplay(rs.filter(r=>r.script==='greek'&&r.canonical)),greekNoncanonical:summarizeReplay(rs.filter(r=>r.script==='greek'&&!r.canonical)),greekManuscript:summarizeReplay(rs.filter(r=>r.script==='greek'&&r.sourceClass==='manuscript')),greekPrint:summarizeReplay(rs.filter(r=>r.script==='greek'&&r.sourceClass==='print'))});
 return {rows,summary:{protocol:'SOURCE-LIBRARY-OFFLINE-REPLAY-SCORE-1',record:23678708,global:groups(rows),selected:groups(rows.filter(r=>r.selected)),limitations:['Conditional normalized reference-passage accuracy; not strict diplomatic/full-page CER.','The two Greek manuscript pages are one 1555 Iliad witness; eleven other Greek pages are printed.','Outcome statuses, including failures/truncation/cancellation/unattempted slots, remain in planned denominators.','Source raw outputs remain in the original ledger/receipts; this output contains no raw/reference text.']}};
}
export async function scoreReplay(original,scorer,planPath,ledgerPath,out,privatePath=null,privateSha=null){
 const scorerBytes=readFileSync(scorer);if(sha256(scorerBytes)!==SCORER_SHA256)throw Error('Unpinned scorer; refusing executable import');
 const verified=readVerifiedInputs(original),pages=parseLines(verified.get('v0.3__pages.jsonl')),refs=parseLines(verified.get('v0.3__references.jsonl'));validateReferences(refs);
 if(!privatePath&&privateSha)throw Error('Private overlay path required');const recovered=privatePath?readPrivateReferences(refs,privatePath,privateSha):new Map();
 const planBytes=readFileSync(planPath),ledgerBytes=readFileSync(ledgerPath),plan=JSON.parse(planBytes),ledger=JSON.parse(ledgerBytes);validateReplay(plan,ledger,pages,refs);
 if(existsSync(out))throw Error('Output already exists; choose a fresh directory');
 const {scoreAgainstReference}=await import(pathToFileURL(resolve(scorer)).href);const result=evaluateReplay(plan,ledger,pages,refs,scoreAgainstReference,recovered);
 result.summary.inputs={planSha256:sha256(planBytes),ledgerSha256:sha256(ledgerBytes),scorerSha256:SCORER_SHA256,privateOverlaySha256:privatePath?privateSha:null,pagesSha256:sha256(verified.get('v0.3__pages.jsonl')),referencesSha256:sha256(verified.get('v0.3__references.jsonl'))};
 mkdirSync(out,{recursive:false});writeFileSync(join(out,'scored.jsonl'),result.rows.map(r=>JSON.stringify(r)).join('\n')+'\n');writeFileSync(join(out,'summary.json'),JSON.stringify(result.summary,null,2)+'\n');return result.summary;
}
if(process.argv[1]&&import.meta.url===pathToFileURL(resolve(process.argv[1])).href){if(![7,9].includes(process.argv.length))throw Error('Usage: node scripts/score-source-library-replay.mjs ORIGINAL_DIR PINNED_METRICS_MJS PLAN_JSON LEDGER_JSON FRESH_OUTPUT_DIR [PRIVATE_OVERLAY_JSON SHA256]');const result=await scoreReplay(...process.argv.slice(2));console.log(JSON.stringify({global:result.global.all,selected:result.selected.all},null,2));}
