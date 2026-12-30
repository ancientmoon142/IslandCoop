// SPDX-License-Identifier: GPL-3.0-only
namespace Island;

// Content is looked up locally. Only a player-selected short label and an optional
// canonical game ID are shared. Peers cannot invoke actions from a goal.
public enum Topic
{
    Survivor, Perk, Start, Status, Journal, Pack, Site, Equipment, Action, Ingredient, Output, Tag,
    Item, Base, Location, Event, Environment, Weather, Hand, Blueprint, Explorable, Liquid, EnvImprovement,
    EnvDamage, Encounter, Mode, Other, Page, Note, Condition
}
public enum Intent { Need, Offer, Work, Meet, Help }

public sealed record Goal(Guid Token, Intent Intent, Topic Topic, string Title, int Count, string? Card)
{
    public static bool CardId(string? id) => id is { Length: 32 } && id.All(c => Compat.HexDigit(c) && !char.IsUpper(c));

    public static bool Valid(Goal? goal, Guid? helping) => helping != Guid.Empty && (goal == null ||
        goal.Token != Guid.Empty && goal.Token != helping && Compat.Defined(goal.Intent) && Compat.Defined(goal.Topic) &&
        Room.Label(goal.Title, 28) && goal.Count is >= 1 and <= 99 &&
        (goal.Card == null || CardId(goal.Card)));
}

public sealed partial class Session
{
    public Goal? Target { get; private set; }
    public Guid? Helping { get; private set; }
    string? postingSite;

    public bool Post(Intent intent, Topic topic, string label, int count, string? card = null)
    {
        if (!Active || Current == null || Board == null || Trade?.Pending != null || Current.Job == Job.Travel || Current.Action?.Away == true)
            return false;
        var goal = new Goal(Guid.NewGuid(), intent, topic, label, count, card);
        if (!Goal.Valid(goal, Helping))
            return false;
        ClearNeed();
        Target = goal;
        postingSite = Current.Site;
        nextRead = 0;
        return true;
    }

    public void Withdraw()
    {
        Target = null;
        postingSite = null;
        nextRead = 0;
    }

    public bool Assist(Guid? token)
    {
        if (token != null && (Current == null || Board == null || !Board.Members.Any(m =>
            m.Slot != Board.Slot && m.Online && m.Target?.Token == token)))
            return false;
        Helping = token;
        nextRead = 0;
        return true;
    }

    void CheckGoals(Reading sample)
    {
        if (Target != null && (sample.Site != postingSite || sample.Job == Job.Travel || sample.Action?.Away == true))
            Withdraw();
        if (Helping != null && Board?.Members.Any(m => m.Online && m.Target?.Token == Helping && m.Slot != Board.Slot) != true)
            Helping = null;
    }
}
