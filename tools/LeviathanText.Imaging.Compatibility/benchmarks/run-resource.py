"""Registered, single-stream imaging resource visits. Default verifies pins only; never calls a model."""
from pathlib import Path
import argparse,datetime as dt,hashlib,json,math,os,signal,subprocess,time


def sha(path):
 h=hashlib.sha256()
 with Path(path).open('rb') as f:
  for block in iter(lambda:f.read(1048576),b''):h.update(block)
 return h.hexdigest()

def save(path,value):
 temporary=path.with_suffix(path.suffix+'.tmp');temporary.write_text(json.dumps(value,indent=2)+'\n');os.replace(temporary,path)

def verify(reg):
 if reg.get('protocol')!='PERMISSIVE-IMAGING-RESOURCE-1' or reg.get('order')!=['baseline','candidate','candidate','baseline']*3:raise ValueError('Wrong fixed protocol/order')
 for entry in reg['files']:
  if sha(entry['path'])!=entry['sha256']:raise ValueError('Pinned file changed: '+entry['path'])

def check_result(path,arm):
 data=json.loads(path.read_text())
 if data.get('Arm')!=arm or len(data.get('Rows',[]))!=4 or {row.get('Format') for row in data.get('Rows',[])}!={'tiff','qoi','tga','pnm'}:raise ValueError('Missing/incorrect result identity')
 for row in data['Rows']:
  if row['WarmupCalls']!=3 or row['MeasuredCalls']!=8 or len(row['Observations'])!=8:raise ValueError('Wrong fixed work count')
  for value in row['Observations']:
   if type(value['DecodeMs']) not in (int,float) or not math.isfinite(value['DecodeMs']) or value['DecodeMs']<=0 or type(value['ManagedAllocatedBytes']) is not int or value['ManagedAllocatedBytes']<0:raise ValueError('Invalid resource observation')
 return data

def kill_owned(proc):
 if proc is None:return True
 if proc.poll() is None:
  try:os.killpg(proc.pid,signal.SIGTERM)
  except ProcessLookupError:pass
  except PermissionError:
   # Still target only the directly owned parent if group signalling is refused.
   proc.terminate()
  try:proc.wait(timeout=1)
  except subprocess.TimeoutExpired:
   try:os.killpg(proc.pid,signal.SIGKILL)
   except ProcessLookupError:pass
   except PermissionError:proc.kill()
   try:proc.wait(timeout=3)
   except subprocess.TimeoutExpired:return False
 # Reap the owned parent BEFORE inspecting the group: Darwin can report EPERM
 # for its transient zombie group. An uninspectable group never counts as absent.
 deadline=time.monotonic()+2
 killed=False
 while True:
  proc.poll()
  try:os.killpg(proc.pid,0)
  except ProcessLookupError:return True
  except PermissionError:pass
  else:
   if not killed:
    try:os.killpg(proc.pid,signal.SIGKILL)
    except ProcessLookupError:return True
    except PermissionError:pass
    killed=True
  if time.monotonic()>=deadline:return False
  time.sleep(.02)

def run(args):
 if sha(args.registration)!=args.registration_sha256:raise ValueError('Registration pin mismatch')
 reg=json.loads(args.registration.read_text());verify(reg)
 if not args.execute:
  print(json.dumps({'execute':False,'verifiedFiles':len(reg['files']),'plannedVisits':12,'noProcessesDispatched':True}));return 0
 if not args.idle_note:raise ValueError('Record operator confirmation that LM Studio collection has ended and models are unloaded')
 args.out.mkdir(parents=True,exist_ok=False)
 started=time.monotonic();end=min(started+720,started+(dt.datetime.fromisoformat(reg['latestFinishUtc'])-dt.datetime.now(dt.timezone.utc)).total_seconds());work_end=end-15
 rows=[{'slot':i,'arm':arm,'status':'NotAttempted'} for i,arm in enumerate(reg['order'])]
 save(args.out/'attempts.json',rows);save(args.out/'admission.json',{'registrationSha256':args.registration_sha256,'operatorIdleConfirmation':args.idle_note,'startedUtc':dt.datetime.now(dt.timezone.utc).isoformat(),'fixedProcessSeconds':45,'wallSeconds':720,'cleanupReserveSeconds':15})
 env=os.environ.copy()
 for name in ['LEVIATHANTEXT_RUN_FITTING','LEVIATHANTEXT_RUN_CORPUS','LEVIATHANTEXT_RUN_LOCKED','LEVIATHAN_OLLAMA_LIVE']:env[name]='0'
 error=None;proc=None;group_absent=True
 try:
  for row in rows:
   if work_end-time.monotonic()<45:raise RuntimeError('Insufficient full process deadline; untouched visits retained')
   verify(reg)
   output=args.out/f"{row['slot']:02d}-{row['arm']}.json";stdout=output.with_suffix('.stdout.log');stderr=output.with_suffix('.rss.log')
   command=['/usr/bin/time','-l',reg['dotnet'],reg['harness'],'measure',reg['fixtures'],row['arm'],str(output)]
   row.update(status='InFlight',startedUtc=dt.datetime.now(dt.timezone.utc).isoformat(),argv=command);save(args.out/'attempts.json',rows)
   began=time.monotonic()
   try:
    with stdout.open('xb') as out,stderr.open('xb') as err:
     proc=subprocess.Popen(command,stdout=out,stderr=err,env=env,start_new_session=True)
     while proc.poll() is None:
      if time.monotonic()-began>45 or time.monotonic()>work_end:raise TimeoutError('Owned visit deadline')
      if stdout.stat().st_size>2_000_000 or stderr.stat().st_size>2_000_000:raise RuntimeError('Owned visit output exceeded bound')
      time.sleep(.1)
     if proc.returncode!=0:raise RuntimeError('Visit exited '+str(proc.returncode))
    check_result(output,row['arm']);row.update(status='Completed',resultSha256=sha(output),rssLogSha256=sha(stderr),stdoutSha256=sha(stdout),exitCode=proc.returncode)
   except BaseException as failure:
    row.update(status='Failed',error=type(failure).__name__+': '+str(failure));raise
   finally:
    group_absent=kill_owned(proc);row['ownedGroupAbsent']=group_absent;row['elapsedSeconds']=time.monotonic()-began;save(args.out/'attempts.json',rows)
    if not group_absent:raise RuntimeError('Owned process group cleanup unverified; no further visits')
 except BaseException as failure:error=type(failure).__name__+': '+str(failure)
 finally:group_absent=kill_owned(proc)
 closure=True
 try:verify(reg)
 except Exception as failure:closure=False;error=error or str(failure)
 summary={'protocol':reg['protocol'],'plannedVisits':12,'completedVisits':sum(x['status']=='Completed' for x in rows),'failedVisits':sum(x['status']=='Failed' for x in rows),'notAttemptedVisits':sum(x['status']=='NotAttempted' for x in rows),'inFlightVisits':sum(x['status']=='InFlight' for x in rows),'elapsedSeconds':time.monotonic()-started,'ownedProcessExited':proc is None or proc.poll() is not None,'ownedGroupAbsent':group_absent,'inputClosureVerified':closure,'error':error,'noModelsOrTraining':True}
 save(args.out/'summary.json',summary);print(json.dumps(summary));return 0 if error is None and closure and group_absent and summary['completedVisits']==12 else 1

if __name__=='__main__':
 p=argparse.ArgumentParser(description=__doc__);p.add_argument('--registration',type=Path,required=True);p.add_argument('--registration-sha256',required=True);p.add_argument('--out',type=Path,required=True);p.add_argument('--execute',action='store_true');p.add_argument('--idle-note');args=p.parse_args()
 def interrupted(number,frame):raise KeyboardInterrupt('Termination signal '+str(number))
 signal.signal(signal.SIGTERM,interrupted)
 raise SystemExit(run(args))
