using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LmpAiRelay;

internal static class Harness
{
    private static int _failures;

    private static int Main()
    {
        Console.WriteLine("== LmpAiRelay smoke tests ==");

        using (var mock = new MockAiServer(18081))
        {
            TestAssemblyAndLifecycle();
            TestDecisionParser();
            TestSnapshotWithRealVessel();
            TestBdaSnapshot();
            TestConversationMemory();
            TestModCheckComparer();
            TestPilotStoreAndBets();
            TestBlackBox();
            TestAiClient(mock);
        }

        Console.WriteLine(_failures == 0 ? "ALL TESTS PASSED" : $"{_failures} TEST(S) FAILED");
        return _failures == 0 ? 0 : 1;
    }

    private static void TestAssemblyAndLifecycle()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "LmpAiRelay.dll");
            var assembly = Assembly.LoadFrom(path);
            var pluginType = assembly.GetTypes().FirstOrDefault(t =>
                t.GetInterfaces().Any(i => i.FullName == "Server.Plugin.ILmpPlugin"));

            Check("plugin type implements Server.Plugin.ILmpPlugin", pluginType != null);
            if (pluginType == null) return;

            var instance = Activator.CreateInstance(pluginType);
            pluginType.GetMethod("OnServerStart").Invoke(instance, null);
            Thread.Sleep(300);

            var serverAssembly = Assembly.Load("Server");
            var handlerType = serverAssembly.GetType("Server.Command.CommandHandler", true);
            var commands = handlerType.GetField("Commands", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            var dictionary = commands as System.Collections.IDictionary;
            Check("console command /ai registered", dictionary != null && dictionary.Contains("ai"));

            pluginType.GetMethod("OnServerStop").Invoke(instance, null);

            Check("config file created/read",
                File.Exists(Path.Combine(AppContext.BaseDirectory, "Plugins", "AiRelay", "config.json")));
        }
        catch (Exception e)
        {
            Check("assembly/lifecycle threw " + e.GetType().Name + ": " + e.Message, false);
        }
    }

    private static void TestDecisionParser()
    {
        var d1 = DecisionParser.Parse("{\"should_send\":true,\"message\":\"hello\"}", false);
        Check("parse plain json", d1.ShouldSend && d1.Message == "hello");

        var d2 = DecisionParser.Parse("```json\n{\"should_send\":true,\"message\":\"fenced\"}\n```", false);
        Check("parse fenced json", d2.ShouldSend && d2.Message == "fenced");

        var d3 = DecisionParser.Parse("{\"should_send\":false,\"message\":\"no\"}", false);
        Check("respect should_send=false", !d3.ShouldSend);

        var d4 = DecisionParser.Parse("just some text", true);
        Check("plain-text fallback", d4.ShouldSend && d4.Message == "just some text");

        var d5 = DecisionParser.Parse("not json", false);
        Check("reject non-json without fallback", !d5.ShouldSend);
    }

    private static void TestSnapshotWithRealVessel()
    {
        var vesselFile = Path.Combine(AppContext.BaseDirectory, "test-vessel.txt");
        if (!File.Exists(vesselFile))
        {
            Console.WriteLine("SKIP  real vessel snapshot (test-vessel.txt missing)");
            return;
        }

        object instance = null;
        try
        {
            var pluginAssembly = Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory, "LmpAiRelay.dll"));
            var pluginType = pluginAssembly.GetTypes().First(t =>
                t.GetInterfaces().Any(i => i.FullName == "Server.Plugin.ILmpPlugin"));

            var serverAssembly = Assembly.Load("Server");
            var vesselType = serverAssembly.GetType("Server.System.Vessel.Classes.Vessel", true);
            var storeType = serverAssembly.GetType("Server.System.VesselStoreSystem", true);
            var store = storeType.GetField("CurrentVessels", BindingFlags.Public | BindingFlags.Static).GetValue(null);

            var vessel = Activator.CreateInstance(vesselType, new object[] { File.ReadAllText(vesselFile) });
            var vesselId = Guid.NewGuid();
            store.GetType().GetMethod("TryAdd").Invoke(store, new[] { (object)vesselId, vessel });

            instance = Activator.CreateInstance(pluginType);
            pluginType.GetMethod("OnServerStart").Invoke(instance, null);

            var config = PluginConfig.Load(Path.Combine(AppContext.BaseDirectory, "Plugins", "AiRelay", "config.json"));
            var build = pluginType.GetMethod("BuildSnapshot", BindingFlags.NonPublic | BindingFlags.Instance);
            var snapshot = (ServerSnapshot)build.Invoke(instance, new object[] { config, DateTime.UtcNow, null });

            var found = snapshot.Vessels.FirstOrDefault(v => v.Id == vesselId.ToString());
            Check("snapshot reads real vessel", found != null);
            if (found != null)
            {
                Check("real vessel has name", !string.IsNullOrWhiteSpace(found.Name));
                Check("real vessel has orbit SMA", found.SemiMajorAxisM != 0);
                Check("real vessel has body", !string.IsNullOrWhiteSpace(found.Body));
            }

            store.GetType()
                .GetMethods()
                .First(m => m.Name == "TryRemove" && m.GetParameters().Length == 2)
                .Invoke(store, new object[] { vesselId, null });
        }
        catch (Exception e)
        {
            var inner = e is TargetInvocationException tie ? tie.InnerException : e;
            Check("real vessel snapshot threw " + inner.GetType().Name + ": " + inner.Message, false);
        }
        finally
        {
            try
            {
                if (instance != null)
                {
                    var pluginType = instance.GetType();
                    pluginType.GetMethod("OnServerStop").Invoke(instance, null);
                }
            }
            catch
            {
                // ignored
            }
        }
    }

    private static void TestBdaSnapshot()
    {
        var vesselFile = Path.Combine(AppContext.BaseDirectory, "test-bda-vessel.txt");
        if (!File.Exists(vesselFile))
        {
            Console.WriteLine("SKIP  BDA snapshot (test-bda-vessel.txt missing)");
            return;
        }

        object instance = null;
        try
        {
            var pluginAssembly = Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory, "LmpAiRelay.dll"));
            var pluginType = pluginAssembly.GetTypes().First(t =>
                t.GetInterfaces().Any(i => i.FullName == "Server.Plugin.ILmpPlugin"));

            var serverAssembly = Assembly.Load("Server");
            var vesselType = serverAssembly.GetType("Server.System.Vessel.Classes.Vessel", true);
            var storeType = serverAssembly.GetType("Server.System.VesselStoreSystem", true);
            var store = storeType.GetField("CurrentVessels", BindingFlags.Public | BindingFlags.Static).GetValue(null);

            var vessel = Activator.CreateInstance(vesselType, new object[] { File.ReadAllText(vesselFile) });
            var vesselId = Guid.NewGuid();
            store.GetType().GetMethod("TryAdd").Invoke(store, new[] { (object)vesselId, vessel });

            instance = Activator.CreateInstance(pluginType);
            pluginType.GetMethod("OnServerStart").Invoke(instance, null);

            var config = PluginConfig.Load(Path.Combine(AppContext.BaseDirectory, "Plugins", "AiRelay", "config.json"));
            var build = pluginType.GetMethod("BuildSnapshot", BindingFlags.NonPublic | BindingFlags.Instance);
            var snapshot = (ServerSnapshot)build.Invoke(instance, new object[] { config, DateTime.UtcNow, null });

            var found = snapshot.Vessels.FirstOrDefault(v => v.Id == vesselId.ToString());
            Check("BDA craft detected", found != null && found.CombatCraft);
            if (found != null)
            {
                Check("BDA weapons summary", !string.IsNullOrWhiteSpace(found.Weapons));
                Check("BDA hitpoints parsed", found.Hitpoints > 0);
            }

            // 模拟 BDACombat 客户端消息：操控者状态 + 击毁事件。
            var onBda = pluginType.GetMethod("OnBdaMessage", BindingFlags.NonPublic | BindingFlags.Instance);
            var operatorBytes = BuildOperatorMessage(vesselId, "Test Craft", "Jeb", "Jeb", Guid.Empty, "", true);
            onBda.Invoke(instance, new object[] { null, operatorBytes, operatorBytes.Length });

            var afterOperator = (ServerSnapshot)build.Invoke(instance, new object[] { config, DateTime.UtcNow, null });
            var withOperator = afterOperator.Vessels.FirstOrDefault(v => v.Id == vesselId.ToString());
            Check("BDA operator synced", withOperator != null && withOperator.Operator == "Jeb");
            Check("BDA firing state synced", withOperator != null && withOperator.BdaFiring);

            var destroyBytes = BuildDestroyedMessage(vesselId, "Test Craft", Guid.Empty, "Destroyed", "AIM-120");
            onBda.Invoke(instance, new object[] { null, destroyBytes, destroyBytes.Length });

            var afterKill = (ServerSnapshot)build.Invoke(instance, new object[] { config, DateTime.UtcNow, null });
            Check("BDA destroyed event received",
                afterKill.CombatEvents.Any(e => e.Type == "destroyed" && e.Target == "Test Craft"));

            var editorBytes = BuildEditorMessage("SPH", "Test Plane", 42, 12.5f, 12345f, 2, "机炮x2", "wingx4");
            var onEditor = pluginType.GetMethod("OnEditorMessage", BindingFlags.NonPublic | BindingFlags.Instance);
            onEditor.Invoke(instance, new object[] { null, editorBytes, editorBytes.Length });

            var afterEditor = (ServerSnapshot)build.Invoke(instance, new object[] { config, DateTime.UtcNow, null });
            Check("editor craft received", afterEditor.Editors.Any(e => e.CraftName == "Test Plane"));
            Check("editor facility received", afterEditor.Editors.Any(e => e.Facility == "SPH"));

            store.GetType()
                .GetMethods()
                .First(m => m.Name == "TryRemove" && m.GetParameters().Length == 2)
                .Invoke(store, new object[] { vesselId, null });
        }
        catch (Exception e)
        {
            var inner = e is TargetInvocationException tie ? tie.InnerException : e;
            Check("BDA snapshot threw " + inner.GetType().Name + ": " + inner.Message, false);
        }
        finally
        {
            try
            {
                if (instance != null)
                {
                    var pluginType = instance.GetType();
                    pluginType.GetMethod("OnServerStop").Invoke(instance, null);
                }
            }
            catch
            {
                // ignored
            }
        }
    }

    private static byte[] BuildOperatorMessage(
        Guid vesselId,
        string vesselName,
        string controller,
        string crew,
        Guid targetId,
        string targetName,
        bool firing)
    {
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write((byte)1); // version
            writer.Write((byte)1); // OperatorState
            writer.Write(vesselId.ToByteArray());
            writer.Write(vesselName);
            writer.Write(controller);
            writer.Write(crew);
            writer.Write(""); // team
            writer.Write(targetId.ToByteArray());
            writer.Write(targetName);
            writer.Write(false); // underAttack
            writer.Write(firing);
            writer.Write(100f); // hp
            writer.Write(100f); // maxHp
            writer.Write(42); // partCount
            writer.Write("机炮×2");
            writer.Flush();
            return stream.ToArray();
        }
    }

    private static byte[] BuildDestroyedMessage(
        Guid vesselId,
        string vesselName,
        Guid attackerId,
        string reason,
        string weapon)
    {
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write((byte)1); // version
            writer.Write((byte)3); // VesselDestroyed
            writer.Write(vesselId.ToByteArray());
            writer.Write(vesselName);
            writer.Write(attackerId.ToByteArray());
            writer.Write(reason);
            writer.Write(weapon);
            writer.Flush();
            return stream.ToArray();
        }
    }

    private static byte[] BuildEditorMessage(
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
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write((byte)1);
            writer.Write((byte)1);
            writer.Write(facility);
            writer.Write(craftName);
            writer.Write(partCount);
            writer.Write(mass);
            writer.Write(cost);
            writer.Write(crew);
            writer.Write(weapons);
            writer.Write(topParts);
            writer.Flush();
            return stream.ToArray();
        }
    }

    private static void TestConversationMemory()
    {
        var memory = new ConversationMemory();
        memory.Append("Jeb|build", "这架飞机怎么样？", "太重了。", 300, 8);
        memory.Append("Jeb|build", "那机翼呢？", "翼载偏高。", 300, 8);

        var history = memory.Get("Jeb|build", 300, 8);
        Check("context memory keeps turns", history.Count == 4);
        Check("context memory roles", history[0].Role == "user" && history[1].Role == "assistant");

        var other = memory.Get("Val|build", 300, 8);
        Check("context memory isolated by player", other.Count == 0);
    }

    private static void TestModCheckComparer()
    {
        var server = new ModManifest
        {
            Mods = new System.Collections.Generic.List<string> { "A", "B" },
            Dlls = new System.Collections.Generic.Dictionary<string, string> { { "A/a.dll", "hash1" } }
        };
        var client = new ModManifest
        {
            Mods = new System.Collections.Generic.List<string> { "A", "B" },
            Dlls = new System.Collections.Generic.Dictionary<string, string> { { "A/a.dll", "hash1" } }
        };

        string message;
        Check("mod check exact match", ModManifestComparer.Compare(server, client, out message));

        client.Mods.Add("C");
        Check("mod check rejects extra mod", !ModManifestComparer.Compare(server, client, out message));

        client.Mods.Remove("C");
        client.Dlls["A/a.dll"] = "hash2";
        Check("mod check rejects changed dll", !ModManifestComparer.Compare(server, client, out message));
    }

    private static void TestPilotStoreAndBets()
    {
        var path = Path.Combine(Path.GetTempPath(), "lmp-ai-pilot-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var store = new PilotStore();
            store.Configure(path, 1000, 10, 1000, 2, 0);
            store.Load();

            var profile = store.GetOrCreate("Jeb");
            Check("profile starts with balance", profile.Balance == 1000);

            string message;
            Check("place bet", store.PlaceBet("Jeb", "Val", 100, out message));
            var afterBet = store.Get("Jeb");
            Check("bet deducts balance", afterBet.Balance == 900 && afterBet.ActiveBetTarget == "Val");

            var settled = store.SettleBets("Val");
            Check("bet settles", settled.Count == 1 && settled[0].Payout == 200);
            var afterSettle = store.Get("Jeb");
            Check("bet payout", afterSettle.Balance == 1100 && afterSettle.ActiveBetTarget == "");

            store.RecordDeath("Val", "Jeb", "20mm", "Val Craft", false);
            var killer = store.Get("Jeb");
            var victim = store.Get("Val");
            Check("kill counted", killer.Kills == 1 && killer.WeaponKills["20mm"] == 1);
            Check("death counted", victim.Deaths == 1 && victim.Crashes == 0);

            var reloaded = new PilotStore();
            reloaded.Configure(path, 1000, 10, 1000, 2, 0);
            reloaded.Load();
            Check("profile persists", reloaded.Get("Jeb").Kills == 1);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private static void TestBlackBox()
    {
        var recorder = new BlackBoxRecorder();
        recorder.Add("Jeb", new BlackBoxSample
        {
            TimeUtc = DateTime.UtcNow.AddSeconds(-2).ToString("o"),
            Vessel = "Test Craft",
            AltitudeM = 500,
            SpeedMps = 200,
            Parts = 40
        });
        recorder.Add("Jeb", new BlackBoxSample
        {
            TimeUtc = DateTime.UtcNow.AddSeconds(-1).ToString("o"),
            Vessel = "Test Craft",
            AltitudeM = 100,
            SpeedMps = 350,
            Parts = 20
        });

        var report = recorder.Build("Jeb", Guid.NewGuid().ToString(), "Test Craft",
            "Val", "20mm", "Destroyed", new List<string> { "hit" });
        Check("black box samples", report.SampleCount == 2);
        Check("black box max speed", report.MaxSpeedMps == 350);
        Check("black box min altitude", report.MinAltitudeM == 100);
        Check("black box parts", report.MaxParts == 40 && report.MinParts == 20);
    }

    private static void TestAiClient(MockAiServer mock)
    {
        try
        {
            var cfg = new PluginConfig();
            cfg.Ai.BaseUrl = "http://127.0.0.1:18081/v1";
            cfg.Ai.ApiKey = "test-key";
            cfg.Ai.Model = "mock-model";
            cfg.Ai.TimeoutSeconds = 10;
            cfg.Ai.UseJsonMode = true;
            cfg.Normalize();

            var snapshot = new ServerSnapshot
            {
                ServerName = "Unit Test Server",
                TimestampUtc = "2026-01-01 00:00:00 UTC",
                PlayerCount = 1
            };
            snapshot.Players.Add(new PlayerSnapshot { Name = "Jeb", Status = "Flying" });
            snapshot.Vessels.Add(new VesselSnapshot
            {
                Id = Guid.NewGuid().ToString(),
                Name = "Test Craft",
                Type = "Ship",
                Body = "Kerbin",
                AltitudeM = 80000,
                Active = true
            });

            var decision = new AiClient()
                .AskAsync(cfg, snapshot, CancellationToken.None)
                .GetAwaiter()
                .GetResult();

            var forcePrompt = PromptBuilder.BuildUserPrompt(snapshot, true);
            Check("force prompt asks AI to speak", forcePrompt.Contains("administrator requested"));

            var systemPrompt = PromptBuilder.BuildSystemPrompt(cfg);
            Check("language rule defaults to Chinese", systemPrompt.Contains("default output language is Simplified Chinese"));

            var englishSnapshot = new ServerSnapshot { ServerName = "Test", UserInput = "hello" };
            var englishPrompt = PromptBuilder.BuildUserPrompt(englishSnapshot);
            Check("language rule follows userInput", englishPrompt.Contains("If snapshot.userInput is non-empty"));

            var qaSystem = PromptBuilder.BuildQaSystemPrompt(cfg);
            var qaPrompt = PromptBuilder.BuildQaUserPrompt(englishSnapshot);
            Check("QA persona is BDArmory", qaSystem.Contains("BDArmory"));
            Check("QA prompt answers the question", qaPrompt.Contains("Answer snapshot.userInput"));
            Check("taunt rule present", PromptBuilder.BuildSystemPrompt(cfg).Contains("TAUNT RULE"));
            Check("build persona present", PromptBuilder.BuildBuildSystemPrompt(cfg).Contains("建造"));
            Check("build prompt uses editors", PromptBuilder.BuildBuildUserPrompt(englishSnapshot).Contains("snapshot.editors"));

            var longText = string.Concat(Enumerable.Repeat("中文Emoji🚀", 30));
            var chunks = MessageSplitter.SplitByUtf8Bytes(longText, 128);
            Check("splitter produces multiple chunks", chunks.Count > 1);
            Check("splitter keeps every chunk <= 128 bytes",
                chunks.All(c => System.Text.Encoding.UTF8.GetByteCount(c) <= 128));
            Check("splitter preserves content", string.Concat(chunks) == longText);

            Check("AI client got message", decision.ShouldSend && decision.Message == "mock reply");
            Check("sent Authorization header", mock.AuthorizedRequests >= 2);
            Check("retried without response_format", mock.Requests == 2);
            Check("request path is /v1/chat/completions", mock.LastPath == "/v1/chat/completions");
        }
        catch (Exception e)
        {
            Check("AI client threw " + e.GetType().Name + ": " + e.Message, false);
        }
    }

    private static void Check(string name, bool ok)
    {
        Console.WriteLine((ok ? "PASS  " : "FAIL  ") + name);
        if (!ok) _failures++;
    }

    /// <summary>
    /// 极简 OpenAI mock：第一次请求带 response_format 时返回 400，用来测试插件的自动降级重试。
    /// </summary>
    private sealed class MockAiServer : IDisposable
    {
        private readonly TcpListener _listener;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private readonly Task _acceptLoop;
        private int _requests;
        private int _authorized;

        public MockAiServer(int port)
        {
            _listener = new TcpListener(IPAddress.Loopback, port);
            _listener.Start();
            _acceptLoop = Task.Run(AcceptLoopAsync);
        }

        public int Requests => Volatile.Read(ref _requests);
        public int AuthorizedRequests => Volatile.Read(ref _authorized);
        public volatile string LastPath = "";

        private async Task AcceptLoopAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false);
                }
                catch
                {
                    break;
                }

                _ = Task.Run(() => HandleAsync(client));
            }
        }

        private async Task HandleAsync(TcpClient client)
        {
            try
            {
                using (client)
                using (var stream = client.GetStream())
                {
                    var headerBytes = new List<byte>();
                    var one = new byte[1];
                    while (headerBytes.Count < 64 * 1024)
                    {
                        var n = await stream.ReadAsync(one, 0, 1).ConfigureAwait(false);
                        if (n <= 0) return;
                        headerBytes.Add(one[0]);
                        var count = headerBytes.Count;
                        if (count >= 4 &&
                            headerBytes[count - 4] == 13 && headerBytes[count - 3] == 10 &&
                            headerBytes[count - 2] == 13 && headerBytes[count - 1] == 10)
                            break;
                    }

                    var header = Encoding.ASCII.GetString(headerBytes.ToArray());
                    var lines = header.Split(new[] { "\r\n" }, StringSplitOptions.None);
                    var requestLine = lines.FirstOrDefault() ?? "";
                    var parts = requestLine.Split(' ');
                    LastPath = parts.Length >= 2 ? parts[1] : "";

                    var contentLength = 0;
                    var authorized = false;
                    foreach (var line in lines)
                    {
                        if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                            int.TryParse(line.Substring(15).Trim(), out contentLength);
                        if (line.StartsWith("Authorization:", StringComparison.OrdinalIgnoreCase) &&
                            line.IndexOf("Bearer test-key", StringComparison.Ordinal) >= 0)
                            authorized = true;
                    }

                    Interlocked.Increment(ref _requests);
                    if (authorized) Interlocked.Increment(ref _authorized);

                    var body = new byte[contentLength];
                    var offset = 0;
                    while (offset < contentLength)
                    {
                        var n = await stream.ReadAsync(body, offset, contentLength - offset).ConfigureAwait(false);
                        if (n <= 0) break;
                        offset += n;
                    }

                    var bodyText = Encoding.UTF8.GetString(body, 0, offset);

                    if (!authorized)
                    {
                        await WriteAsync(stream, 401, "Unauthorized",
                            "{\"error\":{\"message\":\"bad key\"}}").ConfigureAwait(false);
                        return;
                    }

                    if (bodyText.Contains("\"response_format\""))
                    {
                        await WriteAsync(stream, 400, "Bad Request",
                            "{\"error\":{\"message\":\"response_format unsupported\"}}").ConfigureAwait(false);
                        return;
                    }

                    const string content = "{\\\"should_send\\\":true,\\\"message\\\":\\\"mock reply\\\"}";
                    var json = "{\"choices\":[{\"message\":{\"role\":\"assistant\",\"content\":\"" + content + "\"}}]}";
                    await WriteAsync(stream, 200, "OK", json).ConfigureAwait(false);
                }
            }
            catch
            {
                // mock 只服务测试，不关心异常
            }
        }

        private static async Task WriteAsync(Stream stream, int code, string reason, string body)
        {
            var bytes = Encoding.UTF8.GetBytes(body);
            var head = $"HTTP/1.1 {code} {reason}\r\nContent-Type: application/json\r\n" +
                       $"Content-Length: {bytes.Length}\r\nConnection: close\r\n\r\n";
            var headBytes = Encoding.ASCII.GetBytes(head);
            await stream.WriteAsync(headBytes, 0, headBytes.Length).ConfigureAwait(false);
            await stream.WriteAsync(bytes, 0, bytes.Length).ConfigureAwait(false);
            await stream.FlushAsync().ConfigureAwait(false);
        }

        public void Dispose()
        {
            _cts.Cancel();
            try { _listener.Stop(); } catch { }
            try { _acceptLoop.Wait(1000); } catch { }
        }
    }
}
