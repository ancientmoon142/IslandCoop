// SPDX-License-Identifier: GPL-3.0-only
using Island;
using System.Net;

public static partial class Tests
{
    static async Task LeaveGuardCases()
    {
        var camp = new Camp();
        var host = Guid.NewGuid();
        var guest = Guid.NewGuid();
        var room = new Room(host, R(), 0, camp);
        room.Step(guest, R(), 1);
        Ok(room.RequestLeave(LeaveRisk.None) == LeaveRisk.Team, "host is warned before closing an occupied room");
        var order = new Order(Guid.NewGuid(), camp.World, "Beach", "player", 0, Direction.Store, Phase.Reserve);
        var held = room.Step(guest, R() with { Move = order }, 2);
        Ok(held.Camp.Receipt.State == Result.Held && room.RequestLeave(LeaveRisk.Team) == LeaveRisk.Transfer,
            "a new order arriving during room confirmation requires an updated warning");
        room.Leave(guest);
        Ok(room.RequestLeave(LeaveRisk.None) == LeaveRisk.Transfer,
            "pending order is visible to host after guest loss");
        Ok(room.RequestLeave(LeaveRisk.Transfer) == LeaveRisk.None, "explicit unfinished transfer exit allowed");
        Throws(() => room.Step(guest, R(), 3), "no transfer admitted after confirmed shutdown");

        string folder = Directory.CreateTempSubdirectory("islandcoop-guard-").FullName;
        var gm = GameManager.Instance = new GameManager();
        GameLoad.Instance = new GameLoad();
        var s = new Session(new Game(), folder) { Visible = true };
        var ui = new Overlay(s);
        void Press(string label)
        {
            UnityEngine.GUI.Click = label;
            ui.Draw();
            if (UnityEngine.GUI.Click != null)
                throw new Exception("Missing exit option " + label);
        }
        try
        {
            GameManager.GiveCard(new CardData { UniqueID = Materials.Id(0) }, true);
            s.Begin(bind: IPAddress.Loopback, port: 0);
            s.Tick();
            s.Transfer(Direction.Store, 0);
            var token = s.Trade.Pending.Order.Token;
            Press("Leave");
            Press("A transfer");
            Press("Stay");
            Ok(s.Active && s.Trade.Pending.Order.Token == token, "cancel exit preserves live transfer");
            Press("Leave");
            Press("Hide Co-op");
            Press("Co-op");
            Press("Leave");
            Ok(s.Active, "hiding the panel clears pending exit consent");
            Press("Leave anyway");
            Ok(!s.Active && Directory.GetFiles(folder, "order-*.json", SearchOption.AllDirectories).Length == 1,
                "intentional exit preserves pending journal");
            s.Begin(bind: IPAddress.Loopback, port: 0);
            await Until(() => { s.Tick(); return s.Trade != null && s.Trade.Pending == null; });
            Ok(gm.AllCards.Count == 1 && GameLoad.Instance.Writes == 0 && s.Board.Camp.Stock[0] == 0,
                "reopening cancels a never-applied order without changing game or inventory");
            Press("Leave");
            Ok(!s.Active, "solo room without transfers can close normally");
        }
        finally
        {
            s.Close("done");
            Directory.Delete(folder, true);
            GameManager.Instance = new GameManager();
            GameLoad.Instance = new GameLoad();
        }
    }
}
