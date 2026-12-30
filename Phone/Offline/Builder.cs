// SPDX-License-Identifier: GPL-3.0-only
// IslandCoop 2026-12-30. Link a small compatibility build into the pinned
// GPLv3 MAUI application. Android Java registrations use the original tokens.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Mono.Cecil;
using Mono.Cecil.Cil;

static partial class Builder
{
    const string App = "MelonLoader.Installer.App";
    const string Utils = App + ".Utils.";
    const string Extra = Utils + "IslandOffline";
    const string Handler = Utils + "AndroidPermissionHandler";
    const string Input = "work/" + App + ".dll";
    const string Output = "work/Island.App.dll";

    static void Require(bool ok, string msg)
    {
        if (!ok) throw new InvalidDataException(msg);
    }

    static MethodDefinition Find(TypeDefinition t, string name) => t.Methods.Single(x => x.Name == name);
    static MethodDefinition State(TypeDefinition t, string name) =>
        Find(t.NestedTypes.Single(x => x.Name.StartsWith("<" + name + ">d__", StringComparison.Ordinal)), "MoveNext");
    static string BodyText(MethodDefinition m) => string.Join("\n", m.Body.Instructions);

    static void ImportBody(ModuleDefinition app, MethodDefinition source, MethodDefinition target)
    {
        Require(source.IsStatic && target.IsStatic && source.FullName == target.FullName, "Incompatible function " + target);
        var body = target.Body = new MethodBody(target)
        {
            InitLocals = source.Body.InitLocals,
            MaxStackSize = source.Body.MaxStackSize
        };
        foreach (var v in source.Body.Variables)
            body.Variables.Add(new VariableDefinition(app.ImportReference(v.VariableType)));

        MethodReference Method(MethodReference m)
        {
            if (m.DeclaringType.FullName == target.DeclaringType.FullName ||
                m.DeclaringType.FullName.StartsWith(App + ".", StringComparison.Ordinal))
                return app.GetType(m.DeclaringType.FullName).Methods.Single(x => x.FullName == m.FullName);
            return app.ImportReference(m);
        }
        var src = source.Body.Instructions;
        foreach (var i in src)
        {
            var x = Instruction.Create(OpCodes.Nop);
            x.OpCode = i.OpCode;
            x.Operand = i.Operand switch
            {
                MethodReference m => Method(m),
                FieldReference f when f.DeclaringType.FullName == Extra =>
                    app.GetType(Extra).Fields.Single(t => t.Name == f.Name),
                FieldReference f when f.DeclaringType.FullName == "System.IntPtr" && f.Name == "Zero" => app.ImportReference(f),
                FieldReference f when f.DeclaringType.FullName == "MelonLoader.Installer.Core.PatchArguments" => app.ImportReference(f),
                TypeReference t => app.ImportReference(t),
                ParameterDefinition a => target.Parameters[a.Index],
                VariableDefinition v => body.Variables[v.Index],
                null or int or long or string or sbyte or double or Instruction => i.Operand,
                _ => throw new InvalidDataException("Unsupported binding " + i.Operand)
            };
            body.Instructions.Add(x);
        }
        Instruction Map(Instruction x) => x == null ? null : body.Instructions[src.IndexOf(x)];
        foreach (var x in body.Instructions)
            if (x.Operand is Instruction jump) x.Operand = Map(jump);
        foreach (var h in source.Body.ExceptionHandlers)
        {
            body.ExceptionHandlers.Add(new ExceptionHandler(h.HandlerType)
            {
                TryStart = Map(h.TryStart), TryEnd = Map(h.TryEnd),
                HandlerStart = Map(h.HandlerStart), HandlerEnd = Map(h.HandlerEnd),
                FilterStart = Map(h.FilterStart),
                CatchType = h.CatchType == null ? null : app.ImportReference(h.CatchType)
            });
        }
    }

    static TypeDefinition Extend(ModuleDefinition app, ModuleDefinition compiled, string typeName = Extra)
    {
        var src = compiled.GetType(typeName);
        Require(src.NestedTypes.Count == 0, "Unexpected generated type in helper");
        var target = new TypeDefinition(src.Namespace, src.Name, src.Attributes, app.TypeSystem.Object);
        app.Types.Add(target);
        foreach (var field in src.Fields.Where(x => !x.IsLiteral))
            target.Fields.Add(new FieldDefinition(field.Name, field.Attributes, app.ImportReference(field.FieldType)));
        foreach (var method in src.Methods)
        {
            var m = new MethodDefinition(method.Name, method.Attributes, app.ImportReference(method.ReturnType));
            foreach (var p in method.Parameters)
                m.Parameters.Add(new ParameterDefinition(p.Name, p.Attributes, app.ImportReference(p.ParameterType)));
            target.Methods.Add(m);
        }
        foreach (var method in src.Methods)
        {
            var result = Find(target, method.Name);
            if (!method.IsPInvokeImpl)
            {
                ImportBody(app, method, result);
                continue;
            }
            var info = method.PInvokeInfo;
            Require(typeName == Extra && method.Name == "ReadPageSize" && info.Module.Name == "libc.so" &&
                    info.EntryPoint == "getpagesize" && method.IsStatic && method.Parameters.Count == 0 &&
                    method.ReturnType.FullName == "System.Int32", "Unexpected native import");
            var module = app.ModuleReferences.FirstOrDefault(r => r.Name == info.Module.Name);
            if (module == null) app.ModuleReferences.Add(module = new ModuleReference(info.Module.Name));
            result.ImplAttributes = method.ImplAttributes;
            result.PInvokeInfo = new PInvokeInfo(info.Attributes, info.EntryPoint, module);
        }
        return target;
    }

    static void ReplaceText(MethodDefinition method, string original, string replacement)
    {
        var hits = method.Body.Instructions.Where(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == original).ToList();
        Require(hits.Count > 0, "Expected label " + original);
        foreach (var hit in hits) hit.Operand = replacement;
    }

    static ILProcessor Rewrite(MethodDefinition method)
    {
        method.Body = new MethodBody(method);
        return method.Body.GetILProcessor();
    }

    static void Prepend(MethodDefinition method, params Instruction[] code)
    {
        var il = method.Body.GetILProcessor();
        var first = method.Body.Instructions[0];
        foreach (var i in code) il.InsertBefore(first, i);
    }

    static void DisableWorker(MethodDefinition moveNext)
    {
        // Keep registrations, but retire workers replaced by synchronous helpers.
        var il = Rewrite(moveNext);
        il.Emit(OpCodes.Ldstr, "Offline installer");
        il.Emit(OpCodes.Newobj, moveNext.Module.ImportReference(typeof(InvalidOperationException)
            .GetConstructor(new[] { typeof(string) })));
        il.Emit(OpCodes.Throw);
    }

    static HashSet<string> Link(ModuleDefinition app, ModuleDefinition compiled)
    {
        var changed = new HashSet<string>();
        MethodDefinition Change(MethodDefinition m) { changed.Add(m.FullName); return m; }
        var ext = Extend(app, compiled);
        bool direct = ext.Methods.Any(m => m.Name == "GetUnity");
        Instruction Call(string name) => Instruction.Create(OpCodes.Call, Find(ext, name));
        var original = app.GetType(Handler);
        var storage = compiled.GetType(Handler);
        Require(storage.Methods.Count == 4, "Permission functions changed");
        foreach (var method in storage.Methods)
            ImportBody(app, method, Change(Find(original, method.Name)));

        var caution = app.GetType(Utils + "PackageWarningManager");
        var old = Change(State(caution, "Retrieve"));
        var json = (MethodReference)old.Body.Instructions.Single(x =>
            x.Operand is MethodReference m && m.Name == "DeserializeObject").Operand;
        var warnings = Rewrite(Change(Find(caution, "Retrieve")));
        warnings.Emit(OpCodes.Ldstr, File.ReadAllText("downloads/warnings.json"));
        warnings.Emit(OpCodes.Call, json);
        warnings.Emit(OpCodes.Call, Find(caution, "set_AvailableWarnings"));
        warnings.Emit(OpCodes.Call, Find(ext, "WarningsReady"));
        warnings.Emit(OpCodes.Ret);
        DisableWorker(old);

        var runner = app.GetType(Utils + "PatchRunner");
        var finder = app.GetType(Utils + "UnityApplicationFinder");
        var game = app.GetType(Utils + "UnityApplicationFinder/Data");
        var source = app.GetType(Utils + "UnityApplicationFinder/Source");
        Require((int)source.Fields.Single(f => f.Name == "PackageManager").Constant == 1, "Unexpected APK source");
        var list = Change(State(finder, "Find"));
        foreach (var reader in new[] { list,
                     Change(State(app.GetType(Utils + "UnityVersionFinder"), "AndroidParseUnityVersion")) })
        {
            var current = reader.Body.Instructions.Single(i => i.Operand is MethodReference m && m.Name == "get_CurrentActivity");
            current.Operand = Find(ext, "AppContext");
        }
        var location = Rewrite(Change(Find(game, "GetBackupDirectory")));
        location.Emit(OpCodes.Ldarg_0);
        location.Emit(OpCodes.Call, Find(game, "get_PackageName"));
        location.Emit(OpCodes.Ldarg_0);
        location.Emit(OpCodes.Call, Find(game, "get_Source"));
        location.Emit(OpCodes.Call, Find(ext, "BackupFolder"));
        location.Emit(OpCodes.Ret);
        // Listing and checking files never require permission to install.
        foreach (var browse in new[] { Change(Find(app.GetType(App + ".Views.MainPage"), ".ctor")),
                    Change(State(app.GetType(App + ".ViewModels.MainPageViewModel"), "OnItemTapped")) })
            browse.Body.Instructions.Single(i => i.Operand is MethodReference m && m.Name == "HaveRequired")
                .Operand = Find(ext, "BrowseReady");
        var enumerate = list.Body.Instructions.Single(i => i.Operand is MethodReference m && m.Name == "GetInstalledApplications");
        enumerate.OpCode = OpCodes.Call;
        enumerate.Operand = Find(ext, "FindTarget");
        var files = list.Body.Instructions.Single(i => i.Operand is MethodReference m && m.Name == "GetFiles");
        Require(files.Previous.Operand is MethodReference dir && dir.Name == "get_NativeLibraryDir", "Unexpected library lookup");
        files.Previous.OpCode = OpCodes.Nop;
        files.Previous.Operand = null;
        files.Operand = Find(ext, "GameLibraries");
        var filter = list.Body.Instructions.Single(i => i.Operand is MethodReference m &&
            m.Name == "get_NativeLibraryDir" && i.Next.OpCode == OpCodes.Brfalse);
        filter.OpCode = OpCodes.Call;
        filter.Operand = Find(ext, "TargetDirectory");
        var status = Change(Find(finder, "GetStatusFromInfo"));
        var nativeFiles = status.Body.Instructions.Single(i => i.Operand is MethodReference m && m.Name == "GetFiles");
        Require(nativeFiles.Previous.Operand is MethodReference getDir && getDir.Name == "get_NativeLibraryDir",
                "Unexpected native status check");
        nativeFiles.Previous.OpCode = OpCodes.Nop;
        nativeFiles.Previous.Operand = null;
        nativeFiles.Operand = Find(ext, "GameLibraries");
        var nativePath = status.Body.Instructions.Single(i => i.Operand is MethodReference m && m.Name == "get_NativeLibraryDir");
        nativePath.OpCode = OpCodes.Call;
        nativePath.Operand = Find(ext, "TargetDirectory");

        // Keep both logging paths app-specific. Reading Download is strictly
        // optional, including when patching or restoring without a file grant.
        var begin = Change(State(runner, "Begin"));
        foreach (var method in new[] { begin, Change(State(runner, "BeginRestore")) })
            method.Body.Instructions.Single(i => i.Operand is MethodReference m &&
                m.Name == "get_ExternalStorageDirectory").Operand = Find(ext, "LocalLogRoot");
        var required = Rewrite(Change(Find(original, "HaveRequired")));
        required.Emit(OpCodes.Call, Find(original, "CanInstallUnknownSources"));
        required.Emit(OpCodes.Ret);
        var parent = begin.Body.Instructions.Single(x => (x.Operand as string) == "patch_temp").Previous;
        Require(parent.OpCode == OpCodes.Ldsfld && ((FieldReference)parent.Operand).Name == "_basePath", "Unexpected path");
        parent.OpCode = OpCodes.Call;
        parent.Operand = Find(ext, "WorkRoot");
        Prepend(Change(Find(runner, "InternalBegin")),
            Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Callvirt, Find(game, "get_PackageName")),
            Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Callvirt, Find(game, "get_Source")),
            Instruction.Create(OpCodes.Ldarg_1), Call("CheckSelection"));

        var prep = Change(State(runner, "PrepareAssets"));
        ReplaceText(prep, "Downloading MelonLoader data", direct ? "正在校验内置框架和 Unity 依赖  首次可能需要下载约 25 MB" : "正在读取并校验内置框架和 Unity 依赖");
        ReplaceText(prep, "Failed to download MelonLoader data", "内置框架读取失败  未开始安装");
        var dataPath = runner.Fields.Single(f => f.Name == "_melonDataPath");
        var unityPath = runner.Fields.Single(f => f.Name == "_unityDepsPath");
        var load = Rewrite(Change(Find(runner, "DownloadMelonData")));
        load.Emit(OpCodes.Ldarg_0);
        load.Emit(OpCodes.Ldsfld, unityPath);
        load.Emit(OpCodes.Call, Find(ext, "Prepare"));
        load.Emit(OpCodes.Ret);
        DisableWorker(Change(State(runner, "DownloadMelonData")));

        // GetUnityVersion completed in the original sequence before BackupAPKs.
        var backup = Rewrite(Change(Find(runner, "BackupAPKs")));
        backup.Emit(OpCodes.Ldsfld, runner.Fields.Single(f => f.Name == "_unityVersion"));
        foreach (string name in new[] { "get_APKPaths", "get_Status", "GetBackupDirectory" })
        {
            backup.Emit(OpCodes.Ldarg_0);
            backup.Emit(OpCodes.Callvirt, Find(game, name));
        }
        backup.Emit(OpCodes.Ldsfld, runner.Fields.Single(f => f.Name == "_logger"));
        backup.Emit(OpCodes.Call, Find(ext, "SaveOriginal"));
        backup.Emit(OpCodes.Ret);
        DisableWorker(Change(State(runner, "BackupAPKs")));

        var service = app.GetType(App + ".Platforms.Android.PackageInstallerService");
        var result = Change(Find(service, "OnStartCommand"));
        var stop = (MethodReference)result.Body.Instructions.Single(i => i.Operand is MethodReference m && m.Name == "StopSelf").Operand;
        var dispatch = Rewrite(result);
        dispatch.Emit(OpCodes.Ldarg_1);
        dispatch.Emit(OpCodes.Call, Find(ext, "PackageResult"));
        dispatch.Emit(OpCodes.Ldarg_0);
        dispatch.Emit(OpCodes.Call, stop);
        dispatch.Emit(OpCodes.Ldc_I4_2); // StartCommandResult.NotSticky
        dispatch.Emit(OpCodes.Ret);

        var installer = app.GetType(Utils + "APKInstaller");
        var enter = Rewrite(Change(Find(installer, "Install")));
        foreach (string name in new[] { "get_PackageName", "get_Source", "get_APKPaths", "GetBackupDirectory", "get_Status" })
        {
            enter.Emit(OpCodes.Ldarg_0);
            enter.Emit(OpCodes.Ldfld, installer.Fields.Single(f => f.Name == "_data"));
            enter.Emit(OpCodes.Callvirt, Find(game, name));
        }
        enter.Emit(OpCodes.Ldarg_1);
        enter.Emit(OpCodes.Ldarg_0);
        enter.Emit(OpCodes.Ldfld, installer.Fields.Single(f => f.Name == "_logger"));
        enter.Emit(OpCodes.Ldtoken, service);
        enter.Emit(OpCodes.Call, app.ImportReference(typeof(Type).GetMethod("GetTypeFromHandle")));
        enter.Emit(OpCodes.Call, Find(ext, "RunInstall"));
        enter.Emit(OpCodes.Ret);
        foreach (string name in new[] { "Install", "InternalInstall", "UninstallPackage", "CheckPackageInstalled", "CheckPackageUninstalled" })
        {
            if (name != "Install") DisableWorker(Change(Find(installer, name)));
            DisableWorker(Change(State(installer, name)));
        }
        var run = Rewrite(Change(Find(runner, "CallPatchCore")));
        foreach (string name in new[] { "get_PackageName", "get_Source", "get_APKPaths", "get_Status", "GetBackupDirectory" })
        {
            run.Emit(OpCodes.Ldarg_0);
            run.Emit(OpCodes.Callvirt, Find(game, name));
        }
        run.Emit(OpCodes.Ldsfld, dataPath);
        run.Emit(OpCodes.Ldsfld, unityPath);
        foreach (string name in new[] { "_tempPath", "_apkOutputPath", "_unityVersion", "_logger" })
            run.Emit(OpCodes.Ldsfld, runner.Fields.Single(f => f.Name == name));
        run.Emit(OpCodes.Call, Find(ext, "PatchGame"));
        run.Emit(OpCodes.Ret);

        var vm = app.GetType(App + ".ViewModels.PatchAppPageViewModel");
        var check = Rewrite(Change(Find(vm, "SelectLocalDepsWithPatch")));
        check.Emit(OpCodes.Call, Find(ext, "Inspect"));
        check.Emit(OpCodes.Ret);
        {
            var restore = Rewrite(Change(Find(vm, "RestoreUnpatchedAPK")));
            restore.Emit(OpCodes.Call, Find(ext, "AskRestore"));
            restore.Emit(OpCodes.Ret);
        }
        var patch = Rewrite(Change(Find(vm, "PatchWithoutLocalDeps")));
        var originalPatch = Find(vm, "DoPatch");
        Require(originalPatch.IsStatic && originalPatch.ReturnType.FullName == "System.Threading.Tasks.Task" &&
            originalPatch.Parameters.Single().ParameterType.FullName == "System.String", "Unexpected patch button");
        patch.Emit(OpCodes.Ldnull);
        patch.Emit(OpCodes.Ldftn, originalPatch);
        patch.Emit(OpCodes.Newobj, app.ImportReference(typeof(Func<string, Task>).GetConstructor(new[] { typeof(object), typeof(IntPtr) })));
        patch.Emit(OpCodes.Call, Find(ext, "Ask"));
        patch.Emit(OpCodes.Ret);

        var page = app.GetType(App + ".Views.PatchAppPage");
        var labels = Change(Find(page, "InitializeComponent"));
        ReplaceText(labels, "Patch", direct ? "Patch  安装框架" : "Patch  离线安装");
        ReplaceText(labels, "Patch with Local Unity Dependencies", direct ? "准备并校验依赖  不修改游戏" : "校验离线包  不修改游戏");
        ReplaceText(labels, "Restore Unpatched APK", "还原原版应用  不恢复存档");
        var alert = Change(State(page, "OnNavigatedTo"));
        alert.Body.Instructions.Single(i => i.Operand is MethodReference m && m.Name == "GetFiles").Operand = Find(ext, "VisibleBackups");
        ReplaceText(alert, "Warning", "安装提醒");
        ReplaceText(alert, alert.Body.Instructions.Select(x => x.Operand as string)
            .Single(s => s != null && s.StartsWith("This app may have data", StringComparison.Ordinal)),
            direct ? "先点准备并校验依赖  首次需下载约 25 MB  这一步不会修改游戏  Patch 会重装游戏并清除游戏数据  请先确认存档和 OBB 备份可以恢复" :
            "请先点校验离线包  这一步不会修改游戏  选择 Patch 会重装游戏并清除游戏数据  安装器不会备份存档和 OBB  请先确认备份可以恢复");
        var permissions = Change(Find(app.Types.Single(t => t.Name == "PermissionSetupPageViewModel"), ".ctor"));
        ReplaceText(permissions, "Manage All Files Permission", "手动导入文件  可选");
        ReplaceText(permissions, "Required to access storage data during patching.", "仅在从 Download 导入时需要  安卓 11 起将请求所有文件访问权限  自动下载无需开启");
        ReplaceText(permissions, "Allow Unknown Sources", "安装应用权限");
        ReplaceText(permissions, "Required to install the patched game.", "仅在需要安装时开启  重装游戏会清除游戏数据");
        if (!direct)
        {
            // The local package only writes app-specific logs and backups.
            // Remove the obsolete storage row from the original MAUI page.
            var rows = permissions.Body.Instructions;
            var starts = rows.Where(i => i.Operand is MethodReference m && m.Name == "get_Permissions")
                .Select(i => i.Previous).ToArray();
            Require(starts.Length == 2 && starts.All(i => i.OpCode == OpCodes.Ldarg_0) &&
                    starts[1].Previous.Operand is MethodReference add && add.Name == "Add", "Unexpected permission rows");
            int row = rows.IndexOf(starts[0]);
            while (rows[row] != starts[1]) rows.RemoveAt(row);
            Require(!BodyText(permissions).Contains("AccessToAllFiles"), "Unexpected storage row");
        }
        return changed;
    }

    static void Verify(ModuleDefinition before, ModuleDefinition after, ModuleDefinition expected, HashSet<string> edited)
    {
        int count = 0;
        foreach (var t in before.GetTypes())
        {
            var other = after.GetType(t.FullName);
            Require(other != null && other.MetadataToken == t.MetadataToken, "Changed registration " + t);
            foreach (var m in t.Methods)
            {
                var same = other.Methods.Single(s => s.FullName == m.FullName);
                Require(same.MetadataToken == m.MetadataToken, "Changed method token " + m);
                if (!m.HasBody) continue;
                var want = edited.Contains(m.FullName)
                    ? expected.GetType(t.FullName).Methods.Single(s => s.FullName == m.FullName) : m;
                Require(BodyText(same) == BodyText(want), "Unexpected function change " + m);
                count++;
            }
        }
        var extra = after.GetType(Extra);
        foreach (var m in extra.Methods.Concat(after.GetType(Handler).Methods.Where(m => edited.Contains(m.FullName))))
        {
            if (m.Name == "ReadPageSize")
            {
                Require(m.IsPInvokeImpl && m.PInvokeInfo.Module.Name == "libc.so" &&
                        m.PInvokeInfo.EntryPoint == "getpagesize", "Missing Android page size query");
                continue;
            }
            Require(m.HasBody && BodyText(m) == BodyText(Find(expected.GetType(m.DeclaringType.FullName), m.Name)), "Unexpected linked code " + m);
            foreach (var i in m.Body.Instructions)
            {
                if (i.Operand is MethodReference binding)
                    Require(binding.Resolve() != null, "Missing runtime binding " + binding);
                if (i.Operand is FieldReference field)
                    Require(field.Resolve() != null, "Missing runtime field " + field);
            }
        }
        Require(!after.AssemblyReferences.Any(r => r.Name == "Island.Input" || r.Name == App), "Stray reference");
        var links = new List<string>();
        bool direct = extra.Methods.Any(m => m.Name == "GetUnity");
        int network = 0, storage = 0, visible = 0;
        foreach (var m in after.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody))
            foreach (var i in m.Body.Instructions)
            {
                if (i.Operand is MethodReference call)
                {
                    if (call.DeclaringType.FullName.StartsWith("System.Net.", StringComparison.Ordinal))
                    {
                        Require(direct && m.DeclaringType == extra && m.Name == "DownloadUnity" &&
                            call.DeclaringType.FullName == "System.Net.Http.HttpClient" &&
                            (call.Name == ".ctor" || call.Name == "GetStreamAsync"), "Unexpected network operation " + m);
                        ++network;
                    }
                    if (call.Name == "get_ExternalStorageDirectory")
                    {
                        Require(direct && m.DeclaringType == extra && m.Name == "ManualCandidate",
                                "Unexpected shared directory access " + m);
                        ++storage;
                    }
                    if (call.Name == "GetInstalledApplications")
                    {
                        Require(m.DeclaringType == extra && m.Name == "ConfirmState", "Unexpected application list query " + m);
                        ++visible;
                    }
                }
                if (i.Operand is string s)
                {
                    if (s.StartsWith("https://", StringComparison.Ordinal)) links.Add(s);
                    Require(!s.Contains("api.github.com") &&
                        !s.Contains("Retrieving release info from GitHub"), "Network reference remains");
                }
            }
        Require(network == (direct ? 2 : 0) && storage == (direct ? 1 : 0) && visible == 1,
                "Unexpected installer API counts");
        Console.WriteLine($"APP_API_PASS networkCalls={network} sharedDirectory={storage} stateQuery={visible}");
        Require(direct ? links.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(new[] {
            "https://github.com/LavaGang/MelonLoader.UnityDependencies/releases/download/2019.4.38/libunity.so.arm64-v8a",
            "https://raw.githubusercontent.com/LavaGang/Unity-Runtime-Libraries/499ad151080eed6125db0cbfb42440ba75a5a006/2019.4.38.zip"
        }) : links.Count == 0, "Unexpected HTTPS endpoint");
        Console.WriteLine($"APP_LINK_PASS existing={count} changed={edited.Count} added={extra.Methods.Count}");
    }

    static int Main(string[] args)
    {
        try { Run(args); return 0; }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }

    static void Run(string[] args)
    {
        if (args.Length == 1 && args[0] == "--generator") { BuildGenerator(); return; }
        using var r = new DefaultAssemblyResolver();
        r.AddSearchDirectory("work");
        var settings = new ReaderParameters { AssemblyResolver = r };
        LinkCore(args.Length == 0, settings);
        using var app = ModuleDefinition.ReadModule(Input, settings);
        using var compiled = ModuleDefinition.ReadModule("work/Island.Input.dll", settings);
        var changed = Link(app, compiled);
        using var memory = new MemoryStream();
        app.Write(memory, new WriterParameters { DeterministicMvid = true, Timestamp = 0 });
        if (args.Length == 0) File.WriteAllBytes(Output, memory.ToArray());
        memory.Position = 0;
        using var expected = ModuleDefinition.ReadModule(memory, settings);
        using var result = ModuleDefinition.ReadModule(args.Length == 0 ? Output : args[0], settings);
        using var before = ModuleDefinition.ReadModule(Input, settings);
        Verify(before, result, expected, changed);
    }
}
