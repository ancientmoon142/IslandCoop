# SPDX-License-Identifier: GPL-3.0-only
"""Build and test the Windows / Proton mod without requiring a game install."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tarfile
import tempfile
import zipfile

from prepare import fetch, prepare, previous
from team import ROOT, PC, desktop_command


def run(command):
    subprocess.run(command, cwd=ROOT, check=True)


def previous_loader():
    # Exercise commonly installed BepInEx 5 and a different Unity JSON build.
    loader = previous()
    lib = fetch("https://packages.unity.com/com.unity.nuget.newtonsoft-json/-/com.unity.nuget.newtonsoft-json-3.2.1.tgz",
                "677bfa857a567d237b905b350f8058c8a3838e22077131e712f0d004700f74c2")
    with tempfile.TemporaryDirectory(prefix="IslandCoop BepInEx 5 ") as tmp:
        path = Path(tmp) / "old"
        shutil.copytree(PC, path)
        with zipfile.ZipFile(loader) as z:
            for name in z.namelist():
                if name.startswith("BepInEx/core/") and name.endswith(".dll"):
                    (path / Path(name).name).write_bytes(z.read(name))
        with tarfile.open(lib) as tar:
            (path / "Newtonsoft.Json.dll").write_bytes(tar.extractfile("package/Runtime/AOT/Newtonsoft.Json.dll").read())
        run(desktop_command(path / "IslandCoop.Desktop.Tests.exe"))
    print("PREVIOUS_LOADER_PASS", flush=True)


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--pack", action="store_true", help="also write offline packages and source under dist/desktop")
    cli.add_argument("--mixed", action="store_true", help="also test the Android mod built by bash run.sh")
    cli.add_argument("--apk", type=Path, help="also test mixed UI flows with the payload of a trusted Android helper")
    cli.add_argument("--managed", type=Path, help="check game and engine metadata in the Steam game's Managed folder")
    cli.add_argument("--legacy", action="store_true", help="repeat the single-process suite with BepInEx 5.4.21")
    args = cli.parse_args()
    os.environ.setdefault("DOTNET_CLI_TELEMETRY_OPTOUT", "1")
    prepare()
    run([os.environ.get("COOP_DOTNET", "dotnet"), "build", "Desktop/Tests", "-m:1", "-c", "Release", "--nologo"])
    run(desktop_command())
    if args.managed:
        run(desktop_command() + ["api", args.managed.resolve(strict=True)])
    if args.legacy:
        previous_loader()
    team = [sys.executable, "Desktop/team.py"]
    if args.apk:
        team.extend(["--apk", args.apk.resolve(strict=True)])
    elif args.mixed:
        team.append("--mixed")
    run(team)
    if args.pack:
        from pack import package
        package()
    print("DESKTOP_CHECK_PASS")


if __name__ == "__main__":
    main()
