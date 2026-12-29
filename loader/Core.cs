// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Security.Cryptography;

public sealed class TideEngine
{
    public sealed class Mod
    {
        public string Id, FilePath, Hash, Status;
        public bool Builtin => FilePath == null;
        internal MethodInfo Scene;
    }
    readonly Action<string> log;
    readonly List<Mod> entries = new();
    readonly HashSet<string> disabled = new(StringComparer.OrdinalIgnoreCase);
    string root;
    public IReadOnlyList<Mod> Mods => entries;
    public int Count => entries.Count(x => x.Scene != null);
    public TideEngine(Action<string> logger) => log = logger;
    public bool Disabled(Mod m) => disabled.Contains(m.Id);
    public static string Digest(byte[] data) => Convert.ToHexString(SHA256.HashData(data));
    static void ReadSet(string path, HashSet<string> set)
    {
        if (new FileInfo(path).LinkTarget != null)
            throw new InvalidDataException("Linked config files are not supported");
        if (!File.Exists(path))
        {
            File.WriteAllText(path, "");
            return;
        }
        if (new FileInfo(path).Length > 65536)
            throw new IOException("Config too large: " + path);
        foreach (var line in File.ReadLines(path))
        {
            var s = line.Trim();
            if (s.Length > 0 && !s.StartsWith("#"))
                set.Add(s);
        }
    }
    public void SetDisabled(Mod m, bool value)
    {
        if (!entries.Contains(m))
            throw new ArgumentException("Unknown mod");
        var copy = new HashSet<string>(disabled, StringComparer.OrdinalIgnoreCase);
        if (value)
            copy.Add(m.Id);
        else
            copy.Remove(m.Id);
        string target = Path.Combine(root, "disabled.txt"), tmp = target + "." + Guid.NewGuid().ToString("N");
        File.WriteAllLines(tmp, copy);
        File.Move(tmp, target, true);
        disabled.Clear();
        disabled.UnionWith(copy);
        log("[NEXT START] " + m.Id + (value ? " off" : " on"));
    }
    public void Load(string directory)
    {
        if (root != null)
            throw new InvalidOperationException("Already initialized");
        root = directory;
        var pluginDir = new DirectoryInfo(Path.Combine(root, "Plugins"));
        if (new DirectoryInfo(root).LinkTarget != null || pluginDir.LinkTarget != null)
            throw new InvalidDataException("Linked mod directories are not supported");
        string plugins = Directory.CreateDirectory(pluginDir.FullName).FullName;
        ReadSet(Path.Combine(root, "disabled.txt"), disabled);
        var host = typeof(TideEngine).Assembly;
        foreach (string resource in host.GetManifestResourceNames().OrderBy(s => s, StringComparer.Ordinal))
        {
            if (!resource.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                continue;
            var m = new Mod { Id = Path.GetFileNameWithoutExtension(resource) };
            entries.Add(m);
            if (Disabled(m))
            {
                m.Status = "DISABLED";
                log("[DISABLED] " + m.Id);
                continue;
            }
            try
            {
                using var input = host.GetManifestResourceStream(resource);
                using var bytes = new MemoryStream();
                input.CopyTo(bytes);
                Start(m, bytes.ToArray());
            }
            catch (Exception ex) { Fail(m, ex); }
        }
        foreach (string path in Directory.EnumerateFiles(plugins, "*.dll").OrderBy(s => s, StringComparer.Ordinal).Take(64))
        {
            string id = Path.GetFileNameWithoutExtension(path);
            if (id.Length < 1 || id.Length > 64 || id.Any(c => !(char.IsAsciiLetterOrDigit(c) || c == '_' || c == '.' || c == '-')) ||
              entries.Any(m => string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase)))
            {
                log("[SKIP] Invalid or duplicate ID: " + id);
                continue;
            }
            var m = new Mod { Id = id, FilePath = path };
            entries.Add(m);
            try
            {
                if (Disabled(m))
                {
                    m.Status = "DISABLED";
                    continue;
                }
                byte[] data = ReadPlugin(path);
                m.Hash = Digest(data);
                // Shared storage cannot authorize execution of code.
                m.Status = "UNTRUSTED";
                log("[SKIP] " + id + " SHA256 " + m.Hash);
            }
            catch (Exception ex) { Fail(m, ex); }
        }
    }
    static byte[] ReadPlugin(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("Linked plugins are not supported");
        using var f = File.OpenRead(path);
        if (f.Length <= 0 || f.Length > 8 * 1024 * 1024)
            throw new InvalidDataException("DLL size out of range");
        byte[] b = new byte[(int)f.Length];
        f.ReadExactly(b);
        return b;
    }
    public void LoadOnce(Mod m)
    {
        if (!entries.Contains(m) || m.Builtin || Disabled(m) || m.Status != "UNTRUSTED")
            throw new InvalidOperationException("Not available");
        try
        {
            var bytes = ReadPlugin(m.FilePath);
            if (Digest(bytes) != m.Hash)
                throw new InvalidDataException("File changed after scan");
            Start(m, bytes);
        }
        catch (Exception ex) { Fail(m, ex); }
    }
    void Start(Mod m, byte[] data)
    {
        var type = Assembly.Load(data).GetType("TideEntry", true);
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
        var start = type.GetMethod("Start", flags, null, Type.EmptyTypes, null);
        var scene = type.GetMethod("Scene", flags, null, new[] { typeof(int), typeof(string) }, null);
        if (start?.ReturnType != typeof(string) || scene?.ReturnType != typeof(string))
            throw new InvalidDataException("Expected public static string Start() and Scene(int,string)");
        var msg = start.Invoke(null, null);
        m.Scene = scene;
        m.Status = "ACTIVE";
        log("[LOADED] " + m.Id + " " + msg);
    }
    void Fail(Mod m, Exception ex)
    {
        m.Scene = null;
        m.Status = "ERROR";
        log("[MOD ERROR] " + m.Id + " " + ex.GetBaseException().Message);
    }
    public int Scene(int index, string name)
    {
        int count = 0;
        foreach (var m in entries)
        {
            if (m.Scene == null)
                continue;
            try
            {
                var text = m.Scene.Invoke(null, new object[] { index, name });
                log("[" + m.Id + "] " + text);
                count++;
            }
            catch (Exception ex) { Fail(m, ex); }
        }
        return count;
    }
}
