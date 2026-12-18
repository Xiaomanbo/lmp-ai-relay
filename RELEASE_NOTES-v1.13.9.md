# LMP AI Relay v1.13.9

## Dev JSON 差异报告

- `BdaRelay.cfg` 新增 `devReport = false`
- 开启后校验失败会把服务端差异写成 JSON：
  `<KSP 根目录>\BdaRelay-modcheck-report.json`
- JSON 字段：`extraMods`、`missingMods`、`extraDlls`、`missingDlls`、`changedDlls`、`message`
- 调试面板也能开关 Dev JSON 报告

## 修复 Squad 被删除

- 修复增量更新器清理逻辑：`Squad`、`SquadExpansion`、`Custom` 仅保留，不再遍历删除其内部清单外文件
- 已用测试目标验证三个目录文件均保留

## 版本

- 客户端：BdaRelay 0.6.8
- 服务端：v1.13.9
- 完整包：v17m
- 清单：71 个顶层模组目录 / 87 个 DLL
- 文件清单：13,074 个文件

## 文件

- `LmpAiRelay-v1.13.9.zip`
- `LmpAiRelay-source-v1.13.9.zip`
- `BdaRelay-v0.6.8.zip`
- `BdaRelay-v0.6.8-source.zip`
- `LMP-Modpack-Setup-v17m.exe`
- `LMP-Modpack-Online-Setup-v17m.exe`
