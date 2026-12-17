# LMP AI Relay v1.13.5

## 校验代码隐藏与加密

- 模组校验代码从 `BdaRelay.dll` 拆出为独立程序集
- 编译后使用 AES-256-CBC 加密，隐藏到：
  `KSP_x64_Data\Managed\KSPUtil`（无扩展名，隐藏+系统属性）
- `BdaRelay.dll` 只保留解密加载器；隐藏文件缺失或解密失败会退出 KSP
- `ModuleManager.4.3.0.dll` 仍然 `KSPAssemblyDependency` 依赖 BdaRelay；删 BdaRelay 会破坏模组加载

## 校验范围

- 排除 Squad / SquadExpansion
- 第一层文件夹名称
- GameData 内所有 DLL 路径 + SHA256，包含根目录 ModuleManager

## 版本

- 客户端：BdaRelay 0.6.4
- 服务端：v1.13.5
- 清单：71 个顶层模组目录 / 87 个 DLL
- 完整包：v17i

## 文件

- `LmpAiRelay-v1.13.5.zip`
- `LmpAiRelay-source-v1.13.5.zip`
- `BdaRelay-v0.6.4.zip`
- `LMP-Modpack-Setup-v17i.exe`
- `LMP-Modpack-Online-Setup-v17i.exe`
