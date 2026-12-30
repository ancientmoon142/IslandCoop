// SPDX-License-Identifier: GPL-3.0-only
using System.Net;
using Island;

public static partial class Tests
{
    static async Task MoreCases()
    {
        ResetContent();
        string root = TempFolder("coop-more-").FullName;
        string id = Guid.NewGuid().ToString("N");
        string other = Guid.NewGuid().ToString("N");
        var game = new Game();
        var session = new Session(game, root);
        try
        {
            var gm = GameManager.Instance;
            var save = GameLoad.Instance;
            var model = new CardData { UniqueID = id, CardName = Title("Shell") };
            var second = new CardData { UniqueID = other, CardName = Title("Shell") };
            UniqueIDScriptable.Registry[id] = model;
            UniqueIDScriptable.Registry[other] = second;
            GameManager.GiveCard(model, true);
            GameManager.GiveCard(second, true);
            game.Read(Job.Work, 0, false);
            Ok(game.Inventory().Length == 0 && game.Inventory(true).Length == 2 &&
                game.Inventory(true).Select(entry => entry.Extra).Distinct().Count() == 2, "unlisted stackable items use IDs even with identical titles");
            GameManager.GiveCard(new CardData { UniqueID = id, IsWeapon = true }, true);
            Ok(game.Inventory(true).Single(b => b.Extra == id).Count == 1, "a second model with the same ID must pass the full eligibility check");
            gm.AllCards.RemoveAt(2);
            var card = gm.AllCards[0];
            foreach (var flag in new[] { "UniqueOnBoard", "HasInventory", "IsEquipment", "CanContainLiquid", "IsTravelCard",
                "HasOnDestroyDrops", "CannotBeTrashed", "IsTravellingCard", "IsWeapon", "IsArmor", "IsAmmo", "IsCover",
                "HasPassiveEffects", "HasRemoteEffects", "CanCook" })
            {
                var field = typeof(CardData).GetField(flag);
                field.SetValue(model, true);
                Ok(game.Inventory(true).Single().Extra == other, "extra stock excludes " + flag);
                Throws(() => game.Inspect(-1, Direction.Take, id), "unfit recipient rejects " + flag);
                field.SetValue(model, false);
            }
            foreach (var state in new[] { model.UsageDurability, model.FuelCapacity, model.SpoilageTime, model.Progress,
                model.SpecialDurability1, model.SpecialDurability2, model.SpecialDurability3, model.SpecialDurability4 })
            {
                state.Active = true;
                if (game.Inventory(true).Any(b => b.Extra == id)) throw new Exception("unfiltered durability");
                state.Active = false;
            }
            Ok(true, "all eight state slots prevent flattening a card into a count");
            model.CanPile = false;
            Throws(() => game.Inspect(-1, Direction.Store, id), "nonstackable item is not transferable");
            model.CanPile = true;
            model.CardType = "Base";
            Throws(() => game.Inspect(-1, Direction.Take, id), "additional list cannot grant buildings");
            model.CardType = "Item";
            card.CustomName = "Mine";
            Throws(() => game.Inspect(-1, Direction.Store, id), "customized items protected");
            card.CustomName = "";
            card.HasExternalPassiveEffects = true;
            Throws(() => game.Inspect(-1, Direction.Store, id), "active extra effects protected");
            card.HasExternalPassiveEffects = false;
            UniqueIDScriptable.Registry.Remove(id);
            Throws(() => game.Inspect(-1, Direction.Store, id), "unresolvable item cannot begin transfer");
            UniqueIDScriptable.Registry[id] = model;
            gm.AllCards.RemoveAt(1);
            session.Begin(bind: IPAddress.Loopback, port: 0);
            session.Tick();
            var ui = new Overlay(session);
            void Click(string label)
            {
                UnityEngine.GUI.Click = label;
                ui.Draw();
                if (UnityEngine.GUI.Click != null) throw new Exception("Supply button missing: " + label);
            }
            async Task Pump(Func<bool> done) => await Until(() => { session.Tick(); return done(); });
            Click("Coop");
            Click("Camp");
            Click("More stock");
            await Pump(() => session.OtherLoose.Length == 1 && session.Board.Camp.More != null);
            Click("Shell");
            Ok(save.Writes == 0 && session.Trade.Pending == null, "additional store requires two clicks");
            Click("Store and save");
            await Pump(() => session.Trade.Pending == null && session.Board.Camp.More.Rows.Length == 1);
            Ok(save.Writes == 1 && !gm.AllCards.Any() && session.Board.Camp.More.Rows.Single().Card == id,
                "one extra card removed, saved and credited");
            session.Close("end");
            session.Begin(bind: IPAddress.Loopback, port: 0);
            session.Tick();
            Click("Camp");
            Click("More stock");
            Click("Chest");
            await Pump(() => session.Board.Camp.More?.Rows.Length == 1);
            Ok(session.Post(Intent.Need, Topic.Ingredient, "Shell", 2, id), "request a recipe ingredient by its full ID");
            Guid target = session.Target.Token;
            Click("Shell");
            Click("Receive and save");
            await Pump(() => session.Trade.Pending == null && session.Board.Camp.More.Rows.Length == 0);
            Ok(gm.AllCards.Single().CardModel.UniqueID == id && save.Writes == 2, "saved extra returns by full ID after room restart");
            Ok(session.Target?.Count == 1 && session.Target.Token != target, "acknowledged extra delivery reduces quantity once and releases helpers");
            session.Transfer(Direction.Store, -1, id);
            await Pump(() => session.Trade.Pending == null && session.Board.Camp.More?.Rows.Length == 1);
            Ok(session.Target?.Count == 1, "storing your own item never satisfies a goal");
            session.Transfer(Direction.Take, -1, id);
            await Pump(() => session.Trade.Pending == null && session.Board.Camp.More?.Rows.Length == 0);
            Ok(session.Target == null && save.Writes == 4, "last confirmed delivery completes the goal");
            session.Close("end");
            string path = Path.Combine(root, "migrating.json");
            var camp = new Camp(path);
            Order Order(string extra, Direction dir = Direction.Store, int item = -1) =>
                new(Guid.NewGuid(), camp.World, "Beach", "player", item, dir, Phase.Reserve, extra);
            CampView Send(Order o, Phase phase = Phase.Reserve, long at = 0) =>
                camp.Read(R() with { StockPage = 0, Move = o with { Phase = phase } }, at);
            var legacy = Order(null, item: 0);
            Send(legacy);
            Send(legacy, Phase.Commit);
            var data = Files.Read<StoreData>(path);
            Ok(data.Schema == 1 && data.Stock["Beach"][0] == 1, "ordinary orders keep the original storage format");
            var oldText = File.ReadAllText(path);
            // Original 0.5 files did not have optional Extra properties.
            File.WriteAllText(path, oldText.Replace(",\"Extra\":{}", "").Replace(",\"Extra\":null", ""));
            camp = new Camp(path);
            var first = Order(id);
            Send(first);
            Send(first, Phase.Commit, 100);
            Ok(camp.Read(R() with { StockPage = 0 }, 99).More.Rows.Length == 0 &&
                camp.Read(R() with { StockPage = 0 }, 100).More.Rows.Single().Card == id, "extra stock obeys the common time frontier");
            Ok(Send(Order(id, Direction.Take), at: 99).Receipt.State == Result.Rejected, "early extra withdrawal refused");
            var take = Order(id, Direction.Take);
            var held = Send(take, at: 100);
            Ok(held.Receipt.State == Result.Held && Send(Order(id, Direction.Take), at: 100).Receipt.State == Result.Rejected,
                "two requests for one additional item produce only one reservation");
            Ok(Send(take with { Extra = other }, Phase.Commit, 100).Receipt.State == Result.Rejected, "cannot substitute a second item at commit");
            Send(take, Phase.Cancel, 100);
            for (int i = 0; i < 8; i++)
            {
                var add = Order(Guid.NewGuid().ToString("N"));
                Send(add);
                Send(add, Phase.Commit);
                Send(add, Phase.Commit);
            }
            camp = new Camp(path);
            var pages = Enumerable.Range(0, 3).Select(index => camp.Read(R() with { StockPage = index }, 200)).ToArray();
            Ok(pages.All(p => p.Stock[0] == 1 && p.More.Pages == 3) &&
                pages.SelectMany(p => p.More.Rows).Select(line => line.Card).Distinct().Count() == 9 &&
                pages.SelectMany(p => p.More.Rows).All(line => line.Count == 1), "old balance and nine distinct new entries replay exactly across three pages");
            Ok(camp.Read(R(), 200).More == null && camp.Read(R(loc: "Forest") with { StockPage = 0 }, 200).More.Rows.Length == 0,
                "unrequested pages and unrelated sites reveal no extra supplies");
            var migrated = Files.Read<StoreData>(path);
            migrated.Extra["Beach"][id]++;
            Files.Write(path, migrated);
            Throws(() => new Camp(path), "unearned additional stock rejected on reload");
            Throws(() => Room.Check(R() with { Move = Order(Materials.Id(0)) }), "classic material cannot also be stored as a new ID");
            Throws(() => Room.Check(R() with { Move = Order(id, item: 0) }), "ambiguous order rejected");
            Throws(() => Room.Check(R() with { Move = Order("bad") }), "malformed additional ID rejected");
            Throws(() => Room.Check(R() with { StockPage = -1 }), "invalid page rejected");
            var board = new Room(Guid.NewGuid(), R(), 0).Step(Guid.NewGuid(), R(), 0);
            var row = new CargoLine(id, 1);
            Throws(() => Wire.Validate(board with { Camp = held with { More = new(0, 1, new[] { row, row }) } }), "repeated extra stock ID blocked");
            Throws(() => Wire.Validate(board with { Camp = held with { More = new(0, 1, new[] { row with { Count = -1 } }) } }), "negative extra stock blocked");
        }
        finally
        {
            session.Close("done");
            UniqueIDScriptable.Registry.Remove(id);
            UniqueIDScriptable.Registry.Remove(other);
            Directory.Delete(root, true);
            ResetContent();
        }
    }
}
