using System;
using System.Collections.Generic;
using System.Reflection;

namespace BdaRelay
{
    /// <summary>
    /// 对 BDArmory 做纯反射访问，避免编译期绑定具体 BDA 版本：
    /// 兼容 BDA+ / BDA MP 1.13.x 的 MissileFire、ModuleWeapon、MissileLauncher、HitpointTracker。
    /// </summary>
    internal static class BdaReflection
    {
        private const BindingFlags Flags = BindingFlags.Public | BindingFlags.Instance;

        public static object FindMissileFire(Vessel vessel)
        {
            if (vessel == null || vessel.parts == null) return null;

            foreach (var part in vessel.parts)
            {
                if (part == null || part.Modules == null) continue;
                foreach (PartModule module in part.Modules)
                {
                    if (module == null) continue;
                    var type = module.GetType();
                    if (type.Name == "MissileFire" || type.FullName == "BDArmory.Control.MissileFire")
                        return module;
                }
            }

            return null;
        }

        public static bool IsAsteroid(Vessel vessel)
        {
            if (vessel == null) return false;
            var type = vessel.vesselType.ToString();
            return string.Equals(type, "Asteroid", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(type, "Comet", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsBdaVessel(Vessel vessel)
        {
            if (vessel == null || vessel.parts == null) return false;

            foreach (var part in vessel.parts)
            {
                if (part == null || part.Modules == null) continue;
                foreach (PartModule module in part.Modules)
                {
                    if (module == null) continue;
                    var name = module.GetType().Name;
                    if (name == "MissileFire" || name == "ModuleWeapon" || name == "MissileLauncher" ||
                        name == "HitpointTracker" || name == "BDAdjustableRail")
                        return true;
                }
            }

            return false;
        }

        public static object Get(object target, string name)
        {
            if (target == null || string.IsNullOrEmpty(name)) return null;

            try
            {
                var type = target.GetType();
                var property = type.GetProperty(name, Flags);
                if (property != null && property.CanRead) return property.GetValue(target, null);

                var field = type.GetField(name, Flags);
                if (field != null) return field.GetValue(target);
            }
            catch
            {
                // 版本差异时静默降级
            }

            return null;
        }

        public static Vessel GetTargetVessel(object missileFire)
        {
            var targetInfo = Get(missileFire, "currentTarget");
            if (targetInfo == null) return null;

            var vessel = Get(targetInfo, "Vessel") as Vessel;
            if (vessel != null) return vessel;

            vessel = Get(targetInfo, "vessel") as Vessel;
            if (vessel != null) return vessel;

            var part = Get(targetInfo, "Part") as Part;
            return part == null ? null : part.vessel;
        }

        public static string GetTargetName(object missileFire)
        {
            var target = GetTargetVessel(missileFire);
            return target == null ? "" : target.vesselName;
        }

        public static Vessel GetThreatVessel(object missileFire)
        {
            var vessel = Get(missileFire, "incomingThreatVessel") as Vessel;
            if (vessel != null) return vessel;

            vessel = Get(missileFire, "priorGunThreatVessel") as Vessel;
            return vessel;
        }

        public static bool GetBool(object target, string name)
        {
            var value = Get(target, name);
            if (value is bool) return (bool)value;
            return false;
        }

        public static float GetFloat(object target, string name)
        {
            var value = Get(target, name);
            if (value is float) return (float)value;
            if (value is double) return (float)(double)value;
            if (value is int) return (int)value;
            return 0f;
        }

        public static string GetString(object target, string name)
        {
            var value = Get(target, name);
            return value == null ? "" : value.ToString();
        }

        public static string GetTeam(object missileFire)
        {
            var value = Get(missileFire, "team");
            if (value == null) value = Get(missileFire, "Team");
            return value == null ? "" : value.ToString();
        }

        public static string GetWeapons(object missileFire, Vessel vessel)
        {
            var counts = new Dictionary<string, int>();

            var array = Get(missileFire, "weaponArray") as Array;
            if (array != null)
            {
                foreach (var item in array)
                {
                    var name = InvokeShortName(item);
                    if (string.IsNullOrEmpty(name)) continue;
                    if (counts.ContainsKey(name)) counts[name]++;
                    else counts[name] = 1;
                }
            }

            if (counts.Count == 0 && vessel != null)
                return GetWeaponsFromParts(vessel.parts);

            var parts = new List<string>();
            foreach (var pair in counts)
                parts.Add(pair.Key + "x" + pair.Value);

            return string.Join(", ", parts.ToArray());
        }

        public static string GetWeaponsFromParts(IEnumerable<Part> parts)
        {
            var counts = new Dictionary<string, int>();
            if (parts == null) return "";

            foreach (var part in parts)
            {
                if (part == null || part.Modules == null) continue;
                foreach (PartModule module in part.Modules)
                {
                    if (module == null) continue;
                    var moduleName = module.GetType().Name;
                    if (moduleName != "ModuleWeapon" && moduleName != "MissileLauncher" &&
                        moduleName != "MissileFire")
                        continue;

                    if (counts.ContainsKey(moduleName)) counts[moduleName]++;
                    else counts[moduleName] = 1;
                }
            }

            var result = new List<string>();
            foreach (var pair in counts)
                result.Add(pair.Key + "x" + pair.Value);

            return string.Join(", ", result.ToArray());
        }

        public static string GetSelectedWeaponName(object missileFire)
        {
            var selected = Get(missileFire, "selectedWeapon");
            return InvokeShortName(selected);
        }

        public static string GetCrew(Vessel vessel)
        {
            if (vessel == null) return "";

            var names = new List<string>();
            try
            {
                foreach (var crew in vessel.GetVesselCrew())
                {
                    if (crew != null && !string.IsNullOrEmpty(crew.name)) names.Add(crew.name);
                }
            }
            catch
            {
                // 忽略无 crew 的情况
            }

            return string.Join(", ", names.ToArray());
        }

        private static string InvokeShortName(object weapon)
        {
            if (weapon == null) return "";

            try
            {
                var method = weapon.GetType().GetMethod("GetShortName", Type.EmptyTypes);
                if (method != null)
                {
                    var value = method.Invoke(weapon, null);
                    return value == null ? "" : value.ToString();
                }

                var value2 = Get(weapon, "ShortName");
                return value2 == null ? "" : value2.ToString();
            }
            catch
            {
                return "";
            }
        }
    }
}
