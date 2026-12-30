# SPDX-License-Identifier: GPL-3.0-only
"""Fetch pinned build inputs only. Do not copy game binaries into the repository."""
import hashlib
import os
from pathlib import Path
import subprocess
import tarfile
import zipfile

ROOT = Path(__file__).resolve().parent
REFS = ROOT / "refs"
CACHE = Path(os.environ.get("ISLAND_DESKTOP_CACHE", REFS / "downloads"))
NUGET = "https://api.nuget.org/v3-flatcontainer/"
BEPINEX = "https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip"
BEP_HASH = "6c57a714a892efb4e9e1fef63d608a3391f30ec984031c465404e4ee381a0755"


def previous():
    return fetch("https://github.com/BepInEx/BepInEx/releases/download/v5.4.21/BepInEx_x64_5.4.21.0.zip",
                 "2af69fe0aaf821e95c4cd3e4d53860e667c54648f97dca6f971a5bcd3c22aa34")


def digest(file):
    return hashlib.sha256(file.read_bytes()).hexdigest()


def fetch(url, expected):
    file = CACHE / url.rsplit("/", 1)[1]
    if not file.exists():
        CACHE.mkdir(parents=True, exist_ok=True)
        part = file.with_suffix(file.suffix + ".part")
        subprocess.run(["curl", "--proto", "=https", "--proto-redir", "=https", "-fsSL",
                        "--retry", "3", "--connect-timeout", "20", "--max-time", "240",
                        "-o", str(part), url], check=True)
        if digest(part) != expected:
            raise ValueError("Unexpected download digest: " + file.name)
        os.replace(part, file)
    if digest(file) != expected:
        raise ValueError("Damaged input: " + str(file))
    return file


def save(name, data):
    path = REFS / name
    path.parent.mkdir(parents=True, exist_ok=True)
    if not path.exists() or path.read_bytes() != data:
        path.write_bytes(data)


def prepare():
    ref = "microsoft.netframework.referenceassemblies.net472"
    with zipfile.ZipFile(fetch(NUGET + f"{ref}/1.0.3/{ref}.1.0.3.nupkg",
            "ffa0a5570a39f911399164d0581ffddef99b5e3dfbaa5f220e5ce22969bcf57c")) as z:
        prefix = "build/.NETFramework/v4.7.2/"
        for path in z.namelist():
            if path.startswith(prefix) and path.endswith((".dll", "FrameworkList.xml")):
                save("net472/" + path[len(prefix):], z.read(path))
    # Target the oldest tested BepInEx API. Newer loaders can use this
    # version without the compatibility warning shown by older loaders.
    with zipfile.ZipFile(previous()) as z:
        save("api/BepInEx.dll", z.read("BepInEx/core/BepInEx.dll"))
    with zipfile.ZipFile(fetch(BEPINEX, BEP_HASH)) as z:
        for path in z.namelist():
            if path.startswith("BepInEx/core/") and path.endswith(".dll"):
                save("bep/" + Path(path).name, z.read(path))
    with zipfile.ZipFile(fetch(
            "https://nuget.bepinex.dev/v3/package/unityengine.modules/2019.4.38/unityengine.modules.2019.4.38.nupkg",
            "f763acf175dc5d66d662ac4da6ac5dc7285536b3c5cbe4d861534bcbf47c007a")) as z:
        for name in ("UnityEngine", "UnityEngine.CoreModule", "UnityEngine.IMGUIModule",
                     "UnityEngine.UIModule", "UnityEngine.TextRenderingModule"):
            save(name + ".dll", z.read("lib/net45/" + name + ".dll"))
    with tarfile.open(fetch(
            "https://packages.unity.com/com.unity.nuget.newtonsoft-json/-/com.unity.nuget.newtonsoft-json-3.0.2.tgz",
            "b05b05eaba3b1ec4ac2c026b27e55d8cd72f0b1e9a654402f9a7600204766d44")) as tar:
        save("Newtonsoft.Json.dll", tar.extractfile("package/Runtime/Newtonsoft.Json.dll").read())
    with zipfile.ZipFile(fetch(NUGET + "bouncycastle.cryptography/2.7.0/bouncycastle.cryptography.2.7.0.nupkg",
            "f091ffccab4d03993e660bace277659a79dee0972f54d7f1f4bd46d680966241")) as z:
        save("BouncyCastle.Cryptography.dll", z.read("lib/net461/BouncyCastle.Cryptography.dll"))
        save("BouncyCastle-LICENSE.md", z.read("LICENSE.md"))
    print("DESKTOP_REFERENCES_OK")


if __name__ == "__main__":
    prepare()
