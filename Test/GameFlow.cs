// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Net;
using System.Threading;
using System.Reflection;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using MelonLoader;

/// <summary>
/// Use actual MelonLoader events, the entry point and both APK payloads.
/// Unity and the save objects come exclusively from this project's fixtures.
/// </summary>
internal static class GameFlow
{
    static readonly BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
    static readonly BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    static object Read(object o, string k) => o?.GetType().GetProperty(k, Instance)?.GetValue(o);
    static void Fire(object evt) =>
        evt.GetType().GetMethod("Invoke", Instance, null, Type.EmptyTypes, null).Invoke(evt, null);
    public static void Run(string root, int player)
    {
        try
        {
            Play(root, player);
        }
        catch (Exception e)
        {
            File.WriteAllText(Path.Combine(root, "error-" + player), "stop");
            Console.WriteLine(e);
            Environment.ExitCode = 1;
        }
    }
    static void Play(string root, int player)
    {
        string MakePath(params string[] parts) => Path.Combine(root, Path.Combine(parts));
        string PathOf(string k, int i) => MakePath(k + "-" + i);
        void Mark(string k, string text = "ok")
        {
            string path = PathOf(k, player);
            File.WriteAllText(path + ".new", text);
            File.Move(path + ".new", path);
        }
        bool All(string k) => Enumerable.Range(0, 4).All(i => File.Exists(PathOf(k, i)));
        string dir = Directory.CreateDirectory(MakePath("device-" + player)).FullName;
        string game = "com.winterspringgames.survivaljourney";
        string path = Directory.CreateDirectory(Path.Combine(dir, "MelonLoader")).FullName;
        var plugins = Directory.CreateDirectory(Path.Combine(dir, "UserData", "TideMods", "Plugins")).FullName;
        File.Copy(MakePath("IslandCoop.dll"), Path.Combine(plugins, "IslandCoop.dll"));
        UnityEngine.Application.persistentDataPath = Path.Combine(dir, "Android", "data", game, "files");
        var asm = typeof(MelonMod).Assembly;
        var env = asm.GetType("MelonLoader.Utils.MelonEnvironment", true);
        env.GetProperty("MelonLoaderDirectory").SetValue(null, path);
        env.GetProperty("PackageName").SetValue(null, game);
        var meta = asm.GetType("MelonLoader.InternalUtils.UnityInformationHandler", true);
        meta.GetProperty("GameVersion").SetValue(null, "v1.05ac");
        meta.GetProperty("EngineVersion").SetValue(null, AssetRipper.VersionUtilities.UnityVersion.Parse("2019.4.38f1"));
        var loader = new CSTILoader();
        loader.OnInitializeMelon();
        void Check(bool pass, string msg)
        {
            if (!pass)
                throw new Exception($"Device {player} {msg}");
        }
        void Mods(string s)
        {
            GUI.Click = s;
            loader.OnGUI();
            Check(GUI.Click == null, "loader tap " + s);
        }
        Mods("Mods");
        Mods("1/2");
        Mods("Load once");
        Mods("Run trusted DLL");
        Mods("Close");
        loader.OnSceneWasLoaded(2, "TestPlay");
        var addon = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "IslandCoop" && string.IsNullOrEmpty(a.Location));
        Check(string.IsNullOrEmpty(addon.Location), "expected the authorized in-memory assembly");
        var entry = addon.GetType("TideEntry", true);
        var session = entry.GetField("state", Static).GetValue(null);
        Check(session != null, "state created by actual plugin entry");
        string lonelyKey = (string)addon.GetType("Island.Game").GetField("Loneliness", Static).GetValue(null);
        string sticks = (string)addon.GetType("Island.Materials").GetMethod("Id", Static).Invoke(null, new object[] { 0 });
        var gm = GameManager.Instance = new GameManager { CurrentDay = player + 2, DayTimePoints = 13 + player };
        GameManager.CurrentPlayerCharacter = new Actor() { UniqueID = "flow-role-" + player, name = "人物" + player };
        var lonely = new InGameStat();
        lonely.StatModel.UniqueID = lonelyKey;
        gm.AllStats.Add(lonely);
        var model = new CardData { UniqueID = sticks };
        UniqueIDScriptable.Registry[sticks] = model;
        if (player == 0)
            GameManager.GiveCard(model, true);
        GameLoad.Instance = new GameLoad();
        GameLoad.Instance.Games[0].FileName = "slot-" + player;
        object Get(string name) => Read(session, name);
        object Board() => Get("Board");
        object[] Players() => Read(Board(), "Members") as object[];
        int Stock() => ((int[])Read(Read(Board(), "Camp"), "Stock"))[0];
        bool Done() => Read(Get("Trade"), "Pending") == null;
        void Update() => Fire(MelonEvents.OnUpdate);
        void Press(string label)
        {
            GUI.Click = label;
            Fire(MelonEvents.OnGUI);
            Check(GUI.Click == null, "coop tap " + (label.Length == 1 ? "keypad" : label) + " " + Get("Message"));
        }
        void Await(string action, Func<bool> condition)
        {
            var watch = Stopwatch.StartNew();
            while (true)
            {
                Update();
                if (condition())
                    return;
                Check(!Directory.EnumerateFiles(root, "error-*").Any(), "other device failed at " + action);
                Check(watch.Elapsed.TotalSeconds < 65, "timeout " + action + " " + Get("Message") + " " + Get("CampMessage"));
                Thread.Sleep(37);
            }
        }
        void Sync(string key)
        {
            Mark(key);
            Await(key, () => All(key));
        }
        Console.WriteLine($"FLOW {player} loaded with user consent through real framework events");
        Press("Co-op");
        Update();
        if (player == 0)
        {
            // Limit this host to loopback and keep the production port for the UI keypad.
            session.GetType().GetMethod("Begin").Invoke(session, new object[] { null, "", IPAddress.Loopback, 41835 });
            Check((bool)Get("Host"), "host failed");
            Press("PIN ");
            // Never include a live PIN or fingerprint in failure messages.
            GUI.Click = (string)Get("Verification");
            Fire(MelonEvents.OnGUI);
            Check(GUI.Click == null, "host fingerprint visible");
            Press("Back to team");
            Mark("host", Get("Code") + "|" + Get("Verification"));
        }
        else
        {
            Await("host", () => File.Exists(PathOf("host", 0)));
            var credentials = File.ReadAllText(PathOf("host", 0)).Split('|');
            Press("Host IP");
            foreach (char c in "127.0.0.1")
                Press(c.ToString());
            Press("Done");
            Press("Room code");
            foreach (char c in credentials[0])
                Press(c.ToString());
            Press("Done");
            Press("Join LAN");
            Await("verify", () => ((string)Get("Verification")).Length > 0);
            Check((string)Get("Verification") == credentials[1], "fingerprint mismatch");
            Press("Same code");
        }
        Await("all peers", () => Players()?.Length == 4 && Get("Trade") != null);
        Check(Players().Select(p => Read(p, "Who")).Distinct().Count() == 4, "character mismatch");
        Press("Bond OFF");
        Press("Apply to save");
        Press("Team ");
        for (int i = 0; i < 6; i++)
            Press("Job ");
        Press("+ ");
        Press("Work schedule");
        Await("all planning", () => Players().All(m => (int)Read(m, "Left") == 4 && Read(m, "Job").ToString() == "Talk"));
        Sync("roles");
        gm.DayTimePoints++;
        Await("together", () => Math.Abs(lonely.CurrentBaseValue - 58.5f) < .001 && (long)Read(Board(), "Confirmed") == 4);
        Console.WriteLine($"FLOW {player} four sessions using the actual overlay job and bond controls");
        Press("Camp");
        Sync("camp");
        if (player == 0)
        {
            Await("inventory", () => ((Array)Get("Loose")).Length > 0);
            Press("Store 1");
            Press("Remove + SAVE?");
        }
        Await("deposit", () => Done() && Stock() == 1);
        Sync("deposited");
        if (player == 1)
        {
            Press("Take 1");
            Press("Receive + SAVE?");
        }
        Await("receipt", () => Done() && Stock() == 0);
        Sync("done");
        Check(GameLoad.Instance.Writes == (player < 2 ? 1 : 0) && GameLoad.Instance.Checkpoints == 0, "automatic save count");
        Check(gm.AllCards.Count == (player == 1 ? 1 : 0), "card ownership");
        Press("Team");
        Press("Leave");
        if ((bool)Get("Active")) Press("Leave anyway");
        Check(!(bool)Get("Active"), "leave");
        Fire(MelonEvents.OnApplicationQuit);
        loader.OnApplicationQuit();
        Check(entry.GetField("state", Static).GetValue(null) == null, "state teardown");
        Console.WriteLine($"FLOW_OK {player}");
    }
}
