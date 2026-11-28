# -*- coding: utf-8 -*-
"""
生成通缉令第二页所需两张贴图：
  1. Textures/wanted_page_blank.png (666x930): 干净的第二页纸张底图（保留原版纸边/折痕/顶夹/底角）
  2. Textures/wanted_card_star.png  (192x216): 斯塔（「间谍」）通缉犯拍立得风格灰阶像框

用法：
  python gen_star_wanted_art.py           # 仅输出预览到 缓存文件夹/face-inspect/
  python gen_star_wanted_art.py --write   # 写入 Textures/
"""
import argparse
import os
import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
TEX_DIR = os.path.join(ROOT, "Textures")
CACHE_DIR = os.path.abspath(os.path.join(ROOT, "..", "缓存文件夹", "face-inspect"))

# 原版通缉令纸张与人物暖灰青调色板（取自原版 _WantedPanel 实测像素）
PAPER_BG = np.array([196, 196, 176], dtype=np.uint8)
TEAL_BG = np.array([136, 148, 138], dtype=np.uint8)

# 按亮度从暗到亮排列的原版人像专用暖灰调色板（9档，去掉纯纸色和灰绿背景色）
PORTRAIT_PALETTE = np.array([
    [48, 48, 28],
    [58, 58, 38],
    [63, 63, 43],
    [73, 73, 53],
    [83, 83, 63],
    [94, 94, 74],
    [109, 109, 89],
    [128, 128, 108],
    [150, 150, 130],
    [166, 166, 146],
    [179, 179, 159],
    [194, 194, 174],
], dtype=np.float32)


def make_blank_page(wp_bg_arr):
    """擦除原版 9 个框及人物，保留纸张边缘、折痕与顶夹。"""
    out = wp_bg_arr.copy()
    # 9个框整体位于 x=46..628, y=132..800，全部填回纸张底色 (196,196,176,255)
    out[130:804, 45:630, :3] = PAPER_BG
    out[130:804, 45:630, 3] = 255
    return out


def make_card_template(wp_bg_arr):
    """从原版第 0 格 (x=48..239, y=134..349, 192x216) 提取 1:1 框体模板 + 上层悬赏小框掩码。"""
    raw = wp_bg_arr[134:350, 48:240].copy()  # shape (216, 192, 4)
    # 悬赏框在原图 y=136..181, x=150..239 -> 相对坐标 y=2..47, x=102..191
    # 精确识别右上角悬赏框区域（左边界从 x=106 起，里面是(196,196,176)，边框是(55,53,65)）
    bounty_patch = raw[4:48, 106:192].copy()
    # 先把人像内部 (y=14..180, x=14..164) 全部填回灰绿底色，得到纯净空框
    template = raw.copy()
    template[14:180, 14:164, :3] = TEAL_BG
    template[14:180, 14:164, 3] = 255
    # 恢复盖在人像右上角前方的悬赏框
    template[4:48, 106:192] = bounty_patch
    # 把卡片外框右边 (x>=178, y>=48 或 y<4) 原本是纸底色的部分也保持透明，方便任意背景叠加
    alpha = np.full((216, 192), 255, dtype=np.uint8)
    alpha[:4, 178:] = 0
    alpha[48:, 178:] = 0
    template[:, :, 3] = alpha
    return template, bounty_patch


def quantize_to_wanted_palette(rgba_crop):
    """把彩色像素立绘转为原版通缉令暖灰阶像素风（保留柔和明暗层次与清晰黑线轮廓）。"""
    rgb = rgba_crop[:, :, :3].astype(np.float32)
    a = rgba_crop[:, :, 3]
    # 感知亮度（对金角、黑发、肤色、伤疤区分度更好：略压低纯黑死黑、拉出皮肤层次）
    lum = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
    # 原版通缉像偏柔和怀旧印刷感：最低亮度约 48，皮肤高光约 179~188
    # 把 [0..255] 映射到 [46..186]
    mapped = 46.0 + (lum / 255.0) * (186.0 - 46.0)

    pal_lum = 0.299 * PORTRAIT_PALETTE[:, 0] + 0.587 * PORTRAIT_PALETTE[:, 1] + 0.114 * PORTRAIT_PALETTE[:, 2]
    # 找最接近的调色板色
    idx = np.abs(mapped[:, :, None] - pal_lum[None, None, :]).argmin(axis=2)
    q_rgb = PORTRAIT_PALETTE[idx].astype(np.uint8)
    return q_rgb, a


def build_star_card(wp_bg_arr, star_rgba):
    template, bounty_patch = make_card_template(wp_bg_arr)
    out = template.copy()

    # 斯塔原图 796x840 (4x4 逻辑格 = 199x210)
    # 头像区 150x166：我们希望像原版 9 个通缉犯一样，头部居中、带双角与双马尾上肩、下巴落在约 y=125/166 处
    # 先从原图取逻辑网格 (199x210)，裁剪出头肩核心区：
    # 在 796x840 里：头顶黑发约 y=95，角尖约 y=2..10，下巴约 y=460，肩+毛领约 y=480..620；x 中心=398
    # 若取 x=[128..668] (540px, 即 135格), y=[12..610] (598px, 约 150格) -> 按目标 150x166 的 0.277x 最近邻/温和重采样
    # 用 199x210 逻辑网格裁剪再放进 150x166，几乎 1:1.1 像素比例，线条最利落不糊！
    # 看尺寸：逻辑格 x=[32..166] (135格) 宽到毛领外缘，若要头像和原版一样大（脸宽约 64px in 150px，斯塔脸宽约 36 逻辑格 -> 放大 1.7x 或取 x=[40..159] (120格) -> 150px 相当于 1.25x）：
    # 量一下原版奥丁/屠夫的脸宽：大概 56..64 px！
    # 斯塔逻辑网格下脸宽约 36 格，双马尾+蝴蝶结宽约 108 格（x=45..154）。
    # 取原图逻辑格 x=[44..155] (112格) 和 y=[22..146] (124格) -> 放进 150x166（约 1.34x）！
    # 用 4x4 原图直接做高保真 BOX/LANCZOS 缩放到 150x166 再量化（保留抗锯齿轮廓的灰阶，和原版 1x1 像素通缉像质感 100% 一致！）
    # 注意：先裁原图 x=[168..628] (460px), y=[60..569] (509px -> aspect 460/509 = 0.9037 == 150/166!)
    # 调整为与原版9人一致的头肩特写比例（x=[208..588] 380px, y=[88..509] 421px -> 比例 150/166）
    crop = star_rgba[88:509, 208:588]  # 380x421
    pil_crop = Image.fromarray(crop, "RGBA").resize((150, 166), Image.LANCZOS)
    q_rgb, alpha = quantize_to_wanted_palette(np.array(pil_crop))

    # 把人像合成到灰绿底 (14..164, 14..180)
    mask = alpha > 128
    region = out[14:180, 14:164, :3]
    region[mask] = q_rgb[mask]
    out[14:180, 14:164, :3] = region

    # 最上层盖回右上角悬赏小框（保证悬赏框压在头发/角前方，和原版一样！）
    out[4:48, 106:192] = bounty_patch
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--write", action="store_true", help="写出到 Textures/")
    args = ap.parse_args()

    wp_path = os.path.join(CACHE_DIR, "wp_bg.png")
    if not os.path.exists(wp_path):
        raise FileNotFoundError("Missing wp_bg.png in " + CACHE_DIR)

    wp_bg = np.array(Image.open(wp_path).convert("RGBA"))
    star_src = np.array(Image.open(os.path.join(TEX_DIR, "star_portrait.png")).convert("RGBA"))

    blank_page = make_blank_page(wp_bg)
    star_card = build_star_card(wp_bg, star_src)

    # 拼装第二页预览（把 star_card 放到左上角 (48, 134)，再并排对比第一页）
    page2_prev = blank_page.copy()
    # alpha 混合贴上去
    ca = star_card[:, :, 3:4].astype(np.float32) / 255.0
    dst = page2_prev[134:350, 48:240, :3].astype(np.float32)
    src = star_card[:, :, :3].astype(np.float32)
    page2_prev[134:350, 48:240, :3] = (dst * (1.0 - ca) + src * ca).astype(np.uint8)

    os.makedirs(CACHE_DIR, exist_ok=True)
    compare = Image.new("RGBA", (666 * 2 + 20, 930), (30, 30, 35, 255))
    compare.paste(Image.fromarray(wp_bg, "RGBA"), (0, 0))
    compare.paste(Image.fromarray(page2_prev, "RGBA"), (686, 0))
    prev_path = os.path.join(CACHE_DIR, "wanted_page2_preview.png")
    compare.save(prev_path, "PNG")
    print(f"preview={prev_path} card={star_card.shape[1]}x{star_card.shape[0]} blank={blank_page.shape[1]}x{blank_page.shape[0]}")

    if args.write:
        out_blank = os.path.join(TEX_DIR, "wanted_page_blank.png")
        out_card = os.path.join(TEX_DIR, "wanted_card_star.png")
        Image.fromarray(blank_page, "RGBA").save(out_blank, "PNG", optimize=True)
        Image.fromarray(star_card, "RGBA").save(out_card, "PNG", optimize=True)
        print("wrote:", out_blank, out_card)


if __name__ == "__main__":
    main()
