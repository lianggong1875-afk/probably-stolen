using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace FreyaCornell
{
    /// <summary>差分表情的四种状态。以后新角色想加更多，扩这个枚举即可。</summary>
    internal enum FreyaExpression
    {
        Neutral,   // 平时
        Happy,     // 成交后
        Sad,       // 什么都没交易就离开
        Afraid,    // 被霰弹枪指着
    }

    /// <summary>
    /// 一个角色的差分表情配置。任何角色都能注册一套，与"是谁"无关。
    /// </summary>
    internal sealed class FreyaExpressionSet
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

        internal string KeyOf(FreyaExpression e)
        {
            switch (e)
            {
                case FreyaExpression.Happy: return HappyKey;
                case FreyaExpression.Sad: return SadKey;
                case FreyaExpression.Afraid: return AfraidKey;
                default: return NeutralKey;
            }
        }
    }

    /// <summary>
    /// 通用差分表情系统（不绑定具体角色）。
    ///
    /// 挂接方式：
    ///   1. 角色注册一套 FreyaExpressionSet（4 张 SpriteDict key + 两句离开台词）
    ///   2. 客户工厂在 return 之前调一次 FreyaExpressions.AttachClient(c)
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
    internal static class FreyaExpressions
    {
        private static readonly List<FreyaExpressionSet> _sets = new List<FreyaExpressionSet>();
        private static readonly Dictionary<string, FreyaExpressionSet> _byClient =
            new Dictionary<string, FreyaExpressionSet>();

        /// <summary>成交后高兴表情保持几秒（数秒后自动回到默认表情）。</summary>
        internal const float HappyHoldSeconds = 3.0f;

        private static FreyaExpressionSet _holdSet;
        private static float _holdDeadline;

        /// <summary>
        /// 成交过的那个客户蓝图对象。
        /// 必须按**对象引用**记，不能用全局布尔：dismiss 会触发下一位客户生成，
        /// 新客户 attach 时会把布尔重置掉，导致明明成交了却被判成空手离开。
        /// </summary>
        private static StoreClient _dealtClient;
        private static bool _emptyLeavePending;

        internal static void Register(FreyaExpressionSet set)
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
                FreyaLog.Info("expressions registered: " + set.Name + " [" + string.Join(",", set.ClientIds) + "]");
            }
            catch (Exception e) { FreyaLog.Error("expressions register failed", e); }
        }

        internal static FreyaExpressionSet Find(string clientId)
        {
            if (string.IsNullOrEmpty(clientId)) return null;
            FreyaExpressionSet set;
            return _byClient.TryGetValue(clientId, out set) ? set : null;
        }

        /// <summary>当前柜台上这位客户属于哪个表情集（不占场就返回 null）。</summary>
        internal static FreyaExpressionSet FindCurrent()
        {
            try
            {
                StoreClientInstance inst = PlayerStore.Instance.currentClientInstance;
                if (inst == null) return null;
                StoreClient bp = inst.GetClientBlueprint();
                return bp == null ? null : Find(bp.identifier);
            }
            catch { return null; }
        }

        /// <summary>给一个客户蓝图挂上"成交标记 + 离开前切表情"。</summary>
        internal static void AttachClient(StoreClient c)
        {
            if (c == null) return;
            try
            {
                FreyaExpressionSet set = Find(c.identifier);
                if (set == null) return;

                bool[] dealt = { false };
                _emptyLeavePending = false;

                // 成交：记一笔，立刻切高兴，并在数秒后自动切回默认表情
                c.onDealAccepted = (Action)Delegate.Combine(c.onDealAccepted, (Action)(() =>
                {
                    try
                    {
                        dealt[0] = true;
                        try { _dealtClient = PlayerStore.Instance.currentClientInstance?.GetClientBlueprint(); }
                        catch { _dealtClient = null; }
                        Apply(set, FreyaExpression.Happy);
                        ScheduleRevert(set);
                    }
                    catch (Exception e) { FreyaLog.Error("expression onDealAccepted failed", e); }
                }));

                // 玩家点「打点（打发）」离开：这一刻才决定说哪句、切哪张脸
                if (c.allDoneDialogue == null) c.allDoneDialogue = new Dialogue();
                c.allDoneDialogue.SetStartAction((Action)(() =>
                {
                    try
                    {
                        CancelRevert();      // 要走了，别再被定时器拉回微笑
                        bool ok = dealt[0];
                        Apply(set, ok ? FreyaExpression.Happy : FreyaExpression.Sad);
                        string line = ok ? set.DealLeaveLine : set.EmptyLeaveLine;
                        if (!string.IsNullOrEmpty(line))
                        {
                            c.allDoneDialogue.SetText(c.displayName, line);
                        }
                    }
                    catch (Exception e) { FreyaLog.Error("expression allDone startAction failed", e); }
                }));

                // allDoneDialogue 默认自带"说完就离开"，这里不覆盖，只保证表情已经切好。
                FreyaLog.Info("expression attached: " + c.identifier);
            }
            catch (Exception e) { FreyaLog.Error("expression attach failed", e); }
        }

        /// <summary>把某个表情应用到"当前柜台客户"。</summary>
        internal static void Apply(FreyaExpressionSet set, FreyaExpression state)
        {
            if (set == null) return;
            string key = set.KeyOf(state);
            if (string.IsNullOrEmpty(key)) return;
            try
            {
                Sprite sp;
                if (SpriteDict.Instance == null || SpriteDict.Instance.spriteDictionary == null) return;
                if (!SpriteDict.Instance.spriteDictionary.TryGetValue(key, out sp) || sp == null)
                {
                    // SpriteDict 可能被游戏重建过（结束一天 / 载入存档），这里补注册一次再取
                    FreyaPortrait.RegisterSprite(key, key);
                    if (!SpriteDict.Instance.spriteDictionary.TryGetValue(key, out sp) || sp == null)
                    {
                        FreyaLog.Warn("expression sprite missing: " + key);
                        return;
                    }
                }

                StoreClientMono mono = StoreClientMono.Instance;
                if (mono != null && mono.image != null)
                {
                    mono.image.sprite = sp;
                }

                // 同步到蓝图，避免下次刷新（例如重新进场）又读回默认图
                StoreClientInstance inst = PlayerStore.Instance.currentClientInstance;
                if (inst != null)
                {
                    StoreClient bp = inst.GetClientBlueprint();
                    if (bp != null && Find(bp.identifier) == set) bp.spriteName = key;
                }

                FreyaLog.Info("expression -> " + set.Name + "." + state + " (" + key + ")");
            }
            catch (Exception e) { FreyaLog.Error("expression apply failed", e); }
        }

        /// <summary>把当前客户切到某个表情（不指定表情集时自动查）。</summary>
        internal static void ApplyToCurrent(FreyaExpression state)
        {
            FreyaExpressionSet set = FindCurrent();
            if (set != null) Apply(set, state);
        }

        /// <summary>当前柜台这位客户是否成交过（按对象引用比对，新客户不会误判）。</summary>
        internal static bool CurrentDealt
        {
            get
            {
                try
                {
                    StoreClientInstance inst = PlayerStore.Instance.currentClientInstance;
                    StoreClient bp = inst == null ? null : inst.GetClientBlueprint();
                    return bp != null && ReferenceEquals(bp, _dealtClient);
                }
                catch { return false; }
            }
        }

        /// <summary>是否已经为这次"空手离开"补过台词（防递归）。</summary>
        internal static bool EmptyLeavePending { get { return _emptyLeavePending; } }

        /// <summary>
        /// 空手离开：切失落表情 + 播一句她的失落台词，并标记"已经补过"。
        /// 返回 false 表示这次不该补（例如没有配置失落台词）。
        /// </summary>
        internal static bool BeginEmptyLeave(FreyaExpressionSet set)
        {
            if (set == null) return false;
            try
            {
                CancelRevert();
                Apply(set, FreyaExpression.Sad);
                if (string.IsNullOrEmpty(set.EmptyLeaveLine))
                {
                    _emptyLeavePending = true;
                    return true;      // 没配台词也要把表情切好，然后放她走
                }
                _emptyLeavePending = true;
                var d = new Dialogue().SetText(set.Name, set.EmptyLeaveLine);
                bool started = DialogUIManager.Instance.StartDialogue(d, forcedStart: true);
                FreyaLog.Info("expression empty-leave line (" + set.Name + ") started=" + started);
                return true;
            }
            catch (Exception e)
            {
                FreyaLog.Error("expression BeginEmptyLeave failed", e);
                return false;
            }
        }

        /// <summary>
        /// 成交后离开：切高兴 + 播一句成交台词（如果原版正在播 allDoneDialogue 就不要插话）。
        /// </summary>
        internal static bool BeginDealLeave(FreyaExpressionSet set)
        {
            if (set == null) return false;
            try
            {
                CancelRevert();
                Apply(set, FreyaExpression.Happy);
                if (string.IsNullOrEmpty(set.DealLeaveLine))
                {
                    _emptyLeavePending = true;
                    return true;
                }
                // 原版 allDoneDialogue 播的就是这句（AttachClient 里已把它改写成成交台词），
                // 已经说过了就不再重复，直接放行让她走。
                try
                {
                    var cur = DialogUIManager.Instance == null ? null : DialogUIManager.Instance.currentDialog;
                    if (cur != null && cur.plainText == set.DealLeaveLine)
                    {
                        _emptyLeavePending = true;
                        FreyaLog.Info("expression deal-leave already shown, skip");
                        return true;
                    }
                }
                catch { }
                _emptyLeavePending = true;
                var d = new Dialogue().SetText(set.Name, set.DealLeaveLine);
                bool started = DialogUIManager.Instance.StartDialogue(d, forcedStart: true);
                FreyaLog.Info("expression deal-leave line (" + set.Name + ") started=" + started);
                return true;
            }
            catch (Exception e)
            {
                FreyaLog.Error("expression BeginDealLeave failed", e);
                return false;
            }
        }

        /// <summary>当前是否有对话正在播（原版自己播 allDoneDialogue 时要放行，别插话）。</summary>
        internal static bool HasActiveDialog()
        {
            try
            {
                return DialogUIManager.Instance != null && DialogUIManager.Instance.currentDialog != null;
            }
            catch { return false; }
        }

        // ------------------------------------------------------------ 高兴表情的定时回退

        /// <summary>成交后让高兴表情保持 <see cref="HappyHoldSeconds"/> 秒，然后自动回默认表情。</summary>
        internal static void ScheduleRevert(FreyaExpressionSet set)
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

            FreyaExpressionSet set = _holdSet;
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
                Apply(set, FreyaExpression.Neutral);
            }
            catch (Exception e) { FreyaLog.Error("expression revert tick failed", e); }
        }

        /// <summary>启动时把所有表情图注册进 SpriteDict。</summary>
        internal static void RegisterSprites()
        {
            for (int i = 0; i < _sets.Count; i++)
            {
                FreyaExpressionSet s = _sets[i];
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
            FreyaPortrait.RegisterSprite(spriteKey, spriteKey);
        }
    }

    /// <summary>
    /// 被枪指着 → 害怕。用"进入/退出射击模式"作为判据：
    /// 玩家端起霰弹枪就对她是威胁，收起来就恢复。
    /// 与具体角色无关，只对注册过表情集的客户生效。
    /// </summary>
    [HarmonyPatch(typeof(StoreUIManager), "EnterShootingMode")]
    internal static class FreyaExpressionEnterShootingPatch
    {
        private static void Postfix()
        {
            try
            {
                FreyaExpressionSet set = FreyaExpressions.FindCurrent();
                if (set == null) return;
                FreyaExpressions.ApplyToCurrent(FreyaExpression.Afraid);
                // 有配"被枪指着"的台词就念一句（不打断其它逻辑，纯演出）
                if (!string.IsNullOrEmpty(set.ThreatLine) && !FreyaExpressions.HasActiveDialog())
                {
                    var d = new Dialogue().SetText(set.Name, set.ThreatLine);
                    DialogUIManager.Instance.StartDialogue(d, forcedStart: true);
                    FreyaLog.Info("expression threat line (" + set.Name + ")");
                }
            }
            catch (Exception e) { FreyaLog.Error("expression enter shooting failed", e); }
        }
    }

    [HarmonyPatch(typeof(StoreUIManager), "ExitShootingMode")]
    internal static class FreyaExpressionExitShootingPatch
    {
        private static void Postfix()
        {
            try { FreyaExpressions.ApplyToCurrent(FreyaExpression.Neutral); }
            catch (Exception e) { FreyaLog.Error("expression exit shooting failed", e); }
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
    internal static class FreyaExpressionDismissPatch
    {
        private static bool Prefix(bool callNextWhenPossible, bool right, bool interruptDialog)
        {
            try
            {
                FreyaExpressionSet set = FreyaExpressions.FindCurrent();
                if (set == null) return true;
                if (FreyaExpressions.EmptyLeavePending) return true;     // 我们自己发起的那次，放行
                if (PlayerStore.Instance == null ||
                    PlayerStore.Instance.storeState != PlayerStore.StoreState.OPEN) return true;

                if (FreyaExpressions.CurrentDealt)
                {
                    // 成交过：补一句成交离开台词（若原版 allDone 已经在播同一句，BeginDealLeave 内部会跳过）
                    if (!FreyaExpressions.BeginDealLeave(set)) return true;
                }
                else
                {
                    if (!FreyaExpressions.BeginEmptyLeave(set)) return true;
                }

                // 延时真正遣散：让玩家把那句话看完
                if (StoreUIManager.Instance != null)
                {
                    StoreUIManager.Instance.StartCoroutine(MetaHelper.WaitAndDo(1.8f, () =>
                    {
                        try { PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible, right, interruptDialog); }
                        catch (Exception e) { FreyaLog.Error("expression delayed dismiss failed", e); }
                    }));
                }
                return false;   // 跳过这一次原本的遣散
            }
            catch (Exception e)
            {
                FreyaLog.Error("expression dismiss prefix failed", e);
                return true;
            }
        }
    }

    /// <summary>每帧心跳：负责"高兴几秒后回微笑"的定时回退。</summary>
    [HarmonyPatch(typeof(StoreUIManager), "Update")]
    internal static class FreyaExpressionTickPatch
    {
        private static void Postfix()
        {
            try { FreyaExpressions.Tick(); }
            catch (Exception e) { FreyaLog.Error("expression tick patch failed", e); }
        }
    }
}
