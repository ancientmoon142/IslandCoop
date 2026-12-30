// SPDX-License-Identifier: GPL-3.0-only
// Run the actual App.dll read back from the signed APK against fake Android
// file and alert adapters. No Android package manager or game process exists.
using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Microsoft.Maui.Controls;
using Microsoft.Maui.ApplicationModel;
using Android.Content.Res;
using AssetRipper.Primitives;
using MelonLoader.Installer.Core;

partial class RuntimeTest
{
    const string Utils = "MelonLoader.Installer.App.Utils.";
    const string Game = "com.winterspringgames.survivaljourney";
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    static Type helper, runner;
    static int count;
    static bool direct;
    static string cache, local;
    const string Libraries = "UnityDependencies_2019.4.38.zip";
    const string GeneratorDir = "MelonLoader/Dependencies/Il2CppAssemblyGenerator/";
    const string LibraryHash = "B33C40A830CC29C0816176EC509C1AD7EC08241AD7A65B1679984954B079342A";
    static string libraryCache, libraryLocal;
    static string[] BundleCases() => direct ? new[] {
        "IslandOffline/melon_data.zip", "IslandOffline/Island.Bootstrap.so", "IslandOffline/Island.Generator.dll", "absent"
    } : new[] {
        "IslandOffline/melon_data.zip", "IslandOffline/Island.Bootstrap.so", "IslandOffline/Island.Generator.dll",
        "IslandOffline/unity-arm64.zip", "IslandOffline/" + Libraries, "absent"
    };

    static void BeforeImport(string root)
    {
        local = Path.Combine(root, "Download", "libunity.so.arm64-v8a");
        cache = Path.Combine(root, "unity-2019-4-38-arm64.cache");
        Directory.CreateDirectory(Path.GetDirectoryName(local));
        File.WriteAllBytes(local, new byte[] {1, 2});
        Android.OS.Build.VERSION.SdkInt = Android.OS.BuildVersionCodes.R;
        Android.OS.Environment.IsExternalStorageManager = false;
        Android.OS.Environment.SharedLookups = 0;
        Check(Run("ManualCandidate",false)==null && Run("ManualCandidate",true)==null
            && Android.OS.Environment.SharedLookups==0,"no permission skips shared storage even with existing files");
        Android.OS.Environment.IsExternalStorageManager = true;
        Android.OS.Environment.MissingVolume = true;
        Check(Run("ManualCandidate",false)==null,"unmounted shared volume can use HTTPS");
        Android.OS.Environment.MissingVolume = false;
        Check((string)Run("ManualCandidate",false)==local,"Android 11 manual import after opt-in");
        Android.OS.Build.VERSION.SdkInt = Android.OS.BuildVersionCodes.Q;
        Refuse(() => Run("GetUnity"), typeof(InvalidDataException), "incomplete shared file without network fallback");
        Check(!File.Exists(cache) && new FileInfo(local).Length == 2, "invalid input is not cached or overwritten");
        using (var f = File.OpenWrite(local)) f.SetLength(23337616);
        Refuse(() => Run("GetUnity"), typeof(InvalidDataException), "correct length with wrong digest");
        Check(!File.Exists(cache), "invalid digest is not cached");
        File.Delete(local);
        var noCancel = System.Threading.CancellationToken.None;
        using var shortBody = new MemoryStream(new byte[] {1, 2, 3});
        Refuse(() => Run("ReadBounded", shortBody, Stream.Null, noCancel, false), typeof(InvalidDataException), "incomplete transfer");
        using var longBody = new MemoryStream(new byte[23337617]);
        Refuse(() => Run("ReadBounded", longBody, Stream.Null, noCancel, false), typeof(InvalidDataException), "oversized transfer");
        using var canceled = new MemoryStream(new byte[16]);
        Refuse(() => Run("ReadBounded", canceled, Stream.Null, new System.Threading.CancellationToken(true), false),
               typeof(OperationCanceledException), "cancelled transfer");
        if (Environment.GetEnvironmentVariable("CSTI_LIVE_UNITY") == "1")
        {
            Console.WriteLine("Fetching the pinned dependency from the direct upstream URL");
            Android.OS.Build.VERSION.SdkInt = Android.OS.BuildVersionCodes.R;
            Android.OS.Environment.IsExternalStorageManager = false;
            Android.OS.Environment.SharedLookups = 0;
            var fresh = (string)Run("GetUnity");
            Check(Android.OS.Environment.SharedLookups==0,"live engine download without shared file access");
            Android.OS.Build.VERSION.SdkInt = Android.OS.BuildVersionCodes.Q;
            Check(fresh == cache && new FileInfo(cache).Length == 23337616, "live HTTPS fetch and cache");
            File.Move(cache, local);
        }
        else
        {
            string sample = Environment.GetEnvironmentVariable("CSTI_UNITY_SAMPLE") ?? "downloads/libunity.so.arm64-v8a";
            if (!File.Exists(sample)) throw new FileNotFoundException("Supply CSTI_UNITY_SAMPLE or opt in to CSTI_LIVE_UNITY=1");
            File.Copy(sample, local);
        }
        File.WriteAllBytes(cache, new byte[] {9, 9});
        libraryCache = Path.Combine(root, "unity-libraries-2019-4-38.cache");
        libraryLocal = Path.Combine(root, "Download", "2019.4.38.zip");
        string canonical = Path.Combine(root, "Download", Libraries);
        File.WriteAllText(canonical, "<html>Forbidden</html>");
        Refuse(() => Run("GetLibraries"), typeof(InvalidDataException), "HTML instead of a startup ZIP");
        Check(!File.Exists(libraryCache), "no incomplete startup cache");
        using (var f = File.OpenWrite(canonical)) f.SetLength(1330231);
        Refuse(() => Run("GetLibraries"), typeof(InvalidDataException), "wrong digest of startup ZIP");
        File.Delete(canonical);
        using var extra = new MemoryStream(new byte[1330232]);
        Refuse(() => Run("ReadBounded", extra, Stream.Null, noCancel, true), typeof(InvalidDataException), "oversized startup ZIP");
        using var cut = new MemoryStream(new byte[] {7, 8});
        Refuse(() => Run("ReadBounded", cut, Stream.Null, noCancel, true), typeof(InvalidDataException), "interrupted startup ZIP");
        if (Environment.GetEnvironmentVariable("CSTI_LIVE_UNITY") == "1")
        {
            Android.OS.Build.VERSION.SdkInt = Android.OS.BuildVersionCodes.R;
            Android.OS.Environment.IsExternalStorageManager = false;
            Android.OS.Environment.SharedLookups = 0;
            var fresh = (string)Run("GetLibraries");
            Check(Android.OS.Environment.SharedLookups==0,"live startup download without shared file access");
            Android.OS.Build.VERSION.SdkInt = Android.OS.BuildVersionCodes.Q;
            Check(fresh == libraryCache && new FileInfo(libraryCache).Length == 1330231, "live startup HTTPS fetch and cache");
            File.Move(libraryCache, libraryLocal);
        }
        else
        {
            var sample = Environment.GetEnvironmentVariable("CSTI_LIBRARIES_SAMPLE") ?? "downloads/" + Libraries;
            if (!File.Exists(sample)) throw new FileNotFoundException("Supply CSTI_LIBRARIES_SAMPLE or opt in to CSTI_LIVE_UNITY=1");
            File.Copy(sample, libraryLocal);
        }
        File.WriteAllText(libraryCache, "short");
        File.Copy(libraryLocal, canonical);
        Check(new FileInfo((string)Run("GetLibraries")).Length == 1330231, "local startup ZIP with versioned name");
        File.Delete(canonical);
        File.Delete(libraryCache);
    }

    static void AfterImport(string root)
    {
        Check(new FileInfo(cache).Length == 23337616, "corrupt cache refreshed from local input");
        Check(HashFile(local) == HashFile(cache), "manual import preserves user file");
        Check(Directory.GetFileSystemEntries(root).Length == 3, "no staged data or game operations after self check");
        using (var f = File.OpenWrite(cache)) f.WriteByte(0);
        Check(HashFile((string)Run("GetUnity")) == HashFile(local), "reject damaged same size cache and repair");
        Check(HashFile(libraryLocal) == HashFile(libraryCache), "manual import with original upstream ZIP name");
        using (var f = File.OpenWrite(libraryCache)) f.WriteByte(0);
        Check(HashFile((string)Run("GetLibraries")) == LibraryHash, "repair damaged same length startup ZIP cache");
        Android.OS.Build.VERSION.SdkInt = Android.OS.BuildVersionCodes.R;
        Android.OS.Environment.IsExternalStorageManager = false;
        Android.OS.Environment.SharedLookups = 0;
        File.Delete(libraryLocal);
        Check(new FileInfo((string)Run("GetLibraries")).Length == 1330231, "reuse startup cache after source is removed");
        File.Delete(local);
        var fromCache = (string)Run("GetUnity");
        Check(new FileInfo(fromCache).Length == 23337616 && !File.Exists(local), "reuse verified cache with no local input");
        Check(Android.OS.Environment.SharedLookups==0,"revoking shared file access after import preserves both caches");
        Android.OS.Build.VERSION.SdkInt = Android.OS.BuildVersionCodes.Q;
    }
    static object Call(Type t, string name, params object[] args) =>
        t.GetMethod(name, Flags).Invoke(null, args);
    static object Run(string name, params object[] args) => Call(helper, name, args);
    static void Check(bool yes, string detail)
    {
        if (!yes) throw new Exception("Failed " + detail);
        ++count;
        Console.WriteLine("PASS " + detail);
    }
    static void Refuse(Action action, Type expected, string detail)
    {
        try { action(); }
        catch (Exception e) when (expected.IsInstanceOfType(e.GetBaseException()))
        {
            Check(true, detail);
            return;
        }
        throw new Exception("Expected refusal " + detail);
    }

    static void VerifyControls(Assembly assembly)
    {
        var buttons = assembly.GetType("MelonLoader.Installer.App.ViewModels.PatchAppPageViewModel", true);
        object page = RuntimeHelpers.GetUninitializedObject(buttons);
        void Tap(string name) => buttons.GetMethod(name, Flags).Invoke(page, null);
        int runs = 0;
        Func<string, Task> harmless = value => { ++runs; return Task.CompletedTask; };
        Page.Confirm = new();
        Tap("SelectLocalDepsWithPatch");
        Tap("SelectLocalDepsWithPatch");
        Run("Ask", harmless);
        Tap("RestoreUnpatchedAPK");
        MainThread.Pump();
        Console.WriteLine($"READONLY alerts={Page.Alerts} prompts={Page.Questions} result={Page.Title} reads={AssetManager.Reads}");
        Check(Page.Alerts == 1 && Page.Questions == 0 && Page.Title == (direct ? "依赖校验通过" : "离线包正常") &&
            Page.Message.Contains("未改动游戏") && AssetManager.Reads == (direct ? 3 : 5), "self check with repeated taps");
        if (direct) Check(Android.Widget.Toast.Shown == 1, "single progress notification");
        foreach (var file in BundleCases())
        {
            AssetManager.Bad = file;
            Tap("SelectLocalDepsWithPatch");
            MainThread.Pump();
            Check(Page.Title == (direct ? "依赖准备失败" : "离线包校验失败") && Page.Questions == 0, "safe self check failure " + file);
        }
        AssetManager.Bad = null;
        if (direct)
        {
            string canonical = Path.Combine(Path.GetDirectoryName(libraryLocal), Libraries);
            string engineHash = HashFile(cache);
            File.Delete(libraryCache);
            File.WriteAllText(canonical, "<html>Too many requests</html>");
            Tap("SelectLocalDepsWithPatch");
            MainThread.Pump();
            Check(Page.Title == "依赖准备失败" && Page.Message.Contains("启动依赖") && Page.Questions == 0,
                  "second failure points to the startup ZIP without prompting to reinstall");
            Check(HashFile(cache) == engineHash && !File.Exists(libraryCache) && File.ReadAllText(canonical).Contains("Too many"),
                  "second failure preserves the first cache and user input");
            File.Delete(canonical);
            Tap("SelectLocalDepsWithPatch");
            MainThread.Pump();
            Check(Page.Title == "依赖校验通过" && HashFile(libraryCache) == LibraryHash,
                  "retry imports only the missing dependency");
        }

        var manager = Android.Content.PM.PackageManager.Instance;
        manager.Allowed=false;
        Tap("PatchWithoutLocalDeps");
        Check(Page.Questions == 0 && Page.Title=="安装权限未确认" && Page.Message.Contains("未改动游戏"),
              "patch stops before backup dialog without install grant");
        Tap("RestoreUnpatchedAPK");
        Check(Page.Questions == 0 && helper.GetField("pending", Flags).GetValue(null)==null,
              "restore stops before backup dialog without install grant");
        manager.Allowed=true;

        // Exercise the real button, answering cancel. Do not invoke DoPatch.
        Tap("PatchWithoutLocalDeps");
        Tap("PatchWithoutLocalDeps");
        Check(Page.Questions == 1 && Page.Message.Contains("清除游戏数据") && Page.Message.Contains("备份"),
              "backup confirmation appears once before any patch");
        Page.Confirm.SetResult(false);
        MainThread.Pump();
        Check(runs == 0 && helper.GetField("pending", Flags).GetValue(null) == null, "cancel clears the real button request");
        foreach (var choice in new[] { "no", "fault", "cancel", "yes" })
        {
            Page.Confirm = new();
            Run("Ask", harmless);
            Run("Ask", harmless);
            if (choice == "cancel") Page.Confirm.SetCanceled();
            else if (choice == "fault") Page.Confirm.SetException(new IOException());
            else Page.Confirm.SetResult(choice == "yes");
            MainThread.Pump();
            Check(runs == (choice == "yes" ? 1 : 0), "confirmation " + choice + " with harmless callback");
        }
        Check(Page.Questions == 5 && runs == 1, "no duplicate approval");
        {
            Page.Confirm = new();
            Tap("RestoreUnpatchedAPK");
            Tap("RestoreUnpatchedAPK");
            Tap("PatchWithoutLocalDeps");
            Tap("SelectLocalDepsWithPatch");
            Check(Page.Questions == 6 && Page.Message.Contains("清除游戏数据") && Page.Message.Contains("不会还原存档"),
                  "separate restore confirmation blocks other operations");
            Page.Confirm.SetResult(false);
            MainThread.Pump();
            Check(helper.GetField("pending", Flags).GetValue(null) == null, "restore cancellation");
        }
    }

    sealed class Log : IPatchLogger
    {
        public string Last;
        public void LogMessage(string line) => Last = line;
        void IPatchLogger.Log(string line) => LogMessage(line);
    }

    // Exercise the packaged dependency readers against private
    // scratch files. No target path, signer, package or game is supplied.
    static void ReadCore(string root, string data, string unity)
    {
        var options = new PatchArguments {
            TempDirectory = root, OutputApkDirectory = Path.Combine(root, "output"),
            MelonDataPath = data, UnityDependenciesPath = unity
        };
        var log = new Log();
        var core = new Patcher(options, log);
        bool Read(string name)
        {
            var type = typeof(Patcher).Assembly.GetType("MelonLoader.Installer.Core.PatchSteps." + name, true);
            var step = Activator.CreateInstance(type, true);
            return (bool)type.GetMethod("Run", Flags).Invoke(step, new object[] { core });
        }
        if (!File.Exists(unity)) throw new InvalidDataException("Local data missing");
        options.UnityDependenciesPath = Path.Combine(root, "evicted.bin");
        Check(!Read("DownloadUnityDeps") && log.Last.Contains("已丢失"), "missing stage stops without network fallback");
        Check(!Read("ExtractUnityLibs"), "evicted engine stops before extraction");
        options.UnityDependenciesPath = unity;
        Check(Read("DownloadUnityDeps") && log.Last.Contains("local Unity dependencies"), "engine uses local dependencies");
        Check(Read("ExtractDependencies") && File.Exists(Path.Combine(root, "lemon_data", "MelonLoader/net8/MelonLoader.dll")),
              "original framework extraction");
        Check(Read("ExtractUnityLibs"), "original Unity dependency extraction");
        string path = Path.Combine(root, "unity", "arm64-v8a", "libunity.so");
        using var input = File.OpenRead(path);
        Check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(input)) ==
            "978553704C68362AD88306F28D42B1EACC33C522DAAB559DABD92BE16A9334FC", "upstream ARM64 library digest");
    }

    static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));
    }

    static string Checksum(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));
    }

    static void CheckLayout(string root)
    {
        var repack = typeof(Patcher).Assembly.GetType("MelonLoader.Installer.Core.PatchSteps.RepackAPK", true);
        string file = Path.Combine(root, "empty-test.zip");
        using (var empty = ZipFile.Open(file, ZipArchiveMode.Create)) { }
        using (var test = ZipFile.Open(file, ZipArchiveMode.Update))
        {
            Call(repack, "CopyTo", test, Path.Combine(root, "lemon_data", "MelonLoader"), "assets/MelonLoader", "*.*");
            Call(repack, "CopyTo", test, Path.Combine(root, "lemon_data", "native"), "lib/arm64-v8a", "*.so");
            Call(repack, "WritePatchDate", test);
        }
        using var files = ZipFile.OpenRead(file);
        string Asset(string name) => Checksum(AssetManager.Signed.GetEntry("assets/IslandOffline/" + name));
        Check(Checksum(files.GetEntry("assets/" + GeneratorDir + Libraries)) == LibraryHash,
              "upstream packing preserves the startup ZIP at the expected path");
        Check(Checksum(files.GetEntry("assets/" + GeneratorDir + "Il2CppAssemblyGenerator.dll")) == Asset("Island.Generator.dll"),
              "generator matches the signed build");
        Check(Checksum(files.GetEntry("lib/arm64-v8a/libBootstrap.so")) == Asset("Island.Bootstrap.so"),
              "Android bootstrap matches the signed build");
        using var date = new StreamReader(files.GetEntry("assets/lemon_patch_date.txt").Open());
        Check(DateTimeOffset.TryParse(date.ReadToEnd(), out _), "upstream framework timestamp");
        Check(files.GetEntry("AndroidManifest.xml") == null && files.GetEntry("lib/arm64-v8a/libunity.so") == null,
              "layout check contains only framework files");
    }

    static int Main(string[] args)
    {
        try { Execute(args); return 0; }
        catch (Exception error) { Console.WriteLine(error.ToString()); return 1; }
    }

    static void Execute(string[] args)
    {
        if (Environment.GetEnvironmentVariable("CSTI_TEST_PIPELINE")=="1" && args.Length!=2)
            throw new ArgumentException("Run the synthetic pipeline without a game sample");
        string root = Environment.GetEnvironmentVariable("OFFLINE_TEST_ROOT");
        if (string.IsNullOrEmpty(root) || Directory.GetFileSystemEntries(root).Length != 0) throw new IOException();
        using var apk = ZipFile.OpenRead(args[0]);
        AssetManager.Signed = apk;
        direct = apk.GetEntry("assets/IslandOffline/unity-arm64.zip") == null;
        Assembly assembly = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        helper = assembly.GetType(Utils + "IslandOffline", true);
        runner = assembly.GetType(Utils + "PatchRunner", true);
        Type warnings = assembly.GetType(Utils + "PackageWarningManager", true);
        ((Task)Call(warnings, "Retrieve")).GetAwaiter().GetResult();
        var rules = (Dictionary<string, string>)Call(warnings, "get_AvailableWarnings");
        Check(rules.ContainsKey("com.SirCoolness.UnityTestModdingTarget"), "upstream warnings available without a request");
        Check((string)Run("WorkRoot") == root, "private staging root");
        Check((string)Run("PageNotice", 4096) == "", "4 KB devices keep the normal prompt");
        Check(((string)Run("PageNotice", 16384)).Contains("可能无法启动"), "warn before patching on 16 KB devices");
        Check(((string)Run("PageNotice", 0)).Contains("无法检测"), "fallback when page size is unavailable");
        string notice = (string)Run("DeviceNotice");
        Console.WriteLine("HOST_PAGE_NOTICE " + (notice.Length == 0 ? "4096" : notice));
        if (Environment.GetEnvironmentVariable("CSTI_TEST_PAGESIZE") == "4096")
            Check(notice.Length == 0, "actual 4 KB device reported by signed installer");
        var fake = new Android.Content.PM.ApplicationInfo { PackageName = Game, NativeLibraryDir = "target" };
        Check((string)Run("TargetDirectory", fake) == "target", "target visible");
        fake.PackageName = "local.test.other";
        Check(Run("TargetDirectory", fake) == null, "unrelated package hidden");
        Android.OS.Build.VERSION.SdkInt = Android.OS.BuildVersionCodes.Pie;
        Refuse(() => Run("CheckSelection", Game, 1, null), typeof(InvalidOperationException), "unsupported Android version");
        Android.OS.Build.VERSION.SdkInt = Android.OS.BuildVersionCodes.Q;
        Run("CheckSelection", Game, 1, null);
        Refuse(() => Run("CheckSelection", fake.PackageName, 1, null), typeof(InvalidOperationException), "other game");
        Refuse(() => Run("CheckSelection", Game, 2, null), typeof(InvalidOperationException), "unknown file");
        Refuse(() => Run("CheckSelection", Game, 1, "unexpected"), typeof(InvalidOperationException), "external Unity override");
        Check(direct == (helper.GetMethod("GetUnity", Flags) != null), "mode matches bundled files");
        if (direct) BeforeImport(root);
        VerifyControls(assembly);
        if (direct) AfterImport(root);
        else Check(Directory.GetFileSystemEntries(root).Length == 0, "self check does not stage files");
        string data = Path.Combine(root, "melondata.zip");
        string engine = Path.Combine(root, "unity.bin");
        runner.GetField("_melonDataPath", Flags).SetValue(null, data);
        runner.GetField("_unityDepsPath", Flags).SetValue(null, engine);
        runner.GetField("_tempPath", Flags).SetValue(null, root);
        runner.GetField("_apkOutputPath", Flags).SetValue(null, Path.Combine(root, "output"));
        void Prepare() => ((Task)Call(runner, "PrepareAssets", (object)null)).GetAwaiter().GetResult();
        Prepare();
        Run("CheckPair", data, engine);
        Check(new FileInfo(data).Length == 32815796 && new FileInfo(engine).Length == 23337756,
              "original PrepareAssets stages both verified dependencies offline");
        Check(HashFile(data)==Checksum(apk.GetEntry("assets/IslandOffline/melon_data.zip")), "original loader ZIP is byte identical after staging");
        using (var z = ZipFile.OpenRead(data))
            Check(z.Entries.Count == 436 && z.GetEntry("MelonLoader/net8/MelonLoader.dll") != null, "loader data structure");
        using (var z = ZipFile.OpenRead(engine))
            Check(z.Entries.Count == 1 && z.GetEntry("arm64-v8a/libunity.so").Length == 23337616, "local Unity dependency layout");
        Refuse(Prepare, typeof(IOException), "existing file is never silently overwritten");
        var staged = new[] { data, engine, data+".libraries", data+".bootstrap", data+".generator" };
        foreach (var path in staged)
        {
            using var f = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
            f.Position = 256;
            int before = f.ReadByte();
            f.Position = 256;
            f.WriteByte((byte)(before ^ 1));
            f.Flush();
            Refuse(() => Run("CheckPair", data, engine), typeof(InvalidDataException), "modified input " + Path.GetFileName(path));
            f.Position = 256;
            f.WriteByte((byte)before);
            f.Flush();
        }
        Run("CheckPair", data, engine);
        foreach (var path in staged) File.Delete(path);
        foreach (var name in BundleCases())
        {
            AssetManager.Bad = name;
            Refuse(Prepare, name == "absent" ? typeof(FileNotFoundException) : typeof(InvalidDataException), "incomplete bundled file " + name);
            Check(!Array.Exists(staged,File.Exists), "failed attempt leaves no incomplete input "+name);
        }
        AssetManager.Bad = null;
        Prepare();
        Check(File.Exists(engine), "retry from clean staging");
        ReadCore(root, data, engine);
        using (var z = ZipFile.OpenRead(data))
        {
            int preserved = 0;
            foreach (var old in z.Entries)
            {
                if (old.FullName == "native/libBootstrap.so" || old.FullName == GeneratorDir + "Il2CppAssemblyGenerator.dll") continue;
                string file = Path.Combine(root,"lemon_data",old.FullName);
                if (old.Name.Length==0 ? !Directory.Exists(file) : Checksum(old)!=HashFile(file))
                    throw new InvalidDataException(old.FullName);
                ++preserved;
            }
            Check(preserved == 434, "all other 434 framework entries preserved");
        }
        Check(!File.Exists(data+".libraries") && !File.Exists(data+".generator") && !File.Exists(data+".bootstrap"),
              "verified runtime files consumed once");
        CheckLayout(root);
        InstallTests(assembly, root);
        var version = UnityVersion.Parse("2019.4.38f1");
        string Make(string file, params string[] entries)
        {
            var path = Path.Combine(root,file);
            using var z = ZipFile.Open(path,ZipArchiveMode.Create);
            foreach (var name in entries) { using var entry = z.CreateEntry(name).Open(); entry.WriteByte(1); }
            return path;
        }
        string il = Make("base.apk", "lib/arm64-v8a/libil2cpp.so");
        string split = Make("split.apk", "lib/arm64-v8a/libunity.so");
        string unknown = Make("wrong.apk", "lib/x86/libil2cpp.so", "lib/x86/libunity.so");
        Run("CheckGame", version, new[] { il, split });
        Check(true, "ARM64 split package metadata accepted");
        var choice=(PatchArguments)Run("PatchLayout",(object)new[]{il,unknown,split});
        Check(choice.IsSplit && choice.LibraryApkPath==split && choice.TargetApkPath==il &&
            choice.ExtraSplitApkPaths.Length==1 && choice.ExtraSplitApkPaths[0]==unknown,
            "select unnamed ARM64 split by contents");
        Refuse(() => Run("CheckGame", version, new[] { unknown }), typeof(InvalidOperationException), "wrong ABI");
        Refuse(() => Run("CheckGame", version, new[] { il }), typeof(InvalidOperationException), "missing Unity library");
        foreach (var wrong in new[] { "2019.4.37f1", "2019.4.38f2", "2020.3.10f1" })
            Refuse(() => Run("CheckGame", UnityVersion.Parse(wrong), new[] { il, split }), typeof(InvalidOperationException), "wrong Unity build " + wrong);
        if (args.Length > 2)
        {
            // Feed only the game's version metadata to the original parser.
            // No game code, content export, patch operation or installer API.
            var reader = assembly.GetType(Utils + "UnityVersionFinder", true);
            var target = assembly.GetType(Utils + "UnityApplicationFinder+Data", true);
            var meta = RuntimeHelpers.GetUninitializedObject(target);
            using var game = ZipFile.OpenRead(args[2]);
            var entry = game.GetEntry("assets/bin/Data/globalgamemanagers");
            if (entry == null || entry.Length > 4 * 1024 * 1024)
                throw new InvalidDataException("Expected local game version metadata");
            using var global = entry.Open();
            var actual = ((Task<UnityVersion>)Call(reader, "GenericParseUnityVersion", meta, global, null))
                         .GetAwaiter().GetResult();
            Check(actual == version, "original UnityVersionFinder reads local game metadata 2019.4.38f1");
            Run("CheckGame", actual, new[] { args[2] });
            Check((int)Run("CheckSet", new[] { args[2] }, false) > 0, "local ARM64 game index and version read only");
        }
        Console.WriteLine((direct ? "DIRECT_RUNTIME_PASS " : "OFFLINE_RUNTIME_PASS ") + count);
    }
}
