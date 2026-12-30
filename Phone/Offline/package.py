# SPDX-License-Identifier: GPL-3.0-only
"""Assemble or compare a compatible build of the pinned GPLv3 Android installer."""

import hashlib
import os
import struct
import sys
import zipfile

from Native.verify import check as check_bootstrap
from Native.notices import verified as native_notices
from pathlib import Path

from unpack import check_source, COMMON, getdata, unpack, APP

SRC = Path(__file__).resolve().parent
if os.environ.get("CSTI_DIRECT", "1") not in {"0", "1"}:
    raise ValueError("CSTI_DIRECT must be 0 or 1")
DIRECT = os.environ.get("CSTI_DIRECT", "1") == "1"
ORIGINAL = "com.lavagang.melonloader.installer"
PACKAGE = "local.island.coop.frameworkinstall" if DIRECT else "local.island.coop.offlineinstaller"
OLD = "MelonLoader Installer"
LABEL = "岛屿联机框架助手  LemonLoader" if DIRECT else "岛屿联机离线框架  LemonLoader"
SIGNATURE = {"META-INF/MELON.SF", "META-INF/MELON.RSA", "META-INF/MANIFEST.MF"}
PERMISSIONS = {"android.permission.INTERNET", "android.permission.ACCESS_NETWORK_STATE"}
if not __debug__:
    raise RuntimeError("Do not disable Python assertions")


def verified(path, digest):
    data = Path(path).read_bytes()
    if hashlib.sha256(data).hexdigest() != digest:
        raise ValueError("Unexpected input " + str(path))
    return data


def inputs():
    check_source("Official.apk")
    verified("Mono.Cecil.dll", "9c2908709da6761e9b5b9d4d46102d65851145bac987787d6c5a05ffe5689487")
    d = Path("downloads")
    assets = {
        "melon_data.zip": verified(d / "official-melon.zip", "1c8bab9b0bf7a462f5efe03e8dc253f0f520357915641669d0910f6a9800f3a6"),
        "package_warnings.json": verified(d / "warnings.json", "bd456ac56b3f5e9b5b49be49681f260277326c3b13cebf313eff1b283fc2e984"),
        "Installer-GPL.txt": verified(SRC.parents[1] / "LICENSE", "3972dc9744f6499f0f9b2dbf76696f2ae7ad8af9b23dde66d6af86c9dfb36986"),
        "Loader-LICENSE.txt": verified(d / "loader-license", "308825e57df5967a1317e39eb02b497605827409e23b1011530d91260de61e24"),
        "Loader-NOTICE.txt": verified(d / "loader-notice", "fa8a41e3af296d32953080d3aef628898d4c0c0b3d02f612aa4a96a54c8cea18"),
        "Inter.txt": verified(SRC.parent / "Inter-License.txt", "262481e844521b326f5ecd053e59b98c8b2da78c8ee1bdbb6e8174305e54935a"),
        "NOTICE.txt": (SRC / ("DIRECT.txt" if DIRECT else "NOTICE.txt")).read_bytes(),
    }
    if not DIRECT:
        unity = verified(d / "libunity.so.arm64-v8a", "978553704c68362ad88306f28d42b1eacc33c522daab559dabd92be16a9334fc")
        assert unity[:6] == b"\x7fELF\x02\x01" and struct.unpack_from("<H", unity, 18)[0] == 183
        with zipfile.ZipFile(d / "unity.zip", "w", allowZip64=False) as z:
            z.writestr(zipfile.ZipInfo("arm64-v8a/libunity.so", (2024, 11, 15, 0, 0, 0)), unity)
        assets.update({
            "unity-arm64.zip": verified(d / "unity.zip", "e6702b179d0065b555db2fc543fae169de40ccefaf758caad3fc87510a79e245"),
            "UnityDependencies_2019.4.38.zip": verified(d / "UnityDependencies_2019.4.38.zip", "b33c40a830cc29c0816176ec509c1ad7ec08241ad7a65b1679984954b079342a"),
            "UnityDependencies-LICENSE.txt": verified(d / "unity-license", "f412d80541036fc696650727795bb4af0dfbe4e2ed4d70ebeee1dd009d7cd266"),
        })
    return assets


def installer_manifest(xml):
    # Bump test2 and drop both network permissions in private mode. Keep all other
    # permissions, providers, intents and all registration metadata unchanged.
    assert struct.unpack_from("<HHI", xml) == (3, 8, len(xml))
    kind, header, _, count, styles, flags, start = struct.unpack_from("<HHIIIII", xml, 8)
    assert (kind, header, styles, flags) == (1, 28, 0, 0)
    strings = []
    for i in range(count):
        pos = 8 + start + struct.unpack_from("<I", xml, 8 + header + i * 4)[0]
        length = struct.unpack_from("<H", xml, pos)[0]
        assert length < 32768
        strings.append(xml[pos + 2:pos + 2 + length * 2].decode("utf-16le"))
    pos = 8
    out = bytearray(xml[:8])
    removed = []
    bumped = False
    while pos < len(xml):
        kind, _, size = struct.unpack_from("<HHI", xml, pos)
        assert size >= 8 and pos + size <= len(xml)
        element = strings[struct.unpack_from("<I", xml, pos + 20)[0]] if kind == 0x102 else None
        if element == "manifest":
            assert not bumped and struct.unpack_from("<HHH", xml, pos + 24) == (20, 20, 8)
            attr = pos + 36
            assert strings[struct.unpack_from("<I", xml, attr + 4)[0]] == "versionCode"
            assert struct.unpack_from("<iHBBI", xml, attr + 8) == (-1, 8, 0, 16, 1)
            buf = bytearray(xml)
            struct.pack_into("<I", buf, attr + 16, 2)
            xml = bytes(buf)
            bumped = True
        if not DIRECT and element == "uses-permission":
            assert size >= 56
            value = strings[struct.unpack_from("<I", xml, pos + 52)[0]]
            if value in PERMISSIONS:
                assert struct.unpack_from("<HHI", xml, pos + size) == (0x103, 16, 24)
                assert xml[pos + 16:pos + 24] == xml[pos + size + 16:pos + size + 24]
                removed.append(value)
                pos += size + 24
                continue
        out.extend(xml[pos:pos + size])
        pos += size
    assert bumped and (not removed if DIRECT else len(removed) == 2 and set(removed) == PERMISSIONS)
    struct.pack_into("<I", out, 4, len(out))
    assert out.count("1.0.0".encode("utf-16le")) == 1
    return bytes(out).replace("1.0.0".encode("utf-16le"), "1.0.1".encode("utf-16le"))


def store(source):
    # Android's .NET 8 assembly store supports raw managed images. Update the
    # location table, verifying each of the other 146 inputs byte for byte.
    signature, version, count, _, storeid = struct.unpack_from("<5I", source)
    assert (signature, version, count, storeid) == (0x41424158, 1, 147, 0)
    pos = 20 + 24 * 91
    offset, length = struct.unpack_from("<II", source, pos)
    assert unpack(getdata(source, 91)) == Path("work", APP + ".dll").read_bytes()
    dll = Path("work/Island.App.dll").read_bytes()
    aligned = (offset + 3) & ~3
    blob = bytearray(source[:offset] + bytes(aligned - offset) + dll + source[offset + length:])
    struct.pack_into("<II", blob, pos, aligned, len(dll))
    for i in range(count):
        p = 20 + 24 * i
        x, n, d, dn, c, cn = struct.unpack_from("<6I", source, p)
        assert d == dn == c == cn == 0
        if x > offset:
            struct.pack_into("<I", blob, p, x + len(blob) - len(source))
        assert getdata(blob, i) == (dll if i == 91 else getdata(source, i))
    return bytes(blob)


def transform(path, data):
    assert len(ORIGINAL) == len(PACKAGE) and len(LABEL) == len(OLD)
    if path == COMMON:
        return store(data)
    if path in ("AndroidManifest.xml", "resources.arsc"):
        old = ORIGINAL.encode("utf-16le")
        if path == "AndroidManifest.xml":
            data = installer_manifest(data)
            assert data.count(OLD.encode("utf-16le")) == 1
        assert data.count(old) == (5 if path == "AndroidManifest.xml" else 1)
        return data.replace(old, PACKAGE.encode("utf-16le")).replace(OLD.encode("utf-16le"), LABEL.encode("utf-16le"))
    if path.endswith("/libxamarin-app.so"):
        # Xamarin's native config contains the application ID as a UTF-8 string.
        assert data.count(ORIGINAL.encode() + b"\0") == 1
        return data.replace(ORIGINAL.encode() + b"\0", PACKAGE.encode() + b"\0")
    return data


def build(filename=None):
    assets = inputs()
    check_bootstrap("work/Island.Bootstrap.so")
    assets["NativeSources.zip"] = native_notices(Path("work/NativeSources.zip").read_bytes())
    bindings = Path("work/Bindings.cs").read_text()
    for name in ("Island.Generator.dll", "Island.Bootstrap.so"):
        blob = Path("work", name).read_bytes()
        assert hashlib.sha256(blob).hexdigest().upper() in bindings
        assets[name] = blob
    extra = {"assets/IslandOffline/" + k: v for k, v in assets.items()}
    with zipfile.ZipFile("Official.apk") as src:
        if not filename:
            with zipfile.ZipFile("work/unsigned.apk", "w", allowZip64=False) as out:
                for entry in src.infolist():
                    if entry.filename in SIGNATURE:
                        continue
                    item = zipfile.ZipInfo(entry.filename, entry.date_time)
                    item.compress_type = entry.compress_type
                    item.external_attr = entry.external_attr
                    out.writestr(item, transform(entry.filename, src.read(entry)))
                for name, data in sorted(extra.items()):
                    item = zipfile.ZipInfo(name, (2026, 12, 30, 0, 0, 0))
                    out.writestr(item, data, compress_type=zipfile.ZIP_STORED)
        else:
            with zipfile.ZipFile(filename) as out:
                assert out.testzip() is None
                if DIRECT:
                    assert not any("libunity.so" in p or "unity-arm64.zip" in p or "2019.4.38.zip" in p for p in out.namelist())
                assert set(out.namelist()) == set(src.namelist()) - SIGNATURE | set(extra)
                assert len(set(out.namelist())) == len(out.namelist())
                for path in out.namelist():
                    assert out.read(path) == (extra[path] if path in extra else transform(path, src.read(path))), path
                Path("work/Packaged.dll").write_bytes(getdata(out.read(COMMON), 91))
                print("APK_CONTENT_PASS", len(out.namelist()), "entries and all framework files")


if __name__ == "__main__":
    if sys.argv[1:] == ["--inputs"]:
        inputs()
        print("INPUTS_PASS")
    else:
        build(sys.argv[1] if len(sys.argv) == 2 else None)
