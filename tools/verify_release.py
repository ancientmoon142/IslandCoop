# SPDX-License-Identifier: GPL-3.0-only
"""Validate a release against a trusted checkout. No network or package execution."""

import hashlib
import io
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
DESKTOP = (NAME + "-win-linux.zip", NAME + "-plugin-only.zip")
FULL = NAME + "-android-full.apk"
TEAM = NAME + "-team.zip"
ASSETS = {
    *DESKTOP, FULL, TEAM,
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


def verify_bundles(folder, manual, info):
    package = "BepInEx/plugins/IslandCoop/"
    main = package + "IslandCoop.Desktop.dll"
    tls = package + "BouncyCastle.Cryptography.dll"
    docs = "IslandCoop-docs/"
    source_bytes = None
    pc = None
    for edition in DESKTOP:
        with zipfile.ZipFile(folder / edition) as kit:
            names = safe_members(kit, 16 * 1024 * 1024)
            payload = {n: kit.read(n) for n in names if n != docs + "SHA256SUMS.txt"}
            require(manifest(payload) == kit.read(docs + "SHA256SUMS.txt"), "Desktop checksum mismatch")
            require({n for n in names if n.startswith("BepInEx/plugins/")} == {main, tls}, "Unexpected plugin")
            require(digest(payload[main]) == info["plugin_sha256"], "Desktop plugin mismatch")
            require(not any(n.startswith("BepInEx/config/") or n.endswith((".apk", ".dat", ".log")) for n in names),
                    "Unexpected private desktop files")
            if edition == DESKTOP[0]:
                require({"winhttp.dll", "doorstop_config.ini", ".doorstop_version", "BepInEx/core/BepInEx.dll",
                         "IslandCoop-Windows.exe", "IslandCoop-Linux.sh"} <= names, "Missing desktop setup files")
                require(kit.getinfo("IslandCoop-Linux.sh").external_attr >> 16 & 0o111, "Missing executable mode")
                pc = {n: kit.read(n) for n in names}
                source_bytes = payload[docs + "source.zip"]
                with zipfile.ZipFile(io.BytesIO(source_bytes)) as code:
                    require(safe_members(code, 8 * 1024 * 1024) == {NAME + "/" + n for n in files_in(ROOT)},
                            "Missing desktop source")
                    for path in files_in(ROOT):
                        require(code.read(NAME + "/" + path) == (ROOT / path).read_bytes(), "Unexpected source " + path)
            else:
                require(all(n in (main, tls, "IslandCoop-README.txt") or n.startswith(docs) for n in names),
                        "Unexpected plugin-only payload")
                require(all(pc[n] == payload[n] for n in payload), "Desktop kits differ")

    with zipfile.ZipFile(folder / FULL) as app:
        names = safe_members(app, 48 * 1024 * 1024)
        base = {"assets/" + n for n in DLLS.values()} | {"assets/LICENSE.txt"}
        require({n for n in names if n.startswith("assets/")} ==
                base | {"assets/LemonLoaderInstaller.apk", "assets/Sources.zip"}, "Unexpected full APK asset")
        require(not any(n.startswith("lib/") for n in names), "Unexpected native dependency")
        require(app.read("assets/LICENSE.txt") == manual["LICENSE"] and app.read("classes.dex").startswith(b"dex\n"),
                "Full helper code or license mismatch")
        for path, filename in DLLS.items():
            require(app.read("assets/" + filename) == manual[path], "Full helper DLL mismatch")
        require(digest(app.read("assets/LemonLoaderInstaller.apk")) ==
                "fe0814833266800fb52927c7cfa3ccaff7da952bd77cb40f23b1251a24fb2c78", "Wrong original installer")
        with zipfile.ZipFile(io.BytesIO(app.read("assets/Sources.zip"))) as code:
            original = "LemonLoaderInstaller-39cddc6e6d4c736d5210f1e7ea15c89d09963c5f.zip"
            names = safe_members(code, 8 * 1024 * 1024)
            require(names == {original, "IslandCoop-source.zip", "LICENSE", "NOTICES.txt", "Inter-License.txt",
                              "SHA256SUMS.txt"}, "Incorrect bundled source")
            require(code.read("IslandCoop-source.zip") == source_bytes, "Bundled source mismatch")
            require(manifest({n: code.read(n) for n in names if n != "SHA256SUMS.txt"}) ==
                    code.read("SHA256SUMS.txt"), "Source hashes differ")
            with zipfile.ZipFile(io.BytesIO(code.read(original))) as upstream:
                paths = safe_members(upstream, 4 * 1024 * 1024)
                require(digest(manifest({n: upstream.read(n) for n in paths})) ==
                        "d1479073b4864df145ae02b70740bbf9eb6e704434e44565f81e0f64b6f1672c", "Installer source differs")
    with zipfile.ZipFile(folder / TEAM) as kit:
        names = safe_members(kit, 65 * 1024 * 1024)
        require(names == {"PC/" + n for n in pc} | {"Android/" + FULL, "START.txt"}, "Incorrect combined bundle")
        require(all(kit.read("PC/" + n) == pc[n] for n in pc), "Combined desktop mismatch")
        require(kit.getinfo("PC/IslandCoop-Linux.sh").external_attr >> 16 & 0o111, "Missing combined installer mode")
        require(kit.read("Android/" + FULL) == (folder / FULL).read_bytes(), "Combined APK mismatch")
        require(kit.read("START.txt").decode("utf-8-sig").replace("\r\n", "\n") ==
                (ROOT / "Desktop/Start.txt").read_text(), "Missing quick start")
    print("ALL_BUNDLES_VERIFIED")


def verify(folder):
    expected = ASSETS | {"SHA256SUMS.txt", "SHA256SUMS.sig"}
    require({p.name for p in folder.iterdir()} == expected, "Unexpected or missing release files")
    for name in expected:
        p = folder / name
        require(p.is_file() and not p.is_symlink() and p.stat().st_size < (55 if name in (TEAM, FULL) else 20) * 1024 * 1024,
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
    require(info["version"] == VERSION and info["protocol"] == 7 and info["license"] == "GPL-3.0-only", "Release metadata mismatch")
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
    verify_bundles(folder, payload, info)
    print(f"RELEASE_VERIFIED {VERSION} {info['commit'][:12]} {len(names)} APK entries")


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit("Usage: python3 tools/verify_release.py RELEASE_DIRECTORY")
    verify(Path(sys.argv[1]).resolve())
