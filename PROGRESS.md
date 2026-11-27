# 《深空当铺：可能是群友》v0.7.x｜进度与索引

> 本页只保留**当前版本状态**、**待办/验证边界**与**工坊发布索引**。
> 详细历史（v0.7.0–v0.7.5）已归档至 [HISTORY-v070-v075.md](archive/progress/HISTORY-v070-v075.md)；角色设计见 [DESIGN-FREYA.md](docs/DESIGN-FREYA.md)、[STORYLINE-FREYA.md](docs/STORYLINE-FREYA.md)、[EXTENDING.md](docs/EXTENDING.md)；工作区规范见 [AGENTS.md](../AGENTS.md)。

## 0. 工程身份与版本快照

- **工程身份**：`freya_cornell` / `DeepSpacePawn.dll` / `DeepSpacePawn.csproj`（零能力 `<Capabilities/>`，与《深空电玩》零耦合）
- **活跃角色**：芙蕾雅·柯涅尔（主线 + 武器 + 电话 7712 + 睡前渠道）、伞萝萝（四态表情）、塞壬（四态表情 + 验水）；写作原件在 `writing/`，奥兰多旧档在 [archive/Orlando/ORLANDO_PROFILE.md](archive/Orlando/ORLANDO_PROFILE.md)。

| 产物 | 版本 / 构建 | DLL SHA-256 | 状态 |
| --- | --- | --- | --- |
| **最新开发版** | `build\latest`（25 源文件，`.csproj`） | `3AC2C50253A5F561BFD23C31ECC5994AE5447C3BF387B4D714805025DCD0D64F` | 0 警告 0 错误；`freya-integrity`(89) 全绿；**未真机复验** |
| **最新零能力公开版** | `build\public`（`-PublicRelease`） | `3AC2C50253A5F561BFD23C31ECC5994AE5447C3BF387B4D714805025DCD0D64F` | 0 警告 0 错误；`ModScanner` `Refused: False` 空能力；conflict_scan ERROR=0；**未真机复验** |
| **最新工坊线上版** | v0.7.5（r4，`3846263756`，2026-11-27） | `ED10F188...`（见归档） | Slot 1 真机立绘清晰度 + 塞壬验水 + 剧情离场实测通过 |

## 1. 本轮改动（2026-11-28，阶段 3 `fix/freya-p0-audit-fixes`，尚未真机复验）

按全面代码审查清单一次性清零 7 项 P0 缺陷 + 37 处 Patch 显式签名/优先级 + 卸载安全加固：
- **状态与玩法 P0 止血**：
  - `FreyaExpressions`：瞬态复位迁至 `OnArrival`（修同日多客串态）、补 `ResetSessionState()`、补 `onItemSold` 首件笑脸、`ExitShootingMode` 保留成交高兴态、`BuildFarewell` 延迟遣散前校验目标客户一致；
  - `FreyaStock`：`owned == false` 溢流仅允许回退至 `backInvinvElement`（严禁走 `EmporiumTryAdd` 污染玩家背包/展柜）；
  - `FreyaGunOrder`：修复 `TryAcceptAllMid(...) <= 0` 倒置判断为 `> 0`；
  - `FreyaStory`：`story_step` 改为在客户实际 `OnDismiss` 时推进（提前打烊不再永久丢失 B5/B7 孤品 `freya_verdict`），并加内存 `_queuedDay` 防同日重排；
  - 消除 2 处文案禁词“风头”（`FreyaStory.cs`、`FreyaPhone.cs`），伞萝萝补齐违禁品拒收台词；
- **立绘、显存与卸载安全**：
  - `FreyaPortrait`：修复 `SpriteDict.GetSprite` 自愈芙蕾雅时 `TextureKey != SpriteKey` 导致的自愈落空；新增 `_spriteCache` O(1) 缓存自愈；重建无 mipmap 纹理后显式 `Destroy(source)` 消除 ~80MB 原生显存泄漏；`ForceReload()` 强制重建全部 9 张立绘；
  - `FreyaModCore` & `FreyaLocalization`：`OnDisable` 对称复位 `_registered` 并清理瞬态；读档补调 `FreyaWeapons.EnsureRegisteredInLiveDirectory()`；新增 `SaveGame`/`InitialSave` Prefix+Finalizer 写盘剥离自定义 `StoreService`/`StorePhoneClient`（状态回存 `DspState`），保证卸载零幽灵扣款与电话簿损坏；
  - 全部 37 处 `[HarmonyPatch]` 补齐显式 `new Type[]` 参数表与 `[HarmonyPriority]`（含 `StoreUIManager.Update` 与电玩定序）；
- **工程与回归**：新增 `DeepSpacePawn.csproj` 与 `tests/integrity/` 离线不变量套件（角色表、manifest、Books、9 张立绘声明、全源码文案红线、全 Patch 显式参数表）。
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
