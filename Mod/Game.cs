// SPDX-License-Identifier: GPL-3.0-only
using System.Reflection;
using System.Globalization;
namespace Island;

// Access is restricted to the Unity thread. The network only receives immutable readings.
public sealed partial class Game
{
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;
    public const string Loneliness = "3dc9b7924c4bec142af1c255f6df235d";
    readonly Dictionary<(Type, string), MemberInfo?> members = new();
    Type? gmType;
    object? gm;
    public bool UseLocalized
    {
        get; set;
    }
    public bool Busy
    {
        get; private set;
    }
    public string State { get; private set; } = "Open a game save";
    public bool Live => gm != null;
    public Game(Type? testType = null) => gmType = testType;
    public static Type? Find(string name)
    {
        var assemblies = AppDomain.CurrentDomain.GetAssemblies();
        foreach (var id in new[] { "Assembly-CSharp", "Il2CppAssembly-CSharp", "Il2CppAssembly_CSharp" })
        {
            try
            {
                var a = assemblies.FirstOrDefault(x => x.GetName().Name == id) ?? Assembly.Load(new AssemblyName(id));
                Type? t = a.GetType(name) ?? a.GetType("Il2Cpp" + name) ?? a.GetType("Il2Cpp." + name);
                if (t != null)
                    return t;
            }
            catch { }
        }
        return null;
    }
    MemberInfo? Member(Type type, string name)
    {
        if (members.TryGetValue((type, name), out var m))
            return m;
        for (var t = type; t != null; t = t.BaseType)
        {
            m = (MemberInfo?)t.GetProperty(name, Flags | BindingFlags.DeclaredOnly) ?? t.GetField(name, Flags | BindingFlags.DeclaredOnly);
            if (m != null)
                break;
        }
        members[(type, name)] = m;
        return m;
    }
    object? Get(object? obj, string name)
    {
        if (obj == null)
            return null;
        var type = obj as Type ?? obj.GetType();
        object? instance = obj is Type ? null : obj;
        object? value = Member(type, name) switch
        {
            PropertyInfo p when instance != null || p.GetMethod?.IsStatic == true => p.GetValue(instance),
            FieldInfo f when instance != null || f.IsStatic => f.GetValue(instance),
            _ => null
        };
#if ISLAND_DESKTOP
        // Reflection boxes Unity's destroyed objects as non-null CLR references.
        if (value is UnityEngine.Object unity && unity == null)
            return null;
#endif
        return value;
    }
    object Need(object obj, string name) => Get(obj, name) ?? throw new MissingMemberException(name);
    int Int(object o, string n) => Convert.ToInt32(Need(o, n), CultureInfo.InvariantCulture);
    bool Flag(object o, string n) => Get(o, n) is true;
    string Text(object? o, string name) => Convert.ToString(Get(o, name), CultureInfo.InvariantCulture)?.Trim() ?? "";
    string Display(object o, string label, string fallback)
    {
        var localized = Get(o, label);
        string name = UseLocalized ? OptionalText(localized, "LocalizedText") : "";
        if (name.Length == 0)
            name = OptionalText(localized, "DefaultText");
        if (name.Length == 0)
            name = Text(o, "name");
        name = Plain(name, 28);
        return name.Length == 0 ? fallback : name;
    }
    public Reading? Read(Job job, long deadline, bool effects)
    {
        gm = null;
        Busy = true;
        SaveKey = null;
        Slot = -1;
        saveOwner = null;
        saveCall = null;
        try
        {
            gmType ??= Find("GameManager");
            if (gmType == null)
            {
                State = "Waiting for GameManager";
                return null;
            }
            var g = Get(gmType, "Instance") ?? Get(gmType, "PrivateInstance");
            if (g == null || Flag(g, "IsInitializing") || Flag(g, "IsCatchingUp") || Flag(g, "EnvironmentTransition") ||
               Flag(g, "LeavingEnvironment") || Get(g, "CardsLoaded") is false)
            {
                State = "Waiting for game or travel";
                return null;
            }
            object settings = Need(g, "DaySettings"), player = Need(g, "CurrentPlayerCharacter"), place = Need(g, "CurrentEnvironment");
            int daily = Int(settings, "DailyPoints");
            int scale = Flag(settings, "UseMiniTicks") ? Int(settings, "MiniTicksPerTick") : 1;
            int day = Int(g, "CurrentDay"), ticks = Int(g, "DayTimePoints"), mini = scale == 1 ? 0 : Int(g, "CurrentMiniTicks");
            if (day < 0 || ticks < 0 || ticks > daily || mini < 0 || mini >= scale || daily is < 1 or > 4096 || scale is < 1 or > 256)
                throw new Refused("Clock format unsupported");
            long clock = checked(((long)day * daily + ticks) * scale + mini);
            var (role, who, profile) = ReadSurvivor(g, player, day);
            string area = Text(place, "UniqueID");
            if (role.Length == 0 || area.Length == 0)
                throw new Refused("No character or area ID");
            int route = Int(g, "CurrentTravelIndex");
            string site = area + "@" + route;
            if (route > 0)
                site += "/" + Text(Get(g, "PrevEnvironment"), "UniqueID");
            Busy = Flag(g, "PerformingAction") || Flag(g, "PerformingObjectiveActions") ||
                 StateName(g) is "PLAYINGCARD" or "NIGHT";
            ReadTimeUnit(settings, daily, scale);
            var action = LiveAction(g, clock, daily, scale);
            if (action?.Away == true)
                job = Job.Travel;
            var read = new Reading(role, who, site, Display(place, "CardName", "Area"),
                            clock, daily, scale, job, (int)Compat.Clamp(deadline - clock, 0, daily * scale), effects, Action: action, Role: profile);
            Room.Check(read);
            gm = g;
            BindSave(role);
            State = Busy ? "Action running" : "Ready";
            return read;
        }
        catch (MissingMemberException e) { State = "Missing " + e.Message; }
        catch (Refused e) { State = e.Message; }
        catch (Exception e) { State = "Game read " + e.GetBaseException().GetType().Name; }
        return null;
    }
    object? Stat()
    {
        object stats = Need(gm!, "AllStats");
        int n = Convert.ToInt32(Get(stats, "Count") ?? Get(stats, "Length") ?? 0);
        if (n <= 0 || n > 4096)
            return null;
        var item = stats.GetType().GetMethod("get_Item", Flags, null, new[] { typeof(int) }, null);
        for (int i = 0; i < n; i++)
        {
            var stat = stats is Array a ? a.GetValue(i) : item?.Invoke(stats, new object[] { i });
            if (stat == null)
                continue;
            var model = Get(stat, "StatModel");
            if (!string.Equals(Text(model, "UniqueID"), Loneliness, StringComparison.OrdinalIgnoreCase))
                continue;
            object? range = Get(model, "MinMaxValue");
            // Fail closed on another game's data or an incompatible balance patch.
            if (Get(range, "x") is not float min || min != 0 || Get(range, "y") is not float max || max != 4880f ||
               Get(model, "BaseRatePerTick") is not float rate || rate != 1f)
                return null;
            return stat;
        }
        return null;
    }
    bool SafeToWrite() => gm != null && !Busy && Get(gm, "PerformingAction") is false && Get(gm, "CardsLoaded") is true &&
        Get(gm, "IsInitializing") is false && Get(gm, "IsCatchingUp") is false && Get(gm, "EnvironmentTransition") is false;
    public bool CanApply()
    {
        try
        {
            return Ready() && Stat() != null;
        }
        catch { return false; }
    }
    public float Apply(float amount)
    {
        if (!Ready() || !(amount > 0) || !Compat.Finite(amount))
            return 0;
        object? stat = Stat();
        if (stat == null || Get(stat, "CurrentBaseValue") is not float x || !Compat.Finite(x) || x < 0 || x > 4880)
            throw new Refused("Bond stat unavailable");
        float value = Math.Max(0, x - amount);
        if (x == value)
            return 0;
        switch (Member(stat.GetType(), "CurrentBaseValue"))
        {
            case PropertyInfo p when p.CanWrite && p.PropertyType == typeof(float):
                p.SetValue(stat, value);
                break;
            case FieldInfo f when !f.IsInitOnly && f.FieldType == typeof(float):
                f.SetValue(stat, value);
                break;
            default:
                throw new Refused("Bond stat read only");
        }
        if (Get(stat, "CurrentBaseValue") is not float check || Math.Abs(check - value) > .001f)
            throw new Refused("Bond write unconfirmed");
        return x - value;
    }
}
