using System;
using System.Linq;
using System.Reflection;

public static class ReflectServer
{
    public static void Main(string[] args)
    {
        var path = args.Length > 0 ? args[0] : @"C:\LMPServer\Server.dll";
        var assembly = Assembly.LoadFrom(path);
        foreach (var name in args.Skip(1))
        {
            var type = assembly.GetType(name);
            if (type == null)
            {
                Console.WriteLine("MISSING " + name);
                continue;
            }
            Console.WriteLine("=== " + type.FullName + " ===");
            foreach (var p in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
                Console.WriteLine("PROP " + p.PropertyType.Name + " " + p.Name);
            foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
                Console.WriteLine("FIELD " + f.FieldType.Name + " " + f.Name);
        }
    }
}
