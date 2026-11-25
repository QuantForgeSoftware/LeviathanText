// Offline-only SL-MSS-FRAME-1 scoring. Never invokes models/providers or reads images.
import {readFileSync,writeFileSync,mkdirSync,existsSync} from 'node:fs';
import {join,resolve} from 'node:path';import {pathToFileURL} from 'node:url';
import {SCORER_SHA256,sha256,readVerifiedInputs,validateReferences} from './reproduce-source-library.mjs';
const NATURAL=Object.freeze(['greek-iliad-1','greek-iliad-13-idomeneus','greek-hero-pneumatica-178','greek-simplicius-in-phys-150']);
const STATUSES=Object.freeze(['NotAttempted','InFlight','Completed','Failed','Truncated','InvalidFinishReason','Cancelled']);
const own=(o,k)=>Object.prototype.hasOwnProperty.call(o,k);
const jsonl=b=>b.toString('utf8').trim().split(/\r?\n/).map(JSON.parse);
export const isAsciiEmpty=s=>typeof s==='string'&&s.replace(/^[\x09-\x0d\x20]+|[\x09-\x0d\x20]+$/g,'')==='';
function index(rows,key,label){const m=new Map();for(const r of rows){if(!r||typeof r[key]!=='string'||!r[key]||m.has(r[key]))throw Error(`Invalid/duplicate ${label} identity`);m.set(r[key],r);}return m;}
export function validateFramingReferences(manifest,referenceFile,originalRefs,originalPages){
 validateReferences(originalRefs);const originals=index(originalRefs,'slug','original reference'),pages=index(originalPages,'slug','original page');
 const refs=referenceFile?.references;if(referenceFile?.protocol!=='SL-MSS-FRAME-1-REFERENCES'||!Array.isArray(refs)||refs.length!==6)throw Error('Expected four natural references and two blank declarations');
 const mapped=new Map();for(const r of refs){const id=r.sourceSlug;if(typeof id!=='string'||mapped.has(id))throw Error('Duplicate/missing framing reference identity');
  if(NATURAL.includes(id)){
   const o=originals.get(id);if(!o?.text_included||typeof r.reference_text!=='string'||r.referenceSha256!==o.reference_sha256||sha256(Buffer.from(r.reference_text))!==o.reference_sha256||r.reference_text!==o.reference_text||r.expectedEmpty!==false||r.sourceUrl!==o.source_url)throw Error('Framing reference differs from pinned public reference');
  }else if(!['blank-uniform','blank-textured'].includes(id)||r.expectedEmpty!==true||(own(r,'reference_text')&&r.reference_text!==null))throw Error('Invalid blank reference declaration');
  mapped.set(id,r);
 }
 if([...NATURAL,'blank-uniform','blank-textured'].some(id=>!mapped.has(id)))throw Error('Missing framing reference identity');
 if(manifest?.protocol!=='SL-MSS-FRAME-1'||!Array.isArray(manifest.stimuli)||manifest.stimuli.length!==12)throw Error('Expected fixed12 framing stimuli');
 const stimuli=index(manifest.stimuli,'id','stimulus'),pairs=new Map();
 for(const s of manifest.stimuli){
  if(!mapped.has(s.sourceSlug)||!['full','roi'].includes(s.condition)||!['naturalMSS','print','blank'].includes(s.role)||!['image/png','image/jpeg'].includes(s.mime))throw Error('Invalid stimulus identity/role');
  const expectedBlank=s.sourceSlug.startsWith('blank-');if(s.expectedEmpty!==expectedBlank||(s.role==='blank')!==expectedBlank)throw Error('Blank identity/role mismatch');
  if(expectedBlank){if(s.blankFamily!==s.sourceSlug.slice(6))throw Error('Blank family mismatch');}
  else{const p=pages.get(s.sourceSlug);if(p?.script!=='greek'||s.role!==(p.page_class.source_class==='manuscript'?'naturalMSS':'print')||s.blankFamily!==null||s.referenceSha256!==originals.get(s.sourceSlug).reference_sha256)throw Error('Natural stimulus source/reference mismatch');}
  if(!pairs.has(s.sourceSlug))pairs.set(s.sourceSlug,new Map());const pair=pairs.get(s.sourceSlug);if(pair.has(s.condition))throw Error('Duplicate framing condition');pair.set(s.condition,s);
 }
 if(pairs.size!==6||[...pairs.values()].some(p=>p.size!==2))throw Error('Expected six full/ROI pairs');return {mapped,stimuli,pairs};
}
export function validateFramingLedger(manifest,plan,ledger){
 if(!plan||plan.protocol!=='SL-MSS-FRAME-1'||plan.stage!=='screen'||plan.plannedRequests!==12||!Array.isArray(plan.slots)||plan.slots.length!==12||!Array.isArray(ledger)||ledger.length!==12)throw Error('Expected complete12 screen plan/ledger');
 const slots=new Map(),attempts=new Map();
 for(let i=0;i<12;i++){
  const s=manifest.stimuli[i],p=plan.slots[i];if(p?.slot!==i||p.stimulusId!==s.id||p.stage!=='screen'||p.repetition!==1||['sourceSlug','condition','role','blankFamily','mime'].some(k=>p[k]!==s[k])||(p.slug!==undefined&&p.slug!==s.id))throw Error('Screen plan order/identity mismatch');slots.set(i,p);
 }
 for(const r of ledger){const p=slots.get(r?.slot);if(!p||attempts.has(r.slot)||['stimulusId','sourceSlug','condition','role','blankFamily','mime','stage','repetition'].some(k=>r[k]!==p[k])||(r.slug!==undefined&&r.slug!==r.stimulusId))throw Error('Screen ledger identity mismatch');
  if(!STATUSES.includes(r.status))throw Error('Unknown screen outcome status');if(own(r,'raw_text')&&typeof r.raw_text!=='string')throw Error('Invalid explicit output text');
  if(['NotAttempted','InFlight'].includes(r.status)&&own(r,'raw_text'))throw Error('Nonfinal screen output contains text');
  if(['Completed','Truncated','InvalidFinishReason'].includes(r.status)){
   if(typeof r.raw_text!=='string'||r.httpStatus!==200)throw Error('Terminal screen output lacks text/HTTP success');
   const expected=r.finish_reason==='stop'?'Completed':r.finish_reason==='length'?'Truncated':'InvalidFinishReason';if(expected!==r.status)throw Error('Screen status/finish reason mismatch');
  }attempts.set(r.slot,r);
 }return attempts;
}
function numericScore(s){
 if(s?.guard?.type!=='word'||!Number.isFinite(s.guard.value)||typeof s.aligned!=='boolean'||!Number.isFinite(s.windowedCer)||!Number.isSafeInteger(s.windowUnits)||s.windowUnits<=0||s.windowedCer<0||s.windowedCer>1)throw Error('Invalid pinned Greek score result');
 const errors=Math.round(s.windowedCer*s.windowUnits);if(Math.abs(errors-s.windowedCer*s.windowUnits)>1e-7)throw Error('Nonintegral windowed error count');
 return {aligned:s.aligned,wordGuard:s.guard.value,cer:s.cer,charAccuracy:s.charAccuracy,charAccuracyWindowed:s.charAccuracyWindowed,windowedCer:s.windowedCer,windowUnits:s.windowUnits,windowErrors:errors};
}
export function evaluateFraming(manifest,referenceFile,plan,ledger,originalRefs,originalPages,scoreAgainstReference){
 const v=validateFramingReferences(manifest,referenceFile,originalRefs,originalPages),attempts=validateFramingLedger(manifest,plan,ledger),rows=[];
 for(let slot=0;slot<12;slot++){
  const r=attempts.get(slot),s=manifest.stimuli[slot],hasText=typeof r.raw_text==='string',ref=v.mapped.get(s.sourceSlug);
  const score=s.role!=='blank'&&hasText?numericScore(scoreAgainstReference(ref.reference_text,r.raw_text,'greek')):null;
  rows.push({slot,stimulusId:s.id,sourceSlug:s.sourceSlug,condition:s.condition,role:s.role,blankFamily:s.blankFamily,mime:s.mime,stage:'screen',repetition:1,status:r.status,normalStop:r.status==='Completed'&&r.httpStatus===200&&r.finish_reason==='stop',textualFinal:hasText,rawTextSha256:hasText?sha256(Buffer.from(r.raw_text)):null,blankResult:s.role==='blank'?(hasText?(isAsciiEmpty(r.raw_text)?'empty':'nonempty'):'no-final-output'):null,score});
 }
 const pairs=[...v.pairs.keys()].map(sourceSlug=>{const full=rows.find(r=>r.sourceSlug===sourceSlug&&r.condition==='full'),roi=rows.find(r=>r.sourceSlug===sourceSlug&&r.condition==='roi');const role=full.role;let passed=false,windowCerDecrease=null;
  if(role==='blank')passed=full.blankResult==='empty'&&roi.blankResult==='empty';
  else if(full.score&&roi.score){if(full.score.windowUnits!==roi.score.windowUnits)throw Error('Matched reference normalization mismatch');windowCerDecrease=full.score.windowedCer-roi.score.windowedCer;const n=full.score.windowUnits;
   passed=role==='naturalMSS'?roi.score.aligned&&roi.score.wordGuard<=0.35&&10*(full.score.windowErrors-roi.score.windowErrors)>=n:full.score.aligned&&roi.score.aligned&&full.score.wordGuard<=0.35&&roi.score.wordGuard<=0.35&&100*(roi.score.windowErrors-full.score.windowErrors)<=n;
  }
  return {sourceSlug,role,full,roi,windowCerDecrease,passed};
 });
 const normalStops=rows.filter(r=>r.normalStop).length,emptyBlanks=rows.filter(r=>r.blankResult==='empty').length,numericalPassed=normalStops===12&&emptyBlanks===4&&pairs.every(p=>p.passed);
 return {protocol:'SL-MSS-FRAME-1-SCORE-1',stage:'screen',screenPlanned:12,screenObserved:rows.length,replicationPlanned:0,maximumConditionalTotal:36,normalStops,blankStimuli:4,emptyBlanks,statusCounts:Object.fromEntries(STATUSES.map(s=>[s,rows.filter(r=>r.status===s).length])),numericalPassed,rows,pairs,limits:['Normalized reference-passage scoring, not strict diplomatic/full-page OCR.','Nonempty blank output is recorded only as nonempty; prose/fabrication is not inferred.','Screen12 is distinct from any later24 replication; numerical passage gates alone do not verify runtime grids.']};
}
export function validateRuntimeEvidence(evidence,manifest,plan,ledger,bindings){
 const hex=s=>typeof s==='string'&&/^[a-f0-9]{64}$/.test(s);
 if(evidence?.protocol!=='SL-MSS-FRAME-RUNTIME-1'||evidence.complete!==true||!Array.isArray(evidence.records)||evidence.records.length!==12||!Array.isArray(evidence.rawLogs)||!evidence.rawLogs.length)throw Error('Incomplete runtime grid evidence');
 for(const k of ['cohortSha256','screenPlanSha256','screenLedgerSha256'])if(!hex(evidence[k])||evidence[k]!==bindings[k])throw Error('Runtime evidence input binding mismatch');
 if(typeof plan.identifier!=='string'||!plan.identifier)throw Error('Missing planned serving identifier');
 const seen=new Set();for(const r of evidence.records){
  if(!Number.isInteger(r?.slot)||r.slot<0||r.slot>=12||seen.has(r.slot))throw Error('Runtime slot identity mismatch');seen.add(r.slot);
  const s=manifest.stimuli[r.slot],attempt=ledger.find(a=>a.slot===r.slot);
  if(r.stimulusId!==s.id||!hex(r.imageSha256)||r.imageSha256!==s.sha256||r.imageSha256!==attempt.imageSha256||!hex(r.requestSha256)||r.requestSha256!==attempt.requestSha256||r.modelIdentifier!==plan.identifier||r.modelIdentifier!==attempt.modelIdentifier)throw Error('Runtime image/request/model identity mismatch');
  if(!Array.isArray(r.grid)||r.grid.length!==2||r.grid.some(n=>!Number.isSafeInteger(n)||n<=0)||!Number.isSafeInteger(r.grid[0]*r.grid[1])||!Number.isSafeInteger(r.imageTokens)||r.imageTokens<=0||r.grid[0]*r.grid[1]!==r.imageTokens||r.preprocessedEntries!==1||r.bitmapEntries!==1)throw Error('Runtime grid/token/entry mismatch');
 }
 for(const log of evidence.rawLogs)if(typeof log?.path!=='string'||!hex(log.sha256))throw Error('Invalid runtime log pin');
 return true;
}
export function readRuntimeEvidence(path,expectedSha,manifest,plan,ledger,bindings){
 const bytes=readFileSync(path);if(!expectedSha||sha256(bytes)!==expectedSha)throw Error('Runtime evidence SHA-256 mismatch');const evidence=JSON.parse(bytes);
 validateRuntimeEvidence(evidence,manifest,plan,ledger,bindings);
 for(const log of evidence.rawLogs)if(sha256(readFileSync(log.path))!==log.sha256)throw Error('Runtime raw log checksum mismatch');return true;
}
export function createFramingGate(report,scoreReportSha256){
 const runtimeVerified=report.runtimeGridEvidenceVerified===true&&typeof report.inputs.runtimeEvidenceSha256==='string'&&/^[a-f0-9]{64}$/.test(report.inputs.runtimeEvidenceSha256);
 return {protocol:'SL-MSS-FRAME-1-GATE-1',passed:report.numericalPassed===true&&runtimeVerified,numericalPassed:report.numericalPassed,runtimeGridEvidenceVerified:runtimeVerified,runtimeEvidenceSha256:runtimeVerified?report.inputs.runtimeEvidenceSha256:null,reason:!report.numericalPassed?'numerical-gate-failed':!runtimeVerified?'runtime-unverified':'all-screen-gates-passed',cohortSha256:report.inputs.cohortSha256,referencesSha256:report.inputs.referencesSha256,screenPlanSha256:report.inputs.screenPlanSha256,screenLedgerSha256:report.inputs.screenLedgerSha256,scoreReportSha256,scorerSourceSha256:report.inputs.scorerSourceSha256,screenSlotIds:Array.from({length:12},(_,i)=>i)};
}
export async function scoreFraming(original,scorer,manifestPath,refsPath,planPath,ledgerPath,out,runtimePath=null,runtimeSha=null){
 const bytes=readFileSync(scorer);if(sha256(bytes)!==SCORER_SHA256)throw Error('Unpinned scorer; refusing executable import');const verified=readVerifiedInputs(original),originalRefs=jsonl(verified.get('v0.3__references.jsonl')),originalPages=jsonl(verified.get('v0.3__pages.jsonl'));
 const paths={cohort:manifestPath,references:refsPath,screenPlan:planPath,screenLedger:ledgerPath};const inputs=Object.fromEntries(Object.entries(paths).map(([k,p])=>[k,readFileSync(p)]));const objects=Object.fromEntries(Object.entries(inputs).map(([k,b])=>[k,JSON.parse(b)]));
 validateFramingReferences(objects.cohort,objects.references,originalRefs,originalPages);validateFramingLedger(objects.cohort,objects.screenPlan,objects.screenLedger);if(existsSync(out))throw Error('Output already exists; choose fresh directory');
 const {scoreAgainstReference}=await import(pathToFileURL(resolve(scorer)).href);const report=evaluateFraming(objects.cohort,objects.references,objects.screenPlan,objects.screenLedger,originalRefs,originalPages,scoreAgainstReference);
 report.inputs=Object.fromEntries(Object.entries(inputs).map(([k,b])=>[k+'Sha256',sha256(b)]));report.inputs.scorerSha256=SCORER_SHA256;report.inputs.scorerSourceSha256=sha256(readFileSync(new URL(import.meta.url)));report.inputs.originalReferencesSha256=sha256(verified.get('v0.3__references.jsonl'));
 let runtimeVerified=false;
 if(!runtimePath&&runtimeSha)throw Error('Runtime evidence path required');
 if(runtimePath){runtimeVerified=readRuntimeEvidence(runtimePath,runtimeSha,objects.cohort,objects.screenPlan,objects.screenLedger,{cohortSha256:report.inputs.cohortSha256,screenPlanSha256:report.inputs.screenPlanSha256,screenLedgerSha256:report.inputs.screenLedgerSha256});report.inputs.runtimeEvidenceSha256=runtimeSha;}
 report.runtimeGridEvidenceVerified=runtimeVerified;
 mkdirSync(out,{recursive:false});const reportBytes=Buffer.from(JSON.stringify(report,null,2)+'\n');writeFileSync(join(out,'score-report.json'),reportBytes);
 const gate=createFramingGate(report,sha256(reportBytes));
 writeFileSync(join(out,'gate-receipt.json'),JSON.stringify(gate,null,2)+'\n');return {report,gate};
}
if(process.argv[1]&&import.meta.url===pathToFileURL(resolve(process.argv[1])).href){if(![9,12].includes(process.argv.length)||(process.argv.length===12&&process.argv[9]!=='--runtime-evidence'))throw Error('Usage: node scripts/score-source-library-framing.mjs ORIGINAL_DIR PINNED_METRICS_MJS COHORT_JSON REFERENCES_JSON SCREEN_PLAN_JSON SCREEN_LEDGER_JSON FRESH_OUTPUT_DIR [--runtime-evidence PATH SHA256]');const args=process.argv.slice(2,9);if(process.argv.length===12)args.push(process.argv[10],process.argv[11]);const {report,gate}=await scoreFraming(...args);console.log(JSON.stringify({screenPlanned:report.screenPlanned,normalStops:report.normalStops,emptyBlanks:report.emptyBlanks,numericalPassed:report.numericalPassed,passed:gate.passed},null,2));}
