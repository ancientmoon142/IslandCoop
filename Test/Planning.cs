// SPDX-License-Identifier: GPL-3.0-only
using Island;
public static partial class Tests
{
    static void ScheduleCases()
    {
        var host = Guid.NewGuid();
        var gatherer = Guid.NewGuid();
        var cook = Guid.NewGuid();
        var traveler = Guid.NewGuid();
        var room = new Room(host, R(40), 100);
        room.Step(gatherer, R(80, j: Job.Gather, left: 12), 101);
        room.Step(cook, R(20, j: Job.Cook, left: 8), 102);
        room.Step(traveler, R(50, j: Job.Travel, left: 32), 103);
        room.Step(host, R(42), 201);
        room.Step(gatherer, R(84, j: Job.Gather, left: 8), 202);
        room.Step(cook, R(21, j: Job.Cook, left: 7), 203);
        var sample = R(42);
        var v = room.Step(host, sample, 204);
        Schedule plan = new(v);
        Ok(plan.Until == 32 && plan.Reached == 4 && plan.Rows.Sum(a => a.Member.Left) == 47,
            "schedule spans the longest job instead of summing work");
        Ok(plan.Rows.Select(x => x.Unallocated).SequenceEqual(new long[] { 30, 20, 24, 0 }),
            "each survivor has an individual unused work window");
        Ok(plan.Allocation(v, sample, 2) == 10 && plan.Allocation(v, sample, 3) == 6 && plan.Allocation(v, sample, 4) == 30,
            "choose one teammate's finish time at mini-tick precision");
        Ok(plan.Allocation(v, sample, spentOnly: true) == 2, "spend only the gap to observed work");
        room.Step(gatherer, R(84, j: Job.Gather, left: 8), 4110);
        room.Step(cook, R(21, j: Job.Cook, left: 7), 4111);
        v = room.Step(host, sample, 4112);
        plan = new(v);
        Ok(!plan.Rows[3].Member.Online && plan.Until == 12 && plan.Allocation(v, sample) == 10,
            "offline future work is excluded while the seat is held");
        room.Step(gatherer, R(84, j: Job.Gather) with
        {
            Action = new("Forage", 19, 13, false)
        }, 4113);
        v = room.Step(host, sample, 4114);
        plan = new(v);
        Ok(plan.Rows[1].Member.Left == 13 && plan.Until == 17 && plan.Allocation(v, sample) == 15,
            "current native action outlasts its manual plan");
        room.Step(gatherer, R(84, left: 384), 4115);
        v = room.Step(host, sample, 4116);
        Ok(new Schedule(v).Allocation(v, sample) == 384, "a single plan is capped at one game day");
        room.Leave(gatherer);
        room.Leave(cook);
        room.Leave(traveler);
        v = room.Step(host, sample, 4117);
        Ok(new Schedule(v).Allocation(v, sample) == 0, "no phantom budget after teammates leave");
    }
}
