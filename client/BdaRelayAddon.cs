using System;
using System.Collections.Generic;
using UnityEngine;

namespace BdaRelay
{
    /// <summary>
    /// KSP 客户端插件：把本地 BDA 战斗数据通过 LMP 的 ModApi 通道发给服务端。
    /// 安装位置：GameData/BdaRelay/BdaRelay.dll
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class BdaRelayAddon : MonoBehaviour
    {
        private const float StateIntervalSeconds = 2f;
        private const float PartEventIntervalSeconds = 0.5f;

        private readonly Dictionary<Guid, float> _lastPartEvent = new Dictionary<Guid, float>();
        private readonly HashSet<Guid> _knownBdaVessels = new HashSet<Guid>();

        private float _nextStateTime;
        private bool _subscribed;
        private bool _loggedSendOk;
        private bool _loggedSendFail;

        private void Start()
        {
            Subscribe();
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (_subscribed) return;

            try
            {
                GameEvents.onPartDie.Add(OnPartDie);
                GameEvents.onVesselDestroy.Add(OnVesselDestroy);
                _subscribed = true;
            }
            catch (Exception)
            {
                // BDA/LMP 未就绪时静默
            }
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;

            try
            {
                GameEvents.onPartDie.Remove(OnPartDie);
                GameEvents.onVesselDestroy.Remove(OnVesselDestroy);
            }
            catch (Exception)
            {
                // ignored
            }

            _subscribed = false;
        }

        private void Update()
        {
            if (!HighLogic.LoadedSceneIsFlight) return;
            if (Time.realtimeSinceStartup < _nextStateTime) return;

            _nextStateTime = Time.realtimeSinceStartup + StateIntervalSeconds;
            SendOperatorState();
        }

        private void SendOperatorState()
        {
            try
            {
                var vessel = FlightGlobals.ActiveVessel;
                if (vessel == null) return;

                var missileFire = BdaReflection.FindMissileFire(vessel);
                if (missileFire == null) return;

                _knownBdaVessels.Add(vessel.id);

                var target = BdaReflection.GetTargetVessel(missileFire);
                var underAttack = BdaReflection.GetBool(missileFire, "underAttack") ||
                                  BdaReflection.GetBool(missileFire, "underFire");
                var firing = BdaReflection.GetBool(missileFire, "recentlyFiring") ||
                             BdaReflection.GetBool(missileFire, "guardFiringMissile");

                var data = BdaProtocol.OperatorState(
                    vessel.id,
                    vessel.vesselName,
                    "", // 服务端用发送消息的 LMP 客户端 PlayerName 填充
                    BdaReflection.GetCrew(vessel),
                    BdaReflection.GetTeam(missileFire),
                    target == null ? Guid.Empty : target.id,
                    target == null ? "" : target.vesselName,
                    underAttack,
                    firing,
                    BdaReflection.GetFloat(missileFire, "currentHP"),
                    BdaReflection.GetFloat(missileFire, "totalHP"),
                    vessel.parts == null ? 0 : vessel.parts.Count,
                    BdaReflection.GetWeapons(missileFire, vessel));

                var sent = LmpBridge.Send(BdaProtocol.ModName, data);
                if (sent && !_loggedSendOk)
                {
                    _loggedSendOk = true;
                    Debug.Log("[BdaRelay] 已连接到 LMP，开始发送 BDACombat 数据");
                }
                else if (!sent && !_loggedSendFail)
                {
                    _loggedSendFail = true;
                    Debug.LogWarning("[BdaRelay] 未找到 LMP 连接，BDACombat 数据暂未发送");
                }
            }
            catch (Exception)
            {
                // 客户端插件绝不能让 KSP 崩
            }
        }

        private void OnPartDie(Part part)
        {
            try
            {
                if (part == null || part.vessel == null) return;

                var vessel = part.vessel;

                float last;
                if (_lastPartEvent.TryGetValue(vessel.id, out last) &&
                    Time.realtimeSinceStartup - last < PartEventIntervalSeconds)
                    return;
                _lastPartEvent[vessel.id] = Time.realtimeSinceStartup;

                if (!BdaReflection.IsBdaVessel(vessel)) return;
                _knownBdaVessels.Add(vessel.id);

                var missileFire = BdaReflection.FindMissileFire(vessel);
                var attacker = BdaReflection.GetThreatVessel(missileFire);
                var partName = part.partInfo == null ? part.name : part.partInfo.name;

                var data = BdaProtocol.PartDestroyed(
                    vessel.id,
                    vessel.vesselName,
                    attacker == null ? Guid.Empty : attacker.id,
                    partName,
                    BdaReflection.GetSelectedWeaponName(missileFire));

                LmpBridge.Send(BdaProtocol.ModName, data);
            }
            catch (Exception)
            {
                // ignored
            }
        }

        private void OnVesselDestroy(Vessel vessel)
        {
            try
            {
                if (vessel == null) return;
                if (!_knownBdaVessels.Contains(vessel.id) && !BdaReflection.IsBdaVessel(vessel) &&
                    !BdaReflection.IsAsteroid(vessel)) return;

                var missileFire = BdaReflection.FindMissileFire(vessel);
                var attacker = BdaReflection.GetThreatVessel(missileFire);

                var data = BdaProtocol.VesselDestroyed(
                    vessel.id,
                    vessel.vesselName,
                    attacker == null ? Guid.Empty : attacker.id,
                    "Destroyed",
                    BdaReflection.GetSelectedWeaponName(missileFire));

                LmpBridge.Send(BdaProtocol.ModName, data);
                _lastPartEvent.Remove(vessel.id);
                _knownBdaVessels.Remove(vessel.id);
            }
            catch (Exception)
            {
                // ignored
            }
        }
    }
}
