#!/usr/bin/env python3
"""首批占位图标生成器（一次性可抛弃资产，美术方向待用户评审、可推翻重来）。

用法: python3 Tools/Art/gen_placeholder_icons.py
输出: Assets/Art/Placeholder/*.png (256x256, 透明底)
风格: 协议色块底形 + 白色轮廓符号。推翻时删目录重跑/换脚本即可，
模拟代码不引用文件名，表现层经 Assets/Game/ArtMap.cs 映射。
"""
import math
from pathlib import Path
from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parents[2] / "Assets" / "Art" / "Placeholder"
S = 256
# 提案色（待评审）：共生绿 / 方舟橙 / 观测青紫 / 敌人灰红
COLORS = {"sym": (62, 160, 84), "ark": (224, 122, 42), "obs": (84, 110, 220), "enemy": (150, 60, 66)}
WHITE = (255, 255, 255, 255)

def base(kind):
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = COLORS[kind] + (255,)
    if kind == "sym":      # 圆角叶形
        d.rounded_rectangle([28, 28, 228, 228], 70, fill=c)
    elif kind == "ark":    # 方形装甲
        d.rounded_rectangle([28, 28, 228, 228], 18, fill=c)
    elif kind == "obs":    # 菱形
        d.polygon([(128, 16), (240, 128), (128, 240), (16, 128)], fill=c)
    else:                  # 敌人倒三角
        d.polygon([(128, 238), (18, 42), (238, 42)], fill=c)
    return img, d

def gear(d, cx=128, cy=128, r=52, teeth=8):
    for i in range(teeth):
        a = i * math.pi * 2 / teeth
        x, y = cx + (r + 18) * math.cos(a), cy + (r + 18) * math.sin(a)
        d.ellipse([x - 16, y - 16, x + 16, y + 16], fill=WHITE)
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=WHITE)
    d.ellipse([cx - 22, cy - 22, cx + 22, cy + 22], fill=(0, 0, 0, 0))

def leaf(d):
    d.polygon([(128, 48), (188, 128), (128, 208), (68, 128)], fill=WHITE)
    d.line([(128, 60), (128, 196)], fill=(62, 160, 84, 255), width=10)

ICONS = {}
def icon(name, kind, draw):
    ICONS[name] = (kind, draw)

icon("sym_amp", "sym", lambda d: (d.ellipse([78, 48, 178, 148], fill=WHITE),
                                  d.line([(128, 148), (128, 212)], fill=WHITE, width=16)))
icon("sym_sprout", "sym", leaf)
icon("sym_wall", "sym", lambda d: [d.rectangle([58 + i * 48, 78, 98 + i * 48, 198], fill=WHITE) for i in range(3)])
icon("sym_purge", "sym", lambda d: [d.ellipse([88 + dx, 88 + dy, 128 + dx, 128 + dy], fill=WHITE)
                                    for dx, dy in [(0, -40), (-42, 28), (42, 28)]])
icon("sym_vine", "sym", lambda d: [d.arc([48 + i * 36, 68, 128 + i * 36, 188], 300, 140, fill=WHITE, width=14) for i in range(3)])
icon("ark_oil", "ark", lambda d: (d.polygon([(128, 44), (178, 128), (128, 212), (78, 128)], fill=WHITE),
                                  d.ellipse([108, 118, 148, 168], fill=(224, 122, 42, 255))))
icon("ark_infantry", "ark", lambda d: (d.ellipse([98, 52, 158, 112], fill=WHITE),
                                       d.rectangle([88, 122, 168, 212], fill=WHITE)))
icon("ark_sniper", "ark", lambda d: (d.ellipse([58, 58, 198, 198], outline=WHITE, width=14),
                                     d.line([(128, 38), (128, 218)], fill=WHITE, width=10),
                                     d.line([(38, 128), (218, 128)], fill=WHITE, width=10)))
icon("ark_elec_amp", "ark", lambda d: d.polygon([(148, 36), (84, 142), (126, 142), (104, 220), (180, 108), (134, 108)], fill=WHITE))
icon("ark_shield", "ark", lambda d: d.polygon([(128, 40), (196, 70), (196, 140), (128, 216), (60, 140), (60, 70)], fill=WHITE))
icon("obs_acc", "obs", lambda d: [d.arc([58 + i * 22, 58 + i * 22, 198 - i * 22, 198 - i * 22], 20, 320, fill=WHITE, width=12) for i in range(3)])
icon("obs_marker", "obs", lambda d: (d.ellipse([68, 68, 188, 188], outline=WHITE, width=14),
                                     d.ellipse([108, 108, 148, 148], fill=WHITE)))
icon("obs_frequency", "obs", lambda d: d.line([(48, 128), (84, 128), (104, 68), (132, 188), (152, 128), (208, 128)],
                                              fill=WHITE, width=14, joint="curve"))
icon("obs_anchor", "obs", lambda d: (d.line([(128, 44), (128, 196)], fill=WHITE, width=16),
                                     d.arc([68, 108, 188, 228], 0, 180, fill=WHITE, width=16),
                                     d.ellipse([108, 36, 148, 76], outline=WHITE, width=12)))
icon("enemy_prion", "enemy", lambda d: [d.ellipse([88 + dx, 78 + dy, 128 + dx, 118 + dy], fill=WHITE)
                                        for dx, dy in [(0, 0), (-44, 34), (44, 34), (0, 62)]])
icon("enemy_virus", "enemy", lambda d: (d.ellipse([78, 68, 178, 168], fill=WHITE),
                                        [d.line([(128 + 62 * math.cos(a), 118 + 62 * math.sin(a)),
                                                 (128 + 88 * math.cos(a), 118 + 88 * math.sin(a))], fill=WHITE, width=12)
                                         for a in [i * math.pi / 4 for i in range(8)]]))
icon("enemy_gearhost", "enemy", lambda d: gear(d))

def main():
    OUT.mkdir(parents=True, exist_ok=True)
    for name, (kind, draw) in sorted(ICONS.items()):
        img, d = base(kind)
        draw(d)
        img.save(OUT / (name + ".png"))
    print("wrote", len(ICONS), "icons to", OUT)

if __name__ == "__main__":
    main()
