using System;

namespace FreyaCornell
{
    /// <summary>
    /// 芙蕾雅的人物线：剧情节拍日历 + B2 之后的客户蓝图。
    ///
    /// 结构照抄原版剧情角色的规律（反编译 StoreClientListStory / SerpicoStoryline）：
    ///   一次出场 = 一个动作 + 一组对白；有开场台词、有白送节点；
    ///   长线有一个悬念，并且给明确回报。
    ///
    /// 七拍（story_step 0 → 7）：
    ///   0 --B1 初见·清退外勤遗留物(门关)--> 1 --B2 义眼过热与同行考察(+4天)--> 2
    ///     --B3 开门建联·递交名片(持证)--> 3 --B4 首单验收(交过单 / +14天兜底)--> 4
    ///     --B5 暗流·「宙斯」调校件中转(+7天，关键分叉)--> 5
    ///     --B6A 守约清账 / B6B 独力解决(+7天)--> 6 --B7 尾声·长期合伙人(+7天)--> 7 完
    ///
    /// 进度存 FreyaState：story_step / stepday / lastbeat。用单调 step 而不是七个 flag，
    /// 是因为节拍必须严格按顺序，且老存档要能推断出走到了哪一步。
    /// （旧存档里的 loan 字段已废弃不再使用，但只要已有 arc_helped 标记，A 线依然认得出来。）
    /// </summary>
    internal static class FreyaStory
    {
        internal const string ClientScrap = "freya_scrap";        // B2 义眼与余料（白送）
        internal const string ClientFirstJob = "freya_firstjob";  // B4 首单验收
        internal const string ClientFavor = "freya_favor";        // B5 暗流（分叉）
        internal const string ClientRecord = "freya_record";      // B6A 守约清账
        internal const string ClientRecordNo = "freya_record_no"; // B6B 独力解决
        internal const string ClientEpilogue = "freya_epilogue";  // B7 尾声

        private const string KeyStep = "story_step";
        private const string KeyStepDay = "stepday";
        private const string KeyLastBeat = "lastbeat";

        /// <summary>存档已经按 v0.5 的状态机整理过一次（见 Migrate）。</summary>
        private const string FlagStateVersion = "state_v05";

        internal const string FlagOrderDone = "order_done";
        internal const string FlagHelped = "arc_helped";
        internal const string FlagRefused = "arc_refused";

        private const string Name = FreyaClients.DisplayName;

        private const int FirstDay = 3;          // 第 3 天之前不打扰开场教学
        private const int GapAfterStory = 4;     // B1 → B2
        private const int GapStory = 7;          // 剧情节拍之间
        private const int OrderFallback = 14;    // 一直没交单也不能把线卡死

        /// <summary>B5 的中转定金 / B6A 的尾款。金额只出现在玩家选项文本里。</summary>
        private const int EscrowDeposit = 150;
        private const int EscrowBalance = 250;

        private static readonly string[] Ids =
        {
            ClientScrap, ClientFirstJob, ClientFavor, ClientRecord, ClientRecordNo, ClientEpilogue,
        };

        internal static void Register()
        {
            try
            {
                StoreClientListDict.storeClientDict[ClientScrap] = CreateScrap;
                StoreClientListDict.storeClientDict[ClientFirstJob] = CreateFirstJob;
                StoreClientListDict.storeClientDict[ClientFavor] = CreateFavor;
                StoreClientListDict.storeClientDict[ClientRecord] = CreateRecord;
                StoreClientListDict.storeClientDict[ClientRecordNo] = CreateRecordNo;
                StoreClientListDict.storeClientDict[ClientEpilogue] = CreateEpilogue;
            }
            catch (Exception e)
            {
                FreyaLog.Error("story client registration failed", e);
            }
        }

        internal static string ClientSummary()
        {
            return string.Join(", ", Ids);
        }

        internal static int Step
        {
            get { return FreyaState.GetValue(KeyStep, -1); }
        }

        internal static void MarkIntroduced()
        {
            FreyaState.Set(FreyaState.FlagMetStory);
        }

        /// <summary>玩家交过一单之后由 FreyaGunOrder 调用。</summary>
        internal static void MarkOrderDone()
        {
            if (FreyaState.Has(FlagOrderDone)) return;
            FreyaState.Set(FlagOrderDone);
            FreyaLog.Info("story: first gun order delivered");
        }

        internal static string Progress()
        {
            return "step=" + Step + " stepday=" + FreyaState.GetValue(KeyStepDay, -1) +
                " met_pre_gate=" + FreyaState.Has(FreyaGateIntro.FlagMetBeforeGate) +
                " helped=" + FreyaState.Has(FlagHelped) + " refused=" + FreyaState.Has(FlagRefused) +
                " orderDone=" + FreyaState.Has(FlagOrderDone);
        }

        // ------------------------------------------------------------ 日历

        /// <summary>
        /// 每天客户生成时调一次。返回 true 表示今天已经有她的剧情出场，
        /// 调用方应当跳过当天的每周货场/派单，避免一天挤三个客户。
        /// </summary>
        internal static bool HandleDay(StoreClientManager manager, int day)
        {
            if (manager == null || PlayerStore.Instance == null) return false;
            if (day < FirstDay) return false;

            Migrate(day);

            int step = FreyaState.GetValue(KeyStep, 0);
            int stepday = FreyaState.GetValue(KeyStepDay, day);
            bool gate = FreyaModCore.IsGateOpen();

            // 枪匠开局 / 一开始就有枪证：门关期那两拍（卖遗留枪、送余料）不成立，直接跳到"建联"。
            // 但如果 B1 已经演过（step==1）才拿到的证，就要记住"见面发生在开门之前"，
            // 让 B3 走「许可办下来了」分支而不是「初次见面」——否则台词会穿帮。
            if (step <= 1 && gate)
            {
                if (step == 1 && FreyaState.Has(FreyaState.FlagMetStory))
                {
                    FreyaState.Set(FreyaGateIntro.FlagMetBeforeGate);
                }
                WriteStep(2, day);
                step = 2;
                stepday = day;
                FreyaLog.Info("story: gate open at step<=1 -> jump to B3 (met_pre_gate=" +
                    FreyaState.Has(FreyaGateIntro.FlagMetBeforeGate) + ")");
            }

            string beat = NextBeat(step, stepday, day, gate);
            if (beat == null) return false;

            // 一天只演一拍。OnGenerateCustomerNormal 在开关卷帘门时都会触发，
            // 不挡的话玩家反复关门开店就能把 B3（条件只是 gateOpen）连播两次。
            if (FreyaState.GetValue(KeyLastBeat, -1) == day)
            {
                FreyaLog.Info("story: beat already played today (" + day + "), skip " + beat);
                return false;
            }

            StoreClient client;
            try
            {
                client = StoreClientListDict.CreateStoreClient(beat);
            }
            catch (Exception e)
            {
                FreyaLog.Error("story factory threw: " + beat, e);
                return false;
            }
            if (client == null)
            {
                FreyaLog.Warn("story factory returned null: " + beat);
                return false;
            }

            manager.AddClient(client);
            MarkIntroduced();
            FreyaState.SetValue(KeyLastBeat, day);
            WriteStep(step + 1, day);
            FreyaLog.Info("story beat " + beat + " queued at day " + day + " -> step " + (step + 1));
            return true;
        }

        private static string NextBeat(int step, int stepday, int day, bool gate)
        {
            switch (step)
            {
                case 0:
                    return (!gate && day >= FirstDay) ? FreyaClients.StoryId : null;
                case 1:
                    return (day >= stepday + GapAfterStory) ? ClientScrap : null;
                case 2:
                    return gate ? FreyaGateIntro.ClientId : null;
                case 3:
                    return (FreyaState.Has(FlagOrderDone) || day >= stepday + OrderFallback) ? ClientFirstJob : null;
                case 4:
                    return (day >= stepday + GapStory) ? ClientFavor : null;
                case 5:
                    return (day >= stepday + GapStory)
                        ? (FreyaState.Has(FlagHelped) ? ClientRecord : ClientRecordNo)
                        : null;
                case 6:
                    return (day >= stepday + GapStory) ? ClientEpilogue : null;
                default:
                    return null;
            }
        }

        private static void WriteStep(int step, int day)
        {
            FreyaState.SetValue(KeyStep, step);
            FreyaState.SetValue(KeyStepDay, day);
        }

        /// <summary>
        /// 存档状态迁移。
        ///
        /// 分两种情况：
        ///   · 没有 story_step（全新存档，或 v0.3 及以前的老档）：按已有 flag 推断出 step，
        ///     并把 stepday 回拨到足够早，让下一拍当天就能接上，不用玩家再等一周。
        ///   · 有 story_step 但还没打上 v0.5 的版本戳（v0.4 的存档）：做**一次性**回填，
        ///     补 met_pre_gate 与 gate_intro，然后打戳，之后每天只读不写。
        ///
        /// 为什么必须打戳：回填里"step>=3 就补 gate_intro"这条规则如果每天重跑，
        /// B3 刚排进队列、玩家还没点「收下名片」的那天就会被提前解锁电话与睡前服务。
        /// 版本戳保证这条推断只在"上一个版本留下的存档"上生效一次。
        /// </summary>
        private static void Migrate(int day)
        {
            bool upgraded = FreyaState.Has(FlagStateVersion);
            int raw = FreyaState.GetValue(KeyStep, -1);

            if (raw < 0)
            {
                int s = 0;
                if (FreyaState.Has(FreyaState.FlagMetStory)) s = 1;
                if (FreyaState.Has(FreyaGateIntro.FlagGateIntro)) s = 3;
                int d = day - GapAfterStory * 4;   // 回拨足够远，下一拍立刻可得
                WriteStep(s, d);
                if (s >= 1 && !FreyaState.Has(FreyaGateIntro.FlagMetBeforeGate))
                {
                    FreyaState.Set(FreyaGateIntro.FlagMetBeforeGate);
                }
                FreyaState.Set(FlagStateVersion);
                FreyaLog.Info("story: inferred state -> step=" + s + " stepday=" + d);
                return;
            }

            if (upgraded) return;   // 已经是 v0.5 存档，不再重跑一次性推断

            if (raw <= 2 && FreyaState.Has(FreyaGateIntro.FlagGateIntro))
            {
                WriteStep(3, day);
                raw = 3;
            }

            // 老存档演过 B3 却没有 gate_intro 标记：补上，否则电话/睡前服务会被误判为未解锁。
            if (raw >= 3 && !FreyaState.Has(FreyaGateIntro.FlagGateIntro))
            {
                FreyaState.Set(FreyaGateIntro.FlagGateIntro);
            }

            // 老存档分不清 B1 与开门先后：非枪匠开局的老档，只要见过她就算"开门前见过"。
            if (raw >= 1 && !FreyaState.Has(FreyaGateIntro.FlagMetBeforeGate) && !IsGunsmithStart())
            {
                FreyaState.Set(FreyaGateIntro.FlagMetBeforeGate);
            }

            FreyaState.Set(FlagStateVersion);
            FreyaLog.Info("story: legacy save upgraded to v0.5 state (step=" + raw + ")");
        }

        private static bool IsGunsmithStart()
        {
            try { return PlayerStore.Instance != null && PlayerStore.Instance.IsGunsmithStart(); }
            catch (Exception e) { FreyaLog.Error("IsGunsmithStart failed", e); return false; }
        }

        // ------------------------------------------------------------ 工厂

        /// <summary>
        /// 纯剧情客户：DIALOGUE + 不可打发 + 不可举报 + 不可掏枪。
        /// 对齐原版 StoreClientListStory / StoreClientUniqueList 的剧情 NPC 规范，
        /// 防止玩家手滑点「打发」跳过关键分支，或误点举报把人赶走。
        /// </summary>
        private static StoreClient NewDialogueClient(string id)
        {
            StoreClient c = new StoreClient();
            c.identifier = id;
            c.clientIntent = StoreClient.ClientIntent.DIALOGUE;
            c.nonShootable = true;
            c.dismissable = false;
            c.arrestable = false;
            FreyaClients.ApplyFreya(c);
            FreyaStock.ResetCounters();
            return c;
        }

        /// <summary>给一件原版物品（默认归玩家所有 = 白送）。</summary>
        private static void Gift(string id, int count, string what)
        {
            for (int i = 0; i < count; i++)
            {
                GameItem it = null;
                try { it = DirectoryMaster.Item(id); }
                catch (Exception e) { FreyaLog.Error("gift lookup failed: " + id, e); }
                if (it == null)
                {
                    FreyaLog.Warn("gift item missing: " + id);
                    continue;
                }
                FreyaStock.Place(it, what, owned: true);
            }
        }

        /// <summary>
        /// 挂一个玩家选项：点击后先跑动作（发东西/动账/记标记），
        /// 再播芙蕾雅的回复，最后让她自己离开柜台。
        /// </summary>
        private static void AddChoiceRoute(Dialogue last, string label, Action onTake, params string[] replies)
        {
            if (last == null) return;

            Dialogue pick = new Dialogue().SetText("PLAYER", label);
            last.AddChoice(DirectoryMaster.Item("$"), "no choice", "", pick, () =>
            {
                try { if (onTake != null) onTake(); }
                catch (Exception e) { FreyaLog.Error("take choice failed", e); }
            });

            // 回复必须挂在「选项节点之后」。
            // 旧写法 i == 0 时 tail 还等于 pick，于是 SetText 把 pick 本身（那个 [收下零件] 按钮）
            // 的文本覆盖成了她的回复 —— 玩家看到的选项按钮会变成一句台词，完全看不出在选什么。
            // 这里每次都先 NextDialogue() 再造节点，pick 永远是干净的选项标签。
            Dialogue tail = pick;
            if (replies != null)
            {
                for (int i = 0; i < replies.Length; i++)
                {
                    tail = tail.NextDialogue();
                    tail.SetText(Name, replies[i]);
                }
            }
            tail.SetEndAction(() => DialogUIManager.Instance.CurrentClientLeave());
        }

        // ---- B2 义眼过热与同行考察 ------------------------------------------

        private static StoreClient CreateScrap()
        {
            StoreClient c = NewDialogueClient(ClientScrap);
            Dialogue last = FreyaClients.SayMain(c,
                "借个地方站一会儿，右眼的散热模组刚重启完。",
                "上次那把外勤遗留枪你处理得挺干净，没在街区终端上乱留记录。",
                "我以前在上层研发中心管测试，见不得好底子被外行乱改。",
                "这几件是工坊替换下来的精密件，留在我那儿也是占库存，送你了。",
                "等哪天你把合法的军火经营许可办下来，我们再谈正式外包的业务。");

            AddChoiceRoute(last, "[收下零件]", () =>
            {
                Gift("match_barrel", 1, "B2 match_barrel");
                Gift("gun_part", 2, "B2 gun_part");
                FreyaLog.Info("story B2 scraps -> " + FreyaStock.Summary());
            }, "不用客气，先把店里的周转跑顺吧。");

            c.CompleteClientCreation();
            return c;
        }

        // ---- B4 首单验收 ----------------------------------------------------

        private static StoreClient CreateFirstJob()
        {
            StoreClient c = NewDialogueClient(ClientFirstJob);
            Dialogue last;
            if (FreyaState.Has(FlagOrderDone))
            {
                last = FreyaClients.SayMain(c,
                    "上次交过来的定制枪，客户试射过了，公差控制得很稳。",
                    "按我的规矩，头一回合作不抽你的成，溢价也全归你。",
                    "这组改良弹簧是我平时调校用的，留给你备着。后面的单子照这个标准来就行。");
            }
            else
            {
                last = FreyaClients.SayMain(c,
                    "前阵子的单子没顾上接？没关系，我这儿排期不强求。",
                    "这组改良弹簧先放你这儿，等手头宽裕了再接活也来得及。");
            }

            AddChoiceRoute(last, "[收下改良弹簧]", () =>
            {
                Gift("internal_springs_improved", 1, "B4 spring");
                FreyaLog.Info("story B4 spring -> " + FreyaStock.Summary());
            });

            c.CompleteClientCreation();
            return c;
        }

        // ---- B5 暗流 ·「宙斯」调校件中转（唯一的菱形节点）--------------------

        private static StoreClient CreateFavor()
        {
            StoreClient c = NewDialogueClient(ClientFavor);
            Dialogue last = FreyaClients.SayMain(c,
                "今天不谈常规订单，有批脱敏物资需要借你的独立终端做几天离线托管。",
                "我离开上层研发中心时，右眼保留了一枚实验型光学核心。",
                "算力足够，但满载容易触发热过载。前主管刚借着报废核销的名义，从冷储库帮我调出了配套的分流套件。",
                "那批备件还挂着集团内网的资产批号，直接发往我的注册工坊，立刻就会触发合规部的审计警报。",
                "我想把伪装调拨单和铅封箱先寄存你这儿做盲仓隔离，等我远程洗白路由记录再提货，托管定金现在结清。");

            AddChoiceRoute(last, "[承接离线托管（收下 150₵ 托管定金）]", () =>
            {
                try { PlayerStore.Instance.ModCash(EscrowDeposit); }
                catch (Exception e) { FreyaLog.Error("favor deposit failed", e); }
                FreyaState.Set(FlagHelped);

                GameItem briefing = FreyaBooks.Spawn(FreyaBooks.ZeusBriefing);
                if (briefing == null)
                {
                    briefing = PreBuiltItemHelper.CreateHandnote(
                        "实验型光学核心「ZEUS-01」冷储分流套件调拨单。\n防磁封条勿拆，路由清空即提。—— F.C.",
                        "「ZEUS-01」内部调拨单", "后勤合规调度组", 2);
                }
                FreyaStock.Place(briefing, "B5 zeus briefing", owned: true);

                FreyaLog.Info("story B5 branch: helped, deposit=" + EscrowDeposit +
                    " -> " + FreyaStock.Summary());
            }, "多谢。定金和调拨单你收好，铅封保持原样，路由清空后我过来结清尾款。");

            AddChoiceRoute(last, "[拒绝，不介入上层集团的合规风险]", () =>
            {
                FreyaState.Set(FlagRefused);
                FreyaLog.Info("story B5 branch: refused");
            },
                "理解，独立经营确实该把合规风险排在第一位。",
                "我改走外环灰市的中转仓多绕一圈就行，不影响我们日常的订单排期。");

            c.CompleteClientCreation();
            return c;
        }

        // ---- B6A 守约清账 ---------------------------------------------------

        private static StoreClient CreateRecord()
        {
            StoreClient c = NewDialogueClient(ClientRecord);
            Dialogue last = FreyaClients.SayMain(c,
                "内网的物流溯源记录昨晚已经彻底覆盖了，这几天没触发你们街区的安检扫描吧。",
                "分流套件已经接入完毕，右眼的热阈值总算稳定在安全线内了。",
                "这是约定的托管尾款，另外这张工程部门禁副卡是核销箱里的冗余附件，留给你处理。");

            AddChoiceRoute(last, "[收下 250₵ 尾款与工程部门禁卡]", () =>
            {
                try { PlayerStore.Instance.ModCash(EscrowBalance); }
                catch (Exception e) { FreyaLog.Error("B6A balance failed", e); }
                Gift("eng_keycard", 1, "B6A eng_keycard");
                FreyaLog.Info("story B6A paid " + EscrowBalance + " -> " + FreyaStock.Summary());
            }, "款项结清。你的终端链路很干净，合作愉快。");

            c.CompleteClientCreation();
            return c;
        }

        // ---- B6B 独力解决 ---------------------------------------------------

        private static StoreClient CreateRecordNo()
        {
            StoreClient c = NewDialogueClient(ClientRecordNo);
            Dialogue last = FreyaClients.SayMain(c,
                "跟你说一声，分流套件我已经从外环货运港提回来了。",
                "多绕了两道清关手续，不过问题不大，右眼的热过载隐患算是彻底排除了。",
                "这根竞赛枪管是顺路调配来的，留给你备着，后续的委托照旧。");

            AddChoiceRoute(last, "[收下零件]", () =>
            {
                Gift("match_barrel", 1, "B6B match_barrel");
                FreyaLog.Info("story B6B parts -> " + FreyaStock.Summary());
            });

            c.CompleteClientCreation();
            return c;
        }

        // ---- B7 尾声 · 长期合伙人 -------------------------------------------

        private static StoreClient CreateEpilogue()
        {
            StoreClient c = NewDialogueClient(ClientEpilogue);

            if (FreyaState.Has(FlagHelped))
            {
                Dialogue last = FreyaClients.SayMain(c,
                    "前主管刚从上层发来确认函，集团数据库里最后一条关联索引也已经注销了。",
                    "这枚均衡模组是我重构右眼散热回路时封装的副产物，输出比市面工业品稳定得多。",
                    "这把“裁决”按我自用配枪的战术标准做了全套配平；附带的加密芯片里存着商业制式版的打印参数，耗材标准高，但防务承包商很认这套结构。",
                    "后续有任何装备调配需求，随时走专线联系，合作伙伴。");

                AddChoiceRoute(last, "[收下“裁决”、打印芯片与模组]", () =>
                {
                    FreyaState.Set("b7");
                    GameItem module = FreyaModules.Create(3);   // 均衡模组
                    if (module != null) FreyaStock.Place(module, "B7 balanced module", owned: true);
                    GiftVerdictRevolver();
                    GiftReplicaChip();
                    FreyaLog.Info("story B7A gifts -> " + FreyaStock.Summary());
                });
            }
            else
            {
                Dialogue last = FreyaClients.SayMain(c,
                    "上层集团那边的历史审计已经彻底结案，以后不必再顾虑合规部的暗线排查了。",
                    "这枚均衡模组是我校准测试台时封装的；另外给你带了枚“裁决”制式左轮的打印芯片，耗材要求不低，供应给私人防务买手利润很稳。",
                    "后续店里缺货源或者接定制单，我们按长期协议继续合作。");

                AddChoiceRoute(last, "[收下打印芯片与模组]", () =>
                {
                    FreyaState.Set("b7");
                    GameItem module = FreyaModules.Create(3);   // 均衡模组
                    if (module != null) FreyaStock.Place(module, "B7 balanced module", owned: true);
                    GiftReplicaChip();
                    FreyaLog.Info("story B7B module + chip -> " + FreyaStock.Summary());
                });
            }

            c.CompleteClientCreation();
            return c;
        }

        /// <summary>
        /// B7A 的“裁决”定制重型左轮（专属像素贴图 + 全配件槽位 + 出厂预装高稳配件）。
        /// 若自定义物品因极端异常未就绪，则平滑降级回原版左轮兜底，绝不让玩家空手。
        /// </summary>
        private static void GiftVerdictRevolver()
        {
            GameItem gun = FreyaWeapons.SpawnGiftedVerdict();
            if (gun == null)
            {
                try
                {
                    gun = PreBuiltItemHelper.CreateRevolver(ItemFeatureList.EquipmentCondition.Excellent);
                    if (gun != null) gun.name = "“裁决”定制重型左轮";
                }
                catch (Exception e)
                {
                    FreyaLog.Error("B7 fallback verdict revolver failed", e);
                }
            }
            if (gun == null)
            {
                FreyaLog.Warn("B7 verdict revolver unavailable");
                return;
            }
            FreyaStock.Place(gun, "B7 custom verdict revolver", owned: true);
        }

        /// <summary>B7 通关解锁赠送：3D打印机芯片（“裁决”制式左轮）。</summary>
        private static void GiftReplicaChip()
        {
            GameItem chip = FreyaWeapons.SpawnReplicaChip();
            if (chip == null)
            {
                FreyaLog.Warn("B7 verdict replica chip unavailable");
                return;
            }
            FreyaStock.Place(chip, "B7 verdict replica printer chip", owned: true);
        }
    }
}
