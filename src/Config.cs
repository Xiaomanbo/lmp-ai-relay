using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LmpAiRelay
{
    public sealed class PluginConfig
    {
        public bool Enabled { get; set; } = true;

        /// <summary>轮询间隔（秒）。每次轮询最多发起一次 AI 请求。</summary>
        public int CheckIntervalSeconds { get; set; } = 60;

        /// <summary>两条消息之间的最小间隔（秒）。</summary>
        public int MinSecondsBetweenMessages { get; set; } = 180;

        public int MaxMessagesPerHour { get; set; } = 8;
        public int MaxApiCallsPerHour { get; set; } = 30;

        /// <summary>飞船多久内有遥测更新才算“活动”。</summary>
        public int ActiveVesselWindowSeconds { get; set; } = 900;

        /// <summary>只把有近期遥测的飞船发给 AI。刚启动、还没有遥测时自动放宽。</summary>
        public bool OnlyActiveVessels { get; set; } = true;

        public int MaxVessels { get; set; } = 25;

        /// <summary>没有玩家在线时不调用 AI，节省 token。</summary>
        public bool OnlyWhenPlayersOnline { get; set; } = true;

        public AiSettings Ai { get; set; } = new AiSettings();
        public OutputSettings Output { get; set; } = new OutputSettings();
        public FilterSettings Filter { get; set; } = new FilterSettings();
        public ManualTriggerSettings ManualTrigger { get; set; } = new ManualTriggerSettings();
        public CommentatorSettings Commentator { get; set; } = new CommentatorSettings();
        public QaSettings Qa { get; set; } = new QaSettings();
        public BuildSettings Build { get; set; } = new BuildSettings();
        public TauntSettings Taunt { get; set; } = new TauntSettings();
        public ContextSettings Context { get; set; } = new ContextSettings();
        public ModCheckSettings ModCheck { get; set; } = new ModCheckSettings();
        public PersonalitySettings Personality { get; set; } = new PersonalitySettings();
        public FunSettings Fun { get; set; } = new FunSettings();

        public static PluginConfig Load(string path)
        {
            var json = File.ReadAllText(path);
            var cfg = JsonSerializer.Deserialize<PluginConfig>(json, JsonOptions) ?? new PluginConfig();
            cfg.Normalize();
            return cfg;
        }

        public static PluginConfig LoadOrCreate(string path, out bool created)
        {
            if (!File.Exists(path))
            {
                var cfg = new PluginConfig();
                cfg.Normalize();
                cfg.Save(path);
                created = true;
                return cfg;
            }

            created = false;
            return Load(path);
        }

        public void Save(string path)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
        }

        public void Normalize()
        {
            Ai = Ai ?? new AiSettings();
            Output = Output ?? new OutputSettings();
            Filter = Filter ?? new FilterSettings();
            ManualTrigger = ManualTrigger ?? new ManualTriggerSettings();
            Commentator = Commentator ?? new CommentatorSettings();
            Qa = Qa ?? new QaSettings();
            Build = Build ?? new BuildSettings();
            Taunt = Taunt ?? new TauntSettings();
            Context = Context ?? new ContextSettings();
            ModCheck = ModCheck ?? new ModCheckSettings();
            Personality = Personality ?? new PersonalitySettings();
            Fun = Fun ?? new FunSettings();
            Filter.ExcludedVesselTypes = Filter.ExcludedVesselTypes ?? new List<string>();
            ManualTrigger.AllowedPlayers = ManualTrigger.AllowedPlayers ?? new List<string>();
            Ai.ExtraHeaders = Ai.ExtraHeaders ?? new Dictionary<string, string>();

            CheckIntervalSeconds = Clamp(CheckIntervalSeconds, 10, 3600);
            MinSecondsBetweenMessages = Clamp(MinSecondsBetweenMessages, 0, 86400);
            MaxMessagesPerHour = Clamp(MaxMessagesPerHour, 1, 1000);
            MaxApiCallsPerHour = Clamp(MaxApiCallsPerHour, 1, 1000);
            ActiveVesselWindowSeconds = Clamp(ActiveVesselWindowSeconds, 30, 86400);
            MaxVessels = Clamp(MaxVessels, 1, 200);
            Output.MaxMessageLength = Clamp(Output.MaxMessageLength, 40, 2000);
            Output.MaxMessageBytes = Clamp(Output.MaxMessageBytes, 32, 2000);
            ManualTrigger.CooldownSeconds = Clamp(ManualTrigger.CooldownSeconds, 0, 3600);
            Commentator.MinSecondsBetweenMessages = Clamp(Commentator.MinSecondsBetweenMessages, 0, 3600);
            Commentator.MaxMessagesPerHour = Clamp(Commentator.MaxMessagesPerHour, 1, 1000);
            Commentator.EventWindowSeconds = Clamp(Commentator.EventWindowSeconds, 10, 600);
            Commentator.DogfightDistanceM = Clamp(Commentator.DogfightDistanceM, 100, 100000);
            Qa.CooldownSeconds = Clamp(Qa.CooldownSeconds, 0, 3600);
            Qa.MaxPerHour = Clamp(Qa.MaxPerHour, 1, 1000);
            Build.CooldownSeconds = Clamp(Build.CooldownSeconds, 0, 3600);
            Build.MaxPerHour = Clamp(Build.MaxPerHour, 1, 1000);
            Taunt.Level = Clamp(Taunt.Level, 0, 3);
            Context.TtlSeconds = Clamp(Context.TtlSeconds, 30, 3600);
            Context.MaxMessages = Clamp(Context.MaxMessages, 2, 30);
            if (string.IsNullOrWhiteSpace(ModCheck.ManifestPath))
                ModCheck.ManifestPath = "Plugins/AiRelay/modlist.json";
            if (string.IsNullOrWhiteSpace(Personality.Name)) Personality.Name = "任务控制";
            Fun.StartingBalance = Clamp(Fun.StartingBalance, 0, 100000000);
            Fun.MinBet = Clamp(Fun.MinBet, 1, 1000000);
            Fun.MaxBet = Clamp(Fun.MaxBet, Fun.MinBet, 100000000);
            Fun.PayoutMultiplier = Clamp(Fun.PayoutMultiplier, 1, 20);
            Fun.BetCooldownSeconds = Clamp(Fun.BetCooldownSeconds, 0, 3600);
            Fun.BlackBoxCooldownSeconds = Clamp(Fun.BlackBoxCooldownSeconds, 0, 3600);
            if (string.IsNullOrWhiteSpace(Fun.ProfileFile)) Fun.ProfileFile = "profiles.json";

            Ai.Temperature = Math.Max(0.0, Math.Min(2.0, Ai.Temperature));
            Ai.MaxTokens = Clamp(Ai.MaxTokens, 32, 4000);
            Ai.TimeoutSeconds = Clamp(Ai.TimeoutSeconds, 5, 300);

            if (string.IsNullOrWhiteSpace(Ai.BaseUrl)) Ai.BaseUrl = "https://api.deepseek.com/v1";
            if (string.IsNullOrWhiteSpace(Ai.ChatCompletionsPath)) Ai.ChatCompletionsPath = "/chat/completions";
            if (string.IsNullOrWhiteSpace(Ai.Model)) Ai.Model = "deepseek-chat";
            if (string.IsNullOrWhiteSpace(Ai.ApiKeyEnvironmentVariable)) Ai.ApiKeyEnvironmentVariable = "LMP_AI_API_KEY";
            if (string.IsNullOrWhiteSpace(Output.Prefix)) Output.Prefix = "[AI]";
            if (string.IsNullOrWhiteSpace(ManualTrigger.ChatCommand)) ManualTrigger.ChatCommand = "!ai";
            if (string.IsNullOrWhiteSpace(Qa.ChatCommand)) Qa.ChatCommand = "!bda";
            if (string.IsNullOrWhiteSpace(Build.ChatCommand)) Build.ChatCommand = "!ai";
        }

        /// <summary>
        /// API Key 支持三种写法：明文、env:NAME、${NAME}。为空时读取 apiKeyEnvironmentVariable。
        /// </summary>
        public string ResolveApiKey()
        {
            var raw = Ai.ApiKey;
            if (!string.IsNullOrWhiteSpace(raw))
            {
                raw = raw.Trim();
                if (raw.StartsWith("env:", StringComparison.OrdinalIgnoreCase))
                    return Environment.GetEnvironmentVariable(raw.Substring(4).Trim()) ?? "";

                var match = Regex.Match(raw, @"^\$\{([A-Za-z_][A-Za-z0-9_]*)\}$");
                if (match.Success)
                    return Environment.GetEnvironmentVariable(match.Groups[1].Value) ?? "";

                return raw;
            }

            return string.IsNullOrWhiteSpace(Ai.ApiKeyEnvironmentVariable)
                ? ""
                : Environment.GetEnvironmentVariable(Ai.ApiKeyEnvironmentVariable.Trim()) ?? "";
        }

        public string ResolveChatCompletionsUrl()
        {
            var path = Ai.ChatCompletionsPath?.Trim() ?? "/chat/completions";
            if (path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return path;

            return Ai.BaseUrl.TrimEnd('/') + "/" + path.TrimStart('/');
        }

        private static int Clamp(int value, int min, int max) => Math.Max(min, Math.Min(max, value));

        internal static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            WriteIndented = true
        };
    }

    public sealed class AiSettings
    {
        /// <summary>OpenAI 兼容接口根地址，例如 https://api.deepseek.com/v1 或 http://127.0.0.1:11434/v1。</summary>
        public string BaseUrl { get; set; } = "https://api.deepseek.com/v1";

        public string ChatCompletionsPath { get; set; } = "/chat/completions";
        public string Model { get; set; } = "deepseek-chat";

        /// <summary>留空则使用环境变量；不要把 key 提交到公开仓库。</summary>
        public string ApiKey { get; set; } = "";

        public string ApiKeyEnvironmentVariable { get; set; } = "LMP_AI_API_KEY";
        public double Temperature { get; set; } = 0.8;
        public int MaxTokens { get; set; } = 220;
        public int TimeoutSeconds { get; set; } = 45;

        /// <summary>请求 response_format=json_object。若服务端不支持会在 400 时自动重试一次。</summary>
        public bool UseJsonMode { get; set; } = true;

        /// <summary>模型没有返回 JSON 时，是否把整段文本当作消息。</summary>
        public bool PlainTextFallback { get; set; } = false;

        public string SystemPrompt { get; set; } =
            "你是 KSP 多人服务器的任务控制 AI。你会收到在线玩家与活动飞船的遥测快照。" +
            "判断此刻是否值得广播一条简短消息；只在有明确信息价值时发言，不要编造数据。" +
            "消息尽量不超过 100 字节（UTF-8），绝对不要超过 128 字节。" +
            "只输出 JSON：{\"should_send\":true|false,\"message\":\"...\"}";

        public Dictionary<string, string> ExtraHeaders { get; set; } = new Dictionary<string, string>();
    }

    public sealed class OutputSettings
    {
        /// <summary>输出到服务器控制台/日志（终端）。</summary>
        public bool Console { get; set; } = true;

        /// <summary>同时广播到游戏内 LMP 聊天窗口。</summary>
        public bool GameChat { get; set; } = false;

        public string Prefix { get; set; } = "[AI]";
        public int MaxMessageLength { get; set; } = 240;

        /// <summary>游戏内聊天单条消息的 UTF-8 字节上限。LMP 约 128 字节，超出会拆成多条发送。</summary>
        public int MaxMessageBytes { get; set; } = 128;
    }

    public sealed class FilterSettings
    {
        /// <summary>不发给 AI 的飞船类型，避免碎片、旗帜、小行星占满上下文。</summary>
        public List<string> ExcludedVesselTypes { get; set; } =
            new List<string> { "Debris", "Flag", "SpaceObject", "Asteroid", "Comet", "Unknown" };
    }

    public sealed class ManualTriggerSettings
    {
        /// <summary>是否允许主动触发（控制台 /ai、聊天 !ai）。</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>注册服务器控制台命令 /ai。</summary>
        public bool EnableConsoleCommand { get; set; } = true;

        /// <summary>允许玩家在聊天里用 !ai 触发。</summary>
        public bool EnableChatCommand { get; set; } = true;

        /// <summary>聊天触发前缀。</summary>
        public string ChatCommand { get; set; } = "!ai";

        /// <summary>普通主动触发的冷却时间（秒）；/ai force 可绕过。</summary>
        public int CooldownSeconds { get; set; } = 15;

        /// <summary>允许使用聊天命令的玩家名；留空表示所有已认证玩家。</summary>
        public List<string> AllowedPlayers { get; set; } = new List<string>();

        /// <summary>聊天触发时是否广播命令反馈（关闭则只写控制台）。</summary>
        public bool ReplyInChat { get; set; } = true;
    }

    public sealed class CommentatorSettings
    {
        /// <summary>BDA 战况解说模式。默认开启；没有战斗事件时不会调用 AI。</summary>
        public bool Enabled { get; set; } = true;

        public int MinSecondsBetweenMessages { get; set; } = 20;
        public int MaxMessagesPerHour { get; set; } = 30;

        /// <summary>只有检测到战斗事件时才调用 AI（省 token，也避免没话找话）。</summary>
        public bool OnlyWhenEvents { get; set; } = true;

        /// <summary>事件在快照里保留多久。</summary>
        public int EventWindowSeconds { get; set; } = 60;

        /// <summary>两架 BDA 战机距离小于该值视为缠斗。</summary>
        public int DogfightDistanceM { get; set; } = 5000;

        public string SystemPrompt { get; set; } =
            "你是 KSP BDArmory 多人服务器的空战解说员。你会收到战况快照和 combatEvents 事件列表。" +
            "像电竞赛事解说一样，用简短、有画面感的中文播报击毁、重创、缠斗和武器信息。" +
            "只依据事件和遥测数据，不要编造击杀者、伤害来源或雷达锁定；数据不足时明确说无法确认。" +
            "每次 1-2 句，尽量不超过 100 字节（UTF-8），绝对不要超过 128 字节。";
    }

    public sealed class QaSettings
    {
        /// <summary>BDA 玩法问答：玩家用 !bda 提问，AI 广播回答。</summary>
        public bool Enabled { get; set; } = true;

        public string ChatCommand { get; set; } = "!bda";
        public int CooldownSeconds { get; set; } = 10;
        public int MaxPerHour { get; set; } = 30;

        public string SystemPrompt { get; set; } =
            "你是 KSP BDArmory 的玩法讲解员。玩家会问 BDA 的武器、雷达、导弹、装甲、战术或操作问题。" +
            "用简洁、准确、可操作的中文回答；不确定的版本差异要说明，不要编造具体数值。" +
            "只输出 JSON：{\"should_send\":true,\"message\":\"回答\"}。" +
            "回答尽量不超过 100 字节（UTF-8），绝对不要超过 128 字节。";
    }

    public sealed class TauntSettings
    {
        /// <summary>是否允许 AI 在战况解说里轻度嘲讽。</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>0=关闭，1=轻度调侃，2=辛辣，3=非常尖锐（仍禁止人身攻击/歧视/隐私）。</summary>
        public int Level { get; set; } = 3;
    }

    public sealed class BuildSettings
    {
        /// <summary>VAB/SPH 建造讲解师：玩家用 !ai 提问。</summary>
        public bool Enabled { get; set; } = true;

        public string ChatCommand { get; set; } = "!ai";
        public int CooldownSeconds { get; set; } = 10;
        public int MaxPerHour { get; set; } = 30;

        public string SystemPrompt { get; set; } =
            "你是 KSP 的建造工程师和讲解师。你会收到玩家当前在 VAB/SPH 里的飞船数据（editors）。" +
            "根据部件数、质量、造价、乘员、武器和主要部件，评价设计、指出问题、给出可操作建议。" +
            "只依据数据，不要编造；数据不足就明确说不知道。只输出 JSON：{\"should_send\":true,\"message\":\"回答\"}。" +
            "回答尽量不超过 100 字节（UTF-8），绝对不要超过 128 字节。";
    }

    public sealed class ContextSettings
    {
        /// <summary>同一玩家在 TTL 内的问答会作为同一段上下文发给 AI。</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>默认 300 秒 = 5 分钟。</summary>
        public int TtlSeconds { get; set; } = 300;

        /// <summary>最多保留多少条历史消息（user+assistant 合计）。</summary>
        public int MaxMessages { get; set; } = 8;
    }

    public sealed class ModCheckSettings
    {
        /// <summary>严格模组校验；客户端多一个/少一个都拒绝。</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>相对服务端根目录或绝对路径。</summary>
        public string ManifestPath { get; set; } = "Plugins/AiRelay/modlist.json";
    }

    public sealed class PersonalitySettings
    {
        /// <summary>把自定义人格附加到所有 AI 角色上。</summary>
        public bool Enabled { get; set; } = true;

        public string Name { get; set; } = "任务控制";

        /// <summary>自由文本人格设定，例如语气、口头禅、吐槽风格、禁用词。</summary>
        public string Prompt { get; set; } =
            "你说话像一位嘴毒但专业的飞行控制员：短句、冷幽默、偶尔阴阳怪气，但从不人身攻击。";
    }

    public sealed class FunSettings
    {
        public bool Enabled { get; set; } = true;
        public bool BlackBoxEnabled { get; set; } = true;
        public bool ProfilesEnabled { get; set; } = true;
        public bool BettingEnabled { get; set; } = true;

        /// <summary>新玩家初始金币。</summary>
        public int StartingBalance { get; set; } = 1000;
        public int MinBet { get; set; } = 10;
        public int MaxBet { get; set; } = 1000;

        /// <summary>押中后返还 = 下注 * 该倍数（包含本金）。</summary>
        public int PayoutMultiplier { get; set; } = 2;
        public int BetCooldownSeconds { get; set; } = 5;

        /// <summary>同一玩家两次黑匣子报告的最小间隔。</summary>
        public int BlackBoxCooldownSeconds { get; set; } = 25;

        /// <summary>相对 config.json 所在目录，或绝对路径。</summary>
        public string ProfileFile { get; set; } = "profiles.json";
    }
}
