// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Net;
using System.Threading;
using System.Reflection;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
#if !ISLAND_DESKTOP
using MelonLoader;
#endif

/// <summary>
/// Exercise the real framework entry point and cross-platform menu.
/// Unity and the save objects come exclusively from this project's fixtures.
/// </summary>
internal static class GameFlow
{
    static readonly BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    static object Read(object o, string k) => o?.GetType().GetProperty(k, Instance)?.GetValue(o);
    static void Fire(object evt) =>
        evt.GetType().GetMethod("Invoke", Instance, null, Type.EmptyTypes, null).Invoke(evt, null);
    public static void Run(string root, int player, bool original)
    {
        try
        {
            Play(root, player, original);
        }
        catch (Exception e)
        {
            File.WriteAllText(Path.Combine(root, "error-" + player), "stop");
            Console.WriteLine(e);
            Environment.ExitCode = 1;
        }
    }
    static void Play(string root, int player, bool original)
    {
        using var scene = original ? new MenuScene() : null;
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
        void Check(bool pass, string msg)
        {
            if (!pass)
                throw new Exception($"Device {player} {msg}");
        }
#if ISLAND_DESKTOP
        using var app = new Tests.DesktopGame(dir);
        var session = app.State;
        string lonelyKey = Island.Game.Loneliness;
        string sticks = Island.Materials.Id(0);
#else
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
        void Mods(string s)
        {
            if (original)
            {
                MenuScene.Press(loader.OnGUI, s);
                return;
            }
            GUI.Click = s;
            loader.OnGUI();
            Check(GUI.Click == null, "loader tap " + s);
        }
        Mods("Mods");
        Mods("1 of 2");
        Mods("Load once");
        Mods("Run trusted DLL");
        Mods("Close");
        loader.OnSceneWasLoaded(2, "TestPlay");
        var addon = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "IslandCoop" && string.IsNullOrEmpty(a.Location));
        Check(string.IsNullOrEmpty(addon.Location), "expected the authorized in-memory assembly");
        const BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        var entry = addon.GetType("TideEntry", true);
        var session = entry.GetField("state", Static).GetValue(null);
        Check(session != null, "state created by actual plugin entry");
        string lonelyKey = (string)addon.GetType("Island.Game").GetField("Loneliness", Static).GetValue(null);
        string sticks = (string)addon.GetType("Island.Materials").GetMethod("Id", Static).Invoke(null, new object[] { 0 });
#endif
        var gm = GameManager.Instance = new GameManager { CurrentDay = player + 2, DayTimePoints = 13 + player };
        string[] roles = { "Hunter", "Farmer", "Tourist", "Mermaid" };
        GameManager.CurrentPlayerCharacter = new Actor
        {
            UniqueID = "flow-role-" + player, name = roles[player],
            CharacterName = new LocalizedString { DefaultText = "人物" + player }
        };
        var lonely = new InGameStat();
        lonely.StatModel.UniqueID = lonelyKey;
        gm.AllStats.Add(lonely);
        var model = new CardData { UniqueID = sticks };
        UniqueIDScriptable.Registry[sticks] = model;
        var extra = new CardData { UniqueID = "a110ca7e9e924448bf6600000000000e", name = "Test reed" };
        UniqueIDScriptable.Registry[extra.UniqueID] = extra;
        gm.BlueprintModelCards.Add(new CardData
        {
            UniqueID = "fdeeee00000040108000000000000000", name = "Test raft", CardType = "Blueprint",
            BlueprintStages = new[] { new BlueprintStage { RequiredElements = new[]
                { new BlueprintElement { RequiredCard = extra, RequiredQuantity = 3 } } } }
        });
        if (player == 0)
        {
            GameManager.GiveCard(model, true);
            GameManager.GiveCard(extra, true);
        }
        GameLoad.Instance = new GameLoad();
        GameLoad.Instance.Games[0].FileName = "slot-" + player;
        object Get(string name) => Read(session, name);
        object Board() => Get("Board");
        object[] Players() => Read(Board(), "Members") as object[];
        int Stock() => ((int[])Read(Read(Board(), "Camp"), "Stock"))[0];
        bool Done() => Read(Get("Trade"), "Pending") == null;
#if ISLAND_DESKTOP
        void Update() => app.Call("Update");
        void Press(string label)
        {
            if (original) MenuScene.Press(Draw, label);
            else app.Draw(label);
        }
        void Draw() => app.Call("OnGUI");
#else
        void Draw() => Fire(MelonEvents.OnGUI);
        void Update() => Fire(MelonEvents.OnUpdate);
        void Press(string label)
        {
            if (original)
            {
                MenuScene.Press(Draw, label);
                return;
            }
            GUI.Click = label;
            Draw();
            Check(GUI.Click == null, "coop tap " + (label.Length == 1 ? "keypad" : label) + " " + Get("Message"));
        }
#endif
        void Await(string action, Func<bool> condition)
        {
            var watch = Stopwatch.StartNew();
            int limit = Tests.TestWait(65, action is "host" or "verify" or "all peers");
            while (true)
            {
                Update();
                if (condition())
                    return;
                Check(!Directory.EnumerateFiles(root, "error-*").Any(), "other device failed at " + action);
                Check(watch.Elapsed.TotalSeconds < limit, "timeout " + action + " " + Get("Message") + " " + Get("CampMessage"));
                Thread.Sleep(37);
            }
        }
        void Sync(string key)
        {
            Mark(key);
            Await(key, () => All(key));
        }
        Console.WriteLine($"FLOW {player} loaded through the framework entry point");
        Press("Coop");
        Update();
        if (player == 0)
        {
            // Limit this host to loopback and keep the production port for the UI keypad.
            session.GetType().GetMethod("Begin").Invoke(session, new object[] { null, "", IPAddress.Loopback, 41835 });
            Check((bool)Get("Host"), "host failed");
            Press("PIN ");
            // Never include a live PIN or fingerprint in failure messages.
            string proof = (string)Get("Verification");
            if (original)
            {
                Draw();
                Check(MenuScene.Labels.Any(t => t.text == proof) && MenuScene.Find(proof) == null,
                    "read only host fingerprint visible");
            }
            else
            {
                GUI.Click = proof;
                Draw();
                Check(GUI.Click == null, "host fingerprint visible");
            }
            Press("Back to team");
            Mark("host", Get("Code") + "|" + Get("Verification"));
        }
        else
        {
            Await("host", () => File.Exists(PathOf("host", 0)));
            var credentials = File.ReadAllText(PathOf("host", 0)).Split('|');
            Press("Host IP");
            foreach (char c in "127.0.0.1")
                Press(c == '.' ? "Dot" : c.ToString());
            Press("Done");
            Press("Room code");
            foreach (char c in credentials[0])
                Press(c == '.' ? "Dot" : c.ToString());
            Press("Done");
            Press("Join LAN");
            Await("verify", () => ((string)Get("Verification")).Length > 0);
            Check((string)Get("Verification") == credentials[1], "fingerprint mismatch");
            Press("Same code");
        }
        Await("all peers", () => Players()?.Length == 4 && Get("Trade") != null);
        Check(Players().Select(p => Read(p, "Who")).Distinct().Count() == 4, "character mismatch");
        Check(Players().Select(p => Read(Read(p, "Role"), "Kind").ToString()).OrderBy(x => x)
            .SequenceEqual(roles.OrderBy(x => x)), "all four role summaries");
        if (player == 0)
        {
            Press("Camp");
            Press("Island guide");
            Press("Blueprints");
            Await("handbook", () => Read(Get("Book"), "Done") is true);
            Press("Test raft");
            Press("Related");
            Await("recipe", () => Read(Get("Book"), "Done") is true);
            Press("Test reed");
            Press("Need");
            Press("Close guide");
            Press("Team");
        }
        object Goal() => Read(Players().Single(p => (int)Read(p, "Slot") == 1), "Target");
        Await("goal", () => Goal() != null);
        Check((string)Read(Goal(), "Card") == extra.UniqueID && (int)Read(Goal(), "Count") == 3, "recipe identifier and quantity");
        if (player == 1)
        {
            Press("Seat 1 ");
            Press("I can help");
            Press("Close guide");
        }
        Await("claim", () => Players().Any(p => Read(p, "Helping") != null && Read(p, "Helping").Equals(Read(Goal(), "Token"))));
        Sync("accepted");
        if (player == 0)
        {
            Press("Seat 1 ");
            Press("Withdraw");
            Press("Close guide");
        }
        Await("clear task", () => Goal() == null && Players().All(p => Read(p, "Helping") == null));
        Sync("withdrawn");
        Console.WriteLine($"FLOW {player} four presets, shared blueprint ingredients and task acknowledgement");
        Press("Bond OFF");
        Press("Apply to save");
        Press("Team ");
        for (int i = 0; i < 6; i++)
            Press("Job ");
        Press("Add ");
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
            Press("Remove and save");
        }
        Await("deposit", () => Done() && Stock() == 1);
        Sync("deposited");
        if (player == 1)
        {
            Press("Take 1");
            Press("Receive and save");
        }
        Await("receipt", () => Done() && Stock() == 0);
        Sync("regular");
        Press("More stock");
        object MoreStock() => Read(Read(Board(), "Camp"), "More");
        int ExtraRows() => MoreStock() == null ? -1 : ((Array)Read(MoreStock(), "Rows")).Length;
        Await("stock page", () => ExtraRows() == 0);
        Sync("opened");
        if (player == 0)
        {
            Await("extra inventory", () => ((Array)Get("OtherLoose")).Length > 0);
            Press("Test reed");
            Press("Store and save");
        }
        Await("extra deposit", () => Done() && ExtraRows() == 1);
        Sync("shared");
        if (player == 1)
        {
            Press("Chest");
            Press("Test reed");
            Press("Receive and save");
        }
        Await("extra receipt", () => Done() && ExtraRows() == 0);
        Sync("done");
        Check(GameLoad.Instance.Writes == (player < 2 ? 2 : 0) && GameLoad.Instance.Checkpoints == 0, "automatic save count");
        Check(gm.AllCards.Count == (player == 1 ? 2 : 0), "card ownership");
        Check(player != 1 || gm.AllCards.Any(c => c.CardModel.UniqueID == extra.UniqueID), "extended supply delivered");
        Console.WriteLine($"FLOW {player} original and additional card transfers saved exactly once");
        Press("Team");
        Press("Leave");
        if ((bool)Get("Active")) Press("Leave anyway");
        Check(!(bool)Get("Active"), "leave");
#if ISLAND_DESKTOP
        app.Call("OnApplicationQuit");
        Check(app.State == null, "desktop state teardown");
#else
        Fire(MelonEvents.OnApplicationQuit);
        loader.OnApplicationQuit();
        Check(entry.GetField("state", Static).GetValue(null) == null, "state teardown");
#endif
        if (original)
            Check(scene.Invocations == 0 && !MenuScene.Visible.Any(), "game settings untouched and canvas teardown");
        Console.WriteLine(original ? $"FLOW_OK {player}" : $"FALLBACK_OK {player}");
    }
}
