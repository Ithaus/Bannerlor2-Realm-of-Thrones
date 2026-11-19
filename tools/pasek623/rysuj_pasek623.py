# -*- coding: utf-8 -*-
"""
623b - tekstury i ikony dolnego paska mapy w 5 stylach (makieta pasek-dolny.html, Jeff 18.11):
  1 Pergamin heraldyczny, 2 Dab i zelazo, 3 Kamien zamkowy, 4 Skora i mosiadz, 5 Czarne zelazo i zloto.

Wszystko rysowane w 2x rozmiaru w grze (jednostki Gauntlet przy 1920x1080), z wygladzaniem:
  - ksztalty z pol odleglosci (SDF) -> krawedzie, ramki i pasy wewnetrzne bez schodkow,
  - ikony z tych samych sciezek co symbole SVG makiety (wlasny parser M/L/H/V/C/S/A/Z), rysowane 8x i zmniejszane.

Wynik: Armoury/Images/Pasek623/<styl>/*.png  +  manifest.json (rozmiary, marginesy 9-slice w pikselach PNG,
rozmiar w grze, kolory tekstu stylu)  +  atlas.png (wszystko poza 3 duzymi panelami; prostokaty w manifest.json).

Uzycie:  python -I tools/pasek623/rysuj_pasek623.py [katalog_wyjscia]
Seed staly - ten sam wynik przy kazdym uruchomieniu.
"""
import json
import math
import os
import re
import sys

import numpy as np
from PIL import Image, ImageDraw

SC = 2          # pikseli PNG na jednostke w grze
ICON_SS = 8     # nadprobkowanie ikon


# ------------------------------------------------------------------ kolory

def hx(s):
    s = s.lstrip('#')
    if len(s) == 6:
        s += 'ff'
    return np.array([int(s[i:i + 2], 16) / 255.0 for i in (0, 2, 4, 6)], np.float32)


def mix(a, b, t):
    return hx(a)[:3] * (1 - t) + hx(b)[:3] * t


# ------------------------------------------------------------------ szum

def vnoise(h, w, scale_y, scale_x, rng):
    gh, gw = max(2, int(h / scale_y) + 3), max(2, int(w / scale_x) + 3)
    g = rng.random((gh, gw)).astype(np.float32)
    im = Image.fromarray(g, 'F').resize((w, h), Image.BICUBIC)
    return np.clip(np.asarray(im, np.float32), 0, 1)


def fbm(h, w, scale, rng, oct=4, gain=0.55, aspect=1.0):
    tot = np.zeros((h, w), np.float32)
    amp, s, norm = 1.0, scale, 0.0
    for _ in range(oct):
        tot += vnoise(h, w, max(1.2, s), max(1.2, s * aspect), rng) * amp
        norm += amp
        amp *= gain
        s /= 2.0
    return tot / norm


# ------------------------------------------------------------------ SDF (ujemne = w srodku)

def grid(w, h):
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    return x + 0.5, y + 0.5


def sd_box(X, Y, x0, y0, x1, y1, r=(0, 0, 0, 0)):
    """Prostokat z promieniami naroznikow (tl, tr, br, bl)."""
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    bx, by = (x1 - x0) / 2, (y1 - y0) / 2
    px, py = X - cx, Y - cy
    tl, tr, br, bl = r
    rr = np.where(px > 0, np.where(py > 0, br, tr), np.where(py > 0, bl, tl)).astype(np.float32)
    qx = np.abs(px) - bx + rr
    qy = np.abs(py) - by + rr
    return np.minimum(np.maximum(qx, qy), 0) + np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) - rr


def sd_half(X, Y, nx, ny, c):
    """Polplaszczyzna nx*x+ny*y <= c (n znormalizowany)."""
    n = math.hypot(nx, ny)
    return (X * nx + Y * ny - c) / n


def sd_circle(X, Y, cx, cy, r):
    return np.hypot(X - cx, Y - cy) - r


def cover(d):
    """Pokrycie piksela przy krawedzi d=0 (wygladzone 1 px)."""
    return np.clip(0.5 - d, 0, 1)


def band(depth, a, b):
    return np.clip(depth - a + 0.5, 0, 1) * np.clip(b - depth + 0.5, 0, 1)


def normal_y(d):
    gy, gx = np.gradient(d)
    n = np.hypot(gx, gy) + 1e-6
    return gy / n, gx / n


# ------------------------------------------------------------------ plotno (alfa premnozona)

class Canvas:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.P = np.zeros((h, w, 4), np.float32)

    def paint(self, col, cov):
        """col: wektor RGBA albo tablica (h,w,3); cov: pokrycie (h,w) albo liczba."""
        if isinstance(col, np.ndarray) and col.ndim == 3:
            rgb, a = col, np.asarray(cov, np.float32)
        else:
            col = np.asarray(col, np.float32)
            rgb, a = col[:3], np.asarray(cov, np.float32) * col[3]
        a = np.broadcast_to(a, (self.h, self.w))
        self.P[..., :3] = rgb * a[..., None] + self.P[..., :3] * (1 - a[..., None])
        self.P[..., 3] = a + self.P[..., 3] * (1 - a)

    def image(self):
        a = self.P[..., 3:4]
        rgb = np.where(a > 1e-5, self.P[..., :3] / np.maximum(a, 1e-5), 0)
        out = np.concatenate([rgb, a], axis=2)
        return Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), 'RGBA')


def dark(alpha):
    return np.array([0, 0, 0, alpha], np.float32)


# ------------------------------------------------------------------ sciezki SVG

TOK = re.compile(r'[MmLlHhVvCcSsAaZz]|[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?')


def _arc(x1, y1, rx, ry, phi, fa, fs, x2, y2):
    if rx == 0 or ry == 0:
        return [(x2, y2)]
    cp, sp = math.cos(math.radians(phi)), math.sin(math.radians(phi))
    dx, dy = (x1 - x2) / 2, (y1 - y2) / 2
    x1p, y1p = cp * dx + sp * dy, -sp * dx + cp * dy
    rx, ry = abs(rx), abs(ry)
    lam = x1p ** 2 / rx ** 2 + y1p ** 2 / ry ** 2
    if lam > 1:
        rx *= math.sqrt(lam)
        ry *= math.sqrt(lam)
    num = rx * rx * ry * ry - rx * rx * y1p * y1p - ry * ry * x1p * x1p
    den = rx * rx * y1p * y1p + ry * ry * x1p * x1p
    co = math.sqrt(max(0.0, num / den)) if den else 0.0
    if fa == fs:
        co = -co
    cxp, cyp = co * rx * y1p / ry, -co * ry * x1p / rx
    cx = cp * cxp - sp * cyp + (x1 + x2) / 2
    cy = sp * cxp + cp * cyp + (y1 + y2) / 2

    def ang(ux, uy, vx, vy):
        a = math.atan2(ux * vy - uy * vx, ux * vx + uy * vy)
        return a
    t1 = ang(1, 0, (x1p - cxp) / rx, (y1p - cyp) / ry)
    dt = ang((x1p - cxp) / rx, (y1p - cyp) / ry, (-x1p - cxp) / rx, (-y1p - cyp) / ry)
    if not fs and dt > 0:
        dt -= 2 * math.pi
    elif fs and dt < 0:
        dt += 2 * math.pi
    n = max(6, int(abs(dt) / (math.pi / 24)))
    pts = []
    for i in range(1, n + 1):
        t = t1 + dt * i / n
        x = rx * math.cos(t)
        y = ry * math.sin(t)
        pts.append((cp * x - sp * y + cx, sp * x + cp * y + cy))
    return pts


def parse_path(d):
    """Zwraca liste podsciezek: (punkty, zamknieta)."""
    toks = TOK.findall(d)
    i = 0
    subs = []
    cur = []
    x = y = sx = sy = 0.0
    lc = None   # ostatni punkt kontrolny (dla S)
    cmd = None

    def num():
        nonlocal i
        v = float(toks[i])
        i += 1
        return v

    def flush(closed=False):
        nonlocal cur
        if len(cur) > 1:
            subs.append((cur, closed))
        cur = []

    def bez(p0, p1, p2, p3):
        out = []
        for k in range(1, 21):
            t = k / 20
            mt = 1 - t
            out.append((mt ** 3 * p0[0] + 3 * mt * mt * t * p1[0] + 3 * mt * t * t * p2[0] + t ** 3 * p3[0],
                        mt ** 3 * p0[1] + 3 * mt * mt * t * p1[1] + 3 * mt * t * t * p2[1] + t ** 3 * p3[1]))
        return out

    while i < len(toks):
        t = toks[i]
        if re.match(r'[A-Za-z]', t):
            cmd = t
            i += 1
            if cmd in 'Zz':
                if cur:
                    cur.append((sx, sy))
                flush(True)
                x, y = sx, sy
                cur = [(x, y)]
                lc = None
                continue
        rel = cmd.islower()
        c = cmd.upper()
        ox, oy = (x, y) if rel else (0.0, 0.0)
        if c == 'M':
            flush()
            x, y = num() + ox, num() + oy
            sx, sy = x, y
            cur = [(x, y)]
            cmd = 'l' if rel else 'L'
            lc = None
        elif c == 'L':
            x, y = num() + ox, num() + oy
            cur.append((x, y))
            lc = None
        elif c == 'H':
            x = num() + (x if rel else 0)
            cur.append((x, y))
            lc = None
        elif c == 'V':
            y = num() + (y if rel else 0)
            cur.append((x, y))
            lc = None
        elif c == 'C':
            p1 = (num() + ox, num() + oy)
            p2 = (num() + ox, num() + oy)
            p3 = (num() + ox, num() + oy)
            cur += bez((x, y), p1, p2, p3)
            lc = p2
            x, y = p3
        elif c == 'S':
            p1 = (2 * x - lc[0], 2 * y - lc[1]) if lc else (x, y)
            p2 = (num() + ox, num() + oy)
            p3 = (num() + ox, num() + oy)
            cur += bez((x, y), p1, p2, p3)
            lc = p2
            x, y = p3
        elif c == 'A':
            rx, ry, phi, fa, fs = num(), num(), num(), num(), num()
            nx, ny = num() + ox, num() + oy
            cur += _arc(x, y, rx, ry, phi, int(fa), int(fs), nx, ny)
            x, y = nx, ny
            lc = None
        else:
            raise ValueError('komenda ' + cmd)
    flush()
    return subs


def circle_path(cx, cy, r):
    pts = [(cx + r * math.cos(2 * math.pi * k / 64), cy + r * math.sin(2 * math.pi * k / 64)) for k in range(65)]
    return [(pts, True)]


# ------------------------------------------------------------------ ikony (viewBox 24x24, jak w makiecie)

ICONS = {
    # z makiety (te same sciezki)
    'menu': [('s', 'M6 4h10a2 2 0 0 1 2 2v13a2 2 0 0 0 2-2V6M6 4a2 2 0 0 0-2 2v1h4M6 4a2 2 0 0 1 2 2v13a2 2 0 0 0 2 2h8M11 9h4M11 12h4M11 15h3', 1.8)],
    'helm': [('s', 'M5 20v-8a7 7 0 0 1 14 0v8l-3-1.5V14h-3v6h-2v-6H8v4.5L5 20zM12 5V2M8 12h8', 1.8)],
    'sack': [('s', 'M9 6h6l-1.5-3h-3L9 6zm0 0c-3 2-5 6-5 9a6 6 0 0 0 6 6h4a6 6 0 0 0 6-6c0-3-2-7-5-9M8 8h8', 1.8)],
    'ship': [('s', 'M12 3v13M12 4l6 9h-6M12 6l-4 7h4M3 16h18l-2.5 4h-13L3 16z', 1.8)],
    'men': [('s', 'M12 9a3 3 0 1 0 0-6 3 3 0 0 0 0 6zM6.5 11a2.5 2.5 0 1 0 0-5M17.5 11a2.5 2.5 0 1 0 0-5M7 21v-3a5 5 0 0 1 10 0v3M2 20v-2a4 4 0 0 1 4-4M22 20v-2a4 4 0 0 0-4-4', 1.8)],
    'scroll': [('s', 'M7 4h12v14a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2v-2h11v2a2 2 0 0 0 2 2M7 4a2 2 0 0 0-2 2v10M7 4a2 2 0 0 1 2 2v1H5M10 9h6M10 12h6', 1.8)],
    'shield': [('s', 'M12 2l8 3v6c0 5-3.5 9-8 11-4.5-2-8-6-8-11V5l8-3zM12 2v20M4 10h16', 1.8)],
    'crown': [('s', 'M3 8l4.5 4L12 5l4.5 7L21 8l-2 11H5L3 8zM5 16h14', 1.8)],
    'sun': [('c', 12, 12, 4.5, 1.6), ('s', 'M12 2v3M12 19v3M2 12h3M19 12h3M4.9 4.9l2.1 2.1M17 17l2.1 2.1M4.9 19.1L7 17M17 7l2.1-2.1', 1.6)],
    'pause': [('f', 'M6 4h4v16H6zM14 4h4v16h-4z')],
    'play': [('f', 'M7 4l12 8-12 8z')],
    'fast': [('f', 'M3 5l9 7-9 7zM12 5l9 7-9 7z')],
    'faster': [('f', 'M1 6l7 6-7 6zM8.5 6l7 6-7 6zM16 6l7 6-7 6z')],
    'coin': [('c', 12, 12, 8.5, 1.8), ('c', 12, 12, 5, 1.8), ('s', 'M12 9v6', 1.8)],
    'banner': [('s', 'M5 21V3M5 4h13l-3 4.5L18 13H5', 1.8)],
    'horse': [('s', 'M7 21l1-6c-2-1-3-3-2-6l4-5 1 2 3-1-1 3 4 4-1.5 2L14 12l-1 3 2 6', 1.8)],
    'heart': [('s', 'M12 20s-8-5-8-11a4.5 4.5 0 0 1 8-2.8A4.5 4.5 0 0 1 20 9c0 6-8 11-8 11z', 1.8)],
    'wheat': [('s', 'M12 22V8M12 8c-2-1-3-3-3-5 2 0 3 2 3 5zm0 0c2-1 3-3 3-5-2 0-3 2-3 5zM12 13c-2.5-.5-4-2.5-4-4.5 2.5.5 4 2 4 4.5zm0 0c2.5-.5 4-2.5 4-4.5-2.5.5-4 2-4 4.5zM12 18c-2.5-.5-4-2.5-4-4.5 2.5.5 4 2 4 4.5zm0 0c2.5-.5 4-2.5 4-4.5-2.5.5-4 2-4 4.5z', 1.8)],
    'laurel': [('s', 'M8 20C4 17 3 12 5 7M16 20c4-3 5-8 3-13M5 11l-2-1M5.5 15L3 15M7 18.5l-2 1M19 11l2-1M18.5 15l2.5 0M17 18.5l2 1M12 14l-2.5 1.5.6-2.8L8 10.8l2.9-.3L12 8l1.1 2.5 2.9.3-2.1 1.9.6 2.8z', 1.8)],
    'torch': [('s', 'M10 12h4l-1 10h-2l-1-10zM12 2c3 3 3 6 0 9-3-3-3-6 0-9z', 1.8)],
    'hammer': [('s', 'M13 7l-9 9 3 3 9-9M11 5l5-3 6 6-3 5-8-8z', 1.8)],
    'boot': [('s', 'M7 3h6v9l6 3a2 2 0 0 1 1 2v2H4V9l3-1V3zM4 19v2h16', 1.8)],
    'chain': [('s', 'M9 7a4 4 0 0 1 0 8H7a4 4 0 0 1 0-8h2zM17 9a4 4 0 0 1 0 8h-2a4 4 0 0 1 0-8h2', 1.8)],
    'tent': [('s', 'M12 3L2 20h20L12 3zm0 0v17M8.5 20L12 13l3.5 7', 1.8)],
    'cart': [('s', 'M2 6h15v8H2zM17 10h4l1 4h-5', 1.8), ('c', 6, 17, 2.5, 1.8), ('c', 16, 17, 2.5, 1.8)],
    # brakujace w makiecie, a pokazywane przez prawdziwy pasek (ten sam jezyk: kreska 1.8 w 24x24)
    'book': [('s', 'M12 6c-2-1.5-5-2-8-1.5V19c3-.5 6 0 8 1.5 2-1.5 5-2 8-1.5V4.5c-3-.5-6 0-8 1.5zM12 6v14.5M6.5 9h3M6.5 12h3M14.5 9h3M14.5 12h3', 1.8)],
    'eye': [('s', 'M2 12s3.5-6 10-6 10 6 10 6-3.5 6-10 6S2 12 2 12z', 1.8), ('c', 12, 12, 3, 1.8)],
    'coins': [('s', 'M4 7c0-1.4 3.6-2.5 8-2.5s8 1.1 8 2.5-3.6 2.5-8 2.5S4 8.4 4 7zM4 7v4c0 1.4 3.6 2.5 8 2.5s8-1.1 8-2.5V7M4 11v4c0 1.4 3.6 2.5 8 2.5s8-1.1 8-2.5v-4M4 15v3c0 1.4 3.6 2.5 8 2.5s8-1.1 8-2.5v-3', 1.8)],
    'hull': [('s', 'M3 14h18l-2.5 5.5h-13L3 14zM12 3.5v7M8.5 7h7', 1.8)],
    'ship_sea': [('s', 'M12 3v11M12 4l6 8h-6M12 6l-4 6h4M4 15h16l-2 3H6l-2-3zM2 21.5c2-1.3 4-1.3 6 0s4 1.3 6 0 4-1.3 6 0', 1.8)],
    'heart_sick': [('s', 'M12 20s-8-5-8-11a4.5 4.5 0 0 1 8-2.8A4.5 4.5 0 0 1 20 9c0 6-8 11-8 11zM12 6.2l-1.8 4 3.2 2.3-1.9 4', 1.8)],
    'swords': [('s', 'M4 3l11 11M20 3L9 14M13 16l3-3 3 3-3 3zM11 16l-3-3-3 3 3 3zM18 18l3 3M6 18l-3 3', 1.8)],
    'sword': [('s', 'M20 3h1v1L10 15l-1-1L20 3zM6.5 12.5l5 5M8 16l-4 4M3 19l2 2', 1.8)],
    'arrow_up': [('s', 'M5 15l7-7 7 7', 2.4)],
    'star7': None,   # liczona nizej (Siedmiu - poboznosc / piety)
}


def _star7():
    pts = []
    for k in range(14):
        r = 9.5 if k % 2 == 0 else 4.6
        a = -math.pi / 2 + k * math.pi / 7
        pts.append((12 + r * math.cos(a), 12.5 + r * math.sin(a)))
    d = 'M%.3f %.3f' % pts[0] + ''.join('L%.3f %.3f' % p for p in pts[1:]) + 'z'
    return [('s', d, 1.8)]


ICONS['star7'] = _star7()


def icon_mask(name, w, h, glyph):
    """Maska ikony (0..1) w prostokacie w x h; znak glyph x glyph pikseli wysrodkowany."""
    S = ICON_SS
    im = Image.new('L', (w * S, h * S), 0)
    dr = ImageDraw.Draw(im)
    k = glyph * S / 24.0
    ox = (w * S - glyph * S) / 2
    oy = (h * S - glyph * S) / 2

    def tp(p):
        return (ox + p[0] * k, oy + p[1] * k)
    for el in ICONS[name]:
        if el[0] == 'c':
            subs, sw, fill = circle_path(el[1], el[2], el[3]), el[4], False
        elif el[0] == 's':
            subs, sw, fill = parse_path(el[1]), el[2], False
        else:
            subs, sw, fill = parse_path(el[1]), 0, True
        for pts, closed in subs:
            q = [tp(p) for p in pts]
            if fill:
                dr.polygon(q, fill=255)
                continue
            lw = sw * k
            dr.line(q, fill=255, width=max(1, int(round(lw))))
            rr = lw / 2
            for (x, y) in q:   # okragle zlacza i konce
                dr.ellipse((x - rr, y - rr, x + rr, y + rr), fill=255)
    im = im.resize((w, h), Image.LANCZOS)
    return np.clip(np.asarray(im, np.float32) / 255.0, 0, 1)


def shift(a, dx, dy):
    out = np.zeros_like(a)
    h, w = a.shape
    ys, yd = (slice(0, h - dy), slice(dy, h)) if dy >= 0 else (slice(-dy, h), slice(0, h + dy))
    xs, xd = (slice(0, w - dx), slice(dx, w)) if dx >= 0 else (slice(-dx, w), slice(0, w + dx))
    out[yd, xd] = a[ys, xs]
    return out


def render_icon(name, w, h, glyph, st, col=None):
    """Ikona w kolorze stylu (atrament/metal) z cieniem stylu."""
    m = icon_mask(name, w, h, glyph)
    c = Canvas(w, h)
    if st['ishadow'] is not None:
        sc, sdx, sdy = st['ishadow']
        sm = shift(m, sdx, sdy)
        c.paint(hx(sc), sm)
    c.paint(hx(col or st['ink']), m)
    return c.image()


# ------------------------------------------------------------------ style

STYLES = [
    dict(n=1, dir='1_parchment', name='Heraldic parchment', rad=14, brad=3,
         ink='#4a2e18', ink_hover='#7a1e14', ink_on='#f3e7c6', text='#4a2e18', warn='#8a2a1e',
         sun='#8a4a12', ishadow=None, launch_text='#4a2e18', launch_off='#4a2e1880', speed_on_fill='#7a1e14'),
    dict(n=2, dir='2_oak', name='Oak and iron', rad=4, brad=2,
         ink='#d8b46a', ink_hover='#f6dc9a', ink_on='#ff9d7a', text='#ead9b4', warn='#e0735c',
         sun='#f0c25a', ishadow=('#000000aa', 0, 2), launch_text='#2a1a0e', launch_off='#ead9b4c8', speed_on_fill=None),
    dict(n=3, dir='3_stone', name='Castle stone', rad=0, brad=2,
         ink='#ece8dc', ink_hover='#ffffff', ink_on='#ffb39c', text='#e4e0d6', warn='#e07b6a',
         warn_text='#ffa08a', sun='#f2d27a', ishadow=('#1b1a18', 0, 2), launch_text='#22211e', launch_off='#e4e0d6c8', speed_on_fill=None),
    dict(n=4, dir='4_leather', name='Leather and brass', rad=10, brad=4,
         ink='#e1bb64', ink_hover='#f6dc9a', ink_on='#3e110e', text='#f1dfb8', warn='#ff9a7a',
         sun='#5b1c17', ishadow=('#00000099', 0, 2), launch_text='#3e110e', launch_off='#f1dfb8c8', speed_on_fill='#e1bb64'),
    dict(n=5, dir='5_iron', name='Black iron and gold', rad=2, brad=2,
         ink='#d9b25c', ink_hover='#f2d68e', ink_on='#f2d68e', text='#e8dcc0', warn='#e35d4b',
         sun='#f2d68e', ishadow=('#000000aa', 0, 2), launch_text='#f2d68e', launch_off='#f2d68e80', speed_on_fill='#5a1018'),
]


# ------------------------------------------------------------------ tekstury (w calym prostokacie)

def tex_parchment(w, h, rng):
    X, Y = grid(w, h)
    rx = np.hypot((X - 0.30 * w) / (0.85 * w), (Y - 0.20 * h) / (0.85 * h * 2.2))
    t = np.clip(rx, 0, 1)[..., None]
    c0, c1, c2 = hx('#efe1bd')[:3], hx('#e2cf9f')[:3], hx('#cdb57f')[:3]
    g = np.where(t < 0.55, c0 + (c1 - c0) * (t / 0.55), c1 + (c2 - c1) * ((t - 0.55) / 0.45))
    n = fbm(h, w, 60, rng, 5)[..., None]
    fib = fbm(h, w, 3, rng, 2, aspect=8)[..., None]
    g = g * (0.94 + 0.09 * n) * (0.97 + 0.05 * fib)
    spots = np.clip((fbm(h, w, 25, rng, 3) - 0.66) * 4, 0, 1)[..., None]
    g = g * (1 - 0.05 * spots)
    return np.clip(g, 0, 1)


def tex_oak(w, h, rng):
    X, Y = grid(w, h)
    yy = np.mod(Y, 18)
    c = np.where(yy < 6, 0, np.where(yy < 14, 1, 2))
    pal = np.stack([hx('#5b3a22')[:3], hx('#4f321d')[:3], hx('#573821')[:3]])
    g = pal[c]
    grain = fbm(h, w, 3, rng, 3, aspect=40)[..., None]
    knots = fbm(h, w, 40, rng, 3)[..., None]
    g = g * (0.86 + 0.24 * grain) * (0.94 + 0.10 * knots)
    seam = (np.mod(X, 240) >= 236).astype(np.float32)[..., None]
    g = g * (1 - 0.33 * seam)
    return np.clip(g, 0, 1)


def tex_stone(w, h, rng, course_from_bottom=60):
    X, Y = grid(w, h)
    rx = np.hypot((X - 0.2 * w) / (0.9 * w), (Y - 0.3 * h) / (0.9 * h * 2))
    t = np.clip(rx, 0, 1)[..., None]
    c0, c1, c2 = hx('#7d7a72')[:3], hx('#62605a')[:3], hx('#4c4a46')[:3]
    g = np.where(t < 0.6, c0 + (c1 - c0) * (t / 0.6), c1 + (c2 - c1) * ((t - 0.6) / 0.4))
    # bloki: rzad dolny (od dolu 60 px) i rzedy nad nim po 64 px, spoiny co 188 px z przesunieciem
    yb = h - Y
    row = np.where(yb < course_from_bottom, 0, 1 + ((yb - course_from_bottom) // 64)).astype(np.int32)
    xoff = np.where(row % 2 == 0, 0, 94)
    col = ((X + xoff) // 188).astype(np.int32)
    blk = (row * 131 + col * 71) % 17 / 16.0
    g = g * (0.92 + 0.12 * blk[..., None])
    n = fbm(h, w, 14, rng, 4)[..., None]
    speck = (rng.random((h, w)) < 0.012).astype(np.float32)[..., None]
    g = g * (0.88 + 0.22 * n) * (1 - 0.18 * speck)
    # spoiny + jasniejszy brzeg bloku (swiatlo z gory/lewej)
    ry = np.where(yb < course_from_bottom, yb, (yb - course_from_bottom) % 64)
    hj = (np.abs(yb - course_from_bottom) < 2).astype(np.float32) + np.where(row > 0, ((ry > 61) | (ry < 1)).astype(np.float32), 0)
    hj = np.clip(hj * (yb > 2), 0, 1)
    vj = (np.mod(X + xoff, 188) < 4).astype(np.float32)
    joint = np.clip(hj + vj, 0, 1)[..., None]
    lit = ((np.mod(X + xoff, 188) >= 4) & (np.mod(X + xoff, 188) < 7)).astype(np.float32)[..., None]
    g = g * (1 + 0.10 * lit)
    g = g * (1 - 0.35 * joint)
    return np.clip(g, 0, 1)


def tex_leather(w, h, rng):
    X, Y = grid(w, h)
    rx = np.hypot((X - 0.4 * w) / (0.8 * w), (Y - 0.1 * h) / (0.8 * h * 2.2))
    t = np.clip(rx, 0, 1)[..., None]
    c0, c1, c2 = hx('#7a2a22')[:3], hx('#5b1c17')[:3], hx('#3e110e')[:3]
    g = np.where(t < 0.55, c0 + (c1 - c0) * (t / 0.55), c1 + (c2 - c1) * ((t - 0.55) / 0.45))
    peb = vnoise(h, w, 3.2, 3.2, rng)
    peb = np.abs(peb - 0.5) * 2
    n = fbm(h, w, 50, rng, 4)[..., None]
    g = g * (0.90 + 0.12 * peb[..., None]) * (0.92 + 0.14 * n)
    return np.clip(g, 0, 1)


def tex_iron(w, h, rng):
    X, Y = grid(w, h)
    t = (Y / h)[..., None]
    g = hx('#26252a')[:3] * (1 - t) + hx('#151418')[:3] * t
    br = fbm(h, w, 2, rng, 2, aspect=60)[..., None]
    g = g * (0.94 + 0.10 * br)
    return np.clip(g, 0, 1)


TEX = {1: tex_parchment, 2: tex_oak, 3: tex_stone, 4: tex_leather, 5: tex_iron}


# ------------------------------------------------------------------ ksztalty paneli

def panel_sdf(kind, st, w, h, X, Y):
    r = st['rad'] * SC
    if kind == 'left':
        d = sd_box(X, Y, 0, 0, w, h, (0, r, 0, 0))
        if st['n'] == 5:
            d = np.maximum(d, sd_half(X, Y, 1, -1, w - 32))
    elif kind == 'right':
        d = sd_box(X, Y, 0, 0, w, h, (r, 0, 0, 0))
        if st['n'] == 5:
            d = np.maximum(d, sd_half(X, Y, -1, -1, -32))
    else:  # centre
        d = sd_box(X, Y, 0, 0, w, h, (r, r, 0, 0))
        # 623v-styl3: bez wycietych rogow (blanki 60 x 48 = 30 x 24 w grze) - w grze wygladaly jak stopien w murze: gorny rzad ciosow
        # na 24 jedn. wezszy od dolnych, polka rogu ponizej gory panelu liczb; teraz gora prosta jak w stylu 2
        if st['n'] == 5:   # sciete rogi 36 (18 w grze)
            d = np.maximum(d, sd_half(X, Y, -1, -1, -36))
            d = np.maximum(d, sd_half(X, Y, 1, -1, w - 36))
    return d


def decorate(c, st, d, X, Y, w, h, rng, tex, rivets=True):
    """Tekstura w ksztalcie + ramki stylu (pasy wewnetrzne jak box-shadow inset w makiecie)."""
    a = cover(d)
    depth = -d
    ny, nx = normal_y(d)
    top = np.clip((-ny - 0.35) / 0.3, 0, 1)
    bottom = np.clip((ny - 0.35) / 0.3, 0, 1)
    c.paint(tex, a)
    n = st['n']
    if n == 1:
        c.paint(dark(0.18), a * np.clip(1 - depth / 26, 0, 1) ** 2)      # przyciemnione brzegi pergaminu
        c.paint(hx('#8b6a3e'), a * band(depth, 0, 4))
        c.paint(hx('#e7d6a9'), a * band(depth, 4, 10))
        c.paint(hx('#8b6a3e66'), a * band(depth, 10, 12))
    elif n == 2:
        c.paint(dark(0.25), a * np.clip(1 - depth / 18, 0, 1) ** 2)
        c.paint(hx('#2b2c2e'), a * band(depth, 0, 6) * top)
        c.paint(hx('#6d6f72'), a * band(depth, 6, 10) * top)
        c.paint(hx('#8d9093'), a * band(depth, 6, 7) * top * 0.6)
        c.paint(hx('#2b2c2e'), a * band(depth, 10, 14) * top)
        c.paint(hx('#1c120a'), a * band(depth, 0, 3) * (1 - top))
        if rivets:
            for k in range(int(w // 120) + 1):
                cx, cy = 60 + 120 * k, 8.0
                if cx > w - 8:
                    continue
                dd = sd_circle(X, Y, cx, cy, 4)
                inside = float(-d[int(cy), min(w - 1, int(cx))])
                if inside < 6 or float(-d[int(cy) + 6, min(w - 1, int(cx) + 6)]) < 6 or float(-d[int(cy) + 6, max(0, int(cx) - 6)]) < 6:
                    continue
                c.paint(hx('#3a3b3d'), cover(sd_circle(X, Y, cx, cy, 5)))
                c.paint(hx('#b9bcbf'), cover(dd))
                c.paint(hx('#ffffff99'), cover(sd_circle(X, Y, cx - 1.2, cy - 1.2, 1.4)))
    elif n == 3:
        c.paint(dark(0.22), a * np.clip(1 - depth / 14, 0, 1) ** 2)
        c.paint(hx('#9c988e'), a * band(depth, 0, 6) * top)
        c.paint(hx('#bdb8ac80'), a * band(depth, 0, 2) * top)
        c.paint(hx('#2a2926'), a * band(depth, 0, 4) * bottom)
        side = np.clip(1 - top - bottom, 0, 1)
        c.paint(hx('#3a3834'), a * band(depth, 0, 3) * side)
    elif n == 4:
        c.paint(dark(0.22), a * np.clip(1 - depth / 22, 0, 1) ** 2)
        c.paint(hx('#3a0f0c'), a * band(depth, 0, 6))
        c.paint(hx('#b98b3c'), a * band(depth, 6, 8))
        c.paint(hx('#e1bb6455'), a * band(depth, 6, 7))
        # szew: przerywana linia 2 px na glebokosci 16 (8 w grze), kreski 8 / przerwy 6 wzdluz krawedzi
        along = np.where(np.abs(ny) > np.abs(nx), X, Y)
        dash = (np.mod(along, 14) < 8).astype(np.float32)
        c.paint(hx('#e1bb6488'), a * band(depth, 15, 17) * dash)
        c.paint(hx('#00000040'), a * band(depth, 17, 18) * dash)
    elif n == 5:
        c.paint(hx('#d9b25c'), a * band(depth, 0, 4) * top)
        c.paint(hx('#000000'), a * band(depth, 4, 6) * top)
        c.paint(hx('#6b5428'), a * band(depth, 6, 8) * top)
        c.paint(hx('#6b5428'), a * band(depth, 0, 2) * (1 - top))
    return a


def panel(kind, st, w, h, seed):
    rng = np.random.default_rng(seed)
    X, Y = grid(w, h)
    d = panel_sdf(kind, st, w, h, X, Y)
    c = Canvas(w, h)
    tex = TEX[st['n']](w, h, rng)
    decorate(c, st, d, X, Y, w, h, rng, tex)
    if st['n'] == 4:   # mosiezne cwieki w rogach (okucia)
        studs = []
        if kind in ('left', 'centre'):
            studs.append((w - 26, 26))
        if kind in ('right', 'centre'):
            studs.append((26, 26))
        for (cx, cy) in studs:
            c.paint(hx('#3a0f0c'), cover(sd_circle(X, Y, cx, cy + 1, 6)))
            c.paint(hx('#b98b3c'), cover(sd_circle(X, Y, cx, cy, 5)))
            c.paint(hx('#f3d791'), cover(sd_circle(X, Y, cx - 1.5, cy - 1.5, 2)))
    return c.image()


# ------------------------------------------------------------------ przyciski

def bevel(c, d_at, a, light, darkc, dl=2, dd=2):
    """Faza jak inset box-shadow: ciemny pas gora-lewo, jasny dol-prawo."""
    X, Y = c._X, c._Y
    c.paint(hx(darkc), a * (1 - cover(d_at(X - dd, Y - dd))))
    c.paint(hx(light), a * (1 - cover(d_at(X + dl, Y + dl))))


def button(st, w, h, state, kind, seed=0):
    """kind: nav / speed / launch / army_front. state: normal / hover / pressed / disabled."""
    rng = np.random.default_rng(seed)
    X, Y = grid(w, h)
    n = st['n']
    r = (12 if (n == 4 and kind == 'launch') else st['brad']) * SC
    pad = 2

    def sdf(XX, YY):
        return sd_box(XX, YY, pad, pad, w - pad, h - pad, (r, r, r, r))
    d = sdf(X, Y)
    a = cover(d)
    depth = -d
    c = Canvas(w, h)
    c._X, c._Y = X, Y
    hov = state == 'hover'
    prs = state == 'pressed'
    if kind == 'launch' or kind == 'army_front':
        if n == 1:
            base = '#f1e4c1' if not prs else '#e2cf9f'
            c.paint(np.ones((h, w, 3), np.float32) * mix(base, '#ffffff', 0.25 if hov else 0) * (0.96 + 0.06 * fbm(h, w, 8, rng, 3)[..., None]), a)
            c.paint(hx('#4a2e18cc'), a * band(depth, 0, 4))
            if prs:
                c.paint(hx('#7a1e1455'), a * band(depth, 4, 7))
        elif n == 2:
            base = mix('#d8b46a', '#ffffff', 0.18) if hov else (mix('#d8b46a', '#000000', 0.15) if prs else hx('#d8b46a')[:3])
            c.paint(base * np.ones((h, w, 3), np.float32) * (0.95 + 0.08 * fbm(h, w, 6, rng, 2)[..., None]), a)
            c.paint(hx('#8a6a30'), a * (1 - cover(sdf(X, Y + (4 if not prs else -2)))))
            c.paint(hx('#000000'), a * band(depth, 0, 2))
        elif n == 3:
            base = '#dcd6c6' if hov else ('#b9b3a3' if prs else '#cfc9b8')
            c.paint(hx(base)[:3] * (0.94 + 0.10 * fbm(h, w, 8, rng, 3)[..., None]), a)
            if prs:
                bevel(c, sdf, a, '#ffffff66', '#8f8b80', 2, 4)
            else:
                bevel(c, sdf, a, '#8f8b80', '#ffffff88', 4, 2)
            c.paint(hx('#3a3834'), a * band(depth, 0, 1.5))
        elif n == 4:
            base = mix('#e1bb64', '#ffffff', 0.18) if hov else (mix('#e1bb64', '#000000', 0.15) if prs else hx('#e1bb64')[:3])
            c.paint(base * np.ones((h, w, 3), np.float32), a)
            c.paint(hx('#8a6424'), a * (1 - cover(sdf(X, Y + (4 if not prs else -2)))))
            c.paint(hx('#fff3c855'), a * band(depth, 0, 2) * (Y < h / 2))
        elif n == 5:
            base = '#6e1520' if hov else ('#410b11' if prs else '#5a1018')
            c.paint(hx(base), a)
            c.paint(hx('#d9b25c' if not hov else '#f2d68e'), a * band(depth, 0, 2))
            if prs:
                c.paint(dark(0.35), a * band(depth, 2, 6))
        if state == 'disabled':
            img = c.image()
            arr = np.asarray(img).astype(np.float32)
            arr[..., 3] *= 0.45
            return Image.fromarray(arr.astype(np.uint8), 'RGBA')
        return c.image()

    # nav / speed (pressed = wybrany / wcisniety bieg czasu)
    on_fill = st['speed_on_fill'] if kind == 'speed' else None
    if n == 1:
        if hov:
            c.paint(hx('#4a2e1818'), a)
        if prs:
            c.paint(hx(on_fill) if on_fill else hx('#4a2e1830'), a)
        c.paint(hx('#4a2e1880' if kind == 'speed' else '#4a2e1840'), a * band(depth, 0, 2))
        if prs and not on_fill:
            c.paint(hx('#4a2e18aa'), a * band(depth, 0, 2))
    elif n == 2:
        base = '#3a2414' if hov else ('#1c1109' if prs else '#2a1a0e')
        c.paint(hx(base)[:3] * (0.92 + 0.14 * fbm(h, w, 3, rng, 2, aspect=10)[..., None]), a)
        c.paint(hx('#000000'), a * band(depth, 0, 2))
        c.paint(hx('#d8b46a' if (hov or prs) else '#6d6f72'), a * band(depth, 2, 4))
        if prs:
            c.paint(dark(0.35), a * band(depth, 4, 8))
    elif n == 3:
        base = '#4a4843' if hov else ('#34322f' if prs else '#3e3c38')
        c.paint(hx(base)[:3] * (0.92 + 0.12 * fbm(h, w, 6, rng, 3)[..., None]), a)
        if prs:
            bevel(c, sdf, a, '#24231f', '#24231f', 2, 4)
        else:
            bevel(c, sdf, a, '#8f8b80', '#24231f', 2, 4)
    elif n == 4:
        if hov:
            c.paint(hx('#00000033'), a)
        if prs:
            c.paint(hx(on_fill) if on_fill else hx('#00000055'), a)
        c.paint(hx('#e1bb6488'), a * band(depth, 0, 2))
    elif n == 5:
        if hov or prs:
            c.paint(hx('#5a1018' if hov else '#4a0d14'), a)
        c.paint(hx('#d9b25c' if prs else '#6b5428'), a * band(depth, 0, 2))
    return c.image()


def nav_slot(st, w, h, state, seed=0):
    """Tlo przycisku nawigacji w rozmiarze warstwy MapBar.Left.Button.Backgrounds (plakietka w srodku slotu)."""
    inner_w, inner_h = w - 8, 88
    b = button(st, inner_w, inner_h, state, 'nav', seed)
    out = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    out.alpha_composite(b, ((w - inner_w) // 2, (h - inner_h) // 2))
    return out


# ------------------------------------------------------------------ tarcza slonca

def dial(st, size, hole, seed=0):
    """size: bok PNG; hole: promien przezroczystego srodka (0 = pelna tarcza z tlem stylu)."""
    rng = np.random.default_rng(seed)
    X, Y = grid(size, size)
    cx = cy = size / 2
    R = size / 2 - 1
    rr = np.hypot(X - cx, Y - cy)
    c = Canvas(size, size)
    n = st['n']
    # pierscienie od zewnatrz (makieta: box-shadow wokol tarczy 70)
    rings = {
        1: [(0, 2, '#8b6a3e'), (2, 10, '#e4d2a2'), (10, 12, '#8b6a3e'), (12, 14, '#5a3c1f55')],
        2: [(0, 4, '#2b2c2e'), (4, 8, '#8d9093'), (8, 12, '#2b2c2e')],
        3: [(0, 8, '#4c4a46')],
        4: [(0, 4, '#e1bb64'), (4, 10, '#3a0f0c')],
        5: [(0, 2, '#6b5428'), (2, 6, '#111013'), (6, 10, '#d9b25c')],
    }[n]
    inner = R - rings[-1][1]
    fill_in = {1: ('#f3e7c6', '#d9c08a'), 2: ('#3b2614', '#24160b'), 3: ('#56534d', '#3b3935'),
               4: ('#f3d791', '#7a5a22'), 5: ('#2e2a2e', '#111013')}[n]
    disk = cover(rr - R)
    depth = R - rr
    # tlo tarczy (w pierscieniu takze, zeby brzegi otworu mialy kolor stylu)
    t = np.clip(rr / inner, 0, 1)[..., None]
    g = hx(fill_in[0])[:3] * (1 - t) + hx(fill_in[1])[:3] * t
    if n == 4:
        g = np.where(t < 0.7, hx('#f3d791')[:3] + (hx('#b98b3c')[:3] - hx('#f3d791')[:3]) * (t / 0.7),
                     hx('#b98b3c')[:3] + (hx('#7a5a22')[:3] - hx('#b98b3c')[:3]) * ((t - 0.7) / 0.3))
    g = g * (0.95 + 0.08 * fbm(size, size, 10, rng, 3)[..., None])
    c.paint(g, disk)
    for (a0, a1, col) in rings:
        c.paint(hx(col), disk * band(depth, a0, a1))
    if n == 3:   # kamienne wglebienie: ciemny gora-lewo, jasny dol-prawo
        ang = np.arctan2(Y - cy, X - cx)
        lit = np.clip(np.cos(ang - math.pi / 4), 0, 1)
        shd = np.clip(-np.cos(ang - math.pi / 4), 0, 1)
        c.paint(hx('#8f8b80'), disk * band(depth, 8, 12) * lit)
        c.paint(hx('#24231f'), disk * band(depth, 8, 14) * shd)
    if hole > 0:
        # przezroczysty srodek: dzien/noc z gry widac pod pierscieniem; obwodka otworu w kolorze stylu
        c.paint(hx({1: '#8b6a3e', 2: '#2b2c2e', 3: '#24231f', 4: '#3a0f0c', 5: '#d9b25c'}[n]), cover(rr - hole - 3) * (1 - cover(rr - hole)))
        P = c.P
        keep = cover(hole - rr)   # 0 w srodku
        P *= keep[..., None]
    return c.image()


def army_plate(st, w, h, seed=0):
    """Tlo przycisku zbiorki armii (95x70 w grze) - plakietka w materiale panelu."""
    rng = np.random.default_rng(seed)
    X, Y = grid(w, h)
    r = max(st['rad'], 6) * SC
    d = sd_box(X, Y, 2, 2, w - 2, h - 2, (r, r, r, r))
    if st['n'] == 5:
        d = np.maximum(d, sd_half(X, Y, -1, -1, -24))
        d = np.maximum(d, sd_half(X, Y, 1, -1, w - 24))
    c = Canvas(w, h)
    tex = TEX[st['n']](w, h, rng)
    a = cover(d)
    depth = -d
    c.paint(tex, a)
    ring = {1: [('#8b6a3e', 0, 4), ('#e7d6a9', 4, 8)], 2: [('#2b2c2e', 0, 4), ('#6d6f72', 4, 7)],
            3: [('#9c988e', 0, 3), ('#2a2926', 3, 5)], 4: [('#3a0f0c', 0, 5), ('#b98b3c', 5, 7)],
            5: [('#d9b25c', 0, 3), ('#000000', 3, 5)]}[st['n']]
    for col, a0, a1 in ring:
        c.paint(hx(col), a * band(depth, a0, a1))
    return c.image()


# ------------------------------------------------------------------ zapis + atlas

def save(img, path, rec, key, logical, margins=None, note=None):
    img.save(path, optimize=True)
    e = {'file': os.path.basename(path), 'w': img.width, 'h': img.height, 'game_w': logical[0], 'game_h': logical[1]}
    if margins:
        e['nine_slice'] = {'left': margins[0], 'top': margins[1], 'right': margins[2], 'bottom': margins[3]}
    if note:
        e['note'] = note
    rec[key] = e


def build_atlas(items, out_png):
    """Proste pakowanie polkowe; 4 px odstepu, krawedz powielona o 1 px (bez przeciekow przy filtrowaniu)."""
    items = sorted(items, key=lambda t: (-t[1].height, -t[1].width))
    W = 1024
    x = y = 0
    rowh = 0
    pos = {}
    for key, im in items:
        if x + im.width + 4 > W:
            x = 0
            y += rowh + 4
            rowh = 0
        pos[key] = (x + 2, y + 2, im.width, im.height)
        x += im.width + 4
        rowh = max(rowh, im.height)
    H = y + rowh + 4
    H = 1 << (H - 1).bit_length()
    atlas = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    for key, im in items:
        px, py, w, h = pos[key]
        atlas.alpha_composite(im, (px, py))
    atlas.save(out_png, optimize=True)
    return {k: {'x': v[0], 'y': v[1], 'w': v[2], 'h': v[3]} for k, v in pos.items()}, (W, H)


NAV_IDS = {'escape_menu': 'menu', 'character_developer': 'helm', 'inventory': 'sack', 'manage_fleet': 'ship',
           'party': 'men', 'quest': 'scroll', 'clan': 'shield', 'kingdom': 'crown', 'memory_book': 'book'}
INFO_IDS = {'gold': 'coin', 'influence': 'banner', 'piety': 'star7', 'hit_points': 'heart', 'hit_points_sick': 'heart_sick',
            'troops': 'men', 'food': 'wheat', 'morale': 'laurel', 'speed': 'boot', 'speed_at_sea': 'ship_sea',
            'view_distance': 'eye', 'troop_wage': 'coins', 'ship_health': 'hull',
            'armoury_horses': 'horse', 'armoury_pack': 'cart', 'armoury_weapons': 'sword'}
# glify przyciskow czasu w rozmiarze widgetow w grze (2x): Pause 18x23, Play 20x24, FF 27x24, FFF (Better Time) 35x24
SPEED = {'pause': ('pause', 36, 46, 40), 'play': ('play', 40, 48, 42), 'fast': ('fast', 54, 48, 46), 'faster': ('faster', 70, 48, 50)}


def make_style(st, root):
    out = os.path.join(root, st['dir'])
    os.makedirs(out, exist_ok=True)
    for f in os.listdir(out):
        if f.endswith('.png') or f == 'manifest.json':
            os.remove(os.path.join(out, f))
    rec = {}
    small = []
    base_seed = 623 * 10 + st['n']

    def put(img, key, logical, margins=None, note=None, atlas=True):
        save(img, os.path.join(out, key + '.png'), rec, key, logical, margins, note)
        if atlas:
            small.append((key, img))

    # panele (9-slice; marginesy w px PNG, w grze polowa)
    put(panel('left', st, 1000, 124, base_seed + 1), 'panel_left', (500, 62), (24, 44, 48, 24),
        'left nav panel; stretch to MapBar ListPanel', atlas=False)
    put(panel('centre', st, 1040, 172, base_seed + 2), 'panel_centre', (520, 86), (72, 64, 72, 24),
        'centre time panel (style 3 battlements, style 5 cut corners inside the corner slices)', atlas=False)
    put(panel('right', st, 1080, 200, base_seed + 3), 'panel_right', (540, 100), (48, 44, 24, 24),
        'right info panel; mirror of left', atlas=False)
    # tarcza
    put(dial(st, 150, 56, base_seed + 4), 'dial_ring', (75, 75), None,
        'ring over the game day/night picture (transparent centre r=28 game units, the game clips the picture at r=29)')
    put(dial(st, 150, 0, base_seed + 4), 'dial_full', (75, 75), None, 'full dial with style background (use with icon dial_sun)')
    put(render_icon('sun', 80, 80, 64, st, st['sun']), 'dial_sun', (40, 40))
    # przyciski
    for s in ('normal', 'hover', 'pressed'):
        put(button(st, 88, 88, s, 'nav', base_seed + 5), 'btn_nav_' + s, (44, 44), (14, 14, 14, 14))
        put(button(st, 52, 52, s, 'speed', base_seed + 6), 'btn_speed_' + s, (26, 26), (10, 10, 10, 10))
        for sw in (34, 76, 90):
            put(nav_slot(st, sw * 2, 104, s, base_seed + 7), 'navslot_%d_%s' % (sw, s), (sw, 52), None,
                'MapBar.Left.Button.Backgrounds layer size %dx52 (exit 34, kingdom 90, others 76)' % sw)
    for s in ('normal', 'hover', 'pressed', 'disabled'):
        put(button(st, 128, 56, s, 'launch', base_seed + 8), 'btn_launch_' + s, (64, 28), (26, 20, 26, 20),
            'Army/Fleet/Ledger/Camp buttons (text colour in manifest colours.launch_text)')
    for s in ('normal', 'hover', 'pressed'):
        put(button(st, 138, 92, s, 'army_front', base_seed + 9), 'army_front_' + s, (69, 46), (26, 20, 26, 20))
    put(army_plate(st, 190, 140, base_seed + 10), 'army_bg', (95, 70), (32, 32, 32, 32))
    put(render_icon('swords', 78, 70, 60, st), 'army_icon', (39, 35))
    # ikony - pelny zestaw (80x80 = 40x40 w grze, znak 60 px)
    for name in ICONS:
        put(render_icon(name, 80, 80, 60, st), 'icon_' + name, (40, 40))
    # ikony nawigacji (60x40 w grze -> 120x80, znak 60 px), zwykla i najechana
    for gid, name in NAV_IDS.items():
        put(render_icon(name, 120, 80, 60, st), 'nav_' + gid, (60, 40), None, 'MapBar.Left.Icons layer ' + gid)
        put(render_icon(name, 120, 80, 60, st, st['ink_hover']), 'nav_' + gid + '_hover', (60, 40))
    # ikony prawego paska wedlug VisualId (40x40 w grze)
    for vid, name in INFO_IDS.items():
        col = st['warn'] if vid == 'hit_points_sick' else None
        put(render_icon(name, 80, 80, 60, st, col), 'info_' + vid, (40, 40), None, 'MapBar.Right.Icons layer ' + vid)
    # przyciski czasu: sam znak w rozmiarze widgetu (zwykly / najechany / wybrany) + wersja z tlem 26x26
    for key, (name, w, h, g) in SPEED.items():
        put(render_icon(name, w, h, g, st), 'speed_' + key, (w // 2, h // 2))
        put(render_icon(name, w, h, g, st, st['ink_hover']), 'speed_' + key + '_hover', (w // 2, h // 2))
        put(render_icon(name, w, h, g, st, st['ink_on']), 'speed_' + key + '_selected', (w // 2, h // 2))
        for s in ('normal', 'hover', 'pressed'):
            bg = button(st, 52, 52, s, 'speed', base_seed + 6)
            col = st['ink'] if s == 'normal' else (st['ink_hover'] if s == 'hover' else st['ink_on'])
            gl = render_icon(name, 52, 52, 32, st, col)
            bg.alpha_composite(gl)
            put(bg, 'speedbtn_%s_%s' % (key, s), (26, 26), None, 'button with glyph, pressed = selected speed')
    put(render_icon('arrow_up', 82, 68, 56, st), 'extend_arrow', (41, 34), None, 'MapInfoBarExtendButtonBrush')

    rects, asize = build_atlas(small, os.path.join(out, 'atlas.png'))
    for k, r in rects.items():
        rec[k]['atlas'] = r
    man = {
        'style': st['n'], 'name': st['name'], 'png_scale': SC,
        'note': 'Sizes in PNG pixels; game size = game_w x game_h (Gauntlet units at 1080p). nine_slice margins are in PNG '
                'pixels - halve them for SpriteData/NinePatch values in game units. atlas.png holds every image except panel_*.',
        'colours': {'icon': st['ink'], 'icon_hover': st['ink_hover'], 'icon_selected': st['ink_on'], 'text': st['text'],
                    'warning': st.get('warn_text', st['warn']), 'sun': st['sun'], 'launch_text': st['launch_text'],
                    'launch_text_disabled': st['launch_off']},
        'atlas': {'file': 'atlas.png', 'w': asize[0], 'h': asize[1]},
        'images': rec,
    }
    with open(os.path.join(out, 'manifest.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(man, f, indent=1, sort_keys=True)
    return rec


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    root = sys.argv[1] if len(sys.argv) > 1 else os.path.normpath(os.path.join(here, '..', '..', 'Armoury', 'Images', 'Pasek623'))
    os.makedirs(root, exist_ok=True)
    for st in STYLES:
        rec = make_style(st, root)
        print(st['dir'], len(rec), 'obrazkow')


if __name__ == '__main__':
    main()
