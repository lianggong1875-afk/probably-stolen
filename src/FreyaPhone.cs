using System;
using HarmonyLib;

namespace DeepSpacePawn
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
    ///      所以 displayName 由 DspLocalization 的补丁接管（见 LocHelperGetLocalizedClientNamePatch）。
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
        internal const long Number = FreyaDef.PhoneNumber;
        internal const string DialogFuncId = FreyaDef.PhoneDialogFuncId;
        internal const string LocId = FreyaDef.LocId;

        /// <summary>下单后几天能再订。</summary>
        private const int CooldownDays = FreyaDef.PhoneCooldownDays;

        private const string Name = FreyaDef.ShortName;   // 电话里就用名，和通讯录一致
        private const string KeyPhoneCooldown = "freya_phone_cd";
        private static StorePhoneClient _detachedForSave;
        private static int _restoreFailures;

        internal static void DetachForSave()
        {
            // 上一次没写回去的暂存不能在这里抹掉：清空只在 RestoreAfterSave 确认写回字典之后发生。
            PlayerStore store = DspHost.Store;
            if (store == null || store.PhoneClientDict == null) return;
            StorePhoneClient client;
            if (store.PhoneClientDict.TryGetValue(Number, out client) && client != null)
            {
                DspState.SetValue(KeyPhoneCooldown, client.currentCooldown);
                _detachedForSave = client;
                store.PhoneClientDict.Remove(Number);
            }
        }

        internal static void RestoreAfterSave()
        {
            if (_detachedForSave == null) return;
            PlayerStore store = DspHost.Store;
            if (store != null && store.PhoneClientDict != null)
                store.PhoneClientDict[Number] = _detachedForSave;

            bool restored = store != null
                            && store.PhoneClientDict != null
                            && store.PhoneClientDict.ContainsKey(Number);
            if (restored)
            {
                _detachedForSave = null;
                _restoreFailures = 0;
                return;
            }

            _restoreFailures++;
            if (_restoreFailures == 2)
                DspLog.Warn("freya phone restore failed twice in a row, kept in memory for the next save");
        }

        internal static void EnsureRegistered()
        {
            try
            {
                PlayerStore store = DspHost.Store;
                if (store == null || store.PhoneClientDict == null) return;

                // 号码是见面时给的名片：B3 收下名片之后才该出现在电话簿里。
                if (!IsUnlocked()) return;

                RegisterDialogFunc();

                StorePhoneClient client;
                if (!store.PhoneClientDict.TryGetValue(Number, out client) || client == null)
                {
                    int savedCd = Math.Max(0, DspState.GetValue(KeyPhoneCooldown, 0));
                    client = new StorePhoneClient
                    {
                        displayName = Name,
                        locID = LocId,
                        dialogFuncId = DialogFuncId,
                        // 原版 PhoneUIManager 对 Supplier 在下层区声望 LLAVOIDED(-80) 以下直接忙音，
                        // 芙蕾雅是上层枪械工坊，标 None 免得被下层区声望连坐成无人接听。
                        phoneClientType = StorePhoneClient.PhoneClientType.None,
                        cooldownDuration = CooldownDays,
                        currentCooldown = savedCd,
                        // 见类注释 1：不改这两项，号码永远不会出现在电话簿里
                        phoneState = savedCd > 0 ? StorePhoneClient.PhoneState.Cooldown : StorePhoneClient.PhoneState.Regular,
                        dialedBefore = true,
                    };
                    store.PhoneClientDict[Number] = client;
                    DspLog.Info("phone client registered: " + Number + " (" + DialogFuncId + ", cd=" + savedCd + ")");
                }
                else
                {
                    // 自愈：老存档里的条目可能缺字段、停在 NotResponding，或仍标着 Supplier
                    bool healed = false;
                    if (client.phoneClientType == StorePhoneClient.PhoneClientType.Supplier)
                    { client.phoneClientType = StorePhoneClient.PhoneClientType.None; healed = true; }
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
                    if (healed) DspLog.Info("phone client fields healed (" + Number + ")");
                }
            }
            catch (Exception e) { DspLog.Error("FreyaPhone.EnsureRegistered failed", e); }
        }

        /// <summary>
        /// 名片是否已经到手。gate_intro 是正路；
        /// 旧存档（v0.4 及以前）没有这个 flag，只要许可证已开且剧情已过 B3 就补认。
        /// </summary>
        private static bool IsUnlocked()
        {
            if (DspState.Has(FreyaGateIntro.FlagGateIntro)) return true;
            bool legacy = DspCore.IsGateOpen() && FreyaStory.Step >= 3;
            if (legacy) DspState.Set(FreyaGateIntro.FlagGateIntro);
            return legacy;
        }

        private static void RegisterDialogFunc()
        {
            try
            {
                // DialogFuncs 是 public static Dictionary，Add 语义；已存在就覆盖，保证热重载后指向新实例
                PhoneClientList.DialogFuncs[DialogFuncId] = CreateDialog;
            }
            catch (Exception e) { DspLog.Error("FreyaPhone register dialog failed", e); }
        }

        /// <summary>拨通后的对话：一个 hub，两个常规订货选项 + 通关后补订芯片 + 挂断。</summary>
        private static Dialogue CreateDialog(StorePhoneClient client)
        {
            try
            {
                // ---- 分支一：枪械许可证被治安部冻结，货先扣在仓里不发
                if (!DspCore.IsGateOpen())
                {
                    return SingleLine("治安部把你军火许可冻了吧？解禁审查通过前货先存我仓里，解冻了再打给我。");
                }

                // ---- 分支二：上一批还在排产备料（Service UseService 之后进入 Cooldown）
                if (client != null &&
                    (client.phoneState == StorePhoneClient.PhoneState.Cooldown || client.currentCooldown > 0))
                {
                    return SingleLine("上批货还在赶工呢，工坊这两天排满了，过两天再打吧。");
                }

                // ---- 分支三：正常订货
                Dialogue greeting = new Dialogue();
                Dialogue hub = new Dialogue();
                // hub 必须有非空文本（选择节点本身也是一句话），
                // 否则 DialoguePhoneUIManager 那边没有可显示的内容。
                hub.SetText(Name, "说吧，店里缺什么货？");
                greeting.SetText(Name, "芙蕾雅。线路加密了，直接说。").SetNextDialogue(hub);

                Dialogue orderMods = new Dialogue();
                orderMods.SetText("PLAYER", "[订购枪械改装配件包]");
                Dialogue orderGun = new Dialogue();
                orderGun.SetText("PLAYER", "[订购原厂底枪]");
                Dialogue quit = new Dialogue();
                quit.SetText("PLAYER", "[挂断电话]");

                hub.AddChoice(DirectoryMaster.Item("$"), "", "", orderMods, () =>
                {
                    PlaceOrder(client, FreyaCourier.Payload.Mods, orderMods,
                        "记下了，配件打好包贴上封条，明天让跑腿的给你送过去。");
                });

                hub.AddChoice(DirectoryMaster.Item("$"), "", "", orderGun, () =>
                {
                    PlaceOrder(client, FreyaCourier.Payload.BareGun, orderGun,
                        "收到，我挑两把来路干净的原厂底枪，明天派人送过去。");
                });

                // 完成全部七拍剧情线（story_step >= 7 或已标记 b7）后，开放补订“裁决”制式左轮 3D 打印芯片选项（方便旧档解锁或多台打印机并行投产）
                if (FreyaStory.Step >= 7 || DspState.Has("b7"))
                {
                    Dialogue orderChip = new Dialogue();
                    orderChip.SetText("PLAYER", "[再要一枚“裁决”打印芯片]");
                    hub.AddChoice(DirectoryMaster.Item("$"), "", "", orderChip, () =>
                    {
                        PlaceOrder(client, FreyaCourier.Payload.ReplicaChip, orderChip,
                            "行，我再给你拷一枚“裁决”的打印芯片备用，明天一起让人送过去。");
                    });
                }

                hub.AddChoice(DirectoryMaster.Item("$"), "", "", quit, () =>
                {
                    quit.NextDialogue().SetText(Name, "行，有事再打这个号。").SetEndAction(HangUp);
                });

                if (PhoneUIManager.Instance != null && PhoneUIManager.Instance.isQuickDialCall)
                {
                    return hub;   // 电话簿里点人直拨，跳过开场白
                }
                return greeting;
            }
            catch (Exception e)
            {
                DspLog.Error("FreyaPhone.CreateDialog failed", e);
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
                        .SetText(Name, "上一单已经在路上了，签收完再下新的吧。")
                        .SetEndAction(HangUp);
                    DspLog.Info("phone order skipped: a delivery is already pending");
                    return;
                }

                if (client != null) client.UseService();
                PlayerStore store = DspHost.Store;
                if (store != null)
                {
                    // 单一事实源调度：清理 futureQueue 残留，由次日开店的 EnsurePendingQueued 按 dueDay 直接排在队首
                    DspVisitorKit.RemoveFromFutureQueue(store, FreyaCourier.ClientId);
                }
                FreyaCourier.SetPending(payload, DspHost.Day(0) + 1);
                host.NextDialogue().SetText(Name, successLine).SetEndAction(HangUp);
            }
            catch (Exception e)
            {
                DspLog.Error("FreyaPhone.PlaceOrder failed", e);
                host.NextDialogue().SetText(Name, "信号有点差，过会儿再打吧。").SetEndAction(HangUp);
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
            catch (Exception e) { DspLog.Error("FreyaPhone.HangUp failed", e); }
        }
    }

    /// <summary>
    /// 打开电话簿前补一次 7712/7721/7734：存盘剥离窗口或恢复失败留下的空档，一开电话簿就自愈。
    /// 必须放 Prefix，原版 PhoneBookUIManager.OpenUI 会先按字典重建列表。
    /// </summary>
    [HarmonyPatch(typeof(PhoneBookUIManager), "OpenUI", new Type[0])]
    internal static class DspPhoneBookEnsurePatch
    {
        private static void Prefix()
        {
            try
            {
                FreyaPhone.EnsureRegistered();
                DspVisitorPhones.EnsureAllRegistered();
            }
            catch (Exception e) { DspLog.Error("dsp phonebook ensure failed", e); }
        }
    }

    /// <summary>
    /// 拿起电话前补一次 7712/7721/7734，覆盖不开电话簿直接手拨数字的场景。
    /// </summary>
    [HarmonyPatch(typeof(PhoneUIManager), "OpenUI", new Type[0])]
    internal static class DspPhoneOpenEnsurePatch
    {
        private static void Prefix()
        {
            try
            {
                FreyaPhone.EnsureRegistered();
                DspVisitorPhones.EnsureAllRegistered();
            }
            catch (Exception e) { DspLog.Error("dsp phone open ensure failed", e); }
        }
    }
}
