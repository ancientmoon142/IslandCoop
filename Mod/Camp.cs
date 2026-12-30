// SPDX-License-Identifier: GPL-3.0-only
namespace Island;

public enum Direction
{
    Store, Take
}
public enum Phase
{
    Reserve, Commit, Cancel
}
public enum Result
{
    Held, Done, Cancelled, Rejected
}
public sealed record Order([property: JsonRequired] Guid Token, [property: JsonRequired] Guid World, [property: JsonRequired] string Site, [property: JsonRequired] string Character, [property: JsonRequired] int Item, [property: JsonRequired] Direction Direction, [property: JsonRequired] Phase Phase, string? Extra = null);
public sealed record Receipt(Guid Token, Result State, string Note);
public sealed record SceneInfo(string Weather, string Buildings, string Project);
public sealed record CargoLine(string Card, int Count);
public sealed record CargoPage(int Page, int Pages, CargoLine[] Rows)
{
    public const int Size = 4;
    public const int MaxPages = 24000 / Size;
    public static bool Valid(CargoPage? page) => page == null || (page.Pages is >= 1 and <= MaxPages &&
        page.Page >= 0 && page.Page < page.Pages && page.Rows is { Length: <= Size } &&
        page.Rows.All(row => row != null && Materials.Valid(Materials.Additional, row.Card) && row.Count is > 0 and <= 9999) &&
        page.Rows.Select(r => r.Card).Distinct().Count() == page.Rows.Length);
}
public sealed record CampView(Guid Id, int[] Stock, Receipt? Receipt, string Site, CargoPage? More = null);
public sealed record Entry([property: JsonRequired] Order Order, [property: JsonRequired] Result State);
public sealed class StoreData
{
    [JsonRequired] public int Schema { get; set; } = 1;
    [JsonRequired] public Guid World { get; set; } = Guid.NewGuid();
    [JsonRequired] public Dictionary<string, int[]> Stock { get; set; } = new();
    public Dictionary<string, Dictionary<string, int>> Extra { get; set; } = new();
    [JsonRequired] public Dictionary<Guid, Entry> Entries { get; set; } = new();
}
public static class Files
{
    public static T Read<T>(string path) where T : class
    {
        if (new FileInfo(path).Length > 12 * 1024 * 1024)
            throw new InvalidDataException("Oversize state");
        return Codec.Decode<T>(File.ReadAllBytes(path), false) ?? throw new InvalidDataException("Missing state");
    }
    public static void Write<T>(string path, T data)
    {
        string temp = path + ".new";
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        byte[] bytes = Codec.Encode(data, false);
        if (bytes.Length > 12 * 1024 * 1024)
            throw new InvalidDataException("Full state");
        using (var f = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            f.Write(bytes, 0, bytes.Length);
            f.Flush(true);
        }
        Codec.Publish(temp, path);
    }
}

// All mutations are serialized by the room lock. A reserved withdrawal has already
// left the shared balance. A deposit is unavailable until the native removal completes.
public sealed class Camp
{
    readonly string? path;
    readonly Dictionary<Guid, Receipt> refused = new();
    StoreData data;
    // Unsettled deposits keep their individual arrival times. Older stock is
    // never hidden merely because a faster teammate deposited one more item.
    readonly Dictionary<(string, string), SortedDictionary<long, int>> arriving = new();
    readonly Dictionary<Guid, long> reservedTime = new();
    int Hidden(string site, string item, long at)
    {
        if (!arriving.TryGetValue((site, item), out var arrivals))
            return 0;
        int n = 0;
        foreach (var pair in arrivals)
            if (pair.Key > at)
                n += pair.Value;
        return n;
    }
    void Deposit(Order o, long at)
    {
        if (at <= settled)
            return;
        var key = (o.Site, Materials.Key(o.Item, o.Extra));
        if (!arriving.TryGetValue(key, out var arrivals))
            arriving[key] = arrivals = new();
        arrivals.TryGetValue(at, out int previous);
        arrivals[at] = previous + 1;
    }
    void ApplyTiming(Order o, Result result, long at)
    {
        var key = (o.Site, Materials.Key(o.Item, o.Extra));
        if (o.Direction == Direction.Store)
        {
            if (result == Result.Done)
                Deposit(o, at);
            return;
        }
        if (result == Result.Held)
        {
            if (!arriving.TryGetValue(key, out var arrivals))
                return;
            long latest = 0;
            foreach (long stamp in arrivals.Keys)
            {
                if (stamp > at)
                    break;
                latest = stamp;
            }
            if (latest == 0)
                return; // original stock predating all unsettled deposits
            reservedTime[o.Token] = latest;
            if (--arrivals[latest] == 0)
                arrivals.Remove(latest);
            if (arrivals.Count == 0)
                arriving.Remove(key);
        }
        else if (reservedTime.TryGetValue(o.Token, out long stamp))
        {
            reservedTime.Remove(o.Token);
            if (result == Result.Cancelled)
                Deposit(o, stamp);
        }
    }
    long settled;
    public void FinalizeThrough(long until)
    {
        if (until <= settled)
            return;
        settled = until;
        foreach (var pair in arriving.ToArray())
        {
            var (key, arrivals) = (pair.Key, pair.Value);
            while (arrivals.Count > 0)
            {
                long t = arrivals.First().Key;
                if (t > until)
                    break;
                arrivals.Remove(t);
            }
            if (arrivals.Count == 0)
                arriving.Remove(key);
        }
    }
    internal bool HasReservations => data.Entries.Values.Any(entry => entry.State == Result.Held);
    public Guid World => data.World;
    public Camp(string? file = null)
    {
        path = file;
        if (file == null || !File.Exists(file))
        {
            if (file != null && File.Exists(file + ".new"))
                throw new InvalidDataException("Pending camp file");
            data = new();
            if (path != null)
                Files.Write(path, data);
        }
        else
            data = Files.Read<StoreData>(file);
        if (data.Schema is not (1 or 2) || data.World == Guid.Empty || data.Entries == null || data.Stock == null ||
           data.Stock.Count > 512 || data.Entries.Count > 24000 || data.Extra == null ||
           data.Schema == 1 && data.Extra.Count != 0 ||
           data.Extra.Any(site => !data.Stock.ContainsKey(site.Key) || site.Value == null ||
               site.Value.Any(pair => !Materials.Valid(Materials.Additional, pair.Key) || pair.Value is <= 0 or > 9999)) ||
           data.Stock.Any(s => !Room.Label(s.Key, 140) || s.Value == null || s.Value.Length != Materials.Count || s.Value.Any(x => x < 0 || x > 9999)) ||
           data.Entries.Any(e => e.Value?.Order == null || e.Key != e.Value.Order.Token ||
           e.Value.Order.World != World || !Valid(e.Value.Order) || e.Value.Order.Phase != Phase.Reserve ||
           !Compat.Defined(e.Value.State) || e.Value.State == Result.Rejected))
            throw new InvalidDataException("Invalid camp file");
        // Cross-check the materialized balance against all settled and held orders.
        // A damaged file that still happens to be valid JSON must not mint supplies.
        var replay = data.Stock.Keys.ToDictionary(k => k, k => new int[Materials.Count]);
        var other = new Dictionary<(string Site, string Card), int>();
        int held = 0;
        foreach (var entry in data.Entries.Values)
        {
            var o = entry.Order;
            if (!replay.TryGetValue(o.Site, out var counts))
                throw new InvalidDataException("Missing camp site");
            if (entry.State == Result.Held)
                held++;
            int change = o.Direction == Direction.Store ? (entry.State == Result.Done ? 1 : 0)
                : (entry.State != Result.Cancelled ? -1 : 0);
            if (o.Extra == null)
                counts[o.Item] += change;
            else
            {
                if (data.Schema == 1)
                    throw new InvalidDataException("Unsupported extra stock");
                var key = (o.Site, o.Extra);
                other.TryGetValue(key, out int previous);
                other[key] = previous + change;
            }
        }
        if (held > 32 || replay.Any(x => !x.Value.SequenceEqual(data.Stock[x.Key])) ||
            other.Any(x => x.Value != ExtraCount(x.Key.Site, x.Key.Card)) ||
            other.Count(x => x.Value > 0) != data.Extra.Sum(x => x.Value.Count))
            throw new InvalidDataException("Camp balance mismatch");
    }
    public static bool Valid(Order o) => o.Token != Guid.Empty && o.World != Guid.Empty &&
        Room.Label(o.Site, 140) && Room.Label(o.Character, 96) &&
        Materials.Valid(o.Item, o.Extra) && Compat.Defined(o.Direction) && Compat.Defined(o.Phase);
    int ExtraCount(string site, string card) =>
        data.Extra.TryGetValue(site, out var bin) && bin.TryGetValue(card, out var count) ? count : 0;
    int Available(Order o) => o.Extra != null ? ExtraCount(o.Site, o.Extra) :
        data.Stock.TryGetValue(o.Site, out var stock) ? stock[o.Item] : 0;
    CargoPage? Window(Reading r, long at)
    {
        if (r.StockPage is not int wanted) return null;
        if (!data.Extra.TryGetValue(r.Site, out var extra)) return new(0, 1, Array.Empty<CargoLine>());
        var visible = extra.Select(pair => new CargoLine(pair.Key, pair.Value - Hidden(r.Site, pair.Key, at)))
            .Where(line => line.Count > 0).OrderBy(line => line.Card, StringComparer.Ordinal).ToArray();
        int pages = Math.Max(1, (visible.Length + CargoPage.Size - 1) / CargoPage.Size);
        int page = Compat.Clamp(wanted, 0, pages - 1);
        return new(page, pages, visible.Skip(page * CargoPage.Size).Take(CargoPage.Size).ToArray());
    }
    public CampView Read(Reading r, long at)
    {
        Receipt? a = null;
        if (r.Move is { } o)
            a = Process(o, r, at);
        var counts = data.Stock.TryGetValue(r.Site, out var bin) ? (int[])bin.Clone() : new int[Materials.Count];
        for (int i = 0; i < counts.Length; i++)
            if (counts[i] > 0)
                counts[i] -= Hidden(r.Site, Materials.Id(i), at);
        return new(World, counts, a, r.Site, Window(r, at));
    }
    Receipt Process(Order o, Reading r, long at)
    {
        Receipt Reject(string why) => new(o.Token, Result.Rejected, why);
        if (!Valid(o) || o.World != World || o.Character != r.Character)
            return Reject("Wrong camp or player");
        if (o.Phase != Phase.Cancel && refused.TryGetValue(o.Token, out var previous))
            return previous;
        Receipt Decline(string why)
        {
            if (refused.Count >= 2048)
                refused.Remove(refused.Keys.First());
            return refused[o.Token] = Reject(why);
        }
        bool known = data.Entries.TryGetValue(o.Token, out var old);
        if (known)
        {
            if (old!.Order != o with
            {
                Phase = Phase.Reserve
            })
                return Reject("Order changed");
            if (old.State != Result.Held || o.Phase == Phase.Reserve)
                return new(o.Token, old.State, "Recorded");
        }
        else
        {
            // A cancellation may arrive before the original reservation after a reconnect.
            // Persist it without refunding anything, so a delayed packet can never hold stock.
            if (o.Phase == Phase.Commit)
                return Reject("No reservation");
            if (data.Entries.Count >= 24000 || (!data.Stock.ContainsKey(o.Site) && data.Stock.Count >= 512))
                return Decline("Camp full");
            if (o.Phase == Phase.Reserve)
            {
                if (o.Site != r.Site || r.Job == Job.Travel || r.Action?.Away == true)
                    return Decline("Return to camp");
                if (o.Direction == Direction.Take && Available(o) > 0 &&
                   Available(o) <= Hidden(o.Site, Materials.Key(o.Item, o.Extra), at))
                    return Decline("Catch up first");
                if (data.Entries.Values.Count(x => x.State == Result.Held) >= 32)
                    return Decline("Resolve pending orders");
            }
        }
        int[] current = data.Stock.TryGetValue(o.Site, out var bins) ? bins : new int[Materials.Count];
        int before = Available(o);
        int change = (o.Direction, o.Phase) switch
        {
            (Direction.Take, Phase.Reserve) => -1,
            (Direction.Take, Phase.Cancel) when known => 1,
            (Direction.Store, Phase.Commit) => 1,
            _ => 0
        };
        if (before + change < 0)
            return Decline("Item already taken");
        if (!known && o.Phase == Phase.Reserve && o.Direction == Direction.Store && before >= 9900)
            return Decline("Stack full");
        if (before + change > 9999)
            return Reject("Stack full");
        Result result = o.Phase switch
        {
            Phase.Reserve => Result.Held,
            Phase.Commit => Result.Done,
            _ => Result.Cancelled
        };
        var next = new StoreData
        {
            Schema = o.Extra == null ? data.Schema : 2, World = World,
            Stock = new(data.Stock), Extra = new(data.Extra), Entries = new(data.Entries)
        };
        var stock = (int[])current.Clone();
        if (o.Extra == null)
            stock[o.Item] += change;
        else if (change != 0)
        {
            var extras = data.Extra.TryGetValue(o.Site, out var source) ?
                new Dictionary<string, int>(source) : new Dictionary<string, int>();
            if (before + change == 0) extras.Remove(o.Extra);
            else extras[o.Extra] = before + change;
            if (extras.Count == 0) next.Extra.Remove(o.Site);
            else next.Extra[o.Site] = extras;
        }
        next.Stock[o.Site] = stock;
        next.Entries[o.Token] = new(o with
        {
            Phase = Phase.Reserve
        }, result);
        if (path != null)
            try
            {
                Files.Write(path, next);
            }
            catch { return known ? Reject("Host storage error") : Decline("Host storage error"); }
        data = next;
        refused.Remove(o.Token);
        ApplyTiming(o, result, at);
        return new(o.Token, result, result.ToString());
    }
}
