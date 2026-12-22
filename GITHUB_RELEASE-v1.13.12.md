# LMP AI Relay v1.13.12 / BdaRelay 0.6.12

## Server

- 模组校验排除 Squad / SquadExpansion（DLC）
- 校验第一层文件夹 + GameData 内所有 DLL（含根目录 ModuleManager）
- 模组校验失败自动启动增量更新器，只下载缺失/变化的文件
- 模组校验每 30 秒复查；本地/连接异常不再误退出
- BdaRelay 加密校验组件内存看门狗
- 调试面板（LeftAlt+D，密码不随仓库公开）
- Dev 测试模式：部件右键“立即故障”、LeftAlt+F 测试菜单、快速随机故障、补满资源、调试 HUD
- `!ai` 在没有 VAB/SPH 数据时可作为通用 AI 聊天
- 小行星/彗星被击毁时走 BDA 击毁事件，但不会进入 AI 快照和 AI 战斗事件
- Dev JSON 差异报告
- 修复 Squad 清理保护
- 调试密码改为 SHA-256 摘要校验，不保存/输出明文

## Client

- BdaRelay 0.6.12
- 支持小行星/彗星 BDA 击毁上报
- Dev 测试模式与右键故障按钮
- 密码哈希校验

## Install / Update

- 完整包仍可使用 v17o
- 本次增量更新：
  - `LMP-Modpack-Update-Setup-v17q.exe`
  - `LMP-Modpack-Update-v17q.zip`
- 增量更新只覆盖 BdaRelay 和隐藏校验文件，不删除 Squad/其他模组
- 完整包不会重新打包

## Assets

- `LMP-Modpack-Update-Setup-v17q.exe`
- `LMP-Modpack-Update-v17q.zip`
- `BdaRelay-v0.6.12.zip`
- `BdaRelay-v0.6.12-source.zip`
- `LmpAiRelay-v1.13.12.zip`
- `LmpAiRelay-source-v1.13.12.zip`

完整包 `LMP-Modpack-Setup-v17o.exe` 约 2.87 GB，超过 GitHub Release 单文件限制，不放在 Release 资产里；需要完整包请使用服务器下载地址或先安装 v17o 再运行增量更新安装器。
