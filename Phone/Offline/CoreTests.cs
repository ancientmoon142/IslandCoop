// SPDX-License-Identifier: GPL-3.0-only
// Run the complete packaged engine against inert ZIP fixtures in an empty
// temporary directory. No game, device APIs, or release signing keys are used.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using AssetRipper.Primitives;
using MelonLoader.Installer.Core;
using QuestPatcher.Axml;

sealed class CoreTests : IPatchLogger
{
    const string Package = "local.island.check.fixture";
    static readonly Uri Ns = new("http://schemas.android.com/apk/res/android");
    public void Log(string text)
    {
        if (text.Contains("[ERROR]") || text.Contains("failed", StringComparison.OrdinalIgnoreCase))
            Console.Error.WriteLine(text);
    }

    static void WriteApk(string path, string split, bool native)
    {
        var xml = new AxmlElement("manifest");
        xml.DeclaredNamespaces["android"] = Ns;
        xml.Attributes.Add(new("package",null,null,Package));
        xml.Attributes.Add(new("versionCode",Ns,16843291,1));
        xml.Attributes.Add(new("versionName",Ns,16843292,"1"));
        if (split != null) xml.Attributes.Add(new("split",null,null,split));
        var sdk = new AxmlElement("uses-sdk");
        sdk.Attributes.Add(new("minSdkVersion",Ns,16843276,29));
        sdk.Attributes.Add(new("targetSdkVersion",Ns,16843376,34));
        xml.Children.Add(sdk);
        var app = new AxmlElement("application");
        xml.Children.Add(app);
        app.Attributes.Add(new("hasCode",Ns,16842764,false));
        app.Attributes.Add(new("extractNativeLibs",Ns,16844010,false));
        using var output = ZipFile.Open(path,ZipArchiveMode.Create);
        if (native)
        {
            foreach (string entry in new[]{"libil2cpp.so","libunity.so"})
            {
                using var stub=output.CreateEntry("lib/arm64-v8a/"+entry).Open();
                stub.WriteByte(1);
            }
        }
        using var body = new MemoryStream();
        AxmlSaver.SaveDocument(body,xml);
        using var data = output.CreateEntry("AndroidManifest.xml").Open();
        data.Write(body.ToArray());
    }

    static void WriteBundle(string path, params string[] entries)
    {
        using var bundle = ZipFile.Open(path,ZipArchiveMode.Create);
        foreach (string entry in entries)
        {
            using var data = new StreamWriter(bundle.CreateEntry(entry).Open());
            data.Write("non-executable fixture");
        }
    }

    void Test(string root, string layout, string runtime, MethodInfo plan)
    {
        Directory.CreateDirectory(root);
        string output = Directory.CreateDirectory(Path.Combine(root,"output")).FullName;
        string main = Path.Combine(root,"base.apk");
        string abi = Path.Combine(root,"split_native.apk");
        string locale = Path.Combine(root,"split_arm64_notes.apk");
        bool split = layout=="multi";
        string[] inputs = split ? new[]{main, locale, abi} : layout=="mixed" ? new[]{main, locale} : new[]{main};
        WriteApk(main,null,!split);
        if (split) WriteApk(abi,"config.arm64_v8a",true);
        if (inputs.Length>1) WriteApk(locale,"local",false);
        var options = (PatchArguments)plan.Invoke(null,new object[]{inputs});
        if (options.TargetApkPath!=main || options.IsSplit!=split || options.LibraryApkPath!=(split?abi:"") ||
            !options.ExtraSplitApkPaths.SequenceEqual(inputs.Length>1?new[]{locale}:Array.Empty<string>()))
            throw new InvalidDataException("Incorrect original package selection");
        options.TempDirectory=root;
        options.OutputApkDirectory=output;
        options.PackageName=Package;
        options.UnityVersion=UnityVersion.Parse("2019.4.38f1");
        options.UnityDependenciesPath=Path.Combine(root,"unity.bin");
        options.MelonDataPath=Path.Combine(root,"melondata.zip");
        const string gen = "MelonLoader/Dependencies/Il2CppAssemblyGenerator/";
        const string generator = gen+"Il2CppAssemblyGenerator.dll";
        const string bootstrap = "native/libBootstrap.so";
        const string libraries = gen+"UnityDependencies_2019.4.38.zip";
        WriteBundle(options.MelonDataPath,"MelonLoader/marker.txt","dotnet/stub.txt","native/libFixture.so",generator,bootstrap);
        File.Copy(Path.Combine(runtime,generator),options.MelonDataPath+".generator");
        File.Copy(Path.Combine(runtime,bootstrap),options.MelonDataPath+".bootstrap");
        File.Copy(Path.Combine(runtime,libraries),options.MelonDataPath+".libraries");
        WriteBundle(options.UnityDependenciesPath,"arm64-v8a/libunity.so");
        if (!new Patcher(options,this).Run()) throw new InvalidDataException("Core rejected the fixture");
        using var apk = ZipFile.OpenRead(Path.Combine(output,"base.apk"));
        using var libs = ZipFile.OpenRead(Path.Combine(output,split?"split_native.apk":"base.apk"));
        if (apk.GetEntry("assets/"+generator)==null || apk.GetEntry("assets/"+libraries)==null ||
            libs.GetEntry("lib/arm64-v8a/libBootstrap.so")==null ||
            apk.GetEntry("assets/lemon_patch_date.txt")==null || apk.GetEntry("assets/MelonLoader/marker.txt")==null ||
            libs.GetEntry("lib/arm64-v8a/libFixture.so")==null || libs.GetEntry("lib/arm64-v8a/libunity.so")==null ||
            Directory.GetFiles(output,"*.apk").Length != inputs.Length || File.Exists(options.MelonDataPath) ||
            File.Exists(options.UnityDependenciesPath)) throw new InvalidDataException("Unexpected fixture layout");
        if (libs.GetEntry("lib/arm64-v8a/libunity.so").Length<=1 ||
            split && apk.GetEntry("lib/arm64-v8a/libunity.so")!=null)
            throw new InvalidDataException("Engine written to incorrect package");
        Console.WriteLine("CORE_SYNTHETIC_PASS " + layout);
    }

    static int Main(string[] args)
    {
        try
        {
            var root = Path.GetFullPath(args[0]);
            var runtime = Path.GetFullPath(args[1]);
            if (Directory.EnumerateFileSystemEntries(root).Any()) throw new IOException("Expected empty fixture");
            var test = new CoreTests();
            var app = Assembly.LoadFrom(Path.GetFullPath(args[2]));
            var plan = app.GetType("MelonLoader.Installer.App.Utils.IslandOffline",true)
                .GetMethod("PatchLayout",BindingFlags.NonPublic|BindingFlags.Static);
            foreach (var layout in new[]{"single","multi","mixed"})
                test.Test(Path.Combine(root,layout), layout, runtime, plan);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
