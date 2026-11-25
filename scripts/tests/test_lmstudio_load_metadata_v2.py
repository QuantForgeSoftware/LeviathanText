"""Generated logs/metadata only: no lms, subprocesses, images, providers, or fitting."""
import copy
import datetime as dt
import hashlib
import importlib.util
import json
from pathlib import Path
import tempfile
import unittest

P = Path(__file__).resolve().parents[1] / 'extract-lmstudio-load-metadata-v2.py'
spec = importlib.util.spec_from_file_location('load_metadata', P)
m = importlib.util.module_from_spec(spec)
spec.loader.exec_module(m)
UTC = dt.timezone.utc

class LoadMetadataTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.model = '/generated/model.gguf'
        self.projector = '/generated/mmproj.gguf'
        self.start = dt.datetime(2026, 11, 6, 19, 0, tzinfo=UTC)
        self.first = dt.datetime(2026, 11, 6, 19, 2, tzinfo=UTC)
        self.identifier = 'owned-generated'
        self.lines = [
            f'[2026-11-06 13:01:00][DEBUG] llama_model_loader: loaded meta data with 30 key-value pairs and 399 tensors from {self.model} (version GGUF V3 (latest))\n',
            '0.03.123 I load_hparams: projector: qwen3vl_merger\n',
            '0.03.124 I load_hparams: image_size: 768\n',
            '0.03.125 I load_hparams: patch_size: 16\n',
            '0.03.126 I load_hparams: n_merge: 2\n',
            '0.03.127 I load_hparams: image_min_pixels: 8192\n',
            '0.03.128 I load_hparams: image_max_pixels: 4194304\n',
            f'[2026-11-06 13:01:01][DEBUG] load_tensors: loaded 352 tensors from {self.projector}\n',
            '[2026-11-06 13:02:00][INFO][owned-generated] Running chat completion\n',
        ]
        self.log = self.root / 'log.1.txt'
        self.write_log()

    def write_log(self, lines=None):
        self.log.write_text(''.join(self.lines if lines is None else lines))
        return {'path': str(self.log), 'sha256': m.digest(self.log)}

    def parse(self, logs=None):
        return m.extract_sections(logs or [self.write_log()], self.model, self.projector,
                                  self.start, self.first, self.identifier)

    def metadata(self):
        plan = self.root / 'plan.json'
        ledger = self.root / 'ledger.json'
        logs = self.root / 'logs.json'
        plan.write_text(json.dumps({'identifier': self.identifier, 'campaignStartedUtc': self.start.isoformat(),
                                    'arguments': {'model_path': self.model, 'projector_path': self.projector}}))
        ledger.write_text(json.dumps([{'modelIdentifier': self.identifier, 'startedUtc': self.first.isoformat()}]))
        logs.write_text(json.dumps({'rawLogs': [self.write_log()]}))
        return plan, ledger, logs

    def execute(self, paths=None, **overrides):
        plan, ledger, logs = paths or self.metadata()
        args = dict(plan_path=plan, plan_sha=m.digest(plan), ledger_path=ledger, ledger_sha=m.digest(ledger),
                    logs_path=logs, logs_sha=m.digest(logs), model_path=Path(self.model),
                    projector_path=Path(self.projector), out=self.root / 'result.json')
        args.update(overrides)
        return m.extract(**args)

    def test_recovers_bare_fields_previously_dropped_by_timestamp_filter(self):
        old = [line for line in self.lines if m.TIMESTAMP.match(line) and m.HPARAM.search(line)]
        self.assertEqual([], old)
        section, chats = self.parse()
        self.assertEqual(set(m.FIELDS), set(section['fields']))
        self.assertEqual(4194304, section['fields']['image_max_pixels'])
        self.assertEqual(352, section['projectorTensors'])
        self.assertEqual(1, len(chats))
        self.assertEqual(7, section['fieldRefs']['image_max_pixels']['line'])
        self.assertEqual(1, section['fieldRefs']['image_max_pixels']['timestampContext']['line'])

    def test_timestamped_hparams_are_also_supported(self):
        self.lines[1:7] = ['[2026-11-06 13:01:00][DEBUG] ' + x for x in self.lines[1:7]]
        self.assertEqual(16, self.parse()[0]['fields']['patch_size'])

    def test_same_gguf_inspection_twice_within_load_is_not_duplicate_load(self):
        self.lines.insert(1, self.lines[0])
        section, _ = self.parse()
        self.assertEqual(2, len(section['modelLoaderRefs']))

    def test_split_log_rotation_preserves_time_and_active_load_context(self):
        first = self.write_log(self.lines[:4])
        second = self.root / 'log.2.txt'
        second.write_text(''.join(self.lines[4:]))
        section, _ = self.parse([first, {'path': str(second), 'sha256': m.digest(second)}])
        self.assertEqual(str(second), section['fieldRefs']['n_merge']['path'])

    def test_stale_pre_campaign_load_does_not_qualify(self):
        self.lines = [x.replace('13:01:', '12:59:') for x in self.lines]
        with self.assertRaises(m.MetadataError): self.parse()

    def test_load_after_first_request_does_not_qualify(self):
        self.lines = [x.replace('13:01:', '13:03:') for x in self.lines]
        with self.assertRaises(m.MetadataError): self.parse()

    def test_missing_model_start_or_bare_start_refuses(self):
        self.lines.pop(0)
        with self.assertRaises(m.MetadataError): self.parse()
        self.setUp()
        self.lines[0] = self.lines[0].replace('[2026-11-06 13:01:00][DEBUG] ', '')
        with self.assertRaises(m.MetadataError): self.parse()

    def test_missing_bare_completion_or_wrong_projector_refuses(self):
        for replacement in ['', self.lines[7].replace('[2026-11-06 13:01:01][DEBUG] ', ''), self.lines[7].replace(self.projector, '/foreign/projector.gguf')]:
            original = self.lines[7]
            self.lines[7] = replacement
            with self.assertRaises(m.MetadataError): self.parse()
            self.lines[7] = original

    def test_foreign_interleaved_model_or_inference_refuses(self):
        for foreign in [self.lines[0].replace(self.model, '/foreign/model.gguf'), self.lines[-1].replace(self.identifier, 'foreign')]:
            self.lines.insert(2, foreign)
            with self.assertRaises(m.MetadataError): self.parse()
            self.lines.pop(2)

    def test_two_complete_loads_are_ambiguous(self):
        self.lines = self.lines[:-1] * 2 + self.lines[-1:]
        with self.assertRaises(m.MetadataError): self.parse()

    def test_duplicate_missing_or_invalid_field_refuses(self):
        variants = [self.lines[:3] + self.lines[2:], self.lines[:3] + self.lines[4:],
                    [x.replace('4194304', '0') for x in self.lines],
                    [x.replace('4194304', '-1') for x in self.lines],
                    [x.replace('4194304', '1.5') for x in self.lines],
                    [x.replace('4194304', '1024') for x in self.lines]]
        for lines in variants:
            with self.subTest(lines=lines):
                with self.assertRaises(m.MetadataError): self.parse([self.write_log(lines)])

    def test_owned_chat_before_completion_refuses(self):
        self.lines.insert(6, self.lines[-1].replace('13:02:00', '13:01:00'))
        with self.assertRaises(m.MetadataError): self.parse()

    def test_rawlog_digest_mismatch_duplicate_or_relative_pin_refuses(self):
        pin = self.write_log()
        variants = [[dict(pin, sha256='0' * 64)], [pin, pin], [dict(pin, path='relative.txt')]]
        for pins in variants:
            with self.subTest(pins=pins):
                with self.assertRaises(m.MetadataError): self.parse(pins)

    def test_success_receipt_is_supplemental_and_does_not_copy_raw_text(self):
        self.lines.insert(2, 'INFERENCE_OR_REFERENCE_TEXT_MUST_NOT_BE_COPIED\n')
        result = self.execute()
        serialized = json.dumps(result)
        self.assertNotIn('INFERENCE_OR_REFERENCE_TEXT_MUST_NOT_BE_COPIED', serialized)
        self.assertEqual(m.PROTOCOL, result['protocol'])
        self.assertTrue(result['complete'])
        self.assertIn('pixels, not image-token', result['pixelBudgetUnits'])
        self.assertNotIn('records', result)

    def test_preexisting_output_is_never_overwritten(self):
        out = self.root / 'result.json'
        out.write_bytes(b'preserve-only-copy')
        with self.assertRaises(m.MetadataError): self.execute(out=out)
        self.assertEqual(b'preserve-only-copy', out.read_bytes())

    def test_plan_ledger_or_log_manifest_checksum_mismatch_refuses(self):
        for key in ['plan_sha', 'ledger_sha', 'logs_sha']:
            with self.subTest(key=key):
                with self.assertRaises(m.MetadataError): self.execute(**{key: '0' * 64})

    def test_cli_paths_must_match_pinned_plan(self):
        for key in ['model_path', 'projector_path']:
            with self.subTest(key=key):
                with self.assertRaises(m.MetadataError): self.execute(**{key: Path('/wrong.gguf')})

    def test_ledger_owner_no_timestamp_or_timezone_missing_refuses(self):
        paths = self.metadata()
        for row in [{'modelIdentifier': 'foreign', 'startedUtc': self.first.isoformat()},
                    {'modelIdentifier': self.identifier},
                    {'modelIdentifier': self.identifier, 'startedUtc': '2026-11-06T19:02:00'}]:
            paths[1].write_text(json.dumps([row]))
            with self.subTest(row=row):
                with self.assertRaises(m.MetadataError): self.execute(paths)

    def test_source_logs_and_metadata_are_unchanged_after_success(self):
        paths = self.metadata()
        before = {p: p.read_bytes() for p in [*paths, self.log]}
        self.execute(paths)
        self.assertEqual(before, {p: p.read_bytes() for p in before})

    def test_exact_custom_annotation_on_4096_and_8192_caps(self):
        for cap in [4194304, 8388608]:
            with self.subTest(cap=cap):
                self.lines[6] = f'load_hparams: image_max_pixels: {cap} (custom value)\n'
                section, _ = self.parse()
                self.assertEqual(cap, section['fields']['image_max_pixels'])
                self.assertIn('(custom value)', section['fieldRefs']['image_max_pixels']['text'])

    def test_exact_annotation_allowed_on_numeric_fields_only(self):
        self.lines[2:7] = [line.rstrip() + ' (custom value)\n' for line in self.lines[2:7]]
        self.assertEqual(6, len(self.parse()[0]['fields']))
        self.lines[1] = self.lines[1].rstrip() + ' (custom value)\n'
        with self.assertRaises(m.MetadataError): self.parse()

    def test_noncanonical_numeric_and_annotation_variants_refuse(self):
        for raw in ['0', '-1', '+4194304', '04194304', '4194304.0', '4e6',
                    '４１９４３０４', '4194304 (custom)', '4194304 (Custom value)',
                    '4194304 (custom value) extra', '4194304(custom value)',
                    '4194304  (custom value)', '4194304\t(custom value)',
                    '4194304 (custom value) (custom value)', '']:
            with self.subTest(raw=raw):
                self.lines[6] = f'load_hparams: image_max_pixels: {raw}\n'
                with self.assertRaises(m.MetadataError): self.parse()

    def test_annotated_duplicate_or_malformed_extra_known_field_refuses(self):
        for value in ['4194304 (custom value)', '4194304 (unrecognized value)']:
            with self.subTest(value=value):
                lines = self.lines[:7] + [f'load_hparams: image_max_pixels: {value}\n'] + self.lines[7:]
                with self.assertRaises(m.MetadataError): self.parse([self.write_log(lines)])

if __name__ == '__main__': unittest.main()
