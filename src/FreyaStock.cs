using System;
using UnityEngine;

namespace DeepSpacePawn
{
    /// <summary>
    /// 上货工具：确保物品不会因为柜台满了被静默销毁。
    ///
    /// 背景（经验库坑 #36 + 反编译核对）：
    ///   PlayerStore.AddDirectSellingItemToTable 内部是
    ///       GraphUtils.TryAcceptAllOrDestroy(frontInvinvElement, item, "front counter full")
    ///   而 TryAcceptAllOrDestroy = TryAcceptAll + DestroyIfUnplaced
    ///   ——**放不下就直接 Destroy**，没有溢出链，也不报错。
    ///   一次上 4 件货时前台一挤就会静默丢货。
    ///
    /// 所以这里手动分三步：
    ///   1. 先标记为非玩家所有（客户在卖，不是玩家的），与原版上货行为一致
    ///   2. GraphUtils.TryAcceptAll 只"尝试放入"，返回放入数量，不会销毁
    ///   3. 放不下才走原版溢出链 EmporiumTryAdd（背包 → 后仓 → 货架 → 展示柜 → 前台）
    /// </summary>
    internal static class DspStock
    {
        internal static int PlacedOnCounter { get; private set; }
        internal static int Overflowed { get; private set; }
        internal static int Lost { get; private set; }

        internal static void ResetCounters()
        {
            PlacedOnCounter = 0;
            Overflowed = 0;
            Lost = 0;
        }

        /// <summary>
        /// 把一件商品放到柜台；放不下则走溢出链。
        /// owned = true 表示白送给玩家（原版 story NPC 的送礼走的是 isOwend: true 那条路）。
        /// </summary>
        internal static void Place(GameItem item, string what, bool owned = false)
        {
            if (item == null)
            {
                DspLog.Warn("stock: null item (" + what + ")");
                Lost++;
                return;
            }
            try
            {
                GeneralHelper.SetItemOwned(item, owned);   // 客户卖的未拥有；白送的归玩家

                if (EmporiumEntry.Instance == null || EmporiumEntry.Instance.frontInvinvElement == null)
                {
                    Lost++;
                    DspLog.Warn("stock: EmporiumEntry not ready (" + what + ")");
                    return;
                }

                // 注意返回值语义：GraphUtils.TryAcceptAll 返回的是
                //   amount - placed  →  **剩余没放进去的数量**
                // 不是"放进去的数量"。0 才代表全部放进去了。
                // （源码：int num = 0; ...; num += num2; return amount - num;）
                var frontInv = EmporiumEntry.Instance.frontInvinvElement;
                int remaining = GraphUtils.TryAcceptAll(frontInv, item);
                if (remaining <= 0 && item.parentInventory == frontInv)
                {
                    PlacedOnCounter++;
                    return;
                }
                if (remaining < item.unitCount)
                {
                    DspLog.Info("stock: counter accepted partially, remaining=" + remaining + " (" + what + ")");
                }

                // 确实放不进去，才走原版溢出链（背包 → 后仓 → 货架 → 展示柜 → 前台）
                GraphUtils.EmporiumTryAdd(item);
                if (item.parentInventory != null)
                {
                    Overflowed++;
                    DspLog.Info("stock: counter full, overflowed " + what);
                }
                else
                {
                    Lost++;
                    DspLog.Warn("stock: LOST " + what + " (no slot anywhere)");
                }
            }
            catch (Exception e)
            {
                Lost++;
                DspLog.Error("stock: place failed (" + what + ")", e);
            }
        }

        internal static string Summary()
        {
            return "placed=" + PlacedOnCounter + " overflowed=" + Overflowed + " lost=" + Lost;
        }
    }
}
