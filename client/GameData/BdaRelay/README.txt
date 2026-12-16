BdaRelay — LMP + BDArmory 客户端数据插件

安装：
  把 BdaRelay.dll 放到 GameData/BdaRelay/BdaRelay.dll

作用：
  把本地 BDA 飞船的操控者、目标、HP、开火/被攻击状态，
  以及部件摧毁/飞船击毁事件，通过 LMP ModApi 发给服务端 AiRelay。
  0.6+ 机械故障会同步到服务端，并由服务端广播到所有客户端；
  左下角显示橙框蓝底黄字通知。
  0.5+ 新增本机机械故障：引擎着火、燃料泄漏、液压/刹车/电源/
  降落伞/太阳能板/反作用轮失效、结构损伤；BDA 生命值越低，故障概率越高。
  0.4+ 启动时扫描 GameData 和 DLL 哈希，请求服务端严格模组校验。

依赖：
  KSP 1.12.x
  BDArmory Plus / BDA MP 1.13.x
  LunaMultiplayer 客户端 0.29.x
  服务端 AiRelay 1.13.0+

没有 LMP 或 BDA 时插件会静默退出，不影响游戏。
