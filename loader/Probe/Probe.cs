// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Reflection;

public static class TideEntry
{
    public static string Start()
    {
        return "SceneProbe initialized";
    }

    public static string Scene(int index, string name)
    {
        bool found = false;

        foreach (var assembly in
            AppDomain.CurrentDomain.GetAssemblies())
        {
            try
            {
                if (assembly.GetType("GameManager") != null ||
                    assembly.GetType("Il2CppGameManager") != null)
                {
                    found = true;
                    break;
                }
            }
            catch { }
        }

        return "Scene=" + name +
            " Index=" + index +
            " GameManager=" + found;
    }
}
