# LMP AI Relay v1.12.0

## Client BdaRelay v0.5.0 — 机械故障系统

飞行中每个部件都可能发生机械故障：

- 引擎着火：关闭推力，火焰/烟雾/灯光
- 燃料泄漏：持续掉燃料，烟雾
- 液压失效：控制面权限清零
- 刹车失灵
- 电源故障：命令舱/探测器掉电
- 降落伞失效
- 太阳能板失效
- 反作用轮失效
- 结构损伤：降低抗冲击

触发概率与本机 BDA 飞船生命值 `currentHP/totalHP` 挂钩，每 2 秒检查一次；
生命值越低，故障概率越高。普通非 BDA 飞船以很低概率发生。

故障是本机效果，不经过服务器同步；没有 LMP/BDA 时静默退出。

## Server v1.12.0

- 代码无功能变化
- 更新严格模组清单以包含 BdaRelay 0.5.0 的新 DLL 哈希
- 服务端需要重启以加载新清单

## 兼容性

- 客户端 DLL 变了，**所有玩家必须更新 BdaRelay 0.5.0**
- 服务端 `modlist.json` 已重新生成
- 客户端/服务端不匹配时，严格模组校验会拒绝

## Assets

- `LmpAiRelay-v1.12.0.zip`
- `LmpAiRelay-source-v1.12.0.zip`
- `BdaRelay-v0.5.0.zip`
- `BdaRelay-v0.5.0-source.zip`
