// SPDX-License-Identifier: GPL-3.0-only
namespace Island;

public sealed partial class Session
{
    public int? StockPage { get; private set; }
    public Bundle[] OtherLoose { get; private set; } = Array.Empty<Bundle>();

    public void ShowStock(int? page)
    {
        if (page is < 0 or >= CargoPage.MaxPages) return;
        if (StockPage != page)
        {
            StockPage = page;
            OtherLoose = Array.Empty<Bundle>();
            scanned = nextRead = 0;
        }
    }
}

public sealed partial class Overlay
{
    int localPage;
    bool withdrawing;
    readonly Dictionary<(string Id, bool Localized), string> knownNames = new();

    string OtherName(string id)
    {
        if (!knownNames.TryGetValue((id, zh), out string? name))
        {
            if (knownNames.Count >= 128) knownNames.Clear();
            name = state.Game.LocalCardName(id);
            if (string.IsNullOrWhiteSpace(name))
                name = T("Unsupported card", "本机缺少对应卡牌");
            knownNames[(id, zh)] = name!;
        }
        return name!;
    }

    void More(bool take)
    {
        state.ShowStock(0);
        facilities = false;
        localPage = 0;
        withdrawing = take;
        Clear();
    }

    void DrawMore(CampView camp, Exchange exchange)
    {
        var move = exchange.Pending;
        if (move?.Order.Extra != null)
        {
            Line(OtherName(move.Order.Extra), 2);
            Line((move.Order.Direction == Direction.Store ? T("Store", "存入") : T("Take", "领取")) +
                T(" 1   Before ", " 1   原来地面有 ") + move.Before.Count, 3);
            Line(exchange.Status, 4);
            if (exchange.Review)
            {
                if (Twice("extra-yes" + move.Order.Token, "Card moved", "Confirm and save", 5, 0, 2))
                    state.Resolve(true);
                if (Twice("extra-no" + move.Order.Token, "No change", "Confirm unchanged?", 5, 1, 2))
                    state.Resolve(false);
                Line("Check your game before choosing", 6);
            }
            Line(state.CampMessage, 9);
            return;
        }
        if (Tap(T("Ground   Store", "地面   存入"), 2, 0, 2)) { More(false); return; }
        if (Tap(T("Chest   Take", "仓库   领取"), 2, 1, 2)) { More(true); return; }
        Line((withdrawing ? T("Take one at ", "在此领取   ") : T("Store one at ", "在此存入   ")) +
            Short(state.Current?.Where ?? "-", 18), 3);

        var local = state.OtherLoose;
        var remote = camp.More;
        int total = withdrawing ? remote?.Pages ?? 1 : Math.Max(1, (local.Length + CargoPage.Size - 1) / CargoPage.Size);
        localPage = Math.Min(localPage, total - 1);
        int current = withdrawing ? remote?.Page ?? 0 : localPage;
        int count = withdrawing ? remote?.Rows.Length ?? 0 : Math.Min(CargoPage.Size, local.Length - current * CargoPage.Size);
        if (count == 0)
            Line(withdrawing ? remote == null ? T("Loading", "正在读取") : "Chest empty" : "No loose card", 5);
        for (int i = 0; i < count; ++i)
        {
            int position = current * CargoPage.Size + i;
            var direction = withdrawing ? Direction.Take : Direction.Store;
            string id = withdrawing ? remote!.Rows[i].Card : local[position].Extra!;
            int quantity = withdrawing ? remote!.Rows[i].Count : local[position].Count;
            string label = Short(OtherName(id), 21) + " x" + quantity + "  " + id.Substring(0, 6);
            string key = direction + id + "/" + quantity + (withdrawing ? "" : "/" + local[position].Index);
            string confirm = (withdrawing ? T("Receive and save ", "领取并保存") : T("Store and save ", "存入并保存")) + label;
            if (Twice(key, label, confirm, 4 + i, 0, 1))
            {
                state.Transfer(direction, Materials.Additional, id);
                return;
            }
        }
        int delta = Tap(T("Prev", "上页"), 8, 0, 3) ? -1 : 0;
        Line(PageCount(current + 1, total), 8, 1, 3);
        if (Tap(T("Next", "下页"), 8, 2, 3)) delta = 1;
        if (delta != 0)
        {
            int next = (current + total + delta) % total;
            if (withdrawing) state.ShowStock(next);
            else localPage = next;
            Clear();
        }
        Line(state.CampMessage.Length > 0 ? state.CampMessage : exchange.Status == "Shared ground supplies" ?
            T("Plain stacks only   tap twice to save", "仅普通堆叠物品   再点一次会自动存档") : exchange.Status, 9);
    }
}
