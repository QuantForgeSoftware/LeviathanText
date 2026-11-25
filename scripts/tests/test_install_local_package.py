import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import tarfile
import tempfile
import unittest

SCRIPTS = Path(__file__).resolve().parents[1]
MANIFEST = "release-manifest.json"


def package(root, marker, executable_ok=True, include_modes=True):
    paths = {
        "cli/LeviathanText.Cli": f"#!/usr/bin/env bash\n{'exit 7' if not executable_ok else f'echo {marker}'}\n",
        "api/LeviathanText.Api": "#!/usr/bin/env bash\nexit 0\n",
        "worker/LeviathanText.Worker": "#!/usr/bin/env bash\nexit 0\n",
        "web/index.html": f"<title>{marker}</title>\n",
    }
    entries = []
    for name, content in sorted(paths.items()):
        path = root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        raw = content.encode()
        path.write_bytes(raw)
        mode = 0o644 if name.endswith(".html") else 0o755
        path.chmod(mode)
        row = {"path": name, "bytes": len(raw), "sha256": hashlib.sha256(raw).hexdigest()}
        if include_modes:
            row["mode"] = mode
        entries.append(row)
    (root / MANIFEST).write_text(json.dumps({"product": "LeviathanText", "files": entries}))


def inventory(root):
    return {path.relative_to(root).as_posix(): (path.read_bytes(), path.stat().st_mode & 0o777)
            for path in root.rglob("*") if path.is_file()}


class FrozenPackageInstallTests(unittest.TestCase):
    def setUp(self):
        self.folder = tempfile.TemporaryDirectory()
        self.addCleanup(self.folder.cleanup)
        self.root = Path(self.folder.name)
        self.prefix = self.root / "application with ' quotes"
        self.marker = self.root / "unexpected-dotnet"
        fakebin = self.root / "fake-bin"
        fakebin.mkdir()
        dotnet = fakebin / "dotnet"
        dotnet.write_text("#!/usr/bin/env bash\nprintf invoked > \"$UNEXPECTED_DOTNET_MARKER\"\nexit 99\n")
        dotnet.chmod(0o755)
        self.store = self.root / "operator-store.db"
        self.store.write_bytes(b"preserved operator store bytes")
        self.env = dict(os.environ, PATH=str(fakebin) + os.pathsep + os.environ["PATH"],
                        UNEXPECTED_DOTNET_MARKER=str(self.marker), LEVIATHAN_STORE=str(self.store))

    def shell(self, name, *args):
        result = subprocess.run(["bash", str(SCRIPTS / name), *map(str, args)], cwd=self.root,
                                env=self.env, capture_output=True, text=True, timeout=10)
        self.assertFalse(self.marker.exists())
        self.assertEqual(self.store.read_bytes(), b"preserved operator store bytes")
        return result

    def test_exact_offline_install_then_update_and_rollback(self):
        old, new = self.root / "old-release", self.root / "new-release"
        package(old, "old", include_modes=False)
        package(new, "new")
        before_old, before_new = inventory(old), inventory(new)
        installed = self.shell("install-local.sh", self.prefix, "--package", old)
        self.assertEqual(installed.returncode, 0, installed.stderr)
        old_installed = inventory(self.prefix)
        self.assertTrue(before_old.items() <= old_installed.items())
        updated = self.shell("update-local.sh", self.prefix, "--package", new)
        self.assertEqual(updated.returncode, 0, updated.stderr)
        self.assertTrue(before_new.items() <= inventory(self.prefix).items())
        backups = list(self.root.glob(self.prefix.name + ".backup-*"))
        self.assertEqual(len(backups), 1)
        self.assertEqual(inventory(backups[0]), old_installed)
        rolled = self.shell("rollback-local.sh", self.prefix)
        self.assertEqual(rolled.returncode, 0, rolled.stderr)
        self.assertEqual(inventory(self.prefix), old_installed)
        self.assertEqual(inventory(old), before_old)
        self.assertEqual(inventory(new), before_new)

    def test_update_refuses_when_operator_store_is_inside_active_install(self):
        old, new = self.root / "old-release", self.root / "new-release"
        package(old, "old")
        package(new, "new")
        self.assertEqual(self.shell("install-local.sh", self.prefix, "--package", old).returncode, 0)
        private = self.prefix / "private" / "store.db"
        private.parent.mkdir()
        private.write_bytes(b"operator store")
        before = inventory(self.prefix)
        self.env["LEVIATHAN_STORE"] = str(private.relative_to(self.root))
        refused = self.shell("update-local.sh", self.prefix, "--package", new)
        self.assertEqual(refused.returncode, 2, refused.stderr)
        self.assertIn("operator store", refused.stderr)
        self.assertEqual(inventory(self.prefix), before)
        self.assertFalse(list(self.root.glob(self.prefix.name + ".backup-*")))

    def test_update_refuses_operator_store_through_stable_ancestor_alias(self):
        old, new = self.root / "old-release", self.root / "new-release"
        package(old, "old")
        package(new, "new")
        self.assertEqual(self.shell("install-local.sh", self.prefix, "--package", old).returncode, 0)
        private = self.prefix / "store.db"
        private.write_bytes(b"aliased operator store")
        alias = self.root / "other spelling"
        alias.symlink_to(self.prefix, target_is_directory=True)
        before = inventory(self.prefix)
        self.env["LEVIATHAN_STORE"] = str(alias / private.name)
        refused = self.shell("update-local.sh", self.prefix, "--package", new)
        self.assertEqual(refused.returncode, 2, refused.stderr)
        self.assertEqual(inventory(self.prefix), before)
        self.assertEqual(private.read_bytes(), b"aliased operator store")
        self.assertFalse(list(self.root.glob(self.prefix.name + ".backup-*")))

    def assert_rollback_refuses_operator_store(self, in_backup):
        old, new = self.root / "old-release", self.root / "new-release"
        package(old, "old")
        package(new, "new")
        self.assertEqual(self.shell("install-local.sh", self.prefix, "--package", old).returncode, 0)
        self.assertEqual(self.shell("update-local.sh", self.prefix, "--package", new).returncode, 0)
        backup, = self.root.glob(self.prefix.name + ".backup-*")
        private = (backup if in_backup else self.prefix) / "store.db"
        private.write_bytes(b"operator store")
        active_before, backup_before = inventory(self.prefix), inventory(backup)
        self.env["LEVIATHAN_STORE"] = str(private)
        listed = self.shell("rollback-local.sh", self.prefix, "--list")
        self.assertEqual(listed.returncode, 0, listed.stderr)
        self.assertIn(str(backup), listed.stdout)
        refused = self.shell("rollback-local.sh", self.prefix, "--backup", backup)
        self.assertEqual(refused.returncode, 2, refused.stderr)
        self.assertEqual(inventory(self.prefix), active_before)
        self.assertEqual(inventory(backup), backup_before)
        self.assertFalse(list(self.root.glob(self.prefix.name + ".failed-*")))

    def test_rollback_refuses_operator_store_in_active_install_but_can_list(self):
        self.assert_rollback_refuses_operator_store(False)

    def test_rollback_refuses_operator_store_in_selected_backup_but_can_list(self):
        self.assert_rollback_refuses_operator_store(True)

    def test_tampered_package_and_failing_smoke_keep_existing_prefix(self):
        old = self.root / "old-release"
        package(old, "old")
        self.assertEqual(self.shell("install-local.sh", self.prefix, "--package", old).returncode, 0)
        before = inventory(self.prefix)
        tampered = self.root / "tampered"
        package(tampered, "bad")
        (tampered / "web/index.html").write_text("<title>x!!</title>\n")
        failed = self.shell("update-local.sh", self.prefix, "--package", tampered)
        self.assertNotEqual(failed.returncode, 0)
        self.assertIn("staging refused", failed.stderr)
        broken = self.root / "broken"
        package(broken, "broken", executable_ok=False)
        self.assertEqual(self.shell("install-local.sh", self.prefix, "--force", "--package", broken).returncode, 7)
        self.assertEqual(inventory(self.prefix), before)
        self.assertFalse(list(self.root.glob(self.prefix.name + ".backup-*")))
        self.assertFalse(list(self.root.glob(".lt-install.*")))

    def test_rollback_with_trusted_manifest_restores_only_matching_payload(self):
        old, new = self.root / "old-release", self.root / "new-release"
        package(old, "old")
        package(new, "new")
        old_sha = hashlib.sha256((old / MANIFEST).read_bytes()).hexdigest()
        new_sha = hashlib.sha256((new / MANIFEST).read_bytes()).hexdigest()
        self.assertEqual(self.shell("install-local.sh", self.prefix, "--package", old).returncode, 0)
        old_install = inventory(self.prefix)
        self.assertEqual(self.shell("update-local.sh", self.prefix, "--package", new).returncode, 0)
        new_install = inventory(self.prefix)
        backup, = self.root.glob(self.prefix.name + ".backup-*")
        wrong = self.shell("rollback-local.sh", self.prefix, "--backup", backup, "--manifest-sha256", new_sha)
        self.assertEqual(wrong.returncode, 1, wrong.stderr)
        self.assertIn("manifest digest differs", wrong.stderr)
        self.assertEqual(inventory(self.prefix), new_install)
        self.assertEqual(inventory(backup), old_install)
        restored = self.shell("rollback-local.sh", self.prefix, "--backup", backup, "--manifest-sha256", old_sha)
        self.assertEqual(restored.returncode, 0, restored.stderr)
        self.assertEqual(inventory(self.prefix), old_install)
        retained, = self.root.glob(self.prefix.name + ".failed-*")
        self.assertEqual(inventory(retained), new_install)

    def test_pinned_rollback_refuses_changed_binary_before_smoke(self):
        old, new = self.root / "old-release", self.root / "new-release"
        package(old, "old")
        package(new, "new")
        old_sha = hashlib.sha256((old / MANIFEST).read_bytes()).hexdigest()
        self.assertEqual(self.shell("install-local.sh", self.prefix, "--package", old).returncode, 0)
        self.assertEqual(self.shell("update-local.sh", self.prefix, "--package", new).returncode, 0)
        backup, = self.root.glob(self.prefix.name + ".backup-*")
        binary = backup / "cli/LeviathanText.Cli"
        marker = self.root / "unexpected-smoke"
        binary.write_text(f'#!/bin/sh\nprintf touched > "{marker}"\n')
        before = inventory(self.prefix)
        bad_backup = inventory(backup)
        result = self.shell("rollback-local.sh", self.prefix, "--manifest-sha256", old_sha)
        self.assertEqual(result.returncode, 1, result.stderr)
        self.assertIn("package member metadata differs", result.stderr)
        self.assertFalse(marker.exists())
        self.assertEqual(inventory(self.prefix), before)
        self.assertEqual(inventory(backup), bad_backup)

    def test_expected_manifest_digest_gates_install_and_update(self):
        old, new = self.root / "old-release", self.root / "new-release"
        package(old, "old")
        package(new, "new")
        old_digest = hashlib.sha256((old / MANIFEST).read_bytes()).hexdigest()
        new_digest = hashlib.sha256((new / MANIFEST).read_bytes()).hexdigest()
        refused = self.shell("install-local.sh", self.prefix, "--package", old, "--manifest-sha256", new_digest)
        self.assertEqual(refused.returncode, 1, refused.stderr)
        self.assertIn("manifest digest differs", refused.stderr)
        self.assertFalse(self.prefix.exists())
        installed = self.shell("install-local.sh", self.prefix, "--package", old, "--manifest-sha256", old_digest)
        self.assertEqual(installed.returncode, 0, installed.stderr)
        before = inventory(self.prefix)
        refused = self.shell("update-local.sh", self.prefix, "--package", new, "--manifest-sha256", old_digest)
        self.assertEqual(refused.returncode, 1, refused.stderr)
        self.assertEqual(inventory(self.prefix), before)
        self.assertFalse(list(self.root.glob(self.prefix.name + ".backup-*")))
        updated = self.shell("update-local.sh", self.prefix, "--package", new, "--manifest-sha256", new_digest)
        self.assertEqual(updated.returncode, 0, updated.stderr)
        self.assertEqual((self.prefix / "web/index.html").read_text(), "<title>new</title>\n")

    def test_rollback_matches_literal_prefix(self):
        self.prefix = self.root / "pilot[1]"
        stamp = "20260101T000000Z"
        real = self.root / (self.prefix.name + ".backup-" + stamp)
        other = self.root / ("pilot1.backup-" + stamp)
        package(real, "real")
        package(other, "other")
        before = inventory(other)
        listed = self.shell("rollback-local.sh", self.prefix, "--list")
        self.assertEqual(listed.stdout.splitlines(), [str(real)])
        rolled = self.shell("rollback-local.sh", self.prefix)
        self.assertEqual(rolled.returncode, 0, rolled.stderr)
        self.assertEqual((self.prefix / "web/index.html").read_text(), "<title>real</title>\n")
        self.assertEqual(inventory(other), before)

    def test_rollback_refuses_an_occupied_retention_path(self):
        stamp = "20260101T000000Z"
        backup = self.root / (self.prefix.name + ".backup-" + stamp)
        occupied = self.root / (self.prefix.name + ".failed-" + stamp)
        package(self.prefix, "current")
        package(backup, "backup")
        package(occupied, "existing")
        fake_date = self.root / "fake-bin/date"
        fake_date.write_text(f"#!/usr/bin/env bash\necho {stamp}\n")
        fake_date.chmod(0o755)
        before = {root: inventory(root) for root in (self.prefix, backup, occupied)}
        rolled = self.shell("rollback-local.sh", self.prefix)
        self.assertNotEqual(rolled.returncode, 0)
        self.assertEqual({root: inventory(root) for root in before}, before)

    def test_rollback_refuses_if_the_active_directory_changes_during_smoke(self):
        backup = self.root / (self.prefix.name + ".backup-20260101T000000Z")
        moved = self.root / "original-current"
        package(self.prefix, "current")
        package(backup, "backup")
        before = inventory(self.prefix)
        smoke = backup / "cli/LeviathanText.Cli"
        smoke.write_text(
            '#!/usr/bin/env bash\n'
            'mv "$TEST_PREFIX" "$TEST_MOVED"\n'
            'mkdir "$TEST_PREFIX"\n'
            'echo replacement > "$TEST_PREFIX/marker"\n'
        )
        saved_backup = inventory(backup)
        self.env.update(TEST_PREFIX=str(self.prefix), TEST_MOVED=str(moved))
        result = self.shell("rollback-local.sh", self.prefix)
        self.assertEqual(result.returncode, 2, result.stderr)
        self.assertIn("install prefix changed during verification", result.stderr)
        self.assertEqual(inventory(moved), before)
        self.assertEqual(inventory(backup), saved_backup)
        self.assertEqual((self.prefix / "marker").read_text(), "replacement\n")
        self.assertFalse(list(self.root.glob(self.prefix.name + ".failed-*")))

    def test_bad_member_paths_symlinks_unlisted_files_and_modes_refuse(self):
        for variant in ("traversal", "symlink", "extra", "mode", "duplicate"):
            with self.subTest(variant=variant):
                source = self.root / variant
                package(source, "generated")
                manifest = source / MANIFEST
                if variant == "traversal":
                    obj = json.loads(manifest.read_bytes())
                    obj["files"][0]["path"] = "../outside"
                    manifest.write_text(json.dumps(obj))
                elif variant == "symlink":
                    member = source / "web/index.html"
                    member.unlink()
                    member.symlink_to(self.store)
                elif variant == "extra":
                    (source / "unlisted").write_text("extra")
                elif variant == "mode":
                    (source / "cli/LeviathanText.Cli").chmod(0o644)
                else:
                    raw = manifest.read_text().replace('"product":', '"product":"LeviathanText","product":', 1)
                    manifest.write_text(raw)
                result = self.shell("install-local.sh", self.prefix, "--package", source)
                self.assertNotEqual(result.returncode, 0)
                self.assertIn("staging refused", result.stderr)
                self.assertFalse(self.prefix.exists())

    def test_package_option_does_not_admit_non_directory_or_existing_symlink_prefix(self):
        package_dir = self.root / "package"
        package(package_dir, "generated")
        elsewhere = self.root / "elsewhere"
        elsewhere.mkdir()
        self.prefix.symlink_to(elsewhere, target_is_directory=True)
        result = self.shell("install-local.sh", self.prefix, "--force", "--package", package_dir)
        self.assertEqual(result.returncode, 2)
        self.assertTrue(self.prefix.is_symlink())
        self.assertEqual(list(elsewhere.iterdir()), [])

    def test_direct_stager_refuses_non_regular_manifest_without_blocking(self):
        source = self.root / "fifo-release"
        package(source, "generated")
        manifest = source / MANIFEST
        manifest.unlink()
        os.mkfifo(manifest)
        output = self.root / "direct-output"
        result = subprocess.run([sys.executable, "-I", "-B", str(SCRIPTS / "stage-release.py"),
                                 str(source), str(output)], capture_output=True, timeout=3)
        self.assertEqual(result.returncode, 1)
        self.assertFalse(output.exists())

    def test_sealed_archive_is_deterministic_and_stager_compatible(self):
        archives = []
        for suffix in ("one", "two"):
            source = self.root / suffix
            package(source, "same")
            (source / MANIFEST).unlink()
            archive = self.root / f"{suffix}.tar.gz"
            result = subprocess.run(
                [sys.executable, "-I", "-B", str(SCRIPTS / "seal-release.py"),
                 str(source), str(archive), "osx-arm64", "generated", "10.0", "true"],
                capture_output=True, text=True, timeout=10)
            self.assertEqual(result.returncode, 0, result.stderr)
            contents = inventory(source)
            with tarfile.open(archive, "r:gz") as entries:
                members = entries.getmembers()
                self.assertEqual(len(members), len(contents))
                self.assertEqual({member.name: (entries.extractfile(member).read(), member.mode)
                                  for member in members if member.isfile()}, contents)
            self.assertEqual(self.shell("install-local.sh", self.prefix, "--force", "--package", source).returncode, 0)
            archives.append(archive.read_bytes())
        self.assertEqual(archives[0], archives[1])

    def test_sealing_refuses_an_existing_archive_or_symlink_member(self):
        source = self.root / "source"
        package(source, "same")
        manifest = source / MANIFEST
        manifest.unlink()
        archive = self.root / "existing.tar.gz"
        archive.write_bytes(b"existing archive")
        command = [sys.executable, "-I", "-B", str(SCRIPTS / "seal-release.py"),
                   str(source), str(archive), "osx-arm64", "generated", "10.0", "true"]
        self.assertNotEqual(subprocess.run(command, capture_output=True, timeout=10).returncode, 0)
        self.assertEqual(archive.read_bytes(), b"existing archive")
        self.assertFalse(manifest.exists())
        archive.unlink()
        (source / "link").symlink_to(self.store)
        self.assertNotEqual(subprocess.run(command, capture_output=True, timeout=10).returncode, 0)
        self.assertFalse(manifest.exists())
        self.assertFalse(archive.exists())


if __name__ == "__main__":
    unittest.main()
