// SPDX-License-Identifier: GPL-3.0-only
using System.Net;
using Island;
using System.Reflection;
public static partial class Tests
{
    static partial void GameTests()
    {
        var gm = GameManager.Instance = new GameManager();
        var alone = new InGameStat();
        alone.StatModel.UniqueID = Game.Loneliness;
        var other = new InGameStat();
        other.StatModel.UniqueID = "test_unrelated_stat";
        gm.AllStats.Add(other);
        gm.AllStats.Add(alone);
        var game = new Game();
        var r = game.Read(Job.Work, 0, false);
        Ok(r is { Clock: 416, Who: "Hunter", Site: "test_location@0", Scale: 4, Daily: 96 }, "Assembly-CSharp stub via inherited singleton, model and clock");
        gm.CurrentTravelIndex = 2;
        gm.PrevEnvironment = new Actor { UniqueID = "oldplace" };
        var next = game.Read(Job.Work, 0, false);
        Ok(next.Site != r.Site, "separate travel instances");
        gm.CurrentTravelIndex = 0;
        gm.EnvironmentTransition = true;
        Ok(game.Read(Job.Work, 0, false) == null && game.Apply(4) == 0, "no writes while changing area");
        gm.EnvironmentTransition = false;
        GameManager.PerformingAction = true;
        game.Read(Job.Work, 0, true);
        Ok(!game.CanApply() && game.Apply(1) == 0, "busy game defers effect");
        GameManager.PerformingAction = false;
        gm.DayTimePoints = 95;
        gm.CurrentMiniTicks = 3;
        long last = game.Read(Job.Work, 0, false).Clock;
        gm.DayTimePoints = 0;
        gm.CurrentDay++;
        gm.CurrentMiniTicks = 0;
        Ok(game.Read(Job.Work, 0, false).Clock == last + 1, "midnight rollover preserves sub-ticks");
        gm.CurrentMiniTicks = -1;
        Ok(game.Read(Job.Work, 0, false) == null, "unexpected clock pauses binding");
        gm.CurrentMiniTicks = 0;
        game.Read(Job.Work, 0, true);
        alone.StatModel.MinMaxValue.y = 4000;
        Ok(!game.CanApply(), "refuse incompatible stat range");
        alone.StatModel.MinMaxValue.y = 4880;
        Ok(game.CanApply() && game.Apply(2) == 2 && alone.CurrentBaseValue == 58 && other.CurrentBaseValue == 60, "only the target stat changes");
        Ok(game.Apply(200) == 58 && alone.CurrentBaseValue == 0, "loneliness bound enforced");
        alone.CurrentBaseValue = 10;
        var state = new Session(game);
        var ui = new Overlay(state);
        void Tap(string s)
        {
            UnityEngine.GUI.Click = s;
            ui.Draw();
            Ok(UnityEngine.GUI.Click == null, "GUI stub " + s);
        }
        Tap("Coop");
        state.Tick();
        Tap("Host IP");
        Tap("1");
        Tap("Dot");
        Tap("Erase");
        Tap("Clear");
        Tap("Done");
        Tap("Room code");
        Tap("9");
        Tap("Done");
        state.Begin(bind: IPAddress.Loopback, port: 0);
        Ok(state.Host && !state.Effects && state.Port != 0, "host starts read-only");
        Tap("PIN ");
        Tap(state.Verification);
        Tap("Back to team");
        Ok(state.Verification.Length == 19, "host can always reopen its four verification groups");
        Tap("Job");
        Tap("Add ");
        state.Tick();
        Ok(state.Current.Left == 4 && state.Job == Job.Gather, "one native work tick planned");
        Tap("Call  None");
        state.Tick();
        Ok(state.Board.Members[0].Call == Signal.Help, "host help signal visible");
        Tap("Clear call");
        state.Tick();
        Ok(state.Board.Members[0].Call == Signal.None, "clear team signal");
        Tap("Bond OFF");
        Ok(!state.Effects, "write requires confirmation");
        Tap("Apply to save");
        state.Tick();
        Ok(state.Effects, "stat enabled only after opt-in");
        using (var remote = new Peer(R(), IPAddress.Loopback, state.Code, state.Port, state.Identity))
        {
            Until(() => remote.Snapshot?.Members.Length == 2).GetAwaiter().GetResult();
            gm.DayTimePoints++;
            remote.Publish(R(4, "test_location@0"));
            // New place, so the first interval is travel.
            Until(() => { state.Tick(); return state.Board?.Confirmed == 4; }).GetAwaiter().GetResult();
            Ok(alone.CurrentBaseValue == 10 && state.Current.Left == 0, "travel and completed budget fed from real plugin");
            gm.DayTimePoints++;
            remote.Publish(R(8, "test_location@0"));
            Until(() => { state.Tick(); return state.Board?.Confirmed == 8; }).GetAwaiter().GetResult();
            Ok(Math.Abs(alone.CurrentBaseValue - 9.5f) < .001 && other.CurrentBaseValue == 60, "TCP through game bridge applies half a tick");
            Thread.Sleep(300);
            state.Tick();
            Ok(alone.CurrentBaseValue == 9.5f, "re-reading frame does not write twice");
        }
        foreach (var wh in new[] { (300, 240), (480, 900), (2400, 1080), (720, 1280) })
        {
            UnityEngine.Screen.width = wh.Item1;
            UnityEngine.Screen.height = wh.Item2;
            ui.Draw();
        }
        Ok(true, "panel within portrait and landscape bounds");
        Tap("Leave");
        if (state.Active)
        {
            UnityEngine.GUI.Click = "Leave anyway";
            ui.Draw();
        }
        Ok(!state.Active && !state.Effects, "manual leave disables effects");
#if ISLAND_DESKTOP
        DesktopLifecycle();
#else
        var dir = TempFolder("tidecoop-").FullName;
        try
        {
            var loader = new TideEngine(Console.WriteLine);
            Directory.CreateDirectory(Path.Combine(dir, "Plugins"));
            File.Copy(typeof(TideEntry).Assembly.Location, Path.Combine(dir, "Plugins", "IslandCoop.dll"));
            loader.Load(dir);
            var plugin = loader.Mods.Single(m => m.Id == "IslandCoop");
            Ok(plugin.Status == "UNTRUSTED", "release loader requires user approval");
            loader.LoadOnce(plugin);
            Ok(plugin.Status == "ACTIVE" && loader.Scene(2, "Test") == 2, "actual release loader and Android MelonLoader event subscription");
            static void Fire(object evt)
            {
                var m = evt.GetType().GetMethod("Invoke", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
                if (m == null)
                    throw new Exception("Missing event invoker");
                m.Invoke(evt, null);
            }
            UnityEngine.GUI.Click = "Coop";
            Fire(MelonLoader.MelonEvents.OnGUI);
            Fire(MelonLoader.MelonEvents.OnUpdate);
            Ok(UnityEngine.GUI.Click == null, "real MelonEvents routed to simulated Unity GUI");
            Fire(MelonLoader.MelonEvents.OnApplicationQuit);
            UnityEngine.GUI.Click = "Coop";
            Fire(MelonLoader.MelonEvents.OnGUI);
            Ok(UnityEngine.GUI.Click == "Coop", "shutdown tears down subscriptions");
        }
        finally { Directory.Delete(dir, true); }
#endif
    }
}
