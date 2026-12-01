"""
Mouse cursor textures from the artist's drawings.

Input:  ArtSource/Cursor/{idle,hover,grab}_{1..4}.png  (the artist's 2048x2048 frames; 识别 = hover, 选中 = grab)
Output: Assets/Resources/Cursor/{idle,hover,grab}_{1..4}.png  (128x128, head centre = texture centre = hotspot)

The head sits at the same spot in all twelve frames, so every frame is cut around it and the cursor never jumps
when the state or the frame changes. A thin cream rim is added here (not drawn by the artist) so the black
figure still reads on dark platforms and the dark menu.

Run:  python Tools/make_cursor.py
"""
import os

from PIL import Image, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "ArtSource", "Cursor")
DST = os.path.join(ROOT, "Assets", "Resources", "Cursor")
HEAD_X, HEAD_Y = 980, 1093      # head centre in the artist's canvas (measured; identical in every frame)
HALF = 930                      # half-size of the square cut: the widest frame reaches 809 px from the head, plus room for the rim
SIZE = 128                      # shown at about 64 px on a 1080p screen, so this stays sharp on bigger screens
RIM = 4                         # px at SIZE, i.e. about 2 px on screen
RIM_COLOUR = (246, 238, 214)    # the game's warm paper white


def with_rim(im):
    solid = im.split()[3].point(lambda v: 255 if v > 60 else 0)
    rim = solid.filter(ImageFilter.MaxFilter(RIM * 2 + 1)).filter(ImageFilter.GaussianBlur(0.8))
    out = Image.new("RGBA", im.size, RIM_COLOUR + (0,))
    out.putalpha(rim)
    out.alpha_composite(im)
    return out


def main():
    os.makedirs(DST, exist_ok=True)
    for state in ("idle", "hover", "grab"):
        for k in range(1, 5):
            im = Image.open(os.path.join(SRC, "%s_%d.png" % (state, k))).convert("RGBA")
            cut = im.crop((HEAD_X - HALF, HEAD_Y - HALF, HEAD_X + HALF, HEAD_Y + HALF))
            small = cut.resize((SIZE, SIZE), Image.LANCZOS)
            with_rim(small).save(os.path.join(DST, "%s_%d.png" % (state, k)))
    print("cursor textures ->", DST)


if __name__ == "__main__":
    main()
