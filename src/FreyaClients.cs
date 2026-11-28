using System;
using System.Collections.Generic;

namespace DeepSpacePawn
{
    /// <summary>
    /// 芙蕾雅的客户蓝图工厂。
    ///
    /// 注册方式：往 StoreClientListDict.storeClientDict 塞 key -> 工厂委托。
    /// 那个字典是 public static，且原版 CreateStoreClient 会调
    /// ModSourceHelper.MarkFromFactory(client, factory) 把客户标记成"来自某个模组的工厂"。
    ///
    /// 本文件只放：
    ///   · 客户注册表
    ///   · B1（初见 · 清退外勤遗留物）—— 门关期她来卖一把改装粗糙的遗留手枪
    ///   · 共用的立绘 / 身份 / 台词装饰
    /// 剧情节拍 B2 之后见 FreyaStory.cs。
    /// </summary>
    internal static class FreyaClients
    {
        internal const string StoryId = "freya_story";
        internal const string DisplayName = FreyaDef.DisplayName;

        /// <summary>
        /// 她本人的蓝图 id 白名单 —— 参数本体在 FreyaCharacter.cs，这里只是转发。
        /// 加新角色时改那边，不要在这里另起一份。
        /// 为什么用白名单而不是看 displayName：工坊外勤派送员与防务采购专员也挂着
        /// "柯涅尔"相关的身份，但他们是另一个角色，不该继承她本人的特殊规则
        /// （比如"她在柜台时霰弹枪不能端起来"只对她成立）。
        /// </summary>
        internal static bool IsSelf(string identifier)
        {
            return DspCharacters.IsSelf(identifier);
        }

        /// <summary>B1 的开场台词（现代科幻企业干练口吻，短句、不解释自己、不报价格）。</summary>
        internal static readonly string[] StoryOpen =
        {
            "第一次来你这店，方便聊两句吗？",
            "手下有个跑外勤的闯了祸，人是我去保出来的，这把枪扣下抵救援费。",
            "导轨和扳机改得太糙了，放我工作室里看着碍眼。",
            "放柜台上了，你看当铺收不收。",
        };

        /// <summary>
        /// 拔枪时的统一回话。所有芙蕾雅本人的蓝图都在 ApplyFreya 里挂上这一句，
        /// 免得玩家一掏枪就听到原版路人 NPC 的随机惨叫台词。
        /// </summary>
        private const string UnholsterLine = "把枪放下。我右眼已经盯死你的死角了，别自找麻烦。";

        private static readonly string[] GlasseLines =
        {
            "不用拿放大镜照我右眼了，标准军用光学义眼，改装件我自己焊的，没贴假标。",
            "镜片收起来，有那功夫不如看看柜台上的枪械膛线和组件公差。",
        };

        private static readonly string[] InterogationLines =
        {
            "柯涅尔枪械工坊，持牌防务改造承包商。每笔出入库都有合规单据，没必要盘问来路。",
            "我只和手里有正规军火许可、手艺稳当的店铺做长期生意，其余的不用多问。",
        };

        private static readonly string[] ArrestLines =
        {
            "报警抓一个持全套工坊牌照的防务工程师？行，等治安部核完编号，这笔误工费我记你账上。",
        };

        /// <summary>
        /// 能装到 handmade_pistol 上的"好配件"，按槽位分组。
        ///
        /// 为什么必须分组：原版 FitGunMod 走 GraphUtils.TryAcceptAllOrDestroy，
        /// 同槽位装第二个会被直接销毁；只有跨槽位才叠加。
        /// 槽位归属照 GunModDirectory 的实际代码，不照名字猜——
        /// match_barrel 用的是 InitGunModSpecial（特殊槽），不是枪口槽。
        /// </summary>
        private static readonly string[][] GoodModPools =
        {
            new[] { "silencer2", "compensator", "silencer" },                       // barrel
            new[] { "rds" },                                                        // rail
            new[] { "laser2", "laser" },                                            // underrail
            new[] { "mag_22_ext", "mag_22_high" },                                  // magazine
            new[] { "match_barrel", "trigger_group", "ammo_display", "grip_gel", "internal_springs_improved" }, // special
        };

        internal static void Register()
        {
            try
            {
                StoreClientListDict.storeClientDict[StoryId] = CreateStory;
                StoreClientListDict.storeClientDict[FreyaPremium.ClientId] = FreyaPremium.Create;
                StoreClientListDict.storeClientDict[FreyaCourier.ClientId] = FreyaCourier.Create;
                StoreClientListDict.storeClientDict[FreyaGunOrder.ClientId] = FreyaGunOrder.Create;
                StoreClientListDict.storeClientDict[FreyaGateIntro.ClientId] = FreyaGateIntro.Create;
                StoreClientListDict.storeClientDict[FreyaWeapons.IdArmsConnoisseur] = FreyaWeapons.CreateArmsConnoisseur;

                // 第二个角色：伞萝萝（上层区大小姐，随机上门的散客；买货 / 卖闲置两种形态）
                StoreClientListDict.storeClientDict[Shuangluoluo.BuyClientId] = Shuangluoluo.CreateBuyer;
                StoreClientListDict.storeClientDict[Shuangluoluo.SellClientId] = Shuangluoluo.CreateSeller;

                // 第三个角色：塞壬（上层区高级水商，只收纯水/优质水与各种饮料）
                StoreClientListDict.storeClientDict[Siren.BuyClientId] = Siren.CreateBuyer;
                StoreClientListDict.storeClientDict[Siren.SellClientId] = Siren.CreateSeller;

                // 第四个角色：斯塔（下层区伪装的外星间谍；每周两拍固定出场 + 四幕剧情）
                StoreClientListDict.storeClientDict[Star.BuyClientId] = Star.CreateBuyer;
                StoreClientListDict.storeClientDict[Star.SellClientId] = Star.CreateSeller;
                StoreClientListDict.storeClientDict[Star.RevTraderClientId] = Star.CreateRevTrader;
                StoreClientListDict.storeClientDict[Star.IdStory1] = () => Star.CreateStory(Star.IdStory1);
                StoreClientListDict.storeClientDict[Star.IdStory2] = () => Star.CreateStory(Star.IdStory2);
                StoreClientListDict.storeClientDict[Star.IdStory3] = () => Star.CreateStory(Star.IdStory3);
                StoreClientListDict.storeClientDict[Star.IdStory4] = () => Star.CreateStory(Star.IdStory4);

                FreyaStory.Register();

                // 展示柜预测 UI 会缓存客户的 displayName；热重载或改名后必须清一次，
                // 否则货架上仍显示旧客户名。
                try { StoreClientListDict.ClearDisplayNameCache(); }
                catch (Exception e) { DspLog.Error("ClearDisplayNameCache failed", e); }

                DspLog.Info("clients registered: " + StoryId + ", " + FreyaPremium.ClientId +
                    ", " + FreyaCourier.ClientId + ", " + FreyaGunOrder.ClientId + ", " + FreyaGateIntro.ClientId +
                    ", " + FreyaWeapons.IdArmsConnoisseur +
                    ", " + FreyaStory.ClientSummary());
            }
            catch (Exception e)
            {
                DspLog.Error("client registration failed", e);
            }
        }

        /// <summary>
        /// 把 blueprint 变成"芙蕾雅"：身份、阵营、立绘、拔枪回话。
        /// 所有她的客户蓝图都要走这一句，否则立绘会退回原版路人。
        /// </summary>
        internal static StoreClient ApplyFreya(StoreClient c, string faction = StoreClient.FACTION_LOWER)
        {
            if (c == null) return null;

            c.displayName = DisplayName;

            // 原版给每个客户都打一个阵营 tag（LOWER_LEVEL_CITIZEN 等），
            // 拿到它 negotiation / 治安判定才和原版客户一致。
            try { StoreClientFactionSetup.InitLowerLevelCitizen(c); }
            catch (Exception e) { DspLog.Error("faction setup failed", e); }
            if (!string.IsNullOrEmpty(faction)) c.clientFaction = faction;

            DspPortrait.Register();
            c.spriteName = DspPortrait.SpriteKey;
            if (!DspPortrait.Has(c.spriteName))
            {
                // 立绘没注册成功时退回原版下层区女性立绘，至少不会白框
                c.spriteName = SpriteDict.GetRandomLowerFemaleSpriteName();
                DspLog.Warn("portrait missing, fell back to: " + c.spriteName);
            }

            c.unholsterDialogue = () => new Dialogue().SetText(DisplayName, UnholsterLine);
            DspVisitorKit.ApplyFixedNpcSlots(
                c, DisplayName,
                glasseLine: DspVisitorKit.Pick(GlasseLines),
                interogationLine: DspVisitorKit.Pick(InterogationLines),
                arrestLine: DspVisitorKit.Pick(ArrestLines));
            return c;
        }

        /// <summary>
        /// 按顺序把几行台词铺成 mainDialogue，返回最后一行（要挂选项/收尾就用它）。
        /// </summary>
        internal static Dialogue SayMain(StoreClient c, params string[] lines)
        {
            Dialogue d = c.mainDialogue;
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) d = d.NextDialogue();
                d.SetText(DisplayName, lines[i]);
            }
            return d;
        }

        /// <summary>同 SayMain，但说话人是 PLAYER（玩家的选项/回话）。</summary>
        internal static Dialogue SayPlayer(Dialogue start, params string[] lines)
        {
            Dialogue d = start;
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) d = d.NextDialogue();
                d.SetText("PLAYER", lines[i]);
            }
            return d;
        }

        /// <summary>
        /// B1 剧情版：第 3 天以后、门关期间她来卖一把外勤扣下来的遗留手枪。
        ///
        /// 上货时机是这一版最关键的一处修复：
        ///   PlayerStore.DismissCurrentClient 会先调 OnDismiss()，紧接着 RemoveNotOwnedItemFromTable()
        ///   把所有 owned == false 的商品全部销毁。旧版把上货挂在 OnDismiss 上，于是
        ///   ①玩家谈判时柜台是空的，②点「打发」时货刚放上去就被瞬间销毁。
        /// 现在改成挂在 mainDialogue.startAction —— 客户走到柜台开口说话的第一帧，
        /// 商品就已经摆在柜台/谈判界面上了；stocked 布尔锁保证只执行一次，
        /// 末尾的 SetEndAction 只是幂等兜底（比如对话被快进）。
        /// </summary>
        private static StoreClient CreateStory()
        {
            StoreClient c = new StoreClient();
            c.identifier = StoryId;
            c.clientIntent = StoreClient.ClientIntent.SELL;
            // B1 初见让利：批发价直接砍半（面板显示「批发优惠：50%」）。
            // 她这是把外勤遗留枪"清掉占地方"，第一次见面按半价整单收，
            // 既符合"欠了人情先让一步"的人设，也让玩家早期真的买得起。
            c.SetWholesale(-50);
            ApplyFreya(c);

            Dialogue first = c.mainDialogue;
            Dialogue lastMain = SayMain(c, StoryOpen);

            OnceGate stockGate = new OnceGate();
            Action stock = () => EnsureStoryStock(stockGate);

            // 三条路径都挂上，OnceGate 保证只上一次货：
            //   OnArrival    客户刚走到柜台（最早，货最先落到柜台上）
            //   startAction  开口说话的第一帧
            //   endAction    对话被快进/重入时的兜底
            c.OnArrival = (Action)Delegate.Combine(c.OnArrival, stock);
            first.startAction = (Action)Delegate.Combine(first.startAction, stock);
            lastMain.endAction = (Action)Delegate.Combine(lastMain.endAction, stock);

            c.AddBasicDialog();

            // AddBasicDialog 会把两个分支字段覆盖成原版随机台词，且 allDoneDialogue 自带
            // "说完就打发"的 EndAction。必须在它之后覆盖；acceptDealDialogue 保持单句，
            // CompleteClientCreation 会直接把 OnDealAccepted 绑在这一句上。
            c.acceptDealDialogue = new Dialogue()
                .SetText(DisplayName, "给钱挺痛快，合作愉快。");
            c.allDoneDialogue = new Dialogue()
                .SetText(DisplayName, "今天就先这样，下次见。")
                .SetEndAction(() => DspHost.DismissCurrentClient(callNextWhenPossible: false));
            c.allDoneDialogue.endActionDelay = DspHost.LingerSeconds;

            c.CompleteClientCreation();
            return c;
        }

        /// <summary>
        /// 上货 + 记「见过面」。
        /// 布尔锁放在一个可被闭包共享的小对象里 —— C# 不允许 lambda 捕获 ref/out 参数，
        /// 而 OnDismiss / startAction / endAction 三条路径都可能摸到这里。
        /// </summary>
        private static void EnsureStoryStock(OnceGate gate)
        {
            if (gate == null || !gate.TryEnter()) return;
            try
            {
                FreyaStory.MarkIntroduced();
                GameItem gun = PreBuiltItemHelper.CreateHandmadeGun(ItemFeatureList.EquipmentCondition.Fair);
                string[] fitted = FitRandomGoodMods(gun, 2);
                DspStock.ResetCounters();
                DspStock.Place(gun, "B1 merc pistol", owned: false);
                DspLog.Info("story B1: laid out merc pistol, mods=" +
                    (fitted.Length == 0 ? "(none)" : string.Join(",", fitted)) +
                    " -> " + DspStock.Summary());
            }
            catch (Exception e)
            {
                DspLog.Error("story B1 stocking failed", e);
            }
        }

        /// <summary>
        /// 按槽位随机装 wanted 个"好配件"。每槽位最多一个，避免被原版销毁。
        /// 装没装上看子物品数量：FitGunMod 失败时枪不变，成功的会多一个子物品。
        /// </summary>
        private static string[] FitRandomGoodMods(GameItem gun, int wanted)
        {
            List<string> done = new List<string>();
            if (gun == null) return done.ToArray();

            int[] order = new int[GoodModPools.Length];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                int t = order[i]; order[i] = order[j]; order[j] = t;
            }

            for (int k = 0; k < order.Length && done.Count < wanted; k++)
            {
                string[] pool = GoodModPools[order[k]];
                string pick = pool[UnityEngine.Random.Range(0, pool.Length)];
                int before = CountChildren(gun);
                PreBuiltItemHelper.FitGunMod(gun, pick);
                if (CountChildren(gun) > before) done.Add(pick);
                else DspLog.Warn("gun mod rejected by slot rules: " + pick);
            }
            return done.ToArray();
        }

        private static int CountChildren(GameItem item)
        {
            if (item == null) return 0;
            var children = item.FindAllChildItems();
            return children == null ? 0 : children.Count;
        }
    }

    /// <summary>
    /// 一次性布尔锁。用来保证「上货」这类动作无论被几条路径摸到都只执行一次。
    ///
    /// 为什么不用 ref bool：C# 不允许 lambda 捕获 ref/out 参数，而这些动作必须
    /// 同时挂在 mainDialogue.startAction 与末尾 SetEndAction 上（startAction 是主路径，
    /// SetEndAction 只是"对话被快进/重入"时的幂等兜底）。
    /// </summary>
    internal sealed class OnceGate
    {
        private bool _done;

        /// <summary>第一次调用返回 true，之后永远 false。</summary>
        internal bool TryEnter()
        {
            if (_done) return false;
            _done = true;
            return true;
        }
    }
}
