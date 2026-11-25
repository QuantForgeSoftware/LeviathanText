"""Generated fake process controls only; no actual image-resource measurement/model/provider."""
import datetime as dt,importlib.util,json,os,subprocess,tempfile,unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch
path=Path(__file__).with_name('run-resource.py');spec=importlib.util.spec_from_file_location('resource_runner',path);r=importlib.util.module_from_spec(spec);spec.loader.exec_module(r)
class ResourceRunnerTests(unittest.TestCase):
 def fixture(self,root,fail=False):
  exe=root/'fake-dotnet'
  exe.write_text('''#!/usr/bin/env python3
import json,sys,os
from pathlib import Path
assert all(os.environ.get(n)=='0' for n in ['LEVIATHANTEXT_RUN_FITTING','LEVIATHANTEXT_RUN_CORPUS','LEVIATHANTEXT_RUN_LOCKED','LEVIATHAN_OLLAMA_LIVE'])
arm=sys.argv[4]
'''+("if arm=='candidate':raise SystemExit(7)\n" if fail else '')+'''Path(sys.argv[5]).write_text(json.dumps({'Arm':arm,'Rows':[{'Format':f,'WarmupCalls':3,'MeasuredCalls':8,'Observations':[{'DecodeMs':1.0,'ManagedAllocatedBytes':42} for _ in range(8)]} for f in ['tiff','qoi','tga','pnm']]}))
''');exe.chmod(0o700)
  harness=root/'harness';harness.write_text('generated fake, not an image benchmark')
  reg={'protocol':'PERMISSIVE-IMAGING-RESOURCE-1','order':['baseline','candidate','candidate','baseline']*3,'latestFinishUtc':(dt.datetime.now(dt.timezone.utc)+dt.timedelta(minutes=5)).isoformat(),'dotnet':str(exe),'harness':str(harness),'fixtures':str(root),'files':[{'path':str(p),'sha256':r.sha(p)} for p in [exe,harness]]}
  registration=root/'registration.json';registration.write_text(json.dumps(reg))
  return SimpleNamespace(registration=registration,registration_sha256=r.sha(registration),out=root/'visits',execute=True,idle_note='Generated fake-process control only'),reg
 def test_default_preflight_has_no_processes_or_output_directory(self):
  with tempfile.TemporaryDirectory() as d:
   args,_=self.fixture(Path(d));args.execute=False
   with patch.object(r.subprocess,'Popen',side_effect=AssertionError('No process may run')):self.assertEqual(0,r.run(args))
   self.assertFalse(args.out.exists())
 def test_twelve_fixed_fake_visits_preserve_order_work_counts_and_owned_cleanup(self):
  with tempfile.TemporaryDirectory() as d:
   args,reg=self.fixture(Path(d));self.assertEqual(0,r.run(args));rows=json.loads((args.out/'attempts.json').read_text())
   self.assertEqual(reg['order'],[x['arm'] for x in rows]);self.assertEqual(['Completed']*12,[x['status'] for x in rows]);self.assertTrue(all(x['ownedGroupAbsent'] for x in rows))
 def test_failed_fake_visit_stops_with_full_remaining_denominator_and_no_retry(self):
  with tempfile.TemporaryDirectory() as d:
   args,_=self.fixture(Path(d),True);self.assertEqual(1,r.run(args));s=json.loads((args.out/'summary.json').read_text())
   self.assertEqual((1,1,10),(s['completedVisits'],s['failedVisits'],s['notAttemptedVisits']));self.assertTrue(s['ownedGroupAbsent'])
 def test_expired_campaign_dispatches_no_process(self):
  with tempfile.TemporaryDirectory() as d:
   args,reg=self.fixture(Path(d));reg['latestFinishUtc']=(dt.datetime.now(dt.timezone.utc)-dt.timedelta(seconds=1)).isoformat();args.registration.write_text(json.dumps(reg));args.registration_sha256=r.sha(args.registration)
   with patch.object(r.subprocess,'Popen',side_effect=AssertionError('No dispatch')):self.assertEqual(1,r.run(args))
   self.assertEqual(12,json.loads((args.out/'summary.json').read_text())['notAttemptedVisits'])
 def test_changed_pin_refuses_before_output_or_dispatch(self):
  with tempfile.TemporaryDirectory() as d:
   args,reg=self.fixture(Path(d));Path(reg['harness']).write_text('changed')
   with self.assertRaises(ValueError):r.run(args)
   self.assertFalse(args.out.exists())
 def test_duplicate_format_or_boolean_metrics_never_satisfy_result_admission(self):
  with tempfile.TemporaryDirectory() as d:
   path=Path(d)/'result.json'
   original={'Arm':'baseline','Rows':[{'Format':f,'WarmupCalls':3,'MeasuredCalls':8,'Observations':[{'DecodeMs':1.0,'ManagedAllocatedBytes':42} for _ in range(8)]} for f in ['tiff','qoi','tga','pnm']]}
   import copy
   for variant in ['duplicate','bool-time','bool-allocation','negative']:
    data=copy.deepcopy(original)
    if variant=='duplicate':data['Rows'][1]['Format']='tiff'
    elif variant=='bool-time':data['Rows'][0]['Observations'][0]['DecodeMs']=True
    elif variant=='bool-allocation':data['Rows'][0]['Observations'][0]['ManagedAllocatedBytes']=True
    else:data['Rows'][0]['Observations'][0]['ManagedAllocatedBytes']=-1
    path.write_text(json.dumps(data))
    with self.subTest(variant=variant),self.assertRaises(ValueError):r.check_result(path,'baseline')
 def test_owned_sleeping_process_group_is_terminated(self):
  p=subprocess.Popen(['/bin/sleep','20'],start_new_session=True)
  try:self.assertTrue(r.kill_owned(p));self.assertIsNotNone(p.poll())
  finally:r.kill_owned(p)
if __name__=='__main__':unittest.main()
