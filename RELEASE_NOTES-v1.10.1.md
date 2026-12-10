# LMP AI Relay v1.10.1

修复：模组校验失败后倒计时结束没有退出 KSP 的问题。

## Server

- ModCheck 严格模组校验：多/少/改一个 DLL 都拒绝
- `!ai` 建造讲解、`!bda` 空战问答、战况解说、嘲讽、5 分钟上下文
- `generate-modlist.ps1` 生成服务端清单

## Client BdaRelay v0.4.1

- 启动扫描 GameData + DLL SHA256，请求服务端核对
- 失败全屏警告，30 秒后退出 KSP
- 安装路径错误全屏警告，30 秒后退出 KSP
- 飞行 BDA 数据 + VAB/SPH 建造数据

## Assets

- `LmpAiRelay-v1.10.1.zip`
- `LmpAiRelay-source-v1.10.1.zip`
- `BdaRelay-v0.4.1.zip`
- `BdaRelay-v0.4.1-source.zip`
