# -*- coding: utf-8 -*-
"""
生成《深空当铺：可能是群友》伞萝萝与塞壬的特色名片（6张）与专属定制道具像素贴图（12张）。
全部输出写入：深空当铺：可能是群友/Textures/Paper 与 Textures/Items。
"""
import math
import os
from PIL import Image, ImageDraw, ImageFilter, ImageOps

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
TEX_DIR = os.path.join(ROOT, "深空当铺：可能是群友", "Textures")
PAPER_DIR = os.path.join(TEX_DIR, "Paper")
ITEMS_DIR = os.path.join(TEX_DIR, "Items")
os.makedirs(PAPER_DIR, exist_ok=True)
os.makedirs(ITEMS_DIR, exist_ok=True)


def blend(c1, c2, t):
    t = max(0.0, min(1.0, t))
    return tuple(int(c1[i] + (c2[i] - c1[i]) * t) for i in range(len(c1)))


def draw_star4(draw, cx, cy, r_out, r_in, color):
    pts = []
    for i in range(8):
        ang = i * math.pi / 4.0
        r = r_out if i % 2 == 0 else r_in
        pts.append((cx + math.cos(ang) * r, cy + math.sin(ang) * r))
    draw.polygon(pts, fill=color)


def draw_cat_icon(draw, cx, cy, radius, fur_col, ear_inner, outline_col, eye_col, nose_col, cheek_col, bow_col=None):
    """可爱猫娘风圆脸猫咪徽章（立耳+粉内耳+圆眼星光+腮红+W猫嘴+胡须+可选小蝴蝶结）"""
    lw = max(2, int(radius * 0.07))
    # 1. 左右两只立起的三角形猫耳（微圆润外扩）
    left_ear = [
        (cx - radius * 0.78, cy - radius * 0.16),
        (cx - radius * 0.70, cy - radius * 0.96),
        (cx - radius * 0.16, cy - radius * 0.56),
    ]
    right_ear = [
        (cx + radius * 0.78, cy - radius * 0.16),
        (cx + radius * 0.70, cy - radius * 0.96),
        (cx + radius * 0.16, cy - radius * 0.56),
    ]
    draw.polygon(left_ear, fill=fur_col, outline=outline_col)
    draw.polygon(right_ear, fill=fur_col, outline=outline_col)

    # 粉色内耳
    left_inner = [
        (cx - radius * 0.65, cy - radius * 0.28),
        (cx - radius * 0.62, cy - radius * 0.77),
        (cx - radius * 0.28, cy - radius * 0.51),
    ]
    right_inner = [
        (cx + radius * 0.65, cy - radius * 0.28),
        (cx + radius * 0.62, cy - radius * 0.77),
        (cx + radius * 0.28, cy - radius * 0.51),
    ]
    draw.polygon(left_inner, fill=ear_inner)
    draw.polygon(right_inner, fill=ear_inner)

    # 2. 圆润稍扁的猫咪脸蛋
    rx = radius * 0.92
    ry = radius * 0.76
    head_cy = cy + radius * 0.08
    draw.ellipse([cx - rx, head_cy - ry, cx + rx, head_cy + ry], fill=fur_col, outline=outline_col, width=lw)

    # 3. 脸颊淡粉腮红
    cheek_rx = radius * 0.19
    cheek_ry = radius * 0.11
    cheek_y = head_cy + radius * 0.16
    for sign in (-1, 1):
        chx = cx + sign * radius * 0.54
        draw.ellipse([chx - cheek_rx, cheek_y - cheek_ry, chx + cheek_rx, cheek_y + cheek_ry], fill=cheek_col)

    # 4. 一对可爱大圆眼 + 白色高光点
    eye_rx = radius * 0.14
    eye_ry = radius * 0.17
    eye_y = head_cy - radius * 0.06
    for sign in (-1, 1):
        ex = cx + sign * radius * 0.34
        draw.ellipse([ex - eye_rx, eye_y - eye_ry, ex + eye_rx, eye_y + eye_ry], fill=eye_col)
        # 眼中高光星点（alpha跟随eye_col）
        hi_a = eye_col[3] if len(eye_col) > 3 else 255
        hi_r = max(1.5, radius * 0.055)
        hx = ex - eye_rx * 0.30
        hy = eye_y - eye_ry * 0.32
        draw.ellipse([hx - hi_r, hy - hi_r, hx + hi_r, hy + hi_r], fill=(255, 255, 255, hi_a))

    # 5. 小巧倒三角粉鼻
    ny = head_cy + radius * 0.11
    nw = radius * 0.11
    nh = radius * 0.09
    draw.polygon([(cx - nw, ny - nh * 0.4), (cx + nw, ny - nh * 0.4), (cx, ny + nh)], fill=nose_col)

    # 6. W 形微笑猫嘴（两段圆弧）
    mw = radius * 0.17
    mh = radius * 0.13
    my = ny + nh * 0.9
    mlw = max(2, int(radius * 0.055))
    draw.arc([cx - mw * 2, my - mh, cx, my + mh], start=15, end=165, fill=outline_col, width=mlw)
    draw.arc([cx, my - mh, cx + mw * 2, my + mh], start=15, end=165, fill=outline_col, width=mlw)

    # 7. 左右各两条小胡须
    wlw = max(1, int(radius * 0.045))
    for sign in (-1, 1):
        wx0 = cx + sign * radius * 0.66
        wx1 = cx + sign * radius * 1.04
        draw.line([(wx0, head_cy + radius * 0.05), (wx1, head_cy - radius * 0.03)], fill=outline_col, width=wlw)
        draw.line([(wx0, head_cy + radius * 0.20), (wx1, head_cy + radius * 0.26)], fill=outline_col, width=wlw)

    # 8. 可选耳侧小蝴蝶结（洛丽塔猫娘特征）
    if bow_col is not None:
        bx = cx + radius * 0.50
        by = cy - radius * 0.56
        br = radius * 0.20
        draw.polygon([(bx, by), (bx - br, by - br * 0.55), (bx - br * 0.85, by + br * 0.55)], fill=bow_col, outline=outline_col)
        draw.polygon([(bx, by), (bx + br, by - br * 0.55), (bx + br * 0.85, by + br * 0.55)], fill=bow_col, outline=outline_col)
        kr = max(2, br * 0.30)
        draw.ellipse([bx - kr, by - kr, bx + kr, by + kr], fill=ear_inner, outline=outline_col)


def blit_pixel_pattern(px, x0, y0, rows, palette):
    """按字符矩阵将像素图案写入 px[x, y]。"""
    for dy, row in enumerate(rows):
        for dx, ch in enumerate(row):
            col = palette.get(ch)
            if col is not None:
                px[x0 + dx, y0 + dy] = col


def draw_droplet_emblem(draw, cx, cy, size, fill_col, hi_col, rim_col):
    pts = []
    steps = 32
    for i in range(steps):
        t = (i / steps) * 2 * math.pi
        # 水滴参数方程
        x = cx + size * 0.62 * math.sin(t) * (1 - 0.35 * math.cos(t))
        y = cy + size * (0.78 * math.cos(t) - 0.12)
        pts.append((x, y))
    draw.polygon(pts, fill=fill_col, outline=rim_col)
    # 内部高光月牙
    draw.ellipse([cx - size * 0.30, cy - size * 0.02, cx - size * 0.06, cy + size * 0.34], fill=hi_col)


def draw_hex_grid(draw, x0, y0, x1, y1, r, color, width=1):
    dx = r * 1.5
    dy = r * math.sqrt(3)
    col = 0
    x = x0
    while x < x1 + r:
        y = y0 + (dy / 2 if col % 2 == 1 else 0)
        while y < y1 + r:
            pts = [(x + r * math.cos(math.pi / 3 * k), y + r * math.sin(math.pi / 3 * k)) for k in range(6)]
            draw.polygon(pts, outline=color)
            y += dy
        x += dx
        col += 1


def make_circular_portrait(portrait_path, crop_box_frac, diameter, ring_color, inner_bg):
    src = Image.open(portrait_path).convert("RGBA")
    sw, sh = src.size
    cx0, cy0, cx1, cy1 = crop_box_frac
    crop = src.crop((int(sw * cx0), int(sh * cy0), int(sw * cx1), int(sh * cy1)))
    crop = ImageOps.fit(crop, (diameter, diameter), method=Image.LANCZOS)

    bg = Image.new("RGBA", (diameter, diameter), inner_bg)
    bg.alpha_composite(crop)

    mask = Image.new("L", (diameter, diameter), 0)
    md = ImageDraw.Draw(mask)
    md.ellipse([2, 2, diameter - 3, diameter - 3], fill=255)

    out = Image.new("RGBA", (diameter, diameter), (0, 0, 0, 0))
    out.paste(bg, (0, 0), mask)
    od = ImageDraw.Draw(out)
    od.ellipse([2, 2, diameter - 3, diameter - 3], outline=ring_color, width=5)
    return out


# ============================================================================
# 1. 伞萝萝特色名片（正面 / 背面 / 物品图标）
# ============================================================================

def build_shuangluoluo_cards():
    W, H = 720, 420
    # --- 正面 ---
    img = Image.new("RGBA", (W, H), (248, 242, 253, 255))
    d = ImageDraw.Draw(img)

    # 细腻渐变背景（左上浅薰衣草 -> 右下珍珠奶白）
    for y in range(H):
        t = y / (H - 1)
        col = blend((243, 232, 252, 255), (252, 246, 255, 255), t)
        d.line([(0, y), (W, y)], fill=col)

    # 淡雅星格点阵底纹（正文区）
    for gx in range(280, W - 20, 20):
        for gy in range(74, H - 30, 20):
            d.ellipse([gx - 1, gy - 1, gx + 1, gy + 1], fill=(214, 192, 234, 120))

    # 右下角淡淡猫咪水印（绝不干扰文字可读性）
    wm = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    wd = ImageDraw.Draw(wm)
    draw_cat_icon(
        wd, 634, 326, 56,
        fur_col=(224, 198, 244, 44),
        ear_inner=(242, 162, 208, 48),
        outline_col=(156, 108, 198, 56),
        eye_col=(128, 78, 174, 58),
        nose_col=(218, 118, 176, 56),
        cheek_col=(244, 156, 206, 46),
        bow_col=(226, 124, 186, 50),
    )
    img.alpha_composite(wm)

    # 左侧专属紫夜主视觉面板（x: 0..256）
    for y in range(H):
        t = y / (H - 1)
        col = blend((44, 26, 70, 255), (72, 42, 108, 255), t)
        d.line([(12, y), (256, y)], fill=col)

    # 左侧星轨圆弧与点缀星芒
    d.arc([24, 58, 244, 278], start=0, end=360, fill=(142, 102, 186, 140), width=2)
    d.arc([10, 44, 258, 292], start=200, end=350, fill=(142, 213, 240, 140), width=2)
    draw_star4(d, 44, 92, 9, 3, (246, 208, 236, 230))
    draw_star4(d, 224, 114, 7, 2.5, (142, 213, 240, 230))
    draw_star4(d, 56, 258, 6, 2, (255, 235, 184, 220))
    draw_star4(d, 218, 262, 8, 2.8, (240, 152, 204, 220))

    # 左侧居中嵌入伞萝萝肖像圆徽（聚焦猫耳、面部与双马尾）
    portrait_path = os.path.join(TEX_DIR, "shuangluoluo_portrait.png")
    badge = make_circular_portrait(
        portrait_path,
        crop_box_frac=(0.28, 0.16, 0.72, 0.74),
        diameter=166,
        ring_color=(238, 182, 226, 255),
        inner_bg=(60, 36, 92, 255),
    )
    img.alpha_composite(badge, (51, 86))

    # 肖像下方可爱猫咪微章 + 标签带
    draw_cat_icon(
        d, 134, 304, 24,
        fur_col=(252, 244, 255, 255),
        ear_inner=(246, 166, 210, 255),
        outline_col=(142, 84, 186, 255),
        eye_col=(66, 36, 102, 255),
        nose_col=(236, 114, 174, 255),
        cheek_col=(248, 178, 218, 200),
        bow_col=(232, 104, 168, 255),
    )
    # 小装饰条
    d.rounded_rectangle([54, 344, 214, 366], radius=8, fill=(92, 54, 134, 220), outline=(218, 168, 236, 220), width=2)
    for bx in range(68, 202, 12):
        d.ellipse([bx - 2, 353, bx + 2, 357], fill=(158, 222, 246, 210) if (bx // 12) % 2 == 0 else (244, 172, 216, 210))

    # 顶部深紫航站通栏（与 JSON top_banner x=32,y=12 -> 2x: 64,24 对齐）
    for x in range(12, W - 12):
        t = x / (W - 24)
        col = blend((46, 26, 74, 255), (108, 56, 136, 255), t)
        d.line([(x, 12), (x, 62)], fill=col)
    # 顶部底线粉金双色细边
    d.line([(12, 63), (W - 12, 63)], fill=(224, 136, 196, 255), width=3)
    d.line([(12, 67), (W - 12, 67)], fill=(142, 213, 240, 200), width=2)

    # 左侧与右侧交界处蕾丝花边装饰线
    d.line([(257, 68), (257, H - 14)], fill=(198, 134, 220, 255), width=3)
    for ly in range(78, H - 22, 16):
        d.pieslice([251, ly, 263, ly + 12], start=270, end=90, fill=(226, 186, 244, 220))

    # 正文区高光分隔线（姓名下 & 号码下）
    d.line([(282, 192), (664, 192)], fill=(208, 174, 230, 200), width=2)
    d.rounded_rectangle([278, 248, 660, 294], radius=10, fill=(244, 224, 242, 200), outline=(202, 108, 166, 220), width=2)

    # 卡片圆角外框与精致角落铆钉
    d.rectangle([0, 0, W - 1, H - 1], outline=(52, 30, 82, 255), width=8)
    d.rectangle([10, 10, W - 11, H - 11], outline=(196, 152, 228, 255), width=2)
    for (rx, ry) in [(24, 396), (W - 24, 396)]:
        draw_star4(d, rx, ry, 6, 2.2, (164, 114, 206, 200))

    img.save(os.path.join(PAPER_DIR, "shuangluoluo_card_front.png"))

    # --- 背面 ---
    back = Image.new("RGBA", (W, H), (34, 20, 56, 255))
    bd = ImageDraw.Draw(back)
    for y in range(H):
        t = y / (H - 1)
        col = blend((32, 18, 54, 255), (56, 30, 84, 255), t)
        bd.line([(0, y), (W, y)], fill=col)

    # 背面大星轨与微弱猫咪水印
    bwm = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    bwd = ImageDraw.Draw(bwm)
    bwd.ellipse([190, 40, 530, 380], outline=(182, 134, 226, 42), width=3)
    bwd.ellipse([235, 85, 485, 335], outline=(142, 213, 240, 38), width=2)
    draw_cat_icon(
        bwd, 360, 220, 72,
        fur_col=(244, 228, 255, 28),
        ear_inner=(242, 152, 206, 36),
        outline_col=(218, 164, 242, 42),
        eye_col=(186, 128, 232, 44),
        nose_col=(242, 148, 204, 42),
        cheek_col=(246, 162, 212, 34),
        bow_col=(236, 136, 196, 38),
    )
    back.alpha_composite(bwm)

    # 背面内框与四角星芒
    bd.rounded_rectangle([46, 34, W - 46, H - 46], radius=16, fill=(42, 24, 68, 150), outline=(214, 150, 222, 200), width=2)
    bd.rounded_rectangle([54, 42, W - 54, H - 54], radius=12, outline=(138, 198, 232, 120), width=1)
    for (sx, sy) in [(76, 64), (W - 76, 64), (76, H - 76), (W - 76, H - 76)]:
        draw_star4(bd, sx, sy, 8, 2.8, (244, 182, 222, 220))
    bd.line([(160, 120), (W - 160, 120)], fill=(224, 148, 204, 180), width=2)

    bd.rectangle([0, 0, W - 1, H - 1], outline=(24, 14, 42, 255), width=8)
    bd.rectangle([10, 10, W - 11, H - 11], outline=(168, 118, 210, 230), width=2)
    back.save(os.path.join(PAPER_DIR, "shuangluoluo_card_back.png"))

    # --- 物品图标 32x16 ---
    icon = Image.new("RGBA", (32, 16), (0, 0, 0, 0))
    px = icon.load()
    # 卡片主体 x=1..30, y=1..14
    for y in range(1, 15):
        for x in range(1, 31):
            if y in (1, 14) or x in (1, 30):
                px[x, y] = (36, 20, 58, 255)
            elif y == 2:
                px[x, y] = (140, 74, 178, 255) if x < 13 else (216, 122, 188, 255)
            elif x < 13:
                px[x, y] = (58, 32, 92, 255)
            else:
                px[x, y] = (244, 232, 252, 255)
    # 左侧像素猫咪头像（9x8 居中于 x=3..11, y=4..11）
    card_cat = [
        ".X.....X.",
        ".XP...PX.",
        ".XXXXXXX.",
        "XXXXXXXXX",
        "XXEXXXEXX",
        "XXCXNXCXX",
        ".XXXXXXX.",
        "..XXXXX..",
    ]
    blit_pixel_pattern(px, 3, 4, card_cat, {
        "X": (252, 244, 255, 255),
        "P": (244, 152, 206, 255),
        "E": (58, 30, 92, 255),
        "C": (248, 182, 220, 255),
        "N": (232, 108, 170, 255),
    })
    # 右侧文字线条与紫粉星点
    for x in range(15, 26):
        px[x, 5] = (72, 42, 108, 255)
    for x in range(15, 28):
        px[x, 8] = (196, 86, 152, 255)
    for x in range(15, 24):
        px[x, 11] = (128, 102, 162, 255)
    px[27, 4] = (132, 212, 242, 255)
    px[28, 11] = (218, 118, 184, 255)
    icon.save(os.path.join(ITEMS_DIR, "shuangluoluo_business_card.png"))


# ============================================================================
# 2. 塞壬特色名片（正面 / 背面 / 物品图标）
# ============================================================================

def build_siren_cards():
    W, H = 720, 420
    # --- 正面 ---
    img = Image.new("RGBA", (W, H), (236, 248, 252, 255))
    d = ImageDraw.Draw(img)

    for y in range(H):
        t = y / (H - 1)
        col = blend((228, 244, 250, 255), (242, 252, 255, 255), t)
        d.line([(0, y), (W, y)], fill=col)

    # 正文区淡青分子滤网六角底纹
    hx = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    hd = ImageDraw.Draw(hx)
    draw_hex_grid(hd, 272, 72, W - 16, H - 16, 16, (150, 206, 224, 58))
    # 右下角精致水滴分子水印
    draw_droplet_emblem(hd, 636, 318, 52, (46, 152, 186, 36), (170, 240, 255, 48), (30, 124, 158, 52))
    img.alpha_composite(hx)

    # 左侧深海沧溟主视觉区（x: 12..256）
    for y in range(H):
        t = y / (H - 1)
        col = blend((12, 42, 64, 255), (22, 82, 112, 255), t)
        d.line([(12, y), (256, y)], fill=col)

    # 左侧深海波浪等高线与气泡
    for wy in (306, 326, 346, 366):
        pts = []
        for wx in range(12, 257, 6):
            yy = wy + math.sin((wx + wy * 0.6) * 0.045) * 6
            pts.append((wx, yy))
        d.line(pts, fill=(96, 202, 228, 120), width=2)

    for (bx, by, br) in [(42, 92, 6), (54, 112, 3), (222, 102, 5), (232, 122, 3), (48, 266, 5), (218, 258, 7)]:
        d.ellipse([bx - br, by - br, bx + br, by + br], outline=(156, 232, 248, 190), width=2)

    # 左侧居中嵌入塞壬肖像圆徽（面部、人鱼耳与蓝晶吊坠居中）
    portrait_path = os.path.join(TEX_DIR, "siren_portrait.png")
    badge = make_circular_portrait(
        portrait_path,
        crop_box_frac=(0.14, 0.03, 0.78, 0.73),
        diameter=166,
        ring_color=(142, 226, 244, 255),
        inner_bg=(16, 58, 84, 255),
    )
    img.alpha_composite(badge, (51, 84))

    # 肖像两侧优雅淡金人鱼鳍线饰 + 底部蓝晶水滴吊坠
    draw_droplet_emblem(d, 134, 304, 24, (46, 178, 214, 255), (190, 248, 255, 255), (224, 192, 118, 255))
    # 分子滤膜条
    d.rounded_rectangle([54, 344, 214, 366], radius=8, fill=(14, 58, 82, 230), outline=(218, 186, 114, 220), width=2)
    for bx in range(68, 202, 14):
        d.line([(bx, 349), (bx + 6, 361)], fill=(122, 224, 242, 210), width=2)

    # 顶部深海金属通栏
    for x in range(12, W - 12):
        t = x / (W - 24)
        col = blend((12, 46, 68, 255), (24, 102, 130, 255), t)
        d.line([(x, 12), (x, 62)], fill=col)
    d.line([(12, 63), (W - 12, 63)], fill=(122, 224, 244, 255), width=3)
    d.line([(12, 67), (W - 12, 67)], fill=(216, 184, 112, 220), width=2)

    # 左侧分界水波金线
    d.line([(257, 68), (257, H - 14)], fill=(44, 146, 178, 255), width=3)
    d.line([(261, 68), (261, H - 14)], fill=(216, 184, 112, 180), width=1)

    # 正文区装饰线与频道高亮卡槽
    d.line([(282, 192), (664, 192)], fill=(142, 204, 224, 210), width=2)
    d.rounded_rectangle([278, 248, 660, 294], radius=10, fill=(216, 242, 250, 210), outline=(36, 136, 166, 220), width=2)

    # 卡片防水金属外框与铆钉
    d.rectangle([0, 0, W - 1, H - 1], outline=(10, 34, 52, 255), width=8)
    d.rectangle([10, 10, W - 11, H - 11], outline=(112, 206, 232, 240), width=2)
    for (rx, ry) in [(24, 396), (W - 24, 396)]:
        d.ellipse([rx - 5, ry - 5, rx + 5, ry + 5], fill=(218, 188, 118, 220), outline=(14, 54, 76, 255), width=2)

    img.save(os.path.join(PAPER_DIR, "siren_card_front.png"))

    # --- 背面 ---
    back = Image.new("RGBA", (W, H), (10, 36, 54, 255))
    bd = ImageDraw.Draw(back)
    for y in range(H):
        t = y / (H - 1)
        col = blend((10, 34, 52, 255), (18, 66, 92, 255), t)
        bd.line([(0, y), (W, y)], fill=col)

    bwm = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    bwd = ImageDraw.Draw(bwm)
    draw_hex_grid(bwd, 20, 20, W - 20, H - 20, 22, (108, 204, 228, 34))
    draw_droplet_emblem(bwd, 360, 214, 72, (78, 194, 226, 36), (192, 246, 255, 40), (138, 224, 244, 46))
    for wy in (350, 370):
        pts = [(wx, wy + math.sin(wx * 0.03) * 6) for wx in range(46, W - 46, 6)]
        bwd.line(pts, fill=(132, 220, 242, 65), width=2)
    back.alpha_composite(bwm)

    bd.rounded_rectangle([46, 34, W - 46, H - 46], radius=16, fill=(12, 42, 64, 155), outline=(112, 214, 236, 200), width=2)
    bd.rounded_rectangle([54, 42, W - 54, H - 54], radius=12, outline=(216, 184, 112, 130), width=1)
    bd.line([(160, 120), (W - 160, 120)], fill=(122, 216, 238, 180), width=2)

    bd.rectangle([0, 0, W - 1, H - 1], outline=(8, 26, 40, 255), width=8)
    bd.rectangle([10, 10, W - 11, H - 11], outline=(98, 194, 220, 230), width=2)
    back.save(os.path.join(PAPER_DIR, "siren_card_back.png"))

    # --- 物品图标 32x16 ---
    icon = Image.new("RGBA", (32, 16), (0, 0, 0, 0))
    px = icon.load()
    for y in range(1, 15):
        for x in range(1, 31):
            if y in (1, 14) or x in (1, 30):
                px[x, y] = (10, 34, 52, 255)
            elif y == 2:
                px[x, y] = (24, 108, 142, 255) if x < 13 else (106, 210, 234, 255)
            elif x < 13:
                px[x, y] = (16, 62, 88, 255)
            else:
                px[x, y] = (228, 246, 252, 255)
    # 左侧晶蓝水滴图标
    for (dx, dy) in [(7, 4), (6, 5), (7, 5), (8, 5), (5, 6), (6, 6), (7, 6), (8, 6), (9, 6),
                     (5, 7), (6, 7), (7, 7), (8, 7), (9, 7), (6, 8), (7, 8), (8, 8), (7, 9)]:
        px[dx, dy] = (62, 198, 232, 255)
    px[6, 6] = (210, 250, 255, 255)
    px[6, 7] = (176, 242, 255, 255)
    # 波浪线
    for x in range(3, 12):
        px[x, 11 + (x % 2)] = (128, 224, 242, 255)
    # 右侧文字条与金点
    for x in range(15, 26):
        px[x, 5] = (18, 68, 92, 255)
    for x in range(15, 28):
        px[x, 8] = (32, 142, 174, 255)
    for x in range(15, 24):
        px[x, 11] = (92, 148, 168, 255)
    px[27, 4] = (224, 192, 116, 255)
    px[28, 11] = (62, 198, 232, 255)
    icon.save(os.path.join(ITEMS_DIR, "siren_business_card.png"))


# ============================================================================
# 3. 伞萝萝专属道具：独特万能卡 (32x16) + 4款特色非违禁箱子(封锁/开锁 48x32)
# ============================================================================

def build_shuangluoluo_master_keycard():
    img = Image.new("RGBA", (32, 16), (0, 0, 0, 0))
    px = img.load()
    # 斜切角星穹紫金覆写卡（占 2x1 格，保证两格中心 (8,8) 与 (24,8) 不透明）
    for y in range(1, 15):
        for x in range(1, 31):
            # 四角微切 1px
            if (x in (1, 30) and y in (1, 14)):
                continue
            is_edge = (y in (1, 14) or x in (1, 30)
                       or (x in (2, 29) and y in (1, 14))
                       or (x in (1, 30) and y in (2, 13)))
            if is_edge:
                px[x, y] = (30, 16, 48, 255)
            elif y == 2:
                px[x, y] = (176, 114, 224, 255)
            elif y == 13:
                px[x, y] = (46, 24, 74, 255)
            elif y in (10, 11):
                # 底部冰蓝+粉紫覆写磁条
                px[x, y] = (118, 218, 248, 255) if (x % 3 != 0) else (228, 112, 186, 255)
            else:
                # 深紫到靛紫微渐变
                px[x, y] = blend((76, 40, 118, 255), (108, 56, 154, 255), x / 30.0)

    # 金色高精度覆写芯片（x=4..9, y=4..8）
    for y in range(4, 9):
        for x in range(4, 10):
            if y in (4, 8) or x in (4, 9):
                px[x, y] = (196, 148, 54, 255)
            else:
                px[x, y] = (252, 222, 118, 255)
    px[6, 6] = (182, 128, 42, 255)
    px[7, 6] = (182, 128, 42, 255)
    px[5, 5] = (255, 248, 198, 255)

    # 中央精致可爱猫咪徽记（9x7 居中于 x=12..20, y=3..9）
    key_cat = [
        ".X.....X.",
        ".XP...PX.",
        ".XXXXXXX.",
        "XXEXXXEXX",
        "XXCXNXCXX",
        ".XXXXXXX.",
        "..XXXXX..",
    ]
    blit_pixel_pattern(px, 12, 3, key_cat, {
        "X": (252, 244, 255, 255),
        "P": (244, 146, 204, 255),
        "E": (54, 26, 88, 255),
        "C": (248, 176, 218, 255),
        "N": (236, 104, 168, 255),
    })

    # 右侧多频权限指示灯（模拟可通开全部门锁）
    leds = [(22, 4, (238, 86, 108, 255)), (24, 4, (248, 168, 66, 255)),
            (26, 4, (86, 226, 164, 255)), (28, 4, (108, 206, 248, 255))]
    for (lx, ly, lcol) in leds:
        px[lx, ly] = lcol
        px[lx, ly + 1] = lcol
    # 星芒点
    px[25, 7] = (255, 244, 196, 255)
    px[24, 7] = (218, 166, 246, 255)
    px[26, 7] = (218, 166, 246, 255)
    px[25, 6] = (218, 166, 246, 255)
    px[25, 8] = (218, 166, 246, 255)

    img.save(os.path.join(ITEMS_DIR, "shuangluoluo_master_keycard.png"))


def build_shuangluoluo_crates():
    # 4 种特色箱子（48x32 = 3x2 格）：紫白星穹涂装 + 对应原版部门色条 + 折伞封标
    variants = [
        ("shuangluoluo_crate_sec", (214, 68, 96, 255), (248, 134, 156, 255)),   # 安保红
        ("shuangluoluo_crate_eng", (230, 144, 48, 255), (255, 202, 118, 255)),  # 工程橙
        ("shuangluoluo_crate_med", (62, 194, 146, 255), (146, 242, 206, 255)),  # 医疗青绿
        ("shuangluoluo_crate_ser", (72, 164, 228, 255), (156, 222, 255, 255)),  # 勤务天蓝
    ]

    for key, stripe_col, stripe_hi in variants:
        for unlocked in (False, True):
            img = Image.new("RGBA", (48, 32), (0, 0, 0, 0))
            px = img.load()

            if not unlocked:
                # === 密封态：完整箱盖 + 中央星猫封签 + 洋红锁灯 ===
                for y in range(3, 30):
                    for x in range(2, 46):
                        if (x in (2, 45) and y in (3, 29)):
                            continue
                        is_border = (y in (3, 29) or x in (2, 45))
                        if is_border:
                            px[x, y] = (32, 20, 48, 255)
                        elif y < 10:
                            px[x, y] = blend((236, 226, 248, 255), (192, 168, 218, 255), (y - 4) / 6.0)
                        elif y == 10:
                            px[x, y] = (46, 26, 68, 255)
                        else:
                            base = blend((104, 68, 146, 255), (72, 44, 108, 255), (y - 11) / 18.0)
                            if x in (3, 4) or x in (43, 44):
                                base = (56, 34, 84, 255)
                            elif y == 28:
                                base = (48, 28, 74, 255)
                            px[x, y] = base

                # 顶部把手（x=18..29, y=1..3）
                for x in range(18, 30):
                    px[x, 1] = (42, 26, 64, 255)
                    px[x, 2] = (182, 152, 212, 255) if x not in (18, 29) else (42, 26, 64, 255)

                # 四角护甲加固角铁（珍珠白银）
                corners = [(3, 4), (4, 4), (3, 5), (43, 4), (44, 4), (44, 5),
                           (3, 27), (3, 28), (4, 28), (44, 27), (43, 28), (44, 28)]
                for (cx, cy) in corners:
                    px[cx, cy] = (218, 206, 234, 255)

                # 部门识别色条（左右双条 + 顶部斜标）
                for y in range(13, 27):
                    for x in (6, 7, 8, 39, 40, 41):
                        px[x, y] = stripe_hi if x in (6, 39) else stripe_col
                for x in range(11, 17):
                    px[x, 6] = stripe_col
                    px[x, 7] = stripe_hi
                for x in range(31, 37):
                    px[x, 6] = stripe_col
                    px[x, 7] = stripe_hi

                # 箱体加强肋条
                for x in range(10, 38):
                    px[x, 26] = (54, 32, 82, 255)
                    px[x, 27] = (132, 92, 174, 255)

                # 中央徽章牌（x=16..31, y=13..24）：深紫镶白框 + 伞萝萝猫咪标志
                for y in range(13, 25):
                    for x in range(16, 32):
                        if y in (13, 24) or x in (16, 31):
                            px[x, y] = (224, 198, 246, 255)
                        else:
                            px[x, y] = (46, 26, 72, 255)
                crate_cat = [
                    ".X........X.",
                    ".XP......PX.",
                    ".XXX....XXX.",
                    ".XXXXXXXXXX.",
                    "XXXEXXXXEXXX",
                    "XXCXXNNXXCXX",
                    ".XXXXXXXXXX.",
                    "..XXXXXXXX..",
                ]
                blit_pixel_pattern(px, 18, 15, crate_cat, {
                    "X": (252, 244, 255, 255),
                    "P": (244, 146, 204, 255),
                    "E": (54, 26, 88, 255),
                    "C": (248, 178, 220, 255),
                    "N": (236, 104, 168, 255),
                })

                # 中央电子锁扣（封锁=洋红粉亮灯）
                for y in range(8, 13):
                    for x in range(21, 27):
                        if y in (8, 12) or x in (21, 26):
                            px[x, y] = (36, 22, 54, 255)
                        else:
                            px[x, y] = (186, 178, 204, 255)
                px[23, 10] = (246, 98, 168, 255)
                px[24, 10] = (246, 98, 168, 255)
            else:
                # === 已开箱态：对齐原版开盖箱视觉 —— 顶盖后翻、箱口大面积敞开露出深邃空腔，一目了然已开箱 ===
                # 1. 后翻打开的箱盖背板（顶部 y=1..6, x=4..43）
                for y in range(1, 7):
                    for x in range(4, 44):
                        if y == 1 or x in (4, 43):
                            px[x, y] = (32, 20, 48, 255)
                        elif y == 2:
                            px[x, y] = (232, 222, 246, 255)
                        elif y <= 4:
                            px[x, y] = blend((196, 178, 222, 255), (146, 118, 182, 255), (y - 3) / 2.0)
                        else:
                            px[x, y] = (72, 48, 104, 255)
                # 箱盖上的左右部门色标
                for x in range(10, 16):
                    px[x, 3] = stripe_col
                    px[x, 4] = stripe_hi
                for x in range(32, 38):
                    px[x, 3] = stripe_col
                    px[x, 4] = stripe_hi

                # 2. 箱体外壳（x=2..45, y=6..29；全部 6 个 16x16 格心均不透明）
                for y in range(6, 30):
                    for x in range(2, 46):
                        if (x in (2, 45) and y in (6, 29)):
                            continue
                        is_border = (y in (6, 29) or x in (2, 45))
                        if is_border:
                            px[x, y] = (32, 20, 48, 255)
                        elif 7 <= y <= 19 and 5 <= x <= 42:
                            # 敞开的深色箱内空腔（上深下微亮，呈现立体盒槽）
                            if y == 7 or x in (5, 42):
                                px[x, y] = (20, 12, 30, 255)
                            elif y == 19:
                                px[x, y] = (182, 164, 208, 255)  # 前口沿亮边
                            elif y >= 17:
                                px[x, y] = (46, 30, 66, 255)
                            else:
                                px[x, y] = blend((28, 18, 42, 255), (38, 24, 56, 255), (y - 8) / 9.0)
                        elif y < 20:
                            # 左右箱壁亮框
                            px[x, y] = (212, 198, 234, 255) if x in (3, 44) else (138, 108, 174, 255)
                        else:
                            # 前面板（y=20..28）
                            base = blend((104, 68, 146, 255), (68, 42, 104, 255), (y - 20) / 8.0)
                            if x in (3, 4) or x in (43, 44):
                                base = (54, 32, 80, 255)
                            elif y == 28:
                                base = (44, 26, 68, 255)
                            px[x, y] = base

                # 腔内两条细微隔板暗线，增强“空置储物箱”质感
                for y in range(9, 18):
                    px[17, y] = (22, 14, 34, 255)
                    px[30, y] = (22, 14, 34, 255)

                # 前面板左右部门识别色条（y=21..27）
                for y in range(21, 28):
                    for x in (6, 7, 8, 39, 40, 41):
                        px[x, y] = stripe_hi if x in (6, 39) else stripe_col

                # 前面板底部加强边 + 解锁翠绿指示灯（x=22..25, y=21..22）
                for x in range(21, 27):
                    px[x, 20] = (36, 22, 54, 255)
                    px[x, 23] = (36, 22, 54, 255)
                for y in (21, 22):
                    px[21, y] = (36, 22, 54, 255)
                    px[26, y] = (36, 22, 54, 255)
                    for x in range(22, 26):
                        px[x, y] = (86, 242, 162, 255)

                # 前面板可爱迷你猫头标记（x=12..18, y=22..26）+ 右侧对应星点
                mini_cat = [
                    "X...X",
                    "XXXXX",
                    "XEXEX",
                    ".XXX.",
                ]
                blit_pixel_pattern(px, 12, 22, mini_cat, {
                    "X": (248, 238, 255, 255),
                    "E": (54, 26, 88, 255),
                })
                px[33, 24] = (248, 224, 255, 255)
                px[34, 24] = stripe_hi
                px[35, 24] = (248, 224, 255, 255)

                # 底部护甲角铁
                for (cx, cy) in [(3, 27), (3, 28), (4, 28), (44, 27), (43, 28), (44, 28)]:
                    px[cx, cy] = (218, 206, 234, 255)

            out_name = f"{key}_u.png" if unlocked else f"{key}.png"
            img.save(os.path.join(ITEMS_DIR, out_name))


# ============================================================================
# 4. 塞壬专属道具：海渊潮汐分子滤芯(32x32) + 螯合净水片(16x16) + 药片盒(32x16)
# ============================================================================

def build_siren_items():
    # --- 1) 海渊潮汐分子滤芯 (32x32 = 2x2 格) ---
    flt = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    px = flt.load()
    # 主体圆柱体 x=5..26, y=2..29（保证四格中心 (8,8)(24,8)(8,24)(24,24) 均实心）
    for y in range(2, 30):
        for x in range(5, 27):
            # 上下端盖微圆角
            if (x in (5, 26) and y in (2, 29)):
                continue
            is_border = (y in (2, 29) or x in (5, 26))
            if is_border:
                px[x, y] = (12, 34, 52, 255)
            elif y in (3, 4, 5, 26, 27, 28):
                # 钛银+淡金上下精密端盖
                t = abs(x - 14) / 12.0
                if y in (5, 26):
                    px[x, y] = blend((236, 204, 126, 255), (168, 132, 66, 255), t)
                else:
                    px[x, y] = blend((232, 244, 250, 255), (124, 162, 182, 255), t)
            elif x in (6, 7, 24, 25):
                # 两侧钛蓝护壳支柱
                px[x, y] = (24, 86, 114, 255) if x in (6, 25) else (168, 214, 232, 255)
            else:
                # 中央透明分子滤芯腔体（深海蓝晶+横向环纹分子膜）
                t = abs(x - 13) / 10.0
                if y % 3 == 0:
                    px[x, y] = blend((156, 242, 255, 255), (46, 152, 184, 255), t)
                else:
                    px[x, y] = blend((62, 198, 232, 255), (16, 78, 108, 255), t)

    # 顶底连接嘴（x=12..19, y=1 & y=30）
    for x in range(12, 20):
        px[x, 1] = (14, 42, 62, 255) if x in (12, 19) else (196, 224, 236, 255)
        px[x, 30] = (14, 42, 62, 255) if x in (12, 19) else (136, 174, 194, 255)

    # 中央金色海浪水滴核心徽标（x=13..18, y=12..19）
    for (dx, dy) in [(15, 12), (16, 12), (14, 13), (15, 13), (16, 13), (17, 13),
                     (13, 14), (14, 14), (15, 14), (16, 14), (17, 14), (18, 14),
                     (13, 15), (14, 15), (15, 15), (16, 15), (17, 15), (18, 15),
                     (13, 16), (14, 16), (15, 16), (16, 16), (17, 16), (18, 16),
                     (14, 17), (15, 17), (16, 17), (17, 17), (15, 18), (16, 18)]:
        px[dx, dy] = (232, 252, 255, 255) if dx <= 15 else (112, 228, 248, 255)
    # 徽标外一圈金边点缀
    for (gx, gy) in [(14, 12), (17, 12), (12, 15), (19, 15), (14, 18), (17, 18)]:
        px[gx, gy] = (238, 204, 122, 255)
    # 玻璃竖向高光
    for y in range(7, 25):
        px[9, y] = (212, 250, 255, 255)
        px[10, y] = (158, 236, 250, 255)

    flt.save(os.path.join(ITEMS_DIR, "siren_tidal_filter.png"))

    # --- 2) 海渊螯合净水片 (16x16 = 1x1 格) ---
    tab = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
    px = tab.load()
    cx, cy = 7.5, 7.5
    for y in range(16):
        for x in range(16):
            dist = math.hypot(x - cx, y - cy)
            if dist <= 6.2:
                if dist >= 5.1:
                    px[x, y] = (14, 46, 68, 255)
                elif y < 8:
                    # 上半：珍珠白螯合层
                    px[x, y] = (236, 250, 255, 255) if dist < 3.6 else (182, 224, 238, 255)
                else:
                    # 下半：深海晶蓝活性层
                    px[x, y] = (64, 198, 232, 255) if dist < 3.8 else (28, 128, 164, 255)
    # 中央药片刻痕与金属吸附晶点
    for x in range(3, 13):
        px[x, 7] = (32, 108, 138, 255)
    px[5, 4] = (255, 255, 255, 255)
    px[6, 4] = (255, 255, 255, 255)
    px[7, 10] = (238, 206, 124, 255)
    px[8, 10] = (238, 206, 124, 255)
    tab.save(os.path.join(ITEMS_DIR, "siren_chelation_tablet.png"))

    # --- 3) 海渊螯合净水片盒 (32x16 = 2x1 格) ---
    box = Image.new("RGBA", (32, 16), (0, 0, 0, 0))
    px = box.load()
    for y in range(2, 15):
        for x in range(1, 31):
            if (x in (1, 30) and y in (2, 14)):
                continue
            if y in (2, 14) or x in (1, 30):
                px[x, y] = (12, 38, 56, 255)
            elif x <= 6:
                # 左侧防水密封瓶盖（银白+金环）
                px[x, y] = (224, 192, 114, 255) if x == 6 else (206, 232, 242, 255)
            elif y <= 4:
                px[x, y] = (86, 208, 238, 255)
            elif y >= 12:
                px[x, y] = (18, 72, 102, 255)
            else:
                px[x, y] = (26, 114, 148, 255)
    # 盒身白色标签区（x=9..27, y=5..11）
    for y in range(5, 12):
        for x in range(9, 28):
            px[x, y] = (234, 248, 252, 255)
    # 标签上蓝水滴+金色螯合环+排片点
    for (dx, dy) in [(12, 6), (11, 7), (12, 7), (13, 7), (11, 8), (12, 8), (13, 8), (12, 9)]:
        px[dx, dy] = (34, 164, 206, 255)
    px[12, 7] = (186, 246, 255, 255)
    # 金色环标识
    px[16, 6] = (218, 178, 86, 255)
    px[17, 6] = (218, 178, 86, 255)
    px[16, 10] = (218, 178, 86, 255)
    px[17, 10] = (218, 178, 86, 255)
    # 3x2 药片颗粒标识
    for tx in (19, 22, 25):
        for ty in (6, 9):
            px[tx, ty] = (24, 96, 128, 255)
            px[tx + 1, ty] = (92, 206, 236, 255)
    box.save(os.path.join(ITEMS_DIR, "siren_chelation_tablet_box.png"))


def build_contact_sheet():
    # 把全部小图标按 4x 放大拼成预览图方便验收
    icons = [
        ("shuangluoluo_business_card.png", "伞萝萝名片"),
        ("siren_business_card.png", "塞壬名片"),
        ("shuangluoluo_master_keycard.png", "星猫万能卡"),
        ("siren_tidal_filter.png", "潮汐分子滤芯"),
        ("siren_chelation_tablet.png", "螯合净水片"),
        ("siren_chelation_tablet_box.png", "螯合药片盒"),
        ("shuangluoluo_crate_sec.png", "安保箱(锁)"),
        ("shuangluoluo_crate_sec_u.png", "安保箱(开)"),
        ("shuangluoluo_crate_eng.png", "工程箱(锁)"),
        ("shuangluoluo_crate_eng_u.png", "工程箱(开)"),
        ("shuangluoluo_crate_med.png", "医疗箱(锁)"),
        ("shuangluoluo_crate_med_u.png", "医疗箱(开)"),
        ("shuangluoluo_crate_ser.png", "勤务箱(锁)"),
        ("shuangluoluo_crate_ser_u.png", "勤务箱(开)"),
    ]
    sheet = Image.new("RGBA", (920, 560), (28, 30, 38, 255))
    d = ImageDraw.Draw(sheet)
    x, y = 24, 24
    row_h = 0
    for fname, _ in icons:
        im = Image.open(os.path.join(ITEMS_DIR, fname)).convert("RGBA")
        big = im.resize((im.width * 4, im.height * 4), Image.NEAREST)
        if x + big.width + 24 > sheet.width:
            x = 24
            y += row_h + 28
            row_h = 0
        d.rectangle([x - 4, y - 4, x + big.width + 4, y + big.height + 4], fill=(44, 48, 60, 255), outline=(92, 98, 120, 255))
        sheet.alpha_composite(big, (x, y))
        x += big.width + 24
        row_h = max(row_h, big.height)
    sheet.save(os.path.join(ROOT, "缓存文件夹", "visitor_items_preview.png"))


if __name__ == "__main__":
    build_shuangluoluo_cards()
    build_siren_cards()
    build_shuangluoluo_master_keycard()
    build_shuangluoluo_crates()
    build_siren_items()
    build_contact_sheet()
    print("OK: generated all 18 visitor card & exclusive item sprites + contact sheet.")
