// SPDX-License-Identifier: GPL-3.0-only
// Compile the two Android permission methods against the shipped Android bindings.
// Keep type and method identities stable for the Android runtime registration tables.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class Build
{
    const string Handler = "MelonLoader.Installer.App.Utils.AndroidPermissionHandler";
    static void Require(bool b,string msg) { if (!b) throw new InvalidDataException(msg); }
    static void ReplaceBody(ModuleDefinition mod, MethodDefinition source, MethodDefinition target)
    {
        Require(source.IsStatic && target.IsStatic && source.FullName==target.FullName, "Signature mismatch");
        Require(!source.HasParameters && !source.Body.HasExceptionHandlers,"Unexpected method shape");
        target.Body=new MethodBody(target) { InitLocals=source.Body.InitLocals, MaxStackSize=source.Body.MaxStackSize };
        foreach(var v in source.Body.Variables)
            target.Body.Variables.Add(new VariableDefinition(mod.ImportReference(v.VariableType)));
        // The only external bindings used here must exist in the actual Android release.
        foreach(var i in source.Body.Instructions)
        {
            var copy=Instruction.Create(OpCodes.Nop);
            copy.OpCode=i.OpCode;
            copy.Operand=i.Operand switch {
                MethodReference m => mod.ImportReference(m),
                TypeReference t => mod.ImportReference(t),
                VariableDefinition v => target.Body.Variables[v.Index],
                null or int or string or sbyte or Instruction => i.Operand,
                _ => throw new InvalidDataException("Unexpected operand "+i.Operand)
            };
            if(copy.Operand is MethodReference method)
                Require(method.Resolve()!=null, "Missing Android binding "+method);
            target.Body.Instructions.Add(copy);
        }
        foreach(var i in target.Body.Instructions)
            if(i.Operand is Instruction oldBranch)
                i.Operand=target.Body.Instructions[source.Body.Instructions.IndexOf(oldBranch)];
    }
    static string Shape(MethodDefinition method) => string.Join("\n",method.Body.Instructions.Select(i=>i.ToString()));
    public static int Main(string[] args) { try { Check(args); return 0; } catch(Exception ex) { Console.WriteLine(ex.ToString()); return 1; } }
    static void Check(string[] args)
    {
        using var resolver=new DefaultAssemblyResolver();
        resolver.AddSearchDirectory("work");
        var settings=new ReaderParameters {AssemblyResolver=resolver};
        const string source="work/MelonLoader.Installer.App.dll";
        using var m=ModuleDefinition.ReadModule(source,settings);
        using var compiled=ModuleDefinition.ReadModule("work/Storage.dll",settings);
        var methods=compiled.GetType(Handler).Methods;
        Require(methods.Count==2,"Expected two methods");
        string output=args.Length==0 ? "work/Compat.dll" : args[0];
        if(args.Length==0) {
            foreach(var method in methods)
                ReplaceBody(m,method,m.GetType(Handler).Methods.Single(x=>x.Name==method.Name));
            var ctor=m.Types.Single(t=>t.Name=="PermissionSetupPageViewModel").Methods.Single(x=>x.Name==".ctor");
            var strings=new Dictionary<string,string> {
                ["Manage All Files Permission"]="存储权限 / Storage",
                ["Required to access storage data during patching."]="安卓 10 使用系统存储权限。仅测试启动时无需授权。授权后可重新打开应用。备份并确认能恢复存档后才能点 Patch。",
                ["Allow Unknown Sources"]="安装应用权限 / Install apps",
                ["Required to install the patched game."]="仅在需要安装时开启。手机端 Patch 会清除游戏数据。",
            };
            foreach(var i in ctor.Body.Instructions)
                if(i.Operand is string s && strings.TryGetValue(s,out var replacement)) i.Operand=replacement;
            m.Write(output);
        }
        using var baseline=ModuleDefinition.ReadModule(source,settings);
        using var rebuilt=ModuleDefinition.ReadModule(output,settings);
        int count=0, types=0;
        foreach(var type in baseline.GetTypes()) {
            var other=rebuilt.GetType(type.FullName);
            Require(other!=null && type.MetadataToken==other.MetadataToken,"Type token changed "+type);
            types++;
            foreach(var member in type.Methods) {
                var same=other.Methods.Single(x=>x.FullName==member.FullName);
                Require(same.MetadataToken==member.MetadataToken,"Changed method token "+member);
                if(!member.HasBody) continue;
                count++;
                if (type.FullName==Handler && methods.Any(x=>x.Name==member.Name)) {
                    Require(Shape(same)==Shape(methods.Single(x=>x.Name==member.Name)), "Method mismatch "+member);
                    foreach(var instruction in same.Body.Instructions)
                        if(instruction.Operand is MethodReference binding)
                            Require(binding.Resolve()!=null,"Unresolved binding "+binding);
                } else if (type.Name=="PermissionSetupPageViewModel" && member.Name==".ctor") {
                    Require(Shape(same).Contains("存储权限"),"Missing permission description");
                    Require(same.Body.Instructions.Where(i=>i.OpCode!=OpCodes.Ldstr).Select(i=>i.ToString())
                      .SequenceEqual(member.Body.Instructions.Where(i=>i.OpCode!=OpCodes.Ldstr).Select(i=>i.ToString())),"Unexpected UI code change");
                } else Require(Shape(same)==Shape(member),"Unexpected changed method "+member);
            }
        }
        Require(!rebuilt.AssemblyReferences.Any(ar=>ar.Name=="Storage"),"Stray references");
        Console.WriteLine("Verified "+types+" type identities and "+count+" method bodies including permission branches.");
    }
}
