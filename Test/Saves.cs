// SPDX-License-Identifier: GPL-3.0-only
using Island;
using System.Net;
using System.Text;
public static partial class Tests
{
    static void SaveCases()
    {
        var temp = TempFolder("csti-save-cases-").FullName;
        try
        {
            var save = GameLoad.Instance = new GameLoad();
            var gm = GameManager.Instance = new GameManager();
            var game = new Game();
            var model = new CardData { UniqueID = Materials.Id(0) };
            UniqueIDScriptable.Registry[model.UniqueID] = model;
            GameManager.GiveCard(model, true);
            Reading Read() => game.Read(Job.Work, 0, false);
            var r = Read();
            string key = game.SaveKey;
            Ok(game.CanSave && game.Slot == 0 && key.Length == 64, "first original save slot identified");
            using var frame = new MemoryStream();
            Wire.Write(frame, r, default).GetAwaiter().GetResult();
            string packet = Encoding.UTF8.GetString(frame.ToArray());
            Ok(!packet.Contains("first-test-slot") && !packet.Contains(key), "save identity never shared on wire");
            var room = new Session(game, temp);
            room.Begin(bind: IPAddress.Loopback, port: 0);
            room.Tick();
            var first = room.Board.Camp.Id;
            save.CurrentGameDataIndex = 1;
            room.Plan(Job.Gather, 2);
            room.Tick();
            Ok(!room.Active && room.Message.Contains("Save slot"), "slot switch ends session even with same character");
            room.Begin(bind: IPAddress.Loopback, port: 0);
            room.Tick();
            var second = room.Board.Camp.Id;
            Ok(second != first && game.SaveKey != key, "distinct saves get distinct persistent camps");
            room.Close("done");
            save.CurrentGameDataIndex = 0;
            room.Begin(bind: IPAddress.Loopback, port: 0);
            room.Tick();
            Ok(first == room.Board.Camp.Id, "original camp reopens on original slot");
            room.Close("done");
            save.Games[0].FileName = "replacement";
            Read();
            Ok(key != game.SaveKey, "replacement save identity changes");
            save.Games[0].FileName = "first-test-slot";
            Read();
            save.CurrentGameDataIndex = -1;
            room.Begin(bind: IPAddress.Loopback, port: 0);
            room.Tick();
            Ok(room.Active && room.Board.Camp == null && room.Trade == null, "unidentified save supports non-writing group play");
            room.Close("done");
            save.CurrentGameDataIndex = 0;
            r = Read();
            var service = new Camp(Path.Combine(temp, "vault.json"));
            var transfer = new Exchange(temp, service.World);
            CampView Request() => service.Read(r with
            {
                Move = transfer.Outgoing(r)
            }, 0);
            transfer.Start(game, r, Request(), Direction.Store, 0, 0);
            Ok(save.Writes == 0, "no game save on order setup");
            var held = Request();
            transfer.Poll(game, r, held, 5);
            Ok(save.Writes == 0 && service.Read(r, 0).Stock[0] == 0, "no warehouse credit before original game change and save");
            save.Fail = true;
            transfer.Poll(game, r, held, 10);
            Ok(save.Writes == 1 && transfer.Review && transfer.Outgoing(r) == null && Request().Stock[0] == 0, "failed AutoSaveGame never credits the warehouse");
            Throws(() => transfer.Resolve(game, r, false), "cannot refund a removed item");
            save.Fail = false;
            save.Stale = true;
            Throws(() => transfer.Resolve(game, r, true), "stale main save rejected");
            save.Stale = false;
            save.CurrentGameDataIndex = 1;
            var other = Read();
            Throws(() => transfer.Resolve(game, other, true), "review refuses different slot");
            save.CurrentGameDataIndex = 0;
            r = Read();
            int calls = gm.Calls;
            transfer.Resolve(game, r, true);
            Ok(save.Writes == 3 && save.Checkpoints == 0 && gm.Calls == calls, "manual retry saves without second native move or checkpoint");
            var done = Request();
            transfer.Poll(game, r, done, 20);
            Ok(done.Stock[0] == 1 && transfer.Pending == null, "host commits after successful save");
            gm.DayTimePoints--;
            r = Read();
            transfer = new Exchange(temp, service.World);
            Throws(() => transfer.Start(game, r, Request(), Direction.Take, 0, 30), "rollback older than last local transfer rejected");
            gm.DayTimePoints++;
            r = Read();
            var board = save.Games[0].MainData;
            board.CurrentCardsData.Add(new CardSaveData { CardID = model.UniqueID, SlotInformation = new SlotInfo() });
            Throws(() => transfer.Start(game, r, Request(), Direction.Take, 0, 34), "restored old cards at same clock rejected");
            board.CurrentCardsData.Clear();
            board.CurrentCharacter = "test_2";
            Throws(() => transfer.Start(game, r, Request(), Direction.Take, 0, 35), "mismatching character in saved snapshot rejected");
            board.CurrentCharacter = r.Character;
            board.CurrentTravelIndex = 5;
            Throws(() => transfer.Start(game, r, Request(), Direction.Take, 0, 36), "mismatching travel branch in snapshot rejected");
            board.CurrentTravelIndex = 0;
            transfer.Start(game, r, Request(), Direction.Take, 0, 40);
            held = Request();
            save.Fail = true;
            transfer.Poll(game, r, held, 45);
            transfer.Poll(game, r, held, 50);
            Ok(transfer.Review && game.Inventory().Single().Count == 1 && Request().Stock[0] == 0, "failed recipient save stays reserved");
            transfer = new Exchange(temp, service.World);
            Throws(() => transfer.Resolve(game, r, false), "cannot refund a delivered item");
            save.Fail = false;
            save.LostCards = true;
            Throws(() => transfer.Resolve(game, r, true), "positive save response without the received card rejected");
            save.LostCards = false;
            transfer.Resolve(game, r, true);
            transfer = new Exchange(temp, service.World);
            var saved = save.Games[0].MainData;
            var before = saved.CurrentCardsData;
            saved.CurrentCardsData = new();
            transfer.Poll(game, r, Request(), 61);
            Ok(transfer.Outgoing(r) == null && transfer.Pending != null, "recovered commit blocked if same-clock save lost item");
            saved.CurrentCardsData = before;
            transfer.Poll(game, r, Request(), 65);
            var commit = Request();
            transfer.Poll(game, r, commit, 70);
            Ok(transfer.Pending == null && game.Inventory().Single().Count == 1 && commit.Stock[0] == 0, "verified receive settles once after save retry");
            gm.CurrentGameState = GameStates.PLAYINGCARD;
            r = Read();
            Throws(() => transfer.Start(game, r, Request(), Direction.Store, 0, 80), "busy game blocks stock changes");
        }
        finally
        {
            GameLoad.Instance = new GameLoad();
            GameManager.Instance = new GameManager();
            Directory.Delete(temp, true);
        }
    }
}
