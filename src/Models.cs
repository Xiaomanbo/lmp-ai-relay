using System.Collections.Generic;

namespace LmpAiRelay
{
    /// <summary>
    /// 发给 AI 的服务器遥测快照。字段名会以 camelCase 序列化。
    /// </summary>
    public sealed class ServerSnapshot
    {
        public string ServerName { get; set; } = "";
        public string TimestampUtc { get; set; } = "";
        public int PlayerCount { get; set; }
        public int SecondsSinceLastMessage { get; set; } = -1;
        public bool CommentatorMode { get; set; }

        /// <summary>手动触发时附带的文本（用于判断回复语言/意图），自动轮询时为 null。</summary>
        public string UserInput { get; set; }

        public List<PlayerSnapshot> Players { get; set; } = new List<PlayerSnapshot>();
        public List<VesselSnapshot> Vessels { get; set; } = new List<VesselSnapshot>();
        public List<string> RecentMessages { get; set; } = new List<string>();
        public List<CombatEventSnapshot> CombatEvents { get; set; } = new List<CombatEventSnapshot>();

        /// <summary>玩家当前在 VAB/SPH 里编辑的飞船。</summary>
        public List<EditorSnapshot> Editors { get; set; } = new List<EditorSnapshot>();

        /// <summary>黑匣子复盘模式：本次请求只分析这一份事故报告。</summary>
        public BlackBoxReport BlackBox { get; set; }
    }

    public sealed class EditorSnapshot
    {
        public string Player { get; set; } = "";
        public string Facility { get; set; } = "";
        public string CraftName { get; set; } = "";
        public int PartCount { get; set; }
        public double Mass { get; set; }
        public double Cost { get; set; }
        public int Crew { get; set; }
        public string Weapons { get; set; }
        public string TopParts { get; set; }
    }

    public sealed class CombatEventSnapshot
    {
        public string Type { get; set; } = "";
        public string TimeUtc { get; set; } = "";
        public string Actor { get; set; }
        public string Target { get; set; }
        public string Detail { get; set; }
        public double DistanceM { get; set; }
        public bool AiVisible { get; set; } = true;
    }

    public sealed class PlayerSnapshot
    {
        public string Name { get; set; } = "";
        public string Status { get; set; }
        public string Vessel { get; set; }
    }

    public sealed class VesselSnapshot
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Type { get; set; } = "";
        public string Owner { get; set; }
        public string Body { get; set; }
        public string Situation { get; set; }
        public bool Active { get; set; }
        public int PartCount { get; set; }

        public bool CombatCraft { get; set; }
        public string Weapons { get; set; }
        public double Hitpoints { get; set; }
        public double ArmorRemaining { get; set; }

        /// <summary>来自 BDACombat 客户端消息的操控者/战斗状态。</summary>
        public bool BdaConnected { get; set; }
        public string Operator { get; set; }
        public string BdaTarget { get; set; }
        public bool BdaFiring { get; set; }
        public bool BdaUnderAttack { get; set; }
        public double BdaHp { get; set; }
        public double BdaMaxHp { get; set; }

        public double AltitudeM { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public double DistanceTravelledM { get; set; }

        public double SemiMajorAxisM { get; set; }
        public double Eccentricity { get; set; }
        public double InclinationDeg { get; set; }
        public double ArgumentOfPeriapsisDeg { get; set; }
        public double LongitudeOfAscendingNodeDeg { get; set; }
        public double MeanAnomalyDeg { get; set; }
    }
}
