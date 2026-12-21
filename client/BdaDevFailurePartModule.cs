using System;
using UnityEngine;

namespace BdaRelay
{
    /// <summary>
    /// Dev 测试用：挂到部件上的右键菜单模块，点击后立刻触发该部件故障。
    /// 只有 BdaRelay.cfg 的 devTest=true 时才会被注入和显示。
    /// </summary>
    public class BdaDevFailurePartModule : PartModule
    {
        [KSPEvent(guiActive = true, guiActiveEditor = false, guiName = "立即故障", active = true)]
        public void ForceFailureNow()
        {
            if (!BdaDevConfig.DevTest) return;
            MechanicalFailureSystem.ForceFailure(part);
        }
    }

    /// <summary>
    /// 在飞行场景中给活动飞船的每个部件补上 Dev 右键故障按钮。
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class BdaDevFailureMenuInjector : MonoBehaviour
    {
        private float _nextScan;

        private void Start()
        {
            BdaDevConfig.Reload();
        }

        private void Update()
        {
            if (!BdaDevConfig.DevTest) return;
            if (Time.realtimeSinceStartup < _nextScan) return;
            _nextScan = Time.realtimeSinceStartup + 2f;

            try
            {
                var vessel = FlightGlobals.ActiveVessel;
                if (vessel == null || vessel.parts == null) return;

                for (var i = 0; i < vessel.parts.Count; i++)
                {
                    var part = vessel.parts[i];
                    if (part == null || part.gameObject == null) continue;
                    if (part.GetComponent<BdaDevFailurePartModule>() != null) continue;
                    part.AddModule(typeof(BdaDevFailurePartModule).Name, true);
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
