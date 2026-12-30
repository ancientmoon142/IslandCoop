// SPDX-License-Identifier: GPL-3.0-only
// Added to the private staging step of the pinned installer Core assembly.
// The original framework ZIP stays intact. Only overlay verified files after
// extraction, avoiding the memory cost of updating a large ZIP in place.
using System;
using System.IO;
using System.Security.Cryptography;
using Settings = MelonLoader.Installer.App.Utils.IslandOffline;

namespace MelonLoader.Installer.Core.PatchSteps;

internal static class StagedRuntime
{
    static void Put(string input, string destination, string expected, bool replace)
    {
        if (File.Exists(destination) != replace)
            throw new InvalidDataException("框架解压后的目录不匹配  已停止");
        using var sha = SHA256.Create();
        using (var source = File.OpenRead(input))
        {
            if (Convert.ToHexString(sha.ComputeHash(source)) != expected)
                throw new InvalidDataException("启动文件已变化  请重新校验");
            source.Position = 0;
            using var output = File.Open(destination, replace ? FileMode.Truncate : FileMode.CreateNew,
                                         FileAccess.Write, FileShare.None);
            source.CopyTo(output);
        }
        using (var saved = File.OpenRead(destination))
            if (Convert.ToHexString(sha.ComputeHash(saved)) != expected)
                throw new InvalidDataException("写入启动文件失败  请检查可用空间");
    }

    public static void Apply(string archive, string root)
    {
        Put(archive + ".bootstrap", Path.Combine(root, Settings.BootstrapPath), Settings.BootstrapDigest, true);
        Put(archive + ".generator", Path.Combine(root, Settings.GeneratorPath), Settings.GeneratorDigest, true);
        Put(archive + ".libraries", Path.Combine(root, Settings.LibraryPath), Settings.LibraryHash, false);
        File.Delete(archive + ".bootstrap");
        File.Delete(archive + ".generator");
        File.Delete(archive + ".libraries");
    }
}
