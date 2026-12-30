// SPDX-License-Identifier: GPL-3.0-only
using System.Net;
using Island;

public static partial class Tests
{
    static async Task GoalCases()
    {
        ResetContent();
        var session = new Session(new Game());
        var ui = new Overlay(session);
        void Click(string label)
        {
            UnityEngine.GUI.Click = label;
            ui.Draw();
            if (UnityEngine.GUI.Click != null) throw new Exception("Handbook button not handled: " + label);
        }
        async Task Wait(Func<bool> condition) => await Until(() => { session.Tick(); return condition(); });
        try
        {
            var gm = GameManager.Instance;
            var item = new CardData { UniqueID = Guid.NewGuid().ToString("N"), CardName = Title("Reed") };
            gm.BlueprintModelCards.Add(new CardData
            {
                CardType = "Blueprint", CardName = Title("Basket"),
                BlueprintStages = new[] { new BlueprintStage { RequiredElements = new[]
                    { new BlueprintElement { RequiredQuantity = 2, RequiredCard = item } } } }
            });
            gm.AllCards.Add(new InGameCardBase { CardModel = item, CurrentContainer = new object() });
            GameManager.CurrentGamemode = new Gamemode { PlayableCharacters = Presets() };
            Click("Coop");
            session.Tick();
            Click("Island guide");
            Click("Survivors");
            Click("Mermaid");
            await Wait(() => session.Book?.Done == true);
            Click("Mermaid");
            Click("Back");
            Click("Back");
            Click("Back");
            Click("Close guide");
            Ok(!session.Active && session.Book == null && GameLoad.Instance.Writes == 0, "offline survivor preview closes without joining or saving");

            session.Begin(bind: IPAddress.Loopback, port: 0);
            session.Tick();
            using var buddy = new Peer(R(), IPAddress.Loopback, session.Code, session.Port, session.Identity);
            await Wait(() => session.Board?.Members.Length == 2);
            Click("Camp");
            Click("Island guide");
            Click("Blueprints");
            await Wait(() => session.Book?.Done == true);
            Click("Basket");
            Click("Related");
            await Wait(() => session.Book?.Done == true);
            Click("Reed");
            Click("Qty 2   Use gap");
            Click("Need");
            await Wait(() => buddy.Snapshot?.Members[0].Target is { Count: 1 });
            var goal = buddy.Snapshot.Members[0].Target;
            Ok(goal.Card == item.UniqueID && goal.Intent == Intent.Need && goal.Topic == Topic.Ingredient &&
                session.Trade == null && gm.Calls == 0, "post any blueprint ingredient from the menu without needing a warehouse");
            buddy.Publish(R() with { Helping = goal.Token });
            await Wait(() => session.Board?.Members[1].Helping == goal.Token);
            Ok(true, "a second seat can accept the exact goal over TLS");
            Click("Withdraw");
            await Wait(() => buddy.Snapshot?.Members[0].Target == null && buddy.Snapshot.Members[1].Helping == null);
            Click("Close guide");
            Click("Team");
            var peerGoal = new Goal(Guid.NewGuid(), Intent.Meet, Topic.Environment, "Lagoon", 1, null);
            buddy.Publish(R() with { Target = peerGoal });
            await Wait(() => session.Board.Members[1].Target != null);
            Click("Seat 2");
            Click("I can help");
            await Wait(() => buddy.Snapshot.Members[0].Helping == peerGoal.Token);
            Click("Close guide");
            buddy.Publish(R() with { Target = peerGoal with { Token = Guid.NewGuid() } });
            await Wait(() => session.Helping == null && session.Board.Members[0].Helping == null);
            Ok(true, "changing a goal invalidates outstanding assistance");
            Click("Seat 1");
            Click("Job board");
            Click("Dive");
            Ok(session.Job == Job.Dive && gm.DayTimePoints == 8, "job picker supports diving without spending game time");
            Click("中文");
            Click("营地");
            Click("岛屿手册");
            Click("制作与建造");
            await Wait(() => session.Book?.Done == true);
            Click("中Basket");
            Click("正在做");
            await Wait(() => buddy.Snapshot?.Members[0].Target?.Title == "中Basket");
            Click("关闭手册");
            gm.CurrentEnvironment = new Actor { UniqueID = "different-area", name = "Island" };
            session.Plan(Job.Explore, 0);
            session.Tick();
            Ok(session.Target == null && session.Book == null && GameLoad.Instance.Writes == 0, "Chinese goals cleared on travel without changing any save");

            var sample = R() with { Target = peerGoal };
            Throws(() => Room.Check(sample with { Target = peerGoal with { Title = "<bad>" } }), "goal injection blocked");
            Throws(() => Room.Check(sample with { Target = peerGoal with { Title = "a\u202eb" } }), "bidirectional text overrides blocked");
            Throws(() => Room.Check(sample with { Target = peerGoal with { Title = "a\ud83c" } }), "unpaired emoji blocked");
            Throws(() => Room.Check(sample with { Target = peerGoal with { Card = "path/invalid" } }), "only canonical IDs in shared card targets");
            Throws(() => Room.Check(sample with { Target = peerGoal with { Count = 100 } }), "excessive goal quantity blocked");
            Throws(() => Room.Check(sample with { Target = peerGoal with { Topic = (Topic)99 } }), "undefined handbook category blocked");
            Throws(() => Room.Check(sample with { Role = new RoleInfo((Survivor)99, 4, 0, false, 1) }), "undefined role blocked");
            Throws(() => Room.Check(sample with { Helping = peerGoal.Token }), "self-claim rejected");
            Throws(() => Room.Check(sample with { Need = new SupplyNeed(0, 2) }), "cannot broadcast conflicting requests");
            var owner = Guid.NewGuid();
            var test = new Room(owner, sample, 0);
            Throws(() => test.Step(Guid.NewGuid(), sample, 1), "cannot copy another player's goal token");
            Throws(() => test.Step(owner, sample with { Target = peerGoal with { Count = 3 } }, 2), "immutable posted quantities");
            var good = test.Step(owner, sample, 3);
            Throws(() => Wire.Validate(good with { Members = new[] { good.Members[0] with { Helping = Guid.NewGuid() } } }),
                "nonexistent targets cannot be assigned helpers");
        }
        finally
        {
            session.Close("end");
            ResetContent();
        }
    }
}
