using System;
using HarmonyLib;

namespace DeepSpacePawn
{
    /// <summary>
    /// 芙蕾雅·柯涅尔 —— 模组入口。
    ///
    /// 版本脉络：
    ///   v0.1  DLL 能加载、钩子能订阅、门槛判定能读
    ///   v0.2  剧情初见：第 3 天起、门关期间、一次性
    ///   v0.3  睡前付费服务：芙蕾雅的雇佣兵渠道
    ///   v0.4  每周货场 / 每周派单 / 电话订货（机制完整，但上货时机与生命周期有 6 处 bug）
    ///   v0.5  七拍人物剧情线与现代科幻台词、上货时机改造、电话分支补齐、派单脱离原版雇佣兵模板
    ///   v0.6  原生像素风“裁决”系列定制武器与 3D 打印芯片、PaperUI 特种名片与调拨单、展示柜防务买手引流
    ///
    /// 设计约束：所有入口 try/catch，异常绝不抛回框架。
    /// </summary>
    public sealed class DspCore : IMod
    {
        public const string ModId = "freya_cornell";

        private static bool _hooked;
        private static bool _registered;

        public void Init(ModManifest manifest)
        {
            try
            {
                DspLog.Info("Init v" + (manifest != null ? manifest.ModVersion : "?") + " (" + ModId + ")");

                EnsureRegistered();
                // 已注册的对外内容先做完，再处理「外来 manifest」这条岔路 ——
                // 万一某个第三方模组的文件夹排在 Mods 前面被先加载，也不能让它把本模组的注册整个跳过去。
                // （第三方模组把我们的 DLL 一起打包进自己文件夹时，工坊实测 3837619429「物资箱与销赃人拓展」
                // 就带着一份 DeepSpacePawn.dll；原版 ModLoader 会按**它自己的 manifest.ID** 另建一个
                // Harmony 实例、把同一批补丁再打一遍 —— Postfix 跑两次，信物折扣/展柜估价这类数值直接翻倍。）
                if (manifest != null && !string.IsNullOrEmpty(manifest.ID) && manifest.ID != ModId)
                {
                    DspLog.Warn("foreign manifest '" + manifest.ID + "' loaded this assembly; dropped Harmony instance mod." + manifest.ID);
                    try { new Harmony("mod." + manifest.ID).UnpatchAll("mod." + manifest.ID); }
                    catch (Exception e) { DspLog.Error("unpatch foreign harmony instance failed", e); }
                    return;
                }
                // 注意：ModLoader 在调用 Init() 之前已经自动执行了 harmony.PatchAll(assembly)，
                // 此处绝不能重复调用 PatchAll，否则全部 28 个 Harmony Postfix 会执行两次！

                if (_hooked)
                {
                    DspLog.Info("Init called again, hooks already bound");
                    return;
                }

                ModHook.OnGameLoadedNormal += OnGameLoadedNormal;
                ModHook.OnNewGameStarted += OnNewGameStarted;
                ModHook.OnGenerateCustomerNormal += OnGenerateCustomerNormal;
                ModHook.OnHandlingNightlyServicesEarly += OnHandlingNightlyServicesEarly;
                _hooked = true;

                DspLog.Info("hooks bound: OnGameLoadedNormal, OnNewGameStarted, OnGenerateCustomerNormal, OnHandlingNightlyServicesEarly");
            }
            catch (Exception e)
            {
                DspLog.Error("Init failed", e);
            }
        }

        public void OnEnable()
        {
            try
            {
                EnsureRegistered();
                DspLog.Info("OnEnable");
            }
            catch (Exception e) { DspLog.Error("OnEnable failed", e); }
        }

        public void OnDisable()
        {
            ShutdownAll("OnDisable");
            DspLog.Info("OnDisable");
        }

        private static void EnsureRegistered()
        {
            if (_registered) return;
            FreyaWeapons.Register();
            DspExclusiveItems.Register();
            // 角色注册要在客户注册之前：客户工厂里会用到立绘 key 与表情集
            Shuangluoluo.Register();
            Siren.Register();
            Star.Register();
            FreyaClients.Register();
            DspExpressions.RegisterSprites();
            DspInterop.Register();
            _registered = true;
        }

        /// <summary>
        /// 热重载 · 第一阶段：桥在卸载旧实例之前调用。
        /// 旧程序集加载后无法卸载，唯一能做的是把对外注册全部交出去，
        /// 免得新旧两套同时响应同一天的客户生成。
        /// </summary>
        public void HotReloadPrepare()
        {
            DspLog.Info("HotReloadPrepare");
            ShutdownAll("HotReloadPrepare");
        }

        /// <summary>P2-5：具名反注册账本 —— OnDisable 与 HotReloadPrepare 共用单一收口，逐条隔离且日志点名。</summary>
        private void ShutdownAll(string phase)
        {
            Release(phase, "ModHooks", () =>
            {
                if (!_hooked) return;
                ModHook.OnGameLoadedNormal -= OnGameLoadedNormal;
                ModHook.OnNewGameStarted -= OnNewGameStarted;
                ModHook.OnGenerateCustomerNormal -= OnGenerateCustomerNormal;
                ModHook.OnHandlingNightlyServicesEarly -= OnHandlingNightlyServicesEarly;
                _hooked = false;
            });
            _registered = false;
            Release(phase, "FreyaGunModPlacements", FreyaGunModPlacements.Unregister);
            Release(phase, "DspPortraitAnim", DspPortraitAnim.ResetSessionState);
            Release(phase, "DspExpressions", DspExpressions.ResetSessionState);
            Release(phase, "DspWantedBoard", DspWantedBoard.ResetRuntime);
            Release(phase, "FreyaStory", FreyaStory.ResetRuntime);
            Release(phase, "DspPortrait", DspPortrait.Invalidate);
            Release(phase, "FreyaWeapons", FreyaWeapons.Unregister);
            Release(phase, "DspExclusiveItems", DspExclusiveItems.Unregister);
            Release(phase, "Star", Star.UnregisterItems);
            Release(phase, "DspInterop", DspInterop.Unregister);
            Release(phase, "DspLocalization", DspLocalization.Unpatch);
        }

        private static void Release(string phase, string name, Action action)
        {
            if (action == null) return;
            try { action(); }
            catch (Exception e) { DspLog.Error(phase + " release failed [" + name + "]", e); }
        }

        /// <summary>
        /// 热重载 · 第二阶段：桥在新实例 Init/OnEnable 之后调用。
        /// 这里把新程序集的注册重新覆盖到旧的上，新台词新立绘即刻生效。
        /// </summary>
        public void HotReloadActivate()
        {
            try
            {
                DspLog.Info("HotReloadActivate");
                _registered = false;
                EnsureRegistered();
                DspLocalization.PatchForHotReload();
                // 改名/热重载后清一次客户展示名缓存，避免展示柜预测 UI 读到旧名字。
                StoreClientListDict.ClearDisplayNameCache();
                DspPortrait.ForceReload();
                FreyaNightly.EnsureService();
                FreyaPhone.EnsureRegistered();
                DspVisitorPhones.EnsureAllRegistered();
                ReportGate("hot reload");
                DspLog.Info("HotReloadActivate done");
            }
            catch (Exception e) { DspLog.Error("HotReloadActivate failed", e); }
        }

        // ------------------------------------------------------------------ 钩子

        private static void OnGameLoadedNormal()
        {
            try
            {
                DspPortraitAnim.ResetSessionState();
                DspExpressions.ResetSessionState();
                DspWantedBoard.ResetRuntime();
                FreyaStory.ResetRuntime();
                FreyaWeapons.EnsureRegisteredInLiveDirectory();
                FreyaGunModPlacements.Register();
                DspExclusiveItems.EnsureRegisteredInLiveDirectory();
                Star.EnsureRegisteredInLiveDirectory();
                // 原版 HealIntroducedAfterLoad 只补它自己那 4 条服务，自定义 id 得自己补
                FreyaNightly.EnsureService();
                FreyaPhone.EnsureRegistered();
                DspVisitorPhones.EnsureAllRegistered();
                ReportGate("save loaded");
            }
            catch (Exception e) { DspLog.Error("OnGameLoadedNormal failed", e); }
        }

        private static void OnNewGameStarted(string scenarioId)
        {
            try
            {
                DspLog.Info("new game started, scenario=" + (scenarioId ?? "?"));
                DspPortraitAnim.ResetSessionState();
                DspExpressions.ResetSessionState();
                DspWantedBoard.ResetRuntime();
                FreyaStory.ResetRuntime();
                FreyaWeapons.EnsureRegisteredInLiveDirectory();
                FreyaGunModPlacements.Register();
                DspExclusiveItems.EnsureRegisteredInLiveDirectory();
                Star.EnsureRegisteredInLiveDirectory();
                FreyaNightly.EnsureService();
                FreyaPhone.EnsureRegistered();
                DspVisitorPhones.EnsureAllRegistered();
                ReportGate("new game");
            }
            catch (Exception e) { DspLog.Error("OnNewGameStarted failed", e); }
        }

        /// <summary>
        /// 当天客户生成时决定要不要把她插进队列。
        /// 每周货场 / 每周派单的统一门槛：许可证已开 **且** B3 名片已经到手。
        /// 只用 met_story 会让 B1 刚见第一面就解锁全部业务；
        /// 只用 gate 会让枪匠开局跳过整条剧情线直接白给。
        /// </summary>
        private static void OnGenerateCustomerNormal(StoreClientManager manager)
        {
            try
            {
                if (manager == null || DspHost.Store == null) return;

                // 每天刷新一次服务可见性：玩家可能昨天才买到枪证，
                // 而睡前 UI 只渲染 unlocked 的条目，必须在那之前更新好。
                FreyaNightly.SyncUnlocked();

                int day = DspHost.Day(-1);

                // 电话预约待送货优先补排（伞萝萝 7721 / 塞壬 7734 / 芙蕾雅工坊派送 7712）：
                // 防止压在普通客队尾因提前打烊被清掉而丢失
                try { DspVisitorPhones.EnsurePendingDeliveries(manager, day); }
                catch (Exception e) { DspLog.Error("DspVisitorPhones.EnsurePendingDeliveries failed", e); }
                try { FreyaCourier.EnsurePendingQueued(manager, day); }
                catch (Exception e) { DspLog.Error("FreyaCourier.EnsurePendingQueued failed", e); }

                // 统一调度所有在 DspCharacters 注册了随机来访回调的散客角色（伞萝萝 / 塞壬 / 未来新角色）
                try { DspCharacters.DispatchRandomVisitors(manager, day); }
                catch (Exception e) { DspLog.Error("DspCharacters.DispatchRandomVisitors failed", e); }

                if (day < 3) return;

                // 人物线统一由 FreyaStory 排期（B1..B7）。它返回 true 表示今天她来讲剧情，
                // 那当天就不再叠每周货场/派单——一天一次她的出场，跟原版剧情角色的节奏一致。
                bool storyToday = false;
                try { storyToday = FreyaStory.HandleDay(manager, day); }
                catch (Exception e) { DspLog.Error("FreyaStory.HandleDay failed", e); }

                if (storyToday)
                {
                    DspLog.Info("story day at " + day + ": weekly shop/order deferred");
                    return;
                }

                if (!IsBusinessOpen())
                {
                    return;
                }

                // 每周货场：每周固定日上门一次。原版供应商占 day % 7 == 0，这里用 WeeklyDayMod(3) 错开（同日去重）。
                if (day % 7 == FreyaPremium.WeeklyDayMod
                    && DspState.GetValue("premium_last_day", -1) != day
                    && !DspVisitorKit.IsAlreadyQueued(manager, FreyaPremium.ClientId, FreyaPremium.ClientId))
                {
                    StoreClient premium = StoreClientListDict.CreateStoreClient(FreyaPremium.ClientId);
                    if (premium == null)
                    {
                        DspLog.Warn("premium client factory returned null");
                        return;
                    }
                    manager.AddClient(premium);
                    DspState.SetValue("premium_last_day", day);
                    DspLog.Info("premium client queued at day " + day);
                }

                // 每周派单：她派一支符合参数要求的枪，玩家组装交付后结算。
                // premium 占 %7==3、原版供应商占 %7==0，这里用 %7==5 错开（同日去重）。
                if (day % 7 == FreyaGunOrder.WeeklyDayMod
                    && DspState.GetValue("gun_order_last_day", -1) != day
                    && !DspVisitorKit.IsAlreadyQueued(manager, FreyaGunOrder.ClientId, FreyaGunOrder.ClientId))
                {
                    StoreClient order = StoreClientListDict.CreateStoreClient(FreyaGunOrder.ClientId);
                    if (order == null)
                    {
                        DspLog.Warn("gun order client factory returned null");
                        return;
                    }
                    manager.AddClient(order);
                    DspState.SetValue("gun_order_last_day", day);
                    DspLog.Info("gun order client queued at day " + day);
                }
            }
            catch (Exception e)
            {
                DspLog.Error("OnGenerateCustomerNormal failed", e);
            }
        }

        /// <summary>
        /// 原版已在这一步之前扣完款（unlocked &amp;&amp; isUsing → playerCash -= cost），
        /// 所以这里只负责读 isUsing 安排次日雇佣兵。
        /// </summary>
        private static void OnHandlingNightlyServicesEarly()
        {
            try
            {
                DspLog.Info("nightly services (early) fired at day " + DspHost.Day(-1));
                FreyaNightly.OnNightlyServicesEarly();
            }
            catch (Exception e) { DspLog.Error("OnHandlingNightlyServicesEarly failed", e); }
        }

        // ------------------------------------------------------------------ 门槛

        /// <summary>枪匠开局，或持有任意级别枪械许可证。FreyaNightly / FreyaPhone 也要读，故 internal。</summary>
        internal static bool IsGateOpen()
        {
            PlayerStore store = DspHost.Store;
            bool gunsmith = store != null && store.IsGunsmithStart();
            bool permit = !PermitHelper.IsNoGunPermit();
            return gunsmith || permit;
        }

        /// <summary>正式合作业务是否已开启：许可证 + 名片，两个都要。</summary>
        internal static bool IsBusinessOpen()
        {
            return IsGateOpen() && DspState.Has(FreyaGateIntro.FlagGateIntro);
        }

        private static void ReportGate(string when)
        {
            PlayerStore store = DspHost.Store;
            bool gunsmith = store != null && store.IsGunsmithStart();
            bool permit = !PermitHelper.IsNoGunPermit();

            DspLog.Info(string.Format(
                "gate({0}) day={1} gunsmithStart={2} anyGunPermit={3} => gateOpen={4} | gate_intro={5} | {6} | {7}",
                when, DspHost.Day(-1), gunsmith, permit, gunsmith || permit,
                DspState.Has(FreyaGateIntro.FlagGateIntro), FreyaStory.Progress(),
                DspCharacters.Summary()));
        }
    }
}
