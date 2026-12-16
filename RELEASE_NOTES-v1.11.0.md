# LMP AI Relay v1.11.0

纯服务端趣味功能，客户端与严格模组清单不变。

## 新增

### AI 黑匣子

- 每名玩家保留最近 90 秒 / 最多 80 个遥测采样
- 坠毁或击毁时，AI 根据最后遥测、极值、部件变化、击杀者与武器生成事故复盘
- 同玩家 25 秒冷却
- 数据来源：VesselPosition / VesselFlightState / BDACombat

### 飞行员档案

- `!profile [玩家]`
- `!top`
- 统计击杀、死亡、坠机、常用武器、最近飞船
- 外号按战绩自动变化（跑道杀手 / 导弹狂魔 / 机炮艺术家等）
- 保存到 `Plugins/AiRelay/profiles.json`

### 虚拟币竞猜

- `!balance`
- `!bet <玩家> <金额>`
- `!bet cancel`
- 新玩家 1000 金币，押中默认 2 倍返还
- 只有产生击杀者时结算；坠毁不结算
- 每人同时只有一个下注

## 配置

```json
"fun": {
  "enabled": true,
  "blackBoxEnabled": true,
  "profilesEnabled": true,
  "bettingEnabled": true,
  "startingBalance": 1000,
  "minBet": 10,
  "maxBet": 1000,
  "payoutMultiplier": 2,
  "betCooldownSeconds": 5,
  "blackBoxCooldownSeconds": 25,
  "profileFile": "profiles.json"
}
```

## Assets

- `LmpAiRelay-v1.11.0.zip`
- `LmpAiRelay-source-v1.11.0.zip`
- `BdaRelay-v0.4.1.zip`（客户端未变）
- `BdaRelay-v0.4.1-source.zip`
