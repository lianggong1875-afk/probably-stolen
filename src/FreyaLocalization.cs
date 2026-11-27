using System;
using HarmonyLib;

namespace DeepSpacePawn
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
    internal static class DspLocalization
    {
        internal const string TooltipKey = FreyaDef.TooltipKey;

        /// <summary>
        /// tooltip 文案用角色参数拼：成本与短名都来自 FreyaCharacter.cs，
        /// 以后加角色或调价时不会出现"文案写 30、实际扣 50"的双份真相。
        /// </summary>
        internal static readonly string TooltipText =
            "支付 " + FreyaDef.ServiceCost + "₵。" + FreyaDef.ShortName +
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
                _harmony.PatchAll(typeof(DspLocalization).Assembly);
                DspLog.Info("localization & weapon patches re-applied for hot reload");
            }
            catch (Exception e) { DspLog.Error("localization PatchForHotReload failed", e); }
        }

        internal static void Unpatch()
        {
            try
            {
                // 同时兼容卸载 ModLoader 自建的 "mod.freya_cornell" 与热重载实例
                Harmony h = _harmony ?? new Harmony(HarmonyId);
                h.UnpatchAll(HarmonyId);
                _harmony = null;
                DspLog.Info("harmony patches removed (" + HarmonyId + ")");
            }
            catch (Exception e) { DspLog.Error("localization Unpatch failed", e); }
        }
    }

    [HarmonyPriority(Priority.Normal)]
    [HarmonyPatch(typeof(LocHelper), "GetLocalizedUI", new Type[] { typeof(string), typeof(object[]) })]
    internal static class LocHelperGetLocalizedUIPatch
    {
        private static bool Prefix(string key, ref string __result)
        {
            try
            {
                if (key == DspLocalization.TooltipKey)
                {
                    __result = DspLocalization.TooltipText;
                    return false;   // 跳过原方法，不查表也不打 LogError
                }
            }
            catch (Exception e)
            {
                DspLog.Error("LocHelper.GetLocalizedUI patch failed", e);
            }
            return true;
        }
    }

    [HarmonyPriority(Priority.Normal)]
    [HarmonyAfter("mod.deepspace_arcade")]
    [HarmonyPatch(typeof(LocHelper), "GetLocalizedClientName", new Type[] { typeof(string) })]
    internal static class LocHelperGetLocalizedClientNamePatch
    {
        private static bool Prefix(string key, ref string __result)
        {
            try
            {
                if (key == FreyaPhone.LocId)
                {
                    __result = "芙蕾雅";
                    return false;
                }
                string visitorName;
                if (DspVisitorPhones.TryGetLocalizedName(key, out visitorName))
                {
                    __result = visitorName;
                    return false;
                }
            }
            catch (Exception e)
            {
                DspLog.Error("LocHelper.GetLocalizedClientName patch failed", e);
            }
            return true;
        }
    }

    [HarmonyPriority(Priority.Normal)]
    [HarmonyPatch(typeof(ModSourceHelper), "GetClientModName", new Type[] { typeof(StoreClient) })]
    internal static class DspHideClientModSourcePatch
    {
        private static void Postfix(StoreClient client, ref string __result)
        {
            try
            {
                if (string.IsNullOrEmpty(__result) || client == null) return;
                if (DspCharacters.IsOurs(client.identifier)) __result = null;
            }
            catch (Exception e) { DspLog.Error("hide client mod source failed", e); }
        }
    }

    [HarmonyPriority(Priority.Normal)]
    [HarmonyPatch(typeof(StoreClientListGun), "CreateDeliveryFollowUp", new Type[] { typeof(StoreClient), typeof(GameItem) })]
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
                DspLog.Error("CreateDeliveryFollowUp prefix failed", e);
            }
            return true;
        }
    }

    /// <summary>
    /// 存档无污染写盘剥离：SaveGame / InitialSave 执行期间临时摘除自定义 StoreService 与 PhoneClient，
    /// 把易失状态写进 DspState 私有键，Finalizer 100% 恢复内存态 —— 保证玩家卸载本模组后零幽灵扣款、零损坏电话簿。
    /// </summary>
    [HarmonyPriority(Priority.Normal)]
    [HarmonyPatch(typeof(PlayerStore), "SaveGame", new Type[0])]
    internal static class DspSaveGameStripPatch
    {
        private static void Prefix()
        {
            try { FreyaNightly.DetachForSave(); FreyaPhone.DetachForSave(); DspVisitorPhones.DetachForSave(); }
            catch (Exception e) { DspLog.Error("SaveGame detach failed", e); }
        }

        private static void Finalizer()
        {
            try { FreyaNightly.RestoreAfterSave(); FreyaPhone.RestoreAfterSave(); DspVisitorPhones.RestoreAfterSave(); }
            catch (Exception e) { DspLog.Error("SaveGame restore failed", e); }
        }
    }

    [HarmonyPriority(Priority.Normal)]
    [HarmonyPatch(typeof(PlayerStore), "InitialSave", new Type[0])]
    internal static class DspInitialSaveStripPatch
    {
        private static void Prefix()
        {
            try { FreyaNightly.DetachForSave(); FreyaPhone.DetachForSave(); DspVisitorPhones.DetachForSave(); }
            catch (Exception e) { DspLog.Error("InitialSave detach failed", e); }
        }

        private static void Finalizer()
        {
            try { FreyaNightly.RestoreAfterSave(); FreyaPhone.RestoreAfterSave(); DspVisitorPhones.RestoreAfterSave(); }
            catch (Exception e) { DspLog.Error("InitialSave restore failed", e); }
        }
    }
}
