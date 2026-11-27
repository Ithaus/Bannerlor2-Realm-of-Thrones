# -*- coding: utf-8 -*-
# 299r4 (kryt-r3 R3-69, R3-70, R3-71, R3-76, R3-78): grafika kart B w Card5/6_leather_iron/b (wlasny manifest, czyta CardArt299 w kodzie):
#  - card_frame   - rama karty 9-slice 4K: zelazo 11 j. z faza + mosiezna listwa 3 j. (razem 14 j.), kute naroza-liscie 56 j. (okucie L
#                   z trojlistnym grotem i dwoma nitami, BEZ guza-sruby), cien ramy na pergaminie; srodek przezroczysty (pergamin sheet_fill4k
#                   z Ekrany624 - jeden plik pergaminu dla kart, ekranow 624 i nakladek)
#  - card_shadow  - cien karty 0/6 j., blur 18 j., alfa 0,55 (9-slice, pod karta z marginesem -pad)
#  - scroll_track / scroll_knob - suwak B: zelazny rowek z mosieznymi okuciami konca, mosiezna galka z zebrami
#  - emblem_bank / emblem_qohor / emblem_crown - znaki instytucji w kartuszu (tarcza emalii z mosiezna figura): Zelazny Bank Braavos (moneta
#                   i klucz), Mistrzowie z Qohoru (leb kozla), korona (gracz bez wlasnego herbu)
#  - engr_*       - ryciny sepia jednej kreski 388 x 96 j. (wies, zamek, miasto, lochy, zaulek/karczma, twierdza, oboz, kryjowka, arena, port)
#  - esc_arrow    - mosiezny grot strzalki (Esc mapy)
# Uruchom z korzenia repo: python -I tools/stylB/karty_b4.py   (wola tez karty.py build)
import os, sys, math, json, hashlib
import numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import stylB_core as C

OUT = os.path.join(C.IMAGES, 'Card5', C.STYLE_DIR, 'b')
PPU = 2   # px PNG na jednostke 1080p (4K)

FW = 28          # rama: 14 j.
BRASS = 6        # mosiadz 3 j.
CORNER = 112     # naroze 56 j.
FRAME_N = 288    # obrazek 9-slice


# ---------------------------------------------------------------- rama

def corner_leaf(D=CORNER, which='tl', seed=21):
    """Kute naroze-lisc: dwa ramiona okucia wzdluz brzegow (grubosc 0,26 D) zakonczone grotem, w rogu trojlistny lisc skierowany do srodka
    karty (zelazo z faza, grzbiet kucia), dwa mosiezne nity na ramionach. Bez guza (R3-70: 'naroza jak sruby')."""
    T = D * 0.26
    P = 3
    e = D - P

    def fn(d, s):
        # ramiona L z grotem na koncu
        tip = D * 0.16
        arm = [(P, P), (e - tip, P), (e, P + T * 0.5), (e - tip, P + T), (P + T, P + T), (P + T, e - tip), (P + T * 0.5, e), (P, e - tip)]
        d.polygon([(x * s, y * s) for x, y in arm], fill=255)
        # trojlistny lisc na przekatnej (srodek lisci ok. 0,45 D od rogu)
        c = P + T * 0.55
        L = D * 0.78
        ang = math.pi / 4
        for da, k in ((0.0, 1.0), (-0.50, 0.74), (0.50, 0.74)):
            a = ang + da
            ln = L * k
            bx, by = c + math.cos(a) * ln * 0.30, c + math.sin(a) * ln * 0.30
            tx, ty = c + math.cos(a) * ln, c + math.sin(a) * ln
            wv = ln * 0.16
            px, py = -math.sin(a), math.cos(a)
            pts = []
            for i in range(0, 21):
                t = i / 20.0
                r = wv * math.sin(math.pi * t) ** 0.8
                pts.append((bx + (tx - bx) * t + px * r, by + (ty - by) * t + py * r))
            for i in range(20, -1, -1):
                t = i / 20.0
                r = wv * math.sin(math.pi * t) ** 0.8
                pts.append((bx + (tx - bx) * t - px * r, by + (ty - by) * t - py * r))
            d.polygon([(x * s, y * s) for x, y in pts], fill=255)
        r0 = T * 0.62
        d.ellipse([(c - r0) * s, (c - r0) * s, (c + r0) * s, (c + r0) * s], fill=255)
    A = C.mk(D, D, fn)
    fx, fy = which[1] == 'r', which[0] == 'b'
    if fx:
        A = A[:, ::-1]
    if fy:
        A = A[::-1, :]
    A = np.ascontiguousarray(A)
    col = C.iron_fill(D, D, seed, vertical=False, base_c='#3a3530')
    b = C.gblur(A, 1.8)
    gy, gx = np.gradient(b)
    g = np.sqrt(gx * gx + gy * gy) + 1e-6
    l = C.litf(-gx / g, -gy / g)
    band = np.clip((1 - np.clip((C.gblur(A, 3.0) - 0.5) * 2, 0, 1)) * A * 1.8, 0, 1)
    colb = np.where((l > 0)[..., None], C.mixc(col, '#a39a8a', np.clip(l, 0, 1)), C.mixc(col, '#090807', np.clip(-l, 0, 1)))
    col = col * (1 - band[..., None]) + colb * band[..., None]
    ridge = np.clip(C.gblur(A, T * 0.25) * 1.7 - 0.95, 0, 1) * A
    col = C.mixc(col, '#7a7264', ridge * 0.40)
    col = C.iron_grade(col, 1.05 if which[0] == 't' else 0.93) * 0.6 + col * 0.4
    out = np.dstack([np.clip(col / 255, 0, 1), A]).astype(np.float32)
    rd = max(9, int(D * 0.10))
    cc = P + T * 0.55 + D * 0.20
    for (x, y) in ((e - D * 0.30, P + T / 2), (P + T / 2, e - D * 0.30), (cc, cc)):
        x = D - x if fx else x
        y = D - y if fy else y
        out = C.put_rivet(out, x, y, rd, 'brass')
    return np.ascontiguousarray(C.contact(out, 2, 3, 4, 0.60))


def bevel_band(n, fw=FW, brass_w=BRASS, seed=7):
    """Recenzja 299r4 pkt 7 (rama 'plaska, bez fazy'): pas ramy z PROFILU wysokosci oswietlonego z lewej gory (nie z plaskiej tekstury):
    zelazo - faza zewnetrzna 0-20% (wznosi sie), korona lekko wypukla, faza wewnetrzna 80-100% (opada do mosiadzu); mosiadz - polwalek.
    Normalna z nachylenia profilu wzdluz normalnej najblizszego boku; swiatlo L = (-0,55, -0,70, 0,45); blik zelaza I^14, mosiadzu I^10."""
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    dT, dB, dL, dR = yy, n - 1 - yy, xx, n - 1 - xx
    d = np.minimum(np.minimum(dT, dB), np.minimum(dL, dR))
    # zewnetrzna normalna najblizszego boku
    side = np.argmin(np.stack([dT, dL, dB, dR]), 0)
    ox = np.select([side == 1, side == 3], [-1.0, 1.0], 0.0).astype(np.float32)
    oy = np.select([side == 0, side == 2], [-1.0, 1.0], 0.0).astype(np.float32)
    ib = fw - brass_w
    p = np.clip(d / ib, 0, 1)
    # nachylenie profilu zelaza (dh/dd): + na fazie zewnetrznej, wypuklosc na koronie, - na fazie wewnetrznej
    g = np.where(p < 0.22, 1.35, np.where(p < 0.78, 0.75 * (0.5 - (p - 0.22) / 0.56), -1.35)).astype(np.float32)
    q = np.clip((d - ib) / max(1.0, brass_w), 0, 1)
    gb = (0.5 - q) * 3.2
    g = np.where(d >= ib, gb, g)
    L = np.array([-0.55, -0.70, 0.45], np.float32)
    L /= np.linalg.norm(L)
    nx, ny, nz = ox * g, oy * g, np.ones_like(g)
    nn = np.sqrt(nx * nx + ny * ny + nz * nz)
    I = np.clip((nx * L[0] + ny * L[1] + nz * L[2]) / nn, 0, 1)
    horiz = (side == 0) | (side == 2)
    alb = C.iron_fill(n, n, seed, horiz=horiz, base_c='#4a443d')
    alb = C.iron_grade(alb) * 0.45 + alb * 0.55
    iron = alb * (0.46 + 0.95 * I)[..., None] + C.hexc('#cfc6b4') * (I ** 14 * 0.55)[..., None]
    bs = C.brass_surface(n, n, seed + 5)
    brs = bs * (0.32 + 1.0 * I)[..., None] + C.hexc('#fff1c6') * (I ** 10 * 0.65)[..., None]
    col = np.where((d >= ib)[..., None], brs, iron)
    # ciemny brzeg zewnetrzny 1 px i rowek miedzy zelazem a mosiadzem
    col = np.where((d < 1.0)[..., None], C.hexc('#0e0c0a'), col)
    gr = np.exp(-((d - ib + 0.5) / 0.9) ** 2)
    col = col * (1 - 0.55 * gr)[..., None]
    A = (d < fw).astype(np.float32)
    return np.dstack([np.clip(col / 255, 0, 1), A]).astype(np.float32)


def card_frame(n=FRAME_N):
    """299r5 (kryt-r4 R4-68: rama w grze 'cienka szaro-srebrna listwa z lisciastymi narozami'): JEDNA rama B jak arkusze 624 i nakladki -
    wspolna rama_b (zelazo IRON_DARK przyciemnione walcem, faza z blikiem, rowek, mosiezna listwa 3 j.) w grubosci kart: zelazo 11 j. + mosiadz 3 j.,
    kute naroza-okucia L 56 j. z nitami i guzem-piramidka (jak 624), cien ramy na pergaminie. Srodek przezroczysty (pergamin sheet_fill4k)."""
    return C.rama_b(n, n, fw=FW, brass_w=BRASS, corner=CORNER, corners=True, seed=7, inner_shadow=14)


def card_frame_r4(n=FRAME_N):
    """Rama karty B: przezroczysty srodek, cien ramy na pergaminie, zelazo z faza (profil oswietlony), mosiezny polwalek, kute naroza."""
    sh = C.sheet_overlay(n, n, FW, 1, top=0.0, left=0.0, bottom=0.0, right=0.0, shadow=0.55, shadow_w=14, col='#1e1208')
    fr = bevel_band(n, FW, BRASS, 7)
    img = C.over(sh, fr)
    D = CORNER
    for wh, (x, y) in (('tl', (0, 0)), ('tr', (n - D, 0)), ('bl', (0, n - D)), ('br', (n - D, n - D))):
        img = C.place(img, corner_leaf(D, wh, 21 + x + y), x, y)
    return img


def card_shadow():
    return C.rama_b_shadow(64, 72, 12, 18, 0.55)


# ---------------------------------------------------------------- suwak B

def scroll_track(w=20, h=160):
    A = np.ones((h, w), np.float32)
    col = C.iron_fill(h, w, 3, vertical=True, base_c='#2a2622')
    xx = np.arange(w, dtype=np.float32)[None, :].repeat(h, 0)
    p = xx / (w - 1)
    col = col * (0.55 + 0.45 * np.exp(-((p - 0.5) / 0.30) ** 2))[..., None]   # rowek: ciemne brzegi
    col = np.where((xx < 2)[..., None] | (xx > w - 3)[..., None], C.hexc('#6e604a'), col)
    out = np.dstack([np.clip(col / 255, 0, 1), A]).astype(np.float32)
    cap = C.brass(w, 18, 'rect', 4, line=False)
    out = C.place(out, cap, 0, 0)
    out = C.place(out, cap[::-1].copy(), 0, h - 18)
    return out


def scroll_knob(w=32, h=64):
    sdf = C.sdf_poly(w, h, [(4, 6), (w - 4, 6), (w - 2, 12), (w - 2, h - 12), (w - 4, h - 6), (4, h - 6), (2, h - 12), (2, 12)])
    k = C.brass(w, h, 'rect', 9, line=False, sdf=sdf)
    for yy in (h // 2 - 8, h // 2, h // 2 + 8):
        k[yy:yy + 2, 8:w - 8, :3] *= 0.55
        k[yy + 2:yy + 3, 8:w - 8, :3] = np.clip(k[yy + 2:yy + 3, 8:w - 8, :3] * 1.3, 0, 1)
    return C.contact(k, 1, 2, 2, 0.5)


# ---------------------------------------------------------------- znaki instytucji

EW, EH = 220, 268   # tarcza 55 x 67 j. w 4 px/j. (ostra w 4K)


def shield_mask(w=EW, h=EH):
    def fn(d, s):
        pts = [(2, 2), (w - 2, 2), (w - 2, h * 0.50)]
        for i in range(1, 30):
            t = i / 30.0
            pts.append((w / 2 + (w / 2 - 2) * math.cos(t * math.pi / 2), h * 0.50 + (h * 0.50 - 3) * math.sin(t * math.pi / 2)))
        pts.append((w / 2, h - 2))
        for i in range(29, 0, -1):
            t = i / 30.0
            pts.append((w / 2 - (w / 2 - 2) * math.cos(t * math.pi / 2), h * 0.50 + (h * 0.50 - 3) * math.sin(t * math.pi / 2)))
        pts.append((2, h * 0.50))
        d.polygon([(x * s, y * s) for x, y in pts], fill=255)
    return C.mk(w, h, fn)


def brass_fill(mask, seed=3):
    """Figura mosiezna z maski: gradient pionowy, faza (blik gora-lewo), ciemny kontur 2 px."""
    h, w = mask.shape
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32) / h
    base = C.hexc('#f2d58e') * (1 - yy[..., None]) + C.hexc('#8c6624') * yy[..., None]
    b = C.gblur(mask, 2.5)
    gy, gx = np.gradient(b)
    g = np.sqrt(gx * gx + gy * gy) + 1e-6
    l = C.litf(-gx / g, -gy / g)
    edge = np.clip((1 - np.clip((C.gblur(mask, 3.5) - 0.5) * 2, 0, 1)) * mask * 2.0, 0, 1)
    col = np.where((l > 0)[..., None], C.mixc(base, '#fff2c8', np.clip(l, 0, 1) * 0.8), C.mixc(base, '#3c2a0c', np.clip(-l, 0, 1)))
    col = base * (1 - edge[..., None]) + col * edge[..., None]
    col = col * (1 + 0.05 * C.fnoise(h, w, 2, seed))[..., None]
    outline = np.clip(C.dilate(mask, 5) - mask, 0, 1)
    out = np.dstack([np.clip(col / 255, 0, 1), mask]).astype(np.float32)
    ol = C.rgba_col(C.hexc('#1a1006'), outline * 0.85)
    return C.over(ol, out)


def emblem(kind):
    sm = shield_mask()
    field = {'bank': ('#1c2733', '#0c1219'), 'qohor': ('#5a1a14', '#2a0a07'), 'crown': ('#2b2a2e', '#121114')}[kind]
    yy = np.mgrid[0:EH, 0:EW][0].astype(np.float32) / EH
    col = C.hexc(field[0]) * (1 - yy[..., None]) + C.hexc(field[1]) * yy[..., None]
    col = col * (1 + 0.04 * C.fnoise(EH, EW, 3, 5))[..., None]
    img = np.dstack([np.clip(col / 255, 0, 1), sm]).astype(np.float32)
    cx = EW / 2

    def fig(fn):
        return C.mk(EW, EH, fn)

    if kind == 'bank':
        # moneta Braavos (pierscien z kolumnada) i klucz skosem
        def coin(d, s):
            r = 58; cy = 112
            d.ellipse([(cx - r) * s, (cy - r) * s, (cx + r) * s, (cy + r) * s], fill=255)
        def coin_in(d, s):
            r = 46; cy = 112
            d.ellipse([(cx - r) * s, (cy - r) * s, (cx + r) * s, (cy + r) * s], fill=255)
        m = fig(coin) - fig(coin_in) * 0.0
        inner = fig(coin_in)
        # kolumnada (3 kolumny i architraw) na srodku monety
        def cols(d, s):
            cy = 112
            d.rectangle([(cx - 30) * s, (cy - 30) * s, (cx + 30) * s, (cy - 22) * s], fill=255)
            d.rectangle([(cx - 34) * s, (cy + 24) * s, (cx + 34) * s, (cy + 32) * s], fill=255)
            for k in (-22, 0, 22):
                d.rectangle([(cx + k - 5) * s, (cy - 22) * s, (cx + k + 5) * s, (cy + 24) * s], fill=255)
        ring = np.clip(m - inner, 0, 1)
        coin_full = np.clip(ring + fig(cols), 0, 1)
        img = C.over(img, brass_fill(coin_full * sm, 3))
        # klucz pod moneta
        def key(d, s):
            y = 200
            d.ellipse([(cx - 52) * s, (y - 14) * s, (cx - 24) * s, (y + 14) * s], outline=255, width=int(8 * s))
            d.rectangle([(cx - 26) * s, (y - 4) * s, (cx + 52) * s, (y + 4) * s], fill=255)
            d.rectangle([(cx + 34) * s, (y + 2) * s, (cx + 42) * s, (y + 18) * s], fill=255)
            d.rectangle([(cx + 46) * s, (y + 2) * s, (cx + 52) * s, (y + 14) * s], fill=255)
        img = C.over(img, brass_fill(fig(key) * sm, 4))
    elif kind == 'qohor':
        # leb kozla z przodu: lukowe rogi, wydluzona glowa, broda
        def goat(d, s):
            cy = 120
            d.polygon([(x * s, y * s) for x, y in [(cx - 26, cy - 34), (cx + 26, cy - 34), (cx + 30, cy - 6), (cx + 18, cy + 46), (cx + 8, cy + 66),
                                                  (cx - 8, cy + 66), (cx - 18, cy + 46), (cx - 30, cy - 6)]], fill=255)
            d.polygon([(x * s, y * s) for x, y in [(cx - 8, cy + 62), (cx + 8, cy + 62), (cx + 2, cy + 96), (cx - 2, cy + 96)]], fill=255)
            d.polygon([(x * s, y * s) for x, y in [(cx - 30, cy - 18), (cx - 64, cy - 26), (cx - 34, cy - 2)]], fill=255)
            d.polygon([(x * s, y * s) for x, y in [(cx + 30, cy - 18), (cx + 64, cy - 26), (cx + 34, cy - 2)]], fill=255)
            for sg in (-1, 1):
                pts = []
                for i in range(0, 25):
                    t = i / 24.0
                    a = math.pi * (0.95 - 1.25 * t)
                    r = 20 + 46 * t
                    pts.append((cx + sg * (14 + r * math.cos(a) * 0.9 + 46 * t), cy - 36 - r * math.sin(a) * 0.9))
                d.line([(x * s, y * s) for x, y in pts], fill=255, width=int(14 * s), joint='curve')
        gm = fig(goat)
        def eyes(d, s):
            cy = 120
            for sg in (-1, 1):
                d.ellipse([(cx + sg * 14 - 5) * s, (cy + 2) * s, (cx + sg * 14 + 5) * s, (cy + 10) * s], fill=255)
        img = C.over(img, brass_fill(np.clip(gm - fig(eyes), 0, 1) * sm, 6))
    else:
        cm = C.crown_mask(EW, EH, cx, 128, 140)
        img = C.over(img, brass_fill(cm * sm, 8))
    # rant tarczy: mosiezna obwodka 5 px + cien wewnetrzny
    rim = np.clip(sm - C.erode(sm, 11), 0, 1)
    img = C.over(img, brass_fill(rim, 11))
    inner = np.clip(C.erode(sm, 11) - C.gblur(C.erode(sm, 25), 4), 0, 1) * 0.45
    img = C.over(img, C.rgba_col(C.hexc('#050302'), inner))
    img[..., 3] = img[..., 3] * sm
    return img


# ---------------------------------------------------------------- ryciny sepia

GW, GH = 776, 192


class Pen:
    """Rycina jednej kreski: kreski na masce L w 4x, potem papier sepia * (1 - atrament)."""

    def __init__(self, w=GW, h=GH):
        self.w, self.h, self.S = w, h, 4
        self.im = Image.new('L', (w * 4, h * 4), 0)
        self.d = ImageDraw.Draw(self.im)

    def L(self, pts, wd=2.2):
        S = self.S
        self.d.line([(x * S, y * S) for x, y in pts], fill=255, width=max(1, int(wd * S)), joint='curve')

    def poly(self, pts, wd=2.2):
        self.L(list(pts) + [pts[0]], wd)

    def fill(self, pts):
        S = self.S
        self.d.polygon([(x * S, y * S) for x, y in pts], fill=255)

    def hatch(self, pts, step=6, ang=-0.9, wd=1.0):
        """Szraf rownolegly w wielokacie (kreska stalorytu)."""
        S = self.S
        m = Image.new('L', self.im.size, 0)
        ImageDraw.Draw(m).polygon([(x * S, y * S) for x, y in pts], fill=255)
        t = Image.new('L', self.im.size, 0)
        td = ImageDraw.Draw(t)
        W, H = self.im.size
        dx = math.cos(ang); dy = math.sin(ang)
        diag = W + H
        k = -diag
        while k < diag:
            ox, oy = -dy * k, dx * k
            td.line([(ox - dx * diag + W / 2, oy - dy * diag + H / 2), (ox + dx * diag + W / 2, oy + dy * diag + H / 2)], fill=255, width=max(1, int(wd * S)))
            k += step * S
        a = C.F(t) * (C.F(m) / 255.0)
        cur = C.F(self.im)
        self.im = Image.fromarray(np.maximum(cur, a).astype(np.uint8))
        self.d = ImageDraw.Draw(self.im)

    def ground(self, y, wiggle=2.0, seed=1, step=7):
        rs = np.random.RandomState(seed)
        pts = [(x, y + wiggle * math.sin(x / 41.0 + seed) + rs.uniform(-0.6, 0.6)) for x in range(10, self.w - 10, step)]
        self.L(pts, 1.8)
        for x in range(30, self.w - 30, 26):
            self.L([(x, y + 7 + rs.uniform(-1, 1)), (x + 12, y + 7 + rs.uniform(-1, 1))], 0.9)

    def render(self, seed):
        w, h = self.w, self.h
        par = C.parchment(w, h, seed + 40, base='#c9a56c', amp=0.40, wrap=False)
        m = C.F(self.im.resize((w, h), Image.LANCZOS)) / 255.0
        ink = C.hexc('#3a2410')
        col = par * (1 - 0.80 * m[..., None]) + ink * 0.80 * m[..., None]
        col = col * (1 - C.vignette(w, h, 0.40))[..., None]
        return C.rgba(col)


def tower(p, x, base, w, h, roof=True, crenel=True, win=True):
    p.poly([(x, base), (x, base - h), (x + w, base - h), (x + w, base)], 2.2)
    if crenel:
        cw = w / 5.0
        pts = [(x - 3, base - h)]
        for i in range(5):
            x0 = x - 3 + i * (w + 6) / 5.0
            pts += [(x0, base - h - 8), (x0 + cw * 0.6, base - h - 8), (x0 + cw * 0.6, base - h)]
        pts.append((x + w + 3, base - h))
        p.L(pts, 2.0)
    if roof:
        p.poly([(x - 4, base - h - (8 if crenel else 0)), (x + w / 2, base - h - 46), (x + w + 4, base - h - (8 if crenel else 0))], 2.0)
        p.hatch([(x + w / 2, base - h - 44), (x + w + 2, base - h - 9), (x + w / 2, base - h - 9)], 5, -1.2, 0.9)
    if win:
        p.L([(x + w / 2, base - h * 0.55), (x + w / 2, base - h * 0.40)], 3.0)
    p.hatch([(x + w * 0.62, base - h), (x + w, base - h), (x + w, base), (x + w * 0.62, base)], 6, -0.8, 0.9)


def wall(p, x0, x1, base, h):
    p.L([(x0, base - h), (x1, base - h)], 2.2)
    p.L([(x0, base), (x1, base)], 2.0)
    x = x0
    while x < x1 - 8:
        p.L([(x, base - h), (x, base - h - 7), (x + 8, base - h - 7), (x + 8, base - h)], 1.8)
        x += 16
    p.hatch([(x0, base - h), (x1, base - h), (x1, base), (x0, base)], 9, -0.7, 0.8)


def house(p, x, base, w, h, seed=0):
    p.poly([(x, base), (x, base - h), (x + w, base - h), (x + w, base)], 2.0)
    p.poly([(x - 6, base - h), (x + w / 2, base - h - h * 0.8), (x + w + 6, base - h)], 2.0)
    p.hatch([(x + w / 2, base - h - h * 0.78), (x + w + 5, base - h - 1), (x + w / 2, base - h - 1)], 5, -1.3, 0.9)
    p.L([(x + w * 0.35, base), (x + w * 0.35, base - h * 0.55), (x + w * 0.6, base - h * 0.55), (x + w * 0.6, base)], 1.6)


def tree(p, x, base, h):
    p.L([(x, base), (x, base - h * 0.35)], 2.0)
    pts = [(x - h * 0.22, base - h * 0.35), (x, base - h), (x + h * 0.22, base - h * 0.35)]
    p.poly(pts, 1.8)
    p.hatch([(x, base - h), (x + h * 0.22, base - h * 0.35), (x, base - h * 0.35)], 5, -0.6, 0.9)


def engraving(kind):
    """Recenzja 299r4 pkt 1: ryciny rysuje karty_engr (kreska miedziorytu, atrament z alfa bez papieru i winiety); stara wersja - engraving_r4a."""
    import karty_engr
    return karty_engr.engraving(kind)


def engraving_r4a(kind):
    p = Pen()
    w, h = GW, GH
    cx = w / 2
    g = h - 30
    if kind == 'village':
        p.ground(g, 2.0, 3)
        for i, x in enumerate((150, 240, 420, 520)):
            house(p, x, g, 64 + (i % 2) * 14, 40 + (i % 3) * 6, i)
        # pole w bruzdy, plot, drzewa
        for k in range(6):
            p.L([(600 + k * 8, g - 2), (720, g - 26 + k * 4)], 0.9)
        x = 40
        while x < 140:
            p.L([(x, g), (x, g - 22)], 1.6); x += 14
        p.L([(40, g - 16), (140, g - 16)], 1.4)
        tree(p, 360, g, 80); tree(p, 680, g - 26, 60)
        p.L([(cx + 10, g - 82), (cx + 10, g - 96)], 1.2)   # dym z komina
        p.L([(cx + 8, g - 104), (cx + 16, g - 118), (cx + 10, g - 132)], 1.0)
    elif kind == 'castle':
        p.ground(g, 3.0, 5)
        p.L([(60, g), (220, g - 34), (560, g - 34), (720, g)], 2.0)   # wzgorze
        b = g - 34
        wall(p, 250, 530, b, 44)
        tower(p, 220, b, 40, 84); tower(p, 520, b, 40, 84); tower(p, 360, b, 56, 118)
        p.L([(cx - 14, b), (cx - 14, b - 24), (cx, b - 34), (cx + 14, b - 24), (cx + 14, b)], 2.0)   # brama
        p.L([(388, b - 118 - 46), (388, b - 118 - 72)], 1.6)
        p.fill([(388, b - 190), (416, b - 184), (388, b - 176)])   # proporzec
    elif kind == 'town':
        p.ground(g, 1.5, 7)
        wall(p, 40, w - 40, g, 36)
        for i, x in enumerate(range(70, w - 90, 70)):
            if i % 3 == 1:
                tower(p, x, g - 36, 34, 64 + (i % 2) * 18)
            else:
                house(p, x + 6, g - 36, 46, 30 + (i % 2) * 10, i)
        # wieza swiatyni (septu) z kopula
        p.poly([(cx - 22, g - 36), (cx - 22, g - 126), (cx + 22, g - 126), (cx + 22, g - 36)], 2.2)
        p.L([(cx - 26, g - 126)] + [(cx + 26 * math.cos(t), g - 126 - 34 * math.sin(t)) for t in np.linspace(math.pi, 0, 18)] + [(cx + 26, g - 126)], 2.0)
        p.L([(cx, g - 160), (cx, g - 178)], 1.8)
        p.L([(cx - 8, g - 170), (cx + 8, g - 170)], 1.6)
    elif kind == 'dungeon':
        # luk sklepienia, kraty, lancuch, pochodnia
        p.L([(cx - 150, g + 10)] + [(cx + 150 * math.cos(t), g + 10 - 150 * math.sin(t) * 0.95) for t in np.linspace(math.pi, 0, 30)] + [(cx + 150, g + 10)], 3.0)
        for k in range(1, 8):
            x = cx - 120 + k * 30
            p.L([(x, g + 10), (x, g - 120 + abs(x - cx) * 0.4)], 3.0)
        p.L([(cx - 125, g - 70), (cx + 125, g - 70)], 2.4)
        p.hatch([(30, 10), (cx - 160, 10), (cx - 160, g + 10), (30, g + 10)], 7, -0.8, 1.0)
        p.hatch([(cx + 160, 10), (w - 30, 10), (w - 30, g + 10), (cx + 160, g + 10)], 7, -0.8, 1.0)
        for k in range(7):   # lancuch
            y = 30 + k * 12
            p.d.ellipse([(cx + 196) * 4, y * 4, (cx + 206) * 4, (y + 14) * 4], outline=255, width=6)
        p.L([(cx - 210, 70), (cx - 210, 110)], 3.0)
        p.L([(cx - 216, 70), (cx - 210, 50), (cx - 204, 62), (cx - 210, 70)], 1.6)
    elif kind == 'tavern':
        # zaulek: dwie sciany w perspektywie, szyld z kuflem, beczki
        p.L([(60, 10), (300, 60), (300, g), (60, h - 6)], 2.2)
        p.L([(w - 60, 10), (w - 300, 60), (w - 300, g), (w - 60, h - 6)], 2.2)
        p.hatch([(60, 10), (300, 60), (300, g), (60, h - 6)], 8, -1.0, 0.9)
        p.L([(300, g), (w - 300, g)], 1.8)
        p.L([(330, 50), (430, 50)], 2.2)
        p.L([(350, 50), (350, 64)], 1.4); p.L([(410, 50), (410, 64)], 1.4)
        p.poly([(338, 64), (422, 64), (422, 108), (338, 108)], 2.0)
        p.poly([(366, 74), (392, 74), (390, 100), (368, 100)], 1.8)   # kufel
        p.L([(392, 80), (400, 80), (400, 94), (391, 94)], 1.6)
        for bx in (w - 380, w - 340):
            p.d.ellipse([(bx - 18) * 4, (g - 44) * 4, (bx + 18) * 4, g * 4], outline=255, width=8)
            p.L([(bx - 17, g - 30), (bx + 17, g - 30)], 1.2); p.L([(bx - 17, g - 14), (bx + 17, g - 14)], 1.2)
        p.poly([(cx - 20, g), (cx - 20, g - 70), (cx + 20, g - 70), (cx + 20, g)], 2.0)   # drzwi
        p.L([(cx + 12, g - 36), (cx + 14, g - 36)], 3.0)
    elif kind == 'keep':
        p.ground(g, 1.0, 9)
        p.L([(cx - 90, g), (cx - 90, g - 40), (cx + 90, g - 40), (cx + 90, g)], 2.0)
        tower(p, cx - 60, g - 40, 120, 104, roof=False)
        tower(p, cx - 110, g - 40, 26, 74); tower(p, cx + 84, g - 40, 26, 74)
        p.L([(cx - 18, g), (cx - 18, g - 30), (cx, g - 40), (cx + 18, g - 30), (cx + 18, g)], 2.0)
        for k in (-30, 0, 30):
            p.L([(cx + k, g - 96), (cx + k, g - 112)], 3.0)
        p.L([(cx, g - 152), (cx, g - 176)], 1.6)
        p.fill([(cx, g - 176), (cx + 30, g - 170), (cx, g - 162)])
    elif kind == 'camp':
        p.ground(g, 1.5, 11)
        for i, (x, s) in enumerate(((140, 1.0), (300, 1.25), (560, 1.0), (660, 0.8))):
            ww, hh = 90 * s, 70 * s
            p.poly([(x - ww / 2, g), (x, g - hh), (x + ww / 2, g)], 2.2)
            p.L([(x, g - hh), (x, g - hh - 16)], 1.6)
            p.fill([(x, g - hh - 16), (x + 16, g - hh - 12), (x, g - hh - 8)])
            p.L([(x - 8, g), (x, g - 26), (x + 8, g)], 1.6)
            p.hatch([(x, g - hh), (x + ww / 2, g), (x, g)], 5, -1.0, 0.9)
        # ognisko
        p.L([(cx - 4, g), (cx + 30, g - 12)], 2.0); p.L([(cx + 30, g), (cx - 4, g - 12)], 2.0)
        p.L([(cx + 13, g - 14), (cx + 6, g - 30), (cx + 14, g - 44), (cx + 20, g - 28), (cx + 13, g - 14)], 1.6)
        p.L([(cx + 14, g - 52), (cx + 20, g - 70), (cx + 12, g - 90)], 1.0)
    elif kind == 'hideout':
        # wylot jaskini w skale, drzewa, wbita wlocznia z czaszka
        p.L([(40, g)] + [(cx + 300 * math.cos(t) * 0.9, g - 130 * math.sin(t)) for t in np.linspace(math.pi, 0, 30)] + [(w - 40, g)], 2.4)
        p.L([(cx - 70, g)] + [(cx + 70 * math.cos(t), g - 80 * math.sin(t)) for t in np.linspace(math.pi, 0, 20)] + [(cx + 70, g)], 2.6)
        mouth = [(cx + 66 * math.cos(t), g - 76 * math.sin(t)) for t in np.linspace(0, math.pi, 20)]
        p.fill(mouth + [(cx - 66, g), (cx + 66, g)])
        p.hatch([(60, g), (cx - 80, g - 120), (cx - 80, g)], 7, -0.7, 0.9)
        p.hatch([(cx + 80, g - 120), (w - 60, g), (cx + 80, g)], 7, -0.7, 0.9)
        tree(p, 90, g, 90); tree(p, 690, g, 100); tree(p, 650, g, 70)
        p.L([(cx + 120, g), (cx + 140, g - 90)], 2.0)
        p.d.ellipse([(cx + 132) * 4, (g - 106) * 4, (cx + 150) * 4, (g - 88) * 4], outline=255, width=7)
    elif kind == 'arena':
        p.ground(g, 1.0, 13)
        # palisada lukiem, trybuna z daszkiem, skrzyzowane wlocznie z tarcza
        for k in range(0, 40):
            t = k / 39.0
            x = 40 + t * (w - 80)
            yb = g - 10 - 26 * math.sin(math.pi * t)
            p.L([(x, yb), (x, yb - 38)], 2.0)
            p.L([(x - 3, yb - 38), (x, yb - 46), (x + 3, yb - 38)], 1.4)
        p.poly([(cx - 110, g - 84), (cx + 110, g - 84), (cx + 120, g - 106), (cx - 120, g - 106)], 2.0)
        p.hatch([(cx - 110, g - 84), (cx + 110, g - 84), (cx + 120, g - 106), (cx - 120, g - 106)], 6, -1.1, 0.8)
        for sg in (-1, 1):
            p.L([(cx - sg * 90, g + 4), (cx + sg * 70, g - 150)], 3.0)
            tx, ty = cx + sg * 70, g - 150
            p.fill([(tx, ty - 8), (tx - sg * 4, ty + 10), (tx + sg * 10, ty + 6)])
        p.d.ellipse([(cx - 26) * 4, (g - 96) * 4, (cx + 26) * 4, (g - 44) * 4], outline=255, width=10)
        p.L([(cx, g - 92), (cx, g - 48)], 2.0); p.L([(cx - 22, g - 70), (cx + 22, g - 70)], 2.0)
    elif kind == 'port':
        for k in range(8):
            y = g - 20 + k * 6
            p.L([(x, y + 2.2 * math.sin(x / 17.0 + k)) for x in range(20, w - 20, 6)], 1.0)
        # molo z palami, statek z zaglem
        p.L([(40, g - 30), (300, g - 30)], 2.4)
        for x in range(50, 300, 36):
            p.L([(x, g - 30), (x, g + 10)], 2.2)
        sx = 520
        p.L([(sx - 120, g - 30), (sx - 100, g - 6), (sx + 100, g - 6), (sx + 130, g - 34)], 2.4)
        p.hatch([(sx - 118, g - 28), (sx - 100, g - 8), (sx + 100, g - 8), (sx + 126, g - 30)], 5, -0.4, 0.9)
        p.L([(sx, g - 30), (sx, g - 160)], 2.4)
        p.poly([(sx + 6, g - 150), (sx + 80, g - 120), (sx + 74, g - 50), (sx + 6, g - 44)], 2.0)
        p.hatch([(sx + 6, g - 150), (sx + 80, g - 120), (sx + 74, g - 50), (sx + 6, g - 44)], 8, -1.4, 0.8)
        p.fill([(sx, g - 166), (sx + 26, g - 160), (sx, g - 154)])
        # kotwica na molo
        ax = 150
        p.L([(ax, g - 92), (ax, g - 40)], 3.0)
        p.d.ellipse([(ax - 8) * 4, (g - 108) * 4, (ax + 8) * 4, (g - 92) * 4], outline=255, width=8)
        p.L([(ax - 20, g - 82), (ax + 20, g - 82)], 2.6)
        p.L([(ax - 26, g - 56), (ax - 18, g - 44), (ax, g - 40), (ax + 18, g - 44), (ax + 26, g - 56)], 2.6)
    return p.render(len(kind) * 7 + 1)


def esc_arrow(w=40, h=52):
    """299r5 (R4-73: strzalki Game Tips 'ciemne kwadraty'): mosiezny grot 20 x 26 j. (4K: 40 x 52 px) - bez plakietki, z cieniem kontaktowym."""
    def fn(d, s):
        d.polygon([(6 * s, 4 * s), ((w - 5) * s, h / 2 * s), (6 * s, (h - 4) * s), (15 * s, h / 2 * s)], fill=255)
    return C.contact(brass_fill(C.mk(w, h, fn), 12), 1, 2, 2, 0.55)


# ---------------------------------------------------------------- zapis

ENGR = ('village', 'castle', 'town', 'dungeon', 'tavern', 'keep', 'camp', 'hideout', 'arena', 'port', 'barracks', 'wait')


def build():
    os.makedirs(OUT, exist_ok=True)
    man = {'version': 1, 'ppu': PPU, 'images': {}}

    def add(name, img, gw, gh, nine=None, note=''):
        path = os.path.join(OUT, name + '.png')
        C.save_png(img, path)
        h, w = img.shape[:2]
        e = {'file': name + '.png', 'w': w, 'h': h, 'game_w': gw, 'game_h': gh, 'desc': note}
        if nine:
            e['nine'] = list(nine)
        with open(path, 'rb') as f:
            e['md5'] = hashlib.md5(f.read()).hexdigest()
        man['images'][name] = e
        return path

    n = FRAME_N
    add('card_frame', card_frame(n), n / PPU, n / PPU, (CORNER, CORNER, CORNER, CORNER),
        'R4-68: rama karty = wspolna rama B (rama_b jak 624) - zelazo 11 j. + mosiadz 3 j., kute naroza-okucia L 56 j. z guzem; srodek przezroczysty (pergamin sheet_fill4k pod rama)')
    sh = card_shadow()
    add('card_shadow', sh, sh.shape[1] / PPU, sh.shape[0] / PPU, (104, 104, 104, 104), 'R3-70: cien karty 0/6 j., blur 18 j., alfa 0,55; pad 36 j.')
    add('scroll_track', scroll_track(), 10, 80, (0, 0, 18, 18), 'R3-71: suwak B - zelazny rowek z mosieznymi okuciami (9-slice pionowy)')
    add('scroll_knob', scroll_knob(), 16, 32, None, 'R3-71: mosiezna galka suwaka')
    for k in ('bank', 'qohor', 'crown'):
        add('emblem_' + k, emblem(k), 55, 67, None, 'R3-69: znak w kartuszu - ' + k)
    for k in ENGR:
        add('engr_' + k, engraving(k), GW / PPU, GH / PPU, None, 'R3-76 (recenzja r4): rycina miedziorytu - atrament z alfa na pergamin karty - ' + k)
    add('esc_arrow', esc_arrow(), 20, 26, None, 'R4-73: mosiezny grot strzalki Esc 20 x 26 j. bez plakietki')
    mp = os.path.join(OUT, 'manifest.json')
    with open(mp, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(man, f, indent=1, sort_keys=True)
    return sorted(os.path.join(OUT, m['file']) for m in man['images'].values()) + [mp]


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    for p in build():
        print(p, os.path.getsize(p))
