using System;
using System.Collections.Generic;

namespace DeepSpacePawn
{
    /// <summary>
    /// 额外角色（伞萝萝 7721 / 塞壬 7734）私人电话系统：
    ///   · 首次上门见面发名片后解锁，自动进入电话簿；
    ///   · 拨通后可预约她们**明天以卖家形态带货上门**（QueueFuturClient(..., 1)）；
    ///   · 预约成功后进入整整一周（7 天）冷却；
    ///   · 写盘前经 SaveGame/InitialSave Prefix 临时剥离、易失冷却存入各自 DspState、Finalizer 还原（卸载零残留）。
    /// </summary>
    internal static class DspVisitorPhones
    {
        private const string KeyPhoneCooldown = "phone_cd";
        private const string KeyPendingSellDay = "pending_sell_day";

        internal sealed class PhoneSpec
        {
            internal long Number;
            internal string DisplayName;
            internal string LocId;
            internal string DialogFuncId;
            internal string StateKey;
            internal string SellClientId;
            internal int CooldownDays;
            internal string[] GreetingLines;
            internal string OptionLabel;
            internal string[] ConfirmLines;
            internal string[] CooldownLines;
            internal string[] AlreadyBookedLines;
            internal string[] HangupLines;
        }

        private static readonly PhoneSpec[] Specs =
        {
            new PhoneSpec
            {
                Number = ShuangluoluoDef.PhoneNumber,
                DisplayName = ShuangluoluoDef.ShortName,
                LocId = ShuangluoluoDef.PhoneLocId,
                DialogFuncId = ShuangluoluoDef.PhoneDialogFuncId,
                StateKey = ShuangluoluoDef.StateKey,
                SellClientId = Shuangluoluo.SellClientId,
                CooldownDays = ShuangluoluoDef.PhoneCooldownDays,
                GreetingLines = new[]
                {
                    "喂喂，老板好呀！找窝是想约明天清仓吗？OwO",
                    "滴——接通辣！老板货架又空啦，要窝明天背箱子下来补货不？",
                    "哈喽老板！窝刚好又攒了一波杂货和清仓箱，明天带去给你挑挑？=v=",
                },
                OptionLabel = "[约她明天带货上门清仓]",
                ConfirmLines = new[]
                {
                    "好耶！窝今晚把杂货和箱子塞进背包，明天一早就背过去！",
                    "收到收到！万能卡和清仓箱都给你带上，明天开门见！OwO",
                },
                CooldownLines = new[]
                {
                    "呜……背包才刚清空没几天呢，里头空空如也！等窝再攒满一周货好不好 QAQ",
                    "才刚背过一趟啦，上层清仓箱凑一批也要一周呢，下周再打给窝叭 QvQ",
                },
                AlreadyBookedLines = new[]
                {
                    "已经约好明天过去啦！老板记得把柜台腾点空位出来放箱子哦 OvO",
                    "别急别急，包都打包放门口了，明天开门就背过去！",
                },
                HangupLines = new[]
                {
                    "那回头见辣，老板拜拜！",
                    "好哒，想看货随时再打 7721 找窝，拜拜 OwO",
                },
            },
            new PhoneSpec
            {
                Number = SirenDef.PhoneNumber,
                DisplayName = SirenDef.ShortName,
                LocId = SirenDef.PhoneLocId,
                DialogFuncId = SirenDef.PhoneDialogFuncId,
                StateKey = SirenDef.StateKey,
                SellClientId = Siren.SellClientId,
                CooldownDays = SirenDef.PhoneCooldownDays,
                GreetingLines = new[]
                {
                    "塞壬。有话直说，缺滤芯还是设备？",
                    "接通了。手头刚好清出一批净水耗材，明天带过去？",
                    "塞壬。下层的水又喝不下去了？要我明天送一趟设备吗。",
                },
                OptionLabel = "[约她明天带净水货品上门]",
                ConfirmLines = new[]
                {
                    "行，滤芯、净水片和设备我凑齐，明天带过去。价钱照旧。",
                    "记下了。今晚装箱，明天开门送过去，柜台留够空位。",
                },
                CooldownLines = new[]
                {
                    "才刚送过一趟，再调一批得等满七天，下周再打。",
                    "上层那边的货还在周转，凑齐得一周，过几天再联系。",
                },
                AlreadyBookedLines = new[]
                {
                    "排在明天了，不用重复确认。明天柜台见。",
                    "箱子已经封好了，明天开门准时到。",
                },
                HangupLines = new[]
                {
                    "没事我挂了。",
                    "缺东西再拨这个号，先这样。",
                },
            },
        };

        private static readonly Dictionary<long, StorePhoneClient> _detachedForSave =
            new Dictionary<long, StorePhoneClient>();

        internal static bool TryGetLocalizedName(string locKey, out string name)
        {
            for (int i = 0; i < Specs.Length; i++)
            {
                if (Specs[i].LocId == locKey)
                {
                    name = Specs[i].DisplayName;
                    return true;
                }
            }
            name = null;
            return false;
        }

        internal static void EnsureAllRegistered()
        {
            for (int i = 0; i < Specs.Length; i++)
                EnsureRegistered(Specs[i]);
        }

        internal static void UnlockFor(long number)
        {
            for (int i = 0; i < Specs.Length; i++)
            {
                if (Specs[i].Number == number)
                {
                    EnsureRegistered(Specs[i]);
                    return;
                }
            }
        }

        private static void EnsureRegistered(PhoneSpec spec)
        {
            try
            {
                PlayerStore store = DspHost.Store;
                if (store == null || store.PhoneClientDict == null) return;
                if (!DspState.Has(spec.StateKey, DspVisitorKit.FlagMet)) return;

                PhoneSpec captured = spec;
                PhoneClientList.DialogFuncs[spec.DialogFuncId] = client => CreateDialog(captured, client);

                StorePhoneClient entry;
                if (!store.PhoneClientDict.TryGetValue(spec.Number, out entry) || entry == null)
                {
                    int savedCd = Math.Max(0, DspState.GetValue(spec.StateKey, KeyPhoneCooldown, 0));
                    entry = new StorePhoneClient
                    {
                        displayName = spec.DisplayName,
                        locID = spec.LocId,
                        dialogFuncId = spec.DialogFuncId,
                        // 原版 PhoneUIManager 对 Supplier 在下层区声望 LLAVOIDED(-80) 以下直接忙音，
                        // 伞萝萝与塞壬都不是原版下层区供应商体系里的人，标 None 免得被连坐。
                        phoneClientType = StorePhoneClient.PhoneClientType.None,
                        cooldownDuration = spec.CooldownDays,
                        currentCooldown = savedCd,
                        phoneState = savedCd > 0 ? StorePhoneClient.PhoneState.Cooldown : StorePhoneClient.PhoneState.Regular,
                        dialedBefore = true,
                    };
                    store.PhoneClientDict[spec.Number] = entry;
                    DspLog.Info("visitor phone registered: " + spec.Number + " (" + spec.DisplayName + ", cd=" + savedCd + ")");
                }
                else
                {
                    if (entry.phoneClientType == StorePhoneClient.PhoneClientType.Supplier)
                        entry.phoneClientType = StorePhoneClient.PhoneClientType.None;
                    if (entry.dialogFuncId != spec.DialogFuncId) entry.dialogFuncId = spec.DialogFuncId;
                    if (entry.locID != spec.LocId) entry.locID = spec.LocId;
                    if (!entry.dialedBefore) entry.dialedBefore = true;
                    if (entry.cooldownDuration != spec.CooldownDays) entry.cooldownDuration = spec.CooldownDays;
                    if (entry.phoneState == StorePhoneClient.PhoneState.NotResponding
                        || entry.phoneState == StorePhoneClient.PhoneState.None)
                    {
                        entry.phoneState = StorePhoneClient.PhoneState.Regular;
                    }
                }
            }
            catch (Exception e) { DspLog.Error("DspVisitorPhones.EnsureRegistered failed (" + spec.Number + ")", e); }
        }

        internal static void DetachForSave()
        {
            // 上一次没写回去的暂存不能在这里清掉，只在 RestoreAfterSave 确认写回字典后才移除。
            PlayerStore store = DspHost.Store;
            if (store == null || store.PhoneClientDict == null) return;
            for (int i = 0; i < Specs.Length; i++)
            {
                PhoneSpec spec = Specs[i];
                StorePhoneClient entry;
                if (store.PhoneClientDict.TryGetValue(spec.Number, out entry) && entry != null)
                {
                    DspState.SetValue(spec.StateKey, KeyPhoneCooldown, entry.currentCooldown);
                    _detachedForSave[spec.Number] = entry;
                    store.PhoneClientDict.Remove(spec.Number);
                }
            }
        }

        internal static void RestoreAfterSave()
        {
            if (_detachedForSave.Count == 0) return;
            PlayerStore store = DspHost.Store;
            if (store == null || store.PhoneClientDict == null) return;

            List<long> restored = null;
            foreach (KeyValuePair<long, StorePhoneClient> kv in _detachedForSave)
            {
                store.PhoneClientDict[kv.Key] = kv.Value;
                if (store.PhoneClientDict.ContainsKey(kv.Key))
                {
                    if (restored == null) restored = new List<long>();
                    restored.Add(kv.Key);
                }
            }
            if (restored != null)
            {
                for (int i = 0; i < restored.Count; i++)
                    _detachedForSave.Remove(restored[i]);
            }
        }

        /// <summary>该访客当前是否挂着一笔已到约定日的电话预约卖货单（用于区分电话预约台词与首见台词）。</summary>
        internal static bool IsPhoneBookedSellPending(string stateKey)
        {
            int bookedDay = DspState.GetValue(stateKey, KeyPendingSellDay, -1);
            return bookedDay > 0;
        }

        /// <summary>访客卖家真正上柜台交货后清除预约待单标记。</summary>
        internal static void MarkBookedSellArrived(string stateKey)
        {
            if (DspState.GetValue(stateKey, KeyPendingSellDay, -1) > 0)
            {
                DspState.SetValue(stateKey, KeyPendingSellDay, -1);
            }
        }

        /// <summary>
        /// 每日开店兜底：若昨天预约的次日卖货到了约定日（day >= bookedDay）却尚未入队
        /// （例如前一日压在队尾被提前打烊清掉），直接优先插位补排，防止白耗 7 天冷却却不见人。
        /// </summary>
        internal static void EnsurePendingDeliveries(StoreClientManager manager, int day)
        {
            if (manager == null || day < 1) return;
            PlayerStore store = DspHost.Store;
            for (int i = 0; i < Specs.Length; i++)
            {
                PhoneSpec spec = Specs[i];
                int bookedDay = DspState.GetValue(spec.StateKey, KeyPendingSellDay, -1);
                if (bookedDay <= 0 || day < bookedDay) continue;

                DspVisitorKit.RemoveFromFutureQueue(store, spec.SellClientId);
                if (DspVisitorKit.IsAtCounter(spec.SellClientId)
                    || DspVisitorKit.IsAlreadyQueued(manager, spec.SellClientId, spec.SellClientId))
                {
                    continue;
                }

                StoreClient seller = StoreClientListDict.CreateStoreClient(spec.SellClientId);
                if (seller == null) continue;
                manager.AddNextClient(seller);
                DspLog.Info("visitor phone booked seller prioritized at front: " + spec.SellClientId + " (day=" + day + ", booked=" + bookedDay + ")");
            }
        }

        private static Dialogue CreateDialog(PhoneSpec spec, StorePhoneClient client)
        {
            try
            {
                int today = DspHost.Day(0);
                int bookedDay = DspState.GetValue(spec.StateKey, KeyPendingSellDay, -1);
                if (bookedDay > 0 && bookedDay >= today)
                    return SingleLine(spec.DisplayName, DspVisitorKit.Pick(spec.AlreadyBookedLines));

                if (client != null
                    && (client.phoneState == StorePhoneClient.PhoneState.Cooldown || client.currentCooldown > 0))
                {
                    return SingleLine(spec.DisplayName, DspVisitorKit.Pick(spec.CooldownLines));
                }

                Dialogue hub = new Dialogue().SetText(spec.DisplayName, DspVisitorKit.Pick(spec.GreetingLines));
                Dialogue optBook = new Dialogue().SetText("PLAYER", spec.OptionLabel);
                optBook.SetNextDialogue(
                    new Dialogue().SetText(spec.DisplayName, DspVisitorKit.Pick(spec.ConfirmLines)).SetEndAction(HangUp));
                Dialogue optQuit = new Dialogue().SetText("PLAYER", "[挂断电话]");
                optQuit.SetNextDialogue(
                    new Dialogue().SetText(spec.DisplayName, DspVisitorKit.Pick(spec.HangupLines)).SetEndAction(HangUp));

                hub.AddChoice(DirectoryMaster.Item("$"), "", "", optBook, () =>
                {
                    try
                    {
                        PlayerStore store = DspHost.Store;
                        if (store != null)
                        {
                            // 单一事实源调度：清理 futureQueue 残留，由次日开店的 EnsurePendingDeliveries 按 bookedDay 直接排在队首
                            DspVisitorKit.RemoveFromFutureQueue(store, spec.SellClientId);
                        }
                        DspState.SetValue(spec.StateKey, KeyPendingSellDay, today + 1);
                        if (client != null) client.UseService();
                        DspState.SetValue(spec.StateKey, KeyPhoneCooldown, spec.CooldownDays);
                        DspLog.Info("visitor phone booked tomorrow seller: " + spec.SellClientId + " (due=" + (today + 1) + ", cd=" + spec.CooldownDays + "d)");
                    }
                    catch (Exception e) { DspLog.Error("visitor phone booking failed (" + spec.Number + ")", e); }
                });
                hub.AddChoice(DirectoryMaster.Item("$"), "", "", optQuit, () => { });
                return hub;
            }
            catch (Exception e)
            {
                DspLog.Error("visitor phone dialog failed (" + spec.Number + ")", e);
                return SingleLine(spec.DisplayName, DspVisitorKit.Pick(spec.HangupLines));
            }
        }

        private static Dialogue SingleLine(string speaker, string text)
        {
            return new Dialogue().SetText(speaker, text).SetEndAction(HangUp);
        }

        private static void HangUp()
        {
            try
            {
                if (PhoneUIManager.Instance != null) PhoneUIManager.Instance.OnPhoneDialogEnd();
            }
            catch (Exception e) { DspLog.Error("DspVisitorPhones.HangUp failed", e); }
        }
    }
}
