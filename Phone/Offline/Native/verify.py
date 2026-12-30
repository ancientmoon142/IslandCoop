#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-3.0-only OR Apache-2.0
"""Check the required Android ABI, exports and loader dependencies."""
import hashlib
from pathlib import Path
import re
import struct
import subprocess
import sys


def check(path):
    data = Path(path).read_bytes()

    def elf(flag):
        return subprocess.check_output(["readelf", "-W", flag, path], text=True)

    if data[:6] != b"\x7fELF\x02\x01" or struct.unpack_from("<HH", data, 16) != (3, 183):
        raise ValueError("Expected an ARM64 Android shared library")
    dynamic = elf("-d")
    needed = set(re.findall(r"\(NEEDED\).*?\[(.*?)\]", dynamic))
    if needed != {"libandroid.so", "liblog.so", "libdl.so", "libc.so", "libdobby.so"}:
        raise ValueError("Unexpected dependencies " + repr(needed))
    if re.search("RUNPATH|RPATH|TEXTREL", dynamic) or b"/data/data/com.termux/" in data:
        raise ValueError("Host paths or text relocations")
    segments = [s.split() for s in elf("-l").splitlines() if s.strip().startswith("LOAD")]
    if not segments or any(int(s[-1], 0) < 16384 or ("W" in "".join(s[6:-1]) and "E" in "".join(s[6:-1])) for s in segments):
        raise ValueError("Invalid load segment")
    symbols = [s.split() for s in elf("--dyn-syms").splitlines()]
    exported = {s[7] for s in symbols if len(s) >= 8 and s[4] == "GLOBAL" and s[6] != "UND"}
    if exported != {"JNI_OnLoad", "startup", "melonloader_print_string"}:
        raise ValueError("Unexpected JNI exports")
    for marker in (b"SDK_INT", b"checkSelfPermission", b"isExternalStorageManager", b"requestPermissions",
                   b"android.settings.MANAGE_ALL_FILES_ACCESS_PERMISSION",
                   b"Incomplete startup file", b"Unable to copy framework assets"):
        if marker not in data:
            raise ValueError("Missing compatibility check " + repr(marker))
    print("ANDROID_BOOTSTRAP_PASS", len(data), hashlib.sha256(data).hexdigest())


if __name__ == "__main__":
    check(sys.argv[1])
