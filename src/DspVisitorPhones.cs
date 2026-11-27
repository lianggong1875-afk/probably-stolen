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
            internal string GreetingLine;
            internal string OptionLabel;
            internal string ConfirmLine;
            internal string CooldownLine;
            internal string AlreadyBookedLine;
            internal string HangupLine;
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
                GreetingLine = "喂喂，老板好呀！找窝是想让窝带背包里攒的货过去清仓吗？OwO",
                OptionLabel = "[约她明天带货上门清仓]",
                ConfirmLine = "好耶！那我今晚把材料、药品和上层杂货打包好，明天一早就背过去找老板估价辣！",
                CooldownLine = "呜……窝刚清完一轮背包，现在里面空空如也呢！等我再攒满一周货再来找老板玩叭 QAQ",
                AlreadyBookedLine = "已经约好明天过去清仓啦！老板记得把柜台腾点空位出来哦 OvO",
                HangupLine = "那回头见辣，老板拜拜！",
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
                GreetingLine = "塞壬。有话直说，需要我调一批净水设备和耗材过去吗？",
                OptionLabel = "[约她明天带净水货品上门]",
                ConfirmLine = "行，滤水器、试纸、药片和净水设备我都配齐，明天带去你店里。六七折老规矩。",
                CooldownLine = "这批刚清完，下一轮净水器材和耗材的调配要等满七天，下周再打吧。",
                AlreadyBookedLine = "货单已经排在明天了，不用重复确认。明天柜台见。",
                HangupLine = "没事我就先挂了。",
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
                        phoneClientType = StorePhoneClient.PhoneClientType.Supplier,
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
            _detachedForSave.Clear();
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
            PlayerStore store = DspHost.Store;
            if (store != null && store.PhoneClientDict != null)
            {
                foreach (KeyValuePair<long, StorePhoneClient> kv in _detachedForSave)
                    store.PhoneClientDict[kv.Key] = kv.Value;
            }
            _detachedForSave.Clear();
        }

        private static Dialogue CreateDialog(PhoneSpec spec, StorePhoneClient client)
        {
            try
            {
                int today = DspHost.Day(0);
                int bookedDay = DspState.GetValue(spec.StateKey, KeyPendingSellDay, -1);
                if (bookedDay > today)
                    return SingleLine(spec.DisplayName, spec.AlreadyBookedLine);

                if (client != null
                    && (client.phoneState == StorePhoneClient.PhoneState.Cooldown || client.currentCooldown > 0))
                {
                    return SingleLine(spec.DisplayName, spec.CooldownLine);
                }

                Dialogue hub = new Dialogue().SetText(spec.DisplayName, spec.GreetingLine);
                Dialogue optBook = new Dialogue().SetText("PLAYER", spec.OptionLabel);
                optBook.SetNextDialogue(new Dialogue().SetText(spec.DisplayName, spec.ConfirmLine));
                Dialogue optQuit = new Dialogue().SetText("PLAYER", "[挂断电话]");
                optQuit.SetNextDialogue(new Dialogue().SetText(spec.DisplayName, spec.HangupLine));

                hub.AddChoice(DirectoryMaster.Item("$"), "", "", optBook, () =>
                {
                    try
                    {
                        PlayerStore store = DspHost.Store;
                        if (store != null)
                            store.QueueFuturClient(spec.SellClientId, 1);
                        DspState.SetValue(spec.StateKey, KeyPendingSellDay, today + 1);
                        if (client != null) client.UseService();
                        DspState.SetValue(spec.StateKey, KeyPhoneCooldown, spec.CooldownDays);
                        DspLog.Info("visitor phone booked tomorrow seller: " + spec.SellClientId + " (cd=" + spec.CooldownDays + "d)");
                    }
                    catch (Exception e) { DspLog.Error("visitor phone booking failed (" + spec.Number + ")", e); }
                });
                hub.AddChoice(DirectoryMaster.Item("$"), "", "", optQuit, () => { });
                return hub;
            }
            catch (Exception e)
            {
                DspLog.Error("visitor phone dialog failed (" + spec.Number + ")", e);
                return SingleLine(spec.DisplayName, spec.HangupLine);
            }
        }

        private static Dialogue SingleLine(string speaker, string text)
        {
            return new Dialogue().SetText(speaker, text);
        }
    }
}
