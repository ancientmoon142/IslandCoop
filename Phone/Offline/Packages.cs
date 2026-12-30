// SPDX-License-Identifier: GPL-3.0-only
// IslandCoop 2026-12-30. Check every input before opening an uninstall prompt.
using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Android.Content.PM;
using AssetRipper.Primitives;
using MelonLoader.Installer.Core;
using QuestPatcher.Axml;

namespace MelonLoader.Installer.App.Utils;

internal static partial class IslandOffline
{
    const string EngineHash = "978553704C68362AD88306F28D42B1EACC33C522DAAB559DABD92BE16A9334FC";
    static bool SupportedVersion(string value) => value == "v1.05ac" || value == "1.05ac";

    public static Android.Content.Context AppContext() => Android.App.Application.Context;

    public static string BackupFolder(string package, int source)
    {
        if (source != 1 || package != Game) return null;
        try
        {
            string root = AppContext().GetExternalFilesDir(null)?.AbsolutePath;
            return string.IsNullOrEmpty(root) ? null : Path.Combine(root, "AppBackups", Game);
        }
        catch (Exception) { return null; }
    }

    public static string[] VisibleBackups(string folder, string pattern)
    {
        try { return Directory.GetFiles(folder, pattern); }
        catch (Exception) { return new string[0]; }
    }

    public static bool BrowseReady() => AppContext() != null;

    static bool CanStartChange()
    {
#pragma warning disable CS0436
        if (AndroidPermissionHandler.CanInstallUnknownSources()) return true;
#pragma warning restore CS0436
        _ = PopupHelper.Alert("请先在 Permissions 中检查安装应用权限  只校验依赖无需开启该权限  未改动游戏",
                              "安装权限未确认", "返回");
        return false;
    }

    public static Java.IO.File LocalLogRoot() => AppContext().GetExternalFilesDir(null) ?? AppContext().CacheDir;

    public static System.Collections.Generic.IList<ApplicationInfo> FindTarget(PackageManager manager, PackageInfoFlags flags)
    {
        try
        {
            var app = manager.GetApplicationInfo(Game, flags);
            if (app?.PackageName == Game) return new ApplicationInfo[] { app };
        }
        catch (Exception) { } // Not installed or not visible in this profile.
        return new ApplicationInfo[0];
    }

    public static string[] GameLibraries(ApplicationInfo info)
    {
        if (info?.PackageName != Game) return new string[0];
        // Modern APKs can retain their uncompressed libraries inside the APK.
        // Inspect the installed package index without opening any native code.
        try
        {
            var splits = info.SplitPublicSourceDirs;
            var libs = new System.Collections.Generic.List<string>();
            for (int i = -1; i < (splits?.Count ?? 0); ++i)
            {
                using var file = File.OpenRead(i < 0 ? info.PublicSourceDir : splits[i]);
                using var zip = new ZipArchive(file, ZipArchiveMode.Read);
                foreach (string name in new string[] { "libunity.so", "libil2cpp.so", "libBootstrap.so", "libdobby.so" })
                    if (zip.GetEntry("lib/arm64-v8a/" + name)?.Length > 0) libs.Add(name);
            }
            return libs.ToArray();
        }
        catch (Exception)
        {
            try { return Directory.GetFiles(info.NativeLibraryDir); }
            catch (Exception) { return new string[0]; }
        }
    }

    // A split can omit versionName. Its version code must match the base.
    static int CheckArchive(Stream file, bool isBase, bool patched, string[] names, int index, bool verifyRuntime = true)
    {
        using var zip = new ZipArchive(file, ZipArchiveMode.Read, true, null);
        var manifest = zip.GetEntry("AndroidManifest.xml");
        if (manifest == null || manifest.Length <= 0 || manifest.Length > 8388608)
            throw new InvalidDataException("游戏安装包缺少有效的应用清单");
        using var input = manifest.Open();
        using var memory = new MemoryStream();
        input.CopyTo(memory);
        memory.Position = 0;
        var root = AxmlLoader.LoadDocument(memory);
        string package = null, version = null, split = null;
        int code = 0;
        foreach (var field in root.Attributes)
        {
            if (field.Name == "package") package = field.Value as string;
            if (field.Name == "versionName") version = field.Value as string;
            if (field.Name == "versionCode" && field.Value is int number) code = number;
            if (field.Name == "split") split = field.Value as string;
        }
        if (root.Name != "manifest" || package != Game || code <= 0 ||
            (isBase || version != null) && !SupportedVersion(version) ||
            isBase != string.IsNullOrEmpty(split))
            throw new InvalidDataException("应用包名或游戏版本不匹配  仅支持卡牌生存热带岛屿 v1 05ac");
        names[index] = split;
        for (int i = 0; i < index; ++i)
            if (names[i] == split) throw new InvalidDataException("游戏安装分包重复");
        if (isBase)
        {
            if ((zip.GetEntry("assets/lemon_patch_date.txt") != null) != patched)
                throw new InvalidDataException("原版应用和框架安装包类型不匹配");
            if (patched && verifyRuntime)
            {
                VerifyEntry(zip, "assets/" + LibraryPath, LibraryHash);
                VerifyEntry(zip, "assets/" + GeneratorPath, GeneratorDigest);
            }
        }
        if (patched && verifyRuntime && zip.GetEntry("lib/arm64-v8a/libunity.so") != null)
        {
            VerifyEntry(zip, "lib/arm64-v8a/libunity.so", EngineHash);
            VerifyEntry(zip, "lib/arm64-v8a/libBootstrap.so", BootstrapDigest);
        }
        return code;
    }

    static int CheckSet(string[] paths, bool patched) => InspectSet(paths, patched, true);

    static int InspectSet(string[] paths, bool patched, bool verifyRuntime, string[] names = null)
    {
        if (paths == null || paths.Length == 0 || paths.Length > 256)
            throw new InvalidDataException("游戏安装包数量异常");
        names ??= new string[paths.Length];
        int version = 0;
        for (int i = 0; i < paths.Length; ++i)
        {
            string name = Path.GetFileName(paths[i]);
            if (string.IsNullOrEmpty(name) || !name.EndsWith(".apk", StringComparison.Ordinal))
                throw new InvalidDataException("找不到游戏安装包");
            for (int n = 0; n < i; ++n)
                if (Path.GetFileName(paths[n]) == name) throw new InvalidDataException("游戏安装包文件名重复");
            using var file = File.OpenRead(paths[i]);
            int code = CheckArchive(file, i == 0, patched, names, i, verifyRuntime);
            if (i > 0 && code != version) throw new InvalidDataException("游戏分包版本不一致");
            version = code;
        }
        return version;
    }

    // A language split can accompany a base APK containing all native code.
    // Android does not require an ABI marker in the file name of a split.
    static PatchArguments PatchLayout(string[] paths)
    {
        int lib = CheckArm64(paths);
        var extra = new string[paths.Length - (lib == 0 ? 1 : 2)];
        int next = 0;
        for (int i = 1; i < paths.Length; ++i)
            if (i != lib) extra[next++] = paths[i];
        return new PatchArguments {
            TargetApkPath = paths[0], LibraryApkPath = lib == 0 ? "" : paths[lib],
            ExtraSplitApkPaths = extra, IsSplit = lib != 0
        };
    }

    public static bool PatchGame(string package, int source, string[] paths, int status, string backup,
                                 string assets, string engine, string temp, string output,
                                 UnityVersion version, IPatchLogger log)
    {
        CheckSelection(package, source, null);
        CheckPair(assets, engine);
        var files = PatchInputs(paths, status, backup);
        CheckSet(files, false);
        var options = PatchLayout(files);
        options.PackageName = package;
        options.UnityVersion = version;
        options.MelonDataPath = assets;
        options.UnityDependenciesPath = engine;
        options.TempDirectory = temp;
        options.OutputApkDirectory = output;
        log.Log("已按 ARM64 游戏库位置核对安装包  正在准备补丁");
        if (!new Patcher(options, log).Run())
            throw new InvalidDataException("生成框架安装包失败  未请求卸载游戏");
        return true;
    }

    static string[] InDirectory(string folder, string[] paths, bool output)
    {
        if (string.IsNullOrEmpty(folder) || Directory.GetFiles(folder, "*.apk").Length != paths.Length)
            throw new InvalidDataException("安装包缺失或混有其他应用  已停止");
        string[] files = new string[paths.Length];
        for (int i = 0; i < paths.Length; ++i)
            files[i] = Path.Combine(folder, i == 0 && output ? "base.apk" : Path.GetFileName(paths[i]));
        return files;
    }

    const string BackupList = "IslandCoop-Backup.sha256";

    static string CompareBackup(string source, string target)
    {
        using var original = File.OpenRead(source);
        using var hash = SHA256.Create();
        string expected = Convert.ToHexString(hash.ComputeHash(original));
        CheckFile(target, original.Length, expected);
        return expected + "  " + Path.GetFileName(target) + "\n";
    }

    // Keep a record of the byte-identical copy. This detects later damage.
    // A copy from an older installer has no historical digest to compare.
    static void BackupRecord(string folder, string expected, bool creating)
    {
        string path = Path.Combine(folder, BackupList);
        byte[] data = System.Text.Encoding.UTF8.GetBytes(expected);
        if (creating && !File.Exists(path))
        {
            bool opened = false;
            try
            {
                using var stream = File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                opened = true;
                stream.Write(data, 0, data.Length);
            }
            catch
            {
                if (opened) File.Delete(path);
                throw;
            }
        }
        using var input = File.OpenRead(path);
        using var hash = SHA256.Create();
        if (input.Length != data.Length ||
            Convert.ToHexString(hash.ComputeHash(input)) != Convert.ToHexString(hash.ComputeHash(data)))
            throw new InvalidDataException("原版应用备份校验不匹配  已保留原文件并停止");
    }

    static void CheckRecordedBackup(string folder, string[] files)
    {
        if (!File.Exists(Path.Combine(folder, BackupList))) return;
        string record = "";
        using var hash = SHA256.Create();
        foreach (string file in files)
        {
            using var stream = File.OpenRead(file);
            record += Convert.ToHexString(hash.ComputeHash(stream)) + "  " + Path.GetFileName(file) + "\n";
        }
        BackupRecord(folder, record, false);
    }

    // For an explicit framework update, start from the matching original
    // APK set. Never layer an update on an older patched archive.
    public static string[] PatchInputs(string[] paths, int status, string folder)
    {
        if (status == 0) return paths;
        if (status != 1 || string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            throw new InvalidOperationException("本安装器没有可用的原版应用备份  请保留游戏并检查旧框架");
        var original = InDirectory(folder, paths, false);
        string[] current = new string[paths.Length], saved = new string[paths.Length];
        if (InspectSet(paths, true, false, current) != InspectSet(original, false, true, saved))
            throw new InvalidDataException("现有框架与原版应用备份版本不一致  已停止");
        for (int i = 1; i < current.Length; ++i)
            if (current[i] != saved[i])
                throw new InvalidDataException("原版应用备份的分包标识不匹配  已停止");
        CheckRecordedBackup(folder, original);
        CheckArm64(original);
        return original;
    }

    // Keep existing backups intact even if the user re-runs the patcher
    // after an interruption. Only remove incomplete files created here.
    public static Task SaveOriginal(UnityVersion version, string[] paths, int status, string folder, IPatchLogger log)
    {
        CheckGame(version, paths);
        if (string.IsNullOrEmpty(folder)) throw new InvalidOperationException("无法打开原版应用备份目录  已停止");
        if (status != 0)
        {
            PatchInputs(paths, status, folder);
            log.Log("使用已有的同版本原版应用备份  保留备份原件");
            return Task.CompletedTask;
        }
        CheckSet(paths, false);
        Directory.CreateDirectory(folder);
        log.Log("正在备份和核对原版应用  不包含存档和 OBB");
        string record = "";
        foreach (var path in paths)
        {
            string target = Path.Combine(folder, Path.GetFileName(path));
            bool created = false;
            try
            {
                if (!File.Exists(target))
                {
                    using var input = File.OpenRead(path);
                    using var output = File.Open(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                    created = true;
                    input.CopyTo(output);
                }
                record += CompareBackup(path, target);
            }
            catch (Exception cause)
            {
                if (created) File.Delete(target);
                throw new InvalidDataException("原版应用备份写入失败或已有备份不匹配  保留原文件并停止", cause);
            }
        }
        InDirectory(folder, paths, false);
        BackupRecord(folder, record, true);
        log.Log("原版应用备份已核对  请单独保管存档和 OBB");
        return Task.CompletedTask;
    }

    static void CheckInstalled(PackageManager manager, string[] paths)
    {
        // The replacement is compiled beside the pinned type and linked into it.
#pragma warning disable CS0436
        if (!AndroidPermissionHandler.CanInstallUnknownSources())
#pragma warning restore CS0436
            throw new InvalidOperationException("安装应用权限未确认  已停止");
        var info = manager.GetApplicationInfo(Game, 0);
        var splits = info?.SplitPublicSourceDirs;
        if (info == null || info.PackageName != Game || !SupportedVersion(manager.GetPackageInfo(Game, 0)?.VersionName) ||
            paths == null || paths.Length != 1 + (splits?.Count ?? 0) || paths[0] != info.PublicSourceDir)
            throw new InvalidOperationException("当前游戏或版本已变化  请返回重新检查");
        for (int i = 1; i < paths.Length; ++i)
            if (paths[i] != splits[i - 1]) throw new InvalidOperationException("游戏分包已变化  请重新检查");
    }

    static void ConfirmState(PackageManager manager, bool expected)
    {
        // Some package managers update their query results after the callback.
        // Only repeat the read, never the user's installation request.
        for (int i = 0; i < 12; ++i)
        {
            bool found = false;
            var apps = manager.GetInstalledApplications(0);
            if (apps == null || apps.Count == 0) break;
            foreach (var app in apps)
                if (app.PackageName == Game) { found = true; break; }
            if (found == expected && (!expected || SupportedVersion(manager.GetPackageInfo(Game, 0)?.VersionName))) return;
            System.Threading.Thread.Sleep(200);
        }
        throw new InvalidOperationException("系统回调与应用列表不一致  请先检查游戏状态  不会自动重试");
    }
}
