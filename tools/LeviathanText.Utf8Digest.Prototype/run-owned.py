"""Explicit fixed prototype child only; no build, provider, API, shell or arbitrary PID.
Uses the previously reviewed PERF02 owned watchdog as a frozen dependency.
Source review and a separately admitted manifest are required before dispatch.
"""
import hashlib, importlib.util, json, os, pathlib, signal, subprocess, sys, tempfile, time
HERE=pathlib.Path(__file__).resolve().parent
CHECKOUT=HERE.parents[1]
GUARD=CHECKOUT/'.artifacts/experiments/perf02-ledger-index-v1/full-campaign-v2/owned_watchdog.py'
DOTNET=pathlib.Path('/usr/local/share/dotnet/dotnet')
DLL=CHECKOUT/'.artifacts/overnight-2026-11-07/utf8-digest-build/bin/LeviathanText.Utf8Digest.Prototype/release/LeviathanText.Utf8Digest.Prototype.dll'
LOG_CAP=65536

def sha(path):
 h=hashlib.sha256()
 with pathlib.Path(path).open('rb')as f:
  for b in iter(lambda:f.read(1048576),b''):h.update(b)
 return h.hexdigest()

def main():
 if len(sys.argv)==1:
  print('Owned digest guard preflight only; no file reads, children or measurements.');return 0
 if len(sys.argv)!=4 or sys.argv[1] not in ('--semantics','--measure'):return 2
 mode,admission_path,run_path=sys.argv[1:]
 admission_path=pathlib.Path(admission_path).resolve();run_path=pathlib.Path(run_path).resolve()
 if run_path.exists() or admission_path.stat().st_size>131072:return 2
 admission=json.loads(admission_path.read_bytes())
 if admission['protocol']!='UTF8-DIGEST-ADMISSION-1':return 2
 if mode=='--measure' and not(admission['measurementAuthorized'] and admission['quietWindowAuthorized']):return 2
 pins={str(pathlib.Path(p['path']).resolve()):p['sha256']for p in admission['pins']}
 fixture_root=pathlib.Path(admission['fixtureRoot']).resolve()
 for name,key in [('F1.native.json','f1Sha256'),('F1000.native.json','f1000Sha256')]:
  if pins.get(str(fixture_root/name))!=admission[key]:return 2
 for p in (pathlib.Path(__file__).resolve(),GUARD,DOTNET,DLL):
  if pins.get(str(p))!=sha(p):return 2
 if any(sha(p)!=pin for p,pin in pins.items()):return 2
 # Disallow custom startup injection; GC settings are recorded unchanged.
 injection=['DOTNET_STARTUP_HOOKS','DOTNET_ADDITIONAL_DEPS','DOTNET_SHARED_STORE','CORECLR_ENABLE_PROFILING','COR_ENABLE_PROFILING']
 if any(os.environ.get(k) for k in injection):return 2
 run_path.mkdir();result_path=run_path/'qualification'
 argv=[str(DOTNET),'exec','--fx-version','10.0.9',str(DLL),mode,str(admission_path),str(result_path)]
 spec=importlib.util.spec_from_file_location('owned_digest_watchdog',GUARD);guard=importlib.util.module_from_spec(spec);spec.loader.exec_module(guard)
 env=os.environ.copy()
 for k in ['LEVIATHANTEXT_RUN_FITTING','LEVIATHANTEXT_RUN_CORPUS','LEVIATHANTEXT_RUN_LOCKED','LEVIATHAN_OLLAMA_LIVE']:env[k]='0'
 gc_keys=['DOTNET_gcServer','COMPlus_gcServer','DOTNET_GCHeapHardLimit','DOTNET_GCHeapHardLimitPercent','COMPlus_GCHeapHardLimit','COMPlus_GCHeapHardLimitPercent','DOTNET_GCConserveMemory','COMPlus_GCConserveMemory','DOTNET_TieredPGO','COMPlus_TieredPGO']
 registration={'protocol':'UTF8-DIGEST-OWNED-DISPATCH-1','admissionSha256':sha(admission_path),'argv':argv,'pins':pins,'childCapSeconds':180,'termGraceSeconds':2,'cleanupWaitSeconds':5,'stdoutCapBytes':LOG_CAP,'stderrCapBytes':LOG_CAP,'pollSeconds':0.025,'gcEnvironment':{k:env.get(k)for k in gc_keys},'gcParityWithApiClaimed':False,'deadlineCheckedBeforeDispatch':True,'flags':{k:env[k]for k in ['LEVIATHANTEXT_RUN_FITTING','LEVIATHANTEXT_RUN_CORPUS','LEVIATHANTEXT_RUN_LOCKED','LEVIATHAN_OLLAMA_LIVE']}}
 (run_path/'dispatch-registration-v1.json').write_text(json.dumps(registration,indent=2)+'\n')
 started=time.monotonic();child=None;watchdog=None;cleanup=None;failure=None
 with tempfile.TemporaryFile()as out,tempfile.TemporaryFile()as err:
  try:
   child=guard.spawn_owned(argv,cwd=CHECKOUT,env=env,stdin=subprocess.DEVNULL,stdout=out,stderr=err)
   watchdog=guard.OwnedWatchdog(child,180,time.time()+180,grace_seconds=2)
   while child.poll()is None:
    if os.fstat(out.fileno()).st_size>LOG_CAP or os.fstat(err.fileno()).st_size>LOG_CAP:
     watchdog.trigger('output_cap');failure='output_cap';break
    if watchdog.fired:failure='deadline';break
    time.sleep(.025)
  except BaseException:
   failure='dispatch_or_guard_failure'
  finally:
   if child is not None:
    try:cleanup=guard.finish_owned(child,term_timeout=2)
    except BaseException:failure='owned_cleanup_failure'
   if watchdog is not None:
    state=watchdog.close()
    if state['fired'] or not state['joined']:failure=failure or 'watchdog_refused'
   else:state=None
  out.seek(0);err.seek(0);stdout=out.read(LOG_CAP+1);stderr=err.read(LOG_CAP+1)
  if len(stdout)>LOG_CAP or len(stderr)>LOG_CAP:failure=failure or 'output_cap'
  (run_path/'stdout.txt').write_bytes(stdout[:LOG_CAP]);(run_path/'stderr.txt').write_bytes(stderr[:LOG_CAP])
 # The fixed .NET program has no process-launch API; this does not prove arbitrary
 # descendant cleanup if a different child is substituted. Pins prevent that substitution.
 source_closed=all(sha(p)==pin for p,pin in pins.items())
 if not source_closed:failure=failure or 'source_changed'
 record={'protocol':'UTF8-DIGEST-OWNED-CLEANUP-1','childPid':child.pid if child else None,'exitCode':child.returncode if child else None,'childReaped':child is not None and child.poll()is not None,'cleanup':cleanup,'watchdog':state,'failure':failure,'wallSeconds':time.monotonic()-started,'sourcePinsClosed':source_closed,'stdoutTruncated':len(stdout)>LOG_CAP,'stderrTruncated':len(stderr)>LOG_CAP,'arbitraryDescendantCleanupClaimed':False}
 (run_path/'owned-cleanup-v1.json').write_text(json.dumps(record,indent=2)+'\n')
 if failure or child is None:return 1
 return child.returncode
if __name__=='__main__':raise SystemExit(main())
