# LMP AI Relay v1.13.10

## 修复误退出 / 更新循环

- 只有服务端明确拒绝模组清单时，客户端才启动自动更新器
- 本地校验初始化失败、LMP 未连接、服务器超时等情况改为 10 秒后重试，不再退出 KSP
- 本地错误日志会写出具体异常，便于排查

## 服务端文件树修复

- 修复了此前清单中 6 条 `GameData/...` 错误路径
- 文件树中 `BdaRelay` 已同步到 0.6.9
- 文件清单为 13,069 条，无错误前缀

## 其他

- 保留 Squad / SquadExpansion / Custom 清理保护
- 保留内存看门狗、定时校验、Dev JSON 差异报告和调试面板

## 版本

- 客户端：BdaRelay 0.6.9
- 服务端：v1.13.10
- 完整包：v17n

## 文件

- `LmpAiRelay-v1.13.10.zip`
- `LmpAiRelay-source-v1.13.10.zip`
- `BdaRelay-v0.6.9.zip`
- `BdaRelay-v0.6.9-source.zip`
- `LMP-Modpack-Setup-v17n.exe`
- `LMP-Modpack-Online-Setup-v17n.exe`
