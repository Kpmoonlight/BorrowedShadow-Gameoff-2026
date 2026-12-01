#!/usr/bin/env python3
"""Draws LineArt/08_texture_brief.png: every texture teammates can paint, with what it is used on."""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
TEX = ROOT / "Assets" / "Art" / "Textures"
OUT = ROOT / "LineArt" / "08_texture_brief.png"

FONT = r"C:\Windows\Fonts\msyh.ttc"
BOLD = r"C:\Windows\Fonts\msyhbd.ttc"

ITEMS = [
    ("T_WoodLight", "浅色木头", "木箱木板、桌子、吊板、衣柜门板。木纹横向（沿木板长边）"),
    ("T_WoodDark", "深色木头", "木箱立柱和斜撑、床架、床头板、屏风框、柜子顶和底座"),
    ("T_PaintBlue", "蓝色漆面", "书架"),
    ("T_PaintGreen", "绿色漆面", "衣柜、书架上的小植物"),
    ("T_PaintPlum", "紫色漆面", "高柜"),
    ("T_PaintRed", "红色漆面", "拉绳把手、花盆、抽屉流苏。必须是一眼能认出的红"),
    ("T_FabricCream", "米色布", "床垫、枕头"),
    ("T_FabricRose", "玫瑰色布", "被子"),
    ("T_Curtain", "窗帘布", "房间 05 的窗帘（拉开时会被挤压成褶）"),
    ("T_BookCloth", "书皮", "所有书。请画成浅色中性，Unity 会染成红、黄、青三色"),
    ("T_Rope", "绳子", "吊板的绳、拉绳、流苏"),
    ("T_Brass", "黄铜", "把手、罐子、窗帘杆"),
    ("T_ScreenPanel", "屏风纸（不平铺）", "屏风的一扇纸面，竖长 1:10，四扇共用这一张。可以画云、太阳、水纹"),
    ("T_FloorBoards", "地板", "地面。木板朝墙的方向延伸（图里是竖向）"),
    ("T_WallPlaster", "墙面", "影子墙。中等亮度、低对比，不要画横向深色条（会像平台）"),
]

RULES = [
    "1. 画好后用同样的文件名覆盖 Assets/Art/Textures/ 里的 PNG，Unity 会自动换上，不用改任何设置。",
    "2. 除了屏风纸，所有贴图都要四方连续（可以无缝平铺），一张 = 1 米 × 1 米。推荐 1024 × 1024。",
    "3. 屏风纸单独一张、不平铺，推荐 256 × 2560（竖长 1:10）。",
    "4. 风格：柔和、手绘感、偏暖、低对比。明暗和阴影交给游戏里的灯光，贴图本身不要画强烈的光影。",
    "5. 家具模型已经做好（圆角、桌腿、书、抽屉、窗帘褶）；需要改造型请告诉程序，不要在贴图里画假的立体结构。",
]


def main():
    font = ImageFont.truetype(FONT, 22)
    small = ImageFont.truetype(FONT, 18)
    title = ImageFont.truetype(BOLD, 40)
    name_f = ImageFont.truetype(BOLD, 22)

    cols, cell_w, cell_h, thumb = 3, 520, 300, 180
    rows = (len(ITEMS) + cols - 1) // cols
    top = 330
    W, H = 40 + cols * cell_w + 20, top + rows * cell_h + 30
    im = Image.new("RGB", (W, H), (251, 248, 242))
    d = ImageDraw.Draw(im)
    d.text((40, 30), "借影子 · 贴图清单（给画材质的队友）", font=title, fill=(59, 51, 48))
    for i, line in enumerate(RULES):
        d.text((40, 100 + i * 40), line, font=font, fill=(110, 98, 92))

    for i, (name, label, use) in enumerate(ITEMS):
        col, row = i % cols, i // cols
        x, y = 40 + col * cell_w, top + row * cell_h
        d.rounded_rectangle([x, y, x + cell_w - 20, y + cell_h - 20], 14, outline=(200, 189, 179), width=2)
        path = TEX / f"{name}.png"
        if path.exists():
            t = Image.open(path).convert("RGB")
            if name == "T_ScreenPanel":
                t = t.resize((thumb // 6, thumb))
                im.paste(t, (x + 20 + (thumb - thumb // 6) // 2, y + 20))
            else:
                # show 2 x 2 tiles so seams would be visible
                tile = t.resize((thumb // 2, thumb // 2))
                for tx in range(2):
                    for ty in range(2):
                        im.paste(tile, (x + 20 + tx * thumb // 2, y + 20 + ty * thumb // 2))
        d.rectangle([x + 20, y + 20, x + 20 + thumb, y + 20 + thumb], outline=(200, 189, 179))
        tx = x + 20 + thumb + 18
        d.text((tx, y + 22), label, font=name_f, fill=(59, 51, 48))
        d.text((tx, y + 56), name + ".png", font=small, fill=(79, 121, 168))
        # wrap the usage text
        words, line, ly = use, "", y + 92
        for ch in words:
            if d.textlength(line + ch, font=small) > cell_w - thumb - 80:
                d.text((tx, ly), line, font=small, fill=(110, 98, 92))
                line, ly = "", ly + 26
            line += ch
        d.text((tx, ly), line, font=small, fill=(110, 98, 92))
        d.text((x + 20, y + thumb + 30), "示意：2×2 平铺（应看不出接缝）" if name != "T_ScreenPanel" else "示意：一扇屏风纸",
               font=small, fill=(160, 150, 142))
    im.save(OUT)
    print("saved", OUT)


if __name__ == "__main__":
    main()
