"""Check the release packager's qualified runtime preflight."""
import os
from pathlib import Path
import subprocess
import tempfile
import unittest


SCRIPT = Path(__file__).resolve().parents[1] / "package-release.sh"


class PackageRuntimeGateTests(unittest.TestCase):
    def test_unqualified_runtime_refuses_before_publish_or_output(self):
        with tempfile.TemporaryDirectory(prefix="lt-package-rid-") as folder:
            root = Path(folder)
            candidate = root / "unqualified candidate"
            marker = root / "publish-called"
            bin_folder = root / "bin"
            bin_folder.mkdir()
            fake = bin_folder / "dotnet"
            fake.write_text('#!/bin/sh\nprintf called > "$UNQUALIFIED_PUBLISH_MARKER"\nexit 43\n')
            fake.chmod(0o755)
            env = dict(os.environ, PATH=str(bin_folder) + os.pathsep + os.environ["PATH"],
                       UNQUALIFIED_PUBLISH_MARKER=str(marker))
            result = subprocess.run(["bash", str(SCRIPT), "win-x64", str(candidate)],
                                    capture_output=True, text=True, env=env, timeout=5)
            self.assertEqual(result.returncode, 2, result.stderr)
            self.assertIn("unqualified release runtime: win-x64", result.stderr)
            self.assertFalse(marker.exists())
            self.assertFalse(candidate.exists())
            self.assertFalse(Path(str(candidate) + ".tar.gz").exists())


if __name__ == "__main__":
    unittest.main()
