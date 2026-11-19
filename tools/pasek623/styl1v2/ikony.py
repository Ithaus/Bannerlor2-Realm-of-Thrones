# -*- coding: utf-8 -*-
"""
623 v2 - ikony stylu 1 (Pergamin heraldyczny) na nowo: powazne, rytowane ikony heraldyczne zamiast cienkich konturow.

Jezyk rysunku (jak drzeworyt / pieczec):
  - pelna sylwetka w atramencie zelazowo-galasowym #3B2614,
  - strona oswietlona (z lewej-gory) rytowana kreskowaniem (linie atramentu z przerwami - przeswituje pergamin),
  - biale ciecia (wyciete linie) dla szczegolow: szczeliny przylbicy, klepki poszycia, wiersze dokumentu,
  - cienki jasniejszy brzeg z lewej-gory + delikatne wcisniecie (cien w prawo-dol),
  - zloto (#E4C178 -> #B8892E) tylko tam, gdzie heraldyka daje zloto: korona, moneta, ozdoba dziobu, jelce, ostroga,
  - pieczec woskowa na dokumencie w kolorze wosku (#8A2A1E).
Rysowane 4x (ICON_SS) i zmniejszane LANCZOS (kanaly premnozone).

Kontrakt: te same nazwy plikow, rozmiary i manifest.json co rysuj_pasek623.py (styl 1_parchment); atlas.png
sklejany od nowa z plikow w katalogu wyjscia wedlug prostokatow z manifestu (pozycje bez zmian -> C# bez zmian).
Pliki spoza ikon (panele, przyciski, tarcza) kopiowane ze zrodla tylko gdy ich brak w wyjsciu (nie nadpisujemy
pracy rownoleglej nad panelami).

Uzycie:  python -I ikony.py [katalog_zrodla_1_parchment] [katalog_wyjscia]
"""
import json
import math
import os
import re
import shutil
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

SS = 4

INK = '#3b2614'
INK_HOVER = '#5c3c20'      # hover: rozjasniony braz + zlota krawedz (czerwien tylko alarm/wcisniecie)
HALO = '#c9a24e'
PAPER = '#efe3c4'
INK_ON = '#f3e7c6'
WARN = '#8a2a1e'
WAX = '#7a281b'
GOLD_HI = '#d8b672'      # zloto przygaszone (mniej zolci)
GOLD_LO = '#9c7630'
RIM = '#e9d6a6'

HERE = os.path.dirname(os.path.abspath(__file__))
SRC_DEF = r'C:/Users/GAME/AppData/Local/Temp/claude/bfd708ab6e1d6456/264cfac3-8338-4c40-91b8-6c1304da3584/scratchpad/n623t/Armoury/Images/Pasek623/1_parchment'


def hx(s):
    s = s.lstrip('#')
    if len(s) == 6:
        s += 'ff'
    return np.array([int(s[i:i + 2], 16) / 255.0 for i in (0, 2, 4, 6)], np.float32)


# ------------------------------------------------------------------ sciezki SVG (M L H V C S Q A Z)

TOK = re.compile(r'[MmLlHhVvCcSsQqAaZz]|[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?')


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
        return math.atan2(ux * vy - uy * vx, ux * vx + uy * vy)
    t1 = ang(1, 0, (x1p - cxp) / rx, (y1p - cyp) / ry)
    dt = ang((x1p - cxp) / rx, (y1p - cyp) / ry, (-x1p - cxp) / rx, (-y1p - cyp) / ry)
    if not fs and dt > 0:
        dt -= 2 * math.pi
    elif fs and dt < 0:
        dt += 2 * math.pi
    n = max(8, int(abs(dt) / (math.pi / 36)))
    pts = []
    for i in range(1, n + 1):
        t = t1 + dt * i / n
        x, y = rx * math.cos(t), ry * math.sin(t)
        pts.append((cp * x - sp * y + cx, sp * x + cp * y + cy))
    return pts


def parse_path(d):
    toks = TOK.findall(d)
    i = 0
    subs, cur = [], []
    x = y = sx = sy = 0.0
    lc = None
    cmd = None

    def num():
        nonlocal i
        v = float(toks[i])
        i += 1
        return v

    def flush():
        nonlocal cur
        if len(cur) > 2:
            subs.append(cur)
        cur = []

    def bez(p0, p1, p2, p3):
        out = []
        for k in range(1, 25):
            t = k / 24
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
                flush()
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
        elif c == 'V':
            y = num() + (y if rel else 0)
            cur.append((x, y))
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
        elif c == 'Q':
            q = (num() + ox, num() + oy)
            p3 = (num() + ox, num() + oy)
            p1 = (x + 2 / 3 * (q[0] - x), y + 2 / 3 * (q[1] - y))
            p2 = (p3[0] + 2 / 3 * (q[0] - p3[0]), p3[1] + 2 / 3 * (q[1] - p3[1]))
            cur += bez((x, y), p1, p2, p3)
            x, y = p3
            lc = None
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


def path_polyline(d):
    """Sciezka otwarta jako lista punktow (pierwsza podsciezka; do kresek)."""
    toks = parse_path(d + ' M0 0')   # wymusza zapis ostatniej
    return toks[0] if toks else []


# ------------------------------------------------------------------ plotno ikony

class G:
    """Rysowanie w ukladzie 100x100 jednostek (znak), wysrodkowanym w obrazku w x h; wszystko w SS-krotnym rozmiarze."""

    def __init__(self, w, h, glyph, ink=INK, gilt_ink=False, scale=1.0, dx=0.0, dy=0.0):
        self.w, self.h, self.glyph = w, h, glyph
        self.W, self.H = w * SS, h * SS
        self.B = glyph * SS * scale
        self.k = self.B / 100.0
        self.ox = (self.W - self.B) / 2 + dx * self.k
        self.oy = (self.H - self.B) / 2 + dy * self.k
        self.P = np.zeros((self.H, self.W, 4), np.float32)
        self.S = np.zeros((self.H, self.W), np.float32)    # sylwetka (do brzegu)
        self.ink_c = hx(ink)
        self.gilt_ink = gilt_ink
        yy = (np.arange(self.H, dtype=np.float32)[:, None] - self.oy) / self.B
        t = np.clip(yy, 0, 1)
        g = hx(GOLD_HI)[:3] * (1 - t[..., None]) + hx(GOLD_LO)[:3] * t[..., None]
        self.gold_rgb = np.broadcast_to(g, (self.H, self.W, 3)).astype(np.float32)
        self.opx = SS                       # 1 piksel wyjscia w pikselach roboczych
        self.u_per_px = 100.0 / (glyph * scale)   # jednostek na piksel wyjscia

    # -- uklad
    def tp(self, p):
        return (self.ox + p[0] * self.k, self.oy + p[1] * self.k)

    def _img(self):
        return Image.new('L', (self.W, self.H), 0)

    def _arr(self, im):
        return np.asarray(im, np.float32) / 255.0

    # -- maski
    def poly(self, pts):
        im = self._img()
        ImageDraw.Draw(im).polygon([self.tp(p) for p in pts], fill=255)
        return self._arr(im)

    def path(self, d):
        im = self._img()
        dr = ImageDraw.Draw(im)
        # parzysto-nieparzyste: kolejne podsciezki XOR
        acc = np.zeros((self.H, self.W), bool)
        for sp in parse_path(d):
            one = self._img()
            ImageDraw.Draw(one).polygon([self.tp(p) for p in sp], fill=255)
            acc ^= np.asarray(one) > 127
        return acc.astype(np.float32)

    def rect(self, x0, y0, x1, y1):
        return self.poly([(x0, y0), (x1, y0), (x1, y1), (x0, y1)])

    def ell(self, cx, cy, rx, ry=None, rot=0.0):
        ry = rx if ry is None else ry
        c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
        pts = []
        for i in range(96):
            a = 2 * math.pi * i / 96
            x, y = rx * math.cos(a), ry * math.sin(a)
            pts.append((cx + x * c - y * s, cy + x * s + y * c))
        return self.poly(pts)

    def ring(self, cx, cy, r0, r1, ry_scale=1.0):
        return np.clip(self.ell(cx, cy, r1, r1 * ry_scale) - self.ell(cx, cy, r0, r0 * ry_scale), 0, 1)

    def line(self, pts, wu, minpx=1.0):
        """Kreska z okraglymi koncami; grubosc w jednostkach, nie ciensza niz minpx pikseli wyjscia."""
        lw = max(wu * self.k, minpx * self.opx)
        im = self._img()
        dr = ImageDraw.Draw(im)
        q = [self.tp(p) for p in pts]
        dr.line(q, fill=255, width=max(1, int(round(lw))))
        r = lw / 2
        for (x, y) in q:
            dr.ellipse((x - r, y - r, x + r, y + r), fill=255)
        return self._arr(im)

    def sline(self, d, wu, minpx=1.0):
        out = np.zeros((self.H, self.W), np.float32)
        for sp in parse_path(d + ' M0 0'):
            out = np.maximum(out, self.line(sp, wu, minpx))
        return out

    def leaf(self, x0, y0, x1, y1, wfrac=0.32):
        """Lisc / klos: soczewka od (x0,y0) do (x1,y1)."""
        L = math.hypot(x1 - x0, y1 - y0)
        ang = math.degrees(math.atan2(y1 - y0, x1 - x0))
        return self.ell((x0 + x1) / 2, (y0 + y1) / 2, L / 2, L * wfrac / 2, ang)

    @staticmethod
    def U(*ms):
        out = ms[0]
        for m in ms[1:]:
            out = np.maximum(out, m)
        return out

    @staticmethod
    def I(a, b):
        return np.minimum(a, b)

    @staticmethod
    def D(a, b):
        return np.clip(a - b, 0, 1)

    def dil(self, m, px):
        r = max(1, int(round(px * self.opx)))
        im = Image.fromarray((m * 255).astype(np.uint8), 'L')
        # okragla dylatacja: rozmycie + prog
        im = im.filter(ImageFilter.GaussianBlur(r * 0.55)).point(lambda v: 255 if v > 18 else int(v * 255 / 18))
        im = im.filter(ImageFilter.MaxFilter(3))
        return self._arr(im)

    def ero(self, m, px):
        return 1 - self.dil(1 - m, px)

    def lines_mask(self, angle, sp_px=2.8, lw_px=1.05, phase=0.0):
        a = math.radians(angle)
        Y, X = np.mgrid[0:self.H, 0:self.W].astype(np.float32)
        u = -X * math.sin(a) + Y * math.cos(a)
        sp = sp_px * self.opx
        f = np.mod(u / sp + phase, 1.0) * sp
        return (np.abs(f - sp / 2) < lw_px * self.opx / 2).astype(np.float32)

    # -- farby
    def _paint(self, rgb, a):
        a = np.clip(a, 0, 1)
        self.P[..., :3] = rgb * a[..., None] + self.P[..., :3] * (1 - a[..., None])
        self.P[..., 3] = a + self.P[..., 3] * (1 - a)

    def ink(self, m, alpha=1.0):
        if self.gilt_ink:
            self._paint(self.gold_rgb, m * alpha)
        else:
            self._paint(self.ink_c[:3], m * self.ink_c[3] * alpha)
        self.S = np.maximum(self.S, m)

    def inkcol(self, m, col):
        self._paint(hx(col)[:3], m)
        self.S = np.maximum(self.S, m)

    def cut(self, m):
        k = (1 - np.clip(m, 0, 1))[..., None]
        self.P *= k

    allow_gold = False    # zloto tylko dla monet i korony (ustawia render)

    def gold(self, m, outline=1.0, alt='hatch'):
        if not (self.allow_gold or self.gilt_ink):
            # jednolity jezyk: metal = obrys atramentu + kreskowanie (alt='cut': gladki pergamin w obrysie)
            self.ink(self.dil(m, outline or 0.9))
            if alt == 'cut':
                self.cut(m)
            else:
                self.hatch(m, 45, 2.2)
            return
        if outline:
            o = self.dil(m, outline)
            self._paint(self.ink_c[:3] if not self.gilt_ink else hx(INK)[:3], o)
            self.S = np.maximum(self.S, o)
        self._paint(self.gold_rgb, m)
        self.S = np.maximum(self.S, m)

    def wax(self, m):
        self._paint(hx(WAX)[:3], m)
        self.S = np.maximum(self.S, m)

    def hatch(self, m, angle=45, sp_px=2.6, lw_px=1.05, phase=0.0):
        """Rytowane kreskowanie: obszar wyciety, w nim linie atramentu."""
        self.cut(m)
        self.ink(m * self.lines_mask(angle, sp_px, lw_px, phase))

    def shade(self, m, angle=45, sp_px=2.6, lw_px=1.0, alpha=0.85):
        """Kreski atramentu bez wycinania (cien na zlocie)."""
        self._paint(hx(INK)[:3] if self.gilt_ink else self.ink_c[:3], m * self.lines_mask(angle, sp_px, lw_px) * alpha)

    def knock(self, m, px=1.2):
        """Wycina obwodke wokol ksztaltu, zeby lezal 'nad' tym, co pod nim."""
        self.cut(self.dil(m, px))

    def cutline(self, pts, px=1.0):
        self.cut(self.line(pts, 0, px))

    # -- wynik
    def finish(self, rim=True, press=True, outline_gilt=False, halo=False):
        A = self.P[..., 3].copy()
        if rim:
            r = int(round(0.9 * self.opx))
            S = self.S
            sh = np.zeros_like(S)
            sh[r:, r:] = S[:-r, :-r]
            edge = np.clip(S - sh, 0, 1) * (A > 0.5)
            col = hx(RIM)[:3]
            k = (edge * 0.42)[..., None]
            self.P[..., :3] = self.P[..., :3] * (1 - k) + col * self.P[..., 3:4] * k
        under = np.zeros_like(self.P)
        if outline_gilt:
            o = np.clip(self.dil(A, 1.1) - 0, 0, 1)
            under[..., :3] = hx(INK)[:3] * o[..., None]
            under[..., 3] = o
        elif halo:     # hover: cienka zlota krawedz wokol znaku
            o = np.clip(self.dil(A, 0.9), 0, 1) * 0.9
            under[..., :3] = hx(HALO)[:3] * o[..., None]
            under[..., 3] = o
        if press:
            r = int(round(1.0 * self.opx))
            src = under[..., 3] if (outline_gilt or halo) else A
            sh = np.zeros_like(A)
            sh[r:, r:] = np.maximum(src, A)[:-r, :-r]
            a2 = sh * 0.20
            under[..., :3] = under[..., :3] + 0 * a2[..., None]
            under[..., 3] = under[..., 3] + a2 * (1 - under[..., 3])
        a = self.P[..., 3:4]
        out = self.P + under * (1 - a)
        return downscale(out, self.w, self.h)


def downscale(P, w, h):
    ch = []
    for i in range(4):
        im = Image.fromarray(np.ascontiguousarray(P[..., i]), 'F').resize((w, h), Image.LANCZOS)
        ch.append(np.asarray(im, np.float32))
    P2 = np.stack(ch, axis=2)
    a = np.clip(P2[..., 3:4], 0, 1)
    rgb = np.where(a > 1e-4, np.clip(P2[..., :3], 0, None) / np.maximum(a, 1e-4), 0)
    out = np.concatenate([np.clip(rgb, 0, 1), a], axis=2)
    return Image.fromarray((out * 255 + 0.5).astype(np.uint8), 'RGBA')


# ================================================================== IKONY (uklad 100x100, swiatlo z lewej-gory)

def i_helm(g):
    """Helm garnczkowy: szczeliny wzroku, wzmocnienie krzyzowe, otwory oddechowe, zawoj (zloty) i grzebien."""
    body = g.path('M25 34 C25 20 75 20 75 34 L77 84 C62 92 38 92 23 84 Z')
    g.ink(body)
    g.hatch(g.I(body, g.path('M27 30 C29 26 34 24 38 23 L38 88 L27 86 Z')), 90, 2.4)
    g.cut(g.rect(28.5, 47, 45.5, 52))
    g.cut(g.rect(54.5, 47, 71.5, 52))
    g.cutline([(26, 40), (74, 40)], 0.9)
    g.cutline([(46.5, 40), (46.5, 86)], 0.8)
    g.cutline([(53.5, 40), (53.5, 86)], 0.8)
    for (x, y) in [(60, 60), (66, 60), (72, 60), (60, 66), (66, 66), (72, 66), (63, 72), (69, 72), (66, 78)]:
        g.cut(g.ell(x, y, 1.45))
    for (x, y) in [(31, 60), (37, 60), (34, 66)]:
        g.cut(g.ell(x, y, 1.3))
    fan = g.path('M33 22 C30 9 41 3 50 3 C59 3 70 9 67 22 Z')
    g.ink(fan)
    for a in range(-60, 61, 20):
        r = math.radians(a - 90)
        g.cutline([(50 + 6 * math.cos(r), 22 + 6 * math.sin(r)), (50 + 17 * math.cos(r), 22 + 17 * math.sin(r))], 0.9)
    torse = g.path('M30 20 C40 16 60 16 70 20 L70 26 C60 22 40 22 30 26 Z')
    g.knock(torse, 0.9)
    g.gold(torse, 0)
    for x in (36, 44, 52, 60, 68):
        g.cut(g.I(torse, g.line([(x - 3, 25), (x + 1, 17)], 1.2, 0.8)))




def _cog(g, y0=0.0, sail=True, sea=False):
    """Koga: wysokie burty, kasztel dziobowy i rufowy z blankami, maszt, rejowy zagiel z krzyzem, zloty proporzec."""
    Y = lambda v: v + y0
    hull = g.path('M8 %f L92 %f L84 %f C64 %f 36 %f 16 %f Z' % (Y(60), Y(60), Y(82), Y(88), Y(88), Y(82)))
    fc = g.path('M10 %f L30 %f L30 %f L10 %f Z' % (Y(48), Y(48), Y(61), Y(61)))
    ac = g.path('M68 %f L90 %f L90 %f L68 %f Z' % (Y(46), Y(46), Y(61), Y(61)))
    g.ink(g.U(hull, fc, ac))
    for (a, b) in ((10, 30), (68, 90)):
        n = 4 if b - a > 20 else 3
        wd = (b - a) / (2 * n - 1)
        for i in range(1, 2 * n - 1, 2):
            g.cut(g.rect(a + i * wd, Y(43), a + (i + 1) * wd, Y(49) + (fc.mean() * 0)))
    g.cut(g.rect(12, Y(52.5), 28, Y(54)))
    g.cut(g.rect(70, Y(51), 88, Y(52.5)))
    for yy in (66, 72, 78):
        g.cutline([(12 + (yy - 60) * 0.25, Y(yy)), (88 - (yy - 60) * 0.25, Y(yy))], 0.9)
    g.hatch(g.I(hull, g.rect(0, Y(62), 100, Y(65))), 0, 2.2)
    if sail:
        mast = g.rect(48, Y(6), 52, Y(60))
        g.ink(mast)
        s = g.path('M28 %f C40 %f 60 %f 72 %f C75 %f 75 %f 72 %f C60 %f 40 %f 28 %f C25 %f 25 %f 28 %f Z' % (
            Y(14), Y(11), Y(11), Y(14), Y(26), Y(38), Y(48), Y(45), Y(45), Y(48), Y(38), Y(26), Y(14)))
        g.knock(s, 0.9)
        g.ink(s)
        g.hatch(g.I(s, g.path('M26 10 L46 10 L46 50 L26 50 Z')), 90, 2.4)
        g.ink(g.I(s, g.U(g.rect(46.5, Y(12), 53.5, Y(48)), g.rect(27, Y(26), 73, Y(32)))))
        g.cutline([(26, Y(13)), (74, Y(13))], 0.8)
        g.ink(g.rect(24, Y(10.5), 76, Y(13.5)))
        pen = g.path('M52 %f L70 %f L62 %f L70 %f L52 %f Z' % (Y(2), Y(4), Y(6), Y(9), Y(9)))
        g.gold(pen, 0.9)
    prow = g.ell(8, Y(46), 3.4)
    g.gold(prow, 0.9)
    g.ink(g.line([(8, Y(49)), (10, Y(60))], 2.2))


def i_ship(g):
    _cog(g, 4)


def i_ship_sea(g):
    _cog(g, -2)
    for k, yy in enumerate((90, 97)):
        d = 'M2 %f' % yy
        for i in range(6):
            x = 2 + i * 16
            d += ' C%f %f %f %f %f %f' % (x + 5, yy - 4, x + 11, yy - 4, x + 16, yy)
        g.ink(g.sline(d, 2.4))




def _soldier(g, cx, cy, s, front=False):
    """Pieszy z wloczniamy i tarcza: helm stozkowy z nosalem, tarcza migdalowa z umbem."""
    T = lambda pts: [(cx + x * s, cy + y * s) for (x, y) in pts]
    spear = g.line(T([(9, -40), (9, 40)]), 2.4 * s)
    head = g.poly(T([(9, -52), (12.5, -42), (9, -37), (5.5, -42)]))
    helm = g.poly(T([(0, -27), (8, -16), (8, -13), (-8, -13), (-8, -16)]))
    face = g.ell(cx, cy - 10 * s, 6.2 * s, 6.5 * s)
    body = g.poly(T([(-12, 34), (-13, 2), (0, -4), (13, 2), (12, 34)]))
    shield = g.path('M%f %f C%f %f %f %f %f %f C%f %f %f %f %f %f C%f %f %f %f %f %f Z' % tuple(v for p in T(
        [(-14, 1), (-8, -2), (2, -2), (7, 1), (8, 16), (3, 30), (-3, 40), (-10, 30), (-15, 18), (-14, 1)]) for v in p))
    whole = g.U(spear, head, helm, face, body, shield)
    if front:
        g.knock(whole, 1.3)
    g.ink(g.U(spear, head, helm, face, body))
    g.cut(g.rect(cx - 5.5 * s, cy - 11.5 * s, cx - 1 * s, cy - 9.5 * s))
    g.cut(g.rect(cx + 1 * s, cy - 11.5 * s, cx + 5.5 * s, cy - 9.5 * s))
    g.knock(shield, 0.9)
    g.ink(shield)
    g.hatch(g.I(shield, g.rect(cx - 16 * s, cy - 3 * s, cx - 6.5 * s, cy + 42 * s)), 90, 2.3)
    g.cut(g.ring(cx - 3.5 * s, cy + 12 * s, 2.0 * s, 3.4 * s))










def _fleur(g, cx, base, h, w):
    """Lilia: platek srodkowy, dwa zawiniete boczne, opaska."""
    c = g.path('M%f %f C%f %f %f %f %f %f C%f %f %f %f %f %f Z' % (
        cx, base - h, cx + w * 0.30, base - h * 0.70, cx + w * 0.22, base - h * 0.35, cx, base - h * 0.18,
        cx - w * 0.22, base - h * 0.35, cx - w * 0.30, base - h * 0.70, cx, base - h))
    l = g.path('M%f %f C%f %f %f %f %f %f C%f %f %f %f %f %f Z' % (
        cx - w * 0.10, base - h * 0.30, cx - w * 0.30, base - h * 0.75, cx - w * 0.62, base - h * 0.62, cx - w * 0.50, base - h * 0.40,
        cx - w * 0.45, base - h * 0.48, cx - w * 0.30, base - h * 0.45, cx - w * 0.10, base - h * 0.18))
    r = g.path('M%f %f C%f %f %f %f %f %f C%f %f %f %f %f %f Z' % (
        cx + w * 0.10, base - h * 0.30, cx + w * 0.30, base - h * 0.75, cx + w * 0.62, base - h * 0.62, cx + w * 0.50, base - h * 0.40,
        cx + w * 0.45, base - h * 0.48, cx + w * 0.30, base - h * 0.45, cx + w * 0.10, base - h * 0.18))
    band = g.rect(cx - w * 0.28, base - h * 0.26, cx + w * 0.28, base - h * 0.14)
    foot = g.poly([(cx - w * 0.16, base - h * 0.15), (cx + w * 0.16, base - h * 0.15), (cx + w * 0.08, base), (cx - w * 0.08, base)])
    return g.U(c, l, r, band, foot)


def i_crown(g):
    """Korona otwarta: obrecz z kamieniami, trzy lilie i dwie perly."""
    band = g.path('M14 62 C30 58 70 58 86 62 L84 82 C68 78 32 78 16 82 Z')
    fl = g.U(_fleur(g, 50, 62, 44, 30), _fleur(g, 19, 63, 34, 24), _fleur(g, 81, 63, 34, 24))
    pts = g.U(g.poly([(30, 61), (34.5, 40), (39, 61)]), g.poly([(61, 61), (65.5, 40), (70, 61)]),
              g.ell(34.5, 38, 3.4), g.ell(65.5, 38, 3.4))
    allc = g.U(band, fl, pts)
    g.gold(allc, 1.3)
    g.shade(g.I(allc, g.rect(54, 0, 100, 100)), 45, 2.3, 0.9, 0.65)
    g.ink(g.I(band, g.U(g.rect(0, 58, 100, 61.5), g.path('M15 79 C32 75 68 75 85 79 L84 83 C68 79 32 79 16 83 Z'))))
    for (x, rx) in ((32, 4.2), (50, 5.0), (68, 4.2)):
        g.ink(g.ell(x, 70, rx, 4.2))
        g.cut(g.ell(x - rx * 0.35, 68.8, rx * 0.35, 1.2))
    for x in (22, 41, 59, 78):
        g.ink(g.ell(x, 70, 1.6))




def i_menu(g):
    """Wieza bramna z blankami i brona (menu gry)."""
    t = g.path('M22 22 L78 22 L76 92 L24 92 Z')
    mer = g.U(*[g.rect(x, 10, x + 10, 23) for x in (20, 36.5, 53, 70)])
    g.ink(g.U(t, mer, g.rect(18, 20, 82, 26)))
    g.hatch(g.I(t, g.rect(20, 27, 33, 92)), 0, 2.3)
    for yy in (34, 46):
        g.cutline([(34, yy), (74, yy)], 0.8)
    for x in (48, 62):
        g.cutline([(x, 27), (x, 34)], 0.8)
    g.cutline([(41, 34), (41, 46)], 0.8)
    g.cutline([(56, 34), (56, 46)], 0.8)
    g.cut(g.rect(47, 28, 53, 40))
    gate = g.path('M35 92 L35 66 C35 52 65 52 65 66 L65 92 Z')
    g.cut(gate)
    port = g.U(*[g.rect(x - 1.3, 56, x + 1.3, 92) for x in (40.5, 47, 53, 59.5)],
               *[g.rect(35, y - 1.3, 65, y + 1.3) for y in (64, 72, 80)])
    g.ink(g.I(port, gate))
    for x in (40.5, 47, 53, 59.5):
        g.ink(g.poly([(x - 2, 90), (x + 2, 90), (x, 95)]))
    g.ink(g.rect(18, 26, 82, 27.5))






def i_banner(g):
    """Choragiew na drzewcu z grotem: plat z jaskolczym ogonem, krzyz wyciety."""
    pole = g.rect(18, 10, 23, 96)
    g.ink(pole)
    tip = g.poly([(20.5, 1), (25, 9), (20.5, 12), (16, 9)])
    g.gold(tip, 0.9)
    g.gold(g.rect(15.5, 11, 25.5, 14), 0.8)
    fl = g.path('M23 16 C40 12 58 20 88 15 L74 37 L88 60 C58 64 40 56 23 60 Z')
    g.ink(fl)
    g.hatch(g.I(fl, g.path('M23 16 C40 12 58 20 88 15 L84 22 C56 26 40 18 23 24 Z')), 0, 2.2)
    g.hatch(g.I(fl, g.path('M23 44 C40 40 58 48 80 46 L88 60 C58 64 40 56 23 60 Z')), 0, 2.2)
    g.cut(g.U(g.rect(42, 26, 48, 50), g.rect(32, 35, 60, 41)))
    g.ink(g.rect(43.5, 27.5, 46.5, 48.5))
    g.ink(g.rect(33.5, 36.5, 58.5, 39.5))
    g.ink(g.sline('M23 60 C26 66 24 70 27 76', 1.8))
    g.gold(g.poly([(25, 74), (30, 74), (31, 82), (24, 82)]), 0.8)




HEART = 'M50 90 C38 80 10 64 10 38 C10 22 22 12 34 12 C42 12 48 17 50 24 C52 17 58 12 66 12 C78 12 90 22 90 38 C90 64 62 80 50 90 Z'






def i_wheat(g):
    """Snop (garb): klosy w wachlarzu, zloty powrosel, sciernie rozchylone."""
    stems = np.zeros((g.H, g.W), np.float32)
    for a in (-22, -11, 0, 11, 22):
        r = math.radians(a)
        x0, y0 = 50 + math.sin(r) * 6, 58
        stems = np.maximum(stems, g.line([(x0, y0), (50 + math.sin(r) * 34, 58 - math.cos(r) * 34)], 2.0))
        stems = np.maximum(stems, g.line([(50 - math.sin(r) * 2, 62), (50 - math.sin(r) * 26, 96)], 2.4))
    g.ink(stems)
    for a in (-33, -16, 0, 16, 33):
        r = math.radians(a)
        bx, by = 50 + math.sin(r) * 18, 58 - math.cos(r) * 18
        tx, ty = 50 + math.sin(r) * 44, 58 - math.cos(r) * 44
        ear = g.leaf(bx, by, tx, ty, 0.30)
        g.knock(ear, 0.8)
        g.ink(ear)
        n = 5
        for i in range(n):
            t = 0.14 + i * 0.17
            px, py = bx + (tx - bx) * t, by + (ty - by) * t
            nx, ny = math.cos(r), math.sin(r)
            g.cut(g.line([(px - nx * 4, py - ny * 4 + 2.5), (px, py)], 0.9, 0.8))
            g.cut(g.line([(px + nx * 4, py + ny * 4 + 2.5), (px, py)], 0.9, 0.8))
        g.ink(g.line([(tx, ty), (50 + math.sin(r) * 52, 58 - math.cos(r) * 52)], 0.8, 0.8))
    band = g.path('M36 58 C44 55 56 55 64 58 L64 66 C56 63 44 63 36 66 Z')
    g.knock(band, 0.9)
    g.gold(band, 0.9)
    g.shade(g.I(band, g.rect(50, 0, 100, 100)), 90, 2.0, 0.9, 0.6)


def i_laurel(g):
    """Wieniec laurowy z wiazaniem."""
    for side in (-1, 1):
        stem = g.sline('M%f 88 C%f 74 %f 48 %f 14' % (50 + side * 6, 50 + side * 34, 50 + side * 40, 50 + side * 22), 2.4)
        g.ink(stem)
        for i in range(7):
            t = 0.12 + i * 0.125
            # punkt na krzywej (przyblizenie Beziera)
            p0, p1, p2, p3 = (50 + side * 6, 88), (50 + side * 34, 74), (50 + side * 40, 48), (50 + side * 22, 14)
            mt = 1 - t
            x = mt ** 3 * p0[0] + 3 * mt * mt * t * p1[0] + 3 * mt * t * t * p2[0] + t ** 3 * p3[0]
            y = mt ** 3 * p0[1] + 3 * mt * mt * t * p1[1] + 3 * mt * t * t * p2[1] + t ** 3 * p3[1]
            dx = 3 * mt * mt * (p1[0] - p0[0]) + 6 * mt * t * (p2[0] - p1[0]) + 3 * t * t * (p3[0] - p2[0])
            dy = 3 * mt * mt * (p1[1] - p0[1]) + 6 * mt * t * (p2[1] - p1[1]) + 3 * t * t * (p3[1] - p2[1])
            L = math.hypot(dx, dy)
            tx, ty = dx / L, dy / L
            nx, ny = -ty * side, tx * side
            for o, ln in ((1, 14), (-1, 12)):
                ex = x + (tx * 0.55 + nx * o * 0.85) * ln
                ey = y + (ty * 0.55 + ny * o * 0.85) * ln
                lf = g.leaf(x, y, ex, ey, 0.42)
                g.knock(lf, 0.6)
                g.ink(lf)
                if o == side or (side == -1 and o == 1):
                    g.cut(g.line([(x + (ex - x) * 0.2, y + (ey - y) * 0.2), (x + (ex - x) * 0.75, y + (ey - y) * 0.75)], 0.6, 0.7))
    tie = g.U(g.ell(50, 86, 6, 5), g.poly([(46, 88), (36, 98), (42, 99), (49, 90)]), g.poly([(54, 88), (64, 98), (58, 99), (51, 90)]))
    g.knock(tie, 0.8)
    g.ink(tie)
    g.cut(g.ring(50, 86, 2.0, 3.0))










def _sword(g, ang, cx=50, cy=50, sc=1.0, knock=False):
    """Miecz w pionie (sztych do gory), obrocony o ang stopni wokol (cx,cy)."""
    c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang))

    def R(pts):
        return [(cx + ((x - 50) * c - (y - 50) * s) * sc, cy + ((x - 50) * s + (y - 50) * c) * sc) for (x, y) in pts]
    blade = g.poly(R([(50, 2), (55, 12), (55, 68), (45, 68), (45, 12)]))
    fuller = g.poly(R([(49.3, 14), (50.7, 14), (50.7, 64), (49.3, 64)]))
    guard = g.poly(R([(30, 68), (70, 68), (72, 72), (68, 74), (32, 74), (28, 72)]))
    grip = g.poly(R([(46.5, 74), (53.5, 74), (53, 90), (47, 90)]))
    pom = g.poly(R([(50 + 6 * math.cos(a), 94 + 6 * math.sin(a)) for a in [i * math.pi / 8 for i in range(16)]]))
    allm = g.U(blade, guard, grip, pom)
    if knock:
        g.knock(allm, 1.2)
    g.ink(blade)
    g.hatch(g.I(blade, g.poly(R([(50, 2), (45, 12), (45, 68), (50, 68)]))), ang + 90, 2.2)
    g.cut(fuller)
    g.ink(grip)
    for yy in (78, 82, 86):
        g.cut(g.line(R([(46, yy), (54, yy - 2)]), 0.8, 0.8))
    g.gold(guard, 1.0)
    g.gold(pom, 1.0)
    return allm


def i_sword(g):
    _sword(g, 45, 50, 50, 1.0)


def i_swords(g):
    _sword(g, -40, 50, 52, 0.94)
    _sword(g, 40, 50, 52, 0.94, knock=True)


def i_torch(g):
    """Pochodnia: drzewce z okuciami, plomien rytowany, zlote jezyki."""
    sh = g.poly([(44, 44), (56, 44), (53, 96), (47, 96)])
    g.ink(sh)
    g.hatch(g.I(sh, g.rect(40, 44, 49, 96)), 90, 2.2)
    for yy in (52, 66):
        g.ink(g.rect(42.5, yy - 2.5, 57.5, yy + 2.5))
    g.ink(g.path('M38 36 L62 36 L58 46 L42 46 Z'))
    fl = g.path('M50 2 C58 12 70 18 66 30 C64 36 60 38 58 38 L42 38 C36 36 32 30 34 22 C36 16 42 14 42 8 C46 12 46 16 48 18 C50 12 52 8 50 2 Z')
    g.knock(fl, 0.9)
    g.ink(fl)
    inner = g.path('M51 14 C56 20 62 26 58 32 C56 35 52 36 50 36 C46 36 42 32 43 27 C45 30 47 30 48 28 C48 24 52 20 51 14 Z')
    g.gold(inner, 0)




def i_tent(g):
    """Pawilon: daszek stozkowy z lambrekinem, pasy scian, zloty proporzec."""
    roof = g.path('M50 14 L84 42 L16 42 Z')
    val = g.path('M14 42 L86 42 L86 48 ' + ' '.join('Q%f 54 %f 48' % (86 - 6 - 12 * i, 86 - 12 * (i + 1)) for i in range(6)) + ' L14 42 Z')
    walls = g.path('M20 50 L80 50 L84 90 L16 90 Z')
    g.ink(g.U(roof, walls))
    g.hatch(g.I(roof, g.poly([(50, 14), (16, 42), (38, 42)])), 60, 2.2)
    for i, x0 in enumerate(range(20, 80, 10)):
        if i % 2 == 0:
            g.hatch(g.I(walls, g.poly([(x0, 50), (x0 + 10, 50), (x0 + 10 + (x0 - 45) * 0.08, 90), (x0 + (x0 - 50) * 0.08, 90)])), 90, 2.2)
    door = g.path('M50 58 L60 90 L40 90 Z')
    g.cut(door)
    g.knock(val, 1.0)
    g.ink(val)
    g.cut(g.rect(16, 44.2, 84, 45.2))
    g.ink(g.line([(50, 4), (50, 16)], 2.0))
    g.gold(g.path('M51 3 L68 6 L60 9 L68 12 L51 13 Z'), 0.8)
    g.ink(g.rect(10, 89, 90, 93))










def i_pause(g):
    for x0, x1 in ((24, 42), (58, 76)):
        col = g.U(g.rect(x0 + 2, 22, x1 - 2, 78), g.rect(x0, 15, x1, 22), g.rect(x0, 78, x1, 85))
        g.ink(col)
        g.hatch(g.rect(x0 + 2, 23.5, (x0 + x1) / 2 - 1, 76.5), 90, 2.3)
        g.cut(g.rect(x0, 22, x1, 23.2))
        g.cut(g.rect(x0, 76.8, x1, 78))


def _tri(g, x0, x1, y0, y1):
    ym = (y0 + y1) / 2
    t = g.poly([(x0, y0), (x1, ym), (x0, y1)])
    g.ink(t)
    g.hatch(g.poly([(x0, y0), (x1, ym), (x0, ym)]), math.degrees(math.atan2(ym - y0, x1 - x0)), 2.2)
    g.cut(g.line([(x0 + 2, ym), (x1 - 4, ym)], 0.0, 0.7))


def i_play(g):
    _tri(g, 28, 80, 16, 84)


def i_fast(g):
    _tri(g, 10, 50, 20, 80)
    _tri(g, 50, 90, 20, 80)


def i_faster(g):
    _tri(g, 2, 34, 24, 76)
    _tri(g, 34, 66, 24, 76)
    _tri(g, 66, 98, 24, 76)


# ================================================================== v3: poprawki wedlug listy dyrektora artystycznego
# Jeden jezyk: pelna sylwetka w atramencie, lewa (oswietlona) strona kreskowana, szczegoly bialymi cieciami,
# metal = obrys + kreskowanie (zloto tylko moneta/monety/korona), bez rzes, polyskow i twarzy.

# lew wspiety heraldyczny (zwrocony w heraldycznie prawo = w lewo ogladajacego), uklad 0..100; ten sam w panele.py
LION_R = [(14, 18), (8, 21), (5, 24), (11, 25), (7, 29), (14, 29), (20, 31), (22, 35),
          (14, 36), (7, 32), (3, 33), (5, 36), (3, 38), (8, 40), (14, 42), (24, 42),
          (27, 46), (18, 50), (9, 50), (6, 53), (8, 55), (6, 58), (12, 58), (20, 56), (30, 55),
          (34, 60), (38, 64),
          (30, 70), (24, 76), (19, 79), (20, 82), (18, 85), (24, 85), (31, 82), (42, 76),
          (47, 76), (49, 86), (44, 91), (39, 94), (41, 97), (53, 97), (58, 92), (58, 80),
          (63, 70), (64, 58), (62, 46), (56, 34), (50, 26), (47, 18), (49, 13), (43, 12), (44, 6), (37, 8),
          (33, 2), (29, 8), (23, 5), (22, 11), (16, 11), (17, 15)]
LION_TUFT = [(78, 33), (79, 20), (84, 26), (88, 15), (90, 27), (96, 23), (90, 35)]


def _lion(g, ox, oy, sx, sy=None):
    sy = sx if sy is None else sy
    T = lambda pts: [(ox + x * sx, oy + y * sy) for (x, y) in pts]
    body = g.poly(T(LION_R))
    tail = g.sline('M%f %f C%f %f %f %f %f %f' % tuple(v for p in T([(62, 66), (82, 62), (70, 44), (82, 32)]) for v in p),
                   4.0 * sx)
    tuft = g.poly(T(LION_TUFT))
    return g.U(body, tail, tuft)


def i_shield(g):
    """Tarcza herbowa: pole gules (kreski pionowe), lew wspiety w pergaminie z obrysem, cien kreskami z prawej."""
    sh = g.path('M18 10 L82 10 L82 44 C82 68 68 84 50 94 C32 84 18 68 18 44 Z')
    g.ink(sh)
    inner = g.path('M24 16 L76 16 L76 44 C76 64 64 78 50 87 C36 78 24 64 24 44 Z')
    g.hatch(inner, 90, 2.3)
    lion = g.I(_lion(g, 26, 18, 0.50, 0.64), inner)
    g.ink(g.dil(lion, 0.9))
    g.cut(lion)
    g.ink(lion * g.lines_mask(45, 2.2, 1.0) * g.rect(50, 0, 100, 100))
    g.ink(g.ell(26 + 17 * 0.5, 18 + 21 * 0.64, 1.1))
    g.cutline([(20, 12.5), (80, 12.5)], 0.7)


def i_sack(g):
    """Skrzynia okuta (ekwipunek): wieko lukowe, sztaby z nitami, zamek z dziurka od klucza."""
    lid = g.path('M15 40 L15 33 C15 17 85 17 85 33 L85 40 Z')
    body = g.rect(13, 42, 87, 84)
    feet = g.U(g.rect(14, 84, 22, 89), g.rect(78, 84, 86, 89))
    g.ink(g.U(lid, body, feet))
    g.hatch(g.I(body, g.rect(13, 42, 25, 84)), 90, 2.3)
    g.hatch(g.I(lid, g.rect(13, 16, 25, 40)), 90, 2.3)
    for yy in (52, 62, 72):
        g.cutline([(33, yy), (67, yy)], 0.8)
    straps = g.U(g.rect(26, 18, 33, 84), g.rect(67, 18, 74, 84), g.rect(13, 78, 87, 83))
    straps = g.I(straps, g.U(lid, body))
    g.cut(g.D(g.dil(straps, 0.8), straps))
    g.ink(straps)
    for x in (29.5, 70.5):
        for yy in (26, 36, 48, 60, 72):
            g.cut(g.ell(x, yy, 1.4))
    for x in (20, 40, 60, 80):
        g.cut(g.ell(x, 80.5, 1.2))
    g.cut(g.rect(13, 40, 87, 42.2))
    plate = g.path('M42 36 L58 36 L58 52 L50 58 L42 52 Z')
    g.knock(plate, 0.9)
    g.ink(plate)
    g.hatch(g.I(plate, g.rect(40, 30, 49, 60)), 45, 2.0)
    g.cut(g.U(g.ell(50, 44, 2.4), g.poly([(48.8, 45), (51.2, 45), (52, 51), (48, 51)])))


def i_scroll(g):
    """Przywilej: arkusz zwiniety z obu stron w walki, wiersze pisma, wiszaca pieczec woskowa na wstedze."""
    sheet = g.rect(22, 22, 78, 72)
    g.ink(g.dil(sheet, 1.0))
    g.inkcol(sheet, PAPER)
    g.ink(g.rect(30, 30, 37, 37))
    for k, yy in enumerate((33, 40, 47, 54, 61)):
        x0 = 40 if k == 0 else 30
        x1 = (70, 70, 68, 70, 54)[k]
        g.ink(g.line([(x0, yy), (x1, yy)], 1.7, 1.0))
    for xc in (18, 82):
        roll = g.U(g.rect(xc - 6, 18, xc + 6, 76), g.ell(xc, 18, 6, 3), g.ell(xc, 76, 6, 3))
        g.knock(roll, 0.9)
        g.ink(roll)
        g.hatch(g.I(roll, g.rect(xc - 6, 19, xc - 1, 76)), 90, 2.1)
        g.cut(g.ring(xc, 18, 2.0, 3.4, 0.5))
        g.ink(g.ell(xc, 18, 1.4, 0.8))
    rib = g.U(g.poly([(45, 71), (49, 71), (45, 88), (41, 88)]), g.poly([(51, 71), (55, 71), (59, 88), (55, 88)]))
    g.knock(rib, 0.8)
    g.ink(rib)
    seal = g.ell(50, 84, 10)
    g.knock(seal, 1.0)
    g.ink(g.dil(seal, 0.9))
    g.wax(seal)
    g.cut(g.ring(50, 84, 6.4, 7.4))
    g.ink(g.U(g.rect(49, 79, 51, 89), g.rect(45, 83, 55, 85)))


def i_book(g):
    """Ksiega w oprawie: zebra grzbietu, okute naroza, krzyz tloczony, klamra."""
    cov = g.path('M22 10 L78 10 C80 10 82 12 82 14 L82 86 C82 88 80 90 78 90 L22 90 C20 90 18 88 18 86 L18 14 C18 12 20 10 22 10 Z')
    g.ink(cov)
    g.hatch(g.rect(19, 12, 27, 88), 90, 2.2)
    for yy in (24, 40, 60, 76):
        g.ink(g.rect(18, yy - 2, 28, yy + 2))
    g.cut(g.D(g.rect(31, 17, 75, 83), g.rect(32.2, 18.2, 73.8, 81.8)))
    for (x, y, sx, sy) in ((31, 17, 1, 1), (75, 17, -1, 1), (31, 83, 1, -1), (75, 83, -1, -1)):
        g.gold(g.poly([(x, y), (x + 11 * sx, y), (x, y + 11 * sy)]), 0.8, alt='cut')
    cross = g.U(g.rect(49, 28, 57, 72), g.rect(38, 39, 68, 47))
    g.cut(g.D(g.dil(cross, 1.0), cross))
    g.hatch(g.I(cross, g.rect(30, 0, 53, 100)), 45, 2.0)
    clasp = g.rect(74, 45, 90, 55)
    g.knock(clasp, 0.8)
    g.ink(clasp)
    g.cut(g.rect(82, 48, 86, 52))


def i_hull(g):
    """Stan statku: kadlub z odslonietymi wregami (w naprawie) i mlot ciesli."""
    hull = g.path('M8 54 L92 54 L85 76 C64 84 36 84 15 76 Z')
    g.ink(hull)
    g.hatch(g.I(hull, g.rect(0, 50, 30, 90)), 90, 2.3)
    for yy in (61, 68):
        g.cutline([(12 + (yy - 54) * 0.3, yy), (88 - (yy - 54) * 0.3, yy)], 0.9)
    ribs = np.zeros((g.H, g.W), np.float32)
    for x in (28, 40, 52, 64):
        ribs = np.maximum(ribs, g.sline('M%f 55 C%f 46 %f 38 %f 30' % (x, x - 1.5, x - 1.5, x - 3), 3.2))
    ribs = np.maximum(ribs, g.sline('M14 55 C10 46 8 40 4 32', 3.6))
    ribs = np.maximum(ribs, g.sline('M86 55 C88 46 90 40 92 30', 3.6))
    g.ink(ribs)
    c, s = math.cos(math.radians(-35)), math.sin(math.radians(-35))
    R = lambda pts: [(76 + (x - 50) * c * 0.5 - (y - 50) * s * 0.5, 22 + (x - 50) * s * 0.5 + (y - 50) * c * 0.5) for (x, y) in pts]
    ham = g.U(g.poly(R([(45, 34), (55, 34), (56, 96), (44, 96)])), g.poly(R([(24, 14), (76, 14), (76, 36), (24, 36)])))
    g.knock(ham, 1.0)
    g.ink(ham)
    g.hatch(g.poly(R([(24, 14), (76, 14), (76, 22), (24, 22)])), -35, 2.0)


def i_cart(g):
    """Woz taborowy z plandeka, ujecie 3/4: dalsze kola w tle, ciezkie kola z szesciu szprych, dyszel."""
    for cx in (42, 82):                 # kola dalszej burty (w tle)
        g.ink(g.ring(cx, 70, 7.5, 11))
        g.cut(g.ell(cx, 70, 2))
    tilt = g.path('M16 48 L16 30 C16 12 74 12 74 30 L74 48 Z')
    side = g.path('M74 48 L74 30 C74 18 84 18 88 26 L88 44 Z')
    g.knock(g.U(tilt, side), 0.9)
    g.ink(g.U(tilt, side))
    g.hatch(g.I(tilt, g.rect(14, 10, 34, 49)), 90, 2.3)
    g.cut(g.path('M77 44 L77 31 C77 24 83 24 85 29 L85 42 Z'))
    for x in (32, 46, 60):
        g.cutline([(x, 14 + abs(x - 45) * 0.12), (x, 47)], 0.8)
    box = g.path('M8 48 L88 44 L86 64 L10 66 Z')
    g.knock(box, 1.0)
    g.ink(box)
    g.cutline([(10, 54), (87, 51)], 0.8)
    g.cutline([(10, 60), (86, 57.5)], 0.8)
    g.ink(g.line([(10, 60), (0, 66)], 3.0))
    for cx in (26, 66):
        wheel = g.ell(cx, 76, 15.5)
        g.knock(wheel, 1.0)
        g.ink(g.ring(cx, 76, 11.0, 15.5))
        for i in range(6):
            a = math.pi * i / 6 + 0.26
            g.ink(g.line([(cx + 11.5 * math.cos(a), 76 + 11.5 * math.sin(a)), (cx - 11.5 * math.cos(a), 76 - 11.5 * math.sin(a))], 2.6))
        g.ink(g.ell(cx, 76, 5))
        g.cut(g.ring(cx, 76, 2.0, 3.0))
        g.cut(g.ring(cx, 76, 13.1, 13.9))


def i_boot(g):
    """Smukly trzewik jezdziecki z wywinieta cholewa, szpiczastym czubkiem i ostroga z gwiazdka."""
    b = g.path('M44 12 L62 12 L61 62 C61 67 64 70 70 72 L86 79 C90 81 89 85 85 85 L40 85 C37 85 36 82 37 78 L42 62 Z')
    g.ink(b)
    g.hatch(g.I(b, g.rect(40, 14, 50, 70)), 90, 2.3)
    cuff = g.path('M41 6 L65 6 L63 18 L43 18 Z')
    g.knock(cuff, 1.0)
    g.ink(cuff)
    g.hatch(g.I(cuff, g.rect(38, 4, 50, 20)), 0, 2.0)
    g.cut(g.rect(36, 80.5, 88, 81.7))
    g.cutline([(62, 66), (70, 76)], 0.7)
    strap = g.path('M36 70 L44 66 L45 71 L37 75 Z')
    neck = g.line([(38, 72), (24, 72)], 2.4)
    g.knock(g.U(strap, neck), 0.8)
    g.ink(g.U(strap, neck))
    pts = []
    for k in range(12):
        rr = 8 if k % 2 == 0 else 3
        a = k * math.pi / 6
        pts.append((18 + rr * math.cos(a), 72 + rr * math.sin(a)))
    rowel = g.poly(pts)
    g.knock(rowel, 0.8)
    g.ink(rowel)
    g.cut(g.ell(18, 72, 1.5))


def _pattee(g, cx, cy, L, w0, w1, arms=(0, 90, 180, 270), lens=None):
    out = np.zeros((g.H, g.W), np.float32)
    for i, a in enumerate(arms):
        ln = lens[i] if lens else L
        r = math.radians(a)
        ux, uy = math.cos(r), math.sin(r)
        nx, ny = -uy, ux
        out = np.maximum(out, g.poly([(cx + nx * w0, cy + ny * w0), (cx + ux * ln + nx * w1, cy + uy * ln + ny * w1),
                                      (cx + ux * ln - nx * w1, cy + uy * ln - ny * w1), (cx - nx * w0, cy - ny * w0)]))
    return out


def i_coin(g):
    """Moneta zlota: rant z perelkowaniem, krzyz pattee, cztery kropki w katach."""
    c = g.ell(50, 50, 42)
    g.gold(c, 1.3)
    g.ink(g.ring(50, 50, 39, 42))
    for i in range(32):
        a = 2 * math.pi * i / 32
        g.ink(g.ell(50 + 35.5 * math.cos(a), 50 + 35.5 * math.sin(a), 1.3))
    g.ink(g.ring(50, 50, 30.5, 32))
    g.ink(_pattee(g, 50, 50, 25, 3.2, 9.5, (-90, 0, 90, 180)))
    for a in (45, 135, 225, 315):
        r = math.radians(a)
        g.ink(g.ell(50 + 17 * math.cos(r), 50 + 17 * math.sin(r), 2.6))
    g.shade(g.I(c, g.D(g.ell(50, 50, 42), g.ell(46, 46, 40))), 45, 2.0, 0.9, 0.7)


def _coin_face(g, cx, cy, r, knock=True):
    c = g.ell(cx, cy, r)
    if knock:
        g.knock(c, 1.1)
    g.gold(c, 1.1)
    g.ink(g.ring(cx, cy, r * 0.88, r))
    g.ink(g.ring(cx, cy, r * 0.70, r * 0.76))
    g.ink(_pattee(g, cx, cy, r * 0.62, r * 0.08, r * 0.24, (-90, 0, 90, 180)))
    g.shade(g.I(c, g.D(c, g.ell(cx - r * 0.12, cy - r * 0.12, r))), 45, 2.0, 0.9, 0.7)


def i_coins(g):
    """Zold: trzy monety z przesunieciem."""
    _coin_face(g, 30, 38, 22, knock=False)
    _coin_face(g, 70, 38, 22)
    _coin_face(g, 50, 62, 27)


def i_men(g):
    """Oddzial: dwoch piechurow (helm z nosalem, tarcza, wlocznia) - przedni nachodzi na tylnego."""
    _soldier(g, 34, 47, 1.0)
    _soldier(g, 62, 54, 1.12, front=True)


def i_eye(g):
    """Widocznosc: oko migdalowe (bez rzes), teczowka kreskowana, powieka gorna rytowana."""
    outer = g.path('M4 52 C22 26 78 26 96 52 C78 78 22 78 4 52 Z')
    inner = g.path('M15 52 C31 37 69 37 85 52 C69 67 31 67 15 52 Z')
    g.ink(g.D(outer, inner))
    iris = g.I(g.ell(50, 52, 15), inner)
    g.ink(iris)
    g.hatch(g.I(g.ell(50, 52, 13.5), g.rect(0, 0, 47, 100)), 45, 2.1)
    g.cut(g.ell(45, 47, 2.4))
    g.hatch(g.I(inner, g.D(g.rect(0, 37, 100, 43), g.dil(iris, 1.0))), 0, 2.3)
    g.ink(g.sline('M12 40 C30 16 70 16 88 40', 2.4))


HEART_IN = 'M14 40 C14 26 22 18 32 17 C40 17 45 22 47 28 C38 24 28 26 22 40 C20 50 24 60 30 66 C20 58 14 50 14 40 Z'


def i_heart(g):
    """Serce heraldyczne plaskie: obrys rytowany od srodka, lewy plat kreskowany."""
    h = g.path(HEART)
    g.ink(h)
    g.hatch(g.I(h, g.path(HEART_IN)), 45, 2.3)
    g.cut(g.D(g.ero(h, 2.6), g.ero(h, 3.4)))


def i_heart_sick(g):
    """Rany: serce z bandazem na krzyz (dwa pasy lnu ze sciegami)."""
    h = g.path(HEART)
    g.ink(h)
    g.hatch(g.I(h, g.path(HEART_IN)), 45, 2.3)
    g.cut(g.D(g.ero(h, 2.6), g.ero(h, 3.4)))
    for ang in (35, -35):
        c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang))
        R = lambda pts: [(50 + x * c - y * s, 50 + x * s + y * c) for (x, y) in pts]
        m = g.I(g.poly(R([(-40, -6.5), (40, -6.5), (40, 6.5), (-40, 6.5)])), g.dil(h, 1.5))
        g.knock(m, 0.9)
        g.ink(g.dil(m, 0.9))
        g.cut(m)
        for t in range(-30, 31, 6):
            g.ink(g.I(m, g.line(R([(t, -3.5), (t + 1.5, 3.5)]), 1.2, 0.8)))


def i_star7(g):
    """Poboznosc: krzyz lacinski z rozszerzonymi ramionami, lewa polowa kreskowana, linia srodkowa wycieta."""
    cx, cy = 50, 36
    cr = _pattee(g, cx, cy, 0, 5, 11, (-90, 0, 90, 180), lens=(30, 32, 60, 32))
    g.ink(cr)
    g.hatch(g.I(g.ero(cr, 1.2), g.rect(0, cy + 4, cx - 0.5, 100)), 45, 2.2)
    g.hatch(g.I(g.ero(cr, 1.2), g.rect(0, 0, 100, cy - 4.5)), 45, 2.2)
    g.cut(g.U(g.line([(cx, cy - 25), (cx, cy + 54)], 0.9, 0.8), g.line([(cx - 27, cy), (cx + 27, cy)], 0.9, 0.8)))
    g.ink(g.ell(cx, cy, 3.4))


def i_hammer(g):
    """Budowa: mlot kowalski uniesiony nad kowadlem."""
    anv = g.path('M6 56 C18 56 24 54 30 54 L80 54 L82 62 L70 64 C64 68 62 72 62 76 L70 82 L70 90 L32 90 '
                 'L32 82 L40 76 C40 72 38 68 34 64 L28 64 C18 64 10 60 6 56 Z')
    g.ink(anv)
    g.hatch(g.I(anv, g.rect(0, 50, 36, 92)), 90, 2.2)
    g.cut(g.rect(30, 57.5, 80, 58.6))
    c, s = math.cos(math.radians(-40)), math.sin(math.radians(-40))
    R = lambda pts: [(62 + (x - 50) * c * 0.62 - (y - 50) * s * 0.62, 22 + (x - 50) * s * 0.62 + (y - 50) * c * 0.62) for (x, y) in pts]
    handle = g.poly(R([(46, 30), (54, 30), (55, 100), (45, 100)]))
    head = g.poly(R([(18, 12), (70, 12), (82, 16), (82, 32), (70, 36), (18, 36)]))
    g.knock(g.U(handle, head), 1.0)
    g.ink(g.U(handle, head))
    g.hatch(g.I(head, g.poly(R([(18, 12), (84, 12), (84, 20), (18, 20)]))), -40, 2.0)
    g.cut(g.line(R([(30, 13), (30, 35)]), 0.8, 0.8))


def i_chain(g):
    """Lancuch: trzy grube ogniwa po skosie (plasko - bokiem - plasko)."""
    ang = -45
    c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang))
    for k, (cx, cy) in enumerate(((27, 73), (73, 27), (50, 50))):
        if k != 2:
            m = g.D(g.ell(cx, cy, 19, 12.5, ang), g.ell(cx, cy, 11, 5.2, ang))
            g.knock(m, 1.0)
            g.ink(m)
            g.hatch(g.I(m, g.poly([(cx - 30, cy), (cx, cy - 30), (cx - 30, cy - 30)])), 45, 2.0)
        else:
            R = lambda pts: [(cx + x * c - y * s, cy + x * s + y * c) for (x, y) in pts]
            m = g.U(g.poly(R([(-15, -5.5), (15, -5.5), (15, 5.5), (-15, 5.5)])), g.ell(*R([(-15, 0)])[0], 5.5),
                    g.ell(*R([(15, 0)])[0], 5.5))
            g.knock(m, 1.0)
            g.ink(m)
            g.cut(g.line(R([(-13, 0), (13, 0)]), 1.1, 0.9))


def _sun(g, gilt=False):
    """Slonce heraldyczne: tarcza i 8 promieni na przemian prostych i falistych, jeden kolor (atrament)."""
    rays = np.zeros((g.H, g.W), np.float32)
    for i in range(8):
        a = 2 * math.pi * i / 8 - math.pi / 2
        if i % 2 == 0:
            p = [(50 + 20 * math.cos(a + 0.24), 50 + 20 * math.sin(a + 0.24)), (50 + 48 * math.cos(a), 50 + 48 * math.sin(a)),
                 (50 + 20 * math.cos(a - 0.24), 50 + 20 * math.sin(a - 0.24))]
            rays = np.maximum(rays, g.poly(p))
        else:
            pts = []
            for k in range(17):
                t = k / 16
                r = 21 + 21 * t
                d = 0.075 * math.sin(t * 2 * math.pi * 1.5)
                pts.append((50 + r * math.cos(a + d), 50 + r * math.sin(a + d)))
            rays = np.maximum(rays, g.line(pts, 3.6))
    disc = g.ell(50, 50, 22)
    g.ink(g.U(rays, disc))
    g.cut(g.ring(50, 50, 16.5, 18.0))
    g.hatch(g.I(g.ell(50, 50, 16.4), g.rect(0, 0, 49, 100)), 45, 2.2)


def i_sun(g):
    _sun(g)


def i_arrow_up(g):
    """Krokiew symetryczna (rozwiniecie paska; gra obraca o 180 st. = w dol) - grubosc jak reszta ikon."""
    ch = g.poly([(8, 72), (50, 30), (92, 72), (78, 84), (50, 56), (22, 84)])
    g.ink(ch)
    g.cut(g.line([(16, 77), (50, 43), (84, 77)], 0.9, 0.9))


def i_horse(g):
    """Glowa konia heraldyczna (ucieta): dluga sucha glowa, grzywa w kosmykach, uzda; szyja kreskowana."""
    h = g.path('M36 94 C34 82 34 72 36 64 C30 66 24 68 18 68 C12 68 6 65 6 59 C6 53 10 47 14 43 '
               'C20 35 26 27 31 19 L32 6 L39 14 L44 5 L47 16 C62 20 74 34 78 52 C81 68 80 84 80 94 Z')
    g.ink(h)
    neck = g.path('M40 40 C52 40 60 52 62 64 C64 76 64 86 64 94 L38 94 C36 82 36 72 38 64 Z')
    g.hatch(g.I(g.ero(h, 1.4), neck), 75, 2.3)
    g.hatch(g.I(g.ero(h, 1.4), g.path('M16 46 C22 40 28 34 32 28 C34 36 32 44 26 52 C22 56 16 56 14 52 Z')), 60, 2.2)
    mane = g.path('M47 16 C62 20 74 34 78 52 C81 68 80 84 80 94 L88 94 C90 80 90 64 86 50 C82 34 70 20 52 12 Z')
    g.knock(mane, 0.9)
    g.ink(mane)
    for i in range(8):
        t = i / 7
        x, y = 56 + 30 * t - 6 * t * t, 18 + 72 * t
        g.cutline([(x - 3, y + 1), (x + 7, y - 3 + 8 * t)], 0.8)
    g.cut(g.ell(33, 30, 3.0, 2.0, -25))
    g.ink(g.ell(33.4, 30, 1.2))
    g.cut(g.ell(11, 56, 1.8, 1.2, -30))
    g.cut(g.line([(7, 61), (16, 63)], 0.8, 0.8))
    br = g.U(g.line([(10, 50), (34, 42), (46, 22)], 2.4), g.line([(34, 42), (40, 56)], 2.4), g.line([(22, 30), (34, 44)], 2.2),
             g.line([(16, 60), (34, 44)], 2.2))
    g.knock(br, 0.8)
    g.ink(br)
    g.cut(g.ring(16, 60, 1.6, 2.8))
    g.ink(g.line([(16, 62), (26, 84), (36, 92)], 2.0))



# ================================================================== v4: znaczenia ikon sprawdzone z gra (Jeff 19.11)
# info_piety = poboznosc BannerKings (warstwa 'piety', BK_Religion_MapBar.xml), nie slawa -> swieca wotywna (bez krzyza),
# info_armoury_pack = tabor marszowy Armoury (juczne + bydlo / przydzial, MarchHud 565) -> mul juczny, nie woz,
# info_armoury_weapons = musztra: ludzie z pelnym zestawem (miecz + tarcza), info_gold = zlota moneta (jasne zloto, korona),
# info_influence = choragiew z krokwia (bez krzyza), info_ship_health = kadlub klinkierowy + mlot szkutnika.

GOLD_COIN_HI = '#f0d27e'
GOLD_COIN_LO = '#b07e22'


def _crown_small(g, cx, cy, w, h):
    """Prosta korona z trzema zebami (tlocznik monety)."""
    x0, x1 = cx - w / 2, cx + w / 2
    yb, yt = cy + h / 2, cy - h / 2
    band = g.rect(x0, yb - h * 0.30, x1, yb)
    teeth = g.poly([(x0, yb - h * 0.28), (x0 - w * 0.04, yt + h * 0.10), (cx - w * 0.25, yb - h * 0.55),
                    (cx, yt), (cx + w * 0.25, yb - h * 0.55), (x1 + w * 0.04, yt + h * 0.10), (x1, yb - h * 0.28)])
    pearls = g.U(g.ell(x0 - w * 0.04, yt + h * 0.06, w * 0.075), g.ell(cx, yt - h * 0.02, w * 0.085),
                 g.ell(x1 + w * 0.04, yt + h * 0.06, w * 0.075))
    return g.U(band, teeth, pearls), band


def i_coin4(g):
    """Zlota moneta: jasne zloto z ciemnym obrysem, perelkowy otok, tloczona korona, polysk z lewej-gory, cien z prawej-dolu."""
    c = g.ell(50, 50, 44)
    g.gold(c, 1.4)
    g.ink(g.ring(50, 50, 41.2, 44))
    for i in range(28):
        a = 2 * math.pi * i / 28
        g.ink(g.ell(50 + 36.5 * math.cos(a), 50 + 36.5 * math.sin(a), 1.7))
    g.ink(g.ring(50, 50, 30.5, 32.2))
    cr, band = _crown_small(g, 50, 51, 34, 27)
    g.ink(cr)
    g.cut(g.U(g.ell(41, 57, 1.9), g.ell(50, 57, 1.9), g.ell(59, 57, 1.9)))
    ring_in = g.D(g.ell(50, 50, 40.8), g.ell(50, 50, 33))
    lit = g.I(g.D(g.ell(50, 50, 40.8), g.ell(53.5, 53.5, 40.8)), ring_in)
    g._paint(hx('#fbeab0')[:3], lit * 0.75)
    g.shade(g.I(g.D(g.ell(50, 50, 40.8), g.ell(46, 46, 40.8)), ring_in), 45, 2.0, 0.9, 0.75)


def _coin_face4(g, cx, cy, r, knock=True):
    c = g.ell(cx, cy, r)
    if knock:
        g.knock(c, 1.2)
    g.gold(c, 1.2)
    g.ink(g.ring(cx, cy, r * 0.90, r))
    g.ink(g.ring(cx, cy, r * 0.66, r * 0.74))
    g.ink(g.ell(cx, cy, r * 0.30))
    lit = g.D(g.ell(cx, cy, r * 0.88), g.ell(cx + r * 0.10, cy + r * 0.10, r * 0.88))
    g._paint(hx('#fbeab0')[:3], lit * 0.7)
    g.shade(g.I(g.ell(cx, cy, r * 0.88), g.D(g.ell(cx, cy, r * 0.88), g.ell(cx - r * 0.12, cy - r * 0.12, r * 0.88))), 45, 2.0, 0.9, 0.7)


def i_coins4(g):
    """Zold: trzy zlote monety z przesunieciem (rzad, nie stos)."""
    _coin_face4(g, 29, 40, 22, knock=False)
    _coin_face4(g, 71, 40, 22)
    _coin_face4(g, 50, 62, 27)


def i_candle(g):
    """Poboznosc (BannerKings piety): swieca wotywna na lichtarzu z plomieniem w glorii - bez symbolu jednej wiary."""
    rays = np.zeros((g.H, g.W), np.float32)
    for a in (-150, -120, -60, -30, 180, 0):
        r = math.radians(a)
        rays = np.maximum(rays, g.line([(50 + 15 * math.cos(r), 20 + 15 * math.sin(r)),
                                        (50 + 23 * math.cos(r), 20 + 23 * math.sin(r))], 2.6))
    g.ink(rays)
    flame = g.path('M50 3 C56 12 61 18 61 25 C61 32 56 36 50 36 C44 36 39 32 39 25 C39 18 44 12 50 3 Z')
    g.ink(flame)
    g.cut(g.path('M50 12 C53 18 56 21 56 26 C56 30 53 32 50 32 C47 32 44 30 44 26 C44 21 47 18 50 12 Z'))
    g.ink(g.path('M50 20 C52 24 53 26 53 28 C53 30 51.5 31 50 31 C48.5 31 47 30 47 28 C47 26 48 24 50 20 Z'))
    g.ink(g.line([(50, 33), (50, 39)], 2.2))
    body = g.path('M40 40 C44 38 56 38 60 40 L60 76 L40 76 Z')
    g.knock(body, 1.0)
    g.ink(body)
    g.hatch(g.I(g.ero(body, 1.0), g.rect(0, 0, 47, 100)), 90, 2.3)
    g.cut(g.path('M55 41 L57 41 L57 52 C57 54 55 54 55 52 Z'))     # splyw wosku
    dish = g.path('M22 76 L78 76 C76 82 66 84 50 84 C34 84 24 82 22 76 Z')
    g.knock(dish, 1.0)
    g.ink(dish)
    g.cutline([(28, 79.5), (72, 79.5)], 0.8)
    stem = g.U(g.rect(46, 84, 54, 90), g.ell(50, 87, 5.5, 2.8))
    foot = g.path('M32 97 C36 91 44 90 50 90 C56 90 64 91 68 97 Z')
    g.ink(g.U(stem, foot))
    g.hatch(g.I(g.ero(foot, 1.0), g.rect(0, 0, 50, 100)), 90, 2.2)


def i_mule(g):
    """Tabor (juczne + bydlo): mul z jukami w profilu - dlugie uszy, juki z powrozem, tlumok na grzbiecie."""
    legs = g.U(g.poly([(29, 62), (35, 62), (34, 93), (29, 93)]), g.poly([(38, 62), (44, 62), (45, 93), (40, 93)]),
               g.poly([(70, 60), (77, 60), (75, 93), (70, 93)]), g.poly([(79, 60), (85, 58), (87, 93), (82, 93)]))
    g.ink(legs)
    tail = g.U(g.sline('M86 46 C92 52 93 62 91 72', 2.6), g.leaf(91, 70, 90, 82, 0.5))
    g.ink(tail)
    body = g.path('M26 44 C34 38 70 36 82 39 C89 42 90 55 86 63 C80 70 36 70 30 66 C26 62 24 52 26 44 Z')
    head = g.path('M36 46 C32 38 26 31 20 26 L11 29 C6 33 3 39 4 44 C5 49 10 50 15 48 C20 48 24 52 28 60 Z')
    ears = g.U(g.leaf(16.5, 30, 9, 8, 0.24), g.leaf(21, 29, 28, 8, 0.24))
    mane = g.sline('M22 27 C27 32 32 38 36 44', 2.0)
    g.ink(g.U(body, head, ears))
    g.cut(mane)
    g.hatch(g.I(g.ero(head, 1.0), g.path('M30 44 C26 38 22 34 18 31 L14 33 C10 37 9 41 12 44 C18 44 24 48 28 56 Z')), 60, 2.1)
    g.cut(g.ell(15, 34, 1.6, 1.2, -30))                  # oko
    g.cut(g.ell(6.5, 42.5, 1.1, 0.8))                    # chrapy
    g.cutline([(5.5, 45.5), (11, 46)], 0.7)
    # juki: wor na boku + tlumok na grzbiecie, powroz na krzyz
    bag = g.path('M38 34 L72 33 C74 42 75 52 73 60 C62 64 48 64 38 60 C36 52 36 42 38 34 Z')
    roll = g.ell(55, 30, 19, 6.2)
    pack = g.U(bag, roll)
    g.knock(pack, 1.1)
    g.ink(pack)
    g.hatch(g.I(g.ero(bag, 1.1), g.rect(0, 0, 50, 100)), 90, 2.2)
    g.cutline([(39, 36), (71, 58)], 0.9)
    g.cutline([(71, 36), (39, 58)], 0.9)
    g.cutline([(41, 30), (69, 30)], 0.8)


def _heater(g, x0, y0, x1, y1):
    cx = (x0 + x1) / 2
    w = x1 - x0
    h = y1 - y0
    return g.path('M%f %f L%f %f L%f %f C%f %f %f %f %f %f C%f %f %f %f %f %f Z' % (
        x0, y0, x1, y0, x1, y0 + h * 0.36, x1, y0 + h * 0.70, cx + w * 0.22, y0 + h * 0.88, cx, y1,
        cx - w * 0.22, y0 + h * 0.88, x0, y0 + h * 0.70, x0, y0 + h * 0.36))


def i_kit(g):
    """Musztra (Armoury: ludzie z pelnym zestawem do roli): tarcza trojkatna, za nia miecz na skos - rekojesc z lewej u gory, sztych z prawej u dolu."""
    _sword(g, 135, 50, 50, 1.04)
    sh = _heater(g, 36, 34, 80, 96)
    g.knock(sh, 1.4)
    g.ink(sh)
    g.cut(g.D(_heater(g, 40.5, 38.5, 75.5, 89.5), _heater(g, 43, 41, 73, 86.5)))
    g.hatch(g.I(_heater(g, 43, 41, 73, 86.5), g.rect(0, 0, 58, 100)), 90, 2.2)
    g.cut(g.rect(43, 57, 73, 60.5))


def i_banner4(g):
    """Wplywy: choragiew z jaskolczym ogonem na drzewcu z grotem, w polu wycieta krokiew (bez krzyza)."""
    pole = g.rect(18, 10, 23, 96)
    g.ink(pole)
    tip = g.poly([(20.5, 1), (25, 9), (20.5, 12), (16, 9)])
    g.gold(tip, 0.9)
    g.gold(g.rect(15.5, 11, 25.5, 14), 0.8)
    fl = g.path('M23 16 C40 12 58 20 88 15 L74 37 L88 60 C58 64 40 56 23 60 Z')
    g.ink(fl)
    chev = g.poly([(23, 50), (47, 26), (71, 50), (71, 59), (47, 35), (23, 59)])
    g.cut(g.I(g.dil(chev, 1.0), fl))
    g.ink(g.I(chev, fl))
    g.hatch(g.I(g.ero(fl, 1.0), g.D(g.rect(23, 0, 44, 100), g.dil(chev, 1.6))), 90, 2.2)
    g.ink(g.sline('M23 60 C26 66 24 70 27 76', 1.8))
    g.gold(g.poly([(25, 74), (30, 74), (31, 82), (24, 82)]), 0.8)


def i_hull4(g):
    """Stan statku: kadlub klinkierowy (klepki wzdluz kadluba, wysoka dziobnica i rufa) i mlot szkutnika nad nim."""
    hull = g.path('M3 30 L10 32 C14 44 20 52 30 54 L70 54 C80 52 86 44 90 32 L97 30 '
                  'C96 50 88 66 74 74 L26 74 C12 66 4 50 3 30 Z')
    g.knock(hull, 1.0)
    g.ink(hull)
    g.hatch(g.I(g.ero(hull, 1.0), g.rect(0, 0, 34, 100)), 90, 2.3)
    for t in (0.36, 0.68):
        y = 54 + 20 * t
        d = ('M%f %f C%f %f %f %f %f %f L70 %f C80 %f %f %f %f %f'
             % (4 + 9 * t, 31 + 22 * t, 9 + 9 * t, 48 + 10 * t, 18, y, 30, y, y, y, 91 - 9 * t, 48 + 10 * t, 96 - 9 * t, 31 + 22 * t))
        g.cut(g.sline(d, 0.0, 0.9))
    for x in (34, 50, 66):
        g.cutline([(x, 56), (x, 72)], 0.7)
    c, s = math.cos(math.radians(-30)), math.sin(math.radians(-30))
    R = lambda pts: [(50 + (x - 50) * c * 0.62 - (y - 50) * s * 0.62, 24 + (x - 50) * s * 0.62 + (y - 50) * c * 0.62) for (x, y) in pts]
    head = g.poly(R([(18, 14), (82, 14), (82, 38), (18, 38)]))
    handle = g.poly(R([(46, 38), (54, 38), (55, 92), (45, 92)]))
    ham = g.U(head, handle)
    g.knock(ham, 1.1)
    g.ink(ham)
    g.hatch(g.I(g.ero(head, 1.0), g.poly(R([(18, 14), (82, 14), (82, 24), (18, 24)]))), -30, 2.0)
    g.cut(g.U(g.line(R([(30, 16), (30, 36)]), 0.8, 0.8), g.line(R([(70, 16), (70, 36)]), 0.8, 0.8)))


ICONS = {
    'menu': i_menu, 'helm': i_helm, 'sack': i_sack, 'ship': i_ship, 'men': i_men, 'scroll': i_scroll,
    'shield': i_shield, 'crown': i_crown, 'sun': i_sun, 'pause': i_pause, 'play': i_play, 'fast': i_fast,
    'faster': i_faster, 'coin': i_coin, 'banner': i_banner, 'horse': i_horse, 'heart': i_heart, 'wheat': i_wheat,
    'laurel': i_laurel, 'torch': i_torch, 'hammer': i_hammer, 'boot': i_boot, 'chain': i_chain, 'tent': i_tent,
    'cart': i_cart, 'book': i_book, 'eye': i_eye, 'coins': i_coins, 'hull': i_hull, 'ship_sea': i_ship_sea,
    'heart_sick': i_heart_sick, 'swords': i_swords, 'sword': i_sword, 'arrow_up': i_arrow_up, 'star7': i_star7,
}
# v4: znaczenia z gry - moneta/monety jasne zloto, choragiew z krokwia, kadlub klinkierowy, poboznosc = swieca
ICONS.update({'coin': i_coin4, 'coins': i_coins4, 'banner': i_banner4, 'hull': i_hull4, 'star7': i_candle})
# znaki tylko dla pozycji paska (bez pliku icon_*): tabor = mul juczny, musztra = miecz + tarcza
DRAW = dict(ICONS, mule=i_mule, kit=i_kit)

NAV_IDS = {'escape_menu': 'menu', 'character_developer': 'helm', 'inventory': 'sack', 'manage_fleet': 'ship',
           'party': 'men', 'quest': 'scroll', 'clan': 'shield', 'kingdom': 'crown', 'memory_book': 'book'}
INFO_IDS = {'gold': 'coin', 'influence': 'banner', 'piety': 'star7', 'hit_points': 'heart', 'hit_points_sick': 'heart_sick',
            'troops': 'men', 'food': 'wheat', 'morale': 'laurel', 'speed': 'boot', 'speed_at_sea': 'ship_sea',
            'view_distance': 'eye', 'troop_wage': 'coins', 'ship_health': 'hull',
            'armoury_horses': 'horse', 'armoury_pack': 'mule', 'armoury_weapons': 'kit'}
SPEED = {'pause': ('pause', 36, 46, 40), 'play': ('play', 40, 48, 42), 'fast': ('fast', 54, 48, 46), 'faster': ('faster', 70, 48, 50)}
# ikony pelne (kolorowe) - wieksza ziarnistosc nie potrzebna; znak w ikonach 80x80: 64 px (bylo 60 przy cienkiej kresce)
GLYPH_ICON = 64
GLYPH_NAV = 62


GOLD_OK = {'coin', 'coins', 'crown'}      # zloto tylko tu (i wybrany bieg czasu)
# dopasowanie znaku: (wysokosc, max szerokosc) w px PNG - jedna wysokosc i jedna linia bazowa w rzedzie
FIT_ICON = (60, 70)
FIT_INFO = (54, 60)       # szerokosc jak stare ikony: liczby gry stoja tuz za znakiem
FIT_NAV = (66, 96)        # slot 104 px -> ok. 63%
FIT_MENU = (62, 40)       # waski slot 34 j. przy lewej krawedzi: znak w obrebie slotu, za ramka panelu
MENU_DX = 0     # v4: od 623k lewy margines nawigacji 10 - slot menu caly widoczny, znak na srodku slotu (bylo +9)


def optical_centre(img):
    """Srodek optyczny znaku (px od srodka plotna): 0.65 x srodek prostokata + 0.35 x srodek masy (alfa > 0.35).
    Cien wcisniecia (alfa 0.2) nie wchodzi w pomiar - nie przesuwa srodka."""
    a = np.asarray(img, np.float32)[..., 3] / 255.0
    h, w = a.shape
    m = a * (a > 0.35)
    ys, xs = np.nonzero(m)
    bx, by = (xs.min() + xs.max() + 1) / 2.0, (ys.min() + ys.max() + 1) / 2.0
    Y, X = np.mgrid[0:h, 0:w]
    mx, my = (m * (X + 0.5)).sum() / m.sum(), (m * (Y + 0.5)).sum() / m.sum()
    return 0.65 * bx + 0.35 * mx - w / 2.0, 0.65 * by + 0.35 * my - h / 2.0, (xs.min(), xs.max() + 1, ys.min(), ys.max() + 1)


def render(name, w, h, glyph, ink=INK, gilt_ink=False, rim=True, press=True, outline_gilt=False, halo=False,
           fit=None, dx_px=0.0):
    """Znak dopasowany (fit = wysokosc, max szerokosc) i wysrodkowany optycznie w plotnie (v4: zawsze, takze bez fit);
    hover (halo) mierzony na wersji bez halo - ta sama pozycja co normal."""
    def one(gl, dx, dy, hal=halo):
        g = G(w, h, gl, ink=ink, gilt_ink=gilt_ink, dx=dx, dy=dy)
        g.allow_gold = name in GOLD_OK
        if name in ('coin', 'coins') and not gilt_ink:
            yy = (np.arange(g.H, dtype=np.float32)[:, None] - g.oy) / g.B
            t = np.clip(yy, 0, 1)[..., None]
            g.gold_rgb = np.broadcast_to(hx(GOLD_COIN_HI)[:3] * (1 - t) + hx(GOLD_COIN_LO)[:3] * t, (g.H, g.W, 3)).astype(np.float32)
        DRAW[name](g)
        return g.finish(rim=rim, press=press, outline_gilt=outline_gilt, halo=hal)
    gl, dx, dy = glyph, 0.0, 0.0
    if fit:
        cx, cy, (x0, x1, y0, y1) = optical_centre(one(gl, 0.0, 0.0, False))
        gl = glyph * min(fit[0] / (y1 - y0), fit[1] / (x1 - x0))
    for _ in range(3):     # dwa-trzy przejscia: po skalowaniu zaokraglenia zmieniaja srodek o ulamki piksela
        cx, cy, _bb = optical_centre(one(gl, dx, dy, False))
        cx -= dx_px
        if abs(cx) < 0.15 and abs(cy) < 0.15:
            break
        dx -= cx * 100.0 / gl
        dy -= cy * 100.0 / gl
    return one(gl, dx, dy)


def speedbtn_glyph(name, s):
    """Znak przycisku czasu: normal atrament, hover jasniejszy braz ze zlota krawedzia, pressed atrament bez wypuklosci."""
    if s == 'hover':
        return render(name, 52, 52, 34, ink=INK_HOVER, halo=True)
    if s == 'pressed':
        return render(name, 52, 52, 34, ink=INK, press=False, rim=False)
    return render(name, 52, 52, 34)


# ------------------------------------------------------------------ zapis

def main():
    src = sys.argv[1] if len(sys.argv) > 1 else SRC_DEF
    out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(HERE, '1_parchment')
    os.makedirs(out, exist_ok=True)
    man = json.load(open(os.path.join(src, 'manifest.json'), encoding='utf-8'))
    imgs = man['images']
    # pliki spoza ikon: tylko gdy brak (panele/przyciski moze rysowac inny krok)
    for f in os.listdir(src):
        if not os.path.exists(os.path.join(out, f)):
            shutil.copy2(os.path.join(src, f), os.path.join(out, f))

    made = {}

    def put(img, key):
        e = imgs[key]
        assert (img.width, img.height) == (e['w'], e['h']), (key, img.size, e['w'], e['h'])
        img.save(os.path.join(out, e['file']), optimize=True)
        made[key] = img

    for name in ICONS:
        put(render(name, 80, 80, GLYPH_ICON, fit=FIT_ICON), 'icon_' + name)
    put(render('swords', 78, 70, 64, fit=(56, 70)), 'army_icon')
    put(render('sun', 80, 80, 70, fit=(72, 72)), 'dial_sun')
    put(render('arrow_up', 82, 68, 58, fit=(34, 52)), 'extend_arrow')
    for gid, name in NAV_IDS.items():
        fit, dx = (FIT_MENU, MENU_DX) if gid == 'escape_menu' else (FIT_NAV, 0)
        put(render(name, 120, 80, GLYPH_NAV, fit=fit, dx_px=dx), 'nav_' + gid)
        put(render(name, 120, 80, GLYPH_NAV, ink=INK_HOVER, halo=True, fit=fit, dx_px=dx), 'nav_' + gid + '_hover')
    for vid, name in INFO_IDS.items():
        put(render(name, 80, 80, GLYPH_ICON, ink=WARN if vid == 'hit_points_sick' else INK, fit=FIT_INFO), 'info_' + vid)
    for key, (name, w, h, gl) in SPEED.items():
        put(render(name, w, h, gl), 'speed_' + key)
        put(render(name, w, h, gl, ink=INK_HOVER, halo=True), 'speed_' + key + '_hover')
        # wybrany bieg: zloty znak z obwodka atramentu (jasny znak ink_on na pergaminie byl niewidoczny)
        put(render(name, w, h, gl, gilt_ink=True, outline_gilt=True, rim=False), 'speed_' + key + '_selected')
        for s in ('normal', 'hover', 'pressed'):
            bg = Image.open(os.path.join(out, 'btn_speed_%s.png' % s)).convert('RGBA')   # tlo z panele.py
            gl2 = speedbtn_glyph(name, s)
            bg.alpha_composite(gl2)
            put(bg, 'speedbtn_%s_%s' % (key, s))

    # atlas od nowa z plikow w katalogu wyjscia, w tych samych prostokatach
    A = man['atlas']
    atlas = Image.new('RGBA', (A['w'], A['h']), (0, 0, 0, 0))
    for key, e in imgs.items():
        r = e.get('atlas')
        if not r:
            continue
        im = Image.open(os.path.join(out, e['file'])).convert('RGBA')
        assert im.size == (r['w'], r['h']), key
        atlas.alpha_composite(im, (r['x'], r['y']))
    atlas.save(os.path.join(out, A['file']), optimize=True)
    # manifest.json bez zmian (kopia zrodla): nazwy, rozmiary i prostokaty atlasu takie same

    preview(out, made, os.path.join(HERE, 'ikony-podglad.png'))
    print('ikon:', len(made))


def parchment(w, h, seed=7):
    rng = np.random.default_rng(seed)
    base = np.array([0xe9, 0xd9, 0xb0], np.float32) / 255
    n = np.asarray(Image.fromarray(rng.random((h // 24 + 2, w // 24 + 2)).astype(np.float32), 'F').resize((w, h), Image.BICUBIC))
    f = np.asarray(Image.fromarray(rng.random((h // 3 + 2, w // 24 + 2)).astype(np.float32), 'F').resize((w, h), Image.BICUBIC))
    g = base[None, None, :] * (0.93 + 0.08 * n[..., None]) * (0.97 + 0.04 * f[..., None])
    return Image.fromarray((np.clip(g, 0, 1) * 255).astype(np.uint8), 'RGB').convert('RGBA')


def preview(out, made, path):
    keys = list(made.keys())
    cell_w, cell_h = 260, 210
    cols = 8
    rows = (len(keys) + cols - 1) // cols
    W, H = cols * cell_w + 40, rows * cell_h + 110
    im = parchment(W, H)
    dr = ImageDraw.Draw(im)
    try:
        fnt = ImageFont.truetype('C:/Windows/Fonts/constan.ttf', 16)
        big = ImageFont.truetype('C:/Windows/Fonts/constanb.ttf', 30)
    except Exception:
        fnt = big = ImageFont.load_default()
    dr.text((20, 20), 'Pasek 623 v2 - styl 1 Pergamin heraldyczny: ikony rytowane (2x rozmiaru PNG = 4x w grze)', fill=(59, 38, 20, 255), font=big)
    dr.line((20, 66, W - 20, 66), fill=(139, 106, 62, 255), width=2)
    for i, k in enumerate(keys):
        img = made[k]
        cx = 20 + (i % cols) * cell_w
        cy = 90 + (i // cols) * cell_h
        z = img.resize((img.width * 2, img.height * 2), Image.LANCZOS)
        if z.width > cell_w - 10:
            s = (cell_w - 10) / z.width
            z = z.resize((int(z.width * s), int(z.height * s)), Image.LANCZOS)
        im.alpha_composite(z, (int(cx + (cell_w - z.width) / 2), int(cy + (170 - z.height) / 2)))
        dr.text((cx + cell_w / 2, cy + 185), k, fill=(74, 46, 24, 255), font=fnt, anchor='mm')
    im.convert('RGB').save(path, optimize=True)


if __name__ == '__main__':
    main()
