# LMP AI Relay v1.13.4

## 校验范围调整

- 排除 `Squad` 和 `SquadExpansion`（DLC）的文件夹/DLL 校验
- 保留第一层文件夹名称校验
- 校验 GameData 内所有 DLL 路径 + SHA256，**包含根目录 ModuleManager.4.3.0.dll**
- BdaRelay 0.6.3

## 防删除绑定

- `BdaRelay.dll` 增加 `KSPAssembly("BdaRelay", 0, 6)`
- `ModuleManager.4.3.0.dll` 增加 `KSPAssemblyDependency("BdaRelay", 0, 6)`
- 删除 BdaRelay 会导致 ModuleManager 无法加载，模组包无法正常运行
- 未修改 KSP 核心 `Assembly-CSharp.dll`

## 版本

- 客户端：BdaRelay 0.6.3
- 服务端：v1.13.4
- 清单：71 个顶层模组目录 / 87 个 DLL
- 完整包：v17h 离线/在线

## 文件

- `LmpAiRelay-v1.13.4.zip`
- `LmpAiRelay-source-v1.13.4.zip`
- `BdaRelay-v0.6.3.zip`
- `LMP-Modpack-Setup-v17h.exe`
- `LMP-Modpack-Online-Setup-v17h.exe`
