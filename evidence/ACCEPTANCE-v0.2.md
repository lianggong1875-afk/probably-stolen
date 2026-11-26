# 芙蕾雅 v0.4.0 实机验收记录

> 按经验库 `3834708453/docs/08-调试与证据.md` 的四层法与证据三档（[实测]/[静态]/[待验]）执行。
> 规矩：没有日志片段、存档字段或界面截图的，一律不算通过。

## 环境

| 项 | 值 |
|---|---|
| 游戏版本 | 0.46D，buildid 26525552，Unity 2021.3.45f2 |
| 桥 | ModDevBridgeNext 0.6.0-full（dynamicModules，30 工具） |
| 模组 | `freya_cornell` v0.1.0，Local，`trust=DeveloperMode` |
| 测试存档 | slot 1 `AIDEV-TEST`（第 1 天，550 信用点，学徒开局） |
| 主存档 | slot 0，**测试全程未写入** |

## 第 1 层 · 模组加载

[实测] `Player.log`：
```
[ModLoader] Loading: FreyaCornell.dll
[ModLoader] audit: freya_cornell v0.1.0 source=Local workshop=0 owner=0 running=True trust=DeveloperMode caps=none hash=1701f6cb...
```
搜 `scan refused` 无命中（坑 #16 未触发）。
[实测] `Mods\FreyaCornell\` 只有 3 个文件：`FreyaCornell.dll`(15360) / `manifest.xml`(578) / `Textures\freya_portrait.png`(981526)，无备份或临时 DLL。

## 第 2 层 · 钩子与注册

[实测]
```
[Freya] Init v0.1.0 (freya_cornell)
[Freya] client registered: freya_story
[Freya] hooks bound: OnGameLoadedNormal, OnNewGameStarted, OnGenerateCustomerNormal, OnHandlingNightlyServicesEarly
[Freya] OnEnable
[Freya] gate(save loaded) day=1 gunsmithStart=False anyGunPermit=False => gateOpen=False | met_story=False
[Freya] portrait registered: freya_cornell_portrait (1195x1001, content=1194x1001@(1,0), trimmed=False, ppu=650, pivot=(0.5,0.657), world=(1.838x1.54), targetHeight=1.54)
```

## 第 3 层 · 逻辑

### 客户注入（真实钩子，非 probe 直插）
[实测] 设 day=3 后调 `StoreClientManager.GenerateClient()` 触发 `OnGenerateCustomerNormal`：
- 第 1 次：`stack 5→12`，`freyaInStack: true`，日志 `[Freya] story client queued at day 3`
- 第 2 次：`stack 12→13`（仅原版客户），日志**没有**第二条 `queued` 行 → `met_story` 抑制生效
[实测] `[Freya] state = met_story`

### 对话
[实测] `advance 4` → `dialogEnd=true`（删掉「价钱你出。」「不要我拿走。」后正好 4 句）。
[实测] DLL 字节级核对：两句为 `REMOVED`，其余 4 句 `FOUND`（UTF-16 字面量）。

### 上货
[实测] `flush` → `front: {count:1, ids:["handmade_pistol"]}`，画面柜台上可见枪与 tooltip：
```
(未拥有) "巢火" 紧凑型手枪   火力 14(20)  风格 31(15)  可靠性 21(30)  [标签]较差
```
`风格 31(15)` = 配件 +16；其余低于基础值 = Poor 成色惩罚。
[实测] 三次运行配件组合各不相同（`laser,silencer` / `rds,laser2` / 含 `match_barrel` 池），批发价 72→156→200₵ 随之变化。

### 立绘规格
[静态] 取自 `cute_portraits_hd` 的 `portrait-studio-provider.json`（208 张实测）：ppu = 图高/1.54、pivot=(0.5, 0.657)。
[实测] 本模组日志 `ppu=650 pivot=(0.5,0.657) world=(1.838x1.54)`，与 HD 包 618~704 区间一致。

## 第 4 层 · 存档

[实测] probe 调 `PlayerStore.Instance.SaveGame()` → 存档 `save_1.es3` 19:23:40 写入（85766 → 108370 字节）。
[实测] 正则提取：`__freya_state__ = 'met_story'`。
[实测] 退出重启 + 重新读档后：
```
[Freya] gate(save loaded) day=3 ... => gateOpen=False | met_story=True
```
`state` 命令返回 `{"raw":"met_story","metStory":true}`；再调 `gen` → `freyaInStack: false`，本次会话 `story client queued` 总计 **0 条**。

## 本轮修掉的两个真 Bug

### Bug 1 · 物品在数据里但桌上看不见
- [静态] `EmporiumEntry.Start()` 里 `frontInvWindow.Hide()`，前台窗口默认关闭。
- [静态] 只有 `StoreShutterButton.OpenShutter()` 会调 `EmporiumEntry.ShowFrontArea()`；``PlayerStore.OpenShutter()` 只改状态、`ToggleShutterDoor()` 只播动画。
- [实测] 走正确入口后 `frontVisible: true`、`items: 1`，画面立刻出现。
- **影响面**：只影响测试探针路径；玩家正常点卷帘门开门走的就是 `StoreShutterButton.OpenShutter()`，模组代码无需为此改动。

### Bug 2 · 配件装上了但被成色惩罚掩盖
- [静态] `PreBuiltItemHelper.FitGunMod(gun, modId)` 是原版装配件入口，走 `TryAcceptAllOrDestroy`，**同槽位装第二个会被直接销毁**。
- [静态] `match_barrel` 名字带 barrel，实际是 `InitGunModSpecial`（特殊槽），不是枪口槽。
- [实测] `GUN_SUPPRESSED_TAG = 2` 证明消音器生效。
- 修法：按槽位分组随机，每槽最多取一个，跨槽叠加。

---

# 阶段 2 · 睡前付费服务（已验证）

## 机制（全部交给原版）

[静态] `PlayerStore.cs:1710-1723` 每夜结算：
```csharp
foreach (StoreService item in storeService)
    if (item.unlocked && item.isUsing) { playerCash -= item.cost; item.currentCooldown = item.totalCooldown; }
ModHook.FireOnHandlingNightlyServicesEarly();   // ← 模组在这里读 isUsing
```
[静态] `EndOfDayUIManager.InitUI()` 只渲染 `unlocked == true` 的条目；`BuildServiceRow` 仅在 `tooltip` 非空时画 info 感叹号。
[静态] `PlayerStore.HandleFutureClientQueue()` **只在 `OnShutterOpened()`（开店）时调用**，所以排队客户是次日开店才真正进 `clientStack`。
[静态] `PlayerStore.AddNightLog(string text, string colorHex)` 就是晨报写入口，可直接传中文，不必走 StringTable。

## 验收

[实测] 睡前 UI 正确渲染（`game-22-info2.png`）：
```
雇佣服务 3
☐ 电力服务 ●           5₵
☐ 芙蕾雅的雇佣兵渠道 ●  30₵
```
[实测] 勾选后不立即扣款（cash 270 不变）。
[实测] 结束营业后 cash 270 → **235**（本服务 30 + 电力 5）、day 7 → 8。
[实测] 未勾选时不扣不排：`nightly: referral not used (unlocked=True, isUsing=False)`。
[实测] 晨报回报（`game-24-blue.png`）：
```
芙蕾雅为你引荐了两名接了活的雇佣兵，他们将于明日光顾店铺。
```
[实测] 次日开店后雇佣兵真的进屋：`stack` 出现 `mercenaryBuyer` ×3，`stackCount` 8 → 18。

## 本轮新踩的坑（已写入记忆）

### 坑 B · `QueueFuturClient` 在 MORNING 态会自动 +1
[静态] 源码：`CLOSED`/`OPEN` 直接用 `day`，`MORNING` 用 `day + 1`。
[实测] 每夜结算正是 MORNING 态 → 传 `1` 得 `@2`，雇佣兵拖到**后天**；传 `0` 才是次日（实测队列 `mercenaryBuyer@1`）。

### 坑 C · 「存在就跳过」会把残缺字段永久留在存档里
[实测] 旧版本创建的服务条目 `tooltip=""`，`EnsureService()` 只判断"已存在"就返回，info 感叹号永远不出现。
改为**逐字段自愈**（displayName/cost/tooltip/totalCooldown/isMandatory）后，热重载日志出现
`nightly service fields healed (cost=30, tooltip=freya_service_merc_referral)`。

### 坑 D · 模组写不进 StringTable，但 tooltip 必须是 loc key
[静态] `LocHelper.Get` 找不到 key 时最后是 `return text2 ?? key` —— 中文直塞也能显示，但每次点开打一条 `LogError`。
[实测] 用 Harmony Prefix 接管自己的 key 后无报错，`reload_mod` 返回 `patches: current=1`。
[静态] 本机 0Harmony 没有 `Harmony.UnpatchSelf()`，反打要用 `UnpatchAll(harmonyId)`。

---

---

# 阶段 3 · 每周货场（已验证）

## 设计

每周固定日（`day % 7 == 3`，原版供应商占 `%7==0` 错开）上门一次，带四类货：

| 类别 | 内容 |
|---|---|
| 高级枪械 | `CreatePoliceSMG` / `CreatePoliceShotgun` / `CreateTacticalRevolver`（Good 成色，随机一种）|
| 公司渠道药品 | `blue_blood_bag`（阿什文斯 250₵）／`large_purple_injector`（伊米尤瓦克斯）|
| 公司渠道奢侈品 | `skincare_cream`（索拉纳 500₵）／`pheromone_perfume` |
| 自制模组 | `FreyaModules` 1~2 个 |

[静态] 自制模组基准取自原版 `system_module_*`（`isShipModule: true`）：
性能 `(16,0,0)` / 效率 `(0,16,0)` / 质量 `(0,0,8)` / 超频 `(36,-44,0)`，均 70~100₵。
[静态] `ModuleDirectory` 里的 `Equipment*Module`（`isShipModule: false`）**从未被 Add 注册**，是死代码，不能当模板。
[静态] `InitModuleItem` 内部全是 `ModifyTag`（覆盖式），可在已有物品上重初始化；
但它只 `EnableTag` 对应那个 tag、**不会 Disable 另一个**，所以模板必须与目标同为舰船/装备模块。

自制四款：精密性能 `(22,0,0)` 130₵ ／高效节能 `(0,22,0)` 130₵ ／稳压超频 `(50,-20,0)` 220₵ ／均衡 `(12,12,10)` 250₵。
即：正面 +37.5%，超频负面从 −44 收到 −20（减轻 55%），价格 1.86~3.6 倍。

## 验收

[实测] 日期设到 day 10（`10 % 7 == 3`）后调 `GenerateClient()`：日志 `premium client queued at day 10`，`clientStack` 出现 `freya_premium`。
[实测] 对话推进至 `dialogEnd`，`FlushScheduledEndActions()` 后日志：
```
premium: stock dispatched at day 10 -> placed=5 overflowed=0 lost=0
```
[实测] `query_items root=front` 前台 6 件（含原版报纸）：
```
newspaper / revolver_short_tac / large_purple_injector /
pheromone_perfume / system_module_performance ×2
```
[实测] 界面（`game-26-counter.png`）柜台上可见战术左轮、药品、香水与模组。
[实测] 自制模组 tag 实测：
```
名称 芙蕾雅制 · 精密性能模组
BONUS_PERCENTAGE_PERFORMANCE_INT = 22
SHIP_MODULE_TAG = enabled   （无 EQUIPMENT_MODULE_TAG，模板选择正确）
```
[实测] 全量重启（DLL+manifest+纹理一起部署，`audit ... hash=460be5ea...`）后服务仍在：
```
service { unlocked: true, isUsing: true, cost: 30 }, totalServices = 14
```

## 本轮新踩的坑（已写入记忆）

### 坑 E · `GraphUtils.TryAcceptAll` 返回的是「剩余没放进去的数量」
[静态] 源码 `int num = 0; ...; num += num2; return amount - num;`
[实测] 我按「返回放入数量」判断 `if (n > 0) 成功`，结果全部走错分支：物品其实已放进柜台，
却又被 `EmporiumTryAdd` 二次搬运挪出前台，日志表现成 `placed=0 overflowed=4`。
**`return 0` 才代表全部放入成功。**
[实测] 修正后 `placed=5 overflowed=0 lost=0`。

### 坑 F · `AddDirectSellingItemToTable` 放不下会静默销毁
[静态] 它内部是 `TryAcceptAllOrDestroy` = `TryAcceptAll` + `DestroyIfUnplaced`，**没有溢出链**（经验库坑 #36）。
[实测] 一次上 4~5 件货时柜台一挤就会丢货。
修法见 `FreyaStock.Place`：先 `TryAcceptAll`（不销毁）→ 放不下才 `EmporiumTryAdd` 走溢出链。

---

# 阶段 4 · 电话订货（已验证）

## 设计

- 号码 **7712**，`PhoneClientDict` 注册；`dialogFuncId = "Freya"`
- 拨通后三个选项：`配件。`（竞赛枪管 + 高级消音器）/ `枪。`（无改装「巢火」Good 成色）/ `挂了。`
- 下单写 `FreyaState`（`order_mods` / `order_gun`），并 `QueueFuturClient("freya_courier", 1)`
- 次日送货人上门，EndAction 交货到柜台，**交完清标记**

## 验收

[实测] `phone` 命令读电话簿：22 个联系人，末条
`7712|芙蕾雅·柯涅尔|Freya|Regular|dialed=True|shown=True`
[实测] 界面（`game-27-phonebook.png`）通讯录中出现「芙蕾雅·柯涅尔」。
[实测] 拨通后（`game-32-phone-dialog.png`）显示「要什么？」与三个选项。
[实测] `callstate` → `isChoice=true`；选 0 号后 `state` 从 `met_story` 变 `met_story|order_mods`，`queue` 出现 `freya_courier@1`。
[实测] 次日开店后 `clientStack` 出现 `freya_courier`；送货后日志
`courier delivered -> placed=2 overflowed=0 lost=0`，前台出现 `match_barrel` + `silencer2`。
[实测] 交付后标记被清：`state = met_story`。
[实测] 无订单时调用不再送货：`courier arrived but no pending order` + `placed=0`。

## 本轮新踩的坑（已写入记忆）

### 坑 G · `ShownInPhoneBook()` 要求 `dialedBefore == true`
[静态] `StorePhoneClient` 构造时 `phoneState = NotResponding`；`ShownInPhoneBook()` 只认
`Cooldown`/`Regular` **且** `dialedBefore`。原版只有玩家拨通后（`PhoneUIManager:212`）或王尔德特例才置位。
[实测] 不显式设这两项，号码永远不会出现在电话簿里。注册后要主动设 `Regular + dialedBefore = true`。

### 坑 H · `Dialogue` 链式接续不能拆开写
[静态] `SetNextDialogue` 作用在「当前最后一句」上。
[实测] 写成 `greeting.SetText(...).NextDialogue().SetText(...)` 再单独 `greeting.SetNextDialogue(hub)`，
会把第一句的 next 覆盖掉、整段后续内容丢失，表现为拨通后没有对话显示。必须一路链式写下去。
[实测] 选择节点 `hub` 也必须 `SetText` 非空文本，否则没有可显示内容。

### 坑 I · 通话前必须让电话 UI 处于打开状态
[实测] 直接 `AutoCall(7712)` 而无 `OpenUI()` 时拨不通；睡前 UI 没关也会挡住电话对话。

---

# 阶段 5 · 每周枪匠单子（已验证）

## 设计

完全复用原版订单机制，不自己造轮子：
- `GunOrderData` 的 `CreateBasicOrder*` / `CreateMidOrder*` / `CreateHighOrder*`，`dialogText` 已是本地化中文
- `StoreClientListGun.CreateMercGunBuyer(order)` 提供完整结构（交付结算、`tryInterceptDismiss`、基础对话）
- 只替换 `identifier` / `displayName` / `spriteName`
- 触发日 `day % 7 == 5`（premium 占 3、原版供应商占 0）
- tier 随天数提升：<10 只出 tier1，≥10 出 tier2，≥20 有 1/3 概率 tier3

## 验收

[实测] `clients registered: ..., freya_gun_order`；`gun order client created: tier=1 reward=103`；
`gun order client queued at day 12`。
[实测] 界面（`game-34-gunorder.png`）右侧完整订单面板：
```
芙蕾雅·柯涅尔
定制枪械订单
基本要求    火力 > 17 (85)
额外奖励条件 精准度 > 20 (50) +53₵ / > 24 (50) +53₵ / > 30 (50) +53₵
            可靠性 > 24 (75) +53₵ / 简易消音器 +25₵ / 消音器 +61₵
奖励：316₵                                    [接受报价]
```

---

# 阶段 6 · 门槛分叉（已验证）

## 设计

用户设定：「有枪匠或 1 级许可证以后才会有枪匠相关剧情开启，在此之前是她自己的剧情角色线。」

- `gate_intro` 一次性过场：`gateOpen && met_story && !gate_intro` 时插队
- 台词：`证拿到了。/ 以后有活儿。/ 枪和模组，我这儿都有。/ 缺什么，打电话。`
- 结束送一个 `rds` 红点瞄具当见面礼
- **功能解锁仍由 `gateOpen` 控制**，这条剧情只做交代——若拿它当开关，老存档会因缺 flag 突然失去已有服务
- 电话簿注册也加了 `met_story` 前置：号码是见面给的名片

## 验收

[实测] 日志 `gate intro client queued at day 12` → 交互后 `gate intro played -> placed=1 overflowed=0 lost=0`；
`state` 变为 `met_story|gate_intro`（只触发一次）。

## 本轮新踩的坑（已写入记忆）

### 坑 J · 不要依赖 `SetEndAction` 收尾
[实测] 剧情客户（4 句对话）的 `SetEndAction` 在脚本推进对话时**没有被调度**——
`advance` 到底、`FlushScheduledEndActions()` 也调了，但 EndAction 里的日志一条都没有。
[静态] `SetEndAction` 作用在链尾那一句上，只有真走完那句才调度，脚本快进时不可靠。
改用 `StoreClient.OnDismiss`（原版自己也在用的收尾钩子，客户离开必定触发），并用 flag 防重复。

---

# 全量回归（v0.3.0，完整重启后）

[实测] `Player.log`：
```
[Freya] Init v0.3.0 (freya_cornell)
[Freya] clients registered: freya_story, freya_premium, freya_courier, freya_gun_order, freya_gate_intro
[Freya] localization patch applied
[Freya] hooks bound: OnGameLoadedNormal, OnNewGameStarted, OnGenerateCustomerNormal, OnHandlingNightlyServicesEarly
[ModLoader] audit: freya_cornell v0.3.0 ... running=True trust=DeveloperMode caps=none hash=a1d2a130...
```
无 `scan refused`；`Mods\FreyaCornell\` 只有 DLL + manifest + Textures 三个文件（#16）。
[实测] 存档状态跨重启保留：`met_story|gate_intro`。
[实测] 夜间服务：`{ unlocked: true, isUsing: true, cost: 30 }`，`totalServices = 14`。
[实测] 电话簿：`7712|芙蕾雅·柯涅尔|Freya|Cooldown|dialed=True|shown=True`（Cooldown 说明上次订单生效、冷却中）。

## 五项玩法完成状态

| # | 玩法 | 状态 | 关键证据 |
|---|---|---|---|
| 1 | 睡前付费 → 次日雇佣兵引荐 | ✅ | 扣款 270→235、晨报文案、stack 出现 `mercenaryBuyer` |
| 2 | 每周高级货场（枪/药/奢侈/自制模组）| ✅ | `placed=5`、前台 6 件、模组性能 22 vs 原版 16 |
| 3 | 电话订货（配件 / 无改装基础武器）| ✅ | 电话簿显示、三选项、`order_mods`、次日 `freya_courier` 送货 |
| 4 | 每周枪匠单子 | ✅ | 订单面板「火力>17 / 奖励 316₵」|
| 5 | 门槛分叉剧情 | ✅ | `gate_intro`、见面礼 `rds` |

## 尚未验证 / 已知边界

[待验] 玩家完全自然流程（正常开门 → 自然生成 → 各客户按时出现）未逐帧录屏；本轮多为 `GenerateClient` + `summon` 驱动。
[待验] 长时间多周目（>30 天）的周循环是否会漏触发或重复触发，未做。
[待验] 自制超频模组 `(50,-20,0)` 与均衡模组 `(12,12,10)` 只验证了数据结构，未逐一验证游戏内实际加成表现。
[待验] 卸载模组后 `itemDisplayNameCache.__freya_state__` 会残留在存档（设计上无害，但未实测）。

[待验] 电话订货（`PhoneClientDict[7712]` + `phonebook_page.CleanupDeadNumbers` 是否保留）未验证。
[待验] 每周高级货、枪匠单子剧情（gate 打开后）完全未实现。
[待验] 玩家不靠 probe 的自然流程（正常开门 → 自然生成当天客户 → 她出现）未录屏验证；本轮第 3 层虽走了真实钩子，但 `GenerateClient` 仍是脚本触发。

## 复现步骤

1. 启动游戏，主菜单点「载入游戏」→「载入最新」（slot 1 AIDEV-TEST）。
2. MCP：`open_test_session` → `load_probe_module FreyaProbe12.dll`。
3. `day 3` → `gen`（验证钩子注入）→ `open`（开店，走 `StoreShutterButton.OpenShutter`）。
4. `next` → `arrive` → `talk` → `advance 4` → `flush`。
5. 截图核对柜台物品与 tooltip；`state` / `save` 核对存档。

---

# 阶段 7 · 完整人物线（v0.4.0，已验证）

> 起因：v0.3.0 只有两拍（初见 + 门槛分叉），对照 BWIKI「人物剧情」页后发现缺
> 白送节点、缺成交/结束分支、缺口头禅、长线没有明确回报。本轮把线补成 8 拍。
> 设计见 `notes/STORYLINE-FREYA.md`。

## 结构

`FreyaStory.HandleDay(manager, day)` 是唯一的排期入口，用单调 `story_step` 推进：
B1 初见 → B2 余料（白送）→ B3 认人（门开）→ B4 头一单 → B5 求人（分叉）→ B6 记录/没成 → B7 尾声。

## 验收（每一拍都走真实工厂 + 真实对话 + 真实结算）

| 拍 | 触发 | 台词（实机对话记录） | 结算 |
|---|---|---|---|
| B2 `freya_scrap` | `storyset 1 -10` → `gen` | 上次那支，还在不在。/ 在就在。卖了也行。/ 这些是余料。/ 不要钱。 + 选项「收下。」 | `story B2 scraps -> placed=3 overflowed=0 lost=0`，柜台出现 `gun_part`×2 + `match_barrel` |
| B3 `freya_gate_intro` | 门开 | 证拿到了。/ 那就能谈生意了，老板。/ 名片。号码在上面。/ 图纸也在。 | `gate_intro` 置位，柜台出现 `handnote`（名片，写着 7712）+ `printer_chip_silencer` |
| B4 `freya_firstjob` | `flag order_done` | 头一单，没砸。/ 钱你留着。/ 我不抽头一单。 | `story B4 spring -> placed=1`，柜台出现 `internal_springs_improved` |
| B4 兜底 | 没交过单 | 还没开张？/ 不急。/ 这不催你。 | 同一份礼物（`OrderFallback=14` 天，避免线被卡死） |
| B5 `freya_favor` | `storyset 4 -10` | 有件事。/ 不是活儿。/ 档案室，我进不去。/ 要一笔钱打点。 + 选项「借她 50 信用点。」/「不借。」 | 选借 → `现金 130→80`，`arc_helped` + `loan=50`；跟进台词「记着利息。」「我不欠人。」 |
| B6A `freya_record` | `arc_helped` | 拿到了。/ 原始单子。/ 签名不是我。/ 钱还你。加一倍。 | `story B6A repaid 100 (loan 50)`，现金 `80→180`；柜台出现质检记录 `handnote` |
| B6B `freya_record_no` | `arc_refused` | 我自己去了。/ 档案室进不去。/ 不怪你。/ 这些你拿着。 | 柜台出现 `match_barrel` + `gun_part`×2 |
| B7A `freya_epilogue` | `arc_helped` | 单子存档了。/ 我这段，算完了。/ 这个给你。我做的。/ 以后正常做生意，老板。 | 自制「均衡模组」→ `placed=0 overflowed=1 lost=0`（柜台满，走溢出链，未丢） |
| B7B `freya_epilogue` | `arc_refused` | 单子没了。/ 人还在。/ 这个给你。我做的。/ 以后正常做生意，老板。 | 同上 |

[实测] 老存档迁移：`story: migrated legacy save -> step=3 stepday=-4`，不会重播已看过的拍。
[实测] 一天只演一拍：`story: beat already played today (12), skip freya_gate_intro`。
[实测] 剧情日不叠商业客户：`story day at 12: weekly shop/order deferred`。
[实测] 全程 `[Freya]` 无 Error、`Player.log` 无 Exception。

## 本轮修掉的三个真 Bug

### Bug 3 · `FreyaState` 的进程内缓存会被外部写入打穿

现象：探针把 `story_step` 改成 1，模组却仍按 3 继续推进，还反过来把 4 写回存档。
原因：`Read()` 命中 `_cached`，探针直接写 `itemDisplayNameCache` 不经过模组。
处置：`Read()` 改成每次现读存档字典；缓存省的是一次字典查找，代价是一整类难查的时序 bug。
（这不是探针专属问题：任何外部改档、读档、别的模组动同一个 key，都会踩到。）

### Bug 4 · `OnGenerateCustomerNormal` 一天会触发多次

现象：关一次卷帘门再开，B3（条件只是 `gateOpen`）连排两次。
原因：钩子挂在客户生成上，开关门都会重新生成当天客户。
处置：记 `lastbeat=<day>`，同一天不再排第二拍。

### Bug 5 · 门一开就把「白送」这一拍吞掉

现象：最初写了「门开了就跳过 B2」，结果玩家只要在第 7 天前拿到枪证，整条线就少一个节点。
处置：只有**一上来**就有枪证（枪匠开局）才跳过 B1+B2；已经见过她的存档，B2 照常补上。

## 仍未验证

[待验] 新开一档从第 1 天起跑，走完 B1→B7 的真实天数节奏（本轮用 `storyset` 压缩了等待）。
[待验] 8 拍全部靠自然开门/自然生成触发（本轮每拍仍是 `summon` + `talk` 驱动内容）。
[待验] 中途卸载模组再装回来，`story_step` 中途值是否会让线错位。

