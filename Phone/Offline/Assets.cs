// SPDX-License-Identifier: GPL-3.0-only
// IslandCoop 2026-12-30. Independent add-on to the GPLv3 Android installer.
// Compile against the actual, trimmed Android assemblies from the pinned APK.
using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Android.App;
using Android.Content.PM;
using AssetRipper.Primitives;
using Microsoft.Maui.ApplicationModel;
using MelonLoader.Installer.App.ViewModels;

namespace MelonLoader.Installer.App.Utils;

internal static partial class IslandOffline
{
    const string Game = "com.winterspringgames.survivaljourney";
    const string Framework = "1C8BAB9B0BF7A462F5EFE03E8DC253F0F520357915641669D0910F6A9800F3A6";
    const string Unity = "E6702B179D0065B555DB2FC543FAE169DE40CCEFAF758CAAD3FC87510A79E245";

    const string LibraryFile = "UnityDependencies_2019.4.38.zip";
    internal const string LibraryHash = "B33C40A830CC29C0816176EC509C1AD7EC08241AD7A65B1679984954B079342A";
    const int LibrarySize = 1330231;
    const string GeneratorRoot = "MelonLoader/Dependencies/Il2CppAssemblyGenerator/";
    internal const string GeneratorPath = GeneratorRoot + "Il2CppAssemblyGenerator.dll";
    internal const string LibraryPath = GeneratorRoot + LibraryFile;
    internal const string BootstrapPath = "native/libBootstrap.so";
    const string Bootstrap = "IslandOffline/Island.Bootstrap.so";
    const string Generator = "IslandOffline/Island.Generator.dll";

    [System.Runtime.InteropServices.DllImport("libc.so", EntryPoint = "getpagesize")]
    static extern int ReadPageSize();

    static string PageNotice(int size)
    {
        if (size == 4096) return "";
        if (size > 4096) return "检测到大内存页  上游框架部分库只按 4 KB 对齐  可能无法启动  建议先取消安装  ";
        return "无法检测内存页大小  使用 16 KB 内存页的设备可能无法启动  ";
    }

    static string DeviceNotice()
    {
        try { return PageNotice(ReadPageSize()); }
        catch (Exception) { return PageNotice(0); }
    }

    public static Task WarningsReady() => Task.CompletedTask;

    // Keep the check separate from installation and all IO off the UI thread.
    static bool inspecting;
    static Func<string, Task> pending;
    public static void Inspect()
    {
        if (inspecting || pending != null || PatchRunner.IsPatching) return;
        inspecting = true;
#if DIRECT
        libraryStep = false;
        ShowProgress();
#endif
        _ = Task.Run(new Action(InspectWorker));
    }

    static bool Matches(string name, string expected)
    {
        using var stream = Application.Context.Assets.Open(name);
        using var hash = SHA256.Create();
        return Convert.ToHexString(hash.ComputeHash(stream)) == expected;
    }

    static void InspectWorker()
    {
        bool ok = false;
        try
        {
            ok = Matches("IslandOffline/melon_data.zip", Framework) &&
                Matches(Bootstrap, BootstrapDigest) && Matches(Generator, GeneratorDigest) &&
#if DIRECT
                GetUnity() != null && GetLibraries() != null;
#else
                Matches("IslandOffline/unity-arm64.zip", Unity) && Matches("IslandOffline/" + LibraryFile, LibraryHash);
#endif
        }
        catch (Exception) { }
        MainThread.BeginInvokeOnMainThread(ok ? new Action(Passed) : new Action(Failed));
    }

    static void Passed()
    {
        inspecting = false;
        _ = PopupHelper.Alert(DeviceNotice() + "框架和两份 Unity 依赖校验通过  未改动游戏  安装前请确认存档和 OBB 备份能恢复  首次授予游戏存储权限后请完全退出再启动",
#if DIRECT
                              "依赖校验通过", "知道了");
#else
                              "离线包正常", "知道了");
#endif
    }

    static void Failed()
    {
        inspecting = false;
#if DIRECT
        _ = PopupHelper.Alert(libraryStep
            ? "启动依赖准备失败  未改动游戏  请把发布说明中的启动压缩包原样放到 Download 目录  在 Permissions 开启手动导入文件  检查可用空间后重试"
            : "框架或安装依赖准备失败  未改动游戏  请把发布说明中的 ARM64 文件原样放到 Download 目录  在 Permissions 开启手动导入文件  检查可用空间后重试",
            "依赖准备失败", "返回");
#else
        _ = PopupHelper.Alert("未改动游戏  请重新下载完整的离线安装器", "离线包校验失败", "返回");
#endif
    }

    // Both original actions can replace an installed app. Serialize them
    // with the dependency check and obtain a distinct confirmation for each.
    public static void AskRestore()
    {
        if (inspecting || pending != null || PatchRunner.IsPatching) return;
        if (!CanStartChange()) return;
        pending = new Func<string, Task>(Restore);
        try
        {
            var answer = PopupHelper.TwoAnswerQuestion(
                "还原会重装原版游戏并清除游戏数据  这一步不会还原存档  请先确认存档和 OBB 备份可以恢复",
                "确认要还原原版应用", "已备份并还原", "取消");
            _ = answer.ContinueWith(new Action<Task<bool>>(Answered));
        }
        catch (Exception) { pending = null; }
    }

    static Task Restore(string unused)
    {
        if (PatchAppPageViewModel.CurrentAppData.PackageName != Game ||
            (int)PatchAppPageViewModel.CurrentAppData.Source != 1)
            return Task.CompletedTask;
        return PatchRunner.BeginRestore(PatchAppPageViewModel.CurrentAppData);
    }

    // Preserve the original DoPatch implementation and its busy and app checks.
    // Access to the callback comes only from the explicit patch button.
    public static void Ask(Func<string, Task> run)
    {
        if (inspecting || pending != null || PatchRunner.IsPatching) return;
        if (!CanStartChange()) return;
        pending = run;
        try
        {
            var answer = PopupHelper.TwoAnswerQuestion(
#if DIRECT
                DeviceNotice() + "继续会重装游戏并清除游戏数据  未确认存档和 OBB 备份可恢复时请选取消  只想检查文件请返回点准备并校验依赖",
#else
                DeviceNotice() + "继续会重装游戏并清除游戏数据  未确认备份可恢复时请选取消  只想检查文件请返回点校验离线包",
#endif
                "确认游戏存档已备份", "已备份并继续", "取消");
            _ = answer.ContinueWith(new Action<Task<bool>>(Answered));
        }
        catch (Exception) { pending = null; }
    }

    static void Answered(Task<bool> answer)
    {
        bool yes = answer.Status == TaskStatus.RanToCompletion && answer.Result;
        MainThread.BeginInvokeOnMainThread(yes ? new Action(Proceed) : new Action(Cancel));
    }

    static void Cancel() => pending = null;

    static void Proceed()
    {
        var start = pending;
        pending = null;
        if (start != null && !PatchRunner.IsPatching) _ = start(null);
    }

    public static string WorkRoot() => Application.Context.CacheDir.AbsolutePath;

    // The existing app enumerator skips packages for which this returns null.
    public static string TargetDirectory(ApplicationInfo app)
    {
        if (app?.PackageName != Game) return null;
        if (!string.IsNullOrEmpty(app.NativeLibraryDir)) return app.NativeLibraryDir;
        bool unity = false, game = false;
        foreach (var file in GameLibraries(app))
        {
            if (file == "libunity.so") unity = true;
            if (file == "libil2cpp.so") game = true;
        }
        return unity && game ? "lib/arm64-v8a" : null;
    }

    public static void CheckSelection(string package, int source, string customFile)
    {
        if ((int)Android.OS.Build.VERSION.SdkInt < 29)
            throw new InvalidOperationException("仅支持安卓 10 或更新系统  已停止");
        // Source.PackageManager == 1 in the pinned installer.
        if (package != Game || source != 1)
            throw new InvalidOperationException("此离线包只支持从应用列表选择卡牌生存 热带岛屿");
        if (customFile != null)
            throw new InvalidOperationException("已内置匹配的依赖  请返回选择普通 Patch");
    }

    public static void CheckGame(UnityVersion version, string[] paths)
    {
        if (version != UnityVersion.Parse("2019.4.38f1"))
            throw new InvalidOperationException("Unity 版本不匹配  需要 2019 4 38 f1  已停止");
        CheckArm64(paths);
    }

    static int CheckArm64(string[] paths)
    {
        if (paths == null || paths.Length == 0)
            throw new InvalidOperationException("未找到游戏安装包");
        bool il2cpp = false;
        int unity = -1;
        for (int index = 0; index < paths.Length; ++index)
        {
            using var stream = File.OpenRead(paths[index]);
            using var apk = new ZipArchive(stream, ZipArchiveMode.Read);
            if (apk.GetEntry("lib/arm64-v8a/libil2cpp.so")?.Length > 0) il2cpp = true;
            if (apk.GetEntry("lib/arm64-v8a/libunity.so")?.Length > 0)
            {
                if (unity >= 0)
                    throw new InvalidDataException("多个安装包中含有同一 ARM64 游戏库  已停止");
                unity = index;
            }
        }
        if (!il2cpp || unity < 0)
            throw new InvalidOperationException("未找到完整的 ARM64 游戏库  已停止");
        return unity;
    }

    // All staging is under the installer's private cache directory. Verify
    // both complete archives again before handing them to the original core.
    public static void CheckFile(string path, long expected, string digest)
    {
        using var data = File.OpenRead(path);
        using var hash = SHA256.Create();
        if (data.Length != expected || Convert.ToHexString(hash.ComputeHash(data)) != digest)
            throw new InvalidDataException("内置文件校验失败  请重新下载完整离线安装器");
    }

    public static void CopyAsset(string name, string dest)
    {
        using var input = Application.Context.Assets.Open(name);
        using var output = File.Open(dest, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        input.CopyTo(output);
    }

    public static void CheckPair(string data, string engine)
    {
        CheckFile(data, 32815796, Framework);
        CheckFile(engine, 23337756, Unity);
        CheckFile(data + ".generator", GeneratorLength, GeneratorDigest);
        CheckFile(data + ".bootstrap", BootstrapLength, BootstrapDigest);
        CheckFile(data + ".libraries", LibrarySize, LibraryHash);
    }

    static void VerifyEntry(ZipArchive archive, string path, string digest)
    {
        var item = archive.GetEntry(path);
        if (item == null) throw new InvalidDataException("启动依赖缺失  已停止");
        using var stream = item.Open();
        using var hash = SHA256.Create();
        if (Convert.ToHexString(hash.ComputeHash(stream)) != digest)
            throw new InvalidDataException("启动依赖校验失败  未开始安装");
    }

    static void StageStartup(string path)
    {
        CopyAsset(Generator, path + ".generator");
        CopyAsset(Bootstrap, path + ".bootstrap");
#if DIRECT
        using var input = File.OpenRead(GetLibraries());
        using var output = File.Open(path + ".libraries", FileMode.CreateNew, FileAccess.Write, FileShare.None);
        input.CopyTo(output);
#else
        CopyAsset("IslandOffline/" + LibraryFile, path + ".libraries");
#endif
    }

    // The private directory is unique to this install attempt. The original
    // loader ZIP remains byte identical before and after staging the inputs.
    public static Task<bool> Prepare(string data, string engine)
    {
        var paths = new string[] { data, engine, data + ".generator", data + ".bootstrap", data + ".libraries" };
        foreach (var path in paths)
            if (File.Exists(path)) throw new IOException("暂存目录已有文件  请返回并重新准备");
        try
        {
            CopyAsset("IslandOffline/melon_data.zip", data);
            CheckFile(data, 32815796, Framework);
#if DIRECT
            WriteUnity(engine);
#else
            CopyAsset("IslandOffline/unity-arm64.zip", engine);
#endif
            CheckFile(engine, 23337756, Unity);
            StageStartup(data);
            CheckPair(data, engine);
            return Task.FromResult(true);
        }
        catch (Exception)
        {
            foreach (var path in paths)
                try { File.Delete(path); } catch (Exception) { }
            throw;
        }
    }
}
