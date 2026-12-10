using System;
using System.Collections.Generic;
using System.Text;

namespace LmpAiRelay
{
    /// <summary>
    /// 按 UTF-8 字节数拆分字符串，避免把中文/emoji 从中间截断。
    /// LMP 聊天单条上限约 128 字节。
    /// </summary>
    public static class MessageSplitter
    {
        public static List<string> SplitByUtf8Bytes(string text, int maxBytes)
        {
            var chunks = new List<string>();
            if (string.IsNullOrEmpty(text)) return chunks;
            if (maxBytes < 4) maxBytes = 4;

            var builder = new StringBuilder();
            var bytes = 0;

            foreach (var rune in text.EnumerateRunes())
            {
                var runeBytes = rune.Utf8SequenceLength;

                if (bytes + runeBytes > maxBytes && builder.Length > 0)
                {
                    chunks.Add(builder.ToString());
                    builder.Clear();
                    bytes = 0;
                }

                builder.Append(rune.ToString());
                bytes += runeBytes;
            }

            if (builder.Length > 0) chunks.Add(builder.ToString());
            return chunks;
        }
    }
}
