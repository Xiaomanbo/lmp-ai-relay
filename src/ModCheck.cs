using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace LmpAiRelay
{
    public sealed class ModManifest
    {
        public int Version { get; set; }
        public List<string> Mods { get; set; } = new List<string>();
        public Dictionary<string, string> Dlls { get; set; } = new Dictionary<string, string>();
    }

    public sealed class ModManifestDiff
    {
        public List<string> MissingMods { get; set; } = new List<string>();
        public List<string> ExtraMods { get; set; } = new List<string>();
        public List<string> MissingDlls { get; set; } = new List<string>();
        public List<string> ExtraDlls { get; set; } = new List<string>();
        public List<string> ChangedDlls { get; set; } = new List<string>();
    }

    public static class ModManifestComparer
    {
        public static bool Compare(ModManifest server, ModManifest client, out string message)
        {
            ModManifestDiff diff;
            return Compare(server, client, out message, out diff);
        }

        public static bool Compare(ModManifest server, ModManifest client, out string message, out ModManifestDiff diff)
        {
            var problems = new List<string>();
            diff = new ModManifestDiff();

            if (server == null || client == null)
            {
                message = "服务端或客户端的模组清单为空";
                return false;
            }

            var serverMods = new HashSet<string>(server.Mods ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            var clientMods = new HashSet<string>(client.Mods ?? new List<string>(), StringComparer.OrdinalIgnoreCase);

            var missingMods = serverMods.Except(clientMods).OrderBy(x => x).ToList();
            var extraMods = clientMods.Except(serverMods).OrderBy(x => x).ToList();
            diff.MissingMods = missingMods;
            diff.ExtraMods = extraMods;
            if (missingMods.Count > 0) problems.Add("缺少模组: " + Format(missingMods));
            if (extraMods.Count > 0) problems.Add("多出模组: " + Format(extraMods));

            var serverDlls = new Dictionary<string, string>(
                server.Dlls ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);
            var clientDlls = new Dictionary<string, string>(
                client.Dlls ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);
            var missingDlls = new List<string>();
            var extraDlls = new List<string>();
            var changedDlls = new List<string>();

            foreach (var pair in serverDlls)
            {
                string hash;
                if (!clientDlls.TryGetValue(pair.Key, out hash))
                {
                    missingDlls.Add(pair.Key);
                }
                else if (!string.Equals(pair.Value, hash, StringComparison.OrdinalIgnoreCase))
                {
                    changedDlls.Add(pair.Key);
                }
            }

            foreach (var path in clientDlls.Keys)
            {
                if (!serverDlls.ContainsKey(path)) extraDlls.Add(path);
            }

            diff.MissingDlls = missingDlls;
            diff.ExtraDlls = extraDlls;
            diff.ChangedDlls = changedDlls;

            if (missingDlls.Count > 0) problems.Add("缺少 DLL: " + Format(missingDlls));
            if (extraDlls.Count > 0) problems.Add("多出 DLL: " + Format(extraDlls));
            if (changedDlls.Count > 0) problems.Add("DLL 被修改: " + Format(changedDlls));

            if (problems.Count == 0)
            {
                message = "模组列表校验通过";
                return true;
            }

            message = "模组列表不一致：\n" + string.Join("\n", problems.ToArray());
            return false;
        }

        private static string Format(List<string> items)
        {
            var shown = items.Take(8).ToList();
            var text = string.Join(", ", shown.ToArray());
            if (items.Count > shown.Count) text += " … (+" + (items.Count - shown.Count) + ")";
            return text;
        }
    }
}
