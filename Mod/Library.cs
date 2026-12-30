// SPDX-License-Identifier: GPL-3.0-only
namespace Island;

public sealed partial class Session
{
    public Handbook? Book { get; private set; }
    string? bookSlot, bookRole, bookSite;
    bool beforeSave;
    public void ReadBook(Shelf section, Survivor preview = Survivor.Other, GuideEntry? parent = null)
    {
        CloseBook();
        beforeSave = Current == null;
        if (beforeSave)
        {
            if (Active || section is not (Shelf.Character or Shelf.Perks or Shelf.Draft or Shelf.Related or Shelf.Cards or Shelf.Almanac))
                return;
        }
        else
        {
            if (!Game.Live) return;
            bookSlot = Game.SaveKey;
            bookRole = Game.CharacterStamp;
            bookSite = Current!.Site;
        }
        Book = Game.OpenBook(section, preview, parent, section == Shelf.Draft ? PerkIds : null);
        Book.Advance();
    }

    public void CloseBook()
    {
        Book?.Dispose();
        Book = null;
        bookSlot = bookRole = bookSite = null;
    }

    void CheckBook(Reading? sample)
    {
        if (beforeSave && sample == null && !Active) return;
        if (Book != null && (beforeSave || sample == null || bookSlot != Game.SaveKey || bookRole != Game.CharacterStamp || bookSite != sample.Site))
            CloseBook();
    }
}

public sealed partial class Overlay
{
    enum Page { Closed, Index, Survivors, List, Details, Types, Description, Teammate, Jobs }
    Page page;
    int pageNumber, person, amount, typePage;
    Topic? filter;
    string search = "";
    bool searching;
    GuideEntry? chosen;
    Guid guideRoom;
    GuideEntry[] matches = Array.Empty<GuideEntry>();
    Topic[] filters = Array.Empty<Topic>();
    int indexed = -1;
    string? bookMessage;
    readonly Stack<(Shelf Shelf, Survivor Preview, GuideEntry? Parent, Topic? Filter, int Number, string Search)> history = new();
    static readonly string[] topics =
    {
        "角色","特质","初始","状态","目标","随身","地点","装备","行动","材料","产出","标签",
        "物品","设施","路径","事件","环境","天气","手牌","蓝图","探索","液体","环境改善","环境损害","遭遇","模式","其他","页面","笔记","条件"
    };
    static readonly string[] shelves =
    {
        "角色与开局","随身物品","当前场地","地点和天气","状态与技能","日志目标","制作与建造","遭遇和事件",
        "指南和日志","日常行动","其他图鉴","特质一览","全部卡牌","相关内容","自建方案"
    };
    static readonly string[] shelfNames =
    {
        "Survivors", "Backpack", "On site", "Places and weather", "Stats and skills", "Journal",
        "Blueprints", "Encounters", "Guide pages", "Activities", "Other entries", "Perk list", "All cards", "Related", "My plan"
    };
    static readonly string[] roles = { "当前角色", "猎人", "农夫", "游客", "人鱼", "自建角色" };
    static readonly string[] intents = { "需要", "可提供", "正在做", "集合", "求助" };
    string CategoryName(Topic topic) => zh ? topics[(int)topic] : topic.ToString();
    string SectionName(Shelf shelf) => zh ? shelves[(int)shelf] : shelfNames[(int)shelf];
    string RoleName(Survivor kind) => zh ? roles[(int)kind] : kind == Survivor.Other ? "Current" : kind.ToString();
    string IntentName(Intent intent) => zh ? intents[(int)intent] : intent.ToString();

    void CloseGuide()
    {
        state.CloseBook();
        history.Clear();
        notes = Array.Empty<string>();
        page = Page.Closed;
        searching = false;
        indexed = -1;
        chosen = null;
        matches = Array.Empty<GuideEntry>();
        bookMessage = null;
        person = 0;
        Clear();
    }

    void OpenGuide(int teammate = 0)
    {
        CloseGuide();
        guideRoom = state.Board?.Room ?? Guid.Empty;
        person = teammate;
        page = teammate == 0 ? Page.Index : Page.Teammate;
        bondUntil = 0;
        planning = showRoom = false;
    }

    void Browse(Shelf shelf, Survivor preview = Survivor.Other, GuideEntry? parent = null)
    {
        Clear();
        state.ReadBook(shelf, preview, parent);
        indexed = -1;
        pageNumber = 0;
        chosen = null;
        matches = Array.Empty<GuideEntry>();
        filter = null;
        search = "";
        searching = false;
        bookMessage = null;
        page = Page.List;
    }

    void GuideBack()
    {
        if (searching) { searching = false; return; }
        bookMessage = null;
        Clear();
        if (page == Page.Description)
        {
            notes = Array.Empty<string>();
            page = Page.Details;
            return;
        }
        if (page is Page.Details or Page.Types)
        {
            page = Page.List;
            chosen = null;
            return;
        }
        if (page == Page.List && history.Count > 0)
        {
            var old = history.Pop();
            Browse(old.Shelf, old.Preview, old.Parent);
            filter = old.Filter;
            pageNumber = old.Number;
            search = old.Search;
            return;
        }
        if (page == Page.List && state.Book?.Section is Shelf.Character or Shelf.Draft)
        {
            state.CloseBook();
            page = Page.Survivors;
            matches = Array.Empty<GuideEntry>();
            return;
        }
        if (page is Page.List or Page.Survivors or Page.Jobs)
        {
            OpenGuide(person);
            return;
        }
        CloseGuide();
    }

    void DrawGuide()
    {
        if (guideRoom != (state.Board?.Room ?? Guid.Empty) || state.Active && state.Board == null ||
            (page is Page.List or Page.Details or Page.Types or Page.Description) && state.Book == null)
        {
            CloseGuide();
            return;
        }
        if (Tap(T("Back", "返回"), 1, 0, 3))
        {
            GuideBack();
            return;
        }
        string title = page switch
        {
            Page.Description => T("Details", "说明"),
            Page.Survivors => SectionName(Shelf.Character),
            Page.List or Page.Details or Page.Types => SectionName(state.Book!.Section),
            Page.Teammate => T("Survivor", "队员") + " " + person,
            Page.Jobs => T("Job board", "选择工种"),
            _ => T("Island guide", "岛屿手册")
        };
        if (Tap(title + T("   Home", "   目录"), 1, 1, 3))
        {
            OpenGuide();
            return;
        }
        if (Tap(T("Close guide", "关闭手册"), 1, 2, 3))
        {
            CloseGuide();
            return;
        }
        switch (page)
        {
            case Page.Index:
                DrawContents();
                break;
            case Page.Survivors:
                for (int i = 0; i < roles.Length; i++)
                    if (Tap(RoleName((Survivor)i), 2 + i / 2, i % 2, 2))
                    {
                        Browse(Shelf.Character, (Survivor)i);
                        return;
                    }
                Line(T("Choose a preset or create a survivor in New Game.", "在原版新游戏中选择预设或创建角色"), 5);
                Line(T("Load a save to inspect its actual perks and start.", "读档后可查看实际特质和开局配置"), 6);
                if (Tap(SectionName(Shelf.Perks), 7, 0, 2))
                    Browse(Shelf.Perks);
                if (Tap(SectionName(Shelf.Draft) + "  " + state.PerkIds.Count, 7, 1, 2))
                    Browse(Shelf.Draft);
                Line(T("Plans are local. Check unlocks and score in New Game.", "方案仅保存在本机 解锁和难度以新游戏为准"), 8);
                break;
            case Page.List:
                DrawEntries(state.Book!);
                break;
            case Page.Types:
                DrawTypes();
                break;
            case Page.Description:
                DrawDescription();
                break;
            case Page.Details:
                DrawEntry(state.Book!, chosen!);
                break;
            case Page.Teammate:
                DrawPerson(state.Board!);
                break;
            case Page.Jobs:
                for (int i = 0; i < WorkNames.Length; i++)
                    if (Tap(TaskName((Job)i), 2 + i / 3, i % 3, 3))
                    {
                        state.Plan((Job)i, 0);
                        CloseGuide();
                        return;
                    }
                Line(T("Planning does not spend time.", "选择工种不会消耗时间"), 8);
                break;
        }
    }

    void DrawContents()
    {
        if (state.Current == null)
        {
            if (state.Active)
            {
                Line(T("Waiting for save", "等待读档"), 2);
                return;
            }
            if (Tap(SectionName(Shelf.Character), 2, 0, 2))
                page = Page.Survivors;
            if (Tap(SectionName(Shelf.Draft) + "  " + state.PerkIds.Count, 2, 1, 2))
                Browse(Shelf.Draft);
            if (Tap(SectionName(Shelf.Perks), 3, 0, 2))
                Browse(Shelf.Perks);
            if (Tap(SectionName(Shelf.Cards), 3, 1, 2))
                Browse(Shelf.Cards);
            if (Tap(SectionName(Shelf.Almanac), 4))
                Browse(Shelf.Almanac);
            Line(T("Plan here   Create your survivor in New Game", "先拟定方案 再到原版新游戏创建角色"), 6);
            Line(T("If empty open New Game and refresh", "没有条目时请先打开新游戏再刷新"), 7);
            Line(T("Load a save to view the other chapters", "读档后可以查看其他章节"), 8);
            return;
        }
        for (int i = 0; i < (int)Shelf.Related; ++i)
        {
            var chapter = (Shelf)i;
            if (!Tap(SectionName(chapter), 2 + i / 2, i % 2, 2))
                continue;
            if (chapter == Shelf.Character)
                page = Page.Survivors;
            else
                Browse(chapter);
            return;
        }
        if (state.Board != null && Tap(T("Job board", "选择工种"), 8, 1, 2))
        {
            page = Page.Jobs;
            return;
        }
        if (state.Board == null && Tap(SectionName(Shelf.Draft), 8, 1, 2))
        {
            Browse(Shelf.Draft);
            return;
        }
        Line(T("Lists may contain spoilers", "图鉴和特质可能含剧透"), 9, 0, 2);
        if (state.Board != null)
        {
            if (Tap(T("My goal", "我的目标") + "   " + (state.Target?.Title ?? ""), 9, 1, 2))
                OpenGuide(state.Board.Slot);
        }
        else
            Line(T("Join to post goals", "联机后可发布目标"), 9, 1, 2);
    }

    void DrawTypes()
    {
        const int perPage = 21;
        int pages = 1 + filters.Length / perPage;
        for (int slot = 0; slot < perPage; slot++)
        {
            int i = typePage * perPage + slot;
            if (i > filters.Length) break;
            if (Tap(i == 0 ? T("All", "全部") : CategoryName(filters[i - 1]), 2 + slot / 3, slot % 3, 3))
            {
                filter = i == 0 ? null : filters[i - 1];
                pageNumber = 0;
                page = Page.List;
                indexed = -1;
                return;
            }
        }
        if (pages < 2) return;
        if (Tap(T("Prev", "上页"), 9, 0, 3)) typePage = (typePage + pages - 1) % pages;
        Line(PageCount(typePage + 1, pages), 9, 1, 3);
        if (Tap(T("Next", "下页"), 9, 2, 3)) typePage = (typePage + 1) % pages;
    }

    void DrawEntries(Handbook current)
    {
        if (!current.Done)
        {
            Line(T("Reading game data  ", "读取中  ") + current.Checked, 3);
            return;
        }
        if (indexed != current.Entries.Count)
        {
            var query = current.Entries.Where(e => (filter == null || e.Topic == filter) &&
                (search.Length == 0 || e.Title.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0));
            if (current.Section is Shelf.Almanac or Shelf.Perks or Shelf.Cards)
                query = query.OrderBy(e => e.Title, StringComparer.CurrentCultureIgnoreCase);
            matches = query.ToArray();
            filters = current.Entries.Select(e => e.Topic).Distinct().OrderBy(t => t).ToArray();
            indexed = current.Entries.Count;
        }
        if (Tap((filter == null ? T("Type", "分类") : CategoryName(filter.Value)) + "   " + matches.Length, 2, 0, 3))
        {
            typePage = 0;
            page = Page.Types;
            searching = false;
            return;
        }
#if ISLAND_DESKTOP
        if (Tap((search.Length == 0 ? T("Search", "搜索") : Short(search, 14)) + (searching ? T(" typing", " 输入中") : ""), 2, 1, 3))
        {
            searching = !searching;
            return;
        }
#else
        Line(T("Entries ", "条目 ") + current.Entries.Count, 2, 1, 3);
#endif
        if (Tap(T("Refresh", "刷新"), 2, 2, 3))
        {
            Browse(current.Section, current.Preview, current.Parent);
            return;
        }
        const int perPage = 5;
        int pages = Math.Max(1, (matches.Length + perPage - 1) / perPage);
        pageNumber = Compat.Clamp(pageNumber, 0, pages - 1);
        for (int i = 0; i < perPage && pageNumber * perPage + i < matches.Length; i++)
        {
            var row = matches[pageNumber * perPage + i];
            string detail = (row.Count > 1 ? " x" + row.Count : "") + (row.Detail.Length > 0 ? "   " + row.Detail : "");
            if (row.OnHand is int have)
                detail += T("   Have ", "   现有 ") + have + (row.Missing > 0 ? T("   Short ", "   缺 ") + row.Missing : T("   Enough", "   数量够"));
            if (row.Perk != null && current.Section != Shelf.Draft && state.PerkIds.Contains(row.Perk)) detail += T(" In plan", " 已选");
            if (Tap(row.Title + detail + "   " + CategoryName(row.Topic), 3 + i))
            {
                chosen = row;
                bookMessage = null;
                amount = Compat.Clamp(row.Count, 1, 99);
                page = Page.Details;
                searching = false;
                return;
            }
        }
        if (matches.Length == 0)
            Line(current.Section == Shelf.Draft && filter == null && search.Length == 0 ? T("Copy a preset or add perks to your plan.", "从角色复制特质 或点添加特质") :
                current.Preview == Survivor.Custom ? T("Load your custom save to inspect it.", "请载入自建角色的存档") :
                T("No entries available", "这里暂时没有条目"), 4);
        if (Tap(T("Back 10", "前十页"), 8, 0, 5)) pageNumber = Math.Max(pageNumber - 10, 0);
        if (Tap(T("Prev", "上页"), 8, 1, 5)) pageNumber = (pageNumber + pages - 1) % pages;
        Line(PageCount(pageNumber + 1, pages), 8, 2, 5);
        if (Tap(T("Next", "下页"), 8, 3, 5)) pageNumber = (pageNumber + 1) % pages;
        if (Tap(T("Next 10", "后十页"), 8, 4, 5)) pageNumber = Math.Min(pageNumber + 10, pages - 1);
        if (!current.Partial && !searching && current.Section is Shelf.Character or Shelf.Draft)
        {
            DrawPlanBar(current);
            return;
        }
        Line(current.Partial ? T("Incomplete   refresh when idle", "读取不完整 等空闲后点刷新") :
            searching ? T("Type or paste   Enter to finish", "输入或粘贴名称   回车完成") :
            T("Select a row to inspect or post it", "点条目查看详情或发布目标"), 9);
    }
}
