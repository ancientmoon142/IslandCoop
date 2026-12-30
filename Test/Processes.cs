// SPDX-License-Identifier: GPL-3.0-only
using Island;
using System.Net;
using System.Diagnostics;
public static partial class Tests
{
    // Emulated four-process cold starts can exceed a minute. Only a test
    // harness can opt in and only during setup. Plugin timeouts are unchanged.
    internal static int TestWait(int normal, bool startup) =>
        startup && Environment.GetEnvironmentVariable("COOP_EMULATED_START") == "1" ? 120 : normal;

    // Each worker runs the shipping session in its own process and private data folder.
    // The files coordinate test barriers only. All game state goes over the real TCP socket.
    static void FourPlayer(string folder, int player)
    {
        string Flag(string id) => Path.Combine(folder, id);
        void Mark(string name, string text = "ok")
        {
            string file = Flag(name + "-" + player);
            File.WriteAllText(file + ".partial", text);
            File.Move(file + ".partial", file);
        }
        bool All(string name) => Enumerable.Range(0, 4).All(i => File.Exists(Flag(name + "-" + i)));
        var gm = GameManager.Instance = new GameManager { CurrentDay = player + 1, DayTimePoints = 12 + player };
        var actor = GameManager.CurrentPlayerCharacter = player is 0 or 3
            ? Custom("Survivor" + player, "build-" + player)
            : Presets()[player];
        actor.CharacterName = Title("Survivor" + player);
        var alone = new InGameStat();
        alone.StatModel.UniqueID = Game.Loneliness;
        gm.AllStats.Add(alone);
        var item = new CardData { UniqueID = Materials.Id(0) };
        UniqueIDScriptable.Registry[item.UniqueID] = item;
        if (player == 0)
            GameManager.GiveCard(item, true);
        GameLoad.Instance = new GameLoad();
        GameLoad.Instance.Games[0].FileName = "private-file-" + player;
        GameLoad.Instance.Games[0].MainData.CurrentCharacter = actor.UniqueID;
        GameLoad.Instance.Games[0].MainData.CharacterData = PlayerCharacterSaveData.From(actor);
        string saves = Environment.GetEnvironmentVariable("COOP_TEST_SAVES") ?? folder;
        var s = new Session(new Game(), Path.Combine(saves, "saves-" + player));
        int original = gm.DayTimePoints;
        void Check(bool yes, string expected)
        {
            if (!yes)
                throw new InvalidOperationException($"P{player} {expected} ({s.Message}, {s.CampMessage}, {s.Trade?.Status})");
        }
        void Pump(string stage, Func<bool> ready, bool hasSession = true)
        {
            var timer = Stopwatch.StartNew();
            int limit = TestWait(40, stage is "listen" or "room verification" or "four connected");
            while (true)
            {
                if (hasSession)
                {
                    s.Tick();
                    Check(s.Active, "session running at " + stage);
                }
                if (ready())
                    return;
                Check(timer.Elapsed.TotalSeconds < limit, "timeout at " + stage);
                if (Directory.EnumerateFiles(folder, "error-*").Any())
                    throw new InvalidOperationException("peer failure at " + stage);
                Thread.Sleep(35);
            }
        }
        void Barrier(string stage)
        {
            Mark(stage);
            Pump(stage, () => All(stage));
        }
        try
        {
            if (player == 0)
            {
                s.Begin(bind: IPAddress.Loopback, port: 0);
                Check(s.Host, "host start");
                Mark("endpoint", s.Port + " " + s.Code + " " + s.Verification.Replace(" ", ""));
            }
            else
            {
                Pump("listen", () => File.Exists(Flag("endpoint-0")), false);
                var dest = File.ReadAllText(Flag("endpoint-0")).Split(' ');
                s.Begin(IPAddress.Loopback, dest[1], port: int.Parse(dest[0]));
                Pump("room verification", () => s.Verification.Length > 0);
                Check(s.Board == null && s.Verification.Replace(" ", "") == dest[2] && s.ConfirmHost(s.Verification), "manual host verification");
            }
            Pump("four connected", () => s.Board?.Members.Length == 4 && s.Trade != null);
            Check(s.Board.Members.Select(m => m.Who).Distinct().Count() == 4, "four distinct characters");
            Check(s.Board.Members.Count(m => m.Role?.Kind == Survivor.Custom) == 2 &&
                s.Board.Members.Any(m => m.Role?.Kind == Survivor.Farmer) &&
                s.Board.Members.Any(m => m.Role?.Kind == Survivor.Tourist), "mixed presets and custom players");
            Check(s.Board.Confirmed == 0 && s.Board.Frontier == 0 && !s.Effects, "relative clock and opt-in");
            if (player == 1)
                s.AskFor(0, 1);
            s.ToggleEffects();
            s.Plan(Job.Talk, 1);
            Pump("talk plans", () => s.Board.Members.Length == 4 && s.Board.Members.All(m => m.Job == Job.Talk && m.Left == 4) &&
                s.Board.Members.Any(m => m.Who == "Survivor1" && m.Need is { Item: 0, Count: 1 }));
            Barrier("planned");
            gm.DayTimePoints += player == 0 ? 2 : 1;
            Pump("asymmetric budgets", () => s.Board.Confirmed == 4 && s.Board.Frontier == 8 && s.Applied >= 1.49f);
            Check(s.Gap == (player == 0 ? 0 : 4) && alone.CurrentBaseValue == 58.5f, "first interval and conversation cap");
            Barrier("split");
            if (player != 0)
            {
                s.CampOpen = true;
                Pump("rest ready", () => s.RestUnits == 4);
                s.CatchUp();
            }
            Pump("parallel finish", () => s.Board.Confirmed == 8 && s.Applied >= 2.49f);
            Check(gm.DayTimePoints == original + 2 && alone.CurrentBaseValue == 57.5f && s.Gap == 0, "rest and four-way companionship");
            Barrier("together");
            if (player == 0)
            {
                s.Transfer(Direction.Store, 0);
                Check(s.Trade.Pending != null, "store requested");
            }
            Pump("single deposit", () => s.Board.Camp.Stock[0] == 1 && s.Trade.Pending == null);
            Barrier("stocked");
            if (player == 1 || player == 2)
            {
                s.Transfer(Direction.Take, 0);
                // The winner can already have published its reservation when the other phone taps.
                Check(s.Trade.Pending != null || s.CampMessage == "No item in camp", "take request");
            }
            Pump("finish transfers", () => s.Board.Camp.Stock[0] == 0 && s.Trade.Pending == null);
            Barrier("finished");
            int cards = s.Game.Inventory().Sum(b => b.Count), writes = GameLoad.Instance.Writes;
            Check(gm.CurrentDay == player + 1 && GameManager.CurrentPlayerCharacter == actor, "save ownership");
            Check(player == 0 ? cards == 0 && writes == 1 : player == 3 ? cards == 0 && writes == 0 : cards <= 1 && writes == cards, "local autosaves");
            if (player == 1)
                Check((s.Need?.Count ?? 0) == 1 - cards, "requested material follows delivered quantity");
            Check(GameLoad.Instance.Checkpoints == 0, "no checkpoint changes");
            Mark("result", s.Board.Slot + " " + cards + " " + writes + " " + s.Board.Camp.Id.ToString("N"));
            Pump("all results", () => All("result"));
            if (player == 0)
            {
                var results = Enumerable.Range(0, 4).Select(i => File.ReadAllText(Flag("result-" + i)).Split(' ')).ToArray();
                Check(results.Select(x => x[0]).Distinct().Count() == 4, "distinct seats");
                Check(results.Select(x => x[3]).Distinct().Count() == 1, "one camp");
                Check(results.Sum(x => int.Parse(x[1])) == 1 && results.Sum(x => int.Parse(x[2])) == 2, "one item and exactly two saves");
                Console.WriteLine("PASS encrypted TLS sessions verified by all guests before sending their PIN");
                Console.WriteLine("PASS 4 private processes with different characters, saves and start times");
                Console.WriteLine("PASS two custom survivors with two presets in one room");
                Console.WriteLine("PASS 4 real session clocks, simultaneous plans, limited talk and native Rest doubles");
                Console.WriteLine("PASS specific material request delivered to all four sessions");
                Console.WriteLine("PASS 1 host deposit and 2 competing guest requests yield 1 item and 2 saves");
            }
            Console.WriteLine("PLAYER_OK " + player);
        }
        catch
        {
            Mark("error");
            throw;
        }
        finally { s.Close("Test complete"); }
    }
}
