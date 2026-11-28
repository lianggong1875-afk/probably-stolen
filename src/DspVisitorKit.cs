using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpacePawn
{
    /// <summary>
    /// 额外角色独立周池与散客脚手架（深模块，参考 Sakurazaki 熟客独立池范式）：
    ///   · 独立周日程池（TryWeeklyVisit）：不进 generalPool，每周严格只来 1 次、周内随机日期；
    ///     - 首次出场：满足天数与店铺吸引力门槛后以「首见卖家」形态上门（给名片 + 个人电话 + 固定贩卖货）；
    ///     - 后续周常：每周固定 1 次随机日期以「买家」形态上门；
    ///     - 后续贩卖：仅由拨打个人电话预约次日上门（CD = 7 天）。
    ///   · 队列防重入与插位：入队前按 clientStack 去重，并插到靠前位次避免被普通客压掉。
    ///   · 卖家去重加权发池 + 防丢货上柜台（StockFromPools + BindStockOnce）。
    ///   · 统一收尾（AddBasicDialog 后安全覆写成交/告别台词与离场留白 + AttachClient）。
    /// </summary>
    internal static class DspVisitorKit
    {
        internal const string FlagMet = "met";
        private const string VarWeekId = "week_id";
        private const string VarWeekDay = "week_day";
        private const string VarWeekDone = "week_done";

        internal static string Pick(string[] lines)
        {
            if (lines == null || lines.Length == 0) return null;
            int i = RNG.GetRandomInt(0, lines.Length - 1);
            if (i < 0 || i >= lines.Length) i = 0;
            return lines[i];
        }

        internal static string[] PickSet(string[][] sets)
        {
            if (sets == null || sets.Length == 0) return new[] { "……" };
            int i = RNG.GetRandomInt(0, sets.Length - 1);
            if (i < 0 || i >= sets.Length) i = 0;
            return sets[i];
        }

        internal static Dialogue AppendIntroLines(StoreClient c, string speaker, string[] lines)
        {
            if (lines == null || lines.Length == 0) return c.mainDialogue.SetText(speaker, "……");
            Dialogue cur = c.mainDialogue.SetText(speaker, lines[0]);
            for (int i = 1; i < lines.Length; i++)
                cur = cur.NextDialogue().SetText(speaker, lines[i]);
            return cur;
        }

        internal static void ApplyFixedNpcSlots(
            StoreClient c,
            string speaker,
            string repeatLine = null,
            string glasseLine = null,
            string interogationLine = null,
            string arrestLine = null,
            string wrongItemLine = null,
            string rightItemLine = null)
        {
            if (c == null) return;
            if (!string.IsNullOrEmpty(repeatLine))
                c.repeatDialogue = new Dialogue().SetText(speaker, repeatLine);
            if (!string.IsNullOrEmpty(glasseLine))
                c.glasseDialogue = new Dialogue().SetText(speaker, glasseLine);
            if (!string.IsNullOrEmpty(interogationLine))
                c.interogationDialogue = new Dialogue().SetText(speaker, interogationLine);
            if (!string.IsNullOrEmpty(arrestLine))
                c.customOnArrestDialogue = new Dialogue().SetText(speaker, arrestLine);
            if (!string.IsNullOrEmpty(wrongItemLine))
                c.placedWrongItemWhenSellingToDialogue = new Dialogue().SetText(speaker, wrongItemLine);
            if (!string.IsNullOrEmpty(rightItemLine))
                c.placeRightItemWhenSellingToDialogue = new Dialogue().SetText(speaker, rightItemLine);
        }

        internal static void RemoveFromFutureQueue(PlayerStore store, string clientId)
        {
            if (store == null || string.IsNullOrEmpty(clientId)) return;
            if (store.futurStoreClientIdQueue == null || store.futurStoreClientDayQueue == null) return;
            for (int i = store.futurStoreClientIdQueue.Count - 1; i >= 0; i--)
            {
                if (store.futurStoreClientIdQueue[i] == clientId)
                {
                    store.futurStoreClientIdQueue.RemoveAt(i);
                    if (i < store.futurStoreClientDayQueue.Count)
                        store.futurStoreClientDayQueue.RemoveAt(i);
                }
            }
        }

        internal static bool IsAtCounter(string clientId)
        {
            PlayerStore store = DspHost.Store;
            if (store == null || store.currentClientInstance == null) return false;
            StoreClient bp = store.currentClientInstance.GetClientBlueprint();
            return bp != null && bp.identifier == clientId;
        }

        internal static void FinalizeVisitor(
            StoreClient c, string speaker, string dealLine, string emptyLeaveLine)
        {
            c.AddBasicDialog();
            if (!string.IsNullOrEmpty(dealLine))
                c.acceptDealDialogue = new Dialogue().SetText(speaker, dealLine);

            c.allDoneDialogue = new Dialogue()
                .SetText(speaker, emptyLeaveLine ?? "")
                .SetEndAction(() => DspHost.DismissCurrentClient(callNextWhenPossible: false));
            c.allDoneDialogue.endActionDelay = DspHost.LingerSeconds;

            c.CompleteClientCreation();
            DspExpressions.AttachClient(c);
        }

        internal static void BindStockOnce(StoreClient c, Dialogue lastIntro, Action stockAction)
        {
            if (c == null || stockAction == null) return;
            OnceGate gate = new OnceGate();
            Action guarded = () =>
            {
                if (!gate.TryEnter()) return;
                stockAction();
            };
            c.OnArrival = (Action)Delegate.Combine(c.OnArrival, guarded);
            if (c.mainDialogue != null)
                c.mainDialogue.startAction = (Action)Delegate.Combine(c.mainDialogue.startAction, guarded);
            if (lastIntro != null)
                lastIntro.endAction = (Action)Delegate.Combine(lastIntro.endAction, guarded);
        }

        /// <summary>首见交付名片与解锁私人电话（挂在进店/末句的一次性回调上，保证提前打烊不丢名片）。</summary>
        internal static void BindFirstMeetCardOnce(
            StoreClient c,
            Dialogue lastIntro,
            string stateKey,
            string bookId,
            string fallbackTitle,
            string fallbackAuthor,
            string fallbackBody,
            Action unlockPhoneAction,
            string logTag)
        {
            if (c == null) return;
            OnceGate gate = new OnceGate();
            Action grant = () =>
            {
                if (!gate.TryEnter()) return;
                if (DspState.Has(stateKey, FlagMet)) return;
                try
                {
                    DspState.Set(stateKey, FlagMet);
                    GameItem card = DspBooks.Spawn(bookId);
                    if (card == null)
                        card = PreBuiltItemHelper.CreateHandnote(fallbackBody, fallbackTitle, fallbackAuthor, 0);
                    DspStock.Place(card, logTag + " business card", owned: true);
                    unlockPhoneAction?.Invoke();
                    DspLog.Info(logTag + ": first-meet card granted & phone unlocked");
                }
                catch (Exception e) { DspLog.Error(logTag + " first-meet card grant failed", e); }
            };
            if (lastIntro != null)
                lastIntro.endAction = (Action)Delegate.Combine(lastIntro.endAction, grant);
            c.OnDismiss = (Action)Delegate.Combine(c.OnDismiss, grant);
        }

        internal static void StockFromPools(
            string tag, string[][] pools, int minCount, int maxCount)
        {
            if (pools == null || pools.Length == 0) return;
            DspStock.ResetCounters();
            try
            {
                int n = UnityEngine.Random.Range(minCount, maxCount + 1);
                List<string> picked = new List<string>(n);
                for (int i = 0; i < n; i++)
                {
                    string id = PickUnusedId(pools, picked);
                    if (id == null) break;
                    GameItem it = DspHost.TrySpawnItem(id);
                    if (it == null) continue;
                    DspStock.Place(it, tag + ": " + id, owned: false);
                    picked.Add(id);
                }
                DspLog.Info(tag + " stocking " + picked.Count + " items -> " + DspStock.Summary());
            }
            catch (Exception e) { DspLog.Error(tag + " StockFromPools failed", e); }
        }

        private static string PickUnusedId(string[][] pools, List<string> used)
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                string[] pool = pools[UnityEngine.Random.Range(0, pools.Length)];
                if (pool == null || pool.Length == 0) continue;
                string id = pool[UnityEngine.Random.Range(0, pool.Length)];
                if (!string.IsNullOrEmpty(id) && !used.Contains(id)) return id;
            }
            return null;
        }

        /// <summary>检查当前队列是否已排入该角色的任意形态（防电话预约与周常/展示柜重复叠客）。</summary>
        internal static bool IsAlreadyQueued(StoreClientManager manager, string buyId, string sellId)
        {
            if (manager == null || manager.clientStack == null) return false;
            for (int i = 0; i < manager.clientStack.Count; i++)
            {
                StoreClient sc = manager.clientStack[i];
                if (sc == null) continue;
                if (sc.identifier == buyId || sc.identifier == sellId) return true;
            }
            return false;
        }

        /// <summary>
        /// 独立周日程池调度器（纯规则 + 持久化，每周严格只来 1 次、周内随机日期）：
        ///   · 未达 minDay 或店铺吸引力 &lt; minAttractiveness：不排期；
        ///   · 当天队列里已有该角色（例如电话约了今天卖货或展柜已吸客）：不重复叠加；
        ///   · 首次出场（未 met）：排入 sellClientId（固定贩卖 + 给名片电话）；
        ///   · 后续每周（已 met）：排入 buyClientId（固定为买家）；
        ///   · 完成标记在客户真正离店（OnDismiss）时写入，提前关店未见到则次日自动补见。
        /// </summary>
        internal static bool TryWeeklyVisit(
            StoreClientManager manager,
            int day,
            string stateKey,
            int minDay,
            int minAttractiveness,
            string buyClientId,
            string sellClientId,
            string logName)
        {
            try
            {
                if (manager == null || day < minDay) return false;

                PlayerStore store = DspHost.Store;
                if (store == null) return false;
                if (minAttractiveness > 0 && store.GetCurrentStoreAttractiveness() < minAttractiveness)
                    return false;

                // 今天队列里已经有她（如电话约的卖家或展柜吸来的买家）就不重复排
                if (IsAlreadyQueued(manager, buyClientId, sellClientId)) return false;

                int week = (day - 1) / 7;
                if (DspState.GetValue(stateKey, VarWeekDone, -1) == week) return false;

                int plannedWeek = DspState.GetValue(stateKey, VarWeekId, -1);
                int plannedDay = DspState.GetValue(stateKey, VarWeekDay, -1);
                int weekEnd = (week + 1) * 7;

                if (plannedWeek != week || plannedDay < day || plannedDay > weekEnd)
                {
                    int start = Math.Max(day, week * 7 + 1);
                    plannedDay = start >= weekEnd ? start : RNG.GetRandomInt(start, weekEnd);
                    DspState.SetValue(stateKey, VarWeekId, week);
                    DspState.SetValue(stateKey, VarWeekDay, plannedDay);
                    DspLog.Info(logName + " weekly schedule rolled: week=" + week + " targetDay=" + plannedDay + " (today=" + day + ")");
                }

                if (day < plannedDay) return false;

                bool firstMeet = !DspState.Has(stateKey, FlagMet);
                string id = firstMeet ? sellClientId : buyClientId;
                StoreClient c = StoreClientListDict.CreateStoreClient(id);
                if (c == null)
                {
                    DspLog.Warn(logName + " factory returned null: " + id);
                    return false;
                }

                int capturedWeek = week;
                bool[] marked = { false };
                c.OnDismiss = (Action)Delegate.Combine(c.OnDismiss, (Action)(() =>
                {
                    if (marked[0]) return;
                    marked[0] = true;
                    DspState.SetValue(stateKey, VarWeekDone, capturedWeek);
                }));

                // 熟客独立池插位：先 AddClient 再插到第 1~3 位，避免被大量普通客压到打烊后
                manager.AddClient(c);
                if (manager.clientStack != null && manager.clientStack.Remove(c))
                {
                    int idx = Math.Min(manager.clientStack.Count, RNG.GetRandomInt(1, 3));
                    manager.clientStack.Insert(idx, c);
                }

                DspLog.Info(logName + " weekly visit queued: day=" + day + " week=" + week
                    + " mode=" + (firstMeet ? "first_meet_seller" : "weekly_buyer"));
                return true;
            }
            catch (Exception e)
            {
                DspLog.Error(logName + " TryWeeklyVisit failed", e);
                return false;
            }
        }
    }
}
