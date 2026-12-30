// SPDX-License-Identifier: GPL-3.0-only
// IslandCoop 2026-12-30. The public installer contains no Unity library.
#if DIRECT
using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using MelonLoader.Installer.App.ViewModels;
using Android.App;
using Android.Widget;

namespace MelonLoader.Installer.App.Utils;

internal static partial class IslandOffline
{
    const string EngineFile = "libunity.so.arm64-v8a";
    const string EngineUrl = "https://github.com/LavaGang/MelonLoader.UnityDependencies/releases/download/2019.4.38/" + EngineFile;
    const string EngineHash = "978553704C68362AD88306F28D42B1EACC33C522DAAB559DABD92BE16A9334FC";
    const int EngineSize = 23337616;

    // Both original actions can replace an installed app. Serialize them
    // with the dependency check and obtain a distinct confirmation for each.
    public static void AskRestore()
    {
        if (inspecting || pending != null || PatchRunner.IsPatching) return;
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

    static void ShowProgress()
    {
        try
        {
            using var message = new Java.Lang.String("正在准备依赖  首次可能需要下载约 23 MB  请等待校验结果");
            Toast.MakeText(Application.Context, message, ToastLength.Long)?.Show();
        }
        catch (Exception) { } // The progress toast is optional.
    }

    // Bound the response even if Content-Length is missing. Neither downloaded
    // bytes nor shared files can become a dependency without the pinned digest.
    static byte[] ReadUnity(Stream stream, CancellationToken token)
    {
        byte[] block = new byte[EngineSize];
        int offset = 0;
        while (offset < block.Length)
        {
            int n = stream.ReadAsync(block, offset, block.Length - offset, token).GetAwaiter().GetResult();
            if (n == 0) throw new InvalidDataException("Unity 文件不完整");
            offset += n;
        }
        if (stream.ReadAsync(new byte[1], 0, 1, token).GetAwaiter().GetResult() != 0)
            throw new InvalidDataException("Unity 文件过大");
        using var hash = SHA256.Create();
        if (Convert.ToHexString(hash.ComputeHash(block)) != EngineHash)
            throw new InvalidDataException("Unity 文件校验失败  请核对 Download 中的文件版本");
        return block;
    }

    static byte[] ReadLocal(string path)
    {
        using var file = File.OpenRead(path);
        if (file.Length != EngineSize)
            throw new InvalidDataException("Unity 文件大小不符  请核对 Download 中的文件版本");
        return ReadUnity(file, CancellationToken.None);
    }

    static byte[] DownloadUnity()
    {
        using var timeout = new CancellationTokenSource();
        timeout.CancelAfter(TimeSpan.FromSeconds(120));
        using var client = new HttpClient();
        using var body = client.GetStreamAsync(new Uri(EngineUrl), timeout.Token).GetAwaiter().GetResult();
        return ReadUnity(body, timeout.Token);
    }

    static byte[] GetUnity()
    {
        string cache = Path.Combine(WorkRoot(), "unity-2019-4-38-arm64.cache");
        if (File.Exists(cache))
        {
            try { return ReadLocal(cache); }
            catch (InvalidDataException) { File.Delete(cache); }
        }
        string local = Path.Combine(Android.OS.Environment.ExternalStorageDirectory.AbsolutePath, "Download", EngineFile);
        // Do not silently go online if the user's local copy is damaged.
        var data = File.Exists(local) ? ReadLocal(local) : DownloadUnity();
        File.WriteAllBytes(cache, data);
        CheckFile(cache, EngineSize, EngineHash);
        return data;
    }

    static void WriteUnity(string path)
    {
        var file = GetUnity();
        // Only the ZIP_STORED header and directory metadata from package.py
        // are included here. No bytes from the engine are part of either.
        // This reproduces a deterministic ZIP and permits a second full
        // archive digest check identical to the local build.
        var header = Convert.FromBase64String("UEsDBBQAAAAAAAAAb1lFUGhnkBpkAZAaZAEVAAAAYXJtNjQtdjhhL2xpYnVuaXR5LnNv");
        var directory = Convert.FromBase64String("UEsBAhQDFAAAAAAAAABvWUVQaGeQGmQBkBpkARUAAAAAAAAAAAAAAIABAAAAAGFybTY0LXY4YS9saWJ1bml0eS5zb1BLBQYAAAAAAQABAEMAAADDGmQBAAA=");
        using var output = File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        output.Write(header, 0, header.Length);
        output.Write(file, 0, file.Length);
        output.Write(directory, 0, directory.Length);
    }
}
#endif
