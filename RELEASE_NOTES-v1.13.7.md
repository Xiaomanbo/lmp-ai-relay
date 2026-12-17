# LMP AI Relay v1.13.7

## 定时校验与内存恢复

- 加密校验程序集同时嵌入 BdaRelay.dll，作为内存备份；
- 校验程序集常驻内存，BdaRelay 不会在通过后销毁它；
- 模组清单每 30 秒重扫一次；DLL/文件夹被删改时启动增量更新器恢复并重启 KSP；
- BdaRelay 每 3 秒检查并自动恢复：
  - `KSP_x64_Data\Managed\KSPUtil`
  - `GameData\BdaRelay\BdaRelay.dll`
  - `GameData\ModuleManager.4.3.0.dll`
  - `GameData\BdaRelay\BdaRelayUpdater.exe`
- 隐藏文件或 BdaRelay 被删除、被改动时，优先从内存中的备份写回；
- 运行后通过删除文件无法停止校验。

## 版本

- 客户端：BdaRelay 0.6.6
- 服务端：v1.13.7
- 完整包：v17k
- 清单：71 个顶层模组目录 / 87 个 DLL

## 文件

- `LmpAiRelay-v1.13.7.zip`
- `LmpAiRelay-source-v1.13.7.zip`
- `BdaRelay-v0.6.6.zip`
- `LMP-Modpack-Setup-v17k.exe`
- `LMP-Modpack-Online-Setup-v17k.exe`
