using System;
using HarmonyLib;

namespace FreyaCornell
{
    /// <summary>
    /// 她本人在柜台时，霰弹枪既拿不起来也打不出去。
    ///
    /// 为什么不是"打不死"或者"开火后演一段"：
    ///   那两种做法都要么破坏原版镜头、要么和原版 DOTween 抢同一个 transform（必然抽搐）。
    ///   最干净的做法是把入口关掉 —— 她还在柜台前，枪就不该被端起来。
    ///
    /// 两个入口一起堵：
    ///   · Shotgun.CanPickup()  —— 决定那个霰弹枪按钮能不能按（返回 false 就按不动）
    ///   · StoreUIManager.Shoot() —— 万一玩家在她出现之前就已经端着枪，这一枪也不许打出去
    ///
    /// 作用域：只针对她本人（FreyaClients.IsSelf）。工坊外勤派送员与防务采购专员照旧可被瞄准，
    /// 这一点由 SelfClientIds 白名单保证，而不是靠 displayName 模糊匹配。
    /// </summary>
    internal static class FreyaShotgunGuard
    {
        internal static bool IsFreyaAtCounter()
        {
            try
            {
                StoreClientInstance inst = PlayerStore.Instance.currentClientInstance;
                if (inst == null) return false;
                StoreClient bp = inst.GetClientBlueprint();
                return bp != null && FreyaClients.IsSelf(bp.identifier);
            }
            catch (Exception e)
            {
                FreyaLog.Warn("shotgun guard lookup failed: " + e.Message);
                return false;
            }
        }
    }

    /// <summary>她挡在柜台前时，霰弹枪拿不起来。</summary>
    [HarmonyPatch(typeof(Shotgun), "CanPickup")]
    internal static class FreyaShotgunCanPickupPatch
    {
        private static bool Prefix(ref bool __result)
        {
            try
            {
                if (!FreyaShotgunGuard.IsFreyaAtCounter()) return true;
                __result = false;
                return false;
            }
            catch (Exception e)
            {
                FreyaLog.Error("shotgun CanPickup prefix failed", e);
                return true;
            }
        }
    }

    /// <summary>兜底：她已经站在柜台前时，这一枪不许打出去。</summary>
    [HarmonyPatch(typeof(StoreUIManager), "Shoot")]
    internal static class FreyaShotgunShootBlockPatch
    {
        private static bool Prefix()
        {
            try
            {
                if (!FreyaShotgunGuard.IsFreyaAtCounter()) return true;
                FreyaLog.Info("shotgun shot suppressed: Freya is at the counter");
                return false;
            }
            catch (Exception e)
            {
                FreyaLog.Error("shotgun Shoot prefix failed", e);
                return true;
            }
        }
    }
}
