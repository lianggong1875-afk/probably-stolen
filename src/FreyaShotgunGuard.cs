using System;
using HarmonyLib;

namespace DeepSpacePawn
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
    internal static class DspShotgunGuard
    {
        internal static bool IsFreyaAtCounter()
        {
            PlayerStore store = DspHost.Store;
            StoreClientInstance inst = store == null ? null : store.currentClientInstance;
            if (inst == null) return false;
            StoreClient bp = inst.GetClientBlueprint();
            return bp != null && FreyaClients.IsSelf(bp.identifier);
        }
    }

    /// <summary>她挡在柜台前时，霰弹枪拿不起来。</summary>
    [HarmonyPriority(Priority.Normal)]
    [HarmonyPatch(typeof(Shotgun), "CanPickup", new Type[0])]
    internal static class DspShotgunCanPickupPatch
    {
        private static bool Prefix(ref bool __result)
        {
            try
            {
                if (!DspShotgunGuard.IsFreyaAtCounter()) return true;
                __result = false;
                return false;
            }
            catch (Exception e)
            {
                DspLog.Error("shotgun CanPickup prefix failed", e);
                return true;
            }
        }
    }

    /// <summary>
    /// 兜底：她已经站在柜台前时，这一枪不许打出去。
    ///
    /// 注意副作用（真机踩过）：射击模式里原版会调
    ///   UIFamilyLayer.SetRaisedCanvasActive(false)
    /// 把整个"抬起层"（含对话框）关掉，正常情况由 ExitShootingMode 恢复。
    /// 我们在这里把 Shoot() 整个拦下来，原版的收枪流程就不会走了 ——
    /// 于是对话框那一层一直是 inactive，之后所有 StartDialogue 都报
    ///   "Coroutine couldn't be started because the game object 'DialogUIManager' is inactive!"
    /// 表现就是：柜台前站着人不说话（晨间治安事件、后续剧情全部哑掉）。
    ///
    /// 所以拦枪的同时必须自己把射击模式收干净。
    /// </summary>
    [HarmonyPriority(Priority.Normal)]
    [HarmonyAfter("mod.deepspace_arcade")]
    [HarmonyPatch(typeof(StoreUIManager), "Shoot", new Type[0])]
    internal static class DspShotgunShootBlockPatch
    {
        private static bool Prefix()
        {
            try
            {
                if (!DspShotgunGuard.IsFreyaAtCounter()) return true;
                DspLog.Info("shotgun shot suppressed: Freya is at the counter");
                LeaveShootingModeCleanly();
                return false;
            }
            catch (Exception e)
            {
                DspLog.Error("shotgun Shoot prefix failed", e);
                return true;
            }
        }

        /// <summary>
        /// 只要原版那一枪没真的打出去（不管是我们的 Prefix 拦的，还是别的模组先拦的），
        /// 就把射击模式的相机/UI/输入状态收回来。
        ///
        /// 实测来源：「街头风声 / Street Whispers」对自家访客也写了一个 `StoreUIManager.Shoot` 的
        /// 返回 bool 的 Prefix（`CounterShot` → `AllowShotgun()`），它先返回 false 时 Harmony 会跳过后面的
        /// Prefix —— 我们上面那句清理就跑不到，玩家会卡在射击模式里、对话层也跟着失灵。
        /// </summary>
        private static void Postfix(bool __runOriginal)
        {
            if (__runOriginal) return;
            LeaveShootingModeCleanly();
        }

        /// <summary>把射击模式的相机/UI/输入状态收回去，避免对话层永久失效。</summary>
        private static void LeaveShootingModeCleanly()
        {
            try
            {
                StoreUIManager ui = StoreUIManager.Instance;
                if (ui == null) return;
                if (!ui.isShootingMode) return;
                ui.ExitShootingMode();
                DspLog.Info("shotgun shot blocked -> shooting mode exited");
            }
            catch (Exception e)
            {
                DspLog.Error("leave shooting mode failed", e);
            }
        }
    }
}
