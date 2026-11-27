# 《深空当铺：可能是群友》v0.7.x｜进度与索引

> 本页只保留**当前版本状态**、**待办/验证边界**与**工坊发布索引**。
> 详细历史（v0.7.0–v0.7.5）已归档至 [HISTORY-v070-v075.md](archive/progress/HISTORY-v070-v075.md)；角色设计见 [DESIGN-FREYA.md](docs/DESIGN-FREYA.md)、[STORYLINE-FREYA.md](docs/STORYLINE-FREYA.md)、[EXTENDING.md](docs/EXTENDING.md)；工作区规范见 [AGENTS.md](../AGENTS.md)。

## 0. 工程身份与版本快照

- **工程身份**：`freya_cornell` / `DeepSpacePawn.dll` / `DeepSpacePawn.csproj`（零能力 `<Capabilities/>`，与《深空电玩》零耦合）
- **活跃角色**：芙蕾雅·柯涅尔（主线 + 武器 + 电话 7712 + 睡前渠道）、伞萝萝（四态表情）、塞壬（四态表情 + 验水）；写作原件在 `writing/`，奥兰多旧档在 [archive/Orlando/ORLANDO_PROFILE.md](archive/Orlando/ORLANDO_PROFILE.md)。

| 产物 | 版本 / 构建 | DLL SHA-256 | 状态 |
| --- | --- | --- | --- |
| **最新开发版** | `build\latest`（27 源文件，`.csproj`） | `8168B53EF1A2C68C447EEF441A7A9F42AA79CFF60D3EE44432598C923D4AAB3C` | 0 警告 0 错误；`freya-integrity`(96) 全绿；**未真机复验** |
| **最新零能力公开版** | `build\public`（`-PublicRelease`） | `8168B53EF1A2C68C447EEF441A7A9F42AA79CFF60D3EE44432598C923D4AAB3C` | 0 警告 0 错误；`ModScanner` `Refused: False` 空能力；conflict_scan ERROR=0；**未真机复验** |
| **最新工坊线上版** | v0.7.5（r4，`3846263756`，2026-11-27） | `ED10F188...`（见归档） | Slot 1 真机立绘清晰度 + 塞壬验水 + 剧情离场实测通过 |

## 1. 本轮改动（2026-11-28，阶段 3–6 已全部收口，尚未真机复验）

- **阶段 6（`feat/kb-shared-templates-and-interop`）**：新增 `src/DspInterop.cs`（`ModHelper.Expose("freya_cornell", "api.v1", ...)` + `freya_cornell.portrait.override.v1` 消息通道），零引用零反射允许第三方美化包安全覆盖角色立绘与查询角色档案；同步沉淀 3 份零能力黄金模板至 `工具库/templates/mod-patterns/`（16/16 通过实测）。
- **阶段 4（`feat/freya-character-extension-api`）**：
  - `FreyaCharacter.cs` 升级为 `DspCharacterProfile` 声明式自注册单一事实源，自动驱动 `IsOurs` / `IsOursPhone` / `IsOursService` / `IsPortraitKey` / `TextureKeyFor` 与 `DispatchRandomVisitors`；
  - 新增深模块 `src/DspVisitorKit.cs`（140 行）收拢散客每日抽签、卖家去重加权发池、基础对话与离场留白收尾，`Shuangluoluo.cs` 与 `Siren.cs` 净删 180+ 行重复样板；
  - `FreyaState.cs` 新增多角色 `stateKey` 隔离重载与零宿主依赖纯编解码帮手；
  - `FreyaPortrait.cs` 与 `FreyaModCore.cs` 完全委托 `DspCharacters`，新角色接入无需再手改立绘自愈前缀与排客入口；同步重写 [docs/EXTENDING.md](docs/EXTENDING.md)。
- **阶段 3（`fix/freya-p0-audit-fixes`）**：清零 7 项 P0 缺陷、全部 38 处 Patch 显式 `Type[]` 与优先级、`SaveGame`/`InitialSave` 写盘剥离卸载安全、立绘 `_spriteCache` + 旧纹理销毁、归档 v0.7.0–v0.7.5 历史。
- 踩坑沉淀见 [07-踩坑台账.md](../共享开发/模组制作经验库/07-踩坑台账.md)；**未做真机复验**（门禁 1–4 离线全绿）。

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
