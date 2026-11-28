using System;

namespace DeepSpacePawn
{
    /// <summary>
    /// 每周五 · 定制枪械派单。芙蕾雅派活，玩家按参数要求组装一支枪交给她，拿钱。
    ///
    /// 复用原版整套订单机制（GunOrderData + ClientIntent.GUNSMITH）：
    ///   · 她带着 order 来，对话里念出参数要求（order.dialogText 已是本地化中文）
    ///   · 玩家在枪匠台造枪、放上柜台，交付时原版自己结算 baseReward + 达成加成
    ///   · 这里只把 displayName / 立绘 / 台词换成芙蕾雅，其余字段按 CreateMercGunBuyer 补齐。
    ///
    /// 为什么不复用 StoreClientListGun.CreateMercGunBuyer（v0.4 的老做法，三个串台 bug）：
    ///   1. 它把 mainDialogue 第一句设成原版雇佣兵的随机台词，且在
    ///      CompleteClientCreation() 之前就把旧 acceptDealDialogue 绑进了 startAction；
    ///   2. 它设置 tryInterceptDismiss = TryStayForMeleeWeapon，玩家不交单点「打发」时
    ///      芙蕾雅会突然喊"等等，有近战武器吗？我能花 XX 信用点"，人设当场崩；
    ///   3. 交付枪械时 NegociationUIManager 会先调 CreateDeliveryFollowUp，
    ///      有概率把她转成 BUY 买家索要弹药/近战/爆炸物并报出预算，直接跳过验收台词。
    /// 所以这里干净地自建 StoreClient，并在 DspLocalization 里用 Harmony Prefix
    /// 让 CreateDeliveryFollowUp 对芙蕾雅的单子直接返回 null
    /// （NegociationUIManager 会走 else 分支：CompleteBusiness + 播她自己的验收台词）。
    ///
    /// tier 随进度提升：早期只出得到 tier1，见得多、天数大之后才出 tier3。
    /// </summary>
    internal static class FreyaGunOrder
    {
        internal const string ClientId = "freya_gun_order";
        internal const string DisplayName = FreyaClients.DisplayName;

        /// <summary>每周固定日；premium 占 %7==3，原版供应商占 %7==0，这里用 5。</summary>
        internal const int WeeklyDayMod = 5;

        private static readonly string[] OpenLines =
        {
            "这周的定制枪单子来了，买家要干什么用、有什么要求我都问清楚了。",
            "外勤客户刚发来一份改枪需求，工坊这边排期太满，分给你来做。",
            "周五派单准时到，枪坯和参数指标都在单子里，按要求装完直接验货结账。",
        };

        private static readonly string[] DealLines =
        {
            "都试过了，手艺挺稳，没挑出毛病。尾款这就转给你。",
            "膛线和配重都贴合指标，外勤那边肯定挑不出刺。信用点已结清。",
            "干净利落，比工坊那帮学徒快多了。尾款到账。",
        };

        private static readonly string[] AllDoneLines =
        {
            "行，这单我先压着，下周看你空不空。",
            "不方便接的话我就带回工坊另排，下周五再来找你。",
        };

        private const string RepeatLine = "按单子里的参数在枪匠台配齐配件，做好放上台面我立刻验货结尾款。";

        private static readonly Func<GunOrderData>[] BasicOrders =
        {
            GunOrderData.CreateBasicOrder,
            GunOrderData.CreateBasicOrderFirepower,
            GunOrderData.CreateBasicOrderBig,
            GunOrderData.CreateBasicOrderSuppressed,
            GunOrderData.CreateBasicOrderStylish,
            GunOrderData.CreateBasicOrderGeneral,
            GunOrderData.CreateBasicOrderHandling,
        };

        private static readonly Func<GunOrderData>[] MidOrders =
        {
            GunOrderData.CreateMidOrderSuppressed,
            GunOrderData.CreateMidOrderStylish,
            GunOrderData.CreateMidOrderBig,
            GunOrderData.CreateMidOrderFirepower,
            GunOrderData.CreateMidOrderGeneral,
            GunOrderData.CreateMidOrderHandling,
        };

        private static readonly Func<GunOrderData>[] HighOrders =
        {
            GunOrderData.CreateHighOrderFirepower,
            GunOrderData.CreateHighOrderStyle,
            GunOrderData.CreateHighOrderBig,
            GunOrderData.CreateHighOrderReliability,
            GunOrderData.CreateHighOrderHandling,
            GunOrderData.CreateHighOrderGeneral,
        };

        internal static StoreClient Create()
        {
            GunOrderData order = PickOrder();

            StoreClient c = new StoreClient();
            c.identifier = ClientId;
            FreyaClients.ApplyFreya(c);
            c.clientIntent = StoreClient.ClientIntent.GUNSMITH;
            c.gunOrderData = order;
            c.isBargainAvailable = false;
            c.tryInterceptDismiss = null;      // 绝不索要近战武器

            c.mainDialogue
                .SetText(DisplayName, DspVisitorKit.Pick(OpenLines))
                .NextDialogue()
                .SetText(DisplayName, order != null ? order.dialogText : "")
                .SetEndAction(() => OnOrderGreetingEndSafe(c));

            c.AddBasicDialog();

            // acceptDealDialogue 保持单句：CompleteClientCreation 会把 OnDealAccepted
            // 直接绑在这一句的 startAction 上，多句就要额外维护 acceptDealDialogueLastLine。
            c.acceptDealDialogue = new Dialogue()
                .SetText(DisplayName, DspVisitorKit.Pick(DealLines));
            c.allDoneDialogue = new Dialogue()
                .SetText(DisplayName, DspVisitorKit.Pick(AllDoneLines))
                .SetEndAction(() => DspHost.DismissCurrentClient(callNextWhenPossible: false));
            c.allDoneDialogue.endActionDelay = DspHost.LingerSeconds;
            c.repeatDialogue = new Dialogue().SetText(DisplayName, RepeatLine);

            // 交付成功才知道"首单"成立：原版把 onDealAccepted 挂在成交台词上，
            // 这里顺着同一个钩子记一笔，供 B4 节拍使用。
            c.onDealAccepted = (Action)Delegate.Combine(c.onDealAccepted, (Action)(() =>
            {
                try { FreyaStory.MarkOrderDone(); }
                catch (Exception e) { DspLog.Error("mark order done failed", e); }
            }));

            c.CompleteClientCreation();

            DspLog.Info("gun order client created: tier=" + (order != null ? order.tier : -1) +
                " reward=" + (order != null ? order.baseReward : -1));
            return c;
        }

        /// <summary>
        /// 照原版 StoreClientListGun.OnOrderGreetingEnd 实现：
        /// 把订单要求的"维修枪"发给玩家当模板，并打开谈判界面。
        /// 语法点已核对 GraphUtils.TryAcceptAllMid —— 返回的是「剩余没放进去的数量」，
        /// 所以 &lt;= 0 才代表全部放进柜台，否则退到后仓加权台。
        /// </summary>
        private static void OnOrderGreetingEndSafe(StoreClient storeClient)
        {
            if (storeClient == null) return;
            try
            {
                GameItem serviceGun = storeClient.gunOrderData != null
                    ? storeClient.gunOrderData.CreateServiceGun()
                    : null;
                if (serviceGun != null)
                {
                    StoreClient target = storeClient;
                    target.OnDismiss = (Action)Delegate.Combine(target.OnDismiss, (Action)(() =>
                    {
                        try
                        {
                            if (target.gunOrderData != null) target.gunOrderData.ReleaseServiceGun(anywhere: true);
                        }
                        catch (Exception e) { DspLog.Error("release service gun failed", e); }
                    }));

                    GeneralHelper.SetItemOwned(serviceGun, own: false);
                    // TryAcceptAllMid 返回剩余未放入数量：<= 0 为全部放入成功，> 0 才需退到加权台
                    if (EmporiumEntry.Instance == null
                        || GraphUtils.TryAcceptAllMid(EmporiumEntry.Instance.frontInvinvElement, serviceGun) > 0)
                    {
                        DspHost.Store?.AddDirectToWeightedTable(serviceGun);
                    }
                }

                if (NegociationUIManager.Instance != null) NegociationUIManager.Instance.OpenUI();
            }
            catch (Exception e)
            {
                DspLog.Error("OnOrderGreetingEndSafe failed", e);
            }
        }

        private static GunOrderData PickOrder()
        {
            try
            {
                int day = DspHost.Day(-1);
                int tier;
                if (day >= 20) tier = UnityEngine.Random.Range(0, 3) == 0 ? 3 : 2;   // 后期：1/3 高单
                else if (day >= 10) tier = UnityEngine.Random.Range(0, 2) == 0 ? 2 : 1;
                else tier = 1;

                Func<GunOrderData>[] pool = tier >= 3 ? HighOrders : (tier == 2 ? MidOrders : BasicOrders);
                GunOrderData order = pool[UnityEngine.Random.Range(0, pool.Length)]();
                return order ?? GunOrderData.CreateBasicOrder();
            }
            catch (Exception e)
            {
                DspLog.Error("PickOrder failed, fallback to basic", e);
                return GunOrderData.CreateBasicOrder();
            }
        }
    }
}
