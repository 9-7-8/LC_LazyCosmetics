"""python tools/make_icon.py: draws release/icon.png (256x256), an original sleeping top hat (a cosmetic that waits
until it's worn). Needs Pillow."""
import os, random
from PIL import Image, ImageDraw, ImageFilter, ImageFont

R = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
S = 4; N = 256 * S
BACK, HAT, HAT_DARK, BAND, BRIM, ZED, STAR = (6, 8, 14), (34, 150, 150), (20, 98, 104), (255, 196, 92), (26, 120, 124), (176, 200, 255), (210, 220, 255)
s = lambda *v: [int(x * S) for x in v]

def glow(img, layer, radius, strength):
    blur = layer.filter(ImageFilter.GaussianBlur(radius * S))
    blur.putalpha(blur.getchannel("A").point(lambda a: min(255, int(a * strength))))
    img.alpha_composite(blur); img.alpha_composite(layer)

img = Image.new("RGBA", (N, N), BACK + (255,))
d = ImageDraw.Draw(img)
rnd = random.Random(11)
for _ in range(30):
    x, y, r = rnd.uniform(8, 248), rnd.uniform(8, 248), rnd.choice((0.7, 0.9, 1.3))
    d.ellipse(s(x - r, y - r, x + r, y + r), fill=STAR + (255,))

hat = Image.new("RGBA", (N, N), (0, 0, 0, 0)); h = ImageDraw.Draw(hat)
h.ellipse(s(30, 182, 196, 222), fill=BRIM + (255,))                     # brim
h.rounded_rectangle(s(62, 92, 164, 202), radius=10 * S, fill=HAT + (255,))  # crown
h.ellipse(s(62, 80, 164, 104), fill=HAT_DARK + (255,))                  # top
h.rectangle(s(62, 170, 164, 186), fill=BAND + (255,))                   # band
h.rectangle(s(70, 100, 82, 166), fill=(70, 190, 186, 255))              # shine
glow(img, hat, 6, 0.7)

zz = Image.new("RGBA", (N, N), (0, 0, 0, 0)); z = ImageDraw.Draw(zz)
try: font = lambda size: ImageFont.truetype("arialbd.ttf", size * S)
except OSError: font = lambda size: ImageFont.load_default()
for x, y, size in ((160, 96, 26), (184, 58, 34), (206, 14, 40)):
    z.text((x * S, y * S), "z", font=font(size), fill=ZED + (255,))
glow(img, zz, 4, 0.9)

img.resize((256, 256), Image.LANCZOS).convert("RGB").save(os.path.join(R, "release", "icon.png"))
print("wrote release/icon.png")
