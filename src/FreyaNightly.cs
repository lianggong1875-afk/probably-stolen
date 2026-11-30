using System;

namespace DeepSpacePawn
{
    /// <summary>
    /// 睡前付费服务：芙蕾雅的雇佣兵渠道。
    ///
    /// 机制全部交给原版，模组只做三件事：
    ///   1. 往 PlayerStore.storeService 里注册一条 StoreService
    ///      → 原版 EndOfDayUIManager.InitUI() 自动渲染成睡前勾选框
    ///      → 原版每夜结算自动扣款（unlocked &amp;&amp; isUsing → playerCash -= cost）
    ///   2. 根据进度同步 unlocked（名片到手 + 许可证已开才显示这条服务）
    ///   3. 在 OnHandlingNightlyServicesEarly 里读 isUsing，排次日雇佣兵
    ///
    /// 关键时序（PlayerStore 每夜结算）：
    ///   foreach (service in storeService) if (unlocked &amp;&amp; isUsing) { playerCash -= cost; currentCooldown = totalCooldown; }
    ///   ModHook.FireOnHandlingNightlyServicesEarly();   ← 我们在这里读 isUsing
    /// totalCooldown = 0 保证每晚都能再勾。
    ///
    /// 注意：不能在 Init 里注册（那时 PlayerStore 还没构造完），
    /// 要放在 OnGameLoadedNormal / OnNewGameStarted。
    /// </summary>
    internal static class FreyaNightly
    {
        // 参数本体在 FreyaCharacter.cs（多角色化时改那边，这里只转发）
        internal const string ServiceId = FreyaDef.ServiceId;

        /// <summary>睡前 UI 里直接显示这个字符串（displayName 不走本地化查表）。</summary>
        private const string ServiceName = FreyaDef.ServiceName;

        private const int ServiceCost = FreyaDef.ServiceCost;

        /// <summary>引荐来的买家：原版 CreateMercBuyer，意图 BUY，买 WEAPON/ARMOR/AMMUNITION。</summary>
        private const string BuyerClientId = "mercenaryBuyer";

        /// <summary>回执色值：蓝色，呼应她的瞳色；青色在米黄纸面上太跳。</summary>
        private const string NightLogColor = "3d6ea5";

        /// <summary>
        /// 保底 + 幂等。
        /// 新建时写入完整字段；已存在时**逐字段自愈**——这条很重要：
        /// 老存档、或热重载前由旧版本创建的条目，可能缺 tooltip（于是没有 info 感叹号）、
        /// cost 不对、或多个字段是默认值。仅判断"存在就跳过"会把这些残缺永久留在存档里。
        /// </summary>
        private const string KeyServiceUsing = "freya_service_using";
        private static StoreService _detachedForSave;

        internal static void DetachForSave()
        {
            _detachedForSave = null;
            PlayerStore store = DspHost.Store;
            if (store == null || store.storeService == null) return;
            for (int i = store.storeService.Count - 1; i >= 0; i--)
            {
                StoreService s = store.storeService[i];
                if (s != null && s.id == ServiceId)
                {
                    DspState.SetValue(KeyServiceUsing, s.isUsing ? 1 : 0);
                    _detachedForSave = s;
                    store.storeService.RemoveAt(i);
                }
            }
        }

        internal static void RestoreAfterSave()
        {
            if (_detachedForSave == null) return;
            PlayerStore store = DspHost.Store;
            if (store != null && store.storeService != null && !store.storeService.Contains(_detachedForSave))
                store.storeService.Add(_detachedForSave);
            _detachedForSave = null;
        }

        internal static void EnsureService()
        {
            try
            {
                PlayerStore store = DspHost.Store;
                if (store == null || store.storeService == null) return;

                StoreService s = FindService();
                if (s == null)
                {
                    bool savedUsing = DspState.GetValue(KeyServiceUsing, 0) != 0;
                    s = new StoreService
                    {
                        id = ServiceId,
                        displayName = ServiceName,
                        description = "",
                        cost = ServiceCost,
                        unlocked = false,
                        introduced = true,
                        isUsing = savedUsing,
                        totalCooldown = 0,      // 0 = 每晚可用，不做冷却
                        currentCooldown = 0,
                        isMandatory = false,
                        tooltip = DspLocalization.TooltipKey,
                    };
                    store.storeService.Add(s);
                    DspLog.Info("nightly service registered: " + ServiceId + " cost=" + ServiceCost + " using=" + savedUsing);
                }
                else
                {
                    bool healed = false;
                    if (s.displayName != ServiceName) { s.displayName = ServiceName; healed = true; }
                    if (s.cost != ServiceCost) { s.cost = ServiceCost; healed = true; }
                    if (s.tooltip != DspLocalization.TooltipKey) { s.tooltip = DspLocalization.TooltipKey; healed = true; }
                    if (s.totalCooldown != 0) { s.totalCooldown = 0; healed = true; }
                    if (s.isMandatory) { s.isMandatory = false; healed = true; }
                    if (healed) DspLog.Info("nightly service fields healed (cost=" + s.cost + ", tooltip=" + s.tooltip + ")");
                }
                SyncUnlockedCore();
            }
            catch (Exception e) { DspLog.Error("EnsureService failed", e); }
        }

        internal static StoreService FindService()
        {
            PlayerStore store = DspHost.Store;
            if (store == null || store.storeService == null) return null;
            foreach (StoreService s in store.storeService)
                if (s != null && s.id == ServiceId) return s;
            return null;
        }

        /// <summary>
        /// 解锁条件：许可证已开 **且** B3 名片已经到手。
        /// 只看 met_story 会让 B1 刚见第一面就冒出这个服务；只看 gate 则跳过剧情直接白给业务。
        /// EndOfDayUIManager 只渲染 unlocked 的条目，所以这里就是可见性开关。
        /// </summary>
        internal static void SyncUnlocked()
        {
            if (FindService() == null)
            {
                EnsureService();
                return;
            }
            SyncUnlockedCore();
        }

        private static void SyncUnlockedCore()
        {
            try
            {
                StoreService s = FindService();
                if (s == null) return;
                bool open = DspCore.IsGateOpen() && DspState.Has(FreyaGateIntro.FlagGateIntro);
                if (s.unlocked != open)
                {
                    s.unlocked = open;
                    if (!open) s.isUsing = false;
                    DspLog.Info("nightly service unlocked=" + open +
                        " (gate_intro=" + DspState.Has(FreyaGateIntro.FlagGateIntro) +
                        ", gateOpen=" + DspCore.IsGateOpen() + ")");
                }
            }
            catch (Exception e) { DspLog.Error("SyncUnlocked failed", e); }
        }

        /// <summary>夜间扣款之后触发：勾选了就安排次日 1~2 名雇佣兵上门买枪。</summary>
        internal static void OnNightlyServicesEarly()
        {
            try
            {
                StoreService s = FindService();
                if (s == null)
                {
                    DspLog.Info("nightly: service missing, skip");
                    return;
                }
                if (!s.unlocked || !s.isUsing)
                {
                    DspLog.Info("nightly: referral not used (unlocked=" + s.unlocked + ", isUsing=" + s.isUsing + ")");
                    return;
                }

                int count = UnityEngine.Random.Range(1, 3);   // 1~2 名
                // delay 必须传 0，不能传 1：
                //   QueueFuturClient 在 storeState == MORNING 时会自作主张 day + 1，
                //   而每夜结算正是 MORNING 态 —— 传 1 会变成 2，雇佣兵拖到后天才来。
                //   传 0 在 MORNING 下得 1，其余状态下得 0，两种情形都落在"次日"。
                PlayerStore store = DspHost.Store;
                if (store == null) return;
                for (int i = 0; i < count; i++)
                    store.QueueFuturClient(BuyerClientId, 0);

                // 次日晨报里给一句回执，让玩家知道这 30₵ 花出了什么。
                store.AddNightLog(
                    count == 1
                        ? "芙蕾雅顺手帮衬了一下，推荐了一名找她接活的雇佣兵来你店里看看。"
                        : "芙蕾雅顺手帮衬了一下，推荐了两名找她接活的雇佣兵来你店里看看。",
                    NightLogColor);

                DspLog.Info("nightly: referral paid " + s.cost + ", queued " + count +
                    " x " + BuyerClientId + " for tomorrow");
            }
            catch (Exception e) { DspLog.Error("OnNightlyServicesEarly failed", e); }
        }
    }
}
