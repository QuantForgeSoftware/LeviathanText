// Offline SL-MSS-PROMPT-1. No provider, model, pixel decoding or training calls.
import {readFileSync,writeFileSync,mkdirSync,existsSync} from 'node:fs';
import {join,resolve} from 'node:path';
import {pathToFileURL} from 'node:url';
import {SCORER_SHA256,sha256,readVerifiedInputs} from './reproduce-source-library.mjs';
const helper=new URL('./score-source-library-framing.mjs',import.meta.url);
if(sha256(readFileSync(helper))!=='fcc358e4c9cd548e09cbccf87541c0c1284ddaaec91681ea56e1be1443ff1961')throw Error('Frozen framing scorer changed');
const framing=await import(helper.href);
export const ORIGINAL='Transcribe ALL text visible in this image using the appropriate Unicode script. Output ONLY the raw text. No commentary, no translation, no labels, no markdown.';
export const PROMPTS=Object.freeze({original:ORIGINAL,candidate:ORIGINAL+'\nIf no text is visible, return an empty string.'});
const hex=s=>typeof s==='string'&&/^[a-f0-9]{64}$/.test(s);
export function expectedSlots(manifest){return manifest.stimuli.flatMap((s,i)=>(i%2?['candidate','original']:['original','candidate']).map(arm=>({...s,arm}))).map((s,slot)=>({slot,stimulusId:s.id,slug:s.id,sourceSlug:s.sourceSlug,condition:s.condition,role:s.role,blankFamily:s.blankFamily,mime:s.mime,arm:s.arm,promptSha256:sha256(Buffer.from(PROMPTS[s.arm])),stage:'prompt-control',repetition:1}));}
export function validatePromptLedger(manifest,plan,ledger){
 if(plan?.protocol!=='SL-MSS-PROMPT-1'||plan.stage!=='prompt-control'||plan.plannedRequests!==24||plan.maximumCampaignRequests!==24||typeof plan.identifier!=='string'||!plan.identifier||!Array.isArray(plan.slots)||plan.slots.length!==24||!Array.isArray(ledger)||ledger.length!==24)throw Error('Expected exact24promptcontrol plan/ledger');
 if(Object.keys(plan.prompts??{}).sort().join(',')!=='candidate,original'||Object.keys(plan.promptSha256??{}).sort().join(',')!=='candidate,original')throw Error('Exact two prompt arms required');
 for(const arm of ['original','candidate'])if(plan.prompts[arm]!==PROMPTS[arm]||plan.promptSha256[arm]!==sha256(Buffer.from(PROMPTS[arm])))throw Error('Registered prompt mismatch');
 for(const [k,v] of Object.entries({contextLength:32768,gpu:'max',temperature:0,topP:1,seed:42,maxOutputTokens:16000,requestDeadlineSeconds:240}))if(plan[k]!==v)throw Error('Registered decoding/context mismatch');
 const expected=expectedSlots(manifest),seen=new Set();
 for(let i=0;i<24;i++){
  const p=plan.slots[i],r=ledger[i],e=expected[i];
  for(const k of Object.keys(e))if(p?.[k]!==e[k]||r?.[k]!==e[k])throw Error('Prompt slot order/identity mismatch');
  if(r.modelIdentifier!==plan.identifier||p.modelIdentifier!==plan.identifier||seen.has(r.slot))throw Error('Serving identity/duplicate mismatch');seen.add(r.slot);
 }
 return expected;
}
export function evaluatePromptControl(manifest,refs,plan,ledger,originalRefs,originalPages,metric){
 framing.validateFramingReferences(manifest,refs,originalRefs,originalPages);validatePromptLedger(manifest,plan,ledger);
 const arms={};
 for(const arm of ['original','candidate']){
  const armRows=manifest.stimuli.map((s,slot)=>({...ledger.find(r=>r.arm===arm&&r.stimulusId===s.id),slot,stage:'screen'}));
  const armPlan={protocol:'SL-MSS-FRAME-1',stage:'screen',plannedRequests:12,slots:armRows};
  const guardCounts=[];
  const recordingMetric=(ref,text,script)=>{const result=metric(ref,text,script),n=result?.guard?.refWords,e=Math.round(result?.guard?.value*n);if(!Number.isSafeInteger(n)||n<=0||!Number.isSafeInteger(e)||e<0||e>n||Math.abs(e-result.guard.value*n)>1e-7)throw Error('Invalid integer word-guard counts');guardCounts.push({refWords:n,guardErrors:e});return result;};
  const projected=framing.evaluateFraming(manifest,refs,armPlan,armRows,originalRefs,originalPages,recordingMetric);
  arms[arm]={plannedRequests:12,normalStops:projected.normalStops,emptyBlanks:projected.emptyBlanks,statusCounts:projected.statusCounts,rows:projected.rows};
  let j=0;for(const row of arms[arm].rows)if(row.score)Object.assign(row.score,guardCounts[j++]);
 }
 const comparisons=manifest.stimuli.map((s,i)=>{
  const original=arms.original.rows[i],candidate=arms.candidate.rows[i];let passed=false,windowErrorDelta=null,wordGuardDelta=null;
  if(s.role==='blank')passed=candidate.blankResult==='empty';
  else if(original.score&&candidate.score){
   const o=original.score,c=candidate.score;if(o.windowUnits!==c.windowUnits)throw Error('Reference normalization mismatch');
   windowErrorDelta=c.windowedCer-o.windowedCer;wordGuardDelta=c.wordGuard-o.wordGuard;
   if(o.refWords!==c.refWords)throw Error('Word guard normalization mismatch');
   const guardPreserved=100*(c.guardErrors-o.guardErrors)<=o.refWords;
   const characterPreserved=100*(c.windowErrors-o.windowErrors)<=o.windowUnits;
   const alignmentPreserved=s.role==='print'?(o.aligned&&c.aligned):(!o.aligned||c.aligned);
   passed=guardPreserved&&characterPreserved&&alignmentPreserved;
  }
  return {stimulusId:s.id,sourceSlug:s.sourceSlug,condition:s.condition,role:s.role,original,candidate,windowErrorDelta,wordGuardDelta,passed};
 });
 const normalStops=arms.original.normalStops+arms.candidate.normalStops;
 return {protocol:'SL-MSS-PROMPT-1-SCORE-1',plannedRequests:24,observedRequests:ledger.length,normalStops,blankContractPassed:arms.candidate.emptyBlanks===4,naturalRegressionPassed:comparisons.filter(r=>r.role!=='blank').every(r=>r.passed),numericalPassed:normalStops===24&&comparisons.every(r=>r.passed),originalEmptyBlanks:arms.original.emptyBlanks,candidateEmptyBlanks:arms.candidate.emptyBlanks,comparisons,arms,manuscriptQualityAccepted:false,limits:['One request per condition/arm; no repeatability or new-witness confirmation.','Narrow blank-output contract; manuscript quality and scholarly acceptance remain separate.','No automatic commentary stripping; missing final output is never empty.']};
}
export function validateRuntime(proof,manifest,plan,ledger,bindings){
 if(proof?.protocol!=='SL-MSS-PROMPT-RUNTIME-1'||proof.complete!==true||!Array.isArray(proof.records)||proof.records.length!==24||!Array.isArray(proof.rawLogs)||!proof.rawLogs.length)throw Error('Incomplete24runtime evidence');
 for(const k of ['cohortSha256','planSha256','ledgerSha256'])if(!hex(proof[k])||proof[k]!==bindings[k])throw Error('Runtime input binding mismatch');
 const seen=new Set();for(const r of proof.records){const row=ledger[r?.slot];if(!Number.isInteger(r?.slot)||r.slot<0||r.slot>=24||seen.has(r.slot)||!row)throw Error('Runtime slot mismatch');seen.add(r.slot);
  const s=manifest.stimuli.find(s=>s.id===row.stimulusId);
  if(r.stimulusId!==row.stimulusId||r.arm!==row.arm||r.modelIdentifier!==plan.identifier||r.modelIdentifier!==row.modelIdentifier||!hex(r.imageSha256)||r.imageSha256!==s.sha256||r.imageSha256!==row.imageSha256||!hex(r.requestSha256)||r.requestSha256!==row.requestSha256)throw Error('Runtime stimulus/request/model mismatch');
  if(!Array.isArray(r.grid)||r.grid.length!==2||r.grid.some(v=>!Number.isSafeInteger(v)||v<=0)||!Number.isSafeInteger(r.imageTokens)||r.imageTokens!==r.grid[0]*r.grid[1]||r.preprocessedEntries!==1||r.bitmapEntries!==1)throw Error('Runtime image grid mismatch');
 }
 for(const log of proof.rawLogs)if(typeof log.path!=='string'||!hex(log.sha256)||sha256(readFileSync(log.path))!==log.sha256)throw Error('Runtime raw log drift');return true;
}
export async function scorePromptControl(originalDir,metricPath,manifestPath,refsPath,planPath,ledgerPath,out,runtimePath=null,runtimeSha=null){
 const metricBytes=readFileSync(metricPath);if(sha256(metricBytes)!==SCORER_SHA256)throw Error('Unpinned external metric');
 const verified=readVerifiedInputs(originalDir),jsonl=b=>b.toString().trim().split(/\r?\n/).map(JSON.parse),originalRefs=jsonl(verified.get('v0.3__references.jsonl')),originalPages=jsonl(verified.get('v0.3__pages.jsonl'));
 const paths={cohort:manifestPath,references:refsPath,plan:planPath,ledger:ledgerPath};const bytes=Object.fromEntries(Object.entries(paths).map(([k,p])=>[k,readFileSync(p)]));const obj=Object.fromEntries(Object.entries(bytes).map(([k,b])=>[k,JSON.parse(b)]));
 framing.validateFramingReferences(obj.cohort,obj.references,originalRefs,originalPages);validatePromptLedger(obj.cohort,obj.plan,obj.ledger);if(obj.plan.cohortSha256!==sha256(bytes.cohort))throw Error('Plan/cohort binding mismatch');
 if(existsSync(out))throw Error('Fresh output directory required');
 const {scoreAgainstReference}=await import(pathToFileURL(resolve(metricPath)).href);
 const report=evaluatePromptControl(obj.cohort,obj.references,obj.plan,obj.ledger,originalRefs,originalPages,scoreAgainstReference);
 report.inputs=Object.fromEntries(Object.entries(bytes).map(([k,b])=>[k+'Sha256',sha256(b)]));report.inputs.metricSha256=SCORER_SHA256;report.inputs.scorerSourceSha256=sha256(readFileSync(new URL(import.meta.url)));
 if(runtimeSha&&!runtimePath)throw Error('Runtime path required');
 report.runtimeVerified=false;
 if(runtimePath){const rb=readFileSync(runtimePath);if(!hex(runtimeSha)||sha256(rb)!==runtimeSha)throw Error('Runtime pin mismatch');report.runtimeVerified=validateRuntime(JSON.parse(rb),obj.cohort,obj.plan,obj.ledger,{cohortSha256:report.inputs.cohortSha256,planSha256:report.inputs.planSha256,ledgerSha256:report.inputs.ledgerSha256});report.inputs.runtimeSha256=runtimeSha;}
 report.passed=report.numericalPassed&&report.runtimeVerified;
 mkdirSync(out,{recursive:false});writeFileSync(join(out,'score-report.json'),JSON.stringify(report,null,2)+'\n');return report;
}
if(process.argv[1]&&import.meta.url===pathToFileURL(resolve(process.argv[1])).href){
 if(![9,12].includes(process.argv.length)||(process.argv.length===12&&process.argv[9]!=='--runtime-evidence'))throw Error('Usage: node score-source-library-prompt-control.mjs ORIGINAL_DIR METRICS COHORT REFS PLAN LEDGER FRESH_OUT [--runtime-evidence PATH SHA]');
 const args=process.argv.slice(2,9);if(process.argv.length===12)args.push(process.argv[10],process.argv[11]);const r=await scorePromptControl(...args);console.log(JSON.stringify({plannedRequests:r.plannedRequests,normalStops:r.normalStops,candidateEmptyBlanks:r.candidateEmptyBlanks,naturalRegressionPassed:r.naturalRegressionPassed,numericalPassed:r.numericalPassed,runtimeVerified:r.runtimeVerified,passed:r.passed}));
}
