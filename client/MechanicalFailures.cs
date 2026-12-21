using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using LmpClient.Events;
using LmpClient.Network;
using LmpClient.Systems.ModApi;
using LmpCommon.Message.Data;
using UnityEngine;

namespace BdaRelay
{
    /// <summary>
    /// 客户端机械故障系统。每个部件都可能随机故障，故障概率随本机 BDA 飞船生命值降低而升高。
    /// 故障是本机效果，不经过服务器同步。
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class MechanicalFailureSystem : MonoBehaviour
    {
        private const float CheckIntervalSeconds = 2f;
        private const float BaseRiskPerPart = 0.00008f;
        private const float DamagedRiskPerPart = 0.0020f;
        private const float NotificationSeconds = 8f;
        private const string Channel = "MechanicalFailure";

        public static bool FastFailureEnabled;

        private sealed class FailureNotification
        {
            public string Text;
            public float ExpiresAt;
        }

        private readonly List<FailureNotification> _notifications = new List<FailureNotification>();
        private readonly HashSet<string> _seenEvents = new HashSet<string>();
        private float _nextCheck;
        private float _nextFastFailure;
        private GUIStyle _notificationStyle;

        private void Start()
        {
            try
            {
                ModApiEvent.onModMessageReceived.Add(OnModMessageReceived);
            }
            catch
            {
            }

            BdaDevConfig.Reload();
            FastFailureEnabled = BdaDevConfig.DevFailure;
        }

        private void OnDestroy()
        {
            try
            {
                ModApiEvent.onModMessageReceived.Remove(OnModMessageReceived);
            }
            catch
            {
            }
        }

        private void Update()
        {
            try
            {
                if (!HighLogic.LoadedSceneIsFlight) return;
                PruneNotifications();
                if (Time.realtimeSinceStartup < _nextCheck) return;
                _nextCheck = Time.realtimeSinceStartup + CheckIntervalSeconds;

                var vessel = FlightGlobals.ActiveVessel;
                if (vessel == null || vessel.parts == null) return;

                var missileFire = BdaReflection.FindMissileFire(vessel);
                var currentHp = BdaReflection.GetFloat(missileFire, "currentHP");
                var totalHp = BdaReflection.GetFloat(missileFire, "totalHP");
                var hasBdaHealth = missileFire != null && totalHp > 0.1f && currentHp >= 0f;

                var healthRatio = hasBdaHealth ? Mathf.Clamp01(currentHp / totalHp) : 1f;
                var damage = 1f - healthRatio;
                var risk = hasBdaHealth
                    ? BaseRiskPerPart + DamagedRiskPerPart * damage * damage
                    : BaseRiskPerPart * 0.35f;

                var forceFast = FastFailureEnabled && Time.realtimeSinceStartup >= _nextFastFailure;
                for (var i = 0; i < vessel.parts.Count; i++)
                {
                    var part = vessel.parts[i];
                    if (part == null || part.gameObject == null) continue;
                    if (part.GetComponent<MechanicalFailure>() != null) continue;
                    if (!forceFast && UnityEngine.Random.value >= risk) continue;

                    var kind = ChooseFailure(part);
                    var failure = part.gameObject.AddComponent<MechanicalFailure>();
                    failure.Initialize(part, kind);
                    Notify(part, kind, currentHp, totalHp, hasBdaHealth);
                    SendFailure(part, kind, currentHp, totalHp);
                    if (forceFast) _nextFastFailure = Time.realtimeSinceStartup + 5f;
                    break;
                }
            }
            catch (Exception)
            {
                // 客户端故障系统不能影响正常飞行
            }
        }

        private static FailureKind ChooseFailure(Part part)
        {
            if (HasModule(part, "ModuleEngines") || HasModule(part, "ModuleEnginesFX"))
                return FailureKind.EngineFire;

            if (HasModule(part, "ModuleWheelBrakes"))
                return FailureKind.BrakeFailure;

            if (HasModule(part, "ModuleControlSurface"))
                return FailureKind.HydraulicFailure;

            if (HasModule(part, "ModuleParachute"))
                return FailureKind.ParachuteFailure;

            if (HasModule(part, "ModuleDeployableSolarPanel"))
                return FailureKind.SolarFailure;

            if (HasModule(part, "ModuleCommand") || HasModule(part, "ModuleProbe"))
                return FailureKind.BatteryFailure;

            if (HasModule(part, "ModuleReactionWheel"))
                return FailureKind.ReactionWheelFailure;

            if (part.Resources != null && part.Resources.Count > 0)
                return FailureKind.FuelLeak;

            return FailureKind.StructuralFailure;
        }

        private static bool HasModule(Part part, string moduleName)
        {
            if (part == null || part.Modules == null) return false;
            for (var i = 0; i < part.Modules.Count; i++)
            {
                var module = part.Modules[i];
                if (module != null && module.GetType().Name == moduleName) return true;
            }
            return false;
        }

        private static void Notify(Part part, FailureKind kind, float currentHp, float totalHp,
            bool hasBdaHealth)
        {
            var name = part.partInfo == null ? part.name : part.partInfo.title;
            var text = FailureText(kind) + ": " + name;
            if (hasBdaHealth) text += "  (BDA HP " + Mathf.RoundToInt(currentHp) + "/" + Mathf.RoundToInt(totalHp) + ")";
            Debug.Log("[BdaRelay] 机械故障: " + text);
        }

        public static bool ForceFailure(Part part)
        {
            try
            {
                if (part == null || part.gameObject == null) return false;
                if (part.GetComponent<MechanicalFailure>() != null) return false;

                var vessel = part.vessel;
                if (vessel == null) return false;

                var missileFire = BdaReflection.FindMissileFire(vessel);
                var currentHp = BdaReflection.GetFloat(missileFire, "currentHP");
                var totalHp = BdaReflection.GetFloat(missileFire, "totalHP");
                var hasBdaHealth = missileFire != null && totalHp > 0.1f && currentHp >= 0f;

                var kind = ChooseFailure(part);
                var failure = part.gameObject.AddComponent<MechanicalFailure>();
                failure.Initialize(part, kind);
                Notify(part, kind, currentHp, totalHp, hasBdaHealth);
                SendFailure(part, kind, currentHp, totalHp);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool ForceRandomFailure()
        {
            try
            {
                var vessel = FlightGlobals.ActiveVessel;
                if (vessel == null || vessel.parts == null) return false;

                var candidates = new List<Part>();
                for (var i = 0; i < vessel.parts.Count; i++)
                {
                    var part = vessel.parts[i];
                    if (part != null && part.gameObject != null && part.GetComponent<MechanicalFailure>() == null)
                        candidates.Add(part);
                }

                if (candidates.Count == 0) return false;
                return ForceFailure(candidates[UnityEngine.Random.Range(0, candidates.Count)]);
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static void FailAllParts()
        {
            try
            {
                var vessel = FlightGlobals.ActiveVessel;
                if (vessel == null || vessel.parts == null) return;

                var parts = new List<Part>(vessel.parts);
                for (var i = 0; i < parts.Count; i++) ForceFailure(parts[i]);
            }
            catch (Exception)
            {
            }
        }

        public static void ClearFailures()
        {
            try
            {
                var vessel = FlightGlobals.ActiveVessel;
                if (vessel == null || vessel.parts == null) return;

                for (var i = 0; i < vessel.parts.Count; i++)
                {
                    var part = vessel.parts[i];
                    if (part == null) continue;
                    var failure = part.GetComponent<MechanicalFailure>();
                    if (failure != null) Destroy(failure);
                }
            }
            catch (Exception)
            {
            }
        }

        public static void RefillResources()
        {
            try
            {
                var vessel = FlightGlobals.ActiveVessel;
                if (vessel == null || vessel.parts == null) return;

                for (var i = 0; i < vessel.parts.Count; i++)
                {
                    var part = vessel.parts[i];
                    if (part == null || part.Resources == null) continue;
                    for (var j = 0; j < part.Resources.Count; j++)
                    {
                        var resource = part.Resources[j];
                        if (resource != null) resource.amount = resource.maxAmount;
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        private static void SendFailure(Part part, FailureKind kind, float currentHp, float totalHp)
        {
            try
            {
                var vessel = part == null ? null : part.vessel;
                if (vessel == null) return;

                var partName = part == null
                    ? ""
                    : (part.partInfo == null ? part.name : part.partInfo.title);

                using (var stream = new MemoryStream())
                using (var writer = new BinaryWriter(stream))
                {
                    writer.Write((byte)1);
                    writer.Write(Guid.NewGuid().ToString("N"));
                    writer.Write(vessel.vesselName ?? "");
                    writer.Write(partName ?? "");
                    writer.Write((byte)kind);
                    writer.Write(currentHp);
                    writer.Write(totalHp);
                    writer.Flush();

                    var payload = stream.ToArray();
                    var msgData = NetworkMain.CliMsgFactory.CreateNewMessageData<ModMsgData>();
                    msgData.ModName = Channel;
                    msgData.Relay = false;
                    msgData.Reliable = true;
                    msgData.Data = payload;
                    msgData.NumBytes = payload.Length;
                    ModApiSystem.Singleton.MessageSender.SendMessage(msgData);
                }
            }
            catch
            {
                // 未连接时只保留本地故障效果
            }
        }

        private void OnModMessageReceived(string modName, byte[] data)
        {
            if (modName != Channel || data == null || data.Length < 2) return;

            try
            {
                using (var stream = new MemoryStream(data))
                using (var reader = new BinaryReader(stream))
                {
                    var version = reader.ReadByte();
                    if (version != 1) return;

                    var eventId = reader.ReadString();
                    var text = reader.ReadString();
                    AddNotification(eventId, text);
                }
            }
            catch
            {
            }
        }

        private void AddNotification(string eventId, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;

            if (!string.IsNullOrWhiteSpace(eventId))
            {
                if (_seenEvents.Contains(eventId)) return;
                _seenEvents.Add(eventId);
                if (_seenEvents.Count > 200) _seenEvents.Clear();
            }

            _notifications.Add(new FailureNotification
            {
                Text = text,
                ExpiresAt = Time.realtimeSinceStartup + NotificationSeconds
            });
            while (_notifications.Count > 5) _notifications.RemoveAt(0);
        }

        private void PruneNotifications()
        {
            for (var i = _notifications.Count - 1; i >= 0; i--)
            {
                if (Time.realtimeSinceStartup >= _notifications[i].ExpiresAt)
                    _notifications.RemoveAt(i);
            }
        }

        private void OnGUI()
        {
            if (_notifications == null || _notifications.Count == 0) return;

            GUI.depth = -10000;
            if (_notificationStyle == null)
            {
                _notificationStyle = new GUIStyle(GUI.skin.label);
                _notificationStyle.alignment = TextAnchor.MiddleLeft;
                _notificationStyle.wordWrap = false;
                _notificationStyle.fontSize = Mathf.Clamp(Screen.height / 48, 14, 22);
                _notificationStyle.normal.textColor = new Color(1f, 0.93f, 0.2f);
                _notificationStyle.padding = new RectOffset(10, 10, 4, 4);
            }

            var width = Mathf.Min(Screen.width * 0.58f, 700f);
            var height = 44f;
            var gap = 6f;
            var x = 18f;
            var baseY = Screen.height - 18f - height;

            for (var i = 0; i < _notifications.Count && i < 5; i++)
            {
                var item = _notifications[_notifications.Count - 1 - i];
                var y = baseY - i * (height + gap);
                var outer = new Rect(x, y, width, height);
                var inner = new Rect(x + 3f, y + 3f, width - 6f, height - 6f);

                GUI.color = new Color(1f, 0.55f, 0f, 1f);
                GUI.DrawTexture(outer, Texture2D.whiteTexture);
                GUI.color = new Color(0.04f, 0.16f, 0.62f, 0.96f);
                GUI.DrawTexture(inner, Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(inner, item.Text, _notificationStyle);
            }

            GUI.color = Color.white;
        }

        private static string FailureText(FailureKind kind)
        {
            switch (kind)
            {
                case FailureKind.EngineFire: return "引擎着火";
                case FailureKind.FuelLeak: return "燃料泄漏";
                case FailureKind.HydraulicFailure: return "液压失效";
                case FailureKind.BrakeFailure: return "刹车失灵";
                case FailureKind.BatteryFailure: return "电源故障";
                case FailureKind.ParachuteFailure: return "降落伞失效";
                case FailureKind.SolarFailure: return "太阳能板失效";
                case FailureKind.ReactionWheelFailure: return "反作用轮失效";
                case FailureKind.StructuralFailure: return "结构损伤";
                default: return "机械故障";
            }
        }

        private static void SetMember(object target, string name, object value)
        {
            if (target == null) return;
            try
            {
                var type = target.GetType();
                var field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (field != null)
                {
                    field.SetValue(target, ConvertValue(field.FieldType, value));
                    return;
                }

                var property = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (property != null && property.CanWrite)
                    property.SetValue(target, ConvertValue(property.PropertyType, value), null);
            }
            catch
            {
            }
        }

        private static object ConvertValue(Type targetType, object value)
        {
            if (value == null) return null;
            if (targetType.IsInstanceOfType(value)) return value;
            if (targetType.IsEnum) return Enum.ToObject(targetType, value);
            return Convert.ChangeType(value, targetType);
        }

        private static void SetModuleMember(Part part, string moduleName, string member, object value)
        {
            if (part == null || part.Modules == null) return;
            for (var i = 0; i < part.Modules.Count; i++)
            {
                var module = part.Modules[i];
                if (module != null && module.GetType().Name == moduleName)
                    SetMember(module, member, value);
            }
        }

        private static void DisableControlSurface(Part part)
        {
            SetModuleMember(part, "ModuleControlSurface", "authorityLimiter", 0f);
            SetModuleMember(part, "ModuleControlSurface", "maxAuthority", 0f);
            SetModuleMember(part, "ModuleControlSurface", "deploy", false);
        }

        private static void DisableBrake(Part part)
        {
            SetModuleMember(part, "ModuleWheelBrakes", "maxBrakeTorque", 0f);
            SetModuleMember(part, "ModuleWheelBrakes", "brakeInput", 0f);
            SetModuleMember(part, "ModuleWheelBrakes", "brakeTweakable", 0f);
        }

        private static void DisableReactionWheel(Part part)
        {
            SetModuleMember(part, "ModuleReactionWheel", "authorityLimiter", 0f);
            SetModuleMember(part, "ModuleReactionWheel", "operational", false);
        }

        private static void DisableParachute(Part part)
        {
            SetModuleMember(part, "ModuleParachute", "stagingEnabled", false);
            SetModuleMember(part, "ModuleParachute", "deploymentState", 0);
        }

        private static void DisableSolar(Part part)
        {
            SetModuleMember(part, "ModuleDeployableSolarPanel", "deployState", 0);
            SetModuleMember(part, "ModuleDeployableSolarPanel", "stagingEnabled", false);
        }

        private static void DamagePart(Part part)
        {
            try
            {
                SetMember(part, "crashTolerance", part.crashTolerance * 0.5f);
            }
            catch
            {
            }
        }

        public static void DrainFuel(Part part, float deltaTime)
        {
            if (part == null || part.Resources == null) return;
            for (var i = 0; i < part.Resources.Count; i++)
            {
                var resource = part.Resources[i];
                if (resource == null || resource.amount <= 0f) continue;

                var name = resource.resourceName;
                var isFuel = name == "LiquidFuel" || name == "Oxidizer" || name == "MonoPropellant" ||
                             name == "SolidFuel" || name == "XenonGas";
                if (!isFuel) continue;

                resource.amount = Math.Max(0.0, resource.amount - deltaTime * 0.7);
            }
        }

        private static void DrainElectricCharge(Part part)
        {
            if (part == null || part.Resources == null) return;
            for (var i = 0; i < part.Resources.Count; i++)
            {
                var resource = part.Resources[i];
                if (resource == null || resource.resourceName != "ElectricCharge") continue;
                resource.amount = Math.Max(0.0, resource.amount * 0.2);
            }
        }
    }

    public enum FailureKind
    {
        EngineFire,
        FuelLeak,
        HydraulicFailure,
        BrakeFailure,
        BatteryFailure,
        ParachuteFailure,
        SolarFailure,
        ReactionWheelFailure,
        StructuralFailure
    }

    /// <summary>挂在故障部件上，负责后续效果和视觉表现。</summary>
    public class MechanicalFailure : MonoBehaviour
    {
        private Part _part;
        private FailureKind _kind;
        private Light _light;
        private GameObject _effect;
        private float _baseIntensity = 1.8f;

        public void Initialize(Part part, FailureKind kind)
        {
            _part = part;
            _kind = kind;

            try
            {
                switch (kind)
                {
                    case FailureKind.EngineFire:
                        SetModuleMember(part, "ModuleEngines", "thrustPercentage", 0f);
                        SetModuleMember(part, "ModuleEnginesFX", "thrustPercentage", 0f);
                        SetModuleMember(part, "ModuleEngines", "flameout", true);
                        SetModuleMember(part, "ModuleEnginesFX", "flameout", true);
                        CreateEffect(new Color(1f, 0.35f, 0.05f, 0.9f), 18f, true, 3.2f);
                        break;

                    case FailureKind.FuelLeak:
                        CreateEffect(new Color(0.55f, 0.85f, 1f, 0.75f), 26f, false, 2.8f);
                        break;

                    case FailureKind.HydraulicFailure:
                        SetModuleMember(part, "ModuleControlSurface", "authorityLimiter", 0f);
                        SetModuleMember(part, "ModuleControlSurface", "maxAuthority", 0f);
                        SetModuleMember(part, "ModuleControlSurface", "deploy", false);
                        CreateEffect(new Color(1f, 0.85f, 0.2f, 0.8f), 16f, true, 2.6f);
                        break;

                    case FailureKind.BrakeFailure:
                        SetModuleMember(part, "ModuleWheelBrakes", "maxBrakeTorque", 0f);
                        SetModuleMember(part, "ModuleWheelBrakes", "brakeInput", 0f);
                        SetModuleMember(part, "ModuleWheelBrakes", "brakeTweakable", 0f);
                        CreateEffect(new Color(1f, 0.35f, 0.1f, 0.75f), 12f, true, 2.4f);
                        break;

                    case FailureKind.BatteryFailure:
                        SetModuleMember(part, "ModuleCommand", "enabled", false);
                        CreateEffect(new Color(0.35f, 0.85f, 1f, 0.85f), 14f, true, 2.6f);
                        break;

                    case FailureKind.ParachuteFailure:
                        SetModuleMember(part, "ModuleParachute", "stagingEnabled", false);
                        SetModuleMember(part, "ModuleParachute", "deploymentState", 0);
                        CreateEffect(new Color(0.9f, 0.8f, 0.8f, 0.5f), 8f, true, 2.0f);
                        break;

                    case FailureKind.SolarFailure:
                        SetModuleMember(part, "ModuleDeployableSolarPanel", "deployState", 0);
                        SetModuleMember(part, "ModuleDeployableSolarPanel", "stagingEnabled", false);
                        CreateEffect(new Color(0.4f, 0.7f, 1f, 0.8f), 12f, true, 2.2f);
                        break;

                    case FailureKind.ReactionWheelFailure:
                        SetModuleMember(part, "ModuleReactionWheel", "authorityLimiter", 0f);
                        SetModuleMember(part, "ModuleReactionWheel", "operational", false);
                        CreateEffect(new Color(1f, 0.8f, 0.2f, 0.8f), 10f, true, 2.4f);
                        break;

                    default:
                        SetMember(part, "crashTolerance", part.crashTolerance * 0.5f);
                        CreateEffect(new Color(0.6f, 0.6f, 0.6f, 0.5f), 8f, true, 2.0f);
                        break;
                }
            }
            catch (Exception)
            {
                // 视觉或模块设置失败时至少保留故障标记
            }
        }

        private void CreateEffect(Color color, float rate, bool smoke, float lightRange)
        {
            try
            {
                _effect = new GameObject("BdaMechanicalFailureEffect");
                _effect.transform.SetParent(_part.transform, false);

                _light = _effect.AddComponent<Light>();
                _light.type = LightType.Point;
                _light.color = color;
                _light.range = lightRange;
                _light.intensity = _baseIntensity;

                var particles = _effect.AddComponent<ParticleSystem>();
                var main = particles.main;
                main.startLifetime = smoke ? 1.4f : 0.6f;
                main.startSpeed = smoke ? 0.35f : 0.7f;
                main.startSize = smoke ? 0.28f : 0.16f;
                main.startColor = color;
                main.maxParticles = smoke ? 36 : 24;
                main.simulationSpace = ParticleSystemSimulationSpace.World;

                var emission = particles.emission;
                emission.enabled = true;
                emission.rateOverTime = rate;

                var shape = particles.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 18f;
                shape.radius = 0.05f;

                var renderer = particles.GetComponent<ParticleSystemRenderer>();
                if (renderer != null)
                {
                    renderer.renderMode = ParticleSystemRenderMode.Billboard;
                    var shader = Shader.Find("Legacy Shaders/Particles/Additive");
                    if (shader == null) shader = Shader.Find("Particles/Additive");
                    if (shader == null) shader = Shader.Find("Sprites/Default");
                    if (shader != null) renderer.material = new Material(shader);
                }

                particles.Play();
            }
            catch (Exception)
            {
                // 粒子/灯光不可用时保留故障行为
            }
        }

        private void Update()
        {
            try
            {
                if (_part == null) return;

                if (_kind == FailureKind.FuelLeak)
                    MechanicalFailureSystem.DrainFuel(_part, Time.deltaTime);

                if (_kind == FailureKind.EngineFire && _part.temperature < 1200f)
                    _part.temperature += Time.deltaTime * 18f;

                if (_light != null)
                    _light.intensity = _baseIntensity + Mathf.PerlinNoise(Time.time * 9f, 0f) * 1.4f;
            }
            catch (Exception)
            {
            }
        }

        private void OnDestroy()
        {
            if (_effect != null) Destroy(_effect);
        }

        private static void SetModuleMember(Part part, string moduleName, string member, object value)
        {
            if (part == null || part.Modules == null) return;
            for (var i = 0; i < part.Modules.Count; i++)
            {
                var module = part.Modules[i];
                if (module != null && module.GetType().Name == moduleName)
                    SetMember(module, member, value);
            }
        }

        private static void SetMember(object target, string name, object value)
        {
            if (target == null) return;
            try
            {
                var type = target.GetType();
                var field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (field != null)
                {
                    field.SetValue(target, ConvertValue(field.FieldType, value));
                    return;
                }

                var property = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (property != null && property.CanWrite)
                    property.SetValue(target, ConvertValue(property.PropertyType, value), null);
            }
            catch
            {
            }
        }

        private static object ConvertValue(Type targetType, object value)
        {
            if (value == null) return null;
            if (targetType.IsInstanceOfType(value)) return value;
            if (targetType.IsEnum) return Enum.ToObject(targetType, value);
            return Convert.ChangeType(value, targetType);
        }
    }
}
