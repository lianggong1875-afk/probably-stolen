using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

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

        /// <summary>
        /// 返回真正登记在 DirectoryMaster.singletonInstance[typeof(GameItem)] 中的 ModItemDirectory。
        /// 严禁向未被 DirectoryMaster 收编的场景黑洞目录调用 Add()：
        /// 原版 Directory.Add 会先调 DirectoryMaster.Remove 清掉真正在册目录里的条目，再写入黑洞！
        /// </summary>
        internal static ModItemDirectory FindRegisteredModItemDirectory()
        {
            try
            {
                object dictObj = ModReflect.GetStatic<object>(typeof(DirectoryMaster), "singletonInstance");
                IDictionary dict = dictObj as IDictionary;
                if (dict != null)
                {
                    foreach (DictionaryEntry entry in dict)
                    {
                        Type key = entry.Key as Type;
                        if (key != typeof(GameItem)) continue;
                        IEnumerable inner = entry.Value as IEnumerable;
                        if (inner == null) continue;
                        foreach (object o in inner)
                        {
                            ModItemDirectory modDir = o as ModItemDirectory;
                            // 必须用 ReferenceEquals：换场景/F7 回档后在册的 ModItemDirectory 已被 Unity Destroy，
                            // Unity 重载的 != null 会误判为 null，但 DirectoryMaster 仍只认这一个实例。
                            if (!ReferenceEquals(modDir, null)) return modDir;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                DspLog.Error("FindRegisteredModItemDirectory read singletonInstance failed", e);
            }

            // 仅当 DirectoryMaster 尚未登记任何 ModItemDirectory 时，才尝试收编当前场景中的实例。
            ModItemDirectory live = UnityEngine.Object.FindObjectOfType<ModItemDirectory>();
            if (!ReferenceEquals(live, null) && DirectoryMaster.AddDirectory<GameItem>(live))
            {
                return live;
            }
            return null;
        }

        /// <summary>
        /// 将物品工厂写入真正在册的目录字典。
        /// 直接写入 factoryDictionary 避免已注册条目在重注册时触发无意义的 Remove+重复警告窗口。
        /// </summary>
        internal static bool RegisterItemFactory(ItemDirectory dir, string id, Func<GameItem> factory)
        {
            if (ReferenceEquals(dir, null) || string.IsNullOrEmpty(id) || factory == null) return false;
            if (dir.factoryDictionary == null) return false;
            dir.factoryDictionary[id] = factory;
            return true;
        }

        /// <summary>空安全查找本模组的 LoadedMod（容忍 ModLoader.Mods 为空或他模组 Manifest 为空）。</summary>
        internal static LoadedMod FindOwnMod()
        {
            List<LoadedMod> mods = ModLoader.Mods;
            if (mods == null) return null;
            for (int i = 0; i < mods.Count; i++)
            {
                LoadedMod m = mods[i];
                if (m != null && m.Manifest != null && string.Equals(m.Manifest.ID, DspCore.ModId, StringComparison.Ordinal))
                {
                    return m;
                }
            }
            return null;
        }

        /// <summary>
        /// 优先走原版 GameItem.SetSpriteAndShapeFromMod；仅当 ModLoader.Mods 存在空 Manifest 占位项
        /// （原版 Mods.Find(m => m.Manifest.ID.Equals(modId)) 会直接抛 NRE）时，回退至空安全本地装配。
        /// </summary>
        internal static void ApplyModSpriteSafe(GameItem item, string modId, string spriteKey)
        {
            if (item == null || string.IsNullOrEmpty(modId) || string.IsNullOrEmpty(spriteKey)) return;

            List<LoadedMod> mods = ModLoader.Mods;
            if (mods == null) return;

            bool hasNullManifest = false;
            LoadedMod matched = null;
            for (int i = 0; i < mods.Count; i++)
            {
                LoadedMod m = mods[i];
                if (m == null || m.Manifest == null || string.IsNullOrEmpty(m.Manifest.ID))
                {
                    hasNullManifest = true;
                    continue;
                }
                if (matched == null && m.Manifest.ID.Equals(modId, StringComparison.Ordinal))
                {
                    matched = m;
                }
            }

            if (matched == null || matched.Sprites == null) return;
            Sprite sp;
            if (!matched.Sprites.TryGetValue(spriteKey, out sp) || sp == null) return;

            if (!hasNullManifest)
            {
                item.SetSpriteAndShapeFromMod(modId, spriteKey);
                return;
            }

            Rect rect = sp.rect;
            int gridSize = UISettings.current != null && UISettings.current.gridSize > 0
                ? UISettings.current.gridSize
                : 16;
            int gw = (int)rect.width / gridSize;
            int gh = (int)rect.height / gridSize;
            if (gw <= 0 || gh <= 0) return;

            item.spriteAtlasPath = modId;
            item.spritePath = spriteKey;
            item.useSpriteFromMod = true;
            // 复用原版公开 API 置 spriteChanged = true，不引入私有字段反射
            item.Transform(null);

            byte[] cells = new byte[gw * gh];
            bool anySolid = false;
            Texture2D tex = sp.texture;
            if (tex != null)
            {
                for (int row = 0; row < gh; row++)
                {
                    for (int col = 0; col < gw; col++)
                    {
                        int x = (int)rect.xMin + col * gridSize + gridSize / 2;
                        int y = (int)rect.yMin + (gh - 1 - row) * gridSize + gridSize / 2;
                        if (tex.GetPixel(x, y).a > 0f)
                        {
                            cells[row * gw + col] = 1;
                            anySolid = true;
                        }
                    }
                }
            }
            if (!anySolid)
            {
                for (int i = 0; i < cells.Length; i++) cells[i] = 1;
            }
            item.SetShape(new GridShapeBuilder().SetData(cells, gw));
        }
    }
}
