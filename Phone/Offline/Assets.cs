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

namespace MelonLoader.Installer.App.Utils;

internal static partial class IslandOffline
{
    const string Game = "com.winterspringgames.survivaljourney";
    const string Framework = "1C8BAB9B0BF7A462F5EFE03E8DC253F0F520357915641669D0910F6A9800F3A6";
    const string Unity = "E6702B179D0065B555DB2FC543FAE169DE40CCEFAF758CAAD3FC87510A79E245";

    public static Task WarningsReady() => Task.CompletedTask;

    // Keep the check separate from installation and all IO off the UI thread.
    static bool inspecting;
    static Func<string, Task> pending;
    public static void Inspect()
    {
        if (inspecting || pending != null || PatchRunner.IsPatching) return;
        inspecting = true;
#if DIRECT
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
#if DIRECT
                GetUnity().Length == EngineSize;
#else
                Matches("IslandOffline/unity-arm64.zip", Unity);
#endif
        }
        catch (Exception) { }
        MainThread.BeginInvokeOnMainThread(ok ? new Action(Passed) : new Action(Failed));
    }

    static void Passed()
    {
        inspecting = false;
        _ = PopupHelper.Alert("框架和 Unity 依赖校验通过  未改动游戏  真正安装前请先备份存档并确认能恢复",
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
        _ = PopupHelper.Alert("未改动游戏  请检查网络和可用空间  也可从发布页下载 Unity 依赖原文件 libunity.so.arm64-v8a 放到 Download 后重试  已有同名文件时请核对版本",
                              "依赖准备失败", "返回");
#else
        _ = PopupHelper.Alert("未改动游戏  请重新下载完整的离线安装器", "离线包校验失败", "返回");
#endif
    }

    // Preserve the original DoPatch implementation and its busy and app checks.
    // Access to the callback comes only from the explicit patch button.
    public static void Ask(Func<string, Task> run)
    {
        if (inspecting || pending != null || PatchRunner.IsPatching) return;
        pending = run;
        try
        {
            var answer = PopupHelper.TwoAnswerQuestion(
#if DIRECT
                "继续会重装游戏并清除游戏数据  未确认存档和 OBB 备份可恢复时请选取消  只想检查文件请返回点准备并校验依赖",
#else
                "继续会重装游戏并清除游戏数据  未确认备份可恢复时请选取消  只想检查文件请返回点校验离线包",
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
    public static string TargetDirectory(ApplicationInfo app) =>
        app.PackageName == Game ? app.NativeLibraryDir : null;

    public static void CheckSelection(string package, int source, string customFile)
    {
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
        if (paths == null || paths.Length == 0)
            throw new InvalidOperationException("未找到游戏安装包");
        bool il2cpp = false, unity = false;
        foreach (string path in paths)
        {
            using var stream = File.OpenRead(path);
            using var apk = new ZipArchive(stream, ZipArchiveMode.Read);
            if (apk.GetEntry("lib/arm64-v8a/libil2cpp.so") != null) il2cpp = true;
            if (apk.GetEntry("lib/arm64-v8a/libunity.so") != null) unity = true;
        }
        if (!il2cpp || !unity)
            throw new InvalidOperationException("未找到完整的 ARM64 游戏库  已停止");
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
    }

    // This runs on the upstream Task.Run worker. Any error must propagate
    // to PatchRunner.Begin and stop before the engine or package manager runs.
    public static Task<bool> Prepare(string data, string engine)
    {
        CopyAsset("IslandOffline/melon_data.zip", data);
#if DIRECT
        WriteUnity(engine);
#else
        CopyAsset("IslandOffline/unity-arm64.zip", engine);
#endif
        CheckPair(data, engine);
        return Task.FromResult(true);
    }
}
