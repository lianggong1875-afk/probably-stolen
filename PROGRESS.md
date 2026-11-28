# 《深空当铺：可能是群友》v0.7.x｜进度与索引

> 本页只保留**当前版本状态**、**待办/验证边界**与**工坊发布索引**。
> 详细历史（v0.7.0–v0.7.5）已归档至 [HISTORY-v070-v075.md](archive/progress/HISTORY-v070-v075.md)；角色设计见 [DESIGN-FREYA.md](docs/DESIGN-FREYA.md)、[STORYLINE-FREYA.md](docs/STORYLINE-FREYA.md)、[EXTENDING.md](docs/EXTENDING.md)；工作区规范见 [AGENTS.md](../AGENTS.md)。

## 0. 工程身份与版本快照

- **工程身份**：`freya_cornell` / `DeepSpacePawn.dll` / `DeepSpacePawn.csproj`（零能力 `<Capabilities/>`，与《深空电玩》零耦合）
- **活跃角色**：芙蕾雅·柯涅尔（主线 + 武器 + 电话 7712 + 睡前渠道）、伞萝萝（四态表情）、塞壬（四态表情 + 验水）；写作原件在 `writing/`，奥兰多旧档在 [archive/Orlando/ORLANDO_PROFILE.md](archive/Orlando/ORLANDO_PROFILE.md)。

| 产物 | 版本 / 构建 | DLL SHA-256 | 状态 |
| --- | --- | --- | --- |
| **最新开发版** | `build\latest`（29 源文件，`.csproj`） | `2E34B2E9BDC5E04FB97E83459C72D8D743EF6FC11493C29F946F0B02F68F2FCF` | 0 警告 0 错误；`freya-integrity`(142) 全绿；**未真机复验** |
| **最新零能力公开版** | `build\public`（`-PublicRelease`） | `2E34B2E9BDC5E04FB97E83459C72D8D743EF6FC11493C29F946F0B02F68F2FCF` | 0 警告 0 错误；`ModScanner` `Refused: False` 空能力；conflict_scan ERROR=0；**未真机复验** |
| **最新工坊线上版** | v0.7.7（r6，`3846263756`，2026-11-28） | `2E34B2E9BDC5E04FB97E83459C72D8D743EF6FC11493C29F946F0B02F68F2FCF` | 零能力公开包（43 文件、`Public`、`banned=False`）已发布更新至工坊；**未真机复验** |

## 1. 本轮改动（2026-11-28，尚未真机复验）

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

## 2. 工坊发布索引

| 序号 | 日期 | 版本 | 物品 ID | 备注 |
| --- | --- | --- | --- | --- |
| r1 | 2026-11-26 | 0.7.0 | [`3846263756`](https://steamcommunity.com/sharedfiles/filedetails/?id=3846263756) | 首次公开发布（零能力） |
| r2 | 2026-11-27 | 0.7.3 | `3846263756` | 合并 v0.7.1/v0.7.2 修复 + 离场留白 2.2s |
| r3 | 2026-11-27 | 0.7.4 | `3846263756` | 塞壬验水修复 + 芙蕾雅离场修复（Slot 1 真机通过） |
| r4 | 2026-11-27 | 0.7.5 | `3846263756` | 全角色立绘去 Mipmap 锐利化 + 塞壬自愈前缀（Slot 1 真机通过） |
| r5 | 2026-11-28 | 0.7.6 | [`3846263756`](https://steamcommunity.com/sharedfiles/filedetails/?id=3846263756) | 访客周常/电话/展柜重做 + 伞萝萝(猫娘)与塞壬特色名片 + 星猫万能卡与4款非违禁清仓箱 + 海渊潮汐分子滤芯与螯合净水片/盒（43 文件、`fileSize=9822688`、零能力、未真机复验） |

## 3. 下一步计划

- 阶段 4（`feat/freya-character-extension-api`）：落地 `DspCharacterProfile` 自注册单一事实源 + `DspVisitorKit` 散客脚手架 + 多角色 `DspState` 重载 + 更新 `docs/EXTENDING.md`。
- 真机复验清单（Slot 1）：验证本轮 `SaveGame` 写盘剥离后读档恢复 `FREYA_MERC_REFERRAL` / `7712` 与卸载干净、早退不丢 B5/B7、伞萝萝违禁品拒收与塞壬/芙蕾雅热重载自愈。
