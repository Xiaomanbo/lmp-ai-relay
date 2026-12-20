# LMP AI Relay v1.13.12

## 小行星/彗星

- 客户端 BdaRelay 0.6.10 把小行星/彗星被击毁也作为 BDA VesselDestroyed 事件上报
- 服务端仍走 BDA 击毁处理路径
- 小行星/彗星被硬编码排除在 AI 飞船快照之外
- 小行星/彗星相关的战斗事件标记为不进入 AI 上下文
- `filter.excludedVesselTypes` 默认增加 `Asteroid`、`Comet`

## 版本

- 客户端：BdaRelay 0.6.10
- 服务端：v1.13.12
- 完整包：v17o

## 文件

- `LmpAiRelay-v1.13.12.zip`
- `LmpAiRelay-source-v1.13.12.zip`
- `BdaRelay-v0.6.10.zip`
- `BdaRelay-v0.6.10-source.zip`
- `LMP-Modpack-Setup-v17o.exe`
- `LMP-Modpack-Online-Setup-v17o.exe`
