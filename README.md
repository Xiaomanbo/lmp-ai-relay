# LmpAiRelay 鈥?LMP 鏈嶅姟绔?AI 瑙傚療鎻掍欢

璁?AI 鐪嬭 KSP 澶氫汉鏈嶅姟鍣ㄩ噷鐨勭帺瀹堕鑸归仴娴嬶紝骞剁敱 AI 鍒ゆ柇鈥滄鍒昏涓嶈璇翠竴鍙ヨ瘽鈥濓紝
鍐嶆妸杩欏彞璇濊緭鍑哄埌鏈嶅姟鍣ㄧ粓绔紙鍙€夛細鍚屾椂鍙戝埌娓告垙鍐呰亰澶╋級銆?
- 閫傜敤鏈嶅姟绔細**LunaMultiplayer 0.29.2 / .NET 6**锛堟湰鏈哄凡楠岃瘉锛?- 瀹㈡埛绔細**涓嶉渶瑕?*瀹夎浠讳綍棰濆 Mod锛涙彃浠跺畬鍏ㄨ窇鍦ㄦ湇鍔＄
- 渚濊禆锛氬彧浣跨敤 .NET 6 BCL + LMP 鑷甫鐨?`Server.dll`锛屼笉寮曞叆绗笁鏂?NuGet 鍖?
---

## 1. 瀹冨仛浠€涔?
姣忎釜妫€鏌ュ懆鏈燂紙榛樿 60 绉掞級锛?
1. 浠?`Server.System.VesselStoreSystem.CurrentVessels` 璇诲彇椋炶埞閬ユ祴锛?2. 浠?`ServerContext.Clients` 璇诲彇鍦ㄧ嚎鐜╁锛?3. 缁勮涓€浠?JSON 蹇収锛堢帺瀹躲€侀鑸瑰悕绉?绫诲瀷/杞ㄩ亾/楂樺害/褰掑睘绛夛級锛?4. 璋冪敤 OpenAI 鍏煎鐨?`/chat/completions` 鎺ュ彛锛?5. 瑙ｆ瀽 AI 杩斿洖鐨?`{"should_send": true/false, "message": "..."}`锛?6. 濡傛灉 `should_send=true`锛岀粡杩囨湰鍦伴鐜囬檺鍒跺悗锛?   - 杈撳嚭鍒版湇鍔″櫒鎺у埗鍙?鏃ュ織锛堥粯璁ゅ紑鍚級锛?   - 鍙€夊箍鎾埌 LMP 娓告垙鍐呰亰澶╋紙榛樿鍏抽棴锛夈€?
鎻掍欢涓嶄細淇敼瀛樻。銆佷笉浼氳涪浜恒€佷笉浼氭墽琛?AI 杩斿洖鐨勪换浣曟寚浠わ紝鍙鍙栭仴娴嬪苟杈撳嚭鏂囨湰銆?
---

## 2. 鏂囦欢

```
lmp-ai-plugin/
鈹溾攢 src/
鈹? 鈹溾攢 Plugin.cs        # ILmpPlugin 瀹炵幇锛氱敓鍛藉懆鏈熴€侀仴娴嬮噰闆嗐€侀鐜囬檺鍒躲€佽緭鍑?鈹? 鈹溾攢 AiClient.cs      # OpenAI 鍏煎 HTTP 瀹㈡埛绔€丳rompt銆丣SON 瑙ｆ瀽
鈹? 鈹溾攢 Config.cs        # config.json 璇诲啓銆侀粯璁ゅ€笺€丄PI Key 瑙ｆ瀽
鈹? 鈹溾攢 Models.cs        # 鍙戠粰 AI 鐨勫揩鐓?DTO
鈹? 鈹斺攢 AssemblyInfo.cs
鈹溾攢 tests/Harness.cs    # 鍐掔儫娴嬭瘯锛堝姞杞芥彃浠躲€佽В鏋愬櫒銆乵ock AI 鏈嶅姟锛?鈹溾攢 build.ps1           # 鏃犻渶瀹夎 SDK 鐨勭紪璇戣剼鏈紙鑷甫 Roslyn锛?鈹溾攢 run-tests.ps1
鈹溾攢 LmpAiRelay.csproj   # 鏈?.NET 6 SDK 鏃跺彲鐩存帴 dotnet build
鈹溾攢 config.example.json
鈹斺攢 dist/
   鈹溾攢 LmpAiRelay.dll   # 缂栬瘧濂界殑鎻掍欢
   鈹斺攢 config.json      # 榛樿閰嶇疆锛堝鍒跺埌鏈嶅姟绔悗濉啓 Key锛?```

---

## 3. 瀹夎

1. 鎶?`dist/LmpAiRelay.dll` 澶嶅埗鍒版湇鍔＄锛?
   ```
   C:\LMPServer\Plugins\LmpAiRelay.dll
   ```

2. 鎶?`dist/config.json` 澶嶅埗鍒帮細

   ```
   C:\LMPServer\Plugins\AiRelay\config.json
   ```

3. 缂栬緫 `config.json`锛岃嚦灏戝～鍐?AI 鎺ュ彛鍜?Key锛?
   ```json
   "ai": {
     "baseUrl": "https://api.deepseek.com/v1",
     "model": "deepseek-chat",
     "apiKey": "sk-浣犵殑key"
   }
   ```

   涔熷彲浠ヤ笉鍐?`apiKey`锛屾敼涓鸿缃幆澧冨彉閲?`LMP_AI_API_KEY`锛堟帹鑽愶紝閬垮厤 Key 钀藉湪閰嶇疆鏂囦欢閲岋級銆?
4. 閲嶅惎 LMP 鏈嶅姟绔€傛棩蹇楀嚭鐜颁笅闈㈠唴瀹瑰嵆鍔犺浇鎴愬姛锛?
   ```
   [Info]: [AiRelay] 閰嶇疆璺緞: ...\Plugins\AiRelay\config.json
   [Info]: [AiRelay] 宸插惎鍔細姣?60s 妫€鏌ヤ竴娆★紝妯″瀷 deepseek-chat锛屾帴鍙?...
   ```

5. 鏈嶅姟鍣ㄩ噷鏈変汉鍦ㄧ嚎銆佷笖椋炶埞鏈夐仴娴嬪悗锛岀瓑寰呬竴涓鏌ュ懆鏈熷嵆鍙湅鍒?AI 娑堟伅銆?
> 棣栨鍚姩浼氳嚜鍔ㄧ敓鎴愰粯璁?`config.json`锛堝鏋滀笉瀛樺湪锛夈€傜敓鎴愬悗璇峰～鍐?Key 鍐嶉噸鍚紝鎴栫洿鎺ユ敼鏂囦欢绛夊緟鐑噸杞姐€?
---

## 4. 閰嶇疆璇存槑

閰嶇疆鏀寔鐑噸杞斤細淇濆瓨 `config.json` 鍚庯紝涓嬩竴涓鏌ュ懆鏈熻嚜鍔ㄧ敓鏁堬紝涓嶉渶瑕侀噸鍚€?
| 瀛楁 | 榛樿 | 璇存槑 |
|---|---|---|
| `enabled` | `true` | 鎬诲紑鍏?|
| `checkIntervalSeconds` | `60` | 姣忛殧澶氬皯绉掓鏌?璇锋眰涓€娆★紝鏈€灏?10 |
| `minSecondsBetweenMessages` | `180` | 涓ゆ潯娑堟伅涔嬮棿鐨勭‖鎬ф渶灏忛棿闅?|
| `maxMessagesPerHour` | `8` | 姣忓皬鏃舵渶澶氬彂鍑犳潯 |
| `maxApiCallsPerHour` | `30` | 姣忓皬鏃舵渶澶氳皟鐢ㄥ嚑娆?AI锛堟帶鍒舵垚鏈級 |
| `activeVesselWindowSeconds` | `900` | 澶氫箙鍐呮湁閬ユ祴鎵嶇畻鈥滄椿鍔ㄩ鑸光€?|
| `onlyActiveVessels` | `true` | 鍙妸娲诲姩椋炶埞鍙戠粰 AI锛涘垰鍚姩鏃犻仴娴嬫椂鑷姩鏀惧 |
| `maxVessels` | `25` | 蹇収閲屾渶澶氬嚑鑹橀鑸癸紝闃叉 prompt 杩囧ぇ |
| `onlyWhenPlayersOnline` | `true` | 鏃犱汉鍦ㄧ嚎鏃朵笉璋冪敤 AI锛岀渷 token |
| `ai.baseUrl` | `https://api.deepseek.com/v1` | OpenAI 鍏煎鎺ュ彛鏍瑰湴鍧€ |
| `ai.chatCompletionsPath` | `/chat/completions` | 涔熷彲鐩存帴鍐欏畬鏁?URL |
| `ai.model` | `deepseek-chat` | 妯″瀷鍚?|
| `ai.apiKey` | `""` | 鏀寔鏄庢枃銆乣env:NAME`銆乣${NAME}`锛涚暀绌鸿鐜鍙橀噺 |
| `ai.apiKeyEnvironmentVariable` | `LMP_AI_API_KEY` | 鏈～ `apiKey` 鏃惰鍙栫殑鐜鍙橀噺 |
| `ai.temperature` | `0.8` | 0鈥? |
| `ai.maxTokens` | `220` | 鍗曟鍥炲涓婇檺 |
| `ai.timeoutSeconds` | `45` | HTTP 瓒呮椂 |
| `ai.useJsonMode` | `true` | 璇锋眰 `response_format=json_object`锛涙湇鍔＄ 400 鏃惰嚜鍔ㄥ幓鎺夐噸璇?|
| `ai.plainTextFallback` | `false` | 妯″瀷涓嶈繑鍥?JSON 鏃讹紝鏄惁鎶婃暣娈垫枃鏈綋娑堟伅 |
| `ai.systemPrompt` | 涓枃浠诲姟鎺у埗鎻愮ず璇?| 鍙嚜琛屼慨鏀逛汉璁?瑙勫垯 |
| `ai.extraHeaders` | `{}` | 棰濆璇锋眰澶达紝渚嬪鏌愪簺涓浆鏈嶅姟闇€瑕?|
| `output.console` | `true` | 杈撳嚭鍒版湇鍔″櫒鎺у埗鍙?+ `logs/` |
| `output.gameChat` | `false` | 鍚屾椂骞挎挱鍒版父鎴忓唴 LMP 鑱婂ぉ |
| `output.prefix` | `[AI]` | 娑堟伅鍓嶇紑 |
| `output.maxMessageLength` | `240` | 鎺у埗鍙版樉绀虹殑瀛楃涓婇檺 |
| `output.maxMessageBytes` | `128` | 娓告垙鍐呰亰澶╁崟鏉?UTF-8 瀛楄妭涓婇檺锛涜秴鍑轰細鑷姩鎷嗘垚澶氭潯鍙戦€?|
| `filter.excludedVesselTypes` | Debris/Flag/SpaceObject/Unknown | 涓嶅彂缁?AI 鐨勯鑸圭被鍨?|
| `commentator.enabled` | `true` | BDA 鎴樺喌瑙ｈ妯″紡锛涙棤鎴樻枟浜嬩欢鏃朵笉璋冪敤 AI |
| `commentator.minSecondsBetweenMessages` | `20` | 瑙ｈ妯″紡涓嬩袱鏉℃挱鎶ョ殑鏈€灏忛棿闅?|
| `commentator.maxMessagesPerHour` | `30` | 瑙ｈ妯″紡姣忓皬鏃舵渶澶氭挱鎶ュ嚑鏉?|
| `commentator.onlyWhenEvents` | `true` | 鍙湁妫€娴嬪埌鍑绘瘉/鍙楁崯/缂犳枟鎵嶈皟鐢?AI |
| `commentator.dogfightDistanceM` | `5000` | 涓ゆ灦 BDA 鎴樻満澶氳繎绠楃紶鏂?|
| `qa.enabled` | `true` | `!bda` 鐜╂硶闂瓟寮€鍏?|
| `qa.chatCommand` | `!bda` | 闂瓟鍛戒护鍓嶇紑 |
| `qa.cooldownSeconds` | `10` | 闂瓟鍐峰嵈 |
| `qa.maxPerHour` | `30` | 姣忓皬鏃舵渶澶氶棶绛旀鏁?|
| `build.enabled` | `true` | `!ai` 寤洪€犺瑙ｅ紑鍏?|
| `build.chatCommand` | `!ai` | 寤洪€犻棶绛斿懡浠?|
| `build.cooldownSeconds` | `10` | 寤洪€犻棶绛斿喎鍗?|
| `build.maxPerHour` | `30` | 姣忓皬鏃舵渶澶氬缓閫犻棶绛旀鏁?|
| `taunt.enabled` | `true` | 瑙ｈ鏃跺厑璁歌交搴﹀槻璁?|
| `taunt.level` | `3` | `0` 鍏抽棴锛宍1` 杞诲害锛宍2` 杈涜荆锛宍3` 闈炲父灏栭攼锛堜粛绂佹浜鸿韩鏀诲嚮/姝ц/闅愮锛?|
| `personality.enabled` | `true` | 鏄惁闄勫姞鑷畾涔変汉鏍?|
| `personality.name` | `姣掕垖浠诲姟鎺у埗` | 浜烘牸鍚嶇О锛屼粎鐢ㄤ簬鎻愮ず璇嶆爣璁?|
| `personality.prompt` | 瑙佺ず渚?| 鑷敱鏂囨湰浜烘牸璁惧畾 |
| `context.enabled` | `true` | 寮€鍚?5 鍒嗛挓鐭湡瀵硅瘽璁板繂 |
| `context.ttlSeconds` | `300` | 鍚屼竴鐜╁瀵硅瘽淇濈暀鏃堕棿 |
| `context.maxMessages` | `8` | 鏈€澶氬甫澶氬皯鏉″巻鍙叉秷鎭?|
| `modCheck.enabled` | `true` | 涓ユ牸妯＄粍鏍￠獙锛涘鎴风澶?灏戜竴涓兘鎷掔粷 |
| `modCheck.manifestPath` | `Plugins/AiRelay/modlist.json` | 鏈嶅姟绔竻鍗曡矾寰?|
| `fun.enabled` | `true` | 瓒ｅ懗鍔熻兘鎬诲紑鍏?|
| `fun.blackBoxEnabled` | `true` | 榛戝專瀛愪簨鏁呭鐩?|
| `fun.profilesEnabled` | `true` | 椋炶鍛樻。妗?鎺掕姒?|
| `fun.bettingEnabled` | `true` | 铏氭嫙甯佺珵鐚?|
| `fun.startingBalance` | `1000` | 鏂扮帺瀹跺垵濮嬮噾甯?|
| `fun.minBet` / `fun.maxBet` | `10` / `1000` | 鍗曟涓嬫敞鑼冨洿 |
| `fun.payoutMultiplier` | `2` | 鎶间腑鍚庤繑杩?= 涓嬫敞 脳 鍊嶆暟 |
| `fun.profileFile` | `profiles.json` | 妗ｆ鏂囦欢锛岀浉瀵归厤缃枃浠剁洰褰?|

### 鈥滅粓绔€濇槸鍝噷锛?
- `output.console=true`锛氬啓鍒版湇鍔＄鎺у埗鍙帮紝鍚屾椂杩涘叆 `C:\LMPServer\logs\lmpserver_*.log`銆?- `output.gameChat=true`锛氶€氳繃 `MessageQueuer.SendToAllClients<ChatSrvMsg>` 骞挎挱鍒版墍鏈夊鎴风鑱婂ぉ绐楀彛锛?  鍙戦€佽€呮樉绀轰负 `GeneralSettings.SettingsStore.ConsoleIdentifier`锛堥粯璁?`KSC RADIO`锛夈€?
LMP 鍗曟潯鑱婂ぉ娑堟伅涓婇檺绾?128 瀛楄妭锛圲TF-8锛屼腑鏂囬€氬父 3 瀛楄妭/瀛楋級銆傛彃浠朵細鎸夊瓧鑺傚畨鍏ㄦ媶鍒嗭細
姣忔潯閮戒笉瓒呰繃 `output.maxMessageBytes`锛堥粯璁?128锛夛紝涓嶄細鎶婁腑鏂囨垨 emoji 鎴柇鎴愪贡鐮併€?渚嬪 AI 杩斿洖涓€鏉?200 瀛楄妭鐨勪腑鏂囷紝浼氳鎷嗘垚 2 鏉′緷娆″彂閫併€?
涓や釜鍙互鍚屾椂寮€銆傚彧鎯宠 AI 璇磋瘽缁欑帺瀹剁湅锛屽氨鎶?`gameChat` 璁句负 `true`銆?
---

## 4.1 涓诲姩瑙﹀彂锛堜笉绛?60 绉掞級

瀹夎鍚庢湁涓夌瑙﹀彂鏂瑰紡锛?
### 鏈嶅姟鍣ㄦ帶鍒跺彴

```
/ai            # 绔嬪嵆璇勪及涓€娆★紝AI 浠嶅彲鑳介€夋嫨娌夐粯
/ai force      # 寮哄埗 AI 鐜板湪璇翠竴鍙ワ紙娴嬭瘯閾捐矾鏈€鏂逛究锛?/ai 浣犲ソ       # 闄勫甫鏂囨湰锛孉I 鐢ㄤ腑鏂囧洖澶?/ai hello      # 闄勫甫鏂囨湰锛孉I 鐢ㄨ嫳鏂囧洖澶?/ai force 浣犲ソ # 寮哄埗鍙戣█ + 涓枃
/ai status     # 鏌ョ湅鍚敤鐘舵€併€佺帺瀹舵暟銆丄PI/娑堟伅璁℃暟
/ai help
```

### 娓告垙鍐呰亰澶?
```
!ai 鎴戣繖鏋堕鏈烘€庝箞鏍凤紵   # 寤洪€犺瑙ｅ笀锛堜娇鐢?VAB/SPH 鏁版嵁锛?!ai force               # 寮哄埗瑙﹀彂涓€娆℃垬鍐佃В璇?!ai status              # 鏌ョ湅鐘舵€?!bda 瀵煎脊鎬庝箞閿佸畾锛?     # BDA 鐜╂硶闂瓟
```

`!ai` 榛樿鏄?*寤洪€犺瑙ｅ笀**锛沗!ai force` 鎵嶈Е鍙戞垬鍐佃В璇淬€?鍛戒护娑堟伅浼氳鎻掍欢鎷︽埅锛屼笉浼氬綋鎴愭櫘閫氳亰澶╁彂鍑哄幓锛涘懡浠ゅ弽棣堝拰 AI 娑堟伅閮介€氳繃
`MessageQueuer.SendToAllClients<ChatSrvMsg>` 鍏ㄦ湇骞挎挱锛屾晥鏋滅瓑鍚屼簬鏈嶅姟鍣?`/say`锛屼笉浼氱鑱娿€?鐢?`manualTrigger.allowedPlayers` 鍙互闄愬埗鍙湁鎸囧畾鐜╁鑳界敤锛岀暀绌鸿〃绀烘墍鏈夊凡璁よ瘉鐜╁銆?濡傛灉涓嶆兂璁┾€滅姸鎬?鍐峰嵈鈥濈瓑鍛戒护鍙嶉涔熷箍鎾紝鎶?`replyInChat` 璁句负 `false`銆?
### 瀹氭椂鑷姩

灏辨槸鍓嶉潰璇寸殑姣?`checkIntervalSeconds` 绉掕嚜鍔ㄦ鏌ヤ竴娆°€?
`/ai force` 浼氱粫杩団€滄瘡灏忔椂娑堟伅涓婇檺 / 閲嶅娑堟伅 / 鍐峰嵈鈥濓紝浣嗕粛鐒跺彈
`maxApiCallsPerHour` 闄愬埗锛岄€傚悎绗竴娆″畨瑁呮椂楠岃瘉 API Key 鍜岃緭鍑恒€?
鐩稿叧閰嶇疆锛?
```json
"manualTrigger": {
  "enabled": true,
  "enableConsoleCommand": true,
  "enableChatCommand": true,
  "chatCommand": "!ai",
  "cooldownSeconds": 15,
  "allowedPlayers": [],
  "replyInChat": true
}
```

---

## 4.2 杈撳嚭璇█

榛樿鏄?*绠€浣撲腑鏂?*锛涘彧鏈夌帺瀹朵富鍔ㄨЕ鍙戝苟涓旈檮甯︽枃鏈椂锛屾墠鐢遍偅娈垫枃鏈喅瀹氳瑷€锛?
- 鑷姩杞锛氫腑鏂囷紱
- `!ai` 寤洪€犻棶绛旓細璺熼殢闂璇█锛?- `!ai force`锛堜笉甯︽枃鏈級锛氫腑鏂囷紱
- `!ai force hello`锛氬己鍒舵垬鍐佃В璇?+ 鑻辨枃锛?- `!bda` 闂瓟锛氳窡闅忛棶棰樿瑷€銆?
鎻掍欢鎶婁富鍔ㄨЕ鍙戞椂闄勫甫鐨勬枃鏈斁杩涘揩鐓х殑 `userInput`锛屽苟鍦ㄧ郴缁熸彁绀烘湯灏捐拷鍔犱竴鏉?鏈€楂樹紭鍏堢骇鐨勮瑷€瑙勫垯锛氶粯璁や腑鏂囷紝`userInput` 闈炵┖鏃舵敼鐢ㄨ鏂囨湰鐨勮瑷€銆?鐜╁鍚嶃€侀鑸瑰悕淇濇寔鍘熸牱銆?
---

## 4.3 BDA 璁茶В甯?
### 鐜╂硶闂瓟

鐜╁鍦ㄦ父鎴忚亰澶╅噷鎻愰棶锛?
```
!bda 瀵煎脊鎬庝箞閿佸畾鐩爣锛?!bda how do I flare a missile?
```

鎺у埗鍙帮細

```
/bda AIM-120 鐨勪笉鍙€冮€稿尯鎬庝箞鍒ゆ柇锛?```

鍥炵瓟浼氱敤鎻愰棶鐨勮瑷€锛屽苟閫氳繃 `/say` 鍏ㄦ湇骞挎挱锛屽崟鏉′笉瓒呰繃 128 瀛楄妭銆?`qa.enabled=false` 鍙叧闂€?
### 鎴樺喌瑙ｈ

`commentator.enabled` 榛樿寮€鍚€傛瘡杞鏌ヤ細鍒嗘瀽娲诲姩椋炶埞閲岀殑 BDA 妯″潡锛?
- `ModuleWeapon`锛氭満鐐暟閲忥紱
- `MissileLauncher`锛氬寮瑰彂灏勫櫒鏁伴噺锛?- `MissileFire`锛氱伀鎺э紱
- `HitpointTracker`锛欻P / 鍓╀綑瑁呯敳銆?
鍙娴嬬殑浜嬩欢锛?
- **destroyed**锛氶鑸硅绉婚櫎锛屼笖绉婚櫎鍘熷洜鍖呭惈 Destroyed/Killed/Crash/Exploded锛屾垨 `KillOnReceive`锛?- **damage**锛氶儴浠舵暟鍑忓皯锛屾垨 `HitpointTracker` 鐨?HP 鎬婚噺涓嬮檷锛?- **dogfight**锛氫袱鏋?BDA 鎴樻満璺濈灏忎簬 `dogfightDistanceM`锛堥粯璁?5 km锛夈€?
鍙湁妫€娴嬪埌浜嬩欢鏃舵墠璋冪敤 AI锛坄onlyWhenEvents=true`锛夛紝瑙ｈ鍐峰嵈榛樿 20 绉掞紝
姣忓皬鏃舵渶澶?30 鏉★紝閬垮厤鍒峰睆銆?
### 闄愬埗

- LMP 鏈嶅姟绔?*娌℃湁鍙潬鐨勨€滆皝鍑绘潃浜嗚皝鈥?*锛氬彧鑳界‘璁ゆ煇鑹樿埞琚Щ闄?鍙楁崯锛屼笉鑳界‘璁ゆ敾鍑昏€呫€?  鎻愮ず璇嶆槑纭姹?AI 涓嶇紪閫犲嚮鏉€鑰呫€?- 浼ゅ鍜岄儴浠舵崯澶辨寜 `checkIntervalSeconds` 閲囨牱锛屽彲鑳芥湁鍑犵鍒板崄鍑犵寤惰繜銆?- 姝﹀櫒寮€鐏湰韬笉鏄嫭绔嬩簨浠讹紱瑙ｈ渚濇嵁鐨勬槸鐘舵€佸彉鍖栥€佹秷澶卞拰璺濈銆?- 濡傛灉鏌愯墭 BDA 鎴樻満娌℃湁 `HitpointTracker` 鎴栨鍣ㄦā鍧楋紝鍙兘鍙兘琚瘑鍒负鏅€氶鑸广€?
閰嶇疆绀轰緥锛?
```json
"commentator": {
  "enabled": true,
  "minSecondsBetweenMessages": 20,
  "maxMessagesPerHour": 30,
  "onlyWhenEvents": true,
  "eventWindowSeconds": 60,
  "dogfightDistanceM": 5000
},
"qa": {
  "enabled": true,
  "chatCommand": "!bda",
  "cooldownSeconds": 10,
  "maxPerHour": 30
}
```

### 瀹㈡埛绔暟鎹紙BDACombat 閫氶亾锛?
鏈嶅姟绔凡缁忔敞鍐?LMP Mod 娑堟伅閫氶亾 `BDACombat`銆傚畨瑁呬簡瀹㈡埛绔彃浠跺悗锛屾湇鍔＄浼氭敹鍒帮細- 椋炶埞鎿嶆帶鑰咃紙浠ュ彂閫佹秷鎭殑 LMP 瀹㈡埛绔负鍑嗭級锛?- 褰撳墠鐩爣銆佹槸鍚﹀紑鐏€佹槸鍚﹁鏀诲嚮锛?- BDA 鐨?HP/鏈€澶?HP銆侀儴浠舵暟銆佹鍣ㄦ憳瑕侊紱
- 閮ㄤ欢琚懅姣併€侀鑸硅鍑绘瘉锛屼互鍙婃敾鍑昏€呴鑸?ID锛堝鏋滃鎴风鑳芥嬁鍒帮級銆?
瀹㈡埛绔秷鎭牸寮忥紙灏忕浜岃繘鍒讹紝`BinaryWriter` 榛樿 UTF-8 瀛楃涓诧級锛?
```
byte version = 1
byte type
  type 1 OperatorState:
    Guid vesselId, string vesselName, string controller, string crew, string team,
    Guid targetId, string targetName, bool underAttack, bool firing,
    float hp, float maxHp, int partCount, string weapons
  type 2 PartDestroyed:
    Guid vesselId, string vesselName, Guid attackerVesselId, string partName, string weapon
  type 3 VesselDestroyed:
    Guid vesselId, string vesselName, Guid attackerVesselId, string reason, string weapon
```

鏈嶅姟绔細浼樺厛鐢?`attackerVesselId` 鎵炬搷鎺ц€咃紱鎵句笉鍒版椂锛岀敤 20 绉掑唴鈥滆皝鎶婅鑸硅涓虹洰鏍団€濇潵鎺ㄦ柇锛?浠嶇劧鏃犳硶纭鏃朵笉浼氱紪閫犲嚮鏉€鑰呫€?
### 娌℃湁瀹㈡埛绔椂娴嬭瘯

鎺у埗鍙拌緭鍏ワ細

```
/bdatest
/bdatest SomePlayer
```

浼氬悜 `BDACombat` 瑙ｆ瀽鍣ㄦ敞鍏ヤ竴鏉′吉閫犵殑鈥滄搷鎺ц€?+ 鍑绘瘉鈥濇暟鎹紝鐒跺悗绔嬪埢瑙﹀彂涓€娆?AI 瑙ｈ銆?瀹冭蛋鐨勬槸鍜岀湡瀹炲鎴风瀹屽叏鐩稿悓鐨勮В鏋?浜嬩欢/瑙ｈ璺緞锛屽彧鏄笉缁忚繃缃戠粶璁よ瘉锛岄€傚悎鍦ㄧ數鑴戣繘涓嶄簡娓告垙鏃堕獙璇侀摼璺€?
### 瀹㈡埛绔彃浠讹紙BdaRelay锛?
婧愮爜鍦?`client/`锛岀紪璇戜骇鐗╁畨瑁呭埌鐜╁绔細

```
<KSP>\GameData\BdaRelay\BdaRelay.dll
```

瀹㈡埛绔紩鐢?KSP 绋嬪簭闆嗭紝BDA/LMP 鐢ㄥ弽灏勮闂紱鏋勫缓闇€瑕?KSP 鐨?`KSP_x64_Data\Managed`锛?`-KspDir` 鏀寔鐩稿璺緞锛屼篃鍙互璁剧疆 `KSP_DIR`锛?
```powershell
powershell -ExecutionPolicy Bypass -File .\client\build-client.ps1 -KspDir "..\..\Kerbal Space Program"
```

#### 鏈烘鏁呴殰绯荤粺锛圔daRelay 0.6+锛?
椋炶涓瘡涓儴浠堕兘鍙兘鍙戠敓鏈烘鏁呴殰锛?
- 寮曟搸鐫€鐏紙鍏抽棴鎺ㄥ姏 + 鐏劙/鐑熼浘/鐏厜锛?- 鐕冩枡娉勬紡锛堟寔缁帀鐕冩枡 + 鐑熼浘锛?- 娑插帇澶辨晥锛堟帶鍒堕潰鏉冮檺娓呴浂锛?- 鍒硅溅澶辩伒
- 鐢垫簮鏁呴殰锛堝懡浠よ埍/鎺㈡祴鍣ㄦ帀鐢碉級
- 闄嶈惤浼炲け鏁?- 澶槼鑳芥澘澶辨晥
- 鍙嶄綔鐢ㄨ疆澶辨晥
- 缁撴瀯鎹熶激锛堥檷浣庢姉鍐插嚮锛?
瑙﹀彂姒傜巼涓庢湰鏈?BDA 椋炶埞鐨?`currentHP/totalHP` 鎸傞挬锛屾瘡 2 绉掓鏌ヤ竴娆★紱鐢熷懡鍊艰秺浣庯紝
鎹熷潖姒傜巼瓒婇珮銆傛櫘閫氶潪 BDA 椋炶埞涔熶細浠ュ緢浣庢鐜囧彂鐢熴€?
鏁呴殰鍙戠敓鏃跺鎴风閫氳繃 `MechanicalFailure` 閫氶亾鍙戠粰鏈嶅姟绔紝鏈嶅姟绔牳瀹炲彂閫佽€呭悗骞挎挱缁欐墍鏈夊鎴风銆?灞忓箷宸︿笅瑙掍細鏄剧ず閫氱煡妗嗭細姗欒壊杈规銆佽摑鑹插簳銆侀粍鑹插瓧锛屽唴瀹逛负锛?
```
鐜╁鍚?鐨?椋炶埞鍚?鍑虹幇浜嗘晠闅?鏁呴殰鍚?```

BDA 鐢熷懡鍊奸€氳繃鏈湴 `MissileFire` 鍙嶅皠璇诲彇銆?
#### 瀹屾暣瀹㈡埛绔寘鑷В鍘嬪畨瑁呭櫒

瀹屾暣鐨勭绾垮鎴风妯＄粍鍖呭畨瑁呭櫒锛?
```text
LMP-Modpack-Setup-v17b.exe
```

瀹冨唴宓屽畬鏁村鎴风妯＄粍鍖咃紙涓嶅惈鍘熺増 `Squad/SquadExpansion` 涓庣┖鐨?`Custom`锛岃繖涓夐」瀹夎鏃朵繚鐣欑洰鏍?KSP 閲岀殑鍘熺増锛夊拰鏈€鏂扮殑 `BdaRelay 0.6.0`銆傚弻鍑诲悗锛?
- 妫€鏌?KSP_x64 鏄惁姝ｅ湪杩愯锛?- 鎵弿鎵€鏈夋湰鍦扮鐩樼殑 `KSP_x64.exe`锛屽彧淇濈暀甯?`GameData` 鐨勫疄渚嬶紱
- 鎵惧埌澶氫釜瀹炰緥鏃跺垪鍑虹紪鍙峰拰瀹屾暣璺緞锛岃浣犺緭鍏ョ紪鍙烽€夋嫨锛? 鍙栨秷锛夛紱
- 纭鍚庢浛鎹㈡墍閫夊疄渚?`GameData` 涓寘鍐呯殑妯＄粍鐩綍锛?- 鏈寘鍚湪鍖呭唴鐨勯澶栨ā缁勭Щ鍔ㄥ埌 `GameData_Installer_Removed_*` 澶囦唤鐩綍锛?- 淇濈暀鐩爣 KSP 鐨?`Squad`銆乣SquadExpansion`銆乣Custom`锛?- 瑙ｅ帇鍚庡彔鍔?`BdaRelay 0.6.0`锛?- 娓呴櫎 `ModuleManager.ConfigCache / ConfigSHA / Physics / TechTree`锛岃 KSP 棣栨鍚姩閲嶅缓缂撳瓨銆?
棣栨鍚姩鍦ㄢ€滃姞杞介儴浠跺崌绾р€濋樁娈靛彲鑳藉仠鐣欐暟鍒嗛挓锛岃繖鏄?ModuleManager 閲嶅缓琛ヤ竵缂撳瓨锛屼笉鏄崱姝伙紱璇风瓑瀹冨畬鎴愶紝涓嶈寮洪€€銆傚鏋滆秴杩?10 鍒嗛挓涓?CPU 涓?0锛岃鎶?KSP 鐩綍涓嬬殑 `KSP.log` 鏈熬鍙戞潵鎺掓煡銆?
涓嶈仈缃戯紝鎵€鏈夋枃浠堕兘鍦?EXE 鍐呫€俉indows 鍗曚釜 PE 鏂囦欢鏈?4GB 闄愬埗锛屾墍浠ュ師鐗?`Squad/SquadExpansion` 涓嶉噸澶嶆墦鍖呫€?
閲嶆柊鎵撳寘锛堥渶瑕佸厛鍑嗗瑁佸壀鎺夊師鐗堢洰褰曠殑鍖咃級锛?
```powershell
powershell -ExecutionPolicy Bypass -File .\tools\build-setup.ps1 `
  -PayloadZip ".\build\LMP-pack-v17-trimmed.zip" `
  -OverlayZip ".\BdaRelay-v0.6.0.zip" `
  -OutFile ".\LMP-Modpack-Setup-v17b.exe"
```

濡傛灉 KSP 浣嶄簬 `Program Files` 绛夊彈淇濇姢鐩綍锛岄渶瑕佸彸閿互绠＄悊鍛樿韩浠借繍琛屻€?
### 鍢茶浜烘牸

鎴樺喌瑙ｈ鍙互甯﹁交搴﹀槻璁斤紝鐢?`taunt` 鎺у埗锛?
```json
"taunt": {
  "enabled": true,
  "level": 3
}
```

- `level: 0`锛氬叧闂紱
- `level: 1`锛氳交搴﹁皟渚冮鑸广€佹搷浣溿€佸潬姣侊紱
- `level: 2`锛氳緵杈ｏ紝鐩存帴鍚愭Ы璁捐銆佽浇鍏枫€佹搷浣滐紱
- `level: 3`锛氶潪甯稿皷閿愶紝姣掕垖绾у埆锛屼絾鍙拡瀵规父鎴忓唴鐨勯鑸?鎿嶄綔锛屼粛绂佹閽堝鐜板疄鐜╁鐨勪汉韬敾鍑汇€佸璨屻€佺鏃忋€佸搴€侀殣绉併€佹瑙嗐€?
### 鑷畾涔変汉鏍?
涓嶆兂鍙敤绛夌骇锛屽彲浠ョ洿鎺ュ啓涓€娈典汉鐗╄瀹氾細

```json
"personality": {
  "enabled": true,
  "name": "姣掕垖浠诲姟鎺у埗",
  "prompt": "浣犺璇濆儚涓€浣嶅槾姣掍絾涓撲笟鐨勯琛屾帶鍒跺憳锛氱煭鍙ャ€佸喎骞介粯銆佸伓灏旈槾闃虫€皵锛屼絾浠庝笉浜鸿韩鏀诲嚮銆傚枩娆㈢敤鑸ぉ宸ョ▼姊楋紝鍋跺皵鍙帺瀹垛€樿瘯椋炲憳鈥欍€?
}
```

杩欐浜烘牸浼氶檮鍔犲埌锛?
- BDA 鎴樺喌瑙ｈ锛?- VAB/SPH 寤洪€犺璇勶紱
- `!bda` 鐜╂硶闂瓟锛?- 榛戝專瀛愪簨鏁呭鐩樸€?
浜烘牸鏂囨湰鍦ㄧ郴缁熸彁绀烘湯灏撅紝浼樺厛绾ч珮浜庡墠闈㈢殑椋庢牸鎻忚堪锛涗絾浠嶇劧鍙楄瑷€瑙勫垯鍜屽畨鍏ㄨ竟鐣岀害鏉熴€?`personality.enabled=false` 鍙叧闂€?
鍢茶鍙綔鐢ㄤ簬鎴樺喌瑙ｈ锛屼笉浼氬湪 `!bda` 姝ｅ父闂瓟閲屾敾鍑绘彁闂€呫€?
### 鏈嶅姟鍣ㄨ叮鍛冲姛鑳斤紙绾湇鍔＄锛?
杩欎笁椤归兘涓嶉渶瑕佹敼瀹㈡埛绔紝涔熶笉褰卞搷涓ユ牸妯＄粍鏍￠獙銆?
#### 1. AI 榛戝專瀛?
鏈嶅姟绔负姣忎釜鐜╁淇濈暀鏈€杩?90 绉?鏈€澶?80 涓仴娴嬮噰鏍枫€傜帺瀹跺潬姣佹垨琚嚮姣佹椂锛孉I 鏍规嵁鏈€鍚庨仴娴嬨€?鏈€澶?鏈€灏忛珮搴︺€佹瀬閫熴€侀儴浠舵暟銆佸嚮鏉€鑰呫€佹鍣ㄥ拰鍘熷洜骞挎挱涓€娈典簨鏁呭鐩樸€傚悓涓€鐜╁榛樿 25 绉掑唴鍙姤鍛婁竴娆°€?
#### 2. 椋炶鍛樻。妗堜笌鎺掕姒?
```
!profile            鏌ョ湅鑷繁
!profile Jeb        鏌ョ湅鍒汉
!top                鍑绘潃姒滃墠 5
```

妗ｆ缁熻鍑绘潃銆佹浜°€佸潬鏈恒€佸父鐢ㄦ鍣ㄣ€佹渶杩戦鑸癸紱澶栧彿浼氭寜鎴樼哗鑷姩鍙樺寲锛屼緥濡傗€滆窇閬撴潃鎵嬧€濃€滃寮圭媯榄斺€濄€?鈥滄満鐐壓鏈鈥濃€滅┖涓睜澶€濄€傛暟鎹繚瀛樺湪 `Plugins/AiRelay/profiles.json`銆?
#### 3. 铏氭嫙甯佺珵鐚?
```
!balance
!bet Jeb 100        鎶?Jeb 鎷夸笅涓嬩竴涓汉澶?!bet cancel         鍙栨秷褰撳墠涓嬫敞锛岄€€鍥炴湰閲?```

- 鏂扮帺瀹?1000 閲戝竵锛?- 姣忎汉鍚屾椂鍙湁涓€涓笅娉紱
- 鎶间腑鍚庢寜 `payoutMultiplier` 杩旇繕锛堥粯璁?2 鍊嶏紝鍚湰閲戯級锛?- 鍙湁浜х敓鈥滃嚮鏉€鑰呪€濇椂鎵嶇粨绠楋紱鍧犳瘉涓嶄細缁撶畻锛?- 浣欓銆佷笅娉ㄥ拰妗ｆ涓€璧蜂繚瀛樸€?
閰嶇疆绀轰緥锛?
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

### VAB/SPH 缂栬緫鍣ㄦ暟鎹?
瀹㈡埛绔?`BdaRelayEditorAddon` 鍦?VAB/SPH 姣?2 绉掑彂閫侊細

```json
{
  "player": "Jeb",
  "facility": "SPH",
  "craftName": "Test Plane",
  "partCount": 42,
  "mass": 12.5,
  "cost": 12345,
  "crew": 2,
  "weapons": "ModuleWeaponx2",
  "topParts": "wingx4, ..."
}
```

鏈嶅姟绔妸瀹冩斁杩涘揩鐓х殑 `editors` 瀛楁銆傜帺瀹跺彲浠ラ棶锛?
```
!ai 鎴戣繖鏋堕鏈烘€庝箞鏍凤紵
!ai 杩欐灦 SPH 椋炴満鐨勬帹閲嶆瘮澶熷悧锛?```

AI 浼氫互鈥滃缓閫犺瑙ｅ笀鈥濈殑韬唤锛岀粨鍚堝綋鍓嶇紪杈戝櫒閲岀殑閮ㄤ欢鏁般€佽川閲忋€侀€犱环銆佹鍣ㄥ拰涓昏閮ㄤ欢鍥炵瓟銆?缂栬緫鍣ㄦ暟鎹?15 绉掓病鏈夋洿鏂颁細鑷姩杩囨湡銆?
### 娴嬭瘯鍛戒护

娌℃湁瀹㈡埛绔?杩涗笉浜嗘父鎴忔椂锛屽彲浠ュ湪鎺у埗鍙版敞鍏ュ亣鏁版嵁锛?
```
/bdatest                 # 浼€犱竴娆?BDA 鍑绘瘉锛岃Е鍙戞垬鍐佃В璇?/buildtest vab bad       # 鍙湁鎺㈡祴鍣ㄧ殑鏋佺畝椋炶埞
/buildtest vab medium    # 鏈夊熀纭€閮ㄤ欢鐨勭伀绠?/buildtest sph good      # 瀹屾暣鐨?BDA 鎴樻枟鏈?```

`/buildtest` 浼氬啓鍏ュ亣缂栬緫鍣ㄦ暟鎹紝骞剁珛鍒昏Е鍙戜竴娆″缓閫犺瑙ｉ棶绛斻€?
### 涓婁笅鏂囪蹇?
榛樿寮€鍚?**5 鍒嗛挓鐭湡璁板繂**锛?
- 鎸夆€滅帺瀹?+ 瑙掕壊鈥濆垎寮€淇濆瓨锛?- `!ai` 寤洪€犲璇濆拰 `!bda` 绌烘垬闂瓟鍚勮嚜涓€鏉′笂涓嬫枃锛屼笉浼氫簰鐩告贩娣嗭紱
- 5 鍒嗛挓鍐呯户缁拷闂紝浼氭妸涔嬪墠鐨勯棶绛斾竴璧峰彂缁?AI锛?- 瓒呰繃 5 鍒嗛挓鎴栨崲鐜╁鑷姩娓呯┖锛?- 鏈€澶氫繚鐣?8 鏉℃秷鎭紙4 杞棶绛旓級銆?
```json
"context": {
  "enabled": true,
  "ttlSeconds": 300,
  "maxMessages": 8
}
```

渚嬪锛?
```
!ai 杩欐灦椋炴満鎬庝箞鏍凤紵
!ai 閭ｆ満缈奸潰绉鍚楋紵     # 浼氳寰椾笂涓€鍙ュ湪璇磋繖鏋堕鏈?```

### 鎺у埗鍙颁腑鏂囪緭鍏?
鏈嶅姟绔帶鍒跺彴闇€瑕?UTF-8锛?
- `StartLunaServer.bat` 宸插姞 `chcp 65001 >nul`锛?- AiRelay 鍚姩鏃朵篃浼氬皾璇曡缃?`Console.InputEncoding/OutputEncoding = UTF-8`銆?
濡傛灉浠嶇劧杈撳叆绌哄瓧绗︼紝閫氬父鏄?Windows 鎺у埗鍙板瓧浣?杈撳叆娉曢棶棰橈紝鍙互锛?
- 鐢?Windows Terminal 鍚姩鏈嶅姟绔紱
- 鎴栨敼鐢ㄦ父鎴忓唴鑱婂ぉ `!bda 闂` / `!ai 闂`銆?
### 鍚姩鍙傛暟

涓嶆兂鍦ㄦ帶鍒跺彴杈撳叆鏃讹紝鍙互鐩存帴缁?`Server.exe` 鍔犲弬鏁帮紙`StartLunaServer.bat` 浼氭妸 `%*` 閫忎紶锛夛細

```bat
Server.exe --ai-bdatest
Server.exe --ai-buildtest vab good
Server.exe --ai-buildtest=sph medium
Server.exe --ai-no-modcheck
Server.exe --ai-interval=15
```

涔熸敮鎸?`灞炴€?鍊糮 椋庢牸锛?
```bat
Server.exe --ai.bdatest=true
Server.exe --ai.buildtest=vab:good
Server.exe --ai.modcheck=false
Server.exe --ai.interval=15
```

| 鍙傛暟 | 浣滅敤 |
|---|---|
| `--ai-bdatest` / `--ai.bdatest=true` | 鍚姩 3 绉掑悗鑷姩娉ㄥ叆涓€娆?BDA 鍑绘瘉娴嬭瘯 |
| `--ai-buildtest [vab\|sph] [bad\|medium\|good]` / `--ai.buildtest=vab:good` | 鍚姩鍚庢敞鍏ュ亣寤洪€犲苟瑙﹀彂寤洪€犺瑙?|
| `--ai-no-modcheck` / `--ai.modcheck=false` | 鏈杩愯涓存椂鍏抽棴涓ユ牸妯＄粍鏍￠獙锛堜笉鍐欓厤缃級 |
| `--ai-interval=绉抈 / `--ai.interval=绉抈 | 鏈杩愯涓存椂瑕嗙洊妫€鏌ラ棿闅?|

杩欎簺鍙傛暟鍙奖鍝嶅綋鍓嶈繘绋嬶紝涓嶄細淇敼 `config.json`銆?
### 涓ユ牸妯＄粍鏍￠獙

瀹㈡埛绔?BdaRelay 0.4+ 鍚姩鏃朵細鎵弿 `GameData`锛?
- 椤跺眰妯＄粍鏂囦欢澶瑰垪琛紱
- 鎵€鏈?`*.dll` 鐨勭浉瀵硅矾寰?+ SHA256銆?
瀹冮€氳繃 LMP ModApi 閫氶亾 `ModCheck` 鎶婃竻鍗曞彂缁欐湇鍔＄锛涙湇鍔＄鐢?`modlist.json` 涓ユ牸姣斿锛?*澶氫竴涓ā缁勩€佸皯涓€涓ā缁勩€佹敼涓€涓?DLL 閮戒細澶辫触**銆?
澶辫触鏃跺鎴风鏄剧ず鍏ㄥ睆绾㈣壊璀﹀憡锛屽垪鍑虹己灏?澶氬嚭/琚慨鏀圭殑椤癸紝**30 绉掑悗鑷姩閫€鍑?KSP**锛?90 绉掑唴杩炰笉涓婃湇鍔＄涔熶細澶辫触銆?
鐢熸垚鏈嶅姟绔竻鍗曪紙鍦ㄦ湇鍔″櫒涓婅繍琛岋紝鎸囧悜涓€涓€滄爣鍑?KSP 瀹夎鈥濓級锛?
```powershell
powershell -ExecutionPolicy Bypass -File .\generate-modlist.ps1 `
  -KspDir "D:\...\Kerbal Space Program" `
  -OutFile "C:\LMPServer\Plugins\AiRelay\modlist.json"
```

娉ㄦ剰锛?
- 娓呭崟鎸?*妯＄粍鏂囦欢澶?+ DLL 鍝堝笇**涓ユ牸姣旇緝锛涗笉姣旇緝 cfg/patches 绛夐潪 DLL 鏂囦欢锛?- 鐜╁蹇呴』瀹夎瀹屽叏鐩稿悓鐨勬ā缁勯泦鍚堬紱
- 鏍囧噯 KSP 瀹夎閲岃鍖呭惈鏈€缁堢増 `BdaRelay.dll`锛岀敓鎴愭竻鍗曞悗鍐嶅垎鍙戠粰鐜╁锛?- 鏈嶅姟绔?`modCheck.enabled=false` 鍙叧闂紝浣嗕細澶卞幓涓ユ牸鏍￠獙銆?
---

## 5. AI 鎺ュ彛绀轰緥

### DeepSeek

```json
"ai": {
  "baseUrl": "https://api.deepseek.com/v1",
  "model": "deepseek-chat",
  "apiKey": "sk-..."
}
```

### OpenAI

```json
"ai": {
  "baseUrl": "https://api.openai.com/v1",
  "model": "gpt-4o-mini"
}
```

### 鏈湴 Ollama锛堜笉鐢?Key锛?
```json
"ai": {
  "baseUrl": "http://127.0.0.1:11434/v1",
  "model": "qwen2.5:7b",
  "apiKey": ""
}
```

浠讳綍鍏煎 `POST /v1/chat/completions` 鐨勬湇鍔￠兘鍙互锛屽彧瑕佽繑鍥?`choices[0].message.content` 鏄害瀹氱殑 JSON銆?
---

## 6. 鑷繁缂栬瘧

### 鏂瑰紡 A锛氫娇鐢ㄩ」鐩嚜甯︾紪璇戝櫒锛堟棤闇€瀹夎 .NET SDK锛?
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -ServerDir "C:\LMPServer"
```

棣栨杩愯浼氳嚜鍔ㄨ皟鐢?`setup-vendor.ps1`锛屼粠 NuGet 涓嬭浇绾?26MB 鐨?Roslyn 缂栬瘧鍣ㄥ拰 .NET 6
寮曠敤绋嬪簭闆嗭紙鍙斁鍦ㄦ湰鍦?`vendor/`锛屼笉浼氳杩涚郴缁燂級銆備箣鍚庣紪璇戜笉鍐嶉渶瑕佽仈缃戙€?
杈撳嚭 `dist/LmpAiRelay.dll` 鍜?`dist/config.json`銆?
### 鏂瑰紡 B锛氫娇鐢?.NET 6 SDK

```powershell
dotnet build -c Release -p:LmpServerDir="C:\LMPServer"
```

> 蹇呴』寮曠敤**鏈嶅姟绔疄闄呰繍琛岀殑閭ｄ唤** `Server.dll`銆侺MP 鍗囩骇鍚庤閲嶆柊缂栬瘧銆?
### 娴嬭瘯

```powershell
powershell -ExecutionPolicy Bypass -File .\run-tests.ps1
```

浼氶獙璇侊細鎻掍欢鑳借 .NET 6 鍔犺浇骞跺疄鐜?`Server.Plugin.ILmpPlugin`銆佺敓鍛藉懆鏈熷彲璋冪敤銆?JSON 瑙ｆ瀽銆丄I 璇锋眰銆乣response_format` 400 鑷姩闄嶇骇閲嶈瘯銆?
---

## 7. 宸ヤ綔鍘熺悊锛堢粰浜屾寮€鍙戯級

鎻掍欢瀹炵幇 `Server.Plugin.ILmpPlugin`锛?
- `OnServerStart()`锛氳閰嶇疆銆佸惎鍔ㄥ悗鍙板惊鐜紱
- `OnMessageReceived(client, messageData)`锛氫粠 `messageData.Data as VesselBaseMsgData`
  璁板綍 `VesselId` 鐨勬渶杩戞椿鍔ㄦ椂闂村拰椹鹃┒鍛橈紱
- 鍚庡彴寰幆锛歚VesselStoreSystem.CurrentVessels` + `ServerContext.Clients` 鈫?蹇収 鈫?AI锛?- 鍙戦€佽亰澶╋細

  ```csharp
  var data = ServerContext.ServerMessageFactory.CreateNewMessageData<ChatMsgData>();
  data.From = GeneralSettings.SettingsStore.ConsoleIdentifier;
  data.Text = text;
  MessageQueuer.SendToAllClients<ChatSrvMsg>(data);
  ```

`OnUpdate()` 姣?10ms 璋冪敤涓€娆★紝鎵€浠ラ噷闈?*涓嶅仛浠讳綍 I/O**锛屾墍鏈夊伐浣滈兘鍦ㄥ悗鍙?Task銆?鎵€鏈夊洖璋冨拰寰幆閮芥湁 try/catch锛屽紓甯稿彧鍐欐棩蹇楋紝涓嶄細璁╂湇鍔＄宕╂簝銆?
---

## 8. 瀹夊叏涓庢垚鏈缓璁?
- 涓嶈鎶?API Key 鎻愪氦鍒板叕寮€浠撳簱锛涗紭鍏堢敤鐜鍙橀噺銆?- 榛樿 `onlyWhenPlayersOnline=true`銆乣maxApiCallsPerHour=30`锛屾棤浜烘椂闆惰皟鐢ㄣ€?- 鍙笂浼犻鑸归仴娴嬪拰鐜╁鍚嶏紝涓嶄笂浼犲瓨妗ｃ€両P銆並ey銆?- AI 杩斿洖鐨勬枃鏈彧浣滀负鑱婂ぉ/鏃ュ織杈撳嚭锛屼笉浼氳褰撲綔鍛戒护鎵ц銆?- 濡傛灉鏈嶅姟绔潰鍚戝叕缃戯紝寤鸿鎶?`maxMessagesPerHour` 璋冧綆锛岄伩鍏嶅埛灞忋€?
---

## 9. 鏁呴殰鎺掓煡

| 鐜拌薄 | 妫€鏌?|
|---|---|
| 鏃ュ織娌℃湁 `[AiRelay]` | DLL 鏄惁鍦?`Plugins\`锛涙湇鍔＄鏃ュ織鏄惁鏈?`Loading plugins...`锛涙槸鍚﹂噸鍚繃 |
| `鎻掍欢鍦ㄩ厤缃腑宸茬鐢╜ | `enabled` 鏄惁涓?`true` |
| `鏈厤缃?API Key` | 濉?`ai.apiKey` 鎴栬缃?`LMP_AI_API_KEY` |
| AI 涓€鐩翠笉鍙戣█ | `onlyWhenPlayersOnline`銆佺帺瀹舵槸鍚﹀湪绾裤€侀鑸规槸鍚︽湁閬ユ祴銆乣minSecondsBetweenMessages` |
| `HTTP 400 response_format` | 宸茶嚜鍔ㄩ噸璇曪紱鑻ヤ粛澶辫触鐪嬫棩蹇楅噷鐨勫搷搴斾綋 |
| 涓枃涔辩爜 | `config.json` 鐢?UTF-8锛堟棤 BOM锛変繚瀛?|
| 鍗囩骇 LMP 鍚庡姞杞藉け璐?| 鐢ㄦ柊鐗?`Server.dll` 閲嶆柊缂栬瘧 |

鏃ュ織閿€硷細`[AiRelay]`銆?
