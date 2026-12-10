using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BdaRelay
{
    /// <summary>
    /// 客户端 -> 服务端 BDACombat 协议 v1。
    /// 服务端 AiRelay 插件按同样的小端二进制格式解析。
    /// </summary>
    internal static class BdaProtocol
    {
        public const string ModName = "BDACombat";
        private const byte Version = 1;

        private const byte TypeOperatorState = 1;
        private const byte TypePartDestroyed = 2;
        private const byte TypeVesselDestroyed = 3;

        public static byte[] OperatorState(
            Guid vesselId,
            string vesselName,
            string controller,
            string crew,
            string team,
            Guid targetId,
            string targetName,
            bool underAttack,
            bool firing,
            float hp,
            float maxHp,
            int partCount,
            string weapons)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                writer.Write(Version);
                writer.Write(TypeOperatorState);
                writer.Write(vesselId.ToByteArray());
                writer.Write(vesselName ?? "");
                writer.Write(controller ?? "");
                writer.Write(crew ?? "");
                writer.Write(team ?? "");
                writer.Write(targetId.ToByteArray());
                writer.Write(targetName ?? "");
                writer.Write(underAttack);
                writer.Write(firing);
                writer.Write(hp);
                writer.Write(maxHp);
                writer.Write(partCount);
                writer.Write(weapons ?? "");
                writer.Flush();
                return stream.ToArray();
            }
        }

        public static byte[] PartDestroyed(
            Guid vesselId,
            string vesselName,
            Guid attackerVesselId,
            string partName,
            string weapon)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                writer.Write(Version);
                writer.Write(TypePartDestroyed);
                writer.Write(vesselId.ToByteArray());
                writer.Write(vesselName ?? "");
                writer.Write(attackerVesselId.ToByteArray());
                writer.Write(partName ?? "");
                writer.Write(weapon ?? "");
                writer.Flush();
                return stream.ToArray();
            }
        }

        public static byte[] VesselDestroyed(
            Guid vesselId,
            string vesselName,
            Guid attackerVesselId,
            string reason,
            string weapon)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                writer.Write(Version);
                writer.Write(TypeVesselDestroyed);
                writer.Write(vesselId.ToByteArray());
                writer.Write(vesselName ?? "");
                writer.Write(attackerVesselId.ToByteArray());
                writer.Write(reason ?? "");
                writer.Write(weapon ?? "");
                writer.Flush();
                return stream.ToArray();
            }
        }
    }
}
