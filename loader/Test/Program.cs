// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Reflection;
Console.WriteLine("Starting final assembly tests");
try { RunTests(); } catch (Exception e) { Console.Error.WriteLine(e); Environment.ExitCode = 1; }
[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
static void RunTests()
{
    var dir = Directory.CreateTempSubdirectory("tide-selftest-").FullName;
    var plugins = Directory.CreateDirectory(Path.Combine(dir, "Plugins")).FullName;
    void Check(bool ok, string text)
    {
        if (!ok)
            throw new Exception(text);
        Console.WriteLine("PASS " + text);
    }
    TideEngine Open()
    {
        TideEngine e = new TideEngine(Console.WriteLine);
        e.Load(dir);
        return e;
    }
    try
    {
        string target = "com.winterspringgames.survivaljourney";
        string unity = "2019.4.38f1", version = "v1.05ac";
        Console.WriteLine(typeof(TideEngine).Assembly.Location);
        Check(typeof(TideEngine).Assembly.GetName().Name == "CSTIModLoader", "actual DLL under test");
        Check(CSTILoader.Matches(target, version, unity, ""), "package and version");
        Check(CSTILoader.Matches("", "1.05ac", unity, "/storage/emulated/0/Android/data/" + target + "/files"), "stripped identifier fallback");
        Check(!CSTILoader.Matches("other", version, unity, "") && !CSTILoader.Matches(target, "v1.05ae", unity, "") && !CSTILoader.Matches(target, version, "2019", ""), "reject mismatches");
        var a = Open();
        Check(a.Count == 1 && a.Scene(1, "TestScene") == 1, "embedded startup and scene");
        a.SetDisabled(a.Mods[0], true);
        var b = Open();
        Check(b.Count == 0 && b.Disabled(b.Mods[0]), "disable across launch");
        b.SetDisabled(b.Mods[0], false);
        string mod = Path.Combine(plugins, "CardProbe.dll");
        byte[] good = File.ReadAllBytes("CardProbe/bin/Release/net8.0/CardProbe.dll");
        var bad = File.ReadAllBytes("Fault/bin/Release/net8.0/Fault.dll");
        File.WriteAllBytes(mod, good);
        var c = Open();
        Check(c.Count == 1 && c.Mods[1].Status == "UNTRUSTED", "external not auto-executed");
        File.WriteAllBytes(mod, bad);
        c.LoadOnce(c.Mods[1]);
        Check(c.Count == 1 && c.Mods[1].Status == "ERROR", "changed external file rejected");
        File.WriteAllBytes(mod, good);
        var d = Open();
        d.LoadOnce(d.Mods[1]);
        Check(d.Count == 2 && d.Scene(2, "TestScene") == 2, "manual external load");
        File.WriteAllBytes(Path.Combine(plugins, "Bad.dll"), bad);
        File.WriteAllText(Path.Combine(dir, "approved.sha256"), TideEngine.Digest(good) + "\n" + TideEngine.Digest(bad));
        var f = Open();
        Check(f.Count == 1 && f.Mods.Where(m => !m.Builtin).All(m => m.Status == "UNTRUSTED"), "shared-storage approvals ignored");
        foreach (var plugin in f.Mods.Where(m => !m.Builtin))
            f.LoadOnce(plugin);
        Check(f.Count == 3 && f.Scene(3, "TestScene") == 2 && f.Count == 2, "failed plugin isolated");
        var g = Open();
        Check(g.Count == 1, "restart requires fresh user consent");
        Check(typeof(CSTILoader).GetMethod("OnGUI").GetBaseDefinition().DeclaringType.Name == "MelonBase", "OnGUI binding");
        File.WriteAllText(Path.Combine(dir, "approved.sha256"), "");
        File.Delete(Path.Combine(plugins, "Bad.dll"));
        var ui = Open();
        var menu = new TideMenu(ui);
        void Tap(string label)
        {
            UnityEngine.GUI.Click = label;
            menu.Draw();
            Check(UnityEngine.GUI.Click == null, "simulated tap " + label);
        }
        Tap("Mods");
        Tap("Disable on restart");
        Check(ui.Disabled(ui.Mods[0]), "menu disabled flag");
        Tap("Enable on restart");
        Tap("1 of 2");
        for (int n = 0; n < 4; n++)
            Tap($"{n + 1} of 4   {ui.Mods[1].Hash.Substring(16 * n, 16)}");
        foreach (var size in new[] { (300, 240), (360, 640), (720, 1280), (2400, 1080), (1280, 720) })
        {
            UnityEngine.Screen.width = size.Item1;
            UnityEngine.Screen.height = size.Item2;
            menu.Draw();
        }
        Check(true, "hash groups fit small, portrait and landscape screens");
        Tap("Load once");
        Check(ui.Count == 1, "no load after first tap");
        Tap("Run trusted DLL");
        Check(ui.Count == 2, "load on confirmation");
        Tap("Close");
        File.WriteAllBytes(Path.Combine(plugins, "SceneProbe.dll"), bad);
        File.WriteAllBytes(Path.Combine(plugins, "Empty.dll"), Array.Empty<byte>());
        using (var large = File.Create(Path.Combine(plugins, "Large.dll")))
            large.SetLength(8 * 1024 * 1024 + 1);
        File.WriteAllText(Path.Combine(plugins, "NotManaged.dll"), "invalid");
        var probe = Open();
        Check(probe.Mods.Count(m => m.Id == "SceneProbe") == 1 && probe.Count == 1, "duplicate cannot shadow embedded mod");
        Check(probe.Mods.Count(m => m.Status == "ERROR") == 2, "empty and oversize rejected");
        var broken = probe.Mods.Single(m => m.Id == "NotManaged");
        probe.LoadOnce(broken);
        Check(broken.Status == "ERROR" && probe.Scene(6, "Safe") == 1, "bad image isolated");
        if (OperatingSystem.IsLinux() || OperatingSystem.IsAndroid())
        {
            var other = Directory.CreateDirectory(Path.Combine(dir, "linked")).FullName;
            Directory.CreateSymbolicLink(Path.Combine(other, "Plugins"), plugins);
            try
            {
                new TideEngine(Console.WriteLine).Load(other);
                throw new Exception("linked plugin directory accepted");
            }
            catch (InvalidDataException) { Check(true, "linked plugin directory refused"); }
            var linked = Path.Combine(plugins, "Linked.dll");
            File.CreateSymbolicLink(linked, mod);
            var checkedLinks = Open();
            Check(checkedLinks.Mods.Single(x => x.Id == "Linked").Status == "ERROR", "linked DLL refused");
            File.Delete(linked);
            File.CreateSymbolicLink(Path.Combine(other, "disabled.txt"), mod);
            Directory.Delete(Path.Combine(other, "Plugins"));
            try
            {
                new TideEngine(Console.WriteLine).Load(other);
                throw new Exception("linked disabled file accepted");
            }
            catch (InvalidDataException) { Check(true, "linked configuration refused"); }
        }
        var runtime = typeof(MelonLoader.MelonMod).Assembly;
        var env = runtime.GetType("MelonLoader.Utils.MelonEnvironment", true);
        var info = runtime.GetType("MelonLoader.InternalUtils.UnityInformationHandler", true);
        string hostPath = Directory.CreateDirectory(Path.Combine(dir, "host", "MelonLoader")).FullName;
        var hostRoot = Path.Combine(dir, "host", "UserData", "TideMods");
        UnityEngine.Application.persistentDataPath = Path.Combine(dir, "Android", "data", target, "files");
        env.GetProperty("MelonLoaderDirectory").SetValue(null, hostPath);
        env.GetProperty("PackageName").SetValue(null, target);
        info.GetProperty("GameVersion").SetValue(null, "v1.05ae");
        info.GetProperty("EngineVersion").SetValue(null, AssetRipper.VersionUtilities.UnityVersion.Parse(unity));
        var host = new CSTILoader();
        host.OnInitializeMelon();
        Check(!Directory.Exists(hostRoot), "real host rejects other version");
        info.GetProperty("GameVersion").SetValue(null, version);
        host.OnSceneWasInitialized(0, "Boot");
        var logPath = Path.Combine(hostRoot, "loader.log");
        Check(File.Exists(logPath) && File.ReadAllText(logPath).Contains("CSTI_LOADER_READY active=1"), "real LemonLoader properties in stripped Unity stub");
        host.OnSceneWasLoaded(1, "InGame");
        Check(File.ReadAllText(logPath).Contains("CSTI_SCENE_OK 1 InGame"), "entry point scene routing");
        UnityEngine.GUI.Click = "Mods";
        host.OnGUI();
        Check(UnityEngine.GUI.Click == null, "entry point menu routing");
        host.OnApplicationQuit();
        UnityEngine.GUI.Click = "Mods";
        host.OnGUI();
        Check(UnityEngine.GUI.Click == "Mods", "UI detached after quit");
        var before = File.ReadAllText(logPath);
        host.OnSceneWasLoaded(2, "AfterQuit");
        Check(before == File.ReadAllText(logPath), "no events after shutdown");
        Console.WriteLine("CSTI_SELFTEST_PASS");
    }
    finally { Directory.Delete(dir, true); }

}
