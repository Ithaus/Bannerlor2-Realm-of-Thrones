# -*- coding: utf-8 -*-
"""299-globalna: rysowanie pojedynczych sprite'ow stylu B (oprawa: ramy, plotna, przyciski, zakladki, suwaki, wiersze, podzialki).

Kazda funkcja dostaje rozmiar REGIONU w atlasie (px) i parametry, zwraca RGBA float (h, w, 4). Rysowanie w 2x i zmniejszenie
(SS) - gladkie krawedzie. Ramy 9-slice: grubosc ramy = brzeg 9-slice (border), wnetrze przezroczyste.
"""
import math

import numpy as np

from matb import (hexc, rgba, over, put, mixc, band01, litf, gblur, fnoise, shift, down, brass, iron, iron_grade, leather,
                  leather_plain, lacquer, sdf_rrect, sdf_poly, oct_pts, circle_sdf, bevel_rim, rivet, glyph_mask, emboss_glyph,
                  drop_shadow)

SS = 2
_rivet = rivet
LEATHER = '#3a2416'        # srodek skory tla (#140b06 / #45291a / #8a6040)
LEATHER_ROW = '#2f1d12'
LEATHER_SEL = '#5a3a22'


def _fin(img):
    return np.clip(down(img, SS), 0, 1).astype(np.float32)


def _state_tone(col, state):
    if state == 'hover':
        return col * 1.08
    if state == 'pressed':
        return col * 0.90
    if state == 'disabled':
        g = col.mean(-1, keepdims=True)
        return (col * 0.4 + g * 0.6) * 0.8
    return col


# ---------------------------------------------------------------- ramy 9-slice (srodek przezroczysty)
def frame(w, h, border, style='iron', seed=1, radius=None):
    W, H, B = w * SS, h * SS, border * SS
    r = (radius if radius is not None else min(4.0, border / 4.0)) * SS
    d, nx, ny = sdf_rrect(W, H, r)
    if border <= 12:
        iw, lw = 0.45 * B, 0.30 * B
    else:
        iw, lw = 0.52 * B, max(2.0 * SS, 0.15 * B)
    m0 = 0.0
    if style == 'brass':
        outer = brass(H, W, seed=seed)
        outer = bevel_rim(outer, d, nx, ny, 0.8 * SS, max(1.5 * SS, 0.25 * iw), rim='brass')
    else:
        outer = iron_grade(iron(H, W, seed=seed, base='#221e1a', S=SS * 0.8))
        # listwa wypukla: jasniej od strony swiatla na zewnetrznej krawedzi
        outer = bevel_rim(outer, d, nx, ny, 0.8 * SS, max(1.5 * SS, 0.30 * iw), rim='iron', hi=0.35)
        t = (np.arange(H, dtype=np.float32) / max(1, H - 1))[:, None, None]
        outer = outer * (1.05 - 0.14 * t)
    br = brass(H, W, seed=seed + 7, level=0.95)
    # listwa mosiezna: pasmo iw..iw+lw, faza od wnetrza
    d2 = d - iw
    br = bevel_rim(br, d2, -nx, -ny, 0.5 * SS, max(1.0 * SS, 0.35 * lw), rim='brass', hi=0.45, lo=0.6)
    col = np.where((d < iw)[..., None], outer, br)
    groove = band01(d, iw - 0.6 * SS, iw + 0.6 * SS)
    col = mixc(col, '#120c06', groove * 0.85)
    inner_edge = band01(d, iw + lw - 0.6 * SS, iw + lw + 0.6 * SS)
    col = mixc(col, '#1a1208', inner_edge * 0.8)
    A = np.clip(d - m0 + 0.5, 0, 1) * np.clip(iw + lw - d + 0.5, 0, 1)
    img = rgba(col, A)
    # cien wewnetrzny na tresc (6-7 px w makiecie; tu reszta brzegu), mocniej u gory i z lewej
    sh_w = max(1.0, B - iw - lw)
    sh = np.clip(1 - (d - iw - lw) / sh_w, 0, 1) * (d >= iw + lw) * (d <= B)
    sh = sh ** 1.6 * (0.55 + 0.25 * np.clip(-ny - nx, 0, 1))
    img = over(rgba(np.broadcast_to(hexc('#0a0604'), (H, W, 3)).astype(np.float32), sh), img)
    # nity w narozach ramy zelaznej (naroza nie sa rozciagane)
    if style == 'iron' and border >= 18:
        D = int(max(6, min(iw * 0.62, 10 * SS)))
        off = int(iw / 2 + r * 0.3)
        rv = rivet(D, 'iron', seed)
        for (x, y) in ((off, off), (W - off, off), (off, H - off), (W - off, H - off)):
            img = put(img, drop_shadow(rv, SS, SS, SS, 0.6), int(x - D / 2), int(y - D / 2))
    return _fin(img)


# ---------------------------------------------------------------- plotna (skora z krata)
def canvas(w, h, seed=11, scale=1.0, vign=0.35, recess=False, alpha=1.0, frame_px=0, cell_px=None):
    W, H = w * SS, h * SS
    if cell_px is None:
        cell_px = 108.0 * scale
    cw = cell_px * SS
    col = leather(H, W, seed=seed, cell=(cw, cw * 2 / 3), base=LEATHER, ox=W / 2.0, oy=H / 3.0,
                  deep=1.0)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    ex = np.minimum(xx, W - 1 - xx) / max(1.0, W * 0.22)
    ey = np.minimum(yy, H - 1 - yy) / max(1.0, H * 0.22)
    v = np.clip(np.minimum(ex, ey), 0, 1)
    col = col * (1 - vign * (1 - v) ** 2)[..., None]
    if recess:
        top = np.clip(1 - yy / (14 * SS * scale + 1), 0, 1) ** 2
        left = np.clip(1 - xx / (10 * SS * scale + 1), 0, 1) ** 2
        col = col * (1 - 0.45 * np.maximum(top, left))[..., None] * 0.92
    img = rgba(col, np.full((H, W), alpha, np.float32))
    if frame_px > 0:
        fr = frame(w, h, frame_px, 'iron', seed=seed + 3)
        out = _fin(img)
        return over(out, fr)
    return _fin(img)


def overlay_grain(w, h, seed=3):
    """Zamiast stone_texture_overlay/continuous (nakladka CoverWithTexture na ramach): jasne, prawie neutralne ziarno skory,
    zeby nakladka nie przyciemniala i nie barwila mosiadzu."""
    f = 0.93 + 0.035 * fnoise(h, w, 1.0, seed) + 0.03 * fnoise(h, w, 18, seed + 1)
    col = np.dstack([f * 255, f * 250, f * 240]).astype(np.float32)
    return np.clip(rgba(col, np.ones((h, w), np.float32)), 0, 1)


# ---------------------------------------------------------------- plyty (przyciski)
def plate(w, h, field='leather', shape='oct', state='normal', seed=21, rim_px=3.0, corner=None, seal=False, nail=True,
          pad=1.0):
    W, H = w * SS, h * SS
    p = pad * SS
    if shape == 'oct':
        c = (corner if corner is not None else min(h * 0.28, 16)) * SS
        d, nx, ny = sdf_poly(W, H, oct_pts(W, H, c, inset=p))
    else:
        rr = (corner if corner is not None else min(6.0, h / 5.0)) * SS
        d, nx, ny = sdf_rrect(W, H, rr, inset=p)
    A = np.clip(d + 0.5, 0, 1)
    rw = rim_px * SS
    if field == 'leather':
        fc = leather_plain(H, W, seed, base='#4a2e1c')
        t = (np.arange(H, dtype=np.float32) / max(1, H - 1))[:, None, None]
        fc = fc * (1.10 - 0.22 * t)
    elif field == 'iron':
        fc = iron_grade(iron(H, W, seed, base='#2e2a26', S=SS * 0.8))
        t = (np.arange(H, dtype=np.float32) / max(1, H - 1))[:, None, None]
        fc = fc * (1.12 - 0.26 * t)
    elif field == 'red':
        fc = lacquer(H, W, seed)
    else:
        fc = leather_plain(H, W, seed, base='#4a2e1c')
    fc = _state_tone(fc, state)
    # ciemniejsze brzegi pola
    di = np.clip(d - rw, 0, None)
    fc = fc * (1 - 0.28 * np.exp(-di / (5.0 * SS)))[..., None]
    br = brass(H, W, seed=seed + 3, level=1.08 if state == 'hover' else (0.9 if state == 'pressed' else 1.0))
    if state == 'disabled':
        g = br.mean(-1, keepdims=True)
        br = (br * 0.4 + g * 0.6) * 0.8
    rimc = bevel_rim(br, d, nx, ny, 0.7 * SS, rw - 0.7 * SS, rim='brass')
    col = np.where((d < rw)[..., None], rimc, fc)
    # rowek miedzy faza a polem + cien wewnetrzny u gory pola
    col = mixc(col, '#140c06', band01(d, rw - 0.4 * SS, rw + 0.8 * SS) * 0.8)
    inner = np.clip(1 - (d - rw) / (3.0 * SS), 0, 1) * (d >= rw) * np.clip(-ny, 0, 1)
    col = mixc(col, '#0a0604', inner * 0.45)
    img = rgba(col, A)
    if nail and h >= 30:
        D = int(max(6, min(h * 0.16, 9)) * SS)
        cy = H // 2
        for cx in (int(rw + (corner if corner is not None else min(h * 0.28, 16)) * SS * 0.55 + D * 0.3),
                   int(W - rw - (corner if corner is not None else min(h * 0.28, 16)) * SS * 0.55 - D * 0.3)):
            img = put(img, drop_shadow(rivet(D, 'brass', seed), SS, SS, SS, 0.5), cx - D // 2, cy - D // 2)
    if seal:
        img = put(img, wax_seal(int(H * 0.86), seed + 5), int(rw * 0.2), int(H * 0.07))
    return _fin(img)


def wax_seal(D, seed=41):
    d, nx, ny = circle_sdf(D)
    # nieregularny brzeg z wylewem w dol
    yy, xx = np.mgrid[0:D, 0:D].astype(np.float32)
    ang = np.arctan2(yy - D / 2, xx - D / 2)
    wob = (0.04 * np.sin(5 * ang + seed) + 0.03 * np.sin(9 * ang + 2 * seed)) * D / 2 + 0.05 * D * np.clip(np.sin(ang), 0, 1)
    dd = d + wob
    A = np.clip(dd + 0.5, 0, 1)
    col = lacquer(D, D, seed, top='#8a1a14', bot='#4a0c08')
    l = litf(nx, ny)
    rimb = np.clip(1 - dd / (0.16 * D), 0, 1)
    col = mixc(col, '#e2705a', np.clip(l, 0, 1) * rimb * 0.45)
    col = mixc(col, '#2a0504', np.clip(-l, 0, 1) * rimb * 0.7)
    # odcisk: korona (wglebiona) - cien wewnetrzny gora-lewo, jasny brzeg dol-prawo
    m = np.zeros((D, D), np.float32)
    k = D / 100.0
    from PIL import Image, ImageDraw
    im = Image.new('L', (D * 2, D * 2), 0)
    dr = ImageDraw.Draw(im)
    s = 2 * k
    pts = [(30, 62), (30, 40), (40, 50), (50, 32), (60, 50), (70, 40), (70, 62)]
    dr.polygon([(x * s, y * s) for x, y in pts], fill=255)
    m = np.asarray(im.resize((D, D), Image.LANCZOS), np.float32) / 255.0
    lo = np.clip(shift(m, 1, 1) - m, 0, 1)
    hi = np.clip(m - shift(m, 1, 1), 0, 1)
    col = col * (1 - 0.30 * m)[..., None]
    col = mixc(col, '#1a0302', hi * 0.6)
    col = mixc(col, '#e88a70', lo * 0.5)
    img = rgba(col, A)
    return drop_shadow(img, max(1, D // 40), max(1, D // 30), max(1, D // 40), 0.5)


# ---------------------------------------------------------------- medaliony (zamkniecie, strzalki, rozwin)
def medal(w, h, glyph, state='normal', seed=31, field='iron', ring=0.13):
    W, H = w * SS, h * SS
    D = min(W, H)
    d, nx, ny = circle_sdf(D, R=D / 2.0 - 1.0 * SS)
    A = np.clip(d + 0.5, 0, 1)
    rw = max(2.0 * SS, ring * D)
    br = brass(D, D, seed=seed, level=1.1 if state == 'hover' else (0.88 if state == 'pressed' else 1.0))
    if state == 'disabled':
        g = br.mean(-1, keepdims=True)
        br = (br * 0.4 + g * 0.6) * 0.75
    rimc = bevel_rim(br, d, nx, ny, 0.6 * SS, rw * 0.6, rim='brass')
    if field == 'iron':
        fc = iron_grade(iron(D, D, seed + 1, base='#25221f', S=SS * 0.7))
    else:
        fc = leather_plain(D, D, seed + 1, base='#3a2416')
    fc = _state_tone(fc, state)
    di = np.clip(d - rw, 0, None)
    fc = fc * (1 - 0.35 * np.exp(-di / (0.08 * D)))[..., None]
    col = np.where((d < rw)[..., None], rimc, fc)
    col = mixc(col, '#0e0904', band01(d, rw - 0.5 * SS, rw + 0.8 * SS) * 0.85)
    img = rgba(col, A)
    if glyph:
        gm = glyph_mask(glyph, D)
        gm = gm * np.clip((d - rw) / (0.5 * SS), 0, 1)
        if state == 'pressed':
            gm = shift(gm, 0, SS)
        img = emboss_glyph(img, gm, depth=SS)
    out = np.zeros((H, W, 4), np.float32)
    out = put(out, img, (W - D) // 2, (H - D) // 2)
    return _fin(out)


def glyph_only(w, h, glyph, state='normal', seed=5):
    """Sama mosiezna strzalka (bez medalionu) - dla malych strzalek barwionych w pedzlach (kolor bialy - bez zmian)."""
    W, H = w * SS, h * SS
    D = min(W, H)
    gm = glyph_mask(glyph, D, zoom=1.55)
    img = np.zeros((D, D, 4), np.float32)
    img = emboss_glyph(img, gm, depth=SS)
    if state == 'disabled':
        g = img[..., :3].mean(-1, keepdims=True)
        img[..., :3] = (img[..., :3] * 0.3 + g * 0.7) * 0.7
        img[..., 3] *= 0.6
    out = np.zeros((H, W, 4), np.float32)
    out = put(out, drop_shadow(img, SS, SS, SS, 0.55), (W - D) // 2, (H - D) // 2)
    return _fin(out)


def check_box(w, h, full, seed=41):
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, 3 * SS, inset=2 * SS)
    A = np.clip(d + 0.5, 0, 1)
    rw = 2.5 * SS
    fc = leather_plain(H, W, seed, base='#22150c')
    fc = fc * (1 - 0.45 * np.clip(1 - (d - rw) / (5 * SS), 0, 1) * np.clip(-ny - nx * 0.5, 0, 1))[..., None]
    rimc = bevel_rim(brass(H, W, seed=seed), d, -nx, -ny, 0.6 * SS, rw - 0.6 * SS, rim='brass')
    col = np.where((d < rw)[..., None], rimc, fc)
    img = rgba(col, A)
    if full:
        gm = glyph_mask('check', int(min(W, H) * 0.78))
        tmp = np.zeros((H, W), np.float32)
        D2 = gm.shape[0]
        tmp[(H - D2) // 2:(H - D2) // 2 + D2, (W - D2) // 2:(W - D2) // 2 + D2] = gm
        img = emboss_glyph(img, tmp, depth=SS)
    return _fin(img)


# ---------------------------------------------------------------- zakladki
def tab(w, h, state='normal', seed=51, slant=False):
    W, H = w * SS, h * SS
    c = min(h * 0.30, 12) * SS
    pts = [(1 * SS, H - 1 * SS), (1 * SS, c), (c, 1 * SS), (W - c, 1 * SS), (W - 1 * SS, c), (W - 1 * SS, H - 1 * SS)]
    if slant:
        pts = [(1 * SS, H - 1 * SS), (H * 0.35, 1 * SS), (W - c, 1 * SS), (W - 1 * SS, c), (W - 1 * SS, H - 1 * SS)]
    d, nx, ny = sdf_poly(W, H, pts)
    A = np.clip(d + 0.5, 0, 1)
    sel = state == 'selected'
    rw = (3.0 if sel else 2.5) * SS
    if sel:
        fc = leather_plain(H, W, seed, base=LEATHER_SEL)
        t = (np.arange(H, dtype=np.float32) / max(1, H - 1))[:, None, None]
        fc = fc * (1.12 - 0.18 * t)
        br = brass(H, W, seed + 2, level=1.08)
    else:
        fc = leather_plain(H, W, seed, base='#2e1c11') * 0.95
        t = (np.arange(H, dtype=np.float32) / max(1, H - 1))[:, None, None]
        fc = fc * (1.08 - 0.12 * t)
        fc = _state_tone(fc, state)
        # obwodka zelazna z przygaszonym mosiadzem (runda 293-5: nieaktywne)
        br = iron_grade(iron(H, W, seed + 2, base='#3a342e', S=SS * 0.8))
        br = br * 0.8 + brass(H, W, seed + 2) * 0.2
    rimc = bevel_rim(br, d, nx, ny, 0.6 * SS, rw - 0.6 * SS, rim='brass' if sel else 'iron')
    col = np.where((d < rw)[..., None], rimc, fc)
    col = mixc(col, '#120a05', band01(d, rw - 0.4 * SS, rw + 0.8 * SS) * 0.8)
    if sel:
        # mosiezna listwa u dolu (grot pod listwa rysuje ekran - tu tylko listwa)
        yy = np.mgrid[0:H, 0:W][0].astype(np.float32)
        bar = (yy >= H - 4 * SS).astype(np.float32) * A
        col = np.where((bar > 0)[..., None], bevel_rim(brass(H, W, seed + 9, 1.1), H - 1 - yy, 0 * yy, 1 + 0 * yy, 0.5 * SS, 1.5 * SS), col)
    else:
        # nieaktywna 2 px nizej: przezroczysty pas u gory
        yy = np.mgrid[0:H, 0:W][0].astype(np.float32)
        A = A * np.clip(yy - 2 * SS + 0.5, 0, 1)
    img = rgba(col, A)
    return _fin(img)


# ---------------------------------------------------------------- wiersze list
def row(w, h, state='normal', seed=61, band=False, tone=1.0):
    W, H = w * SS, h * SS
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    if state == 'selected':
        fc = leather_plain(H, W, seed, base=LEATHER_SEL)
    elif state == 'locked':
        fc = leather_plain(H, W, seed, base='#241812')
        g = fc.mean(-1, keepdims=True)
        fc = fc * 0.7 + g * 0.3
    elif band:
        fc = leather_plain(H, W, seed, base='#26170e')
    else:
        fc = leather_plain(H, W, seed, base=LEATHER_ROW)
    t = (yy / max(1, H - 1))[..., None]
    fc = fc * (1.06 - 0.12 * t) * tone
    A = np.ones((H, W), np.float32) * (0.96 if state != 'selected' else 1.0)
    # linia 1 px u dolu wygaszana na koncach (separator wiersza)
    fade = np.clip(np.minimum(xx, W - 1 - xx) / (W * 0.12), 0, 1)
    line = band01(H - 1 - yy, 0.5 * SS, 1.5 * SS) * fade
    fc = mixc(fc, '#8a6a3a', line * (0.55 if not band else 0.85))
    fc = mixc(fc, '#0c0704', band01(H - 1 - yy, 1.5 * SS, 2.5 * SS) * fade * 0.6)
    if band:
        # naglowek grupy: mosiezna listwa dolna + cien od gory
        fc = fc * (1 - 0.25 * np.clip(1 - yy / (6 * SS), 0, 1))[..., None]
    if state == 'selected':
        br = brass(H, W, seed + 4, 1.05)
        bar = (xx < 6 * SS)
        fc = np.where(bar[..., None], bevel_rim(br, 6 * SS - xx, -1 + 0 * xx, 0 * xx, 0.4 * SS, 1.5 * SS), fc)
        rim = np.maximum(band01(yy, 0, 1 * SS), band01(H - 1 - yy, 0, 1 * SS))
        rim = np.maximum(rim, band01(W - 1 - xx, 0, 1 * SS))
        fc = mixc(fc, '#c9a45c', rim * 0.9)
    img = rgba(fc, A)
    return _fin(img)


def card(w, h, state='normal', seed=71, neutral=False):
    """Karta (wybor druzyny, karta umiejetnosci): skora z rama zelazna, zaznaczona - mosiezna."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, 4 * SS, inset=1 * SS)
    A = np.clip(d + 0.5, 0, 1)
    rw = 3.0 * SS
    fc = leather_plain(H, W, seed, base='#36221a' if state != 'selected' else '#4e3220')
    di = np.clip(d - rw, 0, None)
    fc = fc * (1 - 0.30 * np.exp(-di / (8 * SS)))[..., None]
    if state == 'selected':
        rimc = bevel_rim(brass(H, W, seed + 1, 1.08), d, nx, ny, 0.6 * SS, rw - 0.6 * SS, rim='brass')
    else:
        rimc = bevel_rim(iron_grade(iron(H, W, seed + 1, S=SS * 0.8)), d, nx, ny, 0.6 * SS, rw - 0.6 * SS, rim='iron')
    col = np.where((d < rw)[..., None], rimc, fc)
    img = rgba(col, A)
    return _fin(img)


def sel_ring(w, h, seed=73, glow=True):
    """Obwodka zaznaczenia (przezroczysty srodek): mosiadz 3 px + poswiata do srodka."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, 4 * SS, inset=1 * SS)
    rw = 3.0 * SS
    rimc = bevel_rim(brass(H, W, seed, 1.1), d, nx, ny, 0.6 * SS, rw - 0.6 * SS, rim='brass')
    A = np.clip(d + 0.5, 0, 1) * np.clip(rw - d + 0.5, 0, 1)
    img = rgba(rimc, A)
    if glow:
        gl = np.clip(1 - (d - rw) / (10 * SS), 0, 1) * (d >= rw)
        img = over(rgba(np.broadcast_to(hexc('#e8c070'), (H, W, 3)).astype(np.float32), gl ** 2 * 0.35), img)
    return _fin(img)


# ---------------------------------------------------------------- podzialki i paski
def divider_h(w, h, kind='double', seed=81, color=None, center=False):
    W, H = w * SS, h * SS
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    fade = np.clip(np.minimum(xx, W - 1 - xx) / max(1.0, W * 0.18), 0, 1) ** 1.3
    cy = (H - 1) / 2.0
    col = brass(H, W, seed, 1.05)
    if color:
        col = mixc(col, color, 0.4)
    a = np.zeros((H, W), np.float32)
    if kind == 'double' and H >= 6 * SS:
        g = 1.5 * SS
        a = np.maximum(band01(np.abs(yy - cy + g), -0.5, 0.6 * SS), band01(np.abs(yy - cy - g), -0.5, 0.6 * SS))
    else:
        a = band01(np.abs(yy - cy), -0.5, max(0.5 * SS, min(1.0 * SS, H / 4.0)))
    # ciemny rowek nad linia (grawerowana)
    dark = np.clip(shift(a, 0, -SS) - a, 0, 1)
    col = mixc(col, '#140c04', dark)
    a = np.clip(a + dark * 0.7, 0, 1) * fade
    img = rgba(col, a)
    if center and H >= 8 * SS:
        D = int(min(H * 0.9, 16 * SS))
        m = np.zeros((D, D), np.float32)
        c = D / 2.0
        yy2, xx2 = np.mgrid[0:D, 0:D].astype(np.float32) + 0.5
        m = np.clip(c - (np.abs(xx2 - c) + np.abs(yy2 - c)) + 0.5, 0, 1)
        rh = rgba(brass(D, D, seed + 3, 1.1), m)
        rh = emboss_glyph(np.zeros((D, D, 4), np.float32), m, depth=SS)
        img = put(img, drop_shadow(rh, SS, SS, SS, 0.5), (W - D) // 2, int(cy - D / 2))
    return _fin(img)


def divider_v(w, h, seed=83):
    W, H = w * SS, h * SS
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    fade = np.clip(np.minimum(yy, H - 1 - yy) / max(1.0, H * 0.15), 0, 1)
    col = brass(H, W, seed)
    col = np.where((xx < W / 2)[..., None], col * 0.55, col)
    return _fin(rgba(col, fade * 0.95))


def tip_bar(w, h, seed=91):
    """Gorna/dolna belka dymka: zelazo z mosiezna listwa."""
    W, H = w * SS, h * SS
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    col = iron_grade(iron(H, W, seed, S=SS * 0.8))
    col = col * (1.08 - 0.2 * (yy / max(1, H - 1)))[..., None]
    lt = band01(yy, H * 0.55, H * 0.55 + 1.5 * SS)
    col = mixc(col, '#c9a45c', lt)
    return _fin(rgba(col, np.ones((H, W), np.float32)))


def header_plate(w, h, seed=95, field='leather'):
    """Naglowek (Clan\\header, header_policies, tooltip_title_base): pas skory z mosiezna obwodka, bez szwow."""
    return plate(w, h, field=field, shape='rrect', corner=4, seed=seed, rim_px=2.5, nail=False)


def groove(w, h, seed=101, horizontal=True):
    """Rowek suwaka: wglebienie w skorze, cien wewnetrzny u gory, jasna warga u dolu."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, min(H, W) * 0.35, inset=1 * SS)
    A = np.clip(d + 0.5, 0, 1)
    fc = leather_plain(H, W, seed, base='#1a0f08')
    sh = np.clip(1 - d / (min(H, W) * 0.35), 0, 1) * np.clip(-ny, 0, 1)
    fc = fc * (1 - 0.5 * sh)[..., None]
    lip = band01(d, 0, 1.0 * SS) * np.clip(ny, 0, 1)
    fc = mixc(fc, '#8a6a3a', lip * 0.6)
    return _fin(rgba(fc, A))


def slider_frame(w, h, seed=103):
    """Rama suwaka (srodek przezroczysty): zelazna listwa z mosiezna faza."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, min(h * 0.4, 14) * SS, inset=1 * SS)
    rw = max(3.0, h * 0.12) * SS
    col = iron_grade(iron(H, W, seed, S=SS * 0.8))
    col = bevel_rim(col, d, nx, ny, 0.6 * SS, rw * 0.5, rim='iron')
    col = mixc(col, '#b08a48', band01(d, rw * 0.7, rw) * 0.9)
    A = np.clip(d + 0.5, 0, 1) * np.clip(rw - d + 0.5, 0, 1)
    return _fin(rgba(col, A))


def slider_fill(w, h, seed=105):
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, min(H, W) * 0.35, inset=2 * SS)
    A = np.clip(d + 0.5, 0, 1)
    col = brass(H, W, seed, 1.0)
    col = bevel_rim(col, d, nx, ny, 0.4 * SS, 1.5 * SS, rim='brass')
    return _fin(rgba(col, A))


def knob(w, h, state='normal', seed=107, rivet_=True, rivet=None):
    if rivet is not None:
        rivet_ = rivet
    """Galka suwaka: zelazo z mosiezna obwodka i nitem."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, min(W, H) * 0.3, inset=1.5 * SS)
    A = np.clip(d + 0.5, 0, 1)
    rw = 2.5 * SS
    fc = iron_grade(iron(H, W, seed, base='#34302b', S=SS * 0.8))
    t = (np.arange(H, dtype=np.float32) / max(1, H - 1))[:, None, None]
    fc = _state_tone(fc * (1.15 - 0.3 * t), state)
    rimc = bevel_rim(brass(H, W, seed + 1, 1.08 if state == 'hover' else 1.0), d, nx, ny, 0.6 * SS, rw - 0.6 * SS, rim='brass')
    col = np.where((d < rw)[..., None], rimc, fc)
    img = rgba(col, A)
    D = int(min(W, H) * 0.32)
    if rivet_ and D >= 4:
        img = put(img, _rivet(D, 'brass', seed), (W - D) // 2, (H - D) // 2)
    return _fin(drop_shadow(img, SS, SS, SS, 0.4))


def hinge(w, h, seed=109):
    """Zawiasy menu gry (pionowy pas): kuta tasma zelazna z nitami."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, 3 * SS, inset=W * 0.18)
    A = np.clip(d + 0.5, 0, 1)
    col = iron_grade(iron(H, W, seed, S=SS * 0.8))
    col = bevel_rim(col, d, nx, ny, 0.6 * SS, 2 * SS, rim='iron')
    img = rgba(col, A)
    D = int(W * 0.40)
    for k in range(6):
        y = int(H * (0.08 + 0.168 * k))
        img = put(img, drop_shadow(rivet(D, 'iron', seed + k), SS, SS, SS, 0.5), (W - D) // 2, y)
    return _fin(img)


def input_well(w, h, seed=111, rim='iron'):
    """Pole wpisu / wneka: ciemne wglebienie z cieniem wewnetrznym, cienka obwodka."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, 3 * SS, inset=1 * SS)
    A = np.clip(d + 0.5, 0, 1)
    rw = 2.0 * SS
    fc = leather_plain(H, W, seed, base='#1c110a')
    sh = np.clip(1 - (d - rw) / (6 * SS), 0, 1) * np.clip(-ny - nx * 0.6, 0, 1)
    fc = fc * (1 - 0.5 * sh)[..., None]
    if rim == 'brass':
        rimc = bevel_rim(brass(H, W, seed + 1), d, -nx, -ny, 0.5 * SS, rw - 0.5 * SS, rim='brass')
    else:
        rimc = bevel_rim(iron_grade(iron(H, W, seed + 1, S=SS * 0.8)), d, -nx, -ny, 0.5 * SS, rw - 0.5 * SS, rim='iron')
    col = np.where((d < rw)[..., None], rimc, fc)
    return _fin(rgba(col, A))


def neutral_round(w, h, border, seed=121, ring=False, fill=0.86):
    """Neutralna (szara) wersja sprite'ow barwionych kolorem w prefabach (rounded_canvas_9, rounded_frame_9, card_canvas_default_9):
    jasna szarosc z faktura skory i lekka faza - kolor nadaje pedzel/prefab jak w grze."""
    W, H, B = w * SS, h * SS, border * SS
    d, nx, ny = sdf_rrect(W, H, max(2.0, border * 0.8) * SS, inset=0.5 * SS)
    A = np.clip(d + 0.5, 0, 1)
    f = fill * (1 + 0.03 * fnoise(H, W, 1.0, seed))
    col = np.dstack([f * 255, f * 255, f * 255]).astype(np.float32)
    l = litf(nx, ny)
    bm = band01(d, 0, max(1.5 * SS, 0.35 * B))
    col = col * (1 + 0.12 * (l * bm))[..., None]
    if ring:
        A = A * np.clip(max(2.0 * SS, 0.6 * B) - d + 0.5, 0, 1)
    return _fin(rgba(col, A))
