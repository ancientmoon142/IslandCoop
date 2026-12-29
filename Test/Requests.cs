// SPDX-License-Identifier: GPL-3.0-only
using Island;
using System.Net;
public static partial class Tests
{
    static async Task SupplyCases()
    {
        string folder = Directory.CreateTempSubdirectory("island-needs-").FullName;
        var s = new Session(new Game(), folder);
        try
        {
            var gm = GameManager.Instance = new GameManager();
            var save = GameLoad.Instance = new GameLoad();
            var stone = new CardData { UniqueID = Materials.Id(1), name = "Stone" };
            UniqueIDScriptable.Registry[stone.UniqueID] = stone;
            GameManager.GiveCard(stone, true);
            s.Begin(bind: IPAddress.Loopback, port: 0);
            s.Tick();
            var ui = new Overlay(s);
            void Hit(string name)
            {
                UnityEngine.GUI.Click = name;
                ui.Draw();
                if (UnityEngine.GUI.Click != null)
                    throw new Exception("no button " + name);
            }
            var ask = R(0, s.Current.Site) with
            {
                Need = new SupplyNeed(1, 2)
            };
            using var other = new Peer(ask, IPAddress.Loopback, s.Code, s.Port, s.Identity);
            await Until(() => { s.Tick(); return s.Board.Members.Length == 2; });
            Ok(s.Board.Members[1].Need is { Item: 1, Count: 2 } && gm.Calls == 1 && save.Writes == 0, "material requests are visible but do not move cards");
            Hit("Co-op");
            Hit("#2");
            Hit("Beach   /   Stone");
            Ok(s.CampOpen && s.Trade.Pending == null, "tap nearby member to inspect requested material");
            Hit("Need 0 +");
            s.Tick();
            Hit("Need 1 +");
            s.Tick();
            await Until(() => { s.Tick(); return other.Snapshot?.Members[0].Need?.Count == 2; });
            Ok(s.Need == new SupplyNeed(1, 2) && save.Writes == 0, "request quantity replicated over TCP");
            Hit("Need -");
            s.Tick();
            Hit("Store 1");
            Hit("Remove + SAVE?");
            await Until(() => { s.Tick(); return s.Trade.Pending == null && s.Board.Camp.Stock[1] == 1; });
            Ok(s.Need?.Count == 1, "deposit does not satisfy your own request");
            Hit("Take 1");
            Hit("Receive + SAVE?");
            await Until(() => { s.Tick(); return s.Trade.Pending == null && s.Board.Camp.Stock[1] == 0; });
            Ok(s.Need == null && save.Writes == 2 && s.Game.Inventory().Single().Item == 1, "confirmed receipt clears matching request exactly once");
            s.AskFor(0, 1);
            s.AskFor(2, 1);
            Ok(s.Need == new SupplyNeed(2, 1), "one request per person");
            gm.CurrentEnvironment = new Actor { UniqueID = "new_site", name = "Cliff" };
            s.Tick();
            Ok(s.Need == null, "change of location clears previous request");
            Hit("Team");
            Hit("#2");
            Ok(!s.CampOpen, "remote request cannot open an unrelated location");
            Throws(() => Room.Check(R() with { Need = new(0, 0) }), "zero request rejected");
            Throws(() => Room.Check(R() with { Need = new(Materials.Count, 1) }), "unknown request item rejected");
            var v = s.Board;
            var bad = v.Members.Select(m => m with { Need = new(0, 100) }).ToArray();
            Throws(() => Wire.Validate(v with { Members = bad }), "invalid request count on returned board rejected");
        }
        finally
        {
            s.Close("Test ended");
            Directory.Delete(folder, true);
            GameManager.Instance = new GameManager();
            GameLoad.Instance = new GameLoad();
        }
    }
}
