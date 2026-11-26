using System;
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
    /// 尺寸规格直接照搬同类的美化模组「少女当铺 · 高清原画立绘包」(cute_portraits_hd, 208 张)。
    /// 它的 portrait-studio 元数据是唯一现成的正确答案：
    ///     图 1470x1070 / ppu 618~704 / pivotX ≈0.5 / pivotY ≈0.657
    ///     世界尺寸 ≈ 2.11 x 1.54
    ///   反推可知它的 ppu 是按**整图高度**算的（1070 / 1.54 ≈ 695），
    ///   锚点在图片高度的 65.7% 处。
    ///
    /// 所以这里也这么算，前提是图片必须先把透明边裁干净（人物占满整张图）。
    /// 跟着它走的好处：玩家装了美化包时，芙蕾雅和别的 NPC 一样大、一样高、站在同一条线上。
    /// （照原版低清图 femaleLower12 的 2.11 世界高来定，她会比美化包里所有人高 37%。）
    ///
    /// 诊断：启动时会扫一遍 alpha 包围盒并打进日志，
    /// 如果 content 不等于图片尺寸，说明透明边没裁干净，需要在离线阶段 trim。
    /// </summary>
    internal static class FreyaPortrait
    {
        // 参数本体在 FreyaCharacter.cs
        internal const string SpriteKey = FreyaCharacterDef.SpriteKey;
        private const string TextureKey = FreyaCharacterDef.TextureKey;

        /// <summary>世界高度 —— 与美化包的世界尺寸 2.11 x 1.54 一致。</summary>
        private const float TargetCharacterHeight = 1.54f;

        /// <summary>锚点落在图片高度的 65.7% 处 —— 美化包 208 张的 pivotY 均值。</summary>
        private const float PivotHeightRatio = 0.657f;

        /// <summary>锚点水平位置 —— 美化包 pivotX 均值 0.498，取 0.5。</summary>
        private const float PivotWidthRatio = 0.5f;

        private static bool _registered;

        /// <summary>热重载准备阶段：只作废标记，不重建（此时新实例还没起来）。</summary>
        internal static void Invalidate()
        {
            _registered = false;
        }

        /// <summary>热重载接管阶段：清掉标记并按最新贴图强制重建一次。</summary>
        internal static void ForceReload()
        {
            _registered = false;
            Register();
        }

        internal static void Register()
        {
            if (_registered) return;
            try
            {
                LoadedMod mod = ModLoader.Mods.Find(m => m.Manifest != null && m.Manifest.ID == FreyaModCore.ModId);
                if (mod == null)
                {
                    FreyaLog.Warn("portrait: own LoadedMod not found, skip");
                    return;
                }
                Texture2D tex;
                if (mod.Textures == null || !mod.Textures.TryGetValue(TextureKey, out tex) || tex == null)
                {
                    FreyaLog.Warn("portrait: texture '" + TextureKey + "' not loaded (expect Textures/" + TextureKey + ".png)");
                    return;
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
                    FreyaLog.Warn("portrait: Sprite.Create returned null");
                    return;
                }
                sprite.name = SpriteKey;

                if (SpriteDict.Instance == null || SpriteDict.Instance.spriteDictionary == null)
                {
                    FreyaLog.Warn("portrait: SpriteDict not ready, skip");
                    return;
                }
                SpriteDict.Instance.spriteDictionary[SpriteKey] = sprite;
                _registered = true;

                int bx, by, bw, bh;
                bool measured = TryMeasureContent(tex, out bx, out by, out bw, out bh);
                string content = measured ? string.Format("{0}x{1}@({2},{3})", bw, bh, bx, by) : "unreadable";
                bool trimmed = measured && bw == tex.width && bh == tex.height;

                FreyaLog.Info(string.Format(
                    "portrait registered: {0} ({1}x{2}, content={3}, trimmed={4}, ppu={5:0.##}, pivot=({6:0.###},{7:0.###}), world=({8:0.###}x{9:0.###}), targetHeight={10})",
                    SpriteKey, tex.width, tex.height, content, trimmed,
                    ppu, pivot.x, pivot.y,
                    sprite.bounds.size.x, sprite.bounds.size.y,
                    TargetCharacterHeight));
            }
            catch (Exception e)
            {
                FreyaLog.Error("portrait registration failed", e);
            }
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
