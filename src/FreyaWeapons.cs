using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DeepSpacePawn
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
        internal const string ArmsConnoisseurAcceptLine = "成色和手感都没毛病，这件我要了。";
        /// <summary>「防务采购专员」拒收台词。</summary>
        internal const string ArmsConnoisseurRejectLine = "这种拼装杂牌我可不敢用，只收正规枪、护甲和子弹。";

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
                "路过瞥见你柜子里那把带白蔷薇的左轮了——柯涅尔工坊流出来的原型枪？",
                "能在下城区弄到她的私用测试枪，看来你路子比我想的硬。",
                "小队下周要进危险区，店里状态好的枪、护甲和子弹，我按上层的价收。",
            },
            new string[]
            {
                "柜子里那把“裁决”调得真漂亮，上层好几家防务公司的军械官都在找这批货。",
                "当铺里能摆出这种级别的货，你库里的实战装备肯定也差不了。",
                "把品相好的枪和子弹拿出来瞧瞧，合适的话我直接给现钱。",
            },
            new string[]
            {
                "冲着你柜里那把柯涅尔原型左轮进来的。有它镇店，我也懒得再打听你进货路子了。",
                "护航队明早就出发，我得赶紧补一批靠谱的枪、护甲和子弹。",
                "下城区那些拼凑的劣质货就别拿出来了，我只看军规正经货。",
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
                catch (Exception e) { DspLog.Error("ClearDisplayNameCache failed in FreyaWeapons.Register", e); }
            }
            catch (Exception e)
            {
                DspLog.Error("FreyaWeapons.Register failed", e);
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
                DspLog.Error("FreyaWeapons.Unregister failed", e);
            }
        }

        private static void OnItemDirectoryInit(ModItemDirectory directory)
        {
            if (ReferenceEquals(directory, null)) return;
            _liveDir = directory;
            RegisterEntries(directory);
        }

        internal static void EnsureRegisteredInLiveDirectory()
        {
            RegisterIntoLiveDirectory();
        }

        /// <summary>
        /// 始终向 DirectoryMaster 真正在册的 ModItemDirectory 注册（严禁写入未被收编的场景黑洞目录，
        /// 否则原版 Directory.Add 会触发 DirectoryMaster.Remove 把在册条目删空，导致读档/F7回档后打印出空物品）。
        /// </summary>
        private static void RegisterIntoLiveDirectory()
        {
            ModItemDirectory dir = DspHost.FindRegisteredModItemDirectory();
            if (ReferenceEquals(dir, null)) dir = _liveDir;
            if (!ReferenceEquals(dir, null) && dir.factoryDictionary != null)
            {
                _liveDir = dir;
                RegisterEntries(dir);
            }
        }

        private static void RegisterEntries(ModItemDirectory dir)
        {
            DspHost.RegisterItemFactory(dir, IdVerdict, CreateVerdictOriginal);
            DspHost.RegisterItemFactory(dir, IdReplica, CreateVerdictReplica);
            DspHost.RegisterItemFactory(dir, IdReplicaChip, CreateVerdictReplicaChip);

            DspLog.Info("custom items registered: " + IdVerdict + ", " + IdReplica + ", " + IdReplicaChip);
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
                shortDesc: "柯涅尔精密工坊手工配重的 10 毫米象牙白战术左轮。枪身刻着白蔷薇暗纹，配有全套军规导轨与枪口螺纹接口。",
                flavor: "“研发中心只看测试数据，到了外环防区，活下来的只看谁打得准。”",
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
                shortDesc: "按柯涅尔工坊授权图纸 3D 打印组装的量产版左轮。省去了手工雕花和私人配重，但保留了完整的导轨扩展性。",
                flavor: "无序列号外勤批次，结构紧凑、好保养，在私人防务圈子里很抢手。",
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
                .SetContentWindow(window);
            DspHost.ApplyModSpriteSafe(item, DspCore.ModId, spriteKey);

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
                DspLog.Error("BuildRevolverPlatform fallback SetShape failed", e);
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
            GameItem chip = ItemDirectory.CreateEmptyItem();
            DspHost.ApplyModSpriteSafe(chip, DspCore.ModId, SpriteChip);

            // 经验库坑 #49：贴图未命中时也必须拥有合法 1x1 形状，显式声明占格。
            try
            {
                chip.SetShape(new GridShapeBuilder().SetDataFill(1, 1, 1));
            }
            catch (Exception e)
            {
                DspLog.Error("CreateVerdictReplicaChip SetShape failed", e);
            }

            chip.name = "3D 打印机芯片（“裁决”制式左轮）";
            chip.shortDescription = "存有“裁决”制式左轮全套图纸的加密芯片。备齐枪械零件、金属锭和电子元件就能直接用 3D 打印机量产。";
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
                DspLog.Error("SpawnGiftedVerdict DirectoryMaster.Item failed", e);
            }

            if (gun == null) return null;

            string[] factoryMods = { "rds", "laser2", "match_barrel", "internal_springs_improved" };
            for (int i = 0; i < factoryMods.Length; i++)
            {
                try { PreBuiltItemHelper.FitGunMod(gun, factoryMods[i]); }
                catch (Exception e) { DspLog.Error("SpawnGiftedVerdict fit mod failed: " + factoryMods[i], e); }
            }
            GunHelper.UpdateCurrentGunStats(gun);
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
                DspLog.Error("SpawnReplicaChip failed", e);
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
                DspLog.Error("InitUpperLevelCitizen failed for ArmsConnoisseur", e);
            }

            storeClient.SetBudget(680 + RNG.GetRandomInt(0, 260) + (StoreStation.Instance != null ? StoreStation.Instance.dayCounter : 1) * 3);
            storeClient.AddBasicCheck();
            storeClient.clientIntent = StoreClient.ClientIntent.BUY;
            storeClient.clientBuyingTagList.Add("WEAPON");
            storeClient.clientBuyingTagList.Add("FIREARM");
            storeClient.clientBuyingTagList.Add("AMMUNITION");
            storeClient.clientBuyingTagList.Add("ARMOR");
            // 走原版一票否决字段拒收拼装杂牌（原版 IsClientBuyingThisItem 先判 clientBlackTagList 再判 clientBuyingTagList）
            storeClient.clientBlackTagList.Add("MAKESHIFT");
            storeClient.clientBlackTagList.Add("HOUSEHOLD_GOOD");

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
                if (targetItem != null && storeClient.IsClientBuyingThisItem(targetItem))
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
        /// 检查展示柜中是否陈列指定 ID 的物品（走原版 ShowcaseHelper，天然兼容 Proper Signboards）。
        /// </summary>
        internal static bool ShowcaseContains(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || EmporiumEntry.Instance == null || EmporiumEntry.Instance.showcaseElement == null)
                return false;
            return ShowcaseHelper.GetShowCaseContainItemCount(itemId) > 0;
        }

        /// <summary>
        /// 检查当前玩家是否满足持枪/枪匠条件（用于展示柜吸引加成）。
        /// </summary>
        internal static bool PlayerMeetsGunCondition()
        {
            PlayerStore store = DspHost.Store;
            return store != null && (store.IsGunsmithStart() || !PermitHelper.IsNoGunPermit());
        }
    }

}
