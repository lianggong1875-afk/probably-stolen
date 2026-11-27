# 《深空当铺：可能是群友》0.7.0｜唯一进度与交接

[工作区规则](../AGENTS.md) · [开发流程](../共享开发/开发流程与经验.md) · [模组清单](manifest.xml)

## 当前状态

- 工程身份 `freya_cornell`，运行入口 `DeepSpacePawn.dll`，清单无额外能力声明；活跃角色是芙蕾雅·柯涅尔、伞萝萝、塞壬。不要用旧名 `FreyaCornell.dll`，不要把奥兰多、银狼、电玩光盘或电玩开发桥工件放入活动目录。奥兰多原文件及过程稿见 [奥兰多档案](archive/Orlando/ORLANDO_PROFILE.md)，不是新角色接入任务。
- 迁移不改源码或游戏内容。[清理后重建的 DLL](build/migration-final/DeepSpacePawn.dll) 由 22 个源文件独立编译，SHA256 `5FAE5F9DBBA6EBEFF5D40B7C75F7E7044538A2D23A6237071E1FF5AFF3FC8EEB`，与 [已安装 DLL](<D:/steam/steamapps/common/Probably Stolen/Mods/DeepSpacePawn/DeepSpacePawn.dll>) 相同。只证明产物相同，不声称当前已加载或 v0.7.0 已验收。
- 写作资料在 `writing/`： [芙蕾雅角色底稿](writing/CHARACTER-BRIEF-FILLED.docx)、[塞壬角色底稿](writing/SIREN-BRIEF-FILLED.docx)、[文案原件](writing/TEXTS-FULL.docx)、[历史重写版](writing/TEXTS-FULL-重写版.docx) 和 [可检索文案](writing/TEXTS-FULL.md)。历史草稿和底稿不自动回写游戏。工程建模见 [芙蕾雅设计](docs/DESIGN-FREYA.md)、[剧情路线](docs/STORYLINE-FREYA.md)、[角色扩展](docs/EXTENDING.md)。

### 本轮改动（2026-11-27，跨模组兼容加固，尚未真机复验）

工坊蒸馏（55 个模组）后按证据做的改动，**只影响补丁顺序与立绘兜底，不改任何台词与玩法逻辑**：

| 项 | 改动 | 新 SHA-256 |
| --- | --- | --- |
| 开发版 `build\latest` | 7 个 Patch 类加 `[HarmonyPriority(Priority.Normal)]` + `[HarmonyAfter("mod.deepspace_arcade")]`；`SpriteDict.GetSprite` 增加 `HarmonyAfter(..., "Lune.ProbablyExtendFramework")` 与一个 `Priority.Low` 的兜底 Postfix | `ED10F188A377CD58A678B5BB5EFF97EBE058C3180C48826D1C1CB2ABB77E74B1` |
| 正式候选 `build\public` | 同上（`ModScanner` 复核 `Refused: False`、空能力；产物与开发版同哈希） | `ED10F188A377CD58A678B5BB5EFF97EBE058C3180C48826D1C1CB2ABB77E74B1` |

依据与踩坑见 `共享开发\模组制作经验库\07-踩坑台账.md`；立绘规格见 `08-立绘接入与PortraitStudio.md` §7。
**未做真机复验**（本轮只跑了编译 + 零能力扫描 + `appraisal` 142 / `texts` 28 离线测试全绿）。

## 继承经验与验证边界

- [入口](src/FreyaModCore.cs#L25-L94)先注册角色/资产，再挂来客、读档等生命周期；记得成对解绑，不重复执行 loader 已处理的 `PatchAll`。判断冷启和热更分别走哪条 [生命周期](src/FreyaModCore.cs#L101-L130)；报热重载成功也不能替代冷启动。
- [v0.6.1 历史基线](evidence/ACCEPTANCE-v0.6.1-full.md)是 22 组 / 119 条断言，不是 0.7.0 证据。[历史断言数据](evidence/v061/full_live_matrix_v061.json)、[回归补充](evidence/v061/full_regression_v061.json)、[人工游览记录](evidence/v061/human_tour_report.json)分层保存。选项回调要在推进前补齐目标节点；白名单只在该 ID 上幂等；原版打印机要看 `READY→WORKING→READY` 整条链，不用强制产出代验。
- 旧原版对照曾见 `DismissCurrentClient` 走 `OnDismiss`，不保证执行 `SetEndAction`，强制清场甚至可让原版 `scavGeneral` 空面板。保留此方法论：分自然离场/强制离场/纯展示探针，观察解绑、重复进入和延迟事件。不要以旧反编译替代实际宿主版本。电话条目要查实际注册表和可见 UI，不能从注册成功推断一定可拨、可下单。
- [历史 v0.2 验收](evidence/ACCEPTANCE-v0.2.md)与 `archive/recovery/` 仅用于追溯。历史稿或调试 `.txt` 可能含旧绝对路径和危险操作；不运行，不用其授权替代当前约定。

## 本次交接

- **本次目标**：将群友项目从旧混放目录迁成独立工程，保留角色、素材、历史验收和可编辑文案。
- **完成了什么**：复制并校验活动输入与归档；按角色和模组归属拆分旧调试资料；单独重建 `DeepSpacePawn.dll`，本地哈希与已装副本相同。没有启动、部署或碰存档。
- **遗留什么**：迁移不包含 v0.7.0 游戏实测；旧基线不覆盖伞萝萝、塞壬全部当前行为，也没有这次的人工验收。
- **下一步从哪继续**：有群友需求时先确认具体角色或流程，从 [入口](src/FreyaModCore.cs#L25-L94)读到实际注册/API，再复验该子流程。若约真机，先重新发现桥接与加载身份，并按隔离 Slot 1 规则取证；不要因电玩待验就改群友。

## 按蒸馏规范重构收口（2026-11-26）

依据 `probably-stolen-moddev` 技能与工作区编程硬规范完成全项目重构与清理：

1. **新增统一宿主守卫 `src/DspHost.cs`**：集中提供 `Store`（先判 `PlayerStore.HasInstance`）、`IsStoreReady`、`Day()`、`DismissCurrentClient()` 与散客到访记录读写，消除 14 个文件对 `PlayerStore.Instance` 的裸调及 5 份重复 `SafeDay()`；
2. **拆分巨型文件与补丁**：将 `FreyaWeapons.cs`（1087 行）自然拆分为纯逻辑 `src/FreyaWeapons.cs`（469 行）与独立补丁集 `src/FreyaWeaponsPatches.cs`（626 行）；
3. **修复 Portrait Studio 差分归属**：新增 `src/DspPortraitDeclaration.cs`（零调用、`ldstr + stfld StoreClient::spriteName` 声明芙蕾雅、伞萝萝 4 态与塞壬 4 态共 9 个立绘 key，已用 `ilspycmd` 核验 IL 未被优化，零能力且不交出写图权）；
4. **静默异常清零 + 上货防空判**：23 处内部静默 `catch` 全部清零（改显式判空或边界打 `DspLog.Error`），`FreyaStock.Place` 补全 `EmporiumEntry` 就绪判空与引用比对 `item.parentInventory == frontInv`；
5. **验收**：`Build-Mod.ps1 -Mod Freya` 编译通过（25 源文件，0 警告 0 错误，SHA256 `40EAB2E9367B2F87FEC5500DEFF859B0F7D6CD13046D481EF2DEFFAA646F39FA`），`Test-ArcadeLoaderScan.ps1` 扫描 **`Refused: False`，`Capabilities` 空**（未自动安装进游戏目录，待按需部署实测）。

## 角色立绘清晰度与塞壬自愈修复（v0.7.5，2026-11-27，已真机验证并发布工坊）

1. **角色立绘模糊（芙蕾雅 / 伞萝萝 4 态 / 塞壬 4 态）**：冷启动 `ModLoader.LoadTexturesFromFolder` 加载 `Textures/*.png` 时带 `mipChain = true`（烤进 10~11 级 Mipmap），`FreyaPortrait.cs` 此前直接拿该贴图并设 `FilterMode.Bilinear`，GPU 缩放到柜台尺寸时直接采样低级 mip 导致整张像素风立绘糊成毛玻璃。改为纯内存零能力的 `EnsureCrispPortraitTexture`（只取 `GetPixels32(0)` 重建 `mipmap = false` + `FilterMode.Point` + `Clamp`，写回 `mod.Textures`）；Slot 1 真机召唤 `siren_sell` 前后对比截图确认清晰度彻底恢复。
2. **补齐塞壬立绘自愈前缀**：`DspSpriteDictGetSpritePatch.IsOurPortraitKey` 此前只匹配 `freya_portrait` 与 `shuangluoluo_*`，漏掉 `siren_*`；已补齐，避免换天/读档 `SpriteDict` 重建后塞壬变回路人脸。
3. **打包与上线**：`New-ReleasePackage.ps1 -Mod Freya` v0.7.5（23 文件，`ModScanner` `Refused: False` 零能力）已打包、同步安装到本地游戏目录，并公开上传到 Steam 工坊 `3846263756`。

## 塞壬水质判定与剧情客户离场（v0.7.4，2026-11-27，已真机验证）

### 一、塞壬照收铁锈水 / 沟渠水

**根因（原版判定顺序）**：`StoreClient.IsClientBuyingThisItem(gameItem, ignoreContents)` 的顺序是
「`IsClientRefusingItem` 否决 → `clientBuyingTagList.Contains(...)` 整类放行 → `clientBuyingIdList` → `willAcceptItem` 谓词」。
`Siren.CreateBuyer` 里写了 `c.clientBuyingTagList.Add("WATER")` / `Add("BREVAGE")`，
而所有水容器（含灌进去的铁锈水、沟渠水、伪造标签的假水）都带 `WATER` 标签 ——
第 473~478 行直接 `return true`，`willAcceptItem = Accepts` 这条唯一的质量把关**根本没被执行**。

**修复**：对齐原版高品质水买家（`StoreClientListMinor.CreateWaterBuyer` / `StoreClientListEvent.CreatePanicBuyerClient` 都只设 `willAcceptItem`、标签表留空）：

1. `Siren.CreateBuyer` 在设置谓词前后各 `Clear()` 一次 `clientBuyingTagList` / `clientBuyingIdList`（防 `AddBasicCheck` 以及后续流程塞回宽泛标签）；
2. `Accepts()` 重排为：成品优质瓶装水 → 收；`WATER_RATION` 口粮水 → 拒；水容器 → 真实纯度 `idx <= HIGH_QUALITY_WATER_INDEX`（只认纯水 0 / 优质水 1，基础/幽灵/铁锈/沟渠全拒），空容器拒；最后才是非水饮料 `BREVAGE` → 收。

**真机证据（Slot 1 / day 13，`FreyaVerifyProbe1` 探针直查 `siren_buy.IsClientBuyingThisItem`，14/14 全通过）**：

```
siren_buy buyingTags=0 buyingIds=0
PASS pure_water            actual=True  purity=9995 idx=0
PASS high_quality_water    actual=True  purity=9906 idx=1
PASS bottled_water_premium actual=True
PASS base_water            actual=False purity=9805 idx=2
PASS fake_base_as_hq       actual=False purity=9820 idx=2   ← 标签伪装成优质水
PASS ghost_water           actual=False purity=9611 idx=3
PASS fake_ghost_as_pure    actual=False purity=9623 idx=3   ← 标签伪装成纯水
PASS rust_water            actual=False purity=9176 idx=4   ← 铁锈水
PASS rust_water_large      actual=False purity=9134 idx=4
PASS fake_rust_as_base     actual=False purity=9326 idx=4
PASS gutterflow_large      actual=False purity=7209 idx=5   ← 沟渠水
PASS fake_gutter_as_base   actual=False purity=3899 idx=5
PASS empty_bottle          actual=False
PASS water_ration          actual=False
```

### 二、芙蕾雅仍然无法离场

**根因（三处叠加）**：

1. **`TrySayFarewell` 会吞掉所有客户的遣散**。v0.7.3 在 `DspExpressionDismissPatch.Prefix` 里对 `set == null`（所有原版客户 + 芙蕾雅剧情线）都调 `TrySayFarewell`，它会 `return true` 把原生遣散挡掉、改用对话 `endAction` 收尾；只要那条对话被玩家的下一拍操作打断（连点、切 UI、开背包），遣散就再也不来 —— `dismissable = false` 的剧情客户直接锁死存档。
2. **剧情客户选完选项才解锁 `dismissable`，但解锁写在了不可靠的位置**：`AddChoiceRoute` 只挂 `tail.SetEndAction(CurrentClientLeave)`，一旦 `endAction` 排不上期（第三方模组改写对话节奏、玩家手快跳过），玩家既不能自己点打发、也没有任何出路。
3. **表情集客户的遣散也走了同一条脆弱的协程链**：v0.7.3 用 `StoreUIManager.StartCoroutine(WaitAndDo(1.8f, ...))`，那个 `MonoBehaviour` 在离场流程里被禁用/重建时协程断在半路。

**修复**：

1. `DspExpressionDismissPatch.Prefix` 恢复「只处理已注册表情集的角色」——`set == null` 直接 `return true` 放行，不再碰原版与芙蕾雅剧情线；
2. 删除 `TrySayFarewell` 整段（连带删除 `MetaHelper` 协程依赖）；
3. `AddChoiceRoute` 改成带 `StoreClient c` 参数：玩家点选项的**当帧**立刻 `c.dismissable = true`（对齐原版 `StoreClientListStory` 的 `SetEndAction(() => storeClient.dismissable = true)` 写法），有回复时把 `endActionDelay = DspHost.LingerSeconds` + `SetEndAction(DismissCurrentClient)` 直接挂在最后一句上；没回复时同帧 `LeaveSoon()`；
4. `FreyaGateIntro` 的「收下名片」同样在回调里立刻 `dismissable = true`，回复句自带 `LingerSeconds` 留白 + 直接遣散；
5. `BeginEmptyLeave` / `BeginDealLeave` 改为接收原版遣散参数（`callNextWhenPossible` / `right` / `interruptDialog`），遣散动作挂在 `Dialogue.endAction`（`BuildFarewell`）而不是外部协程；`StartDialogue` 失败时一律返回 `false` 放行原生遣散，绝不拦了不办；
6. 所有 `allDoneDialogue`（`FreyaClients` / `FreyaPremium` / `FreyaCourier` / `FreyaGunOrder` / `Shuangluoluo` ×2 / `Siren` ×2）统一补 `endActionDelay = DspHost.LingerSeconds`，告别台词不再一闪而过。

**真机证据（Slot 1 / day 13）**：

```
[freya_firstjob]  summon dismissable=False → choices=1 → choose 0 → dismissable=True
                  t=1.5s 台词「别急着谢，成色对得上我才调这个档次。」
                  t=6.0s client=null                    RESULT: PASS client left
[freya_gate_intro] choose 0 → dismissable=True
                  t=4.5s client=null                    RESULT: PASS client left
[siren_sell]      dismiss → 「连净水的家伙都不要？行吧，随便你。」
                  t=3.6s client=null                    RESULT: PASS client left
```

**构建**：`Build-Mod.ps1 -Mod Freya -PublicRelease -Scan -Install` 0 警告 0 错误，SHA256 `FC3F4DD4A6AB9365DCB7C3193C697D8BACAA18BBD33272983ED6C78572213D88`，`ModScanner` `Refused: False` / `Capabilities` 空；回归 `appraisal` 142/142 + `texts` 28/28 全绿。

## 补「离场前把话说完」（v0.7.3，2026-11-27）

**用户实测现象**：台词结束得太快，人一声不吭就没了。

**根因**：芙蕾雅本人那条线的客户（B1~B7、枪匠、快件等）都没注册表情集，`DspExpressionDismissPatch` 里 `set == null` 就直接放行。而他们的 `allDoneDialogue` 上挂的 `CurrentClientLeave()` EndAction **只在"业务全做完"时才跑** —— 玩家什么都没买就点「打发」时，原版走的是静默遣散，那条 EndAction 根本不执行，收场语永远不会出现。

**修复**：

1. `DspExpressionDismissPatch.Prefix` 在 `set == null` 时改调 `DspExpressions.TrySayFarewell()`：业务没做完却被遣散 → 播 `allDoneDialogue` 里那句收场语，再延后遣散；业务已做完则放行（原版自己会播）；
2. 新增 `DspHost.LingerSeconds = 2.2f`，把"说完 → 离场"的留白从原版默认 1.1 秒拉到 2.2 秒，和深空电玩那边一致。

**验收**：`Build-Mod.ps1 -Mod Freya -PublicRelease -Scan` 编译通过（25 源文件，0 警告 0 错误，SHA256 `1502048F7D869408553D1CE851147A0F411D439238DCBBC175C409430389AFD7`），`ModScanner` **`Refused: False` / `Capabilities` 空**。

## 修复剧情客户卡死 + 调整角色带货档次（v0.7.2，2026-11-26）

**用户实测现象**：B4 首单验收（改良弹簧）选中选项后，芙蕾雅不会离场，遣散按钮提示「现在无法遣散当前顾客」，整个存档无法推进。同时角色卖的货太少太不值钱（塞壬的净水药片基础价值只有 6）。

**卡死根因**：`FreyaStory.NewDialogueClient` 造的剧情客户是 `dismissable = false`，离场完全依赖选项节点的 `endAction → CurrentClientLeave()`。而 `AddChoiceRoute` 在没有回复台词时 `tail` 仍然等于 `pick`，于是 `endAction` 被挂在选项节点上——原版 `SelectChoice` 是把 `currentDialog` 直接换成 `pick`，再 `ContinueConversation` 推进到 `pick.nextDialogue`（null）后立即 `EndConversation`，**`pick` 从头到尾没有被"显示"过**，`OnCurrentTextDisplayed` 自然不会为它排期 endAction。四条没传回复台词的路线全中：B4（改良弹簧）、B6B（竞赛枪管）、B7A（裁决）、B7B（芯片+模组）。

**修复**：

1. `AddChoiceRoute` 增加 `hasReplies` 判定：没有回复台词时，改为在选项动作里调 `LeaveSoon()`（`CurrentClientLeave(1.2f)`，UI 不在时直接 `DspHost.DismissCurrentClient`），保证剧情客户一定离场；
2. 四条没台词的路线补上芙蕾雅的回应台词，玩家选完不再是哑的；
3. **B4 奖励扩包**：原来只送 1 件 `internal_springs_improved`（`unitValue` 仅 20）。现在改为「随机原版枪械（`revolver`/`heavy_handmade_pistol`/`shotgun`/`handmade_pistol`）+ 预装 2~3 件跨槽位高级配件 + 改良弹簧 + 2 件散装高级配件」，台词同步改成"这组零件和这把枪"的口径；
4. **塞壬上货池**剔除 `water_tablet`(6) / `water_test_strip`(3) / `water_test_container`(1) / `water_tablet_container`(1) 这些几块钱的耗材，只留 20~350 的成型净水设备（`water_filter_adv` 350 起），件数 3~5 → 4~6，同轮不重复上同一款；
5. **伞萝萝上货池**把奢侈品拆成「常见」与「稀有」两档并按 4/8 加权（原来奢侈品只占 1/5），件数 3~5 → 5~8，同轮去重。

**救急处置**：当时玩家被困在柜台上，用临时探针 `FreyaRescueProbe`（`工具库\probes\ps-modbridge\src\FreyaRescueProbe.cs`，`state` / `rescue` 两条命令）绕开 `dismissable` 直接调 `PlayerStore.DismissCurrentClient(false)` 把人遣散，存档恢复正常推进。

**验收**：`Build-Mod.ps1 -Mod Freya -PublicRelease -Scan` 编译通过（25 源文件，0 警告 0 错误，SHA256 `536378BA360B9435DA3446A75180A70421A0E2A1A7E67AFA416D367FF49569D5`），`ModScanner` **`Refused: False` / `Capabilities` 空**。真机复验待办（需重启游戏装新 DLL）。

## 修复重复台词 bug（v0.7.1，2026-11-26）

**用户实测现象**：卖出东西之后，同一轮里既播了「完成交易」的台词，又播了「什么都没买卖、总结赶人」的台词。

**根因（两个叠加缺陷）**：

1. **`DspExpressions.AttachClient` 只读单句字段**。`allDoneDialogue.startAction` 里用的是 `set.DealLeaveLine` / `set.EmptyLeaveLine`，而塞壬只注册了 `DealLeaveLines` / `EmptyLeaveLines` **数组**、单句字段是空的 → `line` 为 null → 不改写文案 → `allDoneDialogue` 保留客户工厂里写死的「空手走」台词。原版 `StoreClient.OnDealAccepted()` 在 `IsClientBusinessDone` 为真时（SELL 客人货全买光 / BUY 客人预算花光）会把 `allDoneDialogue` 接在 `acceptDealDialogue` 后面播，于是成交台词后面紧跟一句「连净水的家伙都不要？行吧，随便你。」
2. **四个形态重建 `allDoneDialogue` 时丢了 EndAction**。原版 `StoreClient.AddBasicDialog()` 给的 `allDoneDialogue` 自带 `SetEndAction(() => DismissCurrentClient(false))`；`Shuangluoluo` / `Siren` 在它之后 `new Dialogue().SetText(...)` 整个换掉，连「说完就离开」一起丢了，客户说完最后一句会赖在柜台前不走。

**修复**：

- `AttachClient` 改用池函数 `NextDealLeaveLine()` / `NextEmptyLeaveLine()`（数组优先、单句兜底），只配数组的角色也能拿到正确台词；
- 新增 `_leaveDialogueDone` 标记（`AttachClient` 时清零）：`allDoneDialogue` 播过就记一笔，`DismissCurrentClient` 的 Prefix 见到标记直接放行，不再补第二句；
- `Shuangluoluo`（买家/卖家）与 `Siren`（买家/卖家）的 `allDoneDialogue` 全部补回 `.SetEndAction(() => DspHost.DismissCurrentClient(false))`。

**验证**：`Build-Mod.ps1 -Mod Freya -PublicRelease -Scan` 编译通过（25 源文件，0 警告 0 错误，SHA256 `CD258AAE707ACCCF3D6FAD4CFF43D5F15DCBB0895A3A3B46B5913D9D40385277`），`ModScanner` **`Refused: False` / `Capabilities` 空**。真机验证待办（见下）。

## 工坊封装准备（2026-11-26）

1. **封面图**：制作 `preview.png`（`1280×720`，`429.8 KB`），以游戏像素工业当铺柜台为底，居中展示芙蕾雅·柯涅尔、伞萝萝、塞壬三位常驻角色原版立绘与「裁决」左轮、冷银名片、ZEUS-01 档案、3D 打印芯片，带渐变大标题与核心卖点胶囊条。
2. **工坊文案**：新增 UTF-8 无 BOM 的 [工坊描述](docs/workshop-desc.txt) 与 [更新说明](docs/workshop-note.txt)。
3. **零能力发布包**：执行 `.\工具库\build\New-ReleasePackage.ps1 -Mod Freya`，生成纯净上传目录 `build\release-pkg\DeepSpacePawn`（共 `23` 个文件：`DeepSpacePawn.dll` SHA256 `40EAB2E9367B2F87FEC5500DEFF859B0F7D6CD13046D481EF2DEFFAA646F39FA`、自闭合 `<Capabilities />` 的 `manifest.xml`、`preview.png`、`Textures\` 18 文件、`Books\` 2 文件），并通过真实 `ModScanner` 校验（`Refused: False`、`Capabilities` 空）。

## 工坊发布记录

| 序号 | 日期 | 版本 | 物品 ID | 可见性 | 服务端校验 |
| --- | --- | --- | --- | --- | --- |
| r1 | 2026-11-26 | 0.7.0 | [`3846263756`](https://steamcommunity.com/sharedfiles/filedetails/?id=3846263756) | 公开 | `fileSize=9628192`（与本地包 9.2 MB 一致）、`banned=False`、封面已上传、描述 564 字 |
| r2 | 2026-11-27 | 0.7.3 | [`3846263756`](https://steamcommunity.com/sharedfiles/filedetails/?id=3846263756) | 公开 | `fileSize=9631264`、`banned=False`；0.7.1/0.7.2 的修复合并进这一版一起发，更新说明改成公告口吻后单独重传过一次 note |
| r3 | 2026-11-27 | 0.7.4 | [`3846263756`](https://steamcommunity.com/sharedfiles/filedetails/?id=3846263756) | 公开 | `fileSize=9631264`、`desc length=326`、`banned=False`；塞壬水质判定 + 芙蕾雅离场修复，两处 bug 均在 Slot 1 真机跑通后才发 |
| r4 | 2026-11-27 | 0.7.5 | [`3846263756`](https://steamcommunity.com/sharedfiles/filedetails/?id=3846263756) | 公开 | `fileSize=9632288`、`desc length=326`、`banned=False`；全角色像素立绘清 Mipmap 锐利化 + 塞壬自愈前缀补齐（跳过简介改写） |

- 上传账号：凉宫千夏（`76561198227891812`），经本机已登录的 Steam 会话调用 `SteamUGC`，未使用任何密码或 API key。
- 封面已按用户要求去掉卖点胶囊条，改为纯立绘 + 标题构图。
- 后续更新：`.\工具库\build\Publish-Workshop.ps1 -Mod Freya -Id 3846263756 -Note "v0.7.1 ..."`。
