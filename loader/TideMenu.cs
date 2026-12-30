// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Reflection;

public sealed class TideMenu
{
    readonly TideEngine engine;
    MethodInfo button;
    ConstructorInfo rect;
    PropertyInfo width, height;
    bool opened;
    int index;
    TideEngine.Mod pending;
    long expires;

    public TideMenu(TideEngine e) => engine = e;
    public static Type Find(string shortName, string module)
    {
        var name = "UnityEngine." + shortName;
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (a.GetName().Name != module)
                continue;
            Type t = a.GetType(name, false);
            if (t != null)
                return t;
        }
        try
        {
            return Type.GetType(name + ", " + module, false);
        }
        catch { return null; }
    }
    void Bind()
    {
        var gui = Find("GUI", "UnityEngine.IMGUIModule");
        var r = Find("Rect", "UnityEngine.CoreModule");
        var screen = Find("Screen", "UnityEngine.CoreModule");
        if (gui == null || screen == null || r == null)
            throw new NotSupportedException("Unity GUI modules missing");
        width = screen.GetProperty("width");
        height = screen.GetProperty("height");
        var f = typeof(float);
        rect = r.GetConstructor(new[] { f, f, f, f });
        button = gui.GetMethod("Button", BindingFlags.Public | BindingFlags.Static, null, new[] { r, typeof(string) }, null);
        if (rect == null || button == null || width == null || height == null)
            throw new NotSupportedException("GUI.Button or Rect stripped");
    }
    bool Tap(float x, float y, float w, float h, string text)
    {
        object box = rect.Invoke(new object[] { x, y, w, h });
        return (bool)button.Invoke(null, new object[] { box, text });
    }
    public void Draw()
    {
        if (button == null)
            Bind();
        float w = Convert.ToSingle(width.GetValue(null)), h = Convert.ToSingle(height.GetValue(null));
        if (w < 300 || h < 240)
            return;
        float step = Math.Clamp(Math.Min(w, h) / 10f, 22f, 100f);
        float bw = Math.Min(w - 24, Math.Max(250f, step * 4.5f)), x = w - bw - 12, y = step * .65f;
        if (Tap(w - step * 2 - 12, y, step * 2, step * .8f, opened ? "Close" : "Mods"))
        {
            opened = !opened;
            pending = null;
            return;
        }
        if (!opened || engine.Mods.Count == 0)
            return;
        var m = engine.Mods[index];
        y += step;
        if (Tap(x, y, bw, step * .85f, $"{index + 1} of {engine.Mods.Count}  {m.Id}   {m.Status}"))
        {
            index = (index + 1) % engine.Mods.Count;
            pending = null;
            return;
        }
        y += step;
        if (Tap(x, y, bw, step * .85f, engine.Disabled(m) ? "Enable on restart" : "Disable on restart"))
        {
            engine.SetDisabled(m, !engine.Disabled(m));
            pending = null;
            return;
        }
        if (m.Status != "UNTRUSTED" || engine.Disabled(m))
            return;
        if (Environment.TickCount64 >= expires)
            pending = null;
        // Show the complete hash, split for small landscape screens.
        for (int i = 0; i < 4; i++)
        {
            string group = m.Hash.Substring(i * 16, 16);
            Tap(x, y + (2 + i) * step, bw, step * .85f, $"{i + 1} of 4   {group}");
        }
        string prompt = pending == m ? "Run trusted DLL   Tap again" : "Load once   " + m.Hash.Substring(0, 12);
        if (Tap(x, y + step, bw, step * .85f, prompt))
        {
            if (pending == m)
            {
                pending = null;
                engine.LoadOnce(m);
            }
            else
            {
                pending = m;
                expires = Environment.TickCount64 + 5000;
            }
        }
    }
}
