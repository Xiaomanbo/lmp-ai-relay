# BdaRelay — KSP BDA 客户端插件

把本地 BDA 战斗数据通过 LMP 客户端的 `ModApi` 通道发给服务端 AiRelay 插件。
**只发数据，不改 BDA 玩法，不需要改存档。**

## 环境

- KSP 1.12.x（Steam / GOG / 任意目录都行，不假设安装位置）
- BDArmory Plus / BDA MP 1.13.x
- LunaMultiplayer 客户端 0.29.x
- 服务端 AiRelay **1.6.0+**（已注册 `BDACombat` 通道）

## 安装

把编译出的：

```
BdaRelay.dll
```

放到：

```
<KSP>\GameData\BdaRelay\BdaRelay.dll
```

进游戏飞行场景即可。客户端插件会在本地飞船有 `MissileFire` 时每 2 秒发送一次状态；
如果 LMP 未连接或未找到 `LmpClient`，会静默跳过，不会报错或影响游戏。

在 VAB/SPH 里也会每 2 秒发送当前编辑器飞船：

- 设施（VAB/SPH）
-  craft 名称
- 部件数、总质量、总造价、乘员数
- BDA 武器模块摘要
- 出现次数最多的部件

这样服务端 AI 就能看见玩家在造什么。

#### 机械故障系统

BdaRelay 0.6+ 在飞行中会随机触发部件机械故障：

- 引擎着火：关闭引擎推力、火焰/烟雾/灯光效果；
- 燃料泄漏：持续消耗燃料、烟雾效果；
- 液压失效：控制面权限降为 0；
- 刹车失灵：刹车失效；
- 电源故障：命令舱/探测器掉电；
- 降落伞失效：伞无法正常展开；
- 太阳能板失效；
- 反作用轮失效；
- 结构损伤：降低部件抗冲击。

概率与**本机 BDA 飞船生命值**挂钩：`currentHP/totalHP` 越低，每 2 秒触发概率越高。
普通非 BDA 飞船也会以很低概率发生。

故障会通过 LMP `MechanicalFailure` 通道发给服务端，服务端广播给所有客户端。
所有玩家屏幕左下角会显示通知框：橙色边框、蓝色底、黄色字，内容为：

```
玩家名 的 飞船名 出现了故障 故障名
```

燃料泄漏显示蓝白色喷射效果；引擎着火显示火焰/烟雾/灯光。

### 严格模组校验

客户端启动时会扫描 `GameData`，把“模组文件夹 + 所有 DLL 的 SHA256”通过 LMP
`ModCheck` 通道发给服务端。服务端用 `modlist.json` 严格比对：

- 多一个模组 → 失败
- 少一个模组 → 失败
- 任意 DLL 哈希变化 → 失败
- 90 秒内连不上服务端 → 失败

失败时全屏红色警告，列出差异，**30 秒后自动退出 KSP**。

## 安装路径自检

如果 DLL 不在 `GameData\BdaRelay\` 下，游戏启动时会显示**全屏红色警告**，
列出当前路径和正确路径，并在 **30 秒后自动退出 KSP**。
这是为了避免玩家装错位置后带着坏安装进服务器。

## 编译

需要 KSP 的 `KSP_x64_Data\Managed` 目录。`-KspDir` 可以是**相对路径**：

```powershell
# 在 client 目录下执行；假设 KSP 在 client 的上级目录
powershell -ExecutionPolicy Bypass -File .\build-client.ps1 -KspDir "..\..\Kerbal Space Program"
```

也可以设置环境变量，不传路径：

```powershell
$env:KSP_DIR = "D:\Games\Kerbal Space Program"
powershell -ExecutionPolicy Bypass -File .\build-client.ps1
```

自动安装到 `GameData\BdaRelay`：

```powershell
powershell -ExecutionPolicy Bypass -File .\build-client.ps1 -KspDir "..\..\Kerbal Space Program" -Install
```

输出：`dist-client\BdaRelay.dll`。

Visual Studio 用户也可以直接改 `BdaRelay.csproj` 里的 `<KspDir>` 后编译。

## 发送的数据

- 本地飞船的 `vessel.id` / 名称 / 船员；
- 服务端会用发送消息的 LMP 客户端 `PlayerName` 作为操控者；
- BDA `MissileFire` 当前目标、是否开火、是否被攻击；
- `currentHP` / `totalHP`、部件数、武器摘要；
- 部件被摧毁、飞船被击毁，以及尽可能取得的攻击者飞船 ID。

## 限制

- 只处理**本地客户端加载的飞船**；远处未加载的目标不会产生事件。
- “攻击者”来自 BDA 的 `incomingThreatVessel` / `priorGunThreatVessel`，
  不是 100% 可靠；拿不到时服务端不会编造击杀者。
- 客户端只依赖 KSP 程序集，BDA 和 LMP 都用反射访问，因此不强制绑定某个 BDA 小版本。
- 如果 BDA 改了字段名，需要更新 `BdaReflection.cs` 的字段名。

## 协议

与服务端 `README.md` 的 `BDACombat` 协议一致：小端二进制，版本 1，
类型 1/2/3 分别是操控者状态、部件摧毁、飞船击毁。
