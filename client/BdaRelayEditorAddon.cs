using System;
using System.Collections.Generic;
using UnityEngine;

namespace BdaRelay
{
    /// <summary>
    /// KSP 编辑器插件：把 VAB/SPH 里当前飞船的部件、质量、造价、
    /// 武器摘要发给服务端，让 AI 能“看见”玩家在造什么。
    /// </summary>
    [KSPAddon(KSPAddon.Startup.EditorAny, false)]
    public class BdaRelayEditorAddon : MonoBehaviour
    {
        private const float SendIntervalSeconds = 2f;

        private float _nextSendTime;
        private bool _loggedOk;
        private bool _loggedFail;

        private void Update()
        {
            if (!HighLogic.LoadedSceneIsEditor) return;
            if (Time.realtimeSinceStartup < _nextSendTime) return;

            _nextSendTime = Time.realtimeSinceStartup + SendIntervalSeconds;
            SendEditorState();
        }

        private void SendEditorState()
        {
            try
            {
                var editor = EditorLogic.fetch;
                if (editor == null) return;

                var ship = editor.ship;
                if (ship == null || ship.parts == null || ship.parts.Count == 0) return;

                var facility = ship.shipFacility.ToString();
                var craftName = string.IsNullOrEmpty(ship.shipName) ? "Untitled" : ship.shipName;
                var partCount = ship.parts.Count;
                var mass = ship.GetTotalMass();

                float dryCost;
                float fuelCost;
                var cost = ship.GetShipCosts(out dryCost, out fuelCost);
                if (cost <= 0) cost = dryCost + fuelCost;

                var crew = 0;
                var topParts = BuildTopParts(ship.parts);
                foreach (var part in ship.parts)
                {
                    if (part != null && part.protoModuleCrew != null)
                        crew += part.protoModuleCrew.Count;
                }

                var weapons = BdaReflection.GetWeaponsFromParts(ship.parts);
                var data = EditorProtocol.State(
                    facility, craftName, partCount, mass, cost, crew, weapons, topParts);

                var sent = LmpBridge.Send(EditorProtocol.ModName, data);
                if (sent && !_loggedOk)
                {
                    _loggedOk = true;
                    Debug.Log("[BdaRelay] 已开始发送 VAB/SPH 编辑器数据");
                }
                else if (!sent && !_loggedFail)
                {
                    _loggedFail = true;
                    Debug.LogWarning("[BdaRelay] 未找到 LMP 连接，VAB/SPH 数据暂未发送");
                }
            }
            catch (Exception)
            {
                // 编辑器插件不能让 KSP 崩
            }
        }

        private static string BuildTopParts(List<Part> parts)
        {
            var counts = new Dictionary<string, int>();

            foreach (var part in parts)
            {
                if (part == null) continue;
                var name = part.partInfo == null ? part.name : part.partInfo.name;
                if (string.IsNullOrEmpty(name)) continue;
                if (counts.ContainsKey(name)) counts[name]++;
                else counts[name] = 1;
            }

            var list = new List<KeyValuePair<string, int>>(counts);
            list.Sort(delegate(KeyValuePair<string, int> a, KeyValuePair<string, int> b)
            {
                return b.Value.CompareTo(a.Value);
            });

            var top = new List<string>();
            for (var i = 0; i < list.Count && i < 8; i++)
                top.Add(list[i].Key + "x" + list[i].Value);

            return string.Join(", ", top.ToArray());
        }
    }
}
