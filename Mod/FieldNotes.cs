// SPDX-License-Identifier: GPL-3.0-only
using System.Globalization;
using System.Text;
namespace Island;

public sealed partial class Game
{
    string LocalizedValue(object? model, string field)
    {
        var value = Optional(model, field);
        if (value is string raw) return raw.Trim();
        string local = UseLocalized ? OptionalText(value, "LocalizedText") : "";
        return local.Length > 0 ? local : OptionalText(value, "DefaultText");
    }

    // Descriptions are read only on demand, and never attached to a network object.
    // Strip game rich text before displaying plain lines in the mod.
    static string Readable(string input, int limit)
    {
        var text = new StringBuilder(Math.Min(limit, input.Length));
        for (int i = 0; i < input.Length && text.Length < limit; ++i)
        {
            char c = input[i];
            if (c == '<')
            {
                int end = input.IndexOf('>', i, Math.Min(255, input.Length - i));
                if (end >= 0)
                {
                    i = end;
                    continue;
                }
            }
            if (!char.IsWhiteSpace(c)) text.Append(c);
            else if (text.Length > 0 && text[text.Length - 1] != ' ') text.Append(' ');
        }
        return Plain(text.ToString(), limit);
    }

    internal string Explain(GuideEntry row)
    {
        object? value = row.Source;
        if (value == null) return row.Title;
        if (row.Topic == Topic.Status) value = Optional(value, "StatModel") ?? value;
        var parts = new List<string>();
        // Descriptions of player-created characters and portrait locations are private.
        foreach (string field in new[] { "CardName", "CardDescription", "UnlockConditionsDesc", "ActionName", "ActionDescription",
            "PerkName", "PerkDescription", "PerkUnlockConditions", "ObjectiveDescription", "GameName", "Description",
            "Title", "Content", "PageTitle", "GetLocalizedTitle", "GetLocalizedDescription", "PackageDescription", "ModeDescription", "EncounterTitle", "EnemyName" })
        {
            string part = Readable(LocalizedValue(value, field), 4096);
            if (part.Length != 0 && !parts.Contains(part)) parts.Add(part);
        }
        return parts.Count > 0 ? Plain(string.Join("   ", parts), 8192) : row.Title;
    }

    GuideEntry GuideLine(object record)
    {
        var title = Readable(LocalizedValue(record, "GetLocalizedTitle"), 28);
        if (title.Length == 0) title = Friendly(record, "OverrideTitle");
        return new(Topic.Note, title, Detail: Local("Guide entry", "指南条目")) { Source = record };
    }

    IEnumerable<GuideEntry?> Notes(object manager)
    {
        var listed = new HashSet<object>();
        var player = Optional(manager, "CurrentPlayerCharacter");
        foreach (string key in new[] { "Journal", "Guide" })
        {
            var book = Optional(manager, key) ?? Optional(player, key) ?? Optional(manager, "Default" + key);
            string category = key == "Journal" ? Local("Journal", "日志") : Local("Guide", "指南");
            foreach (var sheet in Many(book, "AllPages"))
                yield return listed.Add(sheet) ? new(Topic.Page, Friendly(sheet, "PageTitle"), Detail: category) { Source = sheet } : null;
        }
        var guide = GameType("GuideManager");
        foreach (var sheet in Many(guide, "GuidePages"))
            yield return listed.Add(sheet) ? new(Topic.Page, Friendly(sheet, "PageTitle"), Detail: Local("Guide", "指南")) { Source = sheet } : null;
        foreach (var record in Many(Optional(guide, "Instance"), "AllEntries"))
            yield return GuideLine(record);
    }

    GuideEntry ActionLine(object action, string group = "Actions", int number = 1)
    {
        string category = group switch
        {
            "DismantleActions" => Local("Use or dismantle", "使用或拆解"),
            "CardInteractions" => Local("Card interaction", "卡牌互动"),
            "OnStatsChangeActions" => Local("Stat change", "状态触发"),
            "PlayerActions" => Local("Encounter action", "遭遇行动"),
            "OnCompleteActions" => Local("On completion", "完成时触发"),
            _ => Local("Action", "行动")
        };
        string cost = Optional(action, "DaytimeCost") is int ticks && ticks > 0 ?
            Local("Ticks ", "时间点 ") + ticks : "";
        var title = Friendly(action, "ActionName", category + " " + number);
        return new(Topic.Action, title, Detail: cost) { Source = action };
    }

    IEnumerable<GuideEntry?> Activities(object manager)
    {
        int number = 0;
        foreach (var action in Many(Optional(manager, "TimeOptions"), "Actions"))
            yield return ActionLine(action, number: ++number);
        foreach (var collection in Many(manager, "AllSelfActions"))
        {
            yield return null;
            foreach (var action in Many(collection, "Actions"))
                yield return ActionLine(action, number: ++number);
        }
    }

    IEnumerable<GuideEntry?> MoreLinks(object source)
    {
        foreach (var record in Many(source, "RelatedEntries"))
            yield return GuideLine(record);
        foreach (var card in Many(source, "AssociatedCards"))
            yield return CardLine(card);
        foreach (var stat in Many(source, "AssociatedStats"))
            yield return new(Topic.Status, Friendly(stat, "GameName")) { Source = stat };
        if (Optional(source, "ExplicitPage") is { } target)
            yield return new(Topic.Page, Friendly(target, "PageTitle")) { Source = target };
        foreach (var part in Many(source, "Sections"))
        {
            yield return null;
            foreach (var entry in Many(part, "Entries"))
            {
                if (Optional(entry, "CanShow") is not true)
                {
                    yield return null;
                    continue;
                }
                string label = Readable(LocalizedValue(entry, "Title"), 28);
                if (label.Length == 0) label = Readable(LocalizedValue(entry, "Content"), 28);
                if (label.Length > 0)
                    yield return new(Topic.Note, label) { Source = entry };
                var task = Optional(entry, "RelatedObjective");
                if (task != null)
                    yield return new(Topic.Journal, Friendly(task, "ObjectiveDescription")) { Source = task };
            }
        }
        foreach (var page in Many(source, "RelatedPages"))
            yield return new(Topic.Page, Friendly(page, "PageTitle")) { Source = page };
        foreach (var objective in Many(source, "CardsOnBoardObjectives"))
        {
            int count = Optional(objective, "Quantity") is int n ? Compat.Clamp(n, 1, 9999) : 1;
            yield return CardLine(Optional(objective, "Card"), Local("On board", "场上需要"), Topic.Ingredient, count);
        }
        foreach (var objective in Many(source, "NestedObjectives"))
        {
            var task = Optional(objective, "ObjectiveCondition");
            yield return new(Topic.Journal, Friendly(task, "ObjectiveDescription")) { Source = task };
        }
        foreach (var list in new[] { "RequiredCardsOnBoard", "BuildingCardConditions", "BlueprintCardConditions" })
            foreach (var condition in Many(source, list))
                yield return CardLine(Optional(condition, "TriggerCard"),
                    Optional(condition, "Inverted") is true ? Local("Absent", "场上不能有") : Local("On board", "场上需要"),
                    Topic.Condition);
        foreach (var list in new[] { "RequiredTagsOnBoard", "BuildingTagConditions", "BlueprintTagConditions" })
            foreach (var condition in Many(source, list))
                yield return new(Topic.Tag, Friendly(Optional(condition, "TriggerTag"), "InGameName"),
                    Detail: Optional(condition, "Inverted") is true ? Local("Absent", "场上不能有") : Local("On board", "场上需要"));
        var triggers = Optional(source, "CompatibleCards");
        foreach (var card in Many(triggers, "TriggerCards"))
            yield return CardLine(card, Local("Combine with", "配合使用"), Topic.Ingredient);
        foreach (var tag in Many(triggers, "TriggerTags"))
            yield return new(Topic.Tag, Friendly(tag, "InGameName"), Detail: Local("Combine with", "配合使用"));
        foreach (var batch in Many(source, "ProducedCards"))
        {
            yield return null;
            foreach (var drop in Many(batch, "DroppedCards"))
                yield return DropLine(drop, true);
            var encounter = Optional(batch, "DroppedEncounter");
            if (encounter != null)
                yield return new(Topic.Encounter, Friendly(encounter, "EncounterTitle", Friendly(encounter, "EnemyName")),
                    Detail: Local("Possible", "可能遭遇")) { Source = encounter };
            var liquid = Optional(Optional(batch, "CreatedLiquid"), "LiquidCard");
            if (liquid != null) yield return CardLine(liquid, Local("Possible", "可能产出"), Topic.Output);
        }
        foreach (var tag in Many(source, "EquipmentTags"))
            yield return new(Topic.Tag, Friendly(tag, "InGameName"), Detail: Local("Equipment", "装备")) { Source = tag };
        foreach (var list in new[] { "IncludedCards", "ExclusiveCards", "DefaultEnvCards", "BlueprintsFullUnlock" })
            foreach (var card in Many(source, list))
                yield return CardLine(card);
        var required = Optional(source, "ExplicitBlueprintNeeded");
        if (required != null) yield return CardLine(required, Local("Requires", "前置蓝图"), Topic.Blueprint);
        foreach (var key in new[] { "PerksList", "ContainedPerks", "RequiredPerks" })
            foreach (var trait in Many(source, key))
                yield return TraitLine(trait);
        foreach (var key in new[] { "InitialStatModifiers", "StartingStatModifiers", "PassiveStatModifiers", "StatModifications",
            "PassiveStatEffects", "EffectsOnStats", "BlueprintStatModifications", "RequiredStatValues" })
            foreach (var mod in Many(source, key))
            {
                var stat = Optional(mod, "Stat");
                yield return new(Topic.Status, Friendly(stat, "GameName"),
                    Detail: key == "RequiredStatValues" ? Local("Condition", "条件") : Local("Effect", "影响")) { Source = stat };
            }
    }

    GuideEntry? DropLine(object drop, bool chance)
    {
        var range = Optional(drop, "Quantity");
        int low = Optional(range, "x") is int a ? Compat.Clamp(a, 0, 9999) : 0;
        int high = Optional(range, "y") is int b ? Compat.Clamp(b, low, 9999) : low;
        string detail = chance ? Local("Possible", "可能产出") : "";
        if (low != high)
            detail += "  " + low.ToString(CultureInfo.InvariantCulture) + Local(" to ", " 到 ") + high.ToString(CultureInfo.InvariantCulture);
        return CardLine(Optional(drop, "DroppedCard"), detail, Topic.Output, low == high && low > 0 ? low : 1);
    }
}

public sealed partial class Overlay
{
    string[] notes = Array.Empty<string>();
    int notePage;
    void Describe(GuideEntry row)
    {
        var lines = new List<string>();
        string text = Caption(state.Game.Explain(row), zh);
        for (int start = 0; start < text.Length;)
        {
            int end = start, units = 0;
            while (end < text.Length && units < 42)
            {
                int width = text[end] < 128 ? 1 : 2;
                if (units + width > 42) break;
                units += width;
                end += char.IsSurrogatePair(text, end) ? 2 : 1;
            }
            if (end < text.Length && text[end] != ' ')
            {
                int space = text.LastIndexOf(' ', end, end - start);
                if (space > start + (end - start) * 2 / 3) end = space;
            }
            string chunk = text.Substring(start, end - start).Trim();
            if (chunk.Length > 0) lines.Add(chunk);
            start = end;
        }
        notes = lines.ToArray();
        notePage = 0;
        page = Page.Description;
    }

    void DrawDescription()
    {
        const int count = 6;
        int pages = Math.Max(1, (notes.Length + count - 1) / count);
        for (int i = 0; i < count && i + notePage * count < notes.Length; ++i)
            Line(notes[i + notePage * count], 2 + i);
        if (Tap(T("Prev", "上页"), 8, 0, 3)) notePage = (notePage + pages - 1) % pages;
        Line(PageCount(notePage + 1, pages), 8, 1, 3);
        if (Tap(T("Next", "下页"), 8, 2, 3)) notePage = (notePage + 1) % pages;
        Line(T("Local text only", "详细说明仅在本机显示"), 9);
    }
}
