using System;

namespace FreyaCornell
{
    /// <summary>
    /// 每周三 · 高级货场：芙蕾雅定期上门，一次带四类东西。
    ///
    ///   · 每周定期来一次
    ///   · 随机高级枪械
    ///   · 上层企业渠道流出来的高级药品 / 奢侈品
    ///   · 她自己调出来的定制模组（基础属性比常规好 30~50%、价格更高、负面效果更低）
    ///
    /// 商品池全部用原版已有物品，不新增资源：
    ///   枪械   PreBuiltItemHelper.CreatePoliceSMG / CreatePoliceShotgun / CreateRevolver
    ///   药品   blue_blood_bag（蓝血浆，阿什文斯）／ large_purple_injector（伊米尤瓦克斯）
    ///   奢侈   skincare_cream（护肤霜，索拉纳）／ pheromone_perfume（信息素香水）
    ///   模组   FreyaModules 自制系列
    ///
    /// 上货一律走 FreyaStock.Place —— 不用 AddDirectSellingItemToTable，
    /// 因为那条路放不下会静默 Destroy。
    ///
    /// 上货时机：挂在 mainDialogue.startAction 上（OnceGate 布尔锁保证只跑一次）。
    /// 旧版挂在最后一句话的 SetEndAction，玩家没点完最后一句话就进不了货；
    /// 而 OnDismiss 更糟 —— DismissCurrentClient 会紧接着 RemoveNotOwnedItemFromTable
    /// 把所有 owned == false 的商品全部销毁。
    /// </summary>
    internal static class FreyaPremium
    {
        internal const string ClientId = "freya_premium";
        internal const string DisplayName = FreyaClients.DisplayName;

        /// <summary>每周的固定日；原版供应商占 %7==0，这里错开用 3。</summary>
        internal const int WeeklyDayMod = 3;

        private static readonly string[] CompanyMeds =
        {
            "blue_blood_bag",        // 阿什文斯
            "large_purple_injector", // 伊米尤瓦克斯
        };

        private static readonly string[] LuxuryGoods =
        {
            "skincare_cream",        // 索拉纳
            "pheromone_perfume",
        };

        internal static StoreClient Create()
        {
            StoreClient c = new StoreClient();
            c.identifier = ClientId;
            c.clientIntent = StoreClient.ClientIntent.SELL;
            c.SetWholesale(-10);
            FreyaClients.ApplyFreya(c);
            FreyaStock.ResetCounters();

            Dialogue last = FreyaClients.SayMain(c,
                "工作室这周刚整理出一批富裕的货，顺路带过来给你看看。",
                "有上层企业渠道流出来的药和日用品，也有我自己在台子上调出来的定制模组。",
                "参数都校准过了，不搞虚标堆料那一套，有需要就挑几件。");

            OnceGate stockGate = new OnceGate();
            Action stock = () => StockUp(stockGate);
            // 三条路径都挂上，OnceGate 保证只上一次货：
            //   OnArrival    客户刚走到柜台（最早，货最先落到柜台上）
            //   startAction  开口说话的第一帧
            //   endAction    对话被快进/重入时的兜底
            c.OnArrival = (Action)Delegate.Combine(c.OnArrival, stock);
            c.mainDialogue.startAction = (Action)Delegate.Combine(c.mainDialogue.startAction, stock);
            last.endAction = (Action)Delegate.Combine(last.endAction, stock);

            c.AddBasicDialog();

            c.acceptDealDialogue = new Dialogue()
                .SetText(DisplayName, "货款收到了，东西你收好。");
            c.allDoneDialogue = new Dialogue()
                .SetText(DisplayName, "剩下的我带回工作室了，下周见。")
                .SetEndAction(() => PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false));

            c.CompleteClientCreation();
            return c;
        }

        /// <summary>一次上四类货；任何一件放不下都会走溢出链而不是被销毁。</summary>
        private static void StockUp(OnceGate gate)
        {
            if (gate == null || !gate.TryEnter()) return;
            FreyaStock.ResetCounters();
            try
            {
                // 1) 高级枪械（随机一种，成色 Good）
                GameItem gun = CreateRandomHighEndGun();
                FreyaStock.Place(gun, "high-end gun");

                // 2) 上层企业渠道药品
                FreyaStock.Place(SafeItem(Pick(CompanyMeds)), "company med");

                // 3) 上层企业渠道奢侈品
                FreyaStock.Place(SafeItem(Pick(LuxuryGoods)), "luxury good");

                // 4) 自制模组 1~2 个
                int modCount = UnityEngine.Random.Range(1, 3);
                for (int i = 0; i < modCount; i++)
                {
                    FreyaStock.Place(FreyaModules.CreateRandom(), "freya module");
                }

                FreyaLog.Info("premium: stock dispatched at day " + SafeDay() + " -> " + FreyaStock.Summary());
            }
            catch (Exception e)
            {
                FreyaLog.Error("premium StockUp failed", e);
            }
        }

        private static GameItem CreateRandomHighEndGun()
        {
            try
            {
                int roll = UnityEngine.Random.Range(0, 3);
                switch (roll)
                {
                    case 0: return PreBuiltItemHelper.CreatePoliceSMG(ItemFeatureList.EquipmentCondition.Good);
                    case 1: return PreBuiltItemHelper.CreatePoliceShotgun(ItemFeatureList.EquipmentCondition.Good);
                    default: return PreBuiltItemHelper.CreateRevolver(ItemFeatureList.EquipmentCondition.Good);
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("premium: gun creation failed", e);
                return null;
            }
        }

        private static string Pick(string[] pool)
        {
            if (pool == null || pool.Length == 0) return null;
            return pool[UnityEngine.Random.Range(0, pool.Length)];
        }

        private static GameItem SafeItem(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            try { return DirectoryMaster.Item(id); }
            catch (Exception e)
            {
                FreyaLog.Error("premium: item '" + id + "' missing", e);
                return null;
            }
        }

        private static int SafeDay()
        {
            try { return StoreStation.GetDayCounter(); }
            catch { return -1; }
        }
    }
}
