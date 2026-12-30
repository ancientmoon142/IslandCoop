# SPDX-License-Identifier: GPL-3.0-only
"""Package only the artifacts from a complete clean build of the committed archive."""

from copy import copy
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
from verify_release import ASSETS, DESKTOP, DLLS, FULL, GUIDES, NAME, TEAM, digest, manifest, verify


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
    def seats(log, marker, times):
        actual = re.findall(rf"^{marker} ([0-3])$", log, re.M)
        require(sorted(actual) == sorted("0123" * times), "Missing team member " + marker)

    seats(team, "PLAYER_OK", 1)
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
    desktop = record("desktop", "DESKTOP_CHECK_PASS", "PREVIOUS_LOADER_PASS", "DESKTOP_PACK_PASS",
                     "DESKTOP_SETUP_PASS Windows", "DESKTOP_SETUP_PASS Linux")
    record("full", "ANDROID_FULL_PASS", "PHONE_BUILD_PASS", "API29_SIGNATURE_PASS",
           "Signer #1 certificate SHA-256 digest: " + re.search(r"Signer #1 certificate SHA-256 digest: ([0-9a-f]{64})", apk)[1])
    record("fullart", "PASS ART full installer", "PHONE_ART_PASS")
    for log, runs in ((desktop, 3), (mobile, 4)):
        seats(log, "PLAYER_OK", runs)
        seats(log, "FLOW_OK", runs)
        seats(log, "FALLBACK_OK", 3)
        for group in ("DDDD", "DADA", "ADAD"):
            for flow in ("flow", "four", "fallback"):
                require(f"TEAM_PASS {flow} {group}" in log, "Missing cross-platform coverage")
    suites = re.findall(r"^COOP_TESTS_PASS (\d+)$", desktop, re.M)
    require(len(suites) == 2 and suites[0] == suites[1], "Missing BepInEx coverage")
    api = re.search(r"^DESKTOP_API_PASS (\d+)", desktop, re.M)
    require(deploy >= 12 and install >= 17, "Insufficient deployment checks")
    cert = re.search(r"Signer #1 certificate SHA-256 digest: ([0-9a-f]{64})", apk)[1]
    external = "EXTERNAL_STORAGE_PASS" in team and "EXTERNAL_STORAGE_PASS" in mobile
    sample = (logs / "game.log").is_file()
    if sample:
        record("game", "STATIC_COMPAT_PASS")
    catalogue = None
    if sample and api:
        record("mobile", "DATABASE_PASS", "BOTH_CATALOGUES_PASS",
               "ORIGINAL_UI_PASS scenes=2 images=20 text=6 buttons=2")
        for platform in ("desktop", "android"):
            result = re.search("^" + platform + r" CATALOGUE_PASS (.*)$", mobile, re.M)
            require(result, "Missing catalogue test for " + platform)
            counts = {name: int(value) for name, value in re.findall(r"([a-zA-Z]+)=(\d+)", result[1])}
            require(counts.get("presets") == 4 and counts.get("languages") == 2 and
                    counts.get("goalRoundTrips") == counts.get("rows") and counts.get("cards", 0) > 0 and
                    (catalogue is None or counts == catalogue), "Inconsistent catalogue replay")
            perks = counts.get("perks", 0)
            profiles = 2 + perks + perks * (perks - 1) // 2
            goals = counts["goalRoundTrips"]
            require(counts.get("notebook") == goals and counts.get("descriptions") == goals and
                    counts.get("notePages", 0) >= goals and counts.get("taps", 0) >= 4 * goals and
                    counts.get("chapters") == 26, "Missing notebook traversal for " + platform)
            require(perks > 0 and counts.get("profiles") == profiles and counts.get("rejections") == 3 * profiles,
                    "Incomplete custom profile verification")
            require(counts.get("supplies", 0) + counts.get("blocked", 0) == 31 and counts.get("furniture") == 7,
                    "Incomplete supply verification")
            marker = f"{platform} CROSS_PASS goals={goals} rounds={(goals + 3) // 4}"
            require(marker in mobile.splitlines(), "Missing cross-platform content replay")
            catalogue = counts
    return dict(loader=loader, mod=tests, deploy=deploy, installer=install, external=external, catalogue=catalogue,
                sample_metadata=sample, desktop=int(suites[0]), pc_metadata=int(api[1]) if api else None), cert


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
    for name in (*DESKTOP, FULL):
        relative = Path("Phone/out" if name == FULL else "dist/desktop") / name
        require((source / relative).read_bytes() == (ROOT / relative).read_bytes(), "Rebuilt output differs " + name)
        shutil.copyfile(source / relative, output / name)
    with zipfile.ZipFile(output / DESKTOP[0]) as pc, zipfile.ZipFile(output / TEAM, "w") as team:
        for member in pc.infolist():
            data = pc.read(member)
            bundled = copy(member)
            bundled.filename = "PC/" + member.filename
            team.writestr(bundled, data)
        for filename, data in [
            ("Android/" + FULL, (output / FULL).read_bytes()),
            ("START.txt", (source / "Desktop/Start.txt").read_text().replace("\n", "\r\n").encode("utf-8-sig"))
        ]:
            item = zipfile.ZipInfo(filename)
            item.external_attr = 0o100644 << 16
            team.writestr(item, data)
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
                framework="LemonLoader 0.6.5.1", protocol=7, tests=tests,
                desktop="BepInEx 5 x64 Windows and Linux Proton",
                plugin_sha256=digest((source / "Desktop/Plugin/bin/Release/net472/IslandCoop.Desktop.dll").read_bytes()),
                dll_sha256={name: digest(files[path]) for path, name in DLLS.items()},
                live_acceptance=acceptance)
    (output / "build-info.json").write_text(json.dumps(info, indent=2, sort_keys=True) + "\n")
    status = "已执行" if tests["sample_metadata"] else "未执行"
    storage = "已执行" if tests["external"] else "未执行"
    metadata = tests['pc_metadata'] or "未指定接口目录"
    content = tests["catalogue"]
    catalogue = ("未执行" if not content else
                 f"每端核对 {content['registered']} 条注册对象 {content['cards']} 张卡牌 {content['perks']} 项特质 "
                 f"{content['articles']} 条指南和 {content['pages']} 个页面 "
                 f"{content['actions']} 行动和 {content['resultLinks']} 条触发或结果关联 "
                 f"固定物资中 {content['supplies']} 项通过模拟存取 {content['blocked']} 项受限 "
                 f"每端检查 {content['profiles']} 种自建角色配置 拒绝 {content['rejections']} 次不匹配的存档检查 "
                 f"每端中英文共 {content['goalRoundTrips']} 次目标编解码 "
                 f"模拟点击 {content['taps']} 次 打开 {content['notebook']} 个条目和 {content['notePages']} 页说明 "
                 f"跨端双向各 {(content['goalRoundTrips'] + 3) // 4} 轮四人队伍请求与回复")
    report = f"""# IslandCoop {VERSION} 构建验证

源码提交 `{commit}`

在独立目录解包已提交的源码并重新构建
两份安卓 DLL 两个签名 APK 和两个电脑安装包均与工作目录构建逐字节一致

| 检查 | 结果 |
| --- | --- |
| 安卓加载器 | {tests['loader']} 项通过 |
| 安卓联机规则 协议 存档和菜单 | {tests['mod']} 项通过 |
| 框架自带 Android 运行库 | 复测加载器和联机用例通过 |
| 电脑版插件 | 两个 BepInEx 版本各 {tests['desktop']} 项通过 |
| 电脑游戏和 Unity 接口元数据 | {metadata} |
| 四人组队 | 四个独立进程 电脑组和两种电脑安卓混合组 均通过原版控件模拟与备用菜单流程 |
| 安卓原版界面结构 | {"主菜单和游戏内两个场景 20 个图像引用 6 处字体材料 2 个按钮状态目标" if content else "未验证"} |
| 菜单布局 | 两端使用模拟控件测试四种屏幕尺寸 场景切换和缺失资源恢复 未实机渲染 |
| 随机工时 | 每轮 250 个四人房间 独立对照 432000 个角色时间刻度 |
| 游戏流程 | 加载授权 角色分工 目标认领 交接与退出 使用模拟游戏对象 |
| 电脑安装 | 模拟目录测试 Windows 命令行和 Linux 脚本通过 |
| Termux 部署 | {tests['deploy']} 项通过 包含中断与回退 |
| 安装助手 | JVM 和 Android ART 各 {tests['installer']} 项安装逻辑检查通过 |
| 整合助手 | 原版安装器校验 源码归档 导出和权限检查通过 |
| Android 10 签名规则 | 两个 APK 均通过 |
| 共享存储临时目录 | {storage} |
| 本地安卓游戏元数据 | {status} |
| 本地游戏目录数据驱动的双端模拟检查 | {catalogue} |

详见 build-info.json 的 live_acceptance 和源码中的 docs/TESTING.md
四进程通过本机网络回环连接 游戏对象和存档为测试替身
ART 测试没有打开系统文件选择器
尚需在原游戏和多台物理设备上验收
旧版迁移样本单独提供 源码归档中不含历史 DLL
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
