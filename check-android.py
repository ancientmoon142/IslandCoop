# SPDX-License-Identifier: GPL-3.0-only
"""Android 10 packaging checks. No installation or app execution."""

import argparse
import hashlib
import os
from pathlib import Path
import re
import struct
import subprocess
import zipfile

ROOT = Path(__file__).resolve().parent
VERSION = (ROOT / "VERSION").read_text().strip()
RUNTIME_SHA = "1c8bab9b0bf7a462f5efe03e8dc253f0f520357915641669d0910f6a9800f3a6"
INSTALLER_SHA = "fe0814833266800fb52927c7cfa3ccaff7da952bd77cb40f23b1251a24fb2c78"
ANDROID_NOTE = struct.pack("<III", 8, 132, 1) + b"Android\0"


def require(value, message):
    if not value:
        raise ValueError(message)


def verify_hash(path, expected):
    h = hashlib.sha256()
    with path.open("rb") as file:
        for block in iter(lambda: file.read(1024 * 1024), b""):
            h.update(block)
    require(h.hexdigest() == expected, f"Unexpected SHA-256 for {path.name}")


def aapt(command, path):
    return subprocess.check_output(["aapt", "dump", command, str(path)],
                                   text=True, stderr=subprocess.STDOUT)


def manifest(path, package):
    text = aapt("badging", path)
    require(f"package: name='{package}'" in text, package)
    match = re.search(r"^sdkVersion:'([0-9]+)'", text, re.M)
    require(match and int(match.group(1)) <= 29, package + " minSdk above 29")
    print("ANDROID_OK", package, "minSdk", match.group(1))
    return text


def check_game(path):
    game = manifest(path, "com.winterspringgames.survivaljourney")
    require("versionName='v1.05ac'" in game and "versionCode='133'" in game and
            "'arm64-v8a'" in game, "Wrong build or ABI")
    require("name='android.permission.INTERNET'" in aapt("permissions", path),
            "The game does not declare INTERNET")
    print("ANDROID_OK sample build 133 / ARM64 / LAN permission declared")


def check_installer(path):
    verify_hash(path, INSTALLER_SHA)
    manifest(path, "com.lavagang.melonloader.installer")


def check_ui_strings(data):
    """Inspect DEX string data without interpreting instructions as UTF-8."""
    require(data[:4] == b"dex\n" and len(data) >= 112, "Invalid DEX header")
    count, offset = struct.unpack_from("<II", data, 56)
    require(count > 0 and offset + 4 * count <= len(data), "Invalid DEX string table")
    forbidden = tuple(chr(c).encode() for c in (0x2022, 0x00B7, 0x3002, 0x3001, 0xFF0C))
    for i in range(count):
        pos, = struct.unpack_from("<I", data, offset + 4 * i)
        for _ in range(5):
            require(pos < len(data), "Truncated string length")
            pos += 1
            if not data[pos - 1] & 0x80:
                break
        else:
            raise ValueError("Oversized DEX string length")
        end = data.find(b"\0", pos)
        require(end >= 0, "Unterminated DEX string")
        require(not any(token in data[pos:end] for token in forbidden),
                "Unexpected separator in helper UI")
    print("ANDROID_OK", count, "DEX strings checked")


def check_helper():
    setup = ROOT / f"Phone/out/IslandCoop-{VERSION}-android.apk"
    require(setup.is_file(), "Build the offline helper APK first.")
    app = manifest(setup, "local.island.coop")
    require("sdkVersion:'29'" in app and f"versionName='{VERSION}'" in app and
            "targetSdkVersion:'34'" in app and "launchable-activity: name='local.island.coop.Main'" in app,
            "Unexpected helper manifest")
    require("uses-permission" not in aapt("permissions", setup), "Unexpected permission")
    with zipfile.ZipFile(setup) as apk:
        names = apk.namelist()
        require(len(set(names)) == len(names), "Duplicate APK entry")
        assets = {n for n in names if n.startswith("assets/")}
        require(assets == {"assets/CSTIModLoader.dll", "assets/IslandCoop.dll", "assets/LICENSE.txt"},
                "Unexpected assets")
        require(apk.read("assets/LICENSE.txt") == (ROOT / "LICENSE").read_bytes(), "Missing GPL license")
        require(not any(n.startswith("lib/") for n in names), "Unexpected native dependency")
        require([n for n in names if n.endswith(".dex")] == ["classes.dex"], "Unexpected DEX payload")
        check_ui_strings(apk.read("classes.dex"))
        for name in ("IslandCoop.dll", "CSTIModLoader.dll"):
            require(apk.read("assets/" + name) == (ROOT / "Build" / name).read_bytes(),
                    f"Packaged DLL mismatch: {name}")
    print("ANDROID_OK no manifest permissions / payload matches build")


def check_runtime():
    runtime = ROOT / "refs/melon_data.zip"
    require(runtime.is_file(), "Run prepare.sh first")
    verify_hash(runtime, RUNTIME_SHA)
    tags, untagged = [], []
    with zipfile.ZipFile(runtime) as archive:
        for name in archive.namelist():
            if not name.endswith(".so") or not name.startswith(("dotnet/", "native/")):
                continue
            data = archive.read(name)
            require(data[:6] == b"\x7fELF\x02\x01" and struct.unpack_from("<H", data, 18)[0] == 183,
                    "Expected AArch64 ELF " + name)
            pos = data.find(ANDROID_NOTE)
            if pos < 0:
                untagged.append(Path(name).name)
                continue
            level = struct.unpack_from("<I", data, pos + len(ANDROID_NOTE))[0]
            require(1 <= level <= 29, f"{name} declares unsupported API {level}")
            tags.append(level)
    require(tags, "No Android build notes found in the expected framework")
    print("ANDROID_OK", len(tags), "framework ARM64 libraries with Android build notes, highest API", max(tags))
    if untagged:
        print("ANDROID_INFO no matching build note for", ", ".join(untagged))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("game", type=Path, nargs="?")
    args = parser.parse_args()
    if args.game:
        check_game(args.game)
    if os.environ.get("CSTI_INSTALLER"):
        check_installer(Path(os.environ["CSTI_INSTALLER"]))
    check_helper()
    check_runtime()
    print("ANDROID_STATIC_PASS / not a device launch test")
