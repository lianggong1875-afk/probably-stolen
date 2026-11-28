using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpacePawn
{
    /// <summary>
    /// 伞萝萝 · 上层区的神秘穿越少女（随机上门的散客，不走剧情线）。
    ///
    /// 两种形态，随机挑一种上门：
    ///   · 买家（BUY）：买点心 / 种子 / 饮料，预算中等，**拒收违禁品**。
    ///   · 卖家（SELL）：把背包里用不上的东西整堆处理掉 —— 奢侈品 / 药品 / 化学品 / 材料 / 工具，
    ///     带 33% 批发折扣。
    ///
    /// 出场规则（已按需求表确认）：
    ///   · 随机上门、一天最多一次、第 2 天起出现
    ///   · **不需要枪证**，也**不受芙蕾雅的剧情日影响**（两条线互不相干）
    ///
    /// 表情差分：注册一套 DspExpressionSet（默认/高兴/失落/害怕 + 空手离开与被枪指着的台词）。
    ///
    /// 台词来自用户填写的《角色需求表》：卖方 2 组、买方 2 组、通用 1 组（买卖都能抽到），
    /// 风格是"玩家穿越进游戏"的元气少女（OwO / QAQ / 窝 / 辣 / 惹），不要按写实口吻去润色。
    /// </summary>
    internal static class Shuangluoluo
    {
        internal const string BuyClientId = "shuangluoluo_buy";
        internal const string SellClientId = "shuangluoluo_sell";
        internal const string DisplayName = ShuangluoluoDef.DisplayName;

        /// <summary>身份一句话（Mod 描述与日志用）。</summary>
        internal const string IdentityLine = "上层区的神秘穿越少女";

        // ---- 立绘（4 张差分；贴图文件名与 key 同名）----
        internal const string SpriteNeutral = "shuangluoluo_portrait";
        internal const string SpriteHappy = "shuangluoluo_happy";
        internal const string SpriteSad = "shuangluoluo_sad";
        internal const string SpriteAfraid = "shuangluoluo_afraid";

        // ---- 出场与交易参数 ----
        internal const int MinAttractiveness = ShuangluoluoDef.MinAttractiveness;
        internal const int HighAttractivenessForRare = 450;
        /// <summary>买家预算：需求表填「中」—— 比防务买手低一档，但比普通路人高。</summary>
        internal const int BuyBudgetBase = 430;
        internal const int BuyBudgetRandom = 200;
        internal const int BuyBudgetPerDay = 2;
        /// <summary>卖家形态的批发折扣（33%）。</summary>
        internal const int SellWholesaleDiscount = 33;
        /// <summary>卖家形态一次带几件（中前期买得起，兼顾清仓感）。</summary>
        internal const int SellItemMin = 5;
        internal const int SellItemMax = 7;

        private const string StateKey = ShuangluoluoDef.StateKey;
        internal const int ShowcaseAttractChance = 35;

        private static readonly string[] FirstMeetIntro =
        {
            "老板你好呀！窝刚听说下层区开了家口碑不错的当铺，特地下来看看！OwO",
            "正好背包格子都快塞爆辣，这次先背了一批材料、药品，还有几只贴着窝猫咪封签的合规清仓箱过来清清仓，给你打六七折哦！",
            "箱子全都过完民用安检啦，不是违禁品，刷万能卡或者对应钥匙卡就能开！这是窝的随身联络卡，私人号码是 7721。平时每周窝会抽一天来淘点心和饮料，想再约窝背货清仓，直接打 7721 约第二天就好啦（攒满一周就能约一次）！OvO",
        };

        // ================================================================ 台词
        // 卖方开场 · 电话预约上门（3 组，熟客口吻 + 提及清仓箱与星猫万能卡）
        private static readonly string[][] PhoneBookedSellIntroSets =
        {
            new[]
            {
                "老板老板，按你昨天在 7721 约好的，窝一早就背着满满一大包货下来辣！OwO",
                "除了材料、药品和上层小件杂货，还顺手塞了几只星猫封标的合规清仓箱，全都是挑干净过安检的靠谱货哦！",
                "六七折老规矩，快帮窝挑挑看要留哪些叭！OvO",
            },
            new[]
            {
                "咚咚咚——预约清仓准时送达！这一趟可真是重死窝惹 >_<",
                "里面装的星猫封标清仓箱都能用对应钥匙卡或者窝的星猫频段万能卡刷开，开出来都是上层清出来的硬货！",
                "老板你眼光这么好，肯定不会坑萌萌的窝的对叭——QvQ",
            },
            new[]
            {
                "老板好呀！窝把这一周在上层区收罗的闲置和清仓箱全打包带过来了！=v=",
                "违禁的玩意窝早就提前挑出去了，摆你店里完全不怕治安部抽查哦！",
                "快看看柜台上这批货，喜欢哪件直接拿走就行，窝也好赶紧给背包腾格子辣！",
            },
        };

        // 卖方开场 · 常规熟客清仓（2 组）
        private static readonly string[][] SellIntroSets =
        {
            new[]
            {
                "老板你好呀！窝刚在外面又攒了一堆材料、药品和稀奇古怪的奢侈品，背包格子都快塞爆辣！OwO",
                "这些东西留着太占负重，正好顺路背到你店里来清一清。",
                "快帮我估个价叭，看在窝辛苦跑图的份上，价格可别压太狠鸭 QAQ",
            },
            new[]
            {
                "老板在吗——！窝今天搜刮出好多好东西。真是重死窝惹 >_<",
                "我平时根本用不到这些东西，放仓库里看着又好占格子，干脆全都拿来换点零花钱好啦！",
                "应该都挺值钱的吧？老板你眼光这么好，肯定不会坑萌萌的窝的对叭——QvQ",
            },
        };

        // 买方开场 · 展示柜吸引专用（2 组）
        private static readonly string[][] ShowcaseBuyIntroSets =
        {
            new[]
            {
                "哇——老板！窝刚从外面路过，隔着玻璃一眼就看见你展示柜里摆着好东西啦！OwO",
                "甜滋滋的小点心和饮料摆在橱窗里实在太犯规惹，窝根本挪不动脚嘛！",
                "快从展柜里拿出来给窝看看，价格公道窝今天全都要！OvO",
            },
            new[]
            {
                "老板老板！展示柜里那件点心饮料是今天新上的吗？路过的时候馋得窝直咽口水！=v=",
                "正好刚从上层区溜达下来，快拿上台给窝挑挑看叭，顺便有稀奇种子也一起摆出来！",
            },
        };

        // 买方开场 · 常规周常（2 组）
        private static readonly string[][] BuyIntroSets =
        {
            new[]
            {
                "呼——刚才对着假人练了整整一下午的连招手法，感觉体力条都要见底啦！QAQ",
                "老板，快把你店里最好吃的点心和饮料拿出来，我要赶紧吃点料理回回蓝！=v=",
                "要是还有什么稀奇的种子也一起看看，说不定种出来能搓出高级 Buff 呢，嘿嘿 OvO",
            },
            new[]
            {
                "老板老板，今天的商店货架刷新了没有呀？OwO",
                "窝刚从上层区溜达下来，突然好想喝点甜滋滋的饮料配小点心，要是能顺便淘到几包种子带回去种就更完美惹！",
                "不过先说好哦，太离谱的溢价窝的小钱包可是会痛哭流涕的，给个公道价叭 QAQ",
            },
        };

        // 通用开场（1 组）：老熟客买/卖都能抽到
        private static readonly string[][] CommonIntroSets =
        {
            new[]
            {
                "哇，绕了好大一圈，总算又溜达到老板这家藏在角落里的宝藏商店辣！",
                "话说老板，泥头上怎么一直没有感叹号呀？难道要先多交易几次，才会触发隐藏分支吗？OwO",
                "不管了，今天不管是买点补给还是清清背包，都拜托老板多多关照啦！QvQ",
            },
        };

        // 买家/卖家分化成交与离开台词
        private static readonly string[] BuyDealLines =
        {
            "好耶——！买到好吃的辣！老板泥人真好，比其他那些黑心商店大方多辣！OvO",
            "收进背包！这下回去又有甜饮料和小点心垫肚子啦！OwO",
            "成交成交！老板这儿的补给果然最合窝胃口惹 =v=",
        };
        private static readonly string[] SellDealLines =
        {
            "好耶——！交易达成！背包瞬间轻了好多，老板真爽快！OvO",
            "信用点到账辣！清仓箱拆出好货记得下次还打 7721 叫窝哦 OwO",
            "成交！省得窝再把这些重家伙扛回上层区啦！=v=",
        };
        private static readonly string[] BuyDealLeaveLines =
        {
            "那窝先回上层区享用点心和饮料咯，下周再下来找老板玩！OwO",
            "心满意足！下次进到稀奇种子或者甜饮记得摆展示柜里叫窝呀 OvO",
        };
        private static readonly string[] SellDealLeaveLines =
        {
            "背包清爽多啦！等窝再攒满一周清仓箱和杂货，老板打 7721 窝就再背下来！OwO",
            "那窝先回上层区继续扫货咯，箱子开出好东西别忘了请窝喝饮料呀 OvO",
        };
        private static readonly string[] BuyEmptyLeaveLines =
        {
            "诶——今天店里没有合口味的点心和饮料吗？好叭~那窝下周再来逛好惹 QAQ",
            "呜呜，空着肚子回去咯……老板记得多囤点甜饮和种子呀 QvQ",
        };
        private static readonly string[] SellEmptyLeaveLines =
        {
            "诶——这一大包货老板一件都没看上吗？那窝只好原封不动扛回去辣 QAQ",
            "好叭好叭，这批货窝先收起来，等老板资金宽裕了再打 7721 约窝哦 QvQ",
        };

        // 固定 NPC 交互槽位台词（拔枪/拒收/放对货/违禁品/重复询问/放大镜/盘问/报警）
        private static readonly string[] ThreatLines =
        {
            "呜哇哇哇？！等等、等一下老板，有话好好说别开红名呀！这游戏的痛觉反馈超级真实的，挨一枪会痛死窝的 QAQ！！",
            "呀啊——！快把霰弹枪放下啦！窝只是来逛当铺的乖宝宝，怎么突然进入战斗状态了 QAQ！",
            "别、别开火！老板你打跑了窝，以后谁给你六七折背星猫清仓箱过来鸭 QvQ！！",
        };
        private static readonly string[] BuyRejectLines =
        {
            "唔……窝拿这些东西没什么用鸭！给我换点正常的点心、饮料或者种子就好啦 >_<",
            "这个不能吃也不能种呀老板，窝今天只想淘点心、甜饮料或者稀奇种子呢 QvQ",
            "摇摇头——这件不是窝要找的补给，换点零食饮料或者种子上台叭！",
        };
        private static readonly string[] BuyContrabandLines =
        {
            "哎呀，这个味道好奇怪，上面还带着管制封条，窝可不要违规的东西啦！",
            "呜哇，这件是治安部盯着查的违禁品吧？快收起来，窝只买安检过关的正规点心和饮料！",
        };
        private static readonly string[] BuyRightItemLines =
        {
            "哇！就是这个就是这个！看起来好诱人呀，老板快开个公道价叭！OwO",
            "眼睛亮起来了！这个正好是窝想要的点心饮料，快聊聊价格 OvO",
        };
        private static readonly string[] BuyRepeatLines =
        {
            "窝今天主要是来买点心、饮料和种子的哦！记得别拿违禁品混进来就好啦 OwO",
            "有好吃的点心、甜饮料或者能种出来的种子都可以放柜台上，窝钱包准备好了！",
        };
        private static readonly string[] SellRepeatLines =
        {
            "柜台上这批清仓货和星猫清仓箱全按六七折算哦，箱子过完安检都是合规货，看中直接拿就行！",
            "要是缺开箱钥匙卡，窝带的那张星猫频段万能卡可以反复刷开各种封锁箱，超省心的 OvO",
        };
        private static readonly string[] GlasseLines =
        {
            "呜哇，老板你拿放大镜凑这么近干嘛呀！窝的猫耳是真的，不是贴上去的道具啦 >_<",
            "别、别拿镜片对着窝照啦，我脸上又没有出厂编号和磨损划痕 QvQ！",
        };
        private static readonly string[] InterogationLines =
        {
            "诶？问窝是从哪来的？就是从上层区坐货梯一路溜达下来的呀，顺便帮熟人清点仓库余货，手续全都合规的！OwO",
            "窝真的只是普通的上层区清仓常客啦，你要是不信可以查窝箱子的民用安检封签嘛！",
        };
        private static readonly string[] ArrestLines =
        {
            "诶诶诶？！治安官怎么把窝围住了？！老板你是不是按错报警键了，窝带的箱子明明全过安检了 QAQ！！",
            "呜哇误会呀！窝什么违禁品都没带，老板快帮窝解释一下啦 QAQ！",
        };

        // ================================================================ 卖家物品池
        // 需求表：卖「奢侈品 / 药品 / 化学品 / 材料 / 工具」，全部用原版既有物品，不新增资源。
        //
        // 分层原则（按"上层区少女清背包"这个设定）：
        //   奢侈品是主角 —— 她开场就说"攒了一堆稀奇古怪的奢侈品"，这类货在她池子里占一半，
        //   玩家低价收进来倒手卖给上层区客人能赚；
        //   药品 / 化学品 / 材料 / 工具各占一档，既对得上她的台词，也保留一点"搜刮杂货"的随机感。
        private static readonly string[] CommonLuxuryPool =
        {
            "skincare_cream", "pheromone_perfume", "neuroactive_perfume",
        };
        // 稀有大件：原版基础价值 1000，一瓶抵别人好几件，偶尔冒出来让玩家有"捡到漏"的感觉。
        private static readonly string[] RareLuxuryPool =
        {
            "self_refilling_neuroactive_perfume",
        };
        private static readonly string[] MedicalPool =
        {
            "blue_blood_bag", "blood_bag", "common_medical", "salve", "topical_bandage_item",
        };
        private static readonly string[] ChemicalPool =
        {
            "common_chemical", "advanced_flux_agent", "turbo_booster_adv",
        };
        private static readonly string[] MaterialPool =
        {
            "scrap_metal", "metal_ingot", "common_electronic", "printer_plastic", "kotton_fabric",
        };
        private static readonly string[] ToolPool =
        {
            "wire_cutter", "screwdriver", "metal_scanner", "water_test_strip",
        };

        // 常规池：中前期买得起的材料/药品/化学品/工具 + 适量常见护肤品/香水（不再每次刷出上千块的高价奢侈品）
        private static readonly string[][] RegularSellPools =
        {
            CommonLuxuryPool,
            MedicalPool, MedicalPool,
            ChemicalPool,
            MaterialPool, MaterialPool,
            ToolPool,
        };

        // ================================================================ 注册

        internal static void Register()
        {
            try
            {
                DspCharacters.RegisterProfile(new DspCharacterProfile
                {
                    Id = ShuangluoluoDef.Id,
                    DisplayName = DisplayName,
                    ShortName = ShuangluoluoDef.ShortName,
                    StateKey = StateKey,
                    PhoneNumber = ShuangluoluoDef.PhoneNumber,
                    ClientIds = new[] { BuyClientId, SellClientId },
                    PortraitTextures = DspCharacters.SameNamePortraits(SpriteNeutral, SpriteHappy, SpriteSad, SpriteAfraid),
                    RandomVisitDispatcher = (mgr, day) => TryWeeklyVisit(mgr as StoreClientManager, day),
                });
                // 买家与卖家拆成两套 DspExpressionSet，成交/空手离场台词按当前身份精确切换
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
                DspLog.Info("shuangluoluo registered (" + IdentityLine + "): buy=" + BuyClientId
                    + " sell=" + SellClientId + " minAtt=" + MinAttractiveness + " phone=" + ShuangluoluoDef.PhoneNumber);
            }
            catch (Exception e) { DspLog.Error("shuangluoluo register failed", e); }
        }

        /// <summary>
        /// 幂等注册 4 张差分立绘。
        /// 为什么每次建客户都要再调：Init 阶段 SpriteDict 还没就绪；而游戏中途重建 SpriteDict
        /// （结束一天 / 载入存档）后我们的 key 会丢，必须每次创建客户时按实际存在性补回。
        /// </summary>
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
            catch (Exception e) { DspLog.Error("shuangluoluo InitUpperLevelCitizen failed", e); }

            c.clientIntent = StoreClient.ClientIntent.BUY;
            c.SetBudget(BuyBudgetBase + RNG.GetRandomInt(0, BuyBudgetRandom)
                        + DspHost.Day(1) * BuyBudgetPerDay);
            // 需求表：拒收违禁品
            c.noAcceptingContraband = true;

            // 需求表：点心 / 种子 / 饮料（原版把"饮料"拼成 BREVAGE，照抄）
            c.clientBuyingTagList.Add("TREAT");
            c.clientBuyingTagList.Add("SEED");
            c.clientBuyingTagList.Add("BREVAGE");

            // 原版「玩家拔枪」会优先念客户的 unholsterDialogue，挂上它才能保证是我们的台词
            c.unholsterDialogue = () => new Dialogue().SetText(DisplayName, DspVisitorKit.Pick(ThreatLines));

            string showcaseHit;
            bool hasShowcaseHit = TryFindShowcaseAttractionItem(out showcaseHit);
            if (hasShowcaseHit && RNG.Roll(55))
            {
                DspVisitorKit.AppendIntroLines(c, DisplayName, DspVisitorKit.PickSet(ShowcaseBuyIntroSets));
            }
            else
            {
                SayIntro(c, BuyIntroSets);
            }
            c.AddBasicCheck();
            c.AddBasicDialog();

            // 注意顺序：AddBasicDialog 会把 acceptDeal/allDone 覆盖成原版路人台词，必须放在它之后。
            // allDoneDialogue 必须自己补"说完就离开"：AddBasicDialog 原来那个带 EndAction，
            // 这里新建对象会把它连 EndAction 一起换掉，客户说完最后一句就会赖在柜台前不走。
            c.acceptDealDialogue = new Dialogue().SetText(DisplayName, DspVisitorKit.Pick(BuyDealLines));
            c.allDoneDialogue = new Dialogue()
                .SetText(DisplayName, DspVisitorKit.Pick(BuyEmptyLeaveLines))
                .SetEndAction(() => DspHost.DismissCurrentClient(callNextWhenPossible: false));
            c.allDoneDialogue.endActionDelay = DspHost.LingerSeconds;

            DspVisitorKit.ApplyFixedNpcSlots(
                c, DisplayName,
                repeatLine: DspVisitorKit.Pick(BuyRepeatLines),
                glasseLine: DspVisitorKit.Pick(GlasseLines),
                interogationLine: DspVisitorKit.Pick(InterogationLines),
                arrestLine: DspVisitorKit.Pick(ArrestLines),
                wrongItemLine: DspVisitorKit.Pick(BuyRejectLines),
                rightItemLine: DspVisitorKit.Pick(BuyRightItemLines));

            // 放货反馈：违禁品 / 不对口货 / 合口味好货均给对应角色台词
            c.onItemAddedToWeighted = (GameItem targetItem) =>
            {
                try
                {
                    if (targetItem == null || DialogUIManager.Instance == null) return;
                    if (ContrabandHelper.IsContraband(targetItem))
                    {
                        DialogUIManager.Instance.StartDialogue(
                            new Dialogue().SetText(DisplayName, DspVisitorKit.Pick(BuyContrabandLines)), forcedStart: true);
                        return;
                    }
                    bool wanted = targetItem.IsTag("TREAT") || targetItem.IsTag("SEED") || targetItem.IsTag("BREVAGE")
                                  || targetItem.IsGameItemType("TREAT") || targetItem.IsGameItemType("SEED")
                                  || targetItem.IsGameItemType("BREVAGE");
                    if (wanted)
                    {
                        DialogUIManager.Instance.StartDialogue(
                            new Dialogue().SetText(DisplayName, DspVisitorKit.Pick(BuyRightItemLines)), forcedStart: false);
                        return;
                    }
                    DialogUIManager.Instance.StartDialogue(
                        new Dialogue().SetText(DisplayName, DspVisitorKit.Pick(BuyRejectLines)), forcedStart: true);
                }
                catch (Exception e) { DspLog.Error("shuangluoluo reject line failed", e); }
            };

            c.CompleteClientCreation();
            DspExpressions.AttachClient(c);
            return c;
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
            catch (Exception e) { DspLog.Error("shuangluoluo InitUpperLevelCitizen failed", e); }

            c.clientIntent = StoreClient.ClientIntent.SELL;
            // 33% 批发折扣：她只想把背包清一清
            c.SetWholesale(-SellWholesaleDiscount);

            c.unholsterDialogue = () => new Dialogue().SetText(DisplayName, DspVisitorKit.Pick(ThreatLines));

            bool firstMeet = !DspState.Has(StateKey, DspVisitorKit.FlagMet);
            bool phoneBooked = !firstMeet && DspVisitorPhones.IsPhoneBookedSellPending(StateKey);
            Dialogue last = firstMeet
                ? DspVisitorKit.AppendIntroLines(c, DisplayName, FirstMeetIntro)
                : (phoneBooked
                    ? DspVisitorKit.AppendIntroLines(c, DisplayName, DspVisitorKit.PickSet(PhoneBookedSellIntroSets))
                    : SayIntro(c, SellIntroSets));

            DspVisitorKit.BindStockOnce(c, last, StockSellerItems);
            if (firstMeet)
            {
                DspVisitorKit.BindFirstMeetCardOnce(
                    c, last, StateKey, DspBooks.ShuangluoluoCard,
                    "伞萝萝的名片", DisplayName,
                    "伞萝萝 // 私人通讯号：7721\n平时每周抽一天上门淘点心、饮料和种子。\n想约我第二天带货清仓请直拨 7721（一周一次）。",
                    () => DspVisitorPhones.UnlockFor(ShuangluoluoDef.PhoneNumber),
                    "shuangluoluo");
            }
            DspVisitorKit.ApplyFixedNpcSlots(
                c, DisplayName,
                repeatLine: DspVisitorKit.Pick(SellRepeatLines),
                glasseLine: DspVisitorKit.Pick(GlasseLines),
                interogationLine: DspVisitorKit.Pick(InterogationLines),
                arrestLine: DspVisitorKit.Pick(ArrestLines));
            DspVisitorKit.FinalizeVisitor(c, DisplayName, DspVisitorKit.Pick(SellDealLines), DspVisitorKit.Pick(SellEmptyLeaveLines));
            return c;
        }

        private static void StockSellerItems()
        {
            DspVisitorPhones.MarkBookedSellArrived(StateKey);
            // 按需求：约 30% 货物替换为伞萝萝特色非违禁清仓箱（高价值好货概率更高），
            // 同时贩售她自己的「星猫频段万能卡」（可反复开启原版箱与清仓箱）。
            int total = UnityEngine.Random.Range(SellItemMin, SellItemMax + 1);
            int crateCount = Math.Max(1, (int)Math.Round(total * 0.30));
            int regularCount = Math.Max(1, total - crateCount);

            DspVisitorKit.StockFromPools("shuangluoluo junk", RegularSellPools, regularCount, regularCount);

            try
            {
                for (int i = 0; i < crateCount; i++)
                {
                    GameItem crate = DspExclusiveItems.SpawnRandomFilledShuangluoluoCrate();
                    if (crate != null) DspStock.Place(crate, "shuangluoluo crate #" + (i + 1), owned: false);
                }

                // 独特万能卡：玩家尚未持有时必带 1 张，已持有时 40% 概率再带 1 张备用/转卖
                PlayerStore store = DspHost.Store;
                bool ownsCard = store != null && store.IsPlayerOwnThisItem(DspExclusiveItems.IdMasterKeycard);
                if (!ownsCard || RNG.Roll(40))
                {
                    DspExclusiveItems.EnsureRegisteredInLiveDirectory();
                    GameItem card = DspHost.TrySpawnItem(DspExclusiveItems.IdMasterKeycard);
                    if (card != null) DspStock.Place(card, "shuangluoluo master_keycard", owned: false);
                }

                // 仅在店铺吸引力达到较高档位（>= 450）时，才小概率追加 1 件高价稀有奢侈品，避免中前期买不起
                if (store != null && store.GetCurrentStoreAttractiveness() >= HighAttractivenessForRare && RNG.Roll(35))
                {
                    GameItem rare = DspHost.TrySpawnItem(RareLuxuryPool[0]);
                    if (rare != null) DspStock.Place(rare, "shuangluoluo rare luxury", owned: false);
                }
            }
            catch (Exception e)
            {
                DspLog.Error("shuangluoluo exclusive stocking failed", e);
            }
        }

        // ================================================================ 展示柜吸引判定

        /// <summary>展示柜中是否存在伞萝萝想买的点心/种子/饮料（且店铺吸引力已达标）。</summary>
        internal static bool TryFindShowcaseAttractionItem(out string itemId)
        {
            itemId = null;
            PlayerStore store = DspHost.Store;
            if (store == null || store.GetCurrentStoreAttractiveness() < MinAttractiveness) return false;
            if (EmporiumEntry.Instance == null || EmporiumEntry.Instance.showcaseElement == null) return false;
            List<GameItem> items = EmporiumEntry.Instance.showcaseElement.childItems;
            if (items == null) return false;
            for (int i = 0; i < items.Count; i++)
            {
                GameItem it = items[i];
                if (it == null || ContrabandHelper.IsContraband(it)) continue;
                bool wanted = it.IsTag("TREAT") || it.IsTag("SEED") || it.IsTag("BREVAGE")
                              || it.IsGameItemType("TREAT") || it.IsGameItemType("SEED")
                              || it.IsGameItemType("BREVAGE");
                if (wanted)
                {
                    itemId = it.identifier;
                    return true;
                }
            }
            return false;
        }

        // ================================================================ 开场白

        private static Dialogue SayIntro(StoreClient c, string[][] ownSets)
        {
            List<string[]> pool = new List<string[]>();
            if (ownSets != null) pool.AddRange(ownSets);
            pool.AddRange(CommonIntroSets);
            return DspVisitorKit.AppendIntroLines(c, DisplayName, DspVisitorKit.PickSet(pool.ToArray()));
        }

        // ================================================================ 独立周日程出场

        internal static bool TryWeeklyVisit(StoreClientManager manager, int day)
        {
            return DspVisitorKit.TryWeeklyVisit(
                manager, day, StateKey, minDay: 2,
                minAttractiveness: MinAttractiveness,
                buyClientId: BuyClientId, sellClientId: SellClientId, logName: "shuangluoluo");
        }
    }
}
