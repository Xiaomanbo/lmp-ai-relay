# LMP AI Relay v1.12.1

修正机械故障系统对 KSP 1.12 模块字段名的适配：

- 控制面使用 `authorityLimiter` / `maxAuthority`
- 刹车使用 `ModuleWheelBrakes` 的 `maxBrakeTorque` / `brakeInput`
- 降落伞使用 `deploymentState` 并禁止 staging
- 反作用轮使用 `authorityLimiter` / `operational`

## Client BdaRelay v0.5.1

- 引擎着火：关闭推力 + 火焰/烟雾/灯光
- 燃料泄漏：持续掉燃料 + 烟雾
- 液压失效：控制面权限清零
- 刹车失灵：刹车扭矩清零
- 电源故障、降落伞失效、太阳能板失效、反作用轮失效、结构损伤
- 概率与本机 BDA `currentHP/totalHP` 挂钩，生命值越低概率越高
- 本机效果，不经过服务器同步

## Server v1.12.1

- 代码无功能变化
- 严格模组清单已更新为 BdaRelay 0.5.1 的哈希

## 注意

客户端 DLL 已变化，**所有玩家必须更新到 BdaRelay 0.5.1**；服务端 `modlist.json` 已重新生成。

## Assets

- `LmpAiRelay-v1.12.1.zip`
- `LmpAiRelay-source-v1.12.1.zip`
- `BdaRelay-v0.5.1.zip`
- `BdaRelay-v0.5.1-source.zip`
