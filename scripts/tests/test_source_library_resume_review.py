"""Independent resume integrity controls: injected fake commands only, no provider calls."""
import importlib.util
import json
from pathlib import Path
import unittest

FIXTURE = Path(__file__).with_name('test_source_library_replay.py')
spec = importlib.util.spec_from_file_location('source_replay_review_fixture', FIXTURE)
fixture = importlib.util.module_from_spec(spec)
spec.loader.exec_module(fixture)
replay = fixture.replay


class ResumeIntegrityReviewTests(unittest.TestCase):
    setUp = fixture.ReplayTests.setUp
    execute = fixture.ReplayTests.execute
    summary = fixture.ReplayTests.summary

    def test_verified_length_responses_cannot_be_relabelled_completed(self):
        fake, first = self.execute(reason='length')
        self.assertEqual(1, first.run())
        prior = self.args.out
        rows = json.loads((prior / 'attempts.json').read_text())
        self.assertEqual({'Truncated'}, {r['status'] for r in rows})
        # Only the ledger classification is altered: all response bodies, hashes,
        # finish reasons, raw outputs and pinned inference inputs remain exact.
        for row in rows:
            row['status'] = 'Completed'
        ledger = prior / 'review-relabelled-ledger.json'
        ledger.write_text(json.dumps(rows))
        self.args.resume_plan = prior / 'plan.json'
        self.args.resume_plan_sha256 = replay.digest(self.args.resume_plan.read_bytes())
        self.args.resume_ledger = ledger
        self.args.resume_ledger_sha256 = replay.digest(ledger.read_bytes())
        self.args.out = self.root / 'resume-review'
        fake = fixture.FakeCommands(self.args)
        resumed = replay.Replay(self.args, fake)
        self.assertEqual(1, resumed.run(), 'a truncated body must never become a successful completion')
        self.assertIsNotNone(self.summary()['error'])
        self.assertEqual([], fake.calls)

    def test_terminal_reason_and_http_contradictions_are_refused(self):
        for reason, new_status, http_status in (
            ('stop', 'Truncated', 200),
            ('content_filter', 'Completed', 200),
            ('stop', 'Completed', 503),
            ('stop', 'Completed', None),
        ):
            with self.subTest(reason=reason, status=new_status, http=http_status):
                token = str(reason) + '-' + new_status + '-' + str(http_status)
                self.args.out = self.root / ('prior-' + token)
                self.args.resume_plan = None
                self.args.resume_ledger = None
                fake, first = self.execute(reason=reason)
                first.run()
                prior = self.args.out
                rows = json.loads((prior / 'attempts.json').read_text())
                for row in rows:
                    row['status'] = new_status
                    if http_status is None:
                        row.pop('httpStatus', None)
                    else:
                        row['httpStatus'] = http_status
                ledger = prior / 'review-contradictory-ledger.json'
                ledger.write_text(json.dumps(rows))
                self.args.resume_plan = prior / 'plan.json'
                self.args.resume_plan_sha256 = replay.digest(self.args.resume_plan.read_bytes())
                self.args.resume_ledger = ledger
                self.args.resume_ledger_sha256 = replay.digest(ledger.read_bytes())
                self.args.out = self.root / ('review-' + token)
                fake = fixture.FakeCommands(self.args)
                self.assertEqual(1, replay.Replay(self.args, fake).run())
                self.assertIsNotNone(self.summary()['error'])
                self.assertEqual([], fake.calls)


if __name__ == '__main__':
    unittest.main()
