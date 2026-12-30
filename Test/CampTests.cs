// SPDX-License-Identifier: GPL-3.0-only
using Island;
#if ISLAND_DESKTOP
using StateJsonException = Newtonsoft.Json.JsonException;
#else
using StateJsonException = System.Text.Json.JsonException;
#endif
using System.Net;
public static partial class Tests
{
    static async Task Camps()
    {
        string root = TempFolder("coop-camp-").FullName;
        try
        {
            var dir = Path.Combine(root, "host");
            var data = Path.Combine(dir, "camp-1.json");
            var store = new Camp(data);
            var owner = Guid.NewGuid();
            var room = new Room(owner, R(), 0, store);
            Order New(Direction d) => new(Guid.NewGuid(), store.World, "Beach", "player", 0, d, Phase.Reserve);
            var a = New(Direction.Store);
            CampView Post(Order ask) => room.Step(owner, R() with
            {
                Move = ask
            }, 0).Camp;
            Ok(Post(a).Receipt.State == Result.Held && Post(a).Stock[0] == 0, "unconfirmed deposit hidden");
            Ok(Post(a with
            {
                Phase = Phase.Commit
            }).Stock[0] == 1 && Post(a with
            {
                Phase = Phase.Commit
            }).Stock[0] == 1, "repeated store commit is idempotent");
            Ok(Post(a with
            {
                Item = 1
            }).Receipt.State == Result.Rejected, "immutable order payload");
            Ok(Post(New(Direction.Store) with
            {
                World = Guid.NewGuid()
            }).Receipt.State == Result.Rejected, "wrong island rejected");
            Ok(room.Step(Guid.NewGuid(), R(0, "Jungle"), 1).Camp.Stock.Sum() == 0, "per-site inventory");
            store = new Camp(data);
            Ok(store.Read(R(), 0).Stock[0] == 1, "stock persisted through host restart");
            var b = New(Direction.Take);
            var v = store.Read(R() with
            {
                Move = b
            }, 0);
            Ok(v.Receipt.State == Result.Held && v.Stock[0] == 0, "recipient reservation debits available stock");
            store = new Camp(data);
            Ok(store.Read(R() with
            {
                Move = b
            }, 0).Receipt.State == Result.Held && store.Read(R(), 0).Stock[0] == 0, "reservation survives restart");
            Ok(store.Read(R() with
            {
                Move = b with
                {
                    Phase = Phase.Cancel
                }
            }, 0).Stock[0] == 1, "cancel returns unissued card");
            Ok(store.Read(R() with
            {
                Move = b with
                {
                    Phase = Phase.Commit
                }
            }, 0).Stock[0] == 1, "late commit cannot reverse cancel");
            var c = New(Direction.Store);
            store.Read(R() with
            {
                Move = c
            }, 12);
            store.Read(R() with
            {
                Move = c with
                {
                    Phase = Phase.Commit
                }
            }, 12);
            Ok(store.Read(R(), 0).Stock[0] == 1 && store.Read(R(), 12).Stock[0] == 2, "only future deposits hidden, older stock remains");
            var oldOrder = New(Direction.Take);
            Ok(store.Read(R() with
            {
                Move = oldOrder
            }, 2).Receipt.State == Result.Held, "lagging player can take old item");
            Ok(store.Read(R() with
            {
                Move = New(Direction.Take)
            }, 3).Receipt.State == Result.Rejected, "lagging player cannot take future item");
            store.Read(R() with
            {
                Move = oldOrder with
                {
                    Phase = Phase.Cancel
                }
            }, 3);
            var later = New(Direction.Take);
            store.Read(R() with
            {
                Move = later
            }, 12);
            Ok(store.Read(R(), 1).Stock[0] == 1, "faster withdrawal preserves older supply");
            store.Read(R() with
            {
                Move = later with
                {
                    Phase = Phase.Cancel
                }
            }, 15);
            Ok(store.Read(R(), 9).Stock[0] == 1 && store.Read(R(), 12).Stock[0] == 2, "cancel returns item at original time");
            store.FinalizeThrough(12);
            Ok(store.Read(R(), 12).Stock[0] == 2, "settling the group does not change stock");
            File.WriteAllText(Path.Combine(dir, "malformed.json"), "{");
            try
            {
                new Camp(Path.Combine(dir, "malformed.json"));
                throw new Exception("bad save accepted");
            }
            catch (StateJsonException) { }
            Ok(File.ReadAllText(Path.Combine(dir, "malformed.json")) == "{", "malformed state never overwritten");
            var gm = GameManager.Instance = new GameManager();
            var game = new Game();
            var model = new CardData { UniqueID = Materials.Id(0) };
            UniqueIDScriptable.Registry[model.UniqueID] = model;
            GameManager.GiveCard(model, true);
            var stick = gm.AllCards.Single();
            var read = game.Read(Job.Work, 0, false);
            Ok(game.Inventory().Single().Count == 1, "native ground-card filter");
            stick.IsPinned = true;
            Ok(game.Inventory().Length == 0, "pinned card rejected");
            stick.IsPinned = false;
            stick.ContainedLiquid = stick;
            Ok(game.Inventory().Length == 0, "container rejected");
            stick.ContainedLiquid = null;
            model.UsageDurability.Active = true;
            Ok(game.Inventory().Length == 0, "durability rejected");
            model.UsageDurability.Active = false;
            gm.CurrentWeatherCard = new()
            {
                CardModel = new()
                {
                    name = "Rain",
                    CardType = "Weather"
                }
            };
            gm.AllCards.Add(new()
            {
                CardModel = new()
                {
                    name = "Bed",
                    CardType = "Base"
                },
                CurrentSlotInfo = new()
                {
                    SlotType = "Base"
                }
            });
            gm.AllCards.Add(new()
            {
                CardModel = new()
                {
                    name = "Hut",
                    CardType = "Blueprint"
                },
                IsBlueprintInstance = true,
                BlueprintBuildPercentage = .5f
            });
            Ok(game.Observe() is { Weather: "Rain", Buildings: "Bed", Project: "Hut 50%" }, "native weather, facilities and building progress");
            Throws(() => game.Rest(4, 3), "cannot rest beyond gap");
            gm.TimeOptions.Actions[0].Enabled = false;
            Throws(() => game.Rest(4, 4), "game Rest conditions are enforced");
            gm.TimeOptions.Actions[0].Enabled = true;
            game.Rest(4, 4);
            Ok(gm.DayTimePoints == 9, "Rest uses original action");
            read = game.Read(Job.Work, 0, false);
            var ex = new Exchange(dir, store.World);
            var camp = store.Read(read, 0);
            ex.Start(game, read, camp, Direction.Store, 0, 0);
            var hold = store.Read(read with
            {
                Move = ex.Outgoing(read)
            }, 0);
            ex.Poll(game, read, hold, 10);
            ex.Poll(game, read, hold, 20);
            Ok(!gm.AllCards.Contains(stick) && ex.Pending.State == Progress.Committing, "native removal checked before sending commit");
            var issued = ex.Outgoing(read);
            var receipt = store.Read(read with
            {
                Move = issued
            }, 0);
            ex = new Exchange(dir, store.World);
            ex.Poll(game, read, store.Read(read, 0), 38);
            ex.Poll(game, read, store.Read(read with
            {
                Move = ex.Outgoing(read)
            }, 0), 40);
            Ok(ex.Pending == null && store.Read(read, 0).Stock[0] == 1, "dropped acknowledgement recovers without duplicate");
            ex.Start(game, read, store.Read(read, 0), Direction.Take, 0, 50);
            hold = store.Read(read with
            {
                Move = ex.Outgoing(read)
            }, 0);
            ex.Poll(game, read, hold, 60);
            int before = gm.Calls;
            ex = new Exchange(dir, store.World);
            ex.Poll(game, read, hold, 70);
            Ok(ex.Review && before == gm.Calls && game.Inventory().Single().Count == 1, "crash during native grant requires review, no automatic replay");
            ex.Resolve(game, read, true);
            ex.Poll(game, read, store.Read(read with
            {
                Move = ex.Outgoing(read)
            }, 0), 80);
            Ok(ex.Pending == null && store.Read(read, 0).Stock[0] == 0, "reviewed grant finalizes once");
            ex.Start(game, read, store.Read(read, 0), Direction.Store, 0, 90);
            hold = store.Read(read with
            {
                Move = ex.Outgoing(read)
            }, 0);
            gm.AllCards.Last().IsPinned = true;
            ex.Poll(game, read, hold, 100);
            Ok(ex.Pending.State == Progress.Aborting && gm.Calls == before, "stale card rechecked before removal");
            ex.Poll(game, read, store.Read(read with
            {
                Move = ex.Outgoing(read)
            }, 0), 110);
            gm.AllCards.Last().IsPinned = false;
            var bed = new CardData { UniqueID = Materials.Id(26), name = "Wooden bed", CardType = "Location" };
            UniqueIDScriptable.Registry[bed.UniqueID] = bed;
            GameManager.GiveCard(bed, true);
            var bedBundle = game.Inspect(26, Direction.Store);
            Ok(bedBundle.Count == 1, "plain facility in original location slot recognized");
            Throws(() => game.Inspect(26, Direction.Take), "second copy of local facility blocked");
            game.Execute(bedBundle, Direction.Store);
            Ok(game.Observed(bedBundle, Direction.Store), "native facility removal verified");
            var getBed = game.Inspect(26, Direction.Take);
            game.Execute(getBed, Direction.Take);
            Ok(game.Observed(getBed, Direction.Take), "facility received back into the location slot");
            bed.UsageDurability.Active = true;
            Ok(!game.Inventory().Any(b => b.Item == 26), "worn facilities not accepted");
            var peerDir = Path.Combine(root, "peer");
            var hostData = new Camp(Path.Combine(root, "race.json"));
            var tx = New(Direction.Store) with
            {
                World = hostData.World
            };
            hostData.Read(R() with
            {
                Move = tx
            }, 0);
            hostData.Read(R() with
            {
                Move = tx with
                {
                    Phase = Phase.Commit
                }
            }, 0);
            using (var server = new Server(R(), IPAddress.Loopback, 0, hostData))
            {
                using var one = new Peer(R(), IPAddress.Loopback, server.Code, server.Port, server.Identity);
                using var two = new Peer(R(), IPAddress.Loopback, server.Code, server.Port, server.Identity);
                using var third = new Peer(R(0, "Cliffs"), IPAddress.Loopback, server.Code, server.Port, server.Identity);
                await Until(() => one.Snapshot?.Camp?.Stock[0] == 1 && two.Snapshot?.Camp?.Stock[0] == 1 && third.Snapshot?.Members.Length == 4);
                Ok(third.Snapshot.Camp.Stock[0] == 0, "TCP participant in other location has separate chest");
                one.Publish(R() with
                {
                    Move = New(Direction.Take) with
                    {
                        World = hostData.World
                    }
                });
                two.Publish(R() with
                {
                    Move = New(Direction.Take) with
                    {
                        World = hostData.World
                    }
                });
                await Until(() => one.Snapshot.Camp.Receipt != null && two.Snapshot.Camp.Receipt != null);
                var results = new[] { one.Snapshot.Camp.Receipt.State, two.Snapshot.Camp.Receipt.State };
                Ok(results.Count(x => x == Result.Held) == 1 && results.Count(x => x == Result.Rejected) == 1, "real TCP race for final item has exactly one winner");
            }
            var session = new Session(game, peerDir) { Visible = true };
            session.Begin(bind: IPAddress.Loopback, port: 0);
            session.Tick();
            var ui = new Overlay(session);
            void Click(string label)
            {
                UnityEngine.GUI.Click = label;
                ui.Draw();
                Ok(UnityEngine.GUI.Click == null, "camp panel " + label);
            }
            Click("Camp");
            await Task.Delay(230);
            session.Tick();
            Click("Island");
            Click("Supplies");
            Click("Store 1");
            Ok(session.Trade.Pending == null, "store requires manual confirmation");
            Click("Remove and save");
            await Until(() => { session.Tick(); return session.Trade.Pending == null && session.Board.Camp.Stock[0] == 1; });
            Ok(game.Inventory().Length == 0, "panel to game to persistent stock");
            Click("Take 1");
            Click("Receive and save");
            await Until(() => { session.Tick(); return session.Trade.Pending == null && session.Board.Camp.Stock[0] == 0; });
            Ok(game.Inventory().Single().Count == 1, "verified round trip returns one card");
            using (var partner = new Peer(read, IPAddress.Loopback, session.Code, session.Port, session.Identity))
            {
                await Until(() => partner.Snapshot?.Members.Length == 2);
                partner.Publish(read with
                {
                    Clock = read.Clock + 4
                });
                await Until(() => { session.Tick(); return session.Gap == 4 && session.RestUnits > 0; });
                Click("Rest ");
                Click("Spend ");
                await Until(() => { session.Tick(); return session.Gap == 0; });
                Ok(gm.DayTimePoints == 10, "network gap closed by original Rest");
            }
            Click("Team");
            Click("Leave");
        }
        finally { Directory.Delete(root, true); }
    }
}
