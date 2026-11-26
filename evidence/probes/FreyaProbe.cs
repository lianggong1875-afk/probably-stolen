using System;
using System.Collections.Generic;
using ModDevBridge;
using UnityEngine;

namespace ModDevBridge
{
    /// <summary>
    /// 芙蕾雅模组的开发探针（只在 Full 版可用）。跳过慢流程，直接把游戏推到要验证的状态。
    ///
    ///   status     天数 / 门槛 / 队列
    ///   day N      设 dayCounter
    ///   summon     把 freya_story 插到队列最前
    ///   gen        调 GenerateClient（走 OnGenerateCustomerNormal 钩子）
    ///   next       调 GetNextClient（把队首客户拉到柜台）
    ///   who        当前柜台客户
    ///   shutter    开关卷帘门动画
    ///   open       进入营业态（PlayerStore.OpenShutter）
    ///   arrive     客户立绘直接站到柜台（SetImmediatlyArrive）
    ///   talk       打开谈判界面
    ///   advance N  推进对话 N 次（默认 6）
    ///   flush      执行待定的 endAction（放货到柜台）
    ///   ui         店铺 / 客户立绘 / 持有 / 柜台 的可读快照
    /// </summary>
    public sealed class FreyaProbe : IStructuredDevModule
    {
        public string Start()
        {
            DevContext.Track("freya probe flag", () => { });
            return "FreyaProbe ready: status, day N, summon, gen, next, who, shutter, open, arrive, talk, advance N, flush, ui";
        }

        public string Execute(string command) => throw new InvalidOperationException("Use ExecuteStructured");

        public void Stop() { }

        public object ExecuteStructured(string command)
        {
            if (string.IsNullOrEmpty(command)) throw new ArgumentException("command required");
            string[] parts = command.Split(' ');
            string verb = parts[0].ToLowerInvariant();

            switch (verb)
            {
                case "status":
                    return new { ok = true, day = StoreStation.GetDayCounter(), gateOpen = GateOpen(), stack = StackCount(), freyaInStack = FreyaInStack() };

                case "day":
                {
                    if (parts.Length < 2) throw new ArgumentException("day N");
                    StoreStation.Instance.dayCounter = int.Parse(parts[1]);
                    return new { ok = true, day = StoreStation.GetDayCounter() };
                }

                case "summon":
                {
                    // summon            默认拉 freya_story
                    // summon <clientId> 指定任意已注册客户
                    string id = parts.Length > 1 ? parts[1] : "freya_story";
                    StoreClient c = StoreClientListDict.CreateStoreClient(id);
                    if (c == null) throw new InvalidOperationException("factory returned null: " + id);
                    PlayerStore.Instance.storeClientManager.AddNextClient(c);
                    return new { ok = true, id = c.identifier, name = c.displayName, sprite = c.spriteName, stack = StackCount() };
                }

                case "solocall":
                {
                    // solocall <clientId> —— 清空客户栈 + 只放这一个客户 + 开店 + 上台 + 到店 + 开口。
                    // 用于「客户行为」类断言；排期是否正确另用 gen + queue 断言，两者不混。
                    // 顺序必须和原版一致：GetNextClient -> 到店 -> OnNextClientArrived -> 打开谈判面板，
                    // 漏掉 OnNextClientArrived 对话树就不会启动（dialog 恒为空）。
                    if (parts.Length < 2) throw new ArgumentException("solocall <clientId>");
                    string id = parts[1];
                    PlayerStore.Instance.storeClientManager.clientStack.Clear();
                    StoreClient c = StoreClientListDict.CreateStoreClient(id);
                    if (c == null) throw new InvalidOperationException("factory returned null: " + id);
                    PlayerStore.Instance.storeClientManager.clientStack.Add(c);
                    if (PlayerStore.Instance.storeState != PlayerStore.StoreState.OPEN)
                    {
                        try { StoreShutterButton.Instance.OpenShutter(); } catch { }
                        if (StoreClientMono.Instance != null) StoreClientMono.Instance.gameObject.SetActive(true);
                    }
                    PlayerStore.Instance.GetNextClient();
                    if (StoreClientMono.Instance != null)
                    {
                        StoreClientMono.Instance.gameObject.SetActive(true);
                        StoreClientMono.Instance.SetImmediatlyArrive();
                    }
                    StoreUIManager.Instance.OnNextClientArrived();
                    NegociationUIManager.Instance.OpenUI();
                    return new { ok = true, id = id, current = CurrentClientId(), storeState = StoreStateName(), mono = MonoInfo(), front = FrontTableSummary() };
                }

                case "closeall":
                {
                    // 一键收起所有面板，避免测试残留界面挡住玩家视角。
                    try { DialogUIManager.Instance.gameObject.SetActive(false); } catch { }
                    try { NegociationUIManager.Instance.CloseUI(); } catch { }
                    try { EndOfDayUIManager.Instance.CloseUI(false); } catch { }
                    try { if (PhoneUIManager.Instance != null) PhoneUIManager.Instance.CloseUI(); } catch { }
                    return new { ok = true, storeState = StoreStateName() };
                }

                case "gen":
                    PlayerStore.Instance.storeClientManager.GenerateClient();
                    return new { ok = true, stack = StackCount(), freyaInStack = FreyaInStack() };

                case "top":
                {
                    // top <clientId> —— 把栈里那个客户提到队首，next 就能直接拿到它。
                    // 走的是原版完整的「上台 + 到店」流程，只是跳过前面排着的原版路人。
                    if (parts.Length < 2) throw new ArgumentException("top <clientId>");
                    string want = parts[1];
                    var cs = PlayerStore.Instance.storeClientManager.clientStack;
                    int idx = -1;
                    for (int i = 0; i < cs.Count; i++)
                        if (cs[i] != null && cs[i].identifier == want) { idx = i; break; }
                    if (idx < 0) return new { ok = false, error = "not in stack: " + want, stack = StackList() };
                    StoreClient target = cs[idx];
                    cs.RemoveAt(idx);
                    cs.Insert(0, target);
                    return new { ok = true, moved = want, stack = StackList() };
                }

                case "stackclear":
                {
                    int n = PlayerStore.Instance.storeClientManager.clientStack.Count;
                    PlayerStore.Instance.storeClientManager.clientStack.Clear();
                    return new { ok = true, removed = n, stack = StackList() };
                }

                case "next":
                {
                    int before = StackCount();
                    PlayerStore.Instance.GetNextClient();
                    return new { ok = true, stackBefore = before, stackAfter = StackCount(), current = CurrentClientId(), mono = MonoInfo() };
                }

                case "who":
                {
                    StoreClientInstance inst = PlayerStore.Instance.currentClientInstance;
                    if (inst == null) return new { ok = true, current = (string)null };
                    StoreClient bp = inst.GetClientBlueprint();
                    return new { ok = true, identifier = bp != null ? bp.identifier : null, displayName = bp != null ? bp.displayName : null, sprite = bp != null ? bp.spriteName : null, mono = MonoInfo() };
                }

                case "shutter":
                {
                    StoreShutterButton sb = StoreShutterButton.Instance;
                    if (sb == null) throw new InvalidOperationException("StoreShutterButton.Instance is null");
                    sb.ToggleShutterDoor();
                    return new { ok = true, storeState = StoreStateName(), shutter = ShutterInfo() };
                }

                case "open":
                {
                    // 必须走 StoreShutterButton.OpenShutter()，它才是开店的总入口：
                    // 除了状态和门动画，它还会调 EmporiumEntry.ShowFrontArea() 把前台
                    // 展示区打开（那个窗口在 EmporiumEntry.Start() 里是默认 Hide 的）。
                    //
                    // 坑：OpenShutter() 内部无条件调 ToggleShutterDoor()，而后者是**翻转**。
                    // 所以只能在 MORNING 调一次；已 OPEN 时再调会把卷帘门关上（画面与逻辑相反）。
                    StoreShutterButton shutterButton = StoreShutterButton.Instance;
                    if (shutterButton == null) throw new InvalidOperationException("StoreShutterButton.Instance is null");
                    bool wasMorning = PlayerStore.Instance.storeState == PlayerStore.StoreState.MORNING;
                    if (wasMorning) shutterButton.OpenShutter();
                    else if (ShutterIsClosed()) shutterButton.ToggleShutterDoor();   // 只修画面，不改逻辑状态
                    if (StoreClientMono.Instance != null) StoreClientMono.Instance.gameObject.SetActive(true);
                    return new { ok = true, wasMorning = wasMorning, doorClosed = ShutterIsClosed(),
                                 storeState = StoreStateName(), mono = MonoInfo(), frontVisible = FrontVisible() };
                }

                case "doorstate":
                    return new { ok = true, storeState = StoreStateName(), doorClosed = ShutterIsClosed(),
                                 shutterY = ShutterY(), frontVisible = FrontVisible() };

                case "dooropen":
                {
                    if (ShutterIsClosed()) StoreShutterButton.Instance.ToggleShutterDoor();
                    return new { ok = true, doorClosed = ShutterIsClosed(), storeState = StoreStateName() };
                }

                case "doorclose":
                {
                    if (!ShutterIsClosed()) StoreShutterButton.Instance.ToggleShutterDoor();
                    return new { ok = true, doorClosed = ShutterIsClosed(), storeState = StoreStateName() };
                }

                case "phone":
                {
                    var dict = PlayerStore.Instance.PhoneClientDict;
                    List<string> list = new List<string>();
                    foreach (var kv in dict)
                    {
                        StorePhoneClient v = kv.Value;
                        if (v == null) { list.Add(kv.Key + ":null"); continue; }
                        list.Add(kv.Key + "|" + v.displayName + "|" + v.dialogFuncId + "|" + v.phoneState +
                            "|dialed=" + v.dialedBefore + "|shown=" + v.ShownInPhoneBook());
                    }
                    try { PhoneUIManager.Instance.OpenUI(); } catch { }
                    return new
                    {
                        ok = true,
                        count = dict.Count,
                        entries = list.ToArray(),
                        phonebookShown = PhoneUIManager.Instance != null && PhoneUIManager.Instance.IsPhoneBookShown(),
                    };
                }

                case "dismiss":
                    // right 必须传 true：客户从右边离开才会走 OnClientStartLeaving 的收起动画。
                    // 传 false（从左走）会让谈判面板停在原地变成空白面板——这是测试脚本的坑，不是模组的。
                    PlayerStore.Instance.DismissCurrentClient(false, true, true);
                    return new { ok = true };

                case "choice":
                {
                    if (parts.Length < 2) throw new ArgumentException("choice <index>");
                    int idx = int.Parse(parts[1]);
                    DialoguePhoneUIManager.Instance.SelectChoice(idx);
                    return new { ok = true, index = idx };
                }

                case "callstate":
                    return new
                    {
                        ok = true,
                        isChoice = DialoguePhoneUIManager.Instance.IsChoice(),
                        dialogEnd = DialoguePhoneUIManager.Instance.IsCurrentDialogEnd(),
                        activeFlag = DialoguePhoneUIManager.Instance.isConversationActiveFlag,
                    };

                case "closebed":
                    EndOfDayUIManager.Instance.CloseUI(false);
                    return new { ok = true };

                case "call":
                {
                    if (parts.Length < 2) throw new ArgumentException("call <number>");
                    long n = long.Parse(parts[1]);
                    PhoneUIManager.Instance.AutoCall(n);
                    return new { ok = true, number = n };
                }

                case "queue":
                {
                    // futurStoreClientIdQueue / futurStoreClientDayQueue 都是 public
                    List<string> future = new List<string>();
                    try
                    {
                        var ps = PlayerStore.Instance;
                        if (ps.futurStoreClientIdQueue != null)
                            for (int i = 0; i < ps.futurStoreClientIdQueue.Count; i++)
                            {
                                int d = (ps.futurStoreClientDayQueue != null && i < ps.futurStoreClientDayQueue.Count)
                                    ? ps.futurStoreClientDayQueue[i] : -1;
                                future.Add(ps.futurStoreClientIdQueue[i] + "@" + d);
                            }
                    }
                    catch (Exception e) { future.Add("ERR:" + e.Message); }

                    List<string> stack = new List<string>();
                    try
                    {
                        foreach (StoreClient c in PlayerStore.Instance.storeClientManager.clientStack)
                            if (c != null) stack.Add(c.identifier);
                    }
                    catch { }
                    return new { ok = true, future = future.ToArray(), stack = stack.ToArray(), stackCount = stack.Count };
                }

                case "toggle":
                {
                    StoreService svc = StoreService.FindServiceByID("FREYA_MERC_REFERRAL");
                    if (svc == null) return new { ok = false, error = "service missing" };
                    svc.isUsing = !svc.isUsing;
                    try { EndOfDayUIManager.Instance.RefreshUI(); } catch { }
                    return new { ok = true, isUsing = svc.isUsing, unlocked = svc.unlocked, cost = svc.cost };
                }

                case "cash":
                    return new { ok = true, cash = PlayerStore.Instance.playerCash, day = StoreStation.GetDayCounter() };

                case "sleepui":
                {
                    EndOfDayUIManager.Instance.OpenUI();
                    StoreService svc = null;
                    try { svc = StoreService.FindServiceByID("FREYA_MERC_REFERRAL"); } catch { }
                    return new
                    {
                        ok = true,
                        service = svc == null ? null : new
                        {
                            id = svc.id,
                            name = svc.displayName,
                            cost = svc.cost,
                            unlocked = svc.unlocked,
                            isUsing = svc.isUsing,
                            cooldown = svc.currentCooldown,
                        },
                        totalServices = PlayerStore.Instance.storeService.Count,
                    };
                }

                case "endsleep":
                    EndOfDayUIManager.Instance.OnEndDayButtonClick();
                    return new { ok = true };

                case "permit":
                {
                    // 测试用：直接发 1 级枪械许可证，模拟玩家已经买到证的进度。
                    // 原版数据是 PlayerStore.ActivePermits（public List<(string,int)>），
                    // IsGunPermitI() 查的就是 ("FIREARM", 1)。
                    try
                    {
                        if (PlayerStore.Instance != null && PlayerStore.Instance.ActivePermits != null &&
                            !PlayerStore.Instance.ActivePermits.Exists(p => p.Item1 == "FIREARM" && p.Item2 == 1))
                        {
                            PlayerStore.Instance.ActivePermits.Add(("FIREARM", 1));
                        }
                    }
                    catch (Exception e) { return new { ok = false, error = e.ToString() }; }
                    return new { ok = true, permitI = PermitHelper.IsGunPermitI(), noPermit = PermitHelper.IsNoGunPermit(), gateOpen = GateOpen() };
                }

                case "state":
                {
                    string v = null;
                    try
                    {
                        if (PlayerStore.Instance != null && PlayerStore.Instance.itemDisplayNameCache != null)
                            PlayerStore.Instance.itemDisplayNameCache.TryGetValue("__freya_state__", out v);
                    }
                    catch { }
                    return new { ok = true, raw = v, metStory = v != null && v.Contains("met_story") };
                }

                // ---- 对话内容（原版把整段对话记在 PlayerStore.dialogHistory）----
                case "history":
                {
                    // history [n]  最近 n 条（默认 12）
                    int n = parts.Length > 1 ? int.Parse(parts[1]) : 12;
                    List<string> all = new List<string>();
                    try
                    {
                        foreach (string line in PlayerStore.Instance.dialogHistory) all.Add(line);
                    }
                    catch (Exception e) { return new { ok = false, error = e.ToString() }; }
                    int skip = Math.Max(0, all.Count - n);
                    List<string> tail = new List<string>();
                    for (int i = skip; i < all.Count; i++) tail.Add(all[i]);
                    return new { ok = true, total = all.Count, lines = tail.ToArray() };
                }

                case "dialog":
                {
                    DialogUIManager mgr = DialogUIManager.Instance;
                    Dialogue cur = mgr == null ? null : mgr.currentDialog;
                    List<string> choices = new List<string>();
                    if (cur != null)
                    {
                        for (int i = 0; i < cur.choices.Count; i++)
                        {
                            Dialogue cd = cur.choices[i].Item2;
                            choices.Add((cd == null ? "(null)" : cd.plainText) + (cur.IsChoiceEnabledAt(i) ? "" : " [disabled]"));
                        }
                    }
                    return new
                    {
                        ok = true,
                        active = cur != null,
                        title = cur == null ? null : cur.title,
                        text = cur == null ? null : cur.plainText,
                        isChoice = cur != null && cur.choices.Count > 0,
                        choices = choices.ToArray(),
                    };
                }

                case "save":
                    PlayerStore.Instance.SaveGame();
                    return new { ok = true, saved = true };

                // ---- 人物线状态（直接读写 __freya_state__，不需要等真实天数）----
                case "story":
                {
                    string v = StateRaw();
                    return new
                    {
                        ok = true,
                        raw = v,
                        step = StateValue(v, "story_step"),
                        stepday = StateValue(v, "stepday"),
                        loan = StateValue(v, "loan"),
                        helped = HasFlag(v, "arc_helped"),
                        refused = HasFlag(v, "arc_refused"),
                        orderDone = HasFlag(v, "order_done"),
                        met = HasFlag(v, "met_story"),
                        gateIntro = HasFlag(v, "gate_intro"),
                    };
                }

                case "storyset":
                {
                    // storyset <step> [stepday]
                    if (parts.Length < 2) throw new ArgumentException("storyset <step> [stepday]");
                    int step = int.Parse(parts[1]);
                    int stepday = parts.Length > 2 ? int.Parse(parts[2]) : StoreStation.GetDayCounter();
                    WriteStateValue("story_step", step);
                    WriteStateValue("stepday", stepday);
                    return new { ok = true, raw = StateRaw(), step = step, stepday = stepday };
                }

                case "flag":
                {
                    if (parts.Length < 2) throw new ArgumentException("flag <name>");
                    ToggleFlag(parts[1], true);
                    return new { ok = true, raw = StateRaw() };
                }

                case "unflag":
                {
                    if (parts.Length < 2) throw new ArgumentException("unflag <name>");
                    ToggleFlag(parts[1], false);
                    return new { ok = true, raw = StateRaw() };
                }

                case "showfront":
                {
                    EmporiumEntry.Instance.ShowFrontArea();
                    EmporiumEntry.Instance.Validate();
                    return new
                    {
                        ok = true,
                        visible = FrontVisible(),
                        activeInHierarchy = EmporiumEntry.Instance.frontInvWindow.handler.gameObject.activeInHierarchy,
                        items = EmporiumEntry.Instance.frontInvinvElement.childItems.Count,
                    };
                }

                case "arrive":
                {
                    StoreClientMono m = StoreClientMono.Instance;
                    if (m == null) throw new InvalidOperationException("StoreClientMono.Instance is null");
                    m.gameObject.SetActive(true);
                    m.SetImmediatlyArrive();
                    return new { ok = true, storeState = StoreStateName(), mono = MonoInfo() };
                }

                case "talk":
                    StoreUIManager.Instance.OnNextClientArrived();
                    NegociationUIManager.Instance.ToggleUI();
                    return new { ok = true, storeState = StoreStateName(), current = CurrentClientId() };

                case "pick":
                {
                    // 店面对话的选项（和电话的 choice 不是同一个 UI）
                    if (parts.Length < 2) throw new ArgumentException("pick <index>");
                    int idx = int.Parse(parts[1]);
                    DialogUIManager.Instance.SelectChoice(idx);
                    return new { ok = true, index = idx, choicesLeft = DialogUIManager.Instance.currentDialog == null ? -1 : DialogUIManager.Instance.currentDialog.choices.Count };
                }

                case "advance":
                {
                    int times = parts.Length > 1 ? int.Parse(parts[1]) : 6;
                    for (int i = 0; i < times; i++) DialogUIManager.Instance.OnAdvancePressed();
                    return new { ok = true, pushed = times, dialogEnd = DialogUIManager.Instance.IsCurrentDialogEnd(), owned = OwnedSummary() };
                }

                case "flush":
                    DialogUIManager.Instance.FlushScheduledEndActions();
                    return new { ok = true, owned = OwnedSummary(), front = FrontTableSummary() };

                case "ui":
                    return new
                    {
                        ok = true,
                        storeState = StoreStateName(),
                        mono = MonoInfo(),
                        current = CurrentClientId(),
                        stack = StackCount(),
                        freyaInStack = FreyaInStack(),
                        owned = OwnedSummary(),
                        front = FrontTableSummary(),
                    };

                case "sprite":
                    return SpriteDetail();

                case "refresh":
                {
                    // 热重载后 SpriteDict 里已经换成了新 sprite，但柜台上那个
                    // SpriteRenderer 还攥着旧对象，这里把它重新指过去。
                    Sprite s;
                    if (SpriteDict.Instance == null ||
                        !SpriteDict.Instance.spriteDictionary.TryGetValue("freya_cornell_portrait", out s) || s == null)
                        return new { ok = false, error = "sprite not in SpriteDict" };
                    StoreClientMono m = StoreClientMono.Instance;
                    if (m == null || m.image == null) return new { ok = false, error = "StoreClientMono/Image null" };
                    m.image.sprite = s;
                    return new
                    {
                        ok = true,
                        sprite = s.name,
                        spriteSize = s.bounds.size.ToString("F4"),
                        worldSize = m.image.bounds.size.ToString("F4"),
                        worldCenter = m.image.bounds.center.ToString("F4"),
                    };
                }

                case "nopermit":
                {
                    try
                    {
                        if (PlayerStore.Instance != null && PlayerStore.Instance.ActivePermits != null)
                        {
                            PlayerStore.Instance.ActivePermits.RemoveAll(p => p.Item1 == "FIREARM");
                        }
                    }
                    catch (Exception e) { return new { ok = false, error = e.ToString() }; }
                    return new { ok = true, permitI = PermitHelper.IsGunPermitI(), noPermit = PermitHelper.IsNoGunPermit(), gateOpen = GateOpen() };
                }

                case "reset_freya":
                {
                    string next = parts.Length > 1 ? command.Substring("reset_freya ".Length) : "";
                    WriteRaw(next);
                    try
                    {
                        var svc = StoreService.FindServiceByID("FREYA_MERC_REFERRAL");
                        if (svc != null) { svc.unlocked = false; svc.isUsing = false; svc.currentCooldown = 0; }
                    }
                    catch { }
                    return new { ok = true, raw = StateRaw(), gateOpen = GateOpen() };
                }

                case "closeshutter":
                {
                    if (StoreShutterButton.Instance == null) throw new InvalidOperationException("StoreShutterButton.Instance is null");
                    if (PlayerStore.Instance.storeState == PlayerStore.StoreState.OPEN)
                        StoreShutterButton.Instance.EndAndClose();
                    return new { ok = true, storeState = StoreStateName(), doorClosed = ShutterIsClosed(), frontVisible = FrontVisible() };
                }

                case "count":
                {
                    // count <itemId> —— 全店 owned 容器 + 前台柜台的精确实例数。
                    // 赠品到底到没到账，靠这个差值断言，不靠猜字段。
                    if (parts.Length < 2) throw new ArgumentException("count <itemId>");
                    string id = parts[1];
                    int owned = 0;
                    List<string> names = new List<string>();
                    try
                    {
                        foreach (GameItem it in EmporiumEntry.Instance.GetAllOwnedItems())
                        {
                            if (it == null) continue;
                            if (it.identifier == id) { owned++; if (names.Count < 4) names.Add(it.name); }
                        }
                    }
                    catch (Exception e) { return new { ok = false, error = e.ToString() }; }
                    int front = 0, frontUnowned = 0;
                    try
                    {
                        foreach (GameItem it in EmporiumEntry.Instance.frontInvinvElement.childItems)
                        {
                            if (it == null || it.identifier != id) continue;
                            front++;
                            if (!GeneralHelper.IsItemOwned(it)) frontUnowned++;
                        }
                    }
                    catch { }
                    return new { ok = true, itemId = id, owned = owned, front = front, frontUnowned = frontUnowned, names = names.ToArray() };
                }

                case "mercon":
                case "mercoff":
                {
                    // 睡前雇佣兵引荐服务显式开关（toggle 是翻转，语义不稳）
                    StoreService svc = StoreService.FindServiceByID("FREYA_MERC_REFERRAL");
                    if (svc == null) return new { ok = false, error = "service missing" };
                    svc.isUsing = (verb == "mercon");
                    try { EndOfDayUIManager.Instance.RefreshUI(); } catch { }
                    return new { ok = true, isUsing = svc.isUsing, unlocked = svc.unlocked, cost = svc.cost, cooldown = svc.currentCooldown };
                }

                case "grantpermit":

                {
                    // 直接授予 3 级枪械许可（等价枪匠资质方向），并保证 gate 打开
                    try
                    {
                        if (!PlayerStore.Instance.ActivePermits.Exists(p => p.Item1 == "FIREARM"))
                            PlayerStore.Instance.ActivePermits.Add(("FIREARM", 3));
                        if (!PlayerStore.Instance.ActivePermits.Exists(p => p.Item1 == "FIREARM" && p.Item2 == 1))
                            PlayerStore.Instance.ActivePermits.Add(("FIREARM", 1));
                    }
                    catch (Exception e) { return new { ok = false, error = e.ToString() }; }
                    return new { ok = true, noPermit = PermitHelper.IsNoGunPermit(), permitI = PermitHelper.IsGunPermitI(), gateOpen = GateOpen() };
                }

                case "morning":
                {
                    // 重置回清晨待开店状态（用于同日连续测不同开店/关门状态与客户栈）
                    PlayerStore.Instance.storeState = PlayerStore.StoreState.MORNING;
                    PlayerStore.Instance.lockShutterButtonFlag = 0;
                    PlayerStore.Instance.storeClientManager.clientStack.Clear();
                    return new { ok = true, storeState = StoreStateName(), stack = StackCount() };
                }

                case "clearfront":
                {
                    int removed = 0;
                    if (EmporiumEntry.Instance != null && EmporiumEntry.Instance.frontInvinvElement != null)
                    {
                        var copy = new List<GameItem>(EmporiumEntry.Instance.frontInvinvElement.childItems);
                        foreach (var it in copy)
                        {
                            if (it != null) { EmporiumEntry.Instance.frontInvinvElement.Expel(it); it.Destroy(); removed++; }
                        }
                    }
                    return new { ok = true, removed };
                }

                case "phoneraw":
                {
                    // 直接测试电话状态机与对话树：phoneraw [choiceIndex] [resetCooldown:0|1]
                    int pickIdx = parts.Length > 1 ? int.Parse(parts[1]) : -1;
                    bool resetCd = parts.Length > 2 && parts[2] == "1";
                    StorePhoneClient pc = null;
                    PlayerStore.Instance.PhoneClientDict.TryGetValue(7712L, out pc);
                    if (pc != null && resetCd)
                    {
                        pc.phoneState = StorePhoneClient.PhoneState.Regular;
                        pc.currentCooldown = 0;
                    }
                    Dialogue d = pc != null ? pc.GetCallDialog() : PhoneDialogList.BugDialog();
                    var lines = new List<string>();
                    var choices = new List<string>();
                    Dialogue cur = d;
                    int guard = 0;
                    while (cur != null && guard++ < 10)
                    {
                        lines.Add("[" + cur.title + "] " + cur.plainText);
                        if (cur.choices != null && cur.choices.Count > 0)
                        {
                            for (int i = 0; i < cur.choices.Count; i++)
                            {
                                var cd = cur.choices[i].Item2;
                                choices.Add(i + ":" + (cd != null ? cd.plainText : "null"));
                            }
                            if (pickIdx >= 0 && pickIdx < cur.choices.Count)
                            {
                                var chosen = cur.choices[pickIdx];
                                if (chosen.Item3 != null) chosen.Item3(); // choiceAction
                                Dialogue reply = chosen.Item2 != null ? chosen.Item2.nextDialogue : null;
                                if (reply == null) reply = chosen.Item2;
                                while (reply != null && guard++ < 15)
                                {
                                    lines.Add("-> [" + reply.title + "] " + reply.plainText);
                                    reply = reply.nextDialogue;
                                }
                            }
                            break;
                        }
                        cur = cur.nextDialogue;
                    }
                    return new
                    {
                        ok = true,
                        hasEntry = pc != null,
                        shownInBook = pc != null && pc.ShownInPhoneBook(),
                        phoneState = pc != null ? pc.phoneState.ToString() : "missing",
                        cooldown = pc != null ? pc.currentCooldown : -1,
                        lines = lines.ToArray(),
                        choices = choices.ToArray(),
                        rawState = StateRaw(),
                    };
                }

                case "nightly_fire":
                {
                    var mi = typeof(ModHook).GetMethod("FireOnHandlingNightlyServicesEarly",
                        System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                    if (mi != null) mi.Invoke(null, null);
                    List<string> future = new List<string>();
                    var ps = PlayerStore.Instance;
                    if (ps.futurStoreClientIdQueue != null)
                        for (int i = 0; i < ps.futurStoreClientIdQueue.Count; i++)
                            future.Add(ps.futurStoreClientIdQueue[i]);
                    return new { ok = true, future = future.ToArray() };
                }

                case "test_followup_patch":
                {
                    StoreClient sc = StoreClientListDict.CreateStoreClient("freya_gun_order");
                    GameItem gun = DirectoryMaster.Item("freya_verdict");
                    Dialogue follow = StoreClientListGun.CreateDeliveryFollowUp(sc, gun);
                    if (gun != null) gun.Destroy();
                    return new { ok = true, followUpNull = (follow == null) };
                }

                case "canpickup":
                {
                    // 原版霰弹枪能不能被端起来（Shotgun.CanPickup 是实例方法）。
                    Shotgun sg = UnityEngine.Object.FindObjectOfType<Shotgun>();
                    bool can = false;
                    string err = null;
                    try { can = sg != null && sg.CanPickup(); }
                    catch (Exception e) { err = e.Message; }
                    return new
                    {
                        ok = true,
                        found = sg != null,
                        canPickup = can,
                        current = CurrentClientId(),
                        shootingMode = StoreUIManager.Instance.isShootingMode,
                        error = err,
                    };
                }

                case "shoot":
                {
                    // 朝柜台上的客户开火（原版 StoreUIManager.Shoot），用于验证彩蛋与打不死钩子。
                    if (!StoreUIManager.Instance.isShootingMode) StoreUIManager.Instance.EnterShootingMode();
                    StoreUIManager.Instance.Shoot();
                    return new { ok = true, shootingMode = StoreUIManager.Instance.isShootingMode };
                }

                case "eastercheck":
                {
                    // 当前客户蓝图上的"暴击/免死"字段，用来证明彩蛋只挂在她本人身上。
                    StoreClient bp = null;
                    try { bp = PlayerStore.Instance.currentClientInstance?.GetClientBlueprint(); } catch { }
                    return new
                    {
                        ok = true,
                        id = bp == null ? null : bp.identifier,
                        displayName = bp == null ? null : bp.displayName,
                        survivesShot = bp != null && bp.survivesShot,
                        nonShootable = bp != null && bp.nonShootable,
                        hasShotDialogue = bp != null && bp.shotSurvivedDialogue != null,
                        hasOnShotSurvived = bp != null && bp.onShotSurvived != null,
                        unholster = bp != null && bp.unholsterDialogue != null,
                    };
                }

                case "dialogstate":
                {
                    DialogUIManager mgr = DialogUIManager.Instance;
                    Dialogue cur = mgr == null ? null : mgr.currentDialog;
                    return new
                    {
                        ok = true,
                        active = cur != null,
                        text = cur == null ? null : cur.plainText,
                        title = cur == null ? null : cur.title,
                        isChoice = cur != null && cur.choices.Count > 0,
                        day = StoreStation.GetDayCounter(),
                        cash = PlayerStore.Instance.playerCash,
                        storeState = StoreStateName(),
                    };
                }

                case "slow":
                {
                    if (parts.Length < 2) throw new ArgumentException("slow <scale>");
                    float s = float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
                    if (s <= 0f) s = 1f;
                    Time.timeScale = s;
                    return new { ok = true, timeScale = Time.timeScale };
                }

                case "capture":
                {
                    // 该 Unity 精简了 ScreenCapture 程序集，改用外部截图脚本；
                    // 这里只回报时间缩放，便于外部在放慢状态下抓帧。
                    string name = parts.Length > 1 ? parts[1] : "probe";
                    return new { ok = true, requested = name, timeScale = Time.timeScale,
                                 hint = "use tools/ps-modbridge/screenshot.ps1; keep slow <scale> to catch frames" };
                }

                case "timescale":
                    return new { ok = true, timeScale = Time.timeScale };

                case "jumpchoice":
                {
                    // 沿当前对话链找到第一个带选项的节点并直接跳过去。
                    // 用途：原版 OnAdvancePressed 在打字机动画未播完时只是"立刻显示整句"，
                    // 测试脚本按固定节奏 advance 极易一步越过选项；这里相当于玩家连续快速点击到选项处。
                    DialogUIManager mgr = DialogUIManager.Instance;
                    Dialogue cur = mgr == null ? null : mgr.currentDialog;
                    Dialogue target = null;
                    int guard = 0;
                    while (cur != null && guard++ < 60)
                    {
                        if (cur.choices != null && cur.choices.Count > 0) { target = cur; break; }
                        cur = cur.nextDialogue;
                    }
                    if (target == null) return new { ok = false, error = "no choice node in chain", active = mgr != null && mgr.currentDialog != null };
                    mgr.StartDialogue(target, true);
                    List<string> opts = new List<string>();
                    for (int i = 0; i < target.choices.Count; i++)
                        opts.Add(target.choices[i].Item2 != null ? target.choices[i].Item2.plainText : "(null)");
                    return new { ok = true, choices = opts.ToArray(), text = target.plainText, title = target.title };
                }

                case "dialogchain":
                {
                    // 把整条对话链打印出来（序号 + 是否带选项），用于核对台词顺序与选项位置
                    DialogUIManager mgr = DialogUIManager.Instance;
                    Dialogue cur = mgr == null ? null : mgr.currentDialog;
                    List<string> lines = new List<string>();
                    int i2 = 0;
                    while (cur != null && i2++ < 60)
                    {
                        lines.Add(i2 + (cur.choices != null && cur.choices.Count > 0 ? "[CHOICE]" : "") + ": " + cur.title + " | " + cur.plainText);
                        cur = cur.nextDialogue;
                    }
                    return new { ok = true, count = lines.Count, lines = lines.ToArray() };
                }

                case "printerstate":
                {
                    GameItem chip = SafeItemOrNull("freya_chip_verdict_replica");
                    GameItem mach = FindPrinter();
                    return new
                    {
                        ok = true,
                        chipFound = chip != null,
                        chipName = chip == null ? null : chip.name,
                        chipIsProgressItem = chip != null && chip.IsTag("PROGRESS_ITEM_TAG"),
                        chipUsesAdditional = chip != null && chip.IsTag("PROGRESS_ITEM_USE_ADDITIONAL_ITEMS"),
                        machineFound = mach != null,
                        machineName = mach == null ? null : mach.name,
                        machineState = mach == null ? null : MachineProgressHelper.GetMachineState(mach),
                        requiredMachineTags = chip == null ? null : MachineProgressHelper.GetRequiredMachineTags(chip).ToArray(),
                        canStart = chip != null && mach != null && MachineProgressHelper.CanStart(chip, mach),
                    };
                }

                case "printertest":
                {
                    // 真实跑一次 3D 打印机排产：芯片 → 材料 → 开始 → 推进 → 完成 → 取产物
                    List<string> steps = new List<string>();
                    GameItem chip = SafeItemOrNull("freya_chip_verdict_replica");
                    if (chip == null) return new { ok = false, error = "chip not registered", steps = steps.ToArray() };
                    steps.Add("chip=" + chip.name + " progressItem=" + chip.IsTag("PROGRESS_ITEM_TAG")
                        + " useAdditional=" + chip.IsTag("PROGRESS_ITEM_USE_ADDITIONAL_ITEMS"));

                    GameItem machine = FindPrinter();
                    if (machine == null)
                    {
                        machine = SafeItemOrNull("printer");
                        if (machine == null) return new { ok = false, error = "printer furniture not registered", steps = steps.ToArray() };
                        GeneralHelper.SetItemOwned(machine, true);
                        GraphUtils.TryAcceptAllOrDestroy(EmporiumEntry.Instance.invElement, machine, "inv full");
                        steps.Add("printer spawned into inventory");
                    }
                    steps.Add("machine=" + machine.name + " state=" + MachineProgressHelper.GetMachineState(machine));

                    // 材料：芯片声明 gun_part×4 + metal_ingot×2 + common_electronic×1
                    List<GameItem> provided = new List<GameItem>();
                    string[][] need = new string[][]
                    {
                        new string[] { "gun_part", "4" },
                        new string[] { "metal_ingot", "2" },
                        new string[] { "common_electronic", "1" },
                    };
                    foreach (string[] pair in need)
                    {
                        int n = int.Parse(pair[1]);
                        for (int i = 0; i < n; i++)
                        {
                            GameItem m = SafeItemOrNull(pair[0]);
                            if (m == null) { steps.Add("missing material: " + pair[0]); continue; }
                            GeneralHelper.SetItemOwned(m, true);
                            GraphUtils.TryAcceptAllOrDestroy(EmporiumEntry.Instance.invElement, m, "inv full");
                            provided.Add(m);
                        }
                    }
                    steps.Add("provided=" + provided.Count + " items");

                    bool hasItems = MachineProgressHelper.HasRequiredAdditionalItems(chip, provided);
                    bool canStart = MachineProgressHelper.CanStart(chip, machine);
                    steps.Add("hasRequiredAdditionalItems=" + hasItems + " canStart=" + canStart);
                    if (!canStart) return new { ok = false, error = "CanStart=false", steps = steps.ToArray() };

                    MachineProgressHelper.StartProgressTypeMachine(machine, chip);
                    steps.Add("started state=" + MachineProgressHelper.GetMachineState(machine));

                    int guard = 0;
                    while (!MachineProgressHelper.IsProgressTypeMachineFinished(machine) && guard++ < 500)
                        MachineProgressHelper.ContinueProgressTypeMachine(machine);
                    var prog = MachineProgressHelper.GetProgress(machine);
                    steps.Add("progress=" + prog.Item1 + "/" + prog.Item2 + " ticks=" + guard
                        + " finished=" + MachineProgressHelper.IsProgressTypeMachineFinished(machine));

                    if (hasItems) MachineProgressHelper.ConsumeRequiredAdditionalItems(chip, provided);
                    MachineProgressHelper.FinishProgressTypeMachine(machine);
                    steps.Add("machine state after finish=" + MachineProgressHelper.GetMachineState(machine));

                    List<GameItem> outs = MachineProgressHelper.GetFinishedItem(chip);
                    List<string> ids = new List<string>();
                    List<string> names = new List<string>();
                    if (outs != null)
                    {
                        foreach (GameItem o in outs)
                        {
                            if (o == null) continue;
                            ids.Add(o.identifier);
                            names.Add(o.name);
                            GeneralHelper.SetItemOwned(o, true);
                            GraphUtils.TryAcceptAllOrDestroy(EmporiumEntry.Instance.invElement, o, "inv full");
                        }
                    }
                    steps.Add("outputs=" + string.Join(",", ids.ToArray()));
                    return new { ok = ids.Count > 0, steps = steps.ToArray(), outputs = ids.ToArray(), outNames = names.ToArray() };
                }

                case "expr":
                {
                    // 当前客户的立绘与表情集信息
                    StoreClientMono mono = StoreClientMono.Instance;
                    string sprite = (mono != null && mono.image != null && mono.image.sprite != null)
                        ? mono.image.sprite.name : null;
                    StoreClient bp = null;
                    try { bp = PlayerStore.Instance.currentClientInstance?.GetClientBlueprint(); } catch { }
                    return new
                    {
                        ok = true,
                        current = bp == null ? null : bp.identifier,
                        blueprintSprite = bp == null ? null : bp.spriteName,
                        rendererSprite = sprite,
                        shootingMode = StoreUIManager.Instance.isShootingMode,
                    };
                }

                case "forceaccept":
                {
                    // 测试用：直接触发当前客户的"成交"回调（等价玩家点成交）
                    StoreClient bp = null;
                    try { bp = PlayerStore.Instance.currentClientInstance?.GetClientBlueprint(); } catch { }
                    if (bp == null) return new { ok = false, error = "no current client" };
                    if (bp.onDealAccepted == null) return new { ok = false, error = "onDealAccepted is null" };
                    bp.onDealAccepted();
                    return new { ok = true, triggered = true, client = bp.identifier };
                }

                case "shootmode":
                {
                    // shootmode 1 = 端起霰弹枪（切害怕），0 = 收起（切回默认）
                    bool on = parts.Length > 1 && parts[1] == "1";
                    if (on)
                    {
                        if (!StoreUIManager.Instance.isShootingMode) StoreUIManager.Instance.EnterShootingMode();
                    }
                    else
                    {
                        if (StoreUIManager.Instance.isShootingMode) StoreUIManager.Instance.ExitShootingMode();
                    }
                    return new { ok = true, shootingMode = StoreUIManager.Instance.isShootingMode };
                }

                case "dropsprite":
                {
                    // 测试用：把某个 sprite key 从 SpriteDict 里删掉，
                    // 模拟"游戏中途重建 SpriteDict"（结束一天 / 载入存档会发生）。
                    if (parts.Length < 2) throw new ArgumentException("dropsprite <key>");
                    string key = parts[1];
                    bool removed = false;
                    try
                    {
                        if (SpriteDict.Instance != null && SpriteDict.Instance.spriteDictionary != null)
                            removed = SpriteDict.Instance.spriteDictionary.Remove(key);
                    }
                    catch (Exception e) { return new { ok = false, error = e.Message }; }
                    bool stillThere = false;
                    try
                    {
                        stillThere = SpriteDict.Instance != null && SpriteDict.Instance.spriteDictionary != null
                                     && SpriteDict.Instance.spriteDictionary.ContainsKey(key);
                    }
                    catch { }
                    return new { ok = true, key = key, removed = removed, stillThere = stillThere };
                }

                case "hassprite":
                {
                    if (parts.Length < 2) throw new ArgumentException("hassprite <key>");
                    string key = parts[1];
                    bool has = false;
                    try
                    {
                        Sprite s = null;
                        has = SpriteDict.Instance != null && SpriteDict.Instance.spriteDictionary != null
                              && SpriteDict.Instance.spriteDictionary.TryGetValue(key, out s) && s != null;
                    }
                    catch { }
                    return new { ok = true, key = key, has = has };
                }

                case "clientinfo":
                {
                    // 当前客户的蓝图配置（意图/预算/采购类别/违禁品策略/开场白）
                    StoreClient bp = null;
                    try { bp = PlayerStore.Instance.currentClientInstance?.GetClientBlueprint(); } catch { }
                    if (bp == null) return new { ok = false, error = "no current client" };
                    List<string> tags = new List<string>();
                    try { foreach (string t in bp.clientBuyingTagList) tags.Add(t); } catch { }
                    List<string> chain = new List<string>();
                    try
                    {
                        Dialogue d = bp.mainDialogue;
                        int g = 0;
                        while (d != null && g++ < 20) { chain.Add(d.plainText); d = d.nextDialogue; }
                    }
                    catch { }
                    return new
                    {
                        ok = true,
                        id = bp.identifier,
                        displayName = bp.displayName,
                        intent = bp.clientIntent.ToString(),
                        budget = bp.GetBudget(),
                        noContraband = bp.noAcceptingContraband,
                        buyingTags = tags.ToArray(),
                        introChain = chain.ToArray(),
                        acceptLine = bp.acceptDealDialogue == null ? null : bp.acceptDealDialogue.plainText,
                        allDoneLine = bp.allDoneDialogue == null ? null : bp.allDoneDialogue.plainText,
                    };
                }

                case "modsource":
                {
                    // 验证「录音来源标注」是否已被屏蔽：直接调原版判定方法
                    StoreClient bp = null;
                    try { bp = PlayerStore.Instance.currentClientInstance?.GetClientBlueprint(); } catch { }
                    string name = "<no-client>";
                    string err = null;
                    try { name = ModSourceHelper.GetClientModName(bp); }
                    catch (Exception ex) { err = ex.Message; }
                    return new { ok = true, id = bp == null ? null : bp.identifier, modName = name, error = err };
                }

                case "accepts":
                {
                    // accepts <itemId> ["pure"|"high"|"base"|"rust"] —— 测当前客户的收货判定
                    if (parts.Length < 2) throw new ArgumentException("accepts <itemId> [quality]");
                    GameItem it = null;
                    try { it = DirectoryMaster.Item(parts[1]); } catch (Exception e) { return new { ok = false, error = e.Message }; }
                    if (it == null) return new { ok = false, error = "item not found: " + parts[1] };

                    int purity = -1;
                    try { purity = WaterHelper.GetWaterPurity(it); }
                    catch (Exception e) { return new { ok = false, error = "purity: " + e.Message }; }

                    int idx = -1;
                    try { idx = WaterFeatureHelper.GetPurityArrayIndex(purity); } catch { }
                    string display = null;
                    try { display = WaterFeatureHelper.GetCurrentWaterDisplay(it); } catch { }

                    bool? accepted = null;
                    string why = null;
                    try
                    {
                        var bp = PlayerStore.Instance.currentClientInstance?.GetClientBlueprint();
                        if (bp?.willAcceptItem != null) accepted = bp.willAcceptItem(it);
                        else why = "no willAcceptItem on current client";
                    }
                    catch (Exception e) { why = e.Message; }

                    return new
                    {
                        ok = true, item = parts[1], purity, purityIndex = idx, display,
                        accepted, note = why,
                        isWaterTag = it.IsTag("WATER"), isBrevageTag = it.IsTag("BREVAGE"),
                        isEmpty = WaterHelper.IsEmpty(it),
                    };
                }

                case "diagui":
                {
                    // 诊断：对话系统 / UI 层的可用状态（射击模式残留会让它们失活）
                    bool dialogGoActive = false, dialogInHierarchy = false;
                    try
                    {
                        var m = DialogUIManager.Instance;
                        if (m != null && m.gameObject != null)
                        {
                            dialogGoActive = m.gameObject.activeSelf;
                            dialogInHierarchy = m.gameObject.activeInHierarchy;
                        }
                    }
                    catch { }
                    return new
                    {
                        ok = true,
                        dialogGoActive,
                        dialogInHierarchy,
                        shootingMode = StoreUIManager.Instance.isShootingMode,
                        isShot = StoreUIManager.Instance.isShot,
                    };
                }

                case "discs":
                {
                    // 列出游戏光盘物品：能否创建、名称/价值/真伪条件
                    var rows = new List<object>();
                    string[] keys = { "thatgame","brokenring","blackape","biohazard","wasteland","blockcraft","neon2077","starfield" };
                    foreach (string k in keys)
                    {
                        foreach (string pre in new[] { "gd_g_", "gd_p_" })
                        {
                            string id = pre + k;
                            gameItemRow:
                            GameItem it = null;
                            string err = null;
                            try { it = DirectoryMaster.Item(id); }
                            catch (Exception e) { err = e.Message; }
                            if (it == null)
                            {
                                rows.Add(new { id, ok = false, error = err ?? "null" });
                                continue;
                            }
                            string lic = null, fake = null, real = null;
                            try
                            {
                                // 通用化：不写死 category，取这个物品上第一个带条件的 feature
                    ItemFeature f = null;
                    try
                    {
                        foreach (ItemFeature feat in it.itemFeatures)
                        {
                            if (feat != null && feat.useCondition) { f = feat; break; }
                        }
                    }
                    catch { }
                                if (f != null)
                                {
                                    lic = f.useCondition ? "cond" : "nocond";
                                    fake = f.fakeCondition == null ? null : f.fakeCondition.identifier;
                                    real = f.realCondition == null ? null : f.realCondition.identifier;
                                }
                            }
                            catch { }
                            rows.Add(new { id, ok = true, name = it.name, value = it.unitValue, sprite = it.spritePath, license = lic, fake, real });
                        }
                    }
                    GameItem blank = null;
                    try { blank = DirectoryMaster.Item("gd_blank"); } catch { }
                    return new { ok = true, count = rows.Count, blank = blank == null ? null : blank.name, rows };
                }

                case "discvalue":
                {
                    // discvalue <itemId> —— 读基础价 / 未鉴定市场价 / 暴露后市场价
                    if (parts.Length < 2) throw new ArgumentException("discvalue <itemId>");
                    GameItem it = null;
                    try { it = DirectoryMaster.Item(parts[1]); } catch (Exception e) { return new { ok = false, error = e.Message }; }
                    if (it == null) return new { ok = false, error = "not found" };

                    // 通用化：不写死 category，取这个物品上第一个带条件的 feature
                    ItemFeature f = null;
                    try
                    {
                        foreach (ItemFeature feat in it.itemFeatures)
                        {
                            if (feat != null && feat.useCondition) { f = feat; break; }
                        }
                    }
                    catch { }
                    long before = -1, after = -1;
                    bool exposedBefore = false, exposedAfter = false;
                    try
                    {
                        exposedBefore = f != null && f.IsExposed();
                        before = it.GetNegociatedValue();
                    }
                    catch { }
                    try
                    {
                        if (f != null) f.ExposeFeature();       // 模拟玩家鉴定过（暴露真实条件）
                        exposedAfter = f != null && f.IsExposed();
                        after = it.GetNegociatedValue();
                    }
                    catch { }
                    return new { ok = true, id = parts[1], unitValue = it.unitValue,
                                 exposedBefore, exposedAfter, valueBefore = before, valueAfter = after };
                }

                case "arcitem":
                {
                    // arcitem <itemId> —— 深空电玩：物品详情 + sprite 尺寸 + 5 个鉴定检查点
                    if (parts.Length < 2) throw new ArgumentException("arcitem <itemId>");
                    GameItem it = null;
                    try { it = DirectoryMaster.Item(parts[1]); } catch (Exception e) { return new { ok = false, error = e.Message }; }
                    if (it == null) return new { ok = false, error = "not found" };
                    string[] chkTags = { "ARC_CHK_SEAL", "ARC_CHK_LETTER", "ARC_CHK_SERIAL", "ARC_CHK_COLOR", "ARC_CHK_HUB" };
                    var checks = new List<int>();
                    foreach (var tg in chkTags)
                    {
                        int v = -99;
                        try { v = it.GetTagReadonly(tg).GetInt(); } catch { v = -98; }
                        checks.Add(v);
                    }
                    int sw = -1, sh = -1;
                    bool spriteFound = false;
                    try
                    {
                        var mods = ModLoader.Mods;
                        for (int i = 0; i < mods.Count; i++)
                        {
                            if (mods[i] == null || mods[i].Manifest == null) continue;
                            if (!mods[i].Manifest.ID.Equals("deepspace_arcade")) continue;
                            Sprite sp;
                            if (mods[i].Sprites.TryGetValue(it.spritePath, out sp))
                            {
                                spriteFound = true;
                                sw = (int)sp.rect.width;
                                sh = (int)sp.rect.height;
                            }
                        }
                    }
                    catch { }
                    var feats = new List<object>();
                    try
                    {
                        foreach (ItemFeature f in it.itemFeatures)
                        {
                            if (f == null) continue;
                            feats.Add(new { id = f.identifier, cat = f.category,
                                            fake = f.fakeCondition == null ? null : f.fakeCondition.identifier,
                                            real = f.realCondition == null ? null : f.realCondition.identifier,
                                            exposed = f.IsExposed(), mod = f.GetCurrentValueMod() });
                        }
                    }
                    catch { }
                    return new { ok = true, id = parts[1], name = it.name, value = it.unitValue,
                                 sprite = it.spritePath, spriteFound, sw, sh,
                                 gridW = sw < 0 ? -1 : sw / 16, gridH = sh < 0 ? -1 : sh / 16,
                                 checks, featCount = feats.Count, features = feats };
                }

                case "arcvalue":
                {
                    // arcvalue <itemId> —— 未鉴定 / 暴露后的市场价
                    if (parts.Length < 2) throw new ArgumentException("arcvalue <itemId>");
                    GameItem it = null;
                    try { it = DirectoryMaster.Item(parts[1]); } catch (Exception e) { return new { ok = false, error = e.Message }; }
                    if (it == null) return new { ok = false, error = "not found" };
                    long vBefore = -1;
                    try { vBefore = it.GetNegociatedValue(); } catch { }
                    try
                    {
                        foreach (ItemFeature f in it.itemFeatures)
                        {
                            if (f == null) continue;
                            if (f.category != null && (f.category.Equals("CATEGORY_GAME_LICENSE") || f.category.Equals("CATEGORY_GAME_DEFECT")))
                                try { if (!f.IsExposed()) f.ExposeFeature(false, false); } catch { }
                        }
                    }
                    catch { }
                    long vAfter = -1;
                    try { vAfter = it.GetNegociatedValue(); } catch { }
                    return new { ok = true, id = parts[1], unitValue = it.unitValue, valueBefore = vBefore, valueAfter = vAfter };
                }

                case "arcinspect":
                {
                    // arcinspect <itemId> —— 走原版 OnInspectItem 入口，看我们的检视层是否起来
                    if (parts.Length < 2) throw new ArgumentException("arcinspect <itemId>");
                    GameItem it = null;
                    try { it = DirectoryMaster.Item(parts[1]); } catch (Exception e) { return new { ok = false, error = e.Message }; }
                    if (it == null) return new { ok = false, error = "not found" };
                    try { it.DisableTag("IS_OWNED_TAG"); } catch { }
                    var ui = InspectionUIManager.Instance;
                    if (ui == null) return new { ok = false, error = "InspectionUIManager null" };
                    ui.OnInspectItem(it);
                    var canvases = new List<object>();
                    try
                    {
                        foreach (var c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                        {
                            if (c == null || c.gameObject == null) continue;
                            if (c.gameObject.name != "ArcDiscInspectCanvas") continue;
                            var imgs = c.GetComponentsInChildren<UnityEngine.UI.Image>(true);
                            var labels = c.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true);
                            canvases.Add(new {
                                active = c.gameObject.activeSelf, sorting = c.sortingOrder,
                                images = imgs.Length, activeImages = System.Array.FindAll(imgs, x => x != null && x.enabled && x.gameObject.activeInHierarchy).Length,
                                texts = System.Array.ConvertAll(labels, x => x == null ? "" : x.text),
                            });
                        }
                    }
                    catch (Exception e) { return new { ok = false, error = "scan: " + e.Message }; }
                    bool confrontOpen = false;
                    try { confrontOpen = ui.confrontPanel != null && ui.confrontPanel.activeSelf; } catch { }
                    string[] chkTags = { "ARC_CHK_SEAL", "ARC_CHK_LETTER", "ARC_CHK_SERIAL", "ARC_CHK_COLOR", "ARC_CHK_HUB" };
                    var instChecks = new List<int>();
                    foreach (var tg in chkTags)
                    {
                        int v = -99;
                        try { v = it.GetTagReadonly(tg).GetInt(); } catch { v = -98; }
                        instChecks.Add(v);
                    }
                    return new { ok = true, item = parts[1], canvasCount = canvases.Count, canvases,
                                 confrontOpen, panelOpen = ui.panel != null && ui.panel.activeSelf,
                                 checks = instChecks };
                }

                case "arcconfront":
                {
                    // arcconfront <itemId> <mask> —— 直接驱动对峙：mask 是 5 位位掩码（1=勾选该项）
                    if (parts.Length < 2) throw new ArgumentException("arcconfront <itemId> [mask]");
                    int mask = parts.Length > 2 ? int.Parse(parts[2]) : 0;
                    GameItem it = null;
                    try { it = DirectoryMaster.Item(parts[1]); } catch (Exception e) { return new { ok = false, error = e.Message }; }
                    if (it == null) return new { ok = false, error = "not found" };
                    try { it.DisableTag("IS_OWNED_TAG"); } catch { }
                    var ui = InspectionUIManager.Instance;
                    if (ui == null) return new { ok = false, error = "InspectionUIManager null" };
                    try { it.DisableTag("IS_OWNED_TAG"); } catch { }
                    ui.OnInspectItem(it);                 // 建立当前检视实例
                    string[] chk = { "ARC_CHK_SEAL", "ARC_CHK_LETTER", "ARC_CHK_SERIAL", "ARC_CHK_COLOR", "ARC_CHK_HUB" };
                    var truth = new List<int>();
                    for (int i = 0; i < chk.Length; i++)
                    {
                        int v = -99;
                        try { v = it.GetTagReadonly(chk[i]).GetInt(); } catch { }
                        truth.Add(v);
                    }
                    if (mask < 0)                         // -1 = 按真实缺陷自动勾选（测成功分支）
                    {
                        mask = 0;
                        for (int i = 0; i < truth.Count; i++) if (truth[i] == 1) mask |= (1 << i);
                    }
                    // 直接反射驱动判定逻辑（绕过 UI 时序问题），同时设一遍 toggle 做视觉验证
                    bool pickedSet = false;
                    bool? verdict = null;
                    try
                    {
                        var all = ui.confrontPanel == null ? null
                            : ui.confrontPanel.GetComponentsInChildren<UnityEngine.UI.Toggle>(true);
                        if (all != null)
                        {
                            var lst = new List<UnityEngine.UI.Toggle>();
                            foreach (var tg in all)
                                if (tg != null && tg.transform is RectTransform) lst.Add(tg);
                            lst.Sort((a, b) => ((RectTransform)b.transform).anchoredPosition.y
                                                   .CompareTo(((RectTransform)a.transform).anchoredPosition.y));
                            for (int i = 0; i < lst.Count && i < 5; i++)
                                lst[i].isOn = (mask & (1 << i)) != 0;
                            pickedSet = lst.Count >= 5;
                        }
                        var at = Type.GetType("DeepSpaceArcade.ArcInspect, DeepSpaceArcade");
                        if (at != null)
                        {
                            var m = at.GetMethod("TryConfront",
                                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                            if (m != null)
                            {
                                bool[] picked = new bool[5];
                                for (int i = 0; i < 5; i++) picked[i] = (mask & (1 << i)) != 0;
                                verdict = (bool)m.Invoke(null, new object[] { it, picked });
                            }
                        }
                    }
                    catch (Exception e) { return new { ok = false, error = "drive: " + e.Message }; }
                    long before = -1, after = -1;
                    try { before = it.GetNegociatedValue(); } catch { }
                    ui.OnConfront();                      // 走我们的 Prefix
                    bool exposed = false;
                    try
                    {
                        foreach (ItemFeature f in it.itemFeatures)
                        {
                            if (f == null) continue;
                            if (f.category != null && f.category.Equals("CATEGORY_GAME_LICENSE"))
                                exposed = f.IsExposed();
                        }
                    }
                    catch { }
                    try { after = it.GetNegociatedValue(); } catch { }
                    return new { ok = true, item = parts[1], mask, truth, pickedSet, verdict, exposed, valueBefore = before, valueAfter = after };
                }

                case "arclayers":
                {
                    // 检查放大镜用到的所有 sprite 是否都能取到
                    string[] keys = new string[] {
                        "gd_def_seal","gd_def_letter","gd_def_serial","gd_def_color","gd_def_hub",
                        "gd_chip_blank","gd_up_blank","arc_burner","arc_disc_case",
                        "hw_gpu_mk1","hw_gpu_mk2","hw_gpu_mk3","hw_ram_32x","hw_ram_64x","hw_ram_128x",
                        "gd_hi_thatgame","gd_hi_brokenring","gd_hi_blackape","gd_hi_biohazard",
                        "gd_hi_wasteland","gd_hi_blockcraft","gd_hi_neon2077","gd_hi_starfield",
                        "gd_box_up_thatgame","gd_box_up_brokenring","gd_box_up_blackape","gd_box_up_biohazard",
                        "gd_box_up_wasteland","gd_box_up_blockcraft","gd_box_up_neon2077","gd_box_up_starfield",
                        "gd_chip_thatgame","gd_chip_brokenring","gd_chip_blackape","gd_chip_biohazard",
                        "gd_chip_wasteland","gd_chip_blockcraft","gd_chip_neon2077","gd_chip_starfield",
                    };
                    var ok = new List<string>();
                    var miss = new List<string>();
                    var dims = new List<string>();
                    try
                    {
                        var mods = ModLoader.Mods;
                        LoadedMod target = null;
                        for (int i = 0; i < mods.Count; i++)
                        {
                            if (mods[i] == null || mods[i].Manifest == null) continue;
                            if (mods[i].Manifest.ID.Equals("deepspace_arcade")) { target = mods[i]; break; }
                        }
                        if (target == null) return new { ok = false, error = "mod not loaded" };
                        foreach (string k in keys)
                        {
                            Sprite sp;
                            if (target.Sprites.TryGetValue(k, out sp))
                            {
                                ok.Add(k);
                                dims.Add(k + "=" + (int)sp.rect.width + "x" + (int)sp.rect.height);
                            }
                            else miss.Add(k);
                        }
                    }
                    catch (Exception e) { return new { ok = false, error = e.Message }; }
                    return new { ok = true, hit = ok.Count, missCount = miss.Count, miss, dims };
                }

                case "arcperks":
                {
                    // 列出开局天赋表里属于本模组的条目
                    var mine = new List<object>();
                    var all = new List<string>();
                    try
                    {
                        if (StartingPerkList.Perks != null)
                        {
                            foreach (StartingPerk p in StartingPerkList.Perks)
                            {
                                if (p == null) continue;
                                all.Add(p.id);
                                if (p.id != null && p.id.StartsWith("arc_"))
                                    mine.Add(new { id = p.id, cost = p.cost, type = p.type.ToString(),
                                                   name = p.rawName, desc = p.rawDescription });
                            }
                        }
                    }
                    catch (Exception e) { return new { ok = false, error = e.Message }; }
                    return new { ok = true, total = all.Count, mineCount = mine.Count, mine, sample = all.Count > 12 ? all.GetRange(0, 12) : all };
                }

                case "arcbook":
                {
                    // arcbook [bookId] —— 打开 Paper 书并报告页面数
                    string bid = parts.Length > 1 ? parts[1] : "disc_manual";
                    PaperBookRegistry.Entry e = PaperBookRegistry.Find("deepspace_arcade", bid);
                    if (e == null) e = PaperBookRegistry.Resolve(bid);
                    if (e == null) return new { ok = false, error = "book not found: " + bid };
                    PaperUI ui = null;
                    try { ui = PaperBookRegistry.Open(e); } catch (Exception ex) { return new { ok = false, error = "open: " + ex.Message }; }
                    int pages = -1;
                    try { pages = e.data == null || e.data.pages == null ? -1 : e.data.pages.Count; } catch { }
                    return new { ok = ui != null, fullId = e.fullId, title = e.data == null ? null : e.data.title,
                                 pages, itemId = e.registeredItemId };
                }

                case "locdump":
                {
                    // locdump <table> [max] —— dump 原版本地化表，用来给文案模型当语感范例
                    if (parts.Length < 2) throw new ArgumentException("locdump <table> [max]");
                    string tblName = parts[1];
                    int max = parts.Length > 2 ? int.Parse(parts[2]) : 60;
                    var rows = new List<object>();
                    try
                    {
                        var settings = UnityEngine.Localization.Settings.LocalizationSettings.StringDatabase;
                        var table = settings.GetTable(tblName);
                        if (table == null) return new { ok = false, error = "table not found: " + tblName };
                        var shared = table.SharedData;
                        int n = 0;
                        foreach (var e in shared.Entries)
                        {
                            if (n++ >= max) break;
                            string v = null;
                            try { var entry = table.GetEntry(e.Key); v = entry == null ? null : entry.Value; } catch { }
                            if (string.IsNullOrEmpty(v)) continue;
                            rows.Add(new { key = e.Key, value = v });
                        }
                    }
                    catch (Exception e) { return new { ok = false, error = e.Message }; }
                    return new { ok = true, table = tblName, count = rows.Count, rows };
                }

                case "loctables":
                {
                    // 试探常见表名是否可用
                    string[] guess = { "UI", "Item", "Items", "NewGame", "MainMenu", "Dialogue", "Client", "Mechanic", "Interactable", "Perk", "Tooltip", "Paper" };
                    var hit = new List<string>();
                    try
                    {
                        var settings = UnityEngine.Localization.Settings.LocalizationSettings.StringDatabase;
                        foreach (var g in guess)
                        {
                            try { if (settings.GetTable(g) != null) hit.Add(g); } catch { }
                        }
                    }
                    catch (Exception e) { return new { ok = false, error = e.Message }; }
                    return new { ok = true, tables = hit };
                }

                case "arctools":
                {
                    // 放大镜在目录里能不能造出来 + 我们的物品是否带 INSPECTABLE_TAG
                    bool hasMag = false;
                    string magName = null;
                    try
                    {
                        GameItem mag = DirectoryMaster.Item("magnifier");
                        if (mag != null) { hasMag = true; magName = mag.name; }
                    }
                    catch (Exception e) { return new { ok = false, error = "magnifier: " + e.Message }; }
                    var probeIds = new List<object>();
                    foreach (var id in new[] { "gd_p_thatgame", "gd_g_thatgame", "hw_gpu_mk2_refurb", "hw_gpu_mk2" })
                    {
                        try
                        {
                            GameItem it = DirectoryMaster.Item(id);
                            probeIds.Add(new { id, inspectable = it.IsTag("INSPECTABLE_TAG"),
                                               name = it.name });
                        }
                        catch (Exception e) { probeIds.Add(new { id, error = e.Message }); }
                    }
                    return new { ok = true, hasMagnifier = hasMag, magnifierName = magName, probeIds };
                }

                case "arcgivemag":
                {
                    try
                    {
                        GameItem mag = DirectoryMaster.Item("magnifier");
                        if (mag == null) return new { ok = false, error = "magnifier not in directory" };
                        GraphUtils.EmporiumTryAdd(EmporiumEntry.Instance.invElement, mag);
                        return new { ok = true, added = mag.name };
                    }
                    catch (Exception e) { return new { ok = false, error = e.Message }; }
                }

                case "arcvanilla":
                {
                    string[] candidates = { "packet_red_cigarette", "red_cigarette", "cigarette_packet",
                        "packet_blue_cigarette", "ins_injector", "injector", "food_stamp" };
                    var tried = new List<object>();
                    GameItem hit = null;
                    string hitId = null;
                    try
                    {
                        foreach (var cid in candidates)
                        {
                            GameItem gi = null;
                            try { gi = DirectoryMaster.Item(cid); } catch { }
                            if (gi == null) { tried.Add(new { id = cid, found = false }); continue; }
                            bool inspectable = gi.IsTag("INSPECTABLE_TAG");
                            bool cig = gi.IsTag("CIGARETTE_TAG");
                            bool inj = gi.IsTag("INS_INJECTOR_TAG");
                            tried.Add(new { id = cid, found = true, inspectable, cig, inj, name = gi.name });
                            if (inspectable && (cig || inj)) { hit = gi; hitId = cid; break; }
                        }
                    }
                    catch (Exception e) { return new { ok = false, error = e.Message }; }
                    if (hit == null) return new { ok = false, error = "no vanilla inspectable item", tried };
                    try { hit.DisableTag("IS_OWNED_TAG"); } catch { }
                    var uiv = InspectionUIManager.Instance;
                    if (uiv == null) return new { ok = false, error = "InspectionUIManager null" };
                    uiv.OnInspectItem(hit);
                    var geo = new List<object>();
                    try
                    {
                        RectTransform prt = uiv.panel.transform as RectTransform;
                        geo.Add(new { who = "panel", size = prt == null ? "?" : prt.rect.width + "x" + prt.rect.height });
                        if (uiv.cigaretteUISmall != null)
                        {
                            RectTransform r = uiv.cigaretteUISmall.transform as RectTransform;
                            if (r != null) geo.Add(new { who = "cigSmall", pos = r.anchoredPosition.ToString(), size = r.sizeDelta.ToString(), anchor = r.anchorMin.ToString() });
                        }
                        if (uiv.cigaretteUILarge != null)
                        {
                            RectTransform r = uiv.cigaretteUILarge.transform as RectTransform;
                            if (r != null) geo.Add(new { who = "cigLarge", pos = r.anchoredPosition.ToString(), size = r.sizeDelta.ToString(), anchor = r.anchorMin.ToString() });
                        }
                        if (uiv.confrontPanel != null)
                        {
                            RectTransform r = uiv.confrontPanel.transform as RectTransform;
                            if (r != null) geo.Add(new { who = "confront", pos = r.anchoredPosition.ToString(), size = r.sizeDelta.ToString() });
                        }
                    }
                    catch { }
                    return new { ok = true, opened = hitId, tried, geo };
                }

                case "arcmove":
                {
                    // arcmove <x> <y> <size> —— 实时调盘面层位置与尺寸（免重启调试）
                    if (parts.Length < 4) throw new ArgumentException("arcmove <x> <y> <size>");
                    float mx = float.Parse(parts[1]);
                    float my = float.Parse(parts[2]);
                    float msz = float.Parse(parts[3]);
                    var at = Type.GetType("DeepSpaceArcade.ArcInspect, DeepSpaceArcade");
                    if (at == null) return new { ok = false, error = "ArcInspect not found" };
                    var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
                    var faceField = at.GetField("_faceGo", bf);
                    var defectField = at.GetField("_defectGos", bf);
                    var face = faceField == null ? null : faceField.GetValue(null) as GameObject;
                    if (face == null) return new { ok = false, error = "_faceGo is null" };
                    var moved = new List<object>();
                    var faceRt = face.GetComponent<RectTransform>();
                    if (faceRt != null)
                    {
                        faceRt.sizeDelta = new Vector2(msz, msz);
                        faceRt.anchoredPosition = new Vector2(mx, my);
                        moved.Add(new { who = "face", pos = faceRt.anchoredPosition.ToString(), size = faceRt.sizeDelta.ToString() });
                    }
                    var arr = defectField == null ? null : defectField.GetValue(null) as GameObject[];
                    if (arr != null)
                    {
                        foreach (var go in arr)
                        {
                            if (go == null) continue;
                            var r = go.GetComponent<RectTransform>();
                            if (r == null) continue;
                            r.sizeDelta = new Vector2(msz, msz);
                            r.anchoredPosition = new Vector2(mx, my);
                        }
                        moved.Add(new { who = "defects", n = arr.Length });
                    }
                    return new { ok = true, moved };
                }

                case "arcuihier":
                {
                    var ui = InspectionUIManager.Instance;
                    if (ui == null) return new { ok = false, error = "no ui" };
                    var chain = new List<object>();
                    try
                    {
                        Transform t = ui.magnifyingGlass == null ? null : ui.magnifyingGlass.transform;
                        int depth = 0;
                        while (t != null && depth++ < 8)
                        {
                            var comps = new List<string>();
                            foreach (var c in t.GetComponents<Component>())
                            {
                                if (c == null) continue;
                                comps.Add(c.GetType().Name);
                            }
                            RectTransform rt = t as RectTransform;
                            chain.Add(new {
                                name = t.name,
                                comps = comps,
                                size = rt == null ? "?" : rt.rect.width + "x" + rt.rect.height,
                                scale = t.localScale.x,
                                isPanel = ui.panel != null && t.gameObject == ui.panel,
                            });
                            t = t.parent;
                        }
                    }
                    catch (Exception e) { return new { ok = false, error = e.Message }; }
                    var kids = new List<object>();
                    try
                    {
                        if (ui.panel != null)
                        {
                            Transform pt = ui.panel.transform;
                            for (int i = 0; i < pt.childCount && i < 24; i++)
                            {
                                Transform c = pt.GetChild(i);
                                RectTransform rt = c as RectTransform;
                                var comps = new List<string>();
                                foreach (var cc in c.GetComponents<Component>())
                                    if (cc != null) comps.Add(cc.GetType().Name);
                                kids.Add(new { i, name = c.name, active = c.gameObject.activeSelf,
                                               size = rt == null ? "?" : rt.rect.width + "x" + rt.rect.height,
                                               pos = rt == null ? "?" : rt.anchoredPosition.ToString(),
                                               comps });
                            }
                        }
                    }
                    catch { }
                    return new { ok = true, chain, panelChildren = kids };
                }

                case "arcrealhier":
                {
                    var ui = InspectionUIManager.Instance;
                    if (ui == null) return new { ok = false, error = "no ui" };
                    Func<Component, object> dumpChain = (comp) => {
                        if (comp == null) return "null";
                        var list = new List<object>();
                        Transform t = comp.transform;
                        while (t != null && list.Count < 8)
                        {
                            var cs = new List<string>();
                            foreach (var cc in t.GetComponents<Component>())
                                if (cc != null) cs.Add(cc.GetType().Name);
                            RectTransform rt = t as RectTransform;
                            list.Add(new {
                                name = t.name,
                                sibling = t.GetSiblingIndex(),
                                pos = rt == null ? t.localPosition.ToString() : rt.anchoredPosition.ToString(),
                                size = rt == null ? "?" : rt.rect.width + "x" + rt.rect.height,
                                scale = t.localScale.ToString(),
                                comps = cs
                            });
                            if (ui.panel != null && t.gameObject == ui.panel) break;
                            t = t.parent;
                        }
                        return list;
                    };
                    var glassKids = new List<object>();
                    if (ui.magnifyingGlass != null)
                    {
                        Transform gt = ui.magnifyingGlass.transform;
                        for (int i = 0; i < gt.childCount; i++)
                        {
                            Transform kt = gt.GetChild(i);
                            var cs = new List<string>();
                            foreach (var cc in kt.GetComponents<Component>())
                                if (cc != null) cs.Add(cc.GetType().Name);
                            RectTransform rt = kt as RectTransform;
                            glassKids.Add(new {
                                i, name = kt.name, active = kt.gameObject.activeSelf,
                                pos = rt == null ? kt.localPosition.ToString() : rt.anchoredPosition.ToString(),
                                size = rt == null ? "?" : rt.rect.width + "x" + rt.rect.height,
                                comps = cs,
                                grandKids = kt.childCount
                            });
                        }
                    }
                    return new {
                        ok = true,
                        ribSmallChain = dumpChain(ui.ribwichUISmall),
                        ribLargeChain = dumpChain(ui.ribwichUILarge),
                        cigSmallChain = dumpChain(ui.cigaretteUISmall),
                        cigLargeChain = dumpChain(ui.cigaretteUILarge),
                        glassChain = dumpChain(ui.magnifyingGlass == null ? null : ui.magnifyingGlass.transform),
                        glassChildren = glassKids
                    };
                }

                case "arcgive":
                {
                    // arcgive <itemId> [count] —— 把物品放上柜台，用于真机摆拍验收
                    if (parts.Length < 2) throw new ArgumentException("arcgive <itemId> [count]");
                    int n = parts.Length > 2 ? int.Parse(parts[2]) : 1;
                    var added = new List<object>();
                    for (int i = 0; i < n; i++)
                    {
                        try
                        {
                            GameItem it = DirectoryMaster.Item(parts[1]);
                            if (it == null) return new { ok = false, error = "not found: " + parts[1] };
                            it.DisableTag("IS_OWNED_TAG");
                            GraphUtils.EmporiumTryAdd(EmporiumEntry.Instance.invElement, it);
                            added.Add(new { id = it.identifier, name = it.name, sprite = it.spritePath });
                        }
                        catch (Exception e) { return new { ok = false, error = e.Message }; }
                    }
                    return new { ok = true, count = added.Count, added };
                }

                case "arcclients":
                {
                    var hit = new List<string>();
                    string err = null;
                    try
                    {
                        foreach (var kv in StoreClientListDict.storeClientDict)
                            if (kv.Key != null && kv.Key.StartsWith("arc_")) hit.Add(kv.Key);
                    }
                    catch (Exception e) { err = e.Message; }
                    bool inPool = false;
                    try
                    {
                        // 直接造一个试试，能造出来说明字典注册成功
                        GameItem probeDummy = null;
                        var sc = StoreClientListDict.CreateStoreClient("arc_gamer");
                        inPool = sc != null;
                    }
                    catch (Exception e) { err = (err ?? "") + " | create: " + e.Message; }
                    return new { ok = err == null, registered = hit, canCreateGamer = inPool, error = err };
                }

                case "enablemod":
                {
                    if (parts.Length < 2) throw new ArgumentException("enablemod <modId> [0|1]");
                    bool on = parts.Length < 3 || parts[2] != "0";
                    bool before = ModLoader.IsModEnabled(parts[1]);
                    ModLoader.SetModEnabled(parts[1], on);
                    bool after = ModLoader.IsModEnabled(parts[1]);
                    return new { ok = true, id = parts[1], before, after, restartRequired = before != after };
                }

                case "quit":
                    // 让游戏自己走正常退出流程（触发 OnApplicationQuit），
                    // 这样部署新 DLL 时文件锁会被释放，而不用外部强杀进程。
                    UnityEngine.Application.Quit();
                    return new { ok = true, quitting = true };

                case "verify_v06":
                {
                    try
                    {
                        bool hasVerdict = DirectoryMaster.Has<GameItem>("freya_verdict");
                        bool hasReplica = DirectoryMaster.Has<GameItem>("freya_verdict_replica");
                        bool hasChip = DirectoryMaster.Has<GameItem>("freya_chip_verdict_replica");
                        bool hasCard = DirectoryMaster.Has<GameItem>("freya_business_card");
                        bool hasZeus = DirectoryMaster.Has<GameItem>("freya_zeus_briefing");

                        GameItem verdict = hasVerdict ? DirectoryMaster.Item("freya_verdict") : null;
                        GameItem replica = hasReplica ? DirectoryMaster.Item("freya_verdict_replica") : null;
                        GameItem chip = hasChip ? DirectoryMaster.Item("freya_chip_verdict_replica") : null;
                        GameItem card = PaperBookRegistry.SpawnItem("freya_cornell:business_card");
                        GameItem zeus = PaperBookRegistry.SpawnItem("freya_cornell:zeus_briefing");

                        string[] allClients = new string[]
                        {
                            "freya_story", "freya_scrap", "freya_gate_intro", "freya_firstjob",
                            "freya_favor", "freya_record", "freya_record_no", "freya_epilogue",
                            "freya_premium", "freya_gun_order", "freya_courier", "freya_arms_connoisseur"
                        };
                        var clientInfo = new List<object>();
                        foreach (string cid in allClients)
                        {
                            StoreClient sc = StoreClientListDict.CreateStoreClient(cid);
                            clientInfo.Add(new
                            {
                                id = cid,
                                registered = StoreClientListDict.storeClientDict.ContainsKey(cid),
                                displayName = sc != null ? sc.displayName : null,
                                intent = sc != null ? sc.clientIntent.ToString() : null,
                                firstLine = (sc != null && sc.mainDialogue != null) ? sc.mainDialogue.plainText : null
                            });
                        }

                        // 测试武器装配件扩展：同一个下导轨不能同时装 laser2 和 grip，所以分别在 verdict 上测 laser2、在 replica 上测 grip
                        string[] testModsV = { "rds", "laser2", "barrel", "stock", "match_barrel" };
                        var fittedList = new List<string>();
                        if (verdict != null)
                        {
                            foreach (string mid in testModsV)
                            {
                                int b = verdict.FindAllChildItems().Count;
                                PreBuiltItemHelper.FitGunMod(verdict, mid);
                                if (verdict.FindAllChildItems().Count > b) fittedList.Add(mid);
                            }
                        }
                        if (replica != null)
                        {
                            int b = replica.FindAllChildItems().Count;
                            PreBuiltItemHelper.FitGunMod(replica, "grip");
                            if (replica.FindAllChildItems().Count > b) fittedList.Add("grip(replica)");
                        }
                        int shapeW = verdict != null ? verdict.modifiedShape.width : -1;
                        int shapeH = verdict != null ? verdict.modifiedShape.height : -1;
                        int rShapeW = replica != null ? replica.modifiedShape.width : -1;
                        int rShapeH = replica != null ? replica.modifiedShape.height : -1;

                        // 测试展示柜吸引与吸引力加成（临时放入 showcase 测完立即移出销毁，零残留）
                                                bool hadPermit = !PermitHelper.IsNoGunPermit();
                        if (!hadPermit && PlayerStore.Instance.ActivePermits != null)
                        {
                            PlayerStore.Instance.ActivePermits.Add(("FIREARM", 1));
                        }
                        int baseAttr = PlayerStore.Instance.GetCurrentStoreAttractiveness();

                        int verdictAttr = baseAttr;
                        var verdictPreds = new List<string>();
                        if (verdict != null && EmporiumEntry.Instance != null && EmporiumEntry.Instance.showcaseElement != null)
                        {
                            GeneralHelper.SetItemOwned(verdict, true);
                            EmporiumEntry.Instance.showcaseElement.UncheckedAccept(verdict);
                            verdictAttr = PlayerStore.Instance.GetCurrentStoreAttractiveness();
                            foreach (var p in ShowcaseHelper.GetDisplayCasePrediction())
                            {
                                verdictPreds.Add(p.Item1 + ":" + p.Item2 + ":" + p.Item3 + ":" + StoreClientListDict.GetClientDisplayName(p.Item1));
                            }
                            EmporiumEntry.Instance.showcaseElement.Expel(verdict);
                        }

                        int replicaAttr = baseAttr;
                        var replicaPreds = new List<string>();
                        if (replica != null && EmporiumEntry.Instance != null && EmporiumEntry.Instance.showcaseElement != null)
                        {
                            GeneralHelper.SetItemOwned(replica, true);
                            EmporiumEntry.Instance.showcaseElement.UncheckedAccept(replica);
                            replicaAttr = PlayerStore.Instance.GetCurrentStoreAttractiveness();
                            foreach (var p in ShowcaseHelper.GetDisplayCasePrediction())
                            {
                                replicaPreds.Add(p.Item1 + ":" + p.Item2 + ":" + p.Item3 + ":" + StoreClientListDict.GetClientDisplayName(p.Item1));
                            }
                            EmporiumEntry.Instance.showcaseElement.Expel(replica);
                        }

                        if (!hadPermit && PlayerStore.Instance.ActivePermits != null)
                        {
                            PlayerStore.Instance.ActivePermits.RemoveAll(p => p.Item1 == "FIREARM" && p.Item2 == 1);
                        }

                        string vName = verdict != null ? verdict.name : null;
                        long vVal = verdict != null ? verdict.unitValue : -1;
                        bool vModSprite = verdict != null && verdict.useSpriteFromMod;
                        bool rModSprite = replica != null && replica.useSpriteFromMod;
                        bool chipModSprite = chip != null && chip.useSpriteFromMod;
                        string rName = replica != null ? replica.name : null;
                        long rVal = replica != null ? replica.unitValue : -1;
                        string cName = chip != null ? chip.name : null;
                        long cVal = chip != null ? chip.unitValue : -1;
                        int cW = chip != null ? chip.shape.width : -1;
                        int cH = chip != null ? chip.shape.height : -1;
                        string cardName = card != null ? card.name : null;
                        string zeusName = zeus != null ? zeus.name : null;

                        if (verdict != null) verdict.Destroy();
                        if (replica != null) replica.Destroy();
                        if (chip != null) chip.Destroy();
                        if (card != null) card.Destroy();
                        if (zeus != null) zeus.Destroy();

                        return new
                        {
                            ok = true,
                            saveSlot = PlayerStore.Instance.saveSlotId,
                            items = new
                            {
                                hasVerdict, vName, vVal, vModSprite,
                                fittedMods = fittedList.ToArray(), moddedShape = shapeW + "x" + shapeH,
                                replicaGripShape = rShapeW + "x" + rShapeH,
                                hasReplica, rName, rVal, rModSprite,
                                hasChip, cName, cVal, chipModSprite, chipShape = cW + "x" + cH,
                                hasCard, cardName,
                                hasZeus, zeusName
                            },
                            showcase = new
                            {
                                baseAttr,
                                verdictAttr,
                                verdictDelta = verdictAttr - baseAttr,
                                verdictPredictions = verdictPreds.ToArray(),
                                replicaAttr,
                                replicaDelta = replicaAttr - baseAttr,
                                replicaPredictions = replicaPreds.ToArray()
                            },
                            clients = clientInfo.ToArray()
                        };
                    }
                    catch (Exception ex)
                    {
                        return new { ok = false, error = ex.ToString() };
                    }
                }

                default:
                    throw new ArgumentException("unknown command: " + verb);
            }
        }

        /// <summary>按 id 取一个目录物品，取不到就返回 null（不抛）。</summary>
        private static GameItem SafeItemOrNull(string id)
        {
            try { return DirectoryMaster.Item(id); }
            catch { return null; }
        }

        /// <summary>在玩家所有物品里找一台 3D 打印机（家具 id 是 "printer"）。</summary>
        private static GameItem FindPrinter()
        {
            try
            {
                foreach (GameItem it in EmporiumEntry.Instance.GetAllOwnedItems())
                    if (it != null && it.identifier == "printer") return it;
            }
            catch { }
            return null;
        }

        // ---------------------------------------------------------------- 辅助

        private static int StackCount()
        {
            try { return PlayerStore.Instance.storeClientManager.clientStack.Count; }
            catch { return -1; }
        }

        private static bool FreyaInStack()
        {
            try
            {
                foreach (StoreClient c in PlayerStore.Instance.storeClientManager.clientStack)
                    if (c != null && c.identifier == "freya_story") return true;
            }
            catch { }
            return false;
        }

        /// <summary>当前客户栈的 identifier 列表（顺序即排队顺序）。</summary>
        private static string[] StackList()
        {
            List<string> ids = new List<string>();
            try
            {
                foreach (StoreClient c in PlayerStore.Instance.storeClientManager.clientStack)
                    ids.Add(c == null ? "(null)" : c.identifier);
            }
            catch { }
            return ids.ToArray();
        }

        private static string CurrentClientId()
        {
            try
            {
                StoreClientInstance inst = PlayerStore.Instance.currentClientInstance;
                if (inst == null) return null;
                StoreClient bp = inst.GetClientBlueprint();
                return bp != null ? bp.identifier : null;
            }
            catch { return null; }
        }

        private static string StoreStateName()
        {
            try { return PlayerStore.Instance.storeState.ToString(); }
            catch { return null; }
        }

        private static object ShutterInfo()
        {
            try
            {
                StoreShutterButton sb = StoreShutterButton.Instance;
                if (sb == null) return null;
                return new { activeSelf = sb.gameObject.activeSelf, name = sb.gameObject.name };
            }
            catch { return null; }
        }

        private static bool FrontVisible()
        {
            try { return EmporiumEntry.Instance.frontInvWindow.IsVisible(); }
            catch { return false; }
        }

        /// <summary>卷帘门当前是否处于关闭视觉（读 StoreShutterButton 的私有 isClosed）。</summary>
        private static bool ShutterIsClosed()
        {
            try
            {
                StoreShutterButton sb = StoreShutterButton.Instance;
                if (sb == null) return true;
                var f = typeof(StoreShutterButton).GetField("isClosed",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (f == null) return true;
                return (bool)f.GetValue(sb);
            }
            catch { return true; }
        }

        private static float ShutterY()
        {
            try { return StoreShutterButton.Instance.shutterGameObject.transform.position.y; }
            catch { return float.NaN; }
        }

        private static object MonoInfo()
        {
            try
            {
                StoreClientMono m = StoreClientMono.Instance;
                if (m == null) return null;
                string sprite = null;
                if (m.image != null && m.image.sprite != null) sprite = m.image.sprite.name;
                return new { activeSelf = m.gameObject.activeSelf, activeInHierarchy = m.gameObject.activeInHierarchy, sprite = sprite };
            }
            catch { return null; }
        }

        private static object OwnedSummary()
        {
            try
            {
                List<GameItem> items = EmporiumEntry.Instance.GetAllOwnedItems();
                int guns = 0;
                List<string> gunIds = new List<string>();
                foreach (GameItem it in items)
                {
                    if (it == null) continue;
                    if (it.IsTag("ADV_GUN_TAG"))
                    {
                        guns++;
                        if (gunIds.Count < 6) gunIds.Add(it.identifier);
                    }
                }
                return new { total = items.Count, guns = guns, gunIds = gunIds.ToArray() };
            }
            catch (Exception e) { return new { error = e.Message }; }
        }

        private static object FrontTableSummary()
        {
            try
            {
                GameInventory inv = EmporiumEntry.Instance.frontInvinvElement;
                if (inv == null) return null;
                List<string> ids = new List<string>();
                foreach (GameItem it in inv.childItems)
                    if (it != null) ids.Add(it.identifier);
                return new { count = inv.childItems.Count, ids = ids.ToArray() };
            }
            catch (Exception e) { return new { error = e.Message }; }
        }

        /// <summary>
        /// 立绘尺寸诊断：当前 sprite、一个原版客户立绘、相机参数放在一起报，
        /// 好一次算准 ppu —— 凭感觉调必然来回返工。
        /// </summary>
        private static object SpriteDetail()
        {
            List<object> items = new List<object>();
            try
            {
                StoreClientMono m = StoreClientMono.Instance;
                SpriteRenderer sr = m != null ? m.image : null;
                if (sr != null && sr.sprite != null)
                {
                    items.Add(new
                    {
                        who = "current",
                        name = sr.sprite.name,
                        rect = sr.sprite.rect.ToString(),
                        pivot = sr.sprite.pivot.ToString(),
                        ppu = sr.sprite.pixelsPerUnit,
                        spriteSize = sr.sprite.bounds.size.ToString("F4"),
                        worldSize = sr.bounds.size.ToString("F4"),
                        worldCenter = sr.bounds.center.ToString("F4"),
                        pos = sr.transform.position.ToString("F4"),
                        scale = sr.transform.localScale.ToString("F4"),
                        layer = sr.sortingLayerName,
                        order = sr.sortingOrder,
                        enabled = sr.enabled,
                        color = sr.color.ToString(),
                    });
                }
                else items.Add(new { who = "current", error = "no sprite renderer" });

                try
                {
                    string key = SpriteDict.GetRandomLowerFemaleSpriteName();
                    Sprite vs = null;
                    if (!string.IsNullOrEmpty(key) && SpriteDict.Instance != null &&
                        SpriteDict.Instance.spriteDictionary.TryGetValue(key, out vs) && vs != null)
                    {
                        items.Add(new
                        {
                            who = "vanilla",
                            name = key,
                            rect = vs.rect.ToString(),
                            pivot = vs.pivot.ToString(),
                            ppu = vs.pixelsPerUnit,
                            spriteSize = vs.bounds.size.ToString("F4"),
                        });
                    }
                    else items.Add(new { who = "vanilla", error = "key miss: " + key });
                }
                catch (Exception ex) { items.Add(new { who = "vanilla", error = ex.Message }); }

                Camera cam = Camera.main;
                return new
                {
                    ok = true,
                    camera = cam == null ? null : new
                    {
                        orthographic = cam.orthographic,
                        orthoSize = cam.orthographicSize,
                        pos = cam.transform.position.ToString("F4"),
                        pixelHeight = cam.pixelHeight,
                        pixelWidth = cam.pixelWidth,
                    },
                    items = items.ToArray(),
                };
            }
            catch (Exception e)
            {
                return new { ok = false, error = e.ToString() };
            }
        }

        private static bool GateOpen()
        {
            try
            {
                bool gunsmith = PlayerStore.Instance != null && PlayerStore.Instance.IsGunsmithStart();
                bool permit = !PermitHelper.IsNoGunPermit();
                return gunsmith || permit;
            }
            catch { return false; }
        }

        // ---------------------------------------------------------- 状态读写

        private const string StateKey = "__freya_state__";

        private static string StateRaw()
        {
            try
            {
                string v = null;
                if (PlayerStore.Instance != null && PlayerStore.Instance.itemDisplayNameCache != null)
                    PlayerStore.Instance.itemDisplayNameCache.TryGetValue(StateKey, out v);
                return v;
            }
            catch { return null; }
        }

        private static int StateValue(string raw, string key)
        {
            if (string.IsNullOrEmpty(raw)) return -1;
            string prefix = key + "=";
            foreach (string part in raw.Split('|'))
                if (part.StartsWith(prefix, StringComparison.Ordinal))
                {
                    int v;
                    if (int.TryParse(part.Substring(prefix.Length), out v)) return v;
                }
            return -1;
        }

        private static bool HasFlag(string raw, string flag)
        {
            if (string.IsNullOrEmpty(raw)) return false;
            foreach (string part in raw.Split('|'))
                if (part == flag) return true;
            return false;
        }

        private static void WriteRaw(string next)
        {
            PlayerStore.Instance.itemDisplayNameCache[StateKey] = next;
            Debug.Log("[FreyaProbe] state <- " + next);
        }

        private static void WriteStateValue(string key, int value)
        {
            string raw = StateRaw() ?? "";
            string prefix = key + "=";
            List<string> keep = new List<string>();
            foreach (string part in raw.Split('|'))
            {
                if (string.IsNullOrEmpty(part)) continue;
                if (part.StartsWith(prefix, StringComparison.Ordinal)) continue;
                keep.Add(part);
            }
            keep.Add(prefix + value);
            WriteRaw(string.Join("|", keep.ToArray()));
        }

        private static void ToggleFlag(string flag, bool on)
        {
            string raw = StateRaw() ?? "";
            List<string> keep = new List<string>();
            foreach (string part in raw.Split('|'))
            {
                if (string.IsNullOrEmpty(part)) continue;
                if (part == flag) continue;
                keep.Add(part);
            }
            if (on) keep.Add(flag);
            WriteRaw(string.Join("|", keep.ToArray()));
        }
    }
}
