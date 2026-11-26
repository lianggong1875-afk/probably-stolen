using System;

namespace FreyaCornell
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
        private static readonly string CardBody = FreyaCharacterDef.CardBody;

        internal static StoreClient Create()
        {
            StoreClient c = new StoreClient();
            c.identifier = ClientId;
            c.clientIntent = StoreClient.ClientIntent.DIALOGUE;
            c.nonShootable = true;
            c.dismissable = false;
            c.arrestable = false;
            FreyaClients.ApplyFreya(c);
            FreyaStock.ResetCounters();

            bool metBeforeGate = FreyaState.Has(FlagMetBeforeGate);
            Dialogue last;

            if (metBeforeGate)
            {
                last = FreyaClients.SayMain(c,
                    "治安部那边的军火经营许可批下来了？效率不错。",
                    "那就可以谈正式合作了。重新自我介绍一下，芙蕾雅·柯涅尔。",
                    "我在空间站负责防务委托协调，手里常年有外勤小队的定制枪订单，正缺一个靠得住的签约工位。",
                    "这是我的名片，店里缺原厂底枪或者改装配件的时候，直拨上面的加密号码就行。");
            }
            else
            {
                last = FreyaClients.SayMain(c,
                    "听说街区新开了一家有专业枪匠资质的独立寄售行，就过来看看。",
                    "正式认识一下，我叫芙蕾雅·柯涅尔，平时在站里做精密枪械调校和外勤委托协调。",
                    "我手里长期有防务外勤的定制枪单子，缺一个公差稳、账目也合规的合作工位。",
                    "这是我的名片，店里缺原厂底枪或者改装配件，直拨上面的加密专线就行。");
            }

            Dialogue take = new Dialogue().SetText("PLAYER", "[收下名片与芯片]");
            last.AddChoice(DirectoryMaster.Item("$"), "no choice", "", take, () =>
            {
                try { OnCardTaken(); }
                catch (Exception e) { FreyaLog.Error("gate intro card handover failed", e); }
            });
            take.NextDialogue()
                .SetText(DisplayName, "另外，睡前终端里我也给你接入了雇佣兵买家的引荐通道。按需勾选，公事公办。")
                .SetEndAction(() => DialogUIManager.Instance.CurrentClientLeave());

            // OnDismiss 兜底：这一拍是业务解锁的唯一入口，而 step 在排期时就已经推进了，
            // 万一玩家当天没来得及点「收下名片」就收摊（或客户被系统清场），B3 不会再播第二次。
            // 兜底同样走 OnCardTaken，flag 检查保证名片与芯片不会重复发放。
            c.OnDismiss = (Action)Delegate.Combine(c.OnDismiss, (Action)(() =>
            {
                try
                {
                    if (!FreyaState.Has(FlagGateIntro)) OnCardTaken();
                }
                catch (Exception e) { FreyaLog.Error("gate intro OnDismiss fallback failed", e); }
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
            FreyaState.Set(FlagGateIntro);
            FreyaPhone.EnsureRegistered();
            FreyaNightly.SyncUnlocked();
            FreyaStock.ResetCounters();

            GameItem card = FreyaBooks.Spawn(FreyaBooks.BusinessCard);
            if (card == null)
            {
                card = PreBuiltItemHelper.CreateHandnote(CardBody, "芙蕾雅的名片", "F.C.", 2);
            }
            FreyaStock.Place(card, "B3 business card", owned: true);

            // 她的图纸：3D 打印消音器的芯片，把玩家推向既有打印系统
            GameItem chip = null;
            try { chip = DirectoryMaster.Item("printer_chip_silencer"); }
            catch (Exception e) { FreyaLog.Error("gate intro chip lookup failed", e); }
            if (chip != null) FreyaStock.Place(chip, "B3 printer chip", owned: true);

            FreyaLog.Info("gate intro played -> " + FreyaStock.Summary());
        }
    }
}
