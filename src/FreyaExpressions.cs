using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DeepSpacePawn
{
    /// <summary>差分表情的四种状态。以后新角色想加更多，扩这个枚举即可。</summary>
    internal enum DspExpression
    {
        Neutral,   // 平时
        Happy,     // 成交后
        Sad,       // 什么都没交易就离开
        Afraid,    // 被霰弹枪指着
    }

    /// <summary>
    /// 一个角色的差分表情配置。任何角色都能注册一套，与"是谁"无关。
    /// </summary>
    internal sealed class DspExpressionSet
    {
        internal string Name;            // 角色名，只用于日志
        internal string[] ClientIds;     // 归属这个角色的客户蓝图 id（买卖两种形态都放进来）
        internal string NeutralKey;      // 各状态对应的 SpriteDict key；留空表示该状态不改图
        internal string HappyKey;
        internal string SadKey;
        internal string AfraidKey;
        internal string DealLeaveLine;   // 成交后离开前的那句台词（留空则沿用原台词）
        internal string EmptyLeaveLine;  // 空手离开前的那句台词
        internal string ThreatLine;      // 被枪指着时的那句台词（留空则只切表情不出声）

        // 同一个槽位想配多句（正句 + 备选）时用这几个数组，随机抽一句；填了数组就优先于上面的单句。
        internal string[] DealLeaveLines;
        internal string[] EmptyLeaveLines;
        internal string[] ThreatLines;

        /// <summary>随机取一句：数组优先，其次单句，都没有则返回 null。</summary>
        private static string PickOne(string[] many, string one)
        {
            if (many != null && many.Length > 0)
            {
                int i = RNG.GetRandomInt(0, many.Length - 1);
                if (i < 0 || i >= many.Length) i = 0;
                string s = many[i];
                if (!string.IsNullOrEmpty(s)) return s;
            }
            return one;
        }

        internal string NextDealLeaveLine() { return PickOne(DealLeaveLines, DealLeaveLine); }
        internal string NextEmptyLeaveLine() { return PickOne(EmptyLeaveLines, EmptyLeaveLine); }
        internal string NextThreatLine() { return PickOne(ThreatLines, ThreatLine); }

        internal string KeyOf(DspExpression e)
        {
            switch (e)
            {
                case DspExpression.Happy: return HappyKey;
                case DspExpression.Sad: return SadKey;
                case DspExpression.Afraid: return AfraidKey;
                default: return NeutralKey;
            }
        }
    }

    /// <summary>
    /// 通用差分表情系统（不绑定具体角色）。
    ///
    /// 挂接方式：
    ///   1. 角色注册一套 DspExpressionSet（4 张 SpriteDict key + 两句离开台词）
    ///   2. 客户工厂在 return 之前调一次 DspExpressions.AttachClient(c)
    ///   3. 于是这个角色就自动拥有：
    ///      · 成交 → 切 Happy，并在"打发"离开前换成成交台词
    ///      · 没成交就走 → 切 Sad，换成失落台词
    ///      · 被霰弹枪指着（进入射击模式）→ 切 Afraid，收起枪 → 回 Neutral
    ///
    /// 实现要点：
    ///   · 立绘是 StoreClientMono.image（SpriteRenderer），直接换 sprite；
    ///     同时把 blueprint.spriteName 也改掉，避免下次刷新又被读回旧图。
    ///   · 成交与否用**闭包变量**记录，不落全局状态 —— 每个客户实例一份，天然隔离，
    ///     也不怕同一天来两次。
    ///   · 台词切换写在 Dialogue.startAction 里（那一刻才决定说哪句），
    ///     所以同一句 allDoneDialogue 能按成交与否显示不同内容。
    /// </summary>
    internal static class DspExpressions
    {
        private static readonly List<DspExpressionSet> _sets = new List<DspExpressionSet>();
        private static readonly Dictionary<string, DspExpressionSet> _byClient =
            new Dictionary<string, DspExpressionSet>();

        /// <summary>成交后高兴表情保持几秒（数秒后自动回到默认表情）。</summary>
        internal const float HappyHoldSeconds = 3.0f;

        private static DspExpressionSet _holdSet;
        private static float _holdDeadline;

        /// <summary>
        /// 成交过的那个客户蓝图对象。
        /// 必须按**对象引用**记，不能用全局布尔：dismiss 会触发下一位客户生成，
        /// 新客户 attach 时会把布尔重置掉，导致明明成交了却被判成空手离开。
        /// </summary>
        private static StoreClient _dealtClient;
        private static bool _emptyLeavePending;

        /// <summary>
        /// allDoneDialogue 是否已经播过（= 原版"业务全做完"的收尾流程已经走完）。
        ///
        /// 原版 OnDealAccepted 在客户需求全满足时会把 allDoneDialogue 接在成交台词后面播，
        /// 那一刻她已经把"再见"说完了；随后 allDoneDialogue 的 EndAction 会调 DismissCurrentClient，
        /// 如果遣散钩子再补一句，玩家就会连着看到两句意思相反的话（成交 + 空手走）。
        /// 所以只要 allDoneDialogue 播过就记下来，遣散钩子见到标记直接放行。新客户上台时清空。
        /// </summary>
        private static bool _leaveDialogueDone;

        /// <summary>本轮是否已经通过 allDoneDialogue 道过别（遣散钩子据此避免重复补话）。</summary>
        internal static bool LeaveLineShown { get { return _leaveDialogueDone; } }

        /// <summary>
        /// 刚被霰弹枪打死的那位客户的蓝图。
        /// 为什么不能只靠 StoreUIManager.isShot：那个标志在死亡动画/清场后很快就复位，
        /// 而"离开时补台词"要等到 1 秒多以后才跑，那时 isShot 已经是 false 了 —— 尸体就会说话。
        /// 所以在开枪当帧把人记下来，直到下一位客户上台才清掉。
        /// </summary>
        private static StoreClient _shotDeadClient;

        internal static void Register(DspExpressionSet set)
        {
            if (set == null || set.ClientIds == null) return;
            try
            {
                _sets.Add(set);
                for (int i = 0; i < set.ClientIds.Length; i++)
                {
                    string id = set.ClientIds[i];
                    if (string.IsNullOrEmpty(id)) continue;
                    _byClient[id] = set;
                }
                DspLog.Info("expressions registered: " + set.Name + " [" + string.Join(",", set.ClientIds) + "]");
            }
            catch (Exception e) { DspLog.Error("expressions register failed", e); }
        }

        internal static DspExpressionSet Find(string clientId)
        {
            if (string.IsNullOrEmpty(clientId)) return null;
            DspExpressionSet set;
            return _byClient.TryGetValue(clientId, out set) ? set : null;
        }

        /// <summary>当前柜台上这位客户属于哪个表情集（不占场就返回 null）。</summary>
        internal static DspExpressionSet FindCurrent()
        {
            PlayerStore store = DspHost.Store;
            StoreClientInstance inst = store == null ? null : store.currentClientInstance;
            if (inst == null) return null;
            StoreClient bp = inst.GetClientBlueprint();
            return bp == null ? null : Find(bp.identifier);
        }

        /// <summary>给一个客户蓝图挂上"成交标记 + 离开前切表情"。</summary>
        internal static void AttachClient(StoreClient c)
        {
            if (c == null) return;
            DspExpressionSet set = Find(c.identifier);

            // 没有注册表情集的客户（芙蕾雅本人那条线）不在这里挂东西：
            // 他们的收场语由 DspExpressionDismissPatch 统一补播（见 TrySayFarewell）。
            if (set == null) return;

            try
            {
                bool[] dealt = { false };
                _emptyLeavePending = false;
                _shotDeadClient = null;      // 新客户上台，上一位的死讯可以翻篇了
                _leaveDialogueDone = false;  // 上一位的"已道别"标记同样翻篇

                // 成交：记一笔，立刻切高兴，并在数秒后自动切回默认表情
                c.onDealAccepted = (Action)Delegate.Combine(c.onDealAccepted, (Action)(() =>
                {
                    try
                    {
                        dealt[0] = true;
                        PlayerStore ps = DspHost.Store;
                        _dealtClient = ps == null || ps.currentClientInstance == null ? null : ps.currentClientInstance.GetClientBlueprint();
                        Apply(set, DspExpression.Happy);
                        ScheduleRevert(set);
                    }
                    catch (Exception e) { DspLog.Error("expression onDealAccepted failed", e); }
                }));

                // 玩家点「打点（打发）」离开：这一刻才决定说哪句、切哪张脸
                if (c.allDoneDialogue == null) c.allDoneDialogue = new Dialogue();
                c.allDoneDialogue.SetStartAction((Action)(() =>
                {
                    try
                    {
                        CancelRevert();      // 要走了，别再被定时器拉回微笑
                        bool ok = dealt[0];
                        Apply(set, ok ? DspExpression.Happy : DspExpression.Sad);
                        // 走池函数（数组优先、单句兜底）而不是只读单句字段：
                        // 只配了 xxxLeaveLines 数组的角色（塞壬就是）用单句字段会拿到 null，
                        // 于是 allDoneDialogue 保留客户工厂里写死的"空手走"文案，
                        // 在成交场景下就变成"成交台词 + 你什么都没买"两句打架。
                        string line = ok ? set.NextDealLeaveLine() : set.NextEmptyLeaveLine();
                        _leaveDialogueDone = true;      // 无论有没有配台词，这一轮都已经道过别
                        if (!string.IsNullOrEmpty(line))
                        {
                            c.allDoneDialogue.SetText(c.displayName, line);
                        }
                    }
                    catch (Exception e) { DspLog.Error("expression allDone startAction failed", e); }
                }));

                // allDoneDialogue 原来由 AddBasicDialog 自带"说完就离开"的 EndAction；
                // 客户工厂重建这个对象后那句话就丢了，所以由各工厂自己补回去（见 Shuangluoluo / Siren）。
                DspLog.Info("expression attached: " + c.identifier);
            }
            catch (Exception e) { DspLog.Error("expression attach failed", e); }
        }

        /// <summary>
        /// 没有表情集的客户（芙蕾雅本人那条线）：离场前把已经写好的收场语说出来。
        ///
        /// 这些客户的工厂都给 `allDoneDialogue` 挂了 `CurrentClientLeave()` 当 EndAction，
        /// 但原版只在**业务全做完**时才播 allDoneDialogue —— 玩家什么都没买就点「打发」时
        /// 走的是静默遣散，那条 EndAction 根本不跑，人一声不吭就没了（真机表现：
        /// 台词刚说完画面就空了，也没有告别那一句）。
        /// 这里在"业务没做完却被遣散"时补一句 allDoneDialogue 的文本，延后一点再真正遣散。
        /// 返回 true = 本次已接管，调用方要跳过原生遣散。
        /// </summary>
        internal static bool TrySayFarewell(bool callNextWhenPossible, bool right, bool interruptDialog)
        {
            try
            {
                PlayerStore ps = DspHost.Store;
                if (ps == null || ps.storeState != PlayerStore.StoreState.OPEN) return false;
                StoreClientInstance inst = ps.currentClientInstance;
                if (inst == null) return false;
                StoreClient bp = inst.GetClientBlueprint();
                if (bp == null || bp.allDoneDialogue == null) return false;

                // 业务做完了：原版自己会播 allDoneDialogue 收尾，别抢。
                if (StoreClientInstance.IsClientBusinessDone(inst)) return false;

                string line = bp.allDoneDialogue.plainText;
                if (string.IsNullOrEmpty(line)) return false;
                if (DialogUIManager.Instance == null) return false;

                _emptyLeavePending = true;      // 我们自己发起的那次遣散要放行
                var d = new Dialogue().SetText(bp.displayName, line);
                if (!DialogUIManager.Instance.StartDialogue(d, forcedStart: true))
                {
                    _emptyLeavePending = false;
                    return false;
                }

                if (StoreUIManager.Instance == null)
                {
                    ps.DismissCurrentClient(callNextWhenPossible, right, interruptDialog);
                    return true;
                }
                StoreUIManager.Instance.StartCoroutine(MetaHelper.WaitAndDo(
                    DspHost.LingerSeconds, () =>
                    {
                        try
                        {
                            PlayerStore store = DspHost.Store;
                            if (store != null) store.DismissCurrentClient(callNextWhenPossible, right, interruptDialog);
                        }
                        catch (Exception e) { DspLog.Error("farewell delayed dismiss failed", e); }
                    }));
                DspLog.Info("farewell line shown before dismiss (" + bp.identifier + ")");
                return true;
            }
            catch (Exception e)
            {
                DspLog.Error("TrySayFarewell failed", e);
                return false;
            }
        }

        /// <summary>把某个表情应用到"当前柜台客户"。</summary>
        internal static void Apply(DspExpressionSet set, DspExpression state)
        {
            if (set == null) return;

            // 必须确认当前柜台上这位就是这个 set 对应的人。
            // 否则会出现：玩家开枪引来治安人员、柜台换人后，这边的表情逻辑还在给新人换脸，
            // 结果立绘与对话框一起串位（真机踩过）。
            if (!ReferenceEquals(FindCurrent(), set)) return;

            string key = set.KeyOf(state);
            if (string.IsNullOrEmpty(key)) return;
            try
            {
                Sprite sp;
                if (SpriteDict.Instance == null || SpriteDict.Instance.spriteDictionary == null) return;
                if (!SpriteDict.Instance.spriteDictionary.TryGetValue(key, out sp) || sp == null)
                {
                    // SpriteDict 可能被游戏重建过（结束一天 / 载入存档），这里补注册一次再取
                    DspPortrait.RegisterSprite(key, key);
                    if (!SpriteDict.Instance.spriteDictionary.TryGetValue(key, out sp) || sp == null)
                    {
                        DspLog.Warn("expression sprite missing: " + key);
                        return;
                    }
                }

                StoreClientMono mono = StoreClientMono.Instance;
                if (mono != null && mono.image != null)
                {
                    mono.image.sprite = sp;
                }

                // 同步到蓝图，避免下次刷新（例如重新进场）又读回默认图
                PlayerStore ps = DspHost.Store;
                StoreClientInstance inst = ps == null ? null : ps.currentClientInstance;
                if (inst != null)
                {
                    StoreClient bp = inst.GetClientBlueprint();
                    if (bp != null && Find(bp.identifier) == set) bp.spriteName = key;
                }

                DspLog.Info("expression -> " + set.Name + "." + state + " (" + key + ")");
            }
            catch (Exception e) { DspLog.Error("expression apply failed", e); }
        }

        /// <summary>把当前客户切到某个表情（不指定表情集时自动查）。</summary>
        internal static void ApplyToCurrent(DspExpression state)
        {
            DspExpressionSet set = FindCurrent();
            if (set != null) Apply(set, state);
        }

        /// <summary>当前柜台这位客户是否成交过（按对象引用比对，新客户不会误判）。</summary>
        internal static bool CurrentDealt
        {
            get
            {
                PlayerStore ps = DspHost.Store;
                StoreClientInstance inst = ps == null ? null : ps.currentClientInstance;
                StoreClient bp = inst == null ? null : inst.GetClientBlueprint();
                return bp != null && ReferenceEquals(bp, _dealtClient);
            }
        }

        /// <summary>是否已经为这次"空手离开"补过台词（防递归）。</summary>
        internal static bool EmptyLeavePending { get { return _emptyLeavePending; } }

        /// <summary>开枪当帧调用：把"被打死的那位"记下来（原版走存活者分支时不记）。</summary>
        internal static void NoteShotClient()
        {
            try
            {
                StoreUIManager ui = StoreUIManager.Instance;
                if (ui == null || !ui.isShot) return;          // 走了 ShootSurvivor 分支就不算打死
                PlayerStore ps = DspHost.Store;
                StoreClientInstance cur = ps == null ? null : ps.currentClientInstance;
                _shotDeadClient = cur == null ? null : cur.GetClientBlueprint();
                if (_shotDeadClient != null)
                    DspLog.Info("expression: shot dead -> " + _shotDeadClient.identifier);
            }
            catch (Exception e) { DspLog.Error("expression NoteShotClient failed", e); }
        }

        /// <summary>
        /// 空手离开：切失落表情 + 播一句她的失落台词，并标记"已经补过"。
        /// 返回 false 表示这次不该补（例如没有配置失落台词）。
        /// </summary>
        internal static bool BeginEmptyLeave(DspExpressionSet set)
        {
            if (set == null) return false;
            if (IsClientShotDead()) return false;   // 已经被打死，别再让她开口
            try
            {
                CancelRevert();
                Apply(set, DspExpression.Sad);
                string emptyLine = set.NextEmptyLeaveLine();
                if (string.IsNullOrEmpty(emptyLine))
                {
                    _emptyLeavePending = true;
                    return true;      // 没配台词也要把表情切好，然后放她走
                }
                _emptyLeavePending = true;
                var d = new Dialogue().SetText(set.Name, emptyLine);
                bool started = DialogUIManager.Instance.StartDialogue(d, forcedStart: true);
                DspLog.Info("expression empty-leave line (" + set.Name + ") started=" + started);
                return true;
            }
            catch (Exception e)
            {
                DspLog.Error("expression BeginEmptyLeave failed", e);
                return false;
            }
        }

        /// <summary>
        /// 成交后离开：切高兴 + 播一句成交台词（如果原版正在播 allDoneDialogue 就不要插话）。
        /// </summary>
        internal static bool BeginDealLeave(DspExpressionSet set)
        {
            if (set == null) return false;
            if (IsClientShotDead()) return false;   // 已经被打死，别再让她开口
            try
            {
                CancelRevert();
                Apply(set, DspExpression.Happy);
                string dealLine = set.NextDealLeaveLine();
                if (string.IsNullOrEmpty(dealLine))
                {
                    _emptyLeavePending = true;
                    return true;
                }
                // 兜底去重：正常情况下 allDoneDialogue 播完后 LeaveLineShown 已经拦下了这次遣散，
                // 走不到这里。只有"成交了但需求没全满足、玩家自己点打发"才会进来，
                // 此时再比一次当前对话文本，避免万一重复。 
                var cur = DialogUIManager.Instance == null ? null : DialogUIManager.Instance.currentDialog;
                if (cur != null && cur.plainText == dealLine)
                {
                    _emptyLeavePending = true;
                    DspLog.Info("expression deal-leave already shown, skip");
                    return true;
                }
                _emptyLeavePending = true;
                var d = new Dialogue().SetText(set.Name, dealLine);
                bool started = DialogUIManager.Instance.StartDialogue(d, forcedStart: true);
                DspLog.Info("expression deal-leave line (" + set.Name + ") started=" + started);
                return true;
            }
            catch (Exception e)
            {
                DspLog.Error("expression BeginDealLeave failed", e);
                return false;
            }
        }

        /// <summary>
        /// 当前这位客户是不是刚被霰弹枪打死（或正在被治安带走）。
        /// 这两种情况下她都不该再开口 —— 尸体说话就是 bug。
        ///
        /// 不能只看 StoreUIManager.isShot：原版在死亡动画/清场过程中就会把它复位，
        /// 而"离开补台词"要晚一秒多才跑，那时它已是 false。所以还要看 NoteShotClient 记下的人。
        /// </summary>
        internal static bool IsClientShotDead()
        {
            // 1) 瞬时状态：刚开枪 / 正在被治安带走
            StoreUIManager ui = StoreUIManager.Instance;
            if (ui != null && ui.isShot) return true;
            PlayerStore ps = DspHost.Store;
            if (ps != null && ps.isClientBeingArrested) return true;

            // 2) 记录下来的那位：他已经被打死了，后续任何"离开台词"都不该出现
            if (_shotDeadClient != null)
            {
                StoreClientInstance cur = ps == null ? null : ps.currentClientInstance;
                if (cur == null) return true;                    // 客户已被清场，正是死亡流程
                StoreClient bp = cur.GetClientBlueprint();
                if (bp == null || ReferenceEquals(bp, _shotDeadClient)) return true;
            }
            return false;
        }

        /// <summary>当前是否有对话正在播（原版自己播 allDoneDialogue 时要放行，别插话）。</summary>
        internal static bool HasActiveDialog()
        {
            return DialogUIManager.Instance != null && DialogUIManager.Instance.currentDialog != null;
        }

        // ------------------------------------------------------------ 高兴表情的定时回退

        /// <summary>成交后让高兴表情保持 <see cref="HappyHoldSeconds"/> 秒，然后自动回默认表情。</summary>
        internal static void ScheduleRevert(DspExpressionSet set)
        {
            _holdSet = set;
            _holdDeadline = Time.time + HappyHoldSeconds;
        }

        /// <summary>要离开了（切了 Happy/Sad 收尾），取消定时器，免得把离开表情又拉回微笑。</summary>
        internal static void CancelRevert()
        {
            _holdSet = null;
            _holdDeadline = 0f;
        }

        /// <summary>每帧心跳：到点了就切回默认表情。被枪指着（Afraid）时不覆盖。</summary>
        internal static void Tick()
        {
            if (_holdDeadline <= 0f || _holdSet == null) return;
            if (Time.time < _holdDeadline) return;

            DspExpressionSet set = _holdSet;
            _holdSet = null;
            _holdDeadline = 0f;
            try
            {
                StoreClientMono mono = StoreClientMono.Instance;
                if (mono == null || mono.image == null || mono.image.sprite == null) return;
                string cur = mono.image.sprite.name;
                if (cur == set.AfraidKey) return;          // 正被枪指着，别打断
                if (cur != set.HappyKey) return;           // 已经不是高兴了（例如已离开），不动
                if (FindCurrent() != set) return;          // 人已经走了
                Apply(set, DspExpression.Neutral);
            }
            catch (Exception e) { DspLog.Error("expression revert tick failed", e); }
        }

        /// <summary>启动时把所有表情图注册进 SpriteDict。</summary>
        internal static void RegisterSprites()
        {
            for (int i = 0; i < _sets.Count; i++)
            {
                DspExpressionSet s = _sets[i];
                RegisterOne(s.NeutralKey);
                RegisterOne(s.HappyKey);
                RegisterOne(s.SadKey);
                RegisterOne(s.AfraidKey);
            }
        }

        private static void RegisterOne(string spriteKey)
        {
            if (string.IsNullOrEmpty(spriteKey)) return;
            // 约定：贴图文件名与 sprite key 同名
            DspPortrait.RegisterSprite(spriteKey, spriteKey);
        }
    }

    /// <summary>
    /// 记录"谁被这一枪打死了"。
    ///
    /// StoreUIManager.Shoot() 里 isShot 置真之后，原版在死亡动画与清场过程中就会把它复位；
    /// 而我们的"离开补台词"要晚一秒多才跑，靠瞬时标志根本拦不住 —— 于是尸体还会说话。
    /// 这里在开枪当帧把被打的那位记下来，直到下一位客户上台才清。
    /// </summary>
    [HarmonyPatch(typeof(StoreUIManager), "Shoot")]
    internal static class DspExpressionShootReloadPatch
    {
        private static void Postfix()
        {
            try { DspExpressions.NoteShotClient(); }
            catch (Exception e) { DspLog.Error("expression shoot postfix failed", e); }
        }
    }

    /// <summary>
    /// 被枪指着 → 害怕。用"进入/退出射击模式"作为判据：
    /// 玩家端起霰弹枪就对她是威胁，收起来就恢复。
    /// 与具体角色无关，只对注册过表情集的客户生效。
    /// </summary>
    [HarmonyPatch(typeof(StoreUIManager), "EnterShootingMode")]
    internal static class DspExpressionEnterShootingPatch
    {
        private static void Postfix()
        {
            try
            {
                DspExpressionSet set = DspExpressions.FindCurrent();
                if (set == null) return;
                DspExpressions.ApplyToCurrent(DspExpression.Afraid);

                // 这里**只切表情，不播台词**。
                // 台词交给原版的拔枪反应（客户工厂里设的 unholsterDialogue）去播：
                // 那个时机由游戏自己掌握，不会跟"开枪引来治安人员"这类事件抢同一个对话框。
                // 真机踩过：两边都 StartDialogue(forcedStart) 会让立绘与对话框一起串位。
            }
            catch (Exception e) { DspLog.Error("expression enter shooting failed", e); }
        }
    }

    [HarmonyPatch(typeof(StoreUIManager), "ExitShootingMode")]
    internal static class DspExpressionExitShootingPatch
    {
        private static void Postfix()
        {
            try { DspExpressions.ApplyToCurrent(DspExpression.Neutral); }
            catch (Exception e) { DspLog.Error("expression exit shooting failed", e); }
        }
    }

    /// <summary>
    /// 「打发 / 驱散」的台词与表情。
    ///
    /// 原版行为核对过：点「打发」直接调 DismissCurrentClient，**不播任何对话**；
    /// 而 allDoneDialogue 只在"成交且客户需求全满足"时才由 OnDealAccepted 播。
    /// 所以"什么都没买就把人赶走"这条路原本是静默的 —— 这里补一句失落台词再放她走。
    ///
    /// 做法：Prefix 拦下这一次遣散 → 切失落表情 + 播台词 → 延时 1.8 秒再真正遣散。
    /// 只拦一次（_emptyLeavePending 标记），第二次进来的就是我们自己发起的，直接放行。
    /// 关店流程（EndAndClose）里状态已不是 OPEN，也直接放行，免得打烊时突然冒一句台词。
    /// </summary>
    [HarmonyPatch(typeof(PlayerStore), "DismissCurrentClient")]
    internal static class DspExpressionDismissPatch
    {
        private static bool Prefix(bool callNextWhenPossible, bool right, bool interruptDialog)
        {
            try
            {
                if (DspExpressions.EmptyLeavePending) return true;     // 我们自己发起的那次，放行
                // 被霰弹枪打死 / 正被治安带走：不补台词也不切表情，交给原版收尾
                if (DspExpressions.IsClientShotDead()) return true;

                DspExpressionSet set = DspExpressions.FindCurrent();
                if (set == null)
                {
                    // 没有注册表情集的客户（芙蕾雅本人那条线）：
                    // 业务没做完却被遣散时，原版是静默的 —— 补一句收场语再走。
                    if (DspExpressions.TrySayFarewell(callNextWhenPossible, right, interruptDialog)) return false;
                    return true;
                }
                // allDoneDialogue 已经把再见说过了（成交且需求全满足时的正常收尾），
                // 这里再补一句就会变成"成交 + 空手走"两句连着播。直接放行。
                if (DspExpressions.LeaveLineShown) return true;
                PlayerStore ps = DspHost.Store;
                if (ps == null || ps.storeState != PlayerStore.StoreState.OPEN) return true;

                if (DspExpressions.CurrentDealt)
                {
                    // 成交过：补一句成交离开台词（若原版 allDone 已经在播同一句，BeginDealLeave 内部会跳过）
                    if (!DspExpressions.BeginDealLeave(set)) return true;
                }
                else
                {
                    if (!DspExpressions.BeginEmptyLeave(set)) return true;
                }

                // 延时真正遣散：让玩家把那句话看完
                if (StoreUIManager.Instance != null)
                {
                    StoreUIManager.Instance.StartCoroutine(MetaHelper.WaitAndDo(1.8f, () =>
                    {
                        try
                        {
                            PlayerStore store = DspHost.Store;
                            if (store != null) store.DismissCurrentClient(callNextWhenPossible, right, interruptDialog);
                        }
                        catch (Exception e) { DspLog.Error("expression delayed dismiss failed", e); }
                    }));
                }
                return false;   // 跳过这一次原本的遣散
            }
            catch (Exception e)
            {
                DspLog.Error("expression dismiss prefix failed", e);
                return true;
            }
        }
    }

    /// <summary>每帧心跳：负责"高兴几秒后回微笑"的定时回退。</summary>
    [HarmonyPatch(typeof(StoreUIManager), "Update")]
    internal static class DspExpressionTickPatch
    {
        private static void Postfix()
        {
            try { DspExpressions.Tick(); }
            catch (Exception e) { DspLog.Error("expression tick patch failed", e); }
        }
    }
}
