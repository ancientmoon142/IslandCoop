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

    static void RemoveUnusedNetworkWorker(MethodDefinition moveNext)
    {
        // No instances are created by the synchronous replacements. Throw on
        // unexpected entry rather than retaining a second path to the network.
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
        Require(storage.Methods.Count == 2, "Storage functions changed");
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
        RemoveUnusedNetworkWorker(old);

        var runner = app.GetType(Utils + "PatchRunner");
        var finder = app.GetType(Utils + "UnityApplicationFinder");
        var game = app.GetType(Utils + "UnityApplicationFinder/Data");
        var source = app.GetType(Utils + "UnityApplicationFinder/Source");
        Require((int)source.Fields.Single(f => f.Name == "PackageManager").Constant == 1, "Unexpected APK source");
        var list = Change(State(finder, "Find"));
        var filter = list.Body.Instructions.Single(i => i.Operand is MethodReference m &&
            m.Name == "get_NativeLibraryDir" && i.Next.OpCode == OpCodes.Brfalse);
        filter.OpCode = OpCodes.Call;
        filter.Operand = Find(ext, "TargetDirectory");

        // Keep the log in the normal external location. Staging, including
        // the two verified files, stays in this installer's private directory.
        var begin = Change(State(runner, "Begin"));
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
        RemoveUnusedNetworkWorker(Change(State(runner, "DownloadMelonData")));

        // GetUnityVersion completed in the original sequence before BackupAPKs.
        Prepend(Change(Find(runner, "BackupAPKs")),
            Instruction.Create(OpCodes.Ldsfld, runner.Fields.Single(f => f.Name == "_unityVersion")),
            Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Callvirt, Find(game, "get_APKPaths")),
            Call("CheckGame"));
        Prepend(Change(Find(runner, "CallPatchCore")),
            Instruction.Create(OpCodes.Ldsfld, dataPath), Instruction.Create(OpCodes.Ldsfld, unityPath), Call("CheckPair"));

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
        ReplaceText(alert, "Warning", "安装提醒");
        ReplaceText(alert, alert.Body.Instructions.Select(x => x.Operand as string)
            .Single(s => s != null && s.StartsWith("This app may have data", StringComparison.Ordinal)),
            direct ? "先点准备并校验依赖  首次需下载约 25 MB  这一步不会修改游戏  Patch 会重装游戏并清除游戏数据  请先确认存档和 OBB 备份可以恢复" :
            "请先点校验离线包  这一步不会修改游戏  选择 Patch 会重装游戏并清除游戏数据  安装器不会备份存档和 OBB  请先确认备份可以恢复");
        var permissions = Change(Find(app.Types.Single(t => t.Name == "PermissionSetupPageViewModel"), ".ctor"));
        ReplaceText(permissions, "Manage All Files Permission", "存储权限");
        ReplaceText(permissions, "Required to access storage data during patching.", "安卓 10 使用系统存储权限  安装前请确认存档备份可以恢复");
        ReplaceText(permissions, "Allow Unknown Sources", "安装应用权限");
        ReplaceText(permissions, "Required to install the patched game.", "仅在需要安装时开启  重装游戏会清除游戏数据");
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
        foreach (var m in extra.Methods)
        {
            if (m.Name == "ReadPageSize")
            {
                Require(m.IsPInvokeImpl && m.PInvokeInfo.Module.Name == "libc.so" &&
                        m.PInvokeInfo.EntryPoint == "getpagesize", "Missing Android page size query");
                continue;
            }
            Require(m.HasBody && BodyText(m) == BodyText(Find(expected.GetType(Extra), m.Name)), "Unexpected linked code " + m);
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
        foreach (var m in after.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody))
            foreach (var i in m.Body.Instructions)
                if (i.Operand is string s)
                {
                    if (s.StartsWith("https://", StringComparison.Ordinal)) links.Add(s);
                    Require(!s.Contains("api.github.com") &&
                        !s.Contains("Retrieving release info from GitHub"), "Network reference remains");
                }
        bool direct = extra.Methods.Any(m => m.Name == "GetUnity");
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
