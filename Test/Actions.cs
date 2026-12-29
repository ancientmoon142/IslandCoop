// SPDX-License-Identifier: GPL-3.0-only
using Island;
public static partial class Tests
{
    static void ActionCases()
    {
        var gm = GameManager.Instance = new GameManager();
        var game = new Game();
        var host = Guid.NewGuid();
        var guest = Guid.NewGuid();
        Reading Read() => game.Read(Job.Work, 0, true);
        var initial = Read();
        var team = new Room(host, initial, 0);
        team.Step(guest, initial, 0);
        try
        {
            gm.RootAction = new CardAction { TotalDaytimeCost = 4, MiniTicksCost = 2, ActionName = new LocalizedString { DefaultText = "Weave rope", LocalizationKey = "weave" } };
            GameManager.PerformingAction = true;
            var activity = Read();
            var plan = team.Step(host, activity, 1);
            Ok(game.MinutesPerUnit == 3.75 && activity.Action is { Total: 18, Remaining: 18, Title: "Weave rope" },
                "read native time conversion, action title and mini-tick cost");
            Ok(plan.Target == 18 && plan.Confirmed == 0 && plan.Members[0].Left == 18, "native estimate shown without spending time");
            gm.DayTimePoints++;
            var next = Read();
            plan = team.Step(host, next, 2);
            Ok(plan.Target == 18 && next.Action.Remaining == 14 && plan.Frontier == 4, "live action remaining time decreases");
            GameManager.PerformingAction = false;
            plan = team.Step(host, Read(), 3);
            Ok(plan.Target == 4 && plan.Confirmed == 0 && plan.Members[0].Action == null, "cancelled work never completes an estimate");
            var abroad = initial with
            {
                Clock = initial.Clock + 4,
                Action = new("Gone", 8, 4, true)
            };
            var distant = team.Step(guest, abroad, 4);
            Ok(distant.Credit == 0 && !distant.Members[0].Nearby, "away from camp is not companionship");
            GameManager.PerformingAction = true;
            gm.CurrentOutOfBaseAction = new CardAction { ActionName = new LocalizedString { DefaultText = "Dive", LocalizationKey = "swim" } };
            Ok(Read() is { Job: Job.Travel, Action: { Title: "Dive", Away: true } }, "original off-site action overrides manual plan");
            gm.CurrentOutOfBaseAction = null;
            gm.RootAction.IsTravellingAction = true;
            Ok(Read().Job == Job.Travel, "native travel recognized before scene transition");
            GameManager.PerformingAction = false;
            gm.AnyActionBlockers = true;
            Read();
            Ok(game.RestCost(4) == 0 && game.Apply(1) == 0, "blocked action screen prevents writes");
            gm.AnyActionBlockers = false;
            gm.TimeOptions.Actions[0].TotalDaytimeCost = 3;
            Read();
            Throws(() => game.Rest(4, 4), "Rest uses higher modified cost when checking the gap");
            team = new Room(host, R(), 0);
            team.Step(guest, R(), 0);
            team.Step(host, R(12) with
            {
                Continuous = false
            }, 1);
            Ok(team.Step(guest, R(12), 2).Credit == 0, "time across a loading gap never grants companionship");
            team.Step(host, R(16), 3);
            Ok(team.Step(guest, R(16), 4).Credit == 8, "companionship resumes on next continuous span");
            Throws(() => Room.Check(R() with { Action = new("Unknown", 4, 5, false) }), "impossible action estimate rejected");
            Throws(() => Room.Check(R() with { Action = new("<b>", 0, 0, false) }), "rich text in live actions rejected");
            team = new Room(host, R(j: Job.Talk, left: 2) with
            {
                Action = new("Test", 20, 20, false)
            }, 0);
            team.Step(guest, R(j: Job.Talk, left: 12), 0);
            team.Step(host, R(12), 1);
            Ok(team.Step(guest, R(12), 2).Credit == 32, "long action never extends a two-unit Talk budget");
        }
        finally
        {
            GameManager.PerformingAction = false;
            GameManager.Instance = new GameManager();
        }
    }
}
