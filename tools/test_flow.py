# SPDX-License-Identifier: GPL-3.0-only
"""Drive the APK payload through four independent mock Unity event loops."""

import os
from pathlib import Path
import subprocess
import tempfile
import time
import zipfile

from audit import ROOT, VERSION, require

BIN = ROOT / "Test/bin/Release/net8.0"
APK = ROOT / "Phone/out" / f"IslandCoop-{VERSION}-android.apk"


def play(folder):
    with zipfile.ZipFile(APK) as app:
        for name in ("CSTIModLoader.dll", "IslandCoop.dll"):
            data = app.read("assets/" + name)
            require(data == (BIN / name).read_bytes() == (ROOT / "Build" / name).read_bytes(),
                    "APK payload differs from test build: " + name)
        (folder / "IslandCoop.dll").write_bytes(app.read("assets/IslandCoop.dll"))

    workers, logs = [], []
    deadline = time.monotonic() + 180
    try:
        for i in range(4):
            path = folder / f"device-{i}.log"
            logs.append(path)
            with path.open("w") as stream:
                cmd = [os.environ.get("COOP_DOTNET", "dotnet"), BIN / "IslandCoop.Tests.dll",
                       "flow", folder, str(i)]
                workers.append(subprocess.Popen(cmd, cwd=ROOT, stdout=stream, stderr=subprocess.STDOUT))
        codes = [p.wait(timeout=max(1, deadline - time.monotonic())) for p in workers]
    finally:
        for p in workers:
            if p.poll() is None:
                p.terminate()
                try:
                    p.wait(timeout=8)
                except subprocess.TimeoutExpired:
                    p.kill()
                    p.wait()
        for path in logs:
            print(path.read_text(errors="replace")[-1600:])
    require(codes == [0, 0, 0, 0], "A device test failed")
    for i, path in enumerate(logs):
        require(f"FLOW_OK {i}" in path.read_text(), "A device did not complete its session")
    expected = {"runtime.txt": 4, "last-transfer.json": 2, "camp-1.json": 1,
                "order-*.json": 0, "*.new": 0}
    for pattern, count in expected.items():
        require(len(list(folder.rglob(pattern))) == count, "Incorrect record count: " + pattern)
    print("INTEGRATED_GAMEFLOW_PASS")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory(prefix="islandcoop-tests-") as temp:
        play(Path(temp))
