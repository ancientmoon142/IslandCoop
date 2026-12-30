// SPDX-License-Identifier: GPL-3.0-only
// Game-specific addition to the Android generator. Loaded from the signed
// framework package only. The caller supplies a separate upstream ZIP.
using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace MelonLoader.Il2CppAssemblyGenerator;

internal static class IslandRuntime
{
    const string Digest = "B33C40A830CC29C0816176EC509C1AD7EC08241AD7A65B1679984954B079342A";
    const int Size = 1330231;

    static bool SameFile(string path, byte[] contents)
    {
        if (!File.Exists(path)) return false;
        using var current = File.OpenRead(path);
        if (current.Length != contents.Length) return false;
        return Convert.ToHexString(SHA256.HashData(current)) == Convert.ToHexString(SHA256.HashData(contents));
    }

    static void Replace(string path, byte[] contents)
    {
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        bool created = false;
        try
        {
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                output.Write(contents, 0, contents.Length);
                output.Flush(true);
            }
            if (!SameFile(temp, contents)) throw new IOException("Incomplete write");
            File.Move(temp, path, true);
        }
        finally
        {
            if (created && File.Exists(temp)) File.Delete(temp);
        }
    }

    // A matching version alone is insufficient after a partial copy. Compare
    // all 60 modules to the pinned source, replacing only missing or damaged
    // modules. Never delete the user's directory or consume the source ZIP.
    public static bool Check(string version, string zip, string destination, bool repair)
    {
        if (version != "2019.4.38") return false;
        try
        {
            var raw = new byte[Size];
            using (var input = File.OpenRead(zip))
            {
                if (input.Length != Size) return false;
                input.ReadExactly(raw, 0, raw.Length);
            }
            if (Convert.ToHexString(SHA256.HashData(raw)) != Digest) return false;
            using var memory = new MemoryStream(raw, false);
            using var archive = new ZipArchive(memory, ZipArchiveMode.Read);
            if (archive.Entries.Count != 60) return false;
            if (!Directory.Exists(destination))
            {
                if (!repair) return false;
                Directory.CreateDirectory(destination);
            }
            if ((File.GetAttributes(destination) & FileAttributes.ReparsePoint) != 0) return false;
            for (int index = 0; index < archive.Entries.Count; index++)
            {
                var entry = archive.Entries[index];
                if (!entry.FullName.EndsWith(".dll", StringComparison.Ordinal) || entry.Name != entry.FullName ||
                    entry.FullName.Contains('\\') || entry.Length > 4194304) return false;
                var path = Path.Combine(destination, entry.Name);
                if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return false;
                var bytes = new byte[(int)entry.Length];
                using (var stream = entry.Open()) stream.ReadExactly(bytes, 0, bytes.Length);
                if (SameFile(path, bytes)) continue;
                if (!repair) return false;
                Replace(path, bytes);
                if (!SameFile(path, bytes)) return false;
            }
            return true;
        }
        catch (Exception) { return false; }
    }
}
