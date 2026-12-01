#!/usr/bin/env python3
"""LineArt/09_character_options.png: candidate silhouettes for the child's shadow, soft-edged, on the wall colour."""
import math
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "LineArt" / "09_character_options.png"
FONT, BOLD = r"C:\Windows\Fonts\msyh.ttc", r"C:\Windows\Fonts\msyhbd.ttc"

WALL = (236, 206, 168)
SHADOW = (52, 40, 58)
EYE = (255, 240, 205)
SS = 4          # supersampling
UNIT = 240      # px per metre in the final sheet (collision box 0.5 x 0.9 -> 120 x 216)


def limb(d, a, b, w, fill):
    d.line([a, b], fill=fill, width=int(w))
    for p in (a, b):
        d.ellipse([p[0] - w / 2, p[1] - w / 2, p[0] + w / 2, p[1] + w / 2], fill=fill)


def kid(variant, pose, eyes):
    """Returns an RGBA image (box 0.9 m wide x 1.1 m tall), feet on the bottom line, facing right."""
    W, H = int(0.9 * UNIT * SS), int(1.1 * UNIT * SS)
    im = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(im)
    u = UNIT * SS
    cx, ground = W / 2, H - 0.06 * u

    lean = {"stand": 0, "run": 9, "jump": -4}[pose] * math.pi / 180
    lift = {"stand": 0, "run": 0.01, "jump": 0.09}[pose] * u

    def P(x, y):  # character metres (x right, y up from feet) -> pixels, leaning from the feet
        x, y = x * u, y * u + lift
        xr = x * math.cos(lean) + y * math.sin(lean)
        yr = -x * math.sin(lean) + y * math.cos(lean)
        return cx + xr, ground - yr

    head_r = {"A": 0.17, "B": 0.18, "C": 0.16, "D": 0.17}[variant]
    hip, shoulder = 0.24, 0.5
    head_c = (0.01, shoulder + head_r * 0.92)
    leg_w, arm_w = 0.085 * u, 0.07 * u

    # legs
    if pose == "stand":
        legs = [((-0.06, hip), (-0.07, 0.03)), ((0.06, hip), (0.07, 0.03))]
    elif pose == "run":
        legs = [((-0.04, hip), (-0.15, 0.06)), ((0.05, hip), (0.14, 0.04))]
    else:
        legs = [((-0.05, hip), (-0.1, 0.12)), ((0.06, hip), (0.11, 0.08))]
    for a, b in legs:
        limb(d, P(*a), P(*b), leg_w, 255)

    # body
    if variant == "C":   # oversized sweater: A-line, wide at the hem
        body = [(-0.11, shoulder), (0.11, shoulder), (0.17, hip - 0.04), (-0.17, hip - 0.04)]
    else:                # small rounded body
        body = [(-0.1, shoulder), (0.1, shoulder), (0.12, hip), (-0.12, hip)]
    d.polygon([P(*p) for p in body], fill=255)
    d.ellipse([P(-0.12, hip + 0.06)[0] - 0.0, P(0, hip + 0.06)[1] - 0.06 * u,
               P(0.12, hip + 0.06)[0], P(0, hip - 0.04)[1]], fill=255)

    # arms
    sh_f, sh_b = (0.08, shoulder - 0.04), (-0.08, shoulder - 0.04)
    if pose == "stand":
        arms = [(sh_b, (-0.13, shoulder - 0.2)), (sh_f, (0.13, shoulder - 0.2))]
    elif pose == "run":
        arms = [(sh_b, (-0.2, shoulder - 0.1)), (sh_f, (0.18, shoulder - 0.02))]
    else:
        arms = [(sh_b, (-0.17, shoulder + 0.14)), (sh_f, (0.17, shoulder + 0.16))]
    for a, b in arms:
        limb(d, P(*a), P(*b), arm_w * (1.25 if variant == "C" else 1), 255)

    # head
    hc = P(*head_c)
    r = head_r * u
    d.ellipse([hc[0] - r, hc[1] - r, hc[0] + r, hc[1] + r], fill=255)

    if variant == "B":   # a little cowlick
        tip = P(head_c[0] - 0.02, head_c[1] + head_r + 0.09)
        base1, base2 = P(head_c[0] - 0.06, head_c[1] + head_r - 0.02), P(head_c[0] + 0.03, head_c[1] + head_r - 0.01)
        d.polygon([base1, (tip[0] - 0.05 * u, tip[1] + 0.01 * u), tip, base2], fill=255)
    if variant == "D":   # a soft beanie with a pom-pom
        brim = [P(head_c[0] - head_r - 0.01, head_c[1] + 0.02), P(head_c[0] + head_r + 0.01, head_c[1] + 0.02)]
        top = P(head_c[0] - 0.03, head_c[1] + head_r + 0.08)
        d.polygon([brim[0], P(head_c[0] - head_r * 0.6, head_c[1] + head_r + 0.02), top,
                   P(head_c[0] + head_r * 0.7, head_c[1] + head_r), brim[1]], fill=255)
        pr = 0.045 * u
        d.ellipse([top[0] - pr, top[1] - pr, top[0] + pr, top[1] + pr], fill=255)

    # soft, slightly blurry edge
    im = im.resize((W // SS, H // SS), Image.LANCZOS).filter(ImageFilter.GaussianBlur(2.6))
    out = Image.new("RGBA", im.size, SHADOW + (0,))
    out.putalpha(im)

    if eyes:
        e = Image.new("RGBA", out.size, (0, 0, 0, 0))
        de = ImageDraw.Draw(e)
        for dx in (0.04, 0.11):
            ex, ey = P(head_c[0] + dx, head_c[1] + 0.01)
            ex, ey = ex / SS, ey / SS
            de.ellipse([ex - 6, ey - 8, ex + 6, ey + 8], fill=EYE + (210,))
        e = e.filter(ImageFilter.GaussianBlur(1.6))
        out = Image.alpha_composite(out, e)
    return out


def main():
    variants = [("A", "圆头小孩", "最简单：圆脑袋 + 小身子，靠比例显得小"),
                ("B", "一撮翘发", "头顶一小撮头发，剪影多一个记忆点"),
                ("C", "大毛衣", "下摆宽、袖子长，像穿了哥哥姐姐的衣服"),
                ("D", "毛线帽", "软帽子 + 小绒球，转身跳跃时最好认")]
    poses = [("stand", "站"), ("run", "跑"), ("jump", "跳")]

    cell_w, cell_h = 230, 290
    left, top = 40, 170
    W = left * 2 + 160 + len(poses) * 2 * cell_w
    H = top + len(variants) * (cell_h + 20) + 40
    sheet = Image.new("RGB", (W, H), (251, 248, 242))
    d = ImageDraw.Draw(sheet)
    title, f, small = ImageFont.truetype(BOLD, 36), ImageFont.truetype(FONT, 20), ImageFont.truetype(FONT, 16)
    d.text((left, 28), "影子小人 · 造型方案（小朋友的影子，柔边、少细节）", font=title, fill=(59, 51, 48))
    d.text((left, 82), "四个方案 × 站 / 跑 / 跳，每个动作左边无眼睛、右边带两点微光眼睛。底色是游戏里墙面的颜色，红虚线 = 碰撞框 0.5 × 0.9。",
           font=small, fill=(110, 98, 92))
    d.text((left, 108), "比较时可以眯眼看：剪影一眼认得出是「小孩」、能看出朝向和动作，就算合格。", font=small, fill=(110, 98, 92))

    for i, (v, name, note) in enumerate(variants):
        y0 = top + i * (cell_h + 20)
        d.text((left, y0 + 20), f"{v}  {name}", font=ImageFont.truetype(BOLD, 26), fill=(59, 51, 48))
        # wrap note
        line, ly = "", y0 + 64
        for ch in note:
            if d.textlength(line + ch, font=small) > 140:
                d.text((left, ly), line, font=small, fill=(110, 98, 92))
                line, ly = "", ly + 24
            line += ch
        d.text((left, ly), line, font=small, fill=(110, 98, 92))
        for j, (pose, pname) in enumerate(poses):
            for k, eyes in enumerate((False, True)):
                x0 = left + 160 + (j * 2 + k) * cell_w
                d.rounded_rectangle([x0 + 6, y0, x0 + cell_w - 6, y0 + cell_h], 12, fill=WALL)
                ground = y0 + cell_h - 40
                d.line([(x0 + 20, ground), (x0 + cell_w - 20, ground)], fill=(196, 160, 124), width=2)
                img = kid(v, pose, eyes)
                ix = int(x0 + cell_w / 2 - img.width / 2)
                iy = int(ground - img.height + 0.06 * UNIT)
                sheet.paste(img, (ix, iy), img)
                bx, bw, bh = x0 + cell_w / 2 - 0.25 * UNIT, 0.5 * UNIT, 0.9 * UNIT
                for yy in range(int(ground - bh), int(ground), 12):
                    d.line([(bx, yy), (bx, yy + 6)], fill=(208, 96, 63), width=1)
                    d.line([(bx + bw, yy), (bx + bw, yy + 6)], fill=(208, 96, 63), width=1)
                d.text((x0 + 16, ground + 8), f"{pname} · {'带眼睛' if eyes else '无眼睛'}", font=small, fill=(110, 98, 92))
    sheet.save(OUT)
    print("saved", OUT)


if __name__ == "__main__":
    main()
