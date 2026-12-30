// SPDX-License-Identifier: GPL-3.0-only
using Island;
using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
public static partial class Tests
{
    static int passes;
    static DirectoryInfo TempFolder(string prefix) =>
        Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), prefix + Guid.NewGuid().ToString("N")));
    static void Ok(bool yes, string what)
    {
        if (!yes)
            throw new Exception("FAIL " + what);
        Console.WriteLine("PASS " + what);
        passes++;
    }
    static void Throws(Action action, string what)
    {
        try
        {
            action();
        }
        catch (Exception e) when (e is Refused or InvalidDataException or EndOfStreamException) { Ok(true, what); return; }
        throw new Exception("FAIL " + what);
    }
    static Reading R(long t = 0, string loc = "Beach", Job j = Job.Work, int left = 0, bool effects = true) => new("player", "Hunter", loc, loc, t, 96, 4, j, left, effects);
    static void Core()
    {
        Guid a = Guid.NewGuid(), b = Guid.NewGuid(), c = Guid.NewGuid(), d = Guid.NewGuid();
        var r = new Room(a, R(), 0);
        var v = r.Step(a, R(12), 1);
        Ok(v.Credit == 0 && v.Confirmed == 12, "solo time never grants relief");
        r.Step(b, R(600), 2);
        v = r.Step(a, R(28), 3);
        Ok(v.Frontier == 28 && v.Confirmed == 12, "faster player leaves a work window");
        v = r.Step(b, R(608, left: 20), 4);
        Ok(v.Confirmed == 20 && v.Frontier == 28 && v.Target == 40 && v.Credit == 16, "elapsed overlap and parallel work budget");
        v = r.Step(b, R(616), 5);
        Ok(v.Confirmed == 28 && v.Credit == 32, "catch up without summing simultaneous jobs");
        var l = new Ledger();
        Ok(l.Accept(v, R(), 16) == 2 && l.Accept(v, R(), 16) == 0, "duplicate snapshots pay only once");
        Throws(() => new Ledger().Accept(v with { Credit = 500 }, R(), 16), "impossible credit blocked");
        r.Step(c, R(0, "Jungle"), 6);
        r.Step(d, R(), 6);
        r.Step(a, R(32), 7);
        r.Step(b, R(620), 8);
        r.Step(c, R(4, "Jungle"), 9);
        v = r.Step(d, R(4), 10);
        Ok(v.Credit == 12 && r.Step(c, R(4, "Jungle"), 10).Credit == 0, "three nearby survivors and one alone");
        Throws(() => r.Step(Guid.NewGuid(), R(), 10), "room cap includes host");
        Throws(() => r.Step(b, R(600), 10), "rollback blocked");
        Throws(() => r.Step(b, R(640) with { Character = "Other" }, 11), "character swap blocked");
        Throws(() => r.Step(b, R(640) with { Scale = 2 }, 11), "incompatible mini ticks blocked");
        r.Step(c, R(8), 12);
        r.Step(a, R(36), 12);
        r.Step(b, R(624), 12);
        v = r.Step(d, R(8), 12);
        Ok(v.Credit == 24 && r.Step(c, R(8), 12).Credit == 0, "travel segment earns no bonus");
        r.Step(c, R(12), 13);
        r.Step(a, R(40), 13);
        r.Step(b, R(628), 13);
        v = r.Step(d, R(12), 13);
        Ok(v.Credit == 40, "four-player benefit capped at normal growth");
        r = new(a, R(0, "A", Job.Talk, 8), 0);
        r.Step(b, R(0, "A", Job.Talk, 8), 0);
        r.Step(a, R(4, "A", Job.Talk, 4), 1);
        v = r.Step(b, R(4, "A", Job.Talk, 4), 2);
        Ok(v.Credit == 24, "mutual talk over real elapsed time");
        r.Step(a, R(8, "A", Job.Talk), 3);
        v = r.Step(b, R(8, "A", Job.Talk, effects: false), 4);
        Ok(v.Credit == 24, "turning effects off prevents reward");
        r.Step(a, R(12, "A"), 5);
        v = r.Step(a, R(12, "A"), 21005);
        Ok(v.Confirmed == 12 && v.Members.Length == 1 && v.Credit == 48, "expired player no longer blocks or grants credit");
        r = new(a, R(0, "A", Job.Talk, 8), 0);
        r.Step(b, R(0, "A", Job.Talk, 2), 0);
        r.Step(a, R(8, "A", Job.Talk), 1);
        v = r.Step(b, R(8, "A", Job.Talk), 2);
        Ok(v.Credit == 24, "talk ends when either budget expires");
        r = new(a, R(), 0);
        r.Step(b, R(), 1);
        r.Step(a, R(20), 2);
        r.Step(c, R(), 3);
        v = r.Step(b, R(20), 4);
        Ok(v.Credit == 40 && r.Step(c, R(), 5).Credit == 0, "late joins cannot earn retroactive credit");
        r.Step(a, R(24), 6);
        v = r.Step(b, R(24), 7);
        v = r.Step(c, R(4), 8);
        Ok(v.Credit == 12 && v.Confirmed == 24, "new member participates at frontier");
        Ok(Wire.Local(IPAddress.Loopback) && Wire.Local(IPAddress.Parse("192.168.2.1")) && !Wire.Local(IPAddress.Parse("8.8.8.8")), "only private IPv4 or loopback");
        Throws(() => Wire.Validate(v with { Members = Array.Empty<Member>() }), "malformed view blocked");
        Throws(() => Wire.Read<Request>(new MemoryStream(new byte[] { 0, 0, 64, 1 }), default).GetAwaiter().GetResult(), "oversized frame blocked");
        Throws(() => Wire.Read<Request>(new MemoryStream(new byte[] { 0, 0, 0, 12, 10 }), default).GetAwaiter().GetResult(), "incomplete packet blocked");
        var rand = new Random(2441);
        for (int trial = 0; trial < 100; trial++)
        {
            Guid[] keys = { a, b, c, d };
            var state = new int[4];
            r = new(a, R(), 0);
            foreach (var k in keys)
                r.Step(k, R(), 0);
            for (int i = 0; i < 200; i++)
            {
                int idx = rand.Next(4);
                state[idx] += rand.Next(5);
                var next = r.Step(keys[idx], R(state[idx]), i);
                if (next.Confirmed != state.Min() || next.Frontier != state.Max() || next.Credit != state.Min() * 4)
                    throw new Exception("timeline mismatch");
            }
        }
        Ok(true, "20,000 randomized four-player timeline updates");
    }
    static async Task Until(Func<bool> ready, int ms = 15000)
    {
        var clock = Stopwatch.StartNew();
        while (!ready())
        {
            if (clock.ElapsedMilliseconds > ms)
                throw new TimeoutException("wait failed");
            await Task.Delay(50);
        }
    }
    static async Task Network()
    {
        using var host = new Server(R(), IPAddress.Loopback, 0);
        Peer New(string code = null) => new Peer(R(), IPAddress.Loopback, code ?? host.Code, host.Port, host.Identity);
        using var wrong = New("000000");
        await Until(() => wrong.Worker.IsCompleted);
        Ok(wrong.Status == "Wrong code", "real TCP wrong code refused");
        using var p1 = New();
        using var p2 = New();
        using var p3 = New();
        await Until(() => new[] { p1, p2, p3 }.All(p => p.Snapshot?.Members.Length == 4));
        var v = host.Publish(R());
        Ok(v.Members.Length == 4 && v.Members.Select(m => m.Slot).Distinct().Count() == 4, "real TCP host plus three clients");
        using var extra = New();
        await Until(() => extra.Worker.IsCompleted);
        Ok(extra.Status == "Room full", "real TCP fifth player refused");
        host.Publish(R(12));
        p1.Publish(R(4) with
        {
            Call = Signal.Water
        });
        p2.Publish(R(12));
        p3.Publish(R(8));
        await Until(() => host.Publish(R(12)).Confirmed == 4);
        Ok(host.Publish(R(12)).Frontier == 12, "real TCP parallel progress 12 / 4 / 12 / 8");
        Ok(host.Publish(R(12)).Members.Count(m => m.Call == Signal.Water) == 1, "team signal delivered via TCP");
        p1.Publish(R(12));
        p3.Publish(R(12));
        await Until(() => new[] { p1, p2, p3 }.All(p => p.Snapshot?.Credit == 48));
        Ok(host.Publish(R(12)).Credit == 48, "all four receive same overlap");
        using (var broken = new TcpClient())
        {
            await broken.ConnectAsync(IPAddress.Loopback, host.Port);
            await broken.GetStream().WriteAsync(new byte[] { 0x7f, 0xff, 0xff, 0xff }, 0, 4);
        }
        await Task.Delay(200);
        Ok(host.Publish(R(12)).Members.Length == 4, "malformed client isolated");
        p2.Dispose();
        await Until(() => host.Publish(R(12)).Members.Length == 3);
        using var replacement = New();
        await Until(() => replacement.Snapshot?.Members.Length == 4);
        Ok(replacement.Snapshot.Credit == 0, "clean leave and replacement without credit transfer");
        // Abrupt transport loss followed by a reconnect using the same session key.
        replacement.Dispose();
        await Until(() => host.Publish(R(12)).Members.Length == 3);
        var key = Guid.NewGuid();
        async Task<View> Once(long time)
        {
            using var socket = new TcpClient();
            using var timeout = new CancellationTokenSource(4000);
            await socket.ConnectAsync(IPAddress.Loopback, host.Port, timeout.Token);
            using var tls = await Transport.Connect(socket, host.Identity, _ => { }, timeout.Token);
            await Wire.Write(tls, new Request(Wire.Version, host.Code, key, R(time)), timeout.Token);
            var ans = await Wire.Read<Answer>(tls, timeout.Token);
            return ans.View ?? throw new Exception(ans.Error);
        }
        var first = await Once(100);
        await Task.Delay(360);
        var second = await Once(104);
        Ok(first.Slot == second.Slot && second.Members.Single(m => m.Slot == first.Slot).At == 16, "abrupt disconnect resumes the same seat");
    }
    public static async Task Main(string[] args)
    {
        try
        {
            await Run(args);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            Environment.ExitCode = 1;
        }
    }

    static async Task Run(string[] args)
    {
#if ISLAND_DESKTOP
        if (args.Length == 2 && args[0] == "schema")
        {
            Schema.Write(args[1]);
            return;
        }
        if (args.Length == 2 && args[0] == "api")
        {
            Contracts.Check(args[1]);
            return;
        }
#endif
        if (args.Length == 1 && args[0] == "interface")
        {
            NativeMenuCases();
            return;
        }
        if (args.Length == 2 && args[0] == "catalogue")
        {
            await CatalogueTeam(args[1]);
            return;
        }
        if (args.Length == 1 && args[0] == "catalogue")
        {
            await RunCatalogue();
            return;
        }
        if (args.Length == 3 && args[0] is "flow" or "fallback")
        {
            GameFlow.Run(args[1], int.Parse(args[2]), args[0] == "flow");
            return;
        }
        if (args.Length == 3 && args[0] == "four")
        {
            FourPlayer(args[1], int.Parse(args[2]));
            return;
        }
#if ISLAND_DESKTOP
        await DesktopFrames();
#endif
        Core();
        ScheduleCases();
        RandomTimeline.Validate();
        await Network();
        GameTests();
        await Camps();
        SaveCases();
        await Hardening();
        ActionCases();
        await LanguageTests();
        Ordering();
        await SupplyCases();
        await SecureSessions();
        await LeaveGuardCases();
        await CharacterCases();
        BookCases();
        FieldNotesCases();
        PlanCases();
        await GoalCases();
        await MoreCases();
        NativeMenuCases();
        Console.WriteLine("COOP_TESTS_PASS " + passes);
    }
    static partial void GameTests();
}
