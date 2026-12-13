# 《深空当铺：可能是群友》v0.7.x｜进度与索引

> 本页只保留**当前版本状态**、**待办/验证边界**与**工坊发布索引**。
> 详细历史（v0.7.0–v0.7.5）已归档至 [HISTORY-v070-v075.md](archive/progress/HISTORY-v070-v075.md)；角色设计见 [DESIGN-FREYA.md](docs/DESIGN-FREYA.md)、[STORYLINE-FREYA.md](docs/STORYLINE-FREYA.md)、[EXTENDING.md](docs/EXTENDING.md)；工作区规范见 [AGENTS.md](../AGENTS.md)。

## 0. 工程身份与版本快照

- **工程身份**：`freya_cornell` / `DeepSpacePawn.dll` / `DeepSpacePawn.csproj`（零能力 `<Capabilities/>`，与《深空电玩》零耦合）
- **活跃角色**：芙蕾雅·柯涅尔（主线 + 武器 + 电话 7712 + 睡前渠道）、伞萝萝（四态表情）、塞壬（四态表情 + 验水）；写作原件在 `writing/`，奥兰多旧档在 [archive/Orlando/ORLANDO_PROFILE.md](archive/Orlando/ORLANDO_PROFILE.md)。

| 产物 | 版本 / 构建 | DLL SHA-256 | 状态 |
| --- | --- | --- | --- |
| **最新开发版** | `build\latest`（34 源文件，`.csproj`） | `A830D08BCAB47A2BE2353C7A5B6DEE48AC1C5C84067820BB588966E4950FE5C4` | 0 警告 0 错误；`freya-integrity`(213) 全绿；对游戏 1.0.1.5 编译通过 |
| **最新零能力公开版** | `build\public`（`-PublicRelease`，v0.7.20） | `A830D08BCAB47A2BE2353C7A5B6DEE48AC1C5C84067820BB588966E4950FE5C4` | 0 警告 0 错误；`ModScanner` `Refused: False` 空能力；conflict_scan ERROR=0；已装机，**未另进真机复测低声望拨号** |
| **最新工坊线上版** | v0.7.20（r16，`3846263756`，2026-12-12） | `A830D08BCAB47A2BE2353C7A5B6DEE48AC1C5C84067820BB588966E4950FE5C4` | 零能力公开包（54 文件、`fileSize=10399997`、`Public`、`banned=False`、`updated=2026-12-12 17:15`）已上传；双语言槽简介（1848 字/39 行）回读 `MATCH=True` |

### 代码审查修复｜斯塔信物与配件登记（未发布）

- 斯塔第四幕信物放不下时，保留未领取状态。剧情完成后，她下一次常规来店并实际到柜台时才重试；已领取、告密、举报或归案不会发放。不会重新开启剧情或新增存档键。
- 裁决配件的原生登记只在全部完成后才标记完成；读档中断可重试，停用或热重载会清掉此前部分成功的登记，不影响其他模组。
- 离线：角色完整性 219/219、信物行为 17/17、登记行为 6/6。可用 `python tests/star-token/check.py` 和 `python tests/placement-lifecycle/check.py` 复跑新增行为夹具（.NET 10）。本次未运行游戏程序集编译、真实 ModScanner 或真机；上述登记版本与 DLL 哈希不变。

## 0a. 本轮改动（2026-12-12，v0.7.20：7712/7721/7734 电话丢号与低声望连坐防护）

- **顺着《深空电玩》评论区反馈排查同源漏洞（`src/FreyaPhone.cs`、`src/DspVisitorPhones.cs`）**：
  - **存盘剥离窗口保底**：`DetachForSave` 不再开头清空暂存，`RestoreAfterSave` 仅在确认写回 `PlayerStore.PhoneClientDict` 后清暂存，防止存盘恢复失败时永久丢号。
  - **解除下层区低声望连坐**：芙蕾雅（7712）、伞萝萝（7721）、塞壬（7734）`phoneClientType` 由 `Supplier` 改为 `None`（含老档自愈），不再因 `LLAVOIDED`（下层区声望 ≤ -80）被原版 `PhoneUIManager` 静默判无人接听。
  - **打开电话 / 电话簿双入口 Prefix 自愈**：新增 `DspPhoneBookEnsurePatch`（`PhoneBookUIManager.OpenUI`）与 `DspPhoneOpenEnsurePatch`（`PhoneUIManager.OpenUI`），点电话簿和手拨数字均即时补回。

## 0b. 上轮改动（2026-12-12，v0.7.19：工坊简介/清单去八股重写 + 四位角色重度说明书台词润色）

- **工坊简介与 `manifest.xml` 全面重写（`docs/workshop-desc.txt`、`manifest.xml`）**：对标《可能是东方》《空间站事件拓展》等高订阅中文模组写法，补齐线上简介缺失的第四位角色斯塔、通缉板第二页、口型眨眼与 1.0.1.5 适配；开篇直给画面，去掉客服式结语、破折号排比与开发黑话；更新日志改为纯玩家可读口径；`manifest.xml` `<Description>` 精炼压缩。
- **游戏内重度八股台词精准去说明书化（不动已定稿主线与活人台词）**：
  - `src/Shuangluoluo.cs` + `src/DspVisitorPhones.cs`：去掉反复背诵的「过完民用安检/合规清仓箱/六七折老规矩」和动作旁白体（「摇摇头——」「眼睛亮起来了！」），保住原本可爱的吐槽与猫耳梗。
  - `src/Siren.cs` + `src/DspVisitorPhones.cs`：去掉柜台前背产品目录与科普滤芯原理的长句，收紧回冷淡省字的人鱼口吻。
  - `src/FreyaClients.cs` / `FreyaGunOrder.cs` / `FreyaPremium.cs` / `FreyaWeapons.cs`：修平后期补丁塞进去的「持牌防务改造承包商」「周五派单准时到」「周三例行清库存」等公文味句子，贴回主线干练口吻。
  - `src/Star.cs`：只换 4 句后补模板交互（「标准很简单」「我又不是柜台上待鉴定的货」等），四幕主线与原鲜活台词一字未动。
- **验证**：开发版与零能力公开版 0 警告 0 错误（SHA `545ACFA3…170C0E06`），`ModScanner` `Refused: False` 空能力，`freya-integrity` 213/213 全绿（零禁词），`conflict_scan` ERROR=0。

## 0b. 上轮改动（2026-12-12，v0.7.16–0.7.18：适配游戏本体 1.0.1.5 · 裁决瞄具图层修复）

- **本体更新到 1.0.1.5（2026-12-11 22:24 落盘，`VERSION 101-Rev5`）**：`Assembly-CSharp.dll` SHA-256 由 `725CB999…B1D05` 变成 `7736DA3F…97D6D`，类型数 948 → 993。新增一大票：自定义难度（`CustomDifficulty`/`DifficultySetting`）、结局系统（`GameEnding`）、枪械改装编辑器（`GunModEditor`/`GunModPlacement*`）、弹药压机/拆解机/回收机/材料压实/可编程芯片/反应堆升级、废墟机器（`RuinedMachine*`）、暗格藏匿（`HiddenStashHelper`）、缺货牌、破解钥匙卡；Mod API 也扩了：`ModHook.OnGameOver`、`ModHelper.AddGunModPlacement/SetGunModCompatibility/AddGunOrderGun/AddEnding/TriggerEnding/AddDebugPanel/LoadSoundSamples/GetGameVersion/IsGameVersionAtLeast`。删掉的是旧远征簇（`Expedition`/`ExpeditionHelper`/`ExpeditionPoi*`）与 `HirelingListUnique`。
- **修复：裁决全家的瞄具图层在 1.0.1.5 会顶着一张占位图（`src/FreyaWeaponsPatches.cs`）**。原版把两个瞄具精灵从 `Items/items_mod` 搬到了 `Items/items_mod2` 并改名：`rds_view2` → `rds_view`、`rds_makeshift_view` → `makeshift_rds_view`。我们两处 `Postfix` 还按老图集老键名取图，而原版 `RenderHandler.LoadFromAtlas` 拿不到会**退回 `unknownSprite` 占位图并刷 `Sprite name ... was not found` 警告**——也就是瞄具装上去属性照算、画面上却是一块「未知」贴图。已同步到新图集新键名（己方 24,6 / 24,14 偏移不动，那是按裁决模型对出来的）。
- **清单**：`<ModVersion>` 0.7.15 → 0.7.16；`<GameVersions>` 由空改为 `1.0.1.*`（原版 `ModGameVersion.Check` 的前缀匹配，1.0.1.x 系列不再在模组列表里挂版本不匹配黄标）。
- **修复：第三方模组夹带我们的 DLL，会让全部补丁打两遍（`src/FreyaModCore.cs`）**。本机订阅的 82 个工坊条目里，`3837619429`「物资箱与销赃人拓展」的文件夹带着一份我们 v0.1.0 时代的 `DeepSpacePawn.dll`，而它的 manifest ID 是 `fence_case_expansion`；原版 `ModLoader` 是**按 manifest.ID 建 Harmony 实例再 `PatchAll(assembly)`**（`ModLoader.cs` 里 `new Harmony("mod." + manifest.ID)`），于是同一批 44 个补丁被第二个实例又挂了一遍 —— Postfix 跑两次，信物折扣、展柜估价这类数值会翻倍。现在 `Init` 认到外来 manifest 就 `UnpatchAll("mod." + 外来ID)` 再退出；真机日志已见 `foreign manifest 'fence_case_expansion' … dropped Harmony instance mod.fence_case_expansion`。
- **兼容核查怎么做的**：33 个源文件直接对 1.0.1.5 的 `Managed` 编译，0 警告 0 错误；92 处 Harmony 补丁目标逐条比对反编译产物，类型/方法/签名零缺失；把 17 处「被原版改过、我们又正好打补丁」的方法新旧实现逐个读过——改动全是加分支/加字段（如 `TooltipUseHelper` 增废墟机器拆解提示、`PlayerStore.ExecuteGameOver` 改 `GameEnding` 数据驱动、`PlayerStore.SaveGame` 增暗格写盘），本模组的补丁全是「只认自家客户/自家武器才接管」的 Prefix 或追加型 Postfix，无一处要改判。被删的 `Expedition*`/`HirelingListUnique` 本模组从未引用。
- **改走官方接口：裁决系枪械的配件图层/占格不再打补丁（新增 `src/FreyaGunModPlacements.cs`，删 17 个补丁类）**。1.0.1.5 的 `GunModPlacements.Bind` 会给每个配件物品的「挂到枪上」回调包一层：命中登记表就用登记数据顶掉写死的 `Set*Mod`/`Set*Shape`，没命中才回落原版代码。于是 11 个图层补丁 + 6 个占格补丁合并成一张 11 行表（`ModHelper.AddGunModPlacement`，两个枪 id 各一份，共 22 条），登记在 `OnGameLoadedNormal`（占格要读配件自己的 `modifiedShape`，Init 阶段目录还没建好）。官方接口表达不了、仍留补丁的：枪托/短枪托要 `priority = -1` 压在枪身后面（`GunModPlacement` 没这个字段）、拆解返还零件、展示柜引流、配件白名单。Harmony 挂载数 44 → 27。
- **复查加固（2026-12-12 下午，未发版）**：① `Init` 里「外来 manifest」那条岔路原来挡在 `EnsureRegistered()` 前面 —— 万一某个第三方模组的文件夹排在 `Mods` 前面被先加载，本模组的注册会被整个跳过；现在先注册完再处理外来实例。② 配件登记表里若有一行因为读不到原配件 `modifiedShape` 被跳过，`_registered` 会解锁让下一次读档重试（原来那一行会整个会话都缺）。
- **跨模组实测（2026-12-12 傍晚，v0.7.18）**：逐个读主流模组的补丁实现，只找到一处真交互 —— `StoreUIManager.Shoot` 上我们和「街头风声 / Street Whispers」都写了返回 bool 的 Prefix，它先拦时 Harmony 会跳过我们的 Prefix，我们那句「退出射击模式」就漏了（表现为枪没打出去、人卡在举枪状态、对话层失灵）。改成 `Postfix(!__runOriginal)` 兜底收状态，谁的 Prefix 拦都收得回来。同批核过不打架：Gunsmith（6 个共同目标全是 `__runOriginal` 守卫的 Postfix 或只认 `gsx_` 前缀）、匠作工坊（0 个补丁目标，只反射调工厂）、少女当铺（纯立绘包）。详见 `共享开发/模组制作经验库/21-跨模组冲突案例库.md` 案例 16。
- **验了什么**：五道门禁全 PASS（开发版 0 警告 0 错误、公开版零能力 `Refused: False`、`appraisal` 172 + `texts` 33 + `freya-integrity` 213 全绿、conflict_scan ERROR=0、工作区洁净），装机 SHA-256 与 `build\public` 一致。**真机进 Slot 1（day 13）**：`[DSP] gun mod placements registered: 22 row(s)`，零 `placement skipped`、本模组零 ERROR。**未目视复核**：把配件装到裁决上，看图层偏移与占格是否还跟以前一致。

## 0b. 历史改动（2026-11-30，v0.7.15：裁决左轮重进档打印出空物品根治 + 33 文件全面安全与原版兼容审查加固，已发工坊 r11）

- **根治读档/F7 回档后裁决左轮 3D 打印出空物品（`src/DspHost.cs`、`src/FreyaWeapons.cs`、`src/DspExclusiveItems.cs`、`src/Star.cs`）**：
  - 根因：换场景重载 `InventoryScene` 时原在册 `ModItemDirectory` (`dir1`) 变 Unity fake-null 但仍在 `DirectoryMaster.singletonInstance` 中；旧 `RegisterIntoLiveDirectory()` 落回 `FindObjectOfType` 拿到被拒收黑洞 `dir2` 并调 `dir2.Add()`，触发原版 `Directory.Add` 内部 `DirectoryMaster.Remove()` 亲手把 `dir1` 里的 12 件自定义物品全部删光，导致 3D 打印机调 `DirectoryMaster.Item("freya_verdict_replica")` 吐出空白占位物品。
  - 修复：收口至 `DspHost.FindRegisteredModItemDirectory()` + `RegisterItemFactory()`（全程 `ReferenceEquals` 防 fake-null，直接原子写入真正在册目录 `factoryDictionary`，绝不碰黑洞 `dir2`）；同时新增 `DspHost.ApplyModSpriteSafe()`（默认走原版，仅在遇 null Manifest 占位项时回退空安全装配并用 `Transform(null)` 置 `spriteChanged`）。
- **全面审查修复 6 处 P0 + 8 处 P1 隐患**：
  - **ES3 剥离重入深度计数（`src/FreyaLocalization.cs`、`src/FreyaNightly.cs`）**：修复 `InitialSave() → SaveGame()` 嵌套时内层覆写外层备份导致新档第 1 天永久丢失睡前雇佣兵服务的问题；移除冗余 `DspInitialSaveStripPatch`、补入 `StarDef.StateKey`，`SyncUnlocked()` 缺服务时自动 `EnsureService()` 自愈。
  - **斯塔信物真价格优惠（`src/Star.cs`）**：撤掉错挂在声望倍率 `StoreClient.GetTradeRepMultiplier`（买货反而倒扣 25% 声望）的旧补丁，改在原版 `GameItem.OnAddedToWeightedArea` 按原版 `Pourboire` / `Discount` 机制挂 `TemporarySelling(+25%)` / `TemporaryBuying(-25%)` 临时词条；`PlayerHasToken()` 增加同帧缓存。
  - **斯塔排期与违禁品收货（`src/Star.cs`）**：`IsAnyQueued` 拆出不含 `RevTraderClientId` 的 `SelfClientIds` 防军需官顶掉斯塔周三/周日排期，补 `rev_day` 同日去重；买家补 `AcceptingContrabandOverride = true` 杜绝 35% 概率被原版改回拒收违禁品；`GrantToken` 校验落盘成败防满仓锁死标记。
  - **塞壬验水识破（`src/Siren.cs`）**：`CompleteClientCreation(IgnoreExposeFunc: true)` 防止被原版覆写回手电筒验水，且 `onItemAddedToWeighted` 统一走 `IsClientBuyingThisItem` 避免嘴骂但高价收走。
  - **防务采购专员拒收杂牌（`src/FreyaWeapons.cs`）**：走原版 `clientBlackTagList.Add("MAKESHIFT" / "HOUSEHOLD_GOOD")`。
  - **跨模组与健壮性加固**：`VerdictDisassembleWeaponPatch.Postfix` 加 `bool __runOriginal` 拦截防刷零件；展柜按 ID 查货统一改走原版 `ShowcaseHelper.GetShowCaseContainItemCount > 0`；4 处裸 `DirectoryMaster.Item` 改 `DspHost.TrySpawnItem`；周三货场/周五派单补同日去重；表情集按 `Name` 去重且放行 `interruptDialog` 系统清场；清除唯一空 `catch {}`；`FindOwnMod()` 空安全收口。
- **真机已验（Slot 1 day 13）**：首次进档 → 退回主菜单卸载场景 → 二次重进 Slot 1（日志复现 `ignoring duplicated directory`），8/8 关键工厂全部在册，`freya_verdict_replica` / `freya_chip_verdict_replica` 现场生成零警告，`Player.log` 零 ERROR/WARN。

## 0b. 历史改动（2026-11-28，v0.7.14：斯塔通缉犯 + 通缉板第二页 + 闭眼/口型精绘 + 遣送修复，已发工坊 r10）

上一段 v0.7.13 的完整斯塔角色改动见下文历史段。v0.7.14 在其上补齐：

- **斯塔通缉犯设定**：`SetWanted(500)`、`wantedPosterId="wanted_star"`；第一次举报 `tryInterceptReport` 求饶三连（切 Sad），第二次被捕播 `customOnArrestDialogue`（CLIENT 骂玩家 + SEC 宣布悬赏）；`shotCountsAsCapture=true` 击毙也算抓捕；被举报/归案后她本人与剧情线永久停牌。修复被捕台词与奥丁分支的**链式构造孤儿节点 bug**（`new Dialogue().SetText(A).NextDialogue().SetText(B)` 整链赋值取到 B 节点，A 行永不播）。
- **通缉板第二页（`src/DspWantedBoard.cs`）**：Postfix `PaperUIManager.OpenWantedPaper`，原版 9 人一页不动，克隆 Grid 建 3×3 第二页 + 底部翻页按钮（复用 `_MultiPage` 原件 + 「1/2」页码）；斯塔卡在左上角（显示名「斯塔」、悬赏 500、原版暖灰 12 档拍立得质感），其余 8 格空位留扩展；读档/新档/停用/热重载成对重置。
- **闭眼/口型补丁精绘（`anim_star.png` 722×176）**：四态专属像素风闭眼弧线与口型 m0..m3，原图 1:1 裁切 + 逻辑格整格覆盖、四边 0 差异，修复灰蓝残影/金碎片/方块溢出。
- **遣送重复台词修复（`src/FreyaExpressions.cs`）**：买家形态补挂 `onItemBought` 记成交；`_emptyLeavePending` 移到 endAction 真正遣散时才置位。
- **真机已验（Slot 1 day 13）**：通缉链（求饶→被捕→+500→红叉）、通缉板第二页翻页、卖货遣送单句告别自动离场、口型眨眼逐帧哈希在动。**未验**：四幕节奏（day 15/18/20/22）、奥丁专线（act==2）、信物加成。

## 0b. 本轮改动（2026-11-28，v0.7.13：第四位群友「斯塔」+ 四幕剧情 + 革命军信物，已并入 v0.7.14 发布）

按作者填写的《SIREN-BRIEF-FILLED(1).docx》star 那一段，新建第四个角色，走的是既有扩展点（`DspCharacterProfile` 自注册 + `DspVisitorKit` 脚手架），没有改任何核心判定表。

- **角色本体（`src/Star.cs` + `src/FreyaCharacter.cs` 的 `StarDef`）**：
  - 身份：外星间谍，以空间站下层区居民身份替革命军收购武器/弹药/护甲；阵营 `FACTION_LOWER`；状态键 `__star_state__`。
  - **出场改为每周固定两拍**（需求表填的是「固定每周星期三、星期日」）：`day % 7 == 1` 与 `== 4`，刻意避开原版供应商（`%7==0`）、芙蕾雅每周货场（`%7==3`）与每周派单（`%7==5`）。同一天只排一次（`last_day` 防开关卷帘门重排）。
  - **形态随机 50/50**：买家收武器/护甲/弹药且**不拒违禁品**（需求表原话「违禁品更好」），预算 `900+rand300+day*2`；卖家出清上层区奢侈品/食物/水/饮料 5~6 件，`SetWholesale(50)` 五折批发。
- **四幕剧情（每幕间隔 7 天，正好落在同一出场拍）**：第一幕自我介绍 → 第二幕抱怨奥丁并留一句「别告诉奥丁我来过」 → 第三幕按 `told_odin` 分两套台词 → 第四幕揭示外国公民身份并（仅在没被供出去时）发放信物。四幕都是**可交易的买家形态**，不是纯对话 NPC；`act` 只在 `OnDismiss` 推进，玩家提前打烊不会丢幕。
- **奥丁专线分支（`DspStarOdinPhonePatch`）**：`PhoneDialogList.RevMerchantPhoneDialog` Postfix，只在 `act==2` 且未问过时，把「先别谈货的事儿。你有没有和一个叫斯塔的下层区居民做过生意。」两句话 + 承认/隐瞒两个选项接在原版链前面；隐瞒分支用 `SetNextDialogue(原版链)` 接回去继续聊货，原版对话一个字节没改。
- **革命军的信物（`star_rev_token`）**：第四幕奖励，32×32 像素风图标（`art/gen_star_art.py`）；`LUXURY_ITEM` + 私有标签，可摆橱窗 —— 展示柜陈列时 45% 概率把「革命军军需官」（`star_rev_trader`）排进队倒卖枪械弹药；`DspStarRevTokenTradePatch` Postfix 原版 `StoreClient.GetTradeRepMultiplier`，与 `FACTION_REVOLUTION` 做买卖时玩家卖 +25%、买 -25%。
- **通缉犯设定（悬赏 500）**：`SetWanted(500)` + `wantedPosterId="wanted_star"`，第一次举报走 `tryInterceptReport` 求饶三连（切 Sad），第二次被捕播 `customOnArrestDialogue`（CLIENT 骂玩家叛徒 + SEC 宣布悬赏）；`shotCountsAsCapture=true` 击毙也算抓捕（SEC 换击毙台词）；被举报/归案后她本人与剧情线永久停牌。**注意**：被捕与奥丁分支此前有链式构造孤儿节点 bug（`new Dialogue().SetText(A).NextDialogue().SetText(B)` 整链赋值取到的是 B 节点，A 行永远不播），已全部改为先锚定头节点再往后接。
- **通缉板第二页（`src/DspWantedBoard.cs` + `Textures/wanted_page_blank.png` 666×930 + `wanted_card_star.png` 192×216）**：Postfix `PaperUIManager.OpenWantedPaper`，原版 9 人一页不动，克隆 Grid 建 3×3 第二页（其余 8 格空位占位，后续加人 `DspWantedBoard.RegisterEntry` 即可）；底部翻页按钮复用 `_MultiPage` 原件 + 「1/2」页码；斯塔卡在左上角（显示名「斯塔」、悬赏 500，拍立得灰阶质感取自原版暖灰 12 档调色板）；被归案时 `WantedUIManager.OnArrested` 自动打红叉。读档/新档/停用/热重载成对重置。
- **标配动画资源（`Textures/anim_star.png` 722×176 / 16 补丁）**：四态专属像素风闭眼弧线（中性微下弯 / 笑眼上拱 / 八字柔垂 / 紧闭微蹙，含 afraid 上眼眶黑边清理）与四态口型 m0..m3，原图 1:1 裁切 + 逻辑格整格覆盖、四边与原图 0 差异，修复旧版灰蓝残影/金碎片/方块溢出。
- **遣送重复台词修复（`src/FreyaExpressions.cs`）**：买家形态 `onItemBought` 也记账（旧版只挂 `onItemSold`，玩家卖货给客户不触发，开场白没播完就遣送会被误判为空手）；farewell 的 `_emptyLeavePending` 移到 endAction 真正遣散那一刻才置位。
- **立绘规格统一**：四张差分从 796×988 裁到 **796×840**（眼位 0.371 / 头占比 39.3% / 世界 1.459×1.54、pivot 0.657 锚点落在眼睛上方 24px），与塞壬、芙蕾雅同档构图；透明像素做了边缘色扩散（原图透明区残留绿幕色 `(9,248,4)`）。
- **离线回归**：`freya-integrity` 增至 **213/213 PASS**（新增 star 立绘清单、动画 spec 数量 9→13、四张差分同尺寸、通缉板第二页 666×930 与通缉卡 192×216 等断言）；`texts` 33/33、`appraisal` 172/172 全绿；编译 0 警告 0 错误。
- **真机已验（Slot 1 day 13）**：召唤/立绘/阵营/兴趣/预算、卖货遣送（单句告别 + 自动离场无重复）、口型眨眼逐帧哈希确认在动、通缉链（求饶→被捕→+500→红叉）、通缉板第二页翻页与空位。**未验**：四幕调度节奏（day 15/18/20/22 自然触发）、奥丁专线（act==2）、信物加成与橱窗吸引。

## 0b. 本轮改动（2026-11-28，v0.7.12：口型节奏 / 塞壬需求表全部回归原版字段，尚未真机复验）

- **口型节奏降到人的说话频率（`src/DspPortraitAnim.cs`）**：步进由 `0.085~0.115s`（9~12 Hz，真机表现为连珠炮/抽搐）改为 `0.16~0.24s`（4~6 Hz）；帧序列改为一半闭口，形成「说几个字—停一下」的停顿。
- **塞壬需求表整体改回原版机制（`src/Siren.cs`）**：原先"清空 `clientBuyingTagList` + 靠 `willAcceptItem` 把关"的写法被证伪（经验库 `03-原版接口速查.md:80`：`willAcceptItem` 是 OR 链正项，只要留一条宽泛标签就整体绕过；且清空标签表会让面板「兴趣」行整行不画）。改为照原版上层区水商 `StoreClientList.CreateTourist` 的同款组合：
  - `clientBuyingTagList` 放 `WATER` / `BREVAGE` → 交易面板由原版自动渲染「兴趣：水 / 饮料」；
  - `refusesHazardousWaterLabel = true` → 走原版 `WaterFeatureHelper.IsLabelledHazardousWater` 的**真实纯度**门槛；
  - `noAcceptingContraband = true` → 拒违禁品并由原版画出「限制：不收违禁品」；
  - `clientBlackTagList.Add("ALCOHOL")` → 拒酒，同时显示在「限制」行。
- **塞壬收紧到「只收纯水 / 优质水」（`src/Siren.cs`）**：原版那条线写死在 9800（`WATER_PURITIES = 9990/9900/9800/9600/9000/3500` → 纯水/优质水/基础水/幽灵水/铁锈水/沟渠水），即原版水商**会连基础水一起收**。这里在 `IsClientRefusingItem` 的否决链上补一条 Postfix，只对 `siren_buy` 生效，把线抬到 `WATER_PURITIES[HIGH_QUALITY_WATER_INDEX]`（9900），基础水及以下一律拒收；取数方式照抄原版（已暴露读真实纯度、未暴露读书面条件值），避免"未鉴定也能验水"的漏洞。

## 1. 历史改动（2026-11-28，v0.7.11 合并发布：主角立绘口型眨眼 + 真机失效修复 + 7712/7721/7734 配送防卡单，尚未真机复验）

- **芙蕾雅 / 伞萝萝 / 塞壬 9 张基准立绘口型与眨眼修复及发布（`Textures/anim_{freya,sll,siren}.png`、`src/DspPortraitAnim*.cs`）**：
  - 修复 `DspPortraitAnim.Tick()` 误用 `DspCharacters.IsSelf`（仅含芙蕾雅）导致伞萝萝与塞壬立绘动画完全被拦截的缺陷，改为 `DspCharacters.IsOurs && !DspCharacters.IsAttendant` 放行全部三位主角；
  - 修复 `BindSpec` 新建动态 `Texture2D` 未 `Apply(false, false)` 上传 GPU 纹理即调用 `Graphics.CopyTexture` 在 D3D11 下失效的问题，改为首帧 `SetPixels32 + Apply` 初始化并加去重绑定诊断日志；
  - 说话检测对所有新台词预置兜底计时器并由 `typewriter.isShowingText` 优先接管，兼容关闭打字机与第三方瞬显/加速对话模组。
- **7712 / 7721 / 7734 电话配送同源防卡单（`src/FreyaPhone.cs`、`src/FreyaCourier.cs`、`src/DspVisitorPhones.cs`）**：
  - 去除 `MORNING` 下单时向 `futurStoreClientIdQueue` 双轨排队造成的同日压队尾冲突，统一由次日开店 `EnsurePendingQueued` / `EnsurePendingDeliveries` 单一事实源排至队首；
  - `FreyaCourier.Deliver` 增加 `finally` 兜底清标，防止交付中途异常锁死 7712。

## 1a. 历史改动（2026-11-28，v0.7.8，尚未真机复验）

- **玩家反馈专项修复 + 固定 NPC 缺失台词补全 + 数值索引审计**：
  - **修复伞萝萝清仓箱空箱与开箱视觉问题（`src/DspExclusiveItems.cs` + `art/gen_visitor_art.py` + 4 张 `_u` 贴图）**：
    - 根因：`SpawnFilledShuangluoluoCrate` 先以 `owned=false` 创建箱壳再塞入 `owned=true` 子物品，被原版 `GeneralHelper.MayOwnershipAcceptItem` 全部拒收并销毁，导致清仓箱生来全空；同源修复塞壬「海渊螯合净水片盒」`SpawnFullChelationTabletBox`（改为 `owned=true` 装配 + 读档自愈旧盒内药片归属）；
    - 修复后对齐原版 `PreBuiltItemHelper.CreateLootCrate` 以 `owned=true` 建箱填货落锁，售卖时由 `DspStock.Place` 仅将外层标为 `owned=false`；并在 `DspUnlockModCrateSpritePatch` 中加入旧档未解锁空箱首次开箱前自动补填自愈 + 解锁后立即 `ValidatePartialSprite()` 切图；
    - 重绘 4 款 `shuangluoluo_crate_{sec,eng,med,ser}_u.png`（48×32，全 6 格心不透明），呈现后翻掀盖与深色箱腔，与原版开箱箱体一眼齐平。
  - **补写固定 NPC 缺失台词（`src/DspVisitorKit.cs`、`src/DspVisitorPhones.cs`、`src/Shuangluoluo.cs`、`src/Siren.cs`、`src/FreyaClients.cs`、`src/FreyaPremium.cs`、`src/FreyaGunOrder.cs`、`src/FreyaCourier.cs`）**：
    - 为伞萝萝、塞壬、芙蕾雅统一补齐原版固定 NPC 交互槽位台词（`repeatDialogue` / `glasseDialogue` / `interogationDialogue` / `customOnArrestDialogue` / `placedWrongItemWhenSellingToDialogue` / `placeRightItemWhenSellingToDialogue`）；
    - 新增伞萝萝/塞壬「电话预约次日卖货上门」专属开场（提及星猫清仓箱/万能卡、海渊分子滤芯/螯合净水片）、「展示柜吸引上门」专属买方开场、伞萝萝买卖分化成交与离场台词（拆分双 `DspExpressionSet`）、芙蕾雅每周货场/派单多组开场与成交轮换；
    - 丰富 7721/7734 电话台词并补齐 `HangUp()` 挂断收尾；同时加固 7712/7721/7734 的 `MORNING` 状态预约校准与次日开店优先插队防丢自愈（`FreyaModCore.OnGenerateCustomerNormal`）。
  - **离线回归扩展**：`tests/integrity/Program.cs` 新增 8 条清仓箱双态 48×32 及字节区分度断言，`freya-integrity` 增至 150/150 PASS。

- **v0.7.7 蒸馏实证代码改进项清零（[待办-代码改进项.md](../共享开发/模组制作经验库/待办-代码改进项.md)）**：
  - **P3-3 / P2-3 存档参与表与写盘事务**：`FreyaLocalization.cs` 收敛为单一事实源 `DspSaveTransaction.Participants`，`SaveGame`/`InitialSave` 统一执行 Prefix 备份 `DspState` 3 键快照 + 逐项剥离 → Postfix `__runOriginal` 提交 → Finalizer 异常回滚旧值并无条件还原内存活体态（与电玩显式定序）；
  - **P2-1 物品图标自愈上移**：`FreyaPortrait.cs` 新增 `DspResolveSpritePatch`（`GameItemElement.ResolveSpriteByName` Prefix，只认 `freya_cornell` 并过滤 `LoadError`），立绘仍保留在 `SpriteDict.GetSprite`；
  - **P1-3 / P2-2 旧档节点迁移**：`FreyaLocalization.cs` 新增 `DspDecodeNodesMigrationPatch`（`SaveManager.DecodeNodes` Prefix，显式 `HarmonyAfter("mod.deepspace_arcade")`），提供保守的 `RetiredItemIds` 级联清理与 `RenamedItemIds` 映射；
  - **P2-5 具名热重载反注册账本**：`FreyaModCore.cs` 统一 `OnDisable` 与 `HotReloadPrepare` 为 `ShutdownAll` + `Release("模块名", Action)` 逐条隔离，同时补齐了原 `HotReloadPrepare` 漏调 `DspInterop.Unregister()` 的隐患。

- **伞萝萝与塞壬特色名片重绘 + 专属定制道具（`feat/freya-visitor-cards-and-exclusive-items`）**：
  - **特色名片美术（6 张）**：重绘两张 PaperUI 名片正反底图（720×420）与物品图标（32×16）——伞萝萝采用紫夜星穹 + 圆形猫娘肖像 + 可爱猫咪徽记/水印（`shuangluoluo_card_front/back.png`、`shuangluoluo_business_card.png`）；塞壬采用深海青 + 圆形人鱼肖像 + 六角分子滤网纹 + 水滴波浪（`siren_card_front/back.png`、`siren_business_card.png`），同步更新 `Books/shuangluoluo_card.json` 与 `Books/siren_card.json`；
  - **伞萝萝专属道具（`src/DspExclusiveItems.cs` + 9 张像素贴图）**：
    - 「星猫频段万能卡」（`shuangluoluo_master_keycard`，650₵）：非违禁、可重复使用，支持刷开原版全部封锁箱与伞萝萝 4 款清仓箱；
    - 4 款非违禁清仓箱（`shuangluoluo_crate_sec/eng/med/ser`，封锁/开锁双态 48×32）：保留原版部门锁 ID（可用对应原版钥匙卡或星猫万能卡解锁），箱体与箱内货品均实时过滤 `ContrabandHelper.IsContraband` 确保非违禁且提高高价值货品出率；配套 `DspUnlockModCrateSpritePatch` 前置剥离 `SUPPLY_CRATE` 并由 `onUnlockedFunc` 经 `SetSpriteAndShapeFromMod` 无警告切至 `_u` 贴图；
    - `Shuangluoluo.StockSellerItems()` 将约 30% 货物改为特色清仓箱，并稳定携带万能卡（未持有必带、已持有 40% 再带）。
  - **塞壬专属道具（`src/DspExclusiveItems.cs` + 3 张像素贴图）**：
    - 「海渊潮汐分子滤芯」（`siren_tidal_filter`，32×32，620₵）：保留高级滤水器周期自净恢复效果（耐久 500，每周期 +55），将 `FILTER_SIZE_TAG` 压至 `11`（低于 `heavy_metal` 粒径 12、高于 `water` 粒径 10），可直接截留重金属微粒；
    - 「海渊螯合净水片」与专用 1×9 片盒（`siren_chelation_tablet` / `siren_chelation_tablet_box`）：投入盛水容器后定向调用 `WaterHelper.RemoveContaminantFromContainer(..., "heavy_metal", 200000, 0)` 强效吸附重金属且无余氯残留；
    - `Siren.StockWaterMerchantPack()` 加入「海渊潮汐分子滤芯」（初见必带、日常 80%）与满装 9 枚的「海渊螯合净水片盒」（必带 1 盒、50% 加第 2 盒）。
  - **离线回归扩展**：`tests/integrity/Program.cs` 新增 18 条 PNG 规格断言（4 张 720×420 名片底图 + 14 张 16px 网格对齐物品贴图），`freya-integrity` 增至 142/142 PASS。

- **额外角色出场、名片/电话、货池与展示柜吸引重做（`feat/freya-visitors-weekly-phone-showcase`）**：
  - **独立周日程池**：伞萝萝与塞壬移出随机日抛，改为独立周日程（参考 Sakurazaki 熟客范式 + 插位防压底），每周固定只来 1 次、周内随机日期；
  - **首见发名片+电话+卖货，后续常规固定买家**：首次出场固定为卖家形态，并赠送专属 PaperUI 名片（`Books/shuangluoluo_card.json` / `Books/siren_card.json` 及配套图标与正反底图）并解锁私人号码（伞萝萝 `7721`、塞壬 `7734`）；后续每周主动上门固定为买家形态；
  - **后续贩卖仅靠电话约次日（7 天 CD）**：新增 `src/DspVisitorPhones.cs`，拨通 `7721` / `7734` 可预约明天带货上门，冷却 7 天，并完整接入 `SaveGame`/`InitialSave` 写盘剥离与 `LocHelper` 名字查表（卸载零污染）；
  - **伞萝萝门槛与价格梯度**：新增店铺吸引力门槛 `MinAttractiveness = 300`，常规货池改为亲民材料/药品/工具/化学品 + 常见护肤品，昂贵稀有奢侈品仅在吸引力 `>= 450` 时限量小概率追加；
  - **塞壬货池对齐原版退休水商**：`StockWaterMerchantPack` 改为「常规滤水器 ×2~3 + 高级滤水器 + 便携净水器 + 整盒净水试纸/整盒药片 + 特色滤芯/检测仪 + 储水/净水设备」组合；
  - **展示柜定向吸引**：`ShowcaseHelper.GetDisplayCasePrediction` 接入塞壬（展柜有纯水/优质水/饮品 35% 吸引买家）与伞萝萝（达吸引力门槛且展柜有点心/种子/饮料 35% 吸引买家），在原版展柜预测 UI 与派客双生效。
- **阶段 3–6 基础重构与生态接口**：已完成全部 7 项 P0 止血、`DspCharacterProfile`/`DspVisitorKit` 扩展架构、多角色 `DspState` 与零能力 `DspInterop`（`api.v1`）。

## 1b. 立绘口型 + 眨眼（2026-11-28，分支 `feat/freya-arcade-portrait-lipsync`，尚未真机复验）

给芙蕾雅 / 伞萝萝 / 塞壬 三位主角的 9 张基准立绘加本地口型开合与眨眼，全部离线程序化生成像素补丁，运行时零成本合成。

- **美术**：`art/gen_portrait_anim.py` 按每张原画自身的逻辑像素粒度（Freya 4.5px / SLL 5~5.5px / Siren 2.5px）逐格绘制闭眼睫毛弧与 m0..m3 四档口型；闭眼时用一阶线性肤色平面在眼眶内做无痕修复，并保护压在眼上的刘海与 afraid 泪珠；输出 3 张紧凑图集 `Textures/anim_{freya,sll,siren}.png`（21.8 / 97.4 / 69.5 KB）。
- **坐标**：脚本同时生成 `src/DspPortraitAnimAtlas.cs`，图集矩形与目标落点全部机器产出，杜绝手抄偏移。
- **运行时**：`src/DspPortraitAnim.cs` 只在柜台上站着本模组主角时，把原立绘纹理复制成一张同尺寸同锚点的动态显示纹理；仅在眼/嘴状态变化时用 `Graphics.CopyTexture` 局部刷新（不支持时降级 CPU `GetPixels/SetPixels`），静止帧零纹理写入、零逐帧分配。
- **说话判定双路**：优先 `clientBubble.typewriter.isShowingText`；玩家关掉打字机特效时按新台词文本长度起 0.75~2.5 s 兜底计时器，气泡关闭或被跳过立刻闭口。
- **生命周期**：`OnGameLoadedNormal` / `OnNewGameStarted` / `ShutdownAll`（OnDisable + HotReloadPrepare）都成对还原静态立绘并销毁动态纹理。
- **9 张基准立绘 PNG 一个字节都没动**（`tests/integrity` 的立绘断言全过）。

**验证**：`Run-Regression.ps1 -Mod All` 三套全过（appraisal 142 / texts 33 / freya-integrity 187）；`conflict_scan.py --gate` ERROR=0（本模组只新增代码，无新 Patch 目标）；`-PublicRelease -Scan` 能力面为空；`New-ReleasePackage.ps1` 两包零能力通过。**尚未真机验证**。

## 2. 工坊发布索引

| 序号 | 日期 | 版本 | 物品 ID | 备注 |
| --- | --- | --- | --- | --- |
| r1 | 2026-11-26 | 0.7.0 | [`3846263756`](https://steamcommunity.com/sharedfiles/filedetails/?id=3846263756) | 首次公开发布（零能力） |
| r2 | 2026-11-27 | 0.7.3 | `3846263756` | 合并 v0.7.1/v0.7.2 修复 + 离场留白 2.2s |
| r3 | 2026-11-27 | 0.7.4 | `3846263756` | 塞壬验水修复 + 芙蕾雅离场修复（Slot 1 真机通过） |
| r4 | 2026-11-27 | 0.7.5 | `3846263756` | 全角色立绘去 Mipmap 锐利化 + 塞壬自愈前缀（Slot 1 真机通过） |
| r5 | 2026-11-28 | 0.7.6 | [`3846263756`](https://steamcommunity.com/sharedfiles/filedetails/?id=3846263756) | 访客周常/电话/展柜重做 + 伞萝萝(猫娘)与塞壬特色名片 + 星猫万能卡与4款非违禁清仓箱 + 海渊潮汐分子滤芯与螯合净水片/盒（43 文件、`fileSize=9822688`、零能力、未真机复验） |
| r7 | 2026-11-28 | 0.7.8 | [`3846263756`](https://steamcommunity.com/sharedfiles/filedetails/?id=3846263756) | 清仓箱空箱与开箱贴图修复 + 固定 NPC 缺失台词补全（43 文件、零能力、未真机复验） |
| r8 | 2026-11-28 | 0.7.11 | [`3846263756`](https://steamcommunity.com/sharedfiles/filedetails/?id=3846263756) | 芙蕾雅/伞萝萝/塞壬立绘本地口型开合与眨眼（修复 IsSelf 拦截与 D3D11 首帧未 Apply）+ 7712/7721/7734 配送防卡单（46 文件、`fileSize=10042494`、零能力、未真机复验） |
| r9 | 2026-11-28 | 0.7.12 | [`3846263756`](https://steamcommunity.com/sharedfiles/filedetails/?id=3846263756) | 口型节奏降到 4~6Hz 并留闭口停顿 + 塞壬需求表回归原版字段（兴趣：水/饮料，限制：不收违禁品/酒）+ 验收门槛收紧到 9900（46 文件、`fileSize=10043518`、零能力、未真机复验） |
| r10 | 2026-11-28 | 0.7.14 | [`3846263756`](https://steamcommunity.com/sharedfiles/filedetails/?id=3846263756) | 第四位群友「斯塔」全量（四幕剧情/奥丁分支/革命军信物/口型眨眼精绘）+ 通缉犯设定（悬赏500、两次举报机制）+ 通缉告示板第二页 + 遣送重复台词修复（54 文件、`fileSize=10407263`、零能力、通缉/通缉板/遣送/口型已真机验证，四幕节奏与奥丁分支未验） |

## 3. 下一步计划

- 阶段 4（`feat/freya-character-extension-api`）：落地 `DspCharacterProfile` 自注册单一事实源 + `DspVisitorKit` 散客脚手架 + 多角色 `DspState` 重载 + 更新 `docs/EXTENDING.md`。
- 真机复验清单（Slot 1）：验证本轮 `SaveGame` 写盘剥离后读档恢复 `FREYA_MERC_REFERRAL` / `7712` 与卸载干净、早退不丢 B5/B7、伞萝萝违禁品拒收与塞壬/芙蕾雅热重载自愈。
