# 芙蕾雅 · 完整人物线（v0.4）

> 依据：BWIKI「人物剧情」页（2026-11-19 版）+ 反编译 `StoreClientListStory.cs` / `SerpicoStoryline.cs` / `StoreClient.cs`
> 校对记录见 `WIKI-CROSSCHECK.md`。本轮补的是那份记录里点出的四个缺口。

## 一、从 wiki 归纳的原作规律（照抄这些，不发明）

1. **一次出场 = 一个交易动作 + 一组对白**，不重叠。
2. **每个节点至少三套台词**：开场 / 成交时 / 交易结束。反编译对应
   `mainDialogue` / `acceptDealDialogue` / `allDoneDialogue`（`StoreClient` 三个 public 字段）。
3. **口头禅**：乔治奥全程第三人称自称。
4. **必须有"白送"节点**建立好感（乔治奥第 3 天还废料、第 27 天送液体好运）。
5. **长线靠一个悬念，悬念必须有明确回报**（乔治奥借钱 → 4 倍归还）。
6. 台词极短、直给。玩家插话用 `"PLAYER"` 作 title。

## 二、芙蕾雅的口头禅（本轮定稿）

- 开口第一句永远是**判定**，不是招呼：「这支不行。」「头一单，没砸。」
- 从不称呼玩家名字，一律叫**「老板」**。
- 报到、报价、报结论都只说数字或一句话，不解释动机。

## 三、八个节拍

`step` 单调递增，存在 `__freya_state__` 的 `story_step` / `stepday` 里。

| step | 客户 id | 条件 | 动作 | 台词要点 |
|---|---|---|---|---|
| 0→1 | `freya_story` | 第 3 天起，**门关** | 卖一支烂「巢火」+ 好配件 | 「这支不行。」/ 成交「配件别拆，值钱。」/ 结束「不要也行。」 |
| 1→2 | `freya_scrap` | 上一步 +4 天 | **白送**余料 `gun_part`×2 + `match_barrel`×1 | 「这些是余料。」「不要钱。」 |
| 2→3 | `freya_gate_intro` | **门开** | 名片（手写纸条，号码 7712）+ 图纸 `printer_chip_silencer` | 「证拿到了。」「那就能谈生意了，老板。」 |
| 3→4 | `freya_firstjob` | 玩家交过一单（`order_done`） | **白送** `internal_springs_improved` | 「头一单，没砸。」「我不抽头一单。」 |
| 4→5 | `freya_favor` | 上一步 +7 天 | 借不借钱（一次选择） | 「有件事。」「不是活儿。」「档案室，我进不去。」 |
| 5→6 | `freya_record` / `freya_record_no` | 上一步 +7 天 | A 还钱（本金×2）+ 质检记录纸条 / B 给配件 | A「签名不是我。」B「不怪你。」 |
| 6→7 | `freya_epilogue` | 上一步 +7 天 | 送她自己做的「均衡模组」 | 「以后正常做生意，老板。」 |
| 7 | — | 完 | — | 只剩每周货场 / 派单 / 电话 / 睡前服务 |

### 门关期 / 门开期的分界

- 门关（`!gateOpen`）：只有 step 0→2 两个节拍，即"她自己的剧情角色线"。符合用户设定。
- 门开（`gateOpen`）：step 2 起转入生意线。
- **枪匠开局直接跳过 B1/B2**（她一上来就知道你是同行），step 直接置 2，B3 用另一套开场
  （「你是枪匠出身。」「那就不用废话了，老板。」）。

### 分叉

B5 是唯一的菱形节点：

- 「借。」→ `arc_helped`，扣 `max(50, 现金/4)`，B6 走 `freya_record`
- 「不借。」→ `arc_refused`，B6 走 `freya_record_no`

两条分支都往下走，关系不倒退（对应 `WIKI-CROSSCHECK.md` 3.2 的原则）。

## 四、实现要点（踩过的坑）

1. `AddBasicDialog()` 会用原版随机台词**覆盖** `acceptDealDialogue` / `allDoneDialogue`，
   而且给 `allDoneDialogue` 挂的 `DismissCurrentClient` 也会一起被覆盖。
   → 顺序必须是：`mainDialogue` → `AddBasicDialog()` → 覆盖两个字段（自己补 dismiss）→ `CompleteClientCreation()`。
2. `CompleteClientCreation()` 才把 `OnDealAccepted` 挂到 `acceptDealDialogue.startAction`，
   所以 `acceptDealDialogue` 必须在它**之前**设好。
3. `endAction` 是**行文本显示完**才触发（`DialogUIManager.OnCurrentTextDisplayed` 里 `WaitAndDo(endActionDelay)`），
   不是"玩家点下一句"时触发。要保证一定执行，副作用仍走 `OnDismiss`。
4. `DialogUIManager.EndConversation()` 只收气泡，**不打发客户**。纯对话客户
   （`ClientIntent.DIALOGUE`）必须自己给一个选项调 `CurrentClientLeave()`，否则客户杵在店里。
5. `PlayerStore.AddDirectSellingItemToTable(item, isOwend: true)` 才是"白送"，走
   `TryAcceptAllOrDestroy`，柜台满会静默销毁 —— 送礼也要先确认柜台有位，否则用溢出链。
6. 剧情日不叠商业客户：`FreyaStory.HandleDay` 返回 true 时，当天的每周货场 / 派单顺延。
7. 一天只演一拍：钩子挂在客户生成上，开关卷帘门都会触发，必须靠 `lastbeat=<day>` 挡。
8. `FreyaState` 不要做进程内缓存：外部改档（探针 / 读档 / 别的模组）会让缓存变成
   幻影状态，代价是整类难查的时序 bug。

## 五、实机验证结果

八拍全部逐条走通，证据见 `ACCEPTANCE-v0.2.md` 的「阶段 7」。
关键数值：借 50 → 还 100（现金 130→80→180）；剧情日顺延商业客户；老存档迁移到 step=3。
