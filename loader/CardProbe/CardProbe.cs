// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.Reflection;
// Read-only: check which game API surfaces the interop runtime actually exposes.
public static class TideEntry
{
    public static string Start() => "CSTI read-only API probe";
    public static string Scene(int n, string scene)
    {
        var a = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x => x.GetName().Name == "Assembly-CSharp");
        if (a == null)
            return "Waiting for Assembly-CSharp";
        Type Find(string name) => a.GetType(name) ?? a.GetType("Il2Cpp" + name) ?? a.GetType("Il2Cpp." + name);
        var gm = Find("GameManager");
        var keys = new[] { "CurrentEnvironment", "AllCards", "DayTimePoints", "CurrentMiniTicks" };
        var members = keys.Where(k => gm != null && gm.GetMember(k, BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance).Length != 0);
        return "Scene " + n + " " + scene + " GameManager=" + (gm != null) + " Card=" + (Find("InGameCardBase") != null) +
            " Stat=" + (Find("GameStat") != null) + " Exposed=" + string.Join(",", members);
    }
}
