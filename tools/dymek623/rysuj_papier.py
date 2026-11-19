# 623k: papier dymka pergaminowego (ArmParchHint623.xml) - ziarno w kolorach card5_heraldic.png.
# Wynik: Armoury/Images/Card5/card5_tip_paper.png (512x256 RGBA, kryjacy). Rozciagany na cale tlo dymka (StretchToFit),
# dlatego ziarno drobne i rowne, bez wzoru ani rogow - brzegi tylko lekko przyciemnione (wyglada dobrze przy kazdej proporcji).
# Uruchomienie: python -I tools/dymek623/rysuj_papier.py  (z katalogu repo)
import os, random
from PIL import Image, ImageFilter, ImageChops

W, H = 512, 256
BASE = (231, 212, 171)          # srednia srodka card5_heraldic.png
random.seed(623)

def noise(w, h, scale, amp):
    sw, sh = max(2, w // scale), max(2, h // scale)
    small = Image.new('L', (sw, sh))
    small.putdata([128 + int(random.gauss(0, 1) * amp) for _ in range(sw * sh)])
    return small.resize((w, h), Image.BICUBIC)

def add(a, b):
    return ImageChops.add(a, b, 1.0, -128)

g = noise(W, H, 64, 7)                      # plamy duze
g = add(g, noise(W, H, 16, 5))              # plamy srednie
g = add(g, noise(W, H, 3, 5))               # ziarno
g = add(g, noise(W, H, 1, 4).filter(ImageFilter.GaussianBlur(0.6)))   # pylek

# wlokna: krotkie poziome kreski jasne i ciemne
fib = Image.new('L', (W, H), 128)
px = fib.load()
for _ in range(900):
    x, y = random.randrange(W), random.randrange(H)
    ln = random.randint(6, 26); d = random.choice((-8, -5, 5, 7))
    dy = random.choice((0, 0, 0, 1, -1))
    for i in range(ln):
        xx = (x + i) % W; yy = (y + (i * dy) // ln) % H
        px[xx, yy] = max(0, min(255, px[xx, yy] + d))
fib = fib.filter(ImageFilter.GaussianBlur(0.5))
g = add(g, fib)

# lekkie przyciemnienie brzegow (bez ostrych rogow)
vig = Image.new('L', (W, H), 0)
vp = vig.load()
for y in range(H):
    for x in range(W):
        dx = min(x, W - 1 - x) / (W * 0.18); dy = min(y, H - 1 - y) / (H * 0.30)
        t = max(0.0, 1.0 - min(1.0, dx, dy))
        vp[x, y] = int(t * t * 14)

# 623s1: RGBA (alfa 255), NIE RGB - silnik (Texture.CreateFromMemory) czyta 24-bitowy PNG z zamienionymi kanalami R/B: bez kanalu alfa
# papier wychodzil blekitny (231,212,171 -> 171,212,231). Wszystkie inne PNG moda sa RGBA; ParchTip623.Paper odrzuca PNG bez alfy.
out = Image.new('RGBA', (W, H))
op = out.load(); gp = g.load()
for y in range(H):
    for x in range(W):
        v = gp[x, y] - 128 - vp[x, y]
        r = BASE[0] + v * 0.85; gg = BASE[1] + v * 1.0; b = BASE[2] + v * 1.2
        op[x, y] = (max(0, min(255, int(r))), max(0, min(255, int(gg))), max(0, min(255, int(b))), 255)

root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
dst = os.path.join(root, 'Armoury', 'Images', 'Card5', 'card5_tip_paper.png')
out.save(dst, optimize=True)
print(dst, os.path.getsize(dst))
