// SPDX-License-Identifier: GPL-3.0-only
namespace Island;

public enum Progress
{
    Asking, Applying, Committing, Aborting, Review
}
public sealed record Ticket([property: JsonRequired] Order Order, [property: JsonRequired] Bundle Before, [property: JsonRequired] Progress State, [property: JsonRequired] string SaveKey, [property: JsonRequired] long Clock);
public sealed class Exchange
{
    public Guid World
    {
        get;
    }
    readonly string file, markFile;
    public string? Holder => ticket?.SaveKey;
    TransferMark? lastMove;
    bool restored;
    Ticket? ticket;
    long started;
    public Ticket? Pending => ticket;
    public string Status { get; private set; } = "Shared ground supplies";
    public bool Review => ticket?.State == Progress.Review;
    static bool Profile(string? key) => key is { Length: 64 } && key.All(Compat.HexDigit);
    public Exchange(string directory, Guid world)
    {
        World = world;
        file = Path.Combine(directory, "order-" + world.ToString("N") + ".json");
        markFile = Path.Combine(directory, "last-transfer.json");
        if (File.Exists(markFile))
        {
            lastMove = Files.Read<TransferMark>(markFile);
            if (!Profile(lastMove.Key) || lastMove.Token == Guid.Empty || lastMove.Clock < 0 ||
               !Room.Label(lastMove.Site, 140) || !Materials.Valid(lastMove.Item, lastMove.Extra) || lastMove.SavedCount is < 0 or > 12000)
                throw new InvalidDataException("Bad transfer checkpoint");
        }
        else if (File.Exists(markFile + ".new"))
            throw new InvalidDataException("Incomplete transfer checkpoint");
        if (!File.Exists(file))
        {
            if (File.Exists(file + ".new"))
                throw new InvalidDataException("Unfinished journal");
            return;
        }
        var t = Files.Read<Ticket>(file);
        if (!Profile(t.SaveKey) || t.Clock < 0 || t.Order == null || t.Before == null || t.Order.World != world || !Camp.Valid(t.Order) ||
           t.Before.Item != t.Order.Item || t.Before.Extra != t.Order.Extra || t.Before.Count is < 0 or > 12000 || t.Order.Direction == Direction.Store && t.Before.Count == 0 || !Compat.Defined(t.State) || t.Order.Phase != Phase.Reserve)
            throw new InvalidDataException("Unreadable transaction");
        // A crash after entering the game call is ambiguous. Never issue the call again.
        ticket = t;
        restored = true;
        if (t.State == Progress.Applying)
            Save(t with
            {
                State = Progress.Review
            });
        else if (t.State == Progress.Asking)
            Save(t with
            {
                State = Progress.Aborting
            });
        Status = "Recovering transfer";
    }
    void Save(Ticket t)
    {
        Files.Write(file, t);
        ticket = t;
    }
    void End(string message)
    {
        File.Delete(file);
        ticket = null;
        Status = message;
    }
    void RequireCurrent(Game game, Reading current, string key, bool verifyEvidence = true)
    {
        if (lastMove != null && (lastMove.Key != key || current.Clock < lastMove.Clock))
            throw new Refused("Earlier save - check backup");
        game.CheckSave(key, current);
        if (verifyEvidence && lastMove != null)
            game.CheckEvidence(lastMove, current);
    }
    void Confirm(Game game, Reading r, Ticket t)
    {
        RequireCurrent(game, r, t.SaveKey, false);
        if (r.Clock < t.Clock)
            throw new Refused("Earlier save - check backup");
        int count = game.SaveMove(t.SaveKey, r, t.Order.Item, t.Order.Extra);
        var mark = new TransferMark(t.SaveKey, r.Clock, t.Order.Token, t.Order.Site, t.Order.Item, count, t.Order.Extra);
        Files.Write(markFile, mark);
        lastMove = mark;
        Save(t with
        {
            State = Progress.Committing,
            Clock = r.Clock
        });
        Status = "Saved - confirming with host";
    }
    public void Start(Game game, Reading current, CampView camp, Direction dir, int item, long now, string? extra = null)
    {
        if (ticket != null || camp.Id != World || camp.Site != current.Site || current.Job == Job.Travel)
            throw new Refused("Check location");
        string directory = Path.GetDirectoryName(file)!;
        if (Directory.Exists(directory) && Directory.EnumerateFiles(directory, "order-*.json*")
            .Any(f => f.EndsWith(".json", StringComparison.Ordinal) || f.EndsWith(".json.new", StringComparison.Ordinal)))
            throw new Refused("Finish previous island order");
        if (!Compat.Defined(dir) || !Materials.Valid(item, extra) ||
            dir == Direction.Take && (extra == null ? camp.Stock[item] <= 0 :
                camp.More?.Rows.Any(line => line.Card == extra && line.Count > 0) != true))
            throw new Refused("No item in camp");
        string key = game.SaveKey ?? throw new Refused("Save your game first");
        RequireCurrent(game, current, key);
        var itemBefore = game.Inspect(item, dir, extra);
        var o = new Order(Guid.NewGuid(), World, current.Site, current.Character, item, dir, Phase.Reserve, extra);
        Save(new(o, itemBefore, Progress.Asking, key, current.Clock));
        restored = false;
        started = now;
        Status = "Reserving " + (extra == null ? Materials.Label(item) : "card");
    }
    public Order? Outgoing(Reading r)
    {
        if (ticket is not { } t || t.Order.Character != r.Character || restored && t.State == Progress.Committing)
            return null;
        return t.State switch
        {
            Progress.Asking => t.Order,
            Progress.Committing => t.Order with { Phase = Phase.Commit },
            Progress.Aborting => t.Order with { Phase = Phase.Cancel },
            _ => null
        };
    }
    public void Resolve(Game game, Reading r, bool moved)
    {
        if (ticket is not { State: Progress.Review } t || t.Order.Character != r.Character || t.Order.Site != r.Site)
            throw new Refused("Return to original site");
        RequireCurrent(game, r, t.SaveKey, false);
        if (r.Clock < t.Clock)
            throw new Refused("Earlier save - check backup");
        int count = game.Inventory(t.Order.Extra != null).FirstOrDefault(b => b.Item == t.Order.Item && b.Extra == t.Order.Extra)?.Count ?? 0;
        int expected = t.Before.Count + (moved ? (t.Order.Direction == Direction.Store ? -1 : 1) : 0);
        if (count != expected)
            throw new Refused("Card count does not match");
        if (moved)
            Confirm(game, r, t);
        else
            Save(t with
            {
                State = Progress.Aborting
            });
        restored = false;
        Status = "Checking with host";
    }
    public void Poll(Game game, Reading r, CampView camp, long now)
    {
        if (ticket is not { } t || camp.Id != World)
            return;
        var o = t.Order;
        if (o.Character != r.Character || game.SaveKey != t.SaveKey)
        {
            Status = "Use original save";
            return;
        }
        if (restored && t.State == Progress.Committing)
        {
            if (r.Clock < t.Clock || lastMove?.Token != o.Token)
            {
                Status = "Earlier save - check backup";
                return;
            }
            try
            {
                RequireCurrent(game, r, t.SaveKey);
            }
            catch (Refused e) { Status = e.Message; return; }
            restored = false;
        }
        if (Review)
        {
            Status = "Check your card before resolving";
            return;
        }
        if (t.State == Progress.Applying)
        {
            if (o.Site == r.Site && !game.Busy)
            {
                try
                {
                    if (game.Observed(t.Before, o.Direction))
                    {
                        try
                        {
                            Confirm(game, r, t);
                        }
                        catch
                        {
                            Save(t with
                            {
                                State = Progress.Review
                            });
                            Status = "Save not confirmed";
                        }
                        return;
                    }
                }
                catch { }
            }
            if (now - started >= 10000 || o.Site != r.Site)
                Save(t with
                {
                    State = Progress.Review
                });
            return;
        }
        if (camp.Receipt is not { } ack || ack.Token != o.Token)
            return;
        if (ack.State == Result.Done || ack.State == Result.Cancelled)
        {
            if (ack.State == Result.Done && t.State == Progress.Committing)
                End("Transfer complete");
            else if (ack.State == Result.Cancelled && t.State is Progress.Aborting or Progress.Asking)
                End("Reservation cancelled");
            else
                Status = "Order mismatch - check host";
            return;
        }
        if (ack.State == Result.Rejected)
        {
            if (t.State == Progress.Asking)
                End(ack.Note);
            else
                Status = ack.Note;
            return;
        }
        if (t.State != Progress.Asking)
            return;
        bool valid = false;
        if (o.Site == r.Site && r.Clock == t.Clock && r.Job != Job.Travel && now - started < 8000 && !game.Busy)
            try
            {
                RequireCurrent(game, r, t.SaveKey);
                valid = game.Inspect(o.Item, o.Direction, o.Extra) == t.Before;
            }
            catch { }
        if (!valid)
        {
            Save(t with
            {
                State = Progress.Aborting
            });
            Status = "Card or site changed";
            return;
        }
        Save(t with
        {
            State = Progress.Applying
        });
        started = now;
        try
        {
            game.Execute(t.Before, o.Direction);
            Status = "Waiting for game";
        }
        catch { Save(t with { State = Progress.Review }); Status = "Check your card"; }
    }
}

public sealed partial class Session
{
    public Exchange? Trade
    {
        get; private set;
    }
    public int Island { get; private set; } = 1;
    public void NextIsland()
    {
        if (!Active)
            Island = Island % 3 + 1;
    }
    public bool CampOpen;
    public Bundle[] Loose { get; private set; } = Array.Empty<Bundle>();
    public string CampMessage { get; private set; } = "";
    public int RestUnits
    {
        get; private set;
    }
    public long Gap => Board == null ? 0 : Board.Frontier - Board.Members.Single(x => x.Slot == Board.Slot).At;
    long observed, scanned, restAt = -1, restSince;
    string seenSite = "";
    SceneInfo? scene;
    void ClearCamp()
    {
        ClearNeed();
        ShowStock(null);
        Withdraw();
        Helping = null;
        Trade = null;
        Loose = Array.Empty<Bundle>();
        CampOpen = false;
        CampMessage = "";
        RestUnits = 0;
        scene = null;
        observed = 0;
        scanned = 0;
        restAt = -1;
        seenSite = "";
    }
    Reading Enrich(Reading r, long now)
    {
        if (now >= observed || r.Site != seenSite)
        {
            if (r.Site != seenSite)
            {
                Loose = OtherLoose = Array.Empty<Bundle>();
                scanned = 0;
            }
            seenSite = r.Site;
            scene = Game.Observe();
            observed = now + 2200;
        }
        CheckGoals(r);
        return r with
        {
            StockPage = CampOpen && Visible ? StockPage : null,
            Target = Target,
            Helping = Helping,
            Call = Call,
            Scene = scene,
            Move = Trade?.Outgoing(r),
            Need = ActiveNeed(r)
        };
    }
    void SyncCamp(Reading r, View board, long now)
    {
        var c = board.Camp;
        if (c != null && journalDir != null)
        {
            try
            {
                if (Trade == null || Trade.World != c.Id)
                    Trade = new Exchange(journalDir, c.Id);
                var before = Trade.Pending;
                Trade.Poll(Game, r, c, now);
                Received(before, c);
            }
            catch (Exception) { CampMessage = "Storage error - check journal"; }
        }
        if (!CampOpen || now < scanned)
            return;
        scanned = now + 900;
        try
        {
            if (StockPage == null) Loose = Game.Inventory();
            else if (Visible) OtherLoose = Game.Inventory(true);
        }
        catch { Loose = OtherLoose = Array.Empty<Bundle>(); }
        if (restAt >= 0 && r.Clock != restAt)
            restAt = -1;
        if (restAt >= 0 && now - restSince > 12000)
            CampMessage = "Check the Rest action";
        RestUnits = restAt < 0 ? Game.RestCost(r.Scale) : 0;
    }
    public void Transfer(Direction dir, int item, string? extra = null)
    {
        try
        {
            if (Trade == null || Current == null || Board?.Camp == null || !Active || peer != null && peer.Status != "Online")
                throw new Refused("Camp unavailable");
            var now = Game.Read(job, deadline, effects);
            if (now == null || sessionKey != Game.SaveKey || now.Site != Current.Site || now.Character != Current.Character || now.Clock != Current.Clock)
                throw new Refused("Game changed");
            Trade.Start(Game, now, Board.Camp, dir, item, Room.Now, extra);
            CampMessage = "";
            nextRead = 0;
            scanned = 0;
        }
        catch (Refused e) { CampMessage = e.Message; }
        catch { CampMessage = "Transfer unavailable"; }
    }
    public void Resolve(bool moved)
    {
        try
        {
            if (Trade == null || Current == null)
                return;
            var r = Game.Read(job, deadline, effects);
            if (r == null || sessionKey != Game.SaveKey || r.Site != Current.Site || r.Clock != Current.Clock || r.Character != Current.Character || Game.Busy)
                throw new Refused("Wait for idle game");
            Trade.Resolve(Game, r, moved);
            CampMessage = "";
            nextRead = 0;
        }
        catch (Refused e) { CampMessage = e.Message; }
        catch { CampMessage = "Review unavailable"; }
    }
    public void CatchUp()
    {
        try
        {
            if (Current == null || Trade?.Pending != null || restAt >= 0 || Board == null ||
               peer != null && peer.Status != "Online")
                throw new Refused("Wait for sync");
            var r = Game.Read(job, deadline, effects);
            if (r == null || sessionKey != Game.SaveKey || r.Site != Current.Site || r.Character != Current.Character || r.Clock != Current.Clock || Game.Busy)
                throw new Refused("Game changed");
            int cost = Game.RestCost(r.Scale);
            if (cost <= 0 || cost > Gap || cost != RestUnits)
                throw new Refused("No matching Rest");
            restAt = r.Clock;
            restSince = Room.Now;
            Game.Rest(r.Scale, Gap);
            job = Job.Rest;
            deadline = r.Clock + cost;
            RestUnits = 0;
            CampMessage = "Rest requested";
            nextRead = 0;
        }
        catch (Refused e) { restAt = -1; CampMessage = e.Message; }
        catch { CampMessage = "Rest unavailable"; }
    }
}
