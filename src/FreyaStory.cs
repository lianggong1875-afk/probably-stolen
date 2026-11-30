using System;
using System.Collections.Generic;

namespace DeepSpacePawn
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
    /// 进度存 DspState：story_step / stepday / lastbeat。用单调 step 而不是七个 flag，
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
        private const int EscrowDeposit = 300;
        private const int EscrowBalance = 500;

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
                DspLog.Error("story client registration failed", e);
            }
        }

        internal static string ClientSummary()
        {
            return string.Join(", ", Ids);
        }

        internal static int Step
        {
            get { return DspState.GetValue(KeyStep, -1); }
        }

        internal static void MarkIntroduced()
        {
            DspState.Set(DspState.FlagMetStory);
        }

        /// <summary>玩家交过一单之后由 FreyaGunOrder 调用。</summary>
        internal static void MarkOrderDone()
        {
            if (DspState.Has(FlagOrderDone)) return;
            DspState.Set(FlagOrderDone);
            DspLog.Info("story: first gun order delivered");
        }

        internal static string Progress()
        {
            return "step=" + Step + " stepday=" + DspState.GetValue(KeyStepDay, -1) +
                " met_pre_gate=" + DspState.Has(FreyaGateIntro.FlagMetBeforeGate) +
                " helped=" + DspState.Has(FlagHelped) + " refused=" + DspState.Has(FlagRefused) +
                " orderDone=" + DspState.Has(FlagOrderDone);
        }

        // ------------------------------------------------------------ 日历

        private static int _queuedDay = -1;

        internal static void ResetRuntime() { _queuedDay = -1; }

        /// <summary>
        /// 每天客户生成时调一次。返回 true 表示今天已经有她的剧情出场，
        /// 调用方应当跳过当天的每周货场/派单，避免一天挤三个客户。
        /// </summary>
        internal static bool HandleDay(StoreClientManager manager, int day)
        {
            if (manager == null || DspHost.Store == null) return false;
            if (day < FirstDay) return false;
            if (_queuedDay == day) return false;

            Migrate(day);

            int step = DspState.GetValue(KeyStep, 0);
            int stepday = DspState.GetValue(KeyStepDay, day);
            bool gate = DspCore.IsGateOpen();

            // 枪匠开局 / 一开始就有枪证：门关期那两拍（卖遗留枪、送余料）不成立，直接跳到"建联"。
            // 但如果 B1 已经演过（step==1）才拿到的证，就要记住"见面发生在开门之前"，
            // 让 B3 走「许可办下来了」分支而不是「初次见面」——否则台词会穿帮。
            if (step <= 1 && gate)
            {
                if (step == 1 && DspState.Has(DspState.FlagMetStory))
                {
                    DspState.Set(FreyaGateIntro.FlagMetBeforeGate);
                }
                WriteStep(2, day);
                step = 2;
                stepday = day;
                DspLog.Info("story: gate open at step<=1 -> jump to B3 (met_pre_gate=" +
                    DspState.Has(FreyaGateIntro.FlagMetBeforeGate) + ")");
            }

            string beat = NextBeat(step, stepday, day, gate);
            if (beat == null) return false;

            // 一天只演一拍。OnGenerateCustomerNormal 在开关卷帘门时都会触发，
            // 不挡的话玩家反复关门开店就能把 B3（条件只是 gateOpen）连播两次。
            if (DspState.GetValue(KeyLastBeat, -1) == day)
            {
                DspLog.Info("story: beat already played today (" + day + "), skip " + beat);
                return false;
            }

            StoreClient client;
            try
            {
                client = StoreClientListDict.CreateStoreClient(beat);
            }
            catch (Exception e)
            {
                DspLog.Error("story factory threw: " + beat, e);
                return false;
            }
            if (client == null)
            {
                DspLog.Warn("story factory returned null: " + beat);
                return false;
            }

            int capturedStep = step;
            int capturedDay = day;
            string capturedBeat = beat;
            bool[] advanced = { false };
            Action commitBeat = () =>
            {
                if (advanced[0]) return;
                advanced[0] = true;
                MarkIntroduced();
                DspState.SetValue(KeyLastBeat, capturedDay);
                if (Step == capturedStep)
                {
                    WriteStep(capturedStep + 1, capturedDay);
                    DspLog.Info("story beat " + capturedBeat + " completed at day " + capturedDay + " -> step " + (capturedStep + 1));
                }
            };
            // 只在客户真正离店结算（OnDismiss）时推进剧情步数：若仅早间入队但玩家提前打烊未见到，次日自动补演，绝不永久丢失孤品。
            client.OnDismiss = (Action)Delegate.Combine(client.OnDismiss, commitBeat);

            manager.AddClient(client);
            _queuedDay = day;
            DspLog.Info("story beat " + beat + " queued at day " + day + " (step=" + step + ", advances on dismiss)");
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
                    return (DspState.Has(FlagOrderDone) || day >= stepday + OrderFallback) ? ClientFirstJob : null;
                case 4:
                    return (day >= stepday + GapStory) ? ClientFavor : null;
                case 5:
                    return (day >= stepday + GapStory)
                        ? (DspState.Has(FlagHelped) ? ClientRecord : ClientRecordNo)
                        : null;
                case 6:
                    return (day >= stepday + GapStory) ? ClientEpilogue : null;
                default:
                    return null;
            }
        }

        private static void WriteStep(int step, int day)
        {
            DspState.SetValue(KeyStep, step);
            DspState.SetValue(KeyStepDay, day);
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
            bool upgraded = DspState.Has(FlagStateVersion);
            int raw = DspState.GetValue(KeyStep, -1);

            if (raw < 0)
            {
                int s = 0;
                if (DspState.Has(DspState.FlagMetStory)) s = 1;
                if (DspState.Has(FreyaGateIntro.FlagGateIntro)) s = 3;
                int d = day - GapAfterStory * 4;   // 回拨足够远，下一拍立刻可得
                WriteStep(s, d);
                if (s >= 1 && !DspState.Has(FreyaGateIntro.FlagMetBeforeGate))
                {
                    DspState.Set(FreyaGateIntro.FlagMetBeforeGate);
                }
                DspState.Set(FlagStateVersion);
                DspLog.Info("story: inferred state -> step=" + s + " stepday=" + d);
                return;
            }

            if (upgraded) return;   // 已经是 v0.5 存档，不再重跑一次性推断

            if (raw <= 2 && DspState.Has(FreyaGateIntro.FlagGateIntro))
            {
                WriteStep(3, day);
                raw = 3;
            }

            // 老存档演过 B3 却没有 gate_intro 标记：补上，否则电话/睡前服务会被误判为未解锁。
            if (raw >= 3 && !DspState.Has(FreyaGateIntro.FlagGateIntro))
            {
                DspState.Set(FreyaGateIntro.FlagGateIntro);
            }

            // 老存档分不清 B1 与开门先后：非枪匠开局的老档，只要见过她就算"开门前见过"。
            if (raw >= 1 && !DspState.Has(FreyaGateIntro.FlagMetBeforeGate) && !IsGunsmithStart())
            {
                DspState.Set(FreyaGateIntro.FlagMetBeforeGate);
            }

            DspState.Set(FlagStateVersion);
            DspLog.Info("story: legacy save upgraded to v0.5 state (step=" + raw + ")");
        }

        private static bool IsGunsmithStart()
        {
            PlayerStore store = DspHost.Store;
            return store != null && store.IsGunsmithStart();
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
            DspStock.ResetCounters();
            return c;
        }

        /// <summary>给一件原版物品（默认归玩家所有 = 白送）。</summary>
        private static void Gift(string id, int count, string what)
        {
            for (int i = 0; i < count; i++)
            {
                GameItem it = null;
                try { it = DspHost.TrySpawnItem(id); }
                catch (Exception e) { DspLog.Error("gift lookup failed: " + id, e); }
                if (it == null)
                {
                    DspLog.Warn("gift item missing: " + id);
                    continue;
                }
                DspStock.Place(it, what, owned: true);
            }
        }

        /// <summary>
        /// 挂一个玩家选项：点击后立刻解除 dismissable 锁、跑动作（发东西/动账/记标记），
        /// 再播芙蕾雅的回复，最后直接遣散离场。
        ///
        /// 两条防卡死铁律：
        ///   1. 玩家点完选项的当帧立刻把 c.dismissable = true（对齐原版 StoreClientListStory）：
        ///      哪怕遇到第三方模组改写对话节奏或手快跳过，玩家随时也能点打发/摇铃，绝不软锁存档；
        ///   2. 有回复时把遣散直接挂在最后一句的 endAction 上（不再套 CurrentClientLeave 二次协程）；
        ///      没回复时在选项回调里直接 LeaveSoon()，绝不把 endAction 挂在不会被显示的 pick 节点上。
        /// </summary>
        private static void AddChoiceRoute(StoreClient c, Dialogue last, string label, Action onTake, params string[] replies)
        {
            if (last == null) return;

            bool hasReplies = replies != null && replies.Length > 0;

            Dialogue pick = new Dialogue().SetText("PLAYER", label);
            Dialogue tail = pick;
            if (hasReplies)
            {
                for (int i = 0; i < replies.Length; i++)
                {
                    tail = tail.NextDialogue();
                    tail.SetText(Name, replies[i]);
                }
            }

            last.AddChoice(DirectoryMaster.Item("$"), "no choice", "", pick, () =>
            {
                try
                {
                    // 第一时间解除不可遣散锁，确保奖励发放后无论发生什么都不会把玩家困在柜台前
                    if (c != null) c.dismissable = true;
                    if (onTake != null) onTake();
                    if (!hasReplies) LeaveSoon();
                }
                catch (Exception e) { DspLog.Error("take choice failed", e); }
            });

            if (hasReplies)
            {
                tail.endActionDelay = DspHost.LingerSeconds;
                tail.SetEndAction(() =>
                {
                    if (c != null) c.dismissable = true;
                    DspHost.DismissCurrentClient(callNextWhenPossible: false);
                });
            }
        }

        /// <summary>
        /// 选项之后没有台词时让客户自己离场（等价于有台词版本 endAction 的效果）。
        /// 剧情客户 dismissable = false，漏了这一拍就等于把存档锁死。
        /// </summary>
        private static void LeaveSoon()
        {
            DialogUIManager ui = DialogUIManager.Instance;
            if (ui != null)
            {
                ui.CurrentClientLeave(1.2f);
                return;
            }
            // 极端情况下 UI 不在：直接走原版遣散，绝不让客户永远钉在柜台上。
            DspHost.DismissCurrentClient(callNextWhenPossible: false);
        }

        // ---- B2 义眼过热与同行考察 ------------------------------------------

        private static StoreClient CreateScrap()
        {
            StoreClient c = NewDialogueClient(ClientScrap);
            Dialogue last = FreyaClients.SayMain(c,
                "借你这儿站一会儿，右眼散热刚重启，还有点发晕。",
                "上次那把枪你处理得挺干净，没在街区留什么记录。",
                "我以前在上层研发中心带测试，最看不得好枪被外行糟蹋。",
                "这几个是工坊换下来的好零件，放我那儿也是吃灰，送你了。",
                "等你把正规军火许可办下来，咱们再聊长期合作的事。");

            AddChoiceRoute(c, last, "[收下零件]", () =>
            {
                Gift("match_barrel", 1, "B2 match_barrel");
                Gift("gun_part", 2, "B2 gun_part");
                DspLog.Info("story B2 scraps -> " + DspStock.Summary());
            }, "不用客气，先把店里的生意跑顺了再说。");

            c.CompleteClientCreation();
            return c;
        }

        // ---- B4 首单验收 ----------------------------------------------------

        /// <summary>B4 随机枪械：原版既有成品枪，基础价值 120~310。</summary>
        private static readonly string[] B4GunPool =
        {
            "revolver", "heavy_handmade_pistol", "shotgun", "handmade_pistol",
        };

        /// <summary>B4 预装到枪上的配件，一个槽位一件（同槽第二个会被原版 TryAcceptAllOrDestroy 直接销毁）。</summary>
        private static readonly string[] B4MountPool =
        {
            "compensator", "rds", "laser2", "mag_22_high", "match_barrel",
        };

        /// <summary>B4 散装赠送的高级配件（玩家可以自己装到别的枪上）。</summary>
        private static readonly string[] B4ExtraPool =
        {
            "trigger_group", "ammo_display", "grip_gel", "internal_springs_improved", "silencer2",
        };

        private static StoreClient CreateFirstJob()
        {
            StoreClient c = NewDialogueClient(ClientFirstJob);
            Dialogue last;
            if (DspState.Has(FlagOrderDone))
            {
                last = FreyaClients.SayMain(c,
                    "上次交过来的定制枪，买家试射过了，手感很顺，打得也准。",
                    "按我的习惯，第一次合作我不抽成，多出来的利润全归你。",
                    "这把枪我照工坊标准调过导轨和扳机，配件都装齐了，留着当样品或者直接出手都行。",
                    "那组改良弹簧是我平时调枪用的，另外挑了几个零件一并给你。后面的单子按这个水准做。");
            }
            else
            {
                last = FreyaClients.SayMain(c,
                    "前阵子的单子没空接？没事，我这边不催人。",
                    "这把枪我照工坊标准调过了，配件装齐，你先拿去练手。",
                    "弹簧和挑出来的零件一并放这儿，等你腾出手了再接活也不迟。");
            }

            AddChoiceRoute(c, last, "[收下整组调校套件]", () =>
            {
                GiftB4Kit();
            },
                "别急着谢，成色对得上我才调这个档次。",
                "下一单还是这个水准，我照价收。");

            c.CompleteClientCreation();
            return c;
        }

        /// <summary>
        /// B4 首单验收的谢礼：一把调校过的枪 + 改良弹簧 + 两件散装高级配件。
        /// 之前只送一件 unitValue 20 的改良弹簧，跟"首单验收"的分量完全不匹配。
        /// </summary>
        private static void GiftB4Kit()
        {
            GameItem gun = BuildTunedGun();
            if (gun != null) DspStock.Place(gun, "B4 tuned gun", owned: true);
            else DspLog.Warn("story B4: tuned gun unavailable, fallback to parts only");

            // 剧情道具：她"平时调枪用的"那组改良弹簧，必须给到。
            Gift("internal_springs_improved", 1, "B4 spring");

            string[] extra = PickDistinct(B4ExtraPool, 2);
            for (int i = 0; i < extra.Length; i++)
            {
                Gift(extra[i], 1, "B4 extra " + extra[i]);
            }

            DspLog.Info("story B4 kit -> " + DspStock.Summary());
        }

        /// <summary>造一把随机原版枪，按槽位逐件装配件（装不上的槽位会自己失败，不计数）。</summary>
        private static GameItem BuildTunedGun()
        {
            string id = B4GunPool[UnityEngine.Random.Range(0, B4GunPool.Length)];
            GameItem gun = null;
            try { gun = DspHost.TrySpawnItem(id); }
            catch (Exception e) { DspLog.Error("B4 gun lookup failed: " + id, e); }
            if (gun == null) return null;

            int fitted = 0;
            for (int i = 0; i < B4MountPool.Length && fitted < 3; i++)
            {
                string mod = B4MountPool[i];
                int before = CountChildren(gun);
                try { PreBuiltItemHelper.FitGunMod(gun, mod); }
                catch (Exception e) { DspLog.Warn("B4 fit " + mod + " rejected: " + e.Message); }
                if (CountChildren(gun) > before) fitted++;
            }
            try { GunHelper.UpdateCurrentGunStats(gun); }
            catch (Exception e) { DspLog.Error("B4 UpdateCurrentGunStats failed", e); }

            DspLog.Info("story B4 gun=" + id + " fitted=" + fitted);
            return gun;
        }

        private static int CountChildren(GameItem item)
        {
            if (item == null) return 0;
            var children = item.FindAllChildItems();
            return children == null ? 0 : children.Count;
        }

        /// <summary>从池子里不重复地抽 want 件。</summary>
        private static string[] PickDistinct(string[] pool, int want)
        {
            var rest = new List<string>(pool);
            var picked = new List<string>();
            while (rest.Count > 0 && picked.Count < want)
            {
                int i = UnityEngine.Random.Range(0, rest.Count);
                picked.Add(rest[i]);
                rest.RemoveAt(i);
            }
            return picked.ToArray();
        }

        // ---- B5 暗流 ·「宙斯」调校件中转（唯一的菱形节点）--------------------

        private static StoreClient CreateFavor()
        {
            StoreClient c = NewDialogueClient(ClientFavor);
            Dialogue last = FreyaClients.SayMain(c,
                "今天不谈生意。有箱不方便见光的东西，想先在你这儿藏几天。",
                "当年离开上层研发中心时，我把一块实验用的义眼核心留在了右眼里。",
                "东西好用，就是一高负荷就发烫。老上司刚借着报废的名义，帮我从冷库偷调了套散热零件。",
                "这批零件还挂着公司的资产编号，直接寄去我工坊，查账的马上就找上门。",
                "我想把假单子和铅封箱先寄存在你这儿避两天审查，等我把运单记录抹掉就来取，定金现在给。");

            AddChoiceRoute(c, last, "[帮她藏几天（收下 300₵ 定金）]", () =>
            {
                DspHost.Store?.ModCash(EscrowDeposit);
                DspState.Set(FlagHelped);

                GameItem briefing = DspBooks.Spawn(DspBooks.ZeusBriefing);
                if (briefing == null)
                {
                    briefing = PreBuiltItemHelper.CreateHandnote(
                        "「ZEUS-01」散热零件调拨单。\n封条别拆，记录清干净我就来取。—— F.C.",
                        "「ZEUS-01」内部调拨单", "后勤调度组", 2);
                }
                DspStock.Place(briefing, "B5 zeus briefing", owned: true);

                DspLog.Info("story B5 branch: helped, deposit=" + EscrowDeposit +
                    " -> " + DspStock.Summary());
            }, "谢了。定金和单子收好，封条别碰，等运单记录清完我就来结尾款。");

            AddChoiceRoute(c, last, "[拒绝，不想惹上层公司的麻烦]", () =>
            {
                DspState.Set(FlagRefused);
                DspLog.Info("story B5 branch: refused");
            },
                "理解，开当铺确实没必要去趟大公司的浑水。",
                "我改走外环中转仓多绕一圈就是了，不影响咱们平时合作。");

            c.CompleteClientCreation();
            return c;
        }

        // ---- B6A 守约清账 ---------------------------------------------------

        private static StoreClient CreateRecord()
        {
            StoreClient c = NewDialogueClient(ClientRecord);
            Dialogue last = FreyaClients.SayMain(c,
                "网上的货运记录昨晚全抹干净了，这几天没惹来安检找你麻烦吧？",
                "散热零件装上了，右眼总算不再动不动就发烫了。",
                "这是说好的尾款。另外这张工程部的备用门禁卡我用不上，留给你吧。");

            AddChoiceRoute(c, last, "[收下 500₵ 尾款和工程部门禁卡]", () =>
            {
                DspHost.Store?.ModCash(EscrowBalance);
                Gift("eng_keycard", 1, "B6A eng_keycard");
                DspLog.Info("story B6A paid " + EscrowBalance + " -> " + DspStock.Summary());
            }, "钱结清了。你这边嘴严、手脚也干净，跟你打交道省心。");

            c.CompleteClientCreation();
            return c;
        }

        // ---- B6B 独力解决 ---------------------------------------------------

        private static StoreClient CreateRecordNo()
        {
            StoreClient c = NewDialogueClient(ClientRecordNo);
            Dialogue last = FreyaClients.SayMain(c,
                "顺口跟你说一声，那套散热零件我已经从外环港口提回来了。",
                "多费了点周折，好在没出岔子，右眼过热的毛病总算彻底解决了。",
                "这根竞赛级枪管是顺路给你带的，以后有活咱们照常合作。");

            AddChoiceRoute(c, last, "[收下零件]", () =>
            {
                Gift("match_barrel", 1, "B6B match_barrel");
                DspLog.Info("story B6B parts -> " + DspStock.Summary());
            }, "这枪管是竞赛规格，能压住连续点射的散布。别浪费在杂牌枪上。");

            c.CompleteClientCreation();
            return c;
        }

        // ---- B7 尾声 · 长期合伙人 -------------------------------------------

        private static StoreClient CreateEpilogue()
        {
            StoreClient c = NewDialogueClient(ClientEpilogue);

            if (DspState.Has(FlagHelped))
            {
                Dialogue last = FreyaClients.SayMain(c,
                    "老上司刚给我发了消息，公司系统里最后一点跟我有关的记录也删干净了。",
                    "这颗均衡模组是我改右眼散热时顺手做出来的，比外面卖的工业货稳多了。",
                    "这把“裁决”照我自用枪的手感调过；芯片里是量产图纸，虽说挑材料，但跑外勤的买家很认它。",
                    "以后缺什么货随时打专线找我，老搭档。");

                AddChoiceRoute(c, last, "[收下“裁决”、打印芯片和模组]", () =>
                {
                    DspState.Set("b7");
                    GameItem module = FreyaModules.Create(3);   // 均衡模组
                    if (module != null) DspStock.Place(module, "B7 balanced module", owned: true);
                    GiftVerdictRevolver();
                    GiftReplicaChip();
                    DspLog.Info("story B7A gifts -> " + DspStock.Summary());
                },
                    "枪照我自用那把的手感调过。芯片里的图纸挑材料，但值这个价。",
                    "往后缺货就打专线，别绕远路。");
            }
            else
            {
                Dialogue last = FreyaClients.SayMain(c,
                    "公司那边的旧账总算彻底翻篇了，以后不用再提防查账的暗中盯着。",
                    "这颗均衡模组是我调设备顺手做的，再送你一枚“裁决”打印芯片。虽然挑材料，但防务买家很认。",
                    "以后店里缺货或者想接定制单，咱们照常合作就行。");

                AddChoiceRoute(c, last, "[收下打印芯片和模组]", () =>
                {
                    DspState.Set("b7");
                    GameItem module = FreyaModules.Create(3);   // 均衡模组
                    if (module != null) DspStock.Place(module, "B7 balanced module", owned: true);
                    GiftReplicaChip();
                    DspLog.Info("story B7B module + chip -> " + DspStock.Summary());
                }, "模组是均衡型的，什么枪上都不挑。芯片留着，早晚用得上。");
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
                    DspLog.Error("B7 fallback verdict revolver failed", e);
                }
            }
            if (gun == null)
            {
                DspLog.Warn("B7 verdict revolver unavailable");
                return;
            }
            DspStock.Place(gun, "B7 custom verdict revolver", owned: true);
        }

        /// <summary>B7 通关解锁赠送：3D打印机芯片（“裁决”制式左轮）。</summary>
        private static void GiftReplicaChip()
        {
            GameItem chip = FreyaWeapons.SpawnReplicaChip();
            if (chip == null)
            {
                DspLog.Warn("B7 verdict replica chip unavailable");
                return;
            }
            DspStock.Place(chip, "B7 verdict replica printer chip", owned: true);
        }
    }
}
