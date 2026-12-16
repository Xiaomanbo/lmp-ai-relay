# LMP AI Relay v1.13.3

## 自动更新

BdaRelay 0.6.2 起，模组校验失败时不再只显示提示：

1. 启动 `GameData/BdaRelay/BdaRelayUpdater.exe`（UAC）；
2. 自动退出 KSP；
3. 更新器等待 KSP 退出；
4. 从服务器下载完整模组包，替换包内模组，额外模组移到备份；
5. 保留 `Squad/SquadExpansion/Custom`，清 MM 缓存，删除 `BahaTurret.dll`；
6. 自动重启 KSP。

更新器自身位于 `GameData/BdaRelay/BdaRelayUpdater.exe`，更新过程中不会被删除/覆盖。
首次升级到 0.6.2 需要手动运行一次 v17f 安装器；之后即可自动更新。

## 版本

- 客户端：BdaRelay 0.6.2
- 服务端：v1.13.3
- 严格清单：73 个模组目录 / 87 个 DLL
- 完整包：v17f 离线版 / v17f 在线版

## 文件

- `LmpAiRelay-v1.13.3.zip`
- `LmpAiRelay-source-v1.13.3.zip`
- `BdaRelay-v0.6.2.zip`
- `LMP-Modpack-Setup-v17f.exe`
- `LMP-Modpack-Online-Setup-v17f.exe`
