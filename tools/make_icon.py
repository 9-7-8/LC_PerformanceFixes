"""python -I tools/make_icon.py: draws release/icon.png (256x256): a memory gauge whose orange bar has dropped from its old
dashed level. Our own art, no game assets."""
import os
from PIL import Image, ImageDraw

R = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
S = 4 * 256
img = Image.new("RGB", (S, S), (8, 10, 12))
d = ImageDraw.Draw(img)
O, DIM = (255, 106, 0), (110, 46, 0)
# gauge frame
d.rectangle([int(S * .12), int(S * .14), int(S * .88), int(S * .86)], outline=O, width=S // 50)
# four bars: the old level (dim) and the new, lower one (bright)
for i, (old, new) in enumerate([(.62, .40), (.70, .44), (.78, .46), (.84, .50)]):
    x0 = S * (.20 + i * .16); x1 = x0 + S * .11; base = S * .78
    d.rectangle([x0, base - S * .56 * old, x1, base], fill=DIM)
    d.rectangle([x0, base - S * .56 * new, x1, base], fill=O)
# arrow down
ax = S * .5
d.polygon([(ax - S * .07, S * .20), (ax + S * .07, S * .20), (ax, S * .29)], fill=(255, 170, 60))
img = img.resize((256, 256), Image.LANCZOS)
img.save(os.path.join(R, "release", "icon.png"))
print("icon written")
