# -*- coding: utf-8 -*-
"""斯塔相关美术资产：革命军信物图标（32x32 像素风，硬边，无抗锯齿）。

产物：Textures/Items/star_rev_token.png
风格与项目其它物品图标一致：透明底、纯色块、边缘不羽化（游戏内 Point 采样）。
"""
import os

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
OUT = os.path.join(ROOT, "Textures", "Items", "star_rev_token.png")

S = 32
# 与星立绘同源的配色
METAL_DARK = (58, 62, 74, 255)
METAL = (108, 114, 128, 255)
METAL_LIGHT = (162, 170, 184, 255)
GOLD_DARK = (138, 96, 32, 255)
GOLD = (214, 168, 62, 255)
GOLD_LIGHT = (246, 216, 128, 255)
EMBER = (206, 74, 48, 255)
CLEAR = (0, 0, 0, 0)


def px(img, x, y, color):
    if 0 <= x < S and 0 <= y < S:
        img.putpixel((x, y), color)


def rect(img, x0, y0, x1, y1, color):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            px(img, x, y, color)


def main():
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    img = Image.new("RGBA", (S, S), CLEAR)

    # 八边形压铸牌：外金边 + 内金属面
    octagon = [
        (11, 3), (20, 3),
        (27, 10), (27, 21),
        (20, 28), (11, 28),
        (4, 21), (4, 10),
    ]
    # 中心扫描填色：按到中心的归一化距离分三圈
    for y in range(S):
        for x in range(S):
            dx = (x + 0.5 - 16.0) / 11.5
            dy = (y + 0.5 - 15.5) / 12.5
            d = max(abs(dx), abs(dy)) * 0.55 + (dx * dx + dy * dy) ** 0.5 * 0.45
            if d > 1.0:
                continue
            if d > 0.86:
                col = GOLD_DARK
            elif d > 0.76:
                col = GOLD
            elif d > 0.2:
                col = METAL if (x + y) % 7 else METAL_DARK
            else:
                col = METAL_LIGHT if (x * 3 + y * 5) % 11 else METAL
            img.putpixel((x, y), col)

    # 外圈受光高光（左上）与压暗（右下），做出压铸浮雕感
    for i in range(6):
        px(img, 6 + i, 8 + i // 2, GOLD_LIGHT)
        px(img, 25 - i, 24 - i // 2, GOLD_DARK)

    # 中心徽记：一把断成两截的锁链横穿（革命军标志性的"断链"）
    chain = [(7, 19), (8, 18), (9, 18), (10, 19), (11, 20), (12, 20), (13, 21)]
    for (x, y) in chain:
        rect(img, x, y, x + 1, y + 1, GOLD_LIGHT if x < 12 else GOLD)
    # 断口
    rect(img, 14, 20, 15, 22, CLEAR)
    chain2 = [(17, 22), (18, 21), (19, 21), (20, 20), (21, 19), (22, 19), (23, 18)]
    for (x, y) in chain2:
        rect(img, x, y, x + 1, y + 1, GOLD if x > 19 else GOLD_LIGHT)

    # 断口上方一小簇火苗（革命军的"点燃"意象）
    flame = [
        (16, 9), (15, 10), (17, 10), (14, 11), (18, 11),
        (14, 12), (18, 12), (15, 13), (16, 13), (17, 13),
        (15, 14), (16, 14), (17, 14),
    ]
    for (x, y) in flame:
        px(img, x, y, EMBER)
    px(img, 16, 11, GOLD_LIGHT)
    px(img, 16, 12, GOLD_LIGHT)

    img.save(OUT, "PNG", optimize=True)
    print("wrote %s (%dx%d, %d bytes)" % (OUT, S, S, os.path.getsize(OUT)))


if __name__ == "__main__":
    main()
