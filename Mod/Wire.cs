// SPDX-License-Identifier: GPL-3.0-only
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
namespace Island;

public sealed record Request(int Version, string Pin, Guid Key, Reading Data, bool Leave = false, Guid Expected = default);
public sealed record Answer(string? Error, View? View);
public static class Wire
{
    public const int Port = 41835, Version = 7;
    public static bool Local(IPAddress ip)
    {
        var b = ip.GetAddressBytes();
        return b.Length == 4 && (b[0] == 10 || b[0] == 127 || (b[0] == 192 && b[1] == 168) || (b[0] == 172 && b[1] >= 16 && b[1] <= 31));
    }
    public static string Address() => Addresses().FirstOrDefault() ?? "LAN IPv4";
    internal static string[] Addresses()
    {
        var addresses = new List<(int Priority, IPAddress Address)>();
        try
        {
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                try
                {
                    if (n.OperationalStatus is not (OperationalStatus.Up or OperationalStatus.Unknown))
                        continue;
                    var properties = n.GetIPProperties();
                    int priority = n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211 ||
                        n.Name.StartsWith("wlan", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                    try
                    {
                        if (properties.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork))
                            priority += 2;
                    }
                    catch { /* Gateway information can be unavailable in Wine. */ }
                    foreach (var a in properties.UnicastAddresses)
                        if (Local(a.Address) && !IPAddress.IsLoopback(a.Address))
                            addresses.Add((priority, a.Address));
                }
                catch { /* A disconnected adapter must not hide the live ones. */ }
            }
        }
        catch { /* The host can still read the address from system settings. */ }
        return addresses.OrderByDescending(a => a.Priority).Select(a => a.Address.ToString()).Distinct().ToArray();
    }
    public static async Task<T> Read<T>(Stream stream, CancellationToken ct)
    {
        var header = new byte[4];
        await stream.ReadExactlyAsync(header, ct).ConfigureAwait(false);
        int length = IPAddress.NetworkToHostOrder(BitConverter.ToInt32(header, 0));
        if (length is < 2 or > 12288)
            throw new InvalidDataException();
        byte[] raw = new byte[length];
        await stream.ReadExactlyAsync(raw, ct).ConfigureAwait(false);
        return Codec.Decode<T>(raw, true) ?? throw new InvalidDataException();
    }
    public static async Task Write<T>(Stream stream, T value, CancellationToken ct)
    {
        byte[] raw = Codec.Encode(value, true);
        if (raw.Length > 12288)
            throw new InvalidDataException();
        var header = BitConverter.GetBytes(IPAddress.HostToNetworkOrder(raw.Length));
        await stream.WriteAsync(header, 0, header.Length, ct).ConfigureAwait(false);
        await stream.WriteAsync(raw, 0, raw.Length, ct).ConfigureAwait(false);
    }
    public static void Validate(View? v)
    {
        if (v == null || v.Room == Guid.Empty || v.Members == null || v.Members.Length is < 1 or > 4 ||
           v.Credit < 0 || v.Confirmed < 0 || v.Confirmed > v.Frontier || v.Frontier > v.Target || v.Target > 1000000000000L)
            throw new InvalidDataException();
        var slots = new HashSet<int>();
        foreach (var m in v.Members)
            if (m == null || m.Slot is < 1 or > 4 || !slots.Add(m.Slot) || !Room.Label(m.Who, 32) || !Room.Label(m.Where, 32) ||
               !Goal.Valid(m.Target, m.Helping) || m.Target != null && m.Need != null ||
               !RoleInfo.Valid(m.Role) || !SupplyNeed.Valid(m.Need) || !Room.ReportOk(m.Scene) || !Room.ActivityOk(m.Action, 4096 * 256) || m.Left < (m.Action?.Remaining ?? 0) || !Compat.Defined(m.Job) || !Compat.Defined(m.Call) || m.At < v.Confirmed || m.At > v.Frontier || m.Left < 0 || m.At + m.Left > v.Target)
                throw new InvalidDataException();
        foreach (var m in v.Members)
            if (m.Target != null && v.Members.Count(p => p.Target?.Token == m.Target.Token) != 1 ||
                m.Helping != null && !v.Members.Any(p => p.Online && p.Slot != m.Slot && p.Target?.Token == m.Helping))
                throw new InvalidDataException();
        if (v.Camp is { } c)
        {
            if (!CargoPage.Valid(c.More) || c.Id == Guid.Empty || c.Stock == null || c.Stock.Length != Materials.Count || c.Stock.Any(n => n is < 0 or > 9999) ||
               !Room.Label(c.Site, 140) || c.Receipt is { } a && (a.Token == Guid.Empty || !Compat.Defined(a.State)
                 || a.Note is not { Length: > 0 and <= 64 } || a.Note.Any(x => char.IsControl(x) || x == '<' || x == '>')))
                throw new InvalidDataException();
        }
        if (!slots.Contains(v.Slot) || !slots.Contains(1) || v.Members.Min(m => m.At) != v.Confirmed ||
           v.Members.Max(m => m.At) != v.Frontier || v.Members.Max(m => m.At + m.Left) != v.Target)
            throw new InvalidDataException();
    }
}

public sealed class Server : IDisposable
{
    readonly TcpListener listener;
    readonly CancellationTokenSource stop = new();
    readonly Guid host = Guid.NewGuid();
    readonly Room room;
    readonly RoomCertificate certificate;
    readonly LoginLimit login = new();
    public string Identity
    {
        get;
    }
    readonly HashSet<Guid> connected = new();
    int count;
    public string Code { get; } = Transport.NewCode();
    public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;
    public string? Fault;
    public Server(Reading initial, IPAddress bind, int port = Wire.Port, Camp? storage = null)
    {
        room = new(host, initial, Room.Now, storage);
        listener = new(bind, port);
        certificate = Transport.NewCertificate();
        try
        {
            Identity = Transport.Thumbprint(certificate);
            listener.Start(8);
            _ = Accept(stop.Token);
        }
        catch { certificate.Dispose(); listener.Stop(); throw; }
    }
    public View Publish(Reading r) => room.Step(host, r, Room.Now);
    async Task Accept(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                var tcp = await listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
                if (tcp.Client.RemoteEndPoint is not IPEndPoint ep || !Wire.Local(ep.Address) || Volatile.Read(ref count) >= 8)
                {
                    tcp.Dispose();
                    continue;
                }
                Interlocked.Increment(ref count);
                _ = Serve(tcp, ep.Address, ct);
            }
        }
        catch (Exception) { if (!ct.IsCancellationRequested) Volatile.Write(ref Fault, "Host listener stopped"); }
    }
    async Task Serve(TcpClient tcp, IPAddress address, CancellationToken ct)
    {
        Guid key = Guid.Empty;
        try
        {
            tcp.NoDelay = true;
            using var handshake = CancellationTokenSource.CreateLinkedTokenSource(ct);
            handshake.CancelAfter(8000);
            using var stream = await Transport.Accept(tcp, certificate, handshake.Token).ConfigureAwait(false);
            handshake.CancelAfter(Timeout.Infinite);
            while (!ct.IsCancellationRequested)
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(key == Guid.Empty ? 4000 : 8000);
                var token = timeout.Token;
                using var abort = token.Register(tcp.Close);
                Request q = await Wire.Read<Request>(stream, token).ConfigureAwait(false);
                Answer a;
                try
                {
                    if (q.Version != Wire.Version)
                        throw new Refused("Version mismatch");
                    if (key == Guid.Empty)
                        login.Check(address, q.Pin == Code, Room.Now);
                    if (q.Pin != Code || q.Key == Guid.Empty || q.Key == host)
                        throw new Refused("Wrong code");
                    if (key == Guid.Empty)
                    {
                        lock (connected)
                            if (!connected.Add(q.Key))
                                throw new Refused("Already connected");
                        key = q.Key;
                    }
                    if (q.Key != key)
                        throw new Refused("Session mismatch");
                    if (q.Leave)
                    {
                        room.Leave(key);
                        return;
                    }
                    a = new(null, room.Step(key, q.Data, Room.Now, q.Expected));
                }
                catch (Refused e) { a = new(e.Message, null); }
                await Wire.Write(stream, a, token).ConfigureAwait(false);
                if (a.Error != null)
                    return;
                await Task.Delay(80, ct).ConfigureAwait(false);
            }
        }
        catch (Exception) { } // isolate truncated or disconnected clients
        finally
        {
            lock (connected)
                connected.Remove(key);
            tcp.Dispose();
            Interlocked.Decrement(ref count);
        }
    }
    internal LeaveRisk RequestLeave(LeaveRisk accepted) => room.RequestLeave(accepted);
    public void Dispose()
    {
        room.Finish();
        stop.Cancel();
        listener.Stop();
        certificate.Dispose();
    }
}

public sealed partial class Peer : IDisposable
{
    readonly Guid key = Guid.NewGuid();
    readonly CancellationTokenSource cancel = new();
    readonly IPAddress address;
    readonly int port;
    readonly string pin;
    // A rapid change of location or a short Talk plan must survive a slow round trip.
    // Keep distinct readings until the host acknowledges them, with bounded memory.
    readonly Queue<Reading> changes = new();
    Reading latest;
    volatile View? result;
    volatile string status = "Connecting";
    long published;
    volatile bool leaving;
    public View? Snapshot => result;
    public string Status => status;
    public Task Worker
    {
        get;
    }
    public Peer(Reading initial, IPAddress ip, string code, int port = Wire.Port, string? verified = null)
    {
        if (!Wire.Local(ip) || code.Length != 6 || code.Any(c => !(c >= '0' && c <= '9')))
            throw new Refused("Check LAN IP or code");
        if (verified != null && (verified.Length != 64 || !verified.All(Compat.HexDigit)))
            throw new Refused("Invalid fingerprint");
        trusted = verified;
        address = ip;
        pin = code;
        this.port = port;
        latest = initial;
        published = Room.Now;
        changes.Enqueue(initial);
        Worker = Task.Run(Run);
    }
    public void Publish(Reading r)
    {
        lock (changes)
        {
            if (r != latest)
            {
                // A guest may continue playing while checking the room code.
                // Their first sample starts at consent. Pre-join time gives no credit.
                if (trusted == null)
                    changes.Clear();
                if (changes.Count >= 96)
                    throw new Refused("Slow connection - rejoin");
                changes.Enqueue(r);
                latest = r;
            }
            Interlocked.Exchange(ref published, Room.Now);
        }
    }
    async Task Run()
    {
        var ct = cancel.Token;
        int retries = 0;
        try
        {
            while (!ct.IsCancellationRequested && !leaving)
            {
                try
                {
                    using var tcp = new TcpClient(AddressFamily.InterNetwork) { NoDelay = true };
                    using (var connect = CancellationTokenSource.CreateLinkedTokenSource(ct))
                    {
                        connect.CancelAfter(3500);
                        await tcp.ConnectAsync(address, port, connect.Token).ConfigureAwait(false);
                    }
                    using var stream = await ConnectSecure(tcp, ct).ConfigureAwait(false);
                    if (stream == null)
                        continue;
                    while (!ct.IsCancellationRequested)
                    {
                        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        timeout.CancelAfter(6500);
                        using var abort = timeout.Token.Register(tcp.Close);
                        bool exit = leaving;
                        if (!exit && Room.Now - Interlocked.Read(ref published) > 6500)
                            throw new IOException();
                        Reading outgoing;
                        lock (changes)
                            outgoing = changes.Count > 0 ? changes.Peek() : latest;
                        await Wire.Write(stream, new Request(Wire.Version, pin, key, outgoing, exit, result?.Room ?? Guid.Empty), timeout.Token).ConfigureAwait(false);
                        if (exit)
                            return;
                        var ans = await Wire.Read<Answer>(stream, timeout.Token).ConfigureAwait(false);
                        if (ans.Error != null)
                        {
                            if (ans.Error == "Already connected" && retries < 4)
                                throw new IOException();
                            status = ans.Error switch
                            {
                                "Room full" or "Wrong code" or "Clock incompatible" or "Clock reversed - rejoin" or "Wait for teammates"
                                 or "Character changed" or "Version mismatch" or "Host paused" or "Room changed - rejoin"
                                 or "Try again in 30s" or "Seat expired - rejoin" => ans.Error,
                                _ => "Join refused"
                            };
                            return;
                        }
                        Wire.Validate(ans.View);
                        if (result != null && (result.Room != ans.View!.Room || result.Slot != ans.View.Slot || result.Credit > ans.View.Credit))
                        {
                            status = "Room changed - rejoin";
                            return;
                        }
                        result = ans.View;
                        status = "Online";
                        retries = 0;
                        bool catchUp;
                        lock (changes)
                        {
                            if (changes.Count > 0 && ReferenceEquals(changes.Peek(), outgoing))
                                changes.Dequeue();
                            catchUp = changes.Count > 0;
                        }
                        await Task.Delay(catchUp ? 85 : 200, ct).ConfigureAwait(false);
                    }
                }
                catch (Refused e) { status = e.Message; return; }
                catch (Exception) when (!ct.IsCancellationRequested)
                {
                    if (++retries > 4)
                    {
                        status = "Disconnected";
                        return;
                    }
                    status = "Retry " + retries;
                    await Task.Delay(800, ct).ConfigureAwait(false);
                }
            }
        }
        catch (Exception) { status = "Stopped"; }
    }
    public void Dispose()
    {
        leaving = true;
        cancel.CancelAfter(600);
    }
}
