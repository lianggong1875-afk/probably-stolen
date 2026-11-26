using System;

namespace FreyaCornell
{
    /// <summary>
    /// 芙蕾雅的加密专线（7712）。
    ///
    /// 需求：通过她的电话订货 —— 固定枪械改装配件包、未改装的基础枪械，或通关后补订“裁决”制式左轮打印芯片。
    ///
    /// 机制（照原版 PhoneClientList.CreatePharma / PhoneDialogList.PharmaRegular 的套路）：
    ///   · PlayerStore.PhoneClientDict 是 public Dictionary&lt;long, StorePhoneClient&gt;，会被 ES3 存档
    ///   · PhoneClientList.DialogFuncs 是 public static，模组可以往里加自己的对话函数
    ///   · GetCallDialog() 按 dialogFuncId 取 DialogFuncs，取不到就返回 BugDialog
    ///   · 下单后 QueueFuturClient(送货客户, 1) 让次日有人上门送货
    ///   · UseService() 会把 state 设成 Cooldown、currentCooldown = cooldownDuration
    ///
    /// 三个必须处理的点：
    ///   1. StorePhoneClient 构造时 phoneState = NotResponding，而 ShownInPhoneBook() 只认
    ///      Cooldown/Regular **且 dialedBefore == true**。所以注册后要显式设成 Regular + dialedBefore。
    ///   2. GetLocalizedDisplayName() 走 LocHelper.GetLocalizedClientName(locID)，模组写不进 StringTable，
    ///      所以 displayName 由 FreyaLocalization 的补丁接管（见 LocHelperGetLocalizedClientNamePatch）。
    ///   3. 号码是 B3 见面时给的名片，所以解锁条件是 gate_intro（旧存档按 gate &amp;&amp; step>=3 兜底），
    ///      不能只看 met_story —— 否则 B1 刚见第一面电话簿里就莫名其妙多出她的号码。
    ///
    /// 分支优先级（顺序不能换）：
    ///   许可证被撤（!IsGateOpen()） &gt; 冷却中 &gt; 正常订货
    /// 旧版三个分支都没写，冷却期变成无限刷货，许可证被吊销了也照常下单。
    /// </summary>
    internal static class FreyaPhone
    {
        // 号码/短名/locID/冷却天数 的参数本体在 FreyaCharacter.cs（多角色化时改那边）。
        internal const long Number = FreyaCharacterDef.PhoneNumber;
        internal const string DialogFuncId = FreyaCharacterDef.PhoneDialogFuncId;
        internal const string LocId = FreyaCharacterDef.LocId;

        /// <summary>下单后几天能再订。</summary>
        private const int CooldownDays = FreyaCharacterDef.PhoneCooldownDays;

        private const string Name = FreyaCharacterDef.ShortName;   // 电话里就用名，和通讯录一致

        internal static void EnsureRegistered()
        {
            try
            {
                PlayerStore store = PlayerStore.Instance;
                if (store == null || store.PhoneClientDict == null) return;

                // 号码是见面时给的名片：B3 收下名片之后才该出现在电话簿里。
                if (!IsUnlocked()) return;

                RegisterDialogFunc();

                StorePhoneClient client;
                if (!store.PhoneClientDict.TryGetValue(Number, out client) || client == null)
                {
                    client = new StorePhoneClient
                    {
                        displayName = Name,
                        locID = LocId,
                        dialogFuncId = DialogFuncId,
                        phoneClientType = StorePhoneClient.PhoneClientType.Supplier,
                        cooldownDuration = CooldownDays,
                        currentCooldown = 0,
                        // 见类注释 1：不改这两项，号码永远不会出现在电话簿里
                        phoneState = StorePhoneClient.PhoneState.Regular,
                        dialedBefore = true,
                    };
                    store.PhoneClientDict[Number] = client;
                    FreyaLog.Info("phone client registered: " + Number + " (" + DialogFuncId + ")");
                }
                else
                {
                    // 自愈：老存档里的条目可能缺字段，或停在 NotResponding
                    bool healed = false;
                    if (client.dialogFuncId != DialogFuncId) { client.dialogFuncId = DialogFuncId; healed = true; }
                    if (client.locID != LocId) { client.locID = LocId; healed = true; }
                    if (!client.dialedBefore) { client.dialedBefore = true; healed = true; }
                    if (client.cooldownDuration != CooldownDays) { client.cooldownDuration = CooldownDays; healed = true; }
                    if (client.phoneState == StorePhoneClient.PhoneState.NotResponding ||
                        client.phoneState == StorePhoneClient.PhoneState.None)
                    {
                        client.phoneState = StorePhoneClient.PhoneState.Regular;
                        healed = true;
                    }
                    if (healed) FreyaLog.Info("phone client fields healed (" + Number + ")");
                }
            }
            catch (Exception e) { FreyaLog.Error("FreyaPhone.EnsureRegistered failed", e); }
        }

        /// <summary>
        /// 名片是否已经到手。gate_intro 是正路；
        /// 旧存档（v0.4 及以前）没有这个 flag，只要许可证已开且剧情已过 B3 就补认。
        /// </summary>
        private static bool IsUnlocked()
        {
            if (FreyaState.Has(FreyaGateIntro.FlagGateIntro)) return true;
            bool legacy = FreyaModCore.IsGateOpen() && FreyaStory.Step >= 3;
            if (legacy) FreyaState.Set(FreyaGateIntro.FlagGateIntro);
            return legacy;
        }

        private static void RegisterDialogFunc()
        {
            try
            {
                // DialogFuncs 是 public static Dictionary，Add 语义；已存在就覆盖，保证热重载后指向新实例
                PhoneClientList.DialogFuncs[DialogFuncId] = CreateDialog;
            }
            catch (Exception e) { FreyaLog.Error("FreyaPhone register dialog failed", e); }
        }

        /// <summary>拨通后的对话：一个 hub，两个常规订货选项 + 通关后补订芯片 + 挂断。</summary>
        private static Dialogue CreateDialog(StorePhoneClient client)
        {
            try
            {
                // ---- 分支一：枪械许可证被治安部冻结，货先扣在仓里不发
                if (!FreyaModCore.IsGateOpen())
                {
                    return SingleLine("治安部冻结了你的军火许可吧？合规审查解除前货我先替你扣在仓里，恢复资质再拨专线。");
                }

                // ---- 分支二：上一批还在排产备料（Service UseService 之后进入 Cooldown）
                if (client != null &&
                    (client.phoneState == StorePhoneClient.PhoneState.Cooldown || client.currentCooldown > 0))
                {
                    return SingleLine("上一批物资还在排产备料，工坊这边工位满了，过两天再拨过来吧。");
                }

                // ---- 分支三：正常订货
                Dialogue greeting = new Dialogue();
                Dialogue hub = new Dialogue();
                // hub 必须有非空文本（选择节点本身也是一句话），
                // 否则 DialoguePhoneUIManager 那边没有可显示的内容。
                hub.SetText(Name, "店里要补哪一类货？");
                greeting.SetText(Name, "我是芙蕾雅，通讯线路是加密的。").SetNextDialogue(hub);

                Dialogue orderMods = new Dialogue();
                orderMods.SetText("PLAYER", "[订购枪械改装配件包]");
                Dialogue orderGun = new Dialogue();
                orderGun.SetText("PLAYER", "[订购未改装的原厂底枪]");
                Dialogue quit = new Dialogue();
                quit.SetText("PLAYER", "[挂断电话]");

                hub.AddChoice(DirectoryMaster.Item("$"), "", "", orderMods, () =>
                {
                    PlaceOrder(client, FreyaCourier.Payload.Mods, orderMods,
                        "记下了，配件装箱封签后明天派外勤送到你柜台。");
                });

                hub.AddChoice(DirectoryMaster.Item("$"), "", "", orderGun, () =>
                {
                    PlaceOrder(client, FreyaCourier.Payload.BareGun, orderGun,
                        "收到，挑两把序列号干净的原厂底枪，明天派外勤送过去。");
                });

                // 完成全部七拍剧情线（story_step >= 7 或已标记 b7）后，开放补订“裁决”制式左轮 3D 打印芯片选项（方便旧档解锁或多台打印机并行投产）
                if (FreyaStory.Step >= 7 || FreyaState.Has("b7"))
                {
                    Dialogue orderChip = new Dialogue();
                    orderChip.SetText("PLAYER", "[申领“裁决”制式左轮打印芯片]");
                    hub.AddChoice(DirectoryMaster.Item("$"), "", "", orderChip, () =>
                    {
                        PlaceOrder(client, FreyaCourier.Payload.ReplicaChip, orderChip,
                            "“裁决”制式版的加密打印芯片我再给你烧录一枚备用，明天派外勤一并送过去。");
                    });
                }

                hub.AddChoice(DirectoryMaster.Item("$"), "", "", quit, () =>
                {
                    quit.NextDialogue().SetText(Name, "好，有事再打这个号。").SetEndAction(HangUp);
                });

                if (PhoneUIManager.Instance != null && PhoneUIManager.Instance.isQuickDialCall)
                {
                    return hub;   // 电话簿里点人直拨，跳过开场白
                }
                return greeting;
            }
            catch (Exception e)
            {
                FreyaLog.Error("FreyaPhone.CreateDialog failed", e);
                return PhoneDialogList.BugDialog();
            }
        }

        /// <summary>
        /// 排一单工坊外勤。已经挂着一单未送达的货时不再排 —— 否则同一天能叠出好几个送货员。
        /// </summary>
        private static void PlaceOrder(StorePhoneClient client, FreyaCourier.Payload payload,
            Dialogue host, string successLine)
        {
            try
            {
                if (FreyaCourier.HasPending())
                {
                    host.NextDialogue()
                        .SetText(Name, "上一单外勤已经在派送途中了，等签收完再下新单。")
                        .SetEndAction(HangUp);
                    FreyaLog.Info("phone order skipped: a delivery is already pending");
                    return;
                }

                if (client != null) client.UseService();
                PlayerStore.Instance.QueueFuturClient(FreyaCourier.ClientId, 1);
                FreyaCourier.SetPending(payload);
                host.NextDialogue().SetText(Name, successLine).SetEndAction(HangUp);
            }
            catch (Exception e)
            {
                FreyaLog.Error("FreyaPhone.PlaceOrder failed", e);
                host.NextDialogue().SetText(Name, "线路有点杂音，稍后再打一次。").SetEndAction(HangUp);
            }
        }

        private static Dialogue SingleLine(string line)
        {
            return new Dialogue().SetText(Name, line).SetEndAction(HangUp);
        }

        private static void HangUp()
        {
            try
            {
                if (PhoneUIManager.Instance != null) PhoneUIManager.Instance.OnPhoneDialogEnd();
            }
            catch (Exception e) { FreyaLog.Error("FreyaPhone.HangUp failed", e); }
        }
    }
}
