"""Exercise rollback selection and preflight with disposable installations."""
from pathlib import Path
import subprocess
import tempfile
import unittest


SCRIPT = Path(__file__).resolve().parents[1] / "rollback-local.sh"


class RollbackLocalTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory(prefix="lt-rollback-test-")
        self.root = Path(self.temporary.name)
        self.prefix = self.root / "app"
        self.prefix.mkdir()
        (self.prefix / "identity").write_text("current")

    def tearDown(self):
        self.temporary.cleanup()

    def backup(self, suffix, identity, exit_code=0):
        path = self.root / ("app." + suffix)
        (path / "cli").mkdir(parents=True)
        (path / "identity").write_text(identity)
        binary = path / "cli/LeviathanText.Cli"
        binary.write_text(f"#!/bin/sh\nexit {exit_code}\n")
        binary.chmod(0o755)
        return path

    def test_newest_timestamp_wins_across_backup_kinds(self):
        old = self.backup("pre-update-20261104T120000Z", "old")
        newest = self.backup("backup-20261105T120000Z", "newest")

        result = subprocess.run(["bash", str(SCRIPT), str(self.prefix)], capture_output=True, text=True)

        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual("newest", (self.prefix / "identity").read_text())
        self.assertTrue(old.exists())
        self.assertFalse(newest.exists())
        failed = list(self.root.glob("app.failed-*"))
        self.assertEqual(1, len(failed))
        self.assertEqual("current", (failed[0] / "identity").read_text())

    def test_failed_candidate_check_preserves_current_installation(self):
        backup = self.backup("pre-update-20261105T120000Z", "bad", exit_code=1)

        result = subprocess.run(["bash", str(SCRIPT), str(self.prefix)], capture_output=True, text=True)

        self.assertNotEqual(0, result.returncode)
        self.assertEqual("current", (self.prefix / "identity").read_text())
        self.assertTrue(backup.exists())
        self.assertEqual([], list(self.root.glob("app.failed-*")))

    def test_equal_latest_backup_timestamps_refuse_without_moving_either_install(self):
        one = self.backup("backup-20261105T120000Z", "one")
        two = self.backup("pre-update-20261105T120000Z", "two")
        result = subprocess.run(["bash", str(SCRIPT), str(self.prefix)], capture_output=True, text=True)
        self.assertNotEqual(0, result.returncode)
        self.assertIn("multiple backups share the latest timestamp", result.stderr)
        self.assertEqual("current", (self.prefix / "identity").read_text())
        self.assertEqual("one", (one / "identity").read_text())
        self.assertEqual("two", (two / "identity").read_text())
        self.assertEqual([], list(self.root.glob("app.failed-*")))

    def test_explicit_listed_backup_can_select_an_older_recovery_point(self):
        selected = self.backup("backup-20261104T120000Z", "selected")
        newest = self.backup("pre-update-20261105T120000Z", "newest")
        result = subprocess.run(["bash", str(SCRIPT), str(self.prefix), "--backup", str(selected)],
                                capture_output=True, text=True)
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual("selected", (self.prefix / "identity").read_text())
        self.assertEqual("newest", (newest / "identity").read_text())
        self.assertFalse(selected.exists())

    def test_explicit_unlisted_backup_refuses_without_running_its_cli(self):
        self.backup("backup-20261105T120000Z", "expected")
        foreign = self.root / "unrelated"
        (foreign / "cli").mkdir(parents=True)
        cli = foreign / "cli/LeviathanText.Cli"
        marker = self.root / "unexpected-smoke"
        cli.write_text(f"#!/bin/sh\ntouch '{marker}'\n")
        cli.chmod(0o755)
        result = subprocess.run(["bash", str(SCRIPT), str(self.prefix), "--backup", str(foreign)],
                                capture_output=True, text=True)
        self.assertEqual(2, result.returncode, result.stderr)
        self.assertFalse(marker.exists())
        self.assertEqual("current", (self.prefix / "identity").read_text())


if __name__ == "__main__":
    unittest.main()
