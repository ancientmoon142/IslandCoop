# SPDX-License-Identifier: GPL-3.0-only
"""Build the separate public test release or verify the exact local assets."""
import argparse
import io
import os
from pathlib import Path
import subprocess
import tempfile
import zipfile

from bundle import COMBINED, FRAMEWORK, HERE, ROOT, RUNTIME_SUM, RUNTIME_ZIP, full, public_binary, sources
from Native.notices import verified as native_notices
from audit import REQUIRED, audit_path, require
from verify_release import NAME, digest, manifest, safe_members

PAIR = "IslandCoop-Android-403-test3.zip"
SOURCES = "IslandCoop-Framework-Fix-test3-source.zip"
LITE = "IslandCoop-0.6.0-rc.1-android.apk"
OLD_SOURCE = "IslandCoop-0.6.0-rc.1-source.zip"
OLD = {
    LITE: "866eba4dd01478ce3a1e7c8474258553e100cfb147cf2c1c0a223cde87a76260",
    OLD_SOURCE: "8cd35044ac693021b2973998bef4e606e67f14075bac739e1dd361ea1093a957",
}
PAYLOADS = {
    "CSTIModLoader.dll": "49309fa995a5824868151fb2d208397767f76c03c67b2e4c297c51bcdf0475c6",
    "IslandCoop.dll": "381046ebd0e8ba2afe26b7f148e5badbed1b8e8e2c5174502730c324c11985e0",
}
STARTUP = {
    "Island.Bootstrap.so": "63748015aff84ab142b0782cd58e03a2b95ccd77aedf535b6417d29b43b78bce",
    "Island.Generator.dll": "78f8a80443adfc0a624175746dff8d3a27ffed19de3ea6fa11dec14fe2a6b697",
    "NativeSources.zip": "f0a81e81d452ab60bf7a178f75863b94a21f2b142f3c9baad56f02b5eddde85d",
}
CERT = "SIGNING-CERT.crt"
INSTALLER_CERT = "FRAMEWORK-SIGNER.crt"
TRUST = ROOT / "docs" / CERT
SUM = "SHA256SUMS.txt"
SIG = "SHA256SUMS.sig"
PUBLIC = {COMBINED, FRAMEWORK, PAIR, SOURCES, CERT, INSTALLER_CERT, "RELEASE.md", "LICENSE"}
MIB = 1024 * 1024


def apk_pair(parts):
    output = io.BytesIO()
    with zipfile.ZipFile(output, "w") as z:
        for name, payload in sorted(parts.items()):
            info = zipfile.ZipInfo(name, (2026, 12, 30, 0, 0, 0))
            info.external_attr = 0o100644 << 16
            z.writestr(info, payload)
    return output.getvalue()


def create(folder, legacy):
    require(legacy, "Supply the directory of original 0.6.0-rc.1 files with --legacy")
    require(not folder.exists(), "Use a new release directory")
    parts = {name: (legacy / name).read_bytes() for name in OLD}
    require({name: digest(value) for name, value in parts.items()} == OLD, "Wrong original helper or sources")
    keydir = Path(os.environ["COOP_KEY_DIR"])
    require((keydir / "public.pem").read_bytes() == TRUST.read_bytes(), "Wrong project signer")
    data = {
        "LICENSE": (ROOT / "LICENSE").read_bytes(),
        "RELEASE.md": (HERE / "RELEASE.md").read_bytes(),
        CERT: TRUST.read_bytes(),
        INSTALLER_CERT: (Path(os.environ["INSTALL_SIGN_DIR"]) / "public.pem").read_bytes(),
        FRAMEWORK: public_binary(),
        COMBINED: (ROOT / "Phone" / "out" / COMBINED).read_bytes(),
        SOURCES: sources(),
    }
    pack = {
        FRAMEWORK: data[FRAMEWORK],
        LITE: parts[LITE],
        "LICENSE": data["LICENSE"],
        "START.txt": (HERE / "START.txt").read_text().replace("\n", "\r\n").encode("utf-8-sig"),
        "Sources/" + OLD_SOURCE: parts[OLD_SOURCE],
        "Sources/" + SOURCES: data[SOURCES],
    }
    pack[SUM] = manifest(pack)
    data[PAIR] = apk_pair(pack)
    require(set(data) == PUBLIC, "Unexpected public release files")
    check_content(data)
    data[SUM] = manifest(data)
    folder.mkdir(parents=True)
    for name, content in data.items():
        (folder / name).write_bytes(content)
    subprocess.run(["openssl", "dgst", "-sha256", "-keyform", "DER", "-sign",
                    str((keydir / "private.pk8").resolve()), "-out", SIG, SUM], cwd=folder, check=True)


def check_content(data):
    require(data[CERT] == TRUST.read_bytes(), "Mismatched helper certificate")
    require(digest(data[INSTALLER_CERT]) == "7661b5dc30c9ef9e80f7215a99c4892f91287c4040eb01aef322a2303b7f68e1",
            "Unexpected certificate file")
    der = subprocess.check_output(["openssl", "x509", "-outform", "DER"], input=data[INSTALLER_CERT])
    require(digest(der) == "40e902fd3982598502df2831b4995eb4346e5b95cceb833dfc640c232882d164",
            "Mismatched framework signer")
    require(data["LICENSE"] == (ROOT / "LICENSE").read_bytes(), "License mismatch")
    require(data["RELEASE.md"] == (HERE / "RELEASE.md").read_bytes(), "Release description mismatch")
    require(len(data[FRAMEWORK]) <= 64 * MIB, "Installer exceeds the helper export limit")
    with zipfile.ZipFile(io.BytesIO(data[FRAMEWORK])) as z:
        names = safe_members(z, 160 * MIB)
        require(len(names) == 987 and not any("libunity.so" in n or "unity-arm64.zip" in n or "2019.4.38.zip" in n for n in names),
                "Unexpected runtime or extra files")
        require(digest(z.read("assets/IslandOffline/melon_data.zip")) ==
                "1c8bab9b0bf7a462f5efe03e8dc253f0f520357915641669d0910f6a9800f3a6", "Wrong framework")
        crates = native_notices(z.read("assets/IslandOffline/NativeSources.zip"))
        for entry, checksum in STARTUP.items():
            require(digest(z.read("assets/IslandOffline/" + entry)) == checksum, "Unexpected startup file " + entry)
        require(z.read("assets/IslandOffline/NOTICE.txt") == (HERE / "DIRECT.txt").read_bytes(),
                "Wrong build notice")
    with zipfile.ZipFile(io.BytesIO(data[COMBINED])) as z:
        names = safe_members(z, 80 * MIB)
        expected = {"assets/" + x for x in [FRAMEWORK, "Sources.zip", "LICENSE.txt", *PAYLOADS]}
        require({n for n in names if n.startswith("assets/")} == expected, "Unexpected helper payloads")
        require(z.read("assets/" + FRAMEWORK) == data[FRAMEWORK], "Different exported APK")
        require(z.read("assets/Sources.zip") == data[SOURCES], "Different exported source")
        for dll, expected in PAYLOADS.items():
            require(digest(z.read("assets/" + dll)) == expected, "Mod payload changed")
    with zipfile.ZipFile(io.BytesIO(data[PAIR])) as z:
        names = safe_members(z, 80 * MIB)
        require(names == {FRAMEWORK, LITE, "START.txt", "LICENSE", "Sources/" + OLD_SOURCE,
                          "Sources/" + SOURCES, SUM}, "Unexpected pair content")
        require(z.read(SUM) == manifest({n: z.read(n) for n in names - {SUM}}), "Bad pair manifest")
        require(z.read("START.txt").decode("utf-8-sig").replace("\r\n", "\n") == (HERE / "START.txt").read_text() and
                z.read("LICENSE") == data["LICENSE"], "Wrong installation guide or license")
        require(z.read(FRAMEWORK) == data[FRAMEWORK] and z.read("Sources/" + SOURCES) == data[SOURCES],
                "Mismatched public version")
        require(digest(z.read(LITE)) == OLD[LITE] and digest(z.read("Sources/" + OLD_SOURCE)) == OLD[OLD_SOURCE],
                "Mismatched previous version")
    with zipfile.ZipFile(io.BytesIO(data[SOURCES])) as z:
        files = safe_members(z, 8 * MIB)
        require(z.read(SUM) == manifest({n: z.read(n) for n in files - {SUM}}), "Source checksum mismatch")
        installer = "LemonLoaderInstaller-" + full.REVISION + ".zip"
        require(files == {SUM, "IslandCoop-source.zip", installer, RUNTIME_ZIP, "NativeSources.zip",
                          "Inter-License.txt", "NOTICES.txt", "BUILD.md", "LICENSE"}, "Unexpected source bundle")
        require(z.read("LICENSE") == data["LICENSE"] and digest(z.read("Inter-License.txt")) == full.FONT and
                z.read("NOTICES.txt") == (HERE / "DIRECT.txt").read_bytes(), "Wrong third party notices")
        with zipfile.ZipFile(io.BytesIO(z.read(installer))) as upstream:
            entries = safe_members(upstream, 4 * MIB)
            require(digest(manifest({n: upstream.read(n) for n in entries})) == full.SOURCE_SUM,
                    "Missing or modified installer source")
        with zipfile.ZipFile(io.BytesIO(z.read("IslandCoop-source.zip"))) as project:
            entries = safe_members(project, 8 * MIB)
            prefix = NAME + "/"
            require({prefix + n for n in REQUIRED} <= entries, "Incomplete project source")
            for name in entries:
                require(name.startswith(prefix), "Unexpected source path")
                audit_path(name[len(prefix):], project.read(name))
        require(z.read("NativeSources.zip") == crates, "Mismatched native sources and notices")
        with zipfile.ZipFile(io.BytesIO(z.read(RUNTIME_ZIP))) as upstream:
            entries = safe_members(upstream, MIB)
            require(len(entries) == 68 and digest(manifest({name: upstream.read(name) for name in entries})) == RUNTIME_SUM,
                    "Missing or modified runtime source")
        require(z.read("BUILD.md") == (HERE / "README.md").read_bytes(), "Build notes mismatch")
    print("PUBLIC_FIX_CONTENT_PASS")


def verify(folder):
    require({f.name for f in folder.iterdir()} == PUBLIC | {SUM, SIG}, "Unexpected release assets")
    require(all(f.is_file() and not f.is_symlink() for f in folder.iterdir()), "Nonregular release file")
    with tempfile.TemporaryDirectory() as tmp:
        public = Path(tmp) / "public.pem"
        public.write_bytes(subprocess.check_output(["openssl", "x509", "-in", str(TRUST), "-pubkey", "-noout"]))
        subprocess.run(["openssl", "dgst", "-sha256", "-verify", str(public),
                        "-signature", SIG, SUM], cwd=folder, check=True)
    data = {name: (folder / name).read_bytes() for name in PUBLIC}
    require((folder / SUM).read_bytes() == manifest(data), "Release checksum mismatch")
    check_content(data)
    print("SIGNED_403_RELEASE_PASS", len(PUBLIC) + 2, "assets")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    group = parser.add_mutually_exclusive_group(required=True)
    group.add_argument("--write", type=Path)
    group.add_argument("--check", type=Path)
    parser.add_argument("--legacy", type=Path)
    args = parser.parse_args()
    if args.write:
        create(args.write, args.legacy)
    verify(args.write or args.check)
