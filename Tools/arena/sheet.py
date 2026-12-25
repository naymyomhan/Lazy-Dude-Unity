# All photos of the last test in one picture. usage: sheet.py [columns]
import glob, sys
from PIL import Image, ImageDraw
f = sorted(glob.glob('_Output/arena/t_*.png')); c = int(sys.argv[1]) if len(sys.argv) > 1 else 3; w, h = 1920 // c, 1080 // c
o = Image.new('RGB', (w * c, h * ((len(f) + c - 1) // c)))
for i, p in enumerate(f): im = Image.open(p).resize((w, h)); ImageDraw.Draw(im).text((8, 6), p.split('t_')[-1], fill='yellow'); o.paste(im, (i % c * w, i // c * h))
o.save('_Output/arena/sheet.png'); print(len(f))
