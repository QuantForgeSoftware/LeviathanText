"""Generated RGB images and fake commands only; no real lms/curl/model/provider."""
import copy
import datetime as dt
import importlib.util
import io
import json
from pathlib import Path
import tempfile
import unittest
from PIL import Image

PATH=Path(__file__).resolve().parents[1]/'run-source-library-framing.py'
spec=importlib.util.spec_from_file_location('framing',PATH)
f=importlib.util.module_from_spec(spec)
spec.loader.exec_module(f)


class Commands:
    def __init__(self,args,stimuli):
        self.args,self.stimuli=args,stimuli
        self.calls=[]
        self.identifier=None
        self.active=False
        self.foreign=False
        self.failed_unload=False
        self.timeout_at=None
        self.http=200
        self.reason='stop'
        self.blank_text=''
        self.http_count=0
        self.on_http=None

    def run(self,argv,timeout):
        self.calls.append((argv,timeout))
        result={'argv':argv,'exitCode':0,'stdout':'','stderr':'','failure':None}
        if argv[0]==str(self.args.curl):
            self.http_count+=1
            if self.on_http:self.on_http()
            if self.http_count==self.timeout_at:
                result['failure']='command-deadline'
                return result
            index=int(Path(argv[argv.index('--output')+1]).stem)
            item=self.stimuli[index] if index<12 else list(reversed(self.stimuli))[index-12] if index<24 else self.stimuli[index-24]
            request=json.loads(Path(argv[argv.index('--data-binary')+1][1:]).read_text())
            url=request['messages'][0]['content'][1]['image_url']['url']
            assert url.startswith('data:'+item['mime']+';base64,')
            assert request['messages'][0]['content'][0]['text']==f.base.PROMPT
            text=self.blank_text if item['expectedEmpty'] else 'generated Ω'
            Path(argv[argv.index('--output')+1]).write_text(json.dumps({'choices':[{'finish_reason':self.reason,'message':{'content':text}}]}))
            result['stdout']=str(self.http)
        elif argv[1]=='load':
            self.identifier=argv[argv.index('--identifier')+1]
            self.active=True
        elif argv[1]=='unload':
            assert argv[2]==self.identifier
            if self.failed_unload:result['exitCode']=1
            else:self.active=False
        elif argv[1]=='ps':
            loaded=[{'identifier':self.identifier,'path':str(self.args.model_path),'vision':True,'contextLength':32768}] if self.active else []
            if self.foreign:loaded.append({'identifier':'foreign-do-not-unload'})
            result['stdout']=json.dumps(loaded)
        else:raise AssertionError(argv)
        return result


class FramingTests(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root=Path(self.temp.name)
        self.items=[]
        for index,(slug,role) in enumerate(f.SOURCES.items()):
            source=self.root/(slug+('.png' if role=='blank' else '.jpg'))
            im=Image.new('RGB',(12,10),(30+index*20,60+index*10,100+index*5))
            im.save(source)
            im.close()
            data=source.read_bytes()
            with Image.open(source) as original:
                original.load()
                pixels=original.tobytes()
                roi=self.root/(slug+'-roi.png')
                crop=original.crop((2,1,10,9))
                crop.save(roi)
                crop_pixels=crop.tobytes()
                crop.close()
            pair=[]
            for condition,path,box,rgb in [('full',source,[0,0,12,10],pixels),('roi',roi,[2,1,10,9],crop_pixels)]:
                body=path.read_bytes()
                pair.append({'id':slug+'-'+condition,'sourceSlug':slug,'condition':condition,'role':role,
                             'blankFamily':slug.removeprefix('blank-') if role=='blank' else None,
                             'mime':'image/png' if path.suffix=='.png' else 'image/jpeg','path':str(path),
                             'sha256':f.base.digest(body),'encodedBytes':len(body),'width':box[2]-box[0],'height':box[3]-box[1],
                             'sourcePath':str(source),'sourceSha256':f.base.digest(data),'sourceWidth':12,'sourceHeight':10,
                             'decodedRgbSha256':f.base.digest(rgb),'sourceDecodedRgbSha256':f.base.digest(pixels),
                             'transform':dict(type='integer-crop',x0=box[0],y0=box[1],x1=box[2],y1=box[3],scaleX=1,scaleY=1),
                             'referenceSha256':None if role=='blank' else 'a'*64,'expectedEmpty':role=='blank'})
            self.items.extend(pair if index%2==0 else list(reversed(pair)))
        self.manifest=self.root/'cohort.json'
        self.write_manifest()
        self.model,self.projector=self.root/'model.gguf',self.root/'projector.gguf'
        self.model.write_bytes(b'GGUFgenerated-model')
        self.projector.write_bytes(b'GGUFgenerated-projector')
        self.lms,self.curl=self.root/'fake-lms',self.root/'fake-curl'
        self.lms.write_text('not executed')
        self.curl.write_text('not executed')
        self.args=f.arguments(['--cohort',str(self.manifest),'--cohort-sha256',f.base.digest(self.manifest.read_bytes()),
                              '--model-path',str(self.model),'--model-sha256',f.base.digest(self.model.read_bytes()),
                              '--projector-path',str(self.projector),'--projector-sha256',f.base.digest(self.projector.read_bytes()),
                              '--out',str(self.root/'screen'),'--lms',str(self.lms),'--curl',str(self.curl)])

    def write_manifest(self):
        self.manifest.write_text(json.dumps({'protocol':f.PROTOCOL,'stimuli':self.items}))
        if hasattr(self,'args'):self.args.cohort_sha256=f.base.digest(self.manifest.read_bytes())

    def engine(self,writer=f.base.atomic_json):
        commands=Commands(self.args,self.items)
        return commands,f.FramingReplay(self.args,commands,writer=writer)

    def summary(self):return json.loads((self.args.out/'summary.json').read_text())

    def test_default_preflight_no_process_or_network(self):
        commands,engine=self.engine()
        self.assertEqual(0,engine.run())
        self.assertEqual([],commands.calls)
        self.assertEqual({'NotAttempted':12},self.summary()['statusCounts'])
        self.assertEqual(36,self.summary()['maximumCampaignRequests'])

    def test_screen12_correct_mimes_and_owned_cleanup(self):
        self.args.execute=True
        commands,engine=self.engine()
        self.assertEqual(0,engine.run())
        self.assertEqual(12,commands.http_count)
        self.assertEqual({'Completed':12},self.summary()['statusCounts'])
        self.assertTrue(self.summary()['cleanup']['verified'])
        self.assertFalse(self.summary()['numericOrRuntimeGatePassed'])
        plan=json.loads((self.args.out/'plan.json').read_text())
        self.assertEqual(12,len(plan['slots']))
        self.assertEqual([1]*12,[x['repetition'] for x in plan['slots']])
        for argv,_ in commands.calls:
            if argv[0]==str(self.curl):
                self.assertNotIn('--location',argv)
                self.assertEqual(f.base.ENDPOINT,argv[-1])

    def test_blank_fabrication_does_not_skip_remaining_screen_slots(self):
        self.args.execute=True
        commands,engine=self.engine()
        commands.blank_text='generated fabricated words'
        self.assertEqual(0,engine.run())  # Transport-only completion, not gate approval.
        self.assertEqual(12,commands.http_count)
        self.assertFalse(self.summary()['numericOrRuntimeGatePassed'])

    def test_invalid_mime_crop_pixels_or_transform_refuses_before_load(self):
        mutations=[lambda i:i.update(mime='image/png'),lambda i:i['transform'].update(x1=20),
                   lambda i:i.update(decodedRgbSha256='0'*64),lambda i:i['transform'].update(scaleX=2)]
        original=copy.deepcopy(self.items)
        for index,change in enumerate(mutations):
            with self.subTest(index=index):
                self.items=copy.deepcopy(original)
                change(self.items[0])
                self.write_manifest()
                self.args.out=self.root/f'bad-{index}'
                commands,engine=self.engine()
                self.assertEqual(1,engine.run())
                self.assertEqual([],commands.calls)

    def test_missing_duplicate_case_or_changed_encoded_bytes_refuses(self):
        original=copy.deepcopy(self.items)
        for index in range(3):
            self.items=copy.deepcopy(original)
            if index==0:self.items.pop()
            elif index==1:self.items[-1]=copy.deepcopy(self.items[0])
            else:Path(self.items[0]['path']).write_bytes(b'changed')
            self.write_manifest()
            self.args.out=self.root/f'integrity-{index}'
            commands,engine=self.engine()
            self.assertEqual(1,engine.run())
            self.assertEqual([],commands.calls)

    def test_oversized_pixel_header_rejected_before_decode(self):
        self.items[0]['sourceWidth']=80_000_001
        self.write_manifest()
        commands,engine=self.engine()
        self.assertEqual(1,engine.run())
        self.assertEqual([],commands.calls)

    def test_unknown_transport_failure_aborts_no_retry(self):
        self.args.execute=True
        commands,engine=self.engine()
        commands.timeout_at=2
        self.assertEqual(1,engine.run())
        self.assertEqual(2,commands.http_count)
        self.assertEqual({'Completed':1,'Failed':1,'NotAttempted':10},self.summary()['statusCounts'])
        self.assertTrue(self.summary()['cleanup']['verified'])

    def test_http_auth_and_redirect_fail_closed(self):
        for code in (302,401,403):
            self.args.out=self.root/f'http-{code}'
            self.args.execute=True
            commands,engine=self.engine()
            commands.http=code
            self.assertEqual(1,engine.run())
            self.assertEqual(1,commands.http_count)
            self.assertTrue(self.summary()['cleanup']['verified'])

    def test_failed_unload_never_success(self):
        self.args.execute=True
        commands,engine=self.engine()
        commands.failed_unload=True
        self.assertEqual(1,engine.run())
        self.assertFalse(self.summary()['cleanup']['verified'])

    def test_loaded_receipt_failure_blocks_inference_but_unloads(self):
        self.args.execute=True
        def writer(path,value):
            if path.name=='service-loaded.json':raise OSError('generated receipt failure')
            f.base.atomic_json(path,value)
        commands,engine=self.engine(writer)
        self.assertEqual(1,engine.run())
        self.assertEqual(0,commands.http_count)
        self.assertTrue(self.summary()['cleanup']['verified'])

    def test_final_attempt_write_failure_does_not_skip_cleanup(self):
        self.args.execute=True
        fail=[False]
        def writer(path,value):
            if fail[0] and path.name=='attempts.json':raise OSError('generated final disk error')
            f.base.atomic_json(path,value)
        commands,engine=self.engine(writer)
        commands.on_http=lambda:fail.__setitem__(0,True)
        self.assertEqual(1,engine.run())
        self.assertTrue(self.summary()['cleanup']['verified'])

    def test_foreign_model_left_untouched(self):
        self.args.execute=True
        commands,engine=self.engine()
        commands.foreign=True
        self.assertEqual(1,engine.run())
        self.assertFalse(any(argv[1]=='unload' for argv,_ in commands.calls))

    def replication_fixture(self):
        self.args.execute=True
        commands,screen=self.engine()
        self.assertEqual(0,screen.run())
        out=self.args.out
        plan_path,ledger_path=out/'plan.json',out/'attempts.json'
        plan=json.loads(plan_path.read_text())
        rows=json.loads(ledger_path.read_text())
        runtime={'protocol':'SL-MSS-FRAME-RUNTIME-1','complete':True,'cohortSha256':self.args.cohort_sha256,
                 'screenPlanSha256':f.base.digest(plan_path.read_bytes()),'screenLedgerSha256':f.base.digest(ledger_path.read_bytes()),
                 'rawLogs':[{'path':str(self.root/'generated-debug.log'),'sha256':f.base.digest(b'generated runtime lines')}],
                 'records':[{'slot':r['slot'],'stimulusId':r['stimulusId'],'imageSha256':r['imageSha256'],
                             'requestSha256':r['requestSha256'],'modelIdentifier':r['modelIdentifier'],
                             'grid':[2,2],'imageTokens':4,'preprocessedEntries':1,'bitmapEntries':1} for r in rows]}
        (self.root/'generated-debug.log').write_bytes(b'generated runtime lines')
        runtime_path=self.root/'runtime.json'
        f.base.atomic_json(runtime_path,runtime)
        scorer=self.root/'scorer.mjs'
        scorer.write_text('// generated not executed')
        report=self.root/'score-report.json'
        f.base.atomic_json(report,{'protocol':'SL-MSS-FRAME-1-SCORE-1','numericalPassed':True,'runtimeGridEvidenceVerified':True,
                                   'screenPlanned':12,'normalStops':12,'emptyBlanks':4,
                                   'inputs':{'cohortSha256':self.args.cohort_sha256,'screenPlanSha256':runtime['screenPlanSha256'],
                                             'screenLedgerSha256':runtime['screenLedgerSha256'],'runtimeEvidenceSha256':f.base.digest(runtime_path.read_bytes()),
                                             'scorerSourceSha256':f.base.digest(scorer.read_bytes())}})
        gate={'protocol':'SL-MSS-FRAME-1-GATE-1','passed':True,'cohortSha256':self.args.cohort_sha256,
              'screenPlanSha256':runtime['screenPlanSha256'],'screenLedgerSha256':runtime['screenLedgerSha256'],
              'runtimeEvidenceSha256':f.base.digest(runtime_path.read_bytes()),'scorerSourceSha256':f.base.digest(scorer.read_bytes()),
              'scoreReportSha256':f.base.digest(report.read_bytes()),'screenSlotIds':list(range(12))}
        gate_path=self.root/'gate.json'
        f.base.atomic_json(gate_path,gate)
        self.args.stage='replication'
        self.args.screen_plan,self.args.screen_ledger=plan_path,ledger_path
        self.args.screen_plan_sha256,self.args.screen_ledger_sha256=runtime['screenPlanSha256'],runtime['screenLedgerSha256']
        self.args.runtime_evidence,self.args.runtime_evidence_sha256=runtime_path,gate['runtimeEvidenceSha256']
        self.args.gate_receipt,self.args.gate_receipt_sha256=gate_path,f.base.digest(gate_path.read_bytes())
        self.args.scorer_source,self.args.screen_score_report=scorer,report
        self.args.out=self.root/'replication'
        return plan,rows,gate,runtime

    def test_gated_replication24_reverse_then_original_preserves_screen(self):
        prior,rows,_,_=self.replication_fixture()
        commands,engine=self.engine()
        self.assertEqual(0,engine.run())
        self.assertEqual(24,commands.http_count)
        ledger=json.loads((self.args.out/'attempts.json').read_text())
        self.assertEqual(rows,ledger[:12])
        self.assertEqual([x['id'] for x in reversed(self.items)],[x['stimulusId'] for x in ledger[12:24]])
        self.assertEqual([x['id'] for x in self.items],[x['stimulusId'] for x in ledger[24:]])
        self.assertEqual([2]*12+[3]*12,[x['repetition'] for x in ledger[12:]])
        plan=json.loads((self.args.out/'plan.json').read_text())
        self.assertEqual(prior['campaignDeadlineUtc'],plan['campaignDeadlineUtc'])
        self.assertEqual(36,plan['plannedRequests'])

    def test_gate_false_or_missing_runtime_prevents_all_dispatch(self):
        _,_,gate,_=self.replication_fixture()
        gate['passed']=False
        f.base.atomic_json(self.args.gate_receipt,gate)
        self.args.gate_receipt_sha256=f.base.digest(self.args.gate_receipt.read_bytes())
        commands,engine=self.engine()
        self.assertEqual(1,engine.run())
        self.assertEqual([],commands.calls)
        self.assertFalse((self.args.out/'attempts.json').exists())
        self.assertFalse(self.summary()['numericOrRuntimeGatePassed'])
        self.assertFalse(self.summary()['inputClosureVerified'])
        self.assertEqual(0,self.summary()['admittedSlotRecords'])

    def test_corrupt_runtime_grid_refuses_even_pinned_true_gate(self):
        _,_,gate,runtime=self.replication_fixture()
        runtime['records'][0]['imageTokens']=3
        f.base.atomic_json(self.args.runtime_evidence,runtime)
        self.args.runtime_evidence_sha256=f.base.digest(self.args.runtime_evidence.read_bytes())
        gate['runtimeEvidenceSha256']=self.args.runtime_evidence_sha256
        report=json.loads(self.args.screen_score_report.read_text())
        report['inputs']['runtimeEvidenceSha256']=self.args.runtime_evidence_sha256
        f.base.atomic_json(self.args.screen_score_report,report)
        gate['scoreReportSha256']=f.base.digest(self.args.screen_score_report.read_bytes())
        f.base.atomic_json(self.args.gate_receipt,gate)
        self.args.gate_receipt_sha256=f.base.digest(self.args.gate_receipt.read_bytes())
        commands,engine=self.engine()
        self.assertEqual(1,engine.run())
        self.assertEqual([],commands.calls)
        self.assertIn('grid/entry',self.summary()['error'])

    def test_incomplete_runtime_or_changed_raw_log_refuses_replication(self):
        _,_,gate,runtime=self.replication_fixture()
        runtime['complete']=False
        f.base.atomic_json(self.args.runtime_evidence,runtime)
        self.args.runtime_evidence_sha256=f.base.digest(self.args.runtime_evidence.read_bytes())
        gate['runtimeEvidenceSha256']=self.args.runtime_evidence_sha256
        f.base.atomic_json(self.args.gate_receipt,gate)
        self.args.gate_receipt_sha256=f.base.digest(self.args.gate_receipt.read_bytes())
        commands,engine=self.engine()
        self.assertEqual(1,engine.run())
        self.assertEqual([],commands.calls)

    def test_score_report_binding_cannot_be_swapped_under_pass_receipt(self):
        _,_,gate,_=self.replication_fixture()
        report=json.loads(self.args.screen_score_report.read_text())
        report['inputs']['cohortSha256']='0'*64
        f.base.atomic_json(self.args.screen_score_report,report)
        gate['scoreReportSha256']=f.base.digest(self.args.screen_score_report.read_bytes())
        f.base.atomic_json(self.args.gate_receipt,gate)
        self.args.gate_receipt_sha256=f.base.digest(self.args.gate_receipt.read_bytes())
        commands,engine=self.engine()
        self.assertEqual(1,engine.run())
        self.assertEqual([],commands.calls)

    def test_changed_pinned_raw_log_blocks_replication(self):
        self.replication_fixture()
        (self.root/'generated-debug.log').write_bytes(b'tampered log')
        commands,engine=self.engine()
        self.assertEqual(1,engine.run())
        self.assertEqual([],commands.calls)
        self.assertIn('SHA-256 mismatch',self.summary()['error'])

    def test_permuted_runtime_records_join_by_identity_not_array_order(self):
        _,_,gate,runtime=self.replication_fixture()
        runtime['records'].reverse()
        f.base.atomic_json(self.args.runtime_evidence,runtime)
        self.args.runtime_evidence_sha256=f.base.digest(self.args.runtime_evidence.read_bytes())
        gate['runtimeEvidenceSha256']=self.args.runtime_evidence_sha256
        report=json.loads(self.args.screen_score_report.read_text())
        report['inputs']['runtimeEvidenceSha256']=self.args.runtime_evidence_sha256
        f.base.atomic_json(self.args.screen_score_report,report)
        gate['scoreReportSha256']=f.base.digest(self.args.screen_score_report.read_bytes())
        f.base.atomic_json(self.args.gate_receipt,gate)
        self.args.gate_receipt_sha256=f.base.digest(self.args.gate_receipt.read_bytes())
        commands,engine=self.engine()
        self.assertEqual(0,engine.run())
        self.assertEqual(24,commands.http_count)

    def test_honestly_hashed_wrong_pixels_are_not_a_source_crop(self):
        item=next(x for x in self.items if x['condition']=='roi')
        image=Image.new('RGB',(item['width'],item['height']),(255,255,255))
        image.save(item['path'])
        item['decodedRgbSha256']=f.base.digest(image.tobytes())
        image.close()
        item['sha256']=f.base.digest(Path(item['path']).read_bytes())
        item['encodedBytes']=Path(item['path']).stat().st_size
        self.write_manifest()
        commands,engine=self.engine()
        self.assertEqual(1,engine.run())
        self.assertEqual([],commands.calls)
        self.assertIn('exact source crop',self.summary()['error'])

    def test_expired_whole_campaign_cannot_reset_90minutes(self):
        prior,_,_,_=self.replication_fixture()
        commands,engine=self.engine()
        engine.utc_now=lambda:f.stamp(prior['campaignDeadlineUtc'])+dt.timedelta(seconds=1)
        self.assertEqual(1,engine.run())
        self.assertEqual([],commands.calls)
        self.assertIn('Campaign allocation exhausted',self.summary()['error'])

    def test_late_window_stops_cleanly_before_shortening240second_request(self):
        self.args.execute=True
        commands,engine=self.engine()
        ticks=[0.0]
        engine.clock=lambda:ticks[0]
        engine.started,engine.end,engine.work_end=0,5400,5280
        commands.on_http=lambda:ticks.__setitem__(0,5100)
        self.assertEqual(1,engine.run())
        self.assertEqual(1,commands.http_count)
        self.assertEqual({'Completed':1,'NotAttempted':11},self.summary()['statusCounts'])
        self.assertTrue(self.summary()['cleanup']['verified'])


if __name__=='__main__':unittest.main()
