using System;
using System.Linq;
using System.Text;
using Mono.Cecil;

internal static class AddKspDependency
{
    private static int Main(string[] args)
    {
        try { Console.OutputEncoding = Encoding.UTF8; } catch { }
        if (args.Length < 3)
        {
            Console.WriteLine("Usage: AddKspDependency <Assembly-CSharp.dll> <target.dll> <output.dll>");
            return 1;
        }

        try
        {
            var ksp = AssemblyDefinition.ReadAssembly(args[0]);
            var attrType = ksp.MainModule.Types.FirstOrDefault(t => t.Name == "KSPAssemblyDependency");
            if (attrType == null) throw new Exception("KSPAssemblyDependency type not found");

            var ctor = attrType.Methods.FirstOrDefault(m => m.IsConstructor && m.Parameters.Count == 3);
            if (ctor == null) throw new Exception("KSPAssemblyDependency constructor not found");

            var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(System.IO.Path.GetDirectoryName(args[0]));
            var reader = new ReaderParameters { AssemblyResolver = resolver };
            var target = AssemblyDefinition.ReadAssembly(args[1], reader);
            var importedCtor = target.MainModule.Import(ctor);
            var attr = new CustomAttribute(importedCtor);
            attr.ConstructorArguments.Add(new CustomAttributeArgument(target.MainModule.TypeSystem.String, "BdaRelay"));
            attr.ConstructorArguments.Add(new CustomAttributeArgument(target.MainModule.TypeSystem.Int32, 0));
            attr.ConstructorArguments.Add(new CustomAttributeArgument(target.MainModule.TypeSystem.Int32, 6));
            target.CustomAttributes.Add(attr);
            target.Write(args[2]);
            Console.WriteLine("Patched " + args[1] + " -> " + args[2]);
            return 0;
        }
        catch (Exception e)
        {
            Console.WriteLine("ERROR: " + e.GetType().FullName + ": " + e.Message);
            return 2;
        }
    }
}
