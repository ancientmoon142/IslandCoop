// SPDX-License-Identifier: GPL-3.0-only
using Island;
public static partial class Tests
{
    static void Ordering()
    {
        string folder = Directory.CreateTempSubdirectory("csti-ordering-").FullName;
        try
        {
            var path = Path.Combine(folder, "island.json");
            var camp = new Camp(path);
            Order OrderFor(Direction direction) => new(Guid.NewGuid(), camp.World, "Beach", "player", 0, direction, Phase.Reserve);
            CampView Send(Order o, Phase phase) => camp.Read(R() with
            {
                Move = o with
                {
                    Phase = phase
                }
            }, 0);
            var give = OrderFor(Direction.Store);
            Send(give, Phase.Reserve);
            Send(give, Phase.Commit);
            var take = OrderFor(Direction.Take);
            var result = Send(take, Phase.Cancel);
            Ok(result.Receipt.State == Result.Cancelled && result.Stock[0] == 1, "cancel before reserve never refunds a missing debit");
            camp = new Camp(path);
            Ok(Send(take, Phase.Reserve).Receipt.State == Result.Cancelled && Send(take, Phase.Commit).Stock[0] == 1,
                "delayed take cannot lock an item after restart");
            var interrupted = OrderFor(Direction.Store);
            Send(interrupted, Phase.Cancel);
            camp = new Camp(path);
            Ok(Send(interrupted, Phase.Reserve).Receipt.State == Result.Cancelled && Send(interrupted, Phase.Commit).Stock[0] == 1,
                "delayed store cannot credit an aborted transfer");
            var gm = GameManager.Instance = new GameManager();
            var saves = GameLoad.Instance = new GameLoad();
            var game = new Game();
            GameManager.GiveCard(new CardData { UniqueID = Materials.Id(0) }, true);
            var sample = game.Read(Job.Work, 0, false);
            var trade = new Exchange(folder, camp.World);
            void Attempt() => trade.Start(game, sample, camp.Read(sample, 0), Direction.Store, 0, 1);
            saves.Games[0].MainData = null;
            Throws(Attempt, "unsaved character cannot start a transfer");
            saves.Games[0].MainData = new GameSaveData { CurrentCharacter = "another" };
            Throws(Attempt, "snapshot character checked before removing card");
            saves.Games[0].MainData = new GameSaveData { CurrentCardsData = null };
            Throws(Attempt, "absent saved board refused before removing card");
            Ok(gm.AllCards.Count == 1 && gm.Calls == 1 && saves.Writes == 0 && trade.Pending == null, "preflight failures leave game and warehouse untouched");
            saves.Games[0].MainData = new GameSaveData();
            gm.AnyActionBlockers = true;
            var session = new Session(game, folder) { Visible = true };
            session.Tick();
            string runtime = Path.Combine(folder, "runtime.txt");
            Ok(!File.Exists(runtime), "no false capability report while a game dialog is blocking");
            gm.AnyActionBlockers = false;
            session.Reset();
            session.Tick();
            string diag = File.ReadAllText(runtime);
            Ok(diag.Contains("CSTI_GAME_READY") && diag.Contains("save=True") && !diag.Contains(game.SaveKey) && !diag.Contains("first-test-slot"),
                "idle diagnostic omits local profile and file name");
            session.Close("done");
            // Reference accounting, four independently paced actors. Repeated requests and
            // reordered cancellations cannot change the modelled number of items.
            var rng = new Random(137);
            camp = new Camp();
            var reference = new int[4, Materials.Count];
            string[] sites = { "Beach", "Forest", "Cliff", "Camp" };
            for (int n = 0; n < 1200; n++)
            {
                int site = rng.Next(4), item = rng.Next(4);
                Direction dir = rng.Next(2) == 0 ? Direction.Store : Direction.Take;
                var o = new Order(Guid.NewGuid(), camp.World, sites[site], "player", item, dir, Phase.Reserve);
                CampView Go(Phase ph) => camp.Read(R(0, sites[site]) with
                {
                    Move = o with
                    {
                        Phase = ph
                    }
                }, 0);
                bool reverse = rng.Next(8) == 0, cancel = rng.Next(4) == 0;
                if (reverse)
                    Go(Phase.Cancel);
                var first = Go(Phase.Reserve);
                if (!reverse && first.Receipt.State == Result.Held)
                {
                    Go(Phase.Reserve);
                    if (!cancel)
                        reference[site, item] += dir == Direction.Store ? 1 : -1;
                    Go(cancel ? Phase.Cancel : Phase.Commit);
                }
                var after = Go(Phase.Commit);
                if (reference[site, item] < 0 || after.Stock[item] != reference[site, item] || Go(Phase.Cancel).Stock[item] != reference[site, item])
                    throw new Exception("Stock conservation failed at " + n);
            }
            Ok(true, "1,200 mixed deposits, withdrawals, cancellations and duplicates across sites");
        }
        finally
        {
            GameManager.Instance = new GameManager();
            GameLoad.Instance = new GameLoad();
            Directory.Delete(folder, true);
        }
    }
}
