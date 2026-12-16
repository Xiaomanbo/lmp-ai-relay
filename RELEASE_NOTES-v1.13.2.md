# LMP AI Relay v1.13.2

## 客户端 BdaRelay 0.6.1

- 修复模组校验失败全屏提示文字重叠
  - 标题、正文、倒计时改为独立上下区域
  - 正文不再与标题一起垂直居中
- 其余功能不变，仍包含机械故障同步与左下角通知框

## 服务端 v1.13.2

- 严格模组清单更新为 BdaRelay 0.6.1 的哈希
- 保持 73 个模组目录 / 87 个 DLL（BahaTurret 已移除）
- 需要重启加载新清单

## 完整包安装器

- `LMP-Modpack-Setup-v17e.exe`
- 内嵌完整客户端包 + BdaRelay 0.6.1
- 管理员权限 / 写权限预检 / 清 MM 缓存 / 删除遗留 BahaTurret

## 注意

所有玩家需要更新到 BdaRelay 0.6.1，或重新运行 v17e 安装器；旧 0.6.0 会被 strict mod check 拒绝。
