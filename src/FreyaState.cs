using System;
using System.Collections.Generic;

namespace DeepSpacePawn
{
    /// <summary>
    /// 多角色持久状态存取（默认键 __freya_state__，新角色可传独立 stateKey 隔离存取）。
    /// 存储位置：PlayerStore.itemDisplayNameCache（ES3 原生字典，不改存档结构）。
    /// 格式：竖线分隔：纯标记 `met_story` + 键值 `story_step=3`。
    /// </summary>
    internal static class DspState
    {
        internal const string DefaultKey = "__freya_state__";
        internal const string FlagMetStory = "met_story";

        // ---- 兼容既有调用（默认 __freya_state__）----
        internal static string Read() => Read(DefaultKey);
        internal static bool Has(string flag) => Has(DefaultKey, flag);
        internal static void Set(string flag) => Set(DefaultKey, flag);
        internal static void Clear(string flag) => Clear(DefaultKey, flag);
        internal static void SetValue(string key, int value) => SetValue(DefaultKey, key, value);
        internal static int GetValue(string key, int fallback) => GetValue(DefaultKey, key, fallback);

        // ---- 多角色按 stateKey 隔离存取 ----
        internal static string Read(string stateKey)
        {
            if (string.IsNullOrEmpty(stateKey)) return "";
            PlayerStore store = DspHost.Store;
            if (store != null && store.itemDisplayNameCache != null &&
                store.itemDisplayNameCache.TryGetValue(stateKey, out string value))
            {
                return value ?? "";
            }
            return "";
        }

        internal static bool Has(string stateKey, string flag) => HasInRaw(Read(stateKey), flag);

        internal static void Set(string stateKey, string flag)
        {
            if (string.IsNullOrEmpty(stateKey) || string.IsNullOrEmpty(flag)) return;
            try
            {
                string next = SetInRaw(Read(stateKey), flag);
                Write(stateKey, next);
            }
            catch (Exception e) { DspLog.Error("state write failed (" + stateKey + ")", e); }
        }

        internal static void Clear(string stateKey, string flag)
        {
            if (string.IsNullOrEmpty(stateKey) || string.IsNullOrEmpty(flag)) return;
            try
            {
                string cur = Read(stateKey);
                string next = ClearInRaw(cur, flag);
                if (next != cur)
                {
                    Write(stateKey, next);
                    DspLog.Info("state cleared flag: " + stateKey + "/" + flag);
                }
            }
            catch (Exception e) { DspLog.Error("state clear failed (" + stateKey + ")", e); }
        }

        internal static void SetValue(string stateKey, string key, int value)
        {
            if (string.IsNullOrEmpty(stateKey) || string.IsNullOrEmpty(key)) return;
            try
            {
                Write(stateKey, SetValueInRaw(Read(stateKey), key, value));
            }
            catch (Exception e) { DspLog.Error("state SetValue failed (" + stateKey + "/" + key + ")", e); }
        }

        internal static int GetValue(string stateKey, string key, int fallback) =>
            GetValueInRaw(Read(stateKey), key, fallback);

        private static void Write(string stateKey, string value)
        {
            PlayerStore store = DspHost.Store;
            if (store == null || store.itemDisplayNameCache == null) return;
            store.itemDisplayNameCache[stateKey] = value ?? "";
        }

        // ---- 纯字符串编解码（零宿主依赖，供离线单测直测）----
        internal static bool HasInRaw(string raw, string flag)
        {
            if (string.IsNullOrEmpty(raw) || string.IsNullOrEmpty(flag)) return false;
            foreach (string part in raw.Split('|'))
                if (part == flag) return true;
            return false;
        }

        internal static string SetInRaw(string raw, string flag)
        {
            if (string.IsNullOrEmpty(flag) || HasInRaw(raw, flag)) return raw ?? "";
            return string.IsNullOrEmpty(raw) ? flag : raw + "|" + flag;
        }

        internal static string ClearInRaw(string raw, string flag)
        {
            if (string.IsNullOrEmpty(raw) || string.IsNullOrEmpty(flag) || !HasInRaw(raw, flag)) return raw ?? "";
            List<string> keep = new List<string>();
            foreach (string part in raw.Split('|'))
                if (!string.IsNullOrEmpty(part) && part != flag) keep.Add(part);
            return string.Join("|", keep.ToArray());
        }

        internal static string SetValueInRaw(string raw, string key, int value)
        {
            if (string.IsNullOrEmpty(key)) return raw ?? "";
            string prefix = key + "=";
            List<string> keep = new List<string>();
            if (!string.IsNullOrEmpty(raw))
            {
                foreach (string part in raw.Split('|'))
                {
                    if (string.IsNullOrEmpty(part)) continue;
                    if (part.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    keep.Add(part);
                }
            }
            keep.Add(prefix + value);
            return string.Join("|", keep.ToArray());
        }

        internal static int GetValueInRaw(string raw, string key, int fallback)
        {
            if (string.IsNullOrEmpty(raw) || string.IsNullOrEmpty(key)) return fallback;
            foreach (string part in raw.Split('|'))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0 || eq != key.Length) continue;
                if (string.CompareOrdinal(part, 0, key, 0, eq) != 0) continue;
                int v;
                if (int.TryParse(part.Substring(eq + 1), out v)) return v;
            }
            return fallback;
        }
    }
}
