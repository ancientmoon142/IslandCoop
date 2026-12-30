#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only OR Apache-2.0
# Build in the installer's disposable work directory. The upstream checkout
# and the user's installed apps are never changed.
set -euo pipefail
src=$(cd "$(dirname "$0")" && pwd)
mkdir -p work
tmp=$(mktemp -d "$PWD/work/bootstrap-XXXXXXXX")
trap 'rm -rf -- "$tmp"' EXIT
python3 "$src/prepare.py" "${CSTI_RUNTIME_SOURCE:?Use a local LemonLoader git checkout with 0.6.5.1}" "$tmp/stage"
for name in policy copy; do
    rustc --edition 2021 --test "$src/$name.rs" -o "$tmp/$name"
    "$tmp/$name"
done
if [ -z "${CARGO_TARGET_AARCH64_LINUX_ANDROID_LINKER:-}" ]; then
    ndk=${ANDROID_NDK_HOME:?Set ANDROID_NDK_HOME to NDK r27c}
    tools="$ndk/toolchains/llvm/prebuilt/${ANDROID_NDK_HOST:-linux-x86_64}/bin"
    export CARGO_TARGET_AARCH64_LINUX_ANDROID_LINKER="$tools/aarch64-linux-android29-clang"
    export LLVM_STRIP="$tools/llvm-strip"
fi
export CARGO_TARGET_DIR="${CARGO_TARGET_DIR:-$PWD/work/cargo-target}"
export CARGO_TARGET_AARCH64_LINUX_ANDROID_RUSTFLAGS="${CARGO_TARGET_AARCH64_LINUX_ANDROID_RUSTFLAGS:-} --remap-path-prefix=$PWD/work=/src/lemon --remap-path-prefix=${CARGO_HOME:-$HOME/.cargo}=/cargo -C debuginfo=0 -C link-arg=-Wl,-z,max-page-size=16384"
# The upstream Cargo.lock selects git revisions and crate checksums.
cargo build --manifest-path "$tmp/stage/Cargo.toml" --locked --release --target aarch64-linux-android -p Bootstrap
"${LLVM_STRIP:-llvm-strip}" --strip-all -o work/Island.Bootstrap.so "$CARGO_TARGET_DIR/aarch64-linux-android/release/libBootstrap.so"
python3 "$src/verify.py" work/Island.Bootstrap.so
python3 "$src/notices.py" "$tmp/stage" work/NativeSources.zip
