// SPDX-License-Identifier: GPL-3.0-only
namespace Island;

// One public shopping request per survivor. It is an advisory signal only.
// Nothing is reserved, moved, or saved until a person confirms their own transfer.
public sealed record SupplyNeed(int Item, int Count)
{
    public static bool Valid(SupplyNeed? n) => n == null || n.Item >= 0 && n.Item < Materials.Count && n.Count is >= 1 and <= 99;
}
public sealed partial class Session
{
    public SupplyNeed? Need
    {
        get; private set;
    }
    string? needSite;
    public void AskFor(int item, int change)
    {
        if (!Active || Current == null || Current.Job == Job.Travel || Trade == null || Trade.Pending != null ||
           Board?.Camp?.Site != Current.Site || item < 0 || item >= Materials.Count || change is < -1 or > 1)
            return;
        if (change == 0)
        {
            ClearNeed();
            return;
        }
        int previous = Need?.Item == item ? Need.Count : 0;
        if (previous == 0 && change < 0)
            return;
        int target = Compat.Clamp(previous + change, 0, 99);
        if (target == 0)
        {
            ClearNeed();
            return;
        }
        Withdraw();
        Need = new(item, target);
        needSite = Current.Site;
        nextRead = 0;
    }
    void ClearNeed()
    {
        Need = null;
        needSite = null;
        nextRead = 0;
    }
    SupplyNeed? ActiveNeed(Reading r)
    {
        if (Need != null && (r.Site != needSite || r.Job == Job.Travel || r.Action?.Away == true))
            ClearNeed();
        return Need;
    }
    void Received(Ticket? before, CampView observed)
    {
        if (before is not { State: Progress.Committing } || Trade?.Pending != null ||
            observed.Receipt is not { State: Result.Done } ack || ack.Token != before.Order.Token ||
            before.Order.Direction != Direction.Take)
            return;
        var order = before.Order;
        if (Target is { Intent: Intent.Need, Card: not null } goal && order.Site == postingSite &&
            goal.Card == Materials.Key(order.Item, order.Extra))
        {
            // A new token releases volunteers after a partial delivery. A delayed
            // receipt will not be counted twice because the local ticket is closed.
            if (goal.Count == 1)
                Withdraw();
            else
            {
                Target = goal with { Count = goal.Count - 1, Token = Guid.NewGuid() };
                nextRead = 0;
            }
        }
        if (Need == null || order.Item != Need.Item || order.Site != needSite) return;
        if (Need.Count == 1)
            ClearNeed();
        else
        {
            Need = Need with
            {
                Count = Need.Count - 1
            };
            nextRead = 0;
        }
    }
}
