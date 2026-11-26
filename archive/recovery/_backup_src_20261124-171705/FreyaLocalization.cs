using System;
using HarmonyLib;

namespace FreyaCornell
{
    /// <summary>
    /// 本地化与本体行为的统一 Harmony 补丁入口。
    ///
    /// 三件事：
    ///   1. 给睡前服务补一条说明文本（那个 info 感叹号里的内容）
    ///   2. 电话簿里的名字（"芙蕾雅"）
    ///   3. 关掉原版对芙蕾雅定制单的"交付后追问"分支（见类注释下方）
    ///
    /// 为什么 1 需要补丁：
    ///   EndOfDayUIManager.BuildServiceRow 只在 StoreService.tooltip 非空时才画 info 图标，
    ///   而 tooltip 会被 `LocHelper.GetLocalizedUI(key)` 当成 StringTable 的 key 去查 ——
    ///   模组写不进 StringTable。LocHelper.Get 找不到 key 时最后一行是 `return text2 ?? key`，
    ///   所以直接把中文塞进 tooltip 也能显示，代价是每次点开都打一条 LogError。
    ///   这里用 Prefix 接管我们自己的 key，既不误伤别的文本，也不往日志里丢错误。
    ///
    /// 性能说明：GetLocalizedUI 是 UI 构建/点击时调用，不是每帧，
    /// 且只做一次字符串比较，不会像给 DirectoryMaster.Item 打补丁那样爆。
    /// </summary>
    internal static class FreyaLocalization
    {
        internal const string TooltipKey = FreyaCharacterDef.TooltipKey;

        /// <summary>
        /// tooltip 文案用角色参数拼：成本与短名都来自 FreyaCharacter.cs，
        /// 以后加角色或调价时不会出现"文案写 30、实际扣 50"的双份真相。
        /// </summary>
        internal static readonly string TooltipText =
            "支付 " + FreyaCharacterDef.ServiceCost + "₵。" + FreyaCharacterDef.ShortName +
            "会把找她接活的佣兵推荐过来，第二天会有 1~2 名雇佣兵来你店里买装备。";

        private const string HarmonyId = "mod.freya_cornell";

        private static Harmony _harmony;

        /// <summary>
        /// 仅在热重载（HotReloadActivate）时补打 Harmony 补丁。
        /// 重要防踩雷：冷启动时 ModLoader 会先以 "mod.freya_cornell" 自动执行一次 harmony.PatchAll(assembly)，
        /// 然后才调 mod.Init(manifest)！若 Init() 里再用另一个 HarmonyId 调一次 PatchAll，
        /// 所有 Postfix（例如店铺吸引力 +120、枪械配件精灵叠加、拆解返还零件）都会被重复挂载并执行两次！
        /// </summary>
        internal static void PatchForHotReload()
        {
            try
            {
                Unpatch();
                _harmony = new Harmony(HarmonyId);
                _harmony.PatchAll(typeof(FreyaLocalization).Assembly);
                FreyaLog.Info("localization & weapon patches re-applied for hot reload");
            }
            catch (Exception e) { FreyaLog.Error("localization PatchForHotReload failed", e); }
        }

        internal static void Unpatch()
        {
            try
            {
                // 同时兼容卸载 ModLoader 自建的 "mod.freya_cornell" 与热重载实例
                Harmony h = _harmony ?? new Harmony(HarmonyId);
                h.UnpatchAll(HarmonyId);
                _harmony = null;
                FreyaLog.Info("harmony patches removed (" + HarmonyId + ")");
            }
            catch (Exception e) { FreyaLog.Error("localization Unpatch failed", e); }
        }
    }

    [HarmonyPatch(typeof(LocHelper), "GetLocalizedUI")]
    internal static class LocHelperGetLocalizedUIPatch
    {
        private static bool Prefix(string key, ref string __result)
        {
            try
            {
                if (key == FreyaLocalization.TooltipKey)
                {
                    __result = FreyaLocalization.TooltipText;
                    return false;   // 跳过原方法，不查表也不打 LogError
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("LocHelper.GetLocalizedUI patch failed", e);
            }
            return true;
        }
    }

    /// <summary>
    /// 电话簿里的名字：StorePhoneClient.GetLocalizedDisplayName() 走
    /// LocHelper.GetLocalizedClientName(locID)，而 ClientName 表模组写不进，
    /// 所以按自己的 locID 接管。不命中就放行，不影响原版联系人。
    /// </summary>
    [HarmonyPatch(typeof(LocHelper), "GetLocalizedClientName")]
    internal static class LocHelperGetLocalizedClientNamePatch
    {
        private static bool Prefix(string key, ref string __result)
        {
            try
            {
                if (key == FreyaPhone.LocId)
                {
                    // 通讯录里只显示名，不带姓——和原版联系人（Dale / Caulson / Ashish）一样简短
                    __result = "芙蕾雅";
                    return false;
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("LocHelper.GetLocalizedClientName patch failed", e);
            }
            return true;
        }
    }

    /// <summary>
    /// 芙蕾雅的定制单交付后，原版会先调 StoreClientListGun.CreateDeliveryFollowUp：
    /// 按概率把她转成 BUY 买家，索要弹药 / 近战武器 / 爆炸物，并在台词里报出预算数字。
    /// 那既不符合她的人设（中间人不会当场加购近战武器），也会直接跳过我们的验收台词。
    ///
    /// 这里对她的单子直接返回 null。NegociationUIManager 的 GUNSMITH 分支是：
    ///   Dialogue dialogue = CreateDeliveryFollowUp(...);
    ///   if (dialogue != null) StartDialogue(dialogue);
    ///   else { storeClient.CompleteBusiness(); StartDialogue(storeClient.acceptDealDialogue); }
    /// 所以返回 null 就会走 else —— 完美播放"各项指标都达标了，做工很稳。尾款我直接结给你。"，
    /// 然后由 allDoneDialogue 优雅离开。原版雇佣兵的单子照旧走原逻辑。
    /// </summary>
    [HarmonyPatch(typeof(StoreClientListGun), "CreateDeliveryFollowUp")]
    internal static class StoreClientListGunCreateDeliveryFollowUpPatch
    {
        private static bool Prefix(StoreClient storeClient, ref Dialogue __result)
        {
            try
            {
                if (storeClient != null && storeClient.identifier == FreyaGunOrder.ClientId)
                {
                    __result = null;
                    return false;
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("CreateDeliveryFollowUp prefix failed", e);
            }
            return true;
        }
    }
}
