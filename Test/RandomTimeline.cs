// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Island;

/// <summary>
/// Compare the interval sweep to an independent per-mini-tick model with
/// deterministic random activities, packet duplication and guest delays.
/// </summary>
internal static class RandomTimeline
{
    record Slice(string Site, bool Talk, bool Effects);
    public static void Validate()
    {
        const int horizon = 432;
        int processed = 0;
        var rng = new Random(57483);
        for (int world = 0; world < 250; world++)
        {
            long now = 0;
            var ids = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToArray();
            var slices = new Slice[4, horizon];
            long[] expected = new long[4];
            var inputs = Enumerable.Range(0, 4).Select(_ => new Queue<Reading>()).ToArray();
            Reading First(int id) => new("role" + id, "Survivor" + id, "Beach", "Beach", id * 2500, 96, 4, Job.Work, 0, false);
            var room = new Room(ids[0], First(0), now);
            for (int id = 0; id < 4; id++)
            {
                room.Step(ids[id], First(id), now++);
                int t = 0;
                while (t < horizon)
                {
                    string here = rng.Next(5) == 0 ? "Cliff" : "Beach";
                    bool talk = rng.Next(4) == 0;
                    bool opted = rng.Next(6) != 0;
                    bool interrupted = rng.Next(12) == 0;
                    bool outside = rng.Next(10) == 0;
                    bool moving = rng.Next(8) == 0;
                    var work = moving ? Job.Travel : talk ? Job.Talk : Job.Gather;
                    int budget = rng.Next(18);
                    int dt = Math.Min(horizon - t, 1 + rng.Next(15));
                    long clock = First(id).Clock + t;
                    var a = First(id) with
                    {
                        Clock = clock,
                        Site = here,
                        Where = here,
                        Job = work,
                        Effects = opted,
                        Action = outside ? new ActivityInfo("Away", dt, dt, true) : null,
                        Left = budget
                    };
                    var b = a with
                    {
                        Clock = clock + dt,
                        Continuous = !interrupted,
                        Left = Math.Max(0, budget - dt),
                        Action = null
                    };
                    inputs[id].Enqueue(a);
                    inputs[id].Enqueue(b);
                    if (rng.Next(3) == 0)
                        inputs[id].Enqueue(b);
                    for (int k = 0; k < dt; k++)
                        slices[id, t + k] = new Slice(moving || outside || interrupted ? null : here, talk && k < budget, opted);
                    t += dt;
                }
            }
            for (int t = 0; t < horizon; t++)
                for (int id = 0; id < 4; id++)
                {
                    var mine = slices[id, t];
                    if (mine.Site == null || !mine.Effects)
                        continue;
                    int group = 1;
                    bool chatted = false;
                    for (int other = 0; other < 4; other++)
                    {
                        if (id == other)
                            continue;
                        var friend = slices[other, t];
                        if (mine.Site != friend.Site)
                            continue;
                        group++;
                        chatted |= mine.Talk && friend.Talk;
                    }
                    expected[id] += chatted ? 6 : new long[] { 0, 0, 2, 3, 4 }[group];
                }
            // Distinct network arrival schedules, preserving order within one client.
            var latest = Enumerable.Range(0, 4).Select(First).ToArray();
            while (inputs.Any(input => input.Count > 0))
            {
                int id = rng.Next(4);
                if (inputs[id].Count == 0)
                    continue;
                latest[id] = inputs[id].Dequeue();
                var v = room.Step(ids[id], latest[id], now++);
                Wire.Validate(v);
                processed++;
                if (v.Credit > expected[id] || v.Frontier > horizon)
                    throw new Exception("excess credit");
            }
            for (int id = 0; id < 4; id++)
            {
                var v = room.Step(ids[id], latest[id], now++);
                if (v.Confirmed != horizon || v.Credit != expected[id])
                    throw new Exception($"timeline mismatch {world}/{id} {v.Credit} {expected[id]}");
            }
        }
        Console.WriteLine($"RANDOM_TIME_PASS 250 full rooms / {horizon * 250 * 4} player mini-ticks / {processed} readings");
        var max = new string('岛', 32);
        var members = Enumerable.Range(1, 4).Select(i => new Member(i, max, max, Job.Gather, 38, 12, true, true, Signal.Ready,
            new SceneInfo(max, new string('树', 96), new string('灶', 64)), new ActivityInfo(max, 40, 38, false), new SupplyNeed(21, 99))).ToArray();
        View view = new(Guid.NewGuid(), 1, 12, 12, 50, 60, members, new CampView(Guid.NewGuid(),
            Enumerable.Repeat(9999, Materials.Count).ToArray(), new Receipt(Guid.NewGuid(), Result.Done, new string('完', 64)), new string('海', 140)));
        Wire.Validate(view);
        var stream = new MemoryStream();
        Wire.Write(stream, new Answer(null, view), default).GetAwaiter().GetResult();
        stream.Position = 0;
        var read = Wire.Read<Answer>(stream, default).GetAwaiter().GetResult();
        Wire.Validate(read.View);
        Console.WriteLine($"FULL_CJK_FRAME_PASS {stream.Length - 4}/12288 bytes");
        var goals = Enumerable.Range(0, 4).Select(i => new Goal(Guid.NewGuid(), Intent.Work, Topic.Environment,
            new string('山', 28), 99, Guid.NewGuid().ToString("N"))).ToArray();
        var stock = Enumerable.Range(0, 4).Select(i => new CargoLine(Guid.NewGuid().ToString("N"), 9999)).ToArray();
        var busiest = view with
        {
            Members = members.Select((m, i) => m with
            {
                Need = null, Role = new RoleInfo(Survivor.Custom, 512, -100000, false, 999999),
                Target = goals[i], Helping = goals[(i + 1) % 4].Token
            }).ToArray(),
            Camp = view.Camp with { More = new CargoPage(99, 100, stock) }
        };
        Wire.Validate(busiest);
        using var current = new MemoryStream();
        Wire.Write(current, new Answer(null, busiest), default).GetAwaiter().GetResult();
        current.Position = 0;
        var result = Wire.Read<Answer>(current, default).GetAwaiter().GetResult();
        Wire.Validate(result.View);
        if (!result.View.Members.Select(m => m.Target).SequenceEqual(goals) || !result.View.Camp.More.Rows.SequenceEqual(stock))
            throw new Exception("lost content");
        Console.WriteLine($"CONTENT_FRAME_PASS {current.Length - 4}/12288 bytes");
    }
}
