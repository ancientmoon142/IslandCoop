# SPDX-License-Identifier: GPL-3.0-only
"""Build deterministic desktop archives from an audited tree and tested DLLs."""
import io
from pathlib import Path
import struct
import subprocess
import sys
import tempfile
import zipfile

from prepare import BEPINEX, BEP_HASH, REFS, fetch
from team import ROOT, PC
import installers

sys.path.insert(0, str(ROOT / "tools"))
from audit import audit_path, files_in, require
from verify_release import NAME, manifest, safe_members

PLUGIN = "BepInEx/plugins/IslandCoop/"
PAYLOAD = ("IslandCoop.Desktop.dll", "BouncyCastle.Cryptography.dll")
DOCS = "IslandCoop-docs/"
BIN = ROOT / "Desktop/Plugin/bin/Release/net472"
DEST = ROOT / "dist/desktop"
DOORSTOP = "https://codeload.github.com/NeighTools/UnityDoorstop/zip/v4.6.0"
DOORSTOP_HASH = "95a3d62f5cb2fc792f1dfc61e6b09f78e685e0966401e6f9e6fa58540249e0ea"


def archive(files):
    data = io.BytesIO()
    with zipfile.ZipFile(data, "w") as z:
        for name, payload in sorted(files.items()):
            info = zipfile.ZipInfo(name)
            info.create_system = 3
            info.external_attr = (0o100755 if name.endswith(".sh") else 0o100644) << 16
            info.compress_type = zipfile.ZIP_DEFLATED
            z.writestr(info, payload)
    with zipfile.ZipFile(data) as z:
        require(safe_members(z, 16 * 1024 * 1024) == files.keys(), "Archive layout changed")
        for name in files:
            require(z.read(name) == files[name], "ZIP round-trip failed: " + name)
    return data.getvalue()


def source():
    subprocess.run([sys.executable, "-X", "utf8", "tools/audit.py"], check=True, cwd=ROOT)
    files = {}
    for name in sorted(files_in(ROOT)):
        path = ROOT / name
        require(path.is_file() and not path.is_symlink(), "Unexpected file: " + name)
        raw = path.read_bytes()
        audit_path(name, raw)
        files[f"{NAME}/{name}"] = raw
    return archive(files)


def loader():
    files = {}
    with zipfile.ZipFile(fetch(BEPINEX, BEP_HASH)) as z:
        for name in safe_members(z, 4 * 1024 * 1024):
            target = DOCS + "BepInEx-changelog.txt" if name == "changelog.txt" else name
            require(target.startswith(("BepInEx/core/", DOCS)) or
                    target in ("winhttp.dll", ".doorstop_version", "doorstop_config.ini"), "Unexpected loader entry")
            files[target] = z.read(name)
    require(files[".doorstop_version"].strip() == b"4.6.0", "Incorrect Doorstop source version")
    native = files["winhttp.dll"]
    offset = struct.unpack_from("<I", native, 60)[0]
    require(native[offset:offset + 6] == b"PE\0\0\x64\x86", "Expected an x64 DLL")
    require(b"target_assembly=BepInEx\\core\\BepInEx.Preloader.dll" in files["doorstop_config.ini"],
            "Wrong preloader target")
    for name in ("BepInEx", "BepInEx.Harmony", "Harmony", "HarmonyX", "MonoMod", "cecil", "UnityDoorstop"):
        notice = name + ".txt"
        files[DOCS + "Licenses/" + notice] = (ROOT / "Desktop/Licenses" / notice).read_bytes()
    files[DOCS + "UnityDoorstop-4.6.0-source.zip"] = fetch(DOORSTOP, DOORSTOP_HASH).read_bytes()
    return files


def install_test(raw, full):
    with tempfile.TemporaryDirectory(prefix="IslandCoop PC ") as tmp:
        game = Path(tmp) / "卡牌生存 - 测试"
        sentinels = ["Card Survival - Tropical Island.exe", "Card Survival - Tropical Island_Data/Managed/Assembly-CSharp.dll",
                     "BepInEx/config/IslandCoop/saves/test/camp-1.json", "BepInEx/plugins/Other/Other.dll"]
        if not full:
            sentinels += ["winhttp.dll", "doorstop_config.ini", "BepInEx/core/BepInEx.dll", "BepInEx/config/BepInEx.cfg"]
        for name in sentinels:
            (game / name).parent.mkdir(parents=True, exist_ok=True)
            (game / name).write_bytes(b"keep")
        with zipfile.ZipFile(io.BytesIO(raw)) as z:
            names = safe_members(z, 16 * 1024 * 1024)
            require({p for p in names if p.startswith("BepInEx/plugins/")} == {PLUGIN + d for d in PAYLOAD},
                    "Wrong plugin payload")
            require(not any(p.startswith("BepInEx/config/") for p in names), "Player configuration in package")
            require(full == ("winhttp.dll" in names), "Incorrect package mode")
            z.extractall(game)
        require(all((game / name).read_bytes() == b"keep" for name in sentinels), "Installation overwrote a user file")
        for name in PAYLOAD:
            require((game / PLUGIN / name).read_bytes() == (PC / name).read_bytes(),
                    "Installed DLL differs from the one tested: " + name)
        if full:
            for dll in ("BepInEx.dll", "BepInEx.Preloader.dll", "Mono.Cecil.dll"):
                require((game / "BepInEx/core" / dll).read_bytes() == (REFS / "bep" / dll).read_bytes(),
                        "Unexpected loader component")
        print("INSTALL_LAYOUT_PASS", "full" if full else "plugin-only")


def package():
    original = source()
    outputs = {NAME + "-desktop-source.zip": original}
    manual = (ROOT / "Desktop/README.txt").read_text(encoding="utf-8").replace("\n", "\r\n")
    base = {
        "IslandCoop-README.txt": manual.encode("utf-8-sig"),
        DOCS + "source.zip": original,
        DOCS + "LICENSE": (ROOT / "LICENSE").read_bytes(),
        DOCS + "THIRD_PARTY_NOTICES.md": (ROOT / "THIRD_PARTY_NOTICES.md").read_bytes(),
        DOCS + "Licenses/BouncyCastle.md": (REFS / "BouncyCastle-LICENSE.md").read_bytes(),
    }
    for name in PAYLOAD:
        base[PLUGIN + name] = (BIN / name).read_bytes()
    require(base[PLUGIN + PAYLOAD[1]] == (REFS / PAYLOAD[1]).read_bytes(), "Unexpected TLS library")
    for full in (False, True):
        files = base | loader() if full else base.copy()
        if full:
            payload = {path: data for path, data in files.items()
                       if path.startswith("BepInEx/") or path in ("winhttp.dll", "doorstop_config.ini", ".doorstop_version")}
            files.update(installers.build(manifest(payload)))
            installers.verify(files, payload)
        files[DOCS + "SHA256SUMS.txt"] = manifest(files)
        raw = archive(files)
        install_test(raw, full)
        outputs[NAME + ("-win-linux.zip" if full else "-plugin-only.zip")] = raw
    outputs[NAME + "-desktop-SHA256SUMS.txt"] = manifest(outputs)
    DEST.mkdir(parents=True, exist_ok=True)
    for name, data in outputs.items():
        part = DEST / (name + ".new")
        part.write_bytes(data)
        part.replace(DEST / name)
        print(name, len(data))
    print("DESKTOP_PACK_PASS", DEST)
