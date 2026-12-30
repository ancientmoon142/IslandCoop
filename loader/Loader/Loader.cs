// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Reflection;
using MelonLoader;

[assembly: MelonInfo(typeof(CSTILoader), "CSTI ModLoader", "0.6.0-rc.1", "IslandCoop contributors")]
[assembly: MelonGame(null, null)]

public sealed class CSTILoader : MelonMod
{
    const string Target = "com.winterspringgames.survivaljourney";
    TideEngine engine;
    TideMenu menu;
    string logfile;
    bool stopped;
    int attempts;

    void Log(string message)
    {
        try
        {
            MelonLogger.Msg("[CSTI] " + message);
        }
        catch { }
        try
        {
            if (logfile != null)
                File.AppendAllText(logfile, DateTime.Now.ToString("s") + " " + message + "\n");
        }
        catch { }
    }
    static string Read(Type type, string property)
    {
        try
        {
            return Convert.ToString(type?.GetProperty(property, BindingFlags.Public | BindingFlags.Static)?.GetValue(null))?.Trim() ?? "";
        }
        catch { return ""; }
    }
    static string Pick(string first, string fallback) =>
        first == "" || first == "UNKNOWN" || first == "0.0.0" ? fallback : first;

    // Kept separate from Unity so both fallback and rejection can be exercised on-device.
    public static bool Matches(string pkg, string game, string unity, string path)
    {
        if (string.IsNullOrEmpty(pkg) && !string.IsNullOrEmpty(path) &&
           path.TrimEnd('/').EndsWith("/Android/data/" + Target + "/files", StringComparison.Ordinal))
            pkg = Target;
        return pkg == Target && (game == "v1.05ac" || game == "1.05ac") && unity == "2019.4.38f1";
    }
    void Initialize()
    {
        if (stopped || engine != null || attempts++ >= 6)
            return;
        try
        {
            var ml = typeof(MelonMod).Assembly;
            var info = ml.GetType("MelonLoader.InternalUtils.UnityInformationHandler");
            var env = ml.GetType("MelonLoader.Utils.MelonEnvironment");
            var app = TideMenu.Find("Application", "UnityEngine.CoreModule");
            string path = Read(app, "persistentDataPath");
            string pkg = Pick(Read(app, "identifier"), Read(env, "PackageName"));
            string game = Pick(Read(app, "version"), Read(info, "GameVersion"));
            string unity = Pick(Read(app, "unityVersion"), Read(info, "EngineVersion"));
            Log($"startup {attempts}: package={pkg} game={game} unity={unity}");
            if (!Matches(pkg, game, unity, path))
            {
                Log("Version or package missing/mismatched. Mods inactive.");
                return;
            }
            string folder = Pick(Read(env, "UserDataDirectory"), path);
            if (!Path.IsPathRooted(folder))
            {
                Log("Waiting for game data directory");
                return;
            }
            var root = Directory.CreateDirectory(Path.Combine(folder, "TideMods")).FullName;
            logfile = Path.Combine(root, "loader.log");
            if (File.Exists(logfile) && new FileInfo(logfile).Length > 524288)
                File.Move(logfile, logfile + ".previous", true);
            Log("TideMods=" + root);
            var candidate = new TideEngine(Log);
            candidate.Load(root);
            engine = candidate;
            if (!File.Exists(Path.Combine(root, "no-menu.flag")))
                menu = new TideMenu(engine, Log);
            Log("CSTI_LOADER_READY active=" + engine.Count);
        }
        catch (Exception ex) { Log("INIT ERROR " + ex.GetBaseException().Message); }
    }
    public override void OnInitializeMelon() => Initialize();
    public override void OnSceneWasInitialized(int index, string name) => Initialize();
    public override void OnSceneWasLoaded(int index, string name)
    {
        Initialize();
        menu?.Reset();
        if (engine != null && engine.Scene(index, name) > 0)
            Log("CSTI_SCENE_OK " + index + " " + name);
    }
    public override void OnGUI()
    {
        if (menu == null)
            return;
        try
        {
            menu.Draw();
        }
        catch (Exception ex) { menu?.Reset(); menu = null; Log("GUI unavailable: " + ex.GetBaseException().Message); }
    }
    public override void OnApplicationQuit()
    {
        stopped = true;
        menu?.Reset();
        menu = null;
        engine = null;
    }
}
