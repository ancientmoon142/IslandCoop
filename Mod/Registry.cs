// SPDX-License-Identifier: GPL-3.0-only
using System.Collections;
using System.Reflection;
namespace Island;

public sealed partial class Game
{
    readonly Dictionary<string, Type?> gameTypes = new();

    Type? GameType(string name)
    {
        if (gameTypes.TryGetValue(name, out var t)) return t;
        return gameTypes[name] = Find(name);
    }

    readonly Dictionary<(Type, Type), MethodInfo?> casts = new();
    object? AsModel(object? obj, Type? type)
    {
        if (obj == null || type == null) return null;
        if (type.IsInstanceOfType(obj)) return obj;
        // The Android iterator can expose a base IL2CPP wrapper.
        var key = (obj.GetType(), type);
        if (!casts.TryGetValue(key, out var cast))
        {
            try
            {
                cast = key.Item1.GetMethods(Flags).FirstOrDefault(m => m.Name == "TryCast" && !m.IsStatic &&
                    m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1 &&
                    m.GetParameters().Length == 0)?.MakeGenericMethod(type);
            }
            catch { cast = null; }
            casts[key] = cast;
        }
        try { return cast?.Invoke(obj, null); }
        catch { return null; }
    }

    object? ResolveObject(string typeName, string id)
    {
        var script = GameType("UniqueIDScriptable");
        var type = GameType(typeName);
        if (script == null || type == null || !Goal.CardId(id)) return null;
        if (Optional(script, "AllUniqueObjects") is IDictionary registry && AsModel(registry[id], type) is { } known &&
            id.Equals(OptionalText(known, "UniqueID"), StringComparison.OrdinalIgnoreCase))
            return known;
        foreach (var fn in script.GetMethods(Flags).Where(f => f.Name == "GetFromID" && f.IsStatic &&
            f.GetParameters().Length == 1 && f.GetParameters()[0].ParameterType == typeof(string))
            .OrderByDescending(f => f.IsGenericMethodDefinition))
        {
            try
            {
                var call = fn.IsGenericMethodDefinition ? fn.MakeGenericMethod(type) : fn;
                var obj = AsModel(call.Invoke(null, new object[] { id }), type);
                if (obj != null && id.Equals(Text(obj, "UniqueID"), StringComparison.OrdinalIgnoreCase))
                    return obj;
            }
            catch { }
        }
        return null;
    }

    internal string? LocalCardName(string id)
    {
        var model = ResolveObject("CardData", id);
        return model == null ? null : Friendly(model, "CardName");
    }

    // Keep all reads local, on the Unity thread. Enumerate values only. No writes, spawning,
    // unlock operations or calls of game actions are needed to browse the game's registry.
    IEnumerable<object> RegistryValues()
    {
        var dictionary = Optional(GameType("UniqueIDScriptable"), "AllUniqueObjects");
        if (dictionary == null)
            throw new NotSupportedException();
        if (dictionary is IDictionary managed)
        {
            foreach (object? model in managed.Values)
                if (model != null) yield return model;
            yield break;
        }
        object source = Optional(dictionary, "Values") ?? dictionary;
        bool pairs = ReferenceEquals(source, dictionary);
        var cursor = Method(source.GetType(), "GetEnumerator", 0)?.Invoke(source, null);
        if (cursor == null)
            throw new NotSupportedException();
        var advance = Method(cursor.GetType(), "MoveNext", 0) ?? throw new NotSupportedException();
        try
        {
            for (int n = 0; n <= Handbook.Limit; n++)
            {
                if (advance.Invoke(cursor, null) is not true) yield break;
                var current = Get(cursor, "Current");
                var value = pairs ? Get(current, "Value") : current;
                if (value != null) yield return value;
            }
            throw new NotSupportedException();
        }
        finally { Method(cursor.GetType(), "Dispose", 0)?.Invoke(cursor, null); }
    }

    static readonly (string Type, string Name, Topic Section)[] models =
    {
        ("CardData", "CardName", Topic.Item),
        ("CharacterPerk", "PerkName", Topic.Perk),
        ("PlayerCharacter", "CharacterName", Topic.Survivor),
        ("Objective", "ObjectiveDescription", Topic.Journal),
        ("GameStat", "GameName", Topic.Status),
        ("Encounter", "EncounterTitle", Topic.Encounter),
        ("Gamemode", "ModeName", Topic.Mode),
        ("GameModifierPackage", "PackageName", Topic.Mode),
        ("PerkGroup", "GroupName", Topic.Perk),
        ("PerkTabGroup", "TabName", Topic.Perk),
        ("BookmarkGroup", "GroupName", Topic.Other),
        ("ExclusiveCardOnBoardGroup", "name", Topic.Other),
        ("EndgameLogCategory", "name", Topic.Journal),
        ("LocalTickCounter", "name", Topic.Other),
        ("SelfTriggeredAction", "name", Topic.Action),
        ("CompletableObject", "name", Topic.Journal)
    };

    IEnumerable<GuideEntry?> NativeLists(bool cards)
    {
        if (cards)
        {
            foreach (var key in new[] { "AllBlueprintModels", "BlueprintModelCards", "PurchasableBlueprintCards",
                "EncounteredEvents", "UnlockedImprovements" })
                foreach (var card in Many(gm, key))
                    yield return CardLine(card);
            foreach (var card in Many(gm, "AllCards"))
                yield return CardLine(Optional(card, "CardModel"));
        }
        else
        {
            foreach (var trait in Many(gm, "AllPerks")) yield return TraitLine(trait);
            foreach (var objective in Many(gm, "AllObjectives"))
                yield return new(Topic.Journal, Friendly(objective, "ObjectiveDescription")) { Source = objective };
            foreach (var stat in Many(gm, "AllStats"))
            {
                var model = Optional(stat, "StatModel");
                yield return new(Topic.Status, Friendly(model, "GameName")) { Source = model };
            }
        }
    }

    IEnumerable<GuideEntry?> Registry(bool cards)
    {
        // Some proxy sets expose the game lists but not the dictionary iterator.
        // In that case show what we can read with a visible incomplete indicator.
        using var iterator = RegistryRows(cards).GetEnumerator();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool failed = false;
        while (true)
        {
            bool more;
            try { more = iterator.MoveNext(); }
            catch { failed = true; break; }
            if (!more) break;
            if (iterator.Current is { } row)
                seen.Add(row.Card ?? OptionalText(row.Source, "UniqueID"));
            yield return iterator.Current;
        }
        if (failed || seen.Count == 0)
        {
            foreach (var line in NativeLists(cards))
            {
                string id = line == null ? "" : line.Card ?? OptionalText(line.Source, "UniqueID");
                yield return id.Length == 0 || seen.Add(id) ? line : null;
            }
            throw new NotSupportedException("Registry unavailable");
        }
    }

    IEnumerable<GuideEntry?> RegistryRows(bool cards)
    {
        var recorded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in RegistryValues())
        {
            GuideEntry? row = null;
            string uid = OptionalText(entry, "UniqueID");
            if (uid.Length == 0 || recorded.Add(uid))
            {
                foreach (var spec in models)
                {
                    if (cards && spec.Type != "CardData") break;
                    object? value = AsModel(entry, GameType(spec.Type));
                    if (value == null) continue;
                    if (spec.Type == "CardData")
                        row = cards ? CardLine(value) : null;
                    else if (spec.Type == "CharacterPerk")
                        row = TraitLine(value);
                    else
                        row = new(spec.Section, Friendly(value, spec.Name)) { Source = value };
                    break;
                }
            }
            yield return row;
        }
    }
}
