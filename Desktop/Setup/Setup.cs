// SPDX-License-Identifier: GPL-3.0-only
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace IslandSetup;

// This optional helper copies exactly the files that were present at build time.
// The game, non-Coop plugins and the player's configuration are never targets.
internal static class Setup
{
    internal const string Game = "Card Survival - Tropical Island.exe";
    internal const string Managed = "Card Survival - Tropical Island_Data/Managed/Assembly-CSharp.dll";
    internal const string Plugin = "BepInEx/plugins/IslandCoop/";
    internal const string Mod = Plugin + "IslandCoop.Desktop.dll";
    const string Old = "e5ffcb4a4b89f6cf29a316c5fab033c6bcf8f0203297ddcfe3f8a13697efdd5a";
    const string PriorBep = "475f794330ff7da4e70f892694498cf516d41eb9b064faa5797e09a1dd546b33";
    const string Bep = "BepInEx/core/BepInEx.dll";
    const string Loader = "winhttp.dll";
    static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
    internal static bool Zh => System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";
    internal static string T(string en, string zh) => Zh ? zh : en;
    internal static string At(string root, string path) => Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
    internal static bool FilePresent(string root, string name) => File.Exists(At(root, name));

    static string Hash(string file)
    {
        using var input = File.OpenRead(file);
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
    }

    static Dictionary<string, string> Payload()
    {
        var items = new Dictionary<string, string>();
        using var input = Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload");
        using var lines = new StreamReader(input);
        while (lines.ReadLine() is string line)
        {
            string name = line.Substring(66);
            Check(!Path.IsPathRooted(name) && !name.Contains("..") && !name.Contains("\\") && !name.Contains(":"));
            items.Add(name, line.Substring(0, 64));
        }
        Check(items.ContainsKey(Bep) && items.ContainsKey(Mod) && items.ContainsKey(Loader));
        return items;
    }

    internal static void Check(bool pass)
    {
        if (!pass) throw new InvalidDataException();
    }

    internal static bool IsGame(string directory) =>
        FilePresent(directory, Game) && FilePresent(directory, Managed);

    static void CheckGame(string directory)
    {
        Check(IsGame(directory));
        using var input = new BinaryReader(File.OpenRead(At(directory, Game)));
        Check(input.ReadUInt16() == 0x5a4d);
        input.BaseStream.Position = 60;
        input.BaseStream.Position = input.ReadUInt32();
        Check(input.ReadUInt32() == 0x4550 && input.ReadUInt16() == 0x8664);
    }

    // Only read the Steam library list and this title's manifest.
    internal static string? FindGame(string? steam = null)
    {
        if (IsGame(Root)) return Root;
        var libraries = new List<string>();
        if (string.IsNullOrWhiteSpace(steam))
            steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        if (steam == null) return null;
        libraries.Add(steam);
        string vdf = At(steam, "steamapps/libraryfolders.vdf");
        if (File.Exists(vdf))
            foreach (var line in File.ReadLines(vdf))
            {
                var match = Regex.Match(line, @"^\s*""path""\s+""([^""]+)""");
                if (match.Success) libraries.Add(match.Groups[1].Value.Replace(@"\\", @"\"));
            }
        foreach (var library in libraries.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Path.IsPathRooted(library) || library.StartsWith(@"\\")) continue;
            string manifest = At(library, "steamapps/appmanifest_1694420.acf");
            if (!File.Exists(manifest)) continue;
            foreach (var line in File.ReadLines(manifest))
            {
                var match = Regex.Match(line, @"^\s*""installdir""\s+""([^""/\\:]+)""");
                if (!match.Success || match.Groups[1].Value.Contains("..")) continue;
                var dir = Path.Combine(At(library, "steamapps/common"), match.Groups[1].Value);
                if (IsGame(dir)) return dir;
            }
        }
        return null;
    }

    static void PlainPath(string root, string relative)
    {
        string current = root;
        foreach (var part in relative.Split('/'))
        {
            current = Path.Combine(current, part);
            try { Check((File.GetAttributes(current) & FileAttributes.ReparsePoint) == 0); }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
    }

    internal static int Install(string folder, bool apply)
    {
        string game = Path.GetFullPath(folder);
        CheckGame(game);
        var files = Payload();
        PlainPath(game, Bep);
        bool existing = FilePresent(game, Bep);
        if (existing)
        {
            string previous = Hash(At(game, Bep));
            Check((previous == PriorBep || previous == files[Bep]) &&
                FilePresent(game, "BepInEx/core/BepInEx.Preloader.dll") &&
                FilePresent(game, Loader) && FilePresent(game, "doorstop_config.ini"));
        }
        else
        {
            Check(!Directory.Exists(At(game, "MelonLoader")) && !Directory.Exists(At(game, "BepInEx/core")) &&
                !FilePresent(game, "version.dll") && !FilePresent(game, "dinput8.dll"));
        }
        Check(!FilePresent(game, "BepInEx/plugins/IslandCoop.Desktop.dll"));
        var needed = new List<string>();
        bool upgrade = false;
        foreach (var name in files.Keys.OrderBy(n => n == Loader ? 2 : n == Mod ? 1 : 0))
        {
            if (existing && !name.StartsWith(Plugin, StringComparison.Ordinal)) continue;
            PlainPath(Root, name);
            PlainPath(game, name);
            Check(Hash(At(Root, name)) == files[name]);
            string dest = At(game, name);
            Check(!Directory.Exists(dest));
            if (File.Exists(dest))
            {
                string installed = Hash(dest);
                if (installed == files[name] && name.StartsWith(Plugin, StringComparison.Ordinal)) continue;
                Check(name == Mod && installed == Old && existing);
                upgrade = true;
            }
            needed.Add(name);
        }
        if (!apply || needed.Count == 0) return needed.Count;
        string run = Guid.NewGuid().ToString("N");
        string backup = "BepInEx/IslandCoopBackups/" + run + ".dll.bak";
        PlainPath(game, backup);
        var changed = new List<string>();
        var created = new List<string>();
        void Parents(string target)
        {
            var parent = Path.GetDirectoryName(target);
            if (parent != null && !Directory.Exists(parent))
            {
                Parents(parent);
                Directory.CreateDirectory(parent);
                created.Add(parent);
            }
        }
        try
        {
            foreach (string name in needed)
            {
                string dest = At(game, name);
                string temp = dest + "." + run + ".new";
                Parents(dest);
                try
                {
                    File.Copy(At(Root, name), temp, false);
                    Check(Hash(temp) == files[name]);
                    if (upgrade && name == Mod)
                    {
                        Parents(At(game, backup));
                        Check(Hash(dest) == Old);
                        File.Replace(temp, dest, At(game, backup));
                    }
                    else File.Move(temp, dest);
                    changed.Add(name);
                    Check(Hash(dest) == files[name]);
                    if (upgrade && name == Mod) Check(Hash(At(game, backup)) == Old);
                }
                finally
                {
                    if (File.Exists(temp)) File.Delete(temp);
                }
            }
        }
        catch
        {
            changed.Reverse();
            foreach (var name in changed)
            {
                string dest = At(game, name);
                if (!File.Exists(dest) || Hash(dest) != files[name]) continue;
                if (upgrade && name == Mod)
                {
                    if (Hash(At(game, backup)) == Old) File.Replace(At(game, backup), dest, null);
                }
                else File.Delete(dest);
            }
            created.Reverse();
            foreach (string dir in created)
                if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
            throw;
        }
        return changed.Count;
    }

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            if (args.Length == 0) return Wizard.Run();
            if (args.Length != 2) return 2;
            if (args[0] == "--find")
            {
                string? path = FindGame(args[1]);
                if (path == null) return 2;
                Console.WriteLine(path);
            }
            else if (args[0] == "--check" || args[0] == "--install")
                Console.WriteLine(Install(args[1], args[0] == "--install"));
            else return 2;
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("IslandCoop setup stopped   " + ex.GetType().Name);
            return 1;
        }
    }
}
