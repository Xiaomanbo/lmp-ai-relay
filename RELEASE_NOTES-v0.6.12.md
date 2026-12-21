# BdaRelay 0.6.12 / 更新包 v17q

## 脱敏

- 从源码、README、发布说明和安装器输出中删除了明文调试密码
- 调试密码改为只保存 SHA-256 摘要，运行时校验
- 新安装器不再打印密码
- 完整包仍为 v17o；本次只发增量更新包和安装器

## 内容

- 保留 Dev 测试模式：
  - 部件右键“立即故障”
  - LeftAlt+F 调试菜单（密码请向管理员获取）
  - 快速随机故障、全部故障、清除故障、补满资源、调试 HUD
- 安装器只覆盖 BdaRelay 和隐藏校验文件
- 不删除 Squad、SquadExpansion 或其他模组
- 默认开启 devTest、devFailure

## 文件

- `LMP-Modpack-Update-Setup-v17q.exe`
- `LMP-Modpack-Update-v17q.zip`
- `BdaRelay-v0.6.12.zip`
