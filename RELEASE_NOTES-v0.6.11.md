# BdaRelay 0.6.11 / 增量更新 v17p

## Dev 测试模式

`GameData\BdaRelay\BdaRelay.cfg` 新增：

```text
devTest = false
devFailure = false
```

- `devTest = true`
  - 飞行中部件右键菜单增加“立即故障”
  - 游戏内 `LeftAlt+F` 打开 Dev 测试菜单
  - 密码由管理员私下提供，不随更新包/安装器发布
  - 菜单功能：随机故障、全部故障、清除故障、快速随机故障、补满资源、调试 HUD、打开目录、重载配置
- `devFailure = true`
  - 强制快速随机故障（约 5 秒触发一次），不用等低概率随机

## 发布方式

- 本次没有重新生成完整包
- 完整包仍为 v17o
- 增量更新安装器：`LMP-Modpack-Update-Setup-v17p.exe`
  - 自动查找 KSP、管理员权限、备份旧文件
  - 只更新 BdaRelay 和隐藏校验文件
  - 默认开启 `devTest`、`devFailure`
- 增量更新 ZIP：`LMP-Modpack-Update-v17p.zip`
- 增量包覆盖目标：KSP 根目录（包含 `GameData` 与 `KSP_x64_Data`）

## 版本

- 客户端：BdaRelay 0.6.11
- 服务端：v1.13.12（本次没有改服务端代码）
- 更新包：v17p
- 完整包：v17o（不变）
