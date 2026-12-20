using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace LmpAiRelay
{
    public sealed class AiDecision
    {
        public bool ShouldSend { get; set; }
        public string Message { get; set; } = "";
        public string RawContent { get; set; }
        public string Error { get; set; }
    }

    /// <summary>
    /// 极简 OpenAI 兼容 Chat Completions 客户端，只依赖 BCL，不引入第三方包。
    /// </summary>
    public sealed class AiClient
    {
        private static readonly HttpClient Http = CreateHttpClient();

        private static readonly JsonSerializerOptions SnapshotJson = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        private static readonly JsonSerializerOptions RequestJson = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        public async Task<AiDecision> AskAsync(
            PluginConfig cfg,
            ServerSnapshot snapshot,
            CancellationToken token,
            bool forceSpeak = false,
            bool qaMode = false,
            bool buildMode = false,
            IReadOnlyList<ChatTurn> history = null,
            bool blackBoxMode = false,
            bool chatMode = false)
        {
            var url = cfg.ResolveChatCompletionsUrl();
            var apiKey = cfg.ResolveApiKey();
            var systemPrompt = blackBoxMode
                ? PromptBuilder.BuildBlackBoxSystemPrompt(cfg)
                : chatMode
                    ? PromptBuilder.BuildChatSystemPrompt(cfg)
                    : buildMode
                        ? PromptBuilder.BuildBuildSystemPrompt(cfg)
                        : qaMode
                            ? PromptBuilder.BuildQaSystemPrompt(cfg)
                            : PromptBuilder.BuildSystemPrompt(cfg);
            var userPrompt = blackBoxMode
                ? PromptBuilder.BuildBlackBoxUserPrompt(snapshot)
                : chatMode
                    ? PromptBuilder.BuildChatUserPrompt(snapshot)
                    : buildMode
                        ? PromptBuilder.BuildBuildUserPrompt(snapshot)
                        : qaMode
                            ? PromptBuilder.BuildQaUserPrompt(snapshot)
                            : PromptBuilder.BuildUserPrompt(snapshot, forceSpeak);

            var messages = new List<object>
            {
                new Dictionary<string, object> { ["role"] = "system", ["content"] = systemPrompt }
            };

            if (history != null)
            {
                foreach (var turn in history)
                {
                    if (turn == null || string.IsNullOrWhiteSpace(turn.Content)) continue;
                    if (turn.Role != "user" && turn.Role != "assistant") continue;

                    messages.Add(new Dictionary<string, object>
                    {
                        ["role"] = turn.Role,
                        ["content"] = turn.Content
                    });
                }
            }

            messages.Add(new Dictionary<string, object> { ["role"] = "user", ["content"] = userPrompt });

            var payload = new Dictionary<string, object>
            {
                ["model"] = cfg.Ai.Model,
                ["messages"] = messages,
                ["temperature"] = cfg.Ai.Temperature,
                ["max_tokens"] = cfg.Ai.MaxTokens,
                ["stream"] = false
            };

            if (cfg.Ai.UseJsonMode)
                payload["response_format"] = new Dictionary<string, object> { ["type"] = "json_object" };

            var json = JsonSerializer.Serialize(payload, RequestJson);

            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(cfg.Ai.TimeoutSeconds));

                var result = await SendAsync(url, json, apiKey, cfg, timeout.Token).ConfigureAwait(false);

                // 有些 OpenAI 兼容服务不支持 response_format，遇到 400 时去掉它重试一次。
                if (!result.Success && result.StatusCode == HttpStatusCode.BadRequest && cfg.Ai.UseJsonMode)
                {
                    payload.Remove("response_format");
                    json = JsonSerializer.Serialize(payload, RequestJson);
                    result = await SendAsync(url, json, apiKey, cfg, timeout.Token).ConfigureAwait(false);
                }

                if (!result.Success)
                {
                    return new AiDecision
                    {
                        ShouldSend = false,
                        Error = result.Error
                    };
                }

                var content = ExtractContent(result.Body);
                if (content == null)
                {
                    return new AiDecision
                    {
                        ShouldSend = false,
                        Error = "AI 响应里没有 choices[0].message.content"
                    };
                }

                var decision = DecisionParser.Parse(content, cfg.Ai.PlainTextFallback);
                decision.RawContent = content;
                return decision;
            }
        }

        private static async Task<HttpResult> SendAsync(
            string url,
            string json,
            string apiKey,
            PluginConfig cfg,
            CancellationToken token)
        {
            try
            {
                using (var request = new HttpRequestMessage(HttpMethod.Post, url))
                {
                    request.Content = new StringContent(json, Encoding.UTF8, "application/json");
                    if (!string.IsNullOrWhiteSpace(apiKey))
                        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

                    foreach (var header in cfg.Ai.ExtraHeaders)
                    {
                        if (string.IsNullOrWhiteSpace(header.Key)) continue;
                        request.Headers.TryAddWithoutValidation(header.Key, header.Value ?? "");
                    }

                    using (var response = await Http.SendAsync(
                               request, HttpCompletionOption.ResponseContentRead, token).ConfigureAwait(false))
                    {
                        var body = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                        if (!response.IsSuccessStatusCode)
                        {
                            return new HttpResult
                            {
                                Success = false,
                                StatusCode = response.StatusCode,
                                Error = $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}: {Truncate(body, 500)}"
                            };
                        }

                        return new HttpResult { Success = true, StatusCode = response.StatusCode, Body = body };
                    }
                }
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                return new HttpResult { Success = false, Error = $"请求超时（{cfg.Ai.TimeoutSeconds}s）" };
            }
            catch (Exception e)
            {
                return new HttpResult { Success = false, Error = e.GetType().Name + ": " + e.Message };
            }
        }

        private static string ExtractContent(string body)
        {
            try
            {
                using (var doc = JsonDocument.Parse(body))
                {
                    if (!doc.RootElement.TryGetProperty("choices", out var choices) ||
                        choices.ValueKind != JsonValueKind.Array ||
                        choices.GetArrayLength() == 0)
                        return null;

                    var choice = choices[0];
                    if (choice.TryGetProperty("message", out var message) &&
                        message.TryGetProperty("content", out var content) &&
                        content.ValueKind == JsonValueKind.String)
                        return content.GetString();

                    if (choice.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                        return text.GetString();
                }
            }
            catch (JsonException)
            {
                // 交给调用方按“无内容”处理
            }

            return null;
        }

        private static string Truncate(string value, int max)
        {
            if (string.IsNullOrEmpty(value)) return "";
            value = value.Replace("\r", " ").Replace("\n", " ");
            return value.Length <= max ? value : value.Substring(0, max) + "…";
        }

        private static HttpClient CreateHttpClient()
        {
            var handler = new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                ConnectTimeout = TimeSpan.FromSeconds(20)
            };

            return new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        }

        private sealed class HttpResult
        {
            public bool Success { get; set; }
            public HttpStatusCode StatusCode { get; set; }
            public string Body { get; set; }
            public string Error { get; set; }
        }
    }

    public static class PromptBuilder
    {
        private static readonly JsonSerializerOptions SnapshotJson = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        private const string LanguageRule =
            "\n\nLANGUAGE RULE (highest priority, overrides any earlier language instruction): " +
            "The default output language is Simplified Chinese. " +
            "If snapshot.userInput is non-empty, write the message in the language of that text instead. " +
            "Do not force Chinese when the user input is written in another language. " +
            "Keep player and vessel names unchanged.";

        private static string BuildTauntRule(PluginConfig cfg)
        {
            if (cfg.Taunt == null || !cfg.Taunt.Enabled || cfg.Taunt.Level <= 0) return "";

            var sharper = cfg.Taunt.Level >= 3
                ? "Level 3: be very sharp and savage with vivid sarcasm. Roast the design, loadout, crash, or piloting decision hard, " +
                  "but keep every jab aimed at the game, never at the real person. "
                : cfg.Taunt.Level >= 2
                    ? "Level 2: sharper trash talk about the craft, loadout, or piloting mistake is allowed. "
                    : "Level 1: light, playful teasing only. ";

            return "\n\nTAUNT RULE: In commentary you may mock the in-game vessel, loadout, crash, or combat mistake. " +
                   sharper +
                   "Never attack a real person's appearance, race, family, privacy, or identity; no slurs, threats, or harassment. " +
                   "Keep it to one short line and make it clearly about the game. " +
                   "If the data does not support a jab, do not force one.";
        }

        private static string BuildPersonalityRule(PluginConfig cfg)
        {
            if (cfg.Personality == null || !cfg.Personality.Enabled ||
                string.IsNullOrWhiteSpace(cfg.Personality.Prompt))
                return "";

            var name = string.IsNullOrWhiteSpace(cfg.Personality.Name)
                ? "任务控制"
                : cfg.Personality.Name.Trim();

            return "\n\nPERSONALITY (" + name + "): " + cfg.Personality.Prompt.Trim();
        }

        public static string BuildSystemPrompt(PluginConfig cfg)
        {
            var prompt = cfg.Commentator != null && cfg.Commentator.Enabled &&
                         !string.IsNullOrWhiteSpace(cfg.Commentator.SystemPrompt)
                ? cfg.Commentator.SystemPrompt
                : string.IsNullOrWhiteSpace(cfg.Ai.SystemPrompt)
                    ? "你是 KSP 多人服务器的任务控制 AI。根据遥测快照判断是否广播一条简短消息。" +
                      "只返回 JSON：{\"should_send\":true|false,\"message\":\"...\"}"
                    : cfg.Ai.SystemPrompt;

            return prompt + LanguageRule + BuildTauntRule(cfg) + BuildPersonalityRule(cfg);
        }

        public static string BuildQaSystemPrompt(PluginConfig cfg)
        {
            var prompt = cfg.Qa != null && !string.IsNullOrWhiteSpace(cfg.Qa.SystemPrompt)
                ? cfg.Qa.SystemPrompt
                : "你是 KSP BDArmory 的玩法讲解员。简洁、准确地回答玩家问题，不要编造数据。" +
                  "只输出 JSON：{\"should_send\":true,\"message\":\"回答\"}。";

            return prompt + LanguageRule + BuildPersonalityRule(cfg);
        }

        public static string BuildBuildSystemPrompt(PluginConfig cfg)
        {
            var prompt = cfg.Build != null && !string.IsNullOrWhiteSpace(cfg.Build.SystemPrompt)
                ? cfg.Build.SystemPrompt
                : "你是 KSP 的建造工程师和讲解师。根据 VAB/SPH 数据评价飞船设计。" +
                  "只输出 JSON：{\"should_send\":true,\"message\":\"回答\"}。";

            return prompt + LanguageRule + BuildTauntRule(cfg) + BuildPersonalityRule(cfg);
        }

        public static string BuildBlackBoxSystemPrompt(PluginConfig cfg)
        {
            const string prompt =
                "你是 KSP 多人服务器的事故调查员。你会收到某位玩家飞船坠毁或被击毁前的黑匣子数据：" +
                "最近遥测、最大/最小高度、极速、部件数变化、击杀者、武器和原因。\n" +
                "用简短、有画面感的中文写一条事故/击落复盘，像调查报告一样点出最可能的直接原因；" +
                "如果数据不足，只能说明看到了什么，不要编造原因或武器。\n" +
                "只输出 JSON：{\"should_send\":true,\"message\":\"复盘\"}。" +
                "尽量不超过 100 字节（UTF-8），绝对不要超过 128 字节。";

            return prompt + LanguageRule + BuildTauntRule(cfg) + BuildPersonalityRule(cfg);
        }

        public static string BuildBlackBoxUserPrompt(ServerSnapshot snapshot)
        {
            var json = JsonSerializer.Serialize(snapshot.BlackBox, SnapshotJson);
            return "Black box data (JSON):\n" + json +
                   "\n\nWrite one short incident report. Distinguish crash from shootdown using killer/reason. " +
                   "Mention at most one or two decisive telemetry clues.";
        }

        public static string BuildBuildUserPrompt(ServerSnapshot snapshot)        {
            var json = JsonSerializer.Serialize(snapshot, SnapshotJson);
            return "Build question context (JSON):\n" + json +
                   "\n\nAnswer snapshot.userInput as a KSP construction engineer. " +
                   "Use snapshot.editors for the player's current VAB/SPH craft. " +
                   "If editors is empty, say there is no build data instead of inventing one. " +
                   "Use the language of snapshot.userInput. " +
                   "Be concise and practical; keep the answer under 100 bytes (UTF-8), never over 128 bytes. " +
                   "Return JSON only: {\"should_send\":true,\"message\":\"...\"}.";
        }

        public static string BuildUserPrompt(ServerSnapshot snapshot, bool forceSpeak = false)
        {
            var json = JsonSerializer.Serialize(snapshot, SnapshotJson);

            const string language =
                "Language: use Simplified Chinese by default. " +
                "If snapshot.userInput is non-empty, use the language of that text. " +
                "Keep names unchanged. " +
                "Keep the message under 100 bytes (UTF-8) and never over 128 bytes. " +
                "Return JSON only, no Markdown.";

            var combat =
                "You are commentating a BDArmory battle. Use snapshot.combatEvents and the vessel data. " +
                "Do not invent who killed whom, damage sources, or radar locks; " +
                "only state what the events and telemetry support. ";

            if (forceSpeak)
            {
                return "Server telemetry snapshot (JSON):\n" + json +
                       "\n\nAn administrator requested a broadcast now. You must return should_send=true " +
                       "and one natural, relevant, non-repeating short message. " + combat + language;
            }

            return "Server telemetry snapshot (JSON):\n" + json +
                   "\n\nDecide whether a short message is worth sending now. " + combat + language;
        }

        public static string BuildChatSystemPrompt(PluginConfig cfg)
        {
            const string prompt =
                "你是 KSP 多人服务器的 AI 助手。和玩家自由聊天，回答他们的问题。" +
                "不要假装知道没有提供的游戏数据；不确定时就直说。\n" +
                "只输出 JSON：{\"should_send\":true,\"message\":\"回答\"}。";

            return prompt + LanguageRule + BuildPersonalityRule(cfg);
        }

        public static string BuildChatUserPrompt(ServerSnapshot snapshot)
        {
            var json = JsonSerializer.Serialize(snapshot, SnapshotJson);
            return "Player chat context (JSON):\n" + json +
                   "\n\nAnswer snapshot.userInput directly as a general assistant. " +
                   "This is a free-form chat, not a build review; do not require VAB/SPH data. " +
                   "Use the language of snapshot.userInput. " +
                   "Be concise and practical; keep the answer under 100 bytes (UTF-8), never over 128 bytes. " +
                   "Return JSON only: {\"should_send\":true,\"message\":\"...\"}.";
        }

        public static string BuildQaUserPrompt(ServerSnapshot snapshot)
        {
            var json = JsonSerializer.Serialize(snapshot, SnapshotJson);
            return "Player question context (JSON):\n" + json +
                   "\n\nAnswer snapshot.userInput directly as a BDArmory coach. " +
                   "Use the language of snapshot.userInput. " +
                   "Be concise, practical, and honest about version differences. " +
                   "Keep the answer under 100 bytes (UTF-8), never over 128 bytes. " +
                   "Return JSON only: {\"should_send\":true,\"message\":\"...\"}.";
        }
    }

    public static class DecisionParser
    {
        public static AiDecision Parse(string content, bool plainTextFallback)
        {
            var decision = new AiDecision { ShouldSend = false, Message = "", RawContent = content };
            if (string.IsNullOrWhiteSpace(content))
            {
                decision.Error = "AI 返回空内容";
                return decision;
            }

            var text = StripCodeFence(content.Trim());
            var start = text.IndexOf('{');
            var end = text.LastIndexOf('}');

            if (start >= 0 && end > start)
            {
                var json = text.Substring(start, end - start + 1);
                try
                {
                    using (var doc = JsonDocument.Parse(json))
                    {
                        var root = doc.RootElement;

                        var shouldSend = true;
                        if (TryGetProperty(root, out var sendElement, "should_send", "shouldSend", "send", "speak"))
                        {
                            if (!TryReadBool(sendElement, out shouldSend))
                                shouldSend = true;
                        }

                        var message = "";
                        if (TryGetProperty(root, out var messageElement, "message", "text", "content"))
                            message = ReadString(messageElement);

                        message = (message ?? "").Trim();
                        decision.ShouldSend = shouldSend && message.Length > 0;
                        decision.Message = message;
                        if (message.Length == 0)
                            decision.Error = "AI 决定不发送，或 message 为空";
                        return decision;
                    }
                }
                catch (JsonException e)
                {
                    decision.Error = "无法解析 AI 返回的 JSON: " + e.Message;
                    // 继续尝试纯文本回退
                }
            }

            if (plainTextFallback)
            {
                var plain = text.Trim();
                if (plain.Length > 0 && plain.Length <= 1000)
                {
                    decision.ShouldSend = true;
                    decision.Message = plain;
                    decision.Error = null;
                    return decision;
                }
            }

            decision.Error = decision.Error ?? "AI 返回格式不是约定的 JSON";
            return decision;
        }

        private static string StripCodeFence(string text)
        {
            if (!text.StartsWith("```", StringComparison.Ordinal)) return text;

            var firstNewline = text.IndexOf('\n');
            if (firstNewline >= 0) text = text.Substring(firstNewline + 1);

            var fence = text.LastIndexOf("```", StringComparison.Ordinal);
            if (fence >= 0) text = text.Substring(0, fence);

            return text.Trim();
        }

        private static bool TryGetProperty(JsonElement root, out JsonElement value, params string[] names)
        {
            foreach (var name in names)
            {
                if (root.TryGetProperty(name, out value)) return true;
            }

            value = default(JsonElement);
            return false;
        }

        private static bool TryReadBool(JsonElement element, out bool value)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.True:
                    value = true;
                    return true;
                case JsonValueKind.False:
                    value = false;
                    return true;
                case JsonValueKind.String:
                    return bool.TryParse(element.GetString(), out value);
                case JsonValueKind.Number:
                    if (element.TryGetInt32(out var number))
                    {
                        value = number != 0;
                        return true;
                    }
                    break;
            }

            value = false;
            return false;
        }

        private static string ReadString(JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.String) return element.GetString();
            if (element.ValueKind == JsonValueKind.Null || element.ValueKind == JsonValueKind.Undefined) return "";

            // 罕见情况：message 是对象，取其中的 text/content
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var name in new[] { "text", "content", "message" })
                {
                    if (element.TryGetProperty(name, out var child) && child.ValueKind == JsonValueKind.String)
                        return child.GetString();
                }
            }

            return element.ToString();
        }
    }
}
