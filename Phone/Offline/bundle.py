# SPDX-License-Identifier: GPL-3.0-only
"""Embed only the verified public build and its corresponding sources."""
import argparse
import io
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(ROOT / "Phone"))
import full
from audit import require
from Native.prepare import REV as RUNTIME_REVISION
from Native.notices import verified as native_notices
from pack import archive, source
from verify_release import manifest, safe_members

FRAMEWORK = "IslandCoop-Framework-Fix-test3.apk"
COMBINED = "IslandCoop-Android-403-test3.apk"
RUNTIME_SUM = "ec796430ea8626d544976974d748b0ea3277230be697d951f2d03e7a7e701a18"
RUNTIME_ZIP = "LemonLoader-" + RUNTIME_REVISION + ".zip"


def runtime_source():
    parts = ["Cargo.toml", "Cargo.lock", "Rust", "Dependencies/Il2CppAssemblyGenerator", "LICENSE.md", "NOTICE.txt"]
    with tempfile.TemporaryDirectory() as tmp:
        local = os.environ.get("CSTI_RUNTIME_SOURCE")
        directory = Path(local) if local else Path(tmp) / "runtime"
        if not local:
            subprocess.run(["git", "init", "-q", str(directory)], check=True)
            subprocess.run(["git", "-C", str(directory), "fetch", "--depth=1",
                            "https://github.com/LemonLoader/MelonLoader.git", RUNTIME_REVISION], check=True)
        data = subprocess.check_output(["git", "-C", str(directory), "archive", "--format=zip", RUNTIME_REVISION, "--", *parts])
        with zipfile.ZipFile(io.BytesIO(data)) as z:
            safe_members(z, 1024 * 1024)
            files = {p.filename: z.read(p) for p in z.infolist() if not p.is_dir()}
    require(full.sha(manifest(files)) == RUNTIME_SUM, "Unexpected runtime source")
    return files


def public_binary():
    require(os.environ.get("CSTI_DIRECT", "1") == "1", "Only the public installer can be exported")
    stage = Path(os.environ["CSTI_FRAMEWORK_DIR"]).resolve()
    path = stage / FRAMEWORK
    require(path.is_file() and not path.is_symlink(), "Missing signed public installer")
    subprocess.run([sys.executable, str(HERE / "package.py"), FRAMEWORK], cwd=stage, check=True)
    subprocess.run(["dotnet", "tools/Builder.dll", "work/Packaged.dll"], cwd=stage, check=True)
    binary = path.read_bytes()
    with zipfile.ZipFile(io.BytesIO(binary)) as z:
        names = safe_members(z, 160 * 1024 * 1024)
        require("assets/IslandOffline/melon_data.zip" in names, "Missing bundled framework")
        require(not any("libunity.so" in p or "unity-arm64.zip" in p or "2019.4.38.zip" in p for p in names), "Unexpected embedded runtime")
        xml = z.read("AndroidManifest.xml")
        require("local.island.coop.frameworkinstall".encode("utf-16le") in xml, "Wrong installer ID")
        require(z.read("assets/IslandOffline/NOTICE.txt") == (HERE / "DIRECT.txt").read_bytes(),
                "Incorrect public notice")
    return binary


def sources():
    files = {
        "IslandCoop-source.zip": source(),
        "LemonLoaderInstaller-" + full.REVISION + ".zip": archive(full.installer_source()),
        RUNTIME_ZIP: archive(runtime_source()),
        "NativeSources.zip": native_notices((Path(os.environ["CSTI_FRAMEWORK_DIR"]) / "work/NativeSources.zip").read_bytes()),
        "Inter-License.txt": (ROOT / "Phone/Inter-License.txt").read_bytes(),
        "NOTICES.txt": (HERE / "DIRECT.txt").read_bytes(),
        "BUILD.md": (HERE / "README.md").read_bytes(),
        "LICENSE": (ROOT / "LICENSE").read_bytes(),
    }
    files["SHA256SUMS.txt"] = manifest(files)
    return archive(files)


def main():
    parser = argparse.ArgumentParser()
    target = parser.add_mutually_exclusive_group(required=True)
    target.add_argument("--write", type=Path)
    target.add_argument("--check", type=Path)
    args = parser.parse_args()
    files = {FRAMEWORK: public_binary(), full.SRC: sources()}
    if args.write:
        for name, data in files.items():
            with (args.write / name).open("xb") as f:
                f.write(data)
        return
    files.update({n: (ROOT / "Build" / n).read_bytes() for n in ["IslandCoop.dll", "CSTIModLoader.dll"]})
    files["LICENSE.txt"] = (ROOT / "LICENSE").read_bytes()
    with zipfile.ZipFile(args.check) as z:
        names = safe_members(z, 80 * 1024 * 1024)
        require({name for name in names if name.startswith("assets/")} == {"assets/" + key for key in files},
                "Unexpected Android helper assets")
        for name, payload in files.items():
            require(z.read("assets/" + name) == payload, "Embedded file mismatch " + name)
        require(not any(n.startswith("lib/") for n in names), "Unexpected native library")
    print("ANDROID_FIX_PASS exact public installer, corresponding sources, notices and both mod files")


if __name__ == "__main__":
    main()
