using System;

namespace FreyaCornell
{
    /// <summary>
    /// 电话下单后的工坊外勤派送员。次日上门，把订的东西放到柜台等玩家按批发价挑。
    ///
    /// 为什么不用静态字段记"订了什么"：静态字段不进存档，玩家下完单直接关游戏就丢了。
    /// 所以订单类型写进 FreyaState（PlayerStore.itemDisplayNameCache），跨读档有效。
    ///
    /// 上货时机：挂在 mainDialogue.startAction 上（OnceGate 布尔锁保证只送货一次）。
    /// 旧版挂在 OnDismiss 上 —— DismissCurrentClient 调完 OnDismiss 紧接着就
    /// RemoveNotOwnedItemFromTable 把 owned == false 的商品全部销毁，
    /// 于是玩家谈判时柜台空无一物，点「打发」时货刚放上去就消失。
    /// </summary>
    internal static class FreyaCourier
    {
        internal const string ClientId = "freya_courier";
        internal const string DisplayName = "工坊外勤派送员";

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

        internal static void SetPending(Payload payload)
        {
            try
            {
                switch (payload)
                {
                    case Payload.Mods:
                        FreyaState.Set(FlagMods);
                        FreyaLog.Info("phone order pending: mods");
                        break;
                    case Payload.BareGun:
                        FreyaState.Set(FlagBareGun);
                        FreyaLog.Info("phone order pending: bare guns");
                        break;
                    case Payload.ReplicaChip:
                        FreyaState.Set(FlagReplicaChip);
                        FreyaLog.Info("phone order pending: verdict replica chip");
                        break;
                }
            }
            catch (Exception e) { FreyaLog.Error("FreyaCourier.SetPending failed", e); }
        }

        /// <summary>是否已经挂着一单还没送达的货（电话那边用它挡住重复排外勤单）。</summary>
        internal static bool HasPending()
        {
            return FreyaState.Has(FlagMods) || FreyaState.Has(FlagBareGun) || FreyaState.Has(FlagReplicaChip);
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
            FreyaPortrait.Register();
            try { c.spriteName = SpriteDict.GetRandomLowerLevelSpriteName(); }
            catch { c.spriteName = FreyaPortrait.SpriteKey; }
            if (string.IsNullOrEmpty(c.spriteName)) c.spriteName = FreyaPortrait.SpriteKey;

            Dialogue last = c.mainDialogue.SetText(DisplayName, "柯涅尔工坊发出的加密物资箱，防拆封签完好，请核对签收。");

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
                .SetText(DisplayName, "账目核销完毕，签收单我同步回工坊终端了。");
            c.allDoneDialogue = new Dialogue()
                .SetText(DisplayName, "物资交接结束，我先返程复命了。")
                .SetEndAction(() => PlayerStore.Instance.DismissCurrentClient(callNextWhenPossible: false));

            c.CompleteClientCreation();
            return c;
        }

        private static void Deliver(OnceGate gate)
        {
            if (gate == null || !gate.TryEnter()) return;
            FreyaStock.ResetCounters();
            try
            {
                bool didSomething = false;
                FreyaLog.Info("courier deliver begin: state='" + FreyaState.Read() +
                    "' mods=" + FreyaState.Has(FlagMods) +
                    " guns=" + FreyaState.Has(FlagBareGun));

                if (FreyaState.Has(FlagMods))
                {
                    // 配件包：竞赛枪管 + 高级消音器（都能装在手枪上）
                    FreyaStock.Place(SafeItem("match_barrel"), "order: match_barrel");
                    FreyaStock.Place(SafeItem("silencer2"), "order: silencer2");
                    // 交付后必须清标记，否则以后每次来送货人都白送一遍
                    FreyaState.Clear(FlagMods);
                    didSomething = true;
                }
                if (FreyaState.Has(FlagBareGun))
                {
                    // 未改装的基础枪械：两把底子干净的 Good 成色原厂枪，不装任何配件。
                    // 与电话里"挑两把序列号干净的原厂底枪"的台词对齐；玩家按批发价买一把还是两把都随他。
                    FreyaStock.Place(
                        PreBuiltItemHelper.CreateHandmadeGun(ItemFeatureList.EquipmentCondition.Good),
                        "order: bare handmade pistol");
                    FreyaStock.Place(
                        PreBuiltItemHelper.CreatePoliceHandgun(ItemFeatureList.EquipmentCondition.Good),
                        "order: bare police handgun");
                    FreyaState.Clear(FlagBareGun);
                    didSomething = true;
                }
                if (FreyaState.Has(FlagReplicaChip))
                {
                    GameItem chip = FreyaWeapons.SpawnReplicaChip();
                    if (chip != null)
                    {
                        FreyaStock.Place(chip, "order: verdict replica chip");
                    }
                    FreyaState.Clear(FlagReplicaChip);
                    didSomething = true;
                }

                if (!didSomething)
                {
                    FreyaLog.Warn("courier arrived but no pending order");
                }
                FreyaLog.Info("courier delivered -> " + FreyaStock.Summary());
            }
            catch (Exception e)
            {
                FreyaLog.Error("FreyaCourier.Deliver failed", e);
            }
        }

        private static GameItem SafeItem(string id)
        {
            try { return DirectoryMaster.Item(id); }
            catch (Exception e)
            {
                FreyaLog.Error("courier item missing: " + id, e);
                return null;
            }
        }
    }
}
