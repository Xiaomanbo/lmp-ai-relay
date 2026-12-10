using System;
using System.IO;
using System.Linq;
using System.Reflection;

internal static class InspectKspApi
{
    private static string _managed;

    private static void Main(string[] args)
    {
        _managed = args[0];
        AppDomain.CurrentDomain.AssemblyResolve += (sender, eventArgs) =>
        {
            var path = Path.Combine(_managed, new AssemblyName(eventArgs.Name).Name + ".dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        };

        var asm = Assembly.LoadFrom(Path.Combine(_managed, "Assembly-CSharp.dll"));
        Dump(asm, "ShipConstruct", true);
        Dump(asm, "EditorLogic", true);
        Dump(asm, "EditorDriver", true);
        Dump(asm, "EditorFacility", false);
        Dump(asm, "Part", false);
        Dump(asm, "PartResource", true);
    }

    private static void Dump(Assembly asm, string name, bool all)
    {
        var type = asm.GetType(name, false);
        Console.WriteLine("=== " + name + " ===");
        if (type == null)
        {
            Console.WriteLine("NOT FOUND");
            return;
        }

        foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy))
        {
            if (!all && !(field.Name == "parts" || field.Name == "shipName" || field.Name == "mass" || field.Name == "cost")) continue;
            Console.WriteLine("FIELD " + field.FieldType.Name + " " + field.Name);
        }

        foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy))
        {
            if (!all && !(prop.Name == "parts" || prop.Name == "shipName" || prop.Name == "mass" || prop.Name == "cost")) continue;
            Console.WriteLine("PROP " + prop.PropertyType.Name + " " + prop.Name);
        }

        if (all)
        {
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy)
                .Where(m => m.Name.Contains("Total") || m.Name.Contains("Cost") || m.Name.Contains("Mass") || m.Name == "fetch"))
                Console.WriteLine("METHOD " + method);
        }
    }
}
