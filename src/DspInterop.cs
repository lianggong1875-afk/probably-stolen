using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeepSpacePawn
{
    /// <summary>
    /// 跨模组零能力生态接口（基于原版 ModHelper.Expose / ModHelper.OnMessage）：
    /// 允许第三方美化包/联动模组在不引用 DeepSpacePawn.dll、不与 SpriteDict.GetSprite 抢补丁的前提下：
    ///   · 查询已注册角色 ID、客户端归属、立绘键清单；
    ///   · 通过 portrait.override.v1 消息安全覆盖指定角色的立绘 Sprite。
    /// </summary>
    internal static class DspInterop
    {
        internal const string ApiKey = "api.v1";
        internal const string ChannelPortraitOverride = "freya_cornell.portrait.override.v1";

        private static bool _registered;

        internal static void Register()
        {
            if (_registered) return;
            try
            {
                Dictionary<string, object> api = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["version"] = "0.7.6",
                    ["get_character_ids"] = (Func<string[]>)(() => DspCharacters.AllIds),
                    ["is_our_client"] = (Func<string, bool>)DspCharacters.IsOurs,
                    ["get_portrait_keys"] = (Func<string[]>)(() =>
                    {
                        Dictionary<string, string> all = DspCharacters.AllPortraitMappings();
                        string[] keys = new string[all.Count];
                        all.Keys.CopyTo(keys, 0);
                        return keys;
                    }),
                    ["register_portrait_override"] = (Action<string, Sprite>)ApplyPortraitOverride,
                };

                ModHelper.Expose(DspCore.ModId, ApiKey, api);
                ModHelper.OnMessage(DspCore.ModId, ChannelPortraitOverride, OnPortraitOverrideMessage);
                _registered = true;
                DspLog.Info("interop registered: " + DspCore.ModId + "/" + ApiKey);
            }
            catch (Exception e) { DspLog.Error("DspInterop.Register failed", e); }
        }

        internal static void Unregister()
        {
            _registered = false;
        }

        private static void OnPortraitOverrideMessage(string senderModId, object payload)
        {
            try
            {
                IDictionary<string, object> map = payload as IDictionary<string, object>;
                if (map == null) return;
                object keyObj, spriteObj;
                if (!map.TryGetValue("sprite_key", out keyObj) || !map.TryGetValue("sprite", out spriteObj)) return;
                string key = keyObj as string;
                Sprite sp = spriteObj as Sprite;
                if (string.IsNullOrEmpty(key) || sp == null) return;
                ApplyPortraitOverride(key, sp);
                DspLog.Info("interop portrait override applied by " + (senderModId ?? "?") + ": " + key);
            }
            catch (Exception e) { DspLog.Error("interop portrait override failed", e); }
        }

        internal static void ApplyPortraitOverride(string spriteKey, Sprite sprite)
        {
            if (string.IsNullOrEmpty(spriteKey) || sprite == null) return;
            if (!DspCharacters.IsPortraitKey(spriteKey)) return;
            if (SpriteDict.Instance != null && SpriteDict.Instance.spriteDictionary != null)
                SpriteDict.Instance.spriteDictionary[spriteKey] = sprite;
        }
    }
}
