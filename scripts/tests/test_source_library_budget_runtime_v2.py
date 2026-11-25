"""Generated two-instance logs and wire receipts only; no model/provider/fitting calls."""
import base64,copy,re,datetime as dt,hashlib,importlib.util,json,tempfile,unittest
from pathlib import Path
P=Path(__file__).resolve().parents[1]/'extract-source-library-budget-runtime-v2.py';spec=importlib.util.spec_from_file_location('budget_runtime',P);m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)
H=lambda b:hashlib.sha256(b).hexdigest()

class BudgetRuntimeTests(unittest.TestCase):
 def setUp(self):
  self.temp=tempfile.TemporaryDirectory();self.addCleanup(self.temp.cleanup);self.root=Path(self.temp.name);self.run=self.root/'run';self.run.mkdir();(self.run/'requests').mkdir();(self.run/'responses').mkdir()
  self.cohort={'protocol':'SL-MSS-FRAME-1','stimuli':[]};self.images={};self.lines=[]
  for i,source in enumerate(m.SOURCES):
   data=b'\x89PNG\r\n\x1a\n'+bytes([i]);self.images[source]=data
   for condition in ['full','roi']:self.cohort['stimuli'].append({'id':source+'--'+condition,'sourceSlug':source,'condition':condition,'role':'naturalMSS' if i<2 else 'print' if i<4 else 'blank','blankFamily':source[6:] if i>=4 else None,'mime':'image/png','sha256':H(data)})
  self.plan={'protocol':'SL-MSS-BUDGET-TRACE-1','stage':'budget-trace','plannedRequests':12,'maximumCampaignRequests':12,'identifiers':{'4096':'owned-low','8192':'owned-high'},'prompt':m.PROMPT,'promptSha256':H(m.PROMPT.encode()),'contextLength':32768,'maxParallelPredictions':1,'temperature':0,'topP':1,'seed':42,'maxOutputTokens':16000,'requestDeadlineSeconds':240,'cleanupReserveSeconds':120,'modelPath':'/generated/model.gguf','modelSha256':'a'*64,'projectorPath':'/generated/mmproj.gguf','projectorSha256':'b'*64,'sdkTreeSha256':'c'*64,'lmsExecutableSha256':'d'*64,'campaignStartedUtc':'2026-11-06T19:00:00Z','slots':[]}
  self.rows=[];self.cleanup=[]
  for arm,budget in enumerate([4096,8192]):
   identifier=self.plan['identifiers'][str(budget)];hour=13;minute=arm*10;stamp=lambda seconds:f'2026-11-06 {hour:02}:{minute+seconds//60:02}:{seconds%60:02}'
   admission={'identifier':identifier,'imageTokenBudget':budget,'loadStartedUtc':f'2026-11-06T19:{minute:02}:01.500+00:00','logClockLowerBoundUtc':f'2026-11-06T19:{minute:02}:01+00:00'};self.write(f'load-{budget}-admission.json',admission)
   override={'enabled':True,'disabledParameters':['--image-max-tokens'],'overrideParameters':[{'key':'--image-max-tokens','value':str(budget)}],'excludeAllConfig':False}
   actual={'identifier':identifier,'imageTokenBudget':budget,'overrideEchoMatched':True,'engineConfigFileModeDisabled':True,'modelPath':self.plan['modelPath'],'contextLength':32768,'actualLoadConfig':{'contextLength':32768,'maxParallelPredictions':1,'llamaCppArgumentsOverride':override},'nativeLoaded':[{'identifier':identifier,'engineConfigFileEnabled':False,'parallel':1}]};self.write(f'load-{budget}.json',actual)
   self.lines += [f'[{stamp(2)}][DEBUG] llama_model_loader: loaded meta data with 30 key-value pairs and 399 tensors from /generated/model.gguf (version GGUF V3 (latest))\n','load_hparams: projector: qwen3vl_merger\n','load_hparams: image_size: 768\n','load_hparams: patch_size: 16\n','load_hparams: n_merge: 2\n','load_hparams: image_min_pixels: 8192\n',f'load_hparams: image_max_pixels: {budget*1024}\n',f'[{stamp(3)}][DEBUG] load_tensors: loaded 352 tensors from /generated/mmproj.gguf\n']
   for i,source in enumerate(m.SOURCES if arm==0 else list(reversed(m.SOURCES))):
    item=next(s for s in self.cohort['stimuli'] if s['sourceSlug']==source and s['condition']=='full');slot=len(self.rows);row={key:item[key] for key in ['sourceSlug','condition','role','blankFamily','mime']};row.update(slot=slot,stimulusId=item['id'],stage='budget-trace',imageTokenBudget=budget,modelIdentifier=identifier,status='Completed',httpStatus=200,finish_reason='stop',raw_text='GENERATED_FINAL',startedUtc=f'2026-11-06T19:{minute+(10+i*10)//60:02}:{(10+i*10)%60:02}+00:00',elapsedSeconds=5,imageSha256=item['sha256'])
    self.plan['slots'].append({k:v for k,v in row.items() if k not in ['httpStatus','finish_reason','raw_text','startedUtc','elapsedSeconds','imageSha256']})
    body={'model':identifier,'messages':[{'role':'user','content':[{'type':'text','text':m.PROMPT},{'type':'image_url','image_url':{'url':'data:image/png;base64,'+base64.b64encode(self.images[source]).decode()}}]}],'temperature':0,'top_p':1,'seed':42,'max_tokens':16000,'stream':False};response={'choices':[{'finish_reason':'stop','message':{'content':row['raw_text']}}]};req=self.run/'requests'/f'{slot:03}.json';res=self.run/'responses'/f'{slot:03}.json';req.write_text(json.dumps(body));res.write_text(json.dumps(response));row.update(requestSha256=m.sha(req),responseSha256=m.sha(res));self.rows.append(row)
    x,y=(64,64) if budget==4096 else (64,96) if item['role']=='print' else (64,128);tokens=x*y;chunks=tokens//2048
    self.lines += [f'[{stamp(10+i*10)}][INFO][{identifier}] Running chat completion\n','preproc_out has 1 entries, grid_x = 0, grid_y = 0, has_overview = 0\n',f'image_tokens->nx = {x}\n',f'image_tokens->ny = {y}\n','batch_f32 size = 1\n']+[f'decoding image batch {j+1}/{chunks}, n_tokens_batch = 2048\n' for j in range(chunks)]
   self.cleanup.append({'identifier':identifier,'verified':True,'ownedAbsent':True,'sdkOwnedAbsent':True,'loadSettlementKnown':True,'sdkUnloadSucceeded':True})
  self.log=self.root/'generated.1.log';self.log.write_text(''.join(self.lines));self.cohortpath=self.root/'cohort.json';self.planpath=self.run/'plan.json';self.ledgerpath=self.run/'attempts.json';self.independent=self.root/'independent.json';self.cli=self.root/'fake-lms';self.cli.write_text('generated-native-cli');self.plan['lmsExecutableSha256']=m.sha(self.cli);self.independent.write_text(json.dumps({'nativeExitCode':0,'loadedModels':[],'verifiedUtc':'2026-11-06T19:12:00+00:00','command':[str(self.cli),'ps','--json']}));self.save()
 def write(self,name,value):(self.run/name).write_text(json.dumps(value))
 def save(self):
  self.cohortpath.write_text(json.dumps(self.cohort));self.plan['cohortSha256']=m.sha(self.cohortpath);self.planpath.write_text(json.dumps(self.plan));self.ledgerpath.write_text(json.dumps(self.rows));self.write('cleanup.json',self.cleanup);self.write('summary.json',{'protocol':'SL-MSS-BUDGET-TRACE-1','plannedRequests':12,'success':True,'receiptErrors':[],'cleanup':self.cleanup,'pendingLoadUnknown':False,'inputClosureVerified':True});self.write('input-closure.json',{'verified':True}|{k:self.plan[k] for k in ['cohortSha256','modelSha256','projectorSha256','sdkTreeSha256','lmsExecutableSha256']})
 def audit(self,**overrides):
  self.save();args=dict(planpath=self.planpath,plansha=m.sha(self.planpath),ledgerpath=self.ledgerpath,ledgersha=m.sha(self.ledgerpath),cohortpath=self.cohortpath,cohortsha=m.sha(self.cohortpath),logpaths=[self.log],out=self.root/'audit',independent=self.independent,independent_sha=m.sha(self.independent));args.update(overrides);return m.audit(**args)
 def test_twelve_two_instance_records_load_sections_pair_gates_and_closure_pass(self):
  result=self.audit();self.assertTrue(result['complete']);self.assertTrue(result['appliedBudgetProven']);self.assertEqual(12,len(result['records']));self.assertEqual(12,len(result['outcomes']));self.assertFalse(result['qualityAcceptanceAsserted']);self.assertEqual(8388608,result['arms']['8192']['loadFields']['image_max_pixels']);self.assertTrue(all(p['passed'] for p in result['pairs']))
 def test_partial_failed_arm_retains_all_twelve_outcomes_without_false_proof(self):
  self.rows[2]['status']='Failed';self.rows[2].pop('raw_text');result=self.audit();self.assertFalse(result['appliedBudgetProven']);self.assertEqual(12,result['plannedRequests']);self.assertEqual(12,len(result['outcomes']));self.assertEqual(1,result['statusCounts']['Failed'])
 def test_no_independent_cleanup_permits_diagnostics_but_never_proof(self):
  result=self.audit(independent=None,independent_sha=None);self.assertTrue(result['complete']);self.assertFalse(result['independentFinalCleanupVerified']);self.assertFalse(result['appliedBudgetProven'])
 def test_wrong_actual_cap_or_patch_load_fields_fail(self):
  self.log.write_text(self.log.read_text().replace('image_max_pixels: 8388608','image_max_pixels: 4194304'));result=self.audit();self.assertFalse(result['appliedBudgetProven']);self.assertFalse(result['arms']['8192']['loadMetadataVerified'])
 def test_both_exact_custom_cap_annotations_preserve_all_twelve_proofs(self):
  self.log.write_text(re.sub(r'(image_max_pixels: \d+)',r'\1 (custom value)',self.log.read_text()));result=self.audit();self.assertTrue(result['complete']);self.assertTrue(result['appliedBudgetProven']);self.assertEqual(12,len(result['records']));self.assertEqual(4194304,result['arms']['4096']['loadFields']['image_max_pixels']);self.assertEqual(8388608,result['arms']['8192']['loadFields']['image_max_pixels'])
 def test_malformed_custom_cap_annotation_retains_denominator_without_proof(self):
  self.log.write_text(self.log.read_text().replace('image_max_pixels: 8388608','image_max_pixels: 8388608 (custom value) trailing'));result=self.audit();self.assertFalse(result['complete']);self.assertFalse(result['appliedBudgetProven']);self.assertEqual(12,len(result['outcomes']));self.assertEqual(12,result['normalStops'])
 def test_annotated_wrong_cap_is_not_accepted_by_syntax_alone(self):
  self.log.write_text(self.log.read_text().replace('image_max_pixels: 8388608','image_max_pixels: 4194304 (custom value)'));result=self.audit();self.assertFalse(result['appliedBudgetProven']);self.assertFalse(result['arms']['8192']['loadMetadataVerified'])
 def rewrite_grid(self,slot,x,y):
  row=self.rows[slot];local=dt.datetime.fromisoformat(row['startedUtc']).astimezone(__import__('zoneinfo').ZoneInfo('America/Chicago')).strftime('%Y-%m-%d %H:%M:%S');marker=f"[{local}][INFO][{row['modelIdentifier']}] Running chat completion\n";text=self.log.read_text();start=text.index(marker);nextmatch=re.search(r'^\[[^]]+\]\[INFO\]',text[start+len(marker):],re.M);end=start+len(marker)+nextmatch.start() if nextmatch else len(text);block=text[start:end];block=re.sub(r'image_tokens->nx = \d+',f'image_tokens->nx = {x}',block);block=re.sub(r'image_tokens->ny = \d+',f'image_tokens->ny = {y}',block);block=re.sub(r'decoding image batch [^\n]*\n','',block);tokens=x*y;parts=[min(2048,tokens-i) for i in range(0,tokens,2048)];block+=''.join(f'decoding image batch {i+1}/{len(parts)}, n_tokens_batch = {n}\n' for i,n in enumerate(parts));self.log.write_text(text[:start]+block+text[end:])
 def test_valid_but_subthreshold_blank_ratio_fails_after_all_runtime_records_verify(self):
  self.rewrite_grid(6,64,115);result=self.audit();self.assertTrue(result['complete']);self.assertEqual(12,len(result['records']));self.assertFalse(result['appliedBudgetProven']);self.assertFalse(next(p for p in result['pairs'] if p['sourceSlug']=='blank-textured')['passed'])
 def test_valid_unchanged_print_grid_fails_without_hiding_the_pair(self):
  self.rewrite_grid(8,64,64);result=self.audit();self.assertTrue(result['complete']);self.assertFalse(result['appliedBudgetProven']);self.assertFalse(next(p for p in result['pairs'] if p['sourceSlug']=='greek-simplicius-in-phys-150')['passed'])
 def test_exact_integer_eighteen_tenths_ratio_passes_without_rounding(self):
  self.rewrite_grid(5,50,80);self.rewrite_grid(6,60,120);result=self.audit();self.assertTrue(result['complete']);self.assertTrue(result['appliedBudgetProven']);self.assertEqual(1.8,next(p for p in result['pairs'] if p['sourceSlug']=='blank-textured')['ratio'])
 def test_actual_sdk_or_native_parallel_four_refuses_qualification(self):
  p=self.run/'load-8192.json';value=json.loads(p.read_text());value['nativeLoaded'][0]['parallel']=4;p.write_text(json.dumps(value));result=self.audit();self.assertFalse(result['appliedBudgetProven']);self.assertTrue(result['errors'])
 def test_wrong_wire_prompt_refuses_even_when_request_hash_recomputed(self):
  p=self.run/'requests/000.json';value=json.loads(p.read_text());value['messages'][0]['content'][0]['text']='extra hint';p.write_text(json.dumps(value));self.rows[0]['requestSha256']=m.sha(p);result=self.audit();self.assertFalse(result['appliedBudgetProven']);self.assertTrue(result['errors'])
 def test_wrong_response_receipt_or_text_refuses(self):
  p=self.run/'responses/000.json';p.write_text('{}');result=self.audit();self.assertFalse(result['appliedBudgetProven'])
 def test_unknown_or_duplicate_slot_identity_refuses(self):
  self.rows[1]=copy.deepcopy(self.rows[0]);self.assertRaises(m.BudgetError,self.audit)
 def test_primary_cleanup_or_closure_missing_never_passes(self):
  self.cleanup[1]['loadSettlementKnown']=False;result=self.audit();self.assertFalse(result['primaryCleanupVerified']);self.assertFalse(result['appliedBudgetProven'])
 def test_model_outputs_and_references_are_not_copied_to_proof(self):
  result=self.audit();self.assertNotIn('GENERATED_FINAL',json.dumps(result));self.assertNotIn('raw_text',json.dumps(result))
 def test_existing_output_and_wrong_input_digest_refuse(self):
  out=self.root/'audit';out.mkdir();(out/'preserve').write_text('onlycopy');self.assertRaises(m.BudgetError,self.audit);self.assertEqual('onlycopy',(out/'preserve').read_text());self.assertRaises(ValueError,self.audit,out=self.root/'badsha',plansha='0'*64)

 def test_prerun_or_wrong_binary_independent_cleanup_is_not_final_verification(self):
  value=json.loads(self.independent.read_text());value['verifiedUtc']='2026-11-06T18:00:00Z';self.independent.write_text(json.dumps(value));result=self.audit();self.assertFalse(result['independentFinalCleanupVerified']);self.assertFalse(result['appliedBudgetProven'])
 def test_changed_final_check_binary_is_not_the_registered_native_verifier(self):
  self.cli.write_text('different CLI after primary closure');result=self.audit();self.assertTrue(result['complete'] is False or result['independentFinalCleanupVerified'] is False);self.assertFalse(result['appliedBudgetProven'])

 def test_failed_primary_summary_or_receipt_errors_cannot_pass_complete_grid_evidence(self):
  for i,change in enumerate([{'success':False},{'receiptErrors':[{'file':'generated.json','errorType':'OSError'}]}]):
   self.save();p=self.run/'summary.json';value=json.loads(p.read_text());value.update(change);p.write_text(json.dumps(value));result=m.audit(self.planpath,m.sha(self.planpath),self.ledgerpath,m.sha(self.ledgerpath),self.cohortpath,m.sha(self.cohortpath),[self.log],self.root/f'failed-primary-{i}',independent=self.independent,independent_sha=m.sha(self.independent));self.assertTrue(result['complete']);self.assertFalse(result['primaryRunSuccess']);self.assertFalse(result['appliedBudgetProven'])
if __name__=='__main__':unittest.main()
