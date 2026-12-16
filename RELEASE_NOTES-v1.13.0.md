# LMP AI Relay v1.13.0

## Client BdaRelay v0.6.0

### 燃料泄漏效果

燃料泄漏改为蓝白色喷射粒子 + 灯光，持续消耗燃料；引擎着火仍为火焰/烟雾/灯光。

### 故障同步

- 客户端通过 LMP `MechanicalFailure` 通道上报故障
- 服务端核实发送者后广播给所有客户端
- 所有客户端屏幕左下角显示通知框：
  - 橙色边框
  - 蓝色底
  - 黄色字体
  - 内容：`玩家名 的 飞船名 出现了故障 故障名`
- 通知 8 秒后消失，最多同时显示 5 条

## Server v1.13.0

- 注册 `MechanicalFailure` 客户端消息通道
- 服务端使用实际 LMP 玩家名，避免客户端伪造玩家
- 广播故障通知
- 严格模组清单更新为 BdaRelay 0.6.0 的哈希

## 注意

客户端 DLL 已变化，**所有玩家必须更新到 BdaRelay 0.6.0**；服务端需重启加载新清单。

## Assets

- `LmpAiRelay-v1.13.0.zip`
- `LmpAiRelay-source-v1.13.0.zip`
- `BdaRelay-v0.6.0.zip`
- `BdaRelay-v0.6.0-source.zip`
