#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
set -euo pipefail
cd "$(dirname "$0")/.."
case "${1-}" in ""|--phone|--all) ;; *) echo "Usage  bash tools/check.sh [--phone or --all]" >&2; exit 2 ;; esac
logs=.local/check
mkdir -p "$logs"
perform_check() {
    local name="$1"
    shift
    printf 'Checking %s\n' "$name"
    "$@" 2>&1 | tee "$logs/$name.log"
}
perform_check source python3 tools/audit.py
perform_check safeguards python3 tools/test_distribution.py
perform_check build bash run.sh
perform_check team bash test-four.sh
perform_check deploy bash test-deploy.sh
if [ -n "${1-}" ]; then
    perform_check dependencies bash Phone/prepare.sh
    perform_check jvm bash Phone/test.sh
    perform_check helper bash Phone/build.sh
    perform_check art bash Phone/test-art.sh
    game=()
    if [ -n "${CSTI_TEST_APK:-}" ]; then
        game+=("$CSTI_TEST_APK")
        perform_check game python3 check-apk.py "$CSTI_TEST_APK"
    fi
    perform_check android python3 check-android.py "${game[@]}"
    if [ "${1-}" = --all ]; then
        app="Phone/out/IslandCoop-$(cat VERSION)-android-full.apk"
        perform_check full bash Phone/build.sh --full
        perform_check fullart env COOP_TEST_HELPER="$app" bash Phone/test-art.sh
        desktop=(--legacy --pack --apk "$app")
        if [ -n "${CSTI_PC_MANAGED:-}" ]; then desktop+=(--managed "$CSTI_PC_MANAGED"); fi
        perform_check desktop python3 Desktop/build.py "${desktop[@]}"
        perform_check mobile env COOP_FLOW=1 COOP_DESKTOP=1 COOP_DESKTOP_APK="$PWD/$app" bash test-mobile.sh
    else
        perform_check mobile env COOP_FLOW=1 bash test-mobile.sh
    fi
fi
echo CHECK_SUITE_PASS
