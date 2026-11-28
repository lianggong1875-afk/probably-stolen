using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DeepSpacePawn
{
    /// <summary>
    /// 把模组自带的立绘注册进游戏的 SpriteDict，供 StoreClient 使用。
    ///
    /// 为什么走这条路：
    ///   ModLoader.LoadTextures 会把 Textures/*.png 读成 Texture2D 放进 LoadedMod.Textures，
    ///   而 Textures/Items/*.png 会被强制 FilterMode.Point（像素化硬边），高清立绘不适合。
    ///   所以图放在 Textures/ 根目录，这里自己 Sprite.Create，可以控制过滤模式与 PPU。
    ///
    /// 尺寸规格直接照搬同类的美化模组「少女当铺 · 高清原画立绘包」(cute_portraits_hd, 208 张)：
    ///     图 1470x1070 / ppu 618~704 / pivotX ≈0.5 / pivotY ≈0.657 / 世界尺寸 ≈ 2.11 x 1.54
    ///   它的 ppu 是按**整图高度**算的（1070 / 1.54 ≈ 695），锚点在图片高度的 65.7% 处。
    ///
    /// **这套对齐规范是所有角色共享的**，不要按角色改：
    ///   跟着美化包走，玩家装了美化包时，我们加的所有角色才会和别的 NPC 一样大、一样高、站同一条线。
    ///
    /// 多角色 / 差分表情：用 RegisterSprite(textureKey, spriteKey) 逐张注册，
    /// 每张图各自按"高度映射到 1.54"算 ppu，所以不同尺寸的差分图切换时世界高度一致、不会跳。
    ///
    /// 诊断：注册时会扫一遍 alpha 包围盒并打进日志，
    /// 如果 content 不等于图片尺寸，说明透明边没裁干净，需要在离线阶段 trim。
    /// </summary>
    internal static class DspPortrait
    {
        // 参数本体在 FreyaCharacter.cs
        internal const string SpriteKey = FreyaDef.SpriteKey;
        private const string TextureKey = FreyaDef.TextureKey;

        /// <summary>世界高度 —— 与美化包的世界尺寸 2.11 x 1.54 一致。</summary>
        internal const float TargetCharacterHeight = 1.54f;

        /// <summary>锚点落在图片高度的 65.7% 处 —— 美化包 208 张的 pivotY 均值。</summary>
        private const float PivotHeightRatio = 0.657f;

        /// <summary>锚点水平位置 —— 美化包 pivotX 均值 0.498，取 0.5。</summary>
        private const float PivotWidthRatio = 0.5f;

        /// <summary>已注册的 sprite key（多角色 / 差分表情时每张图各一条）。</summary>
        private static readonly HashSet<string> _registeredKeys = new HashSet<string>();
        private static readonly Dictionary<string, Sprite> _spriteCache = new Dictionary<string, Sprite>(StringComparer.Ordinal);

        /// <summary>由 spriteKey 反查 Textures 下的贴图名（查 DspCharacters 单一事实源）。</summary>
        internal static string TextureKeyFor(string spriteKey)
        {
            return DspCharacters.TextureKeyFor(spriteKey);
        }

        /// <summary>热重载/停用准备阶段：作废标记并释放缓存的 Sprite 对象。</summary>
        internal static void Invalidate()
        {
            _registeredKeys.Clear();
            foreach (KeyValuePair<string, Sprite> kv in _spriteCache)
            {
                if (kv.Value != null) UnityEngine.Object.Destroy(kv.Value);
            }
            _spriteCache.Clear();
        }

        /// <summary>热重载接管阶段：销毁旧 Sprite 并强制重建全部角色立绘。</summary>
        internal static void ForceReload()
        {
            Invalidate();
            RegisterSprite(TextureKey, SpriteKey, force: true);
            DspExpressions.RegisterSprites();
        }

        /// <summary>注册芙蕾雅本人的立绘（保留原语义）。</summary>
        internal static void Register()
        {
            RegisterSprite(TextureKey, SpriteKey, force: false);
        }

        internal static bool RegisterSprite(string textureKey, string spriteKey)
        {
            return RegisterSprite(textureKey, spriteKey, force: false);
        }

        internal static bool RegisterSprite(string textureKey, string spriteKey, bool force)
        {
            if (string.IsNullOrEmpty(textureKey) || string.IsNullOrEmpty(spriteKey)) return false;
            if (!force && Has(spriteKey))
            {
                _registeredKeys.Add(spriteKey);
                return true;
            }
            try
            {
                if (SpriteDict.Instance == null || SpriteDict.Instance.spriteDictionary == null)
                {
                    DspLog.Warn("portrait: SpriteDict not ready, skip " + spriteKey);
                    return false;
                }

                // O(1) 零分配自愈：SpriteDict 跨天/读档重建时直接复用缓存 Sprite，不再每天重跑 Sprite.Create + GetPixels32
                Sprite cached;
                if (!force && _spriteCache.TryGetValue(spriteKey, out cached) && cached != null && cached.texture != null)
                {
                    SpriteDict.Instance.spriteDictionary[spriteKey] = cached;
                    _registeredKeys.Add(spriteKey);
                    return true;
                }

                LoadedMod mod = ModLoader.Mods.Find(m => m.Manifest != null && m.Manifest.ID == DspCore.ModId);
                if (mod == null)
                {
                    DspLog.Warn("portrait: own LoadedMod not found, skip " + spriteKey);
                    return false;
                }
                Texture2D tex;
                if (mod.Textures == null || !mod.Textures.TryGetValue(textureKey, out tex) || tex == null)
                {
                    DspLog.Warn("portrait: texture '" + textureKey + "' not loaded (expect Textures/" + textureKey + ".png)");
                    return false;
                }

                tex = EnsureCrispPortraitTexture(mod, textureKey, tex);
                if (tex == null) return false;

                float ppu = tex.height / TargetCharacterHeight;
                Vector2 pivot = new Vector2(PivotWidthRatio, PivotHeightRatio);

                Sprite sprite = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    pivot,
                    ppu);

                if (sprite == null)
                {
                    DspLog.Warn("portrait: Sprite.Create returned null for " + spriteKey);
                    return false;
                }
                sprite.name = spriteKey;

                Sprite oldCached;
                if (_spriteCache.TryGetValue(spriteKey, out oldCached) && oldCached != null && !ReferenceEquals(oldCached, sprite))
                    UnityEngine.Object.Destroy(oldCached);
                _spriteCache[spriteKey] = sprite;

                SpriteDict.Instance.spriteDictionary[spriteKey] = sprite;
                _registeredKeys.Add(spriteKey);

                int bx, by, bw, bh;
                bool measured = TryMeasureContent(tex, out bx, out by, out bw, out bh);
                string content = measured ? string.Format("{0}x{1}@({2},{3})", bw, bh, bx, by) : "unreadable";
                bool trimmed = measured && bw == tex.width && bh == tex.height;

                DspLog.Info(string.Format(
                    "portrait registered: {0} ({1}x{2}, mip={3}, filter={4}, content={5}, trimmed={6}, ppu={7:0.##}, pivot=({8:0.###},{9:0.###}), world=({10:0.###}x{11:0.###}), targetHeight={12})",
                    spriteKey, tex.width, tex.height, tex.mipmapCount, tex.filterMode, content, trimmed,
                    ppu, pivot.x, pivot.y,
                    sprite.bounds.size.x, sprite.bounds.size.y,
                    TargetCharacterHeight));
                return true;
            }
            catch (Exception e)
            {
                DspLog.Error("portrait registration failed: " + spriteKey, e);
                return false;
            }
        }

        /// <summary>从 mip 0 纯内存重建无 Mipmap + Point + Clamp 贴图（零文件权限）。</summary>
        private static Texture2D EnsureCrispPortraitTexture(LoadedMod mod, string textureKey, Texture2D source)
        {
            if (source == null) return null;
            if (source.mipmapCount <= 1
                && source.filterMode == FilterMode.Point
                && source.wrapMode == TextureWrapMode.Clamp)
            {
                return source;
            }
            try
            {
                int w = source.width, h = source.height;
                if (w > 0 && h > 0)
                {
                    Color32[] pixels = source.GetPixels32(0);
                    if (pixels != null && pixels.Length == w * h)
                    {
                        Texture2D crisp = new Texture2D(w, h, TextureFormat.RGBA32, false);
                        crisp.name = source.name;
                        crisp.SetPixels32(pixels);
                        crisp.filterMode = FilterMode.Point;
                        crisp.wrapMode = TextureWrapMode.Clamp;
                        crisp.Apply(false, false);
                        if (mod != null && mod.Textures != null) mod.Textures[textureKey] = crisp;
                        int oldMip = source.mipmapCount;
                        if (!ReferenceEquals(source, crisp)) UnityEngine.Object.Destroy(source);
                        DspLog.Info("portrait rebuilt from mip0: " + textureKey + " (" + w + "x" + h + ", old mip=" + oldMip + ")");
                        return crisp;
                    }
                }
            }
            catch (Exception e)
            {
                DspLog.Warn("portrait rebuild from mip0 failed (" + textureKey + "): " + e.Message);
            }
            source.filterMode = FilterMode.Point;
            source.wrapMode = TextureWrapMode.Clamp;
            source.Apply(false, false);
            return source;
        }

        /// <summary>某个 sprite key 是否已经注册好。</summary>
        internal static bool Has(string spriteKey)
        {
            return !string.IsNullOrEmpty(spriteKey)
                && SpriteDict.Instance != null
                && SpriteDict.Instance.spriteDictionary != null
                && SpriteDict.Instance.spriteDictionary.TryGetValue(spriteKey, out Sprite sp)
                && sp != null;
        }

        /// <summary>
        /// 扫 alpha 求人物包围盒，**只用于诊断**（确认透明边已裁干净）。
        /// GetPixels32 的原点在左下角，与 Sprite 的 pivot 坐标系一致。
        /// </summary>
        private static bool TryMeasureContent(Texture2D tex, out int bx, out int by, out int bw, out int bh)
        {
            bx = 0; by = 0; bw = tex.width; bh = tex.height;
            Color32[] px;
            try { px = tex.GetPixels32(); }
            catch (Exception e)
            {
                DspLog.Warn("portrait: GetPixels32 failed (" + e.Message + ")");
                return false;
            }
            if (px == null || px.Length < tex.width * tex.height) return false;

            int w = tex.width, h = tex.height;
            int minX = w, maxX = -1, minY = h, maxY = -1;
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    if (px[row + x].a <= 8) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
            if (maxX < minX || maxY < minY) return false;

            bx = minX;
            by = minY;
            bw = maxX - minX + 1;
            bh = maxY - minY + 1;
            return true;
        }
    }

    /// <summary>
    /// 立绘取图兜底 + 让立绘管理器认出本模组。
    ///
    /// 原版 SpriteDict.GetSprite 在 key 不存在时会**回退到随机拾荒者立绘**并打警告
    /// —— 这正是"角色忽然变成路人脸"的根源（游戏在结束一天 / 载入存档时会重建 SpriteDict，
    /// 我们运行时塞进去的 key 会丢）。
    ///
    /// 所以这里用 Prefix 接管我们自己那几个 key：
    ///   · key 还在 → 走原方法；
    ///   · key 丢了 → 现场补注册再返回，绝不回退成路人。
    ///
    /// 附带作用：Portrait Studio（立绘引擎）是靠"哪个模组 patch 了 SpriteDict.GetSprite"
    /// 来发现"动态提供立绘的来源"的，有了这个 patch，本模组会出现在它的来源列表里。
    /// </summary>
    [HarmonyPriority(Priority.Normal)]
    [HarmonyAfter("mod.deepspace_arcade", "Lune.ProbablyExtendFramework")]
    [HarmonyPatch(typeof(SpriteDict), "GetSprite", new Type[] { typeof(string) })]
    internal static class DspSpriteDictGetSpritePatch
    {
        private static bool Prefix(string key, ref Sprite __result)
        {
            try
            {
                if (!IsOurPortraitKey(key)) return true;

                SpriteDict dict = SpriteDict.Instance;
                if (dict == null || dict.spriteDictionary == null) return true;

                Sprite s;
                if (dict.spriteDictionary.TryGetValue(key, out s) && s != null) return true;   // 正常路径

                // 被重建掉了：用映射表取真实 textureKey（芙蕾雅 spriteKey != textureKey），避免原版回退成路人
                DspPortrait.RegisterSprite(DspPortrait.TextureKeyFor(key), key);
                if (dict.spriteDictionary.TryGetValue(key, out s) && s != null)
                {
                    __result = s;
                    DspLog.Info("portrait self-heal on GetSprite: " + key);
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                DspLog.Error("SpriteDict.GetSprite prefix failed", e);
                return true;
            }
        }

        /// <summary>本模组注册的全部立绘 key（由 DspCharacters 单一事实源自动驱动，加新角色无需手改此处）。</summary>
        private static bool IsOurPortraitKey(string key)
        {
            return DspCharacters.IsPortraitKey(key);
        }

        /// <summary>
        /// 兜底：Harmony 里 `Prefix return false` 只跳过原版方法体，**Postfix 照样执行**。
        ///
        /// 工坊的 Probably Extend Framework（`Lune.ProbablyExtendFramework`，裸 id）在同一个
        /// `SpriteDict.GetSprite` 上有一个 Postfix：只要它的来源仲裁结果是 Original，就会把
        /// `__result` 覆写成原版图 —— 那样我们刚自愈出来的立绘会被它抹掉。
        ///
        /// 所以这里再加一道 Priority.Low 的 Postfix 作最终确认：只要 key 是我们的，
        /// 最终返回值就必须是我们注册的那张图，不管中间被谁改过。
        /// </summary>
        [HarmonyPriority(Priority.Low)]
        private static void Postfix(string key, ref Sprite __result)
        {
            try
            {
                if (!IsOurPortraitKey(key)) return;
                SpriteDict dict = SpriteDict.Instance;
                if (dict == null || dict.spriteDictionary == null) return;

                Sprite ours;
                if (!dict.spriteDictionary.TryGetValue(key, out ours) || ours == null)
                {
                    DspPortrait.RegisterSprite(DspPortrait.TextureKeyFor(key), key);
                    if (!dict.spriteDictionary.TryGetValue(key, out ours) || ours == null) return;
                }
                if (!ReferenceEquals(__result, ours))
                {
                    __result = ours;
                    DspLog.Info("portrait re-asserted after external override: " + key);
                }
            }
            catch (Exception e) { DspLog.Error("SpriteDict.GetSprite postfix failed", e); }
        }
    }

    /// <summary>
    /// P2-1：本模组物品图标自愈上移至 GameItemElement.ResolveSpriteByName Prefix（只认 freya_cornell）。
    /// 避开原版 ModLoader.Mods.Find 未判 Manifest==null 的 NRE，并在读档丢失 useSpriteFromMod 时自愈。
    /// 立绘不走 ResolveSpriteByName，仍保留在上方 SpriteDict.GetSprite。
    /// </summary>
    [HarmonyPriority(Priority.High)]
    [HarmonyAfter("mod.deepspace_arcade")]
    [HarmonyPatch(typeof(GameItemElement), "ResolveSpriteByName", new Type[] { typeof(string) })]
    internal static class DspResolveSpritePatch
    {
        private static bool Prefix(GameItemElement __instance, string name, ref Sprite __result)
        {
            try
            {
                if (__instance == null || string.IsNullOrEmpty(name)) return true;
                if (__instance.spriteAtlasPath != DspCore.ModId) return true;

                if (!__instance.useSpriteFromMod)
                    __instance.useSpriteFromMod = true;

                if (ModLoader.Mods == null) return true;
                for (int i = 0; i < ModLoader.Mods.Count; i++)
                {
                    LoadedMod m = ModLoader.Mods[i];
                    if (m == null || m.Manifest == null || m.Manifest.ID != DspCore.ModId) continue;
                    if (!string.IsNullOrEmpty(m.LoadError) || m.Sprites == null) continue;
                    Sprite sp;
                    if (m.Sprites.TryGetValue(name, out sp) && sp != null)
                    {
                        __result = sp;
                        return false;
                    }
                }
                return true;
            }
            catch (Exception e)
            {
                DspLog.Error("ResolveSpriteByName prefix failed (" + name + ")", e);
                return true;
            }
        }
    }
}
