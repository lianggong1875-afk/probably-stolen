# 《深空当铺：可能是群友》历史里程碑归档（v0.7.0–v0.7.5）

> 本文件承接主进度文档 [PROGRESS.md](../../PROGRESS.md) 的历史详细记录，仅作追溯。

## 1. v0.7.5（2026-11-27，已真机验证并发布工坊 r4）
- **角色立绘锐利化**：冷启动 `ModLoader` 加载 `Textures/*.png` 带 10~11 级 mipmap 导致缩放发糊，改为纯内存零能力 `EnsureCrispPortraitTexture`（`GetPixels32(0)` + `mipmap=false` + `Point` + `Clamp`），Slot 1 真机 `siren_sell` 截图验证清晰度恢复。
- **补齐塞壬自愈前缀**：`DspSpriteDictGetSpritePatch.IsOurPortraitKey` 补 `siren_*`。
- 工坊 `3846263756` 更新至 v0.7.5（23 文件，`ModScanner` `Refused: False` 零能力）。

## 2. v0.7.4（2026-11-27，已真机验证并发布工坊 r3）
- **塞壬水质判定修复**：`StoreClient.IsClientBuyingThisItem` 先查 `clientBuyingTagList` 整类放行再查 `willAcceptItem`，清空 `WATER`/`BREVAGE` 宽泛标签后 14/14 探针实测全绿（纯水/优质水/瓶装优质水收，基础/幽灵/铁锈/沟渠/假标水/空瓶/口粮水全拒）。
- **芙蕾雅剧情客户离场修复**：删除 `TrySayFarewell` 与 1.8s 协程，选项回调当帧置 `dismissable=true`，回复句直接挂 `LingerSeconds` 留白 + 遣散；Slot 1 实机验收 `freya_firstjob`、`freya_gate_intro`、`siren_sell` 全部正常离场。

## 3. v0.7.3（2026-11-27，发布工坊 r2）
- 引入 `DspHost.LingerSeconds = 2.2f` 拉长告别留白，合并 v0.7.1/v0.7.2 修复上线工坊。

## 4. v0.7.2（2026-11-26）
- 修复 `AddChoiceRoute` 无回复句时 `endAction` 挂在未显示节点导致剧情卡死；B4 奖励扩包为改装枪+配件；塞壬/伞萝萝上货池剔除低价耗材并去重。

## 5. v0.7.1（2026-11-26）
- 修复 `DspExpressions.AttachClient` 只读单句字段不读池函数导致的重复/矛盾台词，补 `_leaveDialogueDone` 守卫与 4 处 `allDoneDialogue` 离开 `EndAction`。

## 6. v0.7.0 独立迁移与蒸馏重构（2026-11-26，发布工坊 r1）
- 将《可能是群友》从混放目录拆为独立工程（`freya_cornell` / `DeepSpacePawn.dll`）；新增 `DspHost.cs`、`DspPortraitDeclaration.cs`，拆分 `FreyaWeaponsPatches.cs`，23 处静默 `catch` 清零，发布工坊 `3846263756`（公开，零能力）。
- 历史 v0.6.1 基线见 [ACCEPTANCE-v0.6.1-full.md](../../evidence/ACCEPTANCE-v0.6.1-full.md)；v0.2 见 [ACCEPTANCE-v0.2.md](../../evidence/ACCEPTANCE-v0.2.md)。
