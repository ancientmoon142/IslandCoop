# SPDX-License-Identifier: GPL-3.0-only
"""Offline audit of the files intended for the public source archive."""

import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys
from urllib.parse import unquote
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
VERSION = (ROOT / "VERSION").read_text().strip()
EXCLUDE = {".git", ".local", "bin", "obj", "Build", "refs", "out", "dist",
           "phone-tools", "__pycache__", ".idea", ".vscode"}
METADATA = {".editorconfig", ".gitignore", ".gitattributes", ".clang-format",
            "VERSION", "LICENSE", "NuGet.Config"}
EXTENSIONS = {".cs", ".csproj", ".props", ".java", ".xml", ".md", ".sh",
              ".json", ".py", ".txt"}
REQUIRED = {
    "LICENSE", "README.md", "README.en.md", "CHANGELOG.md", "VERSION",
    "CODE_OF_CONDUCT.md", "CONTRIBUTING.md", "SECURITY.md", "THIRD_PARTY_NOTICES.md",
    ".github/ISSUE_TEMPLATE/bug_report.md", ".github/ISSUE_TEMPLATE/feature_request.md",
    ".github/pull_request_template.md", "docs/TESTING.md", "docs/RELEASE.md",
    "docs/PROTOCOL.md", "docs/LOADER.md", "docs/BUILD.md", "docs/SIGNING-CERT.crt",
    "docs/acceptance.json", "loader/Loader/Loader.cs", "Mod/Plugin.cs", "Mod/Transport.cs",
    "Phone/AndroidManifest.xml", "Phone/src/Install.java", "Phone/build.sh",
    "Test/LeaveGuard.cs", "Test/GameFlow.cs", "Test/RandomTimeline.cs", "tools/test_flow.py", "tools/test_distribution.py",
    "tools/check.sh", "tools/release.sh", "tools/pack.py", "tools/verify_release.py",
    "run.sh", "test-mobile.sh", "test-deploy.sh", "test-four.sh", "prepare.sh", "deploy.sh",
    "快速开始.txt", "使用说明.txt", "Mod/Net8.cs", "Mod/Compat.cs",
    "Desktop/Plugin/IslandCoop.Desktop.csproj", "Desktop/Plugin/DesktopPlugin.cs",
    "Desktop/Tests/Tests.csproj", "Desktop/prepare.py", "Desktop/team.py", "Desktop/build.py",
    "Desktop/pack.py", "Desktop/README.txt", "docs/DESKTOP.md", "Desktop/Start.txt",
    "Desktop/installers.py", "Desktop/Setup/Linux.sh", "Desktop/Setup/Setup.cs", "Desktop/Setup/Wizard.cs",
    "Phone/src/Export.java", "Phone/Framework.txt", "Phone/Inter-License.txt", "Phone/full.py",
    *{"Phone/Offline/" + path for path in (
        "ApkBindings.java", "Assets.cs", "Builder.cs", "Direct.cs", "Fixture.cs", "Storage.cs",
        "CoreLink.cs", "CoreTests.cs", "StagedRuntime.cs", "Install.cs", "Packages.cs", "InstallFixture.cs", "InstallTests.cs",
        "TestRuntime.cs", "Tests.cs", "DIRECT.txt", "NOTICE.txt", "README.md", "bundle.py",
        "compile.sh", "package.py", "prepare.sh", "sign.sh", "test-art.sh", "test.sh", "unpack.py",
        "release.py", "RELEASE.md", "START.txt",
        "Startup/Generator.cs", "Startup/RuntimeLibraries.cs", "Startup/Fixture.cs", "Startup/Probe.cs", "Startup/test.sh",
        "Native/prepare.py", "Native/notices.py", "Native/build.sh", "Native/verify.py", "Native/test-art.sh", "Native/UnityPlayer.java",
        "Native/apk_asset_manager.rs", "Native/copy.rs", "Native/perm_requester.rs", "Native/policy.rs"
    )},
    "Mod/Captions.cs", "Mod/Survivors.cs", "Mod/Handbook.cs", "Mod/Registry.cs", "Mod/Library.cs",
    "Mod/Goals.cs", "Mod/TeamPanel.cs", "Mod/FieldNotes.cs", "Mod/MoreSupplies.cs", "Mod/PerkPlan.cs",
    "Test/Content.cs", "Test/Goals.cs", "Test/FieldNotes.cs", "Test/MoreSupplies.cs", "Test/PerkPlan.cs",
    "docs/CONTENT.md", "docs/RELEASE-NOTES.md",
    "Test/CatalogueProfiles.cs", "Test/CatalogueTeams.cs",
    "Test/Catalogue.cs", "Test/CatalogueChecks.cs", "Desktop/Tests/Schema.cs",
    "tools/check_content.py", "tools/game_catalogue.py", "tools/scene_ui.py",
    "Mod/OriginalUI.cs", "Mod/NativeBook.cs", "Test/NativeMenu.cs", "Test/NotebookWalk.cs",
    "Desktop/Fixtures/UGUI/Template.cs", "Desktop/Fixtures/Core/SceneObjects.cs",
    "CoreStub/Interop/Interop.csproj", "CoreStub/Interop/Bridge.cs",
}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def files_in(root):
    if (root / ".git").exists():
        # Review new, non-ignored sources before commit as well. --release
        # still rejects a checkout with any untracked or modified files.
        output = subprocess.check_output(["git", "ls-files", "-z", "--cached", "--others", "--exclude-standard"], cwd=root)
        return {path.decode("utf-8") for path in output.split(b"\0") if path}
    result = set()
    for parent, dirs, files in os.walk(root):
        dirs[:] = [d for d in dirs if d not in EXCLUDE]
        for name in files:
            result.add((Path(parent, name).relative_to(root)).as_posix())
    return result


def audit_path(name, content):
    path = Path(name)
    require(not (set(path.parts) & EXCLUDE), f"Private directory in archive: {name}")
    require(not any(x.startswith(".env") for x in path.parts), f"Local config: {name}")
    require(path.name in METADATA or path.suffix in EXTENSIONS or
            (path.suffix == ".rs" and name in REQUIRED and name.startswith("Phone/Offline/Native/")) or
            name == "docs/SIGNING-CERT.crt", f"Unexpected source file type: {name}")
    require(path.name not in {"last-transfer.json", "runtime.txt", "loader.txt"} and
            not path.name.startswith(("order-", "camp-")), f"Player data in archive: {name}")
    require(len(content) < 768 * 1024 and b"\x00" not in content, f"Large or binary source: {name}")
    text = content.decode("utf-8")
    require(not any(chr(c) in text for c in (0x2022, 0x00B7, 0x3002)), f"Unexpected dot separator in {name}")
    require(text.endswith("\n"), f"Missing final newline: {name}")
    require(not re.search(r"-----BEGIN [A-Z ]*PRIVATE KEY-----", text), f"Key material in {name}")
    if path.suffix in {".cs", ".java", ".sh", ".py", ".rs"}:
        require("SPDX-License-Identifier: GPL-3.0-only" in text[:160], f"SPDX: {name}")
    if path.suffix in {".xml", ".props", ".csproj"} or path.name == "NuGet.Config":
        ET.fromstring(content)
    if path.suffix == ".json":
        json.loads(text)
    if path.suffix == ".sh":
        subprocess.run(["bash", "-n"], input=content, check=True)
    if path.suffix == ".py":
        compile(text, name, "exec")
    return text


def main():
    require(re.fullmatch(r"(?:0|[1-9]\d*)\.(?:0|[1-9]\d*)\.(?:0|[1-9]\d*)(?:-rc\.[1-9]\d*)?", VERSION),
            "VERSION must be a numbered release or numbered RC")
    names = files_in(ROOT)
    require(REQUIRED <= names, "Missing source files: " + str(sorted(REQUIRED - names)))
    require(len({name.casefold() for name in names}) == len(names), "Case conflict")
    for name in sorted(names):
        path = ROOT / name
        require(path.is_file() and not path.is_symlink(), f"Missing file or link: {name}")
        text = audit_path(name, path.read_bytes())
        if name.endswith(".md"):
            for ref in re.findall(r"\]\(([^)\s]+)\)", text):
                if ref.startswith(("https://", "#", "mailto:")):
                    continue
                destination = (path.parent / unquote(ref.partition("#")[0])).resolve()
                require(destination.is_relative_to(ROOT) and destination.relative_to(ROOT).as_posix() in names,
                        f"Broken link in {name}: {ref}")
    license_digest = hashlib.sha256((ROOT / "LICENSE").read_bytes()).hexdigest()
    require(license_digest == "3972dc9744f6499f0f9b2dbf76696f2ae7ad8af9b23dde66d6af86c9dfb36986",
            "Expected the unmodified GPL v3 license")
    for name in ("Mod/Plugin.cs", "loader/Loader/Loader.cs", "Phone/src/Install.java", "README.md",
                 "README.en.md", "CHANGELOG.md", "使用说明.txt", "快速开始.txt",
                 "Desktop/Plugin/DesktopPlugin.cs", "Desktop/README.txt", "Desktop/Start.txt", "docs/DESKTOP.md", "docs/RELEASE-NOTES.md"):
        require(VERSION in (ROOT / name).read_text(), f"Release version missing in {name}")
    manifest = ET.parse(ROOT / "Phone/AndroidManifest.xml").getroot()
    android = "{http://schemas.android.com/apk/res/android}"
    require(manifest.attrib[android + "versionName"] == VERSION, "Wrong helper version")
    require(manifest.find("uses-sdk").attrib[android + "minSdkVersion"] == "29", "Wrong SDK floor")
    require(not any(n.tag.startswith("uses-permission") for n in manifest), "Unexpected permission")
    require(not list(manifest.iter("service")) and not list(manifest.iter("receiver")),
            "Unexpected background component")
    acceptance = json.loads((ROOT / "docs/acceptance.json").read_text())
    require(acceptance["version"] == VERSION, "Review acceptance record for this version")
    if "-" not in VERSION:
        require(all(acceptance.get(key) is True for key in (
            "android10_game", "four_physical_devices", "native_saves", "system_picker",
            "reconnect_and_recovery", "backup_and_rollback", "windows_game", "proton_game", "mixed_devices")), "Stable acceptance incomplete")
        require(acceptance.get("evidence") in names, "Missing reviewed live test report")
    if "--release" in sys.argv:
        require((ROOT / ".git").exists(), "Release from a committed checkout")
        status = subprocess.check_output(["git", "status", "--porcelain=v1", "--untracked-files=all"], cwd=ROOT)
        require(not status, "Commit or remove unreviewed working tree changes before packaging")
        subprocess.run(["git", "diff", "--check", "HEAD"], cwd=ROOT, check=True)
    print(f"SOURCE_AUDIT_PASS {len(names)} reviewed paths, version {VERSION}")


if __name__ == "__main__":
    main()
