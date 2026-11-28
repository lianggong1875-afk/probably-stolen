# -*- coding: utf-8 -*-
"""
《深空当铺：可能是群友》三位主角（芙蕾雅 / 伞萝萝 / 塞壬，共 9 张基准立绘）
立绘口型 + 眨眼补丁生成器（确定性、像素网格对齐、无缝纯肤色平面修复）。

设计原则：
  1. 绝不修改原始 9 张立绘 PNG。
  2. 每位角色输出 1 张紧凑 RGBA 图集（Textures/anim_freya.png, anim_sll.png, anim_siren.png），
     由 ModLoader 自动加载到 mod.Textures（100% 零文件权限）。
  3. 自动生成 src/DspPortraitAnimAtlas.cs（Unity 左下角原点坐标），坐标与图集永不脱节。
"""
import os
import math
import argparse
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
TEX_DIR = os.path.join(ROOT, "Textures")
OUT_CS = os.path.join(ROOT, "src", "DspPortraitAnimAtlas.cs")


# =========================================================================
# 通用像素画渲染与无缝肤色修复工具
# =========================================================================

def load_rgba(fname):
    return np.array(Image.open(os.path.join(TEX_DIR, fname)).convert("RGBA"))


def rgb_to_hsv_arr(rgb):
    f = rgb.astype(np.float32) / 255.0
    mx = f.max(axis=2)
    mn = f.min(axis=2)
    df = mx - mn
    h = np.zeros_like(mx)
    r, g, b = f[:, :, 0], f[:, :, 1], f[:, :, 2]
    m = (df > 1e-6) & (mx == r)
    h[m] = (60.0 * ((g[m] - b[m]) / df[m])) % 360.0
    m = (df > 1e-6) & (mx == g)
    h[m] = 60.0 * ((b[m] - r[m]) / df[m]) + 120.0
    m = (df > 1e-6) & (mx == b)
    h[m] = 60.0 * ((r[m] - g[m]) / df[m]) + 240.0
    s = np.where(mx > 1e-6, df / np.maximum(mx, 1e-6), 0.0)
    return h, s, mx


def fit_skin_linear(sub_rgba, valid_skin_mask):
    """
    用有效明亮皮肤像素（剔除暗色眼线过渡杂点，取前 65% 高亮纯皮肤）做稳定一阶线性平面拟合。
    一阶平面不会像二次曲面那样在内插区凹陷发灰，能 100% 还原清透脸颊渐变肤色！
    """
    h, w = sub_rgba.shape[:2]
    ys, xs = np.nonzero(valid_skin_mask)
    if len(xs) < 12:
        med = np.median(sub_rgba[:, :, :3].reshape(-1, 3), axis=0).astype(np.float32)
        return np.broadcast_to(med, (h, w, 3)).copy()

    Y_all = sub_rgba[ys, xs, :3].astype(np.float32)
    lum = Y_all.mean(axis=1)
    # 剔除偏暗 35%（防止把眼影/睫毛柔边/嘴角阴影拉低整块肤色）
    thr = np.percentile(lum, 35)
    keep = lum >= thr
    if keep.sum() >= 10:
        xs, ys, Y = xs[keep], ys[keep], Y_all[keep]
    else:
        Y = Y_all

    xn = (xs - w * 0.5) / max(1.0, w * 0.5)
    yn = (ys - h * 0.5) / max(1.0, h * 0.5)
    A = np.stack([np.ones_like(xn), xn, yn], axis=1)
    coef, _, _, _ = np.linalg.lstsq(A, Y, rcond=None)
    # 限制斜率避免外推过猛
    coef[1] = np.clip(coef[1], -12.0, 12.0)
    coef[2] = np.clip(coef[2], -12.0, 12.0)

    gy, gx = np.mgrid[0:h, 0:w]
    gxn = (gx - w * 0.5) / max(1.0, w * 0.5)
    gyn = (gy - h * 0.5) / max(1.0, h * 0.5)
    field = (
        coef[0][None, None, :]
        + coef[1][None, None, :] * gxn[:, :, None]
        + coef[2][None, None, :] * gyn[:, :, None]
    )
    return np.clip(field, 0.0, 255.0)


def blend_px(dst_rgb, mask_alpha, color_rgb):
    a = np.clip(mask_alpha, 0.0, 1.0)[:, :, None]
    col = np.array(color_rgb, dtype=np.float32)[None, None, :]
    return dst_rgb * (1.0 - a) + col * a


def draw_pixel_mouth(
    base_rgba,
    rect,
    cx, cy,
    angle_deg,
    cell,
    palette,
    mode,
    clear_rx=0.0, clear_ry=0.0,
    clear_cy_offset=0.0,
    style="neutral",
):
    """
    高精像素画口型渲染器（v2）：
      - 彻底清除原嘴（含原张大嘴的整片口腔与唇角柔边，clear_cy_offset 可精确对准原大嘴中心）
      - m0/m1/m2/m3 轮廓饱满连贯，像素格颗粒度与原画 100% 一致，绝不出现零碎断线
    """
    rx0, ry0, rw, rh = rect
    patch = base_rgba[ry0:ry0 + rh, rx0:rx0 + rw].copy()
    rgb = patch[:, :, :3].astype(np.float32)

    H, S, V = rgb_to_hsv_arr(patch[:, :, :3])
    skin_mask = (patch[:, :, 3] > 220) & (V > 0.78) & (S < 0.32)

    yy, xx = np.mgrid[0:rh, 0:rw]
    lx_c = cx - rx0
    ly_c = cy - ry0
    rad = math.radians(angle_deg)
    ca, sa = math.cos(-rad), math.sin(-rad)

    dx = (xx - lx_c) * ca - (yy - ly_c) * sa
    dy = (xx - lx_c) * sa + (yy - ly_c) * ca

    # 清除中心允许与新嘴中心略有偏移（例如 happy 大笑嘴底部很深，但闭口笑落在偏上）
    ly_clr = ly_c + clear_cy_offset
    dx_clr = (xx - lx_c) * ca - (yy - ly_clr) * sa
    dy_clr = (xx - lx_c) * sa + (yy - ly_clr) * ca

    excl_rx = max(clear_rx + cell * 1.2, cell * 3.5)
    excl_ry = max(clear_ry + cell * 1.2, cell * 2.8)
    outside_mouth = (dx_clr / excl_rx) ** 2 + (dy_clr / excl_ry) ** 2 > 1.0
    if (skin_mask & outside_mouth).sum() >= 20:
        skin_mask = skin_mask & outside_mouth
    skin_field = fit_skin_linear(patch, skin_mask)

    qxx = np.floor(xx / cell) * cell + cell * 0.5
    qyy = np.floor(yy / cell) * cell + cell * 0.5
    qdx = (qxx - lx_c) * ca - (qyy - ly_c) * sa
    qdy = (qxx - lx_c) * sa + (qyy - ly_c) * ca

    # 1) 无痕清除原嘴（用完整椭圆覆盖，带平滑羽化边）
    if clear_rx > 0 and clear_ry > 0:
        d_clear = (dx_clr / clear_rx) ** 2 + (dy_clr / clear_ry) ** 2
        w_clear = np.clip((1.18 - d_clear) / 0.34, 0.0, 1.0)
        # 在椭圆内彻底抹平旧嘴，防止残留任何旧嘴底边浅痕
        rgb = rgb * (1.0 - w_clear[:, :, None]) + skin_field * w_clear[:, :, None]

    # 2) 按 mode 与 style 绘制饱满像素口型
    sw = palette.get("scale_w", 1.0)
    sh = palette.get("scale_h", 1.0)
    c = cell

    if mode == "m0":
        # 优雅闭口（用于原画本身大张嘴的 happy / afraid 的说话闭口态）
        half_w = c * (2.6 if style == "happy" else 2.2) * sw
        curve = c * 0.80 if style == "happy" else (-c * 0.45 if style == "sad" else 0.0)
        t = np.clip(qdx / max(1.0, half_w), -1.2, 1.2)
        in_x = np.abs(qdx) <= half_w
        # happy: 中间向下微弯、嘴角微翘形成经典可爱微笑 ◡；sad: 微微下撇 ◠
        y_line = curve * (1.0 - t * t)
        dist = np.abs(qdy - y_line)
        thick = c * 0.65
        core = in_x & (dist <= thick)
        soft = in_x & (dist > thick) & (dist <= thick + c * 0.45)
        rgb = blend_px(rgb, soft.astype(np.float32) * 0.48, palette["lip_soft"])
        rgb = blend_px(rgb, core.astype(np.float32) * 0.96, palette["lip_dark"])
    else:
        if mode == "m1":
            # 清晰连续的微张小口（保证高度充足，绝不断裂成零碎点！）
            mw = c * 2.35 * sw
            mh = c * 1.75 * sh
            top_y = -c * 0.55
        elif mode == "m2":
            mw = c * 3.15 * sw
            mh = c * 2.60 * sh
            top_y = -c * 0.65
        else:  # m3
            mw = c * 3.75 * sw
            mh = c * 3.55 * sh
            top_y = -c * 0.75

        xn = qdx / max(1.0, mw)
        inside_x = np.abs(xn) <= 1.0
        xn_c = np.clip(xn, -1.0, 1.0)
        sq = np.sqrt(np.clip(1.0 - xn_c * xn_c * 0.94, 0.0, 1.0))

        if style == "happy":
            # 经典日系 D 字甜笑嘴：顶边平滑略微上扬，底边饱满半圆
            y_top = top_y + c * 0.18 * (1.0 - xn_c * xn_c)
            y_bot = top_y + mh * sq
        elif style == "sad":
            # 委屈微撇小嘴：整体呈轻微倒弧拱起的柔软椭圆（保证上下间距绝不撞穿！）
            arch = c * 0.38 * (1.0 - xn_c * xn_c)
            y_top = top_y - arch
            y_bot = y_top + np.maximum(c * 1.15, mh * sq * 0.90)
        elif style == "afraid":
            # 紧张惊呼小圆口
            cy_o = top_y + mh * 0.48
            ry_o = mh * 0.54
            y_top = cy_o - ry_o * sq
            y_bot = cy_o + ry_o * sq
        else:  # neutral
            y_top = top_y + c * 0.10 * (1.0 - xn_c * xn_c)
            y_bot = top_y + mh * sq

        inside = inside_x & (qdy >= y_top) & (qdy <= y_bot)
        span_h = np.maximum(c * 0.8, y_bot - y_top)
        v_rel = (qdy - y_top) / span_h

        # 口腔底色 + 舌头暖粉渐变
        rgb = blend_px(rgb, inside.astype(np.float32), palette["cavity"])
        if mode == "m1":
            tongue_m = inside & (v_rel > 0.42) & (np.abs(xn) < 0.72)
            rgb = blend_px(rgb, tongue_m.astype(np.float32) * 0.72, palette["tongue"])
        else:
            tongue_m = inside & (v_rel > (0.35 if mode == "m3" else 0.42)) & (np.abs(xn) < 0.82)
            rgb = blend_px(rgb, tongue_m.astype(np.float32), palette["tongue"])

        # 精致唇缘描边（上唇清晰深色、两侧与下唇温柔过渡）
        top_b = inside & ((qdy - y_top) <= c * 0.70)
        side_b = inside & (np.abs(xn) >= 0.80)
        bot_b = inside & ((y_bot - qdy) <= c * 0.55)
        rgb = blend_px(rgb, bot_b.astype(np.float32) * 0.78, palette["lip_soft"])
        rgb = blend_px(rgb, side_b.astype(np.float32) * 0.82, palette["lip_dark"])
        rgb = blend_px(rgb, top_b.astype(np.float32) * 0.96, palette["lip_dark"])

        # 嘴角微柔收边 + 下唇下方淡淡唇影
        corner = (np.abs(xn) > 1.0) & (np.abs(xn) <= 1.15) & (np.abs(qdy - y_top) <= c * 0.58)
        rgb = blend_px(rgb, corner.astype(np.float32) * 0.42, palette["lip_soft"])
        if "lip_hi" in palette and mode in ("m2", "m3"):
            under = inside_x & (np.abs(xn) < 0.52) & (qdy > y_bot) & (qdy <= y_bot + c * 0.55)
            rgb = blend_px(rgb, under.astype(np.float32) * 0.35, palette["lip_hi"])

    out = patch.copy()
    out[:, :, :3] = np.clip(np.round(rgb), 0, 255).astype(np.uint8)
    return out


def draw_pixel_blink(
    base_rgba,
    rect,
    eyes,
    cell,
    hair_protect_fn,
    lash_dark,
    lash_soft,
    crease_col,
    shade_col,
    lid_style="gentle",
    extra_protect_fn=None,
):
    """
    高精像素画闭眼渲染器（v2）：
      - 稳定一阶明亮纯肤色平面拟合 + 宽柔羽化边，彻底消除“灰眼罩椭圆色差”！
      - 扩大眼球/上下睫毛清除覆盖范围，杜绝残留原瞳孔边或旧上眼线弧线！
      - 严格保护刘海发丝与泪珠，闭眼从刘海后面自然合上！
    """
    rx0, ry0, rw, rh = rect
    patch = base_rgba[ry0:ry0 + rh, rx0:rx0 + rw].copy()
    orig_rgb = patch[:, :, :3].copy()
    rgb = orig_rgb.astype(np.float32)
    alpha = patch[:, :, 3]

    H, S, V = rgb_to_hsv_arr(orig_rgb)
    # 纯净明亮暖肤色候选（严格排除发灰眼线柔边和蓝色虹膜）
    skin_cand = (alpha > 220) & (V > 0.78) & (S < 0.30) & ((H < 38.0) | (H > 328.0))
    hair_mask = hair_protect_fn(orig_rgb, H, S, V)
    extra_mask = extra_protect_fn(orig_rgb, H, S, V) if extra_protect_fn else np.zeros((rh, rw), bool)
    protect = hair_mask | extra_mask

    yy, xx = np.mgrid[0:rh, 0:rw]
    qxx = np.floor(xx / cell) * cell + cell * 0.5
    qyy = np.floor(yy / cell) * cell + cell * 0.5

    # 用整个眼部补丁外圈的干净亮皮肤做基准参考（保证两眼眼皮通透一致，绝不发灰！）
    global_skin_field = fit_skin_linear(patch, skin_cand & (~protect))

    for e in eyes:
        ecx = e["cx"] - rx0
        ecy = e["cy"] - ry0
        erx = e["rx"]
        ery = e["ry"]
        ang = math.radians(e.get("angle_deg", 0.0))
        ca, sa = math.cos(-ang), math.sin(-ang)

        dx = (xx - ecx) * ca - (yy - ecy) * sa
        dy = (xx - ecx) * sa + (yy - ecy) * ca
        qdx = (qxx - ecx) * ca - (qyy - ecy) * sa
        qdy = (qxx - ecx) * sa + (qyy - ecy) * ca

        # 局部环带亮皮肤拟合（与全局皮肤 50/50 融合，既跟随局部明暗又稳健不偏色！）
        ell_d = (dx / erx) ** 2 + (dy / ery) ** 2
        ring = (ell_d >= 1.15) & (ell_d <= 2.8) & skin_cand & (~protect)
        if ring.sum() >= 25:
            local_field = fit_skin_linear(patch, ring)
            skin_field = local_field * 0.55 + global_skin_field * 0.45
        else:
            skin_field = global_skin_field

        # 用平滑椭圆（非阶梯量化边界，避免眼皮边缘出现“框框感”！）无痕擦除原眼
        clear_w = np.clip((1.16 - ell_d) / 0.36, 0.0, 1.0)
        # 在椭圆略外围（1.0..1.38）把残留的旧睫毛/旧蓝紫瞳孔残点一并清理，但不碰干净皮肤！
        non_skin = (V < 0.80) | ((H >= 150.0) & (H <= 315.0) & (S > 0.14))
        outer_clean = (ell_d <= 1.38) & non_skin & (~protect)
        clear_w = np.where(outer_clean, np.maximum(clear_w, np.clip((1.42 - ell_d) / 0.22, 0.0, 1.0)), clear_w)
        clear_w = np.where(protect, 0.0, clear_w)
        rgb = rgb * (1.0 - clear_w[:, :, None]) + skin_field * clear_w[:, :, None]

        # 绘制精致闭合睫毛弧线（在逻辑像素网格上，颗粒度与原画一致）
        span_rx = e.get("lash_rx", erx * 0.90)
        xn = qdx / max(1.0, span_rx)
        in_x = np.abs(xn) <= 1.0
        lid_y0 = e.get("lid_y_offset", ery * 0.18)
        arch = e.get("arch_amp", cell * 1.1)
        arch_dir = e.get("arch_dir", 1.0)
        thick = e.get("lash_thick", cell * 0.90)

        is_left = e.get("is_left", True)
        outer_t = np.clip((-xn if is_left else xn), 0.0, 1.0)
        wing_lift = -cell * 0.42 * (outer_t ** 2.2) if lid_style != "sad" else cell * 0.30 * (outer_t ** 2.0)

        y_lid = lid_y0 + arch_dir * arch * np.cos(xn * math.pi * 0.5) + wing_lift
        local_thick = thick * (0.52 + 0.58 * np.cos(xn * math.pi * 0.5))

        dist_lid = qdy - y_lid
        main_lash = in_x & (np.abs(dist_lid) <= local_thick) & (~protect)
        soft_edge = in_x & (np.abs(dist_lid) > local_thick) & (np.abs(dist_lid) <= local_thick + cell * 0.48) & (~protect)
        under_shade = in_x & (np.abs(xn) < 0.72) & (dist_lid > local_thick + cell * 0.25) & (dist_lid <= local_thick + cell * 0.95) & (~protect)

        # 极细淡的双眼皮折痕（仅中段、极柔和，绝不加整片灰眼罩！）
        y_crease = y_lid - cell * e.get("crease_gap", 2.4)
        crease_m = in_x & (np.abs(xn) < 0.58) & (np.abs(qdy - y_crease) <= cell * 0.42) & (~protect)

        rgb = blend_px(rgb, under_shade.astype(np.float32) * 0.25, shade_col)
        rgb = blend_px(rgb, crease_m.astype(np.float32) * 0.34, crease_col)
        rgb = blend_px(rgb, soft_edge.astype(np.float32) * 0.50, lash_soft)
        rgb = blend_px(rgb, main_lash.astype(np.float32) * 0.96, lash_dark)

    out = patch.copy()
    out[:, :, :3] = np.clip(np.round(rgb), 0, 255).astype(np.uint8)
    return out


# =========================================================================
# 三位主角的精确参数与发丝保护函数
# =========================================================================

def freya_hair_scoped(rgb, H, S, V):
    """芙蕾雅银白中分碎发与外侧鬓发保护（绝不误护眼白或蓝瞳下缘，仅在左右脸颊外侧保护赛博面纹）。"""
    r = rgb[:, :, 0].astype(np.int16)
    g = rgb[:, :, 1].astype(np.int16)
    b = rgb[:, :, 2].astype(np.int16)
    rh, rw = rgb.shape[:2]
    yy, xx = np.mgrid[0:rh, 0:rw]
    is_silver = (S < 0.20) & (b >= r - 8) & (V > 0.30) & (V < 0.96)
    in_center = (xx >= 92) & (xx <= 186)
    in_outer = (xx <= 8) | (xx >= rw - 9)
    in_top = yy <= 8
    # 青色赛博面纹只在左右脸颊最外侧 (x<=38 或 x>=rw-39)，绝不在瞳孔正下方
    in_cheek_side = (xx <= 38) | (xx >= rw - 39)
    is_cyber = (yy >= rh - 14) & in_cheek_side & (H >= 140.0) & (H <= 188.0) & (S > 0.18) & (g > r + 6)
    return (is_silver & (in_center | in_outer | in_top)) | is_cyber


def sll_hair_protect(rgb, H, S, V):
    """伞萝萝金色刘海保护（暖黄/金棕色发丝与描边）。"""
    # 暖金黄色主发丝
    gold = (H >= 24.0) & (H <= 56.0) & (S >= 0.24) & (V >= 0.42)
    # 眉心中分刘海尖部（即使发梢略深棕，只要在两眼中间就完整保护！）
    rh, rw = rgb.shape[:2]
    yy, xx = np.mgrid[0:rh, 0:rw]
    center_bang = (xx >= int(rw * 0.36)) & (xx <= int(rw * 0.64)) & (yy <= int(rh * 0.62)) & (V < 0.86)
    return gold | center_bang


def sll_tear_protect(rgb, H, S, V):
    """伞萝萝 afraid 眼角亮青白泪珠保护。"""
    rh, rw = rgb.shape[:2]
    yy, xx = np.mgrid[0:rh, 0:rw]
    lower = yy >= int(rh * 0.66)
    r = rgb[:, :, 0].astype(np.int16)
    b = rgb[:, :, 2].astype(np.int16)
    return lower & (V > 0.70) & (b >= r - 8)


def siren_hair_scoped(rgb, H, S, V):
    """塞壬薰衣草紫刘海保护（严格保护中分垂落紫发与上方额发，绝不误护两眼球紫瞳下缘）。"""
    r = rgb[:, :, 0].astype(np.int16)
    g = rgb[:, :, 1].astype(np.int16)
    b = rgb[:, :, 2].astype(np.int16)
    rh, rw = rgb.shape[:2]
    yy, xx = np.mgrid[0:rh, 0:rw]
    is_lavender = (H >= 210.0) & (H <= 278.0) & (S >= 0.12) & (S <= 0.48) & (V >= 0.44) & (b > g + 6)
    # 覆盖完整两眼眼眶核心（含下缘紫瞳），绝不把眼球边缘当紫发保护！
    in_l = ((xx - 38) / 30.0) ** 2 + ((yy - 54) / 22.0) ** 2 < 1.0
    in_r = ((xx - 132) / 31.0) ** 2 + ((yy - 32) / 22.0) ** 2 < 1.0
    # 中分刘海（x=60..106）完整保护
    center_bangs = (xx >= 60) & (xx <= 106) & (b > r - 4) & (V < 0.90)
    # 顶部额发与眉毛区上方严格保护（保持原图眉毛和发际线完整！）
    top_hair = (yy <= 16) & is_lavender
    return (is_lavender & (~(in_l | in_r))) | center_bangs | top_hair


def build_freya():
    arr = load_rgba("freya_portrait.png")
    eye_rect = (464, 354, 278, 70)   # y=354..424，青色面纹通过 is_cyber 严密保护
    mouth_rect = (560, 474, 86, 42)

    eyes = [
        {"cx": 522, "cy": 389, "rx": 48, "ry": 31, "lash_rx": 44, "angle_deg": 0.0,
         "lid_y_offset": 7.0, "arch_amp": 5.5, "arch_dir": 1.0, "lash_thick": 4.2, "crease_gap": 2.6, "is_left": True},
        {"cx": 680, "cy": 389, "rx": 48, "ry": 31, "lash_rx": 44, "angle_deg": 0.0,
         "lid_y_offset": 7.0, "arch_amp": 5.5, "arch_dir": 1.0, "lash_thick": 4.2, "crease_gap": 2.6, "is_left": False},
    ]
    blink = draw_pixel_blink(
        arr, eye_rect, eyes, cell=4.5,
        hair_protect_fn=freya_hair_scoped,
        lash_dark=(68, 46, 52),
        lash_soft=(136, 94, 96),
        crease_col=(188, 134, 126),
        shade_col=(224, 174, 160),
        lid_style="gentle",
    )

    m_pal = {
        "lip_dark": (152, 92, 92),
        "lip_soft": (196, 138, 132),
        "cavity":   (174, 102, 104),
        "tongue":   (232, 154, 146),
        "lip_hi":   (232, 182, 168),
        "scale_w":  1.32,
        "scale_h":  1.05,
    }
    m1 = draw_pixel_mouth(arr, mouth_rect, 603, 491, 0.0, 4.5, m_pal, "m1", clear_rx=38, clear_ry=14, style="neutral")
    m2 = draw_pixel_mouth(arr, mouth_rect, 603, 491, 0.0, 4.5, m_pal, "m2", clear_rx=38, clear_ry=14, style="neutral")
    m3 = draw_pixel_mouth(arr, mouth_rect, 603, 491, 0.0, 4.5, m_pal, "m3", clear_rx=38, clear_ry=14, style="neutral")

    return {
        "freya_cornell_portrait": {
            "src_file": "freya_portrait.png",
            "base_size": (arr.shape[1], arr.shape[0]),
            "eye_rect": eye_rect,
            "mouth_rect": mouth_rect,
            "base_mouth_open": False,
            "blink": blink,
            "m0": None, "m1": m1, "m2": m2, "m3": m3,
            "preview_crop": (450, 330, 756, 540),
        }
    }


def build_sll():
    m_pal_sll = {
        "lip_dark": (146, 86, 86),
        "lip_soft": (192, 130, 124),
        "cavity":   (194, 120, 116),
        "tongue":   (236, 158, 146),
        "lip_hi":   (236, 188, 174),
        "scale_w":  1.22,
        "scale_h":  1.15,
    }

    specs = {}
    # 1) shuangluoluo_portrait (neutral)
    arr_n = load_rgba("shuangluoluo_portrait.png")
    eye_n = (530, 398, 298, 106)
    mouth_n = (640, 518, 86, 54)
    eyes_n = [
        {"cx": 592, "cy": 452, "rx": 52, "ry": 44, "lash_rx": 46, "angle_deg": 0.0,
         "lid_y_offset": 10.0, "arch_amp": 7.0, "arch_dir": 1.0, "lash_thick": 5.2, "crease_gap": 2.6, "is_left": True},
        {"cx": 760, "cy": 452, "rx": 52, "ry": 44, "lash_rx": 46, "angle_deg": 0.0,
         "lid_y_offset": 10.0, "arch_amp": 7.0, "arch_dir": 1.0, "lash_thick": 5.2, "crease_gap": 2.6, "is_left": False},
    ]
    blk_n = draw_pixel_blink(
        arr_n, eye_n, eyes_n, cell=5.0,
        hair_protect_fn=sll_hair_protect,
        lash_dark=(78, 48, 56),
        lash_soft=(146, 98, 98),
        crease_col=(196, 140, 130),
        shade_col=(234, 178, 168),
        lid_style="gentle",
    )
    specs["shuangluoluo_portrait"] = {
        "src_file": "shuangluoluo_portrait.png",
        "base_size": (arr_n.shape[1], arr_n.shape[0]),
        "eye_rect": eye_n,
        "mouth_rect": mouth_n,
        "base_mouth_open": False,
        "blink": blk_n,
        "m0": None,
        "m1": draw_pixel_mouth(arr_n, mouth_n, 681, 536, 0.0, 5.0, m_pal_sll, "m1", clear_rx=28, clear_ry=15, style="happy"),
        "m2": draw_pixel_mouth(arr_n, mouth_n, 681, 536, 0.0, 5.0, m_pal_sll, "m2", clear_rx=28, clear_ry=15, style="happy"),
        "m3": draw_pixel_mouth(arr_n, mouth_n, 681, 536, 0.0, 5.0, m_pal_sll, "m3", clear_rx=28, clear_ry=15, style="happy"),
        "preview_crop": (520, 385, 840, 588),
    }

    # 2) shuangluoluo_happy / sad / afraid
    eye_e = (544, 384, 306, 102)
    mouth_e = (646, 494, 102, 72)

    for key, fname, style, base_open, arch_dir, lid_style, extra_prot in [
        ("shuangluoluo_happy",  "shuangluoluo_happy.png",  "happy",  True,  -1.0, "gentle", None),
        ("shuangluoluo_sad",    "shuangluoluo_sad.png",    "sad",    False,  0.4, "sad",    None),
        ("shuangluoluo_afraid", "shuangluoluo_afraid.png", "afraid", True,   0.9, "sad",    sll_tear_protect),
    ]:
        arr = load_rgba(fname)
        eyes_e = [
            {"cx": 612, "cy": 436, "rx": 54, "ry": 44, "lash_rx": 48, "angle_deg": 0.0,
             "lid_y_offset": 9.0 if style != "happy" else 4.0,
             "arch_amp": 9.5 if style == "happy" else 5.5,
             "arch_dir": arch_dir, "lash_thick": 5.5, "crease_gap": 2.6, "is_left": True},
            {"cx": 782, "cy": 436, "rx": 54, "ry": 44, "lash_rx": 48, "angle_deg": 0.0,
             "lid_y_offset": 9.0 if style != "happy" else 4.0,
             "arch_amp": 9.5 if style == "happy" else 5.5,
             "arch_dir": arch_dir, "lash_thick": 5.5, "crease_gap": 2.6, "is_left": False},
        ]
        blk = draw_pixel_blink(
            arr, eye_e, eyes_e, cell=5.5,
            hair_protect_fn=sll_hair_protect,
            lash_dark=(78, 48, 56),
            lash_soft=(146, 98, 98),
            crease_col=(196, 140, 130),
            shade_col=(234, 178, 168),
            lid_style=lid_style,
            extra_protect_fn=extra_prot,
        )

        pal = dict(m_pal_sll)
        if style == "happy":
            # 原画超大笑嘴中心在 (697, 529)，宽 74 高 52 -> clear_rx=46, clear_ry=36 完整无痕清除！
            m0 = draw_pixel_mouth(arr, mouth_e, 697, 520, 0.0, 5.5, pal, "m0", clear_rx=46, clear_ry=36, clear_cy_offset=9, style="happy")
            m1 = draw_pixel_mouth(arr, mouth_e, 697, 516, 0.0, 5.5, pal, "m1", clear_rx=46, clear_ry=36, clear_cy_offset=13, style="happy")
            m2 = draw_pixel_mouth(arr, mouth_e, 697, 514, 0.0, 5.5, pal, "m2", clear_rx=46, clear_ry=36, clear_cy_offset=15, style="happy")
            m3 = None
        elif style == "afraid":
            # 原画紧张嘴宽 58 高 24 -> clear_rx=42, clear_ry=24 彻底清除左右嘴角黑边！
            m0 = draw_pixel_mouth(arr, mouth_e, 697, 523, 0.0, 5.5, pal, "m0", clear_rx=42, clear_ry=24, clear_cy_offset=2, style="sad")
            m1 = draw_pixel_mouth(arr, mouth_e, 697, 520, 0.0, 5.5, pal, "m1", clear_rx=42, clear_ry=24, clear_cy_offset=5, style="afraid")
            m2 = None
            m3 = draw_pixel_mouth(arr, mouth_e, 697, 517, 0.0, 5.5, pal, "m3", clear_rx=42, clear_ry=24, clear_cy_offset=8, style="afraid")
        else:  # sad
            m0 = None
            m1 = draw_pixel_mouth(arr, mouth_e, 697, 521, 0.0, 5.5, pal, "m1", clear_rx=32, clear_ry=18, style="sad")
            m2 = draw_pixel_mouth(arr, mouth_e, 697, 520, 0.0, 5.5, pal, "m2", clear_rx=32, clear_ry=18, style="sad")
            m3 = draw_pixel_mouth(arr, mouth_e, 697, 518, 0.0, 5.5, pal, "m3", clear_rx=32, clear_ry=18, style="sad")

        specs[key] = {
            "src_file": fname,
            "base_size": (arr.shape[1], arr.shape[0]),
            "eye_rect": eye_e,
            "mouth_rect": mouth_e,
            "base_mouth_open": base_open,
            "blink": blk,
            "m0": m0, "m1": m1, "m2": m2, "m3": m3,
            "preview_crop": (535, 375, 860, 575),
        }

    return specs


def build_siren_blink(arr_expr, arr_happy, eye_rect, style):
    """
    以原画师亲绘的闭眼态 siren_happy 作为眼周发丝与眼皮底子：
      - 完整保留当前表情（neutral / sad / afraid）原本的眉毛与发际线
      - 眼睛核心区域借用 siren_happy 已经画好的纯净粉白皮肤 + 100% 原画压眼紫发，
        擦除 siren_happy 向上弯的笑眼弧，重绘温柔向下微弯（或平直低垂）的闭合睫毛弧！
      - 彻底杜绝任何外眼角紫发被擦断或椭圆色块边界！
    """
    rx0, ry0, rw, rh = eye_rect
    patch = arr_expr[ry0:ry0 + rh, rx0:rx0 + rw].copy()
    h_patch = arr_happy[ry0:ry0 + rh, rx0:rx0 + rw]
    rgb = patch[:, :, :3].astype(np.float32)
    h_rgb = h_patch[:, :, :3].astype(np.float32)

    H_h, S_h, V_h = rgb_to_hsv_arr(h_patch[:, :, :3])
    # 从 siren_happy 拟合高纯度真实眼皮肤色
    skin_h = (h_patch[:, :, 3] > 220) & (V_h > 0.78) & (S_h < 0.25)
    skin_field = fit_skin_linear(h_patch, skin_h)

    yy, xx = np.mgrid[0:rh, 0:rw]
    cell = 2.5
    qxx = np.floor(xx / cell) * cell + cell * 0.5
    qyy = np.floor(yy / cell) * cell + cell * 0.5

    # 只在紧致眼眶内操作（不碰上方眉毛与外围紫发！）
    eyes = [
        {"cx": 254, "cy": 216, "rx": 26, "ry": 15 if style != "afraid" else 17, "lash_rx": 23, "angle_deg": -15.0, "is_left": True},
        {"cx": 348, "cy": 195, "rx": 27, "ry": 15 if style != "afraid" else 17, "lash_rx": 24, "angle_deg": -15.0, "is_left": False},
    ]

    # 识别 siren_happy 里原本的深紫黑笑眼睫毛及其外缘柔和抗锯齿（避开发丝，避免留下双层浅弧）
    hr = h_patch[:, :, 0].astype(np.int16)
    hg = h_patch[:, :, 1].astype(np.int16)
    hb = h_patch[:, :, 2].astype(np.int16)
    is_happy_hair = (H_h >= 210.0) & (H_h <= 278.0) & (S_h >= 0.14) & (V_h >= 0.42) & (hb > hg + 8)
    is_happy_lash = (V_h < 0.74) & (~is_happy_hair)

    for e in eyes:
        ecx = e["cx"] - rx0
        ecy = e["cy"] - ry0
        erx, ery = e["rx"], e["ry"]
        ang = math.radians(e["angle_deg"])
        ca, sa = math.cos(-ang), math.sin(-ang)
        dx = (xx - ecx) * ca - (yy - ecy) * sa
        dy = (xx - ecx) * sa + (yy - ecy) * ca
        qdx = (qxx - ecx) * ca - (qyy - ecy) * sa
        qdy = (qxx - ecx) * sa + (qyy - ecy) * ca

        ell = (dx / erx) ** 2 + (dy / ery) ** 2
        # 1) 在紧致眼眶内用 siren_happy 的真实皮肤/发丝替换当前表情的眼球
        w_eye = np.clip((1.08 - ell) / 0.25, 0.0, 1.0)
        # 眼眶内凡是 siren_happy 原笑眼睫毛的地方换成纯净眼皮肤色，发丝则 100% 保留原画！
        clean_base = np.where(is_happy_lash[:, :, None], skin_field, h_rgb)
        # 若原图是 afraid 睁大眼，下眼眶超出 happy 笑眼的部分也统一由 clean_base（皮肤）平滑覆写
        rgb = rgb * (1.0 - w_eye[:, :, None]) + clean_base * w_eye[:, :, None]

        # 2) 在干净眼皮上绘制自然闭合睫毛（受原画发丝保护，绝不切到刘海或鬓发！）
        span_rx = e["lash_rx"]
        xn = qdx / max(1.0, span_rx)
        in_x = np.abs(xn) <= 1.0
        arch = 2.6 if style != "sad" else 1.2
        is_left = e["is_left"]
        outer_t = np.clip((-xn if is_left else xn), 0.0, 1.0)
        wing = -cell * 0.45 * (outer_t ** 2.2) if style != "sad" else cell * 0.25 * (outer_t ** 2.0)

        y_lid = 1.5 + arch * np.cos(xn * math.pi * 0.5) + wing
        thick = 2.6 * (0.52 + 0.58 * np.cos(xn * math.pi * 0.5))
        dist = qdy - y_lid

        protect = is_happy_hair
        main_lash = in_x & (np.abs(dist) <= thick) & (~protect)
        soft_edge = in_x & (np.abs(dist) > thick) & (np.abs(dist) <= thick + cell * 0.45) & (~protect)
        under = in_x & (np.abs(xn) < 0.72) & (dist > thick + cell * 0.2) & (dist <= thick + cell * 0.9) & (~protect)
        crease = in_x & (np.abs(xn) < 0.56) & (np.abs(qdy - (y_lid - cell * 2.4)) <= cell * 0.42) & (~protect)

        rgb = blend_px(rgb, under.astype(np.float32) * 0.22, (214, 182, 198))
        rgb = blend_px(rgb, crease.astype(np.float32) * 0.30, (186, 150, 166))
        rgb = blend_px(rgb, soft_edge.astype(np.float32) * 0.48, (106, 86, 118))
        rgb = blend_px(rgb, main_lash.astype(np.float32) * 0.96, (42, 30, 56))

    out = patch.copy()
    out[:, :, :3] = np.clip(np.round(rgb), 0, 255).astype(np.uint8)
    return out


def build_siren():
    """塞壬 4 张表情（歪头 -15° 倾角，全身 100% 严格对齐！）。"""
    eye_rect = (216, 162, 168, 76)
    mouth_rect = (286, 236, 52, 42)
    arr_happy = load_rgba("siren_happy.png")

    m_pal = {
        "lip_dark": (132, 74, 94),
        "lip_soft": (178, 118, 136),
        "cavity":   (174, 102, 120),
        "tongue":   (226, 146, 162),
        "lip_hi":   (224, 186, 196),
        "scale_w":  1.32,
        "scale_h":  1.20,
    }

    specs = {}
    for key, fname, style, has_blink, base_open in [
        ("siren_portrait", "siren_portrait.png", "neutral", True,  False),
        ("siren_happy",    "siren_happy.png",    "happy",   False, True),
        ("siren_sad",      "siren_sad.png",      "sad",     True,  False),
        ("siren_afraid",   "siren_afraid.png",   "afraid",  True,  True),
    ]:
        arr = load_rgba(fname)
        blk = build_siren_blink(arr, arr_happy, eye_rect, style) if has_blink else None

        ang = -14.0
        if style == "happy":
            m0 = draw_pixel_mouth(arr, mouth_rect, 312, 255, ang, 2.5, m_pal, "m0", clear_rx=23, clear_ry=18, clear_cy_offset=3, style="happy")
            m1 = draw_pixel_mouth(arr, mouth_rect, 312, 253, ang, 2.5, m_pal, "m1", clear_rx=23, clear_ry=18, clear_cy_offset=5, style="happy")
            m2 = draw_pixel_mouth(arr, mouth_rect, 312, 253, ang, 2.5, m_pal, "m2", clear_rx=23, clear_ry=18, clear_cy_offset=5, style="happy")
            m3 = None
        elif style == "afraid":
            m0 = draw_pixel_mouth(arr, mouth_rect, 312, 256, ang, 2.5, m_pal, "m0", clear_rx=20, clear_ry=16, clear_cy_offset=2, style="sad")
            m1 = draw_pixel_mouth(arr, mouth_rect, 312, 255, ang, 2.5, m_pal, "m1", clear_rx=20, clear_ry=16, clear_cy_offset=3, style="afraid")
            m2 = None
            m3 = draw_pixel_mouth(arr, mouth_rect, 312, 254, ang, 2.5, m_pal, "m3", clear_rx=20, clear_ry=16, clear_cy_offset=4, style="afraid")
        else:  # neutral / sad
            m0 = None
            m1 = draw_pixel_mouth(arr, mouth_rect, 312, 255, ang, 2.5, m_pal, "m1", clear_rx=16, clear_ry=10, style=style)
            m2 = draw_pixel_mouth(arr, mouth_rect, 312, 255, ang, 2.5, m_pal, "m2", clear_rx=16, clear_ry=10, style=style)
            m3 = draw_pixel_mouth(arr, mouth_rect, 312, 255, ang, 2.5, m_pal, "m3", clear_rx=16, clear_ry=10, style=style)

        specs[key] = {
            "src_file": fname,
            "base_size": (arr.shape[1], arr.shape[0]),
            "eye_rect": eye_rect,
            "mouth_rect": mouth_rect,
            "base_mouth_open": base_open,
            "blink": blk,
            "m0": m0, "m1": m1, "m2": m2, "m3": m3,
            "preview_crop": (210, 155, 385, 285),
        }

    return specs


# =========================================================================
# 第四个角色：斯塔（star）—— 像素风，4x4 逻辑像素（探测：p=4 off=(0,0) pct_pure=1.0）
# =========================================================================
# 与前面三位（高清手绘）走不同分支：星是 AI 生成的像素风立绘，796x840 = 199x210 逻辑格，
# 每一格严格 4x4 纯色。所以闭眼与口型都在**逻辑格**上逐格绘制，再 4x4 最近邻放大，
# 颗粒度和原画 100% 同源（绝不在屏幕 1px 上画）。

STAR_CELL = 4
# 逻辑格矩形 (gx, gy, gw, gh)；乘 4 即原图像素（对称中心 gx = 100.5）
STAR_EYE_GRECT = (76, 71, 50, 16)     # gx=76..125, gy=71..86 -> 原像素 (304, 284, 200, 64)
STAR_MOUTH_GRECT = (92, 94, 18, 10)   # gx=92..109, gy=94..103 -> 原像素 (368, 376, 72, 40)

# 四态专属精准闭眼表：只画左眼 gx=78..94 共 17 列，右眼按 gx' = 201 - gx 镜像对齐
# 行范围：gy=72..84（13 行）。
#   ' ' = 保持原图不变（保护前景刘海、眉毛、鬓发与眼下粉红腮红）
#   '.' = 清除为该行原生眼皮肤色（含 afraid 冷紫灰恐惧阴影逐行平滑过渡）
#   'c' = 极淡双眼皮/上眼睑折痕
#   's' = 极柔抗锯齿过渡色
#   'm' = 睫毛中色调
#   '#' = 睫毛深紫黑核心色
STAR_BLINK_PATTERNS = {
    # 常态：优雅温柔的微下弯安详闭眼弧，外眼角柔收略扬，极淡双眼皮折痕
    "neutral": [
        "                 ",  # y=72 (眉毛与上眼睑不动)
        "                 ",  # y=73
        "......           ",  # y=74 (只清 gx=78..83 眼睑黑边，保护 gx>=84 原肤与刘海)
        "..............   ",  # y=75 (清 gx=78..91 上睫毛与内角残点，保护 gx>=92 刘海)
        "................ ",  # y=76
        "......ccccccc... ",  # y=77 (淡淡双眼皮折痕)
        "................ ",  # y=78
        "sm.............ms",  # y=79 (内外眼角柔起)
        ".m###ms...sm###m.",  # y=80 (柔弧两翼)
        "...m#########m...",  # y=81 (中段微下弯闭合主线)
        ".....ssmmmss.....",  # y=82 (极轻柔下缘阴影)
        "                 ",  # y=83
        "                 ",  # y=84
    ],
    # 开心：轻盈甜美的弯月笑眼弧（保护 gx=78, y=77..78 鬓发连贯性 + 保护 y>=83 腮红与斜纹）
    "happy": [
        "                 ",  # y=72
        "                 ",  # y=73
        "  ...........    ",  # y=74 (清 gx=80..90 高挑上睫毛)
        "...............  ",  # y=75 (清 gx=78..92 含内角小点)
        "................ ",  # y=76
        " .....sssssss... ",  # y=77 (保留 gx=78 鬓发，弯月拱顶抗锯齿)
        " ...m#######m... ",  # y=78 (保留 gx=78 鬓发，饱满轻盈弯月拱顶)
        "..m###ms.sm###m..",  # y=79 (笑眼弧两翼)
        ".m##s.......s##m.",  # y=80 (外眼角俏皮、内眼角温柔落点)
        "..s...........s..",  # y=81 (轻柔收尾)
        "................ ",  # y=82 (清原下眼线，y>=83 粉红腮红 100% 保留)
        "                 ",  # y=83
        "                 ",  # y=84
    ],
    # 委屈：楚楚可怜八字柔垂闭眼（呼应八字眉，保护 y<=75 眉毛与 y>=83 委屈腮红）
    "sad": [
        "                 ",  # y=72
        "                 ",  # y=73
        "                 ",  # y=74
        "                 ",  # y=75
        " ............... ",  # y=76 (清 gx=79..93)
        ".................",  # y=77 (清 gx=78..94)
        ".......cccccc....",  # y=78 (淡淡委屈上眼睑折痕)
        "...........sm##m.",  # y=79 (内眼角略高柔起)
        "......sm######ms.",  # y=80 (轻柔斜下闭眼主线)
        "..sm######ms.....",  # y=81 (外眼角柔垂)
        ".sm##ms..........",  # y=82 (细腻收尖并清原下眼线，y>=83 腮红 100% 保留)
        "                 ",  # y=83
        "                 ",  # y=84
    ],
    # 惊恐：冷紫灰恐惧阴影下的紧闭微蹙闭眼（连同 y=72..73 瞪大眼时的粗黑上眼眶一起清空，不留假粗眉！）
    "afraid": [
        "   ..........    ",  # y=72 (清 gx=81..90 瞪大眼上眶顶，保护 gx>=91 刘海与 gx<=80 额发)
        " .............   ",  # y=73 (清 gx=79..91 瞪大眼上眶，保护 gx>=92 刘海)
        "..............   ",  # y=74 (清 gx=78..91 眼眶顶，保护 gx>=92 刘海尖)
        "...............  ",  # y=75 (清 gx=78..92)
        "................ ",  # y=76 (清 gx=78..93)
        ".....cccccccc... ",  # y=77 (紧张微皱眼皮折痕)
        "................ ",  # y=78
        ".m##m........sm..",  # y=79 (外眼角紧收略绷、内侧微蹙)
        "..sm#########ms..",  # y=80 (紧闭利落主线)
        "....ssmmmmmss#s..",  # y=81 (内眼角微压紧感 + 柔和抗锯齿)
        "................ ",  # y=82 (原生冷紫灰阴影)
        "................ ",  # y=83 (冷紫灰 -> 暖肤 55/45 柔和过渡)
        "................ ",  # y=84 (冷紫灰 -> 暖肤 22/78 柔和过渡)
    ],
}


def _star_sym_mouth(half_rows):
    """输入 9 列左半边（gx=92..100），镜像成 18 列严格对称口型（中心 gx=100.5）。"""
    return [r + r[::-1] for r in half_rows]


# 四态专属精准口型表（18 列 x 10 行，gx=92..109, gy=94..103）
#   ' ' = 保持原图不变（最外圈零差异安全边）
#   '.' = 该图嘴周真实肤色
#   '#' = 上唇核心深红褐
#   'r' = 唇角/侧边柔红褐
#   's' = 下唇柔粉唇缘（通透水润收边，无死黑方块感）
#   'd' = 口腔上腔暗红
#   'o' = 珊瑚粉舌/口腔亮色
#   'w' = 洁白上牙高光
#   '_' = 下唇淡淡肤色微影
STAR_MOUTH_PATTERNS = {
    # neutral (star_portrait: 原图 y=98 温柔水平闭口)
    "neutral_m1": _star_sym_mouth([
        "         ",  # y=94
        " ........",  # y=95
        " ........",  # y=96
        " .....r##",  # y=97
        " .....roo",  # y=98
        " ......ss",  # y=99
        " ......._",  # y=100
        " ........",  # y=101
        " ........",  # y=102
        "         ",  # y=103
    ]),
    "neutral_m2": _star_sym_mouth([
        "         ",  # y=94
        " ........",  # y=95
        " .....r##",  # y=96
        " ....#ddd",  # y=97
        " ....rooo",  # y=98
        " .....sss",  # y=99
        " ......__",  # y=100
        " ........",  # y=101
        " ........",  # y=102
        "         ",  # y=103
    ]),
    "neutral_m3": _star_sym_mouth([
        "         ",  # y=94
        " ........",  # y=95
        " ....r###",  # y=96
        " ...#dwww",  # y=97
        " ...#dddd",  # y=98
        " ...roooo",  # y=99
        " ....sooo",  # y=100
        " .....sss",  # y=101
        " ......__",  # y=102
        "         ",  # y=103
    ]),

    # happy (star_happy: 原图 y=96..99 甜美上扬闭口微笑)
    "happy_m1": _star_sym_mouth([
        "         ",  # y=94
        " ........",  # y=95
        " ...s....",  # y=96
        " ....r###",  # y=97
        " .....roo",  # y=98
        " ......ss",  # y=99
        " ......._",  # y=100
        " ........",  # y=101
        " ........",  # y=102
        "         ",  # y=103
    ]),
    "happy_m2": _star_sym_mouth([
        "         ",  # y=94
        " ........",  # y=95
        " ...r....",  # y=96
        " ....####",  # y=97
        " ....#dww",  # y=98
        " .....roo",  # y=99
        " ......ss",  # y=100
        " ......._",  # y=101
        " ........",  # y=102
        "         ",  # y=103
    ]),
    "happy_m3": _star_sym_mouth([
        "         ",  # y=94
        " ........",  # y=95
        " ..r.....",  # y=96
        " ...#####",  # y=97
        " ...#dwww",  # y=98
        " ....rdoo",  # y=99
        " .....soo",  # y=100
        " ......ss",  # y=101
        " ......._",  # y=102
        "         ",  # y=103
    ]),

    # sad (star_sad: 原图 y=97..99 委屈倒弧撇嘴)
    "sad_m1": _star_sym_mouth([
        "         ",  # y=94
        " ........",  # y=95
        " ........",  # y=96
        " ......r#",  # y=97
        " .....rdo",  # y=98
        " ....rsss",  # y=99
        " ........",  # y=100
        " ........",  # y=101
        " ........",  # y=102
        "         ",  # y=103
    ]),
    "sad_m2": _star_sym_mouth([
        "         ",  # y=94
        " ........",  # y=95
        " ......r#",  # y=96
        " .....#dd",  # y=97
        " ....rdoo",  # y=98
        " ....rsss",  # y=99
        " ......__",  # y=100
        " ........",  # y=101
        " ........",  # y=102
        "         ",  # y=103
    ]),
    "sad_m3": _star_sym_mouth([
        "         ",  # y=94
        " ........",  # y=95
        " .....r##",  # y=96
        " ....#ddd",  # y=97
        " ....rdoo",  # y=98
        " ....rooo",  # y=99
        " .....sss",  # y=100
        " ......__",  # y=101
        " ........",  # y=102
        "         ",  # y=103
    ]),

    # afraid (star_afraid: 原图 y=95..102 超大惊呼口 -> m3 复用原图，精绘 m0/m1/m2)
    "afraid_m0": _star_sym_mouth([
        "         ",  # y=94
        " ........",  # y=95
        " ........",  # y=96
        " .....r##",  # y=97
        " ....rs_.",  # y=98
        " ......._",  # y=99
        " ........",  # y=100
        " ........",  # y=101
        " ........",  # y=102
        "         ",  # y=103
    ]),
    "afraid_m1": _star_sym_mouth([
        "         ",  # y=94
        " ........",  # y=95
        " ........",  # y=96
        " ......r#",  # y=97
        " .....#dd",  # y=98
        " .....roo",  # y=99
        " ......ss",  # y=100
        " ......._",  # y=101
        " ........",  # y=102
        "         ",  # y=103
    ]),
    "afraid_m2": _star_sym_mouth([
        "         ",  # y=94
        " ........",  # y=95
        " .....r##",  # y=96
        " ....#ddd",  # y=97
        " ....#ddo",  # y=98
        " ....rdoo",  # y=99
        " .....soo",  # y=100
        " ......ss",  # y=101
        " ......._",  # y=102
        "         ",  # y=103
    ]),
}


def _star_blend(a, b, t):
    return tuple(int(round(a[i] * (1.0 - t) + b[i] * t)) for i in range(3))


def _star_set_cell(out, gx0, gy0, gx, gy, color):
    ly = (gy - gy0) * STAR_CELL
    lx = (gx - gx0) * STAR_CELL
    out[ly:ly + STAR_CELL, lx:lx + STAR_CELL, :3] = color


def _star_row_skin(arr, style, gy):
    """按行取该图鼻梁中轴（gx=97..103）真实眼皮肤色，保留 afraid 紫灰恐惧阴影渐变。"""
    if style == "afraid":
        cold = np.median(arr[78 * STAR_CELL + 2, 97 * STAR_CELL + 2:104 * STAR_CELL + 2:STAR_CELL, :3], axis=0).astype(np.float32)
        warm = np.median(arr[84 * STAR_CELL + 2, 97 * STAR_CELL + 2:104 * STAR_CELL + 2:STAR_CELL, :3], axis=0).astype(np.float32)
        if gy <= 81:
            sy = max(76, gy)
            return np.median(arr[sy * STAR_CELL + 2, 97 * STAR_CELL + 2:104 * STAR_CELL + 2:STAR_CELL, :3], axis=0).astype(np.float32)
        if gy == 82:
            return cold * 0.85 + warm * 0.15
        if gy == 83:
            return cold * 0.55 + warm * 0.45
        return cold * 0.22 + warm * 0.78

    if style == "sad" and gy >= 81:
        base = np.median(arr[78 * STAR_CELL + 2, 97 * STAR_CELL + 2:104 * STAR_CELL + 2:STAR_CELL, :3], axis=0).astype(np.float32)
        if gy == 82:
            low = np.median(arr[82 * STAR_CELL + 2, 97 * STAR_CELL + 2:104 * STAR_CELL + 2:STAR_CELL, :3], axis=0).astype(np.float32)
            return base * 0.72 + low * 0.28
        return base

    sy = 78 if gy < 76 else min(gy, 82)
    return np.median(arr[sy * STAR_CELL + 2, 97 * STAR_CELL + 2:104 * STAR_CELL + 2:STAR_CELL, :3], axis=0).astype(np.float32)


def build_star_blink(arr, style):
    """原图 1:1 裁切 + 四态专属 4x4 逻辑像素精绘闭眼（四边与原图 0 差异）。"""
    gx0, gy0, gw, gh = STAR_EYE_GRECT
    out = arr[gy0 * STAR_CELL:(gy0 + gh) * STAR_CELL,
              gx0 * STAR_CELL:(gx0 + gw) * STAR_CELL].copy()
    pat = STAR_BLINK_PATTERNS[style]
    lash_dark = (30, 22, 31) if style != "afraid" else (28, 22, 34)
    crease_tint = (155, 118, 122) if style != "afraid" else (120, 108, 134)
    crease_alpha = 0.17 if style != "afraid" else 0.24

    for ri, row in enumerate(pat):
        gy = 72 + ri
        skin = _star_row_skin(arr, style, gy)
        cmap = {
            ".": tuple(int(round(v)) for v in skin),
            "c": _star_blend(skin, crease_tint, crease_alpha),
            "s": _star_blend(skin, lash_dark, 0.24),
            "m": _star_blend(skin, lash_dark, 0.62),
            "#": lash_dark,
        }
        assert len(row) == 17, "star blink row %d len %d != 17" % (ri, len(row))
        for ci, ch in enumerate(row):
            if ch == " ":
                continue
            gx_l = 78 + ci
            gx_r = 201 - gx_l
            col = cmap[ch]
            _star_set_cell(out, gx0, gy0, gx_l, gy, col)
            _star_set_cell(out, gx0, gy0, gx_r, gy, col)

    # 边界零差异断言：防止任何方块接缝溢出
    orig = arr[gy0 * STAR_CELL:(gy0 + gh) * STAR_CELL,
               gx0 * STAR_CELL:(gx0 + gw) * STAR_CELL]
    assert np.array_equal(out[0, :], orig[0, :]) and np.array_equal(out[-1, :], orig[-1, :]), "star blink top/bot border diff"
    assert np.array_equal(out[:, 0], orig[:, 0]) and np.array_equal(out[:, -1], orig[:, -1]), "star blink left/right border diff"
    return out


def build_star_mouth(arr, pattern):
    """原图 1:1 裁切 + 四态专属 4x4 逻辑像素精绘口型（四边与原图 0 差异）。"""
    gx0, gy0, gw, gh = STAR_MOUTH_GRECT
    out = arr[gy0 * STAR_CELL:(gy0 + gh) * STAR_CELL,
              gx0 * STAR_CELL:(gx0 + gw) * STAR_CELL].copy()
    border = np.concatenate([
        out[2, 2::STAR_CELL, :3],
        out[(gh - 1) * STAR_CELL + 2, 2::STAR_CELL, :3],
    ], axis=0)
    local_skin = tuple(int(round(v)) for v in np.median(border, axis=0))
    cmap = {
        ".": local_skin,
        "#": (98, 56, 62),
        "r": _star_blend(local_skin, (118, 66, 72), 0.62),
        "s": _star_blend(local_skin, (166, 98, 106), 0.48),
        "d": (136, 56, 74),
        "o": (228, 128, 144),
        "w": (251, 244, 240),
        "_": _star_blend(local_skin, (194, 142, 134), 0.30),
    }
    assert len(pattern) == gh, "star mouth pattern rows %d != %d" % (len(pattern), gh)
    for ly, row in enumerate(pattern):
        assert len(row) == gw, "star mouth pattern row %d cols %d != %d" % (ly, len(row), gw)
        for lx, ch in enumerate(row):
            if ch == " ":
                continue
            _star_set_cell(out, gx0, gy0, gx0 + lx, gy0 + ly, cmap[ch])

    orig = arr[gy0 * STAR_CELL:(gy0 + gh) * STAR_CELL,
               gx0 * STAR_CELL:(gx0 + gw) * STAR_CELL]
    assert np.array_equal(out[0, :], orig[0, :]) and np.array_equal(out[-1, :], orig[-1, :]), "star mouth top/bot border diff"
    assert np.array_equal(out[:, 0], orig[:, 0]) and np.array_equal(out[:, -1], orig[:, -1]), "star mouth left/right border diff"
    return out


def build_star():
    """斯塔 4 张表情的闭眼 + 口型补丁（像素风 4x4 逻辑网格）。"""
    specs = {}
    for key, fname, style, has_blink, base_open in [
        ("star_portrait", "star_portrait.png", "neutral", True,  False),
        ("star_happy",    "star_happy.png",    "happy",   True,  False),
        ("star_sad",      "star_sad.png",      "sad",     True,  False),
        ("star_afraid",   "star_afraid.png",   "afraid",  True,  True),
    ]:
        arr = load_rgba(fname)
        blk = build_star_blink(arr, style)
        if base_open:
            # star_afraid 原图本身是超大惊呼口（m3），因此精绘 m0/m1/m2，m3 复用原图
            m0 = build_star_mouth(arr, STAR_MOUTH_PATTERNS[f"{style}_m0"])
            m1 = build_star_mouth(arr, STAR_MOUTH_PATTERNS[f"{style}_m1"])
            m2 = build_star_mouth(arr, STAR_MOUTH_PATTERNS[f"{style}_m2"])
            m3 = None
        else:
            m0 = None
            m1 = build_star_mouth(arr, STAR_MOUTH_PATTERNS[f"{style}_m1"])
            m2 = build_star_mouth(arr, STAR_MOUTH_PATTERNS[f"{style}_m2"])
            m3 = build_star_mouth(arr, STAR_MOUTH_PATTERNS[f"{style}_m3"])

        ex, ey, ew, eh = (STAR_EYE_GRECT[0] * STAR_CELL, STAR_EYE_GRECT[1] * STAR_CELL,
                          STAR_EYE_GRECT[2] * STAR_CELL, STAR_EYE_GRECT[3] * STAR_CELL)
        mx, my, mw, mh = (STAR_MOUTH_GRECT[0] * STAR_CELL, STAR_MOUTH_GRECT[1] * STAR_CELL,
                          STAR_MOUTH_GRECT[2] * STAR_CELL, STAR_MOUTH_GRECT[3] * STAR_CELL)
        assert ex >= 0 and ey >= 0 and ex + ew <= arr.shape[1] and ey + eh <= arr.shape[0]
        assert mx >= 0 and my >= 0 and mx + mw <= arr.shape[1] and my + mh <= arr.shape[0]

        specs[key] = {
            "src_file": fname,
            "base_size": (arr.shape[1], arr.shape[0]),
            "eye_rect": (ex, ey, ew, eh),
            "mouth_rect": (mx, my, mw, mh),
            "base_mouth_open": base_open,
            "blink": blk,
            "m0": m0, "m1": m1, "m2": m2, "m3": m3,
            "preview_crop": (260, 240, 540, 460),
        }
    return specs


# =========================================================================
# 打包图集 + 预览拼图 + C# 坐标表自动生成
# =========================================================================

def pack_atlas(patches, max_w=768):
    pad = 2
    x, y, row_h = pad, pad, 0
    placements = {}
    items = sorted(patches.items(), key=lambda kv: (-kv[1].shape[0], -kv[1].shape[1], kv[0]))
    for name, arr in items:
        h, w = arr.shape[:2]
        if x + w + pad > max_w and x > pad:
            x = pad
            y += row_h + pad
            row_h = 0
        placements[name] = (x, y, w, h)
        x += w + pad
        if h > row_h:
            row_h = h
    atlas_w = max(px + pw + pad for px, py, pw, ph in placements.values())
    atlas_h = y + row_h + pad
    atlas = np.zeros((atlas_h, atlas_w, 4), dtype=np.uint8)
    for name, arr in patches.items():
        px, py, pw, ph = placements[name]
        atlas[py:py + ph, px:px + pw] = arr
    return atlas, placements


def save_preview(char_name, specs, preview_dir, scale=2):
    os.makedirs(preview_dir, exist_ok=True)
    try:
        font = ImageFont.truetype("C:/Windows/Fonts/consola.ttf", 14)
    except Exception:
        font = ImageFont.load_default()

    rows = []
    for sp_key, info in specs.items():
        full = load_rgba(info["src_file"])
        fx0, fy0, fx1, fy1 = info["preview_crop"]
        cw, ch = (fx1 - fx0) * scale, (fy1 - fy0) * scale
        ex, ey, ew, eh = info["eye_rect"]
        mx, my, mw, mh = info["mouth_rect"]

        cells = [("base", full.copy())]
        if info["blink"] is not None:
            c = full.copy()
            c[ey:ey + eh, ex:ex + ew] = info["blink"]
            cells.append(("blink", c))
        else:
            cells.append(("(no blink)", full.copy()))

        for mtag in ("m0", "m1", "m2", "m3"):
            mp = info[mtag]
            if mp is None:
                continue
            c = full.copy()
            c[my:my + mh, mx:mx + mw] = mp
            cells.append((mtag, c))

        row = Image.new("RGB", (len(cells) * (cw + 6) + 6, ch + 26), (18, 18, 24))
        d = ImageDraw.Draw(row)
        for idx, (lbl, comp) in enumerate(cells):
            crop = Image.fromarray(comp[fy0:fy1, fx0:fx1], "RGBA").convert("RGB")
            crop = crop.resize((cw, ch), Image.NEAREST)
            ox = 6 + idx * (cw + 6)
            row.paste(crop, (ox, 22))
            d.text((ox + 4, 3), f"{sp_key} : {lbl}", fill=(255, 228, 130), font=font)
        rows.append(row)

    max_w = max(r.width for r in rows)
    sheet = Image.new("RGB", (max_w, sum(r.height for r in rows) + 8), (12, 12, 16))
    yy = 4
    for r in rows:
        sheet.paste(r, (0, yy))
        yy += r.height
    out_p = os.path.join(preview_dir, f"preview_{char_name}.png")
    sheet.save(out_p, "PNG")
    return out_p


def write_cs_atlas(all_groups):
    lines = [
        "// <auto-generated> 由 art/gen_portrait_anim.py 自动生成，请勿手改坐标。",
        "namespace DeepSpacePawn",
        "{",
        "    internal readonly struct PatchRect",
        "    {",
        "        internal readonly int X, Y, W, H;",
        "        internal bool Valid { get { return W > 0 && H > 0; } }",
        "        internal PatchRect(int x, int y, int w, int h) { X = x; Y = y; W = w; H = h; }",
        "    }",
        "",
        "    internal sealed class PortraitAnimSpec",
        "    {",
        "        internal readonly string SpriteKey;",
        "        internal readonly string AtlasKey;",
        "        internal readonly int BaseW, BaseH;",
        "        internal readonly int EyeDstX, EyeDstY;",
        "        internal readonly PatchRect Blink;",
        "        internal readonly int MouthDstX, MouthDstY;",
        "        internal readonly bool BaseMouthOpen;",
        "        internal readonly PatchRect M0, M1, M2, M3;",
        "",
        "        internal PortraitAnimSpec(",
        "            string spriteKey, string atlasKey, int baseW, int baseH,",
        "            int eyeDstX, int eyeDstY, PatchRect blink,",
        "            int mouthDstX, int mouthDstY, bool baseMouthOpen,",
        "            PatchRect m0, PatchRect m1, PatchRect m2, PatchRect m3)",
        "        {",
        "            SpriteKey = spriteKey; AtlasKey = atlasKey; BaseW = baseW; BaseH = baseH;",
        "            EyeDstX = eyeDstX; EyeDstY = eyeDstY; Blink = blink;",
        "            MouthDstX = mouthDstX; MouthDstY = mouthDstY; BaseMouthOpen = baseMouthOpen;",
        "            M0 = m0; M1 = m1; M2 = m2; M3 = m3;",
        "        }",
        "    }",
        "",
        "    internal static class DspPortraitAnimAtlas",
        "    {",
        "        internal static readonly PortraitAnimSpec[] Specs =",
        "        {",
    ]
    for atlas_key, atlas_h, placements, specs in all_groups:
        def rect_expr(k):
            if k not in placements:
                return "default(PatchRect)"
            sx, sy_top, w, h = placements[k]
            sy_u = atlas_h - sy_top - h
            return f"new PatchRect({sx}, {sy_u}, {w}, {h})"

        for sp_key, info in specs.items():
            bw, bh = info["base_size"]
            ex, ey_top, ew, eh = info["eye_rect"]
            mx, my_top, mw, mh = info["mouth_rect"]
            ey_u = bh - ey_top - eh
            my_u = bh - my_top - mh
            lines.append(
                f'            new PortraitAnimSpec("{sp_key}", "{atlas_key}", {bw}, {bh}, '
                f'{ex}, {ey_u}, {rect_expr(sp_key + "_blink")}, '
                f'{mx}, {my_u}, {"true" if info["base_mouth_open"] else "false"}, '
                f'{rect_expr(sp_key + "_m0")}, {rect_expr(sp_key + "_m1")}, '
                f'{rect_expr(sp_key + "_m2")}, {rect_expr(sp_key + "_m3")}),'
            )
    lines += [
        "        };",
        "    }",
        "}",
        "",
    ]
    with open(OUT_CS, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--preview", default=r"D:\0深空当铺模组开发\缓存文件夹\face-inspect\prev_v2")
    ap.add_argument("--write", action="store_true", help="写出 Textures/anim_*.png 与 src/DspPortraitAnimAtlas.cs")
    args = ap.parse_args()

    groups = [
        ("freya", "anim_freya", build_freya(), 2),
        ("sll",   "anim_sll",   build_sll(),   2),
        ("siren", "anim_siren", build_siren(), 3),
        ("star",  "anim_star",  build_star(),  2),
    ]

    cs_groups = []
    for char_name, atlas_key, specs, sc in groups:
        prev = save_preview(char_name, specs, args.preview, scale=sc)
        patches = {}
        for sp_key, info in specs.items():
            if info["blink"] is not None:
                patches[f"{sp_key}_blink"] = info["blink"]
            for mtag in ("m0", "m1", "m2", "m3"):
                if info[mtag] is not None:
                    patches[f"{sp_key}_{mtag}"] = info[mtag]
        atlas, placements = pack_atlas(patches)
        cs_groups.append((atlas_key, atlas.shape[0], placements, specs))
        print(f"{char_name:6s} preview={prev}  atlas={atlas.shape[1]}x{atlas.shape[0]}  patches={len(patches)}")
        if args.write:
            out_png = os.path.join(TEX_DIR, atlas_key + ".png")
            Image.fromarray(atlas, "RGBA").save(out_png, "PNG", optimize=True)
            print(f"  -> {out_png} ({os.path.getsize(out_png)/1024:.1f} KB)")

    if args.write:
        write_cs_atlas(cs_groups)
        print(f"Wrote {OUT_CS}")


if __name__ == "__main__":
    main()
