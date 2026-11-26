using System;
using System.Collections.Generic;
using UnityEngine;

namespace FreyaCornell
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
    internal static class FreyaPortrait
    {
        // 参数本体在 FreyaCharacter.cs
        internal const string SpriteKey = FreyaCharacterDef.SpriteKey;
        private const string TextureKey = FreyaCharacterDef.TextureKey;

        /// <summary>世界高度 —— 与美化包的世界尺寸 2.11 x 1.54 一致。</summary>
        internal const float TargetCharacterHeight = 1.54f;

        /// <summary>锚点落在图片高度的 65.7% 处 —— 美化包 208 张的 pivotY 均值。</summary>
        private const float PivotHeightRatio = 0.657f;

        /// <summary>锚点水平位置 —— 美化包 pivotX 均值 0.498，取 0.5。</summary>
        private const float PivotWidthRatio = 0.5f;

        /// <summary>已注册的 sprite key（多角色 / 差分表情时每张图各一条）。</summary>
        private static readonly HashSet<string> _registeredKeys = new HashSet<string>();

        /// <summary>热重载准备阶段：只作废标记，不重建（此时新实例还没起来）。</summary>
        internal static void Invalidate()
        {
            _registeredKeys.Clear();
        }

        /// <summary>热重载接管阶段：清掉标记并按最新贴图强制重建一次。</summary>
        internal static void ForceReload()
        {
            _registeredKeys.Clear();
            Register();
        }

        /// <summary>注册芙蕾雅本人的立绘（保留原语义）。</summary>
        internal static void Register()
        {
            RegisterSprite(TextureKey, SpriteKey);
        }

        /// <summary>
        /// 通用立绘注册：把 Textures/&lt;textureKey&gt;.png 变成 SpriteDict[&lt;spriteKey&gt;]。
        /// 返回是否注册成功（贴图缺失时返回 false，调用方自行决定要不要退回原版立绘）。
        ///
        /// 幂等判断必须以 **SpriteDict 里实际有没有** 为准，不能只看自己的去重集合：
        /// 游戏在「结束一天 / 载入存档」时会重建 SpriteDict，我们塞进去的 key 会消失；
        /// 若只信自己的集合就会认为"已注册"，从此不再补 —— 表现就是立绘突然变回原版路人。
        /// </summary>
        internal static bool RegisterSprite(string textureKey, string spriteKey)
        {
            if (string.IsNullOrEmpty(textureKey) || string.IsNullOrEmpty(spriteKey)) return false;
            // 已在 SpriteDict 里 → 无需重复创建
            if (Has(spriteKey))
            {
                _registeredKeys.Add(spriteKey);
                return true;
            }
            try
            {
                LoadedMod mod = ModLoader.Mods.Find(m => m.Manifest != null && m.Manifest.ID == FreyaModCore.ModId);
                if (mod == null)
                {
                    FreyaLog.Warn("portrait: own LoadedMod not found, skip " + spriteKey);
                    return false;
                }
                Texture2D tex;
                if (mod.Textures == null || !mod.Textures.TryGetValue(textureKey, out tex) || tex == null)
                {
                    FreyaLog.Warn("portrait: texture '" + textureKey + "' not loaded (expect Textures/" + textureKey + ".png)");
                    return false;
                }

                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.Apply(false, false);

                // ppu 按整图高度算（与美化包一致）：世界高恒等于 TargetCharacterHeight
                float ppu = tex.height / TargetCharacterHeight;
                Vector2 pivot = new Vector2(PivotWidthRatio, PivotHeightRatio);

                Sprite sprite = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    pivot,
                    ppu);

                if (sprite == null)
                {
                    FreyaLog.Warn("portrait: Sprite.Create returned null for " + spriteKey);
                    return false;
                }
                sprite.name = spriteKey;

                if (SpriteDict.Instance == null || SpriteDict.Instance.spriteDictionary == null)
                {
                    FreyaLog.Warn("portrait: SpriteDict not ready, skip " + spriteKey);
                    return false;
                }
                SpriteDict.Instance.spriteDictionary[spriteKey] = sprite;
                _registeredKeys.Add(spriteKey);

                int bx, by, bw, bh;
                bool measured = TryMeasureContent(tex, out bx, out by, out bw, out bh);
                string content = measured ? string.Format("{0}x{1}@({2},{3})", bw, bh, bx, by) : "unreadable";
                bool trimmed = measured && bw == tex.width && bh == tex.height;

                FreyaLog.Info(string.Format(
                    "portrait registered: {0} ({1}x{2}, content={3}, trimmed={4}, ppu={5:0.##}, pivot=({6:0.###},{7:0.###}), world=({8:0.###}x{9:0.###}), targetHeight={10})",
                    spriteKey, tex.width, tex.height, content, trimmed,
                    ppu, pivot.x, pivot.y,
                    sprite.bounds.size.x, sprite.bounds.size.y,
                    TargetCharacterHeight));
                return true;
            }
            catch (Exception e)
            {
                FreyaLog.Error("portrait registration failed: " + spriteKey, e);
                return false;
            }
        }

        /// <summary>某个 sprite key 是否已经注册好。</summary>
        internal static bool Has(string spriteKey)
        {
            try
            {
                return !string.IsNullOrEmpty(spriteKey) && SpriteDict.Instance != null &&
                       SpriteDict.Instance.spriteDictionary != null &&
                       SpriteDict.Instance.spriteDictionary.ContainsKey(spriteKey) &&
                       SpriteDict.Instance.spriteDictionary[spriteKey] != null;
            }
            catch { return false; }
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
                FreyaLog.Warn("portrait: GetPixels32 failed (" + e.Message + ")");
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
}
