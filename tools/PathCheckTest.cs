using System;
using System.IO;
using System.Reflection;

internal static class PathCheckTest
{
    private static void Main(string[] args)
    {
        var managed = args[0];
        var dll = args[1];

        AppDomain.CurrentDomain.AssemblyResolve += (sender, eventArgs) =>
        {
            var name = new AssemblyName(eventArgs.Name).Name + ".dll";
            var path = Path.Combine(managed, name);
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        };

        var assembly = Assembly.LoadFrom(dll);
        var type = assembly.GetType("BdaRelay.BdaRelayInstallCheck", true);
        var method = type.GetMethod("IsCorrectInstall", BindingFlags.NonPublic | BindingFlags.Static);
        var parameters = new object[] { null, null };
        var ok = (bool)method.Invoke(null, parameters);
        Console.WriteLine((ok ? "CORRECT" : "WRONG") + "|" + parameters[0] + "|" + parameters[1]);
    }
}
