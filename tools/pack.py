# SPDX-License-Identifier: GPL-3.0-only
"""Package only the artifacts from a complete clean build of the committed archive."""

from datetime import datetime, timezone
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import zipfile

from audit import ROOT, VERSION, require
from verify_release import ASSETS, DLLS, GUIDES, NAME, digest, manifest, verify


def run(*args):
    return subprocess.check_output(args, cwd=ROOT, text=True).strip()


def check_records(source):
    logs = source / ".local/check"

    def record(name, *markers):
        text = (logs / f"{name}.log").read_text()
        for marker in markers:
            require(marker in text, f"Missing {marker} in {name}")
        return text

    record("source", "SOURCE_AUDIT_PASS")
    record("safeguards", "SOURCE_GUARDS_PASS")
    output = record("build", "CSTI_SELFTEST_PASS", "COOP_TESTS_PASS",
                    "RANDOM_TIME_PASS 250 full rooms", "FULL_CJK_FRAME_PASS")
    require(output.count("0 Warning(s)") == 2 and output.count("0 Error(s)") == 2,
            "Unexpected .NET diagnostics")
    mobile = record("mobile", "CSTI_SELFTEST_PASS", "COOP_TESTS_PASS", "MOBILE_RUNTIME_PASS",
                    "PROCESS_TEAM_PASS", "linux-bionic-arm64", "INTEGRATED_GAMEFLOW_PASS",
                    "RANDOM_TIME_PASS 250 full rooms", "FULL_CJK_FRAME_PASS")
    team = record("team", "PROCESS_TEAM_PASS")
    require(team.count("PLAYER_OK ") == mobile.count("PLAYER_OK ") == 4, "Missing team member")
    deploy = record("deploy", "DEPLOY_TEST_PASS").count("PASS ")
    tests = int(re.search(r"^COOP_TESTS_PASS (\d+)$", output, re.M)[1])
    loader = sum(line.startswith("PASS ") for line in output.split("CSTI_SELFTEST_PASS")[0].splitlines())
    require(f"COOP_TESTS_PASS {tests}" in mobile and loader >= 40 and tests >= 255,
            "Unexpected number of checks")
    jvm = record("jvm", "PHONE_TEST_PASS")
    android = record("art", "PHONE_ART_PASS")
    install = int(re.search(r"^PHONE_TEST_PASS (\d+)$", jvm, re.M)[1])
    require(f"PHONE_TEST_PASS {install}" in android, "JVM and ART test counts differ")
    apk = record("helper", "API29_SIGNATURE_PASS", "PHONE_BUILD_PASS",
                 "Verified using v3 scheme (APK Signature Scheme v3): true")
    record("android", "ANDROID_STATIC_PASS")
    require(deploy >= 12 and install >= 17, "Insufficient deployment checks")
    cert = re.search(r"Signer #1 certificate SHA-256 digest: ([0-9a-f]{64})", apk)[1]
    external = "EXTERNAL_STORAGE_PASS" in team and "EXTERNAL_STORAGE_PASS" in mobile
    sample = (logs / "game.log").is_file()
    if sample:
        record("game", "STATIC_COMPAT_PASS")
    return dict(loader=loader, mod=tests, deploy=deploy, installer=install, external=external,
                sample_metadata=sample), cert


def build(temp):
    name = NAME
    source = temp / name
    output = temp / "release"
    output.mkdir()
    files = {f: (source / f).read_bytes() for f in GUIDES}
    for dest, filename in DLLS.items():
        files[dest] = (source / "Build" / filename).read_bytes()
        require(files[dest] == (ROOT / "Build" / filename).read_bytes(), "Clean build differs: " + filename)
    apk_name = f"{name}-android.apk"
    helper = source / "Phone/out" / apk_name
    require(helper.read_bytes() == (ROOT / "Phone/out" / apk_name).read_bytes(), "Clean APK differs")
    tests, cert = check_records(source)
    commit = run("git", "rev-parse", "HEAD")
    epoch = int(run("git", "show", "-s", "--format=%ct", commit))
    date = datetime.fromtimestamp(epoch, timezone.utc)
    with zipfile.ZipFile(output / f"{name}-mod.zip", "w") as mod:
        files["SHA256SUMS.txt"] = manifest(files)
        for path, data in sorted(files.items()):
            item = zipfile.ZipInfo(path, date.timetuple()[:6])
            item.compress_type = zipfile.ZIP_DEFLATED
            item.external_attr = 0o100644 << 16
            mod.writestr(item, data)
    shutil.copyfile(temp / "source.zip", output / f"{name}-source.zip")
    shutil.copyfile(helper, output / apk_name)
    for path in ("docs/SIGNING-CERT.crt", "LICENSE", "docs/RELEASE-NOTES.md"):
        destination = "RELEASE.md" if path.endswith("NOTES.md") else Path(path).name
        shutil.copyfile(source / path, output / destination)
    acceptance = json.loads((source / "docs/acceptance.json").read_text())
    if "-" not in VERSION:
        require(acceptance.get("android_apk_sha256") == digest(helper.read_bytes()),
                "Stable evidence must identify the exact tested APK")
    target = "candidate" if "-" in VERSION else "stable"
    info = dict(project="IslandCoop", version=VERSION, channel=target, commit=commit,
                source_time_utc=date.isoformat(), dotnet_sdk=run("dotnet", "--version"),
                license="GPL-3.0-only", certificate_sha256=cert, min_sdk=29,
                android_abi="arm64-v8a", game="v1.05ac", unity="2019.4.38f1",
                framework="LemonLoader 0.6.5.1", protocol=6, tests=tests,
                dll_sha256={name: digest(files[path]) for path, name in DLLS.items()},
                live_acceptance=acceptance)
    (output / "build-info.json").write_text(json.dumps(info, indent=2, sort_keys=True) + "\n")
    status = "已执行" if tests["sample_metadata"] else "未执行"
    storage = "已执行" if tests["external"] else "未执行"
    report = f"""# IslandCoop {VERSION} 构建验证

源码提交 `{commit}`。对应源码包在临时目录中重建，两个 DLL 和签名后的安装助手与工作目录的构建逐字节一致。

| 检查 | 结果 |
| --- | --- |
| 加载器 | {tests['loader']} 项通过 |
| 联机规则、协议、存档适配器、菜单 | {tests['mod']} 项通过 |
| 框架内置 Android .NET 运行库 | 重跑加载器和联机用例通过 |
| 四进程组队 | 两套 .NET 运行库使用真实 TLS 回环连接，四个席位均通过 |
| 随机工时复核 | 每套运行库各模拟 250 个四人房间，独立对照 432,000 个角色时间刻度 |
| APK 内的游戏菜单流程 | 实际加载器、MelonLoader 事件、模拟游戏对象，四进程授权、分工、交接与退出通过 |
| Termux 部署 | {tests['deploy']} 项通过，包含中断与回退 |
| 安装助手 | JVM 和 Android ART 各 {tests['installer']} 项安装逻辑检查通过，另有 URI 和资源检查 |
| Android 10 签名规则、权限与内容核对 | 通过 |
| 共享存储临时目录测试 | {storage} |
| 本地游戏包元数据核对 | {status} |

验收状态详见 build-info.json 的 live_acceptance 和源码中的 docs/TESTING.md。测试替身提供游戏对象和存档，ART 测试没有发起系统文件选择器。四进程连接不能代表四台真机运行原游戏的实际效果。源码归档没有附带历史 DLL，有条件的旧版迁移用例在存在历史构件的开发目录中另行验证。
"""
    (output / "VALIDATION.md").write_text(report)
    (output / "SHA256SUMS.txt").write_bytes(manifest({f: (output / f).read_bytes() for f in ASSETS}))
    keydir = Path(os.environ.get("COOP_KEY_DIR", Path.home() / ".csti-coop-sign"))
    key = keydir / "private.pk8"
    require(key.is_file() and not key.is_symlink(), "Signing key unavailable")
    subprocess.run(["openssl", "dgst", "-sha256", "-keyform", "DER", "-sign", str(key.resolve()),
                    "-out", "SHA256SUMS.sig", "SHA256SUMS.txt"], cwd=output, check=True)
    verify(output)
    print(f"PACK_PASS {VERSION}")


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit("Run bash tools/release.sh")
    build(Path(sys.argv[1]).resolve())
