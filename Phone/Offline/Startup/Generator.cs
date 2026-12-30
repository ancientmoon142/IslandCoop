// SPDX-License-Identifier: GPL-3.0-only
// Applies only to the pinned Apache licensed generator. Its built-in
// offline branches are enabled for this game's local setup.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

static partial class Builder
{
    const string GeneratorPath = "MelonLoader/Dependencies/Il2CppAssemblyGenerator/Il2CppAssemblyGenerator.dll";
    const string GeneratorHash = "6ED71A22FF9998EFE4D545550D5B232BF743501EE4C9B50422A491E3A5A9F856";
    const string Root = "MelonLoader.Il2CppAssemblyGenerator.";

    static void BuildGenerator()
    {
        using var archive = ZipFile.OpenRead("downloads/official-melon.zip");
        using var original = new MemoryStream();
        using (var stream = archive.GetEntry(GeneratorPath).Open()) stream.CopyTo(original);
        Require(Convert.ToHexString(SHA256.HashData(original.ToArray())) == GeneratorHash, "Unexpected upstream generator");
        original.Position = 0;
        using var gen = ModuleDefinition.ReadModule(original);
        using var compiled = ModuleDefinition.ReadModule("work/Island.RuntimeInput.dll");
        var extra = Extend(gen, compiled, Root + "IslandRuntime");
        var core = gen.GetType(Root + "Core");
        var run = Find(core, "Run");
        // No HTTP client or permissive certificate callback is needed in
        // local mode. Preserve the initial logger and subsequent path setup.
        var initialize = Find(core, "OnInitialize");
        var code = initialize.Body.Instructions;
        var handler = code.Single(i => i.OpCode == OpCodes.Newobj &&
            i.Operand is MethodReference m && m.DeclaringType.FullName == "System.Net.Http.HttpClientHandler");
        var next = code.Single(i => i.Operand is MethodReference m && m.Name == "get_ForceRegeneration");
        Require(handler.Previous.OpCode == OpCodes.Stsfld && ((FieldReference)handler.Previous.Operand).Name == "Logger"
                && next.Previous.Operand is MethodReference add && add.Name == "Add" &&
                initialize.Body.ExceptionHandlers.Count == 0 && code.IndexOf(next) > code.IndexOf(handler),
                "Unexpected HTTP client setup");
        var start = code.IndexOf(handler);
        while (code[start] != next) code.RemoveAt(start);
        // The mapping package reads RemoteAPI.Info even when no lookup is
        // requested. Only the default local values are used in this build.
        var remote = gen.GetType(Root + "RemoteAPI");
        var remoteSetup = Find(remote, ".cctor");
        var info = remote.Fields.Single(f => f.Name == "Info");
        var construct = Find(gen.GetType(info.FieldType.FullName), ".ctor");
        var remoteBody = Rewrite(remoteSetup);
        remoteBody.Emit(OpCodes.Newobj, construct);
        remoteBody.Emit(OpCodes.Stsfld, info);
        remoteBody.Emit(OpCodes.Ret);
        var pkg = gen.GetType(Root + "Packages.Models.PackageBase");
        var setup = Find(pkg, "Setup");
        var unity = gen.GetType(Root + "Packages.UnityDependencies");
        var needed = Find(unity, "ShouldSetup");
        var changed = new System.Collections.Generic.HashSet<string> {
            run.FullName, setup.FullName, needed.FullName, initialize.FullName, remoteSetup.FullName
        };
        // Keep the public and internal signatures but also close every legacy
        // network entry point, even if another code path calls it directly.
        void LocalOnly(MethodDefinition method)
        {
            changed.Add(method.FullName);
            var body = Rewrite(method);
            if (method.ReturnType.FullName == "System.Boolean") body.Emit(OpCodes.Ldc_I4_0);
            else Require(method.ReturnType.FullName == "System.Void", "Unexpected remote result " + method);
            body.Emit(OpCodes.Ret);
        }
        LocalOnly(Find(core, "TryDownloadPreGenerated"));
        LocalOnly(Find(gen.GetType(Root + "FileHandler"), "Download"));
        LocalOnly(Find(remote, "Contact"));
        LocalOnly(Find(remote, "ContactHosts"));
        LocalOnly(Find(gen.GetType(Root + "RemoteAPI/DefaultHostInfo/Melon"), ".cctor"));
        LocalOnly(gen.GetType(Root + "Core/<>c").Methods.Single(m => m.Name.StartsWith("<OnInitialize>b__", StringComparison.Ordinal)));
        var network = Find(gen.GetType(Root + "Extensions"), "DownloadFile");
        changed.Add(network.FullName);
        var reject = Rewrite(network);
        reject.Emit(OpCodes.Ldstr, "Local generator has no network transport");
        reject.Emit(OpCodes.Newobj, gen.ImportReference(typeof(InvalidOperationException).GetConstructor(new[] { typeof(string) })));
        reject.Emit(OpCodes.Throw);
        // PackageBase.Setup tests for a non-empty URL even in offline mode.
        // Leave only relative filenames, never an upstream address.
        var unityInit = Find(unity, ".ctor");
        var pluginInit = Find(gen.GetType(Root + "Packages.Cpp2IL_StrippedCodeRegSupport"), ".ctor");
        changed.Add(unityInit.FullName);
        changed.Add(pluginInit.FullName);
        ReplaceText(unityInit, "https://github.com/LavaGang/Unity-Runtime-Libraries/raw/master/", "");
        ReplaceText(pluginInit, "https://github.com/SamboyCoding/", "");
        foreach (var field in gen.GetTypes().SelectMany(t => t.Fields))
            if (field.IsLiteral && field.Constant is string url && url.StartsWith("https://", StringComparison.Ordinal))
                field.Constant = "";
        foreach (var method in new[] {run, setup})
        {
            var branches = method.Body.Instructions.Where(i => i.OpCode == OpCodes.Call &&
                i.Operand is MethodReference m && m.DeclaringType.FullName ==
                "MelonLoader.MelonLaunchOptions/Il2CppAssemblyGenerator" && m.Name == "get_OfflineMode").ToList();
            Require(branches.Count == (method == run ? 2 : 1), "Unexpected number of offline checks");
            foreach (var branch in branches)
            {
                Require(branch.Next.OpCode == OpCodes.Brtrue || branch.Next.OpCode == OpCodes.Brtrue_S,
                        "Unexpected offline flow");
                branch.OpCode = OpCodes.Ldc_I4_1;
                branch.Operand = null;
            }
        }
        // A stale Config.cfg does not imply the files still exist. Keep
        // the original version check and require the files to match too.
        var check = Find(extra, "Check");
        Instruction[] Load(bool repair) => new[] {
            Instruction.Create(OpCodes.Ldarg_0),
            Instruction.Create(OpCodes.Ldfld, pkg.Fields.Single(f => f.Name == "Version")),
            Instruction.Create(OpCodes.Ldarg_0),
            Instruction.Create(OpCodes.Ldfld, pkg.Fields.Single(f => f.Name == "FilePath")),
            Instruction.Create(OpCodes.Ldarg_0),
            Instruction.Create(OpCodes.Ldfld, pkg.Fields.Single(f => f.Name == "Destination")),
            Instruction.Create(repair ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0),
            Instruction.Create(OpCodes.Call, check)
        };
        Prepend(needed, Load(false).Concat(new[] {
            Instruction.Create(OpCodes.Brtrue, needed.Body.Instructions[0]),
            Instruction.Create(OpCodes.Ldc_I4_1), Instruction.Create(OpCodes.Ret)
        }).ToArray());
        var process = Find(pkg, "OnProcess");
        Require(process.IsVirtual && !process.HasParameters && process.ReturnType.FullName == "System.Boolean" &&
                !unity.Methods.Any(m => m.Name == process.Name), "Unexpected processing override");
        var onProcess = new MethodDefinition(process.Name, process.Attributes & ~MethodAttributes.NewSlot, process.ReturnType);
        unity.Methods.Add(onProcess);
        var il = onProcess.Body.GetILProcessor();
        foreach (var step in Load(true)) il.Append(step);
        il.Emit(OpCodes.Ret);
        const string output = "work/Island.Generator.dll";
        gen.Write(output, new WriterParameters { DeterministicMvid = true, Timestamp = 0 });

        using var result = ModuleDefinition.ReadModule(output);
        using var input = ModuleDefinition.ReadModule(new MemoryStream(original.ToArray()));
        Require(!result.AssemblyReferences.Any(r => r.Name == "Island.RuntimeInput" || r.Name == result.Assembly.Name.Name),
                "Stray generator input binding");
        int count = 0;
        foreach (var type in input.GetTypes())
        foreach (var method in type.Methods.Where(m => m.HasBody))
        {
            var match = result.GetType(type.FullName).Methods.Single(m => m.FullName == method.FullName);
            if (!changed.Contains(method.FullName))
                Require(BodyText(method) == BodyText(match), "Unexpected generator change " + method);
            ++count;
        }
        var policy = Find(result.GetType(unity.FullName), "OnProcess");
        Require(!policy.IsNewSlot && policy.IsVirtual, "Processing override missing");
        Require(!result.GetTypes().SelectMany(t => t.Methods).Where(m => m.HasBody)
            .SelectMany(m => m.Body.Instructions).Any(i =>
                i.Operand is MethodReference m && (m.Name == "get_OfflineMode" ||
                    m.DeclaringType.FullName.StartsWith("System.Net.", StringComparison.Ordinal)) ||
                i.Operand is string s && (s.StartsWith("https://", StringComparison.Ordinal) ||
                    s.StartsWith("http://", StringComparison.Ordinal))),
            "Runtime still configures optional connectivity");
        Console.WriteLine($"GENERATOR_LINK_PASS existing={count} changed={changed.Count} pinned offline checks=3 network=0");
    }
}
