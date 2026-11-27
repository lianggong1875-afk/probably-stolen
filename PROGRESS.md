# 《深空当铺：可能是群友》v0.7.x｜进度与索引

> 本页只保留**当前版本状态**、**待办/验证边界**与**工坊发布索引**。
> 详细历史（v0.7.0–v0.7.5）已归档至 [HISTORY-v070-v075.md](archive/progress/HISTORY-v070-v075.md)；角色设计见 [DESIGN-FREYA.md](docs/DESIGN-FREYA.md)、[STORYLINE-FREYA.md](docs/STORYLINE-FREYA.md)、[EXTENDING.md](docs/EXTENDING.md)；工作区规范见 [AGENTS.md](../AGENTS.md)。

## 0. 工程身份与版本快照

- **工程身份**：`freya_cornell` / `DeepSpacePawn.dll` / `DeepSpacePawn.csproj`（零能力 `<Capabilities/>`，与《深空电玩》零耦合）
- **活跃角色**：芙蕾雅·柯涅尔（主线 + 武器 + 电话 7712 + 睡前渠道）、伞萝萝（四态表情）、塞壬（四态表情 + 验水）；写作原件在 `writing/`，奥兰多旧档在 [archive/Orlando/ORLANDO_PROFILE.md](archive/Orlando/ORLANDO_PROFILE.md)。

| 产物 | 版本 / 构建 | DLL SHA-256 | 状态 |
| --- | --- | --- | --- |
| **最新开发版** | `build\latest`（28 源文件，`.csproj`） | `0A854481F7DCE5E6278B0CCC5D6CEABFE21C579E01326590D6EB7D89A8D5624B` | 0 警告 0 错误；`freya-integrity`(124) 全绿；**未真机复验** |
| **最新零能力公开版** | `build\public`（`-PublicRelease`） | `0A854481F7DCE5E6278B0CCC5D6CEABFE21C579E01326590D6EB7D89A8D5624B` | 0 警告 0 错误；`ModScanner` `Refused: False` 空能力；conflict_scan ERROR=0；**未真机复验** |
| **最新工坊线上版** | v0.7.5（r4，`3846263756`，2026-11-27） | `ED10F188...`（见归档） | Slot 1 真机立绘清晰度 + 塞壬验水 + 剧情离场实测通过 |

## 1. 本轮改动（2026-11-28，尚未真机复验）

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

## 3. 下一步计划

- 阶段 4（`feat/freya-character-extension-api`）：落地 `DspCharacterProfile` 自注册单一事实源 + `DspVisitorKit` 散客脚手架 + 多角色 `DspState` 重载 + 更新 `docs/EXTENDING.md`。
- 真机复验清单（Slot 1）：验证本轮 `SaveGame` 写盘剥离后读档恢复 `FREYA_MERC_REFERRAL` / `7712` 与卸载干净、早退不丢 B5/B7、伞萝萝违禁品拒收与塞壬/芙蕾雅热重载自愈。
