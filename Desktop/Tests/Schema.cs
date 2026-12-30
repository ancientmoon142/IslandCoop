// SPDX-License-Identifier: GPL-3.0-only
using Mono.Cecil;

// Describe data fields for the optional local content checks. Never load or
// execute the supplied game assemblies. The output is consumed through a pipe.
internal static class Schema
{
    public static void Write(string managed)
    {
        using var file = ModuleDefinition.ReadModule(Path.Combine(managed, "Assembly-CSharp.dll"));
        foreach (var type in file.GetTypes())
        {
            if (type.FullName.Contains("<")) continue;
            string kind = type.IsEnum ? "enum" : type.IsSerializable ? "value" : "other";
            Console.WriteLine("#" + type.FullName + " " + type.BaseType + " " + kind);
            foreach (var field in type.Fields)
            {
                if (field.IsStatic || field.IsLiteral || field.IsInitOnly || field.IsNotSerialized)
                    continue;
                if (field.IsPublic || field.CustomAttributes.Any(a => a.AttributeType.Name == "SerializeField"))
                    Console.WriteLine("+" + field.Name + " " + field.FieldType.FullName);
            }
        }
    }
}
