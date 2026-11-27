using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpacePawn
{
    /// <summary>
    /// 散客角色通用脚手架（深模块）：
    /// 收拢随机上门访客（伞萝萝 / 塞壬 / 未来新群友角色）的公共骨架——
    ///   · 每日防重入 + 随机到访抽签（TryRandomVisit）
    ///   · 卖家去重加权抽池 + 防丢货上柜台（StockFromPools + BindStockOnce）
    ///   · 买卖形态统一收尾（AddBasicDialog 后安全覆写成交/告别台词与离场留白 + AttachClient）
    /// 各角色文件只需专注人设台词、专属选货/拒收规则与商品池。
    /// </summary>
    internal static class DspVisitorKit
    {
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

        /// <summary>将多句开场白串成 mainDialogue 链，返回最后一个节点。</summary>
        internal static Dialogue AppendIntroLines(StoreClient c, string speaker, string[] lines)
        {
            if (lines == null || lines.Length == 0) return c.mainDialogue.SetText(speaker, "……");
            Dialogue cur = c.mainDialogue.SetText(speaker, lines[0]);
            for (int i = 1; i < lines.Length; i++)
                cur = cur.NextDialogue().SetText(speaker, lines[i]);
            return cur;
        }

        /// <summary>
        /// 在 AddBasicDialog() 之后统一覆写成交/收尾台词、补回自动离场 EndAction 与留白，
        /// 再执行 CompleteClientCreation + DspExpressions.AttachClient。
        /// </summary>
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

        /// <summary>把一次性的卖家上货动作挂在进店/开场/末句三个保险时机上。</summary>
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

        /// <summary>从多档物品池中去重随机抽 min..max 件，按未付款待售（owned: false）摆上柜台。</summary>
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

        /// <summary>统一散客随机上门调度：第 minDay 天起、每日最多一次、掷到访概率与买卖形态。</summary>
        internal static bool TryRandomVisit(
            StoreClientManager manager,
            int day,
            string stateKey,
            int minDay,
            int visitChancePercent,
            int sellerChancePercent,
            string buyClientId,
            string sellClientId,
            string logName)
        {
            try
            {
                if (manager == null) return false;
                if (day < minDay) return false;
                if (DspHost.ReadLastVisitDay(stateKey) == day) return false;
                if (!RNG.Roll(visitChancePercent)) return false;

                bool asSeller = RNG.Roll(sellerChancePercent);
                string id = asSeller ? sellClientId : buyClientId;
                StoreClient c = StoreClientListDict.CreateStoreClient(id);
                if (c == null)
                {
                    DspLog.Warn(logName + " factory returned null: " + id);
                    return false;
                }
                manager.AddClient(c);
                DspHost.WriteLastVisitDay(stateKey, day);
                DspLog.Info(logName + " visiting day " + day + " as " + (asSeller ? "seller" : "buyer"));
                return true;
            }
            catch (Exception e)
            {
                DspLog.Error(logName + " TryRandomVisit failed", e);
                return false;
            }
        }
    }
}
