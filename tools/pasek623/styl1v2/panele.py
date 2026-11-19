# -*- coding: utf-8 -*-
"""
623 v2 - styl 1 "Heraldic parchment" w wersji powaznej (kancelaria rodu): panele, przyciski, tarcza + ozdobniki.

Zrodlo (tylko odczyt): n623t/Armoury/Images/Pasek623/1_parchment (manifest.json = kontrakt C# MapBarSkin623).
Wynik: pasek623v2/1_parchment/  - te same nazwy, rozmiary i prostokaty atlasu co w zrodle (manifest bez zmian),
       v3 (lista dyrektora art.): listwa mosiezna z nitami, rozety w obu gornych narozach, cienka winieta,
       tabliczki prostokatne (hover zlota ramka, pressed wglebienie, bez czerwieni), arras_strip = fryz w stylu
       Bayeux tylko nad prawym panelem (obszyte konce), arras_wash 7% z dziurami pod tekst, dluzsze choragwie
       odsuniete od figury i od zakladki armii, klejnot = tarcza z lwem wspietym + labry; polozenie w orn.json.
       podmienione: panel_left/centre/right, dial_ring/full, btn_nav_*, btn_speed_*, navslot_*, btn_launch_*,
       army_front_*, army_bg, speedbtn_* (tlo nowe, znak starym render_icon); ikony bez zmian (osobne zadanie).
       pasek623v2/1_parchment/orn/ - ozdobniki opcjonalne (A choragwie, B arras, C klejnot nad srodkiem) + orn.json.
       pasek623v2/panele-podglad.png - podglad na prawdziwym zrzucie z gry (4K = 2x jednostki gry = 1:1 PNG).

v4 (19.11, decyzje Jeffa): panel_*.png = prawdziwy arras z Bayeux (arras_bayeux.py, ../arras) wtkany w pergamin jako tlo,
       zloty skrecony sznur u gory (bez listwy z nitami), uklad 623k (srodek 472 j.); bez pasa arrasu nad panelami i bez klejnotu;
       choragwie opcjonalne na gornych rogach panelu srodkowego; orn/panel_*_plain.png = wersja bez arrasu.
       Funkcje bayeux()/arras_wash()/crest_img() zostaja w pliku, ale nie sa uzywane.
Kolejnosc: python -I ikony.py, potem python -I panele.py, potem python -I podglad.py.

Uzycie:  python -I panele.py
Wszystko z ziarna - ten sam wynik przy kazdym uruchomieniu.
"""
import json
import math
import os
import shutil
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
N623 = r'C:/Users/GAME/AppData/Local/Temp/claude/bfd708ab6e1d6456/264cfac3-8338-4c40-91b8-6c1304da3584/scratchpad/n623t'
SRC = os.path.join(N623, 'Armoury', 'Images', 'Pasek623', '1_parchment')
OLDGEN = os.path.join(N623, 'tools', 'pasek623')
SHOTS = r'C:/Users/GAME/Documents/Mount and Blade II Bannerlord/CrashScribe/zdjecia/raport618'
OUT = os.path.join(HERE, '1_parchment')
ORN = os.path.join(OUT, 'orn')

INK = '#4a2e18'
INK_D = '#2e1c0e'
CRIMSON = '#7a1e14'
GOLD_D = '#6e4c16'
GOLD = '#b68a32'
GOLD_L = '#ecd391'

# rozciaganie srodkowego wycinka w grze (zrodlo -> ekran), do wstepnego sciskania okraglych ksztaltow
# srodek: CW 588 j. gry = 1176 px, wycinki 72+72 -> (1176-144)/(1040-144)
# v4: uklad 623k (n623 41ad8aa3): srodek CW 472 j. = 944 px -> (944-144)/(1040-144) = 0.893 (srodek SCISKANY w grze, medalion
# rysowany wstepnie poszerzony); lewy panel = LeftPad 10 + przyciski + 16 -> na zrzucie 4K 1244 px
CENTRE_W, LEFT_W, RIGHT_W = 944, 1244, 1440
STRETCH_CENTRE = (CENTRE_W - 144) / (1040 - 144)
STRETCH_LEFT = (LEFT_W - 72) / (1000 - 72)      # zalezy od liczby przyciskow nawigacji
STRETCH_RIGHT = (RIGHT_W - 72) / (1080 - 72)     # zrzut 4K: prawy panel 720 j.; zalezy od dlugosci liczb


# ------------------------------------------------------------------ podstawy

def hx(s):
    s = s.lstrip('#')
    if len(s) == 6:
        s += 'ff'
    return np.array([int(s[i:i + 2], 16) / 255.0 for i in (0, 2, 4, 6)], np.float32)


def rgb(s):
    return hx(s)[:3]


def lerp(a, b, t):
    t = np.asarray(t, np.float32)
    if t.ndim:
        t = t[..., None]
    return rgb(a) * (1 - t) + rgb(b) * t


def vnoise(h, w, sy, sx, rng):
    gh, gw = max(2, int(h / sy) + 3), max(2, int(w / sx) + 3)
    g = rng.random((gh, gw)).astype(np.float32)
    im = Image.fromarray(g, 'F').resize((w, h), Image.BICUBIC)
    return np.clip(np.asarray(im, np.float32), 0, 1)


def fbm(h, w, scale, rng, octv=4, gain=0.55, aspect=1.0):
    tot = np.zeros((h, w), np.float32)
    amp, s, norm = 1.0, scale, 0.0
    for _ in range(octv):
        tot += vnoise(h, w, max(1.2, s), max(1.2, s * aspect), rng) * amp
        norm += amp
        amp *= gain
        s /= 2.0
    return tot / norm


def fbm_wrap(h, w, scale, rng, octv=4, gain=0.55, aspect=1.0):
    """Szum powtarzalny w poziomie (kafel bez szwu)."""
    n = fbm(h, 2 * w, scale, rng, octv, gain, aspect)
    x = np.arange(w, dtype=np.float32)[None, :] / w
    return n[:, w:] * (1 - x) + n[:, :w] * x


def grid(w, h, ox=0.0, oy=0.0, k=1.0):
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    return (x + 0.5) / k + ox, (y + 0.5) / k + oy


def sd_box(X, Y, x0, y0, x1, y1):
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    bx, by = (x1 - x0) / 2, (y1 - y0) / 2
    qx, qy = np.abs(X - cx) - bx, np.abs(Y - cy) - by
    return np.minimum(np.maximum(qx, qy), 0) + np.hypot(np.maximum(qx, 0), np.maximum(qy, 0))


def sd_chamfer(X, Y, x0, y0, x1, y1, ch):
    d = sd_box(X, Y, x0, y0, x1, y1)
    if ch > 0:
        s = 1 / math.sqrt(2)
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        hw, hh = (x1 - x0) / 2, (y1 - y0) / 2
        d = np.maximum(d, ((np.abs(X - cx) + np.abs(Y - cy)) - (hw + hh - ch)) * s)
    return d


def cover(d, aa=1.0):
    return np.clip(0.5 - d / aa, 0, 1)


def band(depth, a, b):
    return np.clip(depth - a + 0.5, 0, 1) * np.clip(b - depth + 0.5, 0, 1)


class Canvas:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.P = np.zeros((h, w, 4), np.float32)

    def paint(self, col, cov):
        cov = np.broadcast_to(np.asarray(cov, np.float32), (self.h, self.w))
        if isinstance(col, str):
            col = hx(col)
        col = np.asarray(col, np.float32)
        if col.ndim == 3:
            c3, a = col, cov
        elif col.shape[0] == 4:
            c3, a = col[:3], cov * col[3]
        else:
            c3, a = col, cov
        self.P[..., :3] = c3 * a[..., None] + self.P[..., :3] * (1 - a[..., None])
        self.P[..., 3] = a + self.P[..., 3] * (1 - a)

    def paint_img(self, im, x, y):
        """Nalozenie obrazka RGBA (PIL) w punkcie x,y (obciecie do plotna)."""
        a = np.asarray(im, np.float32) / 255.0
        h, w = a.shape[:2]
        x0, y0 = max(0, x), max(0, y)
        x1, y1 = min(self.w, x + w), min(self.h, y + h)
        if x1 <= x0 or y1 <= y0:
            return
        sub = a[y0 - y:y1 - y, x0 - x:x1 - x]
        al = sub[..., 3:4]
        P = self.P[y0:y1, x0:x1]
        P[..., :3] = sub[..., :3] * al + P[..., :3] * (1 - al)
        P[..., 3:4] = al + P[..., 3:4] * (1 - al)

    def image(self):
        a = self.P[..., 3:4]
        c = np.where(a > 1e-5, self.P[..., :3] / np.maximum(a, 1e-5), 0)   # alfa premnozona -> zwykla
        out = np.concatenate([np.clip(c, 0, 1), a], axis=2)
        return Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), 'RGBA')


def to_img(rgbarr, alpha):
    out = np.concatenate([np.clip(rgbarr, 0, 1), np.clip(alpha, 0, 1)[..., None]], axis=2)
    return Image.fromarray((out * 255 + 0.5).astype(np.uint8), 'RGBA')


def down(im, k):
    """Zmniejszenie obrazu RGBA z nadprobkowania (alfa premnozona - bez obwodek)."""
    a = np.asarray(im, np.float32) / 255.0
    pm = a.copy()
    pm[..., :3] *= pm[..., 3:4]
    h, w = a.shape[0] // k, a.shape[1] // k
    pm = pm[:h * k, :w * k].reshape(h, k, w, k, 4).mean(axis=(1, 3))
    al = pm[..., 3:4]
    pm[..., :3] = np.where(al > 1e-5, pm[..., :3] / np.maximum(al, 1e-5), 0)
    return Image.fromarray((np.clip(pm, 0, 1) * 255 + 0.5).astype(np.uint8), 'RGBA')


def mask_down(m, k):
    h, w = m.shape[0] // k, m.shape[1] // k
    return m[:h * k, :w * k].reshape(h, k, w, k).mean(axis=(1, 3))


def squash_x(im, f):
    """Wstepne sciskanie w poziomie (srodkowy wycinek panelu rozciaga gra o f)."""
    if abs(f - 1) < 1e-3:
        return im
    return im.resize((max(1, int(round(im.width / f))), im.height), Image.LANCZOS)


# ------------------------------------------------------------------ pergamin

def parchment(w, h, rng, sx=1.0, light=0.0):
    """Stary pergamin: plamy tonu, wlokna, przebarwienia (foxing). sx - wstepne sciskanie szumu w poziomie."""
    a = 1.0 / sx
    tone = fbm(h, w, 90, rng, 5, aspect=1.6 * a)
    g = lerp('#efe0b8', '#d6bd8a', np.clip((tone - 0.35) * 1.6, 0, 1))
    mott = fbm(h, w, 22, rng, 4, aspect=a)
    g = g * (0.95 + 0.08 * mott[..., None])
    # wlokna: dlugie poziome nitki + krotkie skosne wloski
    fib = fbm(h, w, 1.3, rng, 2, aspect=22 * a)
    g = g * (0.975 + 0.045 * fib[..., None])
    fm = Image.new('L', (w * 3, h * 3), 0)
    dr = ImageDraw.Draw(fm)
    for _ in range(int(w * h / 1400)):
        x, y = rng.random() * w * 3, rng.random() * h * 3
        ang = rng.normal(0, 0.5)
        ln = rng.uniform(10, 40) * 3
        dr.line([(x, y), (x + math.cos(ang) * ln * a, y + math.sin(ang) * ln * 0.4)], fill=int(rng.uniform(90, 255)), width=2)
    fl = mask_down(np.asarray(fm, np.float32) / 255.0, 3)
    sgn = (fbm(h, w, 6, rng, 2) > 0.5).astype(np.float32) * 2 - 1
    g = g * (1 + 0.035 * fl[..., None] * sgn[..., None])
    # foxing - rdzawe kropki i plamy, gesciej przy brzegach
    X, Y = grid(w, h)
    edge = np.minimum(np.minimum(X, w - X), np.minimum(Y, h - Y))
    fox = np.zeros((h, w), np.float32)
    for _ in range(int(w * h / 2600)):
        cx, cy = rng.random() * w, rng.random() * h
        e = min(cx, w - cx, cy, h - cy)
        if rng.random() > 0.35 + 0.65 * math.exp(-e / 30):
            continue
        r = rng.uniform(0.8, 3.6)
        d = np.hypot((X - cx) * sx, Y - cy) if r < 3 else np.hypot((X - cx) * sx, Y - cy) * rng.uniform(0.8, 1.2)
        fox = np.maximum(fox, np.clip(1 - d / r, 0, 1) ** 0.7 * rng.uniform(0.25, 0.8))
    blot = np.clip((fbm(h, w, 14, rng, 3, aspect=a) - 0.64) * 5, 0, 1) * np.clip(1 - edge / 70, 0.2, 1)
    g = g * (1 - 0.10 * blot[..., None]) + rgb('#8a5a2c') * 0.10 * blot[..., None]
    g = g * (1 - 0.35 * fox[..., None]) + rgb('#7c4a1e') * 0.35 * fox[..., None]
    if light:
        g = g + (1 - g) * light
    return np.clip(g, 0, 1)




# ------------------------------------------------------------------ elementy zdobne



def rosette_img(R, ss=4, disc=True):
    """Celtycki wezel w kole (jak narozniki karty card5_heraldic): 4 petle przeplatane z obreczami, zloto + atrament."""
    S = int(math.ceil(R * 2 + 4))
    X, Y = grid(S * ss, S * ss, -S / 2, -S / 2, ss)
    bw = R * 0.075
    ol = max(0.8, R * 0.035)
    loops = []
    for k in range(4):
        th = math.pi / 4 + k * math.pi / 2
        ox, oy = math.cos(th) * R * 0.34, math.sin(th) * R * 0.34
        r = R * 0.47
        dx, dy = X - ox, Y - oy
        dist = np.abs(np.hypot(dx, dy) - r)
        phi = np.arctan2(dy, dx)
        loops.append((dist, np.sin(3 * phi + k * math.pi / 2 + th)))
    rr = np.hypot(X, Y)
    ang = np.arctan2(Y, X)
    loops.append((np.abs(rr - R * 0.70), np.sin(8 * ang + math.pi / 8)))
    H = np.full(X.shape, -9.0, np.float32)
    top = np.full(X.shape, -1, np.int32)
    for i, (dist, hgt) in enumerate(loops):
        on = dist < bw + ol
        upd = on & (hgt > H)
        H = np.where(upd, hgt, H)
        top = np.where(upd, i, top)
    dtop = np.full(X.shape, 99.0, np.float32)
    for i, (dist, _) in enumerate(loops):
        dtop = np.where(top == i, dist, dtop)
    c = np.zeros(X.shape + (3,), np.float32)
    al = np.zeros(X.shape, np.float32)
    if disc:
        dd = rr - R
        al = np.clip(0.5 - dd / ss, 0, 1)
        c[:] = lerp('#e6d3a2', '#cdb27a', np.clip(rr / R, 0, 1) ** 2)
        ring = (np.abs(rr - (R - 1.2)) < 0.8).astype(np.float32)
        c = c * (1 - ring[..., None]) + rgb(INK) * ring[..., None]
        ring2 = (np.abs(rr - (R * 0.86)) < 0.35).astype(np.float32) * 0.6
        c = c * (1 - ring2[..., None]) + rgb(INK) * ring2[..., None]
    strand = (top >= 0) & (dtop < bw)
    outline = (top >= 0) & (dtop >= bw)
    t = np.clip(dtop / bw, 0, 1)
    fill = lerp(GOLD_L, GOLD, t ** 1.5)
    c = np.where(strand[..., None], fill, c)
    c = np.where(outline[..., None], rgb(INK_D), c)
    al = np.maximum(al, (top >= 0).astype(np.float32))
    return down(to_img(c, al), ss)


def diamond_mask(X, Y, cx, cy, rx, ry):
    return (np.abs(X - cx) / rx + np.abs(Y - cy) / ry) - 1


# ------------------------------------------------------------------ panele

RULES_SIDE = (6.0, 8.2, 10.0, 11.4, 13.0, 13.9)   # atrament / zloto / atrament (glebokosc od brzegu)


def frame_rules(c, w, h, top_inset, sides='lrt', bottom=(2.6, 3.8), skip_left=False, skip_right=False):
    """Podwojna linia atramentem z cienka zlota pomiedzy; u dolu tylko pojedyncza linia (przyciski siegaja dna)."""
    X, Y = grid(w, h)
    a0, a1, g0, g1, b0, b1 = RULES_SIDE
    T = top_inset
    L = 0 if not skip_left else -40
    Rr = 0 if not skip_right else -40

    def ring(i0, i1, ti0, ti1):
        o = sd_box(X, Y, L + i0, ti0, w - Rr - i0, h - bottom[0])
        inn = sd_box(X, Y, L + i1, ti1, w - Rr - i1, h - bottom[0])
        return cover(o) * (1 - cover(inn))
    c.paint(INK, ring(a0, a1, T, T + (a1 - a0)) * 0.92)
    gm = ring(g0, g1, T + (g0 - a0), T + (g1 - a0))
    c.paint(lerp(GOLD, GOLD_L, 0.35), gm)
    c.paint(INK, ring(b0, b1, T + (b0 - a0), T + (b1 - a0)) * 0.75)
    c.paint(INK, band(h - Y, bottom[0], bottom[1]) * 0.85 * cover(-X + L) * cover(X - (w - Rr)))


def panel_base(w, h, seed, sx, sides, top_inset=17.0, cord=(3.0, 13.0), cord_stretch=1.0, rules=True,
               skip_left=False, skip_right=False, tap=None, wrap=None):
    rng = np.random.default_rng(seed)
    c = Canvas(w, h)
    c.paint(parchment(w, h, rng, sx), 1.0)
    if tap is not None:     # v4: prawdziwy arras z Bayeux wtkany w pergamin (mnozenie: faktura pergaminu zostaje)
        c.P[..., :3] *= (1 - tap)
    aged_edges(c, w, h, rng, sides=sides)
    if rules:
        frame_rules(c, w, h, top_inset, skip_left=skip_left, skip_right=skip_right)
    cord_layer(c, w, cord[0], cord[1], x_stretch=cord_stretch, wrap=wrap)
    return c


def medallion_img(R=90, ss=3):
    """Heraldyczna oprawa tarczy slonca/ksiezyca (rysowana w przestrzeni ekranu, potem sciskana)."""
    S = int(2 * R + 24)
    X, Y = grid(S * ss, S * ss, -S / 2, -S / 2, ss)
    rr = np.hypot(X, Y)
    ang = np.arctan2(Y, X)
    px = 1.0 / ss
    c = Canvas(S * ss, S * ss)
    edge = R - 5 + 3.2 * np.cos(16 * ang)          # zabkowany (polkoliste luki) brzeg
    inside = np.clip((edge - rr) / px * 0.5 + 0.5, 0, 1)
    c.paint(lerp('#e2cd99', '#cbb07a', np.clip((rr - 60) / 30, 0, 1)), inside * 0.92)
    # grawerowane promienie
    k = np.mod(ang / (2 * math.pi) * 64, 1.0)
    ray = np.clip(1 - np.abs(k - 0.5) / (0.09), 0, 1)
    longr = (np.mod(np.floor(ang / (2 * math.pi) * 64), 2) == 0)
    rend = np.where(longr, edge - 2.5, edge - 7.5)
    c.paint(INK, ray * band(rr, 78.5, 200) * cover(rr - rend) * inside * 0.55)
    c.paint(INK, np.clip(1 - np.abs(rr - edge) / (0.9), 0, 1))
    c.paint(INK, np.clip(1 - np.abs(rr - (edge - 2.6)) / 0.4, 0, 1) * 0.45 * inside)
    # zlota obrecz z perelkowaniem
    g = band(rr, 70.5, 77.5)
    c.paint(lerp(GOLD_D, GOLD_L, np.clip(0.5 - 0.5 * np.sin(ang + 0.6) * 0.8 + (77.5 - rr) / 14, 0, 1)), g)
    bead_k = np.mod(ang / (2 * math.pi) * 48, 1.0) - 0.5
    bead = np.hypot(bead_k * (2 * math.pi * 74 / 48), rr - 74) - 1.4
    c.paint(GOLD_L, np.clip(0.5 - bead / px, 0, 1) * g)
    c.paint(INK_D, np.clip(0.5 - (np.hypot(bead_k * (2 * math.pi * 74 / 48), rr - 74) - 1.4) / px, 0, 1)
            * np.clip(0.5 + (np.hypot(bead_k * (2 * math.pi * 74 / 48), rr - 74) - 0.9) / px, 0, 1) * 0.0)
    c.paint(INK_D, np.clip(1 - np.abs(rr - 70.2) / 0.9, 0, 1))
    c.paint(INK_D, np.clip(1 - np.abs(rr - 77.8) / 0.9, 0, 1))
    c.paint(INK, band(rr, 64, 70.2) * 0.10)
    c.paint(INK, np.clip(1 - np.abs(rr - 65.5) / 0.5, 0, 1) * 0.6)
    # klejnot u gory: zloty romb z kropkami
    dm = diamond_mask(X, Y, 0, -(R - 1), 6.5, 9.0)
    c.paint(INK_D, np.clip(0.5 - dm * 6 / px, 0, 1))
    dm2 = diamond_mask(X, Y, 0, -(R - 1), 4.6, 7.0)
    c.paint(lerp(GOLD, GOLD_L, np.clip(-(X + Y + R) / 10 + 0.5, 0, 1)), np.clip(0.5 - dm2 * 5 / px, 0, 1))
    for sxn in (-1, 1):
        d = np.hypot(X - sxn * 11, Y + (R - 4)) - 1.8
        c.paint(INK_D, np.clip(0.5 - d / px, 0, 1))
    return down(c.image(), ss)


def flourish(c, w, h, cx, y, x_from, x_to, sx=1.0, side=1):
    """Cienka grawerowana linia z romb-zakonczeniem i zawijasem (jak przerywnik na karcie)."""
    X, Y = grid(w, h)
    xa, xb = cx + side * x_from / sx, cx + side * x_to / sx
    lo, hi = min(xa, xb), max(xa, xb)
    t = np.clip((X - lo) / max(1, hi - lo), 0, 1)
    if side < 0:
        t = 1 - t
    thick = 0.5 + 0.9 * np.sin(np.pi * np.clip(t * 0.9 + 0.05, 0, 1))
    line = np.clip(thick - np.abs(Y - y) + 0.5, 0, 1) * cover(lo - X) * cover(X - hi)
    c.paint(INK, line * 0.85)
    # zawijas na koncu
    ex = xb
    d = np.abs(np.hypot((X - (ex - side * 3.2 / sx)) * sx, Y - (y - 3.2)) - 3.2)
    arc = np.clip(1 - d / 0.7, 0, 1) * ((Y - (y - 3.2)) * 1 > -3.3)
    c.paint(INK, arc * 0.8)
    d2 = np.hypot((X - xa) * sx, Y - y) - 2.0
    c.paint(INK, cover(d2) * 0.9)






DIAL_Y = 109.5   # srodek tarczy w panelu srodkowym (px PNG od gory; zmierzone na zrzucie 4K)




# ------------------------------------------------------------------ tarcza (atlas)

def dial_img(size=150, hole=56, seed=0):
    ss = 3
    X, Y = grid(size * ss, size * ss, -size / 2, -size / 2, ss)
    rr = np.hypot(X, Y)
    ang = np.arctan2(Y, X)
    R = size / 2 - 1
    rng = np.random.default_rng(seed)
    c = Canvas(size * ss, size * ss)
    disk = np.clip((R - rr) * ss + 0.5, 0, 1)
    base = parchment(size * ss, size * ss, rng, 1.0)
    c.paint(base * (1 - 0.18 * np.clip((rr - hole) / (R - hole), 0, 1))[..., None], disk)
    # zlota obrecz z radelkowaniem
    g = band(rr * ss, (R - 10) * ss, (R - 1.5) * ss)
    lit = 0.5 - 0.5 * np.sin(ang + 0.7)
    c.paint(lerp(GOLD_D, GOLD_L, np.clip(0.25 + 0.6 * lit + ((R - 1.5) - rr) / 18, 0, 1)), g)
    k = np.mod(ang / (2 * math.pi) * 60, 1.0)
    notch = np.clip(1 - np.abs(k - 0.5) / 0.13, 0, 1)
    c.paint(INK_D, notch * g * 0.55)
    c.paint(INK_D, np.clip(1 - np.abs(rr - (R - 0.8)) * ss / 2.2, 0, 1))
    c.paint(INK_D, np.clip(1 - np.abs(rr - (R - 10.3)) * ss / 2.0, 0, 1))
    # pas pergaminu z kropkami godzin
    for i in range(12):
        a = i * math.pi / 6 - math.pi / 2
        r0 = (max(hole, 56) + (R - 10.3)) / 2   # pelna tarcza: kropki tez na pasie (srodek wolny dla slonca)
        d = np.hypot(X - math.cos(a) * r0, Y - math.sin(a) * r0) - (1.6 if i % 3 else 2.3)
        c.paint(INK if i % 3 else CRIMSON, np.clip(0.5 - d * ss, 0, 1))
    c.paint(INK, np.clip(1 - np.abs(rr - (hole + 3.6)) * ss / 1.2, 0, 1) * 0.6)
    c.paint(INK_D, band(rr * ss, hole * ss, (hole + 2.4) * ss))
    if hole > 0:
        keep = np.clip((rr - hole) * ss + 0.5, 0, 1)
        c.P *= keep[..., None]
    else:
        inner = rr < hole
        t = np.clip(rr / hole, 0, 1)
        c.paint(lerp('#f2e5c2', '#d8bf8a', t), inner.astype(np.float32))
        c.paint(INK_D, band(rr * ss, (hole - 0.5) * ss, (hole + 2.4) * ss))
    return down(c.image(), ss)


# ------------------------------------------------------------------ przyciski





def plaque_solid(w, h, state, seed=0, pad=2, ch=7, corner_marks=True):
    """Tabliczka kancelaryjna (Army/Fleet/Ledger/Camp, zbiorka armii): jasny pergamin, ramka atrament-zloto-atrament."""
    rng = np.random.default_rng(seed)
    X, Y = grid(w, h)
    d = sd_chamfer(X, Y, pad, pad, w - pad, h - pad, ch)
    a = cover(d)
    depth = -d
    c = Canvas(w, h)
    hov, prs, dis = state == 'hover', state == 'pressed', state == 'disabled'
    tex = parchment(w, h, rng, 1.0, light=0.25 if hov else (0.0 if prs else 0.12))
    if prs:
        tex = tex * 0.90
    c.paint(tex, a)
    c.paint('#5b3517', a * np.clip(1 - depth / 9, 0, 1) ** 2 * 0.35)
    if prs:
        c.paint('#000000', a * np.clip(1 - (Y - pad) / 12, 0, 1) * 0.20)
    c.paint(INK_D, a * band(depth, 0, 2.0))
    gold = lerp(GOLD, GOLD_L, 0.75 if hov else 0.35)
    c.paint(CRIMSON if prs else gold, a * band(depth, 3.2, 4.6))
    c.paint(INK, a * band(depth, 5.8, 6.6) * 0.8)
    if corner_marks:
        for (cx, cy) in ((pad + ch + 3.2, pad + ch + 3.2), (w - pad - ch - 3.2, pad + ch + 3.2),
                         (pad + ch + 3.2, h - pad - ch - 3.2), (w - pad - ch - 3.2, h - pad - ch - 3.2)):
            dm = diamond_mask(X, Y, cx, cy, 2.0, 2.0)
            c.paint(gold if not prs else CRIMSON, cover(dm * 2.0))
            c.paint(INK_D, cover(dm * 2.0 - 0.0) * (1 - cover(dm * 2.0 + 0.9)) * 0.8)
    img = c.image()
    if dis:
        arr = np.asarray(img).astype(np.float32)
        lum = arr[..., :3].mean(axis=2, keepdims=True)
        arr[..., :3] = arr[..., :3] * 0.45 + lum * 0.55
        arr[..., 3] *= 0.5
        img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), 'RGBA')
    return img


def army_plate_img(w=190, h=140, seed=0):
    rng = np.random.default_rng(seed)
    X, Y = grid(w, h)
    d = sd_chamfer(X, Y, 2, 2, w - 2, h - 2, 12)
    a = cover(d)
    depth = -d
    c = Canvas(w, h)
    c.paint(parchment(w, h, rng, 1.0), a)
    c.paint('#5b3517', a * np.clip(1 - depth / 14, 0, 1) ** 2 * 0.45)
    c.paint(INK_D, a * band(depth, 0, 2.2))
    c.paint(lerp(GOLD, GOLD_L, 0.35), a * band(depth, 4.0, 5.6))
    c.paint(INK, a * band(depth, 7.0, 7.9) * 0.8)
    out = c.image()
    for (cx, cy) in ((17, 17), (w - 17, 17), (17, h - 17), (w - 17, h - 17)):
        r = rosette_img(9, ss=6, disc=True)
        out.alpha_composite(r, (cx - r.width // 2, cy - r.height // 2))
    return out


# ------------------------------------------------------------------ figury arrasu (sylwetki w czesciach - kazda czesc swoj kolor welny)

def _P(pts, x0, y0, sw, sh, flip):
    out = []
    for (x, y) in pts:
        if flip:
            x = 100 - x
        out.append((x0 + x * sw / 100.0, y0 + y * sh / 100.0))
    return out


def _rect(pq):
    (a, b), (c, d) = pq
    return [min(a, c), min(b, d), max(a, c), max(b, d)]


def _limb(dr, P, L, pts, w0, w1, fill=255):
    """Konczyna zwezajaca sie od w0 do w1 (odcinki z kolkami na stawach)."""
    pp = P(pts)
    n = len(pp)
    for i in range(n - 1):
        t0, t1 = i / (n - 1), (i + 1) / (n - 1)
        wa, wb = w0 + (w1 - w0) * t0, w0 + (w1 - w0) * t1
        (xa, ya), (xb, yb) = pp[i], pp[i + 1]
        dx, dy = xb - xa, yb - ya
        ln = math.hypot(dx, dy) or 1
        nx, ny = -dy / ln, dx / ln
        ra, rb = L(wa) / 2, L(wb) / 2
        dr.polygon([(xa + nx * ra, ya + ny * ra), (xb + nx * rb, yb + ny * rb), (xb - nx * rb, yb - ny * rb), (xa - nx * ra, ya - ny * ra)], fill=fill)
        dr.ellipse([xa - ra, ya - ra, xa + ra, ya + ra], fill=fill)
    (xb, yb) = pp[-1]
    rb = L(w1) / 2
    dr.ellipse([xb - rb, yb - rb, xb + rb, yb + rb], fill=fill)


def lion_parts(w, h, flip=False, ss=6):
    """Lew kroczacy (passant) heraldyczny: grzywa plomienista, prawa przednia lapa uniesiona, ogon w S z kita nad grzbietem."""
    W, H = w * ss, h * ss
    body = Image.new('L', (W, H), 0)
    dr = ImageDraw.Draw(body)
    P = lambda pts: _P(pts, 0, 0, W, H, flip)
    L = lambda v: max(1, v * W / 100.0)
    # tulow: szeroka piers, waska talia, mocny zad
    dr.polygon(P([(18, 50), (24, 42), (36, 44), (50, 47), (60, 40), (70, 34), (78, 40), (80, 54), (72, 62), (60, 60),
                  (48, 57), (36, 60), (24, 62), (17, 57)]), fill=255)
    # grzywa (plomienie) i glowa z otwarta paszcza
    mane = [(62, 38), (63, 30), (60, 24), (67, 26), (66, 17), (73, 22), (75, 12), (80, 19), (85, 14), (85, 22), (91, 22),
            (96, 27), (99, 31), (93, 33), (98, 37), (92, 39), (88, 43), (84, 50), (86, 56), (79, 55), (78, 62), (72, 57), (66, 60), (66, 50)]
    dr.polygon(P(mane), fill=255)
    dr.polygon(P([(83, 17), (85, 9), (89, 17)]), fill=255)
    # konczyny
    _limb(dr, P, L, [(26, 56), (20, 70), (25, 84), (24, 95)], 10, 5)      # tylna dalsza
    _limb(dr, P, L, [(36, 56), (40, 72), (36, 84), (40, 95)], 10, 5)      # tylna blizsza
    _limb(dr, P, L, [(70, 56), (72, 74), (70, 95)], 9, 5)                 # przednia stojaca
    _limb(dr, P, L, [(76, 52), (86, 58), (92, 50), (98, 46)], 8, 4.5)     # przednia uniesiona
    for (px, py) in ((25, 95), (41, 95), (71, 95)):
        q = P([(px - 5.5, py - 3), (px + 5.5, py + 3)])
        dr.ellipse(_rect(q), fill=255)
    # ogon S + kita (trzy plomienie)
    _limb(dr, P, L, [(19, 50), (10, 44), (8, 32), (14, 22), (22, 18)], 3.6, 2.6)
    dr.polygon(P([(20, 18), (22, 8), (26, 14), (31, 8), (30, 17), (36, 16), (28, 23), (21, 23)]), fill=255)
    m = mask_down(np.asarray(body, np.float32) / 255.0, ss)
    return {'body': m}


def knight_parts(w, h, flip=False, ss=6, gallop=True):
    """Rycerz w szarzy jak na arrasie bitewnym: kon w galopie, helm z nosalem, tarcza migdalowa, kopia z proporcem."""
    W, H = w * ss, h * ss
    P = lambda pts: _P(pts, 0, 0, W, H, flip)
    L = lambda v: max(1, v * W / 100.0)
    layers = {}

    def new():
        im = Image.new('L', (W, H), 0)
        return im, ImageDraw.Draw(im)
    horse, dr = new()
    dr.polygon(P([(74, 56), (66, 42), (54, 44), (40, 44), (28, 42), (19, 46), (16, 55), (22, 63), (36, 66), (52, 67), (66, 64)]), fill=255)
    dr.polygon(P([(62, 46), (66, 34), (72, 24), (78, 18), (84, 17), (90, 22), (97, 32), (98, 37), (92, 39), (86, 36), (82, 40), (78, 54), (70, 58)]), fill=255)
    dr.polygon(P([(80, 19), (81, 11), (85, 18)]), fill=255)
    if gallop:
        _limb(dr, P, L, [(70, 58), (80, 66), (88, 70), (94, 76)], 7, 3.6)    # przednie wyrzucone do przodu
        _limb(dr, P, L, [(66, 60), (70, 74), (80, 80), (84, 88)], 7, 3.6)
        _limb(dr, P, L, [(24, 58), (14, 68), (6, 72), (2, 78)], 8, 3.6)      # tylne wyrzucone do tylu
        _limb(dr, P, L, [(30, 60), (28, 76), (20, 86), (18, 94)], 8, 3.6)
    else:
        _limb(dr, P, L, [(70, 60), (74, 78), (72, 95)], 7, 3.6)
        _limb(dr, P, L, [(64, 62), (62, 80), (64, 95)], 7, 3.6)
        _limb(dr, P, L, [(24, 60), (20, 78), (24, 95)], 8, 3.6)
        _limb(dr, P, L, [(32, 62), (36, 80), (34, 95)], 8, 3.6)
    _limb(dr, P, L, [(18, 50), (9, 52), (4, 60), (3, 68)], 5, 2.5)            # ogon
    layers['horse'] = horse
    tack, dr = new()                                                         # siodlo i czaprak
    dr.polygon(P([(40, 44), (56, 44), (58, 58), (40, 60)]), fill=255)
    _limb(dr, P, L, [(68, 40), (78, 30), (90, 30)], 1.6, 1.6)               # wodze
    layers['tack'] = tack
    rider, dr = new()
    dr.polygon(P([(42, 46), (40, 30), (43, 20), (55, 20), (58, 30), (57, 46)]), fill=255)     # kolczuga
    _limb(dr, P, L, [(50, 46), (60, 52), (60, 66)], 8, 5)                                    # noga w strzemieniu
    dr.ellipse(_rect(P([(43, 9), (55, 21)])), fill=255)                                      # glowa
    dr.polygon(P([(43, 15), (49, 3), (55, 15)]), fill=255)                                   # helm stozkowy
    layers['rider'] = rider
    helm, dr = new()
    dr.polygon(P([(43, 15), (49, 3), (55, 15)]), fill=255)
    dr.rectangle(_rect(P([(53.6, 13), (55.6, 21)])), fill=255)                               # nosal
    layers['helm'] = helm
    shield, dr = new()
    dr.polygon(P([(52, 23), (62, 22), (66, 30), (62, 44), (56, 52), (52, 40)]), fill=255)    # tarcza migdalowa
    layers['shield'] = shield
    lance, dr = new()
    _limb(dr, P, L, [(30, 40), (102, 10)], 2.4, 1.8)
    dr.polygon(P([(86, 16.5), (96, 12.5), (90, 21), (95, 25), (84, 21)]), fill=255)           # proporzec z dwoma ogonami
    layers['lance'] = lance
    return {k: mask_down(np.asarray(v, np.float32) / 255.0, ss) for k, v in layers.items()}


def tree_parts(w, h, ss=6):
    """Drzewo jak na arrasie: pien z galeziami zakonczonymi lisciasta palmeta."""
    W, H = w * ss, h * ss
    P = lambda pts: _P(pts, 0, 0, W, H, False)
    L = lambda v: max(1, v * W / 100.0)
    tr = Image.new('L', (W, H), 0)
    dr = ImageDraw.Draw(tr)
    _limb(dr, P, L, [(50, 98), (50, 60), (50, 28)], 10, 5)
    _limb(dr, P, L, [(50, 64), (34, 52), (24, 40)], 5, 3)
    _limb(dr, P, L, [(50, 56), (66, 46), (76, 34)], 5, 3)
    cr = Image.new('L', (W, H), 0)
    dc = ImageDraw.Draw(cr)
    for (cx, cy, rx, ry, rot) in ((50, 18, 13, 17, 0), (22, 34, 13, 9, -0.5), (78, 28, 13, 9, 0.5), (34, 22, 10, 7, -0.9),
                                  (66, 16, 10, 7, 0.9), (16, 50, 10, 6, -0.2), (84, 44, 10, 6, 0.2)):
        pts = []
        for t in np.linspace(0, 2 * math.pi, 28):
            x, y = rx * math.cos(t), ry * math.sin(t) * (1 - 0.35 * math.cos(t))
            pts.append((cx + x * math.cos(rot) - y * math.sin(rot), cy + x * math.sin(rot) + y * math.cos(rot)))
        dc.polygon(P(pts), fill=255)
    return {'trunk': mask_down(np.asarray(tr, np.float32) / 255.0, ss), 'crown': mask_down(np.asarray(cr, np.float32) / 255.0, ss)}


def figure_mask(kind, w, h, flip=False, ss=6):
    """Pelna sylwetka (suma czesci) - dla zlotych godel na choragwi i tarczy."""
    parts = lion_parts(w, h, flip, ss) if kind == 'lion' else knight_parts(w, h, flip, ss) if kind == 'knight' else tree_parts(w, h, ss)
    m = np.zeros((h, w), np.float32)
    for v in parts.values():
        m = np.maximum(m, v)
    return m


def outline_of(m, r=1.2):
    im = Image.fromarray((np.clip(m, 0, 1) * 255).astype(np.uint8), 'L')
    big = np.asarray(im.filter(ImageFilter.MaxFilter(3)), np.float32) / 255.0
    return np.clip(big - m, 0, 1)


# ------------------------------------------------------------------ B: arras (fryz z bitwy, welna na lnie)

WOOL = {'linen': '#d6c7a0', 'terra': '#9b5034', 'ochre': '#b88a3e', 'olive': '#6e7140', 'blue': '#56677a',
        'buff': '#cdb487', 'dark': '#33261a', 'border': '#c9b88f'}


def arras(w, h, seed, sx=1.0, border=None, alpha_edges=True, layers=False):
    """Fryz arrasu bitewnego (jak gobeliny bitewne / Bayeux): lniane tlo, welna w wyblaklych barwach, obrys sciegiem
    dzianym, w bordiurach skosne belki z drobnymi zwierzetami, w polu szarza rycerzy, lew i drzewa.
    Kafel bez szwu w poziomie (w = okres). sx - wstepne sciskanie (rozciagany srodek panelu).
    layers=True: zwraca tez maske 'rysunku' (do wersji sepia)."""
    rng = np.random.default_rng(seed)
    bd = border if border is not None else max(9, int(round(h * 0.17)))
    X, Y = grid(w, h)
    img = np.zeros((h, w, 3), np.float32)
    img[:] = rgb(WOOL['linen'])
    nf = fbm_wrap(h, w, 26, rng, 3)
    img = img * (0.94 + 0.10 * nf[..., None])
    draw = np.zeros((h, w), np.float32)      # gdzie jest wyszycie (dla wersji sepia)

    def stamp(mask, col, x0, y0, outline=True, hatch=True):
        nonlocal img, draw
        mh, mw = mask.shape
        ol = outline_of(mask) if outline else None
        for dx in (-w, 0, w):
            xa, xb = max(0, x0 + dx), min(w, x0 + dx + mw)
            ya, yb = max(0, y0), min(h, y0 + mh)
            if xb <= xa or yb <= ya:
                continue
            mm = mask[ya - y0:yb - y0, xa - x0 - dx:xb - x0 - dx]
            sl = (slice(ya, yb), slice(xa, xb))
            cc = np.broadcast_to(rgb(col), mm.shape + (3,)).copy()
            if hatch:   # sciegi wypelnienia (laid work): delikatne ukosne prazki
                xx, yy = X[sl], Y[sl]
                cc = cc * (0.90 + 0.12 * (0.5 + 0.5 * np.cos(2 * np.pi * (xx * 0.7 + yy) / 2.6)))[..., None]
            img[sl] = img[sl] * (1 - mm[..., None]) + cc * mm[..., None]
            draw[sl] = np.maximum(draw[sl], mm * 0.75)
            if ol is not None:
                oo = ol[ya - y0:yb - y0, xa - x0 - dx:xb - x0 - dx] * 0.85
                img[sl] = img[sl] * (1 - oo[..., None]) + rgb(WOOL['dark']) * oo[..., None]
                draw[sl] = np.maximum(draw[sl], oo)

    # ---- pole: szarza (okres w)
    fh = h - 2 * bd - 4
    fy = bd + 2
    seq = [('knight', False, 'ochre', 'blue', 'terra'), ('knight', False, 'blue', 'olive', 'ochre'), ('tree',),
           ('knight', True, 'terra', 'blue', 'ochre'), ('lion', False, 'ochre'), ('tree',), ('knight', True, 'olive', 'terra', 'blue')]
    step = w / len(seq)
    for i, it in enumerate(seq):
        kind = it[0]
        if kind == 'knight':
            fw = int(round(fh * 1.35 / sx))
            parts = knight_parts(fw, fh, it[1])
            x0 = int(round(step * (i + 0.5) - fw / 2))
            stamp(parts['lance'], WOOL['dark'], x0, fy, outline=False, hatch=False)
            stamp(parts['horse'], WOOL[it[2]], x0, fy)
            stamp(parts['tack'], WOOL['terra'] if it[2] != 'terra' else WOOL['olive'], x0, fy)
            stamp(parts['rider'], WOOL['blue'] if it[3] != 'blue' else WOOL['olive'], x0, fy)
            stamp(parts['helm'], WOOL['buff'], x0, fy)
            stamp(parts['shield'], WOOL[it[4]], x0, fy)
        elif kind == 'lion':
            fw = int(round(fh * 1.25 / sx))
            parts = lion_parts(fw, int(fh * 0.92), it[1])
            x0 = int(round(step * (i + 0.5) - fw / 2))
            stamp(parts['body'], WOOL[it[2]], x0, fy + int(fh * 0.08))
        else:
            fw = int(round(fh * 0.62 / sx))
            parts = tree_parts(fw, fh)
            x0 = int(round(step * (i + 0.5) - fw / 2))
            stamp(parts['trunk'], WOOL['terra'], x0, fy)
            stamp(parts['crown'], WOOL['olive'], x0, fy)
    # ---- bordiury: skosne belki parami + drobne motywy miedzy nimi (jak w bordiurach arrasow bitewnych)
    for (y0, y1) in ((0, bd), (h - bd, h)):
        bm = ((Y >= y0) & (Y < y1)).astype(np.float32)
        img = img * (1 - bm[..., None]) + rgb(WOOL['border']) * (0.94 + 0.10 * nf[..., None]) * bm[..., None]
        per = w / max(1, round(w / (bd * 3.4 / sx)))
        u = np.mod(X - (Y - y0) * 0.9 / sx, per)
        bar = (np.abs(u - per * 0.10) < 1.3 / sx) | (np.abs(u - per * 0.10 - 3.2 / sx) < 1.3 / sx)
        barm = bar.astype(np.float32) * bm * ((Y > y0 + 1.5) & (Y < y1 - 1.5))
        img = img * (1 - barm[..., None]) + rgb(WOOL['terra']) * barm[..., None]
        draw = np.maximum(draw, barm * 0.6)
        # motyw: listek-palmeta (zielony) i kropka (ochra) na zmiane
        n = int(round(w / per))
        for k in range(n):
            cx = (k + 0.6) * per
            cy = (y0 + y1) / 2
            if k % 2 == 0:
                d = np.hypot((X - cx) * sx / 2.6, (Y - cy) / max(1.5, bd * 0.24)) - 1
                col = WOOL['olive']
            else:
                d = np.hypot((X - cx) * sx, Y - cy) / max(1.5, bd * 0.22) - 1
                col = WOOL['ochre']
            mm = np.clip(0.5 - d * 2.2, 0, 1) * bm
            # zawin (kafel)
            d2 = np.hypot((X - cx + w) * sx / 2.6, (Y - cy)) - 1e9
            img = img * (1 - mm[..., None]) + rgb(col) * mm[..., None]
            draw = np.maximum(draw, mm * 0.6)
        # podwojna linia oddzielajaca od pola
        yy = y1 if y0 == 0 else y0
        ln = np.clip(1.1 - np.abs(Y - yy), 0, 1)
        img = img * (1 - ln[..., None]) + rgb(WOOL['dark']) * ln[..., None]
        draw = np.maximum(draw, ln)
        yo = y0 + 0.8 if y0 == 0 else y1 - 0.8
        ln = np.clip(1.0 - np.abs(Y - yo), 0, 1) * 0.8
        img = img * (1 - ln[..., None]) + rgb(WOOL['dark']) * ln[..., None]
    # ---- len: splot plocienny + wloski
    weft = 0.5 + 0.5 * np.cos(np.pi * (Y - 0.5))
    stag = np.mod(np.floor(Y / 2) + np.floor(X / 2), 2)
    warp = 0.5 + 0.5 * np.cos(np.pi * (X + stag))
    thread = 0.90 + 0.06 * weft + 0.06 * warp
    hair = fbm_wrap(h, w, 1.5, rng, 2, aspect=4)
    img = img * thread[..., None] * (0.96 + 0.07 * hair[..., None])
    stain = np.clip((fbm_wrap(h, w, 40, rng, 3) - 0.55) * 3, 0, 1)
    img = img * (1 - 0.10 * stain[..., None]) + rgb('#8a6a3a') * 0.10 * stain[..., None]
    img = img * 0.88 + rgb('#a8987a') * 0.12      # wyblakniecie
    alpha = np.ones((h, w), np.float32)
    if alpha_edges:
        ragged = fbm_wrap(h, w, 3, rng, 2)
        alpha = np.clip((np.minimum(Y, h - Y) - 0.3 - ragged * 1.0) / 1.0, 0, 1)
    im = to_img(img, alpha)
    if layers:
        return im, draw
    return im




# ------------------------------------------------------------------ A: choragwie (proporce z jaskolczym ogonem)



# ------------------------------------------------------------------ C: klejnot nad srodkiem (grawerowane zawijasy + tarcza)

def bezier(p0, p1, p2, p3, n=40):
    out = []
    for t in np.linspace(0, 1, n):
        u = 1 - t
        out.append((u ** 3 * p0[0] + 3 * u * u * t * p1[0] + 3 * u * t * t * p2[0] + t ** 3 * p3[0],
                    u ** 3 * p0[1] + 3 * u * u * t * p1[1] + 3 * u * t * t * p2[1] + t ** 3 * p3[1]))
    return out


def spiral(cx, cy, r0, r1, a0, turns, n=60, cw=True):
    out = []
    for t in np.linspace(0, 1, n):
        a = a0 + (1 if cw else -1) * turns * 2 * math.pi * t
        r = r0 * (1 - t) + r1 * t
        out.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return out




# ================================================================== v3: poprawki wedlug listy dyrektora artystycznego
# brzeg: ciemna listwa mosiezna z jednym rzedem nitow (zamiast skreconego sznura), winieta pergaminu cienka,
# rozety w obu gornych narozach kazdego panelu, tabliczki prostokatne (hover = zlota ramka, pressed = wglebienie),
# arras jak tkanina z Bayeux (welna zgaszona na lnie, sciegi, ciagla scena, zamkniete brzegi z fredzlami),
# choragwie dluzsze z jaskolczym ogonem, klejnot: tarcza z lwem wspietym i prostymi labrami z cietego sukna.

BRASS_D = '#3a2a12'
BRASS = '#6e5326'
BRASS_L = '#a3824a'


def aged_edges(c, w, h, rng, depth=15, strength=0.30, sides='lrtb'):
    """Cienka winieta brzegu pergaminu (bez brudnych plam)."""
    X, Y = grid(w, h)
    e = np.full((h, w), 1e4, np.float32)
    if 'l' in sides:
        e = np.minimum(e, X)
    if 'r' in sides:
        e = np.minimum(e, w - X)
    if 't' in sides:
        e = np.minimum(e, Y)
    if 'b' in sides:
        e = np.minimum(e, h - Y)
    n = fbm(h, w, 18, rng, 3)
    ee = e + (n - 0.5) * depth * 0.5
    k = np.clip(1 - ee / depth, 0, 1) ** 2.0
    c.paint('#5b3517', k * strength)
    c.paint('#2e1a0b', np.clip(1 - e / 2.2, 0, 1) * 0.85)


def cord_path(w, h, yc, per, period, wrap, fade_px=(18.0, 3.0)):
    """623x: uklad sznura zawinietego na rogach: faza skretu (u0), odleglosc od osi n (n > 0 = do srodka panelu) i zanik.
    Prosty odcinek u gory: u0 = X/per, n = Y - yc (bajtowo jak sznur bez zawijania). wrap = (r_lewy, r_prawy), 0 = bez
    zawijania na tym rogu: sznur skreca lukiem o promieniu r (srodek luku ~ srodek rozety, luk pod rozeta) w dol i biegnie
    wzdluz boku (os yc od brzegu) do dolu panelu, gdzie plynnie zanika (fade_px: od h-18 do h-3). Na luku i boku (wycinek
    naroza 3-slice, w grze nierozciagany) faza biegnie dalej z prawdziwym okresem wzdluz drogi - skrety ida za krzywa."""
    X, Y = grid(w, h)
    u0 = X / per
    n = Y - yc
    if fade_px is None:                                  # 290: sznur biegnie do samego dolu (krawedz panelu = sznur)
        fade = np.ones((h, w), np.float32)
    else:
        t = np.clip((Y - (h - fade_px[0])) / (fade_px[0] - fade_px[1]), 0, 1)
        fade = (1 - t * t * (3 - 2 * t)).astype(np.float32)
    for sgn, r in ((-1.0, wrap[0]), (1.0, wrap[1])):
        if not r:
            continue
        ax = yc + r if sgn < 0 else w - yc - r          # x srodka luku (= koniec prostego odcinka)
        cy = yc + r                                      # y srodka luku
        dx = (X - ax) * sgn                              # > 0 = w strone brzegu
        dy = cy - Y                                      # > 0 = nad srodkiem luku
        arc = (dx >= 0) & (dy >= 0)
        side = (dx >= 0) & (dy < 0)
        p0 = ax / per
        L = r * np.arctan2(dx, dy)                       # droga po luku (0 u gory, r*pi/2 na boku)
        Lv = r * math.pi / 2 - dy                        # droga po boku
        u0 = np.where(arc, p0 + sgn * L / period, np.where(side, p0 + sgn * Lv / period, u0))
        n = np.where(arc, r - np.hypot(dx, dy), np.where(side, r - dx, n))
    return u0, n, fade


CUT_OUTSIDE_CORD = True   # 290 (Jeff): panel konczy sie na zewnetrznej krawedzi sznura - bez jasnego rantu pergaminu


def cord_layer(c, w, y0, y1, period=7.0, x_stretch=1.0, x0=0.0, x1=None, wrap=None):
    """Zloty skrecony sznur wzdluz gornej krawedzi: waskie skosne skrety w samych tonach zlota (bez ciemnych pasow),
    cienkie obrysy atramentem u gory i u dolu, cien pod sznurem na pergaminie. x_stretch - wstepne sciskanie skretu.
    623x: wrap = (r_lewy, r_prawy) - na rogach z rozeta sznur zawija sie lukiem pod rozeta i schodzi wzdluz boku
    (cord_path), bez ostrego ciecia na brzegu panelu; wrap=None - rysunek jak dotad.
    290: przy wrap i CUT_OUTSIDE_CORD wszystko na zewnatrz sznura (gora, luki rogow, boki) jest przezroczyste - krawedz
    panelu = obrys sznura (antyaliasing 1 px); sznur na bokach bez zaniku do samego dolu. Rozety rysuje sie potem (na wierzchu)."""
    if x1 is None:
        x1 = w
    yc, hh = (y0 + y1) / 2, (y1 - y0) / 2
    per = period / x_stretch
    if wrap:
        u0, n, clip = cord_path(w, c.h, yc, per, period, wrap, fade_px=None if CUT_OUTSIDE_CORD else (18.0, 3.0))
        Y = n + yc                                       # wspolrzedna "w poprzek sznura" (os sznura = yc)
    else:
        X, Y = grid(w, c.h)
        clip = cover(x0 - X) * cover(X - x1)
        u0 = (X - x0) / per
    v = np.clip((Y - yc) / hh, -1, 1)
    inside = cover(np.abs(Y - yc) - hh) * clip
    c.paint(INK_D, band(Y, y1, y1 + 2.2) * clip * 0.28)                                # cien na pergaminie
    u = np.mod(u0 + v * 0.85, 1.0)                                                      # skret: pasma skosne
    strand = 0.5 - 0.5 * np.cos(2 * np.pi * u)                                          # 0 w rowku, 1 na grzbiecie pasma
    roundy = np.sqrt(np.clip(1 - v * v, 0, 1))                                          # walec: ciemniej przy brzegach
    lit = np.clip(0.18 + 0.62 * strand * (0.55 + 0.45 * roundy) - 0.18 * v, 0, 1)
    col = lerp('#7d5a22', '#e6cb86', lit)
    col = col * (0.96 + 0.05 * fbm(c.h, w, 2, np.random.default_rng(5), 2, aspect=8)[..., None])
    c.paint(col, inside)
    c.paint('#f3e2ab', inside * np.clip(strand - 0.82, 0, 1) * 3.0 * np.clip(-v + 0.2, 0, 1) * 0.45)
    c.paint(INK_D, band(Y, y0 - 0.5, y0 + 0.5) * clip * 0.7)
    c.paint(INK_D, band(Y, y1 - 0.6, y1 + 0.4) * clip * 0.7)
    if wrap and CUT_OUTSIDE_CORD:
        c.paint(INK_D, band(Y, y0 - 0.8, y0 + 0.3) * 0.85)                              # wyrazny obrys = krawedz panelu
        keep = np.clip(Y - (y0 - 1.0), 0, 1).astype(np.float32)                         # 1 od obrysu sznura do srodka
        c.P *= keep[..., None]                                                          # alfa premnozona: kolor i alfa razem


def place_rosette(c, ros, cx, cy, boundary=None, middle_right=True, stretch=1.0):
    """Rozeta w narozu; czesc wchodzaca w rozciagany srodek 3-slice jest wstepnie scisnieta (po rozciagnieciu okragla)."""
    x0 = int(round(cx - ros.width / 2))
    y0 = int(round(cy - ros.height / 2))
    if boundary is None or not (x0 < boundary < x0 + ros.width):
        c.paint_img(ros, x0, y0)
        return
    b = boundary - x0
    if middle_right:
        keep, mid = ros.crop((0, 0, b, ros.height)), ros.crop((b, 0, ros.width, ros.height))
        c.paint_img(keep, x0, y0)
        c.paint_img(squash_x(mid, stretch), boundary, y0)
    else:
        mid, keep = ros.crop((0, 0, b, ros.height)), ros.crop((b, 0, ros.width, ros.height))
        m2 = squash_x(mid, stretch)
        c.paint_img(m2, boundary - m2.width, y0)
        c.paint_img(keep, boundary, y0)


# ------------------------------------------------------------------ v4: arras z Bayeux jako tlo paneli (arras_bayeux.py)
# uklad 623k na ekranie 4K (1 j. gry = 2 px): miejsca na liczby, ikony, date i przyciski - tam jasniejsza poswiata
SLOTS_4K = [(20, 34)] + [(94 + 156 * k, 76) for k in range(6)] + [(1030, 90)]     # (x lewego brzegu, szerokosc w j.)
TAP = {
    # klucz: (szerokosc ekranu, szer. PNG, wycinki l/r, wys., sceny, okno fryzu, srodek pasa, sila, poswiata, miejsca)
    'panel_left': (LEFT_W, 1000, 24, 48, 124, ('s47', 's50', 's55', 's57'), (0.0, 1.0), 0.50, 0.60, 0.30,
                   [(x + sw - 50, 30, x + sw + 50, 122) for (x, sw) in SLOTS_4K[1:]] + [(18, 30, 92, 122)]),
    'panel_centre': (CENTRE_W, 1040, 72, 72, 172, ('s55', 's57'), (0.0, 1.0), 0.47, 0.60, 0.28,
                     [(146, 62, 398, 158), (544, 74, 806, 150)]),
    'panel_right': (RIGHT_W, 1080, 48, 24, 200, ('s50', 's55', 's57'), (0.0, 1.0), 0.47, 0.60, 0.30,
                    [(76, 46, 1356, 126), (196, 128, 1336, 200)]),
}
TAP_TOP = 31          # pod ramka (linie atramentu i zlota konczą sie ok. 31 px od gory)


def tapestry(key):
    """Przyciemnienie pergaminu (h, w_png, 3) z arrasu dla panelu key, juz w ukladzie pliku 3-slice."""
    import arras_bayeux as AB
    Ws, w, l, r, h, order, (fa, fb), vc, s_free, s_wash, boxes = TAP[key]
    x0, x1, y0, y1 = 14, Ws - 14, TAP_TOP, h - 3
    rat = AB.window(order, fa, fb, x1 - x0, y1 - y0, vc)
    d = AB.darkening(rat)
    full = np.zeros((h, Ws, 3), np.float32)
    full[y0:y1, x0:x1] = d
    Xg, Yg = grid(Ws, h)
    edge = np.clip(np.minimum(np.minimum(Xg - x0, x1 - Xg), np.minimum(Yg - y0, y1 - Yg)) / 8.0, 0, 1)
    sm = AB.soft_boxes(Ws, h, boxes, s_free, s_wash) * edge
    return AB.to_png_slices(full * sm[..., None], l, r, w)


def cord_wrap(left, right):
    """623x: promienie zawiniecia sznura na lewym/prawym rogu = odleglosc srodka rozety od brzegu minus os sznura (8 px):
    srodek luku ~ srodek rozety, luk schowany pod rozeta (Jeff 19.11: bez ostrego ciecia za medalionem)."""
    return (left - 8, right - 8)


def panel_left_img(seed, tap=False):
    w, h = 1000, 124
    c = panel_base(w, h, seed, STRETCH_LEFT, 'lrtb', cord_stretch=STRETCH_LEFT, tap=tapestry('panel_left') if tap else None,
                   wrap=cord_wrap(19, 22))
    ros = rosette_img(15)
    place_rosette(c, ros, 19, 18, boundary=24, middle_right=True, stretch=STRETCH_LEFT)
    place_rosette(c, rosette_img(17), w - 22, 20)
    return c.image()


def panel_right_img(seed, tap=False):
    w, h = 1080, 200
    c = panel_base(w, h, seed, STRETCH_RIGHT, 'lrtb', cord_stretch=STRETCH_RIGHT, tap=tapestry('panel_right') if tap else None,
                   wrap=cord_wrap(22, 19))
    place_rosette(c, rosette_img(17), 22, 20)
    place_rosette(c, rosette_img(15), w - 19, 18, boundary=w - 24, middle_right=False, stretch=STRETCH_RIGHT)
    return c.image()


def panel_centre_img(seed, tap=False):
    w, h = 1040, 172
    c = panel_base(w, h, seed, STRETCH_CENTRE, 'lrtb', cord_stretch=STRETCH_CENTRE, tap=tapestry('panel_centre') if tap else None,
                   wrap=cord_wrap(26, 26))
    med = squash_x(medallion_img(90), STRETCH_CENTRE)
    c.paint_img(med, int(round(w / 2 - med.width / 2)), int(round(DIAL_Y - med.height / 2)))
    ros = rosette_img(19)
    c.paint_img(ros, 26 - ros.width // 2, 22 - ros.height // 2)
    c.paint_img(ros, w - 26 - ros.width // 2, 22 - ros.height // 2)
    return c.image()


def plaque_overlay(w, h, state, kind, seed=0, pad=2, ch=0):
    """Prostokatna tabliczka na pergaminie (sloty, przyciski czasu), bez zaokraglen.
    normal: cienka linia atramentu + przygaszona zlota nitka; hover: lekkie rozjasnienie + zlota ramka;
    pressed: wglebienie (ciemniejszy pergamin, cien od gory-lewej, jasna krawedz dol-prawo). Bez czerwieni."""
    X, Y = grid(w, h)
    d = sd_box(X, Y, pad, pad, w - pad, h - pad)
    a = cover(d)
    depth = -d
    c = Canvas(w, h)
    if state == 'hover':
        c.paint('#fff3d2', a * 0.20)
        c.paint(INK_D, a * band(depth, 0, 1.4) * 0.9)
        c.paint(lerp(GOLD, GOLD_L, 0.5), a * band(depth, 1.4, 4.0))
        c.paint(INK, a * band(depth, 4.0, 4.8) * 0.5)
    elif state == 'pressed':
        c.paint('#5b3517', a * 0.18)
        c.paint('#000000', a * np.clip(1 - (Y - pad) / 9, 0, 1) * 0.22)
        c.paint('#000000', a * np.clip(1 - (X - pad) / 9, 0, 1) * 0.12)
        c.paint('#f4e6c4', a * band(h - pad - Y, 1.4, 2.6) * 0.55)
        c.paint('#f4e6c4', a * band(w - pad - X, 1.4, 2.6) * 0.35)
        c.paint(INK_D, a * band(depth, 0, 1.6) * 0.95)
        c.paint(lerp(GOLD_D, GOLD, 0.5), a * band(depth, 3.0, 3.9) * 0.45)
    else:
        c.paint(INK, a * 0.03)
        c.paint(INK, a * band(depth, 0, 1.5) * 0.62)
        c.paint(lerp(GOLD, GOLD_L, 0.2), a * band(depth, 3.0, 3.9) * 0.55)
    return c.image()


def nav_slot_img(w, h, state, seed=0):
    inner_w, inner_h = w - 8, 88
    b = plaque_overlay(inner_w, inner_h, state, 'nav', seed)
    out = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    out.alpha_composite(b, ((w - inner_w) // 2, (h - inner_h) // 2))
    return out


# ------------------------------------------------------------------ lew wspiety (ten sam co w ikony.py)

LION_R = [(14, 18), (8, 21), (5, 24), (11, 25), (7, 29), (14, 29), (20, 31), (22, 35),
          (14, 36), (7, 32), (3, 33), (5, 36), (3, 38), (8, 40), (14, 42), (24, 42),
          (27, 46), (18, 50), (9, 50), (6, 53), (8, 55), (6, 58), (12, 58), (20, 56), (30, 55),
          (34, 60), (38, 64),
          (30, 70), (24, 76), (19, 79), (20, 82), (18, 85), (24, 85), (31, 82), (42, 76),
          (47, 76), (49, 86), (44, 91), (39, 94), (41, 97), (53, 97), (58, 92), (58, 80),
          (63, 70), (64, 58), (62, 46), (56, 34), (50, 26), (47, 18), (49, 13), (43, 12), (44, 6), (37, 8),
          (33, 2), (29, 8), (23, 5), (22, 11), (16, 11), (17, 15)]
LION_TUFT = [(78, 33), (79, 20), (84, 26), (88, 15), (90, 27), (96, 23), (90, 35)]


def lion_rampant_mask(w, h, flip=False, ss=8):
    W, H = w * ss, h * ss
    im = Image.new('L', (W, H), 0)
    dr = ImageDraw.Draw(im)
    P = lambda pts: _P(pts, 0, 0, W, H, flip)
    dr.polygon(P(LION_R), fill=255)
    tail = P(bezier((62, 66), (82, 62), (70, 44), (82, 32), 30))
    lw = max(1, int(4.0 * W / 100))
    dr.line(tail, fill=255, width=lw, joint='curve')
    for (x, y) in tail[::3]:
        dr.ellipse((x - lw / 2, y - lw / 2, x + lw / 2, y + lw / 2), fill=255)
    dr.polygon(P(LION_TUFT), fill=255)
    m = mask_down(np.asarray(im, np.float32) / 255.0, ss)
    eye = Image.new('L', (W, H), 0)
    ImageDraw.Draw(eye).ellipse(_rect(P([(15, 18), (19, 21)])), fill=255)
    return m, mask_down(np.asarray(eye, np.float32) / 255.0, ss)


def paste_mask(dst, m, x, y):
    h, w = m.shape
    x0, y0 = max(0, x), max(0, y)
    x1, y1 = min(dst.shape[1], x + w), min(dst.shape[0], y + h)
    if x1 > x0 and y1 > y0:
        dst[y0:y1, x0:x1] = np.maximum(dst[y0:y1, x0:x1], m[y0 - y:y1 - y, x0 - x:x1 - x])


def gold_lion(c, W, H, lx, ly, lw, lh, clip=None, flip=False):
    m, eye = lion_rampant_mask(lw, lh, flip)
    lm = np.zeros((H, W), np.float32)
    em = np.zeros((H, W), np.float32)
    paste_mask(lm, m, lx, ly)
    paste_mask(em, eye, lx, ly)
    if clip is not None:
        lm, em = lm * clip, em * clip
    c.paint(INK_D, np.clip(outline_of(lm) * 1.0, 0, 1) * (clip if clip is not None else 1))
    X, Y = grid(W, H)
    c.paint(lerp(GOLD, GOLD_L, np.clip(0.75 - (X - lx) / (lw * 1.6), 0, 1)), lm)
    c.paint(GOLD_D, lm * (np.mod(X + Y, 3.0) < 0.9) * np.clip((X - lx) / lw - 0.45, 0, 1) * 0.8)
    c.paint(INK_D, em)


# ------------------------------------------------------------------ A: choragwie (dlugi proporzec, jaskolczy ogon)

def pennant_img(seed=0, flip=False):
    ss = 4
    W, H = 320, 210
    rng = np.random.default_rng(seed)
    S = ss
    px0 = 14.0
    top, bot = 22.0, float(H)
    L = 290.0
    notch = 64.0

    def edge(x, which):
        t = x / L
        wave = 1.4 * math.sin(2 * math.pi * x / 120.0 + 0.6)
        if which == 'top':
            return 30.0 + 6.0 * t * t + wave
        return 86.0 - 14.0 * t + wave * 0.8

    xs = np.linspace(0, L, 160)
    top_pts = [(px0 + 3 + x, edge(x, 'top')) for x in xs]
    bot_pts = [(px0 + 3 + x, edge(x, 'bot')) for x in xs[::-1]]
    yt, yb = edge(L, 'top'), edge(L, 'bot')
    ym = (edge(L - notch, 'top') + edge(L - notch, 'bot')) / 2
    poly = top_pts + [(px0 + 3 + L, yt), (px0 + 3 + L - notch, ym), (px0 + 3 + L, yb)] + bot_pts

    def mk(pts):
        im = Image.new('L', (W * S, H * S), 0)
        ImageDraw.Draw(im).polygon([(x * S, y * S) for (x, y) in pts], fill=255)
        return im
    full = mk(poly)
    fm = mask_down(np.asarray(full, np.float32) / 255, S)
    im_ = mask_down(np.asarray(full.filter(ImageFilter.MinFilter(int(2.6 * S) * 2 + 1)), np.float32) / 255, S)
    om = mask_down(np.asarray(full.filter(ImageFilter.MaxFilter(int(1.4 * S) * 2 + 1)), np.float32) / 255, S)
    X, Y = grid(W, H)
    xr = np.clip(X - px0 - 3, 0, L)
    # zalamania materialu: skosne faldy (cien + swiatlo), wiecej ku koncowi
    ph = 2 * math.pi * (xr / 64.0 - (Y - 30) / 220.0)
    fold = 0.82 + 0.16 * np.cos(ph) * (0.5 + 0.5 * xr / L) + 0.05 * np.cos(2.3 * ph + 1.0)
    crease = np.clip(1 - np.abs(np.mod(ph / (2 * math.pi) + 0.5, 1.0) - 0.5) / 0.05, 0, 1) * (xr / L)
    vert = 1.0 - 0.12 * np.clip((Y - 30) / 56, 0, 1)
    cloth = rgb('#5c160f') * (fold * vert)[..., None] * (0.96 + 0.06 * fbm(H, W, 2, rng, 2, aspect=6)[..., None])
    c = Canvas(W, H)
    c.paint(INK_D, om)
    c.paint(lerp(GOLD_D, GOLD, np.clip(fold - 0.6, 0, 1) * 2), fm)
    c.paint(cloth, im_)
    c.paint('#220806', crease * im_ * 0.35)
    gold_lion(c, W, H, int(px0 + 22), int(edge(22, 'top') + 6), 40, 44, clip=im_, flip=False)
    # drzewce: ciemne drewno, okucia i grot zlocone
    pole = sd_box(X, Y, px0 - 2.6, top, px0 + 2.6, bot + 5)
    c.paint(INK_D, cover(pole - 1.0))
    cyl = np.clip((X - px0) / 2.6, -1, 1)
    c.paint(lerp('#2c1a0c', '#6a4826', np.clip(0.55 - 0.45 * cyl - 0.2 * cyl * cyl, 0, 1)), cover(pole))
    for yy in (top + 2.0, 120.0, 172.0):
        k = sd_box(X, Y, px0 - 3.8, yy - 2.0, px0 + 3.8, yy + 2.0)
        c.paint(INK_D, cover(k - 0.8))
        c.paint(lerp(GOLD_D, GOLD, np.clip(0.6 - 0.4 * (X - px0) / 4, 0, 1)), cover(k))
    sp = np.maximum(np.abs(X - px0) - np.where(Y < top - 10, 3.6 * (Y - (top - 22)) / 12, 3.6 * ((top - 4) - Y) / 6),
                    np.maximum(Y - (top - 4), (top - 22) - Y))
    c.paint(INK_D, cover(sp - 0.9))
    c.paint(lerp(GOLD_D, GOLD_L, np.clip(0.6 - 0.25 * (X - px0), 0, 1)), cover(sp))
    img = c.image()
    if flip:
        img = img.transpose(Image.FLIP_LEFT_RIGHT)
    return img


# ------------------------------------------------------------------ C: klejnot nad srodkiem (tarcza + labry)

# labry (prawa polowa; lewa = lustro): od gornego rogu tarczy na zewnatrz i w dol, dolny brzeg ciety w zabki
MANTLE = [(20, 1), (27, -6), (38, -5), (48, 4), (55, 18), (58, 34), (56, 50), (51, 44), (47, 56), (42, 46),
          (36, 58), (32, 46), (26, 52), (24, 22)]


def crest_img(seed=0):
    ss = 4
    W, H = 300, 110
    S = ss
    cx = W / 2
    top, sw, sh_h = 34.0, 50.0, 66.0
    X, Y = grid(W, H)
    c = Canvas(W, H)
    # labry: ciety sukno czerwien z podszyciem zlotym, faldy kreskami
    man = Image.new('L', (W * S, H * S), 0)
    md = ImageDraw.Draw(man)
    for side in (1, -1):
        md.polygon([((cx + side * x) * S, (top + y) * S) for (x, y) in MANTLE], fill=255)
    man = man.filter(ImageFilter.GaussianBlur(1.6 * S)).point(lambda v: 255 if v > 127 else 0)   # zaokraglone zabki
    mm = mask_down(np.asarray(man, np.float32) / 255, S)
    mo = mask_down(np.asarray(man.filter(ImageFilter.MaxFilter(int(1.4 * S) * 2 + 1)), np.float32) / 255, S)
    mi = mask_down(np.asarray(man.filter(ImageFilter.MinFilter(int(2.0 * S) * 2 + 1)), np.float32) / 255, S)
    c.paint(INK_D, mo)
    c.paint(lerp(GOLD_D, GOLD, 0.6), mm)
    c.paint(lerp('#6a1a12', '#3e0d08', np.clip((np.abs(X - cx) - 20) / 80, 0, 1)), mi)
    folds = np.clip(1 - np.abs(np.mod((np.abs(X - cx) * 1.0 + (Y - top) * 0.12) / 7.0, 1.0) - 0.5) / 0.07, 0, 1)   # faldy pionowe
    c.paint('#1e0604', mi * folds * 0.45)
    # tarcza (heater): ciemny obrys, zlota krawedz, pole gules kreskowane, lew wspiety zloty
    pts = [(cx - sw / 2, top), (cx + sw / 2, top)]
    pts += [(cx + sw / 2 * math.cos(t * math.pi / 2) ** 0.6, top + sh_h * 0.40 + sh_h * 0.60 * math.sin(t * math.pi / 2)) for t in np.linspace(0, 1, 24)]
    pts += [(cx - sw / 2 * math.cos(t * math.pi / 2) ** 0.6, top + sh_h * 0.40 + sh_h * 0.60 * math.sin(t * math.pi / 2)) for t in np.linspace(1, 0, 24)]
    sh = Image.new('L', (W * S, H * S), 0)
    ImageDraw.Draw(sh).polygon([(x * S, y * S) for (x, y) in pts], fill=255)
    smask = mask_down(np.asarray(sh, np.float32) / 255, S)
    ol = mask_down(np.asarray(sh.filter(ImageFilter.MaxFilter(int(2.0 * S) * 2 + 1)), np.float32) / 255, S)
    inner = mask_down(np.asarray(sh.filter(ImageFilter.MinFilter(int(2.6 * S) * 2 + 1)), np.float32) / 255, S)
    c.paint(INK_D, ol)
    c.paint(lerp(GOLD, GOLD_D, np.clip((Y - top) / 70, 0, 1)), smask)
    c.paint(lerp('#7e2016', '#4e110b', np.clip((Y - top) / sh_h, 0, 1)), inner)
    c.paint(INK_D, inner * (np.mod(X, 2.6) < 0.9) * 0.30)
    gold_lion(c, W, H, int(cx - 17), int(top + 6), 34, 44, clip=inner)
    return c.image()


# ------------------------------------------------------------------ B: arras jak tkanina z Bayeux

BAYEUX = {'linen': '#d8cbaa', 'ochre': '#a28858', 'olive': '#6c6d4c', 'madder': '#8b5240', 'dark': '#3e3022',
          'border': '#cdbf9c'}


def footman_parts(w, h, flip=False, ss=6):
    W, H = w * ss, h * ss
    P = lambda pts: _P(pts, 0, 0, W, H, flip)
    L = lambda v: max(1, v * W / 100.0)
    out = {}
    for k in ('body', 'helm', 'shield', 'spear'):
        out[k] = Image.new('L', (W, H), 0)
    dr = ImageDraw.Draw(out['body'])
    dr.polygon(P([(36, 30), (60, 30), (66, 64), (32, 64)]), fill=255)
    _limb(dr, P, L, [(42, 62), (38, 80), (34, 97)], 9, 7)
    _limb(dr, P, L, [(56, 62), (60, 80), (64, 97)], 9, 7)
    dr.ellipse(_rect(P([(40, 15), (58, 30)])), fill=255)
    dh = ImageDraw.Draw(out['helm'])
    dh.polygon(P([(38, 23), (49, 4), (60, 23)]), fill=255)
    dh.rectangle(_rect(P([(56, 21), (59, 30)])), fill=255)
    ImageDraw.Draw(out['shield']).polygon(P([(52, 32), (84, 30), (90, 46), (74, 76), (58, 56)]), fill=255)
    _limb(ImageDraw.Draw(out['spear']), P, L, [(18, 82), (96, 2)], 4.5, 3.5)
    ImageDraw.Draw(out['spear']).polygon(P([(93, 0), (100, 2), (95, 9)]), fill=255)
    return {k: mask_down(np.asarray(v, np.float32) / 255.0, ss) for k, v in out.items()}


def archer_parts(w, h, flip=False, ss=6):
    W, H = w * ss, h * ss
    P = lambda pts: _P(pts, 0, 0, W, H, flip)
    L = lambda v: max(1, v * W / 100.0)
    body = Image.new('L', (W, H), 0)
    dr = ImageDraw.Draw(body)
    dr.polygon(P([(34, 30), (54, 30), (58, 62), (30, 62)]), fill=255)
    _limb(dr, P, L, [(38, 60), (28, 80), (18, 97)], 9, 7)
    _limb(dr, P, L, [(50, 60), (58, 80), (64, 97)], 9, 7)
    dr.ellipse(_rect(P([(36, 13), (54, 29)])), fill=255)
    _limb(dr, P, L, [(50, 34), (68, 34), (82, 33)], 7, 6)
    _limb(dr, P, L, [(40, 34), (54, 28), (60, 25)], 7, 6)
    bow = Image.new('L', (W, H), 0)
    db = ImageDraw.Draw(bow)
    arc = [(82 + 12 * math.sin(math.pi * t), 4 + 60 * t) for t in np.linspace(0, 1, 24)]
    _limb(db, P, L, arc, 4, 4)
    _limb(db, P, L, [(82, 4), (60, 25), (82, 64)], 1.6, 1.6)
    _limb(db, P, L, [(58, 25), (100, 30)], 2.0, 2.0)
    return {'body': mask_down(np.asarray(body, np.float32) / 255.0, ss), 'bow': mask_down(np.asarray(bow, np.float32) / 255.0, ss)}


def bayeux(w, h, seed, sx=1.0, layers=False, hems=True):
    """Fryz haftowany jak tkanina z Bayeux: len, welna 3 barw (ochra, oliwka, marzanna) zgaszona, kontur sciegiem
    (nieregularny), ciagla scena bitwy: lucznicy, mur tarcz, szarza konnych z kopiami, starcie, poscig;
    bordiury gora/dol z bestiami miedzy skosnymi belkami. hems: zamkniete konce (obszycie + fredzle)."""
    rng = np.random.default_rng(seed)
    fr = 8 if hems else 0                       # fredzle poza tkanina (po bokach)
    TW = w - 2 * fr
    bd = max(7, int(round(h * 0.15)))
    X, Y = grid(TW, h)
    img = np.zeros((h, TW, 3), np.float32)
    img[:] = rgb(BAYEUX['linen'])
    nf = fbm(h, TW, 26, rng, 3)
    img = img * (0.95 + 0.08 * nf[..., None])
    draw = np.zeros((h, TW), np.float32)
    stitch = 0.55 + 0.45 * (np.mod(X * 0.9 + Y * 0.45 + 2.0 * fbm(h, TW, 4, rng, 2), 2.6) < 1.7)

    def stamp(mask, col, x0, y0, outline=True, laid=True):
        nonlocal img, draw
        mh, mw = mask.shape
        xa, xb = max(0, x0), min(TW, x0 + mw)
        ya, yb = max(0, y0), min(h, y0 + mh)
        if xb <= xa or yb <= ya:
            return
        mm = mask[ya - y0:yb - y0, xa - x0:xb - x0]
        sl = (slice(ya, yb), slice(xa, xb))
        cc = np.broadcast_to(rgb(col), mm.shape + (3,)).copy()
        if laid:   # laid-and-couched: pasma nici + przeszycia
            xx, yy = X[sl], Y[sl]
            cc = cc * (0.88 + 0.13 * (0.5 + 0.5 * np.cos(2 * np.pi * (xx * 0.35 + yy) / 2.2)))[..., None]
            cc = cc * (1 - 0.10 * (np.mod(xx * 0.6 - yy * 0.3, 7.0) < 0.8))[..., None]
        img[sl] = img[sl] * (1 - mm[..., None]) + cc * mm[..., None]
        draw[sl] = np.maximum(draw[sl], mm * 0.7)
        if outline:
            ol = outline_of(mask)[ya - y0:yb - y0, xa - x0:xb - x0] * stitch[sl] * 0.9
            img[sl] = img[sl] * (1 - ol[..., None]) + rgb(BAYEUX['dark']) * ol[..., None]
            draw[sl] = np.maximum(draw[sl], ol)

    fy = bd + 2
    fh = h - 2 * bd - 3
    cols = ('ochre', 'olive', 'madder')
    # scena: (typ, x srodka w 0..1, kierunek w lewo?, przesuniecie y)
    scene = []
    for i, x in enumerate((0.035, 0.065)):
        scene.append(('archer', x, False, 0))
    for i, x in enumerate((0.10, 0.118, 0.136, 0.154)):
        scene.append(('foot', x, False, i % 2))
    for i, x in enumerate((0.21, 0.255, 0.30, 0.345)):
        scene.append(('knight', x, False, -(i % 2)))
    for i, x in enumerate((0.42, 0.465)):
        scene.append(('knight', x, True, -(i % 2)))
    for i, x in enumerate((0.53, 0.548, 0.566)):
        scene.append(('foot', x, True, i % 2))
    for i, x in enumerate((0.64, 0.685, 0.73)):
        scene.append(('knight', x, False, -((i + 1) % 2)))
    for i, x in enumerate((0.80, 0.818)):
        scene.append(('foot', x, True, i % 2))
    for i, x in enumerate((0.86, 0.885)):
        scene.append(('archer', x, True, 0))
    scene.append(('knight', 0.95, True, 0))
    for k, (kind, xc, left, dy) in enumerate(scene):
        c1, c2, c3 = cols[k % 3], cols[(k + 1) % 3], cols[(k + 2) % 3]
        if kind == 'knight':
            fw = int(round(fh * 1.30 / sx))
            p = knight_parts(fw, fh, left)
            x0 = int(round(xc * TW - fw / 2))
            y0 = fy + dy
            stamp(p['lance'], BAYEUX['dark'], x0, y0, outline=False, laid=False)
            stamp(p['horse'], BAYEUX[c1], x0, y0)
            stamp(p['tack'], BAYEUX[c2], x0, y0)
            stamp(p['rider'], BAYEUX[c3], x0, y0)
            stamp(p['helm'], BAYEUX['ochre'] if c3 != 'ochre' else BAYEUX['olive'], x0, y0)
            stamp(p['shield'], BAYEUX[c2], x0, y0)
        elif kind == 'foot':
            fw = int(round(fh * 0.62 / sx))
            p = footman_parts(fw, fh, left)
            x0 = int(round(xc * TW - fw / 2))
            stamp(p['spear'], BAYEUX['dark'], x0, fy + dy, outline=False, laid=False)
            stamp(p['body'], BAYEUX[c1], x0, fy + dy)
            stamp(p['helm'], BAYEUX[c2], x0, fy + dy)
            stamp(p['shield'], BAYEUX[c3], x0, fy + dy)
        else:
            fw = int(round(fh * 0.66 / sx))
            p = archer_parts(fw, fh, left)
            x0 = int(round(xc * TW - fw / 2))
            stamp(p['bow'], BAYEUX['dark'], x0, fy, outline=False, laid=False)
            stamp(p['body'], BAYEUX[c1], x0, fy)
    # linia ziemi (scieg)
    gy = fy + fh - 0.5 + 0.8 * np.sin(X / 37.0) + 0.5 * np.sin(X / 11.0)
    ln = np.clip(1.0 - np.abs(Y - gy), 0, 1) * stitch * 0.8
    img = img * (1 - ln[..., None]) + rgb(BAYEUX['dark']) * ln[..., None]
    draw = np.maximum(draw, ln)
    # bordiury: skosne belki parami, miedzy nimi male bestie (lew kroczacy / ptak) na zmiane
    for (y0, y1) in ((0, bd), (h - bd, h)):
        bm = ((Y >= y0) & (Y < y1)).astype(np.float32)
        img = img * (1 - bm[..., None]) + rgb(BAYEUX['border']) * (0.95 + 0.08 * nf[..., None]) * bm[..., None]
        per = (bd * 3.6) / sx
        u = np.mod(X - (Y - y0) * 0.9 / sx, per)
        bar = (np.abs(u - per * 0.08) < 1.0 / sx) | (np.abs(u - per * 0.08 - 2.6 / sx) < 1.0 / sx)
        barm = bar.astype(np.float32) * bm * ((Y > y0 + 1.2) & (Y < y1 - 1.2)) * 0.85
        img = img * (1 - barm[..., None]) + rgb(BAYEUX['madder']) * barm[..., None]
        draw = np.maximum(draw, barm * 0.6)
        bw_, bh_ = int(round(bd * 1.9 / sx)), bd - 3
        n = int(TW / per)
        for k in range(n):
            bx = int(round((k + 0.58) * per - bw_ / 2))
            if k % 2 == 0:
                m = figure_mask('lion', bw_, bh_, flip=(k // 2) % 2 == 1, ss=6)
            else:
                bi = Image.new('L', (bw_ * 6, bh_ * 6), 0)
                ImageDraw.Draw(bi).polygon([(0, bh_ * 2), (bw_ * 3, bh_ * 4), (bw_ * 6, bh_ * 1), (bw_ * 3, bh_ * 6)], fill=255)
                m = mask_down(np.asarray(bi, np.float32) / 255.0, 6)
            stamp(m, BAYEUX['olive'] if k % 4 < 2 else BAYEUX['ochre'], bx, y0 + 2, outline=True, laid=False)
        yy = y1 if y0 == 0 else y0
        ln = np.clip(1.1 - np.abs(Y - yy), 0, 1) * stitch
        img = img * (1 - ln[..., None]) + rgb(BAYEUX['dark']) * ln[..., None]
        draw = np.maximum(draw, ln)
    # len: splot plocienny, wloski, plamy, wyblakniecie, nasycenie -50%
    weft = 0.5 + 0.5 * np.cos(np.pi * (Y - 0.5))
    stag = np.mod(np.floor(Y / 2) + np.floor(X / 2), 2)
    warp = 0.5 + 0.5 * np.cos(np.pi * (X + stag))
    img = img * (0.91 + 0.05 * weft + 0.05 * warp)[..., None] * (0.96 + 0.06 * fbm(h, TW, 1.5, rng, 2, aspect=4)[..., None])
    stain = np.clip((fbm(h, TW, 40, rng, 3) - 0.55) * 3, 0, 1)
    img = img * (1 - 0.08 * stain[..., None]) + rgb('#8a6a3a') * 0.08 * stain[..., None]
    gray = img.mean(axis=2, keepdims=True)
    img = gray + (img - gray) * 0.72
    alpha = np.ones((h, TW), np.float32)
    if hems:
        # obszycie: ciemniejsza lamowka po calym obwodzie (konce szersze, przeszyte)
        e = np.minimum(np.minimum(X, TW - X), 1e4)
        endb = (e < 5).astype(np.float32)
        img = img * (1 - endb[..., None]) + (rgb('#9a8460') * (0.9 + 0.1 * weft[..., None])) * endb[..., None]
        sl = (np.abs(e - 3.5) < 0.6) * (np.mod(Y, 3.0) < 1.8)
        img = img * (1 - sl[..., None] * 0.8) + rgb(BAYEUX['dark']) * sl[..., None] * 0.8
        edge = np.clip(1.0 - e, 0, 1) + np.clip(1.0 - np.minimum(Y, h - Y), 0, 1)
        img = img * (1 - np.clip(edge, 0, 1)[..., None] * 0.7) + rgb(BAYEUX['dark']) * np.clip(edge, 0, 1)[..., None] * 0.7
        out = np.zeros((h, w, 3), np.float32)
        oa = np.zeros((h, w), np.float32)
        out[:, fr:fr + TW] = img
        oa[:, fr:fr + TW] = alpha
        # fredzle: nitki lnu wychodzace z obu koncow
        for yy in range(2, h - 2, 2):
            for side in (0, 1):
                ln_ = int(rng.integers(4, fr + 1))
                if side == 0:
                    xs_ = slice(fr - ln_, fr)
                else:
                    xs_ = slice(fr + TW, fr + TW + ln_)
                out[yy, xs_] = rgb('#b7a47c') * rng.uniform(0.85, 1.0)
                oa[yy, xs_] = 0.95
        im = to_img(out, oa)
        dfull = np.zeros((h, w), np.float32)
        dfull[:, fr:fr + TW] = draw
        draw = dfull
    else:
        im = to_img(img, alpha)
    if layers:
        return im, draw
    return im


def arras_wash(w, h, seed, sx, inset=(16, 26, 16, 8), opacity=0.07, holes=()):
    """Delikatne tlo w panelu: sam rysunek fryzu (bez lnu) atramentem sepii, maks. 7%; 'holes' (x0,y0,x1,y1)
    w px PNG = miejsca na tekst i przyciski - tam tla nie ma (miekkie brzegi)."""
    l, t, r, b = inset
    ih = h - t - b
    sw = w - l - r
    _, draw = bayeux(sw, ih, seed, sx, layers=True, hems=False)
    X = np.arange(sw, dtype=np.float32)
    fade = np.clip(np.minimum(X, sw - X) / 30, 0, 1)
    al = np.clip(draw, 0, 1) * opacity * fade[None, :]
    if holes:
        Xg, Yg = grid(sw, ih, l, t)
        keep = np.ones((ih, sw), np.float32)
        for (x0, y0, x1, y1) in holes:
            keep = np.minimum(keep, np.clip(sd_box(Xg, Yg, x0, y0, x1, y1) / 10.0, 0, 1))
        al = al * keep
    out = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    out.alpha_composite(to_img(np.broadcast_to(rgb(INK), (ih, sw, 3)), al), (l, t))
    return out


# miejsca na tekst/przyciski w panelach (px PNG, przed rozciagnieciem srodka) - tam bez arrasu
HOLES = {
    'panel_left': (),
    'panel_centre': ((8, 30, 150, 172), (90, 40, 440, 172), (420, 14, 620, 172), (610, 50, 870, 160), (880, 30, 1040, 172)),
    'panel_right': ((40, 36, 1060, 200),),
}

# ozdobniki: gdzie (cel = widget 3-slice z MapBarSkin623, kotwica, punkt obrazka, przesuniecie w j. gry)
TARGETS_4K = {'ArmBar623Left': (0, 2160 - 124, 1244, 124), 'ArmBar623Centre': (1448, 2160 - 172, 944, 172),
              'ArmBar623Right': (2400, 2160 - 196, 1440, 196)}


def orn_xy(spec, im, target=None):
    """Lewy-gorny rog ozdobnika na zrzucie 4K (1 j. gry = 2 px) wedlug anchor/pivot/offset z orn.json."""
    t = target or spec['attach']
    if isinstance(t, list):
        t = t[0]
    x, y, w, h = TARGETS_4K[t]
    ax = {'left': 0, 'center': 0.5, 'right': 1}
    ay = {'top': 0, 'center': 0.5, 'bottom': 1}
    av, ah = spec['anchor'].split('_')
    pv, ph = spec['pivot'].split('_')
    px = x + w * ax[ah] - im.width * ax[ph] + spec['offset'][0] * 2
    py = y + h * ay[av] - im.height * ay[pv] + spec['offset'][1] * 2
    return int(round(px)), int(round(py))


# ------------------------------------------------------------------ zapis

def put_atlas(atlas, rect, im):
    x, y, w, h = rect['x'], rect['y'], rect['w'], rect['h']
    assert im.size == (w, h), (im.size, rect)
    clear = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    atlas.paste(clear, (x, y))
    atlas.paste(im, (x, y))


def main():
    sys.path.insert(0, OLDGEN)
    import rysuj_pasek623 as old   # tylko render_icon dla znakow przyciskow czasu (bez zmian w zrodle)
    st = old.STYLES[0]
    ik = None
    if os.path.exists(os.path.join(HERE, 'ikony.py')):   # rownolegly krok z nowymi ikonami - znaki przyciskow czasu stamtad
        sys.path.insert(0, HERE)
        try:
            import ikony as ik
        except Exception as e:
            print('ikony.py nie wczytane:', e)
            ik = None

    # katalog wspolny z ikony.py (rownolegla praca nad ikonami): NIE kasowac; brakujace pliki ze zrodla,
    # nadpisywane tylko moje klucze; atlas skladany od nowa z plikow katalogu wyjscia (ikony z ikony.py zostaja)
    os.makedirs(OUT, exist_ok=True)
    for f in os.listdir(SRC):
        if not os.path.exists(os.path.join(OUT, f)):
            shutil.copy2(os.path.join(SRC, f), os.path.join(OUT, f))
    os.makedirs(ORN, exist_ok=True)
    os.makedirs(os.path.join(HERE, 'tmp_panele'), exist_ok=True)
    with open(os.path.join(SRC, 'manifest.json'), encoding='utf-8') as f:
        man = json.load(f)
    imgs = man['images']
    made = {}

    def save(key, im):
        e = imgs[key]
        assert im.size == (e['w'], e['h']), (key, im.size, (e['w'], e['h']))
        im.save(os.path.join(OUT, e['file']), optimize=True)
        made[key] = im

    seed = 62320
    save('panel_left', panel_left_img(seed + 1, tap=True))       # v4: arras z Bayeux jako tlo (decyzja Jeffa)
    save('panel_centre', panel_centre_img(seed + 2, tap=True))
    save('panel_right', panel_right_img(seed + 3, tap=True))
    save('dial_ring', dial_img(150, 56, seed + 4))
    save('dial_full', dial_img(150, 0, seed + 4))
    for s in ('normal', 'hover', 'pressed'):
        save('btn_nav_' + s, plaque_overlay(88, 88, s, 'nav', ch=7))
        save('btn_speed_' + s, plaque_overlay(52, 52, s, 'speed', ch=5))
        for sw in (34, 76, 90):
            save('navslot_%d_%s' % (sw, s), nav_slot_img(sw * 2, 104, s))
        save('army_front_' + s, plaque_solid(138, 92, s, seed + 9, ch=8))
    for s in ('normal', 'hover', 'pressed', 'disabled'):
        save('btn_launch_' + s, plaque_solid(128, 56, s, seed + 8, ch=7))
    save('army_bg', army_plate_img(190, 140, seed + 10))
    SPEED = {'pause': 'pause', 'play': 'play', 'fast': 'fast', 'faster': 'faster'}
    for key, name in SPEED.items():
        for s in ('normal', 'hover', 'pressed'):
            bg = plaque_overlay(52, 52, s, 'speed', ch=5)
            if ik is not None:   # nowe ikony z ikony.py (ten sam znak i stany co tam)
                gl = ik.speedbtn_glyph(name, s)
            else:
                col = st['ink'] if s == 'normal' else (st['ink_hover'] if s == 'hover' else st['ink_on'])
                gl = old.render_icon(name, 52, 52, 32, st, col)
            bg.alpha_composite(gl)
            save('speedbtn_%s_%s' % (key, s), bg)
    A = man['atlas']
    atlas = Image.new('RGBA', (A['w'], A['h']), (0, 0, 0, 0))
    for key, e in imgs.items():
        r = e.get('atlas')
        if not r:
            continue
        im = Image.open(os.path.join(OUT, e['file'])).convert('RGBA')
        assert im.size == (r['w'], r['h']), (key, im.size)
        atlas.alpha_composite(im, (r['x'], r['y']))
    atlas.save(os.path.join(OUT, A['file']), optimize=True)
    with open(os.path.join(OUT, 'manifest.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(man, f, indent=1, sort_keys=True)   # bez zmian (kopia zrodla)

    # ---- ozdobniki (v4): bez pasa arrasu i bez klejnotu (decyzja Jeffa 19.11) - arras jest tlem paneli (panel_*.png);
    # choragwie opcjonalne, zawieszone na koncach panelu srodkowego; wersje paneli bez arrasu (sam sznur) w orn/*_plain.png
    for old in ('arras_strip', 'arras_wash', 'crest_centre', 'panel_left_arras', 'panel_centre_arras', 'panel_right_arras'):
        fp = os.path.join(ORN, old + '.png')
        if os.path.exists(fp):
            os.remove(fp)
    orn = {}

    def oput(name, im, spec):
        im.save(os.path.join(ORN, name + '.png'), optimize=True)
        e = {'file': name + '.png', 'w': im.width, 'h': im.height, 'game_w': im.width / 2.0, 'game_h': im.height / 2.0}
        e.update(spec)
        orn[name] = e
        return im

    def short_pennant(flip):
        im = pennant_img(seed + 20, flip).crop((0, 0, 320, 166))          # krotsze drzewce: plat tuz nad panelem
        return im.resize((240, 125), Image.LANCZOS)
    note_p = ('optional (variant B). Pole stands on the top %s corner of the CENTRE panel (over the corner rosette, base sunk into '
              'the gilt cord), the pennant flies inwards above the centre panel. Never over game widgets: clear of the left nav, '
              'of the right number bar and of the parchment log above it (log starts at the right panel, x >= 1200 units at 1080p); '
              'z above the panel, no mouse (DoNotAcceptEvents). Moves with the centre (PositionXOffset shift, clock slide).')
    pl = oput('pennant_left', short_pennant(False),
              {'variant': 'B', 'attach': 'ArmBar623Centre', 'anchor': 'top_left', 'pivot': 'bottom_left', 'offset': [8, 7],
               'z': 'above_panel', 'note': note_p % 'left'})
    pr = oput('pennant_right', short_pennant(True),
              {'variant': 'B', 'attach': 'ArmBar623Centre', 'anchor': 'top_right', 'pivot': 'bottom_right', 'offset': [-8, 7],
               'z': 'above_panel', 'note': note_p % 'right'})
    plain = {}
    for key, fn in (('panel_left', panel_left_img), ('panel_centre', panel_centre_img), ('panel_right', panel_right_img)):
        im = fn(seed + {'panel_left': 1, 'panel_centre': 2, 'panel_right': 3}[key], tap=False)
        plain[key] = im
        oput(key + '_plain', im, {'variant': 'C', 'replaces': key + '.png', 'zero_code': True,
                                  'note': 'same size and 3-slice margins as %s.png: parchment + gilt cord + double ink border + '
                                          'corner rosettes, WITHOUT the tapestry background; copy over %s.png for the plain look' % (key, key)})
    with open(os.path.join(ORN, 'orn.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump({'version': 2, 'style': 1,
                   'default': 'panel_*.png = real Bayeux Tapestry (public domain) woven into the parchment as the panel background, '
                              'gilt cord on top. Variants: A = default panels; B = A + pennants; C = orn/panel_*_plain.png (cord only).',
                   'removed_in_v2': ['arras_strip', 'arras_wash', 'crest_centre', 'panel_*_arras'],
                   'layout': 'MapBarSkin623 623k: centre background CW 472 units (PNG middle slice drawn pre-widened by 1/%.3f), '
                             'left background = LeftPad 10 + nav buttons + 16' % STRETCH_CENTRE,
                   'units': 'offset/game_w/game_h in Gauntlet units at 1080p (PNG = 2x). anchor = point on the target widget, '
                            'pivot = point on the piece placed there, then offset (+x right, +y down).',
                   'targets': 'ArmBar623Left / ArmBar623Centre / ArmBar623Right = the 3-slice background widgets made by MapBarSkin623.ApplyTree',
                   'pieces': orn}, f, indent=1, sort_keys=True)

    sheet(made, plain, {'pennant_left': pl, 'pennant_right': pr})
    print('ok', len(made), 'obrazkow,', len(orn), 'ozdobnikow')


# ------------------------------------------------------------------ podglad na zrzucie z gry

def sheet(made, plain, orn):
    """Arkusz elementow (PNG = 2x gra) na ciemnym tle - panele z arrasem i bez, przyciski, choragwie."""
    from PIL import ImageFont, ImageDraw
    try:
        fsm = ImageFont.truetype('C:/Windows/Fonts/consola.ttf', 14)
    except Exception:
        fsm = ImageFont.load_default()
    items = [('panel_left', made['panel_left']), ('orn/panel_left_plain', plain['panel_left']),
             ('panel_centre', made['panel_centre']), ('orn/panel_centre_plain', plain['panel_centre']),
             ('panel_right', made['panel_right']), ('orn/panel_right_plain', plain['panel_right']),
             ('dial_ring', made['dial_ring']), ('dial_full', made['dial_full']), ('army_bg', made['army_bg'])]
    for s in ('normal', 'hover', 'pressed'):
        items.append(('navslot_76_' + s, made['navslot_76_' + s]))
    for s in ('normal', 'hover', 'pressed', 'disabled'):
        items.append(('btn_launch_' + s, made['btn_launch_' + s]))
    for s in ('normal', 'hover', 'pressed'):
        items.append(('speedbtn_play_' + s, made['speedbtn_play_' + s]))
    items += [('orn/' + k, v) for k, v in orn.items()]
    Wd, x, y, rowh, pos = 2200, 0, 0, 0, []
    for name, im in items:
        cw = max(im.width, 8 * (len(name) + 8))
        if x + cw + 20 > Wd:
            x, y, rowh = 0, y + rowh + 34, 0
        pos.append((name, im, x + 10, y + 22))
        x += cw + 20
        rowh = max(rowh, im.height)
    out = Image.new('RGB', (Wd, y + rowh + 50), (30, 26, 22))
    dr = ImageDraw.Draw(out)
    for name, im, px, py in pos:
        out.paste(Image.new('RGB', im.size, (60, 66, 72)), (px, py))
        out.paste(im, (px, py), im)
        dr.text((px, py - 18), name + ' %dx%d' % im.size, fill=(200, 190, 160), font=fsm)
    out.save(os.path.join(HERE, 'panele-podglad.png'), optimize=True)


def three_slice(im, l, r, W, H):
    h = im.height
    out = Image.new('RGBA', (W, h))
    out.paste(im.crop((0, 0, l, h)), (0, 0))
    out.paste(im.crop((im.width - r, 0, im.width, h)), (W - r, 0))
    mid = im.crop((l, 0, im.width - r, h)).resize((W - l - r, h), Image.BICUBIC)
    out.paste(mid, (l, 0))
    if H != h:
        out = out.resize((W, H), Image.BICUBIC)
    return out


def nine(im, m, W, H):
    """9-slice (marginesy m = l,t,r,b w px PNG; ekran 4K = 1:1)."""
    l, t, r, b = m
    out = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    w, h = im.size
    xs = [(0, l, 0, l), (l, w - r, l, W - r), (w - r, w, W - r, W)]
    ys = [(0, t, 0, t), (t, h - b, t, H - b), (h - b, h, H - b, H)]
    for (sx0, sx1, dx0, dx1) in xs:
        for (sy0, sy1, dy0, dy1) in ys:
            if sx1 > sx0 and sy1 > sy0 and dx1 > dx0 and dy1 > dy0:
                out.paste(im.crop((sx0, sy0, sx1, sy1)).resize((dx1 - dx0, dy1 - dy0), Image.BICUBIC), (dx0, dy0))
    return out


def layout_new():
    """v4: uklad 623k (MapBarSkin623 41ad8aa3) na ekranie 4K: srodek 472 j. (-236..+236 od tarczy), Army/Fleet -226..-162,
    Ledger/Camp +162..+226, lewa nawigacja od x = 10 j.; prawy panel jak na zrzucie (szerokosc z liczb)."""
    L = dict(x=0, w=LEFT_W, h=124)
    C = dict(x=1920 - CENTRE_W // 2, w=CENTRE_W, h=172)
    R = dict(x=2400, w=RIGHT_W, h=196)
    slots = [(x, sw) for (x, sw) in SLOTS_4K]
    launch = [(1920 - 452, 2039), (1920 - 452, 2099), (1920 + 324, 2039), (1920 + 324, 2099)]
    return L, C, R, slots, launch


def layout(src, which):
    """Uklad STAREGO zrzutu 4K stylu 1 (zmierzone; do odtworzenia starego tla przy wycinaniu napisow): panele, sloty, przyciski."""
    L = dict(x=0, w=1224, h=124)
    C = dict(x=1336, w=1176, h=172)
    R = dict(x=2400, w=1440, h=196)
    slots = [(0, 34)] + [(74 + 156 * k, 76) for k in range(6)] + [(1010, 90)]
    launch = [(1355, 2039), (1355, 2099), (2355, 2039), (2355, 2099)]
    return L, C, R, slots, launch


def compose(shot, P, slot_imgs, launch_img, ring, extra=None):
    """Panele i przyciski na zrzucie; zwraca obraz RGBA 3840x2160."""
    H = shot.height
    L, C, R, slots, launch = layout(None, None)
    base = shot.copy()
    m = {'panel_left': (24, 48), 'panel_centre': (72, 72), 'panel_right': (48, 24)}
    if extra and 'below' in extra:
        for (im, x, y) in extra['below']:
            base.alpha_composite(im, (x, y))
    base.alpha_composite(three_slice(P['panel_centre'], 72, 72, C['w'], C['h']), (C['x'], H - C['h']))
    for (x, y) in launch:
        base.alpha_composite(nine(launch_img, (26, 20, 26, 20), 128, 54), (x, y))
    if ring is not None:
        rr = ring.resize((130, 130), Image.LANCZOS)
        base.alpha_composite(rr, (1913 - 65, int(2097.5 - 65)))
    base.alpha_composite(three_slice(P['panel_left'], 24, 48, L['w'], L['h']), (L['x'], H - L['h']))
    for (x, sw) in slots:
        base.alpha_composite(slot_imgs[sw], (x, H - L['h'] + 26))
    base.alpha_composite(three_slice(P['panel_right'], 48, 24, R['w'], 200), (R['x'], H - R['h']) if False else (R['x'], H - 200))
    return base


if __name__ == '__main__':
    main()
