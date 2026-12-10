using System;
using System.IO;
using System.Text;

namespace BdaRelay
{
    /// <summary>
    /// 编辑器 -> 服务端 EditorVAB 协议 v1。
    /// </summary>
    internal static class EditorProtocol
    {
        public const string ModName = "EditorVAB";
        private const byte Version = 1;
        private const byte TypeState = 1;

        public static byte[] State(
            string facility,
            string craftName,
            int partCount,
            float mass,
            float cost,
            int crew,
            string weapons,
            string topParts)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                writer.Write(Version);
                writer.Write(TypeState);
                writer.Write(facility ?? "");
                writer.Write(craftName ?? "");
                writer.Write(partCount);
                writer.Write(mass);
                writer.Write(cost);
                writer.Write(crew);
                writer.Write(weapons ?? "");
                writer.Write(topParts ?? "");
                writer.Flush();
                return stream.ToArray();
            }
        }
    }
}
