// SPDX-License-Identifier: GPL-3.0-only
using Island;
using System.Net;
#if ISLAND_DESKTOP
using JsonNode = Newtonsoft.Json.Linq.JToken;
using JsonException = Newtonsoft.Json.JsonException;
#else
using System.Text.Json;
using System.Text.Json.Nodes;
#endif
public static partial class Tests
{
    static async Task Hardening()
    {
        var uid = Guid.NewGuid();
        var owner = Guid.NewGuid();
        var r = new Room(owner, R(), 0);
        var first = r.Step(uid, R(), 1);
        Throws(() => r.Step(uid, R(10), 2, Guid.NewGuid()), "reconnect cannot cross rooms");
        Ok(r.Step(uid, R(2), 3, first.Room).Frontier == 2, "same room can resume before seat expiry");
        r.Step(owner, R(2), 21000);
        Throws(() => r.Step(uid, R(3), 21001, first.Room), "expired player never silently re-enrolled");
        r.Finish();
        Throws(() => r.Step(owner, R(5), 21002), "old host sealed before camp reopened");
        Throws(() => Wire.Validate(first with { Target = 1000 }), "impossible team target rejected");
        Throws(() => Wire.Validate(first with { Frontier = 2, Target = 2 }), "inflated frontier rejected");
        using (var host = new Server(R(), IPAddress.Loopback, 0))
        {
            using var peer = new Peer(R(), IPAddress.Loopback, host.Code, host.Port, host.Identity);
            await Until(() => peer.Snapshot?.Members.Length == 2);
            host.Publish(R(16));
            // One burst, no worker delay: the intermediate visit must not vanish.
            peer.Publish(R(4, "Jungle"));
            peer.Publish(R(8, "Jungle"));
            peer.Publish(R(12, "Beach"));
            peer.Publish(R(16, "Beach"));
            await Until(() => peer.Snapshot?.Confirmed == 16);
            Ok(peer.Snapshot.Credit == 8 && host.Publish(R(16)).Credit == 8, "rapid round trip credits only last shared interval");
            host.Publish(R(16, j: Job.Talk, left: 4));
            peer.Publish(R(16, j: Job.Talk, left: 4));
            peer.Publish(R(20));
            host.Publish(R(20));
            await Until(() => peer.Snapshot?.Confirmed == 20);
            Ok(peer.Snapshot.Credit == 32, "brief Talk plan retained across network polls");
        }
        string temp = TempFolder("csti-harden-").FullName;
        try
        {
            var file = Path.Combine(temp, "camp.json");
            var work = new Camp(file);
            var put = new Order(Guid.NewGuid(), work.World, "Beach", "player", 0, Direction.Store, Phase.Reserve);
            CampView Post(Order order) => work.Read(R() with
            {
                Move = order
            }, 0);
            Post(put);
            string initial = File.ReadAllText(file);
            Directory.CreateDirectory(file + ".new");
            var commit = put with
            {
                Phase = Phase.Commit
            };
            Ok(Post(commit).Receipt.State == Result.Rejected && File.ReadAllText(file) == initial && work.Read(R(), 0).Stock[0] == 0,
               "disk failure cannot publish unpersisted deposit");
            Directory.Delete(file + ".new");
            Ok(Post(commit).Stock[0] == 1 && Post(commit).Stock[0] == 1, "commit retry after storage repair is idempotent");
            string good = File.ReadAllText(file);
            void Bad(Action<JsonNode> mutation, string message)
            {
                var json = JsonNode.Parse(good);
                mutation(json);
#if ISLAND_DESKTOP
                string bad = json.ToString();
#else
                string bad = json.ToJsonString();
#endif
                File.WriteAllText(file, bad);
                try
                {
                    new Camp(file);
                    throw new Exception("accepted " + message);
                }
                catch (Exception ex) when (ex is InvalidDataException or JsonException) { }
                Ok(File.ReadAllText(file) == bad, message);
            }
            var id = put.Token.ToString();
            Bad(node => node["Stock"]["Beach"][0] = 2, "unexpected additional stock rejected without overwriting");
            Bad(node => node["Stock"].AsObject().Remove("Beach"), "missing storage site rejected");
            Bad(node => node["Entries"][id]["State"] = 3, "invalid historical reservation rejected");
            Bad(node => node["Entries"][id]["Order"]["Phase"] = 1, "inconsistent saved order phase rejected");
            Bad(node => node["Entries"][id]["Order"].AsObject().Remove("Direction"), "truncated order cannot default to a deposit");
            Bad(node => node["Entries"][id]["Order"]["Character"] = "<b>", "invalid order label rejected");
            File.WriteAllText(file, good);
            Ok(new Camp(file).Read(R(), 0).Stock[0] == 1, "valid ledger reloads");
            var gm = GameManager.Instance = new GameManager();
            GameLoad.Instance = new GameLoad();
            GameManager.GiveCard(new CardData { UniqueID = Materials.Id(0) }, true);
            var game = new Game();
            var sample = game.Read(Job.Work, 0, false);
            var ex1 = new Exchange(temp, work.World);
            ex1.Start(game, sample, work.Read(sample, 0), Direction.Store, 0, 0);
            var island = new Camp();
            var ex2 = new Exchange(temp, island.World);
            Throws(() => ex2.Start(game, sample, island.Read(sample, 0), Direction.Store, 0, 0), "unresolved transfer blocks a second island");
            var resume = new Exchange(temp, work.World);
            Ok(resume.Pending.State == Progress.Aborting, "interrupted reservation cancels before any native action");
            resume.Poll(game, sample, work.Read(sample with
            {
                Move = resume.Outgoing(sample)
            }, 0), 50);
            ex2.Start(game, sample, island.Read(sample, 0), Direction.Store, 0, 60);
            Ok(ex2.Pending != null && gm.Calls == 1, "verified cancellation releases local order lock");
        }
        finally
        {
            GameManager.Instance = new GameManager();
            GameLoad.Instance = new GameLoad();
            Directory.Delete(temp, true);
        }
    }
}
