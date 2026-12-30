// SPDX-License-Identifier: GPL-3.0-only
// IslandCoop 2026-12-30. The public installer contains no Unity library.
#if DIRECT
using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using Android.App;
using Android.Widget;

namespace MelonLoader.Installer.App.Utils;

internal static partial class IslandOffline
{
    const string EngineFile = "libunity.so.arm64-v8a";
    const string EngineUrl = "https://github.com/LavaGang/MelonLoader.UnityDependencies/releases/download/2019.4.38/" + EngineFile;
    const int EngineSize = 23337616;

    const string LibraryUrl = "https://raw.githubusercontent.com/LavaGang/Unity-Runtime-Libraries/499ad151080eed6125db0cbfb42440ba75a5a006/2019.4.38.zip";
    const string LibraryOriginal = "2019.4.38.zip";
    static bool libraryStep;

    static void ShowProgress()
    {
        try
        {
            using var message = new Java.Lang.String("正在准备依赖  首次可能需要下载约 25 MB  请等待校验结果");
            Toast.MakeText(Application.Context, message, ToastLength.Long)?.Show();
        }
        catch (Exception) { } // The progress toast is optional.
    }

    // Bound the response even if Content-Length is missing. Neither downloaded
    // bytes nor shared files can become a dependency without the pinned digest.
    static void ReadBounded(Stream input, Stream output, CancellationToken token, bool libraries)
    {
        byte[] block = new byte[65536];
        int remaining = libraries ? LibrarySize : EngineSize;
        while (true)
        {
            // Local files are already read on a worker. Use cancellable reads
            // only for HTTPS so a slow response cannot hold the check forever.
            int n = token.CanBeCanceled
                ? input.ReadAsync(block, 0, block.Length, token).GetAwaiter().GetResult()
                : input.Read(block, 0, block.Length);
            if (n == 0) break;
            if (n > remaining) throw new InvalidDataException("Unity 文件过大");
            output.Write(block, 0, n);
            remaining -= n;
        }
        if (remaining != 0) throw new InvalidDataException("Unity 文件不完整");
    }

    static void DownloadUnity(bool libraries, Stream output)
    {
        using var timeout = new CancellationTokenSource();
        timeout.CancelAfter(TimeSpan.FromSeconds(120));
        using var client = new HttpClient();
        var uri = new Uri(libraries ? LibraryUrl : EngineUrl);
        using var body = client.GetStreamAsync(uri, timeout.Token).GetAwaiter().GetResult();
        ReadBounded(body, output, timeout.Token, libraries);
    }

    static string ManualCandidate(bool libraries)
    {
        // Do not even query shared storage on the normal HTTPS path.
#pragma warning disable CS0436
        if (!AndroidPermissionHandler.HasAccessToAllFiles()) return null;
#pragma warning restore CS0436
        string root = Android.OS.Environment.ExternalStorageDirectory?.AbsolutePath;
        if (string.IsNullOrEmpty(root)) return null;
        string downloads = Path.Combine(root, "Download");
        string local = Path.Combine(downloads, libraries ? LibraryFile : EngineFile);
        if (libraries && !File.Exists(local)) local = Path.Combine(downloads, LibraryOriginal);
        return File.Exists(local) ? local : null;
    }

    static string GetDependency(bool libraries)
    {
        libraryStep = libraries;
        int size = libraries ? LibrarySize : EngineSize;
        string digest = libraries ? LibraryHash : EngineHash;
        string cache = Path.Combine(WorkRoot(), libraries ? "unity-libraries-2019-4-38.cache" : "unity-2019-4-38-arm64.cache");
        if (File.Exists(cache))
        {
            try { CheckFile(cache, size, digest); return cache; }
            catch (InvalidDataException) { File.Delete(cache); }
        }
        string local = ManualCandidate(libraries);
        // Never write to shared storage. Keep valid cached files across failures
        // of the other download. A killed process leaves an untrusted cache
        // that must pass the same size and digest checks on the next launch.
        bool created = false;
        try
        {
            using (var output = File.Open(cache, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                if (local != null)
                {
                    using var input = File.OpenRead(local);
                    if (input.Length != size) throw new InvalidDataException("Unity 文件大小不符");
                    ReadBounded(input, output, CancellationToken.None, libraries);
                }
                else DownloadUnity(libraries, output);
            }
            CheckFile(cache, size, digest);
            return cache;
        }
        catch
        {
            if (created && File.Exists(cache)) File.Delete(cache);
            throw;
        }
    }

    static string GetUnity() => GetDependency(false);
    static string GetLibraries() => GetDependency(true);

    static void WriteUnity(string path)
    {
        using var file = File.OpenRead(GetUnity());
        // Only the ZIP_STORED header and directory metadata from package.py
        // are included here. No bytes from the engine are part of either.
        // This reproduces a deterministic ZIP and permits a second full
        // archive digest check identical to the local build.
        var header = Convert.FromBase64String("UEsDBBQAAAAAAAAAb1lFUGhnkBpkAZAaZAEVAAAAYXJtNjQtdjhhL2xpYnVuaXR5LnNv");
        var directory = Convert.FromBase64String("UEsBAhQDFAAAAAAAAABvWUVQaGeQGmQBkBpkARUAAAAAAAAAAAAAAIABAAAAAGFybTY0LXY4YS9saWJ1bml0eS5zb1BLBQYAAAAAAQABAEMAAADDGmQBAAA=");
        using var output = File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        output.Write(header, 0, header.Length);
        file.CopyTo(output);
        output.Write(directory, 0, directory.Length);
    }
}
#endif
