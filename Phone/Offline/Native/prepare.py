#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-3.0-only OR Apache-2.0
"""Stage the pinned LemonLoader sources. The upstream checkout is read only."""

import io
from pathlib import Path
import subprocess
import sys
import tarfile

REV = "92fd9ea97f75b4f7bed7d3c0a489a257095cc9f1"
HERE = Path(__file__).resolve().parent
NOTICE = "// IslandCoop contributors 2026-12-30  Android storage and startup compatibility changes\n"


def replace(text, old, new):
    if text.count(old) != 1:
        raise ValueError("Unexpected upstream source " + old[:50])
    return text.replace(old, new)


def prepare(source, root):
    archive = subprocess.check_output([
        "git", "-C", source, "archive", REV, "Cargo.toml", "Cargo.lock", "Rust"])
    root.mkdir(parents=True, exist_ok=True)
    if any(root.iterdir()):
        raise ValueError("Use an empty staging directory")
    with tarfile.open(fileobj=io.BytesIO(archive)) as data:
        data.extractall(root, filter="data")
    src = root / "Rust/Bootstrap/src"
    for name in ("policy", "perm_requester", "copy", "apk_asset_manager"):
        path = HERE / (name + ".rs")
        (src / "utils" / path.name).write_text(NOTICE + path.read_text())
    path = src / "core_android.rs"
    text = replace(path.read_text(), "{copy_melonloader_data, get_apk_modification_date}", "copy_melonloader_data")
    text = replace(text, "const INVALID_JNI_VERSION", """
use std::sync::atomic::{AtomicBool, Ordering};
pub static READY: AtomicBool = AtomicBool::new(false);

const INVALID_JNI_VERSION""")
    start = text.index("    paths::cache_data_dir")
    end = text.index("    #[cfg(debug_assertions)]", start)
    text = text[:start] + """    if !perm_requester::ensure_perms(&mut env) { return JNI_VERSION_1_6; }
    paths::cache_data_dir(&mut env);
    if std::fs::create_dir_all(&paths::MELONLOADER_FOLDER.0).is_err()
        || crate::logging::logger::init().is_err() {
        return JNI_VERSION_1_6;
    }

""" + text[end:]
    text = replace(text, """    let lemon_patch_date = get_apk_modification_date(&mut env).unwrap();
    copy_melonloader_data(&mut env, lemon_patch_date).unwrap();""", """    if let Err(error) = copy_melonloader_data(&mut env) {
        if env.exception_check().unwrap_or(false) { let _ = env.exception_clear(); }
        log!("Unable to copy framework assets {}", error);
        return JNI_VERSION_1_6;
    }
    READY.store(true, Ordering::Release);""")
    path.write_text(NOTICE + text)
    path = src / "core.rs"
    text = replace(path.read_text(), "fn startup() {", """fn startup() {
    #[cfg(target_os = "android")]
    if !crate::core_android::READY.load(std::sync::atomic::Ordering::Acquire) { return; }""")
    path.write_text(NOTICE + text)


if __name__ == "__main__":
    prepare(sys.argv[1], Path(sys.argv[2]))
