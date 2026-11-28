using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DeepSpacePawn
{
    /// <summary>
    /// 斯塔（star）· 外星间谍 —— 第四个群友角色。
    ///
    /// 身份：自称空间站下层区居民，实际是外星球派来的间谍，以平民身份替革命军
    /// 收购武器/护甲/弹药、把战利品换成信用点。台词来源：作者填写的
    /// 《SIREN-BRIEF-FILLED(1).docx · 塞壬（台词填写版）》里 star 的那一份。
    ///
    /// 出场：固定每周两拍（%7==1 与 %7==4），分别对应星期天与星期三 ——
    ///   刻意避开原版供应商（%7==0）、芙蕾雅每周货场（%7==3）与每周派单（%7==5）。
    ///   同一天最多来一次；剧情幕优先于常规买卖。
    ///
    /// 形态（需求表「既买又卖」）：
    ///   · 买家（BUY）：收武器/护甲/弹药，**不拒违禁品**（她明说违禁品更好），预算上千；
    ///   · 卖家（SELL）：出清上层区的奢侈品/食物/水/饮料 5~6 件，五折批发。
    ///
    /// 剧情：四幕，每幕间隔 7 天（正好是同一个出场拍）。
    ///   第二幕之后，玩家打给原版革命军商人奥丁（wanted4 专线）会被他先问一句
    ///   「有没有和一个叫斯塔的下层区居民做过生意」，承认/隐瞒决定第三幕走哪一套台词；
    ///   第四幕结尾只在**没有把她说出去**时发放「革命军的信物」。
    ///
    /// 信物（需求表第四幕）：橱窗展示时吸引革命军上门倒卖军火；玩家与革命军
    ///   买卖时价格多拿 25%（卖得更高 / 买得更便宜）。
    /// </summary>
    internal static class Star
    {
        // ---- 客户蓝图 id ----
        internal const string BuyClientId = "star_buy";
        internal const string SellClientId = "star_sell";
        internal const string RevTraderClientId = "star_rev_trader";
        internal const string IdStory1 = "star_story_1";
        internal const string IdStory2 = "star_story_2";
        internal const string IdStory3 = "star_story_3";
        internal const string IdStory4 = "star_story_4";

        internal static readonly string[] AllClientIds =
        {
            BuyClientId, SellClientId, RevTraderClientId,
            IdStory1, IdStory2, IdStory3, IdStory4,
        };

        internal const string DisplayName = StarDef.DisplayName;
        private const string StateKey = StarDef.StateKey;

        /// <summary>身份一句话（写进日志与模组描述）。</summary>
        internal const string IdentityLine = "外星间谍，以空间站下层区居民身份替革命军收购武器弹药";

        // ---- 立绘（四态）----
        internal const string SpriteNeutral = "star_portrait";
        internal const string SpriteHappy = "star_happy";
        internal const string SpriteSad = "star_sad";
        internal const string SpriteAfraid = "star_afraid";

        // ---- 日程 ----
        /// <summary>星期天那一拍（day % 7）。</summary>
        internal const int DayModSunday = 1;
        /// <summary>星期三那一拍（day % 7）。</summary>
        internal const int DayModWednesday = 4;
        internal const int MinDay = 2;
        internal const int StoryGapDays = 7;

        // ---- 交易参数 ----
        internal const int BuyBudgetBase = 900;
        internal const int BuyBudgetRandom = 300;
        internal const int BuyBudgetPerDay = 2;
        internal const int SellWholesaleDiscount = 50;
        internal const int SellItemMin = 5;
        internal const int SellItemMax = 6;
        /// <summary>展示柜摆着革命军信物时，革命军商人上门倒卖的概率（%）。</summary>
        internal const int RevTraderShowcaseChance = 45;

        // ---- 状态键 ----
        private const string KeyAct = "act";           // 已完成的幕数 0..4
        private const string KeyActDay = "act_day";    // 上一幕结算日
        private const string KeyLastVisitDay = "last_day";  // 今天已经排过一次（开关卷帘门不再重复排）
        // 供 DspStarOdinPhonePatch 读写，故自身可见性为 internal
        internal const string FlagToldOdin = "told_odin";
        internal const string FlagLiedOdin = "lied_odin";
        internal const string FlagOdinAsked = "odin_asked";
        internal const string FlagReported = "reported";
        internal const string FlagTokenGiven = "token_given";

        // ---- 信物 ----
        internal const string IdRevToken = "star_rev_token";
        internal const string TagRevToken = "DSP_STAR_REV_TOKEN";
        internal const long RevTokenValue = 880L;
        /// <summary>与革命军做买卖时的价格倍率（玩家卖 +25%，玩家买 -25%）。</summary>
        internal const double RevTokenTradeMultiplier = 1.25;

        // ================================================================ 买家台词
        private static readonly string[][] BuyIntroSets =
        {
            new[]
            {
                "嘿，你这里有没有武器弹药什么的。",
                "革命军那边要大规模补枪补弹，别的一概不用管。",
                "违禁品我也收 —— 不如说，最好就是违禁品。",
            },
            new[]
            {
                "武器、弹药、护甲，什么都行，我急着要。",
                "预算完全够，你只管把货都摆上台面。",
                "往后要是哪条货运报道里出现这批货的流向，你最好识相点，别提我的名字。",
            },
            new[]
            {
                "*打量* 你这店，看样子也不像是规规矩矩做生意的。",
                "不管你是不是治安部养的线人，别动举报我这种蠢念头。",
                "拿点武器弹药出来，违禁品更好。",
            },
        };

        private static readonly string[] BuyDealLines =
        {
            "很不错，希望革命军能因此少死几个人。",
        };
        private static readonly string[] BuyDealLeaveLines =
        {
            "很好，隔几天我会再来，准备好武器和弹药。",
        };
        private static readonly string[] BuyEmptyLeaveLines =
        {
            "不会吧，真没货？你是不是针对我？",
        };
        private static readonly string[] BuyRepeatLines =
        {
            "标准很简单：武器、护甲、弹药。别的一样都不用摆上来。",
            "把能打响的东西放上台，我验完直接付信用点。",
        };
        private static readonly string[] BuyRightItemLines =
        {
            "这个可以。还有别的吗？",
            "嗯，成色还算能用。继续。",
        };

        // ================================================================ 卖家台词
        private static readonly string[][] SellLuxuryIntroSets =
        {
            new[]
            {
                "有人“自愿”为革命军献出了自己的财产。",
                "多余的就别问了，我是来把这些华而不实的玩意儿换成信用点的。",
                "如果你愿意全部收走、支持我们的事业，我可以给你五折。",
            },
        };
        private static readonly string[][] SellFoodIntroSets =
        {
            new[]
            {
                "上层区的饮食简直是一种浪费。",
                "把这些换成信用点再去采购，能填饱更多人的肚子。",
                "总而言之，这批食物你都想要的话，我可以打五折。",
            },
        };
        private static readonly string[] SellDealLines =
        {
            "希望这笔收入能多换来几个营养果。",
        };
        private static readonly string[] SellDealLeaveLines =
        {
            "你对革命军做出了应有的贡献，哈哈哈。",
        };
        private static readonly string[] SellEmptyLeaveLines =
        {
            "好吧，至少当你没见过我。",
        };
        private static readonly string[] SellRepeatLines =
        {
            "台面上的上层货全按五折走，挑要的就行。",
            "这批东西都是干净的来路，你愿意整批收，我就再让一点。",
        };

        // ================================================================ 固定 NPC 交互槽位
        private static readonly string[] ThreatLines =
        {
            "嘿，你真觉得我怕死吗？",
            "还是说你真的很急着给治安部当狗？",
        };
        private static readonly string[] RejectLines =
        {
            "拜托，我只收对加剧战争……额……我是说，革命有用的东西。",
        };
        private static readonly string[] GlasseLines =
        {
            "……你拿放大镜照我做什么？我又不是柜台上待鉴定的货。",
            "镜片收起来。真想验货，去照台面上那些枪。",
        };
        private static readonly string[] InterogationLines =
        {
            "一个住在下层区、恰好认识几个革命军的小人物罢了。你还有什么要问的？",
            "下层区的人太多了，你问的问题我没兴趣回答第二遍。",
        };
        private static readonly string[] ArrestLines =
        {
            "抓我？可以啊。等我那几个“朋友”知道你从哪条柜台把我带走，这店怕是得重新装修。",
            "叫治安部吧。反正他们本来也找不到我，正好让他们知道是谁报的线。",
        };

        // ================================================================ 剧情台词
        private static readonly string[] Act1Lines =
        {
            "你好，店主。",
            "或许你从治安部的耳朵里听说过什么，但你最好不要试图举报我。",
            "自我介绍一下：我是一名空间站下层区居民。",
            "我干脆直说了，我很支持革命军。",
            "不过我不喜欢亲自站上战场，也不喜欢站到前面指挥。",
            "所以我决定用一个不惹眼的下层区居民身份帮他们做事。",
            "比如收购武器、弹药、护甲，或者帮他们把战利品换成信用点。",
            "所以，你有武器弹药吗？",
        };

        private static readonly string[] Act2Lines =
        {
            "嘿，这几次合作还挺愉快的。",
            "你看起来挺上道，治安部目前还没来找我麻烦。",
            "奥丁那家伙还要花那么长时间准备，简直太蠢了。",
            "等两天才来，还能有什么好货留给你。",
            "都不如让他去垃圾场拾荒算了。",
            "算了，不发牢骚了。有没有武器弹药。",
        };
        private static readonly string[] Act2DealExtraLines =
        {
            "对了。",
            "如果你要联系奥丁的话，别告诉他我来过。",
        };

        private static readonly string[] Act3ToldLines =
        {
            "你这个可恶的告密精。",
            "现在革命军和治安部都在找我的麻烦。",
            "好在我还没傻到把鸡蛋都放在一个篮子里。",
            "这次我会既往不咎，继续和你做生意。",
            "别再继续告密了。",
        };
        private static readonly string[] Act3LiedLines =
        {
            "你貌似没和奥丁说我的事儿。",
            "现在这些蠢蛋根本找不到我。",
            "既然你可以信任，那我跟你说一个秘密。",
            "我或许不是真的下层区居民 —— 或许你早也看出来了。",
            "但我确实是在给革命军提供援助。",
            "仅此而已，别的就不要再主动问我了。",
        };

        private static readonly string[] Act4Lines =
        {
            "经过如此漫长的时间。",
            "我已经正式成为革命军在空间站下层区采购和出货的代表了。",
            "事到如今也没什么好瞒着的了。",
            "我确实不是这个共和国的公民。",
            "我来这个空间站、加入革命军，确实有任务上的方便。",
            "但我对革命军的帮助是实实在在的。",
            "想要在没有指挥层的帮助下达成第一次革命的效果。",
            "就得找个其他势力顶替指挥层的作用。",
            "现在我的祖国负责发挥这个作用。",
        };
        private static readonly string[] Act4RewardLines =
        {
            "作为一直信任我的人，你应当获得奖励。",
            "拿着这个吧。",
        };
        private static readonly string[] Act4RewardHintLines =
        {
            "把它摆进橱窗，会有人认得出这枚东西 —— 那些愿意为革命卖枪卖弹的人。",
            "跟他们做买卖，你总能多拿一点。",
        };
        private static readonly string[] Act4FarewellLines =
        {
            "我以后可能要去其他空间站。",
            "我们有缘再见。",
        };

        // ================================================================ 革命军商人台词
        private static readonly string[][] RevTraderIntroSets =
        {
            new[]
            {
                "橱窗里那枚东西，我认得。",
                "既然摆得出来，说明这店跟我们做过生意。",
                "不多话，一批货，全在这台面上，你开个价。",
            },
            new[]
            {
                "别紧张，我不是来抓人的。",
                "看见那枚信物，就知道该找谁出货了。",
                "军火、弹药、护甲，都是我带来的，挑完给我信用点就行。",
            },
        };
        private static readonly string[] RevTraderDealLines =
        {
            "成交。信物摆在那儿，我们以后还来。",
        };
        private static readonly string[] RevTraderLeaveLines =
        {
            "对革命军有贡献的店，我们不会忘。",
        };

        // ---- 卖家货池：上层区奢侈品 / 食物 / 水 / 饮料 ----
        private static readonly string[] LuxuryPool =
        {
            "skincare_cream", "neuroactive_perfume", "pheromone_perfume",
        };
        private static readonly string[] FoodPool =
        {
            "processed_cheese", "beis_icecream", "cup_noodle", "cat_bar", "li_eat_snackbar",
        };
        private static readonly string[] DrinkPool =
        {
            "galaxy_blend", "energy_drink", "soda_red", "processed_juice", "processed_milk",
        };
        private static readonly string[] WaterPool =
        {
            "bottled_water_premium", "bottled_water", "large_bottled_water",
        };

        private static readonly string[][] SellPools =
        {
            LuxuryPool, LuxuryPool,
            FoodPool, FoodPool,
            DrinkPool,
            WaterPool,
        };

        // ---- 革命军商人货池（武器/弹药/护甲）----
        private static readonly string[] RevTraderPool =
        {
            "handmade_pistol", "heavy_handmade_pistol", "revolver", "smg", "shotgun",
            "small_pistol_ammo", "small_pistol_ammo_p", "heavy_pistol_ammo", "heavy_pistol_ammo_p",
            "armor_lining",
        };

        // ================================================================ 注册

        internal static void Register()
        {
            try
            {
                DspCharacters.RegisterProfile(new DspCharacterProfile
                {
                    Id = StarDef.Id,
                    DisplayName = DisplayName,
                    ShortName = StarDef.ShortName,
                    StateKey = StateKey,
                    ClientIds = StarDef.ClientIds,
                    PortraitTextures = DspCharacters.SameNamePortraits(
                        SpriteNeutral, SpriteHappy, SpriteSad, SpriteAfraid),
                    RandomVisitDispatcher = (mgr, day) => TryScheduledVisit(mgr as StoreClientManager, day),
                });

                // 买家一套台词
                DspExpressions.Register(new DspExpressionSet
                {
                    Name = DisplayName,
                    ClientIds = new[] { BuyClientId, IdStory1, IdStory2, IdStory3, IdStory4 },
                    NeutralKey = SpriteNeutral,
                    HappyKey = SpriteHappy,
                    SadKey = SpriteSad,
                    AfraidKey = SpriteAfraid,
                    DealLeaveLines = BuyDealLeaveLines,
                    EmptyLeaveLines = BuyEmptyLeaveLines,
                    ThreatLines = ThreatLines,
                });
                // 卖家一套台词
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
                // 革命军商人（信物吸引来的）也用她的人设口吻收尾
                DspExpressions.Register(new DspExpressionSet
                {
                    Name = "革命军商人",
                    ClientIds = new[] { RevTraderClientId },
                    NeutralKey = SpriteNeutral,
                    HappyKey = SpriteHappy,
                    SadKey = SpriteSad,
                    AfraidKey = SpriteAfraid,
                    DealLeaveLines = RevTraderLeaveLines,
                });

                EnsureSprites();
                RegisterItems();
                DspLog.Info("star registered (" + IdentityLine + "): buy=" + BuyClientId
                    + " sell=" + SellClientId + " story=" + IdStory1 + ".." + IdStory4
                    + " daymod=" + DayModSunday + "/" + DayModWednesday);
            }
            catch (Exception e) { DspLog.Error("star register failed", e); }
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
            StoreClient c = NewClient(BuyClientId);
            c.clientIntent = StoreClient.ClientIntent.BUY;
            c.SetBudget(BuyBudgetBase + RNG.GetRandomInt(0, BuyBudgetRandom)
                        + DspHost.Day(1) * BuyBudgetPerDay);
            c.IsPersonalConsumption = false;

            ApplyBuyerDemand(c);
            c.unholsterDialogue = () => new Dialogue().SetText(DisplayName, Pick(ThreatLines));

            Dialogue intro = DspVisitorKit.AppendIntroLines(c, DisplayName, Pick(BuyIntroSets));

            c.AddBasicCheck();
            c.AddBasicDialog();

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

            FinishClient(c);
            return c;
        }

        /// <summary>
        /// 她的收货口径：武器 / 护甲 / 弹药。
        /// 刻意**不**设 noAcceptingContraband —— 需求表里她明说违禁品更好；
        /// 兴趣行由原版按 clientBuyingTagList 自动画出（经验库 03：标签管显示，别清空）。
        /// </summary>
        private static void ApplyBuyerDemand(StoreClient c)
        {
            c.clientBuyingTagList.Clear();
            c.clientBuyingTagList.Add("WEAPON");
            c.clientBuyingTagList.Add("AMMUNITION");
            c.clientBuyingTagList.Add("MUNITION");
            c.clientBuyingTagList.Add("ARMOR");
            c.clientBuyingTagList.Add("MELEE_WEAPON");
            c.clientBuyingIdList.Clear();
            c.noAcceptingContraband = false;
            c.refusesHazardousWaterLabel = false;
        }

        // ================================================================ 卖家形态

        internal static StoreClient CreateSeller()
        {
            EnsureSprites();
            StoreClient c = NewClient(SellClientId);
            c.clientIntent = StoreClient.ClientIntent.SELL;
            c.SetWholesale(SellWholesaleDiscount);
            c.unholsterDialogue = () => new Dialogue().SetText(DisplayName, Pick(ThreatLines));

            bool luxuryRound = RNG.Roll(50);
            string[][] sets = luxuryRound ? SellLuxuryIntroSets : SellFoodIntroSets;
            Dialogue last = DspVisitorKit.AppendIntroLines(c, DisplayName, Pick(sets));

            DspVisitorKit.ApplyFixedNpcSlots(
                c, DisplayName,
                repeatLine: Pick(SellRepeatLines),
                glasseLine: Pick(GlasseLines),
                interogationLine: Pick(InterogationLines),
                arrestLine: Pick(ArrestLines));

            DspVisitorKit.BindStockOnce(c, last, () => StockFromSellPools(luxuryRound));
            DspVisitorKit.FinalizeVisitor(c, DisplayName, Pick(SellDealLines), Pick(SellEmptyLeaveLines));
            return c;
        }

        private static void StockFromSellPools(bool luxuryRound)
        {
            // 奢侈品那一轮保证至少一件护肤品/香水；饮食那一轮只出食物水饮料
            DspStock.ResetCounters();
            int count = RNG.GetRandomInt(SellItemMin, SellItemMax);
            List<string> picked = new List<string>(count);
            if (luxuryRound) PlacePoolItem(new[] { LuxuryPool }, picked);
            for (int i = picked.Count; i < count; i++)
                PlacePoolItem(SellPools, picked);
            DspLog.Info("star sell stock -> " + DspStock.Summary());
        }

        private static void PlacePoolItem(string[][] pools, List<string> picked)
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                string[] pool = pools[RNG.GetRandomInt(0, pools.Length - 1)];
                if (pool == null || pool.Length == 0) continue;
                string id = pool[RNG.GetRandomInt(0, pool.Length - 1)];
                if (string.IsNullOrEmpty(id) || picked.Contains(id)) continue;
                GameItem item = DspHost.TrySpawnItem(id);
                if (item == null) continue;
                DspStock.Place(item, "star sell: " + id, owned: false);
                picked.Add(id);
                return;
            }
        }

        // ================================================================ 革命军商人（信物吸引）

        internal static StoreClient CreateRevTrader()
        {
            EnsureSprites();
            StoreClient c = NewClient(RevTraderClientId);
            c.clientIntent = StoreClient.ClientIntent.SELL;
            c.SetWholesale(20);
            try { StoreClientFactionSetup.InitRev(c); }
            catch (Exception e) { DspLog.Error("star rev trader InitRev failed", e); }

            Dialogue last = DspVisitorKit.AppendIntroLines(c, DisplayName2Rev(), Pick(RevTraderIntroSets));
            DspVisitorKit.BindStockOnce(c, last, StockFromRevPool);
            DspVisitorKit.FinalizeVisitor(c, DisplayName2Rev(), Pick(RevTraderDealLines), Pick(RevTraderLeaveLines));
            return c;
        }

        private static string DisplayName2Rev() { return "革命军军需官"; }

        private static void StockFromRevPool()
        {
            DspStock.ResetCounters();
            int count = RNG.GetRandomInt(3, 5);
            List<string> picked = new List<string>(count);
            for (int i = 0; i < count; i++)
            {
                string id = RevTraderPool[RNG.GetRandomInt(0, RevTraderPool.Length - 1)];
                if (picked.Contains(id)) { i--; continue; }
                GameItem item = DspHost.TrySpawnItem(id);
                if (item == null) continue;
                DspStock.Place(item, "star rev trader: " + id, owned: false);
                picked.Add(id);
            }
            DspLog.Info("star rev trader stock -> " + DspStock.Summary());
        }

        // ================================================================ 日程调度

        /// <summary>
        /// 每周两拍固定出场（Sunday / Wednesday 两个 day%7 槽位）。
        /// 剧情幕优先；剧情已完或未到间隔时，随机走买/卖两种常规形态。
        /// </summary>
        internal static bool TryScheduledVisit(StoreClientManager manager, int day)
        {
            try
            {
                if (manager == null || day < MinDay) return false;

                // 信物吸引的革命军商人独立判定，不占用她自己的两拍
                TryShowcaseRevTrader(manager, day);

                int mod = day % 7;
                if (mod != DayModSunday && mod != DayModWednesday) return false;
                if (IsAnyQueued(manager)) return false;
                // 同一天只排一次：原版开关一次卷帘门就会再触发一次 OnGenerateCustomerNormal
                if (DspState.GetValue(StateKey, KeyLastVisitDay, -1) == day) return false;

                if (TryQueueStory(manager, day)) return true;

                string id = RNG.Roll(50) ? BuyClientId : SellClientId;
                StoreClient c = StoreClientListDict.CreateStoreClient(id);
                if (c == null)
                {
                    DspLog.Warn("star factory returned null: " + id);
                    return false;
                }
                manager.AddClient(c);
                DspState.SetValue(StateKey, KeyLastVisitDay, day);
                DspLog.Info("star scheduled visit queued at day " + day + " (mod=" + mod + ", mode=" + id + ")");
                return true;
            }
            catch (Exception e)
            {
                DspLog.Error("star TryScheduledVisit failed", e);
                return false;
            }
        }

        /// <summary>她本人的任何一个蓝图（含剧情幕）已经排在今天的队里。</summary>
        private static bool IsAnyQueued(StoreClientManager manager)
        {
            if (manager == null || manager.clientStack == null) return false;
            for (int i = 0; i < manager.clientStack.Count; i++)
            {
                StoreClient sc = manager.clientStack[i];
                if (sc == null || string.IsNullOrEmpty(sc.identifier)) continue;
                for (int j = 0; j < AllClientIds.Length; j++)
                    if (AllClientIds[j] == sc.identifier) return true;
            }
            return false;
        }

        /// <summary>展示柜摆着信物时，按概率把革命军军需官排进来倒卖军火。</summary>
        private static void TryShowcaseRevTrader(StoreClientManager manager, int day)
        {
            if (!ShowcaseHasToken()) return;
            if (DspVisitorKit.IsAlreadyQueued(manager, RevTraderClientId, RevTraderClientId)) return;
            if (!RNG.Roll(RevTraderShowcaseChance)) return;
            StoreClient c = StoreClientListDict.CreateStoreClient(RevTraderClientId);
            if (c == null) return;
            manager.AddClient(c);
            DspLog.Info("star rev trader attracted by token at day " + day);
        }

        // ================================================================ 四幕剧情

        /// <summary>已完成幕数（0..4）。</summary>
        internal static int ActDone { get { return DspState.GetValue(StateKey, KeyAct, 0); } }

        private static bool TryQueueStory(StoreClientManager manager, int day)
        {
            int done = ActDone;
            if (done >= 4) return false;
            if (DspState.Has(StateKey, FlagReported)) return false;

            int lastDay = DspState.GetValue(StateKey, KeyActDay, -9999);
            if (done > 0 && day < lastDay + StoryGapDays) return false;

            string id = StoryClientIdFor(done + 1);
            if (id == null) return false;

            StoreClient c;
            try { c = StoreClientListDict.CreateStoreClient(id); }
            catch (Exception e) { DspLog.Error("star story factory threw: " + id, e); return false; }
            if (c == null)
            {
                DspLog.Warn("star story factory returned null: " + id);
                return false;
            }

            int capturedAct = done + 1;
            int capturedDay = day;
            bool[] committed = { false };
            Action commit = () =>
            {
                if (committed[0]) return;
                committed[0] = true;
                if (ActDone != capturedAct - 1) return;
                DspState.SetValue(StateKey, KeyAct, capturedAct);
                DspState.SetValue(StateKey, KeyActDay, capturedDay);
                // 第四幕兜底：玩家在读到最后那句之前就打发她走，信物也不能漏发
                if (capturedAct == 4 && !ToldOrReported()) GrantToken();
                DspLog.Info("star story act " + capturedAct + " done at day " + capturedDay);
            };
            c.OnDismiss = (Action)Delegate.Combine(c.OnDismiss, commit);

            manager.AddClient(c);
            DspState.SetValue(StateKey, KeyLastVisitDay, day);
            DspLog.Info("star story act " + capturedAct + " queued at day " + capturedDay);
            return true;
        }

        private static string StoryClientIdFor(int act)
        {
            switch (act)
            {
                case 1: return IdStory1;
                case 2: return IdStory2;
                case 3: return IdStory3;
                case 4: return IdStory4;
                default: return null;
            }
        }

        internal static StoreClient CreateStory(string clientId)
        {
            EnsureSprites();
            StoreClient c = NewClient(clientId);
            c.clientIntent = StoreClient.ClientIntent.BUY;
            c.SetBudget(BuyBudgetBase + RNG.GetRandomInt(0, BuyBudgetRandom)
                        + DspHost.Day(1) * BuyBudgetPerDay);
            c.IsPersonalConsumption = false;
            ApplyBuyerDemand(c);
            c.unholsterDialogue = () => new Dialogue().SetText(DisplayName, Pick(ThreatLines));

            Dialogue tail;
            if (clientId == IdStory1)
            {
                tail = DspVisitorKit.AppendIntroLines(c, DisplayName, Act1Lines);
            }
            else if (clientId == IdStory2)
            {
                tail = DspVisitorKit.AppendIntroLines(c, DisplayName, Act2Lines);
            }
            else if (clientId == IdStory3)
            {
                tail = DspVisitorKit.AppendIntroLines(c, DisplayName,
                    DspState.Has(StateKey, FlagToldOdin) ? Act3ToldLines : Act3LiedLines);
            }
            else
            {
                tail = AppendAll(c, Act4Lines);
                // 只在"没把她供出去"时发信物（需求表：如果没告知奥丁或举报）
                if (!ToldOrReported())
                {
                    tail = AppendAll(tail, Act4RewardLines);
                    tail = AppendAll(tail, Act4RewardHintLines);
                    tail.endAction = (Action)Delegate.Combine(tail.endAction, (Action)GrantToken);
                }
                tail = AppendAll(tail, Act4FarewellLines);
            }

            c.AddBasicCheck();
            c.AddBasicDialog();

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

            // 第二幕：成交后补一句"别告诉奥丁我来过"（挂整条链的头节点）
            if (clientId == IdStory2)
            {
                Dialogue extraHead = new Dialogue().SetText(DisplayName, Act2DealExtraLines[0]);
                extraHead.NextDialogue().SetText(DisplayName, Act2DealExtraLines[1]);
                c.acceptDealDialogue = extraHead;
            }

            c.onReportAction = () =>
            {
                try
                {
                    DspState.Set(StateKey, FlagReported);
                    DspLog.Info("star reported to security: story line frozen at act " + ActDone);
                }
                catch (Exception e) { DspLog.Error("star report hook failed", e); }
            };

            FinishClient(c);
            return c;
        }

        private static bool ToldOrReported()
        {
            return DspState.Has(StateKey, FlagToldOdin) || DspState.Has(StateKey, FlagReported);
        }

        // ================================================================ 革命军信物

        private static void GrantToken()
        {
            try
            {
                if (DspState.Has(StateKey, FlagTokenGiven)) return;
                GameItem token = DspHost.TrySpawnItem(IdRevToken);
                if (token == null)
                {
                    DspLog.Warn("star rev token item missing, grant skipped");
                    return;
                }
                DspStock.Place(token, "star rev token", owned: true);
                DspState.Set(StateKey, FlagTokenGiven);
                DspLog.Info("star rev token granted");
            }
            catch (Exception e) { DspLog.Error("star grant token failed", e); }
        }

        /// <summary>玩家身上（含仓库/柜台）有没有那枚信物。</summary>
        internal static bool PlayerHasToken()
        {
            try
            {
                PlayerStore store = DspHost.Store;
                if (store == null) return false;
                List<GameItem> items = store.FindAllItem(true);
                if (items == null) return false;
                for (int i = 0; i < items.Count; i++)
                {
                    GameItem it = items[i];
                    if (it != null && it.identifier == IdRevToken) return true;
                }
                return false;
            }
            catch (Exception e)
            {
                DspLog.Error("star PlayerHasToken failed", e);
                return false;
            }
        }

        /// <summary>展示柜里有没有摆着那枚信物（决定是否会吸来革命军军需官）。</summary>
        internal static bool ShowcaseHasToken()
        {
            try
            {
                if (EmporiumEntry.Instance == null || EmporiumEntry.Instance.showcaseElement == null) return false;
                List<GameItem> items = EmporiumEntry.Instance.showcaseElement.childItems;
                if (items == null) return false;
                for (int i = 0; i < items.Count; i++)
                {
                    GameItem it = items[i];
                    if (it != null && it.identifier == IdRevToken) return true;
                }
                return false;
            }
            catch (Exception e)
            {
                DspLog.Error("star ShowcaseHasToken failed", e);
                return false;
            }
        }

        // ================================================================ 革命军信物（自定义物品）

        private static bool _itemHooked;
        private static ModItemDirectory _liveDir;
        private static readonly byte[] Shape1x1 = { 1 };

        internal static void RegisterItems()
        {
            try
            {
                if (!_itemHooked)
                {
                    ModHook.OnModItemDirectoryInit += OnItemDirectoryInit;
                    _itemHooked = true;
                }
                RegisterIntoLiveDirectory();
            }
            catch (Exception e) { DspLog.Error("star items register failed", e); }
        }

        internal static void UnregisterItems()
        {
            try
            {
                if (_itemHooked)
                {
                    ModHook.OnModItemDirectoryInit -= OnItemDirectoryInit;
                    _itemHooked = false;
                }
            }
            catch (Exception e) { DspLog.Error("star items unregister failed", e); }
        }

        internal static void EnsureRegisteredInLiveDirectory()
        {
            RegisterIntoLiveDirectory();
        }

        private static void OnItemDirectoryInit(ModItemDirectory dir)
        {
            if (dir == null) return;
            _liveDir = dir;
            RegisterEntries(dir);
        }

        private static void RegisterIntoLiveDirectory()
        {
            ModItemDirectory dir = _liveDir != null ? _liveDir : UnityEngine.Object.FindObjectOfType<ModItemDirectory>();
            if (dir != null) _liveDir = dir;
            if (dir != null && dir.factoryDictionary != null) RegisterEntries(dir);
        }

        private static void RegisterEntries(ModItemDirectory dir)
        {
            dir.Remove(IdRevToken);
            dir.Add(IdRevToken, CreateRevToken);
            DspLog.Info("star items registered (1): " + IdRevToken);
        }

        private static GameItem CreateRevToken()
        {
            GameItem item = ItemDirectory.CreateEmptyItem();
            DspExclusiveItems.ApplyModSprite(item, IdRevToken, Shape1x1, 1);
            item.name = "革命军的信物";
            item.shortDescription = "斯塔临走前塞给你的一枚压铸凭记，背面刻着一段已经在站内流通了三个世代的编号。"
                + "摆进橱窗，认得它的人会主动上门出货；与革命军做买卖时，双方都愿意多让一步。";
            item.flavorText = "“拿着这个。以后对革命军有贡献的店，我们不会忘。”";
            item.SetGameItemType("LUXURY_ITEM");
            item.EnableTag(TagRevToken);
            AudioHelper.InitPlasticCard(item);
            item.unitValue = RevTokenValue;
            return item;
        }

        // ================================================================ 内部工具

        private static StoreClient NewClient(string id)
        {
            StoreClient c = new StoreClient();
            c.identifier = id;
            c.displayName = DisplayName;
            c.spriteName = SpriteNeutral;
            // 需求表：阵营 = 下层区
            c.clientFaction = StoreClient.FACTION_LOWER;
            try { StoreClientFactionSetup.InitLowerLevelCitizen(c); }
            catch (Exception e) { DspLog.Error("star InitLowerLevelCitizen failed", e); }
            return c;
        }

        private static void FinishClient(StoreClient c)
        {
            c.CompleteClientCreation();
            DspExpressions.AttachClient(c);
        }

        /// <summary>按顺序把若干句挂到对话链尾部，返回最后一句。</summary>
        private static Dialogue AppendAll(StoreClient c, string[] lines)
        {
            return DspVisitorKit.AppendIntroLines(c, DisplayName, lines);
        }

        private static Dialogue AppendAll(Dialogue last, string[] lines)
        {
            if (last == null) return null;
            Dialogue cur = last;
            for (int i = 0; i < lines.Length; i++)
                cur = cur.NextDialogue().SetText(DisplayName, lines[i]);
            return cur;
        }

        private static string Pick(string[] lines) => DspVisitorKit.Pick(lines);
        private static string[] Pick(string[][] sets) => DspVisitorKit.PickSet(sets);
    }

    /// <summary>
    /// 奥丁专线（原版 wanted4 · RevMerchant）前置问话：
    /// 斯塔第二幕做完之后、第三幕之前，玩家打给奥丁会先被问一句
    /// 「有没有和一个叫斯塔的下层区居民做过生意」，承认/隐瞒决定第三幕走哪套台词。
    ///
    /// 实现：Postfix 换掉整条对话链的头 —— 我们的两句话接两个选项，
    /// 隐瞒分支接回原版对话（继续聊货），承认分支说完就挂断。
    /// 原版那条链（odin_regular1 + 下单/拒绝）一个字节都没有改写。
    /// </summary>
    [HarmonyPriority(Priority.Normal)]
    [HarmonyAfter("mod.deepspace_arcade")]
    [HarmonyPatch(typeof(PhoneDialogList), "RevMerchantPhoneDialog", new Type[] { })]
    internal static class DspStarOdinPhonePatch
    {
        private static void Postfix(ref Dialogue __result)
        {
            try
            {
                if (__result == null) return;
                if (Star.ActDone != 2) return;
                if (DspState.Has(StarDef.StateKey, Star.FlagOdinAsked)) return;

                Dialogue original = __result;              // 原版"要不要下单"那条链
                string odin = LocHelper.GetLocalizedName("name_odin");

                Dialogue yes = new Dialogue().SetText(odin, "如果她再来，不要和她做生意。")
                    .NextDialogue().SetText(odin, "但也不要呼叫治安部。这是我们内部的事，就这样。")
                    .SetEndAction(() =>
                    {
                        DspState.Set(StarDef.StateKey, Star.FlagToldOdin);
                        DspState.Set(StarDef.StateKey, Star.FlagOdinAsked);
                        if (PhoneUIManager.Instance != null) PhoneUIManager.Instance.OnPhoneDialogEnd();
                    });

                Dialogue noTail = new Dialogue().SetText(odin, "是吗？她竟然没有跟着我一起来你这。")
                    .NextDialogue().SetText(odin, "那就无所谓了，还是继续聊货的事儿吧。");
                // 隐瞒分支说完这两句就接回原版对话链，玩家可以接着正常下单
                noTail.SetNextDialogue(original).SetEndAction(() =>
                {
                    DspState.Set(StarDef.StateKey, Star.FlagLiedOdin);
                    DspState.Set(StarDef.StateKey, Star.FlagOdinAsked);
                });
                Dialogue no = noTail;

                Dialogue head = new Dialogue()
                    .SetText(odin, "先别谈货的事儿。")
                    .NextDialogue().SetText(odin, "你有没有和一个叫斯塔的下层区居民做过生意。");
                head.AddChoice(DirectoryMaster.Item("$"), "承认", "", yes, () => { });
                head.AddChoice(DirectoryMaster.Item("$"), "隐瞒", "", no, () => { });
                __result = head;
                DspLog.Info("star: odin phone head injected (act2 done)");
            }
            catch (Exception e) { DspLog.Error("star odin phone patch failed", e); }
        }
    }

    /// <summary>
    /// 「革命军的信物」价格加成：玩家与革命军（FACTION_REVOLUTION）做买卖时多拿 25%。
    /// 挂原版现成的 GetTradeRepMultiplier —— 它是成交价与讲价界面的统一入口，
    /// 不需要去 patch 物品 getter（经验库：能走原版数据表达的，绝不 patch getter）。
    /// </summary>
    [HarmonyPriority(Priority.Low)]
    [HarmonyAfter("mod.deepspace_arcade")]
    [HarmonyPatch(typeof(StoreClient), "GetTradeRepMultiplier", new Type[] { typeof(bool) })]
    internal static class DspStarRevTokenTradePatch
    {
        private static void Postfix(StoreClient __instance, bool isPlayerSold, ref double __result)
        {
            try
            {
                if (__instance == null) return;
                if (__instance.clientFaction != "FACTION_REVOLUTION") return;
                if (!Star.PlayerHasToken()) return;
                __result *= isPlayerSold ? Star.RevTokenTradeMultiplier : (2.0 - Star.RevTokenTradeMultiplier);
            }
            catch (Exception e) { DspLog.Error("star rev token trade multiplier failed", e); }
        }
    }
}
