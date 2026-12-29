// SPDX-License-Identifier: GPL-3.0-only
using System.Text.Json;
using System.Text.Json.Serialization;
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
public sealed record Order([property: JsonRequired] Guid Token, [property: JsonRequired] Guid World, [property: JsonRequired] string Site, [property: JsonRequired] string Character, [property: JsonRequired] int Item, [property: JsonRequired] Direction Direction, [property: JsonRequired] Phase Phase);
public sealed record Receipt(Guid Token, Result State, string Note);
public sealed record SceneInfo(string Weather, string Buildings, string Project);
public sealed record CampView(Guid Id, int[] Stock, Receipt? Receipt, string Site);
public sealed record Entry([property: JsonRequired] Order Order, [property: JsonRequired] Result State);
public sealed class StoreData
{
    [JsonRequired] public int Schema { get; set; } = 1;
    [JsonRequired] public Guid World { get; set; } = Guid.NewGuid();
    [JsonRequired] public Dictionary<string, int[]> Stock { get; set; } = new();
    [JsonRequired] public Dictionary<Guid, Entry> Entries { get; set; } = new();
}
public static class Files
{
    public static T Read<T>(string path) where T : class
    {
        if (new FileInfo(path).Length > 12 * 1024 * 1024)
            throw new InvalidDataException("Oversize state");
        return JsonSerializer.Deserialize<T>(File.ReadAllBytes(path)) ?? throw new InvalidDataException("Missing state");
    }
    public static void Write<T>(string path, T data)
    {
        string temp = path + ".new";
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(data);
        if (bytes.Length > 12 * 1024 * 1024)
            throw new InvalidDataException("Full state");
        using (var f = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            f.Write(bytes);
            f.Flush(true);
        }
        File.Move(temp, path, true);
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
    readonly Dictionary<(string, int), SortedDictionary<long, int>> arriving = new();
    readonly Dictionary<Guid, long> reservedTime = new();
    int Hidden(string site, int item, long at)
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
        var key = (o.Site, o.Item);
        if (!arriving.TryGetValue(key, out var arrivals))
            arriving[key] = arrivals = new();
        arrivals[at] = arrivals.GetValueOrDefault(at) + 1;
    }
    void ApplyTiming(Order o, Result result, long at)
    {
        var key = (o.Site, o.Item);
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
        else if (reservedTime.Remove(o.Token, out long stamp) && result == Result.Cancelled)
        {
            Deposit(o, stamp);
        }
    }
    long settled;
    public void FinalizeThrough(long until)
    {
        if (until <= settled)
            return;
        settled = until;
        foreach (var (key, arrivals) in arriving.ToArray())
        {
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
        if (data.Schema != 1 || data.World == Guid.Empty || data.Entries == null || data.Stock == null ||
           data.Stock.Count > 512 || data.Entries.Count > 24000 ||
           data.Stock.Any(s => !Room.Label(s.Key, 140) || s.Value == null || s.Value.Length != Materials.Count || s.Value.Any(x => x < 0 || x > 9999)) ||
           data.Entries.Any(e => e.Value?.Order == null || e.Key != e.Value.Order.Token ||
           e.Value.Order.World != World || !Valid(e.Value.Order) || e.Value.Order.Phase != Phase.Reserve ||
           !Enum.IsDefined(e.Value.State) || e.Value.State == Result.Rejected))
            throw new InvalidDataException("Invalid camp file");
        // Cross-check the materialized balance against all settled and held orders.
        // A damaged file that still happens to be valid JSON must not mint supplies.
        var replay = data.Stock.Keys.ToDictionary(k => k, k => new int[Materials.Count]);
        int held = 0;
        foreach (var entry in data.Entries.Values)
        {
            var o = entry.Order;
            if (!replay.TryGetValue(o.Site, out var counts))
                throw new InvalidDataException("Missing camp site");
            if (entry.State == Result.Held)
                held++;
            if (o.Direction == Direction.Store && entry.State == Result.Done)
                counts[o.Item]++;
            if (o.Direction == Direction.Take && entry.State != Result.Cancelled)
                counts[o.Item]--;
        }
        if (held > 32 || replay.Any(x => !x.Value.SequenceEqual(data.Stock[x.Key])))
            throw new InvalidDataException("Camp balance mismatch");
    }
    public static bool Valid(Order o) => o.Token != Guid.Empty && o.World != Guid.Empty &&
        Room.Label(o.Site, 140) && Room.Label(o.Character, 96) &&
        o.Item >= 0 && o.Item < Materials.Count && Enum.IsDefined(o.Direction) && Enum.IsDefined(o.Phase);
    public CampView Read(Reading r, long at)
    {
        Receipt? a = null;
        if (r.Move is { } o)
            a = Process(o, r, at);
        var counts = data.Stock.TryGetValue(r.Site, out var bin) ? (int[])bin.Clone() : new int[Materials.Count];
        for (int i = 0; i < counts.Length; i++)
            if (counts[i] > 0)
                counts[i] -= Hidden(r.Site, i, at);
        return new(World, counts, a, r.Site);
    }
    Receipt Process(Order o, Reading r, long at)
    {
        Receipt Reject(string why) => new(o.Token, Result.Rejected, why);
        if (!Valid(o) || o.World != World || o.Character != r.Character)
            return Reject("Wrong camp / player");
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
                if (o.Direction == Direction.Take && data.Stock.TryGetValue(o.Site, out var existing) && existing[o.Item] > 0 &&
                   existing[o.Item] <= Hidden(o.Site, o.Item, at))
                    return Decline("Catch up first");
                if (data.Entries.Values.Count(x => x.State == Result.Held) >= 32)
                    return Decline("Resolve pending orders");
            }
        }
        int[] current = data.Stock.TryGetValue(o.Site, out var bins) ? bins : new int[Materials.Count];
        var item = o.Item;
        int change = (o.Direction, o.Phase) switch
        {
            (Direction.Take, Phase.Reserve) => -1,
            (Direction.Take, Phase.Cancel) when known => 1,
            (Direction.Store, Phase.Commit) => 1,
            _ => 0
        };
        if (current[item] + change < 0)
            return Decline("Item already taken");
        if (!known && o.Phase == Phase.Reserve && o.Direction == Direction.Store && current[item] >= 9900)
            return Decline("Stack full");
        if (current[item] + change > 9999)
            return Reject("Stack full");
        Result result = o.Phase switch
        {
            Phase.Reserve => Result.Held,
            Phase.Commit => Result.Done,
            _ => Result.Cancelled
        };
        var next = new StoreData { World = World, Stock = new(data.Stock), Entries = new(data.Entries) };
        var stock = (int[])current.Clone();
        stock[item] += change;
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
