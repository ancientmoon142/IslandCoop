// SPDX-License-Identifier: GPL-3.0-only
using BepInEx;
using BepInEx.Bootstrap;
using Island;
using Newtonsoft.Json.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class TestCompat
{
    internal static JObject AsObject(this JToken node) => (JObject)node;
    internal static async Task ConnectAsync(this TcpClient tcp, IPAddress address, int port, CancellationToken ct)
    {
        using var interrupt = ct.Register(tcp.Close);
        await tcp.ConnectAsync(address, port);
    }
}

public static partial class Tests
{
    internal sealed class DesktopGame : IDisposable
    {
        const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        readonly DesktopPlugin plugin;
        public Session State => (Session)typeof(DesktopPlugin).GetField("session", Private).GetValue(plugin);

        public DesktopGame(string root)
        {
            Directory.CreateDirectory(root);
            string exe = Path.Combine(root, "Card Survival - Tropical Island.exe");
            typeof(Paths).GetMethod("SetExecutablePath", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { exe, null, null, null });
            plugin = new DesktopPlugin();
            if (plugin.Info.Metadata.GUID != "io.github.ancientmoon142.islandcoop" ||
                !plugin.Info.Processes.Any(x => x.ProcessName == Path.GetFileName(exe)))
                throw new Exception("Unexpected BepInEx metadata");
            Call("OnEnable");
        }

        public void Call(string name) => typeof(DesktopPlugin).GetMethod(name, Private).Invoke(plugin, null);

        public void Draw(string click = null, Event input = null)
        {
            GUI.Labels.Clear();
            GUI.Click = click;
            Event.current = input ?? new Event();
            Call("OnGUI");
            if (GUI.Click != null || State == null)
                throw new Exception("Desktop menu did not handle " + click);
            if (input != null && input.type != EventType.Used)
                throw new Exception("Key not consumed");
            Event.current = new Event();
        }

        public void Key(KeyCode key, char c = default, bool control = false) =>
            Draw(null, new Event { type = EventType.KeyDown, keyCode = key, character = c, control = control });

        public void Dispose() => Call("OnDisable");
    }

    static void DesktopLifecycle()
    {
        string dir = TempFolder("IslandCoop PC 中文 ").FullName;
        try
        {
            using var app = new DesktopGame(dir);
            // Use BepInEx's Cecil discovery against the exact pair of files installed on the PC.
            string plugins = Directory.CreateDirectory(Path.Combine(Paths.PluginPath, "IslandCoop")).FullName;
            string bin = Path.GetDirectoryName(typeof(DesktopPlugin).Assembly.Location);
            foreach (string dll in new[] { "IslandCoop.Desktop.dll", "BouncyCastle.Cryptography.dll" })
                File.Copy(Path.Combine(bin, dll), Path.Combine(plugins, dll));
            TypeLoader.Resolver.AddSearchDirectory(bin);
            var loaded = TypeLoader.FindPluginTypes<PluginInfo>(Paths.PluginPath, Chainloader.ToPluginInfo)
                .Values.SelectMany(items => items).ToArray();
            Ok(loaded.Length == 1 && loaded[0].Metadata.GUID == "io.github.ancientmoon142.islandcoop" &&
                loaded[0].Processes.Any(x => x.ProcessName == "Card Survival - Tropical Island.exe"),
                "BepInEx scans packaged plugin and ignores the TLS library");
            var required = typeof(DesktopPlugin).Assembly.GetReferencedAssemblies();
            var loader = required.Single(x => x.Name == "BepInEx");
            Ok(loader.Version <= typeof(Paths).Assembly.GetName().Version &&
                !required.Any(x => x.Name == "MelonLoader" || x.Name == "Assembly-CSharp"),
                "no dependency on a newer loader, Android runtime or game at plugin discovery");
            var tls = required.Single(x => x.Name == "BouncyCastle.Cryptography");
            Ok(Utility.TryResolveDllAssembly(tls, Paths.PluginPath, new Mono.Cecil.ReaderParameters(), out var found),
                "BepInEx resolves the TLS dependency from the nested plugin directory");
            using (found)
            using (var mod = Mono.Cecil.ModuleDefinition.ReadModule(typeof(DesktopPlugin).Assembly.Location))
            {
                bool Portable(Mono.Cecil.ModuleDefinition module) =>
                    (module.Attributes & (Mono.Cecil.ModuleAttributes.ILOnly | Mono.Cecil.ModuleAttributes.Required32Bit))
                        == Mono.Cecil.ModuleAttributes.ILOnly;
                Ok(found.Name.FullName == tls.FullName && Portable(mod) && Portable(found.MainModule),
                    "both plugin assemblies are managed and accept a 64-bit process");
            }
            Ok(SceneManager.Active && !app.State.Active && !app.State.Visible, "BepInEx metadata and offline start");
            app.Key(KeyCode.F8);
            app.Call("Update");
            app.Draw();
            Ok(app.State.Visible && UnityEngine.UI.Image.Blocking && GUI.depth == 0,
                "F8 opens the desktop panel and enables UI raycast shielding");
            foreach (var resolution in new[] { (300, 240), (1024, 576), (1280, 800), (1920, 1080), (3840, 2160), (1280, 720) })
            {
                Screen.width = resolution.Item1;
                Screen.height = resolution.Item2;
                app.Draw();
            }
            Ok(GUI.Labels.Any(label => label.StartsWith("Host LAN")), "desktop controls fit all sample window bounds");
            var exampleId = Guid.NewGuid().ToString("N");
            var decoyId = Guid.NewGuid().ToString("N");
            UniqueIDScriptable.AllUniqueObjects[exampleId] = new CardData { UniqueID = exampleId, name = "蓝图\u00b7海滩\u3002 / Boat" };
            UniqueIDScriptable.AllUniqueObjects[decoyId] = new CardData { UniqueID = decoyId, name = "Torch" };
            app.Draw("Island guide");
            app.Draw("All cards");
            for (int n = 0; n < 100 && !app.State.Book.Done; ++n) app.Call("Update");
            app.Draw("Search");
            GUIUtility.systemCopyBuffer = "海滩";
            app.Key(KeyCode.V, control: true);
            app.Draw();
            Ok(GUI.Labels.Any(label => label.Contains("海滩")) && GUI.Labels.All(label => !label.Contains("Torch")),
                "desktop book search accepts Chinese clipboard text");
            app.Key(KeyCode.Delete);
            foreach (char c in "tor") app.Key(KeyCode.None, c);
            app.Key(KeyCode.Backspace);
            app.Key(KeyCode.Return);
            app.Draw();
            Ok(GUI.Labels.Any(label => label.StartsWith("Torch")) && GUI.Labels.All(label => !label.Contains("蓝图")),
                "type, backspace and confirm narrow the desktop list");
            app.Draw("Torch");
            app.Key(KeyCode.Escape);
            app.Key(KeyCode.Escape);
            app.Key(KeyCode.Escape);
            Ok(app.State.Visible && app.State.Book == null, "Escape leaves nested guide pages before closing the panel");
            UniqueIDScriptable.AllUniqueObjects.Clear();
            app.Draw("Host IP");
            GUIUtility.systemCopyBuffer = " 192.168.1.5 ";
            app.Key(KeyCode.V, control: true);
            app.Key(KeyCode.V, 'V');
            app.Draw();
            Ok(GUI.Labels.Any(s => s.Contains("192.168.1.5")), "clipboard IPv4 and invalid character filtering");
            app.Key(KeyCode.Tab);
            GUIUtility.systemCopyBuffer = "0123456";
            app.Key(KeyCode.V, control: true);
            foreach (var c in "1234567")
                app.Key(KeyCode.None, c);
            app.Key(KeyCode.Backspace);
            app.Key(KeyCode.None, '9');
            app.Key(KeyCode.KeypadEnter);
            app.Draw();
            Ok(GUI.Labels.Any(s => s.Contains("123459")), "numeric entry, backspace and keypad enter");
            app.Draw("中文");
            app.Key(KeyCode.Escape);
            Ok(app.State.Game.UseLocalized && !app.State.Visible, "desktop language switch and escape");
            app.State.Begin(bind: IPAddress.Loopback, port: 0);
            app.Call("Update");
            var adapters = typeof(Session).GetField("addresses", BindingFlags.NonPublic | BindingFlags.Instance);
            adapters.SetValue(app.State, Task.FromResult(new[] { "192.168.0.10", "10.1.2.3" }));
            app.Key(KeyCode.F8);
            app.Draw("PIN ");
            app.Draw("房主地址");
            Ok(app.State.Address == "10.1.2.3", "host cycles between a virtual adapter and the LAN");
            app.Draw("房主地址");
            app.Key(KeyCode.F8);
            Ok(app.State.Address == "192.168.0.10" && app.State.Host && !app.State.Visible,
                "address selection wraps and hiding keeps the room online");
            SceneManager.Load(LoadSceneMode.Additive);
            Ok(app.State.Host && Application.runInBackground, "overlay scene preserves host, background play enabled");
            SceneManager.Load(LoadSceneMode.Single);
            Ok(!app.State.Active && !Application.runInBackground, "scene replacement closes room and restores background setting");
            app.Call("OnApplicationQuit");
            Ok(!SceneManager.Active && app.State == null, "plugin removes scene subscriptions");
            app.Call("OnEnable");
            app.Draw();
            Ok(GUI.Labels.Any(x => x.StartsWith("联机")), "BepInEx saves the language under a non-ASCII game path");
            Application.runInBackground = true;
            app.State.Begin(bind: IPAddress.Loopback, port: 0);
            app.Call("Update");
            app.Call("OnDisable");
            Ok(Application.runInBackground && !SceneManager.Active, "preserve pre-existing background play when disabled");
            Application.runInBackground = false;
        }
        finally { Directory.Delete(dir, true); }
    }
}

namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit { }
}
