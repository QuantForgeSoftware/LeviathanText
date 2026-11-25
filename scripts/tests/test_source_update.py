"""Exercise source-update publication with a generated local packager."""
from pathlib import Path
import os
import shutil
import subprocess
import tempfile
import unittest


SCRIPTS = Path(__file__).resolve().parents[1]


class SourceUpdateTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory(prefix="lt-source-update-")
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name)
        self.scripts = self.root / "scripts"
        self.scripts.mkdir()
        for name in ("install-local.sh", "update-local.sh", "guard-install-store.py"):
            shutil.copy2(SCRIPTS / name, self.scripts / name)
        self.prefix = self.root / "existing app"
        self.wrapper = self.prefix / "bin/leviathan"
        self.wrapper.parent.mkdir(parents=True)
        self.executable(self.wrapper, "#!/bin/sh\necho old\n")
        self.store = self.root / "operator.db"
        self.store.write_bytes(b"exact original store bytes")
        self.marker = self.root / "packager-saw-original"
        fake = self.root / "fake"
        fake.mkdir()
        self.executable(fake / "dotnet", "#!/bin/sh\nprintf ' RID: osx-arm64\\n'\n")
        self.executable(self.scripts / "package-release.sh", """#!/bin/sh
set -eu
test "$1" = osx-arm64
test -x "$EXPECTED_WRAPPER" || exit 43
printf seen > "$ORIGINAL_MARKER"
if [ "${PACKAGER_EXIT:-0}" != 0 ]; then exit "$PACKAGER_EXIT"; fi
mkdir -p "$2/cli"
printf '#!/bin/sh\nexit 0\n' > "$2/cli/LeviathanText.Cli"
chmod +x "$2/cli/LeviathanText.Cli"
printf built > "$2/identity"
""")
        self.env = dict(os.environ, PATH=str(fake) + os.pathsep + os.environ["PATH"],
                        EXPECTED_WRAPPER=str(self.wrapper), ORIGINAL_MARKER=str(self.marker),
                        LEVIATHAN_STORE=str(self.store))

    def executable(self, path, body):
        path.write_text(body)
        path.chmod(0o755)

    def update(self, **env):
        return subprocess.run(["bash", str(self.scripts / "update-local.sh"), str(self.prefix)],
                              cwd=self.root, env={**self.env, **env}, capture_output=True,
                              text=True, timeout=10)

    def test_failed_build_never_moves_original_install(self):
        before = self.prefix.stat().st_ino
        result = self.update(PACKAGER_EXIT="42")
        self.assertEqual(result.returncode, 42, result.stderr)
        self.assertEqual(self.marker.read_text(), "seen")
        self.assertEqual(self.prefix.stat().st_ino, before)
        self.assertEqual(self.wrapper.read_bytes(), b"#!/bin/sh\necho old\n")
        self.assertEqual(self.store.read_bytes(), b"exact original store bytes")
        self.assertEqual(list(self.root.glob("existing app.*")), [])

    def test_success_stages_before_retaining_exact_original(self):
        before = self.prefix.stat().st_ino
        result = self.update()
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn("PASS: updated ", result.stdout)
        self.assertEqual(self.marker.read_text(), "seen")
        self.assertEqual((self.prefix / "identity").read_text(), "built")
        backup, = self.root.glob("existing app.backup-*")
        self.assertEqual(backup.stat().st_ino, before)
        self.assertEqual((backup / "bin/leviathan").read_bytes(), b"#!/bin/sh\necho old\n")
        self.assertEqual(self.store.read_bytes(), b"exact original store bytes")

    def test_missing_existing_install_refuses_without_packaging(self):
        shutil.rmtree(self.prefix)
        result = self.update()
        self.assertEqual(result.returncode, 2, result.stderr)
        self.assertFalse(self.marker.exists())
        self.assertFalse(self.prefix.exists())


if __name__ == "__main__":
    unittest.main()
