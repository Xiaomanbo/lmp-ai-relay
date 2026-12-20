using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using LmpCommon.Message.Data.Chat;
using LmpCommon.Message.Data.Vessel;
using LmpCommon.Message.Data;
using LmpCommon.Message.Interface;
using LmpCommon.Message.Server;
using Server.Client;
using Server.Command;
using Server.Context;
using Server.Log;
using Server.Plugin;
using Server.Server;
using Server.Settings.Structures;
using Server.System;
using Server.System.Vessel.Classes;

namespace LmpAiRelay
{
    /// <summary>
    /// LMP 0.29.x 服务端插件：采集玩家飞船遥测 -> 交给 AI 判断 -> 按需输出到终端/游戏聊天。
    ///
    /// 设计约束：
    /// - OnUpdate 每 10ms 调用一次，绝不做网络请求；所有工作都在后台 Task 中。
    /// - 任何异常都只记录日志，不能让服务器崩溃。
    /// - API Key、频率限制、输出开关全部由 config.json 控制。
    /// </summary>
    public sealed class AiRelayPlugin : ILmpPlugin
    {
        private const string Tag = "[AiRelay]";

        private readonly AiClient _ai = new AiClient();
        private readonly ConcurrentDictionary<Guid, DateTime> _vesselActivity = new ConcurrentDictionary<Guid, DateTime>();
        private readonly ConcurrentDictionary<Guid, string> _vesselOwner = new ConcurrentDictionary<Guid, string>();

        private readonly object _stateLock = new object();
        private readonly Queue<DateTime> _apiCalls = new Queue<DateTime>();
        private readonly Queue<DateTime> _sentMessages = new Queue<DateTime>();
        private readonly List<string> _recentMessages = new List<string>();

        private readonly ConcurrentDictionary<Guid, string> _vesselNames = new ConcurrentDictionary<Guid, string>();
        private readonly ConcurrentDictionary<Guid, CombatState> _combatStates = new ConcurrentDictionary<Guid, CombatState>();
        private readonly List<CombatEventSnapshot> _combatEvents = new List<CombatEventSnapshot>();
        private readonly Dictionary<string, DateTime> _lastDogfightAt = new Dictionary<string, DateTime>();

        private readonly Queue<DateTime> _qaCalls = new Queue<DateTime>();
        private DateTime? _lastQaUtc;
        private readonly Queue<DateTime> _buildCalls = new Queue<DateTime>();
        private DateTime? _lastBuildUtc;
        private readonly ConversationMemory _memory = new ConversationMemory();
        private readonly PilotStore _pilots = new PilotStore();
        private readonly BlackBoxRecorder _blackBox = new BlackBoxRecorder();
        private readonly ConcurrentDictionary<string, DateTime> _lastBlackBoxReportUtc =
            new ConcurrentDictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<Guid, DateTime> _recentDeaths =
            new ConcurrentDictionary<Guid, DateTime>();
        private readonly ConcurrentDictionary<Guid, string> _vesselSituations =
            new ConcurrentDictionary<Guid, string>();
        private readonly ConcurrentDictionary<Guid, float> _vesselThrottle =
            new ConcurrentDictionary<Guid, float>();
        private readonly ConcurrentDictionary<Guid, DateTime> _lastTelemetryUtc =
            new ConcurrentDictionary<Guid, DateTime>();

        private readonly ConcurrentDictionary<Guid, BdaOperatorState> _bdaOperators =
            new ConcurrentDictionary<Guid, BdaOperatorState>();
        private readonly ConcurrentDictionary<Guid, BdaTargetState> _bdaTargets =
            new ConcurrentDictionary<Guid, BdaTargetState>();
        private readonly ConcurrentDictionary<Guid, DateTime> _lastBdaKill =
            new ConcurrentDictionary<Guid, DateTime>();
        private DateTime _lastBdaLogUtc = DateTime.MinValue;

        private readonly ConcurrentDictionary<string, EditorState> _editorStates =
            new ConcurrentDictionary<string, EditorState>();

        private ModManifest _modManifest;
        private string _modManifestPath;
        private bool _startupBdaTest;
        private string _startupBuildTestArgs;

        private PluginConfig _config = new PluginConfig();
        private string _configPath;
        private DateTime _configWriteUtc;
        private DateTime? _lastMessageUtc;
        private DateTime? _lastManualTriggerUtc;
        private CancellationTokenSource _cts;
        private Task _loop;
        private Func<string, bool> _consoleCommandFunc;
        private bool _consoleCommandRegistered;
        private Func<string, bool> _bdaCommandFunc;
        private bool _bdaCommandRegistered;
        private Func<string, bool> _bdaTestCommandFunc;
        private bool _bdaTestCommandRegistered;
        private Func<string, bool> _buildTestCommandFunc;
        private bool _buildTestCommandRegistered;

        public void OnServerStart()
        {
            TryEnableUtf8Console();

            try
            {
                _configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Plugins", "AiRelay", "config.json");
                var dir = Path.GetDirectoryName(_configPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                bool created;
                _config = PluginConfig.LoadOrCreate(_configPath, out created);
                _configWriteUtc = File.GetLastWriteTimeUtc(_configPath);

                ApplyStartupArguments();
                InitializeFunState();
                LoadModManifest();

                LunaLog.Info($"{Tag} 配置路径: {_configPath}" + (created ? "（已生成默认配置，请填写 API Key）" : ""));

                if (!_config.Enabled)
                {
                    LunaLog.Warning($"{Tag} 插件在配置中已禁用（enabled=false）");
                    return;
                }

                if (!_config.Output.Console && !_config.Output.GameChat)
                    LunaLog.Warning($"{Tag} output.console 和 output.gameChat 都为 false，AI 消息不会显示");

                UpdateConsoleCommandRegistration();

                var apiKey = _config.ResolveApiKey();
                if (string.IsNullOrWhiteSpace(apiKey) && !IsLocalUrl(_config.ResolveChatCompletionsUrl()))
                    LunaLog.Warning($"{Tag} 未配置 API Key：请填写 ai.apiKey，或设置环境变量 " +
                                    $"{_config.Ai.ApiKeyEnvironmentVariable}");

                _cts = new CancellationTokenSource();
                _loop = Task.Run(() => LoopAsync(_cts.Token));

                try
                {
                    LmpModInterface.UnregisterModHandler("BDACombat");
                    LmpModInterface.RegisterModHandler("BDACombat", OnBdaMessage);
                    LmpModInterface.UnregisterModHandler("EditorVAB");
                    LmpModInterface.RegisterModHandler("EditorVAB", OnEditorMessage);
                    LmpModInterface.UnregisterModHandler("ModCheck");
                    LmpModInterface.RegisterModHandler("ModCheck", OnModCheckMessage);
                    LmpModInterface.UnregisterModHandler("MechanicalFailure");
                    LmpModInterface.RegisterModHandler("MechanicalFailure", OnMechanicalFailureMessage);
                    LunaLog.Info($"{Tag} 已注册 BDACombat / EditorVAB / ModCheck / MechanicalFailure 客户端消息通道");
                }
                catch (Exception e)
                {
                    LunaLog.Warning($"{Tag} 注册客户端消息通道失败: {e.Message}");
                }

                LunaLog.Info($"{Tag} 已启动：每 {_config.CheckIntervalSeconds}s 检查一次，模型 {_config.Ai.Model}，接口 {_config.ResolveChatCompletionsUrl()}");

                ScheduleStartupTests();
            }
            catch (Exception e)
            {
                LunaLog.Error($"{Tag} 启动失败: {e}");
            }
        }

        private static void TryEnableUtf8Console()
        {
            try
            {
                var utf8 = new UTF8Encoding(false);
                Console.InputEncoding = utf8;
                Console.OutputEncoding = utf8;
                LunaLog.Info($"{Tag} 控制台编码已切换为 UTF-8");
            }
            catch (Exception e)
            {
                // 面板/管道 stdin 可能不允许改编码，保持原样
                LunaLog.Debug($"{Tag} 设置控制台 UTF-8 失败: {e.Message}");
            }
        }

        public void OnServerStop()
        {
            try
            {
                LmpModInterface.UnregisterModHandler("BDACombat");
                LmpModInterface.UnregisterModHandler("EditorVAB");
                LmpModInterface.UnregisterModHandler("ModCheck");
                LmpModInterface.UnregisterModHandler("MechanicalFailure");
                UnregisterConsoleCommand();
                _pilots.Save();
                _cts?.Cancel();
                _loop?.Wait(TimeSpan.FromSeconds(3));
            }
            catch (Exception e)
            {
                LunaLog.Debug($"{Tag} 停止时出现异常: {e.Message}");
            }
            finally
            {
                _cts?.Dispose();
                _cts = null;
                _loop = null;
                LunaLog.Info($"{Tag} 已停止");
            }
        }

        public void OnUpdate()
        {
            // 每 10ms 调用，保持为空；不要在这里做 I/O 或 HTTP。
        }

        public void OnClientConnect(ClientStructure client)
        {
        }

        public void OnClientAuthenticated(ClientStructure client)
        {
            try
            {
                LunaLog.Debug($"{Tag} 玩家已认证: {client?.PlayerName}");
            }
            catch
            {
                // ignored
            }
        }

        public void OnClientDisconnect(ClientStructure client)
        {
        }

        public void OnMessageReceived(ClientStructure client, IClientMessageBase messageData)
        {
            try
            {
                var data = messageData?.Data;

                // 建造讲解师：!ai <问题>；!ai force/status/help 仍交给战况触发命令。
                if (TryHandleBuildChat(client, data as ChatMsgData, messageData)) return;

                // BDA 玩法问答：!bda <问题>，拦截后广播回答。
                if (TryHandleQaChat(client, data as ChatMsgData, messageData)) return;

                // 服务器趣味功能：!profile / !top / !balance / !bet。
                if (TryHandleFunChat(client, data as ChatMsgData, messageData)) return;

                // 聊天命令 !ai：只接受已认证玩家本人发送的消息，并拦截，避免命令刷屏。
                if (data is ChatMsgData chat &&
                    client != null && client.Authenticated &&
                    !string.IsNullOrWhiteSpace(chat.Text) &&
                    string.Equals(chat.From, client.PlayerName, StringComparison.Ordinal))
                {
                    var trigger = _config.ManualTrigger;
                    if (trigger != null && trigger.Enabled && trigger.EnableChatCommand)
                    {
                        var command = string.IsNullOrWhiteSpace(trigger.ChatCommand) ? "!ai" : trigger.ChatCommand.Trim();
                        var text = chat.Text.Trim();

                        if (text.Equals(command, StringComparison.OrdinalIgnoreCase) ||
                            text.StartsWith(command + " ", StringComparison.OrdinalIgnoreCase))
                        {
                            messageData.Handled = true;
                            var args = text.Length > command.Length
                                ? text.Substring(command.Length).Trim()
                                : "";
                            HandleManualCommand(args, client, "chat");
                            return;
                        }
                    }
                }

                // 记录飞船最近一次遥测时间和驾驶员，用来判断“活动飞船”并标注归属。
                var vesselMsg = data as VesselBaseMsgData;
                if (vesselMsg == null) return;

                if (data is VesselUpdateMsgData update && !string.IsNullOrWhiteSpace(update.Name))
                    _vesselNames[vesselMsg.VesselId] = update.Name;
                if (data is VesselUpdateMsgData situationUpdate &&
                    !string.IsNullOrWhiteSpace(situationUpdate.Situation))
                    _vesselSituations[vesselMsg.VesselId] = situationUpdate.Situation;
                if (data is VesselFlightStateMsgData flightState)
                    _vesselThrottle[vesselMsg.VesselId] = flightState.MainThrottle;

                if (data is VesselRemoveMsgData remove)
                    HandleVesselRemoved(remove);

                var now = DateTime.UtcNow;
                _vesselActivity[vesselMsg.VesselId] = now;

                if (client != null && client.Authenticated && !string.IsNullOrWhiteSpace(client.PlayerName))
                    _vesselOwner[vesselMsg.VesselId] = client.PlayerName;

                if (data is VesselPositionMsgData position)
                    RecordBlackBoxTelemetry(vesselMsg.VesselId, position, client);
            }
            catch
            {
                // 遥测钩子必须绝对安静
            }
        }

        public void OnMessageSent(ClientStructure client, IServerMessageBase messageData)
        {
        }

        private async Task LoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                var seconds = Math.Max(5, _config.CheckIntervalSeconds);
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(seconds), token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                try
                {
                    ReloadConfigIfNeeded();
                    await RunCycleAsync(token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception e)
                {
                    LunaLog.Error($"{Tag} 轮询异常: {e}");
                }
            }
        }

        private async Task RunCycleAsync(
            CancellationToken token,
            bool manual = false,
            bool force = false,
            ClientStructure replyTo = null,
            string userInput = null)
        {
            var cfg = _config;
            if (!cfg.Enabled)
            {
                if (manual) Reply(replyTo, "插件已在配置中禁用");
                return;
            }

            var now = DateTime.UtcNow;
            var minSeconds = cfg.Commentator.Enabled
                ? cfg.Commentator.MinSecondsBetweenMessages
                : cfg.MinSecondsBetweenMessages;
            var maxMessages = cfg.Commentator.Enabled
                ? cfg.Commentator.MaxMessagesPerHour
                : cfg.MaxMessagesPerHour;

            lock (_stateLock)
            {
                Prune(_apiCalls, now);
                Prune(_sentMessages, now);

                if (!manual)
                {
                    if (cfg.OnlyWhenPlayersOnline && ServerContext.PlayerCount == 0) return;

                    if (_lastMessageUtc.HasValue &&
                        (now - _lastMessageUtc.Value).TotalSeconds < minSeconds)
                        return;
                }

                if (_apiCalls.Count >= cfg.MaxApiCallsPerHour)
                {
                    if (manual) Reply(replyTo, $"已达到每小时 API 调用上限（{cfg.MaxApiCallsPerHour}）");
                    return;
                }
            }

            var snapshot = BuildSnapshot(cfg, now, userInput);
            if (!manual && snapshot.Players.Count == 0 && cfg.OnlyWhenPlayersOnline) return;

            if (cfg.Commentator.Enabled && cfg.Commentator.OnlyWhenEvents &&
                snapshot.CombatEvents.Count == 0 && !manual && !force)
            {
                LunaLog.Debug($"{Tag} 解说模式：本轮没有战斗事件，跳过 AI 调用");
                return;
            }

            lock (_stateLock)
            {
                _apiCalls.Enqueue(now);
            }

            var decision = await _ai.AskAsync(cfg, snapshot, token, force).ConfigureAwait(false);
            ClearCombatEvents();

            if (!decision.ShouldSend)
            {
                var detail = string.IsNullOrWhiteSpace(decision.Error) ? "" : "（" + decision.Error + "）";
                if (!string.IsNullOrWhiteSpace(decision.Error) &&
                    !decision.Error.StartsWith("AI 决定不发送", StringComparison.Ordinal))
                    LunaLog.Warning($"{Tag} AI 未返回可发送消息: {decision.Error}");
                else
                    LunaLog.Debug($"{Tag} AI 判断此刻不需要发言");

                if (manual) Reply(replyTo, "AI 判断此刻不需要发言" + detail);
                return;
            }

            var message = (decision.Message ?? "").Trim();
            if (message.Length == 0)
            {
                if (manual) Reply(replyTo, "AI 返回了空消息");
                return;
            }

            lock (_stateLock)
            {
                Prune(_sentMessages, now);

                // force 模式是管理员手动测试，允许跳过“每小时上限/重复消息”限制。
                if (!force)
                {
                    if (_sentMessages.Count >= maxMessages)
                    {
                        LunaLog.Debug($"{Tag} 已达到每小时消息上限，丢弃本次消息");
                        if (manual) Reply(replyTo, $"已达到每小时消息上限（{maxMessages}）");
                        return;
                    }

                    if (_recentMessages.Any(m => SameMessage(m, message)))
                    {
                        LunaLog.Debug($"{Tag} 与最近消息重复，已丢弃");
                        if (manual) Reply(replyTo, "与最近消息重复，已丢弃");
                        return;
                    }
                }

                _sentMessages.Enqueue(now);
                _lastMessageUtc = now;
                _recentMessages.Add(message);
                if (_recentMessages.Count > 5) _recentMessages.RemoveAt(0);
            }

            Emit(cfg, message);
        }

        private ServerSnapshot BuildSnapshot(PluginConfig cfg, DateTime now, string userInput = null)
        {
            var snapshot = new ServerSnapshot
            {
                TimestampUtc = now.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture),
                PlayerCount = ServerContext.PlayerCount,
                UserInput = Clip(userInput, 300),
                CommentatorMode = cfg.Commentator.Enabled
            };

            try
            {
                snapshot.ServerName = GeneralSettings.SettingsStore.ServerName ?? "KSP Server";
            }
            catch
            {
                snapshot.ServerName = "KSP Server";
            }

            try
            {
                foreach (var client in ServerContext.Clients.Values)
                {
                    if (client == null || !client.Authenticated) continue;
                    snapshot.Players.Add(new PlayerSnapshot
                    {
                        Name = client.PlayerName ?? "Unknown",
                        Status = client.PlayerStatus?.StatusText,
                        Vessel = client.PlayerStatus?.VesselText
                    });
                }
            }
            catch (Exception e)
            {
                LunaLog.Debug($"{Tag} 读取玩家列表失败: {e.Message}");
            }

            var window = TimeSpan.FromSeconds(cfg.ActiveVesselWindowSeconds);
            var candidates = new List<VesselCandidate>();

            try
            {
                foreach (var pair in VesselStoreSystem.CurrentVessels)
                {
                    var id = pair.Key;
                    var vessel = pair.Value;
                    if (vessel == null) continue;

                    var type = Field(vessel, "type") ?? "Unknown";
                    if (IsExcluded(cfg, type)) continue;

                    var active = _vesselActivity.TryGetValue(id, out var seen) &&
                                 (now - seen) <= window;

                    // 插件刚加载、还没有任何遥测时，放宽一次；之后只发活动飞船。
                    if (cfg.OnlyActiveVessels && _vesselActivity.Count > 0 && !active) continue;

                    var owner = _vesselOwner.TryGetValue(id, out var playerName) ? playerName : null;

                    BdaOperatorState bda = null;
                    if (_bdaOperators.TryGetValue(id, out var reported) &&
                        (now - reported.LastSeenUtc).TotalSeconds < 20)
                        bda = reported;

                    if (bda != null && !string.IsNullOrWhiteSpace(bda.Controller))
                        owner = bda.Controller;

                    var info = new VesselSnapshot
                    {
                        Id = id.ToString(),
                        Name = Field(vessel, "name") ?? "Unnamed",
                        Type = type,
                        Owner = owner,
                        Body = SafeBody(vessel),
                        Situation = Field(vessel, "sit") ?? Field(vessel, "situation"),
                        Active = active,
                        PartCount = SafePartCount(vessel),
                        AltitudeM = Round(Number(Field(vessel, "alt")), 1),
                        Latitude = Round(Number(Field(vessel, "lat")), 5),
                        Longitude = Round(Number(Field(vessel, "lon")), 5),
                        DistanceTravelledM = Round(Number(Field(vessel, "distanceTraveled")), 1),
                        SemiMajorAxisM = Round(Number(Orbit(vessel, "SMA")), 1),
                        Eccentricity = Round(Number(Orbit(vessel, "ECC")), 5),
                        InclinationDeg = Round(Number(Orbit(vessel, "INC")), 3),
                        ArgumentOfPeriapsisDeg = Round(Number(Orbit(vessel, "LPE")), 3),
                        LongitudeOfAscendingNodeDeg = Round(Number(Orbit(vessel, "LAN")), 3),
                        MeanAnomalyDeg = Round(Number(Orbit(vessel, "MNA")), 3)
                    };

                    if (bda != null)
                    {
                        info.BdaConnected = true;
                        info.Operator = bda.Controller;
                        info.BdaTarget = bda.TargetName;
                        info.BdaFiring = bda.Firing;
                        info.BdaUnderAttack = bda.UnderAttack;
                        info.BdaHp = Math.Round(bda.Hp, 1);
                        info.BdaMaxHp = Math.Round(bda.MaxHp, 1);
                        if (bda.PartCount > 0) info.PartCount = bda.PartCount;
                        if (string.IsNullOrWhiteSpace(info.Weapons) && !string.IsNullOrWhiteSpace(bda.Weapons))
                            info.Weapons = bda.Weapons;
                    }

                    if (cfg.Commentator.Enabled)
                        AnalyzeCombat(vessel, info);

                    candidates.Add(new VesselCandidate(info, active, owner != null));
                }
            }
            catch (Exception e)
            {
                LunaLog.Debug($"{Tag} 读取飞船列表失败: {e.Message}");
            }

            snapshot.Vessels = candidates
                .OrderByDescending(c => c.Info.Active)
                .ThenByDescending(c => c.HasOwner)
                .ThenBy(c => c.Info.Name, StringComparer.OrdinalIgnoreCase)
                .Take(cfg.MaxVessels)
                .Select(c => c.Info)
                .ToList();

            if (cfg.Commentator.Enabled)
                DetectCombatEvents(snapshot, now, cfg);

            snapshot.Editors = _editorStates.Values
                .Where(e => (now - e.LastSeenUtc).TotalSeconds < 15)
                .OrderBy(e => e.Player, StringComparer.OrdinalIgnoreCase)
                .Select(e => new EditorSnapshot
                {
                    Player = e.Player,
                    Facility = e.Facility,
                    CraftName = e.CraftName,
                    PartCount = e.PartCount,
                    Mass = Math.Round(e.Mass, 2),
                    Cost = Math.Round(e.Cost, 1),
                    Crew = e.Crew,
                    Weapons = e.Weapons,
                    TopParts = e.TopParts
                })
                .ToList();

            lock (_stateLock)
            {
                snapshot.RecentMessages = _recentMessages.ToList();
                snapshot.SecondsSinceLastMessage = _lastMessageUtc.HasValue
                    ? (int)Math.Max(0, (now - _lastMessageUtc.Value).TotalSeconds)
                    : -1;
            }

            CleanupActivity(now, cfg.ActiveVesselWindowSeconds);
            return snapshot;
        }

        private void Emit(PluginConfig cfg, string message)
        {
            // 防止 AI 输出换行/控制字符污染日志或聊天窗口。
            message = string.Join(" ", (message ?? "")
                .Split(new[] { '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries)).Trim();
            if (message.Length == 0) return;

            var prefix = string.IsNullOrWhiteSpace(cfg.Output.Prefix) ? "[AI]" : cfg.Output.Prefix.Trim();
            var text = (prefix + " " + message).Trim();

            if (cfg.Output.Console)
            {
                var maxChars = Math.Max(40, cfg.Output.MaxMessageLength);
                var consoleText = text.Length > maxChars ? text.Substring(0, maxChars - 1) + "…" : text;
                LunaLog.Normal(consoleText);
            }

            if (cfg.Output.GameChat)
            {
                // LMP 聊天单条约 128 字节；按 UTF-8 字节拆分，保证每一条都不超限。
                BroadcastChatText(text);
            }
        }

        /// <summary>
        /// 和服务器 /say 一样：广播给所有客户端，不走私聊。
        /// </summary>
        private void BroadcastChatText(string text)
        {
            var maxBytes = Math.Max(32, _config.Output.MaxMessageBytes);
            foreach (var chunk in MessageSplitter.SplitByUtf8Bytes(text, maxBytes))
                BroadcastToGameChat(chunk);
        }

        private static void BroadcastToGameChat(string text)
        {
            try
            {
                if (!ServerContext.ServerRunning) return;

                var data = ServerContext.ServerMessageFactory.CreateNewMessageData<ChatMsgData>();
                var from = GeneralSettings.SettingsStore.ConsoleIdentifier;
                data.From = string.IsNullOrWhiteSpace(from) ? "AI" : from;
                data.Text = text;
                MessageQueuer.SendToAllClients<ChatSrvMsg>(data);

                LunaLog.Debug($"{Tag} 已广播到游戏聊天: {text}");
            }
            catch (Exception e)
            {
                LunaLog.Error($"{Tag} 广播游戏聊天失败: {e.Message}");
            }
        }

        private void UpdateConsoleCommandRegistration()
        {
            try
            {
                var trigger = _config.ManualTrigger;
                var aiWanted = _config.Enabled && trigger != null && trigger.Enabled && trigger.EnableConsoleCommand;

                if (aiWanted && !_consoleCommandRegistered)
                {
                    _consoleCommandFunc = OnConsoleAiCommand;
                    var definition = new CommandDefinition(
                        "ai",
                        _consoleCommandFunc,
                        "Ask LmpAiRelay to evaluate now. Usage: /ai [force] [text] | /ai status");

                    if (CommandHandler.Commands.TryAdd("ai", definition))
                    {
                        _consoleCommandRegistered = true;
                        LunaLog.Info($"{Tag} 已注册控制台命令 /ai（/ai force 强制发言，/ai status 查看状态）");
                    }
                    else
                    {
                        LunaLog.Warning($"{Tag} 控制台命令 /ai 已被其他插件占用，聊天命令仍可用");
                    }
                }
                else if (!aiWanted && _consoleCommandRegistered)
                {
                    RemoveConsoleCommand("ai", _consoleCommandFunc);
                    _consoleCommandRegistered = false;
                    _consoleCommandFunc = null;
                }

                var qaWanted = _config.Enabled && _config.Qa != null && _config.Qa.Enabled;
                if (qaWanted && !_bdaCommandRegistered)
                {
                    _bdaCommandFunc = OnConsoleBdaCommand;
                    var definition = new CommandDefinition(
                        "bda",
                        _bdaCommandFunc,
                        "Ask the BDArmory coach a question. Usage: /bda <question>");

                    if (CommandHandler.Commands.TryAdd("bda", definition))
                    {
                        _bdaCommandRegistered = true;
                        LunaLog.Info($"{Tag} 已注册控制台命令 /bda（BDA 玩法问答）");
                    }
                    else
                    {
                        LunaLog.Warning($"{Tag} 控制台命令 /bda 已被其他插件占用，聊天命令仍可用");
                    }
                }
                else if (!qaWanted && _bdaCommandRegistered)
                {
                    RemoveConsoleCommand("bda", _bdaCommandFunc);
                    _bdaCommandRegistered = false;
                    _bdaCommandFunc = null;
                }

                if (!_bdaTestCommandRegistered)
                {
                    _bdaTestCommandFunc = OnConsoleBdaTestCommand;
                    var definition = new CommandDefinition(
                        "bdatest",
                        _bdaTestCommandFunc,
                        "Inject a fake BDACombat kill packet. Usage: /bdatest [player]");

                    if (CommandHandler.Commands.TryAdd("bdatest", definition))
                    {
                        _bdaTestCommandRegistered = true;
                        LunaLog.Info($"{Tag} 已注册测试命令 /bdatest");
                    }
                }

                if (!_buildTestCommandRegistered)
                {
                    _buildTestCommandFunc = OnConsoleBuildTestCommand;
                    var definition = new CommandDefinition(
                        "buildtest",
                        _buildTestCommandFunc,
                        "Inject a fake VAB/SPH craft. Usage: /buildtest [vab|sph] [bad|medium|good]");

                    if (CommandHandler.Commands.TryAdd("buildtest", definition))
                    {
                        _buildTestCommandRegistered = true;
                        LunaLog.Info($"{Tag} 已注册测试命令 /buildtest");
                    }
                }
            }
            catch (Exception e)
            {
                LunaLog.Debug($"{Tag} 注册控制台命令失败: {e.Message}");
            }
        }

        private static void RemoveConsoleCommand(string name, Func<string, bool> handler)
        {
            try
            {
                if (CommandHandler.Commands.TryGetValue(name, out var existing) &&
                    existing.Func == handler)
                    CommandHandler.Commands.TryRemove(name, out _);
            }
            catch
            {
                // ignored
            }
        }

        private void UnregisterConsoleCommand()
        {
            RemoveConsoleCommand("ai", _consoleCommandFunc);
            RemoveConsoleCommand("bda", _bdaCommandFunc);
            RemoveConsoleCommand("bdatest", _bdaTestCommandFunc);
            RemoveConsoleCommand("buildtest", _buildTestCommandFunc);
            _consoleCommandRegistered = false;
            _consoleCommandFunc = null;
            _bdaCommandRegistered = false;
            _bdaCommandFunc = null;
            _bdaTestCommandRegistered = false;
            _bdaTestCommandFunc = null;
            _buildTestCommandRegistered = false;
            _buildTestCommandFunc = null;
        }

        private bool OnConsoleAiCommand(string args)
        {
            HandleManualCommand(args, null, "console");
            return true;
        }

        private bool OnConsoleBdaCommand(string args)
        {
            HandleQaQuestion(args, null, "console");
            return true;
        }

        private bool OnConsoleBdaTestCommand(string args)
        {            try
            {
                var player = string.IsNullOrWhiteSpace(args) ? "TestPilot" : args.Trim();
                var attackerId = Guid.NewGuid();
                var targetId = Guid.NewGuid();

                var operatorPacket = BuildBdaOperatorPacket(
                    attackerId, "Test Attacker", player, Guid.Empty, "", true, 100f, 100f, 42, "机炮x2");
                OnBdaMessage(null, operatorPacket, operatorPacket.Length);

                var victimPacket = BuildBdaOperatorPacket(
                    targetId, "Target Dummy", "TestVictim", Guid.Empty, "", false, 1f, 1f, 10, "");
                OnBdaMessage(null, victimPacket, victimPacket.Length);

                var killPacket = BuildBdaKillPacket(
                    targetId, "Target Dummy", attackerId, "Destroyed", "20mm");
                OnBdaMessage(null, killPacket, killPacket.Length);

                LunaLog.Normal($"{Tag} 已注入伪造 BDA 数据：{player} 击毁 Target Dummy");

                var cts = _cts;
                if (cts != null)
                {
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            await RunCycleAsync(cts.Token, true, true, null, null).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException)
                        {
                        }
                        catch (Exception e)
                        {
                            LunaLog.Error($"{Tag} 测试解说失败: {e}");
                        }
                    });
                }

                return true;
            }
            catch (Exception e)
            {
                LunaLog.Error($"{Tag} 注入测试数据失败: {e}");
                return false;
            }
        }

        private bool OnConsoleBuildTestCommand(string args)
        {
            try
            {
                var tokens = (args ?? "").ToLowerInvariant()
                    .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

                var facility = "VAB";
                var quality = "medium";
                foreach (var token in tokens)
                {
                    if (token == "vab" || token == "sph") facility = token.ToUpperInvariant();
                    else if (token == "bad" || token == "medium" || token == "good") quality = token;
                }

                var state = new EditorState
                {
                    Player = "TestBuilder",
                    Facility = facility,
                    LastSeenUtc = DateTime.UtcNow
                };

                if (quality == "bad")
                {
                    state.CraftName = "Probe Only";
                    state.PartCount = 1;
                    state.Mass = 0.05f;
                    state.Cost = 300f;
                    state.Crew = 0;
                    state.Weapons = "";
                    state.TopParts = "probeCoreOcto";
                }
                else if (quality == "good")
                {
                    state.CraftName = "Complete Fighter";
                    state.PartCount = 80;
                    state.Mass = 32.5f;
                    state.Cost = 95000f;
                    state.Crew = 2;
                    state.Weapons = "ModuleWeaponx4, MissileLauncherx2, MissileFirex1";
                    state.TopParts = "wingx8, fuelTankx6, enginex2, intakex3, weaponMountx4";
                }
                else
                {
                    state.CraftName = "Basic Rocket";
                    state.PartCount = 15;
                    state.Mass = 6.5f;
                    state.Cost = 18000f;
                    state.Crew = 1;
                    state.Weapons = "ModuleWeaponx1";
                    state.TopParts = "fuelTankx3, enginex1, decouplerx2, wingx4";
                }

                _editorStates["TestBuilder"] = state;
                LunaLog.Normal($"{Tag} 已注入伪造建造数据：{facility} / {quality} / {state.CraftName}");
                HandleBuildQuestion($"请评价这架 {facility} 飞船的建造质量。", null, "console", true);
                return true;
            }
            catch (Exception e)
            {
                LunaLog.Error($"{Tag} 注入建造测试数据失败: {e}");
                return false;
            }
        }

        private static byte[] BuildBdaOperatorPacket(
            Guid vesselId,
            string vesselName,
            string controller,
            Guid targetId,
            string targetName,
            bool firing,
            float hp,
            float maxHp,
            int partCount,
            string weapons)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                writer.Write((byte)1);
                writer.Write((byte)1);
                writer.Write(vesselId.ToByteArray());
                writer.Write(vesselName ?? "");
                writer.Write(controller ?? "");
                writer.Write("");
                writer.Write("");
                writer.Write(targetId.ToByteArray());
                writer.Write(targetName ?? "");
                writer.Write(false);
                writer.Write(firing);
                writer.Write(hp);
                writer.Write(maxHp);
                writer.Write(partCount);
                writer.Write(weapons ?? "");
                writer.Flush();
                return stream.ToArray();
            }
        }

        private static byte[] BuildBdaKillPacket(
            Guid vesselId,
            string vesselName,
            Guid attackerId,
            string reason,
            string weapon)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.UTF8))
            {
                writer.Write((byte)1);
                writer.Write((byte)3);
                writer.Write(vesselId.ToByteArray());
                writer.Write(vesselName ?? "");
                writer.Write(attackerId.ToByteArray());
                writer.Write(reason ?? "");
                writer.Write(weapon ?? "");
                writer.Flush();
                return stream.ToArray();
            }
        }

        private void InitializeFunState()
        {
            try
            {
                if (!_config.Fun.Enabled) return;

                var baseDir = Path.GetDirectoryName(_configPath) ?? AppDomain.CurrentDomain.BaseDirectory;
                var file = _config.Fun.ProfileFile;
                if (!Path.IsPathRooted(file)) file = Path.Combine(baseDir, file);

                _pilots.Configure(file, _config.Fun.StartingBalance, _config.Fun.MinBet,
                    _config.Fun.MaxBet, _config.Fun.PayoutMultiplier, _config.Fun.BetCooldownSeconds);
                _pilots.Load();
                LunaLog.Info($"{Tag} 趣味功能已加载档案: {file}");
            }
            catch (Exception e)
            {
                LunaLog.Warning($"{Tag} 初始化趣味功能失败: {e.Message}");
            }
        }

        private bool TryHandleFunChat(ClientStructure client, ChatMsgData chat, IClientMessageBase messageData)
        {
            if (client == null || !client.Authenticated || chat == null ||
                string.IsNullOrWhiteSpace(chat.Text)) return false;
            if (!string.Equals(chat.From, client.PlayerName, StringComparison.Ordinal)) return false;

            var text = chat.Text.Trim();
            var space = text.IndexOf(' ');
            var command = (space < 0 ? text : text.Substring(0, space)).ToLowerInvariant();
            if (command != "!profile" && command != "!top" && command != "!bet" && command != "!balance")
                return false;

            messageData.Handled = true;
            var args = space < 0 ? "" : text.Substring(space + 1).Trim();

            if (!_config.Fun.Enabled)
            {
                FunReply("趣味功能已关闭");
                return true;
            }

            try
            {
                switch (command)
                {
                    case "!profile":
                        HandleProfileCommand(client, args);
                        break;
                    case "!top":
                        HandleTopCommand();
                        break;
                    case "!balance":
                        HandleBalanceCommand(client);
                        break;
                    case "!bet":
                        HandleBetCommand(client, args);
                        break;
                }
            }
            catch (Exception e)
            {
                LunaLog.Warning($"{Tag} 趣味命令失败: {e.Message}");
                FunReply("命令处理失败");
            }

            return true;
        }

        private void FunReply(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            var prefix = string.IsNullOrWhiteSpace(_config.Output.Prefix) ? "[AI]" : _config.Output.Prefix.Trim();
            BroadcastChatText(prefix + " " + text);
        }

        private void HandleProfileCommand(ClientStructure client, string args)
        {
            if (!_config.Fun.ProfilesEnabled)
            {
                FunReply("飞行员档案已关闭");
                return;
            }

            var self = client.PlayerName;
            var target = string.IsNullOrWhiteSpace(args) ? self : args.Trim();
            var profile = string.Equals(target, self, StringComparison.OrdinalIgnoreCase)
                ? _pilots.GetOrCreate(target)
                : _pilots.Get(target);

            if (profile == null)
            {
                FunReply($"没有找到玩家 {target} 的档案。");
                return;
            }

            var weapon = profile.WeaponKills != null && profile.WeaponKills.Count > 0
                ? profile.WeaponKills.OrderByDescending(p => p.Value).First().Key
                : "暂无";
            var callsign = string.IsNullOrWhiteSpace(profile.Callsign) ? "试飞员" : profile.Callsign;
            var craft = string.IsNullOrWhiteSpace(profile.LastCraft) ? "暂无" : profile.LastCraft;

            FunReply($"{profile.Name} | 外号: {callsign} | 击杀 {profile.Kills} / 死亡 {profile.Deaths} / 坠机 {profile.Crashes} | " +
                     $"常用: {weapon} | 最近: {craft}");
        }

        private void HandleTopCommand()
        {
            if (!_config.Fun.ProfilesEnabled)
            {
                FunReply("飞行员档案已关闭");
                return;
            }

            var top = _pilots.Top(5);
            if (top.Count == 0)
            {
                FunReply("还没有飞行员记录。");
                return;
            }

            var text = string.Join("; ", top.Select(p => $"{p.Name} {p.Kills}杀/{p.Deaths}死"));
            FunReply("击杀榜: " + text);
        }

        private void HandleBalanceCommand(ClientStructure client)
        {
            if (!_config.Fun.BettingEnabled)
            {
                FunReply("押注功能已关闭");
                return;
            }

            var profile = _pilots.GetOrCreate(client.PlayerName);
            var bet = string.IsNullOrWhiteSpace(profile.ActiveBetTarget)
                ? "未下注"
                : $"已押 {profile.ActiveBetAmount} 在 {profile.ActiveBetTarget}";
            FunReply($"{profile.Name} 金币: {profile.Balance} | {bet}");
        }

        private void HandleBetCommand(ClientStructure client, string args)
        {
            if (!_config.Fun.BettingEnabled)
            {
                FunReply("押注功能已关闭");
                return;
            }

            if (string.IsNullOrWhiteSpace(args))
            {
                FunReply("用法: !bet <玩家> <金额>，或 !bet cancel");
                return;
            }

            var parts = args.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 1 && parts[0].Equals("cancel", StringComparison.OrdinalIgnoreCase))
            {
                string message;
                _pilots.CancelBet(client.PlayerName, out message);
                FunReply(message);
                return;
            }

            int amount;
            if (parts.Length < 2 || !int.TryParse(parts[parts.Length - 1], out amount))
            {
                FunReply("用法: !bet <玩家> <金额>，或 !bet cancel");
                return;
            }

            var target = string.Join(" ", parts.Take(parts.Length - 1).ToArray());
            if (string.IsNullOrWhiteSpace(target) || target.Contains("!"))
            {
                FunReply("玩家名无效。");
                return;
            }

            var targetKnown = _pilots.Has(target) || IsOnlinePlayer(target);
            if (!targetKnown)
            {
                FunReply($"没有找到玩家 {target}。");
                return;
            }

            string betMessage;
            if (!_pilots.PlaceBet(client.PlayerName, target, amount, out betMessage))
            {
                FunReply(betMessage);
                return;
            }

            FunReply(betMessage);
        }

        private static bool IsOnlinePlayer(string name)
        {
            try
            {
                return ServerContext.Clients.Values.Any(c =>
                    c != null && c.Authenticated &&
                    string.Equals(c.PlayerName, name, StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                return false;
            }
        }

        private void RecordBlackBoxTelemetry(Guid vesselId, VesselPositionMsgData position, ClientStructure client)
        {
            if (!_config.Fun.Enabled || !_config.Fun.BlackBoxEnabled) return;

            string player = null;
            if (client != null && client.Authenticated && !string.IsNullOrWhiteSpace(client.PlayerName))
                player = client.PlayerName;
            if (string.IsNullOrWhiteSpace(player))
                _vesselOwner.TryGetValue(vesselId, out player);
            if (string.IsNullOrWhiteSpace(player)) return;

            var now = DateTime.UtcNow;
            DateTime last;
            if (_lastTelemetryUtc.TryGetValue(vesselId, out last) &&
                (now - last).TotalMilliseconds < 500) return;
            _lastTelemetryUtc[vesselId] = now;

            var altitude = position.LatLonAlt != null && position.LatLonAlt.Length >= 3
                ? position.LatLonAlt[2]
                : 0;
            var speed = 0.0;
            if (position.VelocityVector != null && position.VelocityVector.Length >= 3)
            {
                var vx = position.VelocityVector[0];
                var vy = position.VelocityVector[1];
                var vz = position.VelocityVector[2];
                speed = Math.Sqrt(vx * vx + vy * vy + vz * vz);
            }

            string vesselName;
            if (!_vesselNames.TryGetValue(vesselId, out vesselName)) vesselName = "未知飞船";

            var parts = 0;
            var hp = 0.0;
            BdaOperatorState bda;
            if (_bdaOperators.TryGetValue(vesselId, out bda) &&
                (now - bda.LastSeenUtc).TotalSeconds < 20)
            {
                parts = bda.PartCount;
                hp = bda.Hp;
            }

            string situation;
            if (!_vesselSituations.TryGetValue(vesselId, out situation)) situation = "";
            float throttle;
            _vesselThrottle.TryGetValue(vesselId, out throttle);

            _blackBox.Add(player, new BlackBoxSample
            {
                TimeUtc = now.ToString("o"),
                Vessel = vesselName,
                Body = position.BodyName ?? "",
                Situation = situation,
                AltitudeM = altitude,
                SpeedMps = speed,
                Throttle = throttle,
                Parts = parts,
                Hp = hp
            });
        }

        private void RegisterDeath(Guid vesselId, string victim, string vesselName, string killer,
            string weapon, string reason, bool isCrash)
        {
            if (string.IsNullOrWhiteSpace(victim)) return;

            var now = DateTime.UtcNow;
            if (vesselId != Guid.Empty)
            {
                DateTime last;
                if (_recentDeaths.TryGetValue(vesselId, out last) &&
                    (now - last).TotalSeconds < 10) return;
                _recentDeaths[vesselId] = now;
            }

            var cfg = _config;
            if (!cfg.Fun.Enabled) return;

            if (cfg.Fun.ProfilesEnabled)
                _pilots.RecordDeath(victim, killer, weapon, vesselName, isCrash);

            if (cfg.Fun.BettingEnabled && !string.IsNullOrWhiteSpace(killer) &&
                !string.Equals(killer, victim, StringComparison.OrdinalIgnoreCase))
            {
                var settled = _pilots.SettleBets(killer);
                if (settled.Count > 0)
                {
                    var summary = string.Join(", ", settled.Select(s => $"{s.Player} +{s.Payout}").ToArray());
                    FunReply($"押注结算：{killer} 拿下人头，{summary}");
                }
            }

            if (cfg.Fun.BlackBoxEnabled)
                ScheduleBlackBox(cfg, victim, vesselId, vesselName, killer, weapon, reason);
        }

        private void ScheduleBlackBox(PluginConfig cfg, string victim, Guid vesselId, string vesselName,
            string killer, string weapon, string reason)
        {
            var now = DateTime.UtcNow;
            DateTime last;
            if (_lastBlackBoxReportUtc.TryGetValue(victim, out last) &&
                (now - last).TotalSeconds < cfg.Fun.BlackBoxCooldownSeconds) return;
            _lastBlackBoxReportUtc[victim] = now;

            var recent = new List<string>();
            lock (_stateLock)
            {
                recent = _combatEvents
                    .Where(e => string.Equals(e.Target, vesselName, StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(e.Actor, victim, StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(e.Target, victim, StringComparison.OrdinalIgnoreCase))
                    .Select(e => $"{e.TimeUtc} {e.Type}: {e.Actor ?? "?"} -> {e.Target ?? "?"} {e.Detail}")
                    .TakeLast(8)
                    .ToList();
            }

            var report = _blackBox.Build(victim, vesselId.ToString(), vesselName, killer, weapon, reason, recent);
            var cts = _cts;
            if (cts == null) return;

            _ = Task.Run(async () =>
            {
                try
                {
                    var snapshot = new ServerSnapshot
                    {
                        ServerName = "",
                        PlayerCount = ServerContext.PlayerCount,
                        BlackBox = report
                    };
                    var decision = await _ai.AskAsync(cfg, snapshot, cts.Token, true, false, false, null, true)
                        .ConfigureAwait(false);
                    if (decision.ShouldSend && !string.IsNullOrWhiteSpace(decision.Message))
                        Emit(cfg, decision.Message);
                }
                catch (OperationCanceledException)
                {
                }
                catch (Exception e)
                {
                    LunaLog.Debug($"{Tag} 黑匣子报告失败: {e.Message}");
                }
            });
        }

        private string ResolveVesselOwner(Guid vesselId)
        {
            if (vesselId == Guid.Empty) return null;
            BdaOperatorState bda;
            if (_bdaOperators.TryGetValue(vesselId, out bda) &&
                !string.IsNullOrWhiteSpace(bda.Controller))
                return bda.Controller;

            string owner;
            return _vesselOwner.TryGetValue(vesselId, out owner) ? owner : null;
        }

        private static bool IsCrashReason(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason)) return false;
            var text = reason.ToLowerInvariant();
            return text.Contains("crash") || text.Contains("ground") || text.Contains("impact") ||
                   text.Contains("splash") || text.Contains("terrain") || text.Contains("runway") ||
                   text.Contains("reentry");
        }

        private bool TryHandleBuildChat(ClientStructure client, ChatMsgData chat, IClientMessageBase messageData)
        {
            try
            {
                var build = _config.Build;
                if (build == null || !build.Enabled || chat == null || client == null || !client.Authenticated)
                    return false;
                if (string.IsNullOrWhiteSpace(chat.Text) ||
                    !string.Equals(chat.From, client.PlayerName, StringComparison.Ordinal))
                    return false;

                var command = string.IsNullOrWhiteSpace(build.ChatCommand) ? "!ai" : build.ChatCommand.Trim();
                var text = chat.Text.Trim();
                if (!text.Equals(command, StringComparison.OrdinalIgnoreCase) &&
                    !text.StartsWith(command + " ", StringComparison.OrdinalIgnoreCase))
                    return false;

                var args = text.Length > command.Length ? text.Substring(command.Length).Trim() : "";
                if (args.StartsWith("force", StringComparison.OrdinalIgnoreCase) ||
                    args.Equals("status", StringComparison.OrdinalIgnoreCase) ||
                    args.Equals("help", StringComparison.OrdinalIgnoreCase))
                    return false;

                messageData.Handled = true;
                HandleBuildQuestion(args, client, "chat", false);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private void HandleBuildQuestion(string question, ClientStructure client, string source, bool force)
        {
            try
            {
                var cfg = _config;
                var build = cfg.Build;

                if (!cfg.Enabled || build == null || !build.Enabled)
                {
                    Reply(client, "建造问答已在配置中禁用");
                    return;
                }

                var now = DateTime.UtcNow;
                var hasEditor = _editorStates.Values.Any(e => (now - e.LastSeenUtc).TotalSeconds < 15);
                if (!hasEditor)
                {
                    question = (question ?? "").Trim();
                    if (question.Length == 0)
                    {
                        Reply(client, "当前没有编辑器数据；纯聊天请使用 !ai <内容>，例如 !ai 你好");
                        return;
                    }

                    HandleChatQuestion(question, client, source, force);
                    return;
                }

                question = (question ?? "").Trim();
                if (question.Length == 0) question = "请分析我当前在 VAB/SPH 里的飞船设计。";

                if (!force)
                {
                    lock (_stateLock)
                    {
                        Prune(_buildCalls, now);

                        if (_lastBuildUtc.HasValue &&
                            (now - _lastBuildUtc.Value).TotalSeconds < build.CooldownSeconds)
                        {
                            var remain = build.CooldownSeconds - (now - _lastBuildUtc.Value).TotalSeconds;
                            Reply(client, $"建造问答冷却中，还需 {Math.Ceiling(remain)} 秒");
                            return;
                        }

                        if (_buildCalls.Count >= build.MaxPerHour)
                        {
                            Reply(client, $"已达到每小时建造问答上限（{build.MaxPerHour}）");
                            return;
                        }

                        _buildCalls.Enqueue(now);
                        _lastBuildUtc = now;
                    }
                }

                var cts = _cts;
                if (cts == null)
                {
                    Reply(client, "插件未运行");
                    return;
                }

                LunaLog.Debug($"{Tag} 建造问答（来源={source}）: {question}");

                _ = Task.Run(async () =>
                {
                    try
                    {
                        var snapshot = BuildSnapshot(cfg, now, question);
                        var key = MemoryKey(client, "build");
                        var history = cfg.Context.Enabled
                            ? _memory.Get(key, cfg.Context.TtlSeconds, cfg.Context.MaxMessages)
                            : null;

                        var decision = await _ai.AskAsync(cfg, snapshot, cts.Token, true, false, true, history)
                            .ConfigureAwait(false);

                        if (!decision.ShouldSend || string.IsNullOrWhiteSpace(decision.Message))
                        {
                            LunaLog.Warning($"{Tag} 建造问答失败: {decision.Error}");
                            Reply(client, "建造问答失败: " + (decision.Error ?? "AI 未返回内容"));
                            return;
                        }

                        if (cfg.Context.Enabled)
                            _memory.Append(key, question, decision.Message,
                                cfg.Context.TtlSeconds, cfg.Context.MaxMessages);

                        Emit(cfg, decision.Message);
                    }
                    catch (OperationCanceledException)
                    {
                    }
                    catch (Exception e)
                    {
                        LunaLog.Error($"{Tag} 建造问答异常: {e}");
                        Reply(client, "建造问答异常: " + e.Message);
                    }
                });
            }
            catch (Exception e)
            {
                LunaLog.Error($"{Tag} 处理建造问答失败: {e}");
                Reply(client, "建造问答失败: " + e.Message);
            }
        }

        private void HandleChatQuestion(string question, ClientStructure client, string source, bool force)
        {
            try
            {
                var cfg = _config;
                var build = cfg.Build;
                if (!cfg.Enabled)
                {
                    Reply(client, "插件已在配置中禁用");
                    return;
                }

                question = (question ?? "").Trim();
                if (question.Length == 0)
                {
                    Reply(client, "请在 !ai 后面加上要聊的内容，例如 !ai 你好");
                    return;
                }

                var now = DateTime.UtcNow;
                if (!force)
                {
                    lock (_stateLock)
                    {
                        Prune(_buildCalls, now);
                        if (_lastBuildUtc.HasValue &&
                            (now - _lastBuildUtc.Value).TotalSeconds < build.CooldownSeconds)
                        {
                            var remain = build.CooldownSeconds - (now - _lastBuildUtc.Value).TotalSeconds;
                            Reply(client, $"对话冷却中，还需 {Math.Ceiling(remain)} 秒");
                            return;
                        }

                        if (_buildCalls.Count >= build.MaxPerHour)
                        {
                            Reply(client, $"已达到每小时对话上限（{build.MaxPerHour}）");
                            return;
                        }

                        _buildCalls.Enqueue(now);
                        _lastBuildUtc = now;
                    }
                }

                var cts = _cts;
                if (cts == null)
                {
                    Reply(client, "插件未运行");
                    return;
                }

                LunaLog.Debug($"{Tag} 自由对话（来源={source}）: {question}");

                _ = Task.Run(async () =>
                {
                    try
                    {
                        var snapshot = BuildSnapshot(cfg, now, question);
                        var key = MemoryKey(client, "chat");
                        var history = cfg.Context.Enabled
                            ? _memory.Get(key, cfg.Context.TtlSeconds, cfg.Context.MaxMessages)
                            : null;

                        var decision = await _ai.AskAsync(cfg, snapshot, cts.Token, true, false, false, history, false, true)
                            .ConfigureAwait(false);

                        if (!decision.ShouldSend || string.IsNullOrWhiteSpace(decision.Message))
                        {
                            LunaLog.Warning($"{Tag} 自由对话失败: {decision.Error}");
                            Reply(client, "对话失败: " + (decision.Error ?? "AI 未返回内容"));
                            return;
                        }

                        if (cfg.Context.Enabled)
                            _memory.Append(key, question, decision.Message,
                                cfg.Context.TtlSeconds, cfg.Context.MaxMessages);

                        Emit(cfg, decision.Message);
                    }
                    catch (OperationCanceledException)
                    {
                    }
                    catch (Exception e)
                    {
                        LunaLog.Error($"{Tag} 自由对话异常: {e}");
                        Reply(client, "对话异常: " + e.Message);
                    }
                });
            }
            catch (Exception e)
            {
                LunaLog.Error($"{Tag} 处理自由对话失败: {e}");
                Reply(client, "对话失败: " + e.Message);
            }
        }

        private bool TryHandleQaChat(ClientStructure client, ChatMsgData chat, IClientMessageBase messageData)
        {
            try
            {
                var qa = _config.Qa;
                if (qa == null || !qa.Enabled || chat == null || client == null || !client.Authenticated) return false;
                if (string.IsNullOrWhiteSpace(chat.Text) ||
                    !string.Equals(chat.From, client.PlayerName, StringComparison.Ordinal))
                    return false;

                var command = string.IsNullOrWhiteSpace(qa.ChatCommand) ? "!bda" : qa.ChatCommand.Trim();
                var text = chat.Text.Trim();
                if (!text.Equals(command, StringComparison.OrdinalIgnoreCase) &&
                    !text.StartsWith(command + " ", StringComparison.OrdinalIgnoreCase))
                    return false;

                messageData.Handled = true;
                var question = text.Length > command.Length
                    ? text.Substring(command.Length).Trim()
                    : "";
                HandleQaQuestion(question, client, "chat");
                return true;
            }
            catch
            {
                return false;
            }
        }

        private void HandleQaQuestion(string question, ClientStructure client, string source)
        {
            try
            {
                var cfg = _config;
                var qa = cfg.Qa;

                if (!cfg.Enabled || qa == null || !qa.Enabled)
                {
                    Reply(client, "BDA 问答已在配置中禁用");
                    return;
                }

                question = (question ?? "").Trim();
                if (question.Length == 0)
                {
                    Reply(client, "用法: !bda <问题>，例如 !bda 导弹怎么锁定目标？");
                    return;
                }

                var now = DateTime.UtcNow;
                lock (_stateLock)
                {
                    Prune(_qaCalls, now);

                    if (_lastQaUtc.HasValue &&
                        (now - _lastQaUtc.Value).TotalSeconds < qa.CooldownSeconds)
                    {
                        var remain = qa.CooldownSeconds - (now - _lastQaUtc.Value).TotalSeconds;
                        Reply(client, $"问答冷却中，还需 {Math.Ceiling(remain)} 秒");
                        return;
                    }

                    if (_qaCalls.Count >= qa.MaxPerHour)
                    {
                        Reply(client, $"已达到每小时问答上限（{qa.MaxPerHour}）");
                        return;
                    }

                    _qaCalls.Enqueue(now);
                    _lastQaUtc = now;
                }

                var cts = _cts;
                if (cts == null)
                {
                    Reply(client, "插件未运行");
                    return;
                }

                LunaLog.Debug($"{Tag} BDA 问答（来源={source}）: {question}");

                _ = Task.Run(async () =>
                {
                    try
                    {
                        var snapshot = BuildSnapshot(cfg, now, question);
                        var key = MemoryKey(client, "bda");
                        var history = cfg.Context.Enabled
                            ? _memory.Get(key, cfg.Context.TtlSeconds, cfg.Context.MaxMessages)
                            : null;

                        var decision = await _ai.AskAsync(cfg, snapshot, cts.Token, true, true, false, history)
                            .ConfigureAwait(false);

                        if (!decision.ShouldSend || string.IsNullOrWhiteSpace(decision.Message))
                        {
                            LunaLog.Warning($"{Tag} BDA 问答失败: {decision.Error}");
                            Reply(client, "BDA 问答失败: " + (decision.Error ?? "AI 未返回内容"));
                            return;
                        }

                        if (cfg.Context.Enabled)
                            _memory.Append(key, question, decision.Message,
                                cfg.Context.TtlSeconds, cfg.Context.MaxMessages);

                        Emit(cfg, decision.Message);
                    }
                    catch (OperationCanceledException)
                    {
                        // 服务端正在停止
                    }
                    catch (Exception e)
                    {
                        LunaLog.Error($"{Tag} BDA 问答异常: {e}");
                        Reply(client, "BDA 问答异常: " + e.Message);
                    }
                });
            }
            catch (Exception e)
            {
                LunaLog.Error($"{Tag} 处理 BDA 问答失败: {e}");
                Reply(client, "BDA 问答失败: " + e.Message);
            }
        }

        /// <summary>
        /// BDACombat 客户端协议 v1：
        /// byte version, byte type
        /// type 1 OperatorState: Guid vesselId, string name, controller, crew, team,
        ///                       Guid targetId, string targetName, bool underAttack, bool firing,
        ///                       float hp, float maxHp, int partCount, string weapons
        /// type 2 PartDestroyed: Guid vesselId, string name, Guid attackerId, string partName, string weapon
        /// type 3 VesselDestroyed: Guid vesselId, string name, Guid attackerId, string reason, string weapon
        /// </summary>
        private void OnBdaMessage(ClientStructure client, byte[] data, int numBytes)
        {
            try
            {
                if (data == null || numBytes < 2) return;

                var length = Math.Min(numBytes, data.Length);
                using (var stream = new MemoryStream(data, 0, length))
                using (var reader = new BinaryReader(stream, Encoding.UTF8))
                {
                    var version = reader.ReadByte();
                    if (version != 1) return;

                    var type = reader.ReadByte();

                    if (type == 1 && (DateTime.UtcNow - _lastBdaLogUtc).TotalSeconds >= 60)
                    {
                        _lastBdaLogUtc = DateTime.UtcNow;
                        LunaLog.Info($"{Tag} 收到 BDACombat 客户端数据（{client?.PlayerName ?? "unknown"}）");
                    }

                    switch (type)
                    {
                        case 1:
                            HandleBdaOperator(reader, client);
                            break;
                        case 2:
                            HandleBdaPartDestroyed(reader);
                            break;
                        case 3:
                            HandleBdaVesselDestroyed(reader);
                            break;
                    }
                }
            }
            catch (Exception e)
            {
                LunaLog.Debug($"{Tag} 解析 BDACombat 消息失败: {e.Message}");
            }
        }

        private void HandleBdaOperator(BinaryReader reader, ClientStructure client)
        {
            var vesselId = ReadBdaGuid(reader);
            if (vesselId == Guid.Empty) return;

            var vesselName = ReadBdaString(reader);
            var controller = ReadBdaString(reader);
            if (string.IsNullOrWhiteSpace(controller) && client != null) controller = client.PlayerName;
            var crew = ReadBdaString(reader);
            var team = ReadBdaString(reader);
            var targetId = ReadBdaGuid(reader);
            var targetName = ReadBdaString(reader);
            var underAttack = reader.ReadBoolean();
            var firing = reader.ReadBoolean();
            var hp = reader.ReadSingle();
            var maxHp = reader.ReadSingle();
            var partCount = reader.ReadInt32();
            var weapons = ReadBdaString(reader);

            _bdaOperators[vesselId] = new BdaOperatorState
            {
                VesselName = vesselName,
                Controller = controller,
                Crew = crew,
                Team = team,
                TargetId = targetId,
                TargetName = targetName,
                UnderAttack = underAttack,
                Firing = firing,
                Hp = hp,
                MaxHp = maxHp,
                PartCount = partCount,
                Weapons = weapons,
                LastSeenUtc = DateTime.UtcNow
            };

            if (!string.IsNullOrWhiteSpace(vesselName)) _vesselNames[vesselId] = vesselName;
            if (!string.IsNullOrWhiteSpace(controller)) _vesselOwner[vesselId] = controller;

            if (targetId != Guid.Empty)
            {
                _bdaTargets[targetId] = new BdaTargetState
                {
                    AttackerId = vesselId,
                    AttackerController = controller,
                    SeenUtc = DateTime.UtcNow
                };
            }
        }

        private void HandleBdaPartDestroyed(BinaryReader reader)
        {
            var vesselId = ReadBdaGuid(reader);
            var vesselName = ReadBdaString(reader);
            var attackerId = ReadBdaGuid(reader);
            var partName = ReadBdaString(reader);
            var weapon = ReadBdaString(reader);

            var actor = ResolveBdaController(attackerId);
            var detail = string.IsNullOrWhiteSpace(partName) ? "部件被摧毁" : partName;
            if (!string.IsNullOrWhiteSpace(weapon)) detail += "（" + weapon + "）";

            AddCombatEvent("damage", actor, vesselName, detail, 0);
        }

        private void HandleBdaVesselDestroyed(BinaryReader reader)
        {
            var vesselId = ReadBdaGuid(reader);
            var vesselName = ReadBdaString(reader);
            var attackerId = ReadBdaGuid(reader);
            var reason = ReadBdaString(reader);
            var weapon = ReadBdaString(reader);

            if (vesselId != Guid.Empty && _lastBdaKill.TryGetValue(vesselId, out var last) &&
                (DateTime.UtcNow - last).TotalSeconds < 15)
                return;

            if (vesselId != Guid.Empty) _lastBdaKill[vesselId] = DateTime.UtcNow;

            var actor = ResolveBdaController(attackerId);
            if (actor == null && vesselId != Guid.Empty &&
                _bdaTargets.TryGetValue(vesselId, out var target) &&
                (DateTime.UtcNow - target.SeenUtc).TotalSeconds < 20)
                actor = target.AttackerController;

            var detail = string.IsNullOrWhiteSpace(reason) ? "被击毁" : reason;
            if (!string.IsNullOrWhiteSpace(weapon)) detail += "（" + weapon + "）";

            var victimOwner = ResolveVesselOwner(vesselId);
            var isCrash = string.IsNullOrWhiteSpace(actor) && IsCrashReason(reason);
            var isAsteroid = IsAsteroidVessel(vesselId, vesselName);

            AddCombatEvent("destroyed", actor, vesselName, detail, 0, !isAsteroid);
            RegisterDeath(vesselId, victimOwner, vesselName, actor, weapon, reason, isCrash);

            if (vesselId != Guid.Empty)
            {
                _bdaOperators.TryRemove(vesselId, out _);
                _bdaTargets.TryRemove(vesselId, out _);
            }
        }

        private string ResolveBdaController(Guid vesselId)
        {
            if (vesselId == Guid.Empty) return null;

            if (_bdaOperators.TryGetValue(vesselId, out var state) &&
                !string.IsNullOrWhiteSpace(state.Controller))
                return state.Controller;

            return _vesselOwner.TryGetValue(vesselId, out var owner) ? owner : null;
        }

        private static Guid ReadBdaGuid(BinaryReader reader)
        {
            var bytes = reader.ReadBytes(16);
            return bytes.Length == 16 ? new Guid(bytes) : Guid.Empty;
        }

        private static string ReadBdaString(BinaryReader reader)
        {
            return reader.ReadString() ?? "";
        }

        private sealed class BdaOperatorState
        {
            public string VesselName { get; set; }
            public string Controller { get; set; }
            public string Crew { get; set; }
            public string Team { get; set; }
            public Guid TargetId { get; set; }
            public string TargetName { get; set; }
            public bool UnderAttack { get; set; }
            public bool Firing { get; set; }
            public float Hp { get; set; }
            public float MaxHp { get; set; }
            public int PartCount { get; set; }
            public string Weapons { get; set; }
            public DateTime LastSeenUtc { get; set; }
        }

        private sealed class BdaTargetState
        {
            public Guid AttackerId { get; set; }
            public string AttackerController { get; set; }
            public DateTime SeenUtc { get; set; }
        }

        private sealed class EditorState
        {
            public string Player { get; set; }
            public string Facility { get; set; }
            public string CraftName { get; set; }
            public int PartCount { get; set; }
            public float Mass { get; set; }
            public float Cost { get; set; }
            public int Crew { get; set; }
            public string Weapons { get; set; }
            public string TopParts { get; set; }
            public DateTime LastSeenUtc { get; set; }
        }

        private void ApplyStartupArguments()
        {
            try
            {
                var args = Environment.GetCommandLineArgs();

                for (var i = 1; i < args.Length; i++)
                {
                    var raw = args[i];
                    if (raw.StartsWith("--", StringComparison.Ordinal))
                        raw = raw.Substring(2);
                    else if (raw.StartsWith("-D", StringComparison.OrdinalIgnoreCase))
                        raw = raw.Substring(2);
                    else
                        continue;

                    var equals = raw.IndexOf('=');
                    if (equals > 0)
                    {
                        ApplyStartupProperty(raw.Substring(0, equals), raw.Substring(equals + 1));
                        continue;
                    }

                    if (raw.Equals("ai-bdatest", StringComparison.OrdinalIgnoreCase) ||
                        raw.Equals("ai.bdatest", StringComparison.OrdinalIgnoreCase))
                    {
                        _startupBdaTest = true;
                    }
                    else if (raw.Equals("ai-no-modcheck", StringComparison.OrdinalIgnoreCase) ||
                             raw.Equals("ai.no-modcheck", StringComparison.OrdinalIgnoreCase))
                    {
                        DisableModCheckForThisRun();
                    }
                    else if (raw.Equals("ai-buildtest", StringComparison.OrdinalIgnoreCase) ||
                             raw.Equals("ai.buildtest", StringComparison.OrdinalIgnoreCase))
                    {
                        var parts = new List<string>();
                        var j = i + 1;
                        while (j < args.Length && !args[j].StartsWith("--"))
                        {
                            parts.Add(args[j]);
                            j++;
                        }

                        _startupBuildTestArgs = NormalizeBuildTest(
                            parts.Count == 0 ? "vab medium" : string.Join(" ", parts.ToArray()));
                        i = j - 1;
                    }
                }

                if (_startupBdaTest || !string.IsNullOrWhiteSpace(_startupBuildTestArgs))
                    LunaLog.Info($"{Tag} 启动参数：将在启动后自动注入测试数据");
            }
            catch (Exception e)
            {
                LunaLog.Debug($"{Tag} 解析启动参数失败: {e.Message}");
            }
        }

        private void ApplyStartupProperty(string key, string value)
        {
            key = (key ?? "").Trim().ToLowerInvariant().Replace('_', '.');
            value = (value ?? "").Trim();

            switch (key)
            {
                case "ai.bdatest":
                case "ai.bda.test":
                case "bdatest":
                    _startupBdaTest = ParseBool(value, true);
                    break;

                case "ai.buildtest":
                case "ai.build.test":
                case "buildtest":
                    _startupBuildTestArgs = NormalizeBuildTest(value);
                    break;

                case "ai.modcheck":
                case "ai.mod.check":
                case "modcheck":
                    if (ParseBool(value, true)) _config.ModCheck.Enabled = true;
                    else DisableModCheckForThisRun();
                    break;

                case "ai.no.modcheck":
                case "ai.no-modcheck":
                    if (ParseBool(value, true)) DisableModCheckForThisRun();
                    break;

                case "ai.interval":
                case "ai.check.interval":
                case "ai.checkinterval":
                    int interval;
                    if (int.TryParse(value, out interval))
                    {
                        _config.CheckIntervalSeconds = Math.Max(5, Math.Min(3600, interval));
                        LunaLog.Info($"{Tag} 启动参数：检查间隔 = {_config.CheckIntervalSeconds}s");
                    }
                    break;

                default:
                    LunaLog.Debug($"{Tag} 忽略未知启动参数: {key}={value}");
                    break;
            }
        }

        private static bool ParseBool(string value, bool defaultValue)
        {
            if (string.IsNullOrWhiteSpace(value)) return defaultValue;
            switch (value.Trim().ToLowerInvariant())
            {
                case "1":
                case "true":
                case "yes":
                case "on":
                    return true;
                case "0":
                case "false":
                case "no":
                case "off":
                    return false;
                default:
                    return defaultValue;
            }
        }

        private static string NormalizeBuildTest(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "vab medium";
            return value.Replace(':', ' ').Replace(',', ' ').Replace(';', ' ').Trim();
        }

        private void DisableModCheckForThisRun()
        {
            _config.ModCheck.Enabled = false;
            LunaLog.Warning($"{Tag} 启动参数：本次运行已禁用严格模组校验");
        }

        private void ScheduleStartupTests()
        {
            if (!_startupBdaTest && string.IsNullOrWhiteSpace(_startupBuildTestArgs)) return;

            var cts = _cts;
            if (cts == null) return;

            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(3000, cts.Token).ConfigureAwait(false);
                    if (_startupBdaTest) OnConsoleBdaTestCommand("");
                    if (!string.IsNullOrWhiteSpace(_startupBuildTestArgs))
                        OnConsoleBuildTestCommand(_startupBuildTestArgs);
                }
                catch (OperationCanceledException)
                {
                }
                catch (Exception e)
                {
                    LunaLog.Error($"{Tag} 启动测试失败: {e}");
                }
            });
        }

        private void LoadModManifest()
        {
            try
            {
                var cfg = _config.ModCheck;
                if (cfg == null || !cfg.Enabled)
                {
                    LunaLog.Info($"{Tag} 模组严格校验已禁用");
                    _modManifest = null;
                    return;
                }

                var path = cfg.ManifestPath;
                if (!Path.IsPathRooted(path))
                    path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, path);

                _modManifestPath = path;
                if (!File.Exists(path))
                {
                    _modManifest = null;
                    LunaLog.Warning($"{Tag} 找不到模组校验清单: {path}（客户端会被拒绝）");
                    return;
                }

                _modManifest = JsonSerializer.Deserialize<ModManifest>(
                    File.ReadAllText(path),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                LunaLog.Info($"{Tag} 已加载模组校验清单: {path}（{_modManifest?.Mods?.Count ?? 0} 个模组，" +
                             $"{_modManifest?.Dlls?.Count ?? 0} 个 DLL）");
            }
            catch (Exception e)
            {
                _modManifest = null;
                LunaLog.Error($"{Tag} 加载模组校验清单失败: {e}");
            }
        }

        private void OnModCheckMessage(ClientStructure client, byte[] data, int numBytes)
        {
            var ok = false;
            var message = "模组校验失败";
            ModManifestDiff diff = null;

            try
            {
                var cfg = _config.ModCheck;
                if (cfg == null || !cfg.Enabled)
                {
                    ok = true;
                    message = "服务端已禁用模组校验";
                }
                else if (_modManifest == null)
                {
                    message = "服务端未配置 modlist.json，请管理员运行 generate-modlist.ps1";
                }
                else
                {
                    var json = Encoding.UTF8.GetString(data, 0, Math.Min(numBytes, data.Length));
                    var clientManifest = JsonSerializer.Deserialize<ModManifest>(
                        json,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                    ok = ModManifestComparer.Compare(_modManifest, clientManifest, out message, out diff);
                }
            }
            catch (Exception e)
            {
                message = "服务端解析模组清单失败: " + e.Message;
            }

            try
            {
                var outMessage = message ?? "";
                if (!ok)
                {
                    var d = diff ?? new ModManifestDiff();
                    var report = JsonSerializer.Serialize(new
                    {
                        ok = false,
                        message = outMessage,
                        extraMods = d.ExtraMods,
                        missingMods = d.MissingMods,
                        extraDlls = d.ExtraDlls,
                        missingDlls = d.MissingDlls,
                        changedDlls = d.ChangedDlls
                    });
                    outMessage = outMessage + "\n<<<BDARELAY_JSON>>>\n" + report;
                }

                var text = Encoding.UTF8.GetBytes(outMessage);
                var payload = new byte[text.Length + 1];
                payload[0] = (byte)(ok ? 1 : 0);
                Array.Copy(text, 0, payload, 1, text.Length);

                var reply = ServerContext.ServerMessageFactory.CreateNewMessageData<ModMsgData>();
                reply.ModName = "ModCheck";
                reply.Relay = false;
                reply.Reliable = true;
                reply.Data = payload;
                reply.NumBytes = payload.Length;

                MessageQueuer.SendToClient<ModSrvMsg>(client, reply);

                LunaLog.Info($"{Tag} 模组校验 {client?.PlayerName}: " +
                             (ok ? "通过" : "失败 - " + message.Replace("\n", " | ")));
            }
            catch (Exception e)
            {
                LunaLog.Error($"{Tag} 回复模组校验失败: {e}");
            }
        }

        private void OnMechanicalFailureMessage(ClientStructure client, byte[] data, int numBytes)
        {
            try
            {
                if (data == null || numBytes < 2) return;

                string eventId;
                string vesselName;
                string partName;
                byte kind;
                float currentHp;
                float totalHp;

                using (var stream = new MemoryStream(data, 0, Math.Min(numBytes, data.Length)))
                using (var reader = new BinaryReader(stream, Encoding.UTF8))
                {
                    var version = reader.ReadByte();
                    if (version != 1) return;

                    eventId = reader.ReadString();
                    vesselName = reader.ReadString();
                    partName = reader.ReadString();
                    kind = reader.ReadByte();
                    currentHp = reader.ReadSingle();
                    totalHp = reader.ReadSingle();
                }

                if (string.IsNullOrWhiteSpace(eventId)) eventId = Guid.NewGuid().ToString("N");
                if (string.IsNullOrWhiteSpace(vesselName)) vesselName = "未知飞船";
                if (vesselName.Length > 64) vesselName = vesselName.Substring(0, 64);

                var player = client == null || string.IsNullOrWhiteSpace(client.PlayerName)
                    ? "未知玩家"
                    : client.PlayerName;
                var fault = FailureKindName(kind);
                var text = player + " 的 " + vesselName + " 出现了故障 " + fault;

                byte[] payload;
                using (var stream = new MemoryStream())
                using (var writer = new BinaryWriter(stream, Encoding.UTF8))
                {
                    writer.Write((byte)1);
                    writer.Write(eventId);
                    writer.Write(text);
                    writer.Flush();
                    payload = stream.ToArray();
                }

                var reply = ServerContext.ServerMessageFactory.CreateNewMessageData<ModMsgData>();
                reply.ModName = "MechanicalFailure";
                reply.Relay = false;
                reply.Reliable = true;
                reply.Data = payload;
                reply.NumBytes = payload.Length;
                MessageQueuer.SendToAllClients<ModSrvMsg>(reply);

                LunaLog.Info($"{Tag} 机械故障广播: {text}");
            }
            catch (Exception e)
            {
                LunaLog.Debug($"{Tag} 解析机械故障消息失败: {e.Message}");
            }
        }

        private static string FailureKindName(byte kind)
        {
            switch (kind)
            {
                case 0: return "引擎着火";
                case 1: return "燃料泄漏";
                case 2: return "液压失效";
                case 3: return "刹车失灵";
                case 4: return "电源故障";
                case 5: return "降落伞失效";
                case 6: return "太阳能板失效";
                case 7: return "反作用轮失效";
                case 8: return "结构损伤";
                default: return "机械故障";
            }
        }

        private void OnEditorMessage(ClientStructure client, byte[] data, int numBytes)
        {
            try
            {
                if (data == null || numBytes < 2) return;

                var length = Math.Min(numBytes, data.Length);
                using (var stream = new MemoryStream(data, 0, length))
                using (var reader = new BinaryReader(stream, Encoding.UTF8))
                {
                    if (reader.ReadByte() != 1) return;
                    if (reader.ReadByte() != 1) return;

                    var facility = ReadBdaString(reader);
                    var craftName = ReadBdaString(reader);
                    var partCount = reader.ReadInt32();
                    var mass = reader.ReadSingle();
                    var cost = reader.ReadSingle();
                    var crew = reader.ReadInt32();
                    var weapons = ReadBdaString(reader);
                    var topParts = ReadBdaString(reader);

                    var player = client != null ? client.PlayerName : "unknown";
                    if (string.IsNullOrWhiteSpace(player)) player = "unknown";

                    _editorStates[player] = new EditorState
                    {
                        Player = player,
                        Facility = facility,
                        CraftName = craftName,
                        PartCount = partCount,
                        Mass = mass,
                        Cost = cost,
                        Crew = crew,
                        Weapons = weapons,
                        TopParts = topParts,
                        LastSeenUtc = DateTime.UtcNow
                    };
                }
            }
            catch (Exception e)
            {
                LunaLog.Debug($"{Tag} 解析 EditorVAB 消息失败: {e.Message}");
            }
        }

        private void HandleVesselRemoved(VesselRemoveMsgData remove)
        {
            try
            {
                var reason = remove.Reason ?? "";
                if (!IsCombatRemoval(reason) && !remove.KillOnReceive) return;

                var id = remove.VesselId;
                var name = _vesselNames.TryGetValue(id, out var known) ? known : "未知飞船";
                if (name == "未知飞船" && VesselStoreSystem.CurrentVessels.TryGetValue(id, out var vessel))
                    name = Field(vessel, "name") ?? name;

                var owner = _vesselOwner.TryGetValue(id, out var player) ? player : null;
                var detail = string.IsNullOrWhiteSpace(reason) ? "飞船消失" : "原因: " + reason;
                var isAsteroid = IsAsteroidVessel(id, name);
                AddCombatEvent("destroyed", owner, name, detail, 0, !isAsteroid);

                if (IsCrashReason(reason))
                    RegisterDeath(id, owner, name, null, null, reason, true);

                _combatStates.TryRemove(id, out _);
            }
            catch
            {
                // ignored
            }
        }

        private bool IsAsteroidVessel(Guid id, string name)
        {
            try
            {
                if (id != Guid.Empty && VesselStoreSystem.CurrentVessels.TryGetValue(id, out var vessel))
                {
                    var type = Field(vessel, "type") ?? "";
                    if (type.IndexOf("Asteroid", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        type.IndexOf("Comet", StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
            }
            catch
            {
            }

            return (!string.IsNullOrWhiteSpace(name) &&
                    name.IndexOf("Asteroid", StringComparison.OrdinalIgnoreCase) >= 0) ||
                   (!string.IsNullOrWhiteSpace(name) &&
                    name.IndexOf("Comet", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static bool IsCombatRemoval(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason)) return false;
            return reason.IndexOf("destroy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   reason.IndexOf("kill", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   reason.IndexOf("crash", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   reason.IndexOf("explod", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void AddCombatEvent(string type, string actor, string target, string detail, double distanceM,
            bool aiVisible = true)
        {
            lock (_stateLock)
            {
                _combatEvents.Add(new CombatEventSnapshot
                {
                    Type = type,
                    TimeUtc = DateTime.UtcNow.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                    Actor = actor,
                    Target = target,
                    Detail = detail,
                    DistanceM = Math.Round(distanceM, 0),
                    AiVisible = aiVisible
                });

                while (_combatEvents.Count > 20) _combatEvents.RemoveAt(0);
            }
        }

        private void ClearCombatEvents()
        {
            lock (_stateLock) _combatEvents.Clear();
        }

        private static CombatState AnalyzeCombat(Vessel vessel, VesselSnapshot info)
        {
            try
            {
                var text = vessel.ToString();
                if (!BdaMarker.IsMatch(text)) return null;

                var guns = BdaGun.Matches(text).Count;
                var launchers = BdaLauncher.Matches(text).Count;
                var fireControl = BdaFireControl.Matches(text).Count;

                var parts = new List<string>();
                if (guns > 0) parts.Add($"机炮×{guns}");
                if (launchers > 0) parts.Add($"导弹发射器×{launchers}");
                if (fireControl > 0) parts.Add($"火控×{fireControl}");

                info.CombatCraft = true;
                info.Weapons = parts.Count == 0 ? "BDA 战斗部件" : string.Join("，", parts);
                info.Hitpoints = SumMatches(BdaHitpoints, text);
                info.ArmorRemaining = SumMatches(BdaArmor, text);

                return new CombatState
                {
                    PartCount = info.PartCount,
                    Hitpoints = info.Hitpoints,
                    Armor = info.ArmorRemaining
                };
            }
            catch
            {
                return null;
            }
        }

        private static double SumMatches(Regex regex, string text)
        {
            var total = 0.0;
            foreach (Match match in regex.Matches(text))
            {
                if (double.TryParse(match.Groups[1].Value, NumberStyles.Float,
                        CultureInfo.InvariantCulture, out var value))
                    total += value;
            }
            return total;
        }

        private void DetectCombatEvents(ServerSnapshot snapshot, DateTime now, PluginConfig cfg)
        {
            foreach (var info in snapshot.Vessels)
            {
                if (!Guid.TryParse(info.Id, out var id)) continue;
                _vesselNames[id] = info.Name;

                if (!info.CombatCraft) continue;

                if (_combatStates.TryGetValue(id, out var previous))
                {
                    var partLoss = previous.PartCount - info.PartCount;
                    var hpLoss = previous.Hitpoints - info.Hitpoints;

                    if (partLoss >= 1 || hpLoss >= 5)
                    {
                        var detail = partLoss >= 1
                            ? $"部件数 -{partLoss}"
                            : $"HP -{Math.Round(hpLoss)}";
                        AddCombatEvent("damage", info.Owner, info.Name, detail, 0);
                    }
                }

                _combatStates[id] = new CombatState
                {
                    PartCount = info.PartCount,
                    Hitpoints = info.Hitpoints,
                    Armor = info.ArmorRemaining
                };
            }

            var combatCraft = snapshot.Vessels.Where(v => v.CombatCraft && v.Active).ToList();
            for (var i = 0; i < combatCraft.Count; i++)
            {
                for (var j = i + 1; j < combatCraft.Count; j++)
                {
                    var a = combatCraft[i];
                    var b = combatCraft[j];
                    var distance = DistanceMeters(a, b);
                    if (distance > cfg.Commentator.DogfightDistanceM) continue;

                    var key = string.CompareOrdinal(a.Id, b.Id) < 0
                        ? a.Id + "|" + b.Id
                        : b.Id + "|" + a.Id;

                    if (_lastDogfightAt.TryGetValue(key, out var last) &&
                        (now - last).TotalSeconds < 60)
                        continue;

                    _lastDogfightAt[key] = now;
                    AddCombatEvent("dogfight", a.Owner ?? b.Owner, a.Name + " vs " + b.Name,
                        $"{Math.Round(distance / 1000.0, 1)} km", distance);
                }
            }

            lock (_stateLock)
            {
                snapshot.CombatEvents = _combatEvents.Where(e => e.AiVisible).ToList();
            }
        }

        private static double DistanceMeters(VesselSnapshot a, VesselSnapshot b)
        {
            if (!string.Equals(a.Body, b.Body, StringComparison.OrdinalIgnoreCase))
                return double.MaxValue;
            if (double.IsNaN(a.Latitude) || double.IsNaN(b.Latitude)) return double.MaxValue;

            const double deg = Math.PI / 180.0;
            var lat1 = a.Latitude * deg;
            var lat2 = b.Latitude * deg;
            var dLat = (b.Latitude - a.Latitude) * deg;
            var dLon = (b.Longitude - a.Longitude) * deg;

            var h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                    Math.Cos(lat1) * Math.Cos(lat2) *
                    Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            var central = 2 * Math.Asin(Math.Min(1, Math.Sqrt(h)));

            var radius = BodyRadii.TryGetValue(a.Body ?? "", out var r) ? r : 600000.0;
            var surface = central * radius;
            var altitude = b.AltitudeM - a.AltitudeM;
            return Math.Sqrt(surface * surface + altitude * altitude);
        }

        private static readonly Regex BdaMarker = new Regex(
            @"MissileFire|ModuleWeapon|MissileLauncher|BDAdjustableRail|HitpointTracker|BDArmory|baha",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex BdaGun = new Regex(
            @"\bModuleWeapon\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex BdaLauncher = new Regex(
            @"\bMissileLauncher\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex BdaFireControl = new Regex(
            @"\bMissileFire\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex BdaHitpoints = new Regex(
            @"\bHitpoints\s*=\s*([\d.]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex BdaArmor = new Regex(
            @"\bArmorRemaining\s*=\s*([\d.]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Dictionary<string, double> BodyRadii =
            new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
            {
                ["Kerbin"] = 600000,
                ["Mun"] = 200000,
                ["Minmus"] = 60000,
                ["Duna"] = 320000,
                ["Ike"] = 130000,
                ["Eve"] = 700000,
                ["Gilly"] = 13000,
                ["Moho"] = 250000,
                ["Dres"] = 138000,
                ["Jool"] = 6000000,
                ["Laythe"] = 500000,
                ["Vall"] = 300000,
                ["Tylo"] = 600000,
                ["Bop"] = 65000,
                ["Pol"] = 44000,
                ["Eeloo"] = 210000
            };

        private sealed class CombatState
        {
            public int PartCount { get; set; }
            public double Hitpoints { get; set; }
            public double Armor { get; set; }
        }

        private void HandleManualCommand(string args, ClientStructure client, string source)
        {
            try
            {
                var cfg = _config;
                var trigger = cfg.ManualTrigger;

                if (!cfg.Enabled || trigger == null || !trigger.Enabled)
                {
                    Reply(client, "主动触发已在配置中禁用");
                    return;
                }

                if (client != null && !IsPlayerAllowed(trigger, client.PlayerName))
                {
                    Reply(client, "你没有权限使用该命令");
                    return;
                }

                args = (args ?? "").Trim();

                if (args.Equals("status", StringComparison.OrdinalIgnoreCase))
                {
                    Reply(client, BuildStatusText());
                    return;
                }

                if (args.Equals("help", StringComparison.OrdinalIgnoreCase))
                {
                    Reply(client, "用法: !ai <建造问题> 或 !ai 让AI分析当前建造；!ai force [文本] 触发战况；!ai status");
                    return;
                }

                var force = args.Equals("force", StringComparison.OrdinalIgnoreCase) ||
                            args.StartsWith("force ", StringComparison.OrdinalIgnoreCase);

                string userInput = null;
                if (force)
                {
                    userInput = args.Length > 5 ? args.Substring(5).Trim() : null;
                }
                else if (!args.Equals("now", StringComparison.OrdinalIgnoreCase))
                {
                    userInput = args;
                }

                if (string.IsNullOrWhiteSpace(userInput)) userInput = null;
                var now = DateTime.UtcNow;

                lock (_stateLock)
                {
                    if (!force && _lastManualTriggerUtc.HasValue)
                    {
                        var remain = trigger.CooldownSeconds -
                                     (now - _lastManualTriggerUtc.Value).TotalSeconds;
                        if (remain > 0)
                        {
                            Reply(client, $"冷却中，还需 {Math.Ceiling(remain)} 秒；用 force 可立即强制发言");
                            return;
                        }
                    }

                    _lastManualTriggerUtc = now;
                }

                var cts = _cts;
                if (cts == null)
                {
                    Reply(client, "插件未运行");
                    return;
                }

                LunaLog.Debug($"{Tag} 主动触发（来源={source}, force={force}, userInput={userInput ?? "<none>"}）");

                _ = Task.Run(async () =>
                {
                    try
                    {
                        await RunCycleAsync(cts.Token, true, force, client, userInput).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        // 服务端正在停止
                    }
                    catch (Exception e)
                    {
                        LunaLog.Error($"{Tag} 主动触发失败: {e}");
                        Reply(client, "主动触发失败: " + e.Message);
                    }
                });
            }
            catch (Exception e)
            {
                LunaLog.Error($"{Tag} 处理主动触发命令失败: {e}");
                Reply(client, "命令执行失败: " + e.Message);
            }
        }

        private bool IsPlayerAllowed(ManualTriggerSettings trigger, string playerName)
        {
            if (trigger.AllowedPlayers == null || trigger.AllowedPlayers.Count == 0) return true;
            return trigger.AllowedPlayers.Any(name =>
                string.Equals(name, playerName, StringComparison.OrdinalIgnoreCase));
        }

        private static string MemoryKey(ClientStructure client, string mode)
        {
            var player = client == null || string.IsNullOrWhiteSpace(client.PlayerName)
                ? "console"
                : client.PlayerName;
            return player + "|" + mode;
        }

        private static string Clip(string value, int max)
        {
            if (string.IsNullOrEmpty(value)) return value;
            value = value.Trim();
            return value.Length <= max ? value : value.Substring(0, max);
        }

        private string BuildStatusText()
        {
            var cfg = _config;
            int apiCalls;
            int messages;
            string last;

            lock (_stateLock)
            {
                var now = DateTime.UtcNow;
                Prune(_apiCalls, now);
                Prune(_sentMessages, now);
                apiCalls = _apiCalls.Count;
                messages = _sentMessages.Count;
                last = _lastMessageUtc.HasValue
                    ? ((int)(now - _lastMessageUtc.Value).TotalSeconds) + " 秒前"
                    : "还没有发过";
            }

            return $"enabled={cfg.Enabled}, 玩家={ServerContext.PlayerCount}, " +
                   $"BDA={_bdaOperators.Values.Count(s => (DateTime.UtcNow - s.LastSeenUtc).TotalSeconds < 20)}, " +
                   $"编辑器={_editorStates.Values.Count(e => (DateTime.UtcNow - e.LastSeenUtc).TotalSeconds < 15)}, " +
                   $"API={apiCalls}/{cfg.MaxApiCallsPerHour}, 消息={messages}/{cfg.MaxMessagesPerHour}, 上一条={last}";
        }

        private void Reply(ClientStructure client, string text)
        {
            try
            {
                // 控制台触发只回控制台；游戏内触发用 /say 同样的全服广播，不私聊。
                if (client == null || !_config.ManualTrigger.ReplyInChat)
                {
                    LunaLog.Normal($"{Tag} {text}");
                    return;
                }

                if (!ServerContext.ServerRunning) return;

                BroadcastChatText($"{Tag} {text}");
            }
            catch (Exception e)
            {
                LunaLog.Debug($"{Tag} 广播命令反馈失败: {e.Message}");
            }
        }

        private void ReloadConfigIfNeeded()
        {
            try
            {
                if (string.IsNullOrEmpty(_configPath) || !File.Exists(_configPath)) return;

                var write = File.GetLastWriteTimeUtc(_configPath);
                if (write == _configWriteUtc) return;

                _configWriteUtc = write;
                _config = PluginConfig.Load(_configPath);
                UpdateConsoleCommandRegistration();
                LunaLog.Info($"{Tag} 配置已热重载（enabled={_config.Enabled}）");
            }
            catch (Exception e)
            {
                LunaLog.Error($"{Tag} 配置热重载失败，继续使用旧配置: {e.Message}");
            }
        }

        private void CleanupActivity(DateTime now, int windowSeconds)
        {
            var cutoff = now.AddSeconds(-Math.Max(windowSeconds * 2, 3600));
            foreach (var pair in _vesselActivity)
            {
                if (pair.Value >= cutoff) continue;
                _vesselActivity.TryRemove(pair.Key, out _);
                _vesselOwner.TryRemove(pair.Key, out _);
            }
        }

        private static void Prune(Queue<DateTime> queue, DateTime now)
        {
            while (queue.Count > 0 && (now - queue.Peek()).TotalHours >= 1)
                queue.Dequeue();
        }

        private static bool IsExcluded(PluginConfig cfg, string type)
        {
            if (string.Equals(type, "Asteroid", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(type, "Comet", StringComparison.OrdinalIgnoreCase))
                return true;
            if (cfg.Filter.ExcludedVesselTypes == null) return false;
            return cfg.Filter.ExcludedVesselTypes.Any(t =>
                string.Equals(t, type, StringComparison.OrdinalIgnoreCase));
        }

        private static bool SameMessage(string a, string b)
        {
            static string Normalize(string s) =>
                string.Join(" ", (s ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries));

            return string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);
        }

        private static string Field(Vessel vessel, string key)
        {
            try
            {
                return vessel.Fields.GetSingle(key)?.Value;
            }
            catch
            {
                return null;
            }
        }

        private static string Orbit(Vessel vessel, string key)
        {
            try
            {
                return vessel.Orbit.GetSingle(key)?.Value;
            }
            catch
            {
                return null;
            }
        }

        private static string SafeBody(Vessel vessel)
        {
            try
            {
                return vessel.GetOrbitingBodyName();
            }
            catch
            {
                return null;
            }
        }

        private static int SafePartCount(Vessel vessel)
        {
            try
            {
                return vessel.Parts.GetAllValues().Count();
            }
            catch
            {
                return 0;
            }
        }

        private static double Number(string value)
        {
            return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) &&
                   !double.IsNaN(number) && !double.IsInfinity(number)
                ? number
                : 0;
        }

        private static double Round(double value, int digits) => Math.Round(value, digits, MidpointRounding.AwayFromZero);

        private static bool IsLocalUrl(string url)
        {
            try
            {
                var host = new Uri(url).Host;
                return string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
                       host == "127.0.0.1" || host == "::1" || host == "[::1]";
            }
            catch
            {
                return false;
            }
        }

        private sealed class VesselCandidate
        {
            public VesselCandidate(VesselSnapshot info, bool active, bool hasOwner)
            {
                Info = info;
                Active = active;
                HasOwner = hasOwner;
            }

            public VesselSnapshot Info { get; }
            public bool Active { get; }
            public bool HasOwner { get; }
        }
    }
}
