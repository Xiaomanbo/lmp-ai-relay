# LMP AI Relay v1.13.6

## 校验组件移出 KSP 目录

- 加密校验程序集改存到：
  `%APPDATA%\Squad\Kerbal Space Program\KSPUtil`
- 不再放在 `KSP_x64_Data\Managed`，也不再随 KSP 目录重装被覆盖
- BdaRelay 只从 AppData 读取；缺失或解密失败会退出 KSP
- 安装器/更新器会把隐藏文件写入当前用户的 AppData

## 校验范围

- 排除 Squad / SquadExpansion
- 第一层文件夹名称
- GameData 内所有 DLL 路径 + SHA256，包含根目录 ModuleManager

## 版本

- 客户端：BdaRelay 0.6.5
- 服务端：v1.13.6
- 清单：71 个顶层模组目录 / 87 个 DLL
- 完整包：v17j

## 文件

- `LmpAiRelay-v1.13.6.zip`
- `LmpAiRelay-source-v1.13.6.zip`
- `BdaRelay-v0.6.5.zip`
- `LMP-Modpack-Setup-v17j.exe`
- `LMP-Modpack-Online-Setup-v17j.exe`
