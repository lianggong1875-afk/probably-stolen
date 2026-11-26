# 芙蕾雅模组 · 多角色扩展指南

> 面向"以后在同一个模组里再加几个角色，长成一个更大的模组"这个目标。
> 本文分三部分：**现在的架构**、**加一个新角色要做什么**、**哪些东西千万别动**。

---

## 一、现在的架构（19 个源文件）

| 文件 | 职责 | 多角色时要不要动 |
|---|---|---|
| `FreyaModCore.cs` | IMod 入口、ModHook 绑定、每日排期、热重载 | 动（排期槽位分配） |
| **`FreyaCharacter.cs`** | **角色参数中心 + 注册表**（新增） | **主要改这里** |
| `FreyaClients.cs` | 客户注册表、B1、统一身份装饰 | 加角色时追加客户 id |
| `FreyaStory.cs` | B2–B7 主线 | 每个角色各自一份 |
| `FreyaGateIntro.cs` | B3 开门建联 | 每个角色各自一份 |
| `FreyaPhone.cs` | 电话专线对话树 | 每个角色各自一份 |
| `FreyaCourier.cs` | 次日外勤送货 | **可共用**（把货品配置化即可） |
| `FreyaPremium.cs` | 每周三高级货场 | 每个角色可各一份 |
| `FreyaGunOrder.cs` | 每周五定制派单 | 可共用 |
| `FreyaNightly.cs` | 睡前终端引荐服务 | 每个角色一条服务 |
| `FreyaWeapons.cs` | 自定义武器/配件/展示柜预测 | 每个角色各自的藏品 |
| `FreyaModules.cs` | 自制模组系列 | 可共用 |
| `FreyaPortrait.cs` | 立绘注册与对齐 | **改成按角色注册** |
| `FreyaStock.cs` | 上货工具（防静默销毁） | **不用动，直接共用** |
| `FreyaState.cs` | 剧情状态存取（竖线分隔串） | **状态 key 要按角色隔离** |
| `FreyaBooks.cs` | PaperUI 书册注册 | 每个角色各自的文档 |
| `FreyaLocalization.cs` | UI 文案接管（3 个补丁） | 改成按 key 查表 |
| `FreyaShotgunGuard.cs` | 她在柜台时禁止霰弹枪 | 改成规则表 |

**已经做好的扩展性准备（本次改造）**

1. **角色参数集中**：名字、短名、locId、立绘 key、贴图 key、电话号、冷却天数、
   服务 id/名/成本、tooltip key、名片正文、客户 id 白名单、周日程槽位，
   全部收在 `FreyaCharacter.cs` 的 `FreyaCharacterDef` 里。
   各业务文件用 `internal const X = FreyaCharacterDef.X;` 转发，**代码签名与行为均未改变**。
2. **注册表 + 查询函数**：`FreyaCharacters.IsSelf / IsAttendant / IsOursPhone / IsOursService / Summary`。
   所有"按 id 找角色"的判定都走这里，以后加角色只改注册表。
3. **启动日志可见**：每次载入会在 `Player.log` 打出 `characters=N [id...]`，一眼看出注册了几个角色。
4. **名片正文改为拼接**：名字与专线号来自常量，改号不会漏改那张纸。

---

## 二、加一个新角色：5 步

### 第 1 步：在 `FreyaCharacter.cs` 里加一份 Def

复制 `FreyaCharacterDef` 的结构，起名 `XxxCharacterDef`，逐项填：

```
Id / ModId / DisplayName / ShortName / LocId / PhoneDialogFuncId
SpriteKey / TextureKey
PhoneNumber（7 位以内，先查撞号，见下）
PhoneCooldownDays
ServiceId / ServiceName / ServiceCost / TooltipKey
WeeklyPremiumDayMod / WeeklyOrderDayMod（7 个槽位，原版供应商占 %7==0）
CardBody
SelfClientIds[] / AttendantClientIds[]
```

然后把 `Id` 加进 `FreyaCharacters.AllIds`。

### 第 2 步：给新角色一套客户蓝图

在 `FreyaClients.Register()` 里追加该角色的客户 id 与工厂。
**注意**：`StoreClientListDict.storeClientDict` 是全局字典，**撞 id 会把别人的客户静默替换成你的工厂**（原版 `CreateStoreClient` 不做校验）。所以 id 一定要带角色前缀。

### 第 3 步：隔离状态键

`FreyaState` 现在把一切写在 `PlayerStore.itemDisplayNameCache["__freya_state__"]` 这一个格子里。
加角色时必须**每个角色一个 key**：

- 芙蕾雅继续用 `__freya_state__`（**保持原样，老存档零迁移**）
- 新角色用 `__<角色id>_state__`

> 这是性价比最高的选择：芙蕾雅是唯一有老存档的角色，其余角色都是新档，不需要迁移逻辑。
> 若坚持统一改成 `__char_<id>__`，就必须写一次性迁移并打版本戳，否则每天重跑会把剧情节点提前触发。

### 第 4 步：分配稀缺资源（必须查重）

| 资源 | 现在占用 | 加角色前必须做 |
|---|---|---|
| 电话号 | 7712 | 全局搜一遍，确保不与他人撞号；`FreyaCharacters.IsOursPhone` 里补一行 |
| 睡前服务 id | `FREYA_MERC_REFERRAL` | 同上，`IsOursService` 补一行 |
| 周日程槽位 | `%7==3`（货场）、`%7==5`（派单） | 7 个槽位剩 4 个；建议做个槽位分配器，注册时检测冲突 |
| 客户蓝图 id | 12 个 `freya_*` | 带角色前缀 |
| 物品 id | `freya_verdict` 等 5 个 | 带角色前缀 |
| PaperUI book id | `freya_cornell:business_card` 等 | 带角色前缀 |
| 立绘 sprite key | `freya_cornell_portrait` | 每个角色一个 key，且 `FreyaPortrait._registered` 要改成按 key 的集合 |
| 存档 key | `__freya_state__` | 见第 3 步 |

### 第 5 步：跑一遍验收

`_debug_archive/full_regression.py` 现成可用（22 组 119 项）。加角色后至少保证：
- 老角色的全部断言不退化
- 新角色自身的剧情拍能跑通
- `Player.log` 里 `characters=2`、无 ERROR、无异常

---

## 三、三条铁律（改代码时不要破）

1. **不要在 `Init()` 里二次 `PatchAll`**。
   原版 `ModLoader` 在 `Init` 之前已经 `harmony.PatchAll(assembly)` 打过了；
   再打一次会让所有补丁双份生效（曾经出现展示柜加成 +240 而不是 +120）。
   只有 `HotReloadActivate` 里可以补打，且要先 `UnpatchAll(HarmonyId)`。

2. **`FreyaState` 不要加进程内缓存**。
   状态串寄存在 `PlayerStore.itemDisplayNameCache`，外部（存档载入、调试面板）会直接改它，
   缓存会读脏数据。每次现读的代价可以忽略。

3. **读档恢复期不要建对象**。
   `SaveManager.IsDecoding` 为真时，`DirectoryMaster` 工厂可能还没就绪；
   `FreyaWeapons` 里两处守卫务必保留。

---

## 四、哪些东西**不要**参数化

改动前请先读这几处的注释，它们不是"硬编码没清理"，而是刻意留着的：

| 位置 | 为什么别动 |
|---|---|
| `FreyaWeapons.cs` 里 26 个 `GunModDirectory` 视觉补丁的像素偏移 | 绑的是"裁决"那张 4×3 L 形贴图的枪口轴线与握把轮廓，换枪必须逐像素重测；搬进配置只会丢掉"常量就在补丁旁"的可读性 |
| `FreyaPortrait` 的 `TargetCharacterHeight / PivotHeightRatio / PivotWidthRatio` | 这三个是从美化包 208 张立绘反推出来的**共享美术规范**，所有角色本就该一样高、站同一条线 |
| `FreyaStock.cs` 整体 | 纯工具、零角色耦合，是全模组最值得复用的资产，直接共用 |
| `FreyaClients.GoodModPools` 槽位分组 | 是照 `GunModDirectory` 实际代码逐条核对的槽位事实（`match_barrel` 走特殊槽而非枪口槽），抽象掉会让下次核对看不见原因 |
| 各角色自己的台词、物品数值、定金数额 | 内容不是架构，留在角色自己的文件里 |

---

## 五、留给以后的改造（按风险从低到高）

- **A 层（本次已做）**：角色参数集中 + 注册表。零行为变化。
- **B 层（加第二个角色时做）**：状态 key 按角色隔离。需要老存档兼容测试。
- **C 层（有两个以上角色、规则真的重复时再做）**：
  - `FreyaShotgunGuard` → 规则表（`按 id → 规则位掩码`）
  - 展示柜吸客规则 → 规则表（注意保持"真品优先于制式"的优先级语义）
  - 睡前服务 → 动作表
  - 电话对话 → 每个角色一个 dialogFuncId

> 不要提前抽象：现在这些规则都只有一个 case，提前做成表只会增加阅读成本。
