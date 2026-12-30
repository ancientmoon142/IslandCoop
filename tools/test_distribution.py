# SPDX-License-Identifier: GPL-3.0-only
"""Negative tests. Work only on private copies, never on a release file in place."""

import io
from pathlib import Path
import shutil
import stat
import subprocess
import sys
import tempfile
import zipfile

from audit import audit_path, require
from verify_release import DESKTOP, FULL, NAME, TEAM, safe_members, verify


def refused(check, why):
    try:
        check()
    except (ValueError, subprocess.CalledProcessError):
        print("PASS rejected " + why)
        return
    raise RuntimeError("Unsafe input accepted: " + why)


def source_guards():
    refused(lambda: audit_path("dist/Installer.apk", b"sample\n"), "compiled binary in source")
    refused(lambda: audit_path("config/last-transfer.json", b"{}\n"), "player record in source")
    refused(lambda: audit_path("Fault.cs", b"unauthorized example\n"), "missing source license")
    for value in (0x00B7, 0x3002, 0x2022):
        refused(lambda: audit_path("notice.txt", (chr(value) + "\n").encode()), "unwanted punctuation")
    marker = b"-----BEGIN " + b"PRIVATE KEY-----\n"
    refused(lambda: audit_path("keys.txt", marker), "private key marker")
    with io.BytesIO() as stream:
        with zipfile.ZipFile(stream, "w") as archive:
            member = zipfile.ZipInfo("linked.dll")
            member.external_attr = (stat.S_IFLNK | 0o777) << 16
            archive.writestr(member, "unrelated")
        with zipfile.ZipFile(stream) as archive:
            refused(lambda: safe_members(archive, 1024), "link in distribution archive")
    with io.BytesIO() as stream:
        with zipfile.ZipFile(stream, "w") as archive:
            archive.writestr("Plugin.dll", "test")
            archive.writestr("plugin.dll", "other")
        with zipfile.ZipFile(stream) as archive:
            refused(lambda: safe_members(archive, 1024), "case-conflicting archive entries")
    print("SOURCE_GUARDS_PASS")


def signed_guards(original):
    verify(original)
    with tempfile.TemporaryDirectory(prefix="islandcoop-verify-") as tmp:
        copy = Path(tmp, NAME)
        shutil.copytree(original, copy)
        for name in (*DESKTOP, FULL, TEAM, NAME + "-android.apk", NAME + "-mod.zip", NAME + "-source.zip",
                     "SHA256SUMS.txt", "SIGNING-CERT.crt"):
            file = copy / name
            content = file.read_bytes()
            file.write_bytes(content[:-1] + bytes([content[-1] ^ 1]))
            refused(lambda: verify(copy), "modified " + name)
            file.write_bytes(content)
        (copy / "SHA256SUMS.sig").write_bytes(b"truncated")
        refused(lambda: verify(copy), "truncated release signature")
        shutil.copyfile(original / "SHA256SUMS.sig", copy / "SHA256SUMS.sig")
        (copy / "unexpected.dll").write_bytes(b"unlisted file")
        refused(lambda: verify(copy), "unlisted release attachment")
    print("DISTRIBUTION_GUARDS_PASS")


if __name__ == "__main__":
    source_guards()
    if len(sys.argv) == 2:
        signed_guards(Path(sys.argv[1]).resolve())
    else:
        require(len(sys.argv) == 1, "Usage: python3 tools/test_distribution.py [release]")
