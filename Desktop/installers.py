# SPDX-License-Identifier: GPL-3.0-only
"""Embed a fixed list of files for the optional offline desktop installers."""
from pathlib import Path
import os
import shutil
import struct
import subprocess
import tempfile
import zipfile

from team import ROOT, require, desktop_command

SETUP = ROOT / "Desktop/Setup"
WIN = "IslandCoop-Windows.exe"
LINUX = "IslandCoop-Linux.sh"
GAME = "Card Survival - Tropical Island.exe"
MANAGED = "Card Survival - Tropical Island_Data/Managed/Assembly-CSharp.dll"
PLUGIN = "BepInEx/plugins/IslandCoop/IslandCoop.Desktop.dll"
BEP = "BepInEx/core/BepInEx.dll"


def build(checksums):
    entries = SETUP / "obj/Payload.txt"
    entries.parent.mkdir(exist_ok=True)
    if not entries.exists() or entries.read_bytes() != checksums:
        entries.write_bytes(checksums)
    subprocess.run([os.environ.get("COOP_DOTNET", "dotnet"), "build", "Desktop/Setup", "-c",
                    "Release", "-m:1", "--nologo"], cwd=ROOT, check=True)
    template = (SETUP / "Linux.sh").read_text()
    require(template.count("# INSTALL_FILES") == 1, "Missing installation template")
    script = template.replace("# INSTALL_FILES", checksums.decode("ascii").rstrip())
    subprocess.run(["bash", "-n"], input=script, text=True, check=True)
    return {LINUX: script.encode(), WIN: (SETUP / "bin/Release/net472" / WIN).read_bytes()}


def put(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(data)


def sample(folder, machine=0x8664):
    # A short mock PE header, with no code or real game data.
    data = bytearray(200)
    data[:2] = b"MZ"
    struct.pack_into("<I", data, 60, 128)
    struct.pack_into("<IH", data, 128, 0x4550, machine)
    put(folder / GAME, data)
    put(folder / MANAGED, b"game")
    put(folder / "BepInEx/config/IslandCoop/saves/retain", b"existing save")
    put(folder / "BepInEx/plugins/Other/Other.dll", b"existing plugin")


def verify(files, payload):
    with tempfile.TemporaryDirectory(prefix="IslandCoop Install ") as temp:
        root = Path(temp)
        kit = root / "解压目录"
        for rel in [*payload, WIN, LINUX]:
            put(kit / rel, files[rel])
        variants = [("Windows", desktop_command(kit / WIN))]
        if os.name != "nt":
            variants.append(("Linux", ["bash", str(kit / LINUX)]))
        for platform, command in variants:
            def run(mode, directory, success=True):
                proc = subprocess.run(command + [mode, str(directory)], cwd=root, capture_output=True, timeout=50)
                if (proc.returncode == 0) != success:
                    raise RuntimeError(f"Installer {command} {mode} returned {proc.returncode} {proc.stderr[:256]!r}")
                return proc.stdout.decode("utf8", "replace").strip()

            home = root / platform
            common = home / "第二个库" / "steamapps" / "common"
            game = common / "卡牌生存 Test"
            sample(game)
            steam = home / "Steam"
            library = str(common.parent.parent).replace(chr(92), chr(92) * 2)
            put(steam / "steamapps/libraryfolders.vdf", f'"path" "{library}"'.encode())
            put(common.parent / "appmanifest_1694420.acf", f'"installdir" "{game.name}"'.encode())
            found = run("--find", steam)
            if os.name != "nt":
                require(Path(found) == game, "Incorrect Steam library selection")
            run("--install", home, False)
            sample(home / "32bit", 0x14c)
            run("--install", home / "32bit", False)
            require(not (home / "32bit/winhttp.dll").exists(), "Unsupported game was modified")
            run("--check", game)
            require(not (game / BEP).exists(), "Preflight wrote files")
            put(game / "winhttp.dll", b"another loader")
            run("--install", game, False)
            require((game / "winhttp.dll").read_bytes() == b"another loader" and not (game / BEP).exists(),
                    "Other framework overwritten")
            (game / "winhttp.dll").unlink()
            put(kit / PLUGIN, b"damaged")
            run("--install", game, False)
            require(not (game / "winhttp.dll").exists(), "Damaged source partially installed")
            put(kit / PLUGIN, files[PLUGIN])
            if os.name != "nt":
                target = home / "linked"
                target.mkdir()
                (game / PLUGIN).parent.symlink_to(target, target_is_directory=True)
                run("--install", game, False)
                require(not any(target.iterdir()), "Installer followed a link")
                (game / PLUGIN).parent.unlink()
            run("--install", game)
            run("--install", game)
            for path in payload:
                require((game / path).read_bytes() == files[path], "Incorrect installed file " + path)
            put(game / "doorstop_config.ini", b"custom settings")
            put(game / PLUGIN, b"unrecognized build")
            run("--install", game, False)
            require((game / PLUGIN).read_bytes() == b"unrecognized build", "Overwrote an unknown mod")
            (game / PLUGIN).unlink()
            shutil.copyfile(ROOT / "Desktop/refs/api/BepInEx.dll", game / BEP)
            run("--install", game)
            require((game / PLUGIN).read_bytes() == files[PLUGIN] and
                    (game / BEP).read_bytes() == (ROOT / "Desktop/refs/api/BepInEx.dll").read_bytes(),
                    "Existing BepInEx was replaced")
            if os.environ.get("ISLAND_PREVIOUS_DESKTOP"):
                with zipfile.ZipFile(os.environ["ISLAND_PREVIOUS_DESKTOP"]) as old:
                    binary = old.read(PLUGIN)
                put(game / PLUGIN, binary)
                run("--install", game)
                backups = list((game / "BepInEx/IslandCoopBackups").glob("*.bak"))
                require((game / PLUGIN).read_bytes() == files[PLUGIN] and len(backups) == 1 and
                        backups[0].read_bytes() == binary, "Prior build was not backed up")
                print("DESKTOP_UPGRADE_PASS", platform)
            for rel, content in [("doorstop_config.ini", b"custom settings"), (MANAGED, b"game"),
                                 ("BepInEx/config/IslandCoop/saves/retain", b"existing save"),
                                 ("BepInEx/plugins/Other/Other.dll", b"existing plugin")]:
                require((game / rel).read_bytes() == content, "Player data modified")
            print("DESKTOP_SETUP_PASS", platform)
