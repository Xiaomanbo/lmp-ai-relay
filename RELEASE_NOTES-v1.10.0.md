# LMP AI Relay v1.10.0

## Server

- BDACombat / EditorVAB / **ModCheck** 客户端消息通道
- `!ai` 建造讲解师（VAB/SPH 数据）
- `!bda` BDA 玩法问答
- BDA 战况解说 + 可配置嘲讽人格
- 5 分钟按玩家/角色的对话上下文
- 严格模组校验：`modlist.json`，多一个/少一个/改一个 DLL 都拒绝
- `/bdatest`、`/buildtest` 本地测试注入
- 128 字节聊天拆分、`/say` 全服广播

## Client BdaRelay v0.4.0

- 飞行中同步 BDA 操控者、目标、HP、开火/被攻击
- 部件摧毁 / 飞船击毁事件
- VAB/SPH 编辑器建造数据
- **严格模组校验**：启动时扫描 GameData + DLL SHA256，请求服务端核对
- 校验失败全屏警告，30 秒后退出 KSP
- 安装路径自检：装错位置全屏警告，30 秒后退出 KSP

## 服务端生成校验清单

```powershell
powershell -ExecutionPolicy Bypass -File .\generate-modlist.ps1 `
  -KspDir "D:\...\Kerbal Space Program" `
  -OutFile "C:\LMPServer\Plugins\AiRelay\modlist.json"
```

## Assets

- `LmpAiRelay-v1.10.0.zip` — 服务端 DLL、默认配置、README
- `LmpAiRelay-source-v1.10.0.zip` — 服务端 + 客户端源码 + 清单生成脚本
- `BdaRelay-v0.4.0.zip` — 客户端 GameData 安装包
- `BdaRelay-v0.4.0-source.zip` — 客户端源码
