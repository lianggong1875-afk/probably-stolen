# 交接：斯塔（star）角色已完工，只剩「闭眼补丁」美术没做好

> 写给下一个会话。代码与真机链路全部跑通，**唯一卡点**是 `Textures/anim_star.png` 里的 4 个闭眼补丁画得难看。
> 本文所有数字都是在真机/离线实测过的，不要重新推导。

---

## 一、任务背景

按作者填写的《SIREN-BRIEF-FILLED(1).docx》star 那一段，为《深空当铺：可能是群友》加第四位群友角色「斯塔」：
外星间谍，以下层区居民身份替革命军收购武器弹药，四幕剧情 + 奥丁电话分支 + 革命军信物。

分支：`feat/freya-star-character`（已推云端 3/3：probably-stolen / deepspace-arcade / probably-stolen-devkit）。
提交：`74d5d23` → `d14c13c`（角色全部代码）→ `04a3dee`（预览归档）。

---

## 二、已完成且已验证的部分（不要回退）

### 代码（全部编译通过、离线门禁全绿）

| 文件 | 内容 |
| --- | --- |
| `src/Star.cs`（约 900 行） | 角色本体：买家/卖家形态、四幕剧情、革命军信物物品、革命军军需官、调度、两个 Harmony Patch |
| `src/FreyaCharacter.cs` | 新增 `StarDef`（id / 名字 / 状态键 `__star_state__` / 7 个 client id） |
| `src/FreyaModCore.cs` | `EnsureRegistered()` 调 `Star.Register()`；`ShutdownAll` 调 `Star.UnregisterItems()`；读档/新档调 `Star.EnsureRegisteredInLiveDirectory()` |
| `src/FreyaClients.cs` | 注册 7 个客户工厂（star_buy / star_sell / star_rev_trader / star_story_1..4） |
| `src/DspPortraitDeclaration.cs` | 补 4 条立绘字面量（Portrait Studio IL 扫描用） |
| `tests/integrity/Program.cs` | 立绘清单加 star 四张；动画 spec 数量断言 9→13 |

### 设计要点（已按需求表落地）

- **出场**：`day % 7 == 1`（对应周日）与 `== 4`（对应周三）。刻意避开原版供应商 `%7==0`、芙蕾雅货场 `%7==3`、派单 `%7==5`。
- **形态**：随机 50/50 买/卖。买家收 WEAPON/AMMUNITION/MUNITION/ARMOR/MELEE_WEAPON，**不拒违禁品**，预算 `900+rand300+day*2`；卖家五折批发、出清上层区奢侈品/食物/水/饮料 5~6 件。
- **四幕**：每幕间隔 7 天（正好落在同一出场拍），`act` 只在 `OnDismiss` 推进；第三幕按 `told_odin` 分叉；第四幕只在没被供出去时发信物。
- **奥丁分支**：`DspStarOdinPhonePatch` Postfix `PhoneDialogList.RevMerchantPhoneDialog`，`act==2` 时前置问话 + 承认/隐瞒选项；隐瞒分支用 `SetNextDialogue(原版链)` 接回去继续聊货。
- **信物 `star_rev_token`**：第四幕奖励；橱窗展示时 45% 概率吸来革命军军需官（倒卖枪械弹药）；`DspStarRevTokenTradePatch` Postfix `StoreClient.GetTradeRepMultiplier`，与 `FACTION_REVOLUTION` 交易时卖 +25% / 买 -25%。

### 立绘（已定稿，**不要再动**）

`Textures/star_portrait.png`、`star_happy.png`、`star_sad.png`、`star_afraid.png` —— 全部 **796×840 RGBA**。

规格依据（与现有三位对齐过）：眼位 0.371、头占比 39.3%、世界 1.459×1.54、pivot 0.657 锚点落在眼睛上方 24px。
（塞壬 0.270 / 芙蕾雅 0.354 / 伞萝萝 0.380，头占比 39~42%。）

原图 796×988 裁到 840 是**故意**的：不裁则眼位 0.314、头占比 33%，站柜台前脸会偏上、人偏小。
预处理脚本 `art/prep_star_portraits.py`（含透明边绿幕色扩散，原图透明区残留 `(9,248,4)`）。

### 真机已验证

- 装机 DLL `SHA256 23777C0D…DF0` 与 `build/public` 一致，`anim_star.png` 已进 Mods。
- 进档 `slot=1 day=13 world=7e0455a8fbf145cc87b84ea9da0ce0a9`（测试档，不进 Slot 0）。
- 日志：`[DSP] star registered (外星间谍…): buy=star_buy sell=star_sell story=star_story_1..star_story_4 daymod=1/4`、`characters=4 [freya, shuangluoluo, siren, star]`、`star items registered (1): star_rev_token`。
- `summon star_buy` → 柜台立绘显示正常、名牌「斯塔」、阵营「下层区」、兴趣行「武器 弹药 军需品 护甲 近战武器」、预算 1019¢ —— **全部符合设计**。

---

## 三、唯一未完成：闭眼补丁画得难看

### 现象

眨眼时眼睛位置出现**灰蓝色条带 + 金色残片**，像糊了一块；用户原话「闭眼有方块溢出」。

### 已经试过并失败的三版（别重复）

1. **逻辑网格重建**（整块走 4×4 取中心再放大）+ 全清成单色肤色 → 补丁与立绘有量化色差，边界露方块。**已废弃**。
2. **1:1 裁切 + 行内插值**，但 `is_eyeball` 判据太窄（只认纯白/金/极深）→ 灰蓝眼白（约 200,210,215）漏网，闭眼后留下残影。
3. **只清「与参考肤色差异 > 24」的像素** → 参考列取到眼角深色，插值出脏色，残影更明显。

### 关键坐标与色值（实测，直接用）

```
立绘            796 × 840
STAR_CELL       4                （probe_grid 实测：p=4 off=(0,0) pct_pure=1.0）
STAR_EYE_GRECT  (74, 76, 51, 14) 格 → 原像素 (296, 304, 204, 56)
STAR_MOUTH_GRECT(94, 95, 14, 9) 格 → 原像素 (376, 380, 56, 36)
左眼本体         x 格 79..94、y 格 79..85   → 原像素 x 316..380, y 316..344
右眼本体         x 格 105..120、y 格 79..85 → 原像素 x 420..484
上睫毛线         y 格 76..78（保留，它就是闭眼线）
眼角外轮廓       x 格 76..78 / 121..123（保留）
皮肤             (252, 225, 216)
肤色暖           (255, 238, 230)
肤色阴影         (238, 203, 194)
睫毛深           (33, 25, 34)
虹膜金           (246, 214, 75)
眼白             偏灰蓝，约 (200, 210, 215)  ← 第 2、3 版都栽在这个值上
```

图集内 blink 补丁位置：`PatchRect(414, 98, 204, 56)`（C# 用底部原点）；离线取图时顶部 y = `156 - 98 - 56 = 2`。

### 两条推荐路线（选一条）

**A. 治本（推荐）：让美术再出一张「闭眼」图**

塞壬、伞萝萝的闭眼质量好，是因为它们原画自带闭眼表情（`siren_happy` 就是闭眼笑），补丁直接从那张图裁。
星的四张里没有闭眼。请作者用同一张脸、同样 4×4 像素风、只把眼睛画成闭合（一条睫毛弧）生成一张，
命名 `art/source/star/5_blink.png`，然后 `build_star_blink` 改成「从该图裁同区域、1:1 覆盖」即可，
和 `build_siren_blink` 复用原画闭眼的思路完全一致 —— 质量最高、代码最简。

**B. 继续手绘**：必须同时满足
- 眼球区（**包括灰蓝眼白**）全部替换，判据用「与左右脸颊肤色距离」而不是绝对颜色阈值；
- 填充色用**同一行左右局部肤色插值**，禁止整块平涂单色；
- 保留 y 格 76..78 的上睫毛线做闭眼线，不要另画弧（会变双线）；
- 清洗范围严格限制在 x 格 79..94 / 105..120、y 格 79..85，一格都不外扩（外扩就是方块）。

### 改完的验证顺序

```powershell
# 1. 只出预览，不落盘
python "深空当铺：可能是群友/art/gen_portrait_anim.py"
# 2. 看 缓存文件夹/face-inspect/prev_v2/preview_star.png
# 3. 通过后落盘（会同时重写 anim_star.png 与 src/DspPortraitAnimAtlas.cs）
python "深空当铺：可能是群友/art/gen_portrait_anim.py" --write
# 4. 边界无缝性自检（应为 0）
#    补丁与立绘同区域，矩形四周一圈差异必须 == 0
# 5. 重新装机 + 重进档 + summon 看眨眼
```

**注意**：改完图集必须 `--write`，否则磁盘上的 `anim_star.png` 还是旧版（这个坑踩过：只跑预览导致"改了没效果"）。

---

## 四、真机测试环境（已就绪，可直接复用）

游戏**当前正在运行**，已进档 `slot=1 day=13`，测试会话 `96d9225b707e4cc39353766fc400daec`。

```powershell
cd D:\0深空当铺模组开发\工具库\probes\ps-modbridge
python star.py load FreyaVerifyProbe1.dll     # 装探针（本会话已装过，重装会报程序集重复）
python star.py "summon star_buy"              # 召唤到柜台
python star.py "summon star_sell"             # 卖家形态
python star.py "summon star_story_1"          # 第一幕
python star.py state                          # 读状态
```
辅助脚本：
- `bs.py` — query_ui → 立刻 click（走 `targetRef`，不凭坐标）
- `star.py` — 复用测试会话 + call_probe
- `load_slot.py --day 13` — 按卡面文字进档（**只用 Slot 1**）
- `screenshot.ps1 -Out <路径>` — 取帧

装机：`.\工具库\build\Build-Mod.ps1 -Mod Freya -PublicRelease -Scan -Install`
（`-Install` 会同步到 `D:\steam\steamapps\common\Probably Stolen\Mods\DeepSpacePawn`，装完用 Get-FileHash 核对）

---

## 五、未提交的改动

```
M 深空当铺：可能是群友/Textures/anim_star.png      ← 闭眼补丁（还没做好，别提交）
M 深空当铺：可能是群友/art/gen_portrait_anim.py     ← 生成器（含三版失败的注释）
?? 工具库/probes/ps-modbridge/bs.py                 ← UI 点击助手
?? 工具库/probes/ps-modbridge/star.py               ← 探针调用助手
```

`anim_star.png` 定稿后要一起提交，并重跑门禁：
```
.\工具库\build\Invoke-PreMergeGate.ps1 -Mod All
```

---

## 六、还有哪些没验

- 四幕调度节奏（要真机跑到 day 15 / day 18 才能自然触发）
- 奥丁专线问话（需要 `act==2` + 玩家已解锁奥丁专线）
- 信物加成与橱窗吸引（需要先拿到信物）
- 口型 m0..m3（这次只确认了闭眼有问题，口型本身没逐档核过）

这些都写了「未真机验证」在 `docs/DESIGN-STAR.md` 第七节。
