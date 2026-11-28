using System;
using System.Collections.Generic;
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
    /// P3-3 + P2-3：存档无污染写盘参与表与事务守卫（单一事实源）。
    /// 新增需要写盘剥离的模块只需往 Participants 数组追加一项，Prefix / Postfix / Finalizer 自动全覆盖：
    ///   · Prefix：备份本模组 DspState 私有键快照 → 逐项 Detach；
    ///   · Postfix：仅当原版写盘真实完成（__runOriginal == true）才标记已提交；
    ///   · Finalizer：若写盘异常或未提交则回滚 DspState 旧值，并无条件逐项 Restore 内存活体态。
    /// </summary>
    internal static class DspSaveTransaction
    {
        internal struct Participant
        {
            internal readonly string Name;
            internal readonly Action Detach;
            internal readonly Action Restore;

            internal Participant(string name, Action detach, Action restore)
            {
                Name = name;
                Detach = detach;
                Restore = restore;
            }
        }

        internal sealed class TxScope
        {
            internal readonly Dictionary<string, string> Backup = new Dictionary<string, string>(StringComparer.Ordinal);
            internal bool Committed;
        }

        private static readonly string[] TrackedStateKeys =
        {
            DspState.DefaultKey,
            ShuangluoluoDef.StateKey,
            SirenDef.StateKey,
        };

        private static readonly Participant[] Participants =
        {
            new Participant("FreyaNightly", FreyaNightly.DetachForSave, FreyaNightly.RestoreAfterSave),
            new Participant("FreyaPhone", FreyaPhone.DetachForSave, FreyaPhone.RestoreAfterSave),
            new Participant("DspVisitorPhones", DspVisitorPhones.DetachForSave, DspVisitorPhones.RestoreAfterSave),
        };

        internal static TxScope Begin(string phase)
        {
            TxScope tx = new TxScope();
            PlayerStore store = DspHost.Store;
            if (store != null && store.itemDisplayNameCache != null)
            {
                for (int i = 0; i < TrackedStateKeys.Length; i++)
                {
                    string k = TrackedStateKeys[i];
                    string val;
                    tx.Backup[k] = store.itemDisplayNameCache.TryGetValue(k, out val) ? val : null;
                }
            }
            for (int i = 0; i < Participants.Length; i++)
            {
                try { Participants[i].Detach(); }
                catch (Exception e) { DspLog.Error(phase + " detach failed [" + Participants[i].Name + "]", e); }
            }
            return tx;
        }

        internal static void MarkCommitted(TxScope tx, bool runOriginal)
        {
            if (tx != null && runOriginal) tx.Committed = true;
        }

        internal static void Complete(string phase, TxScope tx, Exception exception)
        {
            if (tx != null && (!tx.Committed || exception != null))
            {
                try
                {
                    PlayerStore store = DspHost.Store;
                    if (store != null && store.itemDisplayNameCache != null)
                    {
                        foreach (KeyValuePair<string, string> kv in tx.Backup)
                        {
                            if (kv.Value == null) store.itemDisplayNameCache.Remove(kv.Key);
                            else store.itemDisplayNameCache[kv.Key] = kv.Value;
                        }
                        DspLog.Warn(phase + " aborted -> rolled back DspState snapshot");
                    }
                }
                catch (Exception e) { DspLog.Error(phase + " rollback failed", e); }
            }

            for (int i = Participants.Length - 1; i >= 0; i--)
            {
                try { Participants[i].Restore(); }
                catch (Exception e) { DspLog.Error(phase + " restore failed [" + Participants[i].Name + "]", e); }
            }
        }
    }

    [HarmonyPriority(Priority.Normal)]
    [HarmonyAfter("mod.deepspace_arcade")]
    [HarmonyPatch(typeof(PlayerStore), "SaveGame", new Type[0])]
    internal static class DspSaveGameStripPatch
    {
        private static void Prefix(out DspSaveTransaction.TxScope __state)
        {
            __state = DspSaveTransaction.Begin("SaveGame");
        }

        private static void Postfix(bool __runOriginal, DspSaveTransaction.TxScope __state)
        {
            DspSaveTransaction.MarkCommitted(__state, __runOriginal);
        }

        private static Exception Finalizer(Exception __exception, DspSaveTransaction.TxScope __state)
        {
            DspSaveTransaction.Complete("SaveGame", __state, __exception);
            return __exception;
        }
    }

    [HarmonyPriority(Priority.Normal)]
    [HarmonyPatch(typeof(PlayerStore), "InitialSave", new Type[0])]
    internal static class DspInitialSaveStripPatch
    {
        private static void Prefix(out DspSaveTransaction.TxScope __state)
        {
            __state = DspSaveTransaction.Begin("InitialSave");
        }

        private static void Postfix(bool __runOriginal, DspSaveTransaction.TxScope __state)
        {
            DspSaveTransaction.MarkCommitted(__state, __runOriginal);
        }

        private static Exception Finalizer(Exception __exception, DspSaveTransaction.TxScope __state)
        {
            DspSaveTransaction.Complete("InitialSave", __state, __exception);
            return __exception;
        }
    }

    /// <summary>
    /// P1-3 / P2-2：群友模组旧档节点清理与迁移入口（SaveManager.DecodeNodes Prefix，与电玩显式定序）。
    /// </summary>
    [HarmonyPriority(Priority.High)]
    [HarmonyAfter("mod.deepspace_arcade")]
    [HarmonyPatch(typeof(SaveManager), "DecodeNodes", new Type[] { typeof(List<SaveItemNode>) })]
    internal static class DspDecodeNodesMigrationPatch
    {
        private static readonly HashSet<string> RetiredItemIds = new HashSet<string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> RenamedItemIds = new Dictionary<string, string>(StringComparer.Ordinal);

        private static void Prefix(List<SaveItemNode> savedItems)
        {
            if (savedItems == null || savedItems.Count == 0) return;
            try
            {
                if (RenamedItemIds.Count > 0)
                {
                    for (int i = 0; i < savedItems.Count; i++)
                    {
                        SaveItemNode node = savedItems[i];
                        string nextId;
                        if (node != null && !string.IsNullOrEmpty(node.identifier)
                            && RenamedItemIds.TryGetValue(node.identifier, out nextId))
                        {
                            DspLog.Info("save migration rename: " + node.identifier + " -> " + nextId);
                            node.identifier = nextId;
                        }
                    }
                }
                if (RetiredItemIds.Count == 0) return;

                HashSet<long> dropUuids = new HashSet<long>();
                Dictionary<long, SaveItemNode> byUuid = new Dictionary<long, SaveItemNode>(savedItems.Count);
                for (int i = 0; i < savedItems.Count; i++)
                {
                    SaveItemNode n = savedItems[i];
                    if (n == null) continue;
                    byUuid[n.uuid] = n;
                    if (!string.IsNullOrEmpty(n.identifier) && RetiredItemIds.Contains(n.identifier))
                        dropUuids.Add(n.uuid);
                }
                if (dropUuids.Count == 0) return;

                List<long> queue = new List<long>(dropUuids);
                for (int qi = 0; qi < queue.Count; qi++)
                {
                    SaveItemNode cur;
                    if (!byUuid.TryGetValue(queue[qi], out cur) || cur.childItems == null) continue;
                    for (int i = 0; i < cur.childItems.Count; i++)
                        if (dropUuids.Add(cur.childItems[i])) queue.Add(cur.childItems[i]);
                }

                for (int i = 0; i < savedItems.Count; i++)
                {
                    SaveItemNode n = savedItems[i];
                    if (n == null || dropUuids.Contains(n.uuid) || n.childItems == null || n.childItems.Count == 0) continue;
                    for (int j = n.childItems.Count - 1; j >= 0; j--)
                    {
                        if (!dropUuids.Contains(n.childItems[j])) continue;
                        n.childItems.RemoveAt(j);
                        if (n.childItemInventoryNode != null && j < n.childItemInventoryNode.Count)
                            n.childItemInventoryNode.RemoveAt(j);
                    }
                }

                int removed = 0;
                for (int i = savedItems.Count - 1; i >= 0; i--)
                {
                    SaveItemNode n = savedItems[i];
                    if (n != null && dropUuids.Contains(n.uuid))
                    {
                        savedItems.RemoveAt(i);
                        removed++;
                    }
                }
                if (removed > 0) DspLog.Info("save migration dropped retired nodes: " + removed);
            }
            catch (Exception e) { DspLog.Error("DecodeNodes migration prefix failed", e); }
        }
    }
}
