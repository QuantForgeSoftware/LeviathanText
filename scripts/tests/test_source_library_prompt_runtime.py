"""Generated request/response/log fixtures only. No providers, models or fitting."""
import base64
import copy
import datetime as dt
import importlib.util
import json
from pathlib import Path
import tempfile
import unittest

P = Path(__file__).resolve().parents[1] / 'extract-source-library-prompt-runtime.py'
spec = importlib.util.spec_from_file_location('prompt_runtime', P)
m = importlib.util.module_from_spec(spec)
spec.loader.exec_module(m)

class PromptRuntimeTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(); self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.requests = self.root / 'requests'; self.requests.mkdir()
        self.responses = self.root / 'responses'; self.responses.mkdir()
        self.prompts = {'original': 'Generated raw-text prompt.', 'candidate': 'Generated raw-text prompt. Empty if no text.'}
        sha = lambda b: __import__('hashlib').sha256(b).hexdigest()
        self.plan = {'protocol': 'SL-MSS-PROMPT-1', 'stage': 'prompt-control', 'plannedRequests': 24,
                     'identifier': 'owned-fixture', 'prompts': self.prompts,
                     'promptSha256': {a: sha(s.encode()) for a, s in self.prompts.items()},
                     'campaignStartedUtc': '2026-11-06T19:00:00+00:00',
                     'arguments': {'model_path': '/generated/model.gguf', 'projector_path': '/generated/mmproj.gguf'}, 'slots': []}
        self.cohort = {'protocol': 'SL-MSS-FRAME-1', 'stimuli': []}
        self.ledger = []; self.lines = []
        self.images = {}
        for i in range(12):
            image = b'\x89PNG\r\n\x1a\n' + bytes([i])
            self.images[f'stim-{i}'] = image
            self.cohort['stimuli'].append({'id': f'stim-{i}', 'mime': 'image/png', 'sha256': sha(image)})
        self.lines.append('[2026-11-06 13:00:01][DEBUG] llama_model_loader: loaded meta data with 30 key-value pairs and 399 tensors from /generated/model.gguf (version GGUF V3 (latest))\n')
        self.lines.append('[2026-11-06 13:00:02][DEBUG] load_tensors: loaded 352 tensors from /generated/mmproj.gguf\n')
        for slot in range(24):
            arm = 'original' if slot % 2 == 0 else 'candidate'
            stimulus = f'stim-{slot // 2}'
            image = self.images[stimulus]
            row = {'slot': slot, 'stimulusId': stimulus, 'arm': arm, 'stage': 'prompt-control',
                   'promptSha256': self.plan['promptSha256'][arm], 'modelIdentifier': 'owned-fixture',
                   'status': 'Completed', 'httpStatus': 200, 'finish_reason': 'stop', 'raw_text': '',
                   'startedUtc': (dt.datetime(2026, 11, 6, 19, 1, tzinfo=dt.timezone.utc) + dt.timedelta(seconds=slot * 10)).isoformat(),
                   'elapsedSeconds': 5, 'imageSha256': sha(image)}
            self.plan['slots'].append({k: row[k] for k in ['slot', 'stimulusId', 'arm', 'stage', 'promptSha256']})
            request = {'model': 'owned-fixture', 'messages': [{'role': 'user', 'content': [{'type': 'text', 'text': self.prompts[arm]}, {'type': 'image_url', 'image_url': {'url': 'data:image/png;base64,' + base64.b64encode(image).decode()}}]}],
                       'temperature': 0, 'top_p': 1, 'seed': 42, 'max_tokens': 16000, 'stream': False}
            response = {'choices': [{'finish_reason': 'stop', 'message': {'content': ''}}]}
            req = self.requests / f'{slot:03d}.json'; res = self.responses / f'{slot:03d}.json'
            req.write_text(json.dumps(request)); res.write_text(json.dumps(response))
            row['requestSha256'] = m.digest(req); row['responseSha256'] = m.digest(res)
            self.ledger.append(row)
            local = dt.datetime.fromisoformat(row['startedUtc']).astimezone(__import__('zoneinfo').ZoneInfo('America/Chicago')).strftime('%Y-%m-%d %H:%M:%S')
            self.lines += [f'[{local}][INFO][owned-fixture] Running chat completion\n',
                           f'[{local}][DEBUG] preproc_out has 1 entries, grid_x = 0, grid_y = 0, has_overview = 0\n',
                           'image_tokens->nx = 4\n', 'image_tokens->ny = 3\n', 'batch_f32 size = 1\n',
                           'decoding image batch 1/2, n_tokens_batch = 8\n', 'decoding image batch 2/2, n_tokens_batch = 4\n']
        self.log = self.root / 'generated.1.log'; self.log.write_text(''.join(self.lines))
        self.planpath = self.root / 'plan.json'; self.ledgerpath = self.root / 'attempts.json'; self.cohortpath = self.root / 'cohort.json'
        self.save()

    def save(self):
        self.cohortpath.write_text(json.dumps(self.cohort))
        self.plan['cohortSha256'] = m.digest(self.cohortpath)
        self.planpath.write_text(json.dumps(self.plan)); self.ledgerpath.write_text(json.dumps(self.ledger))

    def audit(self, **overrides):
        self.save()
        args = dict(plan_path=self.planpath, plan_sha=m.digest(self.planpath), ledger_path=self.ledgerpath,
                    ledger_sha=m.digest(self.ledgerpath), cohort_path=self.cohortpath, cohort_sha=m.digest(self.cohortpath),
                    log_paths=[self.log], out=self.root / 'audit')
        args.update(overrides)
        return m.audit(**args)

    def modify_request(self, slot, mutation):
        p = self.requests / f'{slot:03d}.json'; data = json.loads(p.read_text()); mutation(data); p.write_text(json.dumps(data))
        self.ledger[slot]['requestSha256'] = m.digest(p)

    def modify_log(self, before, after):
        self.log.write_text(self.log.read_text().replace(before, after, 1))

    def test_all24_actual_payloads_responses_grids_and_snapshot(self):
        before = self.log.read_bytes()
        result = self.audit()
        self.assertTrue(result['complete']); self.assertEqual(m.PROTOCOL, result['protocol'])
        self.assertEqual(24, len(result['records'])); self.assertEqual(1, len(result['rawLogs']))
        self.assertEqual(before, self.log.read_bytes())
        self.assertEqual(before, Path(result['rawLogs'][0]['path']).read_bytes())
        self.assertEqual([4, 3], result['records'][0]['grid']); self.assertEqual(12, result['records'][0]['imageTokens'])

    def test_prompt_arm_or_duplicate_condition_refuses(self):
        self.plan['slots'][1]['arm'] = 'original'
        with self.assertRaises(m.RuntimeError): self.audit()

    def test_ledger_reordering_is_joined_by_slot_but_duplicate_refuses(self):
        self.ledger.reverse(); self.assertEqual(24, len(self.audit()['records']))
        self.ledger[-1] = copy.deepcopy(self.ledger[0])
        with self.assertRaises(m.RuntimeError): self.audit(out=self.root / 'bad')

    def test_missing_or_extra_owned_events_refuses(self):
        first = self.log.read_text()
        for content in [first.replace('[2026-11-06 13:01:00][INFO][owned-fixture] Running chat completion\n', '', 1), first + ''.join(self.lines[2:9])]:
            self.log.write_text(content)
            with self.assertRaises(m.RuntimeError): self.audit(out=self.root / ('bad' + str(len(content))))

    def test_ambiguous_timestamp_or_reused_event_refuses(self):
        self.ledger[1]['startedUtc'] = self.ledger[0]['startedUtc']
        with self.assertRaises(m.RuntimeError): self.audit()

    def test_foreign_chat_in_owned_window_refuses(self):
        self.log.write_text(self.log.read_text() + '[2026-11-06 13:01:05][INFO][foreign] Running chat completion\n')
        with self.assertRaises(m.RuntimeError): self.audit()

    def test_foreign_old_chat_is_not_mistaken_for_owned(self):
        self.log.write_text('[2026-11-06 12:00:00][INFO][foreign] Running chat completion\n' + self.log.read_text())
        self.assertTrue(self.audit()['complete'])

    def test_foreign_model_load_during_admission_refuses(self):
        self.modify_log('/generated/model.gguf', '/foreign/model.gguf')
        with self.assertRaises(m.RuntimeError): self.audit()

    def test_grid_missing_duplicate_bitmap_tiling_or_batch_mismatch_refuses(self):
        old = self.log.read_text()
        variants = [('image_tokens->nx = 4', ''), ('image_tokens->nx = 4', 'image_tokens->nx = 4\nimage_tokens->nx = 4'),
                    ('batch_f32 size = 1', 'batch_f32 size = 2'), ('grid_x = 0', 'grid_x = 1'),
                    ('has_overview = 0', 'has_overview = 1'), ('n_tokens_batch = 4', 'n_tokens_batch = 5'),
                    ('decoding image batch 2/2', 'decoding image batch 1/2')]
        for i, (before, after) in enumerate(variants):
            self.log.write_text(old.replace(before, after, 1))
            with self.subTest(i=i):
                with self.assertRaises(m.RuntimeError): self.audit(out=self.root / f'bad{i}')

    def test_wrong_actual_prompt_model_sampling_or_hint_refuses_even_with_newhash(self):
        changes = [lambda b: b.update(model='foreign'), lambda b: b.update(temperature=False),
                   lambda b: b.update(seed=True), lambda b: b.update(max_tokens=1), lambda b: b.update(stream=True),
                   lambda b: b['messages'][0]['content'][0].update(text='reference hint'),
                   lambda b: b.update(book='Iliad'), lambda b: b['messages'][0].update(hidden='verse hint')]
        p = self.requests / '000.json'; original = p.read_text()
        for i, change in enumerate(changes):
            p.write_text(original); self.modify_request(0, change)
            with self.subTest(i=i):
                with self.assertRaises(m.RuntimeError): self.audit(out=self.root / f'bad{i}')

    def test_wrong_actual_image_mime_or_bytes_refuses(self):
        p = self.requests / '000.json'; original = p.read_text()
        for i, value in enumerate(['data:image/jpeg;base64,AAAA', 'data:image/png;base64,AAAA']):
            p.write_text(original); self.modify_request(0, lambda b: b['messages'][0]['content'][1]['image_url'].update(url=value))
            with self.subTest(i=i):
                with self.assertRaises(m.RuntimeError): self.audit(out=self.root / f'bad{i}')

    def test_response_changed_or_terminal_mismatch_refuses(self):
        response = self.responses / '000.json'; response.write_text(json.dumps({'choices': [{'finish_reason': 'stop', 'message': {'content': 'other'}}]}))
        with self.assertRaises(m.RuntimeError): self.audit()
        self.ledger[0]['responseSha256'] = m.digest(response)
        with self.assertRaises(m.RuntimeError): self.audit()

    def test_failed_missing_null_or_truncated_final_cannot_complete(self):
        original = copy.deepcopy(self.ledger[0])
        for i, change in enumerate([{'status': 'Failed'}, {'raw_text': None}, {'finish_reason': 'length'}, {'httpStatus': 401}]):
            self.ledger[0] = copy.deepcopy(original); self.ledger[0].update(change)
            with self.subTest(i=i):
                with self.assertRaises(m.RuntimeError): self.audit(out=self.root / f'bad{i}')

    def test_plan_or_cohort_hash_mismatch_refuses(self):
        for key in ['plan_sha', 'ledger_sha', 'cohort_sha']:
            with self.subTest(key=key):
                with self.assertRaises(m.RuntimeError): self.audit(**{key: '0' * 64})

    def test_immutable_output_directory_never_overwrites(self):
        out = self.root / 'audit'; out.mkdir(); (out / 'preserve.txt').write_text('original')
        with self.assertRaises(m.RuntimeError): self.audit()
        self.assertEqual('original', (out / 'preserve.txt').read_text())

    def test_metadata_output_does_not_copy_final_text(self):
        for row in self.ledger:
            row['raw_text'] = 'PRIVATE_FINAL_TEXT'
            response = self.responses / f"{row['slot']:03d}.json"
            response.write_text(json.dumps({'choices': [{'finish_reason': 'stop', 'message': {'content': row['raw_text']}}]}))
            row['responseSha256'] = m.digest(response)
        result = self.audit()
        self.assertNotIn('PRIVATE_FINAL_TEXT', json.dumps(result))


    def test_actual_prompt_driver_generated_wire_contract_is_compatible(self):
        # Executes the real driver against its recording fake transport, never lms/curl.
        test_path = P.parent / 'tests/test_source_library_prompt_control.py'
        spec = importlib.util.spec_from_file_location('prompt_driver_generated_contract', test_path)
        fixtures = importlib.util.module_from_spec(spec); spec.loader.exec_module(fixtures)
        case = fixtures.PromptControlTests('test_default_preflight_exact24_no_process')
        case.setUp(); self.addCleanup(case.doCleanups)
        case.args.execute = True
        commands, engine = case.engine()
        self.assertEqual(0, engine.run()); self.assertEqual(24, commands.http_count)
        planpath = case.args.out / 'plan.json'; ledgerpath = case.args.out / 'attempts.json'
        plan = json.loads(planpath.read_text()); rows = json.loads(ledgerpath.read_text())
        start = dt.datetime.fromisoformat(plan['campaignStartedUtc'])
        local_time = lambda value: value.astimezone(__import__('zoneinfo').ZoneInfo('America/Chicago')).strftime('%Y-%m-%d %H:%M:%S')
        logs = [f"[{local_time(start + dt.timedelta(seconds=1))}][DEBUG] llama_model_loader: loaded meta data with 30 key-value pairs and 399 tensors from {case.args.model_path} (version GGUF V3 (latest))\n"]
        for row in rows:
            # Generated fake calls are instantaneous; assign the simulator's explicit clock.
            admitted = start + dt.timedelta(seconds=10 + row['slot'] * 10)
            row['startedUtc'] = admitted.isoformat(); row['elapsedSeconds'] = 5
            logs += [f"[{local_time(admitted)}][INFO][{plan['identifier']}] Running chat completion\n",
                     'preproc_out has 1 entries, grid_x = 0, grid_y = 0, has_overview = 0\n',
                     'image_tokens->nx = 4\n', 'image_tokens->ny = 3\n', 'batch_f32 size = 1\n',
                     'decoding image batch 1/1, n_tokens_batch = 12\n']
        ledgerpath.write_text(json.dumps(rows)); log = self.root / 'wire-contract.log'; log.write_text(''.join(logs))
        cohort = case.args.cohort
        result = m.audit(planpath, m.digest(planpath), ledgerpath, m.digest(ledgerpath), cohort,
                         m.digest(cohort), [log], self.root / 'wire-contract-proof')
        self.assertEqual(24, len(result['records']))
        self.assertEqual({'original', 'candidate'}, {r['arm'] for r in result['records']})

if __name__ == '__main__': unittest.main()
