// SPDX-License-Identifier: GPL-3.0-only
using System.Globalization;
using System.Text;
namespace Island;

public enum Survivor { Other, Hunter, Farmer, Tourist, Mermaid, Custom }

// Only the summary goes over the wire. Personal character settings stay in Game.
public sealed record RoleInfo(Survivor Kind, int Traits, int? Difficulty, bool? Safety, int Day)
{
    public static bool Valid(RoleInfo? role) => role == null ||
        Compat.Defined(role.Kind) && role.Traits is >= 0 and <= 512 &&
        role.Difficulty is null or >= -100000 and <= 100000 && role.Day >= 0;
}

public static class Survivors
{
    // Stable game object IDs checked against the local compatibility sample.
    static readonly (Survivor Kind, string Id)[] presets =
    {
        (Survivor.Hunter, "bd4506e07fe677a4fa78775fff894607"),
        (Survivor.Farmer, "e6b16d2a28e3fc446b8ae75f2f60ad76"),
        (Survivor.Tourist, "78bf0df61ac1f2d4c91f72110e180ade"),
        (Survivor.Mermaid, "e58d3f2f795f3db439daae5d4bf677cd")
    };
    public static string Id(Survivor kind) => presets.FirstOrDefault(p => p.Kind == kind).Id ?? "";
    public static Survivor Identify(string id, bool custom, string internalName)
    {
        if (custom)
            return Survivor.Custom;
        foreach (var preset in presets)
            if (StringComparer.OrdinalIgnoreCase.Equals(id, preset.Id) ||
                StringComparer.OrdinalIgnoreCase.Equals(internalName, preset.Kind.ToString()))
                return preset.Kind;
        return Survivor.Other;
    }
}

public sealed partial class Game
{
    // Unity labels are untrusted, and an emoji must not be cut between UTF-16 units.
    internal static string Plain(string raw, int limit)
    {
        if (raw.Length == 0)
            return "";
        if (raw.Length <= limit && !char.IsWhiteSpace(raw[0]) && !char.IsWhiteSpace(raw[raw.Length - 1]))
        {
            int ascii = 0;
            while (ascii < raw.Length && raw[ascii] is >= ' ' and <= '~' and not ('<' or '>')) ascii++;
            if (ascii == raw.Length) return raw;
        }
        var output = new StringBuilder(Math.Min(raw.Length, limit));
        for (int i = 0; i < raw.Length && output.Length < limit; ++i)
        {
            char c = raw[i];
            if (char.IsHighSurrogate(c) && i + 1 < raw.Length && char.IsLowSurrogate(raw[i + 1]))
            {
                if (output.Length + 2 > limit)
                    break;
                output.Append(c).Append(raw[++i]);
            }
            else if (!char.IsControl(c) && !char.IsSurrogate(c) && c is not ('<' or '>') &&
                char.GetUnicodeCategory(c) is not (UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator))
                output.Append(c);
        }
        return output.ToString().Trim();
    }

    object? Optional(object? source, string key)
    {
        try { return Get(source, key); }
        catch { return null; }
    }

    string OptionalText(object? source, string key)
    {
        try { return Text(source, key); }
        catch { return ""; }
    }

    internal string CharacterStamp { get; private set; } = "";
    string characterName = "", portrait = "";
    string[]? perks;

    string[]? PerkKeys(object? list, bool saved)
    {
        if (list == null)
            return null;
        try
        {
            string[] keys = Elements(list, 512).Select(p => saved ? p.ToString()?.Trim() ?? "" : Text(p, "UniqueID")).ToArray();
            if (keys.Any(s => s.Length is 0 or > 128))
                return null;
            Array.Sort(keys, StringComparer.OrdinalIgnoreCase);
            return keys;
        }
        catch { return null; }
    }

    static string Signature(string name, string picture, string[]? ids)
    {
        // Length-prefix the parts. Sorting prevents an inventory refresh from changing identity.
        var buffer = new StringBuilder("IslandCoop/custom/1");
        foreach (var part in new[] { name, picture }.Concat(ids ?? new[] { "?" }))
            buffer.Append('|').Append(part.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(part);
        return Compat.Digest(Encoding.UTF8.GetBytes(buffer.ToString()));
    }

    (string Id, string Name, RoleInfo Info) ReadSurvivor(object manager, object player, int day)
    {
        string id = OptionalText(player, "UniqueID");
        string internalName = OptionalText(player, "name");
        var kind = Survivors.Identify(id, Optional(player, "CustomCharacter") is true, internalName);
        var traits = Optional(player, "CharacterPerks");
        int count = Optional(traits, "Count") is int n && n is >= 0 and <= 512 ? n : 0;
        int? difficulty = (Optional(player, "CharacterScore") ?? Optional(manager, "CharacterDifficultyScore")) is int score &&
            score is >= -100000 and <= 100000 ? score : null;
        var profile = new RoleInfo(kind, count, difficulty, Optional(manager, "IsSafeMode") as bool?, day);
        string display = Display(player, "CharacterName", "Survivor");
        if (kind == Survivor.Custom)
        {
            // A custom character may have an empty UniqueID or reuse a template.
            // Do not disclose the portrait path, biography, perk IDs or save fingerprint.
            characterName = OptionalText(Optional(player, "CharacterName"), "DefaultText");
            if (characterName.Length == 0)
                characterName = OptionalText(Optional(player, "CharacterName"), "LocalizedText");
            portrait = OptionalText(player, "PortraitID");
            perks = PerkKeys(traits, false);
            CharacterStamp = Signature(characterName, portrait, perks);
            display = Plain(characterName, 28);
            return ("custom", display.Length == 0 ? "Custom" : display, profile);
        }
        if (id.Length == 0)
            id = internalName;
        CharacterStamp = id;
        return (id, display, profile);
    }

    void VerifyCharacter(object snapshot, Reading sample)
    {
        if (sample.Role?.Kind == Survivor.Custom)
        {
            var data = Get(snapshot, "CharacterData");
            var keys = PerkKeys(Get(data, "CharacterPerks"), true);
            if (characterName.Length == 0 || keys == null || perks == null || Get(data, "IsValid") is false ||
                Text(data, "CharacterName") != characterName || Text(data, "PortraitID") != portrait ||
                !keys.SequenceEqual(perks, StringComparer.OrdinalIgnoreCase))
                throw new Refused("Saved character mismatch");
            return;
        }
        string who = Text(snapshot, "CurrentCharacter");
        if (who.Length > 0 && !who.Equals(sample.Character, StringComparison.OrdinalIgnoreCase))
            throw new Refused("Saved character mismatch");
    }
}
