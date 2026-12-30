# SPDX-License-Identifier: GPL-3.0-only
"""Run the actual release assembly in four isolated game loops, never live saves."""
import argparse
import os
from pathlib import Path
import subprocess
import tempfile
import time
import zipfile

ROOT = Path(__file__).resolve().parent.parent
PC = ROOT / "Desktop/Tests/bin/Release/net472"
PHONE = ROOT / "Test/bin/Release/net8.0"


def require(ok, message):
    if not ok:
        raise RuntimeError(message)


def desktop_command(exe=PC / "IslandCoop.Desktop.Tests.exe"):
    return [exe] if os.name == "nt" else [os.environ.get("COOP_MONO", "mono"), exe]


def team(mode, layout, apk=None):
    with tempfile.TemporaryDirectory(prefix="IslandCoop 组队 ") as temp:
        folder = Path(temp)
        pc = desktop_command()
        android = [os.environ.get("COOP_DOTNET", "dotnet"), PHONE / "IslandCoop.Tests.dll"]
        if "A" in layout and mode in ("flow", "fallback"):
            if apk:
                with zipfile.ZipFile(apk) as package:
                    payload = package.read("assets/IslandCoop.dll")
                    require(package.read("assets/CSTIModLoader.dll") == (PHONE / "CSTIModLoader.dll").read_bytes(),
                            "Android loader mismatch")
            else:
                payload = (PHONE / "IslandCoop.dll").read_bytes()
            (folder / "IslandCoop.dll").write_bytes(payload)
        workers = []
        logs = []
        env = os.environ.copy()
        env.pop("COOP_TEST_SAVES", None)
        deadline = time.monotonic() + 165
        print(f"Running {mode} {layout} (host first, D=desktop, A=.NET 8)", flush=True)
        try:
            for i, platform in enumerate(layout):
                log = folder / f"{i}.log"
                logs.append(log)
                with log.open("w") as stream:
                    command = (pc if platform == "D" else android) + [mode, folder, str(i)]
                    workers.append(subprocess.Popen(command, cwd=ROOT, env=env, stdout=stream, stderr=subprocess.STDOUT))
            status = [w.wait(timeout=max(1, deadline - time.monotonic())) for w in workers]
        finally:
            for w in workers:
                if w.poll() is None:
                    w.terminate()
                    try:
                        w.wait(timeout=8)
                    except subprocess.TimeoutExpired:
                        w.kill()
                        w.wait()
            for log in logs:
                print(log.read_text(encoding="utf-8", errors="replace")[-1700:], end="")
        require(status == [0] * 4, f"{layout} failure {status}")
        marker = {"four": "PLAYER_OK", "flow": "FLOW_OK", "fallback": "FALLBACK_OK"}[mode]
        for i, log in enumerate(logs):
            require(f"{marker} {i}" in log.read_text(encoding="utf-8", errors="replace"), f"Missing player {i}")
        for pattern, count in {"runtime.txt": 4, "camp-1.json": 1, "last-transfer.json": 2,
                               "order-*.json": 0, "*.new": 0}.items():
            require(len(list(folder.rglob(pattern))) == count, "Incorrect record count: " + pattern)
        print("TEAM_PASS", mode, layout, flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--mixed", action="store_true", help="also run Android and desktop in the same room")
    parser.add_argument("--apk", type=Path, help="use the original Android APK payload in mixed menu tests")
    args = parser.parse_args()
    for assembly in ["IslandCoop.Desktop.dll", "BouncyCastle.Cryptography.dll"]:
        require((PC / assembly).read_bytes() ==
                (ROOT / "Desktop/Plugin/bin/Release/net472" / assembly).read_bytes(),
                f"Wrong test assembly {assembly}")
    for variant in ("DDDD", "DADA", "ADAD") if args.mixed or args.apk else ("DDDD",):
        team("four", variant)
        team("flow", variant, args.apk)
        team("fallback", variant, args.apk)
