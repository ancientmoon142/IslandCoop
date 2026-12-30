// SPDX-License-Identifier: GPL-3.0-only
// IslandCoop 2026-12-30. Narrow changes to the pinned GPLv3 patch engine.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

static partial class Builder
{
    const string CoreInput = "work/MelonLoader.Installer.Core.dll";
    const string CoreOutput = "work/Island.Core.dll";
    const string Steps = "MelonLoader.Installer.Core.PatchSteps.";

    static void LinkCore(bool building, ReaderParameters settings)
    {
        using var module = ModuleDefinition.ReadModule(CoreInput, settings);
        var modified = new HashSet<string>();
        MethodDefinition Edit(string type, string name)
        {
            var method = Find(module.GetType(Steps + type), name);
            modified.Add(method.FullName);
            return method;
        }

        // Preserve the original check and local success path. If Android
        // evicts the staging file, do not fall through to a network fetch.
        var read = Edit("DownloadUnityDeps", "Run");
        var resolver = read.DeclaringType;
        var urls = resolver.Fields.Where(f => f.IsLiteral && f.Constant is string url &&
            url.StartsWith("https://", StringComparison.Ordinal)).ToList();
        Require(urls.Count == 2, "Unexpected resolver endpoints");
        foreach (var field in urls) field.Constant = "";
        var validation = Edit("DownloadUnityDeps/<>c", "<Run>b__2_0");
        var deny = Rewrite(validation);
        deny.Emit(OpCodes.Ldc_I4_0);
        deny.Emit(OpCodes.Ret);
        var ops = read.Body.Instructions;
        var branch = ops.Single(x => x.Previous?.Operand is MethodReference m && m.Name == "Exists" && m.DeclaringType.FullName == "System.IO.File");
        var failure = (Instruction)branch.Operand;
        Require(branch.OpCode == OpCodes.Brfalse_S && failure.Previous.OpCode == OpCodes.Ret &&
            (string)failure.Next.Next.Operand == "Downloading Unity dependencies", "Unexpected local dependency check");
        read.Body.ExceptionHandlers.Clear();
        read.Body.Variables.Clear();
        while (ops[ops.Count - 1] != failure) ops.RemoveAt(ops.Count - 1);
        var il = read.Body.GetILProcessor();
        il.Emit(OpCodes.Ldfld, (FieldReference)branch.Next.Next.Operand);
        il.Emit(OpCodes.Ldstr, "本地 Unity 文件已丢失  请重新校验依赖");
        il.Emit(OpCodes.Callvirt, (MethodReference)branch.Next.Next.Next.Next.Operand);
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Ret);

        using var input = ModuleDefinition.ReadModule("work/Island.Input.dll", settings);
        var staged = Extend(module, input, Steps + "StagedRuntime");
        var unpack = Edit("ExtractDependencies", "Run");
        var unpackCode = unpack.Body.Instructions;
        var overlay = unpack.Body.GetILProcessor();
        var success = unpackCode[unpackCode.Count - 2];
        Require(success.OpCode == OpCodes.Ldc_I4_1 && success.Next.OpCode == OpCodes.Ret &&
            unpackCode.Any(op => op.Operand == success && op.OpCode == OpCodes.Leave_S), "Unexpected extraction exit");
        success.OpCode = OpCodes.Ldarg_1;
        var end = success.Next;
        foreach (string field in new[] { "_args", "MelonDataPath" })
            overlay.InsertBefore(end, Instruction.Create(OpCodes.Ldfld, (FieldReference)unpackCode
                .First(op => op.Operand is FieldReference member && member.Name == field).Operand));
        overlay.InsertBefore(end, Instruction.Create(OpCodes.Ldarg_1));
        overlay.InsertBefore(end, Instruction.Create(OpCodes.Ldfld, (FieldReference)unpackCode
            .First(op => op.Operand is FieldReference member && member.Name == "_info").Operand));
        overlay.InsertBefore(end, Instruction.Create(OpCodes.Callvirt, (MethodReference)unpackCode
            .First(op => op.Operand is MethodReference member && member.Name == "get_LemonDataDirectory").Operand));
        overlay.InsertBefore(end, Instruction.Create(OpCodes.Call, Find(staged, "Apply")));
        overlay.InsertBefore(end, Instruction.Create(OpCodes.Ldc_I4_1));

        var extract = Edit("ExtractUnityLibs", "Run").Body.Instructions;
        var missing = extract.Single(i => i.Operand is MethodReference m && m.Name == "Exists" &&
            m.DeclaringType.FullName == "System.IO.File").Next.Next;
        Require(missing.OpCode == OpCodes.Ldc_I4_1 && missing.Next.OpCode == OpCodes.Ret,
            "Unexpected missing engine path");
        missing.OpCode = OpCodes.Ldc_I4_0;

        // Leave signing to the upstream library. Require a fresh signing key
        // on every build. Never use the upstream shared fallback credential.
        var sign = Edit("GenerateCertificate", "Run");
        var fallback = sign.DeclaringType.Fields.Single(f => f.Name == "FALLBACK_CERT" && f.IsLiteral);
        fallback.Constant = "";
        var signing = sign.Body.Instructions;
        var keySize = signing.Single(i => i.OpCode == OpCodes.Ldc_I4 && (int)i.Operand == 1024);
        Require(keySize.Next.Operand is MethodReference parameters &&
                parameters.DeclaringType.Name == "KeyGenerationParameters", "Unexpected signing setup");
        keySize.Operand = 2048;
        var warning = signing.Single(i => i.Operand as string == "Generation failed, using fallback");
        warning.Operand = "无法生成本次安装所需的签名  已停止";
        var fail = warning.Next.Next;
        Require(fail.OpCode == OpCodes.Ldarg_1 && fail.Next.Next.Next.Operand is MethodReference assign &&
            assign.Name == "set_PemData" && fail.Next.Next.Next.Next.OpCode == OpCodes.Ldc_I4_1 &&
            fail.Next.Next.Next.Next.Next.OpCode == OpCodes.Ret, "Unexpected fallback");
        int failureIndex = signing.IndexOf(fail);
        for (int j = 0; j < 4; ++j) signing.RemoveAt(failureIndex);
        signing[failureIndex].OpCode = OpCodes.Ldc_I4_0;

        // This mod has no voice chat. Preserve the app's original microphone
        // and debug settings and the four file and LAN permissions.
        var permissions = Edit("PatchManifest", ".cctor").Body.Instructions;
        var audio = permissions.Single(x => x.Operand as string == "android.permission.RECORD_AUDIO");
        var internet = permissions.Single(x => x.Operand as string == "android.permission.INTERNET");
        var size = permissions.Single(x => x.OpCode == OpCodes.Newarr).Previous;
        Require(size.OpCode == OpCodes.Ldc_I4_5 && internet.Previous.OpCode == OpCodes.Ldc_I4_4 &&
            audio.Previous.OpCode == OpCodes.Ldc_I4_3 && audio.Previous.Previous.OpCode == OpCodes.Dup &&
            audio.Next.OpCode == OpCodes.Stelem_Ref, "Unexpected manifest permission array");
        size.OpCode = OpCodes.Ldc_I4_4;
        internet.Previous.OpCode = OpCodes.Ldc_I4_3;
        int start = permissions.IndexOf(audio) - 2;
        for (int j = 0; j < 4; ++j) permissions.RemoveAt(start);

        var flags = Edit("PatchManifest", "AddApplicationFlags").Body.Instructions;
        var afterDebug = (Instruction)flags.Single(x => x.Operand as string == "Adding debuggable flag")
            .Previous.Previous.Previous.Operand;
        var first = flags.Single(x => x.OpCode == OpCodes.Stloc_0).Next;
        Require(first.OpCode == OpCodes.Ldloc_0 && afterDebug.OpCode == OpCodes.Ldloc_0 &&
            flags.IndexOf(afterDebug) > flags.IndexOf(first), "Unexpected debug block");
        while (first != afterDebug)
        {
            var next = first.Next;
            flags.Remove(first);
            first = next;
        }

        // The patcher writes compressed native libraries even for one APK.
        // Its extractNativeLibs handling was only active for split APKs.
        var split = flags.Single(x => x.Operand is FieldReference f && f.Name == "IsSplit");
        Require(split.Next.OpCode == OpCodes.Brfalse_S && split.Previous.Previous.Previous.OpCode == OpCodes.Ldarg_0,
            "Unexpected native library flag");
        split.Next.OpCode = OpCodes.Pop;
        split.Next.Operand = null;

        using var expected = new MemoryStream();
        module.Write(expected, new WriterParameters { DeterministicMvid = true, Timestamp = 0 });
        var bytes = expected.ToArray();
        Require(!System.Text.Encoding.Unicode.GetString(bytes).Contains("PRIVATE KEY-----") &&
            !System.Text.Encoding.Unicode.GetString(bytes, 1, bytes.Length - 1).Contains("PRIVATE KEY-----"),
            "Unexpected signing material in generated patch engine");
        if (building) File.WriteAllBytes(CoreOutput, bytes);
        var output = building ? CoreOutput : "work/Packaged.Core.dll";
        Require(bytes.SequenceEqual(File.ReadAllBytes(output)), "Unexpected packaged patch engine");
        using var final = ModuleDefinition.ReadModule(output, settings);
        using var original = ModuleDefinition.ReadModule(CoreInput, settings);
        int methods = 0;
        foreach (var type in original.GetTypes())
        {
            var result = final.GetType(type.FullName);
            // Core has no Android registrations. Cecil orders its nested types by owner.
            Require(result != null && type.Methods.Count == result.Methods.Count, "Core type changed " + type);
            foreach (var method in type.Methods.Where(x => x.HasBody))
            {
                var actual = result.Methods.Single(x => x.FullName == method.FullName);
                Require(modified.Contains(method.FullName) || BodyText(actual) == BodyText(method), "Core change " + method);
                foreach (var op in actual.Body.Instructions)
                {
                    if (op.Operand is string s)
                        Require(!s.StartsWith("https://", StringComparison.Ordinal) &&
                            s != "android.permission.RECORD_AUDIO" && s != "Adding debuggable flag", "Unexpected core path");
                    if (op.Operand is MethodReference m)
                        Require(!m.DeclaringType.FullName.StartsWith("System.Net.", StringComparison.Ordinal),
                            "Unexpected core networking " + m);
                }
                ++methods;
            }
        }
        Require(!final.AssemblyReferences.Any(r => r.Name == "Island.Input" || r.Name == App || r.Name == final.Assembly.Name.Name),
                "Unexpected staging reference");
        foreach (var helper in final.GetType(Steps + "StagedRuntime").Methods)
            foreach (var op in helper.Body.Instructions)
                if (op.Operand is MethodReference m)
                    Require(m.Resolve() != null, "Missing staged file binding " + m);
        Console.WriteLine($"CORE_LINK_PASS methods={methods} changed={modified.Count} network=0");
    }
}
