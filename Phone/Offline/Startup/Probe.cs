// SPDX-License-Identifier: GPL-3.0-only
// Exercise the real package setup code against a deterministic HTTP handler.
// No real outbound requests, native code, modified game or saved games.
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using MelonLoader;

sealed class Probe : HttpMessageHandler
{
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    const string Ns = "MelonLoader.Il2CppAssemblyGenerator.";
    const string Remote = "https://github.com/LavaGang/Unity-Runtime-Libraries/raw/master/2019.4.38.zip";
    const string Name = "UnityDependencies_2019.4.38.zip";
    HttpStatusCode status;
    int count;
    string last;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
    {
        count++;
        last = request.RequestUri.AbsoluteUri;
        return Task.FromResult(new HttpResponseMessage(status) {
            Content = new StringContent("<html>Unavailable</html>")
        });
    }

    static int Main(string[] args)
    {
        try { new Probe().Check(args); return 0; }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }

    static void Require(bool value, string text)
    {
        if (!value) throw new InvalidOperationException(text);
        Console.WriteLine("PASS " + text);
    }

    void Check(string[] args)
    {
        var library = Path.GetFullPath(args[1]);
        var root = Path.GetFullPath(args[2]);
        if (!Directory.Exists(root) || Directory.GetFileSystemEntries(root).Length != 0) throw new IOException();
        string generator = Path.GetFullPath(args[0]);
        string baseDir = Path.GetDirectoryName(generator);
        AppDomain.CurrentDomain.AssemblyResolve += (_, request) =>
        {
            string name = new AssemblyName(request.Name).Name + ".dll";
            if (name != Path.GetFileName(name)) return null;
            foreach (var folder in new[] {baseDir, Path.Combine(baseDir, "..", "..", "net8")})
            {
                string candidate = Path.Combine(folder, name);
                if (File.Exists(candidate)) return Assembly.LoadFrom(candidate);
            }
            return null;
        };
        var module = Assembly.LoadFrom(generator);
        var core = module.GetType(Ns + "Core", true);
        var config = module.GetType(Ns + "Config", true);
        var unity = module.GetType(Ns + "Packages.UnityDependencies", true);
        var setup = unity.BaseType.GetMethod("Setup", All);
        using var client = new HttpClient(this);
        core.GetField("BasePath", All).SetValue(null, root);
        core.GetField("webClient", All).SetValue(null, client);
        core.GetField("Logger", All).SetValue(null, new MelonLogger.Instance());
        config.GetMethod("Initialize", All).Invoke(null, null);
        var job = Activator.CreateInstance(unity, true);
        string file = Path.Combine(root, Name);
        string modules = Path.Combine(root, "UnityDependencies");
        bool Setup()
        {
            MelonLogger.Failure = null;
            return (bool)setup.Invoke(job, null);
        }

        Require((string)unity.BaseType.GetField("FilePath", All).GetValue(job) == file, "real versioned path");
        if (module.GetType(Ns + "IslandRuntime") != null)
        {
            status = HttpStatusCode.Forbidden;
            var marker = Path.Combine(root, "keep.txt");
            File.WriteAllText(marker, "keep");
            var host = module.GetType(Ns + "RemoteAPI", true);
            host.GetMethod("Contact", All).Invoke(null, null);
            host.GetMethod("ContactHosts", All).Invoke(null, null);
            Require(!(bool)core.GetMethod("TryDownloadPreGenerated", All).Invoke(null, new object[]{"sample"}) &&
                !File.Exists(Path.Combine(root, "Pregenerated.zip")) && count == 0, "legacy remote lookups disabled even on direct invocation");
            const string testUrl = "https://example.invalid/fixture";
            Require(!(bool)module.GetType(Ns + "FileHandler", true).GetMethod("Download", All)
                .Invoke(null, new object[]{testUrl, marker}) && File.ReadAllText(marker) == "keep" && count == 0,
                "legacy file downloader cannot remove existing file");
            bool refused = false;
            try { module.GetType(Ns + "Extensions", true).GetMethod("DownloadFile", All)
                    .Invoke(null, new object[]{client, testUrl, marker}); }
            catch (TargetInvocationException error) when (error.InnerException is InvalidOperationException) { refused=true; }
            Require(refused && File.ReadAllText(marker) == "keep" && count == 0, "direct legacy transport cannot issue a request");
            Require(!Setup() && count == 0, "missing input stops before any network call");
            File.WriteAllText(file, "incomplete");
            Require(!Setup() && count == 0 && !Directory.Exists(modules), "reject partial input");
            var bad = File.ReadAllBytes(library);
            bad[20] ^= 1;
            File.WriteAllBytes(file, bad);
            Require(!Setup() && count == 0 && !Directory.Exists(modules), "reject incorrect digest before extraction");
            File.Copy(library, file, true);
            Require(Setup() && File.Exists(file) && Directory.GetFiles(modules, "*.dll").Length == 60,
                    "offline startup extracts all 60 modules");
            var changed = core.GetField("AssemblyGenerationNeeded", All);
            changed.SetValue(null, false);
            Require(Setup() && !(bool)changed.GetValue(null), "up to date cache needs no regeneration");
            string unrelated = Path.Combine(modules, "local-notes.txt");
            string first = Path.Combine(modules, "UnityEngine.CoreModule.dll");
            string second = Path.Combine(modules, "UnityEngine.AIModule.dll");
            byte[] expected = File.ReadAllBytes(first);
            var broken = File.ReadAllBytes(second);
            File.WriteAllText(unrelated, "keep");
            File.Delete(first);
            Require(Setup() && (bool)changed.GetValue(null) && File.ReadAllBytes(first).AsSpan().SequenceEqual(expected),
                    "repair missing module despite matching version");
            changed.SetValue(null, false);
            broken[16] ^= 1;
            File.WriteAllBytes(second, broken);
            Require(Setup() && (bool)changed.GetValue(null) && !File.ReadAllBytes(second).AsSpan().SequenceEqual(broken),
                    "repair same size damaged module");
            Require(File.ReadAllText(unrelated) == "keep" && Directory.GetFiles(modules, "*.tmp").Length == 0,
                    "preserve unrelated files and clean up staged writes");
            File.WriteAllBytes(file, bad);
            Require(!Setup() && File.ReadAllBytes(first).AsSpan().SequenceEqual(expected), "bad ZIP never replaces valid modules");
            File.Copy(library, file, true);
            MelonLoader.Preferences.MelonPreferences_ReflectiveCategory.Warm = true;
            changed.SetValue(null, false);
            core.GetField("GameAssemblyPath", All).SetValue(null, "mock-unchanged");
            var run = core.GetMethod("Run", All);
            Require((int)run.Invoke(null, null) == 0 && !(bool)changed.GetValue(null) && count == 0,
                    "warm generator run checks all package types with no remote lookups");
            File.WriteAllText(file, "partial");
            Require((int)run.Invoke(null, null) == 1 && count == 0,
                    "generator stops on damaged input before generation");
            Require(count == 0, "zero HTTP requests in fallback and recovery cases");
            Console.WriteLine("OFFLINE_GENERATOR_PASS");
            return;
        }
        foreach (int code in new[] {403, 429, 404, 500, 200})
        {
            status = (HttpStatusCode)code;
            int before = count;
            Require(!Setup() && count == before + 1 && last == Remote && !File.Exists(file) &&
                    !string.IsNullOrEmpty(MelonLogger.Failure), "upstream startup failure with HTTP " +
                    code + (code == 200 ? " returning HTML" : ""));
        }
        int prior = count;
        File.Copy(library, file);
        Require(Setup() && count == prior && !File.Exists(file) &&
            Directory.GetFiles(modules, "*.dll").Length == 60, "verified local archive avoids mandatory download");
        string path = Path.Combine(modules, "UnityEngine.CoreModule.dll");
        File.Delete(path);
        Require(Setup() && !File.Exists(path), "reproduced stale version marker with missing module");
        Console.WriteLine("UPSTREAM_REPRO_PASS");
    }
}
