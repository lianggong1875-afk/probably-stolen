using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpacePawn
{
    /// <summary>
    /// 塞壬 · 人鱼族访客（随机上门的散客，不走剧情线）。
    ///
    /// 身份：常来下城区找优质水、或出清净水设备的访客。
    ///
    /// 两种形态，随机挑一种上门：
    ///   · 买家（BUY）：只认**纯水 / 优质水**，外加各类饮料（她自己也喝）；
    ///                  水质靠本体感官验，不看瓶子上贴的标签，假水骗不过她。
    ///   · 卖家（SELL）：把换代多出来的净水设备与净水用品整批出清，带 33% 批发折扣。
    ///
    /// 出场：随机上门、一天最多一次、第 2 天起，不需要枪证、不受剧情日影响（与伞萝萝一致）。
    ///
    /// 台词来源：作者填写的《塞壬-角色台词需求表》。买卖两套台词分开注册成两个
    /// DspExpressionSet（按 client id 区分），所以成交离开 / 空手离开时她说的不是同一句。
    /// </summary>
    internal static class Siren
    {
        internal const string BuyClientId = "siren_buy";
        internal const string SellClientId = "siren_sell";
        internal const string DisplayName = "塞壬";

        /// <summary>身份一句话（Mod 描述与日志用）。</summary>
        internal const string IdentityLine = "人鱼族，常来下城区找优质水或出清净水设备的访客";

        // ---- 立绘（4 张差分，买卖共用）----
        internal const string SpriteNeutral = "siren_portrait";
        internal const string SpriteHappy = "siren_happy";
        internal const string SpriteSad = "siren_sad";
        internal const string SpriteAfraid = "siren_afraid";

        // ---- 出场与交易参数 ----
        /// <summary>每天开店时来一次的百分比概率（表里留空，取默认）。</summary>
        internal const int VisitChancePercent = 22;
        /// <summary>买家预算：与上层区屯水客同级（原版 500 + rand100 + day），略留余量给她收饮料。</summary>
        internal const int BuyBudgetBase = 520;
        internal const int BuyBudgetRandom = 120;
        internal const int BuyBudgetPerDay = 1;
        /// <summary>卖家形态的批发折扣（表里填 33）。</summary>
        internal const int SellWholesaleDiscount = 33;
        /// <summary>卖家形态一次带几件（整批换代下来的净水设备，量比普通散客大一点）。</summary>
        internal const int SellItemMin = 4;
        internal const int SellItemMax = 6;

        private const string StateKey = SirenDef.StateKey;

        // ================================================================ 买家台词
        // 前三组是"通用"开场，第四组是"买水专用"——四组一起随机抽。
        private static readonly string[][] BuyIntroSets =
        {
            new[]
            {
                "这下面的空气干得要命，待一会儿嗓子就发紧。",
                "算了，来都来了。",
                "你这儿有什么干净的水，或者像样点的东西吗？",
            },
            new[]
            {
                "上层那帮人总说，下层区能淘到稀罕玩意儿。",
                "希望我没白跑这一趟。",
                "把拿得出手的摆上来看看吧，我不想久待。",
            },
            new[]
            {
                "*轻叹* 这屋里一股铁锈味。",
                "不过你柜台里倒是有点亮晶晶的反光。",
                "别愣着了，看看今天咱们能做点什么买卖。",
            },
            new[]
            {
                "管子里那点循环水全是铁锈味，我实在受不了了。",
                "听说你这儿偶尔能弄到好水。",
                "把纯水或者优质水拿出来看看，带杂质的就别摆上台了。",
            },
        };

        // 买家成交
        private static readonly string[] BuyDealLines =
        {
            "嗯，还算顺眼，我要了。",
            "行吧，比我预想的像样点。",
        };
        // 买家成交后离开
        private static readonly string[] BuyDealLeaveLines =
        {
            "东西收下了。我得回去泡会儿水，回头见。",
            "交易还算愉快，希望下次你这儿能湿润点。",
        };
        // 买家空手离开
        private static readonly string[] BuyEmptyLeaveLines =
        {
            "什么都没买到，白吸了一肚子干灰。走了。",
            "真是浪费时间，我就不该下到这层来。",
        };

        // ================================================================ 卖家台词
        private static readonly string[][] SellIntroSets =
        {
            new[]
            {
                "家里换了套新的净水设备，旧的堆着碍眼。",
                "虽然我用腻了，在下层区应该还算稀罕货。",
                "全要的话给你打六七折，省得我一件件算。",
            },
            new[]
            {
                "我这儿多出一批净水用品和机器。",
                "你们这层的水质实在惨不忍睹，留给你们比在我这儿吃灰有用。",
                "整批收下就给你六七折，我可懒得再拎回去。",
            },
        };

        private static readonly string[] SellDealLines = { "还算识货，这些归你了。" };
        private static readonly string[] SellDealLeaveLines = { "钱收下了。有了这些，你这儿的水总算能喝了吧。" };
        private static readonly string[] SellEmptyLeaveLines = { "连净水的家伙都不要？行吧，随便你。" };

        // ================================================================ 共用台词
        // 被枪指着
        private static readonly string[] ThreatLines =
        {
            "喂，把那玩意儿拿远点……你想把这儿弄脏吗？",
            "收起来吧，我可不值你浪费一颗子弹。",
        };
        // 拒收 · 通用
        private static readonly string[] RejectLines =
        {
            "这什么东西？拿走，看着就让人不舒服。",
            "这种粗糙玩意儿，你自己留着吧。",
        };
        // 拒收 · 水质不达标专用
        private static readonly string[] RejectWaterLines = { "这水浑成这样你也敢拿出来？我要的是纯水或优质水。" };
        // 收下合格货时的反应：需求表没给这一项，留空即不出声（她本来也不夸人）
        private const string AcceptLine = "";

        // ================================================================ 卖家物品池
        // 她说的是"家里换了套新的净水设备，旧的堆着碍眼，在下层区应该还算稀罕货"——
        // 所以她带的是**成型的设备**，不是药片、试纸这类几块钱的耗材。
        // 下面这些全部是原版既有物品，基础价值 20~350，折后单件约 13~235。
        private static readonly string[] PurifierPool =
        {
            "water_filter_adv",          // 350  高级净水器（原版奢侈品级）
            "portable_water_purifier",   // 325  便携净水器
            "aquascan",                  // 200  水质扫描仪，人鱼族验水用的就是这类家伙
            "uv_filter",                 // 150  紫外滤芯
            "water_filter",              //  25  基础滤水器
            "hydroreed_filter",          //  20  水草滤芯
        };

        // ================================================================ 注册

        internal static void Register()
        {
            try
            {
                // 买家一套台词
                DspExpressions.Register(new DspExpressionSet
                {
                    Name = DisplayName,
                    ClientIds = new[] { BuyClientId },
                    NeutralKey = SpriteNeutral,
                    HappyKey = SpriteHappy,
                    SadKey = SpriteSad,
                    AfraidKey = SpriteAfraid,
                    DealLeaveLines = BuyDealLeaveLines,
                    EmptyLeaveLines = BuyEmptyLeaveLines,
                    ThreatLines = ThreatLines,
                });
                // 卖家一套台词（同一批立绘，台词不同）
                DspExpressions.Register(new DspExpressionSet
                {
                    Name = DisplayName,
                    ClientIds = new[] { SellClientId },
                    NeutralKey = SpriteNeutral,
                    HappyKey = SpriteHappy,
                    SadKey = SpriteSad,
                    AfraidKey = SpriteAfraid,
                    DealLeaveLines = SellDealLeaveLines,
                    EmptyLeaveLines = SellEmptyLeaveLines,
                    ThreatLines = ThreatLines,
                });
                EnsureSprites();
                DspLog.Info("siren registered (" + IdentityLine + "): buy=" + BuyClientId
                    + " sell=" + SellClientId + " chance=" + VisitChancePercent + "%");
            }
            catch (Exception e) { DspLog.Error("siren register failed", e); }
        }

        internal static void EnsureSprites()
        {
            DspPortrait.RegisterSprite(SpriteNeutral, SpriteNeutral);
            DspPortrait.RegisterSprite(SpriteHappy, SpriteHappy);
            DspPortrait.RegisterSprite(SpriteSad, SpriteSad);
            DspPortrait.RegisterSprite(SpriteAfraid, SpriteAfraid);
        }

        // ================================================================ 买家形态

        internal static StoreClient CreateBuyer()
        {
            EnsureSprites();
            StoreClient c = new StoreClient();
            c.identifier = BuyClientId;
            c.displayName = DisplayName;
            c.spriteName = SpriteNeutral;
            c.clientFaction = StoreClient.FACTION_UPPER;

            try { StoreClientFactionSetup.InitUpperLevelCitizen(c); }
            catch (Exception e) { DspLog.Error("siren InitUpperLevelCitizen failed", e); }

            c.clientIntent = StoreClient.ClientIntent.BUY;
            c.SetBudget(BuyBudgetBase + RNG.GetRandomInt(0, BuyBudgetRandom)
                        + DspHost.Day(1) * BuyBudgetPerDay);
            // 她是来收水的，不是买回去自用
            c.IsPersonalConsumption = false;
            c.canClientExposeFeature = ClientCanExposeFunc.ALLExposeCapacity;

            // ⚠️ 刻意清空 clientBuyingTagList / clientBuyingIdList，严禁往里加 "WATER" 或 "BREVAGE"！
            // 原版 StoreClient.IsClientBuyingThisItem 的判定顺序是「否决 → 标签(OR) → ID(OR) → willAcceptItem」，
            // 只要标签表里留着 "WATER" 或 "BREVAGE"，铁锈水/沟渠水/基础水在第 475 行就会直接 return true，
            // 彻底绕开下面的 willAcceptItem 谓词！对齐原版高品质水买家（StoreClientListMinor / StoreClientListEvent）：
            // 标签列表留空，全部交由 willAcceptItem = Accepts 唯一把关。
            c.clientBuyingTagList.Clear();
            c.clientBuyingIdList.Clear();

            c.unholsterDialogue = () => new Dialogue().SetText(DisplayName, Pick(ThreatLines));

            Dialogue cur = null;
            string[] intro = Pick(BuyIntroSets);
            cur = c.mainDialogue.SetText(DisplayName, intro[0]);
            for (int i = 1; i < intro.Length; i++)
                cur = cur.NextDialogue().SetText(DisplayName, intro[i]);

            c.AddBasicCheck();
            c.AddBasicDialog();

            // 注意顺序：AddBasicDialog 会把 acceptDeal/allDone 覆盖成原版路人台词，必须放在它之后。
            // allDoneDialogue 必须自己补"说完就离开"：AddBasicDialog 原来那个带 EndAction，
            // 这里新建对象会把它连 EndAction 一起换掉，客户说完最后一句就会赖在柜台前不走。
            c.acceptDealDialogue = new Dialogue().SetText(DisplayName, Pick(BuyDealLines));
            c.allDoneDialogue = new Dialogue()
                .SetText(DisplayName, Pick(BuyEmptyLeaveLines))
                .SetEndAction(() => DspHost.DismissCurrentClient(callNextWhenPossible: false));
            c.allDoneDialogue.endActionDelay = DspHost.LingerSeconds;

            // 收货标准：饮料全收；水只收纯水/优质水（人鱼本体验水，不看标签）
            c.willAcceptItem = (GameItem it) =>
            {
                try { return Accepts(it); }
                catch (Exception e) { DspLog.Error("siren willAcceptItem failed", e); return false; }
            };

            // 放下货时的反馈：合格就沉默（她不夸人），不合格当场退回并点明标准
            c.onItemAddedToWeighted = (GameItem it) =>
            {
                try
                {
                    if (it == null || DialogUIManager.Instance == null) return;
                    if (Accepts(it))
                    {
                        if (string.IsNullOrEmpty(AcceptLine)) return;
                        DialogUIManager.Instance.StartDialogue(
                            new Dialogue().SetText(DisplayName, AcceptLine), forcedStart: true);
                        return;
                    }
                    // 水没达标时说专门那句，其它货说通用那句
                    string line = Pick(LooksLikeWater(it) ? RejectWaterLines : RejectLines);
                    var d = new Dialogue().SetText(DisplayName, line);
                    d.priority = 1;
                    DialogUIManager.Instance.StartDialogue(d);
                }
                catch (Exception e) { DspLog.Error("siren onItemAddedToWeighted failed", e); }
            };

            c.CompleteClientCreation();
            // 二次保险：确保 CompleteClientCreation 不会塞回任何宽泛标签绕过 willAcceptItem
            c.clientBuyingTagList.Clear();
            c.clientBuyingIdList.Clear();
            DspExpressions.AttachClient(c);
            return c;
        }

        /// <summary>
        /// 她的收货标准：只认纯水与优质水，往下（基础水/幽灵水/铁锈水/沟渠水/定量口粮水）全部拒收；非水的饮料照收。
        ///
        /// 判定顺序铁律：
        ///   1. 成品优质瓶装水（bottled_water_premium）→ 收；
        ///   2. 水配给/口粮水（WATER_RATION）→ 拒收（不是优质水）；
        ///   3. 装水的容器（GameItemType 或 Tag 为 WATER）→ 非空且真实纯度 >= 9900（纯水 0 / 优质水 1）才收，
        ///      基础水(2) / 幽灵水(3) / 铁锈水(4) / 沟渠水(5) 一律拒收；
        ///   4. 空的水/液体容器（不含酒容器）→ 拒收；
        ///   5. 非水饮料（BREVAGE）→ 收。
        /// </summary>
        internal static bool Accepts(GameItem it)
        {
            if (it == null) return false;

            // ---- 1) 成品优质瓶装水（原版特判项，不参与容器水质判定）----
            if (it.IsID("bottled_water_premium")) return true;

            // ---- 2) 口粮水/定量水：下层配给水，不算优质水，一律拒收 ----
            if (it.IsGameItemType("WATER_RATION") || it.IsTag("WATER_RATION")) return false;

            // ---- 3) 装着水的容器：只看真实纯度，优质水以下一律不要 ----
            if (it.IsGameItemType("WATER") || it.IsTag("WATER"))
            {
                if (WaterHelper.IsEmpty(it) || WaterHelper.GetTotalVolume(it) <= 0) return false;
                // 人鱼种族：靠本体感官验水，**不看瓶子上的标签**。
                // 原版玩家看的是 WaterFeatureHelper.GetCurrentWaterDisplay —— 未检测过的容器
                // 会返回伪造的 fakeCondition 显示（"幽灵水"这类假货就是这么骗人的）。
                // 这里直接读容器里液体的真实纯度，只有她说了算。
                int pureValue = WaterHelper.GetWaterPurity(it);              // 0..10000 真实纯度
                int idx = WaterFeatureHelper.GetPurityArrayIndex(pureValue); // 0纯水 1优质水 2基础 3幽灵 4铁锈 5沟渠
                return idx <= WaterFeatureHelper.HIGH_QUALITY_WATER_INDEX;
            }

            // ---- 4) 空的液体容器：里面什么都没装，不收 ----
            if (it.IsTag("LIQUID_CONTAINER_TAG") && !it.IsTag("WINE_CONTAINER_TAG") && WaterHelper.IsEmpty(it))
                return false;

            // ---- 5) 非水的饮料：各种都收（原版把"饮料"拼成 BREVAGE，照抄）----
            if (it.IsTag("BREVAGE") || it.IsGameItemType("BREVAGE")) return true;

            return false;
        }

        /// <summary>这件东西看起来是不是"水"（用来决定拒收时说哪一句）。</summary>
        private static bool LooksLikeWater(GameItem it)
        {
            if (it == null) return false;
            if (it.IsID("bottled_water_premium")) return true;
            if (it.IsGameItemType("WATER_RATION") || it.IsTag("WATER_RATION")) return true;
            if (it.IsGameItemType("WATER") || it.IsTag("WATER")) return true;
            return it.IsTag("LIQUID_CONTAINER_TAG") && !it.IsTag("WINE_CONTAINER_TAG") && !it.IsTag("BREVAGE");
        }

        // ================================================================ 卖家形态

        internal static StoreClient CreateSeller()
        {
            EnsureSprites();
            StoreClient c = new StoreClient();
            c.identifier = SellClientId;
            c.displayName = DisplayName;
            c.spriteName = SpriteNeutral;
            c.clientFaction = StoreClient.FACTION_UPPER;

            try { StoreClientFactionSetup.InitUpperLevelCitizen(c); }
            catch (Exception e) { DspLog.Error("siren InitUpperLevelCitizen failed", e); }

            c.clientIntent = StoreClient.ClientIntent.SELL;
            // 表里填的 33% 批发折扣
            c.SetWholesale(-SellWholesaleDiscount);

            c.unholsterDialogue = () => new Dialogue().SetText(DisplayName, Pick(ThreatLines));

            Dialogue last = null;
            string[] intro = Pick(SellIntroSets);
            last = c.mainDialogue.SetText(DisplayName, intro[0]);
            for (int i = 1; i < intro.Length; i++)
                last = last.NextDialogue().SetText(DisplayName, intro[i]);

            c.AddBasicDialog();

            // 同上：先让 AddBasicDialog 跑完，再覆盖成她自己的台词；allDone 要自带"说完就离开"。
            c.acceptDealDialogue = new Dialogue().SetText(DisplayName, Pick(SellDealLines));
            c.allDoneDialogue = new Dialogue()
                .SetText(DisplayName, Pick(SellEmptyLeaveLines))
                .SetEndAction(() => DspHost.DismissCurrentClient(callNextWhenPossible: false));
            c.allDoneDialogue.endActionDelay = DspHost.LingerSeconds;

            // 上货：换代清出来的净水设备。走 DspStock.Place，放不下会走溢出链而不是被静默销毁。
            OnceGate stockGate = new OnceGate();
            Action stock = () => StockPurifiers(stockGate);
            c.OnArrival = (Action)Delegate.Combine(c.OnArrival, stock);
            c.mainDialogue.startAction = (Action)Delegate.Combine(c.mainDialogue.startAction, stock);
            last.endAction = (Action)Delegate.Combine(last.endAction, stock);

            c.CompleteClientCreation();
            DspExpressions.AttachClient(c);
            return c;
        }

        private static void StockPurifiers(OnceGate gate)
        {
            if (gate == null || gate.TryEnter() == false) return;
            DspStock.ResetCounters();
            try
            {
                int n = UnityEngine.Random.Range(SellItemMin, SellItemMax + 1);
                List<string> picked = new List<string>();
                for (int i = 0; i < n; i++)
                {
                    string id = PickUnusedId(picked);
                    if (id == null) break;
                    GameItem it = null;
                    try { it = DirectoryMaster.Item(id); }
                    catch (Exception e) { DspLog.Warn("siren item lookup failed: " + id + " " + e.Message); }
                    if (it == null) continue;
                    DspStock.Place(it, "siren purifier: " + id, owned: false);
                    picked.Add(id);
                }
                DspLog.Info("siren stocking " + picked.Count + " purifiers -> " + DspStock.Summary());
            }
            catch (Exception e) { DspLog.Error("siren StockPurifiers failed", e); }
        }

        /// <summary>从池子里挑一件本轮还没上过的货；连着抽不中新的就收手（别把柜台塞满同款）。</summary>
        private static string PickUnusedId(List<string> used)
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                string id = PurifierPool[UnityEngine.Random.Range(0, PurifierPool.Length)];
                if (!used.Contains(id)) return id;
            }
            return null;
        }

        // ================================================================ 随机出场

        /// <summary>
        /// 每天开店时调用：掷骰子决定她今天来不来，来了随机挑买家或卖家形态。
        /// 与芙蕾雅剧情线、枪证门槛无关；一天最多一次。
        /// </summary>
        internal static bool TryRandomVisit(StoreClientManager manager, int day)
        {
            try
            {
                if (manager == null) return false;
                if (day < 2) return false;
                if (LastVisitDay() == day) return false;
                if (!RNG.Roll(VisitChancePercent)) return false;

                bool asSeller = RNG.Roll(45);
                string id = asSeller ? SellClientId : BuyClientId;
                StoreClient c = StoreClientListDict.CreateStoreClient(id);
                if (c == null)
                {
                    DspLog.Warn("siren factory returned null: " + id);
                    return false;
                }
                manager.AddClient(c);
                SetLastVisitDay(day);
                DspLog.Info("siren visiting day " + day + " as " + (asSeller ? "seller" : "buyer"));
                return true;
            }
            catch (Exception e)
            {
                DspLog.Error("siren TryRandomVisit failed", e);
                return false;
            }
        }

        // ================================================================ 状态

        private static int LastVisitDay() => DspHost.ReadLastVisitDay(StateKey);

        private static void SetLastVisitDay(int day) => DspHost.WriteLastVisitDay(StateKey, day);

        private static string Pick(string[] lines)
        {
            if (lines == null || lines.Length == 0) return null;
            int i = RNG.GetRandomInt(0, lines.Length - 1);
            if (i < 0 || i >= lines.Length) i = 0;
            return lines[i];
        }

        private static string[] Pick(string[][] sets)
        {
            if (sets == null || sets.Length == 0) return new[] { "……" };
            int i = RNG.GetRandomInt(0, sets.Length - 1);
            if (i < 0 || i >= sets.Length) i = 0;
            return sets[i];
        }
    }
}
