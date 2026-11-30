using System;
using System.Collections.Generic;
using HarmonyLib;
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
        /// <summary>展示柜吸引概率（摆出纯水/优质水时）。</summary>
        internal const int ShowcaseAttractChance = 35;
        /// <summary>买家预算：与上层区屯水客同级（原版 500 + rand100 + day），略留余量给她收饮料。</summary>
        internal const int BuyBudgetBase = 520;
        internal const int BuyBudgetRandom = 120;
        internal const int BuyBudgetPerDay = 1;
        /// <summary>卖家形态的批发折扣（表里填 33）。</summary>
        internal const int SellWholesaleDiscount = 33;

        private const string StateKey = SirenDef.StateKey;

        private static readonly string[] FirstMeetIntro =
        {
            "这层空气干得要命。不过听说你这儿肯收放正经净水货，我先带了一批常用滤水器、净水耗材和几件换下来的净水设备过来。",
            "全套照六七折出给你，省得我自己拎回上层去。",
            "这张名片你收好，上面是我的个人频道 7734。平时我每周会抽一天过来收纯水和优质水；要是店里缺滤水器或净水器材，直接拨 7734 约我第二天带货上门就行，七天能约一次。",
        };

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

        // 买家 · 展示柜吸引专用开场（2 组）
        private static readonly string[][] ShowcaseBuyIntroSets =
        {
            new[]
            {
                "路过橱窗的时候，隔着玻璃就看见你展示柜里摆着清澈的纯水了。",
                "这层少见这么干净的水源，拿出来验过成色我就直接收。",
            },
            new[]
            {
                "你展示柜里那瓶水光色很正，不像管网里循环出来的铁锈水。",
                "省得我再跑别家了，摆上台面谈个价吧。",
            },
        };

        // 买家成交
        private static readonly string[] BuyDealLines =
        {
            "嗯，还算顺眼，我要了。",
            "行吧，比我预想的像样点。",
            "水色干净，价钱也公道，收下了。",
        };
        // 买家成交后离开
        private static readonly string[] BuyDealLeaveLines =
        {
            "东西收下了。我得回去泡会儿水，回头见。",
            "交易还算愉快，希望下次你这儿能湿润点。",
            "这批水我带回上层了，再收到纯水或优质水记得摆展示柜里。",
        };
        // 买家空手离开
        private static readonly string[] BuyEmptyLeaveLines =
        {
            "什么都没买到，白吸了一肚子干灰。走了。",
            "真是浪费时间，我就不该下到这层来。",
        };

        // ================================================================ 卖家台词
        // 电话预约上门带货（3 组，提及海渊潮汐分子滤芯、螯合净水片与全套净水设备）
        private static readonly string[][] PhoneBookedSellIntroSets =
        {
            new[]
            {
                "按你在 7734 约的，常规滤水器、海渊潮汐分子滤芯、螯合净水片和成套净水设备都带齐了。",
                "分子滤芯能直接截留重金属微粒，螯合药片丢进受污染的储水桶里就能定向沉降重金属。",
                "整批照六七折算，看看要留哪些吧。",
            },
            new[]
            {
                "昨天电话里排的单子我今天一早就送过来了，滤芯、试纸、药片和净水器材都在台面上。",
                "下层区管网的重金属和微生物问题只会越来越重，备齐这些比临时到处找水靠谱得多。",
                "还是老规矩六七折，挑完我就回上层了。",
            },
            new[]
            {
                "频道 7734 的预约货到了。这趟顺便多配了两盒海渊螯合净水片和一根潮汐分子滤芯。",
                "全都是上层深海精滤工坊检验合格的正规货，看上哪件直接拿下吧。",
            },
        };

        private static readonly string[][] SellIntroSets =
        {
            new[]
            {
                "按你约的，常规滤水器、高级滤芯、整盒试纸药片和几件净水器材都带齐了。",
                "这些在下层区可比零散淘货省心多了。",
                "整批六七折，看看要留哪些吧。",
            },
            new[]
            {
                "我这儿刚调出一批滤水器、净水耗材和家用净水装置。",
                "你们这层的水质实在惨不忍睹，留给你们比在我这儿吃灰有用。",
                "整批收下给你六七折，我可懒得再拎回去。",
            },
        };

        private static readonly string[] SellDealLines =
        {
            "还算识货，这些归你了。",
            "账清了。分子滤芯和螯合药片省着点用，能滤出不少好水。",
            "合作愉快，有这套器材，你这儿的水质总算能看过去了。",
        };
        private static readonly string[] SellDealLeaveLines =
        {
            "钱收下了。有了这些，你这儿的水总算能喝了吧。",
            "货交清了。下周如果缺滤芯或螯合净水片，再拨 7734 找我。",
        };
        private static readonly string[] SellEmptyLeaveLines =
        {
            "连净水的家伙都不要？行吧，随便你。",
            "既然店里不缺设备，那我原样带回上层了。",
        };

        // ================================================================ 共用与固定 NPC 交互槽位台词
        // 被枪指着
        private static readonly string[] ThreatLines =
        {
            "喂，把那玩意儿拿远点……你想把这儿弄脏吗？",
            "收起来吧，我可不值你浪费一颗子弹。",
            "拿枪对着你的净水供货商？想清楚这层以后还有没有别人给你送分子滤芯。",
        };
        // 拒收 · 通用
        private static readonly string[] RejectLines =
        {
            "这什么东西？拿走，看着就让人不舒服。",
            "这种粗糙玩意儿，你自己留着吧。",
        };
        // 拒收 · 水质不达标专用
        private static readonly string[] RejectWaterLines =
        {
            "这水浑成这样你也敢拿出来？我要的是纯水或优质水。",
            "里面的铁锈和重金属味隔着瓶子我都闻得到，别拿劣质水糊弄人鱼。",
        };
        // 放上合格货时的简洁反应（保留清冷克制的人设）
        private static readonly string[] BuyRightItemLines =
        {
            "嗯，水色清亮，没有杂味。开个价吧。",
            "这瓶够格，比这层常见那些浑水强多了。",
        };
        private static readonly string[] BuyRepeatLines =
        {
            "标准很明确：我只收纯水、优质水和正规饮料。掺杂质的水别摆上来。",
            "把干净的水或者饮料放上台，我验完没问题就直接付信用点。",
        };
        private static readonly string[] SellRepeatLines =
        {
            "台面上的滤水器、海渊分子滤芯、螯合净水片和净水设备全按六七折出，挑你要的就行。",
            "需要针对重金属的滤芯或药片都在这一批里了，选完喊我一声。",
        };
        private static readonly string[] GlasseLines =
        {
            "……你拿放大镜盯着我干什么？真想验货就去照瓶子里的水，少照我的鳞片。",
            "收起你的镜片。我不是柜台上的二手零件，没必要贴这么近看。",
        };
        private static readonly string[] InterogationLines =
        {
            "我的净水器材全从上层区合规水务工坊调货，每批都有质检记录。你还有什么想盘问的？",
            "一个靠卖净水设备顺便收纯水的人鱼罢了。少打听上层的事，专心做交易。",
        };
        private static readonly string[] ArrestLines =
        {
            "报警抓一个连违禁品都不碰的水商？等治安部核完我的上层通行证，你这店怕是不太好交代。",
            "……真有意思。等会儿水务局那边来保我的时候，希望你还笑得出来。",
        };

        // 特色滤芯/水质检测仪补充池（随常规水商组合随机附带 1 件）
        private static readonly string[] SpecialtyWaterParts =
        {
            "aquascan", "uv_filter", "hydroreed_filter",
        };

        // ================================================================ 注册

        internal static void Register()
        {
            try
            {
                DspCharacters.RegisterProfile(new DspCharacterProfile
                {
                    Id = SirenDef.Id,
                    DisplayName = DisplayName,
                    ShortName = SirenDef.ShortName,
                    StateKey = StateKey,
                    PhoneNumber = SirenDef.PhoneNumber,
                    ClientIds = new[] { BuyClientId, SellClientId },
                    PortraitTextures = DspCharacters.SameNamePortraits(SpriteNeutral, SpriteHappy, SpriteSad, SpriteAfraid),
                    RandomVisitDispatcher = (mgr, day) => TryWeeklyVisit(mgr as StoreClientManager, day),
                });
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
                    + " sell=" + SellClientId + " phone=" + SirenDef.PhoneNumber);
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

            // ================== 需求表：完全照原版上层区水商（StoreClientList.CreateTourist） ==================
            // 原版那位的写法是「标签管显示 + 专用字段管纯度门槛」，两件事各由原版机制负责：
            //   · clientBuyingTagList 放 "WATER" → NegociationUIManager.BuildInfoBlock 自动画出「兴趣」行；
            //   · refusesHazardousWaterLabel=true → StoreClient.IsClientRefusingItem 调
            //     WaterFeatureHelper.IsLabelledHazardousWater，按**真实纯度** < 9800 拒收
            //     （WATER_PURITIES = 9990/9900/9800/9600/9000/3500 即 纯水/优质水/基础水/幽灵水/铁锈水/沟渠水），
            //     所以幽灵水、铁锈水、沟渠水会被拒，纯水与优质水通过 —— 正是她要的"只收好水"。
            // 之前误以为标签会"绕过谓词"就只能清空标签表，那是漏看了这个字段。
            c.clientBuyingTagList.Clear();
            c.clientBuyingTagList.Add("WATER");
            c.clientBuyingTagList.Add("BREVAGE");
            c.clientBuyingIdList.Clear();
            c.refusesHazardousWaterLabel = true;
            c.noAcceptingContraband = true;
            // 酒类不收（原版同样走 clientBlackTagList，会一并显示在「限制」行里）
            if (c.clientBlackTagList != null) c.clientBlackTagList.Add("ALCOHOL");

            c.unholsterDialogue = () => new Dialogue().SetText(DisplayName, Pick(ThreatLines));

            string showcaseHit;
            bool hasShowcaseHit = TryFindShowcaseAttractionItem(out showcaseHit);
            string[] intro = (hasShowcaseHit && RNG.Roll(55))
                ? Pick(ShowcaseBuyIntroSets)
                : Pick(BuyIntroSets);
            DspVisitorKit.AppendIntroLines(c, DisplayName, intro);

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

            DspVisitorKit.ApplyFixedNpcSlots(
                c, DisplayName,
                repeatLine: Pick(BuyRepeatLines),
                glasseLine: Pick(GlasseLines),
                interogationLine: Pick(InterogationLines),
                arrestLine: Pick(ArrestLines),
                wrongItemLine: Pick(RejectLines),
                rightItemLine: Pick(BuyRightItemLines));

            // 收货标准：饮料全收；水只收纯水/优质水（人鱼本体验水，不看标签）
            c.willAcceptItem = (GameItem it) =>
            {
                try { return Accepts(it); }
                catch (Exception e) { DspLog.Error("siren willAcceptItem failed", e); return false; }
            };

            // 放下货时的反馈：与原版 IsClientBuyingThisItem 口径完全一致（绝不在未暴露态偷读真实纯度导致嘴骂但高价收走）
            c.onItemAddedToWeighted = (GameItem it) =>
            {
                try
                {
                    if (it == null || DialogUIManager.Instance == null) return;
                    if (c.IsClientBuyingThisItem(it))
                    {
                        DialogUIManager.Instance.StartDialogue(
                            new Dialogue().SetText(DisplayName, Pick(BuyRightItemLines)), forcedStart: false);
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

            // 必须传 IgnoreExposeFunc: true：原版 CompleteClientCreation 对 FACTION_UPPER_LEVEL 会把 canClientExposeFeature 覆写回 ULClientExposeCapacity（识破不了假标幽灵水）
            c.CompleteClientCreation(IgnoreExposeFunc: true);
            // 注意：这里**不能**再清空 clientBuyingTagList —— 原版水商正是靠它渲染「兴趣」行，
            // 且纯度把关由 refusesHazardousWaterLabel 独立完成，不依赖标签表为空。
            DspExpressions.AttachClient(c);
            return c;
        }

        /// <summary>
        /// 「只收纯水 / 优质水」的收紧判定 —— 走 `IsClientRefusingItem` 那条**一票否决链**。
        ///
        /// 为什么还需要这一层：原版 `refusesHazardousWaterLabel` 借
        /// `WaterFeatureHelper.IsLabelledHazardousWater` 把关，但它的线写死在 9800
        /// （`WATER_PURITIES = 9990/9900/9800/9600/9000/3500` → 纯水/优质水/基础水/幽灵水/铁锈水/沟渠水），
        /// 也就是原版水商**会连基础水一起收**。她要的是 9900 以上（纯水 + 优质水），
        /// 所以这里按同一套取数方式把线抬一档：基础水(9800~9899)及以下全部拒。
        ///
        /// 取数方式刻意照抄 `WaterFeatureHelper.IsLabelledHazardousWater`：
        /// 暴露过就读真实纯度，没暴露就读书面条件值，避免直接读真值造成"未鉴定也能验水"的漏洞。
        /// </summary>
        internal static bool RefusesBelowPremiumWater(GameItem it)
        {
            if (it == null) return false;
            if (!it.IsTag("LIQUID_CONTAINER_TAG") || it.IsTag("CHEMICAL_PRODUCT_TAG")) return false;
            if (WaterHelper.IsEmpty(it)) return false;

            ItemFeature feature = it.FindItemFeatureByCategory("CATEGORY_WATER_PURITY");
            if (feature == null || feature.isDisabled) return false;

            int purity = feature.IsExposed()
                ? WaterHelper.GetWaterPurity(it)
                : feature.GetCurrentItemCondition().customValue;

            // 用原版常量索引取值（优质水线 9900），不硬编码数字
            return purity < WaterFeatureHelper.WATER_PURITIES[WaterFeatureHelper.HIGH_QUALITY_WATER_INDEX];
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

            bool firstMeet = !DspState.Has(StateKey, DspVisitorKit.FlagMet);
            bool phoneBooked = !firstMeet && DspVisitorPhones.IsPhoneBookedSellPending(StateKey);
            Dialogue last = firstMeet
                ? DspVisitorKit.AppendIntroLines(c, DisplayName, FirstMeetIntro)
                : DspVisitorKit.AppendIntroLines(c, DisplayName,
                    Pick(phoneBooked ? PhoneBookedSellIntroSets : SellIntroSets));

            DspVisitorKit.BindStockOnce(c, last, () => StockWaterMerchantPack(firstMeet));
            if (firstMeet)
            {
                DspVisitorKit.BindFirstMeetCardOnce(
                    c, last, StateKey, DspBooks.SirenCard,
                    "塞壬的名片", DisplayName,
                    "塞壬 // 个人频道：7734\n平时每周抽一天上门收购纯水、优质水与饮料。\n需采购滤水器、试纸药片与净水器材请直拨 7734（一周一次）。",
                    () => DspVisitorPhones.UnlockFor(SirenDef.PhoneNumber),
                    "siren");
            }
            DspVisitorKit.ApplyFixedNpcSlots(
                c, DisplayName,
                repeatLine: Pick(SellRepeatLines),
                glasseLine: Pick(GlasseLines),
                interogationLine: Pick(InterogationLines),
                arrestLine: Pick(ArrestLines));
            DspVisitorKit.FinalizeVisitor(c, DisplayName, Pick(SellDealLines), Pick(SellEmptyLeaveLines));
            return c;
        }

        /// <summary>
        /// 对齐原版退休水商（StoreClientListSpec.CreateRetiredWaterMerchant）的完整水商组合：
        /// 常规滤水器 ×2~3 + 高级滤水器 + 便携净水器 + 整盒试纸/整盒药片 + 1~2 件净水/储水装置。
        /// </summary>
        private static void StockWaterMerchantPack(bool firstMeet)
        {
            DspVisitorPhones.MarkBookedSellArrived(StateKey);
            DspStock.ResetCounters();
            try
            {
                // 1. 常规滤水器（必带 2 个，50% 加第 3 个）
                PlaceSafe(PreBuiltItemHelper.WaterFilter(), "siren water_filter #1");
                PlaceSafe(PreBuiltItemHelper.WaterFilter(), "siren water_filter #2");
                if (RNG.Roll(50)) PlaceSafe(PreBuiltItemHelper.WaterFilter(), "siren water_filter #3");

                // 2. 高级滤水器 + 塞壬专属「海渊潮汐分子滤芯」（保留周期恢复并可截留重金属）+ 便携净水器
                if (firstMeet || RNG.Roll(65))
                    PlaceSafe(DspHost.TrySpawnItem("water_filter_adv"), "siren water_filter_adv");
                if (firstMeet || RNG.Roll(80))
                {
                    DspExclusiveItems.EnsureRegisteredInLiveDirectory();
                    PlaceSafe(DspHost.TrySpawnItem(DspExclusiveItems.IdTidalFilter), "siren siren_tidal_filter");
                }
                PlaceSafe(DspHost.TrySpawnItem("portable_water_purifier"), "siren portable_water_purifier");

                // 3. 净水用品（整盒试纸、常规净水药片盒 + 塞壬专属「海渊螯合净水片盒」吸附重金属）
                PlaceSafe(PreBuiltItemHelper.FullWaterTestStripBox(), "siren test_strip_box #1");
                if (RNG.Roll(50)) PlaceSafe(PreBuiltItemHelper.FullWaterTestStripBox(), "siren test_strip_box #2");
                PlaceSafe(PreBuiltItemHelper.FullWaterPurificationTabletBox(), "siren tablet_box #1");
                PlaceSafe(DspExclusiveItems.SpawnFullChelationTabletBox(), "siren chelation_tablet_box #1");
                if (RNG.Roll(50)) PlaceSafe(DspExclusiveItems.SpawnFullChelationTabletBox(), "siren chelation_tablet_box #2");

                // 4. 储水器具 + 特色滤芯/扫描仪（随机 1 件）+ 净水设备（1 件，不再清一色全是机器）
                string vesselId = RNG.Roll(50) ? "water_tank" : "water_pitcher";
                PlaceSafe(DspHost.TrySpawnItem(vesselId), "siren " + vesselId);

                string partId = SpecialtyWaterParts[RNG.GetRandomInt(0, SpecialtyWaterParts.Length - 1)];
                PlaceSafe(DspHost.TrySpawnItem(partId), "siren specialty " + partId);

                int machineRoll = RNG.GetRandomInt(0, 2);
                GameItem machine = machineRoll == 0 ? PreBuiltItemHelper.CreateWaterPurifier()
                                 : machineRoll == 1 ? PreBuiltItemHelper.CreateMoistureFarm()
                                                    : PreBuiltItemHelper.CreateEvaporator();
                PlaceSafe(machine, "siren water_machine");

                DspLog.Info("siren water merchant pack stocked -> " + DspStock.Summary());
            }
            catch (Exception e) { DspLog.Error("siren StockWaterMerchantPack failed", e); }
        }

        private static void PlaceSafe(GameItem item, string tag)
        {
            if (item != null) DspStock.Place(item, tag, owned: false);
        }

        // ================================================================ 展示柜吸引判定

        /// <summary>展示柜中是否陈列着塞壬认可的纯水/优质水/饮品（直接复用经实测的 Accepts 严格验水逻辑）。</summary>
        internal static bool TryFindShowcaseAttractionItem(out string itemId)
        {
            itemId = null;
            if (EmporiumEntry.Instance == null || EmporiumEntry.Instance.showcaseElement == null) return false;
            List<GameItem> items = EmporiumEntry.Instance.showcaseElement.childItems;
            if (items == null) return false;
            for (int i = 0; i < items.Count; i++)
            {
                GameItem it = items[i];
                if (it != null && Accepts(it))
                {
                    itemId = it.identifier;
                    return true;
                }
            }
            return false;
        }

        // ================================================================ 独立周日程出场

        internal static bool TryWeeklyVisit(StoreClientManager manager, int day)
        {
            return DspVisitorKit.TryWeeklyVisit(
                manager, day, StateKey, minDay: 2,
                minAttractiveness: 0,
                buyClientId: BuyClientId, sellClientId: SellClientId, logName: "siren");
        }

        private static string Pick(string[] lines) => DspVisitorKit.Pick(lines);
        private static string[] Pick(string[][] sets) => DspVisitorKit.PickSet(sets);
    }

    /// <summary>
    /// 塞壬「只收纯水/优质水」的否决链收紧。
    ///
    /// 挂在 `StoreClient.IsClientRefusingItem` 上而不是 `willAcceptItem`：
    /// 经验库 `03-原版接口速查.md` 明确「否决是一票否决，先于标签/ID/谓词所有正面条件；
    /// 写 willAcceptItem 是白写，只要留一条宽泛标签就整体绕过去了」。
    /// 她为了兴趣行保留 `WATER` 标签，正面条件必然先命中，所以只能在这一层拦。
    ///
    /// 只对 `siren_buy` 生效；原版已经判拒（__result == true）时不再重复计算。
    /// </summary>
    [HarmonyPriority(Priority.Normal)]
    [HarmonyAfter("mod.deepspace_arcade")]
    [HarmonyPatch(typeof(StoreClient), "IsClientRefusingItem", new Type[] { typeof(GameItem), typeof(bool) })]
    internal static class DspSirenPremiumWaterPatch
    {
        private static void Postfix(StoreClient __instance, GameItem gameItem, ref bool __result)
        {
            try
            {
                if (__result || __instance == null || gameItem == null) return;
                if (__instance.identifier != Siren.BuyClientId) return;
                if (Siren.RefusesBelowPremiumWater(gameItem)) __result = true;
            }
            catch (Exception e) { DspLog.Error("siren premium water veto failed", e); }
        }
    }
}
