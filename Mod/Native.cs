// SPDX-License-Identifier: GPL-3.0-only
using System.Text.Json.Serialization;
using System.Reflection;
namespace Island;

public sealed record Bundle([property: JsonRequired] int Item, [property: JsonRequired] int Count, [property: JsonRequired] int Index);
public sealed partial class Game
{
    IEnumerable<object> Elements(object? source, int limit = 4096)
    {
        if (source == null)
            yield break;
        int n = Convert.ToInt32(Get(source, "Count") ?? Get(source, "Length") ?? -1);
        var item = source.GetType().GetMethod("get_Item", Flags, null, new[] { typeof(int) }, null);
        if (n < 0 || n > limit || (source is not Array && item == null))
            throw new Refused("Unsupported card list");
        for (int i = 0; i < n; i++)
        {
            var part = source is Array a ? a.GetValue(i) : item!.Invoke(source, new object[] { i });
            if (part != null)
                yield return part;
        }
    }
    bool Ready() => SafeToWrite() && Get(gm, "LeavingEnvironment") is false &&
        StateName(gm!) == "SELECT" && !Flag(gm!, "PerformingObjectiveActions") &&
        !Flag(gm!, "AnyActionBlockers") && Get(gm, "DraggedCard") == null && Get(gm, "CurrentEventCard") == null;
    public SceneInfo? Observe()
    {
        if (gm == null)
            return null;
        try
        {
            var weather = Get(Get(gm, "CurrentWeatherCard"), "CardModel");
            string sky = weather == null ? "-" : Display(weather, "CardName", "-");
            var buildings = new SortedDictionary<string, int>();
            string progress = "-";
            foreach (var card in Elements(Get(gm, "AllCards"), 12000))
            {
                if (Flag(card, "Destroyed") || Flag(card, "InBackground") || Flag(card, "IsInventoryCard"))
                    continue;
                var model = Get(card, "CardModel");
                if (model == null)
                    continue;
                var type = Text(model, "CardType");
                if (Flag(card, "IsBlueprintInstance") || type == "Blueprint" && Get(card, "BlueprintData") != null)
                {
                    var pct = Convert.ToSingle(Get(card, "BlueprintBuildPercentage") ?? 0f);
                    if (float.IsFinite(pct))
                        progress = Display(model, "CardName", "Building") + " " + Math.Clamp(pct <= 1 ? pct * 100 : pct, 0, 100).ToString("0") + "%";
                }
                else if (type == "Base" && Text(Get(card, "CurrentSlotInfo"), "SlotType") == "Base")
                {
                    var label = Display(model, "CardName", "Base");
                    buildings[label] = buildings.GetValueOrDefault(label) + 1;
                }
            }
            var baseList = buildings.Select(p => p.Key + (p.Value == 1 ? "" : " x" + p.Value));
            string b = string.Join(", ", baseList);
            return new(sky, b.Length == 0 ? "-" : b.Length > 92 ? b[..92] + "..." : b, progress);
        }
        catch { return null; }
    }
    static MethodInfo? Method(Type type, string name, int count, bool isStatic = false) =>
        type.GetMethods(Flags).FirstOrDefault(m => m.Name == name && m.IsStatic == isStatic && !m.IsGenericMethod && m.GetParameters().Length == count);
    bool ModelOk(object model, int item)
    {
        if (Text(model, "CardType") != Materials.Type(item) || Materials.Index(Text(model, "UniqueID")) != item)
            return false;
        foreach (var key in new[] { "UniqueOnBoard", "HasInventory", "IsEquipment", "CanContainLiquid", "IsTravelCard", "HasOnDestroyDrops" })
            if (Get(model, key) is not false)
                return false;
        foreach (var key in new[] { "SpoilageTime", "UsageDurability", "FuelCapacity", "Progress", "SpecialDurability1", "SpecialDurability2", "SpecialDurability3", "SpecialDurability4" })
        {
            var value = Get(model, key);
            if (value == null || Get(value, "Active") is not false)
                return false;
        }
        return true;
    }
    bool Ground(object card, int item)
    {
        if (Get(card, "Destroyed") is not false || Get(card, "InBackground") is not false ||
           Get(card, "IsInventoryCard") is not false || Get(card, "IsPinned") is not false ||
           Get(card, "MarkedAsBlueprintIngredient") is not false || Get(card, "IsPerformingAction") is not false ||
           Get(card, "HasInventoryContent") is not false || Get(card, "IsBlueprintInstance") is not false ||
           Get(card, "CurrentContainer") != null || Get(card, "ContainedLiquid") != null ||
           !string.IsNullOrEmpty(Text(card, "CustomName")))
            return false;
        return Text(Get(card, "CurrentSlotInfo"), "SlotType") == Materials.Type(item);
    }
    List<(object Card, int Item, int Index)> Scan()
    {
        if (!Ready())
            throw new Refused("Wait for idle game");
        var list = new List<(object, int, int)>();
        var models = new Dictionary<int, bool>();
        foreach (var card in Elements(Need(gm!, "AllCards"), 12000))
        {
            var model = Get(card, "CardModel");
            if (model == null || Text(model, "CardType") is not ("Item" or "Base"))
                continue;
            int item = Materials.Index(Text(model, "UniqueID"));
            if (item < 0 || !Ground(card, item))
                continue;
            if (!models.TryGetValue(item, out bool ok))
                models[item] = ok = ModelOk(model, item);
            if (ok)
                list.Add((card, item, Int(card, "CardCreationIndex")));
        }
        return list;
    }
    public Bundle[] Inventory() => Scan().GroupBy(c => c.Item).OrderBy(g => g.Key)
        .Select(g => new Bundle(g.Key, g.Count(), g.First().Index)).ToArray();
    object? Model(int item)
    {
        var script = Find("UniqueIDScriptable");
        var card = Find("CardData");
        if (script == null || card == null)
            return null;
        foreach (var fn in script.GetMethods(Flags).Where(f => f.Name == "GetFromID" && f.IsStatic && f.GetParameters().Length == 1)
            .OrderByDescending(f => f.IsGenericMethodDefinition))
        {
            try
            {
                var call = fn.IsGenericMethodDefinition ? fn.MakeGenericMethod(card) : fn;
                var obj = call.Invoke(null, new object[] { Materials.Id(item) });
                // Some IL2CPP builds expose only a base wrapper from the non-generic
                // overload. Let the interop runtime verify its actual type before use.
                if (obj != null && !card.IsInstanceOfType(obj))
                {
                    var cast = obj.GetType().GetMethods(Flags).FirstOrDefault(m => m.Name == "TryCast" && !m.IsStatic &&
                        m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1 && m.GetParameters().Length == 0);
                    obj = cast?.MakeGenericMethod(card).Invoke(obj, null);
                }
                if (obj != null && card.IsInstanceOfType(obj) && ModelOk(obj, item))
                    return obj;
            }
            catch { }
        }
        return null;
    }
    MethodInfo? Remove() => Method(gm!.GetType(), "RemoveCard", 5);
    MethodInfo? Give() => Method(gm!.GetType(), "GiveCard", 2, true);
    MethodInfo? Coroutine(MethodInfo remove) => gm!.GetType().GetMethods(Flags)
        .FirstOrDefault(m => m.Name == "StartCoroutine" && !m.IsStatic && m.GetParameters().Length == 1 &&
            m.GetParameters()[0].ParameterType.IsAssignableFrom(remove.ReturnType));
    public Bundle Inspect(int item, Direction dir)
    {
        var entries = Scan().Where(a => a.Item == item).ToArray();
        if (dir == Direction.Store)
        {
            if (entries.Length == 0)
                throw new Refused("No loose item");
            var remove = Remove();
            if (remove == null || Coroutine(remove) == null)
                throw new Refused("Remove API missing");
        }
        else
        {
            if (Give() == null || Model(item) == null)
                throw new Refused("Unverified item model");
            if (Materials.Facility(item) && Elements(Need(gm!, "AllCards"), 12000).Any(c => !Flag(c, "Destroyed") && !Flag(c, "InBackground")
                && Materials.Index(Text(Get(c, "CardModel"), "UniqueID")) == item))
                throw new Refused("Facility already here");
        }
        return new(item, entries.Length, entries.Length == 0 ? -1 : entries[0].Index);
    }
    // Called exactly once after the local player confirms and a persistent reservation is acknowledged.
    public void Execute(Bundle before, Direction direction)
    {
        if (!Ready())
            throw new Refused("Game busy");
        if (direction == Direction.Take)
        {
            var item = Model(before.Item) ?? throw new Refused("Model unavailable");
            Give()!.Invoke(null, new object[] { item, true });
            return;
        }
        var physical = Scan().Single(c => c.Item == before.Item && c.Index == before.Index);
        var remove = Remove()!;
        var kind = remove.GetParameters()[3].ParameterType;
        if (!kind.IsEnum || !Enum.IsDefined(kind, "Standard"))
            throw new Refused("Unexpected remove API");
        var routine = remove.Invoke(gm, new object[] { physical.Card, true, false, Enum.Parse(kind, "Standard"), true });
        if (routine == null)
            throw new Refused("No card routine");
        Coroutine(remove)!.Invoke(gm, new[] { routine });
    }
    public bool Observed(Bundle before, Direction dir)
    {
        var now = Scan().Where(a => a.Item == before.Item).ToArray();
        return dir == Direction.Store ?
          now.Length == before.Count - 1 && now.All(c => c.Index != before.Index) : now.Length == before.Count + 1;
    }
    // A catch-up request may only use the game's own normal Rest action, and only if it fits the gap.
    object? RestAction()
    {
        if (!Ready())
            return null;
        var set = Get(gm, "TimeOptions");
        var action = Elements(Get(set, "Actions"), 128).FirstOrDefault();
        var label = Get(action, "ActionName");
        if (action == null || Text(label, "LocalizationKey") != "TimeSkipOptions_Actions[0].ActionName" ||
           Text(label, "DefaultText") != "Rest" || Flag(action, "IsTravellingAction") || Flag(action, "DestroysReceivingCard"))
            return null;
        return action;
    }
    public bool Idle
    {
        get
        {
            try
            {
                return Ready();
            }
            catch { return false; }
        }
    }
    public string CheckApi(Reading reading)
    {
        bool items = false, resolve = false, routines = false, canSave = false;
        try
        {
            if (SaveKey != null)
            {
                CheckSave(SaveKey, reading);
                canSave = true;
            }
        }
        catch { }
        try
        {
            _ = Inventory();
            items = true;
        }
        catch { }
        try
        {
            resolve = Model(0) != null;
        }
        catch { }
        try
        {
            routines = Give() != null && Remove() is { } rm && Coroutine(rm) != null;
        }
        catch { }
        return $"clock=OK save={canSave} scene={Observe() != null} bond={CanApply()} inventory={items} sticks={resolve} exchange={routines} rest={RestCost(reading.Scale) > 0}";
    }
    public int RestCost(int scale)
    {
        try
        {
            var act = RestAction();
            if (act == null)
                return 0;
            int ticks = Int(act, "UnmodifiedDaytimeCost"), mini = Int(act, "MiniTicksCost");
            if (Get(act, "TotalDaytimeCost") is int real && real > 0)
                ticks = Math.Max(ticks, real);
            return ticks > 0 && ticks <= 96 && mini >= 0 && mini <= scale ? ticks * scale + mini : 0;
        }
        catch { return 0; }
    }
    public void Rest(int scale, long budget)
    {
        int cost = RestCost(scale);
        var act = RestAction();
        if (act == null || cost <= 0 || cost > budget)
            throw new Refused("Rest does not fit");
        if (Method(act.GetType(), "EnoughDaylightPoints", 0)?.Invoke(act, null) is not true ||
           Method(act.GetType(), "QuickRequirementsCheck", 2)?.Invoke(act, new object?[] { null, true }) is not true)
            throw new Refused("Rest blocked in game");
        var run = Method(gm!.GetType(), "PerformAction", 3, true) ?? throw new Refused("Rest API missing");
        run.Invoke(null, new object?[] { act, null, false });
    }
}
