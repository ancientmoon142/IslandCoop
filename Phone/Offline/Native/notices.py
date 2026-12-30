#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-3.0-only OR Apache-2.0
"""Collect published crate notices and applicable source distributions."""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import zipfile

TARGET = "aarch64-linux-android"
SOURCES = {
    "colored-2.1.0.crate": "cbf2150cce219b664a8a70df7a1f933836724b503f8a413af9365b4dcc4d90b8",
    "exe-0.5.6.crate": "37f6e4213f515539932c53cd36a87ad8296bb8b2bea7f71b27438b811ad64392",
    "pkbuffer-0.4.2.crate": "bfc2d171e6bab0498ea5f696960ea3647194a0549b12af99070f1e4cf6d62d94",
    "pkbuffer_derive-0.1.0.crate": "7c86ad26b9715c9c1664b79f6e5c44baf38fb87a5133bdd7ec90baff7b71d155",
}


def verified(data):
    import io
    with zipfile.ZipFile(io.BytesIO(data)) as z:
        names = z.namelist()
        required = {"INDEX.txt", "Rust-COPYRIGHT.txt", "Rust-LICENSE-APACHE.txt", "Rust-LICENSE-MIT.txt",
                    "LemonLoader-LICENSE.txt", "LemonLoader-NOTICE.txt", "GPL-3.0.txt", *SOURCES}
        if len(names) != len(set(names)) or not required <= set(names) or z.testzip():
            raise ValueError("Missing notices or source")
        for name in names:
            if "/" in name or "\\" in name or z.getinfo(name).file_size > 256 * 1024:
                raise ValueError("Unexpected notice name or size")
            blob = z.read(name)
            if name in SOURCES:
                if hashlib.sha256(blob).hexdigest() != SOURCES[name]:
                    raise ValueError("Incorrect crate source")
            elif not name.endswith(".txt") or b"\0" in blob or b"/data/data/com.termux/" in blob:
                raise ValueError("Unexpected notice content")
            else:
                blob.decode()
    return data


def collect(root, output):
    def run(*args):
        return subprocess.check_output(args, cwd=root, text=True)

    metadata = json.loads(run("cargo", "metadata", "--offline", "--locked", "--filter-platform",
                              TARGET, "--format-version", "1"))
    lines = run("cargo", "tree", "--locked", "--offline", "--target", TARGET,
                "-p", "Bootstrap", "--edges", "normal", "--prefix", "none", "--no-dedupe")
    packages = {tuple(row.split()[:2]) for row in lines.splitlines()}
    if len(packages) != 89 or ("Bootstrap", "v0.1.0") not in packages:
        raise ValueError("Review upstream Cargo dependencies")
    sysroot = Path(run("rustc", "--print", "sysroot").strip()) / "share/doc/rust"
    files = {"Rust-" + name + ".txt": (sysroot / name).read_bytes()
             for name in ("COPYRIGHT", "LICENSE-APACHE", "LICENSE-MIT")}
    files["LemonLoader-LICENSE.txt"] = Path("downloads/loader-license").read_bytes()
    files["LemonLoader-NOTICE.txt"] = Path("downloads/loader-notice").read_bytes()
    files["GPL-3.0.txt"] = (Path(__file__).resolve().parents[3] / "LICENSE").read_bytes()
    notes = ["IslandCoop  Android bootstrap  2026-12-30", "",
             "LemonLoader 0.6.5.1 with storage and asset copying changes",
             "https://github.com/LemonLoader/MelonLoader/tree/92fd9ea97f75b4f7bed7d3c0a489a257095cc9f1",
             "The loader lists unity-rs under Apache 2.0 in its README",
             "The compiled bootstrap is provided under GPLv3 with component notices retained",
             "The accompanying source archive contains Cargo.lock and build instructions",
             "Original GPL and MPL crate sources are included as gzip compressed tar files",
             "For packages without a license file see the stated terms and the Rust MIT and Apache texts",
             "The standard library and open source dependencies retain their respective licenses", ""]
    cargo = Path(os.environ.get("CARGO_HOME", Path.home() / ".cargo"))
    for package in sorted(metadata["packages"], key=lambda x: (x["name"], x["version"])):
        name = package["name"]
        version = package["version"]
        key = (name, "v" + version)
        if key not in packages:
            continue
        packages.remove(key)
        if name == "Bootstrap":
            continue
        slug = name + "-" + version
        source = package["source"]
        location = source if source.startswith("git+") else "https://crates.io/crates/" + name + "/" + version
        license_id = package["license"] or ("Apache-2.0 per loader README" if name == "unity-rs" else "")
        if not license_id:
            raise ValueError("Review license of " + name)
        notes.extend([slug + "    " + license_id, location, ", ".join(package["authors"]), ""])
        folder = Path(package["manifest_path"]).parent
        for f in sorted(folder.iterdir()):
            if f.is_file() and f.name.lower().startswith(("license", "licence", "copying", "notice")):
                files[slug + "-" + f.name + ".txt"] = f.read_bytes()
        crate = slug + ".crate"
        if crate in SOURCES:
            cached = cargo / "registry/cache" / folder.parent.name / crate
            files[crate] = cached.read_bytes()
    if packages:
        raise ValueError("Missing crate metadata")
    files["INDEX.txt"] = "\n".join(notes).encode()
    with zipfile.ZipFile(output, "w", compression=zipfile.ZIP_DEFLATED) as z:
        for name, data in sorted(files.items()):
            info = zipfile.ZipInfo(name, (2026, 12, 30, 0, 0, 0))
            z.writestr(info, data, compress_type=zipfile.ZIP_DEFLATED)
    verified(output.read_bytes())
    print("NATIVE_NOTICES_PASS", len(files), "entries", len(SOURCES), "original source archives")


if __name__ == "__main__":
    collect(Path(sys.argv[1]), Path(sys.argv[2]))
