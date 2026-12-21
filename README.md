# LmpAiRelay — LMP 服务端 AI 观察插件

让 AI 看见 KSP 多人服务器里的玩家飞船遥测，并由 AI 判断“此刻要不要说一句话”，
再把这句话输出到服务器终端（可选：同时发到游戏内聊天）。

- 适用服务端：**LunaMultiplayer 0.29.2 / .NET 6**（本机已验证）
- 客户端：**不需要**安装任何额外 Mod；插件完全跑在服务端
- 依赖：只使用 .NET 6 BCL + LMP 自带的 `Server.dll`，不引入第三方 NuGet 包

---

## 1. 它做什么

每个检查周期（默认 60 秒）：

1. 从 `Server.System.VesselStoreSystem.CurrentVessels` 读取飞船遥测；
2. 从 `ServerContext.Clients` 读取在线玩家；
3. 组装一份 JSON 快照（玩家、飞船名称/类型/轨道/高度/归属等）；
4. 调用 OpenAI 兼容的 `/chat/completions` 接口；
5. 解析 AI 返回的 `{"should_send": true/false, "message": "..."}`；
6. 如果 `should_send=true`，经过本地频率限制后：
   - 输出到服务器控制台/日志（默认开启）；
   - 可选广播到 LMP 游戏内聊天（默认关闭）。

插件不会修改存档、不会踢人、不会执行 AI 返回的任何指令，只读取遥测并输出文本。

---

## 2. 文件

```
lmp-ai-plugin/
├─ src/
│  ├─ Plugin.cs        # ILmpPlugin 实现：生命周期、遥测采集、频率限制、输出
│  ├─ AiClient.cs      # OpenAI 兼容 HTTP 客户端、Prompt、JSON 解析
│  ├─ Config.cs        # config.json 读写、默认值、API Key 解析
│  ├─ Models.cs        # 发给 AI 的快照 DTO
│  └─ AssemblyInfo.cs
├─ tests/Harness.cs    # 冒烟测试（加载插件、解析器、mock AI 服务）
├─ build.ps1           # 无需安装 SDK 的编译脚本（自带 Roslyn）
├─ run-tests.ps1
├─ LmpAiRelay.csproj   # 有 .NET 6 SDK 时可直接 dotnet build
├─ config.example.json
└─ dist/
   ├─ LmpAiRelay.dll   # 编译好的插件
   └─ config.json      # 默认配置（复制到服务端后填写 Key）
```

---

## 3. 安装

1. 把 `dist/LmpAiRelay.dll` 复制到服务端：

   ```
   C:\LMPServer\Plugins\LmpAiRelay.dll
   ```

2. 把 `dist/config.json` 复制到：

   ```
   C:\LMPServer\Plugins\AiRelay\config.json
   ```

3. 编辑 `config.json`，至少填写 AI 接口和 Key：

   ```json
   "ai": {
     "baseUrl": "https://api.deepseek.com/v1",
     "model": "deepseek-chat",
     "apiKey": "sk-你的key"
   }
   ```

   也可以不写 `apiKey`，改为设置环境变量 `LMP_AI_API_KEY`（推荐，避免 Key 落在配置文件里）。

4. 重启 LMP 服务端。日志出现下面内容即加载成功：

   ```
   [Info]: [AiRelay] 配置路径: ...\Plugins\AiRelay\config.json
   [Info]: [AiRelay] 已启动：每 60s 检查一次，模型 deepseek-chat，接口 ...
   ```

5. 服务器里有人在线、且飞船有遥测后，等待一个检查周期即可看到 AI 消息。

> 首次启动会自动生成默认 `config.json`（如果不存在）。生成后请填写 Key 再重启，或直接改文件等待热重载。

---

## 4. 配置说明

配置支持热重载：保存 `config.json` 后，下一个检查周期自动生效，不需要重启。

| 字段 | 默认 | 说明 |
|---|---|---|
| `enabled` | `true` | 总开关 |
| `checkIntervalSeconds` | `60` | 每隔多少秒检查/请求一次，最小 10 |
| `minSecondsBetweenMessages` | `180` | 两条消息之间的硬性最小间隔 |
| `maxMessagesPerHour` | `8` | 每小时最多发几条 |
| `maxApiCallsPerHour` | `30` | 每小时最多调用几次 AI（控制成本） |
| `activeVesselWindowSeconds` | `900` | 多久内有遥测才算“活动飞船” |
| `onlyActiveVessels` | `true` | 只把活动飞船发给 AI；刚启动无遥测时自动放宽 |
| `maxVessels` | `25` | 快照里最多几艘飞船，防止 prompt 过大 |
| `onlyWhenPlayersOnline` | `true` | 无人在线时不调用 AI，省 token |
| `ai.baseUrl` | `https://api.deepseek.com/v1` | OpenAI 兼容接口根地址 |
| `ai.chatCompletionsPath` | `/chat/completions` | 也可直接写完整 URL |
| `ai.model` | `deepseek-chat` | 模型名 |
| `ai.apiKey` | `""` | 支持明文、`env:NAME`、`${NAME}`；留空读环境变量 |
| `ai.apiKeyEnvironmentVariable` | `LMP_AI_API_KEY` | 未填 `apiKey` 时读取的环境变量 |
| `ai.temperature` | `0.8` | 0–2 |
| `ai.maxTokens` | `220` | 单次回复上限 |
| `ai.timeoutSeconds` | `45` | HTTP 超时 |
| `ai.useJsonMode` | `true` | 请求 `response_format=json_object`；服务端 400 时自动去掉重试 |
| `ai.plainTextFallback` | `false` | 模型不返回 JSON 时，是否把整段文本当消息 |
| `ai.systemPrompt` | 中文任务控制提示词 | 可自行修改人设/规则 |
| `ai.extraHeaders` | `{}` | 额外请求头，例如某些中转服务需要 |
| `output.console` | `true` | 输出到服务器控制台 + `logs/` |
| `output.gameChat` | `false` | 同时广播到游戏内 LMP 聊天 |
| `output.prefix` | `[AI]` | 消息前缀 |
| `output.maxMessageLength` | `240` | 控制台显示的字符上限 |
| `output.maxMessageBytes` | `128` | 游戏内聊天单条 UTF-8 字节上限；超出会自动拆成多条发送 |
| `filter.excludedVesselTypes` | Debris/Flag/SpaceObject/Unknown | 不发给 AI 的飞船类型 |
| `commentator.enabled` | `true` | BDA 战况解说模式；无战斗事件时不调用 AI |
| `commentator.minSecondsBetweenMessages` | `20` | 解说模式下两条播报的最小间隔 |
| `commentator.maxMessagesPerHour` | `30` | 解说模式每小时最多播报几条 |
| `commentator.onlyWhenEvents` | `true` | 只有检测到击毁/受损/缠斗才调用 AI |
| `commentator.dogfightDistanceM` | `5000` | 两架 BDA 战机多近算缠斗 |
| `qa.enabled` | `true` | `!bda` 玩法问答开关 |
| `qa.chatCommand` | `!bda` | 问答命令前缀 |
| `qa.cooldownSeconds` | `10` | 问答冷却 |
| `qa.maxPerHour` | `30` | 每小时最多问答次数 |
| `build.enabled` | `true` | `!ai` 建造讲解开关 |
| `build.chatCommand` | `!ai` | 建造问答命令 |
| `build.cooldownSeconds` | `10` | 建造问答冷却 |
| `build.maxPerHour` | `30` | 每小时最多建造问答次数 |
| `taunt.enabled` | `true` | 解说时允许轻度嘲讽 |
| `taunt.level` | `3` | `0` 关闭，`1` 轻度，`2` 辛辣，`3` 非常尖锐（仍禁止人身攻击/歧视/隐私） |
| `personality.enabled` | `true` | 是否附加自定义人格 |
| `personality.name` | `毒舌任务控制` | 人格名称，仅用于提示词标记 |
| `personality.prompt` | 见示例 | 自由文本人格设定 |
| `context.enabled` | `true` | 开启 5 分钟短期对话记忆 |
| `context.ttlSeconds` | `300` | 同一玩家对话保留时间 |
| `context.maxMessages` | `8` | 最多带多少条历史消息 |
| `modCheck.enabled` | `true` | 严格模组校验；客户端多/少一个都拒绝 |
| `modCheck.manifestPath` | `Plugins/AiRelay/modlist.json` | 服务端清单路径 |
| `fun.enabled` | `true` | 趣味功能总开关 |
| `fun.blackBoxEnabled` | `true` | 黑匣子事故复盘 |
| `fun.profilesEnabled` | `true` | 飞行员档案/排行榜 |
| `fun.bettingEnabled` | `true` | 虚拟币竞猜 |
| `fun.startingBalance` | `1000` | 新玩家初始金币 |
| `fun.minBet` / `fun.maxBet` | `10` / `1000` | 单次下注范围 |
| `fun.payoutMultiplier` | `2` | 押中后返还 = 下注 × 倍数 |
| `fun.profileFile` | `profiles.json` | 档案文件，相对配置文件目录 |

### “终端”是哪里？

- `output.console=true`：写到服务端控制台，同时进入 `C:\LMPServer\logs\lmpserver_*.log`。
- `output.gameChat=true`：通过 `MessageQueuer.SendToAllClients<ChatSrvMsg>` 广播到所有客户端聊天窗口，
  发送者显示为 `GeneralSettings.SettingsStore.ConsoleIdentifier`（默认 `KSC RADIO`）。

LMP 单条聊天消息上限约 128 字节（UTF-8，中文通常 3 字节/字）。插件会按字节安全拆分：
每条都不超过 `output.maxMessageBytes`（默认 128），不会把中文或 emoji 截断成乱码。
例如 AI 返回一条 200 字节的中文，会被拆成 2 条依次发送。

两个可以同时开。只想让 AI 说话给玩家看，就把 `gameChat` 设为 `true`。

---

## 4.1 主动触发（不等 60 秒）

安装后有三种触发方式：

### 服务器控制台

```
/ai            # 立即评估一次，AI 仍可能选择沉默
/ai force      # 强制 AI 现在说一句（测试链路最方便）
/ai 你好       # 附带文本，AI 用中文回复
/ai hello      # 附带文本，AI 用英文回复
/ai force 你好 # 强制发言 + 中文
/ai status     # 查看启用状态、玩家数、API/消息计数
/ai help
```

### 游戏内聊天

```
!ai 我这架飞机怎么样？   # 建造讲解师（使用 VAB/SPH 数据）
!ai force               # 强制触发一次战况解说
!ai status              # 查看状态
!bda 导弹怎么锁定？      # BDA 玩法问答
```

`!ai` 默认是**建造讲解师**；`!ai force` 才触发战况解说。
命令消息会被插件拦截，不会当成普通聊天发出去；命令反馈和 AI 消息都通过
`MessageQueuer.SendToAllClients<ChatSrvMsg>` 全服广播，效果等同于服务器 `/say`，不会私聊。
用 `manualTrigger.allowedPlayers` 可以限制只有指定玩家能用，留空表示所有已认证玩家。
如果不想让“状态/冷却”等命令反馈也广播，把 `replyInChat` 设为 `false`。

### 定时自动

就是前面说的每 `checkIntervalSeconds` 秒自动检查一次。

`/ai force` 会绕过“每小时消息上限 / 重复消息 / 冷却”，但仍然受
`maxApiCallsPerHour` 限制，适合第一次安装时验证 API Key 和输出。

相关配置：

```json
"manualTrigger": {
  "enabled": true,
  "enableConsoleCommand": true,
  "enableChatCommand": true,
  "chatCommand": "!ai",
  "cooldownSeconds": 15,
  "allowedPlayers": [],
  "replyInChat": true
}
```

---

## 4.2 输出语言

默认是**简体中文**；只有玩家主动触发并且附带文本时，才由那段文本决定语言：

- 自动轮询：中文；
- `!ai` 建造问答：跟随问题语言；
- `!ai force`（不带文本）：中文；
- `!ai force hello`：强制战况解说 + 英文；
- `!bda` 问答：跟随问题语言。

插件把主动触发时附带的文本放进快照的 `userInput`，并在系统提示末尾追加一条
最高优先级的语言规则：默认中文，`userInput` 非空时改用该文本的语言。
玩家名、飞船名保持原样。

---

## 4.3 BDA 讲解师

### 玩法问答

玩家在游戏聊天里提问：

```
!bda 导弹怎么锁定目标？
!bda how do I flare a missile?
```

控制台：

```
/bda AIM-120 的不可逃逸区怎么判断？
```

回答会用提问的语言，并通过 `/say` 全服广播，单条不超过 128 字节。
`qa.enabled=false` 可关闭。

### 战况解说

`commentator.enabled` 默认开启。每轮检查会分析活动飞船里的 BDA 模块：

- `ModuleWeapon`：机炮数量；
- `MissileLauncher`：导弹发射器数量；
- `MissileFire`：火控；
- `HitpointTracker`：HP / 剩余装甲。

可检测的事件：

- **destroyed**：飞船被移除，且移除原因包含 Destroyed/Killed/Crash/Exploded，或 `KillOnReceive`；
- **damage**：部件数减少，或 `HitpointTracker` 的 HP 总量下降；
- **dogfight**：两架 BDA 战机距离小于 `dogfightDistanceM`（默认 5 km）。

只有检测到事件时才调用 AI（`onlyWhenEvents=true`），解说冷却默认 20 秒，
每小时最多 30 条，避免刷屏。

### 限制

- LMP 服务端**没有可靠的“谁击杀了谁”**：只能确认某艘船被移除/受损，不能确认攻击者。
  提示词明确要求 AI 不编造击杀者。
- 伤害和部件损失按 `checkIntervalSeconds` 采样，可能有几秒到十几秒延迟。
- 武器开火本身不是独立事件；解说依据的是状态变化、消失和距离。
- 如果某艘 BDA 战机没有 `HitpointTracker` 或武器模块，可能只能被识别为普通飞船。

配置示例：

```json
"commentator": {
  "enabled": true,
  "minSecondsBetweenMessages": 20,
  "maxMessagesPerHour": 30,
  "onlyWhenEvents": true,
  "eventWindowSeconds": 60,
  "dogfightDistanceM": 5000
},
"qa": {
  "enabled": true,
  "chatCommand": "!bda",
  "cooldownSeconds": 10,
  "maxPerHour": 30
}
```

### 客户端数据（BDACombat 通道）

服务端已经注册 LMP Mod 消息通道 `BDACombat`。安装了客户端插件后，服务端会收到：- 飞船操控者（以发送消息的 LMP 客户端为准）；
- 当前目标、是否开火、是否被攻击；
- BDA 的 HP/最大 HP、部件数、武器摘要；
- 部件被摧毁、飞船被击毁，以及攻击者飞船 ID（如果客户端能拿到）。

客户端消息格式（小端二进制，`BinaryWriter` 默认 UTF-8 字符串）：

```
byte version = 1
byte type
  type 1 OperatorState:
    Guid vesselId, string vesselName, string controller, string crew, string team,
    Guid targetId, string targetName, bool underAttack, bool firing,
    float hp, float maxHp, int partCount, string weapons
  type 2 PartDestroyed:
    Guid vesselId, string vesselName, Guid attackerVesselId, string partName, string weapon
  type 3 VesselDestroyed:
    Guid vesselId, string vesselName, Guid attackerVesselId, string reason, string weapon
```

服务端会优先用 `attackerVesselId` 找操控者；找不到时，用 20 秒内“谁把该船设为目标”来推断，
仍然无法确认时不会编造击杀者。

### 没有客户端时测试

控制台输入：

```
/bdatest
/bdatest SomePlayer
```

会向 `BDACombat` 解析器注入一条伪造的“操控者 + 击毁”数据，然后立刻触发一次 AI 解说。
它走的是和真实客户端完全相同的解析/事件/解说路径，只是不经过网络认证，适合在电脑进不了游戏时验证链路。

### 客户端插件（BdaRelay）

源码在 `client/`，编译产物安装到玩家端：

```
<KSP>\GameData\BdaRelay\BdaRelay.dll
```

客户端引用 KSP 程序集，BDA/LMP 用反射访问；构建需要 KSP 的 `KSP_x64_Data\Managed`，
`-KspDir` 支持相对路径，也可以设置 `KSP_DIR`：

```powershell
powershell -ExecutionPolicy Bypass -File .\client\build-client.ps1 -KspDir "..\..\Kerbal Space Program"
```

#### 机械故障系统（BdaRelay 0.6+）

飞行中每个部件都可能发生机械故障：

- 引擎着火（关闭推力 + 火焰/烟雾/灯光）
- 燃料泄漏（持续掉燃料 + 烟雾）
- 液压失效（控制面权限清零）
- 刹车失灵
- 电源故障（命令舱/探测器掉电）
- 降落伞失效
- 太阳能板失效
- 反作用轮失效
- 结构损伤（降低抗冲击）

触发概率与本机 BDA 飞船的 `currentHP/totalHP` 挂钩，每 2 秒检查一次；生命值越低，
损坏概率越高。普通非 BDA 飞船也会以很低概率发生。

故障发生时客户端通过 `MechanicalFailure` 通道发给服务端，服务端核实发送者后广播给所有客户端。
屏幕左下角会显示通知框：橙色边框、蓝色底、黄色字，内容为：

```
玩家名 的 飞船名 出现了故障 故障名
```

BDA 生命值通过本地 `MissileFire` 反射读取。

#### 完整客户端包自解压安装器

完整的离线客户端模组包安装器：

```text
LMP-Modpack-Setup-v17o.exe
```

它内嵌完整客户端模组包（不含原版 `Squad/SquadExpansion` 与空的 `Custom`，这三项安装时保留目标 KSP 里的原版）和最新的 `BdaRelay 0.6.11`。双击后：

- 检查 KSP_x64 是否正在运行；
- 扫描所有本地磁盘的 `KSP_x64.exe`，只保留带 `GameData` 的实例；
- 找到多个实例时列出编号和完整路径，让你输入编号选择（0 取消）；
- 确认后替换所选实例 `GameData` 中包内的模组目录；
- 未包含在包内的额外模组移动到 `GameData_Installer_Removed_*` 备份目录；
- 保留目标 KSP 的 `Squad`、`SquadExpansion`、`Custom`；
- 解压后叠加 `BdaRelay 0.6.11`；
- 清除 `ModuleManager.ConfigCache / ConfigSHA / Physics / TechTree`，让 KSP 首次启动重建缓存；
- 删除 BDArmory 遗留的 `Plugins/BahaTurret.dll`（它引用 KSP 1.12 已移除的 `KSPUtil`，会报“BahaTurret 缺 KSPUtil 前置”）。

首次启动在“加载部件升级”阶段可能停留数分钟，这是 ModuleManager 重建补丁缓存，不是卡死；请等它完成，不要强退。如果超过 10 分钟且 CPU 为 0，请把 KSP 目录下的 `KSP.log` 末尾发来排查。

不联网，所有文件都在 EXE 内。Windows 单个 PE 文件有 4GB 限制，所以原版 `Squad/SquadExpansion` 不重复打包。

重新打包（需要先准备裁剪掉原版目录的包）：

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\build-setup.ps1 `
  -PayloadZip ".\build\LMP-pack-v17-trimmed.zip" `
  -OverlayZip ".\BdaRelay-v0.6.11.zip" `
  -OutFile ".\LMP-Modpack-Setup-v17o.exe"
```

安装器清单要求 `requireAdministrator`，启动时会弹 UAC；并且在删除任何模组目录前先对 GameData 做写入测试，没有权限会直接报错，不会留下半套文件。

如果 KSP 位于 `Program Files` 等受保护目录，右键“以管理员身份运行”（正常双击也会弹 UAC）。

#### 在线下载版安装器

不想带 3GB 文件，可以用在线版：

```text
LMP-Modpack-Online-Setup-v17o.exe
```

- 体积只有几十 KB
- 从这台服务器的 Caddy 地址下载：
  `http://xiaomanbolmp.seven-cloud.cn/file/LMP-pack-v17-trimmed.zip`
- 文件级清单：
  `http://xiaomanbolmp.seven-cloud.cn/file/LMP-pack-manifest.json`
- 更新器优先使用文件清单，只下载缺失或哈希不同的文件；缺少超过一半时才回退完整包
- 下载和解压都有控制台进度条
- 同样支持实例选择、管理员权限检查、写入预检、清理 MM 缓存、移除 BahaTurret
- 需要客户端能访问上述 HTTP 地址

服务器上的完整包位于：

```text
C:\LMP SERVER PACK\PACKS\LMP-pack-v17-trimmed.zip
```

这台服务器的 Caddy 为 `/file/*` 提供了 HTTP 直连（其他路径仍跳 HTTPS），避免部分 Windows/.NET 客户端与 Caddy ECDSA 证书的 Schannel 兼容问题。

#### 模组校验失败自动更新

BdaRelay 0.6.11 起，模组校验失败不再只是显示提示框退出，而是：

1. 启动 `GameData/BdaRelay/BdaRelayUpdater.exe`（UAC 提权）；
2. 自动退出 KSP；
3. 更新器等待 `KSP_x64` 退出；
4. 获取服务器文件清单，比对本地 `GameData`；
5. 只下载缺失/哈希不同的文件，删除包外文件，把多余模组移到备份目录；如果本地缺文件超过一半，则回退为下载完整包；
6. 保留 `Squad/SquadExpansion/Custom`，清理 MM 缓存，删除 `BahaTurret.dll`；
7. 安装完成后自动重启 KSP。

如果更新器文件不存在或启动失败，才退回原来的全屏校验失败提示。首次升级到 0.6.11 需要手动运行一次 v17o 安装器。

### Debug & Dev 模式

配置文件在 `GameData\BdaRelay\BdaRelay.cfg`：

```text
BdaRelayConfig
{
    debugDev = false
    devReport = false
}
```

把 `debugDev` 改成 `true` 后，在游戏内按 **LeftAlt+D** 会弹出密码框，密码为：

```text
260167
```

`devReport = true` 时，模组校验失败会把服务端差异写成 JSON，保存到 KSP 根目录：

```text
< KSP 根目录 >\BdaRelay-modcheck-report.json
```

JSON 包含 `extraMods`、`missingMods`、`extraDlls`、`missingDlls`、`changedDlls` 和 `message`。

解锁后可开关：

- 客户端模组校验
- 30 秒定时复查
- 内存看门狗
- 调试 HUD

并可以立即执行模组校验、清理 ModuleManager 缓存、打开 BdaRelay 目录或 KSP 日志、重新加载配置。调试面板只对本次运行有效；关闭配置或重启后需要重新解锁。

### 直接对话

`!ai <内容>` 也可以直接和 AI 聊天：

```text
!ai 你好，今天服务器怎么样？
```

- 在 VAB/SPH 里有编辑器数据时，`!ai` 仍然优先作为建造问答；
- 没有编辑器数据时，会自动退化为通用对话，不再要求必须进入 VAB/SPH；
- 对话使用和建造问答相同的冷却与每小时次数限制。

### Dev 测试模式（故障测试）

`BdaRelay.cfg` 里新增：

```text
devTest = false
devFailure = false
```

- `devTest = true`：
  - 飞行中每个部件右键菜单增加 **立即故障** 按钮；
  - 游戏内 **LeftAlt+F** 弹出密码框，密码同样是 **260167**；
  - 解锁后可以随机故障、全部故障、清除故障、补满资源、切换快速随机故障、显示调试 HUD 等。
- `devFailure = true`：
  - 强制快速随机故障，不需要等低概率随机触发；
  - 也可以在 LeftAlt+F 菜单里切换。

本次只发增量更新，不再重新打完整包；完整包仍使用 v17o。

- 增量更新安装器：`LMP-Modpack-Update-Setup-v17p.exe`
  - 自动查找 KSP、请求管理员权限
  - 自动备份旧 BdaRelay 文件
  - 只覆盖 BdaRelay 和隐藏校验文件，不删除 Squad/其他模组
  - 默认开启 `devTest` 和 `devFailure`
- 增量更新 ZIP：`LMP-Modpack-Update-v17p.zip`（手工覆盖用）

### 小行星与 AI

- 小行星/彗星被 BDA 击毁时会发送 BDA 击毁事件并进入服务端击毁处理；
- 小行星和彗星不会进入 AI 飞船快照，也不会进入 AI 战斗事件上下文；
- 避免 AI 把陨石、彗星当作战斗目标进行解说；
- 相关过滤在 `filter.excludedVesselTypes` 默认值中，同时服务端对 Asteroid/Comet 做了硬编码排除。

### 嘲讽人格

战况解说可以带轻度嘲讽，由 `taunt` 控制：

```json
"taunt": {
  "enabled": true,
  "level": 3
}
```

- `level: 0`：关闭；
- `level: 1`：轻度调侃飞船、操作、坠毁；
- `level: 2`：辛辣，直接吐槽设计、载具、操作；
- `level: 3`：非常尖锐，毒舌级别，但只针对游戏内的飞船/操作，仍禁止针对现实玩家的人身攻击、外貌、种族、家庭、隐私、歧视。

### 自定义人格

不想只用等级，可以直接写一段人物设定：

```json
"personality": {
  "enabled": true,
  "name": "毒舌任务控制",
  "prompt": "你说话像一位嘴毒但专业的飞行控制员：短句、冷幽默、偶尔阴阳怪气，但从不人身攻击。喜欢用航天工程梗，偶尔叫玩家‘试飞员’。"
}
```

这段人格会附加到：

- BDA 战况解说；
- VAB/SPH 建造讲评；
- `!bda` 玩法问答；
- 黑匣子事故复盘。

人格文本在系统提示末尾，优先级高于前面的风格描述；但仍然受语言规则和安全边界约束。
`personality.enabled=false` 可关闭。

嘲讽只作用于战况解说，不会在 `!bda` 正常问答里攻击提问者。

### 服务器趣味功能（纯服务端）

这三项都不需要改客户端，也不影响严格模组校验。

#### 1. AI 黑匣子

服务端为每个玩家保留最近 90 秒/最多 80 个遥测采样。玩家坠毁或被击毁时，AI 根据最后遥测、
最大/最小高度、极速、部件数、击杀者、武器和原因广播一段事故复盘。同一玩家默认 25 秒内只报告一次。

#### 2. 飞行员档案与排行榜

```
!profile            查看自己
!profile Jeb        查看别人
!top                击杀榜前 5
```

档案统计击杀、死亡、坠机、常用武器、最近飞船；外号会按战绩自动变化，例如“跑道杀手”“导弹狂魔”、
“机炮艺术家”“空中屠夫”。数据保存在 `Plugins/AiRelay/profiles.json`。

#### 3. 虚拟币竞猜

```
!balance
!bet Jeb 100        押 Jeb 拿下下一个人头
!bet cancel         取消当前下注，退回本金
```

- 新玩家 1000 金币；
- 每人同时只有一个下注；
- 押中后按 `payoutMultiplier` 返还（默认 2 倍，含本金）；
- 只有产生“击杀者”时才结算；坠毁不会结算；
- 余额、下注和档案一起保存。

配置示例：

```json
"fun": {
  "enabled": true,
  "blackBoxEnabled": true,
  "profilesEnabled": true,
  "bettingEnabled": true,
  "startingBalance": 1000,
  "minBet": 10,
  "maxBet": 1000,
  "payoutMultiplier": 2,
  "betCooldownSeconds": 5,
  "blackBoxCooldownSeconds": 25,
  "profileFile": "profiles.json"
}
```

### VAB/SPH 编辑器数据

客户端 `BdaRelayEditorAddon` 在 VAB/SPH 每 2 秒发送：

```json
{
  "player": "Jeb",
  "facility": "SPH",
  "craftName": "Test Plane",
  "partCount": 42,
  "mass": 12.5,
  "cost": 12345,
  "crew": 2,
  "weapons": "ModuleWeaponx2",
  "topParts": "wingx4, ..."
}
```

服务端把它放进快照的 `editors` 字段。玩家可以问：

```
!ai 我这架飞机怎么样？
!ai 这架 SPH 飞机的推重比够吗？
```

AI 会以“建造讲解师”的身份，结合当前编辑器里的部件数、质量、造价、武器和主要部件回答。
编辑器数据 15 秒没有更新会自动过期。

### 测试命令

没有客户端/进不了游戏时，可以在控制台注入假数据：

```
/bdatest                 # 伪造一次 BDA 击毁，触发战况解说
/buildtest vab bad       # 只有探测器的极简飞船
/buildtest vab medium    # 有基础部件的火箭
/buildtest sph good      # 完整的 BDA 战斗机
```

`/buildtest` 会写入假编辑器数据，并立刻触发一次建造讲解问答。

### 上下文记忆

默认开启 **5 分钟短期记忆**：

- 按“玩家 + 角色”分开保存；
- `!ai` 建造对话和 `!bda` 空战问答各自一条上下文，不会互相混淆；
- 5 分钟内继续追问，会把之前的问答一起发给 AI；
- 超过 5 分钟或换玩家自动清空；
- 最多保留 8 条消息（4 轮问答）。

```json
"context": {
  "enabled": true,
  "ttlSeconds": 300,
  "maxMessages": 8
}
```

例如：

```
!ai 这架飞机怎么样？
!ai 那机翼面积够吗？     # 会记得上一句在说这架飞机
```

### 控制台中文输入

服务端控制台需要 UTF-8：

- `StartLunaServer.bat` 已加 `chcp 65001 >nul`；
- AiRelay 启动时也会尝试设置 `Console.InputEncoding/OutputEncoding = UTF-8`。

如果仍然输入空字符，通常是 Windows 控制台字体/输入法问题，可以：

- 用 Windows Terminal 启动服务端；
- 或改用游戏内聊天 `!bda 问题` / `!ai 问题`。

### 启动参数

不想在控制台输入时，可以直接给 `Server.exe` 加参数（`StartLunaServer.bat` 会把 `%*` 透传）：

```bat
Server.exe --ai-bdatest
Server.exe --ai-buildtest vab good
Server.exe --ai-buildtest=sph medium
Server.exe --ai-no-modcheck
Server.exe --ai-interval=15
```

也支持 `属性=值` 风格：

```bat
Server.exe --ai.bdatest=true
Server.exe --ai.buildtest=vab:good
Server.exe --ai.modcheck=false
Server.exe --ai.interval=15
```

| 参数 | 作用 |
|---|---|
| `--ai-bdatest` / `--ai.bdatest=true` | 启动 3 秒后自动注入一次 BDA 击毁测试 |
| `--ai-buildtest [vab\|sph] [bad\|medium\|good]` / `--ai.buildtest=vab:good` | 启动后注入假建造并触发建造讲解 |
| `--ai-no-modcheck` / `--ai.modcheck=false` | 本次运行临时关闭严格模组校验（不写配置） |
| `--ai-interval=秒` / `--ai.interval=秒` | 本次运行临时覆盖检查间隔 |

这些参数只影响当前进程，不会修改 `config.json`。

### 严格模组校验

客户端 BdaRelay 0.6.11 启动时会扫描 `GameData`：

- 第一层文件夹名称；
- GameData 内所有 `*.dll` 的相对路径 + SHA256（包括 GameData 根目录的 `ModuleManager.4.3.0.dll`）；
- **排除 `Squad` 和 `SquadExpansion`（DLC）**，这两项的变化不会导致校验失败。

它通过 LMP ModApi 通道 `ModCheck` 把清单发给服务端；服务端用
`modlist.json` 严格比对，第一层文件夹或 DLL 路径/哈希不一致都会失败。

失败时客户端会启动自动更新器（见上），不再只是退出。

生成服务端清单（在服务器上运行，指向一个“标准 KSP 安装”）：

```powershell
powershell -ExecutionPolicy Bypass -File .\generate-modlist.ps1 `
  -KspDir "D:\...\Kerbal Space Program" `
  -OutFile "C:\LMPServer\Plugins\AiRelay\modlist.json"
```

注意：

- 清单按**第一层文件夹 + GameData 内所有 DLL 哈希**比较；排除 Squad/SquadExpansion；不比较 cfg/patches 等非 DLL 文件；
- 玩家必须安装完全相同的模组集合；
- 标准 KSP 安装里要包含最终版 `BdaRelay.dll` 和打过依赖补丁的 `ModuleManager.4.3.0.dll`；
- `ModuleManager.4.3.0.dll` 带有对 `BdaRelay` 的 `KSPAssemblyDependency`，删除 BdaRelay 会导致 ModuleManager 无法加载，模组包无法正常运行；
- 模组校验代码不再位于 BdaRelay.dll：它被单独编译、AES 加密后隐藏在 `KSP_x64_Data\Managed\KSPUtil`（无扩展名、隐藏+系统属性）；同时加密副本嵌入 BdaRelay.dll 作为内存备份；
- BdaRelay 运行时解密加载并常驻内存，每 3 秒检查隐藏文件、BdaRelay、ModuleManager、BdaRelayUpdater，发现被删除或改动就从内存备份恢复；
- 模组校验每 30 秒重扫一次；发现 DLL/文件夹被删改时启动增量更新器恢复并重启 KSP；
- 校验程序集源码在 `client-check/`，构建使用 `client-check/build-check.ps1`；
- 服务端 `modCheck.enabled=false` 可关闭，但会失去严格校验。

---

## 5. AI 接口示例

### DeepSeek

```json
"ai": {
  "baseUrl": "https://api.deepseek.com/v1",
  "model": "deepseek-chat",
  "apiKey": "sk-..."
}
```

### OpenAI

```json
"ai": {
  "baseUrl": "https://api.openai.com/v1",
  "model": "gpt-4o-mini"
}
```

### 本地 Ollama（不用 Key）

```json
"ai": {
  "baseUrl": "http://127.0.0.1:11434/v1",
  "model": "qwen2.5:7b",
  "apiKey": ""
}
```

任何兼容 `POST /v1/chat/completions` 的服务都可以，只要返回
`choices[0].message.content` 是约定的 JSON。

---

## 6. 自己编译

### 方式 A：使用项目自带编译器（无需安装 .NET SDK）

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -ServerDir "C:\LMPServer"
```

首次运行会自动调用 `setup-vendor.ps1`，从 NuGet 下载约 26MB 的 Roslyn 编译器和 .NET 6
引用程序集（只放在本地 `vendor/`，不会装进系统）。之后编译不再需要联网。

输出 `dist/LmpAiRelay.dll` 和 `dist/config.json`。

### 方式 B：使用 .NET 6 SDK

```powershell
dotnet build -c Release -p:LmpServerDir="C:\LMPServer"
```

> 必须引用**服务端实际运行的那份** `Server.dll`。LMP 升级后请重新编译。

### 测试

```powershell
powershell -ExecutionPolicy Bypass -File .\run-tests.ps1
```

会验证：插件能被 .NET 6 加载并实现 `Server.Plugin.ILmpPlugin`、生命周期可调用、
JSON 解析、AI 请求、`response_format` 400 自动降级重试。

---

## 7. 工作原理（给二次开发）

插件实现 `Server.Plugin.ILmpPlugin`：

- `OnServerStart()`：读配置、启动后台循环；
- `OnMessageReceived(client, messageData)`：从 `messageData.Data as VesselBaseMsgData`
  记录 `VesselId` 的最近活动时间和驾驶员；
- 后台循环：`VesselStoreSystem.CurrentVessels` + `ServerContext.Clients` → 快照 → AI；
- 发送聊天：

  ```csharp
  var data = ServerContext.ServerMessageFactory.CreateNewMessageData<ChatMsgData>();
  data.From = GeneralSettings.SettingsStore.ConsoleIdentifier;
  data.Text = text;
  MessageQueuer.SendToAllClients<ChatSrvMsg>(data);
  ```

`OnUpdate()` 每 10ms 调用一次，所以里面**不做任何 I/O**，所有工作都在后台 Task。
所有回调和循环都有 try/catch，异常只写日志，不会让服务端崩溃。

---

## 8. 安全与成本建议

- 不要把 API Key 提交到公开仓库；优先用环境变量。
- 默认 `onlyWhenPlayersOnline=true`、`maxApiCallsPerHour=30`，无人时零调用。
- 只上传飞船遥测和玩家名，不上传存档、IP、Key。
- AI 返回的文本只作为聊天/日志输出，不会被当作命令执行。
- 如果服务端面向公网，建议把 `maxMessagesPerHour` 调低，避免刷屏。

---

## 9. 故障排查

| 现象 | 检查 |
|---|---|
| 日志没有 `[AiRelay]` | DLL 是否在 `Plugins\`；服务端日志是否有 `Loading plugins...`；是否重启过 |
| `插件在配置中已禁用` | `enabled` 是否为 `true` |
| `未配置 API Key` | 填 `ai.apiKey` 或设置 `LMP_AI_API_KEY` |
| AI 一直不发言 | `onlyWhenPlayersOnline`、玩家是否在线、飞船是否有遥测、`minSecondsBetweenMessages` |
| `HTTP 400 response_format` | 已自动重试；若仍失败看日志里的响应体 |
| 中文乱码 | `config.json` 用 UTF-8（无 BOM）保存 |
| 升级 LMP 后加载失败 | 用新版 `Server.dll` 重新编译 |

日志键值：`[AiRelay]`。
