# SPDX-License-Identifier: GPL-3.0-only
"""Create the optional self-contained Android helper's two additional assets."""
import argparse
import hashlib
import io
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "Desktop"))
from pack import archive, source
from audit import require
from verify_release import manifest, safe_members

APK = "LemonLoaderInstaller.apk"
SRC = "Sources.zip"
INSTALLER = "fe0814833266800fb52927c7cfa3ccaff7da952bd77cb40f23b1251a24fb2c78"
REVISION = "39cddc6e6d4c736d5210f1e7ea15c89d09963c5f"
UPSTREAM = "https://github.com/LemonLoader/MelonLoaderInstaller.git"
FONT = "262481e844521b326f5ecd053e59b98c8b2da78c8ee1bdbb6e8174305e54935a"
# Pin a sorted file manifest, independent of Git version and archive timestamps.
SOURCE_SUM = "d1479073b4864df145ae02b70740bbf9eb6e704434e44565f81e0f64b6f1672c"
PARTS = ["App", "Core", "LICENSE", "README.md", "package_warnings.json", "MelonLoader.Installer.sln"]


def sha(data):
    return hashlib.sha256(data).hexdigest()


def installer_source():
    with tempfile.TemporaryDirectory() as tmp:
        local = os.environ.get("CSTI_INSTALLER_SOURCE")
        directory = Path(local) if local else Path(tmp) / "installer"
        if not local:
            subprocess.run(["git", "init", "-q", str(directory)], check=True)
            subprocess.run(["git", "-C", str(directory), "fetch", "--depth=1", UPSTREAM, REVISION], check=True)
        data = subprocess.check_output(["git", "-C", str(directory), "archive", "--format=zip", REVISION, "--", *PARTS])
        with zipfile.ZipFile(io.BytesIO(data)) as z:
            safe_members(z, 4 * 1024 * 1024)
            sources = {p.filename: z.read(p) for p in z.infolist() if not p.is_dir()}
    require(sha(manifest(sources)) == SOURCE_SUM, "Incorrect installer source files")
    return sources


def extras():
    binary = Path(os.environ["CSTI_INSTALLER"]).read_bytes()
    require(sha(binary) == INSTALLER, "Use the original installer from release 0.6.5.1")
    font = (ROOT / "Phone/Inter-License.txt").read_bytes()
    require(sha(font) == FONT, "Incorrect Inter license")
    sources = {
        "IslandCoop-source.zip": source(),
        "LemonLoaderInstaller-" + REVISION + ".zip": archive(installer_source()),
        "Inter-License.txt": font,
        "NOTICES.txt": (ROOT / "Phone/Framework.txt").read_bytes(),
        "LICENSE": (ROOT / "LICENSE").read_bytes(),
    }
    sources["SHA256SUMS.txt"] = manifest(sources)
    return {APK: binary, SRC: archive(sources)}


def main():
    parser = argparse.ArgumentParser()
    target = parser.add_mutually_exclusive_group(required=True)
    target.add_argument("--write", type=Path)
    target.add_argument("--check", type=Path)
    args = parser.parse_args()
    payload = extras()
    if args.write:
        for name, data in payload.items():
            (args.write / name).write_bytes(data)
        return
    with zipfile.ZipFile(args.check) as z:
        names = safe_members(z, 48 * 1024 * 1024)
        payload.update({dll: (ROOT / "Build" / dll).read_bytes() for dll in ["IslandCoop.dll", "CSTIModLoader.dll"]})
        payload["LICENSE.txt"] = (ROOT / "LICENSE").read_bytes()
        require({n for n in names if n.startswith("assets/")} == {"assets/" + key for key in payload}, "Unexpected full APK contents")
        for name, data in payload.items():
            require(z.read("assets/" + name) == data, "Full APK payload mismatch " + name)
        require(z.testzip() is None and all(not n.startswith("lib/") for n in names), "Invalid full APK")
    print("ANDROID_FULL_PASS matching installer, both sources, notices and mod payloads")


if __name__ == "__main__":
    main()
