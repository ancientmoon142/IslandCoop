// SPDX-License-Identifier: GPL-3.0-only

namespace Island;
public enum Signal
{
    None, Help, Water, Food, Meet, Wait, Ready
}
public enum Job
{
    Work, Gather, Build, Cook, Rest, Travel, Talk, Explore, Fish, Hunt, Farm, Tend, Craft, Research, Treat, Fight, Dive, Trade
}
public sealed record Reading(string Character, string Who, string Site, string Where, long Clock, int Daily, int Scale, Job Job, int Left, bool Effects, Signal Call = Signal.None, SceneInfo? Scene = null, Order? Move = null, ActivityInfo? Action = null, bool Continuous = true, SupplyNeed? Need = null, RoleInfo? Role = null, Goal? Target = null, Guid? Helping = null, int? StockPage = null);
public sealed record Member(int Slot, string Who, string Where, Job Job, int Left, long At, bool Online, bool Nearby, Signal Call, SceneInfo? Scene = null, ActivityInfo? Action = null, SupplyNeed? Need = null, RoleInfo? Role = null, Goal? Target = null, Guid? Helping = null);
public sealed record View(Guid Room, int Slot, long Confirmed, long Frontier, long Target, long Credit, Member[] Members, CampView? Camp = null);
public sealed class Refused(string reason) : Exception(reason);

// Time is represented as integer mini-ticks. A player's individual save is never fast-forwarded.
public sealed class Room
{
    sealed record Span(long End, string Site, Job Job, bool Effects);
    sealed class Seat(int slot, Reading sample, long origin, long now)
    {
        public readonly int Slot = slot;
        public Reading Last = sample;
        public long At = origin, Joined = origin, Seen = now, Credit;
        public Queue<Span> Spans = new();
    }
    static readonly System.Diagnostics.Stopwatch uptime = System.Diagnostics.Stopwatch.StartNew();
    public static long Now => uptime.ElapsedMilliseconds;
    readonly object gate = new();
    readonly Dictionary<Guid, Seat> seats = new();
    public readonly Guid Id = Guid.NewGuid();
    readonly int daily, scale;
    readonly Guid owner;
    long confirmed;
    bool closed;
    public LeaveRisk RequestLeave(LeaveRisk accepted)
    {
        lock (gate)
        {
            // No new reservation may slip between this check and shutdown.
            if (camp?.HasReservations == true && accepted != LeaveRisk.Transfer)
                return LeaveRisk.Transfer;
            if (seats.Count > 1 && accepted is not (LeaveRisk.Team or LeaveRisk.Transfer))
                return LeaveRisk.Team;
            closed = true;
            return LeaveRisk.None;
        }
    }
    public void Finish()
    {
        lock (gate)
            closed = true;
    }
    readonly Camp? camp;
    public Room(Guid host, Reading data, long now, Camp? storage = null)
    {
        Check(data);
        camp = storage;
        owner = host;
        daily = data.Daily;
        scale = data.Scale;
        seats.Add(host, new(1, data, 0, now));
    }
    public static bool Label(string? s, int max) => s != null && !string.IsNullOrWhiteSpace(s) && s.Length <= max && s == Game.Plain(s, max);
    public static bool ReportOk(SceneInfo? s) => s == null || (Label(s.Weather, 32) && Label(s.Buildings, 96) && Label(s.Project, 64));
    public static bool ActivityOk(ActivityInfo? a, int max) => a == null ||
        (Label(a.Title, 32) && a.Total >= 0 && a.Total <= max && a.Remaining >= 0 && a.Remaining <= a.Total);
    static bool Here(Reading r) => r.Job != Job.Travel && r.Action?.Away != true;
    static int Budget(Reading r) => Math.Max(r.Left, r.Action?.Remaining ?? 0);
    public static void Check(Reading? r)
    {
        if (r == null || r.StockPage is < 0 or >= CargoPage.MaxPages || !Goal.Valid(r.Target, r.Helping) || r.Target != null && r.Need != null || !RoleInfo.Valid(r.Role) || !SupplyNeed.Valid(r.Need) || !ReportOk(r.Scene) || r.Move != null && !Camp.Valid(r.Move) || !Label(r.Character, 96) || !Label(r.Who, 32) || !Label(r.Site, 140) || !Label(r.Where, 32)
            || r.Daily is < 1 or > 4096 || r.Scale is < 1 or > 256 || r.Clock is < 0 or > 1000000000000L
            || !ActivityOk(r.Action, r.Daily * r.Scale) || !Compat.Defined(r.Job) || !Compat.Defined(r.Call) || r.Left < 0 || r.Left > r.Daily * r.Scale)
            throw new Refused("Invalid player data");
    }
    public void Leave(Guid key)
    {
        lock (gate)
            if (!closed && key != owner)
            {
                seats.Remove(key);
                Settle();
            }
    }
    public View Step(Guid key, Reading data, long now, Guid expected = default)
    {
        Check(data);
        lock (gate)
        {
            if (closed || expected != Guid.Empty && expected != Id)
                throw new Refused("Room changed - rejoin");
            if (key == Guid.Empty || data.Daily != daily || data.Scale != scale)
                throw new Refused("Clock incompatible");
            if (key != owner && now - seats[owner].Seen > 12000)
                throw new Refused("Host paused");
            foreach (var pair in seats.Where(p => p.Key != owner && now - p.Value.Seen > 20000).ToArray())
                seats.Remove(pair.Key);
            Settle();
            if (data.Target is { } target && seats.Any(p => p.Key != key && p.Value.Last.Target?.Token == target.Token))
                throw new Refused("Invalid player data");
            if (!seats.TryGetValue(key, out var seat))
            {
                if (expected != Guid.Empty)
                    throw new Refused("Seat expired - rejoin");
                if (seats.Count >= 4)
                    throw new Refused("Room full");
                int slot = Enumerable.Range(2, 3).First(n => !seats.Values.Any(s => s.Slot == n));
                // Late joiners cannot claim credit for time before they joined.
                seat = new(slot, data, seats.Values.Max(s => s.At), now);
                seats.Add(key, seat);
            }
            Reading old = seat.Last;
            if (data.Character != old.Character || data.Role?.Kind != old.Role?.Kind)
                throw new Refused("Character changed");
            if (data.Target != null && data.Target.Token == old.Target?.Token &&
                (data.Target != old.Target || data.Site != old.Site))
                throw new Refused("Invalid player data");
            long delta = data.Clock - old.Clock;
            if (delta < 0)
                throw new Refused("Clock reversed - rejoin");
            if (delta > 2L * daily * scale || seat.At + delta - confirmed > 2L * daily * scale)
                throw new Refused("Wait for teammates");
            if (delta > 0)
            {
                if (seat.Spans.Count >= 2048)
                    throw new Refused("Too many pending moves");
                string site = data.Continuous && data.Site == old.Site && Here(data) && Here(old) ? data.Site : "";
                bool effects = old.Effects && data.Effects;
                // Only the portion explicitly budgeted by BOTH players counts as conversation.
                long chat = old.Job == Job.Talk ? Math.Min(delta, old.Left) : 0;
                if (chat > 0)
                    seat.Spans.Enqueue(new(seat.At + chat, site, Job.Talk, effects));
                seat.At += delta;
                if (chat < delta)
                    seat.Spans.Enqueue(new(seat.At, site, Job.Work, effects));
            }
            seat.Last = data;
            seat.Seen = now;
            Settle();
            camp?.FinalizeThrough(confirmed);
            var all = seats.Values.OrderBy(s => s.Slot).ToArray();
            var members = all.Select(s => new Member(s.Slot, s.Last.Who, s.Last.Where, s.Last.Job, Budget(s.Last),
                s.At, now - s.Seen <= 4000, s.Last.Site == data.Site && Here(data) && Here(s.Last), s.Last.Call, s.Last.Scene, s.Last.Action, Here(s.Last) ? s.Last.Need : null, s.Last.Role,
                Here(s.Last) ? s.Last.Target : null, s.Last.Helping != null &&
                    all.Any(p => p != s && now - p.Seen <= 4000 && Here(p.Last) && p.Last.Target?.Token == s.Last.Helping)
                    ? s.Last.Helping : null)).ToArray();
            return new(Id, seat.Slot, confirmed, all.Max(s => s.At), all.Max(s => s.At + Budget(s.Last)), seat.Credit, members, camp?.Read(data, seat.At));
        }
    }
    void Settle()
    {
        long limit = seats.Values.Min(s => s.At);
        if (limit <= confirmed)
            return;
        // Sweep the common timeline at every job/location boundary. Credits are cumulative
        // quarter mini-ticks, so delivery duplicates never grant a second effect.
        while (confirmed < limit)
        {
            long end = limit;
            foreach (var s in seats.Values)
                end = Math.Min(end, s.Joined > confirmed ? s.Joined : s.Spans.Peek().End);
            foreach (var s in seats.Values)
            {
                if (s.Joined > confirmed)
                    continue;
                var a = s.Spans.Peek();
                if (!a.Effects || a.Site == "")
                    continue;
                int others = 0;
                bool talk = false;
                foreach (var t in seats.Values)
                {
                    if (t == s || t.Joined > confirmed)
                        continue;
                    var b = t.Spans.Peek();
                    if (a.Site != b.Site)
                        continue;
                    others++;
                    talk |= a.Job == Job.Talk && b.Job == Job.Talk;
                }
                int quarters = talk ? 6 : others switch
                {
                    0 => 0,
                    1 => 2,
                    2 => 3,
                    _ => 4
                };
                s.Credit += (end - confirmed) * quarters;
            }
            confirmed = end;
            foreach (var s in seats.Values)
                if (s.Spans.Count != 0 && s.Spans.Peek().End == confirmed)
                    s.Spans.Dequeue();
        }
    }
}

public sealed class Ledger
{
    Guid room;
    long consumed;
    public float Accept(View v, Reading sample, long sinceStart)
    {
        if (room != v.Room)
        {
            room = v.Room;
            consumed = 0;
        }
        if (v.Credit <= consumed)
            return 0;
        // No remote request can pay more than the elapsed time in this save.
        long max = Math.Max(sinceStart, 0) * 6;
        if (v.Credit > max)
            throw new Refused("Invalid bond credit");
        long quarters = v.Credit - consumed;
        consumed = v.Credit;
        return sample.Effects ? quarters / (4f * sample.Scale) : 0f;
    }
}
