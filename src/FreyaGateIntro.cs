using System;

namespace DeepSpacePawn
{
    /// <summary>
    /// B3 开门建联 · 递交名片。
    ///
    /// 玩家拿到枪匠身份或任意级别枪械许可证之后，芙蕾雅专程来一趟，正式合作业务在这里打开。
    ///
    /// 这是全条线上第一次"她把你当生意伙伴"的节点，所以三件事一起做：
    ///   · 说话方式变了（从"看看收不收"变成"合作工位"）
    ///   · 给名片（电话订货 7712 的钥匙）+ 打印机芯片（她的私活手艺）
    ///   · 业务线解锁（睡前雇佣兵引荐 + 每周货场/派单，各自仍由 gate 判断）
    ///
    /// 两条开场分支靠 met_pre_gate 区分：
    ///   · 没走过 B1（枪匠开局，或第 3 天前就拿证）→「初次见面」
    ///   · 走过 B1 之后才拿证 →「许可办下来了」
    /// 否则证都办下来了还在说"等哪天你把许可办下来"就穿帮了。
    ///
    /// 意图是 DIALOGUE 而不是 SELL：旧版误用 SELL，玩家不谈价就没法正常收场，
    /// 事件也挂在 OnDismiss 上，会被 RemoveNotOwnedItemFromTable 连带清掉。
    /// </summary>
    internal static class FreyaGateIntro
    {
        internal const string ClientId = "freya_gate_intro";
        internal const string DisplayName = FreyaClients.DisplayName;

        /// <summary>开门建联已经完成（名片到手 = 电话与睡前服务解锁）。</summary>
        internal const string FlagGateIntro = "gate_intro";

        /// <summary>B1 发生在拿到枪械许可证之前 —— 决定 B3 走哪条开场分支。</summary>
        internal const string FlagMetBeforeGate = "met_pre_gate";

        /// <summary>名片没登记进 PaperUI 时的兜底纸条内容。</summary>
        /// <summary>名片正文：名字与专线号都在 FreyaCharacter.cs 里拼好，改号不会漏改这张纸。</summary>
        private static readonly string CardBody = FreyaDef.CardBody;

        internal static StoreClient Create()
        {
            StoreClient c = new StoreClient();
            c.identifier = ClientId;
            c.clientIntent = StoreClient.ClientIntent.DIALOGUE;
            c.nonShootable = true;
            c.dismissable = false;
            c.arrestable = false;
            FreyaClients.ApplyFreya(c);
            DspStock.ResetCounters();

            bool metBeforeGate = DspState.Has(FlagMetBeforeGate);
            Dialogue last;

            if (metBeforeGate)
            {
                last = FreyaClients.SayMain(c,
                    "治安部的军火许可批下来了？动作挺快啊。",
                    "那咱们就能正式合作了。重新认识一下，芙蕾雅·柯涅尔。",
                    "我在站里帮雇佣兵小队对接委托，手里常年有定制枪的单子，正缺个手艺靠谱的合作对象。",
                    "名片收好。店里缺原厂底枪或者改装件，直接打上面的加密号码就行。");
            }
            else
            {
                last = FreyaClients.SayMain(c,
                    "听说下城区新开了家懂改枪的当铺，特意过来瞧瞧。",
                    "认识一下，芙蕾雅·柯涅尔，平时在站里帮人调枪，也接外勤小队的委托。",
                    "我手里常年有外勤定制枪的单子，正缺个手艺稳、账目也干净的合作当铺。",
                    "这是我的名片，以后缺原厂底枪或者改装件，直接打上面的加密号码。");
            }

            Dialogue take = new Dialogue().SetText("PLAYER", "[收下名片和芯片]");
            last.AddChoice(DirectoryMaster.Item("$"), "no choice", "", take, () =>
            {
                try
                {
                    c.dismissable = true;   // 选完立刻解锁打发，绝不软锁存档
                    OnCardTaken();
                }
                catch (Exception e) { DspLog.Error("gate intro card handover failed", e); }
            });
            Dialogue gateReply = take.NextDialogue()
                .SetText(DisplayName, "另外，我手里也有点人脉。愿意花点钱的话，找我接活的佣兵，我都可以推荐过来看看。")
                .SetEndAction(() =>
                {
                    c.dismissable = true;
                    DspHost.DismissCurrentClient(callNextWhenPossible: false);
                });
            gateReply.endActionDelay = DspHost.LingerSeconds;

            // OnDismiss 兜底：这一拍是业务解锁的唯一入口，而 step 在排期时就已经推进了，
            // 万一玩家当天没来得及点「收下名片」就收摊（或客户被系统清场），B3 不会再播第二次。
            // 兜底同样走 OnCardTaken，flag 检查保证名片与芯片不会重复发放。
            c.OnDismiss = (Action)Delegate.Combine(c.OnDismiss, (Action)(() =>
            {
                try
                {
                    if (!DspState.Has(FlagGateIntro)) OnCardTaken();
                }
                catch (Exception e) { DspLog.Error("gate intro OnDismiss fallback failed", e); }
            }));

            // 纯剧情客户不调 AddBasicDialog()：那会把成交/结束台词换成原版路人的随机腔调，
            // 而 DIALOGUE 客户本来就永远用不到这两个字段。
            c.CompleteClientCreation();
            return c;
        }

        /// <summary>
        /// 玩家收下名片与芯片。这里是电话簿与睡前服务真正解锁的那一刻，
        /// 所以三个解锁动作必须挨在一起做，不能等下一次 OnGenerateCustomerNormal。
        /// </summary>
        private static void OnCardTaken()
        {
            DspState.Set(FlagGateIntro);
            FreyaPhone.EnsureRegistered();
            FreyaNightly.SyncUnlocked();
            DspStock.ResetCounters();

            GameItem card = DspBooks.Spawn(DspBooks.BusinessCard);
            if (card == null)
            {
                card = PreBuiltItemHelper.CreateHandnote(CardBody, "芙蕾雅的名片", "F.C.", 2);
            }
            DspStock.Place(card, "B3 business card", owned: true);

            // 她的图纸：3D 打印消音器的芯片，把玩家推向既有打印系统
            GameItem chip = null;
            try { chip = DspHost.TrySpawnItem("printer_chip_silencer"); }
            catch (Exception e) { DspLog.Error("gate intro chip lookup failed", e); }
            if (chip != null) DspStock.Place(chip, "B3 printer chip", owned: true);

            DspLog.Info("gate intro played -> " + DspStock.Summary());
        }
    }
}
