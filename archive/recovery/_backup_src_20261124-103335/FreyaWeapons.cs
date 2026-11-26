using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace FreyaCornell
{
    /// <summary>
    /// 芙蕾雅专属武器系统与 3D 打印制式芯片：
    ///   1. freya_verdict          —— “裁决”定制重型左轮（B7A 合作结局赠礼，孤品高数值，预装高稳配件）
    ///   2. freya_verdict_replica  —— “裁决”制式左轮（高造价、高基础售价可改装左轮，供玩家打印出售获利）
    ///   3. freya_chip_verdict_replica —— 3D打印机芯片（“裁决”制式左轮）（完成 B7 剧情线后解锁并赠送，支持电话补领）
    ///
    /// 配件全适配机制：
    ///   · 开启完整枪匠改装窗口（枪托 / 顶导轨 / 枪口 / 下导轨 / 3 枚特种内置槽，左轮不设弹匣槽以免破坏握把轮廓）
    ///   · 通过 Harmony 扩展 GunModDirectory 全系列枪口、红点、激光、前握把、枪托的视觉图层偏移与背包网格变形
    ///   · 通过 Harmony 放行原本锁死白名单的 barrel / grip / stock / short_stock，并补齐拆解返还零件逻辑
    /// </summary>
    internal static class FreyaWeapons
    {
        internal const string IdVerdict = "freya_verdict";
        internal const string IdReplica = "freya_verdict_replica";
        internal const string IdReplicaChip = "freya_chip_verdict_replica";
        internal const string IdArmsConnoisseur = "freya_arms_connoisseur";

        internal const string SpriteVerdict = "freya_verdict";
        internal const string SpriteReplica = "freya_verdict_replica";
        internal const string SpriteChip = "freya_verdict_chip";

        /// <summary>「防务采购专员」验收台词。</summary>
        internal const string ArmsConnoisseurAcceptLine = "公差与成色都达标，归入采购清单。";
        /// <summary>「防务采购专员」拒收台词。</summary>
        internal const string ArmsConnoisseurRejectLine = "这种非标拼凑件过不了安全核验，我只收正规枪械、护甲和弹药。";

        /// <summary>展示柜隐藏吸客：真品陈列时的店铺吸引力加成。</summary>
        internal const int VerdictAttractivenessBonus = 120;
        /// <summary>展示柜隐藏吸客：制式左轮陈列时的店铺吸引力加成（无真品时才生效）。</summary>
        internal const int ReplicaAttractivenessBonus = 45;

        /// <summary>真品陈列时对「防务采购专员」的引流权重。</summary>
        internal const int VerdictConnoisseurWeight = 75;
        /// <summary>真品陈列时对原版「私人安保承包商」的引流权重。</summary>
        internal const int VerdictSecurityWeight = 60;
        /// <summary>制式左轮陈列时对原版「私人安保承包商」的引流权重。</summary>
        internal const int ReplicaSecurityWeight = 35;

        private static bool _hooked;
        private static ModItemDirectory _liveDir;

        /// <summary>「防务采购专员」随机开场白：三组轮换，全部为冷峻行家口吻，不含任何数字报价。</summary>
        private static readonly string[][] ArmsConnoisseurIntroSets =
        {
            new string[]
            {
                "在门外扫见展示柜里那把白蔷薇护罩的左轮了——是柯涅尔工坊流出来的原型机吧？",
                "能在下层区拿到她的私人测试枪，说明你的供货渠道比我预想的要稳。",
                "安保小队下个周期要进高危隔离扇区，店里成色达标的枪械、防具和制式弹药，我按上层采购标准收。",
            },
            new string[]
            {
                "展示柜里那把“裁决”校准得很漂亮，上层区好几家防务公司的军械官都在找同批次的底子。",
                "既然有这种级别的藏品陈列在柜，你库存里的实战军火应该也不会差。",
                "把通过质检的枪支和配套弹药拿出来看看，参数合适我直接走现款结算。",
            },
            new string[]
            {
                "冲着展示柜里那把柯涅尔原型左轮进来的。有这件样品在，省得我再去核验你的军工渠道资质了。",
                "护航编队明早离港，我需要立刻补齐一批可靠的枪械、战术护甲和实弹配额。",
                "下层拼凑的劣质改装件就不用拿了，只看标准军规品。",
            },
        };

        internal static void Register()
        {
            try
            {
                if (!_hooked)
                {
                    ModHook.OnModItemDirectoryInit += OnItemDirectoryInit;
                    _hooked = true;
                }
                RegisterIntoLiveDirectory();

                // 客户注册/热重载后刷新展示柜预测 UI 的展示名缓存，避免仍读到旧缓存名。
                try { StoreClientListDict.ClearDisplayNameCache(); }
                catch (Exception e) { FreyaLog.Error("ClearDisplayNameCache failed in FreyaWeapons.Register", e); }
            }
            catch (Exception e)
            {
                FreyaLog.Error("FreyaWeapons.Register failed", e);
            }
        }

        internal static void Unregister()
        {
            try
            {
                if (_hooked)
                {
                    ModHook.OnModItemDirectoryInit -= OnItemDirectoryInit;
                    _hooked = false;
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("FreyaWeapons.Unregister failed", e);
            }
        }

        private static void OnItemDirectoryInit(ModItemDirectory directory)
        {
            if (directory == null) return;
            _liveDir = directory;
            RegisterEntries(directory);
        }

        /// <summary>支持热重载或游戏启动后动态补注册进已激活的 ModItemDirectory。</summary>
        private static void RegisterIntoLiveDirectory()
        {
            ModItemDirectory dir = _liveDir;
            if (dir == null)
            {
                try { dir = UnityEngine.Object.FindObjectOfType<ModItemDirectory>(); }
                catch { dir = null; }
                if (dir != null) _liveDir = dir;
            }
            if (dir != null && dir.factoryDictionary != null)
            {
                RegisterEntries(dir);
            }
        }

        private static void RegisterEntries(ModItemDirectory dir)
        {
            dir.Remove(IdVerdict);
            dir.Add(IdVerdict, CreateVerdictOriginal);

            dir.Remove(IdReplica);
            dir.Add(IdReplica, CreateVerdictReplica);

            dir.Remove(IdReplicaChip);
            dir.Add(IdReplicaChip, CreateVerdictReplicaChip);

            FreyaLog.Info("custom items registered: " + IdVerdict + ", " + IdReplica + ", " + IdReplicaChip);
        }

        internal static bool IsVerdictFamily(GameItem item)
        {
            return item != null && (item.IsID(IdVerdict) || item.IsID(IdReplica));
        }

        /// <summary>
        /// 构造“裁决”定制重型左轮（孤品真品）。
        /// 注意：DirectoryMaster.Item() 工厂内绝不能预塞子物品（会被警告清空），预装配件统一在 SpawnGiftedVerdict() 完成。
        /// </summary>
        private static GameItem CreateVerdictOriginal()
        {
            GameItem gun = BuildRevolverPlatform(
                spriteKey: SpriteVerdict,
                displayName: "“裁决”定制重型左轮",
                shortDesc: "柯涅尔精密工坊手工配平的10毫米象牙白战术左轮。框架蚀刻白蔷薇暗纹，预留全套军规皮卡汀尼导轨与枪口螺纹接口。",
                flavor: "“研发中心只认测试台数据，外环防区只看谁的弹着点更准。”",
                unitValue: 920L,
                firepower: 88,
                style: 85,
                reliability: 82,
                recoil: 68,
                ergonomics: 76,
                accuracy: 84,
                caliber: 10,
                repairability: 85,
                condition: ItemFeatureList.EquipmentCondition.Excellent);
            return gun;
        }

        /// <summary>
        /// 构造“裁决”制式左轮（3D 打印商业出货版）。
        /// 高材料成本对应 580₵ 高基础估值；带 WEAPON + FIREARM + MIDLINE 类型，
        /// 雇佣兵、私人安保承包商、防身买家与武器订单客户均高预算收购。
        /// </summary>
        private static GameItem CreateVerdictReplica()
        {
            GameItem gun = BuildRevolverPlatform(
                spriteKey: SpriteReplica,
                displayName: "“裁决”制式左轮",
                shortDesc: "按柯涅尔工坊授权CAD图纸打印组装的商业制式左轮。省去了手工雕花与私人配重校准，保留了完整的战术导轨扩展性。",
                flavor: "无序列号外勤批次，结构紧凑、维护便捷，在私人防务承包商圈子里流通极广。",
                unitValue: 580L,
                firepower: 56,
                style: 62,
                reliability: 60,
                recoil: 52,
                ergonomics: 58,
                accuracy: 62,
                caliber: 10,
                repairability: 78,
                condition: ItemFeatureList.EquipmentCondition.Good);
            return gun;
        }

        private static GameItem BuildRevolverPlatform(
            string spriteKey,
            string displayName,
            string shortDesc,
            string flavor,
            long unitValue,
            int firepower,
            int style,
            int reliability,
            int recoil,
            int ergonomics,
            int accuracy,
            int caliber,
            int repairability,
            ItemFeatureList.EquipmentCondition condition)
        {
            var tuple = GunModHelper.CreateGunModWindow();
            PixelWindow window = tuple.Item1;
            GameSlotInventory stockSlot = tuple.Item2;
            GameSlotInventory railSlot = tuple.Item3;
            // tuple.Item4 为弹匣槽：左轮采用转轮供弹，不启用弹匣槽以免在握把下方叠出突兀直弹匣
            GameSlotInventory underbarrelSlot = tuple.Item5;
            GameSlotInventory barrelSlot = tuple.Item6;
            GameSlotInventory special1 = tuple.Item7;
            GameSlotInventory special2 = tuple.Item8;
            GameSlotInventory special3 = tuple.Item9;

            GameItem item = ItemDirectory.CreateEmptyItem()
                .SetContentWindow(window)
                .SetSpriteAndShapeFromMod(FreyaModCore.ModId, spriteKey);

            // 经验库坑 #49 兜底：贴图未命中时显式声明 4x3 L 形占格，避免物品在背包里没有合法形状。
            try
            {
                if (!item.useSpriteFromMod)
                {
                    item.SetShape(new GridShapeBuilder()
                        .SetData(new byte[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0 }, 4));
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("BuildRevolverPlatform fallback SetShape failed", e);
            }

            item.name = displayName;
            item.shortDescription = shortDesc;
            item.flavorText = flavor;
            item.EnableManufacturer("meridian");
            item.SetValue(unitValue);

            item.SetGameItemType("WEAPON");
            item.SetGameItemType("FIREARM");
            item.SetGameItemType("MIDLINE");

            ContrabandHelper.InitContrabandItem(item, 2);
            AudioHelper.InitGun(item);

            // 使用 10mm 重型手枪弹口径并开启 moddable: true（自动打上 ADV_GUN_TAG 与 MODDABLE 类型）
            GunHelper.InitGun(item, firepower, style, reliability, recoil, ergonomics, accuracy,
                caliber: caliber, repairbility: repairability, moddable: true);

            GunModHelper.EnableStockSlot(stockSlot);
            GunModHelper.EnableRailSlot(railSlot);
            GunModHelper.EnableBarrelSlot(barrelSlot);
            GunModHelper.EnableUnderbarrelSlot(underbarrelSlot);
            GunModHelper.EnableSpecialSlot(special1);
            GunModHelper.EnableSpecialSlot(special2);
            GunModHelper.EnableSpecialSlot(special3);

            GunHelper.SetEquipmentCondition(item, condition);
            return item;
        }

        /// <summary>
        /// 构造 3D打印机芯片（“裁决”制式左轮）。
        /// 配方造价：枪械零件 x4 + 金属锭 x2 + 通用电子元件 x1，打印工时 60，
        /// 无需苛刻 CNC 前置，任何拥有 3D 打印机的玩家均可投产高溢价制式左轮出售。
        /// </summary>
        private static GameItem CreateVerdictReplicaChip()
        {
            GameItem chip = ItemDirectory.CreateEmptyItem()
                .SetSpriteAndShapeFromMod(FreyaModCore.ModId, SpriteChip);

            // 经验库坑 #49：贴图未命中时也必须拥有合法 1x1 形状，显式声明占格。
            try
            {
                chip.SetShape(new GridShapeBuilder().SetDataFill(1, 1, 1));
            }
            catch (Exception e)
            {
                FreyaLog.Error("CreateVerdictReplicaChip SetShape failed", e);
            }

            chip.name = "3D打印机芯片（“裁决”制式左轮）";
            chip.shortDescription = "写入了“裁决”制式左轮全套公差数据的加密打印芯片。备齐枪械零件、金属锭与通用电子元件即可在3D打印机中排产。";
            chip.unitValue = 520L;
            chip.EnableTag("PRINTER_CHIP_TAG");
            chip.EnableTag("IMPORTANT_TAG");

            var reqs = new List<(string itemID, int count)>
            {
                ("gun_part", 4),
                ("metal_ingot", 2),
                ("common_electronic", 1),
            };
            MachineProgressHelper.SetAdditionalRequiredItems(chip, reqs);
            MachineProgressHelper.InitProgressSourceItem(chip, 60, IdReplica, useDefaultTooltip: true, targetItemCount: 1);
            AudioHelper.InitSmallModule(chip);
            return chip;
        }

        /// <summary>生成 B7A 结局赠送的满配“裁决”定制重型左轮。</summary>
        internal static GameItem SpawnGiftedVerdict()
        {
            RegisterIntoLiveDirectory();
            GameItem gun = null;
            try
            {
                if (DirectoryMaster.Has<GameItem>(IdVerdict))
                {
                    gun = DirectoryMaster.Item(IdVerdict);
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SpawnGiftedVerdict DirectoryMaster.Item failed", e);
            }

            if (gun == null) return null;

            string[] factoryMods = { "rds", "laser2", "match_barrel", "internal_springs_improved" };
            for (int i = 0; i < factoryMods.Length; i++)
            {
                try { PreBuiltItemHelper.FitGunMod(gun, factoryMods[i]); }
                catch (Exception e) { FreyaLog.Error("SpawnGiftedVerdict fit mod failed: " + factoryMods[i], e); }
            }
            try { GunHelper.UpdateCurrentGunStats(gun); }
            catch { }
            return gun;
        }

        /// <summary>生成剧情线通关赠送（或电话补领）的“裁决”制式左轮 3D 打印芯片。</summary>
        internal static GameItem SpawnReplicaChip()
        {
            RegisterIntoLiveDirectory();
            try
            {
                if (DirectoryMaster.Has<GameItem>(IdReplicaChip))
                {
                    return DirectoryMaster.Item(IdReplicaChip);
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SpawnReplicaChip failed", e);
            }
            return null;
        }

        /// <summary>
        /// 创建并返回「防务采购专员」专属客户。
        /// 该客户仅在“裁决”真品陈列于展示柜时被吸引，预算极高，专收枪支、弹药、防具。
        /// </summary>
        internal static StoreClient CreateArmsConnoisseur()
        {
            StoreClient storeClient = new StoreClient();
            storeClient.identifier = IdArmsConnoisseur;
            storeClient.displayName = "防务采购专员";
            storeClient.spriteName = SpriteDict.GetRandomMercSpriteName();
            storeClient.clientFaction = "FACTION_UPPER_LEVEL";

            try
            {
                StoreClientFactionSetup.InitUpperLevelCitizen(storeClient);
            }
            catch (Exception e)
            {
                FreyaLog.Error("InitUpperLevelCitizen failed for ArmsConnoisseur", e);
            }

            storeClient.SetBudget(680 + RNG.GetRandomInt(0, 260) + (StoreStation.Instance != null ? StoreStation.Instance.dayCounter : 1) * 3);
            storeClient.AddBasicCheck();
            storeClient.clientIntent = StoreClient.ClientIntent.BUY;
            storeClient.clientBuyingTagList.Add("WEAPON");
            storeClient.clientBuyingTagList.Add("FIREARM");
            storeClient.clientBuyingTagList.Add("AMMUNITION");
            storeClient.clientBuyingTagList.Add("ARMOR");

            // 随机三选一冷峻行家开场白（挂在 mainDialogue 链表上，严禁出现阿拉伯数字与具体金额）
            string[] introLines = GetRandomArmsConnoisseurIntro();
            if (introLines != null && introLines.Length > 0)
            {
                Dialogue cur = storeClient.mainDialogue.SetText(storeClient.displayName, introLines[0]);
                for (int i = 1; i < introLines.Length; i++)
                {
                    cur = cur.NextDialogue().SetText(storeClient.displayName, introLines[i]);
                }
            }

            storeClient.willAcceptItem = (GameItem targetItem) =>
            {
                if (targetItem == null) return false;
                if (targetItem.IsGameItemType("MAKESHIFT") || targetItem.IsGameItemType("HOUSEHOLD_GOOD")) return false;
                return targetItem.IsGameItemType("WEAPON") || targetItem.IsGameItemType("FIREARM") ||
                       targetItem.IsGameItemType("AMMUNITION") || targetItem.IsGameItemType("ARMOR") ||
                       targetItem.IsTag("WEAPON") || targetItem.IsTag("AMMUNITION") || targetItem.IsTag("ARMOR");
            };

            storeClient.onItemAddedToWeighted = (GameItem targetItem) =>
            {
                Dialogue d = new Dialogue();
                if (targetItem != null && storeClient.willAcceptItem(targetItem))
                {
                    d.SetText(storeClient.displayName, ArmsConnoisseurAcceptLine);
                }
                else
                {
                    d.SetText(storeClient.displayName, ArmsConnoisseurRejectLine);
                }
                if (DialogUIManager.Instance != null) DialogUIManager.Instance.StartDialogue(d);
            };

            storeClient.AddBasicDialog();
            storeClient.CompleteClientCreation();
            return storeClient;
        }

        private static string[] GetRandomArmsConnoisseurIntro()
        {
            if (ArmsConnoisseurIntroSets == null || ArmsConnoisseurIntroSets.Length == 0) return null;
            int roll = RNG.GetRandomInt(0, ArmsConnoisseurIntroSets.Length - 1);
            if (roll < 0 || roll >= ArmsConnoisseurIntroSets.Length) roll = 0;
            return ArmsConnoisseurIntroSets[roll];
        }

        /// <summary>
        /// 检查展示柜中是否陈列指定 ID 的物品。
        /// </summary>
        internal static bool ShowcaseContains(string itemId)
        {
            try
            {
                if (EmporiumEntry.Instance?.showcaseElement?.childItems == null) return false;
                foreach (GameItem child in EmporiumEntry.Instance.showcaseElement.childItems)
                {
                    if (child != null && child.IsID(itemId)) return true;
                }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// 检查当前玩家是否满足持枪/枪匠条件（用于展示柜吸引加成）。
        /// </summary>
        internal static bool PlayerMeetsGunCondition()
        {
            try
            {
                return PlayerStore.Instance != null &&
                       (PlayerStore.Instance.IsGunsmithStart() || !PermitHelper.IsNoGunPermit());
            }
            catch { }
            return false;
        }
    }

    // =========================================================================
    // Harmony 补丁组：全配件白名单解锁 + 像素级视觉图层偏移 + 网格形状扩展 + 拆解返还
    // 铁律：所有补丁方法体 100% 包裹 try/catch，异常只落日志，绝不冒泡回原版 UI / 渲染调用链。
    // =========================================================================

    /// <summary>
    /// 解锁原版锁死白名单的配件，使孤品真品与制式左轮可以合法安装加长枪管、前握把、枪托、短枪托与快慢机。
    /// </summary>
    [HarmonyPatch(typeof(GunModHelper), "AllowOnlyWeapon")]
    internal static class GunModHelperAllowOnlyWeaponPatch
    {
        private static void Prefix(ref string[] weaponIds, GameItem item)
        {
            try
            {
                if (weaponIds == null || item == null) return;
                // 弹匣类配件不往左轮上扩白名单（左轮无弹匣槽）
                if (item.IsTag("MOD_MAGAZINE_TAG")) return;

                // 幂等判断必须逐 id 做，不能"看到真品就整体早退"：
                // 若有别的模组/原版数据只把 freya_verdict 加进了白名单，
                // 旧写法会让 freya_verdict_replica 永远补不进去，复刻品就装不上任何配件。
                bool hasVerdict = false, hasReplica = false;
                for (int i = 0; i < weaponIds.Length; i++)
                {
                    if (weaponIds[i] == FreyaWeapons.IdVerdict) hasVerdict = true;
                    else if (weaponIds[i] == FreyaWeapons.IdReplica) hasReplica = true;
                }
                if (hasVerdict && hasReplica) return;

                int add = (hasVerdict ? 0 : 1) + (hasReplica ? 0 : 1);
                string[] expanded = new string[weaponIds.Length + add];
                Array.Copy(weaponIds, expanded, weaponIds.Length);
                int p = weaponIds.Length;
                if (!hasVerdict) expanded[p++] = FreyaWeapons.IdVerdict;
                if (!hasReplica) expanded[p++] = FreyaWeapons.IdReplica;
                weaponIds = expanded;
            }
            catch (Exception e)
            {
                FreyaLog.Error("AllowOnlyWeapon patch failed", e);
            }
        }
    }

    // ---- 顶导轨瞄具（不改变背包占格，仅叠加像素精灵） ------------------------

    [HarmonyPatch(typeof(GunModDirectory), "SetRDSMod")]
    internal static class VerdictSetRDSModPatch
    {
        private static void Postfix(GameItem parent, List<ItemSpriteModifier> list)
        {
            try
            {
                if (FreyaWeapons.IsVerdictFamily(parent) && list != null)
                {
                    list.Add(new ItemSpriteModifier(
                        RenderHandler.LoadFromAtlas("Items/items_mod", "rds_view2"),
                        new Vector2(24f, 6f)));
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetRDSMod patch failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(GunModDirectory), "SetMakeshiftRDSMod")]
    internal static class VerdictSetMakeshiftRDSModPatch
    {
        private static void Postfix(GameItem parent, List<ItemSpriteModifier> list)
        {
            try
            {
                if (FreyaWeapons.IsVerdictFamily(parent) && list != null)
                {
                    list.Add(new ItemSpriteModifier(
                        RenderHandler.LoadFromAtlas("Items/items_mod", "rds_makeshift_view"),
                        new Vector2(24f, 14f)));
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetMakeshiftRDSMod patch failed", e);
            }
        }
    }

    // ---- 枪口配件（向右扩展格子 + 精确对齐 y=9..16 枪口轴线） ----------------

    [HarmonyPatch(typeof(GunModDirectory), "SetSilencerModShape")]
    internal static class VerdictSetSilencerModShapePatch
    {
        private static void Postfix(GameItem parent, GameItem item, ref GridShapeBuilder __result)
        {
            try
            {
                if (__result == null && FreyaWeapons.IsVerdictFamily(parent) && item != null)
                {
                    __result = new GridShapeBuilder()
                        .SetDataFill(item.modifiedShape.width, item.modifiedShape.height, 1)
                        .SetTransform(4, 0, flipped: false, 0);
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetSilencerModShape patch failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(GunModDirectory), "SetSilencerMod")]
    internal static class VerdictSetSilencerModPatch
    {
        private static void Postfix(GameItem parent, List<ItemSpriteModifier> list)
        {
            try
            {
                if (FreyaWeapons.IsVerdictFamily(parent) && list != null)
                {
                    list.Add(new ItemSpriteModifier(
                        RenderHandler.LoadFromAtlas("Items/items_mod", "silencer_view"),
                        new Vector2(63f, -5f)));
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetSilencerMod patch failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(GunModDirectory), "SetSilencerAdvShape")]
    internal static class VerdictSetSilencerAdvShapePatch
    {
        private static void Postfix(GameItem parent, GameItem item, ref GridShapeBuilder __result)
        {
            try
            {
                if (__result == null && FreyaWeapons.IsVerdictFamily(parent) && item != null)
                {
                    __result = new GridShapeBuilder()
                        .SetDataFill(item.modifiedShape.width, item.modifiedShape.height, 1)
                        .SetTransform(4, 0, flipped: false, 0);
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetSilencerAdvShape patch failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(GunModDirectory), "SetSilencerAdvMod")]
    internal static class VerdictSetSilencerAdvModPatch
    {
        private static void Postfix(GameItem parent, List<ItemSpriteModifier> list)
        {
            try
            {
                if (FreyaWeapons.IsVerdictFamily(parent) && list != null)
                {
                    list.Add(new ItemSpriteModifier(
                        RenderHandler.LoadFromAtlas("Items/items_mod", "silencer2_view"),
                        new Vector2(63f, -5f)));
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetSilencerAdvMod patch failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(GunModDirectory), "SetSilencerMakeshiftShape")]
    internal static class VerdictSetSilencerMakeshiftShapePatch
    {
        private static void Postfix(GameItem parent, GameItem item, ref GridShapeBuilder __result)
        {
            try
            {
                if (__result == null && FreyaWeapons.IsVerdictFamily(parent) && item != null)
                {
                    __result = new GridShapeBuilder()
                        .SetDataFill(item.modifiedShape.width, item.modifiedShape.height, 1)
                        .SetTransform(4, 0, flipped: false, 0);
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetSilencerMakeshiftShape patch failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(GunModDirectory), "SetSilencerMakeshiftMod")]
    internal static class VerdictSetSilencerMakeshiftModPatch
    {
        private static void Postfix(GameItem parent, List<ItemSpriteModifier> list)
        {
            try
            {
                if (FreyaWeapons.IsVerdictFamily(parent) && list != null)
                {
                    list.Add(new ItemSpriteModifier(
                        RenderHandler.LoadFromAtlas("Items/items_mod", "bottle_view"),
                        new Vector2(63f, -4f)));
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetSilencerMakeshiftMod patch failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(GunModDirectory), "SetCompensatorShape")]
    internal static class VerdictSetCompensatorShapePatch
    {
        private static void Postfix(GameItem parent, GameItem item, ref GridShapeBuilder __result)
        {
            try
            {
                if (__result == null && FreyaWeapons.IsVerdictFamily(parent) && item != null)
                {
                    __result = new GridShapeBuilder()
                        .SetDataFill(item.modifiedShape.width, item.modifiedShape.height, 1)
                        .SetTransform(4, 0, flipped: false, 0);
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetCompensatorShape patch failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(GunModDirectory), "SetCompensatorMod")]
    internal static class VerdictSetCompensatorModPatch
    {
        private static void Postfix(GameItem parent, List<ItemSpriteModifier> list)
        {
            try
            {
                if (FreyaWeapons.IsVerdictFamily(parent) && list != null)
                {
                    list.Add(new ItemSpriteModifier(
                        RenderHandler.LoadFromAtlas("Items/items_mod", "compensator_view"),
                        new Vector2(63f, -6f)));
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetCompensatorMod patch failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(GunModDirectory), "SetBarrelShape")]
    internal static class VerdictSetBarrelShapePatch
    {
        private static void Postfix(GameItem parent, GameItem item, ref GridShapeBuilder __result)
        {
            try
            {
                if (__result == null && FreyaWeapons.IsVerdictFamily(parent) && item != null)
                {
                    __result = new GridShapeBuilder()
                        .SetDataFill(item.modifiedShape.width, item.modifiedShape.height, 1)
                        .SetTransform(4, 0, flipped: false, 0);
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetBarrelShape patch failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(GunModDirectory), "SetBarrelMod")]
    internal static class VerdictSetBarrelModPatch
    {
        private static void Postfix(GameItem parent, List<ItemSpriteModifier> list)
        {
            try
            {
                if (FreyaWeapons.IsVerdictFamily(parent) && list != null)
                {
                    list.Add(new ItemSpriteModifier(
                        RenderHandler.LoadFromAtlas("Items/items_mod", "barrel_view"),
                        new Vector2(63f, -5f)));
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetBarrelMod patch failed", e);
            }
        }
    }

    // ---- 下导轨配件（激光指示器 & 垂直前握把） ------------------------------

    [HarmonyPatch(typeof(GunModDirectory), "SetLaserMod")]
    internal static class VerdictSetLaserModPatch
    {
        private static void Postfix(GameItem parent, List<ItemSpriteModifier> list)
        {
            try
            {
                if (FreyaWeapons.IsVerdictFamily(parent) && list != null)
                {
                    list.Add(new ItemSpriteModifier(
                        RenderHandler.LoadFromAtlas("Items/items_mod", "laser_view"),
                        new Vector2(42f, -21f)));
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetLaserMod patch failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(GunModDirectory), "SetLaser2Mod")]
    internal static class VerdictSetLaser2ModPatch
    {
        private static void Postfix(GameItem parent, List<ItemSpriteModifier> list)
        {
            try
            {
                if (FreyaWeapons.IsVerdictFamily(parent) && list != null)
                {
                    list.Add(new ItemSpriteModifier(
                        RenderHandler.LoadFromAtlas("Items/items_mod", "laser2_view"),
                        new Vector2(42f, -21f)));
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetLaser2Mod patch failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(GunModDirectory), "SetLaserToyMod")]
    internal static class VerdictSetLaserToyModPatch
    {
        private static void Postfix(GameItem parent, List<ItemSpriteModifier> list)
        {
            try
            {
                if (FreyaWeapons.IsVerdictFamily(parent) && list != null)
                {
                    list.Add(new ItemSpriteModifier(
                        RenderHandler.LoadFromAtlas("Items/items_mod", "laser_toy_view"),
                        new Vector2(36f, -17f)));
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetLaserToyMod patch failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(GunModDirectory), "SetGripShape")]
    internal static class VerdictSetGripShapePatch
    {
        private static void Postfix(GameItem parent, GameItem item, ref GridShapeBuilder __result)
        {
            try
            {
                // 前握把落在右下原本空缺的两格内，把 L 形补成完整 4x3 矩形
                if (__result == null && FreyaWeapons.IsVerdictFamily(parent) && item != null)
                {
                    __result = new GridShapeBuilder()
                        .SetDataFill(2, 2, 1)
                        .SetTransform(2, 1, flipped: false, 0);
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetGripShape patch failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(GunModDirectory), "SetGripMod")]
    internal static class VerdictSetGripModPatch
    {
        private static void Postfix(GameItem parent, List<ItemSpriteModifier> list)
        {
            try
            {
                if (FreyaWeapons.IsVerdictFamily(parent) && list != null)
                {
                    list.Add(new ItemSpriteModifier(
                        RenderHandler.LoadFromAtlas("Items/items_mod", "grip_view"),
                        new Vector2(36f, -18f)));
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetGripMod patch failed", e);
            }
        }
    }

    // ---- 枪托配件（向左扩展格子 + priority -1 置于握把后层自然衔接） ---------

    [HarmonyPatch(typeof(GunModDirectory), "SetStockShape")]
    internal static class VerdictSetStockShapePatch
    {
        private static void Postfix(GameItem parent, GameItem item, ref GridShapeBuilder __result)
        {
            try
            {
                if (__result == null && FreyaWeapons.IsVerdictFamily(parent) && item != null)
                {
                    __result = new GridShapeBuilder()
                        .SetDataFill(item.modifiedShape.width, item.modifiedShape.height + 1, 1)
                        .SetTransform(-2, 0, flipped: false, 0);
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetStockShape patch failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(GunModDirectory), "SetStockMod")]
    internal static class VerdictSetStockModPatch
    {
        private static void Postfix(GameItem parent, List<ItemSpriteModifier> list)
        {
            try
            {
                if (FreyaWeapons.IsVerdictFamily(parent) && list != null)
                {
                    list.Add(new ItemSpriteModifier(
                        RenderHandler.LoadFromAtlas("Items/items_mod", "stock_view"),
                        new Vector2(-32f, -6f), 0, isFlipped: false, priority: -1));
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetStockMod patch failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(GunModDirectory), "SetShortStockShape")]
    internal static class VerdictSetShortStockShapePatch
    {
        private static void Postfix(GameItem parent, GameItem item, ref GridShapeBuilder __result)
        {
            try
            {
                if (__result == null && FreyaWeapons.IsVerdictFamily(parent) && item != null)
                {
                    __result = new GridShapeBuilder()
                        .SetDataFill(item.modifiedShape.width, item.modifiedShape.height + 1, 1)
                        .SetTransform(-1, 0, flipped: false, 0);
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetShortStockShape patch failed", e);
            }
        }
    }

    [HarmonyPatch(typeof(GunModDirectory), "SetShortStockMod")]
    internal static class VerdictSetShortStockModPatch
    {
        private static void Postfix(GameItem parent, List<ItemSpriteModifier> list)
        {
            try
            {
                if (FreyaWeapons.IsVerdictFamily(parent) && list != null)
                {
                    list.Add(new ItemSpriteModifier(
                        RenderHandler.LoadFromAtlas("Items/items_mod", "short_stock_view"),
                        new Vector2(-18f, -6f), 0, isFlipped: false, priority: -1));
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("SetShortStockMod patch failed", e);
            }
        }
    }

    // ---- 拆解返还零件（防止玩家在枪匠台误拆孤品/制式左轮时零产出吞没） ----------

    [HarmonyPatch(typeof(GunHelper), "DisassembleWeapon")]
    internal static class VerdictDisassembleWeaponPatch
    {
        private static void Prefix(GameItem targetItem, out GameInventory __state)
        {
            __state = null;
            try
            {
                // 读档恢复阶段（子物品校验 / 形状重建）禁止创建新对象与查询工厂。
                if (SaveManager.IsDecoding) return;
                if (FreyaWeapons.IsVerdictFamily(targetItem) && targetItem.IsTag("ADV_GUN_TAG"))
                {
                    __state = targetItem.parentInventory;
                }
            }
            catch (Exception e)
            {
                __state = null;
                FreyaLog.Error("VerdictDisassembleWeaponPatch.Prefix failed", e);
            }
        }

        private static void Postfix(GameItem targetItem, GameInventory __state)
        {
            try
            {
                // 读档恢复阶段禁止调用 DirectoryMaster.Item 生成零件。
                if (SaveManager.IsDecoding) return;
                if (__state == null || targetItem == null) return;
                int parts = targetItem.IsID(FreyaWeapons.IdVerdict) ? 6 : 5;
                for (int i = 0; i < parts; i++)
                {
                    GraphUtils.EmporiumTryAdd(__state, DirectoryMaster.Item("gun_part"));
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("VerdictDisassembleWeaponPatch failed", e);
            }
        }
    }

    // =========================================================================
    // Harmony 补丁组：展示柜隐藏吸客效果
    // =========================================================================

    /// <summary>
    /// 当“裁决”孤品真品（或制式左轮）陈列于展示柜时，向客流预测结果追加高概率吸引项。
    /// 真品：权重 75 吸引「防务采购专员」 + 权重 60 吸引原版「私人安保承包商」。
    /// 制式左轮：权重 35 吸引原版「私人安保承包商」。
    /// </summary>
    [HarmonyPatch(typeof(ShowcaseHelper), "GetDisplayCasePrediction")]
    internal static class ShowcaseHelperGetDisplayCasePredictionPatch
    {
        private static void Postfix(ref List<(string, int, string)> __result)
        {
            try
            {
                if (__result == null) __result = new List<(string, int, string)>();

                // 玩家必须满足持枪/枪匠条件，否则不触发特殊吸引
                if (!FreyaWeapons.PlayerMeetsGunCondition()) return;

                if (FreyaWeapons.ShowcaseContains(FreyaWeapons.IdVerdict))
                {
                    // 添加「防务采购专员」
                    if (!__result.Exists(x => x.Item1 == FreyaWeapons.IdArmsConnoisseur))
                    {
                        __result.Add((FreyaWeapons.IdArmsConnoisseur,
                            FreyaWeapons.VerdictConnoisseurWeight, FreyaWeapons.IdVerdict));
                    }
                    // 添加原版私人安保承包商
                    if (!__result.Exists(x => x.Item1 == "privateSecurityContractor"))
                    {
                        __result.Add(("privateSecurityContractor",
                            FreyaWeapons.VerdictSecurityWeight, FreyaWeapons.IdVerdict));
                    }
                }
                else if (FreyaWeapons.ShowcaseContains(FreyaWeapons.IdReplica))
                {
                    // 制式左轮提供温和吸客加成
                    if (!__result.Exists(x => x.Item1 == "privateSecurityContractor"))
                    {
                        __result.Add(("privateSecurityContractor",
                            FreyaWeapons.ReplicaSecurityWeight, FreyaWeapons.IdReplica));
                    }
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("ShowcaseHelperGetDisplayCasePredictionPatch failed", e);
            }
        }
    }

    /// <summary>
    /// 当“裁决”孤品真品陈列于展示柜时，直接提升店铺吸引力；制式左轮则提供小幅加成。
    /// 真品 +120 点，制式左轮 +45 点（仅当无真品时），让每日总客流量也实打实增加。
    /// </summary>
    [HarmonyPatch(typeof(PlayerStore), "GetCurrentStoreAttractiveness")]
    internal static class PlayerStoreGetCurrentStoreAttractivenessPatch
    {
        private static void Postfix(ref int __result)
        {
            try
            {
                if (FreyaWeapons.ShowcaseContains(FreyaWeapons.IdVerdict))
                {
                    __result += FreyaWeapons.VerdictAttractivenessBonus;
                }
                else if (FreyaWeapons.ShowcaseContains(FreyaWeapons.IdReplica))
                {
                    __result += FreyaWeapons.ReplicaAttractivenessBonus;
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("PlayerStoreGetCurrentStoreAttractivenessPatch failed", e);
            }
        }
    }
}
