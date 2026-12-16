using System;
using System.Linq;
using System.Reflection;
public static class ReflectServer {
 public static void Main(string[] args) {
  var a=Assembly.LoadFrom(args[0]);
  foreach(var t in a.GetTypes().Where(t=>t.Namespace==args[1]).OrderBy(t=>t.Name)) Console.WriteLine(t.Name);
 }
}
