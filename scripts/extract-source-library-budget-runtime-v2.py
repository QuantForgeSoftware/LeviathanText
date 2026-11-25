#!/usr/bin/env python3
"""Offline twelve-request/two-instance SL-MSS-BUDGET-TRACE-1 qualification.

Preserves all planned outcomes, including failed/untouched slots. No provider/model calls.
"""
from pathlib import Path
import argparse, datetime as dt, hashlib, importlib.util, json, re, shutil
from zoneinfo import ZoneInfo

PROTOCOL='SL-MSS-BUDGET-RUNTIME-2'
SOURCES=['greek-iliad-1','greek-iliad-13-idomeneus','greek-hero-pneumatica-178','greek-simplicius-in-phys-150','blank-uniform','blank-textured']
PROMPT='Transcribe ALL text visible in this image using the appropriate Unicode script. Output ONLY the raw text. No commentary, no translation, no labels, no markdown.'

def helper(name,filename,expected):
 path=Path(__file__).with_name(filename)
 if hashlib.sha256(path.read_bytes()).hexdigest()!=expected:raise ValueError('Qualified runtime helper changed')
 spec=importlib.util.spec_from_file_location(name,path);module=importlib.util.module_from_spec(spec);spec.loader.exec_module(module);return module

wire=helper('budget_wire','extract-source-library-prompt-runtime.py','a84b598114848fa808aa573b7882e2ba7072100e62bdd5488eedcb06d66ebedb')
load=helper('budget_load','extract-lmstudio-load-metadata-v2.py','562a8bf37f7887ba6458f1aed318c3760931d8250e025fb39115db898cc8ef94')

class BudgetError(ValueError):pass

def sha(path):return wire.digest(Path(path))
def read(path,expected):return json.loads(wire.pinned(Path(path),expected))
def save(path,value):path.write_text(json.dumps(value,indent=2)+'\n')
def pin(path):return {'path':str(path.resolve()),'sha256':sha(path)}

def identities(plan,rows,cohort):
 if plan.get('protocol')!='SL-MSS-BUDGET-TRACE-1' or plan.get('stage')!='budget-trace' or plan.get('plannedRequests')!=12 or plan.get('maximumCampaignRequests')!=12 or len(plan.get('slots',[]))!=12 or not isinstance(rows,list) or len(rows)!=12:raise BudgetError('Expected complete twelve-slot budget plan/ledger')
 if plan.get('prompt')!=PROMPT or plan.get('promptSha256')!=hashlib.sha256(PROMPT.encode()).hexdigest():raise BudgetError('Original prompt binding mismatch')
 for key,value in {'contextLength':32768,'maxParallelPredictions':1,'temperature':0,'topP':1,'seed':42,'maxOutputTokens':16000,'requestDeadlineSeconds':240,'cleanupReserveSeconds':120}.items():
  if type(plan.get(key)) is not type(value) or plan.get(key)!=value:raise BudgetError('Registered parameter mismatch')
 ids=plan.get('identifiers')
 if not isinstance(ids,dict) or set(ids)!={'4096','8192'} or any(not isinstance(v,str) or not v for v in ids.values()) or len(set(ids.values()))!=2:raise BudgetError('Two unique owned identifiers required')
 if cohort.get('protocol')!='SL-MSS-FRAME-1' or len(cohort.get('stimuli',[]))!=12:raise BudgetError('Frozen framing cohort required')
 selected={}
 for source in SOURCES:
  found=[s for s in cohort['stimuli'] if s.get('sourceSlug')==source and s.get('condition')=='full']
  if len(found)!=1:raise BudgetError('Unique full-frame source required')
  selected[source]=found[0]
 known={'NotAttempted','InFlight','Completed','Failed','Truncated','InvalidFinishReason','Cancelled'}
 for index,(p,r) in enumerate(zip(plan['slots'],rows)):
  budget=4096 if index<6 else 8192;source=(SOURCES if index<6 else list(reversed(SOURCES)))[index%6];item=selected[source]
  expected={'slot':index,'stimulusId':item['id'],'sourceSlug':source,'condition':'full','role':item['role'],'blankFamily':item['blankFamily'],'mime':item['mime'],'stage':'budget-trace','imageTokenBudget':budget,'modelIdentifier':ids[str(budget)]}
  for key,value in expected.items():
   if type(p.get(key)) is not type(value) or p.get(key)!=value or type(r.get(key)) is not type(value) or r.get(key)!=value:raise BudgetError('Slot/order/model/frame identity mismatch')
  if r.get('status') not in known:raise BudgetError('Unknown terminal status')
  if 'raw_text' in r and not isinstance(r['raw_text'],str):raise BudgetError('Invalid explicit output')
  if r['status']=='Completed' and (r.get('httpStatus')!=200 or r.get('finish_reason')!='stop' or not isinstance(r.get('raw_text'),str)):raise BudgetError('Inconsistent completed output')
 return selected

def joined(rows,events,foreign,timezone):
 zone=ZoneInfo(timezone);times=[dt.datetime.fromisoformat(e['localStarted']).replace(tzinfo=zone).astimezone(dt.timezone.utc) for e in events];used=set();records=[]
 if len(events)!=len(rows):raise BudgetError('Owned event count differs from admitted rows')
 for row in rows:
  matches=[i for i,t in enumerate(times) if abs((t-wire.aware(row['startedUtc'])).total_seconds())<2]
  if len(matches)!=1 or matches[0] in used:raise BudgetError('Ambiguous/missing/reused owned runtime event')
  i=matches[0];used.add(i);event=events[i];x,y=event.get('nx'),event.get('ny');b=event.get('batches',[])
  if type(x) is not int or type(y) is not int or x<=0 or y<=0 or event.get('preprocessedEntries')!=1 or event.get('bitmapEntries')!=1 or event.get('tiling')!=[0,0,0]:raise BudgetError('Invalid image grid/bitmap/tiling')
  if not b or [v[0] for v in b]!=list(range(1,len(b)+1)) or any(v[1]!=len(b) or v[2]<=0 for v in b) or sum(v[2] for v in b)!=x*y:raise BudgetError('Incomplete image-token batch sequence')
  records.append({key:row[key] for key in ['slot','stimulusId','sourceSlug','role','imageTokenBudget','modelIdentifier','imageSha256','requestSha256']}|{'grid':[x,y],'imageTokens':x*y,'preprocessedEntries':1,'bitmapEntries':1,'runtimeEvent':event})
 if rows:
  lo=min(wire.aware(r['startedUtc']) for r in rows)-dt.timedelta(seconds=2);hi=max(wire.aware(r['startedUtc'])+dt.timedelta(seconds=r.get('elapsedSeconds',240)) for r in rows)+dt.timedelta(seconds=2)
  for event in foreign:
   at=dt.datetime.fromisoformat(event['localStarted']).replace(tzinfo=zone).astimezone(dt.timezone.utc)
   if lo<=at<=hi:raise BudgetError('Foreign request interleaved with owned arm')
 return records

def independent_cleanup(path,expected,plan,rows):
 if path is None:return False
 value=read(path,expected);command=value.get('command')
 if type(value.get('nativeExitCode')) is not int or value.get('nativeExitCode')!=0 or value.get('loadedModels')!=[] or not isinstance(command,list) or len(command)!=3 or not Path(command[0]).is_absolute() or command[1:]!=['ps','--json']:raise BudgetError('Independent final native cleanup not verified')
 end=max((wire.aware(r['startedUtc'])+dt.timedelta(seconds=r.get('elapsedSeconds',240)) for r in rows if r.get('startedUtc') is not None),default=wire.aware(plan['campaignStartedUtc']))
 if wire.aware(value.get('verifiedUtc'))<end or wire.digest(Path(command[0]),100_000_000)!=plan.get('lmsExecutableSha256'):raise BudgetError('Independent cleanup timestamp/binary binding mismatch')
 return True

def audit(planpath,plansha,ledgerpath,ledgersha,cohortpath,cohortsha,logpaths,out,timezone='America/Chicago',independent=None,independent_sha=None):
 if out.exists():raise BudgetError('Fresh output directory required')
 plan=read(planpath,plansha);rows=read(ledgerpath,ledgersha);cohort=read(cohortpath,cohortsha)
 if plan.get('cohortSha256')!=cohortsha:raise BudgetError('Plan/cohort binding mismatch')
 selected=identities(plan,rows,cohort);stimuli={s['id']:s for s in selected.values()}
 inputs={'plan':pin(planpath),'ledger':pin(ledgerpath),'cohort':pin(cohortpath)}
 complete_rows=[r for r in rows if r['status']=='Completed'];errors=[];records=[];all_logs=None;indexes=set();arms={}
 out.mkdir(parents=True);(out/'raw-logs').mkdir()
 for budget in [4096,8192]:
  armrows=[r for r in rows if r['imageTokenBudget']==budget];normal=[r for r in armrows if r['status']=='Completed'];admitted=[r for r in armrows if r.get('startedUtc') is not None]
  admissionpath=ledgerpath.parent/f'load-{budget}-admission.json';actualpath=ledgerpath.parent/f'load-{budget}.json';arm={'imageTokenBudget':budget,'identifier':plan['identifiers'][str(budget)],'planned':6,'admitted':len(admitted),'normalStops':len(normal),'runtimeRecords':0,'loadMetadataVerified':False};arms[str(budget)]=arm
  try:
   if not admissionpath.exists():raise BudgetError('No persisted preload admission')
   admission=json.loads(admissionpath.read_bytes());inputs[f'admission{budget}']=pin(admissionpath)
   if admission.get('identifier')!=arm['identifier'] or admission.get('imageTokenBudget')!=budget:raise BudgetError('Preload admission identity mismatch')
   start=wire.aware(admission['logClockLowerBoundUtc']);exact=wire.aware(admission['loadStartedUtc'])
   if not 0<=(exact-start).total_seconds()<1:raise BudgetError('Invalid quantized load lower bound')
   first=min((wire.aware(r['startedUtc']) for r in admitted),default=exact+dt.timedelta(seconds=120))
   events,foreign,logs,loadindexes=wire.parse_events(logpaths,arm['identifier'],start,first,plan['modelPath'],timezone)
   if all_logs is not None and logs!=all_logs:raise BudgetError('Raw logs changed between arm audits')
   all_logs=logs;indexes.update(loadindexes);indexes.update(i for e in events for i in e['logIndexes'])
   if len(admitted)!=6 or len(normal)!=6:raise BudgetError('Arm has incomplete/non-normal request outcomes')
   projection={'identifier':arm['identifier'],'prompts':{'original':PROMPT}}
   wire.validate_payloads(projection,[r|{'arm':'original'} for r in normal],stimuli,ledgerpath.parent/'requests',ledgerpath.parent/'responses')
   matched=joined(normal,events,foreign,timezone);records+=matched;arm['runtimeRecords']=len(matched)
   actual=json.loads(actualpath.read_bytes());inputs[f'actualLoad{budget}']=pin(actualpath)
   if actual.get('identifier')!=arm['identifier'] or actual.get('imageTokenBudget')!=budget or actual.get('overrideEchoMatched') is not True or actual.get('engineConfigFileModeDisabled') is not True:raise BudgetError('Actual load admission not verified')
   expected_override={'enabled':True,'disabledParameters':['--image-max-tokens'],'overrideParameters':[{'key':'--image-max-tokens','value':str(budget)}],'excludeAllConfig':False};sdk=actual.get('actualLoadConfig',{});native=actual.get('nativeLoaded',[])
   if actual.get('modelPath')!=plan['modelPath'] or actual.get('contextLength')!=32768 or sdk.get('contextLength')!=32768 or type(sdk.get('maxParallelPredictions')) is not int or sdk['maxParallelPredictions']!=1 or sdk.get('llamaCppArgumentsOverride')!=expected_override or len(native)!=1 or native[0].get('identifier')!=arm['identifier'] or native[0].get('engineConfigFileEnabled') is not False or type(native[0].get('parallel')) is not int or native[0]['parallel']!=1:raise BudgetError('Actual SDK/native one-slot/config evidence mismatch')
   arm['admission']=admission;arm['actualLoadReceipt']=str(actualpath.resolve())
  except (ValueError,KeyError,TypeError,OSError) as error:errors.append({'imageTokenBudget':budget,'errorType':type(error).__name__,'reason':str(error) if isinstance(error,BudgetError) else 'Arm byte/runtime/load qualification failed'})
 if all_logs is None:all_logs=[]
 # Include contiguous load/event range, retaining bare multiline context across rotation.
 if indexes:indexes=set(range(min(indexes),max(indexes)+1))
 paths={};snapshots=[]
 for index in sorted(indexes):
  entry=all_logs[index];source=Path(entry['sourcePath']);target=out/'raw-logs'/f'{index:03d}-{source.name}';shutil.copyfile(source,target)
  if wire.digest(source,wire.MAX_LOG)!=entry['sha256'] or wire.digest(target,wire.MAX_LOG)!=entry['sha256']:raise BudgetError('Raw log snapshot drift')
  paths[str(source)]=str(target.resolve());snapshots.append(entry|{'path':str(target.resolve())})
 for record in records:
  event=record['runtimeEvent'];event.pop('logIndexes')
  for ref in [event['startRef']]+event['metadataLines']:ref['path']=paths[ref['sourcePath']]
 logmanifest=out/'raw-log-manifest.json';save(logmanifest,{'rawLogs':snapshots})
 for budget in [4096,8192]:
  arm=arms[str(budget)];admission=arm.pop('admission',None)
  if admission is None or arm['runtimeRecords']!=6:continue
  try:
   directory=out/f'arm-{budget}';directory.mkdir();viewplan=plan|{'identifier':arm['identifier'],'campaignStartedUtc':admission['logClockLowerBoundUtc'],'derivedFromPrimaryPlanSha256':plansha};viewrows=[r for r in rows if r['imageTokenBudget']==budget];p=directory/'plan.json';l=directory/'attempts.json';save(p,viewplan);save(l,viewrows)
   evidence=load.extract(p,sha(p),l,sha(l),logmanifest,sha(logmanifest),Path(plan['modelPath']),Path(plan['projectorPath']),directory/'load-metadata.json',timezone)
   fields=evidence['load']['fields'];arm['loadMetadataVerified']=fields.get('projector')=='qwen3vl_merger' and fields.get('patch_size')==16 and fields.get('n_merge')==2 and fields.get('image_min_pixels')==8192 and fields.get('image_max_pixels')==budget*1024
   arm['loadFields']=fields;arm['loadMetadata']=pin(directory/'load-metadata.json')
  except (ValueError,KeyError,TypeError,OSError) as error:errors.append({'imageTokenBudget':budget,'errorType':type(error).__name__,'reason':'Fresh multiline load metadata qualification failed'})
 paired=[]
 for source in SOURCES:
  lo=next((r for r in records if r['sourceSlug']==source and r['imageTokenBudget']==4096),None);hi=next((r for r in records if r['sourceSlug']==source and r['imageTokenBudget']==8192),None)
  passed=bool(lo and hi and lo['imageSha256']==hi['imageSha256'] and hi['imageTokens']>lo['imageTokens'] and (lo['role']=='print' or 5*hi['imageTokens']>=9*lo['imageTokens']))
  paired.append({'sourceSlug':source,'lowTokens':lo['imageTokens'] if lo else None,'highTokens':hi['imageTokens'] if hi else None,'ratio':hi['imageTokens']/lo['imageTokens'] if lo and hi else None,'passed':passed})
 cleanup_verified=False;closure_verified=False;primary_success=False
 try:
  summarypath=ledgerpath.parent/'summary.json';cleanuppath=ledgerpath.parent/'cleanup.json';closurepath=ledgerpath.parent/'input-closure.json';summary=json.loads(summarypath.read_bytes());cleanup=json.loads(cleanuppath.read_bytes());closure=json.loads(closurepath.read_bytes());inputs.update(summary=pin(summarypath),cleanup=pin(cleanuppath),inputClosure=pin(closurepath))
  primary_success=summary.get('success') is True and isinstance(summary.get('receiptErrors'),list) and not summary['receiptErrors']
  cleanup_verified=summary.get('protocol')=='SL-MSS-BUDGET-TRACE-1' and summary.get('plannedRequests')==12 and summary.get('cleanup')==cleanup and summary.get('pendingLoadUnknown') is False and len(cleanup)==2 and {r.get('identifier') for r in cleanup}==set(plan['identifiers'].values()) and all(r.get('verified') is True and r.get('ownedAbsent') is True and r.get('sdkOwnedAbsent') is True and r.get('loadSettlementKnown') is True and (r.get('sdkUnloadSucceeded') is True or r.get('nativeFallbackSucceeded') is True) for r in cleanup)
  closure_verified=summary.get('inputClosureVerified') is True and closure.get('verified') is True and all(closure.get(k)==plan.get(k) for k in ['cohortSha256','modelSha256','projectorSha256','sdkTreeSha256','lmsExecutableSha256'])
 except (ValueError,KeyError,TypeError,OSError):errors.append({'reason':'Primary cleanup/input closure receipt missing or invalid'})
 independent_verified=False
 try:
  independent_verified=independent_cleanup(independent,independent_sha,plan,rows)
  if independent is not None:inputs['independentCleanup']=pin(independent)
 except (ValueError,KeyError,TypeError,OSError):errors.append({'reason':'Independent final cleanup failed validation'})
 normal=len(complete_rows);complete=normal==12 and len(records)==12 and all(a['loadMetadataVerified'] for a in arms.values()) and not errors
 result={'protocol':PROTOCOL,'complete':complete,'plannedRequests':12,'observedAdmissions':sum(r.get('startedUtc') is not None for r in rows),'normalStops':normal,'statusCounts':{s:sum(r['status']==s for r in rows) for s in sorted({r['status'] for r in rows})},'cohortSha256':cohortsha,'planSha256':plansha,'ledgerSha256':ledgersha,'records':records,'outcomes':[{k:r.get(k) for k in ['slot','stimulusId','sourceSlug','imageTokenBudget','modelIdentifier','status','httpStatus','finish_reason','imageSha256','requestSha256','responseSha256']} for r in rows],'arms':arms,'rawLogs':snapshots,'pairs':paired,'primaryRunSuccess':primary_success,'primaryCleanupVerified':cleanup_verified,'independentFinalCleanupVerified':independent_verified,'inputClosureVerified':closure_verified,'appliedBudgetProven':complete and all(p['passed'] for p in paired) and primary_success and cleanup_verified and closure_verified and independent_verified,'qualityAcceptanceAsserted':False,'training':False,'errors':errors,'inputs':inputs,'extractorSha256':sha(Path(__file__)),'limitations':['Engineering load/cap/grid qualification, not manuscript accuracy or model adoption.','Operator-audited log/request provenance; no binary or tensor attestation.','SDK actual configuration is its public projection, not raw KV/environment attestation.','Referenced raw log files may contain unrelated earlier entries; not redacted exports.']}
 # Closing input/log byte checks prevent publication of a stale positive receipt.
 for entry in inputs.values():
  if sha(Path(entry['path']))!=entry['sha256']:raise BudgetError('Input receipt changed during audit')
 for entry in snapshots:
  if wire.digest(Path(entry['path']),wire.MAX_LOG)!=entry['sha256']:raise BudgetError('Immutable raw snapshot changed')
 save(out/'runtime-evidence.json',result);return result

def main(argv=None):
 p=argparse.ArgumentParser(description=__doc__)
 for key in ['plan','ledger','cohort','logs-dir','out']:p.add_argument('--'+key,type=Path,required=True)
 for key in ['plan-sha256','ledger-sha256','cohort-sha256','log-glob']:p.add_argument('--'+key,required=True)
 p.add_argument('--timezone',default='America/Chicago');p.add_argument('--independent-cleanup',type=Path);p.add_argument('--independent-cleanup-sha256');a=p.parse_args(argv)
 if '/' in a.log_glob or '\\' in a.log_glob:p.error('Log glob selects filenames only')
 if bool(a.independent_cleanup)!=bool(a.independent_cleanup_sha256):p.error('Independent cleanup requires path and SHA')
 def order(path):
  try:return(path.name.rsplit('.',2)[0],int(path.name.rsplit('.',2)[1]))
  except(ValueError,IndexError):return(path.name,-1)
 logs=sorted(a.logs_dir.resolve().glob(a.log_glob),key=order)
 if not logs:p.error('No raw logs selected')
 result=audit(a.plan.resolve(),a.plan_sha256,a.ledger.resolve(),a.ledger_sha256,a.cohort.resolve(),a.cohort_sha256,logs,a.out.resolve(),a.timezone,a.independent_cleanup.resolve() if a.independent_cleanup else None,a.independent_cleanup_sha256)
 print(json.dumps({k:result[k] for k in ['complete','plannedRequests','normalStops','primaryCleanupVerified','independentFinalCleanupVerified','inputClosureVerified','appliedBudgetProven']},indent=2))
if __name__=='__main__':main()
