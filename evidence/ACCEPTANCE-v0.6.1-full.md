# 芙蕾雅·柯涅尔 v0.6.1 · 全量验收报告

日期：2026-11-24　测试环境：Slot 1 测试档（第 12 天基线），未触碰玩家主档 `save_0.es3`
结论：**22 组 119 项断言全部通过（0 失败）**；期间修掉 2 个真实缺陷；与 21 个创意工坊模组无实质冲突。

---

## 一、测试覆盖

| 组 | 覆盖内容 | 断言数 |
|---|---|---|
| S01 | 卷帘门开/关状态机 + 门帘视觉一致性 + 反复开关 3 轮 | 3 |
| S02 | 第 3 天前教学保护期：不排剧情、服务锁定 | 2 |
| S03 | **B1** 初见：排期、立绘、四句台词、柜台上货、打发清理 | 7 |
| S04 | **B2** 义眼余料：选项、`match_barrel`、`gun_part`×2 | 6 |
| S05 | **B3a** 熟人分支：`met_pre_gate`、首句、名片+芯片、解锁电话与睡前服务 | 7 |
| S06 | **B3b** 新客分支 + **未点选项就拉闸关门的 OnDismiss 兜底** | 7 |
| S07 | **B4a** 已交单分支 | 4 |
| S08 | **B4b** 未交单兜底分支 | 4 |
| S09 | **B5** 承接托管：+150₵、`arc_helped`、调拨单 | 6 |
| S10 | **B6A** 守约清账（+250₵、门禁卡）→ **B7A** 孤品结局（真枪+芯片+模组+`b7`） | 11 |
| S11 | **B5** 拒绝 → **B6B** 独力解决 → **B7B** 商业合作（无真枪） | 15 |
| S12 | 电话 7712 四类分支：冻结期 / 4 选项 / 排产冷却 / 重复挂单拦截 | 7 |
| S13 | 外勤派送员三种货品：配件包 / 原厂底枪 / 复刻芯片，签收后清标记 | 7 |
| S14 | 每周三高级货场：排期、首句、一次上货 ≥3 件 | 3 |
| S15 | 每周五定制派单：排期、开场、`CreateDeliveryFollowUp` 返回 null | 3 |
| S16 | 睡前引荐：服务解锁、勾选、夜间 hook 排 1~2 名雇佣兵 | 4 |
| S17 | 霰弹枪规则：她在场拿不起来、强开被拦、派送员不受影响 | 5 |
| S18 | 物品与展示：5 件自定义物品、单价、展示柜 +120/+45、防务买手预测、6 类配件、形状、12 客户蓝图 | 10 |
| S19 | 稳定性：6 轮开关门、3 次召请、柜台无残留 | 3 |
| S20 | 老存档迁移：无 `story_step` 的旧状态 | 3 |
| S21 | 全程 `[Freya]` 日志零 ERROR | 1 |
| S22 | **3D 打印机真实排产**：芯片识别 → 材料校验 → 开始 → 推进 → 完成 → 产物入包 | 1 |

### S22 详情（补充实测）

用真实的原版 3D 打印机链路跑通，不是只看数据：

```
chip=3D打印机芯片（"裁决"制式左轮） progressItem=True useAdditional=True
printer spawned into inventory
machine=3D打印机 state=STATE_READY
provided=7 items
hasRequiredAdditionalItems=True canStart=True
started state=STATE_WORKING
progress=72/60 ticks=3 finished=True
machine state after finish=STATE_READY
outputs=freya_verdict_replica
outNames=["裁决"制式左轮]
```

- 芯片被原版识别为「可打印进度物品」，且材料需求（枪械零件×4 / 金属锭×2 / 通用电子元件×1）正确登记
- 排产可开始、可推进、可完成，机器状态机 `READY → WORKING → READY` 走全
- 产物 `freya_verdict_replica` 正常生成并进入玩家背包，贴图显示正常
- 材料被正确消耗（`gun_part` / `metal_ingot` / `common_electronic` 均归零）
- 截图：`shots/printer-printed-replica.png`

---

## 二、本轮修掉的 2 个真实缺陷

### 1) 选项按钮显示成她的台词（玩家可见）

`FreyaStory.AddChoiceRoute()` 里回复节点的循环少走一步：`i == 0` 时 `tail` 还指向选项节点本身，
于是 `SetText(Name, replies[0])` 把**选项按钮的文本覆盖成了她的回复**。

后果：B2 / B5（两个分支）/ B6A 四个拍的选项按钮上显示的是"不用客气，先把店里的周转跑顺吧。"
这类台词，玩家根本看不出在选什么，也不知道点了会发生什么。

修复：每次先 `NextDialogue()` 再造回复节点，选项节点保持干净的 `[收下零件]` / `[承接离线托管]` 标签。
真机验证：修复前 `choices = ["不用客气，先把店里的周转跑顺吧。"]`；修复后 `choices = ["[收下零件]"]`。

### 2) 左轮配件白名单可能漏掉复刻品

`FreyaWeapons.GunModHelperAllowOnlyWeaponPatch` 用"数组里已有 `freya_verdict` 就整体早退"做幂等判断。
如果别的模组或原版数据只把真品加进了白名单，`freya_verdict_replica` 就永远补不进去，
复刻品将装不上任何配件。

修复：逐 id 判断，缺哪个补哪个。

---

## 三、与其他模组的冲突面

游戏当前启用 **21 个创意工坊模组 + 2 个本地模组**。扫描方式：反编译源码里的 Harmony 目标 + DLL 字符串堆比对。

### Harmony 目标重叠

- 我们 patch 30 个方法，其中 **25 个是 `GunModDirectory` / `GunHelper` / `GunModHelper` / `ShowcaseHelper`**，
  这四个类在**所有其他模组里都没有被 patch**（类名都不出现）。
- 唯一真实重叠：`StoreUIManager.Shoot`。
  对方是 `AugGunHighlight`（创意工坊 3841410158），它的 `ShotPatch` 是 **Postfix** 只做 `AugGunHighlight.Refresh()`，
  而且它另有 `StoreUIManager.Update` 的每帧刷新。我们用 Prefix 拦下开火时，它的高亮仍由每帧逻辑维护，
  **功能不丢、游戏不报错**。

### 全局标识符

| 类别 | 我们的值 | 撞名 |
|---|---|---|
| 物品 id | `freya_verdict` / `freya_verdict_replica` / `freya_chip_verdict_replica` / `freya_business_card` / `freya_zeus_briefing` | 无 |
| 客户 id | 12 个 `freya_*` | 无 |
| 服务 id | `FREYA_MERC_REFERRAL` | 无 |
| 存档 key | `__freya_state__` | 无 |
| 电话号 | 7712 | 无 |
| 立绘 key | `freya_cornell_portrait` / `freya_portrait` | 无 |

反向检查：`FreyaCornell.dll` 里不含任何其他模组的 id，**没有跨模组依赖**。

### 冷启动日志

```
[ModLoader] Loading: FreyaCornell.dll
[ModLoader]   Harmony: 30 method(s) patched
[Freya] Init v0.6.1 (freya_cornell)
[Freya] clients registered: 12 个客户
[Freya] hooks bound: OnGameLoadedNormal, OnNewGameStarted, OnGenerateCustomerNormal, OnHandlingNightlyServicesEarly
[ModLoader] audit: freya_cornell v0.6.1 ... running=True trust=DeveloperMode caps=none
[Freya] gate(save loaded) ... | characters=1 [freya]
```

- 无 `NullReferenceException` / `MissingMethodException` / `TypeLoadException` / `HarmonyException`（全局 0 条）
- 无 `[Freya]` ERROR
- 权限 `caps=none`（声明最小权限）

---

## 四、扩展性改造（本次已完成 A 层）

新增 `FreyaCharacter.cs`：**角色参数中心 + 注册表**。

收进去的参数：Id / DisplayName / ShortName / LocId / 立绘 key / 贴图 key /
电话号 / 冷却天数 / 服务 id·名·成本 / tooltip key / 名片正文 / 客户 id 白名单 / 周日程槽位。

各业务文件用 `internal const X = FreyaCharacterDef.X;` 转发，
**代码签名、行为、存档字节全部未变**（改造后重跑 119 项仍 0 失败）。

顺带修掉两处"双份真相"：
- 名片正文里的专线号改为由 `PhoneNumber` 拼接（改号不会漏改那张纸）
- 睡前服务 tooltip 的成本与短名改为由参数拼接（不会再出现"文案写 30、实际扣别的"）

启动日志新增 `characters=N [id...]`，一眼看出注册了几个角色。

详细的多角色扩展步骤见 **EXTENDING.md**。

---

## 五、未覆盖 / 剩余风险

| 项 | 说明 |
|---|---|
| 武器实弹射击 | 验证了配件可装、形状扩展、拆解返回零件数，**没有在靶场实际开一枪** |
| 复刻品的配件扩展 | 复刻品握把槽（4×3）已验证，但没有把复刻品实际装配件后再拆解一轮 |
| 多角色共存 | 目前只有一个角色，`characters=2` 的共存场景无法实测 |
| 极端老存档 | 只测了"缺 `story_step`"一种迁移形态，没有更早版本（`state_v04` 以前）的档 |
| 21 个工坊模组同时联动的长时稳定性 | 做了 6 轮开关门 + 3 次召请，但没有连续跑几十天的长时间挂机 |

---

## 五·补、文案重写版落地记录（用户逐条改写）

用户基于 `TEXTS-FULL.docx` 逐条改写了文案，共 **129 条**（总 149 条中 20 条保持原样）。
已全部替换进源码 / PaperUI JSON / manifest，并通过真机回归。

| 项 | 结果 |
|---|---|
| 解析重写版 | 149 条，改动 129 条 |
| 自动替换成功 | 124 条（按"原文"字面量定位，行号漂移不影响） |
| 需人工补处理 | 5 条（详见下） |
| 编译 | 通过 |
| 静态审计 | 19 源文件 / 30 补丁 / 贴图 / 部署洁净度 —— **全绿** |
| 真机全量回归 | **119 项 0 失败** |

### 5 条特殊情况的处理

| 编号 | 原因 | 处理 |
|---|---|---|
| 053 名片正文 | 已改成拼接常量（`DisplayName + 专线号 + 副标题`） | 改拼接的第三段 → `精密改枪 · 外勤委托` |
| 120 睡前服务 tooltip | 同上（成本与短名都是拼接的） | 改拼接模板 |
| 128 名片服务清单 | JSON 里是「两项一行 + 换行」结构，文档里被压成一行 | 按原结构还原换行后替换 |
| 141 / 143 调拨单表头 | 同上（多行文本） | 同上 |

### 术语口径调整（按用户本人的写法）

用户新文案里用了 **当铺 / 风头 / 瞧瞧 / 翻篇 / 跑腿** 这 5 个词。
这些原本在"禁用古风词"清单里，但既然是你本人写进台词的，就按你的口径来：
**已从 `pm_spec_scifi.json` 的 `forbidden_archaic_substrings` 中移除**，静态审计词表由 22 项降为 17 项。

其余仍然禁用的：顺脚 / 压柜 / 破铜烂铁 / 上秤 / 押趟远门 / 老家伙 / 收执 / 硬货 / 镇店货 /
资深军火买主 / 街面上 / 暗哨 / 递了话，以及几个旧武器名。

### 价格数字规则复核

新文案里有 3 条带货币数字，全部合规：
- 027、038 是**选项标签**（`[帮她藏几天（收下 150₵ 定金）]` 这类），规则本来就允许
- 120 是 **UI tooltip**，不走 NPC 台词规则

### 回归断言同步

文案一改，回归脚本里 17 处基于旧文案的断言（首句匹配、选项关键字）全部同步为新文案，
否则会误报。重跑后 119 项 0 失败，说明**新文案没有破坏任何触发逻辑**。

### 证据

- `shots/texts-b1-rewritten.png` —— B1 新文案「第一次来你这店，方便聊两句吗？」与 50% 批发折扣同框
- `_debug_archive/texts_changes.json` —— 129 条改动的完整对照（编号 / 定位 / 旧文 / 新文）
- `_debug_archive/apply_report.txt` —— 每条替换的处理结果
- `notes/TEXTS-FULL.md` / `.csv` —— 已按新文案重新生成

---

## 六、证据文件

| 文件 | 内容 |
|---|---|
| `_debug_archive/full_regression_v061.json` | 119 项断言逐条结果（含实际值） |
| `_debug_archive/full_regression.py` | 可重跑的验收脚本（22 组） |
| `_debug_archive/conflict_scan.txt` | 冲突扫描完整输出 |
| `_debug_archive/static_audit_v061.py` | 静态审计（19 源文件 / 30 补丁 / 贴图 / 部署洁净度） |
| `shots/zoom-verdict-on-counter.png` | 柜台上并排显示：报纸、3D 打印芯片、"裁决"定制左轮 |
| `shots/printer-printed-replica.png` | 3D 打印机排产完成后，产物"裁决制式左轮"进入背包 |
| `shots/fix-b2-choice-real.png` | B2 选项界面（标签修复后） |
| `shots/human-15-b1-bought-50off.png` | B1 初见 50% 批发折扣下单后 |
