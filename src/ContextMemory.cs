using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace LmpAiRelay
{
    public sealed class ChatTurn
    {
        public string Role { get; set; } = "";
        public string Content { get; set; } = "";
    }

    /// <summary>
    /// 按“玩家 + 角色”保存短期对话上下文。
    /// 默认 5 分钟没有新消息就清空，避免把很久以前的对话带进新问题。
    /// </summary>
    public sealed class ConversationMemory
    {
        private sealed class Session
        {
            public DateTime LastUsedUtc { get; set; }
            public List<ChatTurn> Turns { get; } = new List<ChatTurn>();
        }

        private readonly ConcurrentDictionary<string, Session> _sessions =
            new ConcurrentDictionary<string, Session>(StringComparer.OrdinalIgnoreCase);

        public List<ChatTurn> Get(string key, int ttlSeconds, int maxMessages)
        {
            var result = new List<ChatTurn>();
            if (string.IsNullOrEmpty(key)) return result;

            Session session;
            if (!_sessions.TryGetValue(key, out session)) return result;

            lock (session)
            {
                if ((DateTime.UtcNow - session.LastUsedUtc).TotalSeconds > ttlSeconds)
                {
                    session.Turns.Clear();
                    return result;
                }

                session.LastUsedUtc = DateTime.UtcNow;
                var take = Math.Max(0, maxMessages);
                foreach (var turn in session.Turns.Skip(Math.Max(0, session.Turns.Count - take)))
                {
                    result.Add(new ChatTurn { Role = turn.Role, Content = turn.Content });
                }
            }

            return result;
        }

        public void Append(string key, string userText, string assistantText,
            int ttlSeconds, int maxMessages)
        {
            if (string.IsNullOrEmpty(key) || string.IsNullOrWhiteSpace(userText)) return;

            var session = _sessions.GetOrAdd(key, _ => new Session { LastUsedUtc = DateTime.UtcNow });
            lock (session)
            {
                if ((DateTime.UtcNow - session.LastUsedUtc).TotalSeconds > ttlSeconds)
                    session.Turns.Clear();

                session.Turns.Add(new ChatTurn { Role = "user", Content = userText.Trim() });
                if (!string.IsNullOrWhiteSpace(assistantText))
                    session.Turns.Add(new ChatTurn { Role = "assistant", Content = assistantText.Trim() });

                var limit = Math.Max(2, maxMessages);
                while (session.Turns.Count > limit)
                    session.Turns.RemoveAt(0);

                session.LastUsedUtc = DateTime.UtcNow;
            }
        }
    }
}
