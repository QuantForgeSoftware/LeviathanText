import contextlib
import importlib.util
import io
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

SCRIPT = Path(__file__).resolve().parents[1] / "archive-completed.py"
spec = importlib.util.spec_from_file_location("archive_completed", SCRIPT)
archive_completed = importlib.util.module_from_spec(spec)
spec.loader.exec_module(archive_completed)


class ArchiveCompletedTests(unittest.TestCase):
    def test_both_archive_header_wordings_recount_without_changing_entries(self):
        for prefix in (
            "Entries preserve their original commit references and links.",
            "Entries are verbatim, including commit references and links.",
        ):
            with self.subTest(prefix=prefix), tempfile.TemporaryDirectory() as temp:
                todo, done = (Path(temp) / name for name in ("todo.md", "completed.md"))
                todo.write_text(
                    "# Current\n\n## Phase\n- [x] verified item\n  retained evidence\n"
                    "- [~] in-progress item\n- [ ] open item\n", encoding="utf-8")
                done.write_text(
                    f"# Archive\n\nArchive build: old.\n{prefix} 219 items.\n\n"
                    "## Prior phase\nPrior prose.\n- [x] earlier item\n", encoding="utf-8")
                with (patch.object(archive_completed, "TODO", todo),
                      patch.object(archive_completed, "DONE", done),
                      patch.object(archive_completed.sys, "argv", [str(SCRIPT)]),
                      patch.object(archive_completed.subprocess, "check_output", return_value=b"abcdefg\n"),
                      contextlib.redirect_stdout(io.StringIO())):
                    self.assertEqual(archive_completed.main(), 0)
                self.assertEqual(todo.read_text(encoding="utf-8"),
                                 "# Current\n\n## Phase\n- [~] in-progress item\n- [ ] open item\n")
                archive = done.read_text(encoding="utf-8")
                self.assertIn(f"{prefix} 2 items.\n", archive)
                self.assertIn("## Prior phase\nPrior prose.\n- [x] earlier item\n", archive)
                self.assertTrue(archive.endswith("## Phase\n- [x] verified item\n  retained evidence\n"))


if __name__ == "__main__":
    unittest.main()
