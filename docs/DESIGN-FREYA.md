# 芙蕾雅·柯涅尔（Freya Cornell）— 模组设计

> 状态：设计稿 v1（2026-11-23）。证据等级：API 与机制为 `[静态 · 当前 0.46D 反编译]`，尚未实机验证。
> 反编译快照：`probably-stolen\decomp\Assembly-CSharp\`

## 0. 一句话

上层区军械质检线出身的技术员，被一场事故赶下站，现在靠一手改枪的手艺和半条公司渠道在站里活着——她给玩家派单、给玩家带客、每周来一次卖她的私活，收的是抽成和订阅费。

## 1. 世界观对齐（从游戏内文本与代码读出的事实）

| 维度 | 实际设定 |
|---|---|
| 社会分层 | `FACTION_LOWER_LEVEL` / `FACTION_UPPER_LEVEL` / `FACTION_BLACK_MARKET` / `FACTION_REVOLUTION` + 治安部队（Sec） |
| 武器管制 | **I / II / III 级武器许可证**（`permit_gun_1/2/3`） |
| 枪械体系 | 自制：「巢火」紧凑型手枪 `handmade_pistol`、「铁铸10」重型 `heavy_handmade_pistol`、「解放者」3D 打印 `printed_gun`、`glock_receiver`；品牌：兰斯维尔左轮 `revolver`、「壁垒」霰弹 `shotgun`、`smg` |
| 改装槽位 | `GunModHelper` 给枪开 8 个槽：stock / rail / magazine / underbarrel / barrel / special1-3 |
| 改装件 | `silencer` `silencer2`（夜枭）`silencer_makeshift` `barrel` `match_barrel` `bipod` `gun_part` |
| 枪械属性 | `GUN_CURRENT_FIREPOWER_TAG`（火力）/ `STYLE`（外观）/ `RELIABILITY`（可靠性）/ `RECOIL`（后坐）/ `ERGONOMICS`（人机）/ `ACCURACY`（精度），另有 `GUN_CALIBER_TAG`、`GUN_SUPPRESSED_TAG` |
| 改造体 | 叫**改造体**，有扫描仪；医学线客户会买"给受试者的医疗物资" |
| 现成组织 | 红魔鬼酿酒厂、GP 采矿合作社、鉴定委员会、乔·王尔德 |
| 原版枪匠 | `lower_level_gunsmith`「下层区枪匠」，上门推销自制枪+弹药，台词只有"你好，我有一些武器。""有兴趣吗？" |

**文风基准**：原版 NPC 台词极短、直给、不修饰。写芙蕾雅的台词要往这个方向靠，不能写成小说腔。

## 2. 剧情门控：她是"人"还是"生意伙伴"

芙蕾雅有两套内容，由一个门槛切开。门槛判定全部是现成 API，不需要自己记账：

```csharp
bool gateOpen = PlayerStore.Instance.IsGunsmithStart()   // 枪匠开局（NewGameData.StartType.GUNSMITH）
             || !PermitHelper.IsNoGunPermit();            // 或持有任意级别枪械许可证
```

- `IsGunsmithStart()`：`startType == NewGameData.StartType.GUNSMITH`。枪匠开局时游戏还会直接送 `RETIRED_GUNSMITH` 节点和一张 `permit_gun_1`（放在展示柜里）。
- `PermitHelper.IsNoGunPermit()` = I / II / III 三级都没有。所以取反就是"有任意一级"。注意 `IsGunPermitI()` 只匹配**精确 I 级**，不包含 II/III，别用它单独判。
- 底层数据是 `PlayerStore.Instance.ActivePermits`（`List<(string itemType, int level)>`，随存档）。许可证被撤销时 `OnPermitRevoked` 会同步移除，所以门槛会跟着回关——这是正确的：她不做没资质的生意。

### 两套内容

| | 门关（之前） | 门开（之后） |
|---|---|---|
| 她是什么 | 一个落魄的技术员，来卖一把坏枪 | 枪匠业务的派单人 + 掮客 |
| 出现频率 | 只来 2 次（剧情事件），之后沉寂 | 每周商贩 + 电话随叫 + 派单 |
| 对话内容 | S0 系列：卖枪、讲自己的事，**不谈活儿** | S3 派单 / S6 订阅 / S7 商贩 / S8 订货 |
| 电话 | 能打通，但她只说"还没到时候" | 订货菜单 |
| 睡前服务 | `unlocked = false`（平板上不出现） | `unlocked = true` |

### 门开的那一刻

不是静默切换。第一次满足条件后的下一次她出现，播一段"认人"的对话（S2b）：她看见你手里的许可证/听说你是枪匠出身，态度从"卖枪的散工"变成"可以谈生意的人"。这段播完，业务线才真正开启（用一个持久标记记住"已播过"，否则会重复播）。

### 她给玩家什么（对照原作剧情角色的做法）

原版有名字的剧情角色都是"给东西"的，模式很固定——`SetEndAction` 里往柜台上放物品：

| 原作角色 | 给的奖励 |
|---|---|
| 导师·目视检查 `mentor_visual_inspection` | `mentorNoteVisualInspection`（笔记）+ `cigarette_guide` / `cigarette_color` + `magnifier` |
| 导师·展示柜 `mentor_display_case` | `sign_food` / `sign_household` / `sign_water` / `sign_material`（招牌，摆展示柜招客） |
| 导师·许可 `mentor_permit` | 许可证 |
| 导师·霰弹枪 `mentor_shotgun` | 一把霰弹枪 |
| 鉴定委员会 `appraisalBoardIntro` | `hand_guide` + `magnifier` + `cert1`（初级证书） |
| 发明家 `inventorIntro` | 一座熔炉 `CreateFurnace()` |
| 发明家·模块 `inventorModuleIntro` | 三个基础模块 |
| 食品商 `food_scav_story` | 成箱的货 |

**注意**：导师给的 `hand_guide` / `magnifier` 是**鉴定用**的，而原版鉴定只有三类——仿生手 `hand`、肋排堡 `ribwich`、等离子燃料 `plasma_fuel`（`AppraisalItemRegistry.CreateVanilla()`）。**原版没有枪械鉴定**，所以不能照搬"鉴定笔记"这个奖励。

芙蕾雅按"枪匠"主题给，全部是原版现成物品：

| 时机 | 给什么 | 理由 |
|---|---|---|
| P0b（门关期第二次见面） | `gun_part` × 2 + `match_barrel` × 1 | 她手上的余料。玩家当场拿到改枪的料，是这条线的起点 |
| P1（开门） | 名片 + `printer_chip_silencer`（她的图纸） | "你要是会用打印机，能省一半钱"——把玩家推向 3D 打印这条既有系统 |
| P2 交付合格 | 现金（走原版 `GunOrderData.baseReward`） | 不自己定价 |
| P6 每周商贩 | 高级枪 / 公司药 / 自制模块 | 见 2.3 |

> 扩展点（**不在本轮范围**）：`AppraisalItemRegistry.Register(AppraisalItemType)` 是公开的，字段全是委托（`createRandom` / `isType` / `getCorrectValue` / `guideItemId`）。将来如果想做"收枪估值鉴定"，这里是唯一的正规入口——但那要自带随机生成器 + 估值算法 + 指南物品，是一套独立玩法。

### 为什么门槛这样设是合理的

- 枪匠开局自带许可证 → 玩家一开局就能做生意，不用等
- 学徒/农夫等开局 → 得先搞到许可证（原版途径：`StoreShutterButton` 那条发放流程里有 `permit_gun_1/2/3`，以及 `PermitHelper.GrantedFromPermit`），这本身就是一个中期目标
- 门关期间她只有 2 次出场，不会变成"又一个上门推销的自制枪枪匠"，避开和原版 `lower_level_gunsmith` 的角色重叠



### 2.1 每周枪匠订单 —— 复用 `GunOrderData`，不造新界面

原版已有完整订单模型：

```
GunOrderData
  tier                 1/2/3（对应基础/中/高档枪）
  mandatoryRequirements  List<GunOrderRequirement>  必须满足
  bonusRequirements      List<GunOrderRequirement>  加分项
  baseReward / dialogText / isBestOrder / isServiceOrder
GunOrderRequirement.IsMet(item)   按 item 的 tag 比较数值（isCaliber 走口径、GUN_SUPPRESSED_TAG 走消音旗标）
GunOrderData.IsAccepted()         取"正在谈判的枪"或后仓里的枪，逐条校验 mandatory
工厂：CreateBasicOrder(Suppressed/Big/Firepower/Stylish/General/Handling)、CreateMid*、CreateHigh*(Reliability/Style/...)、CreateBestOrder(tier,caliber)、CreateServiceOrder(tier)
```

服务单（`isServiceOrder`）尤其贴合"枪匠"：客户自带一支破枪（按 tier 从 `SERVICE_GUNS` 抽：手枪/打印枪→重手枪/glock→SMG/霰弹），要求你把某些属性抬上去，按装上去的改件算钱。

**芙蕾雅的差异化 = 她来派单，而不是让玩家撞运气等客户上门。**

实现路径（零新 UI）：

1. 每周一（`OnGoingSleepLate` 或 `OnWakingUpLate` 判定 `dayCounter % 7`）生成 N 个 `GunOrderData`，存进模组侧的状态里。
2. 玩家能看到订单：**做成纸条物品**（`PreBuiltItemHelper.CreatePaperWithText`，游戏里鉴定单就是这么做的）塞进后仓，纸条上写清需求。
3. 交付：芙蕾雅派一个"取货人"客户来店里，这个客户的 `storeClient.gunOrderData = 那张单`，玩家把枪递过去，走原版谈判界面 `Mode.GunOrder` 结算。
   - 复用 `StoreClientListGun.CreateMercGunBuyer(order)` / `CreateLLGunBuyer` / `CreateULBuyer`
   - 玩家不交枪，人就走，第二天重来（或算违约）

**风险**：纸条物品玩家可能不看。备选：订单信息直接印在客户的第一句台词里（原版 `dialogText` 就是这么用的），纸条只做留存。

### 2.2 每晚付费 → 次日雇佣兵（睡前平板勾选）

原版睡前平板不是硬编码的，它就是一个**通用服务列表**：

```csharp
// EndOfDayUIManager.InitUI()：遍历 storeService，unlocked 就建一行
foreach (StoreService item in PlayerStore.Instance.storeService)
    if (!(!item.unlocked | flag)) BuildServiceRow(item);

// BuildServiceRow()：复选框 + 名字 + 价格 + 可选 ⓘ 提示
var cb = TabletUI.Checkbox(frame, rect, 4f, 4f, storeService.isUsing, on => OnToggled(storeService, on));
name.text = storeService.displayName;
cost.text = TabletUI.Credits(storeService.cost);
// OnToggled → storeService.isUsing = on; RefreshUI() 重新累加合计
```

而且 `PlayerStore.EndNight()` 里的扣费也是通用的：

```csharp
FireOnGoingSleepEarly();
foreach (StoreService item in storeService)
    if (item.unlocked && item.isUsing) {
        playerCash -= item.cost;                  // ← 自动扣，我不用写
        RunStats.OnServicePaid(item.id, item.cost);
        item.currentCooldown = item.totalCooldown;
    }
FireOnHandlingNightlyServicesEarly();             // ← 我在这里派佣兵（钱已扣）
HandleOtherServices(); HandleBuyerReferal(); ...
```

**所以这条玩法几乎不用写 UI，也不用写扣费。** 只要往 `storeService` 里加一条：

```csharp
// 官方做法见 StoreService.HealIntroducedAfterLoad()：缺哪个就 Add 哪个
PlayerStore.Instance.storeService.Add(new StoreService {
    id = "FREYA_REFERRAL",
    displayName = ModHelper.GetLocalized("freya_cornell", "service_freya_referral"),
    cost = 30,
    unlocked = true,
    isUsing = false,
    tooltip = "",              // tooltip 是本地化 key，原版查不到会显示 key 本身 → 留空最安全
    totalCooldown = 0,
});
```

然后在 `ModHook.OnHandlingNightlyServicesEarly` 里：

```csharp
var svc = StoreService.FindServiceByID("FREYA_REFERRAL");
if (svc != null && svc.unlocked && svc.isUsing)
    PlayerStore.Instance.QueueFuturClient("mercenaryBuyer", 1);   // 次日来一名佣兵买家
```

**时序已经核对过**：`OnHandlingNightlyServicesEarly` 在扣费之后、其余服务结算之前触发，此时 `isUsing` 仍为 true、钱已经扣完。挂在 `OnGoingSleepEarly` 就太早（钱还没扣）。

**两个行为细节**：
- 余额不够时，原版 `RefreshUI()` 会 `endDayButton.SetInteractable(false)`，玩家必须取消勾选才能睡觉——这个"钱不够不让睡"的交互原版已经做好了，不用我们处理。
- `isUsing` 是 `[ES3Serializable]`，随存档走，**原版不每天重置**（水电保险都是订阅制）。玩家自己在平板取消勾选即可，忘记取消就继续扣——这与原版其它服务行为一致，不额外处理。


### 2.3 每周商贩（芙蕾雅本人）

每周固定一天来店（建议 `dayCounter % 7 == 5`，错开原版供应商的 `%7==0`，知识库 05 第 9 节的配方）。

带的货：

| 类别 | 内容 | 实现 |
|---|---|---|
| 高级枪械 | tier 3 武器（`smg` / `shotgun` / 高成色 `revolver`） | `PreBuiltItemHelper` 或 `DirectoryMaster.Item(id)` + 设成色 |
| 公司渠道货 | 高级药品、奢侈品（护肤精华液那种「永恒」系列） | 原版高档物品 id |
| **自制模块** | 属性比常规高 30~50%、价格更高、负面更低 | 新物品，基于原版 module |
| 她的名片 | 打开电话订货的钥匙 | 仿 `item_joe_card_name` |

**自制模块是本次唯一需要新造物品系统的部分，但代价比预想低。** 原版模块的构造只有一行：

```csharp
// ModuleHelper.InitModuleItem(item, moduleType, perf%, eff%, quality%, isShipModule, extraDisplay, tier)
ModuleHelper.InitModuleItem(gameItem, "MODULE_TYPE_UNIVERSAL", 16);          // system_module_performance，unitValue 70
ModuleHelper.InitModuleItem(gameItem, "MODULE_TYPE_UNIVERSAL", 36, -44);     // overclock：+36 / -44，unitValue 100
ModuleHelper.InitModuleItem(gameItem, "MODULE_TYPE_UNIVERSAL", -8, -15, 25); // fineness，unitValue 100
```

所以「她做的模块」就是三个数：性能 24 / 效率 24 / 品质 12（常规单件是 16 / 16 / 8，正好高 50%），三项都不带负数，`unitValue` 抬到 200~280。既满足"比常规好 30~50%、负面更低、价格更高"，又不需要碰任何新系统。

### 2.4 电话订货（走原版电话，并适配 phonebook_page）

原版电话的数据源是 `PlayerStore.Instance.PhoneClientDict`（`Dictionary<long, StorePhoneClient>`，字段全 `[ES3Serializable]`，随存档走）。原版固定占用的号码：`8376`（野生客户）、`8815`（红魔鬼酿）、`56371`（采矿）、`4615`（药商）、`3319`（化学家）、`51189`（革命商人）。芙蕾雅取 **7712**。

接入要动四处：

| 步骤 | 动作 | 说明 |
|---|---|---|
| ① 注册联系人 | `PhoneClientDict[7712] = new StorePhoneClient { locID = "name_freya_cornell", dialogFuncId = "Freya", phoneState = Regular, dialedBefore = true, cooldownDuration = 3 }` | `ShownInPhoneBook()` 要求 `Cooldown`/`Regular` **且** `dialedBefore`，所以两个都要给 |
| ② 注册对话 | `PhoneClientList.DialogFuncs["Freya"] = c => FreyaDialogue(c)` | 字典是 `public static`，只 Add 不覆盖 |
| ③ 名字显示 | 后置补丁 `StorePhoneClient.GetLocalizedDisplayName`，仅当 `locID == "name_freya_cornell"` 时改 `__result` | 原版走 `LocHelper.GetLocalizedClientName(locID)` → Unity StringTable，模组写不进去 |
| ④ 订货动作 | 对话里 `AddChoice(...)` → 扣钱 → `PlayerStore.QueueFuturClient("freya_courier", 1)` | 完全照抄 `PhoneDialogList.PharmaRegular()` 的写法 |

`QueueFuturClient(id, day)` 是原版"隔天送货"的标准手段（药商/化学家/采矿三个电话都这么用），内部进 `futurStoreClientIdQueue`，每天 `HandleFutureClientQueue()` 递减，归零就生成客户。`day` 在天数上从 0 起算，`MORNING` 状态会自动 +1。

**"每晚付费 → 次日佣兵"也用同一条队列**：`QueueFuturClient("mercenaryBuyer", 1)`，`mercenaryBuyer` 是原版 `CreateMercBuyer()` 的 identifier，现成可用，不需要新造客户类型。

#### 为什么这样写能同时适配 phonebook_page（已核对它的清理逻辑）

它接管了通讯录 UI（5600 行，补丁 `PhoneUIManager.PressKeypad / WillAnswerCall / HandleCall`、`DialoguePhoneUIManager.*`），但**读的是同一个 `PhoneClientDict`**，所以数据层天然共享。真正需要防的是它的 `CleanupDeadNumbers()`：

```
foreach (kv in PhoneClientDict) {
    if (BaseVanillaNumbers().Contains(key)) continue;              // 原版号
    if (PhoneClientList.DialogFuncs.ContainsKey(dialogFuncId)) continue;   // ★ 我们命中这条
    ... 归属模组是否还装着 ...
    if (!NameUnresolved(value)) continue;                          // 名字能解析
    否则 → PhoneClientDict.Remove(key)                             // 判定失效
}
```

第二条就是我们的安全绳：**只要 `dialogFuncId` 注册进了 `DialogFuncs`，它就不会删我们的号码**。而注册 `DialogFuncs` 本来就是走原版电话的必经步骤——所以"走原版电话"和"适配通讯录"是同一件事，不需要为它额外做什么。

它在显示层还会做归属识别（用补丁方法的命名空间指纹猜是哪个模组加的号码）。猜不中最多把它标成"未知来源"，不影响通话；这一点 `[待验]`。

#### 玩家怎么打到她

`PhoneUIManager.PressKeypad(int)` 逐位累加 `currentNumber = currentNumber * 10 + num`，上限 9 位（`7712` 安全），按拨号键走 `HandleCall(currentNumber)`：

- 号码存在且 `phoneState == NotResponding` → 不接
- 号码存在且 `phoneState == None` → 不接
- 她本人正在店里（`IsPhoneClientAtStore`）→ 不接
- 否则 → `GetCallDialog()` → `DialogFuncs["Freya"](client)` 生成对话

所以号码要让玩家知道——名片上印，或者她第一次来时自己报。台词 S8 本来就写的"报编号"，直接对上。

## 3. 角色设定 v1

| 项 | 内容 |
|---|---|
| 姓名 | 芙蕾雅·柯涅尔（Freya Cornell） |
| 站内称呼 | 熟人叫她「柯涅尔」，下层区的散工背地里叫「铳医」——能救枪的医生 |
| 年龄 / 体型 | 31 岁 / 偏高偏瘦，肩线很直，站着像在等检 |
| 出身 | 上层区军械制造线的**质检主管**。她的签字决定一批枪能不能出厂 |
| 现状 | 被一场膛炸事故推出来顶罪，执照没吊销但被降级，人掉到下层区。现在开着半间改装台，明面接改装维修，暗里做掮客 |
| 核心资产 | 一枚**军用级视觉改造体**（不是眼球替换，是挂在右眼外的单片式辅具）。能读膛压、看金属疲劳、算弹道。是她吃饭的本钱，也是那场事故唯一的实物证据 |
| 性格 | 说话短，先给结论再给理由，不寒暄。对所有东西都先看成色再谈价。对"能救的枪"有职业性的耐心，对救不回来的东西一句多余话都没有 |
| 弱点 | 不擅长求人。真需要帮忙的时候会用"这是生意"来包装 |
| 动机 | 攒够钱把事故的原始质检记录从公司档案里买出来。她需要的不只是钱，是一条能进档案室的渠道 |

**她和玩家的关系**：不是朋友，是上下游。玩家是她的下游工位（组枪）和零售口（卖枪），她抽成。关系推进靠"她开始把不好出手的活儿交给你"，而不是靠好感度数字。

**台词风格基准**（对照原版"你好，我有一些武器。"）：

> 「这支「巢火」的膛线还剩三成。修，四十。不修，我按零件收。」

不要写成：「她的目光在枪身上停留了片刻，仿佛在评估一段被遗忘的往事。」

## 4. 分阶段

| 阶段 | 范围 | 验收 |
|---|---|---|
| v1 骨架 | 她能作为客户出现；专属对话；卖 2~3 件专属物品（名片 + 1 个自制模块 + 1 支高级枪）；电话订货只做"给配件" | 新档第 3 天能遇到她；交易能完成；退出游戏再进，她的状态不丢 |
| v2 订单 | 每周派单（纸条 + 取货人客户）；交付校验走原版 `Mode.GunOrder` | 连续两周各拿到一单；按单做好能收钱；做错不能收钱 |
| v3 订阅 | 每晚扣费 → 次日派 1~2 名买家；档位与 `T3_SPAWN_DAY` 门槛 | 订阅 7 天，每天有买家；余额不足自动停订 |
| v4 剧情 | 三阶段递进 + 一次选择（帮她 / 换赏金 / 黑吃黑） | 三条分支各走一遍，存档无残留 |

## 5. 待确认的技术风险

1. `[待验]` 纸条物品（Paper）能否承载多行订单需求且玩家能读——鉴定单是这么做的，但那是单次结算单。
2. `[待验]` 自制模块的数值能不能真的做到"比常规高 30~50% 且负面更低"——`ModuleDirectory` 里模块的词条是随机滚的，要确认是否有稳定的构造入口。
3. `[待验]` 电话系统能否被模组安全接管——`phonebook_page` 是补丁式接法，我们要确认自己不会和它抢同一个补丁点。
4. `[待验]` 订阅扣费跨天存活的存储位置——倾向 `PlayerStore.itemDisplayNameCache`（public 字典，随 ES3 存），但要先验证读写时序。
