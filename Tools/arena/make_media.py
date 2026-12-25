"""Makes the sounds and textures of the Arena sample of the LazyDude package. usage: make_media.py <Art folder>"""
import sys, wave, numpy as np
from PIL import Image
out = sys.argv[1]; rate = 44100; rng = np.random.default_rng(7)

def save(name, x, peak=0.8):
    x = x / np.abs(x).max() * peak; n = min(len(x), 300)
    x[-n:] *= np.linspace(1, 0, n)
    with wave.open(f"{out}/{name}.wav", "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(rate); w.writeframes((x * 32767).astype("<i2").tobytes())

def t(seconds): return np.arange(int(seconds * rate)) / rate
def band(x, low, high):
    f = np.fft.rfftfreq(len(x), 1 / rate); s = np.fft.rfft(x)
    s *= 1 / (1 + (low / np.maximum(f, 1)) ** 4) / (1 + (f / high) ** 4)
    return np.fft.irfft(s, len(x))
def noise(seconds, low, high): return band(rng.standard_normal(int(seconds * rate)), low, high)

for i, pitch in enumerate((1.0, 1.18), 1):   # a blade through the air: noise whose pitch rises and falls
    x = t(0.32); shape = np.exp(-((x - 0.13) / 0.055) ** 2)
    save(f"Swing_{i}", (noise(0.32, 500 * pitch, 1500 * pitch) * shape + 0.7 * noise(0.32, 1800 * pitch, 4200 * pitch) * shape ** 3), 0.45)
for i, pitch in enumerate((1.0, 0.86, 1.1), 1):   # a blow: a thud, a crack and a little metal
    x = t(0.4); thud = np.sin(2 * np.pi * (70 * pitch * x + 9 * (1 - np.exp(-x * 40)))) * np.exp(-x * 17)
    crack = noise(0.4, 900, 5000) * np.exp(-x * 60); metal = sum(np.sin(2 * np.pi * f * pitch * x) for f in (2130, 3370, 4710)) * np.exp(-x * 26) * 0.06
    save(f"Hit_{i}", thud + crack * 0.8 / np.abs(crack).max() + metal)
for i, pitch in enumerate((1.0, 0.9, 1.12), 1):
    x = t(0.16); save(f"Step_{i}", noise(0.16, 90 * pitch, 700 * pitch) * np.exp(-x * 38) + 0.25 * noise(0.16, 1500, 5000) * np.exp(-((x - 0.03) / 0.02) ** 2), 0.4)
x = t(1.3); save("Heal", sum(np.sin(2 * np.pi * f * x) * np.exp(-np.maximum(x - d, 0) * 4) * (x > d) for f, d in ((392, 0), (587.3, 0.09), (784, 0.18), (1174.7, 0.27))) + 0.1 * noise(1.3, 3000, 8000) * np.exp(-x * 5), 0.35)
x = t(0.6); shards = np.zeros_like(x)
for _ in range(26):
    at, f = rng.uniform(0, 0.28) ** 1.4, rng.uniform(1400, 5200); shards += np.where(x > at, np.sin(2 * np.pi * f * (x - at)) * np.exp(-(x - at) * rng.uniform(35, 80)), 0) * rng.uniform(0.2, 1)
save("Break", shards + 2.5 * noise(0.6, 300, 3000) * np.exp(-x * 30), 0.6)

def smooth(size, cells):   # tiling value noise
    g = rng.random((cells, cells)); p = np.arange(size) * cells / size; i = p.astype(int); f = p - i; f = f * f * (3 - 2 * f); j = (i + 1) % cells
    a = g[np.ix_(i, i)] * (1 - f)[None] + g[np.ix_(i, j)] * f[None]; b = g[np.ix_(j, i)] * (1 - f)[None] + g[np.ix_(j, j)] * f[None]
    return a * (1 - f)[:, None] + b * f[:, None]
def layers(size, start): return sum(smooth(size, start * 2 ** k) * 0.5 ** k for k in range(6)) / 1.97
def colour(v, dark, light): v = np.clip(v, 0, 1)[..., None]; return (np.array(dark) * (1 - v) + np.array(light) * v).astype(np.uint8)
n = 1024
earth = layers(n, 4); fine = layers(n, 32); Image.fromarray(colour((earth - 0.3) * 1.3 + (fine - 0.5) * 0.5, (44, 39, 33), (112, 101, 84))).save(f"{out}/Ground.png")
# Weathered stone: blotches, grain, pits and a few cracks.
crack = np.minimum.reduce([np.abs(layers(n, c) - .5) for c in (3, 5)]); pits = np.clip((smooth(n, 96) - .8) * 5, 0, 1)
v = .42 + (layers(n, 3) - .5) * 1.1 + (layers(n, 24) - .5) * .8 - pits * .22 - np.clip(1 - crack / .006, 0, 1) * .3
Image.fromarray(colour(v, (62, 59, 55), (158, 152, 141))).save(f"{out}/Stone.png")
grain = np.abs(np.sin((smooth(n, 4) * 5 + np.repeat(smooth(n, 16)[:1], n, 0) * 9) * 3)); Image.fromarray(colour(0.2 + grain * 0.4 + (layers(n, 32) - 0.5) * 0.5, (52, 36, 24), (128, 92, 60))).save(f"{out}/Wood.png")
d = np.hypot(*(np.mgrid[0:128, 0:128] - 63.5)) / 63.5; dot = np.clip(1 - d, 0, 1) ** 2
Image.fromarray(np.dstack([np.full((128, 128, 3), 255, np.uint8), (dot * 255).astype(np.uint8)])).save(f"{out}/Dot.png")

# The sky: a heavy overcast evening with a last light low in the west. Seamless around, from noise on the sphere.
def sky(w=2048, h=1024):
    lon = (np.arange(w) + .5) / w * 2 * np.pi - np.pi; lat = np.pi / 2 - (np.arange(h) + .5) / h * np.pi
    lon, lat = np.meshgrid(lon, lat); up = np.sin(lat); d = np.stack([np.cos(lat) * np.sin(lon), up, np.cos(lat) * np.cos(lon)], -1)
    g = rng.random((34, 34, 34))
    def n3(p):
        p = (p % 32); i = p.astype(int); f = p - i; f = f * f * (3 - 2 * f); r = 0
        for a in (0, 1):
            for b in (0, 1):
                for c in (0, 1):
                    r = r + g[(i[..., 0] + a) % 32, (i[..., 1] + b) % 32, (i[..., 2] + c) % 32] * np.where(a, f[..., 0], 1 - f[..., 0]) * np.where(b, f[..., 1], 1 - f[..., 1]) * np.where(c, f[..., 2], 1 - f[..., 2])
        return r
    q = d / (np.abs(up)[..., None] + .22) * 1.1   # a flat layer of clouds, seen from below
    q[..., 1] = 3.0; warp = n3(q * 1.3 + 7)[..., None]; q = q + warp * .8
    cloud = sum(n3(q * 1.5 * 2 ** k + k * 5) * .55 ** k for k in range(6)) / sum(.55 ** k for k in range(6))
    cloud = np.clip((cloud - .33) / .36, 0, 1); cloud = cloud * cloud * (3 - 2 * cloud)
    sun = np.array([-.62, .16, .77]); sun = sun / np.linalg.norm(sun); s = np.clip(d @ sun, 0, 1)
    low = np.exp(-np.clip(up, 0, 1) * 5.5)
    c = np.array([.20, .225, .265]) * (1 - cloud[..., None] * .62) + np.array([.05, .055, .06]) * cloud[..., None]
    c = c * (1 - low[..., None]) + np.array([.40, .39, .385]) * low[..., None]
    c = c + (np.array([1.0, .56, .26]) * (s ** 14 * low * 1.0 + s ** 5 * low * .28)[..., None]) * (1 - .55 * cloud[..., None])
    below = np.clip(-up * 6, 0, 1)[..., None]; c = c * (1 - below) + np.array([.10, .095, .09]) * below
    c = c + rng.uniform(-1, 1, c.shape) / 255   # no bands
    Image.fromarray((np.clip(c, 0, 1) * 255).astype(np.uint8)).save(f"{out}/Sky.png")
sky()
