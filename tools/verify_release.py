# SPDX-License-Identifier: GPL-3.0-only
"""Validate a release against a trusted checkout. No network or package execution."""

import hashlib
import json
from pathlib import Path, PurePosixPath
import stat
import subprocess
import sys
import tempfile
import zipfile

from audit import ROOT, REQUIRED, VERSION, audit_path, files_in, require

NAME = f"IslandCoop-{VERSION}"
DLLS = {"Mods/CSTIModLoader.dll": "CSTIModLoader.dll",
        "UserData/TideMods/Plugins/IslandCoop.dll": "IslandCoop.dll"}
GUIDES = {"LICENSE", "THIRD_PARTY_NOTICES.md", "使用说明.txt", "快速开始.txt"}
ASSETS = {
    NAME + "-android.apk", NAME + "-source.zip", NAME + "-mod.zip",
    "LICENSE", "SIGNING-CERT.crt", "RELEASE.md", "VALIDATION.md", "build-info.json",
}


def digest(data):
    return hashlib.sha256(data).hexdigest()


def manifest(files):
    return "".join(f"{digest(files[name])}  {name}\n" for name in sorted(files)).encode()


def safe_members(archive, limit):
    total = 0
    names = set()
    for entry in archive.infolist():
        name = entry.filename
        parts = PurePosixPath(name)
        total += entry.file_size
        require(total <= limit, "Archive too large")
        require(not parts.is_absolute() and ".." not in parts.parts and "\\" not in name,
                f"Unsafe ZIP member: {name}")
        require(not stat.S_ISLNK(entry.external_attr >> 16), f"Unexpected ZIP symlink: {name}")
        require(name.casefold() not in names, f"Duplicate ZIP member: {name}")
        names.add(name.casefold())
    require(archive.testzip() is None, "Corrupt ZIP entry")
    return {obj.filename for obj in archive.infolist() if not obj.is_dir()}


def verify(folder):
    expected = ASSETS | {"SHA256SUMS.txt", "SHA256SUMS.sig"}
    require({p.name for p in folder.iterdir()} == expected, "Unexpected or missing release files")
    for name in expected:
        p = folder / name
        require(p.is_file() and not p.is_symlink() and p.stat().st_size < 20 * 1024 * 1024,
                "Unexpected release file: " + name)
    trusted = ROOT / "docs/SIGNING-CERT.crt"
    require((folder / "SIGNING-CERT.crt").read_bytes() == trusted.read_bytes(),
            "Certificate differs from trusted checkout")
    with tempfile.TemporaryDirectory() as scratch:
        public = Path(scratch, "public.pem")
        public.write_bytes(subprocess.check_output(
            ["openssl", "x509", "-in", str(trusted), "-pubkey", "-noout"]))
        subprocess.run(["openssl", "dgst", "-sha256", "-verify", str(public),
                        "-signature", "SHA256SUMS.sig", "SHA256SUMS.txt"], cwd=folder,
                       check=True, capture_output=True)
    expected_sums = manifest({name: (folder / name).read_bytes() for name in ASSETS})
    require((folder / "SHA256SUMS.txt").read_bytes() == expected_sums, "Release checksum mismatch")
    info = json.loads((folder / "build-info.json").read_text())
    require(info["version"] == VERSION and info["license"] == "GPL-3.0-only", "Release metadata mismatch")
    cert = subprocess.check_output(["openssl", "x509", "-in", str(trusted), "-outform", "DER"])
    require(info["certificate_sha256"] == digest(cert), "Signer identity mismatch")
    require((folder / "LICENSE").read_bytes() == (ROOT / "LICENSE").read_bytes(), "Modified license")

    with zipfile.ZipFile(folder / (NAME + "-source.zip")) as archive:
        names = safe_members(archive, 8 * 1024 * 1024)
        prefix = NAME + "/"
        require(all(n.startswith(prefix) for n in names), "Invalid source root")
        names = {n[len(prefix):] for n in names}
        require(REQUIRED <= names and names == files_in(ROOT), "Incomplete corresponding source")
        require(archive.comment.decode("ascii") == info["commit"], "Source commit mismatch")
        for name in names:
            data = archive.read(prefix + name)
            audit_path(name, data)
            require((ROOT / name).read_bytes() == data, f"Source differs from checkout: {name}")
    with zipfile.ZipFile(folder / (NAME + "-mod.zip")) as archive:
        names = safe_members(archive, 8 * 1024 * 1024)
        require(names == set(DLLS) | GUIDES | {"SHA256SUMS.txt"}, "Unexpected mod payload")
        payload = {name: archive.read(name) for name in names - {"SHA256SUMS.txt"}}
        require(manifest(payload) == archive.read("SHA256SUMS.txt"), "Mod checksum mismatch")
        for name in GUIDES:
            require(payload[name] == (ROOT / name).read_bytes(), f"Guide differs: {name}")
    with zipfile.ZipFile(folder / (NAME + "-android.apk")) as apk:
        names = safe_members(apk, 8 * 1024 * 1024)
        require({n for n in names if n.startswith("assets/")} ==
                {"assets/" + n for n in DLLS.values()} | {"assets/LICENSE.txt"}, "Unexpected APK assets")
        require(not any(n.startswith("lib/") for n in names), "Unexpected native dependency")
        require(apk.read("assets/LICENSE.txt") == payload["LICENSE"], "APK license mismatch")
        require(apk.read("classes.dex").startswith(b"dex\n"), "Missing app code")
        for path, filename in DLLS.items():
            require(apk.read("assets/" + filename) == payload[path], f"DLL mismatch: {filename}")
            require(info["dll_sha256"][filename] == digest(payload[path]), "Incorrect DLL metadata")
    print(f"RELEASE_VERIFIED {VERSION} {info['commit'][:12]} {len(names)} APK entries")


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit("Usage: python3 tools/verify_release.py RELEASE_DIRECTORY")
    verify(Path(sys.argv[1]).resolve())
