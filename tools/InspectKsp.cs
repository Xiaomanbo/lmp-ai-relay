using System;
using System.IO;
using System.Linq;
using System.Reflection;

internal static class InspectKsp
{
    private static string[] _dirs;

    private static void Main(string[] args)
    {
        var managed = args[0];
        var bda = args[1];
        var lmp = args[2];

        _dirs = new[]
        {
            managed,
            Path.GetDirectoryName(bda),
            Path.GetDirectoryName(lmp)
        };

        AppDomain.CurrentDomain.AssemblyResolve += (sender, eventArgs) =>
        {
            var simpleName = new AssemblyName(eventArgs.Name).Name + ".dll";
            foreach (var dir in _dirs)
            {
                var path = Path.Combine(dir, simpleName);
                if (File.Exists(path)) return Assembly.LoadFrom(path);
            }
            return null;
        };

        DumpType(bda, "BDArmory.Control.MissileFire", true);
        DumpType(bda, "BDArmory.Targeting.TargetInfo", true);
        DumpType(lmp, "LmpClient.Systems.ModApi.ModApiSystem", true);
    }

    private static void DumpType(string assemblyPath, string typeName, bool showAll)
    {
        Console.WriteLine("=== " + typeName + " ===");
        try
        {
            var assembly = Assembly.LoadFrom(assemblyPath);
            var type = assembly.GetType(typeName, false);
            if (type == null)
            {
                Console.WriteLine("TYPE NOT FOUND");
                return;
            }

            Console.WriteLine("BASE " + type.BaseType);
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy))
            {
                Console.WriteLine("FIELD " + field.FieldType.Name + " " + field.Name);
            }

            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy))
            {
                Console.WriteLine("PROP " + property.PropertyType.Name + " " + property.Name);
            }

            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy)
                .Where(m => m.Name == "SendModMessage" || m.Name == "GetShortName"))
            {
                Console.WriteLine("METHOD " + method);
            }
        }
        catch (Exception e)
        {
            Console.WriteLine("ERROR " + e.GetType().Name + ": " + e.Message);
        }
    }
}
