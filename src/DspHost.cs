using System;

namespace DeepSpacePawn
{
    /// <summary>
    /// 宿主访问统一守卫：安全读取 PlayerStore / 天数 / 店内就绪态，
    /// 彻底杜绝在未进档时直接访问 PlayerStore.Instance 触发半初始化实例化。
    /// </summary>
    internal static class DspHost
    {
        /// <summary>仅当 PlayerStore 已真实初始化时返回实例，否则返回 null。</summary>
        internal static PlayerStore Store => PlayerStore.HasInstance ? PlayerStore.Instance : null;

        /// <summary>当前是否处于可交互的店内存档内（标准五层就绪链）。</summary>
        internal static bool IsStoreReady =>
            PlayerStore.HasInstance
            && EmporiumEntry.Instance != null
            && EmporiumEntry.Instance.invElement != null
            && StoreUIManager.Instance != null
            && PlayerStore.Instance.playerLocation == 0
            && (MapUIManager.Instance == null || !MapUIManager.Instance.IsOutside);

        /// <summary>安全读取当前天数（未就绪时返回 fallback）。</summary>
        internal static int Day(int fallback = -1)
        {
            return StoreStation.Instance != null ? StoreStation.Instance.dayCounter : fallback;
        }

        /// <summary>安全打发当前柜台客人。</summary>
        internal static void DismissCurrentClient(bool callNextWhenPossible = false)
        {
            PlayerStore store = Store;
            if (store != null)
            {
                store.DismissCurrentClient(callNextWhenPossible: callNextWhenPossible);
            }
        }

        /// <summary>
        /// 收尾台词读完后到真正离场的留白（秒）。
        /// 原版 Dialogue.endActionDelay 默认 1.1 秒 —— 玩家刚读完"下次见"人就没了，
        /// 观感上等于那句话白说。这里统一拉到 2.2 秒，和深空电玩那边保持一致。
        /// </summary>
        internal const float LingerSeconds = 2.2f;

        /// <summary>读取散客在 itemDisplayNameCache 里的上次到访天数。</summary>
        internal static int ReadLastVisitDay(string stateKey)
        {
            PlayerStore store = Store;
            if (store == null || store.itemDisplayNameCache == null) return -1;
            string raw;
            if (!store.itemDisplayNameCache.TryGetValue(stateKey, out raw) || string.IsNullOrEmpty(raw))
                return -1;
            foreach (string part in raw.Split('|'))
            {
                if (part.StartsWith("lastday=", StringComparison.Ordinal))
                {
                    int v;
                    if (int.TryParse(part.Substring("lastday=".Length), out v)) return v;
                }
            }
            return -1;
        }

        /// <summary>安全生成物品：先查 DirectoryMaster.Has&lt;GameItem&gt;，缺失时返回 null 而不抛异常。</summary>
        internal static GameItem TrySpawnItem(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (!DirectoryMaster.Has<GameItem>(id))
            {
                DspLog.Warn("spawn skipped: item id not registered (" + id + ")");
                return null;
            }
            return DirectoryMaster.Item(id);
        }

        /// <summary>写入散客上次到访天数。</summary>
        internal static void WriteLastVisitDay(string stateKey, int day)
        {
            PlayerStore store = Store;
            if (store == null || store.itemDisplayNameCache == null) return;
            store.itemDisplayNameCache[stateKey] = "lastday=" + day;
        }
    }
}
