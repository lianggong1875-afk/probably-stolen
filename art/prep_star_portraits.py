# -*- coding: utf-8 -*-
"""斯塔（star）四态立绘预处理：统一构图裁切 + 透明边颜色扩散。

一、为什么要裁（对齐现有三位角色的规格）
  项目立绘一律走 src/FreyaPortrait.cs：ppu = tex.height / 1.54、pivot = (0.5, 0.657)，
  所以「世界高度恒为 1.54」自动成立，真正要手工对齐的是**画面构图**：
    · 锚点行 = 画布顶部往下 34.3%（pivot 0.657 的反面）必须落在眼睛附近；
    · 头部（发顶→下巴）占画布高度 39%~42%（塞壬 39%、芙蕾雅 42%）。
  现有三张实测：
    freya_portrait  1195x1001  眼位 0.354  头占比 42%
    sll_*           1388x1048  眼位 0.380
    siren_*          656x 599  眼位 0.270
  星原图 796x988 是「到腰下+双手叉腰」的长构图：眼位 0.314、头占比 33%，
  直接落盘会比塞壬/芙蕾雅小一圈、脸也偏上。裁到 796x840 之后：
    眼位 0.369、头占比 39.3%、锚点行在眼睛上方 22px —— 与现有角色同档。

二、为什么要做透明边颜色扩散（经验库 08-立绘接入 §四·①）
  原图透明像素里残留绿幕色 (9,248,4)，alpha=0 但 RGB 不为 0；纹理采样在硬边处
  会取到这些颜色，边缘泛绿。对 alpha=0 的像素做"最近不透明像素颜色扩散"，
  alpha 一个都不改。

原画只读：只读 art/source/star/*.png，产物写 Textures/star_*.png。
"""
import os
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
MOD = os.path.dirname(HERE)
SRC = os.path.join(HERE, "source", "star")
DST = os.path.join(MOD, "Textures")

# 统一画布：四张同尺寸，切表情才不跳（世界高度 1.54，宽 = 796/840*1.54 = 1.459）
CROP = (0, 0, 796, 840)

# 眼睛中心行（原图坐标系），用来校验锚点是否落在眼睛附近
EYE_ROW = 312
FACE_TOP = 95     # 发顶
CHIN_ROW = 425    # 下巴

# 原始文件 -> 目标 sprite 名。映射依据见 docs/DESIGN-STAR.md：
#   平直中性脸 = 默认；微笑 = 成交后高兴；垂眼带泪 = 空手离开失落；瞪眼张口 = 被枪指害怕。
JOBS = [
    ("4_plain.png", "star_portrait.png"),
    ("1_smile.png", "star_happy.png"),
    ("2_sad.png", "star_sad.png"),
    ("3_afraid.png", "star_afraid.png"),
]


def _shift(arr, dy, dx, fill=0):
    """边界安全平移（不用 np.roll，避免右边界内容环绕到左边界污染扩散结果）。"""
    out = np.full_like(arr, fill)
    h, w = arr.shape[:2]
    out[max(0, dy):h + min(0, dy), max(0, dx):w + min(0, dx)] = \
        arr[max(0, -dy):h + min(0, -dy), max(0, -dx):w + min(0, -dx)]
    return out


def diffuse_transparent_rgb(rgba, rounds=512):
    """把 alpha=0 像素的 RGB 逐圈替换为邻域不透明像素的颜色（alpha 保持不变）。"""
    rgba = rgba.copy()
    rgb = rgba[:, :, :3].astype(np.int32)
    alpha = rgba[:, :, 3]
    filled = alpha > 0
    if not filled.any():
        return rgba
    for _ in range(rounds):
        if filled.all():
            break
        acc = np.zeros_like(rgb, dtype=np.int32)
        cnt = np.zeros(alpha.shape, dtype=np.int32)
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            sh_f = _shift(filled, dy, dx, False).astype(np.int32)
            sh_rgb = _shift(rgb, dy, dx, 0)
            acc += sh_rgb * sh_f[:, :, None]
            cnt += sh_f
        grow = (~filled) & (cnt > 0)
        if not grow.any():
            break
        avg = acc[grow] // cnt[grow][:, None]
        rgb[grow] = avg
        filled = filled | grow
        rgba[:, :, :3] = rgb.astype(np.uint8)
    left = int((~filled).sum())
    if left:
        raise SystemExit("transparent RGB diffusion incomplete: %d px still unfilled" % left)
    return rgba


def check_canvas(w, h):
    pivot_row = int(round((1.0 - 0.657) * h))
    face = CHIN_ROW - FACE_TOP
    print("    canvas %dx%d  world=%.3fx1.54  pivot_row=%d  eye_row=%d (%+.0fpx)"
          % (w, h, w / float(h) * 1.54, pivot_row, EYE_ROW, pivot_row - EYE_ROW))
    print("    face_ratio=%.3f  eye_ratio=%.3f" % (face / float(h), EYE_ROW / float(h)))
    if not (0.34 <= face / float(h) <= 0.44):
        raise SystemExit("face ratio out of range: %.3f" % (face / float(h)))
    if not (0.24 <= EYE_ROW / float(h) <= 0.40):
        raise SystemExit("eye ratio out of range: %.3f" % (EYE_ROW / float(h)))


def main():
    write = "--write" in sys.argv
    sizes = set()
    for src_name, dst_name in JOBS:
        p = os.path.join(SRC, src_name)
        if not os.path.exists(p):
            raise SystemExit("missing source: " + p)
        im = Image.open(p).convert("RGBA")
        cropped = im.crop(CROP)
        sizes.add(cropped.size)
        arr = np.array(cropped)
        before = tuple(int(v) for v in arr[0, 0][:3])
        arr2 = diffuse_transparent_rgb(arr)
        out = Image.fromarray(arr2, "RGBA")
        print("%-14s %s -> crop %s -> %s" % (src_name, im.size, cropped.size, dst_name))
        check_canvas(*cropped.size)
        print("    corner_rgb %s -> %s" % (before, tuple(int(v) for v in arr2[0, 0][:3])))
        if write:
            out.save(os.path.join(DST, dst_name), optimize=True)
    if len(sizes) != 1:
        raise SystemExit("differential portraits have different canvas sizes: %s" % (sizes,))
    if not write:
        print("(preview only, pass --write to save into Textures/)")


if __name__ == "__main__":
    main()
