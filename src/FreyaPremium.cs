using System;

namespace DeepSpacePawn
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
    /// 上货一律走 DspStock.Place —— 不用 AddDirectSellingItemToTable，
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

        private static readonly string[][] IntroSets =
        {
            new[]
            {
                "工坊这周清出一批多余的好货，顺路带过来给你挑挑。",
                "有上层流出来的药和日用品，还有几颗我自己调出来的模组。",
                "全都试过没毛病，不玩虚标参数那套，看上哪件直接拿。",
            },
            new[]
            {
                "周三例行清库存，挑了几件成色稳当的枪械、上层药品和工坊自调模组带过来。",
                "按九折走内部渠道价，有合用的直接收下就行。",
            },
            new[]
            {
                "工坊刚做完一批设备校准，顺手把多出来的现货和定制模组打包带到你柜台上了。",
                "检具都过了一遍，没暗病，慢慢挑。",
            },
        };

        private static readonly string[] DealLines =
        {
            "钱到账了，东西拿好。",
            "结清了，拿回去直接上架或者装机都省心。",
            "痛快，合作愉快。",
        };

        private static readonly string[] AllDoneLines =
        {
            "剩下的我带回工坊了，下周见。",
            "这批先清到这儿，下周三我再带新货过来。",
        };

        private const string RepeatLine = "枪械、上层药剂、日用品和工坊自调模组都在台面上，九折老规矩，选完叫我。";

        internal static StoreClient Create()
        {
            StoreClient c = new StoreClient();
            c.identifier = ClientId;
            c.clientIntent = StoreClient.ClientIntent.SELL;
            c.SetWholesale(-10);
            FreyaClients.ApplyFreya(c);
            DspStock.ResetCounters();

            Dialogue last = FreyaClients.SayMain(c, DspVisitorKit.PickSet(IntroSets));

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
                .SetText(DisplayName, DspVisitorKit.Pick(DealLines));
            c.allDoneDialogue = new Dialogue()
                .SetText(DisplayName, DspVisitorKit.Pick(AllDoneLines))
                .SetEndAction(() => DspHost.DismissCurrentClient(callNextWhenPossible: false));
            c.allDoneDialogue.endActionDelay = DspHost.LingerSeconds;
            c.repeatDialogue = new Dialogue().SetText(DisplayName, RepeatLine);

            c.CompleteClientCreation();
            return c;
        }

        /// <summary>一次上四类货；任何一件放不下都会走溢出链而不是被销毁。</summary>
        private static void StockUp(OnceGate gate)
        {
            if (gate == null || !gate.TryEnter()) return;
            DspStock.ResetCounters();
            try
            {
                // 1) 高级枪械（随机一种，成色 Good）
                GameItem gun = CreateRandomHighEndGun();
                DspStock.Place(gun, "high-end gun");

                // 2) 上层企业渠道药品
                DspStock.Place(SafeItem(Pick(CompanyMeds)), "company med");

                // 3) 上层企业渠道奢侈品
                DspStock.Place(SafeItem(Pick(LuxuryGoods)), "luxury good");

                // 4) 自制模组 1~2 个
                int modCount = UnityEngine.Random.Range(1, 3);
                for (int i = 0; i < modCount; i++)
                {
                    DspStock.Place(FreyaModules.CreateRandom(), "freya module");
                }

                DspLog.Info("premium: stock dispatched at day " + DspHost.Day(-1) + " -> " + DspStock.Summary());
            }
            catch (Exception e)
            {
                DspLog.Error("premium StockUp failed", e);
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
                DspLog.Error("premium: gun creation failed", e);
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
            if (string.IsNullOrEmpty(id) || !DirectoryMaster.Has<GameItem>(id)) return null;
            return DspHost.TrySpawnItem(id);
        }
    }
}
