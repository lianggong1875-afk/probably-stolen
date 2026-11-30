using System;
using HarmonyLib;
using UnityEngine;

namespace DeepSpacePawn
{
    /// <summary>
    /// 伞萝萝与塞壬的专属定制道具注册中心（零能力）：
    ///
    /// 一、伞萝萝专属（可爱猫娘主题涂装，全部非违禁）：
    ///   1. shuangluoluo_master_keycard —— 「星猫频段万能卡」：
    ///      非违禁、可重复使用的多频段覆写卡，可开启原版全部封锁补给箱与伞萝萝 4 款清仓箱。
    ///   2. shuangluoluo_crate_sec / eng / med / ser —— 「星猫封标·防务/工程/医研/勤务清仓箱」：
    ///      保留原版对应部门锁 ID（LOCK_ID_SEC / ENG / MED / SER），既可用原版对应钥匙卡开，
    ///      也可用伞萝萝的万能卡开；自身与箱内货品均严格过滤违禁品，且高价值货品出率高于原版箱。
    ///
    /// 二、塞壬专属（深海精滤主题）：
    ///   3. siren_tidal_filter —— 「海渊潮汐分子滤芯」：
    ///      保留高级滤水器的周期自净恢复效果（耐久 500，每周期 +55），
    ///      并将 FILTER_SIZE_TAG 下探至 11（原版高级滤水器为 22），可截留粒径 12 的重金属微粒而不阻水(10)。
    ///   4. siren_chelation_tablet —— 「海渊螯合净水片」：
    ///      投入盛水容器后定向吸附溶解态重金属（heavy_metal），大幅降低重金属污染且无余氯残留。
    ///   5. siren_chelation_tablet_box —— 「海渊螯合净水片盒」：
    ///      1×9 专用防水片盒，可满装 9 枚海渊螯合净水片。
    ///
    /// 引擎铁律：
    ///   · ModItemDirectory 工厂内只构造空容器壳，不预塞子物品（读档反序列化时引擎会自行还原内容物）；
    ///   · 预填充箱子与满盒药片统一通过 SpawnFilledShuangluoluoCrate / SpawnFullChelationTabletBox 生成。
    /// </summary>
    internal static class DspExclusiveItems
    {
        // ---- 伞萝萝道具 ID ----
        internal const string IdMasterKeycard = "shuangluoluo_master_keycard";
        internal const string IdCrateSec = "shuangluoluo_crate_sec";
        internal const string IdCrateEng = "shuangluoluo_crate_eng";
        internal const string IdCrateMed = "shuangluoluo_crate_med";
        internal const string IdCrateSer = "shuangluoluo_crate_ser";

        internal static readonly string[] AllCrateIds =
        {
            IdCrateSec, IdCrateEng, IdCrateMed, IdCrateSer,
        };

        // ---- 塞壬道具 ID ----
        internal const string IdTidalFilter = "siren_tidal_filter";
        internal const string IdChelationTablet = "siren_chelation_tablet";
        internal const string IdChelationTabletBox = "siren_chelation_tablet_box";

        // ---- 模组私有标签 ----
        internal const string TagShuangluoluoCrate = "DSP_SHUANGLUOLUO_CRATE";
        internal const string TagChelationTablet = "DSP_CHELATION_TABLET";

        // ---- 塞壬数值常量 ----
        /// <summary>粒径 11：高于水(10)，低于重金属(12)，可截留重金属及以上全部颗粒。</summary>
        internal const int TidalFilterSize = 11;
        internal const int TidalFilterMaxDurability = 500;
        internal const int TidalFilterCycleRecover = 55;
        /// <summary>单枚螯合净水片最大重金属吸附量（微升；原版净水片去微生物为 75000）。</summary>
        internal const int ChelationHeavyMetalRemoveUL = 200000;

        // ---- 降级网格占位（仅当贴图未加载时兜底） ----
        private static readonly byte[] Shape2x1 = { 1, 1 };
        private static readonly byte[] Shape3x2 = { 1, 1, 1, 1, 1, 1 };
        private static readonly byte[] Shape2x2 = { 1, 1, 1, 1 };
        private static readonly byte[] Shape1x1 = { 1 };

        private static bool _hooked;
        private static ModItemDirectory _liveDir;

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
            }
            catch (Exception e)
            {
                DspLog.Error("DspExclusiveItems.Register failed", e);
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
                DspLog.Error("DspExclusiveItems.Unregister failed", e);
            }
        }

        internal static void EnsureRegisteredInLiveDirectory()
        {
            RegisterIntoLiveDirectory();
        }

        private static void OnItemDirectoryInit(ModItemDirectory directory)
        {
            if (ReferenceEquals(directory, null)) return;
            _liveDir = directory;
            RegisterEntries(directory);
        }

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
            RegisterOne(dir, IdMasterKeycard, CreateMasterKeycard);
            RegisterOne(dir, IdCrateSec, CreateCrateSec);
            RegisterOne(dir, IdCrateEng, CreateCrateEng);
            RegisterOne(dir, IdCrateMed, CreateCrateMed);
            RegisterOne(dir, IdCrateSer, CreateCrateSer);
            RegisterOne(dir, IdTidalFilter, CreateTidalFilter);
            RegisterOne(dir, IdChelationTablet, CreateChelationTablet);
            RegisterOne(dir, IdChelationTabletBox, CreateChelationTabletBox);

            DspLog.Info("exclusive items registered (8): keycard, 4 crates, tidal_filter, chelation_tablet + box");
        }

        private static void RegisterOne(ModItemDirectory dir, string id, Func<GameItem> factory)
        {
            DspHost.RegisterItemFactory(dir, id, factory);
        }

        // =====================================================================
        // 一、伞萝萝：星猫频段万能卡
        // =====================================================================

        private static GameItem CreateMasterKeycard()
        {
            GameItem item = ItemDirectory.CreateEmptyItem();
            ApplyModSprite(item, IdMasterKeycard, Shape2x1, 2);
            item.name = "星猫频段万能卡";
            item.shortDescription = "伞萝萝自用的多频段覆写通行卡，卡面印着她的猫咪徽记。未列入站内管制清单，可反复刷开原版各部门封锁补给箱与她的上层清仓箱，使用后不会报废。";
            item.flavorText = "“上层区每换一次门禁加密，我就要多揣一张卡，干脆请工程师把全频段烧成同一张啦。”";
            item.SetGameItemType("ACCESS_CARD");
            item.SetGameItemType("LUXURY_ITEM");
            AudioHelper.InitPlasticCard(item);
            item.unitValue = 650L;

            item.maySelectSlotItemFunc = (GameItem _, GameInventory _, SlotMarker _) => true;
            item.canSelectSlotItemFunc = (GameItem _, GameInventory _, SlotMarker _) => true;
            item.mayItemTargetItemFunc = (GameItem s, GameItem t) =>
                s != null && t != null && GeneralHelper.IsItemOwned(s) && GeneralHelper.IsItemOwned(t) && LockHelper.IsLockedContainer(t);
            item.canItemTargetItemFunc = (GameItem s, GameItem t) =>
                s != null && t != null && GeneralHelper.IsItemOwned(s) && GeneralHelper.IsItemOwned(t) && LockHelper.IsLockedContainer(t);
            item.onItemTargetItemFunc = (GameItem s, GameItem t) =>
            {
                try
                {
                    if (t == null || !LockHelper.IsCurrentlyLocked(t))
                    {
                        PlayAudio(EmporiumAudioPlayer.Instance != null ? EmporiumAudioPlayer.Instance.audioNegativeTwoBeep : null);
                        return;
                    }
                    if (LockHelper.CanOpenLock(t, LockHelper.LOCK_ID_COMMAND))
                    {
                        PlayAudio(EmporiumAudioPlayer.Instance != null ? EmporiumAudioPlayer.Instance.audioClickClick : null);
                        // 特色：可反复使用，不销毁万能卡本身
                        LockHelper.UnlockContainer(t);
                    }
                    else
                    {
                        PlayAudio(EmporiumAudioPlayer.Instance != null ? EmporiumAudioPlayer.Instance.audioNegativeTwoBeep : null);
                    }
                }
                catch (Exception e)
                {
                    DspLog.Error("shuangluoluo master keycard unlock failed", e);
                }
            };
            return item;
        }

        // =====================================================================
        // 二、伞萝萝：4 款非违禁清仓箱（空壳工厂 + 预填充工厂）
        // =====================================================================

        private static GameItem CreateCrateSec()
        {
            return BuildCrateShell(
                spriteKey: IdCrateSec,
                baseName: "星猫封标·防务清仓箱",
                shortDesc: "贴着伞萝萝猫咪封签的上层防务清仓箱，已过民用安检并非管制违禁品。可用星猫频段万能卡或站内安保钥匙卡解锁，箱内常装有合法安防器械、转换器与能量币。",
                flavor: "“违禁的玩意窝早就挑出去了，里面都是过得了安检的靠谱防务件。”",
                lockId: LockHelper.LOCK_ID_SEC,
                unitValue: 220L);
        }

        private static GameItem CreateCrateEng()
        {
            return BuildCrateShell(
                spriteKey: IdCrateEng,
                baseName: "星猫封标·工程清仓箱",
                shortDesc: "贴着伞萝萝猫咪封签的上层工程清仓箱，已过民用安检并非管制违禁品。可用星猫频段万能卡或站内工程钥匙卡解锁，箱内常装有精密工装、能量核心与扩展组件。",
                flavor: "“上层工程舱换代清出来的备用件，拆开往往能翻到值钱的硬货。”",
                lockId: LockHelper.LOCK_ID_ENG,
                unitValue: 230L);
        }

        private static GameItem CreateCrateMed()
        {
            return BuildCrateShell(
                spriteKey: IdCrateMed,
                baseName: "星猫封标·医研清仓箱",
                shortDesc: "贴着伞萝萝猫咪封签的上层医研清仓箱，已过民用安检并非管制违禁品。可用星猫频段万能卡或站内医疗钥匙卡解锁，箱内常装有合法医用器械、常规药剂与香氛精品。",
                flavor: "“药检单齐全的干净箱子，上层诊所清库存时顺手打包带下来的。”",
                lockId: LockHelper.LOCK_ID_MED,
                unitValue: 215L);
        }

        private static GameItem CreateCrateSer()
        {
            return BuildCrateShell(
                spriteKey: IdCrateSer,
                baseName: "星猫封标·勤务清仓箱",
                shortDesc: "贴着伞萝萝猫咪封签的上层勤务清仓箱，已过民用安检并非管制违禁品。可用星猫频段万能卡或站内勤务钥匙卡解锁，箱内常装有净水器材、上层生活精品与能量币。",
                flavor: "“后勤补给舱最容易塞进高档日用品和净水部件，开箱不亏。”",
                lockId: LockHelper.LOCK_ID_SER,
                unitValue: 215L);
        }

        private static GameItem BuildCrateShell(
            string spriteKey,
            string baseName,
            string shortDesc,
            string flavor,
            string lockId,
            long unitValue)
        {
            var tuple = DirectoryUtils.CreateInventoryWindow(7, 5);
            PixelWindow window = tuple.Item1;
            GameInventory inv = tuple.Item2;

            GameItem crate = ItemDirectory.CreateEmptyItem().SetContentWindow(window);
            ApplyModSprite(crate, spriteKey, Shape3x2, 3);

            string sealedWord = LocHelper.GetLocalizedMechanic("mech_lock_sealed");
            if (string.IsNullOrEmpty(sealedWord)) sealedWord = "密封";
            crate.name = baseName + " (" + sealedWord + ")";
            crate.shortDescription = shortDesc;
            crate.flavorText = flavor;
            crate.unitValue = unitValue;
            AudioHelper.InitCase(crate);
            crate.EnableTag(TagShuangluoluoCrate);

            // 刻意不调用 ContrabandHelper.InitContrabandItem：确保箱子本身为合法非违禁品
            LockHelper.InitLockedContainerItem(crate, lockId, inv);

            // 解锁时切到模组开箱贴图（配合 LockHelper.UnlockContainer Prefix 避免原版误走 atlas）
            crate.onUnlockedFunc = (GameItem unlocked) =>
            {
                try
                {
                    if (unlocked == null) return;
                    ApplyModSprite(unlocked, spriteKey + "_u", Shape3x2, 3);
                    RefreshSpriteNow(unlocked);
                }
                catch (Exception e)
                {
                    DspLog.Error("shuangluoluo crate onUnlockedFunc failed: " + spriteKey, e);
                }
            };

            return crate;
        }

        /// <summary>随机抽取 4 款之一并生成已填充高价值非违禁货品、已落锁的清仓箱。</summary>
        internal static GameItem SpawnRandomFilledShuangluoluoCrate()
        {
            string id = AllCrateIds[RNG.GetRandomInt(0, AllCrateIds.Length - 1)];
            return SpawnFilledShuangluoluoCrate(id);
        }

        /// <summary>
        /// 生成指定 ID 的伞萝萝特色清仓箱：装填合法高价值货品并落锁。
        /// 必须先以 isOwned=true 创建箱壳再塞入 isOwned=true 货品（与原版 PreBuiltItemHelper.CreateLootCrate 一致）：
        /// 原版 GeneralHelper.MayOwnershipAcceptItem 会拒绝把 owned 物品塞进非 owned 容器，
        /// 售卖时再由 DspStock.Place 仅将外层箱体标为 owned=false。
        /// </summary>
        internal static GameItem SpawnFilledShuangluoluoCrate(string crateId)
        {
            EnsureRegisteredInLiveDirectory();
            if (!DirectoryMaster.Has<GameItem>(crateId))
            {
                DspLog.Warn("SpawnFilledShuangluoluoCrate: id not registered -> " + crateId);
                return null;
            }

            GameItem crate = DirectoryMaster.Item(crateId, true);
            if (crate == null) return null;

            int actualCount = FillCrateById(crate, crateId);
            LockHelper.LockUpContainer(crate);
            DspLog.Info("shuangluoluo crate spawned & locked: " + crateId + " items=" + actualCount);
            return crate;
        }

        /// <summary>按箱子 ID 装填合法非违禁高价值货品（新建与旧档未开锁空箱自愈共用）。</summary>
        internal static int FillCrateById(GameItem crate, string crateId)
        {
            if (crate == null) return 0;

            bool wasOwned = GeneralHelper.IsItemOwned(crate);
            if (!wasOwned) GeneralHelper.SetItemOwned(crate, true);

            GameInventory inv = crate.contentWindow != null ? crate.contentWindow.child as GameInventory : null;
            if (inv != null) inv.mayInventoryAddItemFunc = null;

            int added = 0;
            if (crateId == IdCrateSec) added = FillSecCrate(crate);
            else if (crateId == IdCrateEng) added = FillEngCrate(crate);
            else if (crateId == IdCrateMed) added = FillMedCrate(crate);
            else added = FillSerCrate(crate);

            // 保底：确保箱内至少有 3 件合法货品，避免过滤掉违禁品后显得空荡
            if (added < 3)
            {
                if (TryAddNonContraband(crate, PreBuiltItemHelper.EnergyCredit(RNG.GetRandomInt(60, 120)))) added++;
                if (added < 3 && TryAddNonContrabandById(crate, "current_converter")) added++;
                if (added < 3 && TryAddNonContrabandById(crate, "common_electronic")) added++;
            }

            if (!wasOwned) GeneralHelper.SetItemOwned(crate, false);

            int actualCount = (inv != null && inv.childItems != null) ? inv.childItems.Count : added;
            if (actualCount <= 0)
            {
                DspLog.Warn("FillCrateById ended with 0 items: " + crateId);
            }
            return actualCount;
        }

        private static int FillSecCrate(GameItem crate)
        {
            int n = 0;
            if (TryAddNonContraband(crate, PreBuiltItemHelper.EnergyCredit(RNG.GetRandomInt(80, 150)))) n++;
            if (RNG.Roll(55) && TryAddNonContrabandById(crate, "current_converter")) n++;
            if (RNG.Roll(50) && TryAddNonContrabandById(crate, "stun_gun")) n++;
            if (RNG.Roll(55) && TryAddNonContrabandById(crate, "tazer")) n++;
            if (RNG.Roll(55) && TryAddNonContrabandById(crate, "stun_baton")) n++;
            if (RNG.Roll(50) && TryAddNonContrabandById(crate, "combat_knife")) n++;
            if (RNG.Roll(45) && TryAddNonContrabandById(crate, "aquascan")) n++;
            if (RNG.Roll(40) && TryAddNonContrabandById(crate, "metal_scanner")) n++;
            if (RNG.Roll(30) && TryAddNonContrabandById(crate, "neuroactive_perfume")) n++;
            if (RNG.Roll(55) && TryAddNonContrabandById(crate, "common_electronic")) n++;
            return n;
        }

        private static int FillEngCrate(GameItem crate)
        {
            int n = 0;
            if (TryAddNonContraband(crate, PreBuiltItemHelper.EnergyCredit(RNG.GetRandomInt(100, 180)))) n++;
            if (RNG.Roll(30) && TryAddNonContrabandById(crate, "energy_credit_breeder")) n++;
            if (RNG.Roll(60) && TryAddNonContrabandById(crate, "current_converter")) n++;
            if (RNG.Roll(50) && TryAddNonContrabandById(crate, "module_bay_expansion_kit")) n++;
            if (RNG.Roll(35) && TryAddNonContrabandById(crate, "module_extractor_advanced")) n++;
            if (RNG.Roll(55) && TryAddNonContrabandById(crate, "module_extractor")) n++;
            if (RNG.Roll(60) && TryAddNonContrabandById(crate, "welder")) n++;
            if (RNG.Roll(55) && TryAddNonContrabandById(crate, "screwdriver")) n++;
            if (RNG.Roll(55) && TryAddNonContrabandById(crate, "wire_cutter")) n++;
            if (RNG.Roll(65) && TryAddNonContrabandById(crate, "common_electronic")) n++;
            if (RNG.Roll(50) && TryAddNonContrabandById(crate, "metal_ingot")) n++;
            return n;
        }

        private static int FillMedCrate(GameItem crate)
        {
            int n = 0;
            if (TryAddNonContraband(crate, PreBuiltItemHelper.EnergyCredit(RNG.GetRandomInt(60, 120)))) n++;
            if (RNG.Roll(75) && TryAddNonContraband(crate, PreBuiltItemHelper.CreateRealGenuineInjector())) n++;
            if (RNG.Roll(55) && TryAddNonContrabandById(crate, "surgery_tool")) n++;
            if (RNG.Roll(75) && TryAddNonContrabandById(crate, "common_medical")) n++;
            if (RNG.Roll(60) && TryAddNonContrabandById(crate, "blue_blood_bag")) n++;
            if (RNG.Roll(75) && TryAddNonContrabandById(crate, "common_chemical")) n++;
            if (RNG.Roll(70) && TryAddNonContrabandById(crate, "salve")) n++;
            if (RNG.Roll(70) && TryAddNonContrabandById(crate, "rubbing_alcohol")) n++;
            if (RNG.Roll(65) && TryAddNonContrabandById(crate, "bandage_item")) n++;
            if (RNG.Roll(35) && TryAddNonContrabandById(crate, "neuroactive_perfume")) n++;
            return n;
        }

        private static int FillSerCrate(GameItem crate)
        {
            int n = 0;
            if (TryAddNonContraband(crate, PreBuiltItemHelper.EnergyCredit(RNG.GetRandomInt(70, 130)))) n++;
            if (RNG.Roll(55) && TryAddNonContrabandById(crate, "current_converter")) n++;
            if (RNG.Roll(40) && TryAddNonContrabandById(crate, "water_filter_adv")) n++;
            if (RNG.Roll(30) && TryAddNonContrabandById(crate, "portable_water_purifier")) n++;
            if (RNG.Roll(40) && TryAddNonContrabandById(crate, "aquascan")) n++;
            if (RNG.Roll(40) && TryAddNonContrabandById(crate, "uv_filter")) n++;
            if (RNG.Roll(35) && TryAddNonContrabandById(crate, "neuroactive_perfume")) n++;
            if (RNG.Roll(45) && TryAddNonContrabandById(crate, "pheromone_perfume")) n++;
            if (RNG.Roll(50) && TryAddNonContrabandById(crate, "skincare_cream")) n++;
            if (RNG.Roll(50) && TryAddNonContraband(crate, PreBuiltItemHelper.FullWaterPurificationTabletBox())) n++;
            if (RNG.Roll(50) && TryAddNonContraband(crate, PreBuiltItemHelper.FullWaterTestStripBox())) n++;
            return n;
        }

        private static bool TryAddNonContrabandById(GameItem crate, string itemId)
        {
            GameItem item = DspHost.TrySpawnItem(itemId);
            return TryAddNonContraband(crate, item);
        }

        /// <summary>
        /// 严格过滤违禁品：凡带违禁标记的物品立刻销毁，绝不塞入伞萝萝的非违禁清仓箱；
        /// 放不进 7×5 空间的多余物品同样销毁（与原版 PreBuiltItemHelper.TryAdd 一致）。
        /// </summary>
        private static bool TryAddNonContraband(GameItem crate, GameItem item)
        {
            if (crate == null || item == null) return false;
            if (ContrabandHelper.IsContraband(item))
            {
                item.Destroy();
                return false;
            }
            if (GraphUtils.TryAcceptAll(crate, item) > 0)
            {
                item.Destroy();
                return false;
            }
            return true;
        }

        // =====================================================================
        // 三、塞壬：海渊潮汐分子滤芯 + 海渊螯合净水片 + 药片盒
        // =====================================================================

        private static GameItem CreateTidalFilter()
        {
            GameItem item = ItemDirectory.CreateEmptyItem();
            ApplyModSprite(item, IdTidalFilter, Shape2x2, 2);
            item.name = "海渊潮汐分子滤芯";
            item.shortDescription = "塞壬经手改装的深海微孔分子滤水器。保留高级滤水器每周期自动恢复耐久的自净特性，同时将滤膜孔径进一步收紧，连常规高级滤水器无法拦下的重金属微粒也能直接截留。";
            item.flavorText = "“工业滤芯只能挡住泥沙和微塑料，真正毁掉一缸好水的，是肉眼看不见的重金属。”";
            item.SetGameItemType("HOUSEHOLD_GOOD");
            item.SetGameItemType("FILTER");
            item.SetGameItemType("WATER_PURIFICATION_SUPPLY");
            item.SetGameItemType("LUXURY_ITEM");
            item.ModifyTag("FILTER_SIZE_TAG", (TagState state) =>
            {
                state.Enable().SetInt(TidalFilterSize);
            });
            item.SetValue(620L);
            item.EnableTag("WATER_FILTER");
            DurabilityHelper.InitItemWithDurability(item, TidalFilterMaxDurability);
            AudioHelper.InitPlasticContainer(item);
            item.onCycleEndSlotItemFunc = (GameItem curItem, GameInventory _, SlotMarker _) =>
            {
                DurabilityHelper.ChangeDurability(curItem, TidalFilterCycleRecover);
            };
            return item;
        }

        private static GameItem CreateChelationTablet()
        {
            GameItem item = ItemDirectory.CreateEmptyItem();
            ApplyModSprite(item, IdChelationTablet, Shape1x1, 1);
            item.name = "海渊螯合净水片";
            item.shortDescription = "塞壬配制的定向重金属螯合药片。投入盛水容器后可迅速吸附并沉降水中的溶解态重金属，显著降低重金属污染，且不残留余氯异味。";
            item.flavorText = "“日常流水靠滤芯，遇到整桶发苦发涩的重金属污染水，直接丢两片最省事。”";
            item.SetGameItemType("HOUSEHOLD_GOOD");
            item.SetGameItemType("WATER_PURIFICATION_SUPPLY");
            AudioHelper.InitTinyItem(item);
            item.SetValue(38L);
            item.EnableTag(TagChelationTablet);

            // 启用可溶化学片剂交互骨架，再覆盖 onItemTargetItemFunc 执行定向重金属吸附
            ChemicalHelper.InitChemItem(item, isBlendable: true, isSoluble: true);
            item.onItemTargetItemFunc = (GameItem s, GameItem t) =>
            {
                try
                {
                    if (s == null || t == null || !t.IsTag("LIQUID_CONTAINER_TAG")) return;
                    if (!GeneralHelper.IsItemOwned(s) || !GeneralHelper.IsItemOwned(t)) return;

                    int waterVol = t.GetTagReadonly(Liquid.GetCurrentPartFromId("water")).GetInt();
                    if (WaterHelper.IsEmpty(t) || waterVol <= 0)
                    {
                        PlayAudio(EmporiumAudioPlayer.Instance != null ? EmporiumAudioPlayer.Instance.audioNegativeTwoBeep : null);
                        return;
                    }

                    int removed = WaterHelper.RemoveContaminantFromContainer(
                        t, "heavy_metal", ChelationHeavyMetalRemoveUL, minPercentage: 0);
                    WaterFeatureHelper.UpdateWaterFeature(t, isExpose: false);
                    SpriteHelper.UpdateWaterContainerSprite(t);
                    PlayAudio(EmporiumAudioPlayer.Instance != null ? EmporiumAudioPlayer.Instance.audioClickClick : null);
                    s.Destroy();
                    DspLog.Info("chelation tablet dissolved into " + t.identifier + ", heavy_metal removed=" + removed);
                }
                catch (Exception e)
                {
                    DspLog.Error("siren chelation tablet use failed", e);
                }
            };
            return item;
        }

        private static GameItem CreateChelationTabletBox()
        {
            var tuple = DirectoryUtils.CreateInventoryWindow(1, 9);
            PixelWindow window = tuple.Item1;
            GameInventory inv = tuple.Item2;

            GameItem box = ItemDirectory.CreateEmptyItem().SetContentWindow(window);
            ApplyModSprite(box, IdChelationTabletBox, Shape2x1, 2);
            box.name = "海渊螯合净水片盒";
            box.shortDescription = "深海防潮密封药片管盒，内部隔舱可整齐收纳最多 9 枚海渊螯合净水片。";
            box.flavorText = "“受潮结块的螯合剂会失效，用完记得扣紧银色防水盖。”";
            box.SetGameItemType("HOUSEHOLD_GOOD");
            box.SetGameItemType("WATER_PURIFICATION_SUPPLY");
            box.EnableTag("PRE_CONTAINER_TAG");
            box.EnableTag("CONTAINER_TOOLTIP_TAG");
            box.SetValue(5L);
            ContainerHelper.AllowOnlyTaggedItemOwn(inv, box, TagChelationTablet);
            AudioHelper.InitPlasticVial(box);
            AudioHelper.InitPlasticContainer(box);
            // 自愈旧档：若玩家已买下整盒但盒内药片仍带旧版 owned=false，读档时自动对齐为 owned=true
            box.onLoaded = (Action<GameItem>)Delegate.Combine(box.onLoaded, (Action<GameItem>)((GameItem loaded) =>
            {
                if (loaded == null || !GeneralHelper.IsItemOwned(loaded)) return;
                GameInventory loadedInv = loaded.contentWindow != null ? loaded.contentWindow.child as GameInventory : null;
                if (loadedInv == null || loadedInv.childItems == null) return;
                for (int i = 0; i < loadedInv.childItems.Count; i++)
                {
                    GameItem child = loadedInv.childItems[i];
                    if (child != null && !GeneralHelper.IsItemOwned(child))
                        GeneralHelper.SetItemOwned(child, true);
                }
            }));
            return box;
        }

        /// <summary>
        /// 生成装满 9 枚海渊螯合净水片的整盒装（与原版 FullWaterPurificationTabletBox 同构：
        /// 盒与片均以 owned=true 装配，售卖时由 DspStock.Place 仅把外盒设为 owned=false，
        /// 玩家买下后外盒恢复 owned=true，盒内药片直接可用）。
        /// </summary>
        internal static GameItem SpawnFullChelationTabletBox()
        {
            EnsureRegisteredInLiveDirectory();
            if (!DirectoryMaster.Has<GameItem>(IdChelationTabletBox) || !DirectoryMaster.Has<GameItem>(IdChelationTablet))
            {
                DspLog.Warn("SpawnFullChelationTabletBox: tablet or box not registered");
                return null;
            }
            GameItem box = DirectoryMaster.Item(IdChelationTabletBox, true);
            if (box == null) return null;
            for (int i = 0; i < 9; i++)
            {
                GameItem tab = DirectoryMaster.Item(IdChelationTablet, true);
                if (tab != null && GraphUtils.TryAcceptAll(box, tab) > 0)
                {
                    tab.Destroy();
                }
            }
            return box;
        }

        // =====================================================================
        // 工具方法
        // =====================================================================

        internal static void ApplyModSprite(GameItem item, string spriteKey, byte[] fallbackShape, int fallbackWidth)
        {
            DspHost.ApplyModSpriteSafe(item, DspCore.ModId, spriteKey);
            if (!item.useSpriteFromMod)
            {
                item.SetShape(new GridShapeBuilder().SetData(fallbackShape, fallbackWidth));
            }
        }

        internal static void EnsureUnlockedCrateSprite(GameItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.identifier)) return;
            string expected = item.identifier + "_u";
            if (item.spritePath != expected || !item.useSpriteFromMod)
            {
                ApplyModSprite(item, expected, Shape3x2, 3);
                RefreshSpriteNow(item);
            }
        }

        private static void RefreshSpriteNow(GameItem item)
        {
            GameItemElement elem = item as GameItemElement;
            if (elem != null && elem.handler != null)
            {
                elem.ValidatePartialSprite();
            }
        }

        private static void PlayAudio(AudioSource src)
        {
            if (src != null) src.Play();
        }
    }

    /// <summary>
    /// 防止原版 LockHelper.UnlockContainer 对伞萝萝自定义箱子调用 SetSpriteAndShape(atlas, key + "_u")
    /// 时因模组贴图不在原版 Unity 图集中而加载 dummySprite 并产生 1×1 形状抖动。
    /// 同时自愈旧档（v0.7.7）尚未解锁的空清仓箱：首次解锁前若检测到箱内为空，现场补填合法非违禁货品。
    /// </summary>
    [HarmonyPatch(typeof(LockHelper), nameof(LockHelper.UnlockContainer), new Type[] { typeof(GameItem), typeof(bool) })]
    [HarmonyPriority(Priority.Normal)]
    internal static class DspUnlockModCrateSpritePatch
    {
        private static void Prefix(GameItem item, bool force)
        {
            try
            {
                if (item == null || !item.IsTag(DspExclusiveItems.TagShuangluoluoCrate)) return;
                if (item.IsTag("SUPPLY_CRATE"))
                {
                    item.RemoveGameItemType("SUPPLY_CRATE");
                }

                // 自愈旧档遗留未解锁空箱：仅在从未解锁态正式开箱时触发，不影响玩家已腾空的储物箱
                if (!force && item.GetTagReadonly("LOCK_STATUS").GetBool())
                {
                    GameInventory inv = item.contentWindow != null ? item.contentWindow.child as GameInventory : null;
                    if (inv != null && inv.childItems != null && inv.childItems.Count == 0)
                    {
                        int healed = DspExclusiveItems.FillCrateById(item, item.identifier);
                        DspLog.Info("healed legacy empty shuangluoluo crate before unlock: " + item.identifier + " items=" + healed);
                    }
                }
            }
            catch (Exception e)
            {
                DspLog.Error("DspUnlockModCrateSpritePatch.Prefix failed", e);
            }
        }

        private static void Postfix(GameItem item)
        {
            try
            {
                if (item == null || !item.IsTag(DspExclusiveItems.TagShuangluoluoCrate)) return;
                if (!item.GetTagReadonly("LOCK_STATUS").GetBool())
                {
                    DspExclusiveItems.EnsureUnlockedCrateSprite(item);
                }
            }
            catch (Exception e)
            {
                DspLog.Error("DspUnlockModCrateSpritePatch.Postfix failed", e);
            }
        }
    }
}
