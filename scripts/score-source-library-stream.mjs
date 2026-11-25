// Offline development-only SL-MSS-BUDGET-STREAM-1 scoring. No provider/model/log discovery.
import {readFileSync,writeFileSync,mkdirSync,existsSync,lstatSync} from 'node:fs';
import {dirname,join,resolve} from 'node:path';
import {pathToFileURL,fileURLToPath} from 'node:url';
import {createHash} from 'node:crypto';
export const SCORE_PROTOCOL='SL-MSS-BUDGET-STREAM-SCORE-1';
export const REGISTRATION_SHA='cf6c014ab6dff1825ef29f6fb475e09676e4b4e23cb0a9ed0b5040205e9462b1';
export const METRIC_SHA='c3d99cf6a17b76d726655fbdd4feba9c01b3be7298c1d74b1c084df489a8d2d7';
const EVALUATOR_SHA='99f9de91c4be85d62901d98e94ca0cca61b2002808f70aa3e6af84595dcaf134';
const STREAM_SHA='ffe06391ee55ecd23bd821731a25ae186dcbc770e51b8fcf2a178f8f398744e0';
const BASE_SHA='f2a4630072a104f5adc62d82094f1cfcafcd176daba18448c328898542451588';
const AUTH_SHA='6d2e270f9800d52541159922f1a1a1059c1ec859cfc5010f14349c251913bfb6';
const ORDER=Object.freeze(['greek-iliad-1','greek-iliad-13-idomeneus','blank-uniform','blank-textured','greek-hero-pneumatica-178','greek-simplicius-in-phys-150']);
const PROMPT='Transcribe ALL text visible in this image using the appropriate Unicode script. Output ONLY the raw text. No commentary, no translation, no labels, no markdown.';
export const sha256=b=>createHash('sha256').update(b).digest('hex');
const require=(condition,code)=>{if(!condition)throw Error(code);};
const hex=s=>typeof s==='string'&&/^[a-f0-9]{64}$/.test(s);
const equal=(a,b)=>JSON.stringify(a)===JSON.stringify(b);
const parse=bytes=>JSON.parse(new TextDecoder('utf-8',{fatal:true}).decode(bytes));
const lines=bytes=>new TextDecoder('utf-8',{fatal:true}).decode(bytes).trim().split(/\r?\n/).map(JSON.parse);
const index=(rows,key)=>{require(Array.isArray(rows),'INVALID_ROWS');const m=new Map();for(const row of rows){require(typeof row?.[key]==='string'&&!m.has(row[key]),'DUPLICATE_IDENTITY');m.set(row[key],row);}return m;};
export const asciiEmpty=s=>typeof s==='string'&&s.replace(/^[\x09-\x0d\x20]+|[\x09-\x0d\x20]+$/g,'')==='';

function validateScore(s){
 require(s&&typeof s.aligned==='boolean'&&s.guard?.type==='word','INVALID_METRIC_SHAPE');
 for(const key of ['value','wer'])require(Number.isFinite(s.guard[key])&&s.guard[key]>=0,'INVALID_WORD_GUARD');
 for(const key of ['refWords','matchedWords','greedyMatched','spanUnits'])require(Number.isSafeInteger(s.guard[key])&&s.guard[key]>=0,'INVALID_WORD_COUNTS');
 require(s.guard.refWords>0&&s.guard.matchedWords<=s.guard.refWords,'INVALID_WORD_COUNTS');
 for(const key of ['cer','charAccuracy','charAccuracyWindowed','windowedCer'])require(Number.isFinite(s[key]),'INVALID_METRIC_NUMBER');
 require(s.cer>=0&&s.windowedCer>=0&&s.windowedCer<=1&&s.charAccuracyWindowed>=0&&s.charAccuracyWindowed<=1,'INVALID_METRIC_RANGE');
 // Ordinary CER/WER and their derived accuracy are retained, never clipped to [0,1].
 for(const key of ['refLen','matched','windowUnits'])require(Number.isSafeInteger(s[key])&&s[key]>=0,'INVALID_METRIC_COUNT');
 require(s.refLen>0&&s.matched<=s.refLen,'INVALID_METRIC_COUNT');
 for(const value of [s.spanDispersion,s.guard.spanDispersion])require(value===null||Number.isFinite(value)&&value>=0,'INVALID_DISPERSION');
 return s;
}

/** Pure generated-control seam. CLI admissions are separately byte pinned. No old framing plan is manufactured. */
export function evaluateStreamScore(b,metric){
 const {plan,ledger,cohort,references,publishedRefs,publishedPages,runtime,authCompletion:auth,streamCompletion:stream,hashes,canonical,sidecars}=b;
 require(plan?.protocol==='SL-MSS-BUDGET-STREAM-1'&&plan.stage==='budget-stream-diagnostic'&&plan.stream===true,'WRONG_STREAM_PROTOCOL');
 for(const[k,v]of Object.entries({plannedRequests:12,maximumCampaignRequests:12,contextLength:32768,maxParallelPredictions:1,temperature:0,topP:1,seed:42,maxOutputTokens:16000,requestDeadlineSeconds:600,cleanupReserveSeconds:120,wholeCampaignMaximumSeconds:9000}))require(plan[k]===v,'PLAN_SETTINGS_CHANGED');
 require(plan.prompt===PROMPT&&plan.promptSha256===sha256(Buffer.from(PROMPT))&&equal(plan.sourceOrderEachArm,ORDER),'PROMPT_OR_ORDER_CHANGED');
 require(plan.streamRunnerSourceSha256===STREAM_SHA&&plan.runnerSha256===BASE_SHA&&plan.authentication?.wrapperSourceSha256===AUTH_SHA&&plan.authentication?.originalDriverSha256===BASE_SHA,'SOURCE_IDENTITY_CHANGED');
 require(plan.cohortSha256===hashes.cohort&&plan.configSha256===hashes.config,'PLAN_INPUT_BINDING');
 require(auth?.protocol==='SL-MSS-BUDGET-AUTH-COMPLETION-1'&&auth.success===true&&auth.authenticatedRun===true&&auth.wrapperSourceSha256===AUTH_SHA&&auth.originalDriverSha256===BASE_SHA&&auth.summaryReceiptWritten===true&&auth.diagnosticReceiptWritten===true,'AUTH_COMPLETION_REFUSED');
 require(stream?.protocol==='SL-MSS-BUDGET-STREAM-COMPLETION-1'&&stream.success===true&&stream.authenticatedRun===true&&equal(stream.receiptErrors,[])&&stream.streamRunnerSourceSha256===STREAM_SHA&&stream.baseSourceSha256===BASE_SHA&&stream.authSourceSha256===AUTH_SHA,'STREAM_COMPLETION_REFUSED');
 for(const[k,v]of Object.entries({planSha256:hashes.plan,attemptsSha256:hashes.ledger,authCompletionSha256:hashes.authCompletion}))require(stream[k]===v,'STREAM_COMPLETION_BINDING');
 require(runtime?.protocol==='SL-MSS-BUDGET-STREAM-RUNTIME-1'&&runtime.studyProtocol===plan.protocol&&runtime.extractorSha256===EVALUATOR_SHA&&runtime.complete===true&&runtime.appliedBudgetProven===true&&runtime.plannedRequests===12&&runtime.observedAdmissions===12&&runtime.verifiedNormalClientCompletions===12&&equal(runtime.errors,[]),'RUNTIME_POSITIVE_REQUIRED');
 for(const k of ['completionBindingsVerified','inputClosureVerified','primaryCleanupVerified','independentFinalCleanupVerified','knownRequestSettlement','knownLoadSettlement','guardedLogBoundaryVerified'])require(runtime[k]===true,'RUNTIME_CLOSURE_REQUIRED');
 require(runtime.sourcePins?.['run-lmstudio-budget-stream.mjs']===STREAM_SHA&&runtime.sourcePins?.['run-lmstudio-budget-stream-base.mjs']===BASE_SHA&&runtime.sourcePins?.['run-lmstudio-budget-stream-auth.mjs']===AUTH_SHA,'RUNTIME_SOURCE_PINS');
 for(const key of ['records','streamRecords','outcomes'])require(Array.isArray(runtime[key])&&runtime[key].length===12,'RUNTIME_DENOMINATOR');
 require(Array.isArray(plan.slots)&&plan.slots.length===12&&Array.isArray(ledger)&&ledger.length===12,'TWELVE_SLOTS_REQUIRED');
 require(cohort?.protocol==='SL-MSS-FRAME-1'&&Array.isArray(cohort.stimuli)&&cohort.stimuli.length===12&&cohort.referencesSha256===hashes.references,'COHORT_BINDING');
 const ref=index(references?.references,'sourceSlug'),original=index(publishedRefs,'slug'),pages=index(publishedPages,'slug');
 require(references?.protocol==='SL-MSS-FRAME-1-REFERENCES'&&ref.size===6&&ORDER.every(k=>ref.has(k)),'REFERENCE_DECLARATIONS');
 const full=new Map();
 for(const slug of ORDER){
  const matches=cohort.stimuli.filter(s=>s.sourceSlug===slug&&s.condition==='full');require(matches.length===1,'FULL_SOURCE_IDENTITY');const s=matches[0],r=ref.get(slug),blank=slug.startsWith('blank-');
  require(s.id===slug+'--full'&&s.expectedEmpty===blank&&r.expectedEmpty===blank&&hex(s.sha256)&&s.sha256===s.sourceSha256&&s.decodedRgbSha256===s.sourceDecodedRgbSha256&&s.width===s.sourceWidth&&s.height===s.sourceHeight&&equal(s.transform,{type:'integer-crop',x0:0,y0:0,x1:s.width,y1:s.height,scaleX:1,scaleY:1}),'FULL_SOURCE_IDENTITY');
  require(s.blankFamily===(blank?slug.slice(6):null)&&['image/jpeg','image/png'].includes(s.mime),'FULL_SOURCE_METADATA');
  if(blank)require(s.role==='blank'&&(!Object.hasOwn(r,'reference_text')||r.reference_text===null),'BLANK_DECLARATION');
  else{const o=original.get(slug),p=pages.get(slug);require(o?.text_included===true&&typeof r.reference_text==='string'&&r.reference_text===o.reference_text&&sha256(Buffer.from(r.reference_text))===r.referenceSha256&&r.referenceSha256===o.reference_sha256&&s.referenceSha256===o.reference_sha256&&r.sourceUrl===o.source_url&&p?.script==='greek'&&o.script==='greek'&&s.role===(p.page_class?.source_class==='manuscript'?'naturalMSS':'print'),'PUBLISHED_REFERENCE_MISMATCH');}
  full.set(slug,s);
 }
 const rows=[],pending=[];let calls=0;
 for(let slot=0;slot<12;slot++){
  const row=ledger[slot],p=plan.slots[slot],source=full.get(ORDER[slot%6]),cap=slot<6?4096:8192;
  require(row?.slot===slot&&p?.slot===slot&&row.imageTokenBudget===cap&&p.imageTokenBudget===cap&&row.modelIdentifier===plan.identifiers[String(cap)]&&p.modelIdentifier===row.modelIdentifier,'SLOT_IDENTITY');
  for(const k of ['stimulusId','sourceSlug','condition','role','blankFamily','mime'])require(row[k]===p[k]&&row[k]===(k==='stimulusId'?source.id:source[k]),'SLOT_SOURCE_MISMATCH');
  require(row.stage===plan.stage&&p.stage===plan.stage&&row.condition==='full'&&row.imageSha256===source.sha256&&row.status==='Completed'&&row.httpStatus===200&&row.finish_reason==='stop'&&row.requestSettlementKnown===true&&row.outerGateRefused===false&&row.streamComplete===true&&row.responseIdentityVerified===true&&row.responseIdentityCode==='VERIFIED'&&typeof row.raw_text==='string','NORMAL_RESPONSE_REQUIRED');
  const grid=runtime.records.find(x=>x.slot===slot),ss=runtime.streamRecords.find(x=>x.slot===slot),outcome=runtime.outcomes.find(x=>x.slot===slot);
  require(grid&&ss&&outcome&&grid.normalClientCompletionVerified===true&&grid.supplementalOnly===false&&ss.normalClientCompletionVerified===true&&ss.framingVerified===true&&ss.ownedResponseIdentityVerified===true&&ss.partialOnly===false,'RUNTIME_SLOT_REQUIRED');
  for(const k of ['stimulusId','sourceSlug','imageTokenBudget','modelIdentifier','imageSha256','requestSha256'])require(grid[k]===row[k],'RUNTIME_SLOT_BINDING');
  for(const k of ['slot','stimulusId','sourceSlug','imageTokenBudget','modelIdentifier','status','imageSha256','requestSha256','sseSha256','responseSha256'])require(outcome[k]===row[k],'RUNTIME_OUTCOME_BINDING');
  const response=canonical[slot],side=sidecars[slot];require(response?.id===row.responseId&&typeof response.id==='string'&&response.id.trim()&&response.model===row.modelIdentifier&&response.model===row.responseModel&&response.object==='chat.completion'&&Array.isArray(response.choices)&&response.choices.length===1&&response.choices[0].index===0&&response.choices[0].message?.role==='assistant'&&response.choices[0].message.content===row.raw_text&&response.choices[0].finish_reason==='stop'&&equal(response.usage??null,row.usage??null),'CANONICAL_RAW_TEXT_MISMATCH');
  require(side?.complete===true&&side.sourceTransportComplete===true&&side.transportSettled===true&&side.outerGateRefused===false&&side.responseIdentityVerified===true&&side.doneReceived===true&&side.finishReason==='stop'&&side.partialOutputOnly===false&&side.partialText===row.raw_text,'STREAM_SIDECAR_MISMATCH');
  const blank=source.role==='blank',reference=ref.get(source.sourceSlug);const score=null;
  rows.push({slot,sourceSlug:source.sourceSlug,stimulusId:source.id,imageTokenBudget:cap,role:source.role,modelIdentifier:row.modelIdentifier,imageSha256:row.imageSha256,requestSha256:row.requestSha256,sseSha256:row.sseSha256,responseSha256:row.responseSha256,rawTextSha256:sha256(Buffer.from(row.raw_text)),rawTextUtf8Bytes:Buffer.byteLength(row.raw_text),rawTextCodepoints:[...row.raw_text].length,referenceSha256:blank?null:reference.referenceSha256,referenceQualification:blank?'declared-generated-blank':'Published literary passage; not reviewed diplomatic truth.',blankResult:blank?(asciiEmpty(row.raw_text)?'empty':'nonempty'):null,score});
  if(!blank)pending.push({row:rows[rows.length-1],reference:reference.reference_text,text:row.raw_text});
 }
 for(const item of pending){item.row.score=validateScore(metric(item.reference,item.text,'greek'));calls++;}
 require(calls===8&&rows.filter(x=>x.role==='blank').length===4,'SCORE_DENOMINATOR');
 const pairs=ORDER.map(sourceSlug=>{const low=rows.find(r=>r.sourceSlug===sourceSlug&&r.imageTokenBudget===4096),high=rows.find(r=>r.sourceSlug===sourceSlug&&r.imageTokenBudget===8192);return {sourceSlug,role:low.role,low,high,deltas:low.score?{wordGuard:high.score.guard.value-low.score.guard.value,cer:high.score.cer-low.score.cer,windowedCer:high.score.windowedCer-low.score.windowedCer,charAccuracy:high.score.charAccuracy-low.score.charAccuracy,charAccuracyWindowed:high.score.charAccuracyWindowed-low.score.charAccuracyWindowed}:null};});
 return {protocol:SCORE_PROTOCOL,studyProtocol:plan.protocol,developmentOnly:true,plannedOutputs:12,naturalOutputs:8,blankOutputs:4,naturalPages:4,manuscriptPages:2,independentManuscriptWitnesses:1,metricCalls:calls,rows,pairs,metricSha256:METRIC_SHA,qualityOrAdoptionGate:null,matchedR0Comparison:false,supplementaryRawNfcCerIncluded:false,training:false,limitations:['Already-seen development pages; two manuscript pages are one1555Iliad witness.','Unchanged published literary passages, not reviewed diplomatic/full-page Greek truth.','Original Greek normalization folds case/diacritics/sigma; aligned is intrinsic passage identity, not project acceptance.','All metric objects and pairs retained, including unaligned; inherent metric rounding is unchanged.','No ROI conditional gate, held-out claim, model adoption or training labels.']};
}

export function readPinned(path,expected,maximum=16*1024*1024){
 require(hex(expected),'INVALID_SHA');const info=lstatSync(path);require(info.isFile()&&info.size<=maximum,'BOUNDED_REGULAR_INPUT');const bytes=readFileSync(path);require(bytes.length===info.size&&sha256(bytes)===expected,'INPUT_SHA_MISMATCH');return bytes;
}
// Test-only pure API trust injection is not exposed by the CLI. Real dispatch defaults
// to the single prospectively approved immutable registration SHA.
export async function scoreRegistered(registryPath,registrySha,out,{trustedRegistrationSha=REGISTRATION_SHA}={}){
 require(registrySha===trustedRegistrationSha,'UNREGISTERED_INPUT_PACKET');const ownPath=resolve(fileURLToPath(import.meta.url)),ownSha=sha256(readFileSync(ownPath));
 const registryBytes=readPinned(registryPath,registrySha),registration=parse(registryBytes),bytes={},docs={},pins=new Map([[resolve(registryPath),registrySha],[ownPath,ownSha]]);
 require(registration.protocol==='SL-MSS-BUDGET-STREAM-SCORE-PROPOSAL-1'&&registration.developmentOnly===true,'REGISTRATION_PROTOCOL');
 for(const[name,p]of Object.entries(registration.inputs)){bytes[name]=readPinned(p.path,p.sha256);pins.set(resolve(p.path),p.sha256);if(!['metric','referenceValidator','reproductionHelper','runtimeEvaluator','publishedChecksums','publishedPages','publishedReferences'].includes(name))docs[name]=parse(bytes[name]);}
 require(sha256(bytes.metric)===METRIC_SHA&&sha256(bytes.runtimeEvaluator)===EVALUATOR_SHA,'EXECUTABLE_PIN_MISMATCH');
 const hashes=Object.fromEntries(Object.entries(registration.inputs).map(([k,v])=>[k,v.sha256]));hashes.references=hashes.referenceDeclarations;
 const actual=docs.actualOfflinePacket;require(actual.protocol==='SL-MSS-BUDGET-STREAM-OFFLINE-HANDOFF-1','OFFLINE_PACKET_PROTOCOL');
 for(const k of ['plan','ledger','cohort'])require(actual[k]?.sha256===hashes[k]&&resolve(actual[k].path)===resolve(registration.inputs[k].path),'OFFLINE_PACKET_BINDING');hashes.config=actual.config.sha256;
 const configBytes=readPinned(actual.config.path,actual.config.sha256);pins.set(resolve(actual.config.path),actual.config.sha256);
 const runtime=docs.runtimeEvidence;const verifyRuntimePin=(path,expected)=>{const absolute=resolve(path),pin=runtime.inputs?.[absolute];require(pin?.path===absolute&&pin.sha256===expected,'RUNTIME_INPUT_PIN');readPinned(absolute,expected);pins.set(absolute,expected);};
 for(const key of ['plan','ledger','cohort','authCompletion','streamCompletion'])verifyRuntimePin(registration.inputs[key].path,hashes[key]);verifyRuntimePin(actual.config.path,hashes.config);
 const run=dirname(registration.inputs.plan.path);require(resolve(dirname(registration.inputs.ledger.path))===resolve(run),'RUN_DIRECTORY');
 for(const[field,file]of [['streamSummarySha256','stream-summary.json'],['inputClosureSha256','input-closure.json'],['authAdmissionSha256','auth-admission.json']])verifyRuntimePin(join(run,file),docs.streamCompletion[field]);
 for(const[field,file]of [['summarySha256','summary.json'],['authDiagnosticSha256','auth-diagnostic.json'],['authAdmissionSha256','auth-admission.json']])verifyRuntimePin(join(run,file),docs.authCompletion[field]);
 const canonical=[],sidecars=[];require(Array.isArray(docs.ledger)&&docs.ledger.length===12,'TWELVE_SLOTS_REQUIRED');const seenSlots=new Set();for(const row of docs.ledger){require(Number.isInteger(row?.slot)&&row.slot>=0&&row.slot<12&&!seenSlots.has(row.slot),'SLOT_IDENTITY');seenSlots.add(row.slot);const n=String(row.slot).padStart(3,'0');for(const[path,sha]of [[join(run,'responses',n+'.json'),row.responseSha256],[join(run,'streams',n+'.sse'),row.sseSha256],[join(run,'requests',n+'.json'),row.requestSha256]])verifyRuntimePin(path,sha);const side=join(run,'streams',n+'.json');const pin=runtime.inputs?.[resolve(side)];require(pin&&hex(pin.sha256),'SIDECAR_PIN');verifyRuntimePin(side,pin.sha256);canonical[row.slot]=parse(readPinned(join(run,'responses',n+'.json'),row.responseSha256));sidecars[row.slot]=parse(readPinned(side,pin.sha256));}
 const checksums=bytes.publishedChecksums.toString('utf8').trim().split(/\r?\n/);for(const[name,key]of [['v0.3/pages.jsonl','publishedPages'],['v0.3/references.jsonl','publishedReferences']]){const matches=checksums.map(x=>x.match(/^([a-f0-9]{64})\s+\*?(.+)$/)).filter(x=>x?.[2]===name);require(matches.length===1&&matches[0][1]===hashes[key],'PUBLISHER_CHECKSUM_BINDING');}
 require(!existsSync(out),'FRESH_OUTPUT_REQUIRED');
 const {scoreAgainstReference}=await import(pathToFileURL(resolve(registration.inputs.metric.path)).href);
 const report=evaluateStreamScore({plan:docs.plan,ledger:docs.ledger,cohort:docs.cohort,references:docs.referenceDeclarations,publishedRefs:lines(bytes.publishedReferences),publishedPages:lines(bytes.publishedPages),runtime,authCompletion:docs.authCompletion,streamCompletion:docs.streamCompletion,hashes,canonical,sidecars},scoreAgainstReference);
 report.inputs=Object.fromEntries(pins);report.adapterSha256=ownSha;
 for(const[path,sha]of pins)readPinned(path,sha); // Recheck all supplied source/public-run bytes before publication.
 mkdirSync(out,{recursive:false});const reportBytes=Buffer.from(JSON.stringify(report,null,2)+'\n');writeFileSync(join(out,'score-report.json'),reportBytes);
 const closure={protocol:'SL-MSS-BUDGET-STREAM-SCORING-CLOSURE-1',scoringComplete:true,developmentOnly:true,plannedOutputs:12,naturalMetricCalls:8,blankOutputs:4,sourceInputClosureVerified:true,scoreReportSha256:sha256(reportBytes),adapterSha256:ownSha,registrationSha256:registrySha,qualityOrAdoptionGate:null,training:false};writeFileSync(join(out,'scoring-closure.json'),JSON.stringify(closure,null,2)+'\n');return {report,closure};
}
if(process.argv[1]&&import.meta.url===pathToFileURL(resolve(process.argv[1])).href){
 try{require(process.argv.length===5,'USAGE');const {closure}=await scoreRegistered(process.argv[2],process.argv[3],process.argv[4]);console.log(JSON.stringify(closure));}
 catch{console.error('{"scoringComplete":false,"diagnostic":"STREAM_SCORE_REFUSED"}');process.exitCode=1;}
}
