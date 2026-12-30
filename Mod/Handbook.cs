// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.Globalization;
namespace Island;

public enum Shelf { Character, Pack, Ground, World, Health, Tasks, Plans, Events, Notes, Actions, Almanac, Perks, Cards, Related, Draft }

// No source objects are serialized or passed to the transport.
public sealed record GuideEntry(Topic Topic, string Title, string? Card = null, int Count = 1, string Detail = "")
{
    internal object? Source { get; init; }
    public int? OnHand { get; init; }
    public int? Missing => OnHand == null ? null : Math.Max(0, Count - OnHand.Value);
    internal string? Perk { get; init; }
    internal int? Rating { get; init; }
    internal bool Stack { get; init; }
}

public sealed class Handbook : IDisposable
{
    internal const int Limit = 32768;
    readonly IEnumerator<GuideEntry?> source;
    readonly Dictionary<(Topic, string, string), int> seen = new();
    readonly List<GuideEntry> rows = new();
    public IReadOnlyList<GuideEntry> Entries => rows;
    public bool Done { get; private set; }
    public bool Partial { get; private set; }
    public int Checked { get; private set; }
    public Shelf Section { get; }
    public Survivor Preview { get; }
    public GuideEntry? Parent { get; }
    internal Handbook(IEnumerable<GuideEntry?> contents, Shelf section, Survivor preview, GuideEntry? parent)
    {
        source = contents.GetEnumerator();
        Section = section;
        Preview = preview;
        Parent = parent;
    }

    // Advance on the Unity thread. In particular, iterating an IL2CPP registry must not
    // block the game until every object is inspected or run on a background worker.
    public void Advance()
    {
        if (Done) return;
        var time = Stopwatch.StartNew();
        try
        {
            for (int i = 0; i < 96 && (i == 0 || time.ElapsedMilliseconds < 3); i++)
            {
                if (!source.MoveNext())
                {
                    Dispose();
                    return;
                }
                if (++Checked > Limit)
                {
                    Partial = true;
                    Dispose();
                    return;
                }
                if (source.Current is not { } row || !Room.Label(row.Title, 28))
                    continue;
                if (row.Stack && row.Card != null)
                {
                    var key = (row.Topic, row.Card, row.Detail);
                    if (seen.TryGetValue(key, out int old))
                    {
                        rows[old] = rows[old] with { Count = rows[old].Count + row.Count };
                        continue;
                    }
                    seen[key] = rows.Count;
                }
                rows.Add(row);
            }
        }
        catch
        {
            // A Unity dictionary can change while the book is open. Keep what was
            // read, mark it partial and let the user refresh the snapshot.
            Partial = true;
            Dispose();
        }
    }

    public void Dispose()
    {
        if (Done) return;
        Done = true;
        try { source.Dispose(); }
        catch { Partial = true; }
    }
}

public sealed partial class Game
{
    string Local(string english, string chinese) => UseLocalized ? chinese : english;
    string Friendly(object? model, string field, string fallback = "")
    {
        if (model == null) return "";
        var label = Optional(model, field);
        string value = UseLocalized ? OptionalText(label, "LocalizedText") : "";
        if (value.Length == 0) value = OptionalText(label, "DefaultText");
        if (value.Length == 0) value = OptionalText(model, "name");
        if (value.Length == 0) value = fallback;
        var readable = Readable(value, 28);
        return readable.Length != 0 ? readable : Readable(OptionalText(model, "name"), 28);
    }

    static string Percent(float value) => Compat.Clamp(value <= 1 ? value * 100 : value, 0, 100)
        .ToString("0", CultureInfo.InvariantCulture) + "%";

    static Topic Category(string value) => value switch
    {
        "Item" => Topic.Item, "Base" => Topic.Base, "Location" => Topic.Location, "Event" => Topic.Event,
        "Environment" => Topic.Environment, "Weather" => Topic.Weather, "Hand" => Topic.Hand,
        "Blueprint" => Topic.Blueprint, "Explorable" => Topic.Explorable, "Liquid" => Topic.Liquid,
        "EnvImprovement" => Topic.EnvImprovement, "EnvDamage" => Topic.EnvDamage,
        _ => Topic.Other
    };

    GuideEntry? CardLine(object? model, string detail = "", Topic? kind = null, int count = 1, bool stack = false)
    {
        if (model == null) return null;
        string label = Friendly(model, "CardName");
        if (label.Length == 0) return null;
        string id = OptionalText(model, "UniqueID").ToLowerInvariant();
        Topic topic = kind ?? Category(OptionalText(model, "CardType"));
        if (topic == Topic.Item && Optional(model, "IsEquipment") is true)
            topic = Topic.Equipment;
        return new(topic, label, Goal.CardId(id) ? id : null, count, detail) { Source = model, Stack = stack };
    }

    GuideEntry? LiveCard(object? card, bool stack = false)
    {
        if (card == null || Optional(card, "Destroyed") is true || Optional(card, "InBackground") is true)
            return null;
        object? model = Optional(card, "CardModel");
        string info = "";
        if (Optional(card, "IsBlueprintInstance") is true && Optional(card, "BlueprintBuildPercentage") is float progress &&
            Compat.Finite(progress))
            info = Percent(progress);
        else if (Optional(card, "CurrentLiquidQuantity") is float units && units > 0 && Compat.Finite(units))
            info = units.ToString("0.##", CultureInfo.InvariantCulture);
        else
        {
            foreach (var pair in new[] { ("SpoilageTime", "CurrentSpoilagePercent"), ("UsageDurability", "CurrentUsagePercent"), ("FuelCapacity", "CurrentFuelPercent") })
                if (Optional(Optional(model, pair.Item1), "Active") is true && Optional(card, pair.Item2) is float rate && Compat.Finite(rate))
                {
                    info = Percent(rate);
                    break;
                }
        }
        return CardLine(model, info, stack: stack);
    }

    IEnumerable<object> Many(object? owner, string key, int max = 12000) => Elements(Optional(owner, key), max);

    public Handbook OpenBook(Shelf section, Survivor preview = Survivor.Other, GuideEntry? parent = null, IReadOnlyList<string>? plan = null)
        => new(Contents(section, preview, parent, plan), section, preview, parent);

    IEnumerable<GuideEntry?> Contents(Shelf section, Survivor preview, GuideEntry? parent, IReadOnlyList<string>? plan)
    {
        object? manager = gm;
        if (manager == null && section is Shelf.Draft or Shelf.Character or Shelf.Perks or Shelf.Related or Shelf.Cards or Shelf.Almanac)
            manager = gmType ?? GameType("GameManager");
        if (manager == null)
            yield break;
        switch (section)
        {
            case Shelf.Draft:
                if (plan != null)
                    foreach (var perk in PlannedPerks(manager, plan))
                        yield return perk;
                break;
            case Shelf.Character:
                foreach (var line in CharacterLines(manager, preview))
                    yield return line;
                break;
            case Shelf.Pack:
            case Shelf.Ground:
                foreach (var card in Many(manager, "AllCards"))
                {
                    string slot = OptionalText(Optional(card, "CurrentSlotInfo"), "SlotType");
                    bool inside = Optional(card, "IsInventoryCard") is true || Optional(card, "CurrentContainer") != null ||
                        slot is "Hand" or "Equipment" or "Inventory";
                    yield return inside == (section == Shelf.Pack) ? LiveCard(card, true) : null;
                }
                break;
            case Shelf.World:
                yield return CardLine(Optional(manager, "CurrentEnvironment"), Local("Here", "所在地点"));
                yield return LiveCard(Optional(manager, "CurrentWeatherCard"));
                yield return LiveCard(Optional(manager, "CurrentExplorableCard"));
                foreach (var site in Many(manager, "LocationCards"))
                    yield return LiveCard(site);
                foreach (var improvement in Many(manager, "UnlockedImprovements"))
                    yield return CardLine(improvement);
                break;
            case Shelf.Health:
                foreach (var stat in Many(manager, "AllStats"))
                {
                    object? model = Optional(stat, "StatModel");
                    if (Optional(model, "VisibleInDetailedList") is not true)
                    {
                        yield return null;
                        continue;
                    }
                    string value = Optional(stat, "NormalizedVisibleValue") is float number && Compat.Finite(number)
                        ? Percent(Compat.Clamp(number, 0, 1)) : "";
                    yield return new(Topic.Status, Friendly(model, "GameName"), Detail: value) { Source = stat };
                }
                break;
            case Shelf.Tasks:
                var hidden = new HashSet<string>(Many(manager, "HiddenObjectives").Select(o => OptionalText(o, "UniqueID")));
                foreach (var task in Many(manager, "AllObjectives"))
                {
                    if (Optional(task, "JournalObjective") is not true || hidden.Contains(OptionalText(task, "UniqueID")))
                    {
                        yield return null;
                        continue;
                    }
                    string mark = Optional(task, "Complete") is true ? Local("Done", "已完成") :
                        Optional(task, "CompletionPercent") is float part && Compat.Finite(part) ? Percent(part) : "";
                    yield return new(Topic.Journal, Friendly(task, "ObjectiveDescription"), Detail: mark) { Source = task };
                }
                break;
            case Shelf.Plans:
                var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var key in new[] { "BlueprintModelCards", "PurchasableBlueprintCards" })
                    foreach (var design in Many(manager, key))
                    {
                        string name = OptionalText(design, "UniqueID");
                        string info = key == "PurchasableBlueprintCards" ? Local("Research", "研究") : "";
                        yield return name.Length == 0 || known.Add(name) ? CardLine(design, info, Topic.Blueprint) : null;
                    }
                foreach (var card in Many(manager, "AllCards"))
                    yield return Optional(card, "IsBlueprintInstance") is true ? LiveCard(card) : null;
                break;
            case Shelf.Events:
                yield return LiveCard(Optional(manager, "CurrentEventCard"));
                var encounter = CurrentEncounter();
                if (encounter != null)
                    yield return new(Topic.Encounter, Friendly(encounter, "EncounterTitle",
                        Friendly(encounter, "EnemyName"))) { Source = encounter };
                foreach (var past in Many(manager, "EncounteredEvents"))
                    yield return CardLine(past, Local("Seen", "已遇到"), Topic.Event);
                break;
            case Shelf.Notes:
                foreach (var line in Notes(manager))
                    yield return line;
                break;
            case Shelf.Actions:
                foreach (var line in Activities(manager))
                    yield return line;
                break;
            case Shelf.Perks:
                bool found = false;
                foreach (var trait in Many(manager, "AllPerks"))
                {
                    found = true;
                    yield return TraitLine(trait);
                }
                if (!found)
                {
                    var perkType = GameType("CharacterPerk");
                    foreach (var model in RegistryValues())
                        yield return AsModel(model, perkType) is { } perk ? TraitLine(perk) : null;
                }
                break;
            case Shelf.Cards:
            case Shelf.Almanac:
                foreach (var row in Registry(section == Shelf.Cards))
                    yield return row;
                break;
            case Shelf.Related:
                if (parent?.Source != null)
                    foreach (var row in Linked(parent))
                        yield return row;
                break;
        }
    }

    object? EncounterWindow() => Optional(GameType("EncounterPopup"), "Instance");
    bool InEncounter() => Optional(EncounterWindow(), "OngoingEncounter") is true;
    object? CurrentEncounter()
    {
        var popup = EncounterWindow();
        return Optional(popup, "OngoingEncounter") is true ? Optional(Optional(popup, "CurrentEncounter"), "EncounterModel") : null;
    }
    GuideEntry TraitLine(object trait)
    {
        string key = OptionalText(trait, "UniqueID").ToLowerInvariant();
        int? rating = Optional(trait, "DifficultyRating") as int?;
        string points = rating?.ToString("+0;-0;0", CultureInfo.InvariantCulture) ?? "";
        if (Optional(trait, "StartUnlocked") is true) points += Local("   Initial", "   初始");
        else if (Optional(trait, "Complete") is true) points += Local("   Completed", "   已达成");
        else if (Optional(trait, "StartUnlocked") is false) points += Local("   Check unlock", "   核对解锁");
        return new(Topic.Perk, Friendly(trait, "PerkName"), Detail: points)
        {
            Source = trait, Perk = PerkPlan.ValidKey(key) ? key : null, Rating = rating
        };
    }

    IEnumerable<GuideEntry?> CharacterLines(object manager, Survivor preview)
    {
        var mode = Optional(manager, "CurrentGamemode");
        object? player = Optional(manager, "CurrentPlayerCharacter");
        if (preview != Survivor.Other)
        {
            bool IsMatch(object p) => Survivors.Identify(OptionalText(p, "UniqueID"),
                Optional(p, "CustomCharacter") is true, OptionalText(p, "name")) == preview;
            if (player == null || !IsMatch(player))
            {
                player = preview == Survivor.Custom ? null : Many(mode, "PlayableCharacters", 256)
                    .Concat(Many(mode, "PremadeCustomCharacters", 256)).FirstOrDefault(IsMatch) ??
                    ResolveObject("PlayerCharacter", Survivors.Id(preview));
            }
        }
        if (player == null)
            yield break;
        string score = Optional(player, "CharacterScore") is int value ?
            Local("Difficulty ", "难度 ") + value : "";
        yield return new(Topic.Survivor, Friendly(player, "CharacterName", preview.ToString()), Detail: score) { Source = player };
        if (mode != null)
            yield return new(Topic.Mode, Friendly(mode, "ModeName")) { Source = mode };
        if (preview == Survivor.Other || player == Optional(manager, "CurrentPlayerCharacter"))
            foreach (var package in Many(manager, "CurrentModifierPackages"))
                yield return new(Topic.Mode, Friendly(package, "PackageName")) { Source = package };
        yield return CardLine(Optional(player, "Environment"), Local("Start", "起点"));
        yield return CardLine(Optional(player, "Weather"), Local("Start", "初始"));
        foreach (var trait in Many(player, "CharacterPerks", 512))
            yield return TraitLine(trait);
        foreach (var list in new[] { "StartingClothes", "BaseAndItemCards", "Locations" })
            foreach (var card in Many(player, list))
                yield return CardLine(card, Local("Start", "初始"), stack: true);
    }

    // The count is a snapshot across bags and the ground. The game still checks
    // the actual recipe, durability, reservations and containers at craft time.
    IEnumerable<GuideEntry?> Linked(GuideEntry parent)
    {
        Dictionary<string, int>? counts = null;
        foreach (var row in Related(parent.Source!))
        {
            if (gm == null || row is not { Topic: Topic.Ingredient, Card: not null, Count: > 0 } ||
                parent.Topic is not (Topic.Blueprint or Topic.Action or Topic.Journal) && Optional(parent.Source, "BlueprintStages") == null)
            {
                yield return row;
                continue;
            }
            if (counts == null)
            {
                counts = new(StringComparer.OrdinalIgnoreCase);
                foreach (var card in Many(gm, "AllCards"))
                {
                    if (Optional(card, "Destroyed") is false && Optional(card, "InBackground") is false &&
                        Optional(card, "CardModel") is { } model && OptionalText(model, "CardType") != "Liquid")
                    {
                        string key = OptionalText(model, "UniqueID");
                        counts.TryGetValue(key, out int previous);
                        counts[key] = previous + 1;
                    }
                    yield return null;
                }
            }
            if (OptionalText(row.Source, "CardType") == "Liquid")
            {
                yield return row;
                continue;
            }
            counts.TryGetValue(row.Card, out int amount);
            yield return row with { OnHand = amount };
        }
    }

    string LiquidAmount(object condition)
    {
        var range = Optional(condition, "RequiredQuantity");
        if (Optional(range, "x") is not float lo || !Compat.Finite(lo) || lo <= 0)
            return "";
        var text = "  " + lo.ToString("0.##", CultureInfo.InvariantCulture);
        if (Optional(range, "y") is float hi && Compat.Finite(hi) && hi > lo)
            text += Local(" to ", " 到 ") + hi.ToString("0.##", CultureInfo.InvariantCulture);
        return text;
    }

    IEnumerable<GuideEntry?> Related(object source)
    {
        int stage = 0;
        foreach (var step in Many(source, "BlueprintStages"))
        {
            stage++;
            foreach (var element in Many(step, "RequiredElements"))
            {
                int amount = Optional(element, "RequiredQuantity") is int quantity ? Compat.Clamp(quantity, 0, 9999) : 1;
                string detail = Local("Stage ", "阶段 ") + stage + (Optional(element, "DontSpend") is true ? Local("   keep", "   保留") : "");
                if (amount == 0) detail += Local("   Check quantity in game", "   数量以游戏为准");
                var item = Optional(element, "RequiredCard");
                if (item != null)
                    yield return CardLine(item, detail, Topic.Ingredient, amount);
                else
                {
                    var group = Optional(element, "RequiredTabGroup");
                    yield return new(Topic.Ingredient, Friendly(group, "TabName"), Count: amount, Detail: detail) { Source = group };
                }
                var liquid = Optional(element, "RequiredLiquidContent");
                if (Optional(liquid, "IsActive") is true)
                {
                    string amountText = LiquidAmount(liquid!);
                    string label = detail + Local("   Liquid", "   液体") + amountText;
                    if (Optional(liquid, "RequiredLiquid") is { } fluid)
                        yield return CardLine(fluid, label, Topic.Ingredient);
                    else if (Optional(liquid, "RequiredGroup") is { } accepted)
                        yield return new(Topic.Ingredient, Friendly(accepted, "TabName"), Detail: label) { Source = accepted };
                    else if (amountText.Length == 0 && Optional(liquid, "IsEmpty") is true)
                        yield return new(Topic.Condition, Local("Empty container", "空容器"), Detail: detail);
                    else
                        yield return new(Topic.Condition, Local("Liquid requirement", "液体要求") + amountText, Detail: detail);
                }
            }
        }
        foreach (var drop in Many(source, "BlueprintResult"))
            yield return DropLine(drop, Optional(source, "BPRandomSingleDrop") is true);
        foreach (var list in new[] { "DismantleActions", "CardInteractions", "PlayerActions", "OnCompleteActions", "OnStatsChangeActions", "Actions" })
        {
            int number = 0;
            foreach (var action in Many(source, list))
                yield return ActionLine(action, list, ++number);
        }
        foreach (var tag in Many(source, "CardTags"))
            yield return new(Topic.Tag, Friendly(tag, "InGameName"));
        foreach (var status in Many(source, "CurrentStatuses").Concat(Many(source, "Statuses")))
            yield return new(Topic.Status, Friendly(status, "GameName")) { Source = status };
        foreach (var link in MoreLinks(source))
            yield return link;
        foreach (var key in new[] { "AddedCards", "EquippedCards", "StartingClothes", "BaseAndItemCards", "Locations" })
            foreach (var card in Many(source, key))
                yield return CardLine(card, Local("Start", "初始"), stack: true);
        foreach (var perk in Many(source, "CharacterPerks"))
            yield return TraitLine(perk);
        foreach (var key in new[] { "Environment", "Weather", "OverrideEnvironment", "OverrideWeather" })
            yield return CardLine(Optional(source, key));
    }
}
