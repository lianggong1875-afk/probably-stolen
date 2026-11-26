# 《深空当铺：可能是群友》0.7.0｜唯一进度与交接

[工作区规则](../AGENTS.md) · [开发流程](../共享开发/开发流程与经验.md) · [模组清单](manifest.xml)

## 当前状态

- 工程身份 `freya_cornell`，运行入口 `DeepSpacePawn.dll`，清单无额外能力声明；活跃角色是芙蕾雅·柯涅尔、伞萝萝、塞壬。不要用旧名 `FreyaCornell.dll`，不要把奥兰多、银狼、电玩光盘或电玩开发桥工件放入活动目录。奥兰多原文件及过程稿见 [奥兰多档案](archive/Orlando/ORLANDO_PROFILE.md)，不是新角色接入任务。
- 迁移不改源码或游戏内容。[清理后重建的 DLL](build/migration-final/DeepSpacePawn.dll) 由 22 个源文件独立编译，SHA256 `5FAE5F9DBBA6EBEFF5D40B7C75F7E7044538A2D23A6237071E1FF5AFF3FC8EEB`，与 [已安装 DLL](<D:/steam/steamapps/common/Probably Stolen/Mods/DeepSpacePawn/DeepSpacePawn.dll>) 相同。只证明产物相同，不声称当前已加载或 v0.7.0 已验收。
- 写作资料在 `writing/`： [芙蕾雅角色底稿](writing/CHARACTER-BRIEF-FILLED.docx)、[塞壬角色底稿](writing/SIREN-BRIEF-FILLED.docx)、[文案原件](writing/TEXTS-FULL.docx)、[历史重写版](writing/TEXTS-FULL-重写版.docx) 和 [可检索文案](writing/TEXTS-FULL.md)。历史草稿和底稿不自动回写游戏。工程建模见 [芙蕾雅设计](docs/DESIGN-FREYA.md)、[剧情路线](docs/STORYLINE-FREYA.md)、[角色扩展](docs/EXTENDING.md)。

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

- 上传账号：凉宫千夏（`76561198227891812`），经本机已登录的 Steam 会话调用 `SteamUGC`，未使用任何密码或 API key。
- 封面已按用户要求去掉卖点胶囊条，改为纯立绘 + 标题构图。
- 后续更新：`.\工具库\build\Publish-Workshop.ps1 -Mod Freya -Id 3846263756 -Note "v0.7.1 ..."`。
