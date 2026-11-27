# 《深空当铺：可能是群友》多角色扩展指南

> 面向“在同一个模组里持续加入第 4、5、N 个群友角色”的长期演进目标。
> 经过阶段 4 架构收口后，新增一个完整随机访客角色只需 **3 步、改 2 个公共点**，无需再散落修改立绘自愈表、归属判定表与每日调度代码。

---

## 一、当前架构（26 个源文件）

| 分层 | 核心文件 | 职责 | 加新角色要不要改 |
| --- | --- | --- | --- |
| 入口与宿主 | `FreyaModCore.cs`、`DspHost.cs`、`FreyaLog.cs` | IMod 生命周期、宿主就绪守卫、安全刷物 `TrySpawnItem` | 仅在 `EnsureRegistered()` 加 1 行 `MyChar.Register()` |
| **角色扩展中心** | **`FreyaCharacter.cs`** | **`DspCharacterProfile` 单一事实源 + `DspCharacters` 注册表**（自动驱动归属、电话、服务、立绘自愈映射、随机访客调度） | **不用改**（角色文件自注册） |
| **散客脚手架** | **`DspVisitorKit.cs`** | 每日抽签、去重加权上货、基础买卖对话/离场收尾 | **不用改**（直接复用） |
| 立绘与差分 | `FreyaPortrait.cs`、`FreyaExpressions.cs`、`DspPortraitDeclaration.cs` | 无 Mipmap 锐利化 + `_spriteCache` O(1) 自愈 + 四态表情状态机 + Portrait Studio IL 静态声明 | 仅在 `DspPortraitDeclaration.cs` 补立绘字面量 |
| 多角色状态 | `FreyaState.cs`、`FreyaStock.cs` | 按独立 `stateKey` 隔离持久化；未付款待售商品安全上柜台 | **不用改**（传自己的 `StateKey`） |
| 兼容与存档安全 | `FreyaLocalization.cs`、`FreyaShotgunGuard.cs` | 文本接管、`SaveGame`/`InitialSave` 写盘剥离（卸载零污染） | 有新电话/睡前服务时按需对接 |
| 既有角色 | `Freya*.cs`（芙蕾雅）、`Shuangluoluo.cs`（伞萝萝）、`Siren.cs`（塞壬） | 各自人设、台词、专属判定与物品池 | **不用改** |

---

## 二、新增一个随机散客角色：3 步完成

### 第 1 步：放立绘 PNG 并在 `DspPortraitDeclaration.cs` 补字面量声明
- 将角色立绘放到 `Textures/<char>_portrait.png`（若有四态差分则加 `_happy` / `_sad` / `_afraid`）。
- 在 `src/DspPortraitDeclaration.cs` 的 `DeclareForStudio` 中平铺写入对应字面量赋值（Portrait Studio 依赖 `ldstr + stfld` IL 形态，**禁止改成循环或查表**）：
  ```csharp
  client.spriteName = "mychar_portrait";
  ```

### 第 2 步：新建 `src/MyChar.cs` 并自注册档案 + 工厂
在 `Register()` 中调用：
1. `DspCharacters.RegisterProfile(new DspCharacterProfile { ... })`（填入 `Id`、`StateKey`、`ClientIds`、`PortraitTextures`、`RandomVisitDispatcher`）；
2. 若有四态表情，调用 `DspExpressions.Register(new DspExpressionSet { ... })`；
3. 向 `StoreClientListDict.storeClientDict` 注册买家/卖家工厂（工厂内直接复用 `DspVisitorKit.AppendIntroLines` / `BindStockOnce` / `StockFromPools` / `FinalizeVisitor`）。

### 第 3 步：接入入口并跑门禁
- 在 `FreyaModCore.EnsureRegistered()` 加一行 `MyChar.Register();`（同时确保 `FreyaClients.Register()` 或 `MyChar.Register()` 注册了客户端工厂）。
- 在 `tests/integrity/Program.cs` 补上新角色立绘清单校验，运行：
  ```powershell
  .\工具库\build\Invoke-PreMergeGate.ps1 -Mod Freya
  ```
- 若新角色带有自定义电话号或睡前服务：
  - 电话号须避开原版、`7699`（银狼）、`7712`（芙蕾雅）；
  - 须在 `FreyaLocalization.cs` 的 `SaveGame` / `InitialSave` 写盘剥离处成对挂载 `DetachForSave` / `RestoreAfterSave`，确保卸载模组后存档零残留。
