# -*- coding: utf-8 -*-
"""
299 - grafika EKRANU POSTACI w stylu B (ciemna skora, czarne zelazo z mosiezna listwa, pergamin p02, mosiezne tabliczki, wosk) - nowy uklad
z makiety ozdoby291/makieta-postac.jpg (runda 298, plan b299/postac.md). Wlasne kopie materialow (bez tools/stylB/core*): zelazo i mosiadz
z faza swiatla z lewej gory, pergamin p02 wyciszony do srodka #c9aa74, skora, wosk. Zrodla w src/ (kopie zasobow rundy 291-298):
p02-lannister.png (pergamin bez szwu), mosiadz_tekstura.png, tabliczka_mosiezna_9slice.png (pusta tabliczka 200x34 j.), tarcza_cechy.png.

Wynik: Armoury/Images/Ekrany624/6_leather_iron/postacB/  atlas.png + manifest.json (+ osobne pliki parch_left.png, parch_center.png (pergamin 4K, 299r1), chamber_bg.png,
chamber_arch.png) - ten sam ksztalt manifestu co Ekrany624/1_parchment/postac (atlas {x,y,w,h}, game_w/game_h, nine_slice {left,right[,top,bottom]}
w px PNG, "file" - osobny plik). PNG = 2x jednostek gry (gra w 4K, skala UI 2). Kod: ScreenSkin624.CharacterB.cs (wlasny wczytywacz ChAssetsB).

Uzycie (z katalogu repo):  python -I tools/stylB/postacB/postacB.py
"""
import hashlib
import json
import os

import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, 'src')
ROOT = os.path.abspath(os.path.join(HERE, '..', '..', '..'))
OUT = os.path.join(ROOT, 'Armoury', 'Images', 'Ekrany624', '6_leather_iron', 'postacB')

# paleta B (projekt-291 sekcje 1-9 + rundy 293-298)
IRON = '#2c2926'
IRON_HI = '#7a808a'
IRON_LO = '#0d0b0a'
BRASS_HI = '#f2dc9a'
BRASS_LO = '#5e4410'
PARCH_MID = '#d0b07a'   # 299r5 (R4-51: pergamin w grze oliwkowo-ciemny wzgledem makiety): +4% (r4: #c9aa74)
LEATHER = '#3e281b'
WAX = '#8e1b14'
INK = '#24180c'


# ------------------------------------------------------------------ podstawy

def hexc(h):
    return np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)], np.float32) / 255.0


def load(n):
    return np.asarray(Image.open(os.path.join(SRC, n)).convert('RGBA')).astype(np.float32) / 255.0


def rng(seed):
    return np.random.default_rng(seed)


def _box1(a, r, axis):
    if r <= 0:
        return a
    pad = [(0, 0)] * a.ndim
    pad[axis] = (r + 1, r)
    p = np.pad(a, pad, mode='edge')
    c = np.cumsum(p, axis=axis, dtype=np.float64)
    n = a.shape[axis]
    hi = np.take(c, np.arange(2 * r + 1, 2 * r + 1 + n), axis=axis)
    lo = np.take(c, np.arange(0, n), axis=axis)
    return ((hi - lo) / (2 * r + 1)).astype(np.float32)


def blur(a, s):
    """Rozmycie ~gaussowskie (3 przejscia pudelkowe), a 2D."""
    r = max(1, int(round(s * 0.9)))
    for _ in range(3):
        a = _box1(_box1(a, r, 0), r, 1)
    return a


def noise(h, w, scale, seed, octaves=4):
    g = rng(seed)
    out = np.zeros((h, w), np.float32)
    amp, tot = 1.0, 0.0
    for o in range(octaves):
        sx = max(2, int(w / scale) + 2)
        sy = max(2, int(h / scale) + 2)
        grid = g.random((sy, sx)).astype(np.float32)
        im = Image.fromarray(grid, 'F').resize((w, h), Image.BICUBIC)
        out += np.asarray(im) * amp
        tot += amp
        amp *= 0.5
        scale = max(1.0, scale / 2.0)
    out /= tot
    return (out - out.mean()) / (out.std() + 1e-6)


def mask(w, h, fn, ss=4):
    im = Image.new('L', (w * ss, h * ss), 0)
    fn(ImageDraw.Draw(im), ss)
    return np.asarray(im.resize((w, h), Image.LANCZOS)).astype(np.float32) / 255.0


def chamfer_poly(x0, y0, x1, y1, c):
    return [(x0 + c, y0), (x1 - c, y0), (x1, y0 + c), (x1, y1 - c), (x1 - c, y1), (x0 + c, y1), (x0, y1 - c), (x0, y0 + c)]


def m_chamfer(w, h, x0, y0, x1, y1, c):
    return mask(w, h, lambda d, s: d.polygon([(x * s, y * s) for x, y in chamfer_poly(x0, y0, x1, y1, c)], fill=255))


def m_rect(w, h, x0, y0, x1, y1, r=0):
    return mask(w, h, lambda d, s: d.rounded_rectangle([x0 * s, y0 * s, x1 * s - 1, y1 * s - 1], radius=r * s, fill=255))


def m_ellipse(w, h, x0, y0, x1, y1):
    return mask(w, h, lambda d, s: d.ellipse([x0 * s, y0 * s, x1 * s - 1, y1 * s - 1], fill=255))


def m_poly(w, h, pts):
    return mask(w, h, lambda d, s: d.polygon([(x * s, y * s) for x, y in pts], fill=255))


def bevel(A, width, k=1.0):
    """Swiatlo z lewej gory na wypuklosci maski A: >0 jasniej, <0 ciemniej."""
    Hm = blur(A, max(1.0, width * 0.6))
    gy, gx = np.gradient(Hm)
    s = -(gx + gy) * (width * 1.6) * k
    return np.clip(s, -1, 1) * np.clip(A * 1.5, 0, 1)


class Canvas:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.rgb = np.zeros((h, w, 3), np.float32)
        self.a = np.zeros((h, w), np.float32)

    def paint(self, col, al):
        """col: kolor '#rrggbb', wektor RGB albo tekstura (h,w,3); al: alfa (h,w) albo liczba."""
        if isinstance(col, str):
            col = hexc(col)
        col = np.asarray(col, np.float32)
        al = np.clip(np.broadcast_to(np.asarray(al, np.float32), (self.h, self.w)), 0, 1)
        oa = al + self.a * (1 - al)
        num = col * al[..., None] + self.rgb * (self.a * (1 - al))[..., None]
        self.rgb = np.where(oa[..., None] > 1e-6, num / np.maximum(oa[..., None], 1e-6), 0)
        self.a = oa

    def mul(self, f, al=None):
        f = np.asarray(f, np.float32)
        if f.ndim == 2:
            f = f[..., None]
        self.rgb = np.clip(self.rgb * f, 0, 1)

    def paste(self, img, x, y):
        """img: Canvas albo tablica RGBA (h,w,4) - nalozenie w (x, y)."""
        if isinstance(img, Canvas):
            rgba = img.rgba()
        else:
            rgba = img
        h, w = rgba.shape[:2]
        x0, y0, x1, y1 = max(0, x), max(0, y), min(self.w, x + w), min(self.h, y + h)
        if x1 <= x0 or y1 <= y0:
            return
        sub = rgba[y0 - y:y1 - y, x0 - x:x1 - x]
        c = Canvas(x1 - x0, y1 - y0)
        c.rgb = self.rgb[y0:y1, x0:x1].copy()
        c.a = self.a[y0:y1, x0:x1].copy()
        c.paint(sub[..., :3], sub[..., 3])
        self.rgb[y0:y1, x0:x1] = c.rgb
        self.a[y0:y1, x0:x1] = c.a

    def rgba(self):
        return np.dstack([self.rgb, self.a]).astype(np.float32)

    def image(self):
        return Image.fromarray(np.clip(self.rgba() * 255 + 0.5, 0, 255).astype(np.uint8), 'RGBA')


def shadow(c, A, dx, dy, s, alpha, col='#000000'):
    sh = blur(np.roll(np.roll(A, dy, 0), dx, 1), s) * alpha
    c.paint(col, sh * (1 - A))


# ------------------------------------------------------------------ materialy

_P02 = None
_BRASS = None


def fnoise(h, w, s, seed):
    """Szum bialy rozmyty do skali s px, srednia 0, odchylenie 1 (jak fnoise makiet 291_core). 299r1b: srednia odjeta i skala ograniczona do
    1/3 krotszego boku - na malym obrazku (kafel, wiersz listy) pole bylo prawie stale, a dzielenie przez male odchylenie przesuwalo kolor
    (kafel o 30% ciemniejszy, hover listy zolty)."""
    n = rng(seed).standard_normal((h, w)).astype(np.float32)
    s = min(float(s), min(h, w) / 3.0)
    if s > 0.3:
        n = blur(n, s)
    n = n - float(n.mean())
    return n / (float(n.std()) + 1e-6)


def tex_parch(w, h, seed, mid=PARCH_MID, amp=0.55, ox=0, oy=0):
    """299r1: pergamin B jak na makiecie (makiety297.parchment296) generowany w PELNEJ rozdzielczosci 4K (PNG = 2x jednostek): plamy
    wyciszone (duze 3,4% + 1,8%), wlokna (krotkie poziome z lekkim skosem) i ziarno z bialego szumu w pikselach docelowych - bez
    powiekszania malego kafla (uwaga Jeffa: p02 rozciagniety dawal brzydkie piksele i plamy). amp/0.55 - sila faktury (kafle 0.5)."""
    k = amp / 0.55
    b = hexc(mid)
    big = 0.034 * fnoise(h, w, 220, seed + 1) + 0.018 * fnoise(h, w, 72, seed + 2)
    midn = 0.008 * fnoise(h, w, 16, seed + 3) + 0.005 * fnoise(h, w, 5.2, seed + 4)
    r = rng(seed + 6)
    wn = r.standard_normal((h, w)).astype(np.float32)
    fib = np.zeros_like(wn)
    for t in range(-6, 7):
        fib += np.roll(wn, (int(round(t * 0.35)), t), axis=(0, 1))
        fib += np.roll(wn, (t, int(round(t * 0.5))), axis=(0, 1)) * 0.6
    fib = blur(fib / 21.0, 1.2)
    fib = fib / max(1e-3, float(np.abs(fib).std()) * 2.5)
    grain = blur(r.standard_normal((h, w)).astype(np.float32), 0.6)
    grain = grain / (grain.std() + 1e-6)
    hue = np.clip(fnoise(h, w, 140, seed + 8), -1.5, 1.5)   # 299r1b: odcien tylko lekko (bez szarozielonych plam w rogach)
    v = 1 + (big + midn) * k + 0.014 * np.clip(fib, -1, 1) * k + 0.006 * np.clip(grain, -2.5, 2.5)
    col = b[None, None] * v[..., None]
    col = col * np.stack([1 + 0.010 * hue, np.ones_like(hue), 1 - 0.014 * hue], -1)
    return np.clip(col, 0, 1)


def sheet_age(col, frame, burn=0.22, burn_w=52, seed=7, line=True):
    """299r1: winieta arkusza jak makieta (makiety297.sheet_edge296, skala 2): brzegi do ok. 26% ciemniejsze, dol i prawa mocniej
    (swiatlo z lewej gory), przypalony braz przy krawedzi, ciemna linia cienia ramy; lekki spadek jasnosci ku prawemu dolowi."""
    h, w = col.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    dl, dr, dt, db = xx - frame, (w - 1 - frame) - xx, yy - frame, (h - 1 - frame) - yy
    n = fnoise(h, w, 28, seed) * 10
    ev = (0.55 * np.exp(-np.clip(dt + n, 0, None) / 60) + 0.55 * np.exp(-np.clip(dl + n, 0, None) / 60) +
          1.00 * np.exp(-np.clip(db + n, 0, None) / 92) + 0.95 * np.exp(-np.clip(dr + n, 0, None) / 92))
    ev = np.clip(ev, 0, 1.3)
    # 299r1b: brzegi i rogi TYLKO ciemniejsze, bez zmiany odcienia (wczesniej domieszka brazu + rozjasnienie lewej gory dawaly plamy:
    # pomaranczowy lewy gorny rog, szarozielony prawy gorny - uwaga Jeffa o plamach); bez rozjasniania ponad srodek arkusza
    L = col.mean(2)
    lim = float(np.median(L)) * (1.05 - 0.07 * np.clip(ev * 2.5, 0, 1))   # jasne plamy szumu przy brzegu nie jasniejsze niz srodek
    col = col * np.minimum(1.0, lim / np.maximum(L, 1e-4))[..., None]
    kk = np.clip(burn * 1.1 * ev, 0, 0.36)
    col = col * (1 - kk)[..., None]
    if line:
        lin = lambda q, L: np.clip(1 - np.clip(q, 0, None) / L, 0, 1)
        a = np.maximum(np.maximum(0.40 * lin(dt, 12), 0.38 * lin(dl, 12)), np.maximum(0.22 * lin(db, 8), 0.22 * lin(dr, 8)))
        col = col * (1 - 0.62 * a[..., None])
    g = 1.0 - 0.04 * (0.55 * xx / max(w, 1) + 0.45 * yy / max(h, 1))
    return np.clip(col * g[..., None], 0, 1)


def tex_brass(w, h, seed, scale=1.0):
    global _BRASS
    if _BRASS is None:
        _BRASS = load('mosiadz_tekstura.png')[..., :3]
    t = _BRASS
    th, tw = t.shape[:2]
    ys = ((np.arange(h) * scale).astype(int) + seed * 53) % th
    xs = ((np.arange(w) * scale).astype(int) + seed * 97) % tw
    p = t[ys][:, xs]
    m = p.reshape(-1, 3).mean(0)
    # plamy patyny tekstury wyciszone (45%) + szczotkowanie poziome - duze tabliczki bez "moro"
    brush = noise(h, w, 2.0, seed + 17, 2)
    brush = np.asarray(Image.fromarray(brush.astype(np.float32), 'F').resize((max(1, w // 8), h), Image.BILINEAR).resize((w, h), Image.BILINEAR))
    return np.clip(m + (p - m) * 0.45 + brush[..., None] * 0.025, 0, 1)


def tex_brass_smooth(w, h, seed):
    """Mosiadz szczotkowany bez plam patyny (recenzja 299: Done jak na makiecie - gladki): sredni kolor tekstury + poziome rysy
    (szum rozciagniety 24x w poziomie) + lekki gradient pionowy (swiatlo z gory)."""
    global _BRASS
    if _BRASS is None:
        _BRASS = load('mosiadz_tekstura.png')[..., :3]
    m = _BRASS.reshape(-1, 3).mean(0)
    m = m * 1.12   # tekstura z patyna jest ciemniejsza od czystego mosiadzu
    st = noise(h, max(2, w // 24), 1.2, seed + 23, 2)
    st = np.asarray(Image.fromarray(st.astype(np.float32), 'F').resize((w, h), Image.BILINEAR))
    fine = noise(h, w, 0.8, seed + 29, 1)
    y = np.linspace(0, 1, h, dtype=np.float32)[:, None]
    g = 1.06 - 0.16 * y
    v = g * (1 + st * 0.035 + fine * 0.012)
    return np.clip(m[None, None, :] * v[..., None], 0, 1)


def tex_iron(w, h, seed, base=IRON, vertical=False):
    n1 = noise(h, w, 24, seed, 4)
    n2 = noise(h, w, 3, seed + 7, 2)
    streak = noise(h if vertical else 4, 4 if vertical else w, 40, seed + 3, 3)
    streak = np.asarray(Image.fromarray(streak.astype(np.float32), 'F').resize((w, h), Image.BILINEAR))
    v = 1 + n1 * 0.07 + n2 * 0.035 + streak * 0.05
    return np.clip(hexc(base)[None, None, :] * v[..., None] * np.array([0.98, 1.0, 1.05], np.float32), 0, 1)


def tex_leather(w, h, seed, base=LEATHER):
    n1 = noise(h, w, 30, seed, 4)
    grain = noise(h, w, 1.6, seed + 11, 2)
    pebble = np.clip(grain, -1.5, 1.5)
    v = 1 + n1 * 0.08 + pebble * 0.06
    return np.clip(hexc(base)[None, None, :] * v[..., None], 0, 1)


def tex_wax(w, h, seed, base=WAX):
    n1 = noise(h, w, 18, seed, 4)
    n2 = noise(h, w, 2.5, seed + 5, 2)
    v = 1 + n1 * 0.10 + n2 * 0.04
    return np.clip(hexc(base)[None, None, :] * v[..., None], 0, 1)


def lit(tex, A, width, k=1.0, hi=0.55, lo=0.55):
    """Tekstura z faza: jasna krawedz lewa/gora, ciemna prawa/dol."""
    s = bevel(A, width, k)
    out = tex * (1 + np.clip(s, 0, 1)[..., None] * hi) * (1 - np.clip(-s, 0, 1)[..., None] * lo)
    return np.clip(out, 0, 1)


def iron_obj(c, A, seed, width=5, base=IRON, vertical=False, rim=True):
    t = lit(tex_iron(c.w, c.h, seed, base, vertical), A, width, 1.0, 0.9, 0.6)
    c.paint(t, A)
    if rim:   # cienki jasny rant u gory (kute zelazo)
        e = np.clip(A - np.roll(A, 1, 0), 0, 1)
        c.paint(IRON_HI, e * 0.55)


def brass_obj(c, A, seed, width=4, dim=1.0, scale=1.0):
    t = lit(tex_brass(c.w, c.h, seed, scale), A, width, 1.0, 0.55, 0.55) * dim
    c.paint(np.clip(t, 0, 1), A)
    e = np.clip(A - np.roll(np.roll(A, 1, 0), 1, 1), 0, 1)
    c.paint(BRASS_HI, e * 0.35)


def rivet(c, cx, cy, d, metal='iron', seed=0):
    r = d / 2.0
    A = m_ellipse(c.w, c.h, cx - r, cy - r, cx + r, cy + r)
    shadow(c, A, 1, 2, 1.2, 0.6)
    if metal == 'iron':
        iron_obj(c, A, seed, max(1.5, d * 0.35), base='#3a3836', rim=False)
    else:
        brass_obj(c, A, seed, max(1.5, d * 0.35))
    hl = m_ellipse(c.w, c.h, cx - r * 0.55, cy - r * 0.6, cx - r * 0.05, cy - r * 0.15)
    c.paint('#ffffff', blur(hl, 0.8) * 0.25)


# ------------------------------------------------------------------ elementy

PAD = 12       # px: cien arkusza na skore (6 j.)
IRONW = 30     # px: rama zelaza 15 j. (recenzja 299: grubsze kute zelazo jak na makiecie)
STRIP = 4      # px: mosiezna listwa 2 j.
FR_S = 256     # px: obrazek ramy (128 j.)
FR_NS = 96     # px: brzeg 9 wycinkow (48 j. - miesci kute naroze)


def corner_plate(seed):
    """Kute naroze (lewy gorny): plyta zelaza z faza i mosiezna rozeta, cien na pergaminie - tablica RGBA FR_NS x FR_NS."""
    c = Canvas(FR_NS, FR_NS)
    x0, y0 = PAD - 4, PAD - 4
    s = 80
    A = m_poly(FR_NS, FR_NS, [(x0, y0), (x0 + s, y0), (x0 + s, y0 + 26), (x0 + 36, y0 + 36), (x0 + 26, y0 + s), (x0, y0 + s)])
    shadow(c, A, 2, 3, 3, 0.55)
    iron_obj(c, A, seed, 4, base='#26231f')
    cx = cy = x0 + 20
    R = 15
    ring = m_ellipse(FR_NS, FR_NS, cx - R, cy - R, cx + R, cy + R)
    shadow(c, ring, 1, 2, 1.5, 0.6)
    brass_obj(c, ring, seed + 1, 3)
    inner = m_ellipse(FR_NS, FR_NS, cx - 6, cy - 6, cx + 6, cy + 6)
    c.paint(BRASS_LO, np.clip(ring - blur(inner, 1.0) * 0, 0, 1) * 0)
    c.paint('#3a2a10', inner * 0.55)
    brass_obj(c, m_ellipse(FR_NS, FR_NS, cx - 4, cy - 4, cx + 4, cy + 4), seed + 2, 2)
    rivet(c, x0 + s - 9, y0 + 9, 7, 'iron', seed + 3)
    rivet(c, x0 + 9, y0 + s - 9, 7, 'iron', seed + 4)
    return c.rgba()


def frame(corners, seed):
    """Rama arkusza 9 wycinkow (srodek przezroczysty - pod spodem pergamin parch_fill): cien PAD, zelazo 12 j., mosiezna listwa 2 j.,
    cien wewnetrzny 8 j.; kute naroza w rogach z listy corners ('tl','tr','bl','br')."""
    S = FR_S
    c = Canvas(S, S)
    outer = m_rect(S, S, PAD, PAD, S - PAD, S - PAD, 3)
    inner_iron = m_rect(S, S, PAD + IRONW, PAD + IRONW, S - PAD - IRONW, S - PAD - IRONW, 0)
    inner_strip = m_rect(S, S, PAD + IRONW + STRIP, PAD + IRONW + STRIP, S - PAD - IRONW - STRIP, S - PAD - IRONW - STRIP, 0)
    shadow(c, outer, 0, 6, 9, 0.55)
    band = np.clip(outer - inner_iron, 0, 1)
    iron_obj(c, band, seed, 6)
    strip = np.clip(inner_iron - inner_strip, 0, 1)
    brass_obj(c, strip, seed + 1, 2)
    # cien wewnetrzny na pergaminie (pergamin pod rama)
    d = blur(np.clip(1 - inner_strip, 0, 1), 6) * inner_strip
    c.paint('#1a0f06', d * 0.55)
    cp = corner_plate(seed + 9)
    for k in corners:
        p = cp
        if 'r' in k:
            p = p[:, ::-1]
        if 'b' in k:
            p = p[::-1]
        p = np.ascontiguousarray(p)
        c.paste(p, 0 if 'l' in k else S - FR_NS, 0 if 't' in k else S - FR_NS)
    return c


def parch_sheet(gw, gh, seed, line=True):
    """299r1: pergamin jednego arkusza w natywnej 4K (gw x gh jednostek -> 2x px) z winieta wpieczona wzgledem brzegow tego arkusza
    (rama zachodzi ok. 9 j. na pergamin) - rozciaganie tylko o roznice wysokosci ekranu (kilka %), bez kafla."""
    W, H = int(gw * 2), int(gh * 2)
    t = tex_parch(W, H, seed, PARCH_MID, 0.55)
    t = sheet_age(t, 18 if line else 6, 0.22, 52, seed + 5, line)
    c = Canvas(W, H)
    c.paint(t, 1.0)
    return c


def plate_from_src(h_px=68, dim=1.0):
    src = load('tabliczka_mosiezna_9slice.png')
    im = Image.fromarray(np.clip(src * 255, 0, 255).astype(np.uint8), 'RGBA')
    if h_px != 68:
        im = im.resize((int(round(400 * h_px / 68.0)), h_px), Image.LANCZOS)
    a = np.asarray(im).astype(np.float32) / 255.0
    if dim != 1.0:
        a[..., :3] *= dim
    return a


def wax_seal(D, seed):
    c = Canvas(D, D)
    g = rng(seed)
    ang = np.linspace(0, 2 * np.pi, 48, endpoint=False)
    rr = D * 0.44 * (1 + (g.random(48) - 0.5) * 0.08)
    pts = [(D / 2 + r * np.cos(a), D / 2 + r * np.sin(a)) for r, a in zip(rr, ang)]
    A = blur(m_poly(D, D, pts), 0.6)
    shadow(c, A, 2, 4, 4, 0.6)
    t = lit(tex_wax(D, D, seed), A, D * 0.08, 1.0, 0.6, 0.6)
    c.paint(t, A)
    # wglebiony krag na liczbe
    R = D * 0.30
    ring = m_ellipse(D, D, D / 2 - R, D / 2 - R, D / 2 + R, D / 2 + R)
    rim = np.clip(ring - m_ellipse(D, D, D / 2 - R + 3, D / 2 - R + 3, D / 2 + R - 3, D / 2 + R - 3), 0, 1)
    c.paint('#4a0c08', rim * 0.55)
    c.paint('#ffb0a0', np.roll(np.roll(rim, 1, 0), 1, 1) * 0.12)
    c.paint('#5a0d09', ring * 0.18)
    return c


def arrow_boss(D, seed, hover=False):
    c = Canvas(D, D)
    m = 4
    A = m_ellipse(D, D, m, m, D - m, D - m)
    shadow(c, A, 2, 3, 3, 0.6)
    brass_obj(c, A, seed, 5, dim=1.12 if hover else 1.0)
    inner = m_ellipse(D, D, m + 8, m + 8, D - m - 8, D - m - 8)
    iron_obj(c, inner, seed + 1, 4, base='#23201d' if not hover else '#2f2b27', rim=False)
    c.paint('#000000', np.clip(inner - blur(inner, 3), 0, 1) * 0.0)
    cx, cy = D / 2, D / 2
    tri = m_poly(D, D, [(cx - 14, cy), (cx + 8, cy - 15), (cx + 3, cy), (cx + 8, cy + 15)])
    shadow(c, tri, 1, 2, 1.5, 0.7)
    brass_obj(c, tri, seed + 2, 2, dim=1.15 if hover else 1.0)
    return c


def casing(seed):
    W, H = 940, 80
    c = Canvas(W, H)
    A = m_chamfer(W, H, 6, 8, W - 6, H - 8, 10)
    shadow(c, A, 0, 4, 5, 0.6)
    iron_obj(c, A, seed, 6)
    hole = m_rect(W, H, 22, 14, W - 22, H - 14, 4)
    c.paint('#000000', blur(hole, 2) * 0.35 * hole)
    for x in (16, W - 16):
        rivet(c, x, H / 2 - 16, 9, 'brass', seed + x)
        rivet(c, x, H / 2 + 16, 9, 'brass', seed + x + 1)
    return c


def groove(w, h, seed):
    c = Canvas(w, h)
    A = m_rect(w, h, 0, 0, w, h, 6)
    c.paint('#24180e', A)
    t = tex_leather(w, h, seed, '#2a1c10')
    c.paint(t, A * 0.6)
    ins = blur(np.clip(1 - m_rect(w, h, 6, 6, w - 6, h - 6, 4), 0, 1), 4) * A
    c.paint('#000000', ins * 0.7)
    e = np.clip(A - np.roll(A, -1, 0), 0, 1)
    c.paint(BRASS_HI, e * 0.35)
    return c


def fill_brass(w, h, seed):
    c = Canvas(w, h)
    y = np.linspace(0, 1, h, dtype=np.float32)[:, None] * np.ones((1, w), np.float32)
    t = tex_brass(w, h, seed, 0.5)
    prof = 1.15 - 0.45 * y + 0.25 * np.exp(-((y - 0.25) / 0.12) ** 2)
    c.paint(np.clip(t * prof[..., None], 0, 1), 1.0)
    c.paint(BRASS_LO, (y > 0.88).astype(np.float32) * 0.6)
    return c


def metal_obj(c, A, metal, seed, width=2):
    if metal == 'iron':
        iron_obj(c, A, seed, width, base='#4a4642', rim=False)
    elif metal == 'brass':
        brass_obj(c, A, seed, width, dim=1.12)
    else:
        base = {'silver': '#c4c9cf', 'copper': '#b8683a', 'steel': '#6e747c', 'bronze': '#9c7a3c'}[metal]
        t = lit(np.ones((c.h, c.w, 3), np.float32) * hexc(base), A, width, 1.0, 0.6, 0.55)
        c.paint(t, A)


def chain(seed, flip=False):
    """299r1: lancuch maestera jak na makiecie - cienkie owalne ogniwa z siedmiu metali (zloto, srebro, miedz, zelazo, stal, braz),
    na przemian front (owal) i bok (waska belka), cien na skore; od strony obudowy (prawy koniec) ogniwo wchodzi pod obudowe."""
    W, H = 260, 48
    c = Canvas(W, H)
    metals = ['brass', 'copper', 'steel', 'silver', 'brass', 'iron', 'bronze']
    cy = H / 2
    x = 6
    k = 0
    while x < W - 10:
        front = k % 2 == 0
        if front:
            lw, lh, th = 46, 24, 4.5
            A = m_ellipse(W, H, x, cy - lh / 2, x + lw, cy + lh / 2)
            hole = m_ellipse(W, H, x + th, cy - lh / 2 + th, x + lw - th, cy + lh / 2 - th)
            R = np.clip(A - hole, 0, 1)
            step = lw - 10
        else:
            lw, lh = 34, 7
            R = m_rect(W, H, x, cy - lh / 2, x + lw, cy + lh / 2, 3.5)
            step = lw - 8
        shadow(c, R, 1, 3, 2, 0.65)
        metal_obj(c, R, metals[k % len(metals)], seed + k, 1.6)
        x += step
        k += 1
    if flip:
        c.rgb = c.rgb[:, ::-1].copy()
        c.a = c.a[:, ::-1].copy()
    return c


def perk_rod(seed):
    """299r1: precik laczacy pare perkow (gora-dol) - kute zelazo z mosiezna linia swiatla, rozciagany w pionie (jednolity wzdluz)."""
    W, H = 16, 64
    c = Canvas(W, H)
    A = m_rect(W, H, 4, 0, 12, H, 0)
    shadow(c, A, 1, 0, 1.5, 0.55)
    iron_obj(c, A, seed, 2, base='#2c2824', rim=False, vertical=True)
    hl = m_rect(W, H, 6, 0, 8, H, 0)
    c.paint(BRASS_HI, hl * 0.55)
    return c


def attr_plate(state, seed):
    W, H = 108, 212
    c = Canvas(W, H)
    A = m_rect(W, H, 2, 2, W - 2, H - 2, 6)
    shadow(c, A, 0, 4, 4, 0.5)
    base = '#2c2926' if state == 'n' else ('#38332e' if state == 'h' else '#3a342c')
    iron_obj(c, A, seed, 6, base=base, vertical=True)
    for y0 in (8, H - 22):
        band = m_rect(W, H, 6, y0, W - 6, y0 + 14, 2)
        brass_obj(c, band, seed + y0, 2, dim=1.0 if state != 'n' else 0.9)
        rivet(c, 16, y0 + 7, 6, 'iron', seed + y0 + 1)
        rivet(c, W - 16, y0 + 7, 6, 'iron', seed + y0 + 2)
    if state == 's':
        rim = np.clip(A - m_rect(W, H, 6, 6, W - 6, H - 6, 4), 0, 1)
        brass_obj(c, rim, seed + 9, 2, dim=1.1)
    return c


def tile(state, seed):
    W, H = 298, 212
    c = Canvas(W, H)
    A = m_rect(W, H, 0, 0, W, H, 3)
    # 299r5 (R4-51): kafle cieplejsze i jasniejsze jak makieta-postac (#dbbb80 na zdjeciu makiety; r4 #bd9d66 - w grze szarawe)
    mid = '#cbab72' if state == 'n' else ('#d8b97f' if state == 'h' else '#e2c58f')
    c.paint(tex_parch(W, H, seed, mid, 0.5), A)
    ins = blur(np.clip(1 - m_rect(W, H, 4, 4, W - 4, H - 4, 2), 0, 1), 3) * A
    c.paint('#3a2410', ins * 0.55)
    rim = np.clip(A - m_rect(W, H, 2, 2, W - 2, H - 2, 2), 0, 1)
    c.paint('#3a2814', rim * 0.8)
    if state == 's':
        bar = m_rect(W, H, 2, 2, 14, H - 2, 0)
        brass_obj(c, bar, seed + 3, 3)
    return c


def pip(full, seed):
    W, H = 16, 32
    c = Canvas(W, H)
    A = m_rect(W, H, 2, 2, W - 2, H - 2, 3)
    if full:
        shadow(c, A, 1, 1, 1, 0.5)
        brass_obj(c, A, seed, 2)
    else:
        c.paint('#6b522f', A * 0.55)
        ins = blur(np.clip(1 - m_rect(W, H, 4, 4, W - 4, H - 4, 2), 0, 1), 1.5) * A
        c.paint('#2a1a0c', ins * 0.7)
    return c


def eyelet(full, seed):
    D = 56
    c = Canvas(D, D)
    A = m_ellipse(D, D, 2, 2, D - 2, D - 2)
    hole = m_ellipse(D, D, 12, 12, D - 12, D - 12)
    ring = np.clip(A - hole, 0, 1)
    shadow(c, A, 1, 2, 2, 0.5)
    iron_obj(c, ring, seed, 3, base='#34302b', rim=False)
    if full:
        brass_obj(c, hole, seed + 1, 4)
    else:
        c.paint('#1c130b', hole)
        c.paint('#000000', blur(np.clip(1 - hole, 0, 1), 3) * hole * 0.8)
    return c


def round_btn(D, seed, field='#3a2a1c', state='n'):
    """Okragly medalion: mosiezna obrecz z polyskiem (swiatlo z lewej gory), wglebione pole. 299r3b (recenzja: "+" szarobrazowy, matowy):
    obrecz jasniejsza, waski jasny rant wewnetrzny, pole z ciepla glebia; nieaktywny ('d') tylko ciemniejszy, BEZ szarosci."""
    c = Canvas(D, D)
    A = m_ellipse(D, D, 3, 3, D - 3, D - 3)
    shadow(c, A, 0, 3, 3, 0.55)
    dim = {'h': 1.22, 'p': 0.9, 'd': 0.8}.get(state, 1.1)
    brass_obj(c, A, seed, 5, dim=dim)
    yy, xx = np.mgrid[0:D, 0:D].astype(np.float32)
    r = np.sqrt((xx - D * 0.38) ** 2 + (yy - D * 0.34) ** 2) / D
    c.paint('#fff0c0', A * np.clip(1 - r * 3.2, 0, 1) * 0.22)
    inner = m_ellipse(D, D, 12, 12, D - 12, D - 12)
    lip = np.clip(m_ellipse(D, D, 10, 10, D - 10, D - 10) - inner, 0, 1)
    c.paint('#f2d890', lip * 0.55 * min(1.0, dim))
    f = hexc(field) * (1.12 if state == 'h' else 1.0)
    rr = np.sqrt((xx - D / 2) ** 2 + (yy - D * 0.42) ** 2) / (D / 2)
    fc = np.clip(f[None, None, :] * (1.25 - 0.45 * rr[..., None]), 0, 1)
    c.paint(fc, inner)
    c.paint('#000000', blur(np.clip(1 - inner, 0, 1), 4) * inner * 0.55)
    return c


def icon_frame(seed):
    S = 304
    c = Canvas(S, S)
    A = m_rect(S, S, 0, 0, S, S, 2)
    hole = m_rect(S, S, 12, 12, S - 12, S - 12, 0)
    band = np.clip(A - hole, 0, 1)
    shadow(c, A, 0, 4, 4, 0.0)
    iron_obj(c, band, seed, 4)
    # passe-partout: ciemna linia wewnatrz (6 px)
    pp = np.clip(hole - m_rect(S, S, 16, 16, S - 16, S - 16, 0), 0, 1)
    c.paint('#1c140c', pp * 0.85)
    for x, y in ((6, 6), (S - 6, 6), (6, S - 6), (S - 6, S - 6), (S / 2, 6), (S / 2, S - 6), (6, S / 2), (S - 6, S / 2)):
        rivet(c, x, y, 7, 'brass', seed + int(x + y))
    return c


def perk_bed(w, h, seed):
    """Loze planszy perkow: pergamin wglebiony, rama kutego zelaza 4 j. z mosiezna listwa 1 j. po wewnetrznej (299r1: plansza w ramie
    jak na makiecie, nie cienka linia)."""
    c = Canvas(w, h)
    A = np.ones((h, w), np.float32)
    c.paint(tex_parch(w, h, seed, '#bd9c68', 0.5), A)
    ins = blur(np.clip(1 - m_rect(w, h, 10, 10, w - 10, h - 10, 0), 0, 1), 10)
    c.paint('#2e1c0c', ins * 0.6)
    rim = np.clip(A - m_rect(w, h, 8, 8, w - 8, h - 8, 0), 0, 1)
    iron_obj(c, rim, seed + 1, 3, base='#26221e', rim=True)
    strip = np.clip(m_rect(w, h, 8, 8, w - 8, h - 8, 0) - m_rect(w, h, 10, 10, w - 10, h - 10, 0), 0, 1)
    brass_obj(c, strip, seed + 2, 1, dim=0.9)
    return c


def perk_line(w, h, seed):
    c = Canvas(w, h)
    y = np.arange(h, dtype=np.float32)[:, None] * np.ones((1, w), np.float32)
    band = ((y >= 10) & (y < 18)).astype(np.float32)
    c.paint('#000000', np.clip(1 - np.abs(y - 21) / 5, 0, 1) * 0.35)
    brass_obj(c, band, seed, 2, scale=0.5)
    return c


def stick(seed):
    W, H = 62, 480
    c = Canvas(W, H)
    line = m_rect(W, H, W / 2 - 2, 70, W / 2 + 2, H - 70, 1)
    shadow(c, line, 1, 0, 1.2, 0.45)
    iron_obj(c, line, seed, 1.5, base='#3c3833', rim=False)
    head = m_poly(W, H, [(W / 2 - 12, 58), (W / 2 + 12, 58), (W / 2, 86)])
    shadow(c, head, 1, 2, 1.5, 0.6)
    brass_obj(c, head, seed + 1, 2)
    return c


def limit_ind(seed):
    W, H = 80, 140
    c = Canvas(W, H)
    head = m_poly(W, H, [(W / 2, 8), (W / 2 + 14, 38), (W / 2 - 14, 38)])
    shadow(c, head, 1, 2, 1.5, 0.6)
    brass_obj(c, head, seed, 2, dim=0.85)
    line = m_rect(W, H, W / 2 - 2, 36, W / 2 + 2, 70, 1)
    iron_obj(c, line, seed + 1, 1.5, base='#3c3833', rim=False)
    return c


def shield_mask(W, H):
    x0, x1, y0, y1 = 30, W - 30, 24, H - 26
    cx = W / 2
    pts = [(x0, y0 + 6), (x0 + 6, y0), (x1 - 6, y0), (x1, y0 + 6), (x1, y0 + (y1 - y0) * 0.55),
           (cx + (x1 - cx) * 0.55, y1 - 14), (cx, y1), (cx - (cx - x0) * 0.55, y1 - 14), (x0, y0 + (y1 - y0) * 0.55)]
    return m_poly(W, H, pts)


def perk(kind, seed):
    W, H = 160, 172
    c = Canvas(W, H)
    A = shield_mask(W, H)
    if kind in ('iron', 'iron_d'):
        shadow(c, A, 1, 3, 3, 0.6)
        iron_obj(c, A, seed, 5, base='#2a2622' if kind == 'iron' else '#1e1b18')
        rim = np.clip(A - blur(A, 3) * 0 - np.clip(A * 0, 0, 1), 0, 1)
        e = np.clip(A - shrink(A, 5), 0, 1)
        brass_obj(c, e, seed + 1, 2, dim=1.0 if kind == 'iron' else 0.55)
    elif kind == 'brass':
        shadow(c, A, 1, 3, 3, 0.6)
        brass_obj(c, A, seed, 7, dim=1.08)
        e = np.clip(A - shrink(A, 4), 0, 1)
        c.paint(BRASS_LO, e * 0.6)
        hl = blur(m_ellipse(W, H, 50, 34, 100, 70), 6) * A
        c.paint('#fff4d0', hl * 0.25)
    else:   # tloczenie w pergaminie (emb 40% / emb6 60%)
        al = 0.40 if kind == 'emb' else 0.60
        e = np.clip(A - shrink(A, 4), 0, 1)
        c.paint('#3a2410', np.roll(np.roll(e, 1, 0), 1, 1) * al)
        c.paint('#f4e2b8', np.roll(np.roll(e, -1, 0), -1, 1) * al * 0.6)
        c.paint('#5a3c1c', A * al * 0.18)
    return c


def shrink(A, px):
    return np.clip((blur(A, px * 0.7) - 0.5) * 6 + 0.5, 0, 1) * A


def trait_ring(seed):
    D = 112
    c = Canvas(D, D)
    A = m_ellipse(D, D, 2, 2, D - 2, D - 2)
    hole = m_ellipse(D, D, 10, 10, D - 10, D - 10)
    ring = np.clip(A - hole, 0, 1)
    shadow(c, ring, 1, 2, 2, 0.5)
    brass_obj(c, ring, seed, 3)
    c.paint('#120c06', np.clip(hole - shrink(hole, 6), 0, 1) * 0.45)
    return c


def plinth(seed):
    W, H = 704, 80
    c = Canvas(W, H)
    A = m_chamfer(W, H, 0, 0, W, H, 6)
    shadow(c, A, 0, -6, 6, 0.4)
    iron_obj(c, A, seed, 5, base='#26231f')
    c.paint(IRON_HI, (np.arange(H)[:, None] < 3).astype(np.float32) * A * 0.5)
    for x in (24, W - 24):
        rivet(c, x, H / 2, 14, 'iron', seed + x)
    return c


def chamber_bg(seed):
    W, H = 752, 1604
    c = Canvas(W, H)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    u, v = xx / W, yy / H
    base = hexc('#271d14')
    warm = hexc('#52412e')
    d = np.sqrt(((u - 0.5) / 0.55) ** 2 + ((v - 0.42) / 0.62) ** 2)
    glow = np.clip(1 - d, 0, 1) ** 1.5
    t = base[None, None] + (warm - base)[None, None] * glow[..., None]
    # snop swiatla z lewej gory
    beam = np.clip(1 - np.abs((u - 0.15) - (v - 0.05) * 0.55) / 0.22, 0, 1) * np.clip(1 - v * 1.3, 0, 1)
    t = t + hexc('#f0d8a0')[None, None] * (beam[..., None] * 0.08)
    n = noise(H, W, 60, seed, 4)
    t = t * (1 + n[..., None] * 0.04)
    # winieta i cien podlogi pod stopami (na wys. cokolu)
    vig = np.clip(d - 0.55, 0, 1) * 0.7
    t = t * (1 - vig[..., None])
    floor = np.clip(1 - np.sqrt(((u - 0.55) / 0.42) ** 2 + ((v - 0.935) / 0.03) ** 2), 0, 1)
    t = t * (1 - floor[..., None] * 0.45)
    c.paint(np.clip(t, 0, 1), 1.0)
    return c


def chamber_arch(seed):
    """Ostroluk z kutego zelaza nad postacia (pod modelem): plyty zelaza w lukach + obrecz z nitami + zwornik. 9 wycinkow: gora 280 j."""
    W, H = 752, 600
    c = Canvas(W, H)
    top, spring = 34, 560
    cx = W / 2
    # luk ostry: dwa luki kola o promieniu R z srodkami na linii poczatku luku
    R = W * 0.82
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)

    def inside(off):
        x0l = cx + (W / 2 - 40 - off) - R   # srodek lewego luku (prawa strona)
        ok = (yy >= spring) | (((xx - (W - 40 - off - R + 0)) ** 2 + (yy - spring) ** 2 <= R ** 2) &
                               ((xx - (40 + off + R)) ** 2 + (yy - spring) ** 2 <= R ** 2))
        ok &= (xx >= 40 + off) & (xx <= W - 40 - off) & (yy >= top + off)
        return ok.astype(np.float32)

    ins = inside(0)
    ins = np.asarray(Image.fromarray((ins * 255).astype(np.uint8)).resize((W, H), Image.BILINEAR)).astype(np.float32) / 255
    ins_s = blur(ins, 0.8)
    plate = np.clip(1 - ins_s, 0, 1)
    plate[spring + 30:] = 0
    plate = plate * (yy < spring + 30)
    iron_obj(c, plate, seed, 4, base='#211e1b', vertical=True)
    # obrecz luku 16 px
    ins2 = blur(inside(16), 0.8)
    rim = np.clip(ins_s - ins2, 0, 1) * (yy < spring + 30)
    shadow(c, rim, 2, 4, 4, 0.6)
    iron_obj(c, rim, seed + 1, 4, base='#34302b')
    # cien obreczy na scenie
    c.paint('#000000', np.clip(blur(1 - ins2, 8) * ins2 - 0.0, 0, 1) * 0.35 * (yy < spring + 60))
    # nity na obreczy
    for t in np.linspace(0.08, 0.92, 9):
        side = -1 if t < 0.5 else 1
        tt = t if t < 0.5 else 1 - t
        ang = (np.pi / 2) * (1 - tt * 2)
        x = cx + side * (W / 2 - 48 - (R - R * np.cos(ang * 0.55)) * 0.0)
        # punkt na luku: parametr wysokosci
        y = top + 8 + (spring - top - 8) * (tt * 2) ** 1.6
        xs = np.where(ins2[int(min(H - 1, y))] > 0.5)[0]
        if len(xs) == 0:
            continue
        x = (xs[0] - 8) if side < 0 else (xs[-1] + 8)
        rivet(c, x, y, 7, 'iron', seed + int(y))
    # zwornik
    ks = m_poly(W, H, [(cx - 22, top - 4), (cx + 22, top - 4), (cx + 14, top + 52), (cx - 14, top + 52)])
    shadow(c, ks, 2, 3, 3, 0.6)
    iron_obj(c, ks, seed + 5, 4, base='#3a3631')
    rivet(c, cx, top + 22, 10, 'brass', seed + 6)
    # plyta: nity w lukach
    for x, y in ((70, 80), (W - 70, 80), (64, 300), (W - 64, 300)):
        rivet(c, x, y, 8, 'iron', seed + x + y)
    return c


def tab(state, seed):
    W, H = 244, 88
    c = Canvas(W, H)
    A = m_chamfer(W, H, 2, 2, W - 2, H, 10)
    A[-2:] = A[-3]
    # recenzja 299: rama z czarnego zelaza (8 px = 4 j.) i mosiezna listwa wewnetrzna (4 px = 2 j.) - zasada "zelazo + listwa"
    shadow(c, A, 0, 3, 3, 0.55)
    iron_obj(c, A, seed, 4, base='#26231f')
    A2 = m_chamfer(W, H, 10, 10, W - 10, H, 7)     # wewnetrzny brzeg zelaza (shrink rozmywa, nie przesuwa krawedzi)
    A2[-2:] = A2[-3]
    A3 = m_chamfer(W, H, 14, 14, W - 14, H, 5)
    A3[-2:] = A3[-3]
    strip = np.clip(A2 - A3, 0, 1)
    brass_obj(c, strip, seed + 1, 1.5, dim={'n': 0.85, 'h': 1.0, 's': 1.12}[state])
    if state == 's':
        field = lit(tex_leather(W, H, seed, '#4a3020'), A3, 4, 1.0, 0.35, 0.35)
    else:
        field = lit(tex_iron(W, H, seed + 2, '#34302c' if state == 'h' else '#2a2724'), A3, 4, 1.0, 0.5, 0.4)
    c.paint(field, A3)
    c.paint('#000000', blur(np.clip(1 - A3, 0, 1), 3) * A3 * 0.45)
    return c


def icon(kind, seed):
    D = 40
    c = Canvas(D, D)
    if kind == 'star':
        pts = []
        for i in range(14):
            r = 18 if i % 2 == 0 else 8
            a = -np.pi / 2 + i * np.pi / 7
            pts.append((D / 2 + r * np.cos(a), D / 2 + r * np.sin(a)))
        A = m_poly(D, D, pts)
    elif kind == 'book':   # klepsydra edukacji (makieta: link)
        A = np.clip(m_poly(D, D, [(8, 4), (32, 4), (22, 20), (32, 36), (8, 36), (18, 20)]), 0, 1)
    else:   # pieczec decyzji
        A = m_ellipse(D, D, 6, 6, 34, 34)
        A = np.clip(A + m_rect(D, D, 16, 2, 24, 10, 1), 0, 1)
    shadow(c, A, 1, 2, 1.2, 0.7)
    brass_obj(c, A, seed, 2)
    return c


def drop_bg(seed):
    S = 96
    c = Canvas(S, S)
    A = m_rect(S, S, 0, 0, S, S, 4)
    c.paint(tex_leather(S, S, seed, '#2e1e14'), A)
    rim = np.clip(A - m_rect(S, S, 6, 6, S - 6, S - 6, 2), 0, 1)
    iron_obj(c, rim, seed + 1, 2, rim=False)
    return c


def row_hover(seed):
    W, H = 96, 48
    c = Canvas(W, H)
    A = np.ones((H, W), np.float32)
    c.paint(tex_parch(W, H, seed, '#d9bd88', 0.5), A * 0.92)
    bar = m_rect(W, H, 0, 0, 12, H, 0)
    brass_obj(c, bar, seed + 1, 2)
    return c


def rule_line(seed):
    W, H = 32, 8
    c = Canvas(W, H)
    y = np.arange(H, dtype=np.float32)[:, None] * np.ones((1, W), np.float32)
    c.paint('#2a1a0c', ((y >= 4) & (y < 6)).astype(np.float32) * 0.5)
    c.paint('#8a6a30', ((y >= 2) & (y < 4)).astype(np.float32) * 0.95)
    return c


def rule_star(seed):
    D = 40
    c = Canvas(D, D)
    pts = []
    for i in range(14):
        r = 16 if i % 2 == 0 else 6
        a = -np.pi / 2 + i * np.pi / 7
        pts.append((D / 2 + r * np.cos(a), D / 2 + r * np.sin(a)))
    A = m_poly(D, D, pts)
    shadow(c, A, 1, 1, 1, 0.5)
    brass_obj(c, A, seed, 2, dim=0.85)
    return c


def btn_red(state, seed):
    W, H = 320, 104
    c = Canvas(W, H)
    A = m_chamfer(W, H, 4, 6, W - 4, H - 6, 18)
    shadow(c, A, 0, 4, 5, 0.6)
    dim = {'n': 1.0, 'h': 1.12, 'p': 0.88, 'd': 0.55}[state]
    brass_obj(c, A, seed, 4, dim=dim)
    inner = m_chamfer(W, H, 10, 12, W - 10, H - 12, 14)
    t = lit(tex_wax(W, H, seed, '#7e1812'), inner, 6, 1.0, 0.4, 0.5) * dim
    if state == 'd':
        g = t.mean(-1, keepdims=True)
        t = t * 0.4 + g * 0.6
    c.paint(np.clip(t, 0, 1), inner)
    for x in (24, W - 24):
        rivet(c, x, H / 2, 8, 'brass', seed + x)
    return c


def btn_done(state, seed):
    W, H = 580, 104
    c = Canvas(W, H)
    A = m_chamfer(W, H, 4, 6, W - 4, H - 6, 22)
    shadow(c, A, 0, 4, 5, 0.6)
    dim = {'n': 1.0, 'h': 1.1, 'p': 0.86, 'd': 0.6}[state]
    iron_obj(c, A, seed, 5, base='#24211e')
    inner = m_chamfer(W, H, 14, 16, W - 14, H - 16, 16)
    t = lit(tex_brass_smooth(W, H, seed), inner, 6, 1.0, 0.45, 0.45) * dim
    if state == 'd':
        g = t.mean(-1, keepdims=True)
        t = t * 0.4 + g * 0.6
    c.paint(np.clip(t, 0, 1), inner)
    e = np.clip(inner - shrink(inner, 4), 0, 1)
    c.paint(BRASS_LO, e * 0.7)
    for x in (34, W - 34):
        rivet(c, x, H / 2, 9, 'brass', seed + x)
    return c


# ------------------------------------------------------------------ 299r3 (krytyka R2-47..R2-52)

FR_IRON = '#1e1b18'     # 299r3 (R2-47): rama ciemniejsza i cieplejsza - zdjecie: "ramy srebrne cienkie" (zimny rant IRON_HI)
FR_RIM = '#6e5c44'
STRIP3 = 6              # px: mosiezna listwa 3 j.


def frame3(corners, seed):
    """299r3 (R2-47 "rama B"): rama arkusza 9 wycinkow - czarne kute zelazo 15 j. z cieplym rantem (bez srebrnego polysku), mosiezna listwa
    3 j. z faza, cien wewnetrzny na pergaminie; w rogach katownik L (ramiona 42 j.) z nitami i rozeta - jak na makiecie-postac."""
    S = FR_S
    c = Canvas(S, S)
    outer = m_rect(S, S, PAD, PAD, S - PAD, S - PAD, 3)
    inner_iron = m_rect(S, S, PAD + IRONW, PAD + IRONW, S - PAD - IRONW, S - PAD - IRONW, 0)
    inner_strip = m_rect(S, S, PAD + IRONW + STRIP3, PAD + IRONW + STRIP3, S - PAD - IRONW - STRIP3, S - PAD - IRONW - STRIP3, 0)
    shadow(c, outer, 0, 6, 9, 0.6)
    band = np.clip(outer - inner_iron, 0, 1)
    t = lit(tex_iron(S, S, seed, FR_IRON), band, 6, 1.0, 0.7, 0.6)
    c.paint(t, band)
    e = np.clip(band - np.roll(band, 1, 0), 0, 1)
    c.paint(FR_RIM, e * 0.6)
    # podwojne kucie: ciemny rowek w polowie zelaza
    h = IRONW / 2
    mid = np.clip(m_rect(S, S, PAD + h - 1, PAD + h - 1, S - PAD - h + 1, S - PAD - h + 1, 0)
                  - m_rect(S, S, PAD + h + 1, PAD + h + 1, S - PAD - h - 1, S - PAD - h - 1, 0), 0, 1)
    c.paint('#000000', mid * 0.35)
    strip = np.clip(inner_iron - inner_strip, 0, 1)
    brass_obj(c, strip, seed + 1, 2.5)
    d = blur(np.clip(1 - inner_strip, 0, 1), 6) * inner_strip
    c.paint('#1a0f06', d * 0.55)
    cp = corner_l(seed + 9)
    for k in corners:
        q = cp
        if 'r' in k:
            q = q[:, ::-1]
        if 'b' in k:
            q = q[::-1]
        q = np.ascontiguousarray(q)
        c.paste(q, 0 if 'l' in k else S - FR_NS, 0 if 't' in k else S - FR_NS)
    return c


def corner_l(seed):
    """Katownik L kuty (lewy gorny) FR_NS x FR_NS: ramiona 84 px wzdluz ramy, szerokosc 30 px, faza, 2 nity, mosiezna rozeta w rogu."""
    c = Canvas(FR_NS, FR_NS)
    x0, y0 = PAD - 5, PAD - 5
    L, Wd = 84, 30
    A = np.clip(m_rect(FR_NS, FR_NS, x0, y0, x0 + L, y0 + Wd, 3) + m_rect(FR_NS, FR_NS, x0, y0, x0 + Wd, y0 + L, 3), 0, 1)
    A = A * (1 - m_poly(FR_NS, FR_NS, [(x0 + L - 10, y0 + Wd + 1), (x0 + L + 1, y0 + Wd + 1), (x0 + L + 1, y0 + Wd - 10)]))
    A = A * (1 - m_poly(FR_NS, FR_NS, [(x0 + Wd + 1, y0 + L - 10), (x0 + Wd + 1, y0 + L + 1), (x0 + Wd - 10, y0 + L + 1)]))
    shadow(c, A, 2, 3, 3, 0.6)
    t = lit(tex_iron(FR_NS, FR_NS, seed, '#25211d'), A, 5, 1.0, 0.85, 0.65)
    c.paint(t, A)
    e = np.clip(A - np.roll(np.roll(A, 1, 0), 1, 1), 0, 1)
    c.paint('#8a7454', e * 0.55)
    cx = cy = x0 + Wd / 2
    R = 11
    ring = m_ellipse(FR_NS, FR_NS, cx - R, cy - R, cx + R, cy + R)
    shadow(c, ring, 1, 2, 1.5, 0.6)
    brass_obj(c, ring, seed + 1, 3)
    c.paint('#3a2a10', m_ellipse(FR_NS, FR_NS, cx - 4, cy - 4, cx + 4, cy + 4) * 0.6)
    rivet(c, x0 + L - 18, y0 + Wd / 2, 8, 'brass', seed + 3)
    rivet(c, x0 + Wd / 2, y0 + L - 18, 8, 'brass', seed + 4)
    return c.rgba()


def chain3(seed, flip=False):
    """299r3b (recenzja: "dalej sznurek kolek", kolko na koncu jak litera O, lancuch na liczbie FOCUS): lancuch maestera jak na makiecie -
    krotki (96x24 j.), ogniwa naprzemiennie: frontowe (owal z otworem, rozne metale: mosiadz, miedz, zelazo, srebro - lancuch maestera
    z Cytadeli) i boczne (widziane z krawedzi: cienka listwa z polyskiem), boczne PRZECHODZA przez otwory frontowych (lewe ramie frontowego
    nad bocznym, prawe pod nim - splot w przestrzeni, nie pretki). Koniec przy obudowie: zelazny uchwyt (klin z nitem), nie pierscien."""
    W, H = 192, 48
    c = Canvas(W, H)
    cy = H / 2 + 1
    metals = [('#b08a3a', 'brass'), ('#a8603a', 'copper'), ('#4a4642', 'iron'), ('#b8b4aa', 'silver')]
    # srodki ogniw co 22 px (dlugosc wewnetrzna ogniwa = 34 - 2*6): naprzemiennie frontowe i boczne, boczne siegaja do otworow sasiadow
    P_, LW, LH, TH = 19, 32, 22, 5.5
    def metal(c2, R, col, sd):
        base = hexc(col)
        t = np.ones((H, W, 3), np.float32) * base[None, None, :]
        n = noise(H, W, 6, sd, 2)
        t = np.clip(t * (1 + n[..., None] * 0.05), 0, 1)
        t = lit(t, R, 3.0, 1.0, 0.9, 0.75)
        c2.paint(t, R)
        hl = np.clip(R - np.roll(np.roll(R, 2, 0), 1, 1), 0, 1)
        c2.paint('#fff4d8', hl * 0.35)
    fronts, sides = [], []
    k = 0
    cx = 4 + LW / 2
    while cx + LW / 2 < W - 18:
        lx = cx - LW / 2
        if k % 2 == 0:
            m = metals[(k // 2) % 4]
            A = m_ellipse(W, H, lx, cy - LH / 2, lx + LW, cy + LH / 2)
            hole = m_ellipse(W, H, lx + TH, cy - LH / 2 + TH * 0.9, lx + LW - TH, cy + LH / 2 - TH * 0.9)
            fronts.append((lx, LW, np.clip(A - hole, 0, 1), m))
        else:
            # ogniwo boczne lekko obrocone: plaski owal 10 px z ciemna szczelina (widac grubosc, nie pret)
            R = np.clip(m_ellipse(W, H, lx, cy - 5, lx + LW, cy + 5) - m_ellipse(W, H, lx + 6, cy - 1.3, lx + LW - 6, cy + 1.3), 0, 1)
            sides.append((R, metals[(k // 2 + 2) % 4]))
        cx += P_
        k += 1
    # 1) cienie, 2) frontowe, 3) boczne, 4) lewe ramie kazdego frontowego jeszcze raz NAD bocznym (splot)
    allm = np.zeros((H, W), np.float32)
    for f in fronts:
        allm = np.maximum(allm, f[2])
    for R, _m in sides:
        allm = np.maximum(allm, R)
    shadow(c, allm, 1, 3, 2.0, 0.75)
    for i, (lx, lw, R, m) in enumerate(fronts):
        metal(c, R, m[0], seed + i)
    for i, (R, m) in enumerate(sides):
        metal(c, R, m[0], seed + 20 + i)
        c.paint('#000000', R * 0.25)   # boczne ciemniejsze (dalej od swiatla)
    xx = np.arange(W, dtype=np.float32)[None, :] * np.ones((H, 1), np.float32)
    for i, (lx, lw, R, m) in enumerate(fronts):
        arm = R * (xx < lx + lw * 0.32)
        c2 = Canvas(W, H)
        metal(c2, R, m[0], seed + i)
        c.paint(c2.rgb, arm)
    # uchwyt przy obudowie (prawy koniec): zelazny klin z mosieznym nitem
    lastx = cx - P_ + LW / 2   # koniec ostatniego ogniwa
    G = m_poly(W, H, [(lastx - 8, cy - 4), (W - 12, cy - 11), (W - 2, cy - 11), (W - 2, cy + 11), (W - 12, cy + 11), (lastx - 8, cy + 4)])
    shadow(c, G, 1, 3, 2, 0.7)
    iron_obj(c, G, seed + 40, 3, base='#2c2925')
    rivet(c, W - 8, cy, 7, 'brass', seed + 41)
    if flip:
        c.rgb = c.rgb[:, ::-1].copy()
        c.a = c.a[:, ::-1].copy()
    return c


def chain4(seed, flip=False):
    """299r4 (R3-68: "lancuszki XP jak sznurek kolek"): KUTY lancuch z grafiki B - grube ogniwa z czarnego zelaza (to samo zelazo co rama
    arkusza: faza swiatla z lewej gory, kucie), mosiezny polysk tylko na krawedzi swiatla; ogniwa frontowe (owal z otworem, drut 7 px)
    i boczne (widziane z krawedzi: gruba listwa 12 px ze szczelina) splecione. Koniec przy obudowie: zelazny klin z mosieznym nitem."""
    W, H = 192, 48
    c = Canvas(W, H)
    cy = H / 2 + 1
    P_, LW, LH, TH = 23, 38, 28, 7.0
    fronts, sides = [], []
    k = 0
    cx = 2 + LW / 2
    while cx + LW / 2 < W - 20:
        lx = cx - LW / 2
        if k % 2 == 0:
            A = m_ellipse(W, H, lx, cy - LH / 2, lx + LW, cy + LH / 2)
            hole = m_ellipse(W, H, lx + TH, cy - LH / 2 + TH, lx + LW - TH, cy + LH / 2 - TH)
            fronts.append((lx, LW, np.clip(A - hole, 0, 1)))
        else:
            R = np.clip(m_ellipse(W, H, lx, cy - 6, lx + LW, cy + 6) - m_ellipse(W, H, lx + 8, cy - 1.5, lx + LW - 8, cy + 1.5), 0, 1)
            sides.append(R)
        cx += P_
        k += 1
    allm = np.zeros((H, W), np.float32)
    for f in fronts:
        allm = np.maximum(allm, f[2])
    for R in sides:
        allm = np.maximum(allm, R)
    shadow(c, allm, 1, 3, 2.2, 0.8)

    def forged(c2, R, sd, base):
        iron_obj(c2, R, sd, 3.0, base=base, rim=False)
        hl = np.clip(R - np.roll(np.roll(R, 2, 0), 2, 1), 0, 1)
        c2.paint('#c8a060', hl * 0.45)   # polysk mosiadzu na krawedzi swiatla (lewa gora)
    for i, (lx, lw, R) in enumerate(fronts):
        forged(c, R, seed + i, '#3a3632')
    for i, R in enumerate(sides):
        forged(c, R, seed + 20 + i, '#2a2724')
        c.paint('#000000', R * 0.18)
    xx = np.arange(W, dtype=np.float32)[None, :] * np.ones((H, 1), np.float32)
    for i, (lx, lw, R) in enumerate(fronts):
        arm = R * (xx < lx + lw * 0.30)
        c2 = Canvas(W, H)
        forged(c2, R, seed + i, '#3a3632')
        c.paint(c2.rgb, arm)
    lastx = cx - P_ + LW / 2
    G = m_poly(W, H, [(lastx - 9, cy - 5), (W - 12, cy - 12), (W - 2, cy - 12), (W - 2, cy + 12), (W - 12, cy + 12), (lastx - 9, cy + 5)])
    shadow(c, G, 1, 3, 2, 0.7)
    iron_obj(c, G, seed + 40, 3, base='#2c2925')
    rivet(c, W - 8, cy, 8, 'brass', seed + 41)
    if flip:
        c.rgb = c.rgb[:, ::-1].copy()
        c.a = c.a[:, ::-1].copy()
    return c


def chain5(seed, flip=False):
    """299r5 (R4-49: "lancuszki przy pasku XP jak sznurek kolek"): KUTY lancuch 14 j. wysokosci - ogniwa z grubego drutu (9 px), ciasno
    splecione (ogniwa frontowe zachodza na boczne, bez przerw), kute zelazo z ciemnym spodem i mosieznym polyskiem na krawedzi swiatla,
    boczne ogniwa grube (16 px) - z daleka czytelny lancuch, nie kolka na nitce. Koniec przy obudowie: zelazny klin z mosieznym nitem."""
    W, H = 192, 48
    c = Canvas(W, H)
    cy = H / 2 + 1
    P_, LW, LH, TH = 19, 36, 28, 9.0
    fronts, sides = [], []
    k = 0
    cx = 2 + LW / 2
    while cx + LW / 2 < W - 22:
        lx = cx - LW / 2
        if k % 2 == 0:
            A = m_ellipse(W, H, lx, cy - LH / 2, lx + LW, cy + LH / 2)
            hole = m_ellipse(W, H, lx + TH, cy - LH / 2 + TH * 0.95, lx + LW - TH, cy + LH / 2 - TH * 0.95)
            fronts.append((lx, LW, np.clip(A - hole, 0, 1)))
        else:
            R = np.clip(m_ellipse(W, H, lx, cy - 8, lx + LW, cy + 8) - m_ellipse(W, H, lx + 9, cy - 2, lx + LW - 9, cy + 2), 0, 1)
            sides.append(R)
        cx += P_
        k += 1
    allm = np.zeros((H, W), np.float32)
    for f in fronts:
        allm = np.maximum(allm, f[2])
    for R in sides:
        allm = np.maximum(allm, R)
    shadow(c, allm, 1, 3, 2.0, 0.85)

    def forged(c2, R, sd, base):
        iron_obj(c2, R, sd, 3.5, base=base, rim=False)
        hl = np.clip(R - np.roll(np.roll(R, 3, 0), 3, 1), 0, 1)
        c2.paint('#d4ae68', hl * 0.6)
        lo = np.clip(R - np.roll(np.roll(R, -3, 0), -2, 1), 0, 1)
        c2.paint('#0a0806', lo * 0.5)
    for i, R in enumerate(sides):
        forged(c, R, seed + 20 + i, '#2e2a26')
    for i, (lx, lw, R) in enumerate(fronts):
        forged(c, R, seed + i, '#423d37')
    xx = np.arange(W, dtype=np.float32)[None, :] * np.ones((H, 1), np.float32)
    # splot: prawe ramie frontowego ogniwa pod bocznym (boczne jeszcze raz nad prawym ramieniem)
    for i, R in enumerate(sides):
        c2 = Canvas(W, H)
        forged(c2, R, seed + 20 + i, '#2e2a26')
        cxs = float((xx * R).sum() / max(R.sum(), 1e-3))
        c.paint(c2.rgb, R * (xx < cxs - 2))
    lastx = cx - P_ + LW / 2
    G = m_poly(W, H, [(lastx - 10, cy - 6), (W - 12, cy - 13), (W - 2, cy - 13), (W - 2, cy + 13), (W - 12, cy + 13), (lastx - 10, cy + 6)])
    shadow(c, G, 1, 3, 2, 0.7)
    iron_obj(c, G, seed + 40, 3, base='#2c2925')
    rivet(c, W - 8, cy, 8, 'brass', seed + 41)
    if flip:
        c.rgb = c.rgb[:, ::-1].copy()
        c.a = c.a[:, ::-1].copy()
    return c


def close_x(state, seed):
    """299r5 (R4-47/48: maly czarny X okien Education/atrybutu, czerwony X Faith): kuty medalion 40 j. - mosiezna obrecz, ciemne pole,
    grawerowany mosiezny X (ramiona 6 j. x 24 j.) z cieniem; 'h' - jasniejszy."""
    D = 80
    c = round_btn(D, seed, field='#2a2622', state='h' if state == 'h' else 'n')
    m = D / 2.0
    L, T = 17.0, 4.2

    def arm(sg):
        pts = []
        for dx, dy in ((-L, -T), (L, -T), (L, T), (-L, T)):
            x = dx * 0.7071 - dy * 0.7071 * sg
            y = dx * 0.7071 * sg + dy * 0.7071
            pts.append((m + x, m + y))
        return m_poly(D, D, pts)
    X = np.clip(arm(1) + arm(-1), 0, 1)
    shadow(c, X, 1, 2, 1.5, 0.8)
    brass_obj(c, X, seed + 3, 2, dim=1.25 if state == 'h' else 1.05)
    return c


def tab3(state, seed):
    """299r3 (R2-47): zakladka BK 44 j. - pole ze skory (aktywna jasniejsza), mosiezna obwodka 2 j. z faza, zelazny brzeg; trojkat
    aktywnej to osobny obrazek tab_tri (3 wycinki rozciagaja srodek)."""
    W, H = 244, 88
    c = Canvas(W, H)
    A = m_chamfer(W, H, 2, 2, W - 2, H, 10)
    A[-2:] = A[-3]
    shadow(c, A, 0, 3, 3, 0.55)
    iron_obj(c, A, seed, 4, base='#211e1b', rim=False)
    A2 = m_chamfer(W, H, 6, 6, W - 6, H, 8)
    A2[-2:] = A2[-3]
    A3 = m_chamfer(W, H, 10, 10, W - 10, H, 6)
    A3[-2:] = A3[-3]
    strip = np.clip(A2 - A3, 0, 1)
    brass_obj(c, strip, seed + 1, 1.5, dim={'n': 0.9, 'h': 1.05, 's': 1.18}[state])
    base = {'n': '#3c271a', 'h': '#4e3322', 's': '#6a4a2c'}[state]
    field = lit(tex_leather(W, H, seed + 2, base), A3, 4, 1.0, 0.4, 0.35)
    c.paint(field, A3)
    c.paint('#000000', blur(np.clip(1 - A3, 0, 1), 3) * A3 * (0.35 if state == 's' else 0.5))
    if state == 's':
        yy = np.arange(H, dtype=np.float32)[:, None] * np.ones((1, W), np.float32)
        c.paint('#f0d8a0', A3 * np.clip(1 - yy / (H * 0.7), 0, 1) * 0.10)
    return c


def tab_tri(seed):
    """Trojkat aktywnej zakladki (mosiadz, grot w dol) 18x10 j."""
    W, H = 36, 20
    c = Canvas(W, H)
    A = m_poly(W, H, [(2, 1), (W - 2, 1), (W / 2, H - 2)])
    shadow(c, A, 0, 2, 1.5, 0.6)
    brass_obj(c, A, seed, 2, dim=1.1)
    return c


def btn3(kind, state, seed, W, H):
    """299r3 (R2-47 / R2-3 "jeden zestaw przyciskow B"): 'iron' - glowny (Done): czarne zelazo, mosiezny rant, nity; 'leather' -
    wtorny (Cancel, Choose ...): ciemna skora, mosiezny rant; bez czerwieni i plaskiego zlota. Stany n/h/p/d (d = metal 60%, szary).
    299r3b (recenzja: Done z czarnego zelaza przy skorzanym Cancel slabo pokazuje glowny): glowny - rant 4 j. jasny mosiadz z poswiata
    i wewnetrzna mosiezna linia, zelazo jasniejsze z odblaskiem u gory; wtorny - rant 2,5 j. przygaszony."""
    c = Canvas(W, H)
    A = m_chamfer(W, H, 4, 6, W - 4, H - 6, 16)
    shadow(c, A, 0, 4, 5, 0.6)
    dim = {'n': 1.0, 'h': 1.12, 'p': 0.86, 'd': 0.62}[state]
    if kind == 'iron':
        rim = 8
        brass_obj(c, A, seed, 3, dim=dim * 1.18)
    else:
        rim = 5
        brass_obj(c, A, seed, 3, dim=dim * 0.82)
    inner = m_chamfer(W, H, 4 + rim, 6 + rim, W - 4 - rim, H - 6 - rim, 12)
    if kind == 'iron' and state == 'd':
        # 299r4 recenzja pkt 5: nieaktywny glowny = PRZYGASZONE ZELAZO (ciemniejsze niz aktywny, rant bez polysku i nasycenia ponizej),
        # napis #8a7656 >= 3:1 (kontrola w ekrany.kit_images); dawne jasne zloto wygladalo na wazniejsze od aktywnego Done
        t = lit(tex_iron(W, H, seed + 2, '#1f1c19'), inner, 5, 1.0, 0.35, 0.3)
    elif kind == 'iron':
        t = lit(tex_iron(W, H, seed + 2, '#2e2a25' if state != 'h' else '#3a352f'), inner, 5, 1.0, 0.7, 0.5)
    else:
        t = lit(tex_leather(W, H, seed + 2, '#34200f' if state != 'h' else '#452a18'), inner, 5, 1.0, 0.4, 0.4)
    if state == 'p':
        t = t * 0.85
    c.paint(np.clip(t, 0, 1), inner)
    c.paint('#000000', blur(np.clip(1 - inner, 0, 1), 3) * inner * 0.45)
    if kind == 'iron':
        # wewnetrzna mosiezna linia 1 j. (podwojny rant) i odblask u gory
        i2 = m_chamfer(W, H, 4 + rim + 6, 6 + rim + 6, W - 4 - rim - 6, H - 6 - rim - 6, 9)
        i3 = m_chamfer(W, H, 4 + rim + 8, 6 + rim + 8, W - 4 - rim - 8, H - 6 - rim - 8, 8)
        brass_obj(c, np.clip(i2 - i3, 0, 1), seed + 5, 1, dim=dim * 0.95)
        yy = np.arange(H, dtype=np.float32)[:, None] * np.ones((1, W), np.float32)
        c.paint('#f0dcb0', inner * np.clip(1 - (yy - (6 + rim)) / (H * 0.35), 0, 1) * (0.08 if state != 'd' else 0.02))
        for x in (4 + rim + 14, W - 4 - rim - 14):
            rivet(c, x, H / 2, 8, 'brass', seed + int(x))
    if state == 'd':
        g = c.rgb.mean(-1, keepdims=True)
        c.rgb = c.rgb * 0.55 + g * 0.45
        if kind == 'iron':
            c.rgb = c.rgb * 0.8
    return c


def drop3(seed):
    """299r3 (R2-51): tlo listy towarzyszy - ciepla ciemna skora, mosiezna obwodka 2 j., cien na zewnatrz (9 wycinkow 20 j.)."""
    S = 96
    c = Canvas(S, S)
    A = m_rect(S, S, 6, 2, S - 6, S - 10, 4)
    shadow(c, A, 0, 6, 5, 0.75)
    c.paint(lit(tex_leather(S, S, seed, '#3a2618'), A, 4, 1.0, 0.25, 0.25), A)
    inner = m_rect(S, S, 10, 6, S - 10, S - 14, 3)
    rim = np.clip(A - inner, 0, 1)
    brass_obj(c, rim, seed + 1, 1.5, dim=1.3)   # 299r5 (R4-49: obwodka listy nie widac na zdjeciu) - jasniejszy mosiadz
    c.paint('#000000', blur(np.clip(1 - inner, 0, 1), 3) * inner * 0.4)
    return c


def drop_shadow():
    """299r4 (R3-67: lista postaci bez cienia): cien pod lista towarzyszy - miekki prostokat (rozmycie 8 j. = 16 px, przesuniecie 3 j. w dol,
    alfa 0,7), 9 wycinkow po 24 j. (48 px PNG); kod kladzie go jako rodzenstwo ramki przycinajacej listy (cien poza przycieciem), 8 j. wiekszy."""
    S = 128
    c = Canvas(S, S)
    A = m_rect(S, S, 16, 16, S - 16, S - 16, 4)
    c.paint('#000000', np.clip(blur(np.roll(A, 6, 0), 8) * 0.9, 0, 1))   # 299r5 (R4-49): cien 0,9 (r4 0,7 - na pergaminie ledwo widoczny)
    return c


def row3(kind, seed):
    """Wiersz listy: 'h' - najechany: jasniejsza skora z mosiezna listwa 3 j. z lewej; 's' - wybrany: ochra z mosiezna listwa."""
    W, H = 96, 68
    c = Canvas(W, H)
    A = m_rect(W, H, 0, 2, W, H - 2, 2)
    if kind == 's':
        c.paint(lit(tex_leather(W, H, seed, '#9a6e30'), A, 3, 1.0, 0.3, 0.3), A * 0.95)
    else:
        c.paint(tex_leather(W, H, seed, '#5a3c24'), A * 0.85)
    bar = m_rect(W, H, 0, 2, 6, H - 2, 0)
    brass_obj(c, bar, seed + 1, 1.5)
    return c


def sb_bed(seed):
    """Suwak przewijania B: rowek 8 j. (zelazo wglebione, mosiezny brzeg) - 9 wycinkow (konce 8 j. stale, srodek rozciagany)."""
    W, H = 16, 64
    c = Canvas(W, H)
    A = m_rect(W, H, 1, 1, W - 1, H - 1, 6)
    c.paint('#1a1410', A)
    c.paint('#000000', blur(np.clip(1 - m_rect(W, H, 4, 4, W - 4, H - 4, 4), 0, 1), 2) * A * 0.8)
    e = np.clip(A - m_rect(W, H, 2, 2, W - 2, H - 2, 5), 0, 1)
    c.paint('#8a6a30', e * 0.8)
    return c


def sb_handle(seed):
    """Uchwyt suwaka: mosiezna listwa z faza (14 j.) - 9 wycinkow (konce 8 j. stale, srodek rozciagany); karby chwytu osobno (sb_grip)."""
    W, H = 28, 64
    c = Canvas(W, H)
    A = m_rect(W, H, 2, 2, W - 2, H - 2, 8)
    shadow(c, A, 0, 2, 2, 0.6)
    t = np.clip(tex_brass_smooth(W, H, seed), 0, 1)
    c.paint(lit(t, A, 4, 1.0, 0.55, 0.55), A)
    e = np.clip(A - np.roll(np.roll(A, 1, 0), 1, 1), 0, 1)
    c.paint(BRASS_HI, e * 0.35)
    return c


def sb_grip(seed):
    """Karby chwytu uchwytu suwaka: trzy rowki 14x12 j. (stale, na srodku uchwytu)."""
    W, H = 28, 24
    c = Canvas(W, H)
    for y in (5, 12, 19):
        c.paint('#4a3410', m_rect(W, H, 7, y - 1, W - 7, y + 1, 0) * 0.75)
        c.paint('#f0d890', m_rect(W, H, 7, y + 1, W - 7, y + 2, 0) * 0.35)
    return c


def clip_shade(seed):
    """Maska dolu przewijanej tresci okna (R2-49): pergamin od przezroczystego (gora) do pelnego (dol) - tekst gasnie, nie jest uciety."""
    W, H = 32, 96
    c = Canvas(W, H)
    y = np.arange(H, dtype=np.float32)[:, None] * np.ones((1, W), np.float32) / (H - 1)
    c.paint(tex_parch(W, H, seed, '#c2a26c', 0.4), np.clip(y * 1.25, 0, 1) ** 1.6)
    return c


def person_tile(seed):
    """Kafel postaci okna Faith (R2-50): wnek z ciemnej skory w mosieznej ramce i zelaznym brzegu. 299r3b (recenzja): bez sylwetki
    (pedzel rozciaga caly obrazek) - pusta sylwetka osobnym obrazkiem person_sil o stalym rozmiarze."""
    W, H = 200, 160
    c = Canvas(W, H)
    A = m_rect(W, H, 2, 2, W - 2, H - 2, 3)
    shadow(c, A, 0, 3, 3, 0.5)
    iron_obj(c, A, seed, 3, base='#221f1c', rim=False)
    rim = np.clip(m_rect(W, H, 5, 5, W - 5, H - 5, 2) - m_rect(W, H, 9, 9, W - 9, H - 9, 1), 0, 1)
    brass_obj(c, rim, seed + 1, 1.5)
    inner = m_rect(W, H, 9, 9, W - 9, H - 9, 1)
    c.paint(lit(tex_leather(W, H, seed + 2, '#2e2016'), inner, 3, 1.0, 0.2, 0.2), inner)
    c.paint('#000000', blur(np.clip(1 - inner, 0, 1), 4) * inner * 0.6)
    return c


def person_tile_s(seed, hover=False):
    """299r4 (R3-68: zaznaczony kafel postaci okna Faith ciemny bez wyjasnienia): WYBRANY - mosiezna obwodka 3 j. (6 px) jasnego mosiadzu,
    poswiata do srodka i jasniejszy wnek; recenzja pkt 5 (kafel wybrany rozni sie tylko jasnoscia ramki, hover = wybrany): hover osobno
    (hover=True) - ta sama ramka co zwykly kafel, tylko cienka jasna linia mosiadzu i slaba poswiata."""
    W, H = 200, 160
    c = person_tile(seed)
    inner = m_rect(W, H, 9, 9, W - 9, H - 9, 1)
    if hover:
        rim = np.clip(m_rect(W, H, 5, 5, W - 5, H - 5, 2) - m_rect(W, H, 8, 8, W - 8, H - 8, 1), 0, 1)
        brass_obj(c, rim, seed + 3, 1, dim=1.25)
        c.paint('#f0d78a', blur(np.clip(1 - inner, 0, 1), 3) * inner * 0.12)
        return c
    rim = np.clip(m_rect(W, H, 2, 2, W - 2, H - 2, 3) - m_rect(W, H, 9, 9, W - 9, H - 9, 1), 0, 1)
    brass_obj(c, rim, seed + 3, 2, dim=1.3)
    c.paint(lit(tex_leather(W, H, seed + 4, '#4a3220'), inner, 3, 1.0, 0.25, 0.25), inner)
    c.paint('#000000', blur(np.clip(1 - inner, 0, 1), 4) * inner * 0.35)
    c.paint('#f0d78a', blur(np.clip(1 - inner, 0, 1), 5) * inner * 0.45)
    # znak wyboru: mosiezne narozniki 18 j. wewnatrz ramki
    k = np.zeros((H, W), np.float32)
    for x0, y0 in ((12, 12), (W - 30, 12), (12, H - 30), (W - 30, H - 30)):
        k[y0:y0 + 18, x0:x0 + 18] = 1
    k = k * np.clip(1 - m_rect(W, H, 16, 16, W - 16, H - 16, 1), 0, 1)
    brass_obj(c, np.clip(k, 0, 1), seed + 6, 1, dim=1.2)
    return c


def person_sil(seed):
    """Pusta sylwetka (glowa i barki) 46x46 j. - wytloczona w skorze, widoczna tylko bez portretu."""
    W, H = 92, 92
    c = Canvas(W, H)
    head = m_ellipse(W, H, W / 2 - 17, 8, W / 2 + 17, 48)
    body = m_ellipse(W, H, W / 2 - 40, 52, W / 2 + 40, 140)
    sil = np.clip(head + body, 0, 1) * m_rect(W, H, 0, 0, W, H - 2, 0)
    c.paint('#120b06', sil * 0.55)
    c.paint('#7a5a30', np.clip(sil - np.roll(sil, 2, 0), 0, 1) * 0.35)
    return c


# ------------------------------------------------------------------ atlas i manifest

def pack(items, width=2048, gap=2):
    order = sorted(items, key=lambda kv: (-kv[1].height, kv[0]))
    x = y = rowh = 0
    pos = {}
    for n, im in order:
        if x + im.width > width:
            x = 0
            y += rowh + gap
            rowh = 0
        pos[n] = (x, y)
        x += im.width + gap
        rowh = max(rowh, im.height)
    h = y + rowh
    h = int(np.ceil(max(64, h) / 64.0) * 64)   # wielokrotnosc 64 (nie potega 2 - mniej pamieci)
    return pos, h


def main():
    os.makedirs(OUT, exist_ok=True)
    images, meta, files = {}, {}, {}

    def add(name, c, game, desc, ns=None, fill=None):
        im = c.image() if isinstance(c, Canvas) else Image.fromarray(np.clip(c * 255 + 0.5, 0, 255).astype(np.uint8), 'RGBA')
        images[name] = im
        meta[name] = {'game_w': game[0], 'game_h': game[1], 'desc': desc}
        if ns:
            meta[name]['nine_slice'] = ns
        if fill:
            meta[name]['fill'] = fill

    def add_file(name, c, game, desc, ns=None):
        im = c.image()
        fn = name + '.png'
        im.save(os.path.join(OUT, fn), optimize=True)
        files[name] = fn
        meta[name] = {'file': fn, 'game_w': game[0], 'game_h': game[1], 'desc': desc}
        if ns:
            meta[name]['nine_slice'] = ns

    n9 = {'left': FR_NS, 'right': FR_NS, 'top': FR_NS, 'bottom': FR_NS}
    add('frame_all', frame3(('tl', 'tr', 'bl', 'br'), 309), (FR_S // 2, FR_S // 2), 'rama arkusza B 299r3 (cien 6 j., czarne zelazo 15, listwa 3), katowniki L w rogach', n9)
    # 299r1: pergamin arkuszy w natywnej 4K (lewa karta 592x882 j., srodek 848x802 j.); parch_fill (okna atrybutu/Education/Faith) = ten sam
    # plik co srodek (jedna tekstura w pamieci)
    add_file('parch_left', parch_sheet(592, 882, 101), (592, 882), 'pergamin lewej karty 4K (srodek #c9aa74, winieta brzegow, wlokna i ziarno)')
    add_file('parch_center', parch_sheet(848, 802, 102), (848, 802), 'pergamin srodka 4K (srodek #c9aa74, winieta brzegow, wlokna i ziarno)')
    # 299r1b: okna nad ekranem we WLASNYCH wymiarach (bez rozciagania): atrybut gry (gorny i dolny panel), Education BK, Faith BK; winieta
    # miekka bez wpieczonej linii cienia ramy (rama okna ma wlasny cien). Wybor pliku w kodzie wedlug zmierzonego rozmiaru panelu (ChBPopParch).
    add_file('parch_pop_a', parch_sheet(540, 480, 103, False), (540, 480), 'pergamin okna atrybutu (gorny panel) 4K')
    add_file('parch_pop_w', parch_sheet(540, 160, 104, False), (540, 160), 'pergamin niskiego panelu okna atrybutu 4K')
    add_file('parch_pop_e', parch_sheet(760, 820, 105, False), (760, 820), 'pergamin okna Education (BK) 4K')
    add_file('parch_pop_f', parch_sheet(1060, 720, 106, False), (1060, 720), 'pergamin okna Faith (BK) 4K')
    meta['parch_fill'] = dict(meta['parch_pop_e'], desc='pergamin okien (domyslny, gdy brak pomiaru) = plik Education')
    add('plate', plate_from_src(), (200, 34), 'mosiezna tabliczka (tytul, SKILLS, PARTY ROLE, liczba poziomu)', {'left': 40, 'right': 40})
    add('plate_dim', plate_from_src(dim=0.72), (200, 34), 'tabliczka ciemniejsza (limit nauki, nieaktywna)', {'left': 40, 'right': 40})
    add('name_plate', plate_from_src(92), (270.5, 46), 'tabliczka imienia 46 j.', {'left': 54, 'right': 54})
    add('seal', wax_seal(100, 41), (50, 50), 'pieczec wosku z poziomem (liczbe pisze gra)')
    add('arrow', arrow_boss(80, 7), (40, 40), 'medalion strzalki postaci (w lewo)')
    add('arrow_r', np.ascontiguousarray(arrow_boss(80, 7).rgba()[:, ::-1]), (40, 40), 'medalion strzalki postaci (w prawo - Next)')
    add('arrow_rh', np.ascontiguousarray(arrow_boss(80, 7, True).rgba()[:, ::-1]), (40, 40), 'medalion strzalki w prawo (hover)')
    add('arrow_h', arrow_boss(80, 7, True), (40, 40), 'medalion strzalki (hover)')
    add('casing', casing(11), (470, 40), 'kuta obudowa paska XP postaci', {'left': 60, 'right': 60})
    add('groove', groove(896, 52, 12), (448, 26), 'rowek paska XP postaci')
    add('groove_s', groove(640, 40, 13), (320, 20), 'rowek paska XP umiejetnosci')
    add('fill_brass', fill_brass(64, 36, 14), (32, 18), 'wypelnienie paska - mosiadz')
    add('chain_l', chain5(15), (96, 24), 'kuty lancuch 299r5 (R4-49): ciasno splecione grube ogniwa zelaza 14 j., mosiezny polysk, zelazny uchwyt (lewy)')
    add('chain_r', chain5(15, True), (96, 24), 'kuty lancuch 299r5 (prawy)')
    add('close_x', close_x('n', 53), (40, 40), 'X okien postaci 299r5 (R4-47/48): kuty medalion z grawerowanym mosieznym krzyzykiem')
    add('close_x_h', close_x('h', 53), (40, 40), 'X okien postaci 299r5 - najechany')
    for st, sfx in (('n', ''), ('h', '_h'), ('s', '_s')):
        add('attr' + sfx, attr_plate(st, 20), (54, 106), 'plytka atrybutu ' + st)
        add('tile' + sfx, tile(st, 21), (149, 106), 'kafel umiejetnosci ' + st)
    add('pip_e', pip(False, 22), (8, 16), 'kreska focus pusta (wglebienie)')
    add('pip_f', pip(True, 22), (8, 16), 'kreska focus pelna (mosiadz)')
    add('eye_e', eyelet(False, 23), (28, 28), 'oczko Focus puste')
    add('eye_f', eyelet(True, 23), (28, 28), 'oczko Focus pelne')
    for st, sfx in (('n', ''), ('h', '_h'), ('d', '_d')):
        add('plus' + sfx, round_btn(104, 24, state=st), (52, 52), 'okragly przycisk + Focus ' + st)
    add('icon_frame', icon_frame(25), (152, 152), 'rama zelazna 6 j. z gwozdziami wokol ikony umiejetnosci')
    add('perk_bed', perk_bed(1624, 372, 26), (812, 186), 'loze planszy perkow (pergamin wglebiony, rama 3 j.)')
    add('perk_line', perk_line(32, 372, 27), (16, 186), 'postep na planszy perkow: mosiezna linia u gory')
    add('perk_rod', perk_rod(44), (8, 32), 'precik pary perkow (zelazo, mosiezne swiatlo) - rozciagany w pionie')
    add('stick', stick(28), (31, 240), 'igla poziomu umiejetnosci (kuty grot z mosiezna glowka)')
    add('limit', limit_ind(29), (40, 70), 'grot limitu nauki (w gore)')
    for k, d in (('iron', 'zdobyty do wyboru: ciemne zelazo z mosieznym rantem'), ('brass', 'wybrany: mosiezna tarcza'),
                 ('iron_d', 'niewybrany z pary: ciemniejsze zelazo'), ('emb', 'niezdobyty: tloczenie 40%'), ('emb6', 'kolejny niewybrany: tloczenie 60%')):
        add('perk_' + k, perk(k, 30), (80, 86), 'perk - ' + d)
    add('trait_ring', trait_ring(31), (56, 56), 'mosiezny krazek cechy (obrecz)')
    add('plinth', plinth(32), (352, 40), 'kuty cokol pod postacia', {'left': 40, 'right': 40})
    add_file('chamber_bg', chamber_bg(33), (376, 802), 'komnata: tlo sceny pod modelem (snop z lewej gory, winieta)')
    add_file('chamber_arch', chamber_arch(34), (376, 300), 'komnata: ostroluk z kutego zelaza (pod modelem)',
             {'left': 80, 'right': 80, 'top': 560, 'bottom': 20})
    for st, sfx in (('n', ''), ('h', '_h'), ('s', '_s')):
        add('tab' + sfx, tab3(st, 35), (122, 44), 'zakladka BK 299r3 (skora + mosiezna obwodka) ' + st, {'left': 24, 'right': 24})
    for k in ('seal', 'book', 'star'):
        add('ic_' + k, icon(k, 36), (20, 20), 'ikona zakladki ' + k)
    add('drop_sh', drop_shadow(), (64, 64), 'cien listy towarzyszy 299r4 (R3-67): miekki, 8 j.', {'left': 48, 'right': 48, 'top': 48, 'bottom': 48})
    add('drop_bg', drop3(37), (48, 48), 'tlo listy towarzyszy 299r3: skora + mosiadz 2 j. + cien', {'left': 20, 'right': 20, 'top': 20, 'bottom': 20})
    add('row_h', row3('h', 38), (48, 34), 'wiersz listy 299r3 - hover: jasniejsza skora + mosiezna listwa', {'left': 10, 'right': 4, 'top': 4, 'bottom': 4})
    add('row_s', row3('s', 38), (48, 34), 'wiersz listy 299r3 - wybrany: ochra + mosiezna listwa', {'left': 10, 'right': 4, 'top': 4, 'bottom': 4})
    add('rule_line', rule_line(39), (16, 4), 'przerywnik - linia')
    add('rule_star', rule_star(40), (20, 20), 'przerywnik - gwiazda Siedmiu')
    for st, sfx in (('n', ''), ('h', '_h'), ('p', '_p'), ('d', '_d')):
        add('btn_red' + sfx, btn_red(st, 41), (160, 52), 'przycisk Cancel - czerwony lak ' + st, {'left': 40, 'right': 40})
        add('btn_done' + sfx, btn_done(st, 42), (290, 52), 'przycisk Done - mosiadz w zelazie ' + st, {'left': 48, 'right': 48})
    # 299r3 (R2-47, R2-49): jeden zestaw przyciskow B - glowny zelazny (Done), wtorny skorzany (Cancel, Choose Book/Language/Lifestyle)
    for st, sfx in (('n', ''), ('h', '_h'), ('p', '_p'), ('d', '_d')):
        add('btn_iron' + sfx, btn3('iron', st, 45, 580, 104), (290, 52), 'przycisk glowny B: zelazo, mosiezny rant 3 j. ' + st, {'left': 48, 'right': 48})
        add('btn_leather' + sfx, btn3('leather', st, 46, 320, 104), (160, 52), 'przycisk wtorny B: skora, mosiezny rant ' + st, {'left': 40, 'right': 40})
    add('tab_tri', tab_tri(47), (18, 10), 'trojkat aktywnej zakladki BK (mosiadz)')
    add('sb_bed', sb_bed(48), (8, 32), 'suwak B: rowek (9 wycinkow, konce 8 j.)', {'left': 4, 'right': 4, 'top': 16, 'bottom': 16})
    add('sb_handle', sb_handle(49), (14, 32), 'suwak B: mosiezny uchwyt (9 wycinkow, konce 8 j.)', {'left': 8, 'right': 8, 'top': 16, 'bottom': 16})
    add('sb_grip', sb_grip(49), (14, 12), 'suwak B: karby chwytu (stale, na srodku uchwytu)')
    add('clip_shade', clip_shade(50), (16, 48), 'maska dolu przewijanej tresci okna (pergamin w przezroczystosc)')
    add('person_tile', person_tile(51), (100, 80), 'kafel postaci okna Faith: wnek skory, mosiezna ramka (bez sylwetki)', {'left': 16, 'right': 16, 'top': 16, 'bottom': 16})
    add('person_sil', person_sil(52), (46, 46), 'pusta sylwetka kafla postaci (stala, pod portretem)')
    add('person_tile_s', person_tile_s(51), (100, 80), 'kafel postaci okna Faith 299r4 - wybrany: mosiezna obwodka 3 j., jasny wnek, narozniki', {'left': 16, 'right': 16, 'top': 16, 'bottom': 16})
    add('person_tile_h', person_tile_s(51, True), (100, 80), 'kafel postaci okna Faith 299r4 - najechany: cienka jasna linia mosiadzu', {'left': 16, 'right': 16, 'top': 16, 'bottom': 16})
    for st, sfx in (('n', ''), ('h', '_h'), ('p', '_p')):
        add('btn_round' + sfx, round_btn(100, 43, field='#2a2622', state=st), (50, 50), 'przycisk Reset - medalion ' + st)

    best = None
    for aw in (1024, 1152, 1280, 1408, 1536, 1664, 1792, 2048):
        if max(im.width for im in images.values()) > aw:
            continue
        pos_, ah_ = pack(list(images.items()), aw)
        if best is None or aw * ah_ < best[0] * best[2]:
            best = (aw, pos_, ah_)
    aw, pos, ah = best
    atlas = Image.new('RGBA', (aw, ah), (0, 0, 0, 0))
    for n, im in images.items():
        atlas.paste(im, pos[n])
        meta[n]['atlas'] = {'x': pos[n][0], 'y': pos[n][1], 'w': im.width, 'h': im.height}
    atlas.save(os.path.join(OUT, 'atlas.png'), optimize=True)
    man = {'version': '299-postacB', 'atlas': {'file': 'atlas.png', 'w': aw, 'h': ah}, 'images': meta,
           'colours': {'ink': INK, 'ink_head': '#2a1a0a', 'ink_desc': '#3a2a16', 'ink_faded': '#4f3c26', 'on_iron': '#e6d2a0',
                       'on_iron_num': '#e8c870', 'on_wax': '#f4e6c8', 'xp_text': '#f4ead0', 'brass_sep': '#8a6a30', 'role_text': '#ead6a2'}}
    with open(os.path.join(OUT, 'manifest.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(man, f, indent=1, sort_keys=True)
    # kontrola: dysk C zeruje pliki - kazdy PNG otwarty ponownie, niepusty, z niezerowa alfa
    for fn in ['atlas.png'] + list(files.values()):
        p = os.path.join(OUT, fn)
        im = Image.open(p)
        im.load()
        a = np.asarray(im.convert('RGBA'))
        assert a[..., 3].max() > 0, fn + ' pusty'
        print(fn, im.size, im.mode, os.path.getsize(p), 'B', hashlib.sha1(open(p, 'rb').read()).hexdigest()[:10])
    used = sum(im.width * im.height for im in images.values())
    print('obrazkow w atlasie:', len(images), 'atlas', aw, 'x', ah, 'zajete %.0f%%' % (100.0 * used / (aw * ah)))


if __name__ == '__main__':
    main()
