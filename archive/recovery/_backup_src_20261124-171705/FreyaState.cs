using System;
using System.Collections.Generic;

namespace FreyaCornell
{
    /// <summary>
    /// 芙蕾雅的持久状态。
    ///
    /// 存储位置：PlayerStore.itemDisplayNameCache —— 原版 public Dictionary&lt;string,string&gt;，
    /// 会被 ES3 一起写进存档。不用新增存档字段，不碰存档结构，
    /// 卸载模组后残留的只是一条用不到的键。
    ///
    /// 格式：竖线分隔。
    ///   · 纯标记     met_story
    ///   · 带值       story_step=3   stepday=12
    /// Has() 只匹配纯标记，GetValue() 只读 k=v，互不干扰。
    /// </summary>
    internal static class FreyaState
    {
        private const string Key = "__freya_state__";

        internal const string FlagMetStory = "met_story";

        /// <summary>
        /// 每次都从 itemDisplayNameCache 现读，不做进程内缓存。
        ///
        /// 曾经用缓存，结果被外部写入打穿：开发探针直接改字典时，模组还在用旧值，
        /// 于是"我明明把 step 设成 1 了，它却按 step=3 继续往前走"。缓存省下的是一次
        /// 字典查找，代价却是一整类难查的时序 bug，不值得。
        /// </summary>
        internal static string Read()
        {
            try
            {
                PlayerStore store = PlayerStore.Instance;
                if (store != null && store.itemDisplayNameCache != null &&
                    store.itemDisplayNameCache.TryGetValue(Key, out string value))
                {
                    return value ?? "";
                }
            }
            catch (Exception e)
            {
                FreyaLog.Error("state read failed", e);
            }
            return "";
        }

        internal static bool Has(string flag)
        {
            string s = Read();
            if (string.IsNullOrEmpty(s) || string.IsNullOrEmpty(flag)) return false;
            foreach (string part in s.Split('|'))
                if (part == flag) return true;
            return false;
        }

        internal static void Set(string flag)
        {
            if (string.IsNullOrEmpty(flag)) return;
            try
            {
                if (Has(flag)) return;
                string s = Read();
                string next = string.IsNullOrEmpty(s) ? flag : s + "|" + flag;
                Write(next);
            }
            catch (Exception e)
            {
                FreyaLog.Error("state write failed", e);
            }
        }

        /// <summary>清掉一个标记（例如外勤派送订单已签收）。</summary>
        internal static void Clear(string flag)
        {
            if (string.IsNullOrEmpty(flag)) return;
            try
            {
                string s = Read();
                bool had = false;
                foreach (string part in s.Split('|'))
                    if (!string.IsNullOrEmpty(part) && part == flag) { had = true; break; }
                if (!had) return;

                List<string> keep = new List<string>();
                foreach (string part in s.Split('|'))
                    if (!string.IsNullOrEmpty(part) && part != flag) keep.Add(part);
                Write(string.Join("|", keep.ToArray()));
                FreyaLog.Info("state cleared flag: " + flag);
            }
            catch (Exception e) { FreyaLog.Error("state clear failed", e); }
        }

        // ------------------------------------------------------------ 带值条目

        /// <summary>写一个 k=v 数值；同名旧值会被替换掉。</summary>
        internal static void SetValue(string key, int value)
        {
            if (string.IsNullOrEmpty(key)) return;
            try
            {
                string s = Read();
                string prefix = key + "=";
                List<string> keep = new List<string>();
                foreach (string part in s.Split('|'))
                {
                    if (string.IsNullOrEmpty(part)) continue;
                    if (part.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    keep.Add(part);
                }
                keep.Add(prefix + value);
                Write(string.Join("|", keep.ToArray()));
            }
            catch (Exception e) { FreyaLog.Error("state SetValue failed (" + key + ")", e); }
        }

        internal static int GetValue(string key, int fallback)
        {
            if (string.IsNullOrEmpty(key)) return fallback;
            string s = Read();
            if (string.IsNullOrEmpty(s)) return fallback;
            foreach (string part in s.Split('|'))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                if (string.CompareOrdinal(part, 0, key, 0, eq) != 0 || eq != key.Length) continue;
                int v;
                if (int.TryParse(part.Substring(eq + 1), out v)) return v;
            }
            return fallback;
        }

        private static void Write(string next)
        {
            PlayerStore store = PlayerStore.Instance;
            if (store == null || store.itemDisplayNameCache == null)
            {
                FreyaLog.Warn("state write skipped: PlayerStore not ready");
                return;
            }
            store.itemDisplayNameCache[Key] = next;
            FreyaLog.Info("state = " + (string.IsNullOrEmpty(next) ? "(empty)" : next));
        }
    }
}
