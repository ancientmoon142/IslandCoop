// SPDX-License-Identifier: GPL-3.0-only
namespace Island;

// One offline planning sheet per installation. It holds only the original perk
// identifiers, never an actor, name, portrait, unlock flag or a game save.
public sealed record PerkPlan([property: JsonRequired] int Schema, [property: JsonRequired] string[] Perks)
{
    internal static bool ValidKey(string? id) => Goal.CardId(id) && id != "00000000000000000000000000000000";
    public static bool Valid(PerkPlan? plan) => plan is { Schema: 1, Perks: { Length: <= 512 } } &&
        plan.Perks.All(ValidKey) && plan.Perks.Distinct(StringComparer.Ordinal).Count() == plan.Perks.Length;
}

public sealed partial class Session
{
    PerkPlan? draft;
    public bool PlanUnavailable { get; private set; }
    public bool PlanInMemory => storagePath == null;
    string? DraftFile => storagePath == null ? null : Path.Combine(storagePath, "character-plan.json");

    public IReadOnlyList<string> PerkIds
    {
        get
        {
            if (draft == null)
            {
                draft = new(1, Array.Empty<string>());
                if (DraftFile is string file)
                {
                    try
                    {
                        if (File.Exists(file))
                        {
                            if (new FileInfo(file).Length > 32 * 1024) throw new InvalidDataException();
                            var loaded = Files.Read<PerkPlan>(file);
                            if (!PerkPlan.Valid(loaded)) throw new InvalidDataException();
                            draft = loaded;
                        }
                        else if (File.Exists(file + ".new"))
                            PlanUnavailable = true;
                    }
                    catch { PlanUnavailable = true; }
                }
            }
            return draft.Perks;
        }
    }

    public bool SetPerks(IEnumerable<string> ids)
    {
        _ = PerkIds;
        var replacement = new PerkPlan(1, ids.Take(513).ToArray());
        if (PlanUnavailable || !PerkPlan.Valid(replacement)) return false;
        try
        {
            if (DraftFile is string file) Files.Write(file, replacement);
            draft = replacement;
            return true;
        }
        catch { return false; }
    }

    public bool TogglePerk(string id)
    {
        if (!PerkPlan.ValidKey(id)) return false;
        var old = PerkIds;
        return SetPerks(old.Contains(id) ? old.Where(p => p != id) : old.Concat(new[] { id }));
    }
}

public sealed partial class Game
{
    IEnumerable<GuideEntry?> PlannedPerks(object manager, IReadOnlyList<string> plan)
    {
        if (plan.Count == 0) yield break;
        var pending = new HashSet<string>(plan);
        var lines = new Dictionary<string, GuideEntry>();
        foreach (var trait in Many(manager, "AllPerks").Concat(Many(Optional(manager, "CurrentPlayerCharacter"), "CharacterPerks", 512)))
        {
            string id = OptionalText(trait, "UniqueID").ToLowerInvariant();
            if (pending.Remove(id))
                lines[id] = TraitLine(trait);
            if (pending.Count == 0) break;
            yield return null;
        }
        foreach (var id in plan)
        {
            if (!lines.TryGetValue(id, out var line) && ResolveObject("CharacterPerk", id) is { } trait)
                line = TraitLine(trait);
            yield return line != null && line.Title.Length > 0 ? line :
                new GuideEntry(Topic.Perk, Local("Missing perk ", "未载入特质 ") + id.Substring(0, 8)) { Perk = id };
        }
    }
}

public sealed partial class Overlay
{
    string PlanStatus => state.PlanUnavailable ? T("Could not read plan   File kept", "无法读取方案 已保留原文件") :
        state.PlanInMemory ? T("Session only", "仅本次有效") : T("Local plan saved", "已保存本地方案");

    void ChangePerk(Handbook current, GuideEntry row)
    {
        if (row.Perk == null) return;
        bool selected = state.PerkIds.Contains(row.Perk);
        if (!Tap(selected ? T("Remove from plan", "从方案移除") : T("Add to plan", "加入自建方案"), 8)) return;
        if (!state.TogglePerk(row.Perk))
        {
            bookMessage = state.PlanUnavailable ? PlanStatus : T("Could not save plan", "方案未保存");
            return;
        }
        if (current.Section == Shelf.Draft)
        {
            int last = pageNumber;
            Browse(Shelf.Draft);
            pageNumber = last;
        }
        bookMessage = PlanStatus;
    }

    void Visit(Handbook current, Shelf target, GuideEntry? parent = null)
    {
        history.Push((current.Section, current.Preview, current.Parent, filter, pageNumber, search));
        Browse(target, parent: parent);
    }

    void DrawPlanBar(Handbook current)
    {
        if (current.Section == Shelf.Character)
        {
            var traits = current.Entries.Where(e => e.Topic == Topic.Perk).ToArray();
            if (traits.Length > 0 && traits.All(e => e.Perk != null) &&
                Twice("copy-plan-" + current.Preview, T("Copy perks", "复制特质"), T("Replace plan?", "替换方案"), 9, 0, 2))
            {
                if (state.SetPerks(traits.Select(e => e.Perk!).Distinct()))
                    Visit(current, Shelf.Draft);
                else
                    bookMessage = T("Could not save plan", "方案未保存");
                return;
            }
            if (Tap(bookMessage ?? T("My plan", "自建方案") + "  " + state.PerkIds.Count, 9, 1, 2))
                Visit(current, Shelf.Draft);
        }
        else
        {
            long rating = current.Entries.Sum(e => (long)(e.Rating ?? 0));
            string warning = current.Entries.Any(e => e.Rating == null) ? T("  Some unknown", " 有未知分值") : "";
            Line(state.PlanUnavailable ? PlanStatus : T("Perk sum ", "特质合计 ") + rating + warning, 9, 0, 3);
            if (history.Count < 6 && Tap(T("Add perks", "添加特质"), 9, 1, 3))
            {
                Visit(current, Shelf.Perks);
                return;
            }
            if (current.Entries.Count > 0 &&
                Twice("clear-plan", T("Clear", "清空"), T("Clear plan?", "确认清空"), 9, 2, 3))
            {
                if (state.SetPerks(Array.Empty<string>()))
                    Browse(Shelf.Draft);
                else
                    bookMessage = T("Could not save plan", "方案未保存");
            }
        }
    }
}
