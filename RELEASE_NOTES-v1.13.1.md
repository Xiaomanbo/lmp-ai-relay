# LMP AI Relay v1.13.1

## 修复

- 移除 BDArmory 遗留的 `Plugins/BahaTurret.dll`
  - 该 DLL 引用 KSP 1.12 已移除的 `KSPUtil`
  - KSP 会报“BahaTurret 模组缺 KSPUtil 前置”
  - 当前 BDArmory 1.13.1 的部件使用 `ModuleWeapon`，没有部件或 DLL 再引用 BahaTurret
- 服务端严格模组清单从 88 DLL 更新为 87 DLL
- 完整包安装器 `LMP-Modpack-Setup-v17d.exe` 安装时自动删除这个遗留 DLL

## 客户端

- BdaRelay 版本仍为 **0.6.0**，没有改 DLL
- 但所有玩家必须删除 `GameData/BDArmory/Plugins/BahaTurret.dll`
  - 或者直接重新运行 `LMP-Modpack-Setup-v17d.exe`
  - 否则严格模组校验会因多出这个 DLL 而拒绝

## 服务端

- v1.13.1
- 重启加载 87 DLL 清单

## Assets

- `LmpAiRelay-v1.13.1.zip`
- `LmpAiRelay-source-v1.13.1.zip`
- `BdaRelay-v0.6.0.zip`（未变）
- `LMP-Modpack-Setup-v17d.exe`（完整包安装器）
