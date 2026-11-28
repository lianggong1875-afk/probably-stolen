using System;

namespace DeepSpacePawn
{
    /// <summary>
    /// 电话下单后的工坊外勤派送员。次日上门，把订的东西放到柜台等玩家按批发价挑。
    ///
    /// 为什么不用静态字段记"订了什么"：静态字段不进存档，玩家下完单直接关游戏就丢了。
    /// 所以订单类型写进 DspState（PlayerStore.itemDisplayNameCache），跨读档有效。
    ///
    /// 上货时机：挂在 mainDialogue.startAction 上（OnceGate 布尔锁保证只送货一次）。
    /// 旧版挂在 OnDismiss 上 —— DismissCurrentClient 调完 OnDismiss 紧接着就
    /// RemoveNotOwnedItemFromTable 把 owned == false 的商品全部销毁，
    /// 于是玩家谈判时柜台空无一物，点「打发」时货刚放上去就消失。
    /// </summary>
    internal static class FreyaCourier
    {
        internal const string ClientId = "freya_courier";
        internal const string DisplayName = "工坊派送员";

        internal enum Payload
        {
            None,
            Mods,         // 枪械改装配件包
            BareGun,      // 未改装的基础枪械
            ReplicaChip,  // 剧情线完成后：补订“裁决”制式左轮 3D 打印芯片
        }

        private const string FlagMods = "order_mods";
        private const string FlagBareGun = "order_gun";
        private const string FlagReplicaChip = "order_chip";
        private const string VarOrderDueDay = "order_due_day";

        internal static void SetPending(Payload payload, int dueDay = 0)
        {
            try
            {
                switch (payload)
                {
                    case Payload.Mods:
                        DspState.Set(FlagMods);
                        DspLog.Info("phone order pending: mods");
                        break;
                    case Payload.BareGun:
                        DspState.Set(FlagBareGun);
                        DspLog.Info("phone order pending: bare guns");
                        break;
                    case Payload.ReplicaChip:
                        DspState.Set(FlagReplicaChip);
                        DspLog.Info("phone order pending: verdict replica chip");
                        break;
                }
                if (dueDay > 0) DspState.SetValue(VarOrderDueDay, dueDay);
            }
            catch (Exception e) { DspLog.Error("FreyaCourier.SetPending failed", e); }
        }

        /// <summary>是否已经挂着一单还没送达的货（电话那边用它挡住重复排外勤单）。</summary>
        internal static bool HasPending()
        {
            return DspState.Has(FlagMods) || DspState.Has(FlagBareGun) || DspState.Has(FlagReplicaChip);
        }

        /// <summary>每日开店兜底：若待送订单到了约定送达日却不在队列，优先插到队首送达，绝不卡死 7712。</summary>
        internal static void EnsurePendingQueued(StoreClientManager manager, int day)
        {
            if (manager == null || day < 1 || !HasPending()) return;
            int dueDay = DspState.GetValue(VarOrderDueDay, 0);
            if (dueDay > 0 && day < dueDay) return;

            DspVisitorKit.RemoveFromFutureQueue(DspHost.Store, ClientId);
            if (DspVisitorKit.IsAtCounter(ClientId)
                || DspVisitorKit.IsAlreadyQueued(manager, ClientId, ClientId))
            {
                return;
            }

            StoreClient courier = StoreClientListDict.CreateStoreClient(ClientId);
            if (courier == null) return;
            manager.AddNextClient(courier);
            DspLog.Info("freya courier pending delivery prioritized at front (day=" + day + ", due=" + dueDay + ")");
        }

        internal static StoreClient Create()
        {
            StoreClient c = new StoreClient();
            c.identifier = ClientId;
            c.clientIntent = StoreClient.ClientIntent.SELL;
            c.SetWholesale(-10);
            c.displayName = DisplayName;
            c.clientFaction = StoreClient.FACTION_LOWER;

            // 送货人不该用芙蕾雅本人的立绘
            DspPortrait.Register();
            c.spriteName = SpriteDict.Instance != null ? SpriteDict.GetRandomLowerLevelSpriteName() : DspPortrait.SpriteKey;
            if (string.IsNullOrEmpty(c.spriteName)) c.spriteName = DspPortrait.SpriteKey;

            Dialogue last = c.mainDialogue.SetText(DisplayName, "柯涅尔工坊的交付件，编号和封条都对过了，点一下签个字吧。");

            OnceGate deliverGate = new OnceGate();
            Action deliver = () => Deliver(deliverGate);
            // 三条路径都挂上，OnceGate 保证只送一次：
            //   OnArrival    客户刚走到柜台（最早，货最先落到柜台上）
            //   startAction  开口说话的第一帧
            //   endAction    对话被快进/重入时的兜底
            c.OnArrival = (Action)Delegate.Combine(c.OnArrival, deliver);
            c.mainDialogue.startAction = (Action)Delegate.Combine(c.mainDialogue.startAction, deliver);
            last.endAction = (Action)Delegate.Combine(last.endAction, deliver);

            c.AddBasicDialog();

            c.acceptDealDialogue = new Dialogue()
                .SetText(DisplayName, "账清了，签收单我也传回工坊了。");
            c.allDoneDialogue = new Dialogue()
                .SetText(DisplayName, "货交完了，那我先走了。")
                .SetEndAction(() => DspHost.DismissCurrentClient(callNextWhenPossible: false));
            c.allDoneDialogue.endActionDelay = DspHost.LingerSeconds;
            c.repeatDialogue = new Dialogue()
                .SetText(DisplayName, "这批货都是柯涅尔工坊按单打包的，验完直接付信用点就行。");

            c.CompleteClientCreation();
            return c;
        }

        private static void Deliver(OnceGate gate)
        {
            if (gate == null || !gate.TryEnter()) return;
            DspStock.ResetCounters();
            try
            {
                bool didSomething = false;
                DspLog.Info("courier deliver begin: state='" + DspState.Read() +
                    "' mods=" + DspState.Has(FlagMods) +
                    " guns=" + DspState.Has(FlagBareGun));

                if (DspState.Has(FlagMods))
                {
                    // 配件包：竞赛枪管 + 高级消音器（都能装在手枪上）
                    DspStock.Place(SafeItem("match_barrel"), "order: match_barrel");
                    DspStock.Place(SafeItem("silencer2"), "order: silencer2");
                    // 交付后必须清标记，否则以后每次来送货人都白送一遍
                    DspState.Clear(FlagMods);
                    didSomething = true;
                }
                if (DspState.Has(FlagBareGun))
                {
                    // 未改装的基础枪械：两把底子干净的 Good 成色原厂枪，不装任何配件。
                    // 与电话里"挑两把序列号干净的原厂底枪"的台词对齐；玩家按批发价买一把还是两把都随他。
                    DspStock.Place(
                        PreBuiltItemHelper.CreateHandmadeGun(ItemFeatureList.EquipmentCondition.Good),
                        "order: bare handmade pistol");
                    DspStock.Place(
                        PreBuiltItemHelper.CreatePoliceHandgun(ItemFeatureList.EquipmentCondition.Good),
                        "order: bare police handgun");
                    DspState.Clear(FlagBareGun);
                    didSomething = true;
                }
                if (DspState.Has(FlagReplicaChip))
                {
                    GameItem chip = FreyaWeapons.SpawnReplicaChip();
                    if (chip != null)
                    {
                        DspStock.Place(chip, "order: verdict replica chip");
                    }
                    DspState.Clear(FlagReplicaChip);
                    didSomething = true;
                }

                if (!didSomething)
                {
                    DspLog.Warn("courier arrived but no pending order");
                }
                DspState.SetValue(VarOrderDueDay, 0);
                DspLog.Info("courier delivered -> " + DspStock.Summary());
            }
            catch (Exception e)
            {
                DspLog.Error("FreyaCourier.Deliver failed", e);
            }
            finally
            {
                // 派送员已经上台交付：无论中途是否有单件异常，都必须释放待单标志，防止永久锁死 7712
                DspState.Clear(FlagMods);
                DspState.Clear(FlagBareGun);
                DspState.Clear(FlagReplicaChip);
                DspState.SetValue(VarOrderDueDay, 0);
            }
        }

        private static GameItem SafeItem(string id)
        {
            try { return DirectoryMaster.Item(id); }
            catch (Exception e)
            {
                DspLog.Error("courier item missing: " + id, e);
                return null;
            }
        }
    }
}
