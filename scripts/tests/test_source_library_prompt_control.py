"""Generated images/GGUF magic and recording commands only. No real model/provider."""
import importlib.util,json
from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[1]
def module(name,path):
 spec=importlib.util.spec_from_file_location(name,path);result=importlib.util.module_from_spec(spec);spec.loader.exec_module(result);return result
p=module('prompt_control',ROOT/'run-source-library-prompt-control.py')
legacy=module('framing_generated_fixtures',ROOT/'tests/test_source_library_framing.py')

class Commands(legacy.Commands):
 def run(self,argv,timeout):
  if argv[0]!=str(self.args.curl):return super().run(argv,timeout)
  self.calls.append((argv,timeout));self.http_count+=1
  if self.on_http:self.on_http()
  result={'argv':argv,'exitCode':0,'stdout':str(self.http),'stderr':'','failure':None}
  if self.http_count==self.timeout_at:result['failure']='command-deadline';return result
  index=int(Path(argv[argv.index('--output')+1]).stem);item=self.stimuli[index//2]
  arm=(['original','candidate'] if (index//2)%2==0 else ['candidate','original'])[index%2]
  body=json.loads(Path(argv[argv.index('--data-binary')+1][1:]).read_text())
  assert body['messages'][0]['content'][0]['text']==p.PROMPTS[arm]
  assert body['messages'][0]['content'][1]['image_url']['url'].startswith('data:'+item['mime']+';base64,')
  text=('No text is visible.' if arm=='original' else self.blank_text) if item['expectedEmpty'] else 'generated Ω'
  Path(argv[argv.index('--output')+1]).write_text(json.dumps({'choices':[{'finish_reason':self.reason,'message':{'content':text}}]}))
  return result

class PromptControlTests(unittest.TestCase):
 def setUp(self):
  self.fixture=legacy.FramingTests('test_default_preflight_no_process_or_network');self.fixture.setUp();self.addCleanup(self.fixture.doCleanups)
  for name in ['root','items','manifest','model','projector','lms','curl']:setattr(self,name,getattr(self.fixture,name))
  a=self.fixture.args
  self.args=p.arguments(['--cohort',str(a.cohort),'--cohort-sha256',a.cohort_sha256,'--model-path',str(a.model_path),'--model-sha256',a.model_sha256,'--projector-path',str(a.projector_path),'--projector-sha256',a.projector_sha256,'--out',str(self.root/'prompt-control'),'--lms',str(a.lms),'--curl',str(a.curl)])
 def engine(self,writer=p.base.atomic_json):
  commands=Commands(self.args,self.items);return commands,p.PromptReplay(self.args,commands,writer=writer)
 def summary(self):return json.loads((self.args.out/'summary.json').read_text())
 def test_default_preflight_exact24_no_process(self):
  commands,engine=self.engine();self.assertEqual(0,engine.run());self.assertEqual([],commands.calls)
  self.assertEqual({'NotAttempted':24},self.summary()['statusCounts']);self.assertEqual(24,self.summary()['plannedRequests'])
  plan=json.loads((self.args.out/'plan.json').read_text());self.assertEqual('SL-MSS-PROMPT-1',plan['protocol']);self.assertEqual(p.PROMPTS,plan['prompts'])
 def test_counterbalanced12_each_arm_and_original_prompt_unchanged(self):
  rows=p.ordered_slots(self.items,'generated')
  self.assertEqual(24,len(rows));self.assertEqual(12,sum(r['arm']=='original' for r in rows))
  self.assertEqual(['original','candidate','candidate','original'],[r['arm'] for r in rows[:4]])
  for item in self.items:self.assertEqual({'original','candidate'},{r['arm'] for r in rows if r['stimulusId']==item['id']})
  self.assertEqual(p.base.PROMPT,p.PROMPTS['original']);self.assertEqual(p.base.PROMPT+'\nIf no text is visible, return an empty string.',p.PROMPTS['candidate'])
 def test_actual24_payloads_mime_prompt_and_ownedcleanup(self):
  self.args.execute=True;commands,engine=self.engine();self.assertEqual(0,engine.run());self.assertEqual(24,commands.http_count)
  summary=self.summary();self.assertEqual({'Completed':24},summary['statusCounts']);self.assertTrue(summary['cleanup']['verified']);self.assertFalse(summary['qualityAcceptanceAsserted'])
  ledger=json.loads((self.args.out/'attempts.json').read_text());self.assertEqual(4,sum(r['role']=='blank' and r['raw_text']=='' for r in ledger));self.assertIsNone(engine.active_arm)
 def test_missing_arm_cannot_construct_payload(self):
  commands,engine=self.engine()
  with self.assertRaises(p.base.ReplayError):engine.payload('generated',b'\xff\xd8\xff')
 def test_wrong_arm_hash_rejected_before_http(self):
  commands,engine=self.engine();engine.out.mkdir();(engine.out/'requests').mkdir();(engine.out/'responses').mkdir();engine.prepare();row=engine.slots[0];row['promptSha256']='f'*64
  with self.assertRaisesRegex(p.base.ReplayError,'drift'):engine.request(row)
  self.assertEqual([],commands.calls)
 def test_unknown_transport_failure_aborts_with_full24denominator(self):
  self.args.execute=True;commands,engine=self.engine();commands.timeout_at=2;self.assertEqual(1,engine.run());self.assertEqual(2,commands.http_count)
  self.assertEqual({'Completed':1,'Failed':1,'NotAttempted':22},self.summary()['statusCounts']);self.assertTrue(self.summary()['cleanup']['verified'])
 def test_receipt_failure_after_load_still_physically_unloads(self):
  self.args.execute=True
  def writer(path,value):
   if path.name=='service-loaded.json':raise OSError('generated')
   p.base.atomic_json(path,value)
  commands,engine=self.engine(writer);self.assertEqual(1,engine.run());self.assertEqual(0,commands.http_count);self.assertFalse(commands.active);self.assertTrue(self.summary()['cleanup']['verified'])
 def test_foreign_model_untouched(self):
  self.args.execute=True;commands,engine=self.engine();commands.foreign=True;self.assertEqual(1,engine.run());self.assertEqual(0,commands.http_count);self.assertFalse(any(argv[1]=='unload' for argv,_ in commands.calls))
 def test_refuses_framing_replication_mode(self):
  a=self.fixture.args
  with self.assertRaises((SystemExit,p.base.ReplayError)):p.arguments(['--cohort',str(a.cohort),'--cohort-sha256',a.cohort_sha256,'--model-path',str(a.model_path),'--model-sha256',a.model_sha256,'--projector-path',str(a.projector_path),'--projector-sha256',a.projector_sha256,'--out',str(self.root/'bad'),'--stage','replication'])

if __name__=='__main__':unittest.main()
