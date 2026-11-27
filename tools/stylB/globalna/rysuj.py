# -*- coding: utf-8 -*-
"""299-globalna: rysowanie pojedynczych sprite'ow stylu B (oprawa: ramy, plotna, przyciski, zakladki, suwaki, wiersze, podzialki).

Kazda funkcja dostaje rozmiar REGIONU w atlasie (px) i parametry, zwraca RGBA float (h, w, 4). Rysowanie w 2x i zmniejszenie
(SS) - gladkie krawedzie. Ramy 9-slice: grubosc ramy = brzeg 9-slice (border), wnetrze przezroczyste.
"""
import math

import numpy as np

from matb import (hexc, rgba, over, put, mixc, band01, litf, gblur, fnoise, shift, down, brass, iron, iron_grade, leather,
                  leather_plain, lacquer, sdf_rrect, sdf_poly, oct_pts, circle_sdf, bevel_rim, rivet, glyph_mask, emboss_glyph,
                  drop_shadow, parchment_b)

SS = 2              # wewnetrzne px na 1 px gry (supersampling x2 * K)
K = 1               # 299r1b: skala wyniku (px tekstury na 1 px gry) - K=2 dla sprite'ow 9-slice (arkusze 2x, ostro w 4K)
_rivet = rivet


def set_k(k):
    """299r1b: rysowanie w K-krotnej rozdzielczosci wyniku przy tych samych wymiarach w px gry (stale w px gry * SS dzialaja
    bez zmian, ziarno i krawedzie liczone w pelnej rozdzielczosci 4K - bez powiekszania)."""
    global SS, K
    K = int(k)
    SS = 2 * K
LEATHER = '#3a2416'        # srodek skory tla (#140b06 / #45291a / #8a6040)
LEATHER_ROW = '#2f1d12'
LEATHER_SEL = '#5a3a22'


def _fin(img):
    return np.clip(down(img, 2), 0, 1).astype(np.float32)   # wynik = K px na 1 px gry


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
def frame(w, h, border, style='iron', seed=1, radius=None, caps=None):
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
        outer = iron_grade(iron(H, W, seed=seed, base='#2c2c30', S=SS * 0.8))
        # 299 recenzja: ciezar zelaza - kuta faktura mocniej, blik na zewnetrznej fazie, rowek srodkiem pasa
        outer = outer * (1 + 0.10 * np.clip(fnoise(H, W, 3.0 * SS, seed + 31), -1.5, 1.5))[..., None]
        outer = bevel_rim(outer, d, nx, ny, 0.8 * SS, max(2.0 * SS, 0.34 * iw), rim='iron', hi=0.75, lo=0.9)
        outer = mixc(outer, '#0c0c0e', band01(d, iw * 0.55 - 0.5 * SS, iw * 0.55 + 0.5 * SS) * 0.55)
        outer = mixc(outer, '#6a6a70', band01(d, iw * 0.55 + 0.5 * SS, iw * 0.55 + 1.3 * SS) * 0.35)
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
    # kute naroza (plyta zelazna na rogu przykrywa listwe) + nit; naroza 9-slice nie sa rozciagane
    # 299r2: caps=True - kute naroza z nitem takze na cienszych ramach (portrety BK, slick)
    if style == 'iron' and (border >= 18 if caps is None else caps):
        Sc = int(min(B, W // 2, H // 2) * 0.96)
        cd, cnx, cny = sdf_rrect(Sc, Sc, 2.5 * SS, inset=0.5 * SS)
        cc = iron_grade(iron(Sc, Sc, seed=seed + 41, base='#34343a', S=SS * 0.8))
        cc = bevel_rim(cc, cd, cnx, cny, 0.6 * SS, 1.8 * SS, rim='iron', hi=0.8, lo=0.9)
        cap = rgba(cc, np.clip(cd + 0.5, 0, 1))
        D = int(max(6, min(Sc * 0.42, 11 * SS)))
        cap = put(cap, drop_shadow(rivet(D, 'iron', seed), SS, SS, SS, 0.6), (Sc - D) // 2, (Sc - D) // 2)
        for (x, y) in ((0, 0), (W - Sc, 0), (0, H - Sc), (W - Sc, H - Sc)):
            img = put(img, cap, x, y)
    return _fin(img)


# ---------------------------------------------------------------- plotna (skora z krata)
def canvas(w, h, seed=11, scale=1.0, vign=0.35, recess=False, alpha=1.0, frame_px=0, cell_px=None, deep=0.9, studs=True, band=None):
    """Plotno popupu. 299r3 (R2-5): pod trescia GLADKA ciemna skora (bez kraty i cwiekow); pikowka z cwiekami tylko w pasie brzegowym
    szerokosci 'band' (px regionu, domyslnie 0.6 rombu - pas wolny od tresci), cwieki co drugie skrzyzowanie i ciemniejsze.
    band=0 - cale plotno gladkie (plyta Esc)."""
    W, H = w * SS, h * SS
    if cell_px is None:
        cell_px = 108.0 * scale
    cw = cell_px * SS
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    bw = (0.6 * cell_px if band is None else band) * SS
    smooth = leather_plain(H, W, seed + 5, base=LEATHER)
    # lekka faktura duzej skali (plat skory, nie plaski kolor)
    smooth = smooth * (1 + 0.035 * fnoise(H, W, max(8.0, min(H, W) / 5.0), seed + 6))[..., None]
    if bw > 0:
        col = leather(H, W, seed=seed, cell=(cw, cw * 2 / 3), base=LEATHER, ox=W / 2.0, oy=H / 3.0, deep=deep)
        if studs:
            col = _studs(col, xx, yy, cw, cw * 2 / 3, W / 2.0, H / 3.0, sparse=True)
        de = np.minimum(np.minimum(xx, W - 1 - xx), np.minimum(yy, H - 1 - yy))
        m = np.clip((bw - de) / max(1.0, 0.35 * bw), 0, 1)
        m = m * m * (3 - 2 * m)
        col = col * m[..., None] + smooth * (1 - m)[..., None]
        # szew wzdluz granicy pasa (mosiezny rant pikowki przyciemniony)
        seam = band01(np.abs(de - bw * 0.82), -0.5, 0.7 * SS)
        col = mixc(col, '#140b06', seam * 0.6)
    else:
        col = smooth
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


def _studs(col, xx, yy, lcw, lch, ox, oy, sparse=False):
    """299r1b (recenzja: krata plaska): guzy na skrzyzowaniach pikowki (jak makieta B-krolestwo) - maly kopulkowy cwiek
    ciemnego mosiadzu z blikiem od lewej-gory i cieniem w prawo-dol; promien ok. 7% boku rombu."""
    u = (xx - ox) / lcw + (yy - oy) / lch
    v = (xx - ox) / lcw - (yy - oy) / lch
    # wypukla pikowka: kazdy romb jak poduszka (wysokosc cos*cos), swiatlo z lewej-gory
    fu, fv = u - np.floor(u) - 0.5, v - np.floor(v) - 0.5
    hu, hv = np.cos(np.pi * fu), np.cos(np.pi * fv)
    gu, gv = -np.pi * np.sin(np.pi * fu) * hv, -np.pi * np.sin(np.pi * fv) * hu
    m0 = min(lcw, lch)
    dhx = (gu + gv) / lcw * m0 / np.pi
    dhy = (gu - gv) / lch * m0 / np.pi
    shade = np.clip(-(0.6 * dhx + 0.8 * dhy), -1, 1)
    col = col * (0.90 + 0.10 * hu * hv + 0.13 * shade)[..., None]
    du, dv = u - np.round(u), v - np.round(v)
    px = (du + dv) * 0.5 * lcw
    py = (du - dv) * 0.5 * lch
    R = max(2.0, 0.055 * min(lcw, lch * 1.5))
    r = np.sqrt(px * px + py * py) / R
    m = np.clip((1 - r) * R + 0.5, 0, 1)
    if sparse:
        # 299r3 (R2-5): cwiek co drugie skrzyzowanie (50% rzadziej)
        par = (np.round(u) + np.round(v)) % 2 == 0
        m = m * par
    # cien pod guzem (przesuniety w prawo-dol)
    rs = np.sqrt((px - 0.35 * R) ** 2 + (py - 0.45 * R) ** 2) / (R * 1.25)
    sh = np.clip(1 - rs, 0, 1) ** 1.5
    if sparse:
        sh = sh * par
    col = col * (1 - 0.55 * sh * (1 - m))[..., None]
    z = np.sqrt(np.clip(1 - r * r, 0, 1))
    lit = np.clip(0.25 + 0.75 * ((-px / R) * 0.55 + (-py / R) * 0.65 + z * 0.55), 0, 1.4)
    stud = hexc('#5e4522' if not sparse else '#3e2c16')[None, None] * (0.45 + 0.95 * lit)[..., None]
    spec_ = np.clip(1 - np.sqrt((px / R + 0.35) ** 2 + (py / R + 0.4) ** 2) / 0.32, 0, 1) ** 2
    stud = mixc(stud, '#e6cc8a', spec_ * (0.55 if not sparse else 0.28))
    stud = mixc(stud, '#120a04', np.clip((r - 0.82) / 0.18, 0, 1) * 0.7)
    return col * (1 - m)[..., None] + stud * m[..., None]


def overlay_grain(w, h, seed=3):
    """Zamiast stone_texture_overlay/continuous (nakladka CoverWithTexture na ramach): jasne, prawie neutralne ziarno skory,
    zeby nakladka nie przyciemniala i nie barwila mosiadzu."""
    # bezszwowo: gra kafelkuje CALA teksture (BrushRenderer: overlaySprite.Texture, bez UV czesci) - szum okresowy
    def tile(sc, sd):
        yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
        r = np.random.RandomState(sd)
        acc = np.zeros((h, w), np.float32)
        kmax = max(2, int(min(w, h) / max(2.0, sc * 2)))
        for _ in range(24):
            kx, ky = r.randint(1, kmax + 1), r.randint(-kmax, kmax + 1)
            acc += np.cos(2 * np.pi * (kx * xx / w + ky * yy / h) + r.uniform(0, 6.283)) / (1 + 0.2 * (kx * kx + ky * ky) ** 0.5)
        return acc / (np.abs(acc).max() + 1e-6)
    f = 0.93 + 0.035 * tile(1.0, seed) + 0.03 * tile(18, seed + 1)
    col = np.dstack([f * 255, f * 250, f * 240]).astype(np.float32)
    return np.clip(rgba(col, np.ones((h, w), np.float32)), 0, 1)


# ---------------------------------------------------------------- plyty (przyciski)
def plate(w, h, field='leather', shape='oct', state='normal', seed=21, rim_px=3.0, corner=None, seal=False, nail=True,
          pad=1.0, level=1.0, rim='brass', rim_level=1.0, inner_line=False, field_level=1.0):
    """299r1: hierarchia przyciskow - glowny (field='iron', rim_level>1, inner_line): zelazo z jasnym mosiadzem; drugorzedny
    (field='dark', rim='bronze'): ciemna skora z ciemnym brazem; niszczacy (field='wax', rim='iron'): matowy wosk #8a1a14 bez jasnego konturu."""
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
    elif field == 'blackiron':
        # 299r3 (R2-3): glowny - czarne zelazo z cieplym odcieniem (szare pole wygladalo na wylaczone), mosiadz robi hierarchie
        fc = iron_grade(iron(H, W, seed, base='#221d18', S=SS * 0.8))
        fc = mixc(fc, '#2a1c10', np.full((H, W), 0.30, np.float32))
        t = (np.arange(H, dtype=np.float32) / max(1, H - 1))[:, None, None]
        fc = fc * (1.16 - 0.30 * t)
    elif field == 'forged':
        # 299r4 (R3-10): glowny - kute zelazo (chlodna czern z cieplym blikiem u gory), mosiadz #ead6a2 robi hierarchie;
        # wtorny = gladka skora (brazowa) - roznica materialu widoczna nawet bez czytania napisu
        fc = iron_grade(iron(H, W, seed, base='#262422', S=SS * 0.8))
        g = fc.mean(-1, keepdims=True)
        fc = g + (fc - g) * 0.5                          # mniej plam (zelazo, nie kamien)
        fc = fc * (1 + 0.025 * fnoise(H, W, 0.6 * SS, seed + 9, sy=6 * SS))[..., None]   # szczotkowanie poziome
        fc = mixc(fc, '#2a1c10', np.full((H, W), 0.18, np.float32))
        t = (np.arange(H, dtype=np.float32) / max(1, H - 1))[:, None, None]
        fc = fc * (1.22 - 0.40 * t)
        sheen = np.exp(-((np.arange(H, dtype=np.float32) / max(1, H - 1) - 0.22) / 0.10) ** 2)[:, None]
        fc = mixc(fc, '#6a5a44', np.broadcast_to(sheen, (H, W)) * 0.22)
    elif field == 'red':
        fc = lacquer(H, W, seed) * level         # Cancel: ciemna czerwien (level < 1)
    elif field == 'wax':
        # 299r1 (G3): matowy wosk #8a1a14 - bez lakierowego blysku, ziarno drobne
        t = (np.arange(H, dtype=np.float32) / max(1, H - 1))[:, None, None]
        fc = (hexc('#8a1a14')[None, None] * (1.04 - 0.20 * t)) * (1 + 0.035 * fnoise(H, W, 1.2 * SS, seed) + 0.03 * fnoise(H, W, 9 * SS, seed + 1))[..., None]
        fc = fc * level
    elif field == 'dark':
        fc = leather_plain(H, W, seed, base='#2c1b10')
        t = (np.arange(H, dtype=np.float32) / max(1, H - 1))[:, None, None]
        fc = fc * (1.08 - 0.18 * t)
    else:
        fc = leather_plain(H, W, seed, base='#4a2e1c')
    fc = _state_tone(fc * field_level, state)   # 299r1b: glowny jasniejsze pole (field_level > 1)
    # ciemniejsze brzegi pola
    di = np.clip(d - rw, 0, None)
    fc = fc * (1 - 0.28 * np.exp(-di / (5.0 * SS)))[..., None]
    lv = (1.08 if state == 'hover' else (0.9 if state == 'pressed' else 1.0)) * rim_level
    if rim == 'iron':
        br = iron_grade(iron(H, W, seed + 3, base='#3e3a35', S=SS * 0.8)) * lv
    elif rim == 'darkiron':
        # 299r3 (R2-3): niszczacy - rant ciemnego zelaza bez jasnej fazy (na zdjeciu byl bialy kontur)
        br = iron_grade(iron(H, W, seed + 3, base='#1c1a18', S=SS * 0.8)) * lv * 0.8
    elif rim == 'bronze':
        br = brass(H, W, seed=seed + 3, level=0.68 * lv)
    elif rim == 'pale':
        # 299r4 (R3-10): jasny mosiadz glownego - srodek pasa ok. #ead6a2
        br = mixc(brass(H, W, seed=seed + 3, level=1.18 * lv), '#ead6a2', np.full((H, W), 0.42, np.float32))
    else:
        br = brass(H, W, seed=seed + 3, level=lv)
    if state == 'disabled':
        g = br.mean(-1, keepdims=True)
        br = (br * 0.4 + g * 0.6) * 0.8
    rimc = bevel_rim(br, d, nx, ny, 0.7 * SS, rw - 0.7 * SS, rim='iron' if rim in ('iron', 'darkiron') else 'brass',
                     hi=0.18 if rim == 'darkiron' else 0.55, lo=0.85)
    col = np.where((d < rw)[..., None], rimc, fc)
    # rowek miedzy faza a polem + cien wewnetrzny u gory pola
    col = mixc(col, '#140c06', band01(d, rw - 0.4 * SS, rw + 0.8 * SS) * 0.8)
    inner = np.clip(1 - (d - rw) / (3.0 * SS), 0, 1) * (d >= rw) * np.clip(-ny, 0, 1)
    col = mixc(col, '#0a0604', inner * 0.45)
    if inner_line:
        # glowny: grawerowana mosiezna linia 2 px wewnatrz pola (odroznia od drugorzednego bez pieczeci)
        g0 = rw + 3.0 * SS
        col = mixc(col, '#d6b46a', band01(d, g0, g0 + 1.0 * SS) * 0.75)
        col = mixc(col, '#120a04', band01(d, g0 + 1.0 * SS, g0 + 2.0 * SS) * 0.6)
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
    """299r4 (R3-11): pole wyboru B - mosiezna ramka 2.5 px (jasna faza), wglebiona skora srednia (nie czarny kwadrat: na pergaminie
    i na ciemnej skorze widac obrys), ptaszek z mosiadzu z ciemnym cieniem."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, 3 * SS, inset=2 * SS)
    A = np.clip(d + 0.5, 0, 1)
    rw = 2.5 * SS
    fc = leather_plain(H, W, seed, base='#4a301c')
    fc = fc * (1 - 0.45 * np.clip(1 - (d - rw) / (5 * SS), 0, 1) * np.clip(-ny - nx * 0.5, 0, 1))[..., None]
    rimc = bevel_rim(brass(H, W, seed=seed, level=1.15), d, nx, ny, 0.6 * SS, rw - 0.6 * SS, rim='brass')
    col = np.where((d < rw)[..., None], rimc, fc)
    col = mixc(col, '#0e0804', band01(d, rw, rw + 1.0 * SS) * 0.8)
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
    sel = state == 'selected'
    top = (1 if sel else 1 + min(6.0, h * 0.12)) * SS          # fiszka nieaktywna stoi nizej (projekt pkt 8: aktywna o 6 px wyzsza)
    c = min(h * 0.26, 10) * SS
    pts = [(1 * SS, H + 4 * SS), (1 * SS, top + c), (c, top), (W - c, top), (W - 1 * SS, top + c), (W - 1 * SS, H + 4 * SS)]
    if slant:
        pts = [(1 * SS, H + 4 * SS), (H * 0.35, top), (W - c, top), (W - 1 * SS, top + c), (W - 1 * SS, H + 4 * SS)]
    d, nx, ny = sdf_poly(W, H, pts)
    A = np.clip(d + 0.5, 0, 1)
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
        # rant ciemnego brazu (runda 293: trzy poziomy metalu - nieaktywne zakladki w ciemnym brazie)
        br = brass(H, W, seed + 2, level=0.66)
    rimc = bevel_rim(br, d, nx, ny, 0.6 * SS, rw - 0.6 * SS, rim='brass', hi=0.45 if not sel else 0.55)
    # wypuklosc fiszki w pionie (+7% -> -8%), faza 3 px jasna gora-lewo / ciemna dol-prawo na polu
    tt = (np.arange(H, dtype=np.float32) / max(1, H - 1))[:, None, None]
    fc = fc * (1.07 - 0.15 * tt)
    lf = litf(nx, ny)
    fb = band01(d, rw, rw + 3.0 * SS)
    fc = mixc(fc, '#8a6440' if not sel else '#a07a50', fb * np.clip(lf, 0, 1) * 0.35)
    fc = mixc(fc, '#0e0804', fb * np.clip(-lf, 0, 1) * 0.5)
    col = np.where((d < rw)[..., None], rimc, fc)
    col = mixc(col, '#120a05', band01(d, rw - 0.4 * SS, rw + 0.8 * SS) * 0.8)
    if sel:
        # mosiezna listwa u dolu (grot pod listwa rysuje ekran - tu tylko listwa)
        yy = np.mgrid[0:H, 0:W][0].astype(np.float32)
        bar = (yy >= H - 4 * SS).astype(np.float32) * A
        col = np.where((bar > 0)[..., None], bevel_rim(brass(H, W, seed + 9, 1.1), H - 1 - yy, 0 * yy, 1 + 0 * yy, 0.5 * SS, 1.5 * SS), col)
    img = rgba(col, A)
    # okucia z nitem na scietych rogach (runda 293 pkt 30; ciemny mosiadz) - rogi nie sa rozciagane (9-slice poziomy)
    if h >= 28 and w >= 60:
        D = int(min(8.0, h * 0.18) * SS)
        fd = sdf_rrect(D, D, 1.5 * SS)[0]
        fit = drop_shadow(rgba(brass(D, D, seed + 5, 0.75 if not sel else 0.95), np.clip(fd + 0.5, 0, 1)), max(1, SS // 2), max(1, SS // 2), SS, 0.5)
        Dr = max(4, int(D * 0.5))
        fit = put(fit, rivet(Dr, 'brass', seed), (D - Dr) // 2, (D - Dr) // 2)
        ox = int(c * 0.30)
        for x in ((ox if not slant else int(H * 0.35 + ox)), int(W - ox - D)):
            img = put(img, fit, x, int(top + c * 0.30))
    return _fin(img)


# ---------------------------------------------------------------- wiersze list
def row(w, h, state='normal', seed=61, band=False, tone=1.0):
    W, H = w * SS, h * SS
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    if state == 'selected':
        fc = leather_plain(H, W, seed, base=LEATHER_SEL)
    elif state == 'ochre':
        fc = leather_plain(H, W, seed, base='#7a5826')      # 299r3 (R2-4): zaznaczenie ochra (jasny tekst > 4:1)
    elif state == 'mcmsel':
        fc = leather_plain(H, W, seed, base='#6a4a2a')      # 299r3 (R2-7): wybrany mod - jasna skora ochry
    elif state == 'mcmparch':
        # 299r3b (recenzja pkt 6): wybrany mod MCM - jasny pergamin B (ciemny napis daje GlobalSkin299.Ink, styl Selected)
        fc = parchment_b(H, W, seed) * 0.92
        fc = fc * (1 + 0.03 * fnoise(H, W, 0.8 * SS, seed + 3))[..., None]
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
    A = np.ones((H, W), np.float32) * (0.96 if state not in ('selected', 'mcmsel', 'mcmparch', 'ochre') else 1.0)
    # linia 1 px u dolu wygaszana na koncach (separator wiersza)
    fade = np.clip(np.minimum(xx, W - 1 - xx) / (W * 0.12), 0, 1)
    line = band01(H - 1 - yy, 0.5 * SS, 1.5 * SS) * fade
    fc = mixc(fc, '#8a6a3a', line * (0.55 if not band else 0.85))
    fc = mixc(fc, '#0c0704', band01(H - 1 - yy, 1.5 * SS, 2.5 * SS) * fade * 0.6)
    if band:
        # naglowek grupy: mosiezna listwa dolna + cien od gory
        fc = fc * (1 - 0.25 * np.clip(1 - yy / (6 * SS), 0, 1))[..., None]
    if state == 'mcmparch':
        # cien wewnetrzny u gory (pergamin wsuniety pod listwe)
        fc = fc * (1 - 0.18 * np.clip(1 - yy / (5 * SS), 0, 1))[..., None]
    if state in ('selected', 'mcmsel', 'mcmparch'):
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
def divider_h(w, h, kind='double', seed=81, color=None, center=False, neutral=False):
    W, H = w * SS, h * SS
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    fade = np.clip(np.minimum(xx, W - 1 - xx) / max(1.0, W * 0.18), 0, 1) ** 1.3
    cy = (H - 1) / 2.0
    col = brass(H, W, seed, 1.05)
    if color:
        col = mixc(col, color, 0.4)
    if neutral:
        # kolor nadaje pedzel (mnozenie: #CDA970 gry, #000000 cien, atrament 624) - linia jasna ciepla szarosc
        g = col.mean(-1, keepdims=True) / 176.0
        col = hexc('#f4ecdc')[None, None] * np.clip(0.85 + 0.15 * g, 0.7, 1.0)
    a = np.zeros((H, W), np.float32)
    if kind == 'double' and H >= 6 * SS:
        g = 1.5 * SS
        a = np.maximum(band01(np.abs(yy - cy + g), -0.5, 0.6 * SS), band01(np.abs(yy - cy - g), -0.5, 0.6 * SS))
    else:
        a = band01(np.abs(yy - cy), -0.5, max(0.5 * SS, min(1.0 * SS, H / 4.0)))
    # ciemny rowek nad linia (grawerowana)
    dark = np.clip(shift(a, 0, -SS) - a, 0, 1)
    col = mixc(col, '#140c04' if not neutral else '#202020', dark * (1.0 if not neutral else 0.6))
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


def brass_smooth(h, w, seed=0, level=1.0):
    """Mosiadz tabliczek bez plam (runda 29x: pole #b89650 -> #9c7a3a, szum <= 4%): gradient pionowy + szczotkowanie poziome."""
    t = (np.arange(h, dtype=np.float32) / max(1, h - 1))[:, None, None]
    col = hexc('#c8a45a')[None, None] * (1 - t) + hexc('#94723a')[None, None] * t
    col = col * (1 + 0.06 * np.exp(-((t - 0.15) / 0.10) ** 2))
    br = 0.025 * fnoise(h, w, max(8.0, w / 6), seed, 0.8) + 0.012 * fnoise(h, w, 2.0, seed + 1)
    return np.clip(col * (1 + br)[..., None] * level, 0, 255)


def header_plate(w, h, seed=95, level=0.5, shadow=True, line=True):
    """Tabliczka tytulu (projekt-291 runda 2: jedna tabliczka z mosiadzu 9-slice): pole z mosiadzu przyciemnionego do brazu
    (level 0.5 - jasny napis gry #E8CF8A/#F4E1C4 czytelny, kontrast ok. 4.5:1), obrys 2 px #2a1d0e, faza 3 px (#e8cf8a / #6b4f22),
    grawerowana linia 1 px wewnatrz, cien 5 px w prawo-dol (w regionie - konce 9-slice poziomego nie sa rozciagane)."""
    W, H = w * SS, h * SS
    sh = (min(5.0, h * 0.08) if shadow else 0.0) * SS
    pw, ph = int(W - sh), int(H - sh)
    d, nx, ny = sdf_rrect(pw, ph, min(4.0, h * 0.08) * SS, inset=0.5 * SS)
    A = np.clip(d + 0.5, 0, 1)
    fc = brass_smooth(ph, pw, seed=seed, level=level)
    rb = max(2.0, min(3.0, h * 0.06)) * SS
    col = mixc(fc, '#2a1d0e', np.clip(2.0 * SS - d + 0.5, 0, 1))
    l = litf(nx, ny)
    bm = band01(d, 2.0 * SS, 2.0 * SS + rb)
    col = mixc(col, '#e8cf8a', bm * np.clip(l, 0, 1) * 0.75)
    col = mixc(col, '#6b4f22', bm * np.clip(-l, 0, 1) * 0.9)
    if line and h >= 24:
        g = 2.0 * SS + rb + 3.0 * SS
        col = mixc(col, '#3e2c12', band01(d, g, g + 1.0 * SS) * 0.7)
        col = mixc(col, '#d8bc78', band01(d, g + 1.0 * SS, g + 2.0 * SS) * 0.35)
    img = rgba(col, A)
    out = np.zeros((H, W, 4), np.float32)
    out = put(out, img, 0, 0)
    if shadow:
        out = drop_shadow(out, int(sh * 0.6), int(sh * 0.8), int(sh * 0.6), 0.55)
    return _fin(out)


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
    col = brass_smooth(H, W, seed, 1.0)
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


def input_well(w, h, seed=111, rim='iron', rim_px=2.0, base='#1c110a'):
    """Pole wpisu / wneka: ciemne wglebienie z cieniem wewnetrznym, cienka obwodka. 299r4 (R3-11): pole = wglebiona skora
    (base jasniejsza) + 1 px mosiadzu (rim_px=1)."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, 3 * SS, inset=1 * SS)
    A = np.clip(d + 0.5, 0, 1)
    rw = rim_px * SS
    fc = leather_plain(H, W, seed, base=base)
    sh = np.clip(1 - (d - rw) / (6 * SS), 0, 1) * np.clip(-ny - nx * 0.6, 0, 1)
    fc = fc * (1 - 0.5 * sh)[..., None]
    if rim == 'brass':
        rimc = bevel_rim(brass(H, W, seed + 1), d, -nx, -ny, 0.5 * SS, rw - 0.5 * SS, rim='brass')
    else:
        rimc = bevel_rim(iron_grade(iron(H, W, seed + 1, S=SS * 0.8)), d, -nx, -ny, 0.5 * SS, rw - 0.5 * SS, rim='iron')
    col = np.where((d < rw)[..., None], rimc, fc)
    return _fin(rgba(col, A))


def dropdown_plate(w, h, seed=191, state='normal', arrow=False):
    """299r4 (R3-11): lista rozwijana / selektor B - gladka skora (jasniejsza u gory, nie czarna belka) w mosieznej ramie 2 px
    z ciemnym rowkiem do srodka; jasny tekst gry czytelny (pole ok. #3a2416)."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, 3 * SS, inset=1 * SS)
    A = np.clip(d + 0.5, 0, 1)
    rw = 2.0 * SS
    fc = leather_plain(H, W, seed, base='#45291a')
    t = (np.arange(H, dtype=np.float32) / max(1, H - 1))[:, None, None]
    fc = _state_tone(fc * (1.12 - 0.30 * t), state)
    sh = np.clip(1 - (d - rw) / (4 * SS), 0, 1) * (d >= rw) * np.clip(-ny, 0, 1)
    fc = fc * (1 - 0.35 * sh)[..., None]
    br = brass(H, W, seed + 1, 1.08 if state == 'hover' else 0.98)
    rimc = bevel_rim(br, d, nx, ny, 0.5 * SS, rw - 0.5 * SS, rim='brass', hi=0.5, lo=0.7)
    col = np.where((d < rw)[..., None], rimc, fc)
    col = mixc(col, '#120a04', band01(d, rw, rw + 1.0 * SS) * 0.85)
    img = rgba(col, A)
    if arrow:
        # 299r4b (recenzja R3-11): mosiezna strzalka w dol w prawym koncu (koniec 16 px nie jest rozciagany w 9-slice)
        D = int(10 * SS)
        gm = glyph_mask('down', D)
        tmp = np.zeros((H, W), np.float32)
        y0, x0 = (H - D) // 2, W - int(4 * SS) - D
        tmp[y0:y0 + D, x0:x0 + D] = gm
        img = emboss_glyph(img, tmp, depth=SS)
    return _fin(img)


def scroll_handle(w, h, seed=301, state='normal', rad_px=None):
    """299r4 (R3-11): uchwyt paska przewijania (pedzle *Scrollbar.Handle na BlankWhiteSquare_9 - MCM, BK, Diplomacy, encyklopedia);
    9-slice [4,4,6,6] - dziala pionowo i poziomo. 299r5 (recenzja p.4): pret MOSIEZNY jak uchwyty suwakow (byl kute zelazo)."""
    W, H = w * SS, h * SS
    return _fin(brass_bar(W, H, seed, state, engrave=False, rad=(min(W, H) * 0.45 if rad_px is None else rad_px * SS)))


def scroll_bed(w, h, seed=303):
    """299r4 (R3-11): tor paska przewijania - waski wglebiony rowek ciemnej skory z mosiezna warga 1 px (9-slice [3,3,6,6])."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, min(W, H) * 0.45, inset=0.5 * SS)
    A = np.clip(d + 0.5, 0, 1) * 0.9
    fc = leather_plain(H, W, seed, base='#140c07')
    sh = np.clip(1 - d / (2.5 * SS), 0, 1) * np.clip(-nx - ny * 0.3, 0, 1)
    fc = fc * (1 - 0.5 * sh)[..., None]
    fc = mixc(fc, '#8a6a3a', band01(d, 0, 0.8 * SS) * np.clip(nx + ny, 0, 1) * 0.7)
    return _fin(rgba(fc, A))


def bubble(w, h, seed=311):
    """299r4 (R3-15): dymek B (nazwany sprite Arm299 bubble dla innych paczek): rama zelazo 3 px + mosiadz 3 px, cien do srodka,
    pergamin; 9-slice 20 px - padding tresci 16 px ustawia prefab (Margin) na brzegu 9-slice."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, 3 * SS, inset=4 * SS)
    A = np.clip(d + 0.5, 0, 1)
    fc = parchment_b(H, W, seed)
    fc = fc * (1 + 0.04 * fnoise(H, W, 0.8 * SS, seed + 1))[..., None]
    iw, lw = 3.0 * SS, 3.0 * SS
    ir = iron_grade(iron(H, W, seed + 2, base='#2c2c30', S=SS * 0.8))
    ir = bevel_rim(ir, d, nx, ny, 0.6 * SS, 1.2 * SS, rim='iron', hi=0.7, lo=0.9)
    br = bevel_rim(brass(H, W, seed + 3, 1.0), d - iw, -nx, -ny, 0.4 * SS, 1.0 * SS, rim='brass', hi=0.45, lo=0.6)
    col = np.where((d < iw)[..., None], ir, np.where((d < iw + lw)[..., None], br, fc))
    col = mixc(col, '#120c06', band01(d, iw - 0.5 * SS, iw + 0.5 * SS) * 0.8)
    sh = np.clip(1 - (d - iw - lw) / (6 * SS), 0, 1) * (d >= iw + lw)
    col = mixc(col, '#3a2810', sh ** 1.5 * 0.5)
    img = rgba(col, A)
    return _fin(drop_shadow(img, SS, 2 * SS, 2.5 * SS, 0.55))


def ext_strip(w, h, seed=321):
    """299r4 (R3-13): pasek narzedzi FaceGen (character_creation_panel_extension 83x516) - pionowa plyta gladkiej skory w ramie
    zelazo + mosiadz z kutymi narozami (zamiast szarego kamienia); przyciski gry (skora B) i ikony leza na niej."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, 3 * SS, inset=1 * SS)
    A = np.clip(d + 0.5, 0, 1)
    fc = leather_plain(H, W, seed, base='#2e1c10')
    fc = fc * (1 + 0.04 * fnoise(H, W, 6.0 * SS, seed + 1))[..., None]
    out = _fin(rgba(fc, A))
    fr = frame(w, h, 9, 'iron', seed=seed + 2, caps=True)
    return over(out, fr)


def title_band(w, h, seed=264):
    """299r4 (R3-14): zamiast kamiennego luku (StdAssets tabbar_long - Options, MCM, zapis) kartusz B: prosty pas skory w ramie
    zelazo + mosiadz z wkleslymi koncami, uszami i rombami (bez skosnych bokow i lukowatego dolu); tabliczka napisu gry
    (tabbar_long_namebox) lezy na srodku."""
    hh = int(round(h * 0.86))
    ct = cartouche(w, hh, seed=seed, ends=True, ears=True, notch=0.55, rhomb_gap=10)
    ct = drop_shadow(ct, 0, 2 * K, 3 * K, 0.55)
    out = np.zeros((h * K, w * K, 4), np.float32)
    return put(out, ct, 0, int(2 * K))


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


def panel_leather(w, h, border=24, seed=131):
    """Tlo panelu dla regul G2 (BlankWhiteSquare_9 #5A4033 / #4A2E18 / czarne): 9-slice [border x4]; srodek gladka skora
    (rozciagany - bez kraty, nic sie nie rozmywa), brzeg: winieta + faza ciemnego brazu 1.5 px."""
    W, H, B = w * SS, h * SS, border * SS
    d, nx, ny = sdf_rrect(W, H, 3 * SS, inset=0.5 * SS)
    A = np.clip(d + 0.5, 0, 1)
    fc = leather_plain(H, W, seed, base=LEATHER)
    fc = fc * (1 - 0.35 * np.clip(1 - d / B, 0, 1) ** 1.5)[..., None]
    br = brass(H, W, seed + 1, level=0.6)
    rimc = bevel_rim(br, d, nx, ny, 0.5 * SS, 1.0 * SS, rim='brass', hi=0.4)
    col = np.where((d < 1.5 * SS)[..., None], rimc, fc)
    return _fin(rgba(col, A))


# ---------------------------------------------------------------- 299r1 (krytyka A1/C1): kartusz, suwak w profilu gry, panel edytora
def cartouche(w, h, seed=141, ends=True, ears=False, notch=1.0, rhomb_gap=None):
    """Kartusz tytulu B (zamiast plaskiej tabliczki): ciemne pole (zelazo przyciemnione ku skorze), mosiezna rama 2-3 px + grawerowana
    linia 1 px, wklesle (wyciete lukiem) konce z mosieznym rombem; konce w 9-slice poziomym nie sa rozciagane. Napis gry jasny
    (#E8CF8A) na polu ok. #1e1610 - kontrast > 7:1. ears - mosiezne uszy nad koncami (naglowek popupu osadzony na ramie)."""
    W, H = w * SS, h * SS
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    # 299r2 (recenzja GL1): notch < 1 - plytsze wklesle konce, wiecej miejsca na dlugi tytul
    c = min(H * 0.42, W * 0.12) * notch
    dr, nx, ny = sdf_rrect(W, H, 2 * SS, inset=0.5 * SS)
    if ends:
        cy = H / 2.0
        dl = np.sqrt(xx ** 2 + (yy - cy) ** 2) - c
        drr = np.sqrt((xx - (W - 1.0)) ** 2 + (yy - cy) ** 2) - c
        d = np.minimum(dr, np.minimum(dl, drr))
    else:
        d = dr
    A = np.clip(d + 0.5, 0, 1)
    fc = iron_grade(iron(H, W, seed, base='#241c16', S=SS * 0.8))
    fc = fc * 0.55 + leather_plain(H, W, seed + 1, base='#1e1610') * 0.45
    t = (yy / max(1, H - 1))[..., None]
    fc = fc * (1.10 - 0.22 * t)
    rw = max(2.0, min(3.0, h * 0.06)) * SS
    br = brass(H, W, seed + 2, 1.0)
    lit = litf(nx, ny)
    col = np.where((d < rw)[..., None], br, fc)
    col = mixc(col, '#f0d890', band01(d, 0, rw) * np.clip(lit, 0, 1) * 0.35)
    col = mixc(col, '#3a2a10', band01(d, 0, rw) * np.clip(-lit, 0, 1) * 0.5)
    col = mixc(col, '#0a0604', band01(d, rw, rw + 1.0 * SS) * 0.9)
    g = rw + 3.0 * SS
    if h >= 26:
        col = mixc(col, '#b8924c', band01(d, g, g + 1.0 * SS) * 0.85)
        col = mixc(col, '#0c0805', band01(d, g + 1.0 * SS, g + 2.0 * SS) * 0.5)
    sh = np.clip(1 - (d - rw) / (6 * SS), 0, 1) * (d >= rw) * np.clip(-ny, 0, 1)
    col = mixc(col, '#050302', sh * 0.45)
    img = rgba(col, A)
    if ends and h >= 22:
        D = int(min(H * 0.30, 14 * SS))
        yy2, xx2 = np.mgrid[0:D, 0:D].astype(np.float32) + 0.5
        cc = D / 2.0
        m = np.clip(cc - (np.abs(xx2 - cc) + np.abs(yy2 - cc)) + 0.5, 0, 1)
        rh = emboss_glyph(np.zeros((D, D, 4), np.float32), m, depth=SS)
        rh = drop_shadow(rh, SS, SS, SS, 0.5)
        off = int(c + g + 2 * SS) if rhomb_gap is None else int(c + rhomb_gap * SS)
        for x in (off, int(W - off - D)):
            img = put(img, rh, x, int(H / 2 - D / 2))
    if ears:
        E = int(min(H * 0.5, 22 * SS))
        ed, enx, eny = circle_sdf(E)
        ear = rgba(bevel_rim(brass(E, E, seed + 4, 0.85), ed, enx, eny, 0.6 * SS, 2 * SS, rim='brass'), np.clip(ed + 0.5, 0, 1))
        Dr = int(E * 0.4)
        ear = put(ear, rivet(Dr, 'iron', seed), (E - Dr) // 2, (E - Dr) // 2)
        out = np.zeros_like(img)
        out = put(out, drop_shadow(ear, SS, SS, SS, 0.5), int(c * 0.15), 0)
        out = put(out, drop_shadow(ear, SS, SS, SS, 0.5), int(W - c * 0.15 - E), 0)
        img = over(img, out)
    return _fin(img)


def slider_frame_thin(w, h, seed=103):
    """Rama suwaka w profilu gry (G2): 2.5 px ciemnego zelaza (#3e3a35 -> #100f0d), 1 px mosiadzu do srodka, srodek przezroczysty;
    konce sciete jak groty ramy gry (bez zaokraglonej pastylki)."""
    W, H = w * SS, h * SS
    c = min(H * 0.5, 14 * SS)
    d, nx, ny = sdf_poly(W, H, oct_pts(W, H, c, inset=0.5 * SS))
    rw = 2.5 * SS
    col = iron_grade(iron(H, W, seed, base='#3e3a35', S=SS * 0.8))
    t = (np.arange(H, dtype=np.float32) / max(1, H - 1))[:, None, None]
    col = col * (1.1 - 0.5 * t)
    col = bevel_rim(col, d, nx, ny, 0.5 * SS, 1.2 * SS, rim='iron', hi=0.6, lo=0.9)
    col = np.where((d < rw)[..., None], col, brass(H, W, seed + 1, 0.85))
    lw = rw + 1.0 * SS
    A = np.clip(d + 0.5, 0, 1) * np.clip(lw - d + 0.5, 0, 1)
    img = rgba(col, A)
    sh = np.clip(1 - (d - lw) / (3 * SS), 0, 1) * (d >= lw)
    img = over(rgba(np.broadcast_to(hexc('#050302'), (H, W, 3)).astype(np.float32), sh * 0.55), img)
    return _fin(img)


def slider_fill_matte(w, h, seed=105):
    """Wypelnienie suwaka (G2): matowy mosiadz #a8833e bez blasku, cien 1 px u dolu. 299r1b: srodek ok. #977636 (pedzel gry
    rozjasnia), bez szumu wydluzonego w poziomie (smugi) - tylko drobne ziarno izotropowe.
    299r5 (R4-11): na zdjeciu z gry wypelnienie wychodzilo #957537 (oliwkowe, pedzle nie barwia - to byl kolor grafiki) - teraz ochra:
    srednia #a8833e, gora jasniejsza (#c09a52), dol cieplejsza ochra (#94702f) i ciemna warga 1 px - wypukla tasma w torze."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, 1.5 * SS, inset=1 * SS)
    A = np.clip(d + 0.5, 0, 1)
    t = (np.arange(H, dtype=np.float32) / max(1, H - 1))[:, None, None]
    col = hexc('#c09a52')[None, None] * (1 - t) + hexc('#94702f')[None, None] * t
    sheen = np.exp(-((t[..., 0] - 0.26) / 0.12) ** 2)
    col = mixc(col, '#d8b46a', np.broadcast_to(sheen, (H, W)) * 0.30)
    col = col * (1 + 0.012 * fnoise(H, W, 1.0 * SS, seed + 1) + 0.010 * fnoise(H, W, 6.0 * SS, seed + 2))[..., None]
    col = mixc(col, '#3a2a10', band01(d, 0, 1.0 * SS) * np.clip(ny, 0, 1) * 0.8)
    col = mixc(col, '#e0c27c', band01(d, 0, 1.0 * SS) * np.clip(-ny, 0, 1) * 0.35)
    return _fin(rgba(col, A))


def knob_forged(w, h, state='normal', seed=107):
    """Galka suwaka (G2): waski kuty uchwyt (tor + najwyzej 4 px).
    299r5 (R4-11): uchwyt MOSIEZNY (byl zelazny - ginal na ciemnym torze): mosiadz z faza, ciemny rant zelaza 1 px, grawerowana
    pionowa linia srodkiem (chwyt); hover jasniejszy."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, min(W, H) * 0.22, inset=1 * SS)
    A = np.clip(d + 0.5, 0, 1)
    fc = brass(H, W, seed=seed, level=1.10 if state == 'hover' else (0.85 if state == 'pressed' else 0.98))
    t = (np.arange(H, dtype=np.float32) / max(1, H - 1))[:, None, None]
    fc = fc * (1.12 - 0.30 * t)
    fc = bevel_rim(fc, d, nx, ny, 0.8 * SS, 1.4 * SS, rim='brass', hi=0.6, lo=0.85)
    xx = np.mgrid[0:H, 0:W][1].astype(np.float32)
    gx = np.abs(xx - (W - 1) / 2.0)
    yy = np.mgrid[0:H, 0:W][0].astype(np.float32)
    vy = (np.abs(yy - (H - 1) / 2.0) < H * 0.30)
    fc = mixc(fc, '#2a1a08', (band01(gx, -0.5, 0.6 * SS) * vy) * 0.75)
    fc = mixc(fc, '#f2dc9c', (band01(gx - 0.6 * SS, 0, 0.6 * SS) * vy) * 0.35)
    img = rgba(fc, A)
    return _fin(drop_shadow(img, SS, SS, SS, 0.55))


# ---------------------------------------------------------------- 299r5 (R4-10..R4-14): kontrolki B
def plate_disabled(w, h, seed=21, corner=None, rim_px=2.0, pad=1.0):
    """R4-10: przycisk NIEAKTYWNY - ksztalt przycisku, matowa wyblakla skora (#3a3026) w plaskim rancie #6b5a40 2 px bez fazy,
    bez nitow i bez blasku: na pierwszy rzut oka 'wylaczony', a napis gry (#9a8a6a) ma >= 3:1."""
    W, H = w * SS, h * SS
    c = (corner if corner is not None else min(h * 0.28, 16)) * SS
    d, nx, ny = sdf_poly(W, H, oct_pts(W, H, c, inset=pad * SS))
    A = np.clip(d + 0.5, 0, 1)
    rw = rim_px * SS
    fc = leather_plain(H, W, seed, base='#3a3026')
    g = fc.mean(-1, keepdims=True)
    fc = g + (fc - g) * 0.45
    rimc = np.broadcast_to(hexc('#6b5a40'), (H, W, 3)).astype(np.float32)
    col = np.where((d < rw)[..., None], rimc, fc)
    col = mixc(col, '#1a140e', band01(d, rw - 0.3 * SS, rw + 0.7 * SS) * 0.6)
    col = mixc(col, '#1a140e', np.clip(0.6 * SS - d + 0.5, 0, 1) * 0.7)
    return _fin(rgba(col, A))


def plate_glyph(w, h, glyph='left', state='normal', seed=21, **kw):
    """R4-13: Wstecz jako przycisk WTORNY (skora + mosiadz 2 px) z mosieznym grotem - w jednym rzedzie z Done (ta sama wysokosc)."""
    base = plate(w, h, state=state, seed=seed, **kw)
    W, H = w * SS, h * SS
    D = int(min(H * 0.62, W * 0.5))
    gm = glyph_mask(glyph, D, zoom=1.15)
    tmp = np.zeros((H, W), np.float32)
    y0, x0 = (H - D) // 2, (W - D) // 2
    if state == 'pressed':
        y0 += SS
    tmp[y0:y0 + D, x0:x0 + D] = gm
    from PIL import Image as _I
    m = np.asarray(_I.fromarray((tmp * 255).astype(np.uint8)).resize((base.shape[1], base.shape[0]), _I.LANCZOS), np.float32) / 255.0
    return np.clip(emboss_glyph(base, m, col='#ead6a2', depth=max(1, int(round(K)))), 0, 1).astype(np.float32)


def check_box_b(w, h, full, seed=41, box_px=None):
    """R4-11: pole wyboru B - kwadrat 20 px (box_px, srodek regionu): wglebiona ciemna skora (#24160c) w ramce mosiadzu 2 px z jasna
    faza (widoczna na pergaminie i na skorze), cien wewnetrzny; zaznaczone = gruby ptaszek #ead6a2 z ciemnym cieniem (bez barwy gry)."""
    W, H = w * SS, h * SS
    bp = (box_px if box_px else min(w, h) - 2) * SS
    bp = int(min(bp, min(W, H) - 2 * SS))
    d0, nx0, ny0 = sdf_rrect(bp, bp, 2.5 * SS, inset=0.5 * SS)
    d = np.full((H, W), -10.0, np.float32)
    nx = np.zeros((H, W), np.float32)
    ny = np.zeros((H, W), np.float32)
    oy, ox = (H - bp) // 2, (W - bp) // 2
    d[oy:oy + bp, ox:ox + bp] = d0
    nx[oy:oy + bp, ox:ox + bp] = nx0
    ny[oy:oy + bp, ox:ox + bp] = ny0
    A = np.clip(d + 0.5, 0, 1)
    rw = 2.0 * SS
    fc = leather_plain(H, W, seed, base='#2a1a0e')
    fc = fc * (1 - 0.5 * np.clip(1 - (d - rw) / (4 * SS), 0, 1) * np.clip(-ny - nx * 0.5, 0, 1))[..., None]
    rimc = bevel_rim(brass(H, W, seed=seed, level=1.12), d, nx, ny, 0.5 * SS, rw - 0.5 * SS, rim='brass', hi=0.6, lo=0.8)
    col = np.where((d < rw)[..., None], rimc, fc)
    col = mixc(col, '#0e0804', band01(d, rw, rw + 0.8 * SS) * 0.85)
    img = rgba(col, A)
    if full:
        D2 = int(bp * 0.86)
        gm = glyph_mask('check', D2, zoom=1.05)
        tmp = np.zeros((H, W), np.float32)
        y0, x0 = (H - D2) // 2, (W - D2) // 2
        tmp[y0:y0 + D2, x0:x0 + D2] = gm
        sh = gblur(shift(tmp, SS, SS), 0.8 * SS)
        img = over(img, rgba(np.broadcast_to(hexc('#0a0604'), (H, W, 3)).astype(np.float32), sh * 0.85))
        tick = mixc(np.broadcast_to(hexc('#ead6a2'), (H, W, 3)).astype(np.float32), '#fff4d0',
                    np.clip(np.mgrid[0:H, 0:W][0].astype(np.float32) < H * 0.45, 0, 1) * 0.25)
        img = over(img, rgba(tick, tmp))
    return _fin(img)


def track_v(w, h, seed=101, track_px=10.0):
    """R4-12: tor paska przewijania (scroller_bed gry, Standard.VerticalScrollbar): zamiast czarnego preta 22 px - waski (10 px)
    wglebiony rowek ciemnej skory (#24160c) z mosiezna warga 1 px, srodkiem regionu; reszta przezroczysta."""
    W, H = w * SS, h * SS
    tw = int(min(W - 2 * SS, track_px * SS))
    d0, nx0, ny0 = sdf_rrect(tw, H, tw * 0.5, inset=0.5 * SS)
    d = np.full((H, W), -10.0, np.float32)
    nx = np.zeros((H, W), np.float32)
    ny = np.zeros((H, W), np.float32)
    ox = (W - tw) // 2
    d[:, ox:ox + tw] = d0
    nx[:, ox:ox + tw] = nx0
    ny[:, ox:ox + tw] = ny0
    A = np.clip(d + 0.5, 0, 1)
    fc = leather_plain(H, W, seed, base='#24160c')
    sh = np.clip(1 - (d - 1.0 * SS) / (3.0 * SS), 0, 1) * np.clip(-nx * 0.8 - ny * 0.3, 0, 1)
    fc = fc * (1 - 0.55 * sh)[..., None]
    br = brass(H, W, seed + 1, 0.92)
    col = np.where((d < 1.0 * SS)[..., None], br, fc)
    col = mixc(col, '#0c0704', band01(d, 1.0 * SS, 1.8 * SS) * 0.7)
    return _fin(rgba(col, A))


def track_cap(w, h, seed=103, cap_px=14.0):
    """R4-12: zakonczenie toru (scroller_stop_top/bottom - byly czarne kwadraciki): maly mosiezny okuty grot szerokosci toru + 4 px."""
    W, H = w * SS, h * SS
    cw = int(min(W - 2 * SS, cap_px * SS))
    ch = int(min(H - 2 * SS, cw * 0.8))
    d0, nx0, ny0 = sdf_rrect(cw, ch, ch * 0.45, inset=0.5 * SS)
    img = np.zeros((H, W, 4), np.float32)
    col = brass(ch, cw, seed, 0.98)
    col = bevel_rim(col, d0, nx0, ny0, 0.6 * SS, 1.2 * SS, rim='brass', hi=0.6, lo=0.85)
    D = int(ch * 0.42)
    cap = rgba(col, np.clip(d0 + 0.5, 0, 1))
    if D >= 4:
        cap = put(cap, rivet(D, 'iron', seed), (cw - D) // 2, (ch - D) // 2)
    img = put(img, drop_shadow(cap, SS, SS, SS, 0.5), (W - cw) // 2, (H - ch) // 2)
    return _fin(img)


def brass_bar(W, H, seed, state='normal', engrave=True, rad=None):
    """299r5 (recenzja p.4): korpus uchwytu paska przewijania z MOSIADZU jak knob_forged (uchwyty suwakow): walcowe cieniowanie w
    poprzek preta, ciemny rant zelaza 1 px, grawerowana linia wzdluz srodka (rozciagana w 9-slice bez znieksztalcen); W, H w px SS."""
    d, nx, ny = sdf_rrect(W, H, min(W, H) * 0.5 if rad is None else rad, inset=0.5 * SS)   # rad <= rog 9-slice
    A = np.clip(d + 0.5, 0, 1)
    lv = 1.12 if state == 'hover' else (0.86 if state == 'pressed' else 0.98)
    col = brass(H, W, seed, lv)
    vert = H >= W
    q = np.mgrid[0:H, 0:W][1 if vert else 0].astype(np.float32)
    n = float((W if vert else H) - 1) or 1.0
    u = q / n
    col = col * (0.78 + 0.40 * np.exp(-((u - 0.38) / 0.26) ** 2))[..., None]
    col = bevel_rim(col, d, nx, ny, 0.4 * SS, 1.0 * SS, rim='brass', hi=0.55, lo=0.8)
    if engrave and min(W, H) >= 6 * SS:
        g = np.abs(q - n / 2.0)
        far = np.mgrid[0:H, 0:W][0 if vert else 1].astype(np.float32)
        L = float(H if vert else W)
        keep = np.clip((np.minimum(far, L - 1 - far) - min(W, H) * 0.6) / SS, 0, 1)
        col = mixc(col, '#2a1a08', band01(g, -0.5, 0.5 * SS) * keep * 0.7)
        col = mixc(col, '#f2dc9c', band01(g - 0.5 * SS, 0, 0.5 * SS) * keep * 0.30)
    col = mixc(col, '#140c06', band01(d, -0.5, 0.9 * SS) * 0.85)
    return rgba(col, A)


def handle_v(w, h, seed=301, state='normal', bar_px=10.0):
    """R4-12: uchwyt paska przewijania gry (Scrollbar.Vertical.Handle, 9-slice gora/dol 13): waski pret 10 px srodkiem regionu,
    reszta przezroczysta. 299r5 (recenzja p.4): pret MOSIEZNY jak uchwyty suwakow (byl szare zelazo #5e5850)."""
    W, H = w * SS, h * SS
    bw = int(min(W - 2 * SS, bar_px * SS))
    bar = brass_bar(bw, H, seed, state)
    img = np.zeros((H, W, 4), np.float32)
    img = put(img, bar, (W - bw) // 2, 0)
    return _fin(drop_shadow(img, 0, SS, SS, 0.45))


def groove_b(w, h, seed=86):
    """R4-12: tor paska gry 9-slice (scrollbar_9, MCM/Kingdom) - wglebiona skora (#2a1a0e, nie czern) z mosiezna warga 1 px."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, min(W, H) * 0.35, inset=0.5 * SS)
    A = np.clip(d + 0.5, 0, 1)
    fc = leather_plain(H, W, seed, base='#2a1a0e')
    sh = np.clip(1 - (d - 1.0 * SS) / (3.0 * SS), 0, 1) * np.clip(-nx * 0.6 - ny * 0.6, 0, 1)
    fc = fc * (1 - 0.5 * sh)[..., None]
    col = np.where((d < 1.0 * SS)[..., None], brass(H, W, seed + 1, 0.9), fc)
    col = mixc(col, '#0c0704', band01(d, 1.0 * SS, 1.8 * SS) * 0.7)
    return _fin(rgba(col, A))


def slider_bed(w, h, seed=81):
    """R4-11: wglebiony tor suwaka (standart_slider_canvas, slider_boxy_canvas, minimal_slider_bed): ciemna skora (#1e120a) z cieniem
    wewnetrznym od gory i jasna mosiezna warga 1 px u dolu - tor 'wycisniety' w skorze; ochra wypelnienia lezy w nim."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, min(H, W) * 0.30, inset=1 * SS)
    A = np.clip(d + 0.5, 0, 1)
    fc = leather_plain(H, W, seed, base='#1e120a')
    sh = np.clip(1 - d / (min(H, W) * 0.40), 0, 1) * np.clip(-ny, 0, 1)
    fc = fc * (1 - 0.55 * sh)[..., None]
    lip = band01(d, 0, 1.0 * SS) * np.clip(ny, 0, 1)
    fc = mixc(fc, '#b8965a', lip * 0.75)
    fc = mixc(fc, '#0a0604', band01(d, 0, 1.0 * SS) * np.clip(-ny, 0, 1) * 0.8)
    return _fin(rgba(fc, A))


def tile_dark(w, h, seed=205, state='normal', rim_px=2.0):
    """R4-13: kafel godla / karty edytora (facegen_card): ciemna gladka skora (#26170c, srodek najwyzej +4% - symbol gry, sprite z alfa
    0.8 bez pedzla, jasny tan; ciemniejsze tlo = wiekszy kontrast) w mosieznej ramce 2 px z cieniem wewnetrznym. Zaznaczony
    (state='selected'): skora #4a2e1c, listwa mosiadzu 4 px i cieple swiatlo do srodka."""
    W, H = w * SS, h * SS
    sel = state == 'selected'
    d, nx, ny = sdf_rrect(W, H, 3 * SS, inset=0.5 * SS)
    A = np.clip(d + 0.5, 0, 1)
    rw = (4.0 if sel else rim_px) * SS
    fc = leather_plain(H, W, seed, base='#4a2e1c' if sel else '#26170c')
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    rr = np.sqrt(((xx - W / 2) / (W / 2)) ** 2 + ((yy - H / 2) / (H / 2)) ** 2)
    fc = fc * ((1.12 if sel else 1.04) - 0.22 * np.clip(rr, 0, 1))[..., None]
    sh = np.clip(1 - (d - rw) / (6 * SS), 0, 1) * (0.5 + 0.5 * np.clip(-ny - nx * 0.6, 0, 1))
    fc = fc * (1 - 0.45 * sh)[..., None]
    if sel:
        gl = np.clip(1 - (d - rw) / (10 * SS), 0, 1) * (d >= rw)
        fc = mixc(fc, '#e8c070', gl ** 2 * 0.40)
    rimc = bevel_rim(brass(H, W, seed + 2, 1.15 if sel else 0.92), d, nx, ny, 0.5 * SS, rw - 0.5 * SS, rim='brass')
    col = np.where((d < rw)[..., None], rimc, fc)
    col = mixc(col, '#0c0704', band01(d, rw, rw + 0.8 * SS) * 0.8)
    return _fin(rgba(col, A))


def swatch_ring(w, h, seed=272, px=2.0):
    """R4-13: ramka zaznaczonej probki (color_box_selection): mosiadz 2 px z jasna faza + 1 px ciemnej obwodki na zewnatrz i do srodka
    (widoczna na kazdym kolorze probki: jasnym i ciemnym); srodek przezroczysty."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, 2 * SS, inset=0.5 * SS)
    o = 1.0 * SS
    rw = o + px * SS
    col = brass(H, W, seed, 1.15)
    col = bevel_rim(col, d - o, nx, ny, 0.2 * SS, px * SS * 0.6, rim='brass', hi=0.6, lo=0.6)
    col = np.where((d < o)[..., None], np.broadcast_to(hexc('#0e0904'), (H, W, 3)).astype(np.float32), col)
    col = np.where((d >= rw)[..., None], np.broadcast_to(hexc('#0e0904'), (H, W, 3)).astype(np.float32), col)
    A = np.clip(d + 0.5, 0, 1) * np.clip(rw + o - d + 0.5, 0, 1)
    return _fin(rgba(col, A))


def scroll_medal(w, h, seed=431):
    """R4-14: medalion portretu zwoju powiadomien (wlasny sprite Arm299 scroll_medal, 9-slice 24 px - rosnie z portretem): RAMA zelazo
    3 px + mosiadz 2 px z cieniem do srodka, SRODEK PRZEZROCZYSTY. 299r5 (recenzja p.2): medalion kladziony jako dziecko
    AnnouncerImageIdentifier (StretchToParent, pod podpisem) - obejmuje portret, nie zaslania go i nie wchodzi do ukladu ListPanel."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, 6 * SS, inset=0.5 * SS)
    ir = 3.0 * SS
    br = ir + 2.0 * SS
    irc = bevel_rim(iron_grade(iron(H, W, seed + 2, base='#2c2a28', S=SS * 0.8)), d, nx, ny, 0.5 * SS, 1.6 * SS, rim='iron', hi=0.7, lo=0.9)
    brc = brass(H, W, seed + 3, 1.05)
    col = np.where((d < ir)[..., None], irc, brc)
    col = mixc(col, '#1a1006', band01(d, br - 0.6 * SS, br) * 0.6)
    A = np.clip(d + 0.5, 0, 1) * np.clip(br - d + 0.5, 0, 1)
    sh = np.clip(1 - (d - br) / (4 * SS), 0, 1) * (d >= br)          # cien rzucany przez rame na portret
    A = np.maximum(A, sh * 0.55)
    col = np.where((d >= br)[..., None], np.broadcast_to(hexc('#0e0904'), (H, W, 3)).astype(np.float32), col)
    return _fin(rgba(col, A))


def cc_panel(w, h, seed=151, gw=654, gh=1080, frame_px=12):
    r"""Panel edytora postaci/herbu i listy modow MCM (General\CharacterCreation\character_creation_panel) - czesc widoczna (pas
    przezroczysty robi box w spec, pasek narzedzi gry zostaje widoczny): skora B z krata w ramie zelaznej.
    299r1b: BEZ wneki i listwy wpisanej w grafike - MCM rysuje ten sam sprite (odbity) przy innym ukladzie (lista y 325-985),
    wiec kazdy element tresci w grafice rozjechalby sie na jednym z ekranow. Glebie daje tylko winieta i cien przy ramie."""
    kx = w / float(gw)
    return canvas(w, h, seed=seed, cell_px=84 * kx, vign=0.34, frame_px=int(round(frame_px * kx)), deep=0.75)


def arrow_plate(w, h, glyph='left', state='normal', seed=161):
    """Strzalka selektora (ArrowSelector / dropdown ze strzalkami): mosiezny grot na ciemnym zelaznym klinie z mosiezna obwodka."""
    W, H = w * SS, h * SS
    if glyph == 'left':
        pts = [(W - 1 * SS, 1 * SS), (W - 1 * SS, H - 1 * SS), (W * 0.35, H - 1 * SS), (1 * SS, H / 2.0), (W * 0.35, 1 * SS)]
    else:
        pts = [(1 * SS, 1 * SS), (W * 0.65, 1 * SS), (W - 1 * SS, H / 2.0), (W * 0.65, H - 1 * SS), (1 * SS, H - 1 * SS)]
    d, nx, ny = sdf_poly(W, H, pts)
    A = np.clip(d + 0.5, 0, 1)
    fc = iron_grade(iron(H, W, seed, base='#2a2622', S=SS * 0.8))
    fc = _state_tone(fc, state)
    rw = 2.0 * SS
    rimc = bevel_rim(brass(H, W, seed + 1, 0.8 if state != 'hover' else 1.0), d, nx, ny, 0.5 * SS, rw - 0.5 * SS, rim='brass')
    col = np.where((d < rw)[..., None], rimc, fc)
    img = rgba(col, A)
    D = int(min(W, H) * 0.56)
    gm = glyph_mask(glyph, D, zoom=1.2)
    tmp = np.zeros((H, W), np.float32)
    ox = (W - D) // 2 + (int(W * 0.06) if glyph == 'left' else -int(W * 0.06))
    ox = max(0, min(W - D, ox))
    oy = (H - D) // 2
    tmp[oy:oy + D, ox:ox + D] = gm
    img = emboss_glyph(img, tmp, depth=SS)
    return _fin(img)


def col_header(w, h, seed=171, last=False):
    """Naglowek kolumny listy (G5): pas ciemnej skory, mosiezna listwa 2 px u dolu, separator pionowy 1 px po prawej (wygaszany)."""
    W, H = w * SS, h * SS
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    fc = leather_plain(H, W, seed, base='#2a1a10')
    fc = fc * (1.10 - 0.20 * (yy / max(1, H - 1)))[..., None]
    bar = (yy >= H - 2.5 * SS)
    fc = np.where(bar[..., None], brass(H, W, seed + 1, 0.95), fc)
    fc = mixc(fc, '#0a0604', band01(H - 1 - yy, 2.5 * SS, 3.5 * SS) * 0.7)
    if not last:
        fy = np.clip(np.minimum(yy, H - 1 - yy) / (H * 0.25), 0, 1)
        fc = mixc(fc, '#8a6a3a', band01(W - 1 - xx, 0, 1.0 * SS) * fy * 0.8)
        fc = mixc(fc, '#0a0604', band01(W - 1 - xx, 1.0 * SS, 2.0 * SS) * fy * 0.6)
    return _fin(rgba(fc, np.ones((H, W), np.float32)))


def clear(w, h):
    """Calkowicie przezroczysty (cien-gradient gry, ktory na skorze B daje ciemny pas)."""
    return np.zeros((h * K, w * K, 4), np.float32)


# ---------------------------------------------------------------- 299r3 (R2-2..R2-8)
def panel_framed(w, h, border, seed=201, fill='leather', fill_level=1.0, caps=True):
    """Panel 9-slice z wypelnieniem: gladka ciemna skora (albo pergamin B) pod rama zelazo+mosiadz (frame). R2-2 (Game Tips),
    R2-6 (panele Banner Builder: Panel.Background mnozy ColorFactor 0.6 - fill_level > 1 wyrownuje)."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, 3 * SS, inset=0.5 * SS)
    A = np.clip(d + 0.5, 0, 1)
    if fill == 'parch':
        fc = parchment_b(H, W, seed)
        fc = fc * (1 + 0.03 * fnoise(H, W, 1.0 * SS, seed + 2))[..., None]
    else:
        fc = leather_plain(H, W, seed, base=LEATHER)
        fc = fc * (1 + 0.04 * fnoise(H, W, max(6.0, min(H, W) / 4.0), seed + 3))[..., None]
    fc = fc * fill_level
    out = _fin(rgba(fc, A))
    fr = frame(w, h, border, 'iron', seed=seed + 1, caps=caps)
    return over(out, fr)


def well_framed(w, h, seed=205, rim='brass', fill_level=1.0, fill='parch', rim_px=2.0, glow=False):
    """R2-6: kafel godla / wneka (facegen_card, panel_dent_9) - wglebiony pergamin (albo skora) w mosieznej ramce 2 px z cieniem
    wewnetrznym; glow - zaznaczony (jasny mosiadz 3-4 px i cieple swiatlo do srodka)."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, 3 * SS, inset=0.5 * SS)
    A = np.clip(d + 0.5, 0, 1)
    rw = rim_px * SS
    if fill == 'leather':
        fc = leather_plain(H, W, seed, base=LEATHER) * fill_level
    else:
        fc = parchment_b(H, W, seed) * 0.80 * fill_level
    fc = fc * (1 + 0.03 * fnoise(H, W, 1.0 * SS, seed + 1))[..., None]
    sh = np.clip(1 - (d - rw) / (7 * SS), 0, 1) * (0.5 + 0.5 * np.clip(-ny - nx * 0.6, 0, 1))
    fc = fc * (1 - 0.55 * sh)[..., None]
    if glow:
        gl = np.clip(1 - (d - rw) / (9 * SS), 0, 1) * (d >= rw)
        fc = mixc(fc, '#e8c070', gl ** 2 * 0.45)
    if rim == 'brass':
        rimc = bevel_rim(brass(H, W, seed + 2, 1.1 if glow else 0.95), d, nx, ny, 0.5 * SS, rw - 0.5 * SS, rim='brass')
    else:
        rimc = bevel_rim(iron_grade(iron(H, W, seed + 2, S=SS * 0.8)), d, nx, ny, 0.5 * SS, rw - 0.5 * SS, rim='iron')
    col = np.where((d < rw)[..., None], rimc, fc)
    return _fin(rgba(col, A))


def swatch(w, h, seed=271, inset=4):
    """R2-6: probka koloru (General CharacterCreation color_box, pedzel barwi sprite kolorem probki, Extend 4): jasne neutralne pole
    z lekka faza i ramka ciemnego zelaza 2 px (po mnozeniu kolorem zostaje ciemna) w czesci widocznej."""
    W, H = w * SS, h * SS
    k = inset * SS
    d, nx, ny = sdf_rrect(int(W - 2 * k), int(H - 2 * k), 2 * SS, inset=0.5 * SS)
    full = np.full((H, W), -10.0, np.float32)
    full[int(k):int(k) + d.shape[0], int(k):int(k) + d.shape[1]] = d
    d = full
    A = np.clip(d + 0.5, 0, 1)
    f = 0.93 * (1 + 0.02 * fnoise(H, W, 1.0 * SS, seed))
    col = np.dstack([f * 255, f * 255, f * 255]).astype(np.float32)
    rw = 2.0 * SS
    ir = np.broadcast_to(hexc('#2a2622'), (H, W, 3)).astype(np.float32)
    ir = mixc(ir, '#5a5650', band01(d, 0.3 * SS, 1.0 * SS) * 0.6)
    col = np.where((d < rw)[..., None], ir, col)
    sh = np.clip(1 - (d - rw) / (4 * SS), 0, 1) * (d >= rw)
    col = col * (1 - 0.18 * sh)[..., None]
    return _fin(rgba(col, A))


def dent_leather(w, h, seed=261):
    """R2-5: wewnetrzna skrzynka werbunku (SPRecruitment left_dent/right_dent - kamien ROT) -> wglebiona gladka skora z mosiezna
    listwa 1.5 px i cieniem wewnetrznym od gory-lewej."""
    img = canvas(w, h, seed=seed, cell_px=84, vign=0.22, recess=True, band=0, scale=1.0)
    rim = input_frame(w, h, seed=seed + 1, rim_px=1.5, shade=0.35)
    return over(img, rim)


def ring_frame(w, h, seed=207, rim='iron', px=2.0, level=1.0):
    """R2-6: ramka probki koloru (color_box/_selection): sama obwodka (srodek przezroczysty - kolor rysuje gra pod spodem)."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, 2 * SS, inset=0.5 * SS)
    rw = px * SS
    if rim == 'brass':
        col = bevel_rim(brass(H, W, seed, level), d, nx, ny, 0.4 * SS, rw * 0.6, rim='brass')
    else:
        col = bevel_rim(iron_grade(iron(H, W, seed, base='#2a2724', S=SS * 0.8)) * level, d, nx, ny, 0.4 * SS, rw * 0.6, rim='iron')
    A = np.clip(d + 0.5, 0, 1) * np.clip(rw - d + 0.5, 0, 1)
    return _fin(rgba(col, A))


def input_frame(w, h, seed=211, rim_px=1.0, shade=0.55):
    """Pole edycji (R2-4): przezroczysty srodek z cieniem wewnetrznym (wglebienie), obwodka 1 px mosiadzu na 1.5 px ciemnego zelaza."""
    W, H = w * SS, h * SS
    d, nx, ny = sdf_rrect(W, H, 2 * SS, inset=0.5 * SS)
    iw = 1.5 * SS
    rw = iw + rim_px * SS
    col = iron_grade(iron(H, W, seed, base='#1a1714', S=SS * 0.8))
    col = np.where((d < iw)[..., None], col, brass(H, W, seed + 1, 0.95))
    A = np.clip(d + 0.5, 0, 1) * np.clip(rw - d + 0.5, 0, 1)
    img = rgba(col, A)
    sh = np.clip(1 - (d - rw) / (5 * SS), 0, 1) * (d >= rw) * (0.55 + 0.45 * np.clip(-ny - nx * 0.5, 0, 1))
    img = over(rgba(np.broadcast_to(hexc('#0a0604'), (H, W, 3)).astype(np.float32), sh * shade), img)
    return _fin(img)


def shadow_band(w, h, seed=221, a=0.45):
    """Cien pod rzedem przyciskow (zamiast kamiennej ramy triple_button_frame): miekki ciemny pas, konce wygaszone."""
    W, H = w * SS, h * SS
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    fx = np.clip(np.minimum(xx, W - 1 - xx) / (W * 0.12), 0, 1)
    fy = np.clip(1 - np.abs(yy - H / 2.0) / (H * 0.42), 0, 1) ** 1.5
    col = np.broadcast_to(hexc('#0c0805'), (H, W, 3)).astype(np.float32)
    return _fin(rgba(col, fx * fy * a))


def arch_plate(w, h, seed=231, bottom_arc=0.22, cart=None):
    """R2-7: luk nad tytulem (StdAssets tabbar_long - Options, MCM, zapis; odwrocony = belka statystyk zapisu): ciemna skora B
    w ramie zelazo+mosiadz, dolna krawedz lekko wypukla, mosiezne romby przy koncach; bez kamienia i zawijasow."""
    W, H = w * SS, h * SS
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx = W / 2.0
    c = min(H * 0.35, W * 0.06)
    arc = H * bottom_arc * (1 - ((xx - cx) / (W / 2.0)) ** 2)
    yb = H - H * bottom_arc - 1 * SS + arc
    d_bot = yb - yy
    d_side = np.minimum(xx - c * (yy / H), (W - 1 - xx) - c * (yy / H)) * 0.95
    d_top = yy + 4 * SS            # gorna krawedz poza ekranem - bez ramy u gory
    d = np.minimum(np.minimum(d_bot, d_side), d_top)
    A = np.clip(d + 0.5, 0, 1)
    fc = leather_plain(H, W, seed, base='#2a1a10')
    fc = fc * (1.0 - 0.18 * (yy / max(1, H - 1)))[..., None]
    iw = 5.0 * SS
    lw = 2.0 * SS
    ir = iron_grade(iron(H, W, seed + 1, base='#2c2c30', S=SS * 0.8))
    br = brass(H, W, seed + 2, 1.0)
    col = np.where((d < iw)[..., None], ir, np.where((d < iw + lw)[..., None], br, fc))
    col = mixc(col, '#0a0604', band01(d, iw + lw, iw + lw + 1.0 * SS) * 0.8)
    col = mixc(col, '#0a0604', band01(d, iw - 0.5 * SS, iw + 0.5 * SS) * 0.7)
    sh = np.clip(1 - (d - iw - lw) / (8 * SS), 0, 1) * (d >= iw + lw)
    col = mixc(col, '#050302', sh * 0.45)
    img = rgba(col, A)
    D = int(min(H * 0.16, 16 * SS))
    if D >= 6:
        yy2, xx2 = np.mgrid[0:D, 0:D].astype(np.float32) + 0.5
        cc = D / 2.0
        m = np.clip(cc - (np.abs(xx2 - cc) + np.abs(yy2 - cc)) + 0.5, 0, 1)
        rh = drop_shadow(emboss_glyph(np.zeros((D, D, 4), np.float32), m, depth=SS), SS, SS, SS, 0.5)
        y0 = int(H * 0.40 - D / 2)
        for x in (int(c + iw + lw + 10 * SS), int(W - c - iw - lw - 10 * SS - D)):
            img = put(img, rh, x, y0)
    out = _fin(drop_shadow(img, 0, 2 * SS, 3 * SS, 0.5))
    if cart:
        # 299r3b (recenzja pkt 6): kartusz za tabliczka tytulu (tabbar_long_namebox 434x47 lezy na nim) - widac wklesle konce z rombami
        # i mosiezna rame wokol napisu; cart = (x, y, szer, wys) jako ulamki regionu
        fx, fy, fw, fh = cart
        cw, ch = int(round(w * fw)), int(round(h * fh))
        ct = drop_shadow(cartouche(cw, ch, seed=seed + 9, ends=True, ears=True, notch=0.7, rhomb_gap=6), K, 2 * K, 3 * K, 0.5)
        out = put(out, ct, int(round(w * fx * K - ct.shape[1] / 2.0)), int(round(h * fy * K)))
    return out


def top_band(w, h, seed=241, rail_y=0.84):
    """R2-7: pas naglowka ekranu Opcji/MCM (StdAssets top_header 1920x196) - ciemna skora B do mosieznej listwy, ponizej przezroczysto."""
    W, H = w * SS, h * SS
    yy = np.mgrid[0:H, 0:W][0].astype(np.float32)
    ry = H * rail_y
    fc = leather_plain(H, W, seed, base='#22150c')
    fc = fc * (1 + 0.04 * fnoise(H, W, max(8.0, H / 3.0), seed + 1))[..., None]
    fc = fc * (0.82 + 0.22 * np.clip(yy / max(1, ry), 0, 1))[..., None]
    bar = (yy >= ry) & (yy < ry + 3 * SS)
    br = brass(H, W, seed + 2, 1.0)
    br = mixc(br, '#f0d890', band01(yy - ry, 0, 1.0 * SS) * 0.4)
    br = mixc(br, '#3a2810', band01(ry + 3 * SS - yy, 0, 1.0 * SS) * 0.6)
    col = np.where(bar[..., None], br, fc)
    col = mixc(col, '#0a0604', band01(ry - yy, 0, 1.0 * SS) * 0.8)
    A = np.clip(ry + 3 * SS - yy + 0.5, 0, 1)
    img = rgba(col, A)
    sh = np.clip(1 - (yy - ry - 3 * SS) / (10 * SS), 0, 1) * (yy >= ry + 3 * SS)
    img = over(rgba(np.broadcast_to(hexc('#050302'), (H, W, 3)).astype(np.float32), sh * 0.6), img)
    return _fin(img)


def scroll_parch(w, h, seed=251, inset=(10, 6, 10, 6)):
    """R2-8: zwoj powiadomien (notification_popup_9) - pergamin B (ostry, wlokna 1 px) z mosiezna listwa u gory i dolu, konce
    ciemniejsze (zwiniete). Tekst gry ciemny (#000000) - pergamin jasny."""
    W, H = w * SS, h * SS
    l, t_, r, b = [int(v * SS) for v in inset]
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    di, nx, ny = sdf_rrect(W - l - r, H - t_ - b, 4 * SS, inset=0.5 * SS)
    d = np.full((H, W), -10.0, np.float32)
    d[t_:t_ + di.shape[0], l:l + di.shape[1]] = di
    nxf = np.zeros((H, W), np.float32)
    nyf = np.zeros((H, W), np.float32)
    nxf[t_:t_ + di.shape[0], l:l + di.shape[1]] = nx
    nyf[t_:t_ + di.shape[0], l:l + di.shape[1]] = ny
    nx, ny = nxf, nyf
    A = np.clip(d + 0.5, 0, 1)
    fc = parchment_b(H, W, seed)
    fc = fc * (1 + 0.05 * fnoise(H, W, 0.7 * SS, seed + 4) + 0.04 * fnoise(H, W, 6 * SS, seed + 5))[..., None]
    fib = np.clip(np.abs(fnoise(H, W, 1.2 * SS, seed + 6, sy=0.25 * SS)) - 1.2, 0, 1)
    fc = fc * (1 - 0.10 * fib)[..., None]
    ex = np.minimum(xx - l, W - r - xx) / (18 * SS)
    roll = np.clip(1 - ex, 0, 1) ** 2
    fc = fc * (1 - 0.35 * roll)[..., None]
    rim = 2.0 * SS   # 299r5 (R4-14): widoczna listwa mosiezna 2 px (rama zelaza 2 px przykrywa zewnetrzne 2 px pasa)
    ey = np.minimum(yy - t_, H - b - yy)
    br = brass(H, W, seed + 7, 0.95)
    col = np.where(((ey < rim + 2.0 * SS) & (d >= 0))[..., None], br, fc)
    col = mixc(col, '#5a4020', band01(ey, rim + 2.0 * SS, rim + 3.0 * SS) * 0.6)
    # 299r4 (R3-15): rama zelaza 2 px wokol pergaminu (mosiezna listwa u gory i dolu lezy wewnatrz ramy)
    ir = iron_grade(iron(H, W, seed + 8, base='#2c2c30', S=SS * 0.8))
    ir = bevel_rim(ir, d, nx, ny, 0.5 * SS, 1.0 * SS, rim='iron', hi=0.7, lo=0.9)
    col = np.where((d < 2.0 * SS)[..., None], ir, col)
    col = mixc(col, '#120c06', band01(d, 1.5 * SS, 2.5 * SS) * 0.8)
    img = rgba(col, A)
    # kute konce: pionowe zelazne okucia (pret zwoju) z dwoma mosieznymi nitami, wystaja 4 px nad i pod pergamin
    cw = int(12 * SS)
    ch = int(min(H - 2 * SS, H - t_ - b + 8 * SS))
    cd, cnx, cny = sdf_rrect(cw, ch, 4 * SS, inset=0.5 * SS)
    cc = iron_grade(iron(ch, cw, seed + 11, base='#34343a', S=SS * 0.8))
    cc = cc * (0.85 + 0.3 * np.exp(-((np.arange(cw, dtype=np.float32) / max(1, cw - 1) - 0.35) / 0.25) ** 2))[None, :, None]
    cc = bevel_rim(cc, cd, cnx, cny, 0.6 * SS, 1.6 * SS, rim='iron', hi=0.8, lo=0.9)
    cap = rgba(cc, np.clip(cd + 0.5, 0, 1))
    D = int(5 * SS)
    for fy in (0.22, 0.78):
        cap = put(cap, rivet(D, 'brass', seed), (cw - D) // 2, int(ch * fy - D / 2))
    cap = drop_shadow(cap, SS, SS, 1.5 * SS, 0.6)
    cy0 = int((H - cap.shape[0]) / 2)
    img = put(img, cap, int(l - cw * 0.55), cy0)
    img = put(img, cap, int(W - r - cw * 0.45 - (cap.shape[1] - cw)), cy0)
    return _fin(drop_shadow(img, SS, 2 * SS, 3 * SS, 0.45))


def tip_bar(w, h, seed=91):
    """Gorna/dolna belka dymka. 299r3 (R2-8): rama zelazo + mosiadz 3-4 px - kuty pas zelaza z mosiezna listwa 1.5 px srodkiem
    (zamiast cienkiej podwojnej zlotej linii), nity na koncach."""
    W, H = w * SS, h * SS
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    col = iron_grade(iron(H, W, seed, base='#2c2a28', S=SS * 0.8))
    col = col * (1.10 - 0.25 * (yy / max(1, H - 1)))[..., None]
    # 299r4 (R3-15): listwa mosiezna 3 px (dymek: rama zelazo + mosiadz 3 px)
    y0 = H * 0.5 - 1.5 * SS
    br = brass(H, W, seed + 1, 1.05)
    bm = (yy >= y0) & (yy < y0 + 3.0 * SS)
    col = np.where(bm[..., None], br, col)
    col = mixc(col, '#0a0806', band01(np.abs(yy - y0), -0.5, 0.6 * SS) * 0.7)
    col = mixc(col, '#8a8e94', band01(yy, 0, 0.8 * SS) * 0.35)
    col = mixc(col, '#050404', band01(H - 1 - yy, 0, 0.8 * SS) * 0.6)
    img = rgba(col, np.ones((H, W), np.float32))
    D = int(min(H * 0.55, 6 * SS))
    if D >= 4 and W > 8 * D:
        for x in (int(2 * SS), int(W - 2 * SS - D)):
            img = put(img, rivet(D, 'brass', seed), x, int((H - D) / 2))
    return _fin(img)


def esc_plate(w, h, seed=16, frame_px=38, stitch_px=30):
    """299r3b (recenzja pkt 4, R2-2): plyta menu Esc (SPGeneral EscapeMenu escape_panel 544x731, region 2x): gladka ciemna skora
    z lekkim swiatlem od gory, rama zelazo 10 px + mosiezna listwa 3 px z kutymi narozami, przeszycie nicia 1 px wzdluz ramy
    i mosiezny kartusz na gornej krawedzi (tabliczka nad przyciskami - napis daje kod menu). Przyciski zaczynaja sie 100 px od gory."""
    base = canvas(w, h, seed=seed, cell_px=168, vign=0.30, band=0)
    W, H = w * SS, h * SS
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    # swiatlo od gory (plyta nie plaska) i przeszycie
    t = np.clip(1 - yy / (H * 0.55), 0, 1) ** 2
    lightm = rgba(np.broadcast_to(hexc('#6a4a2c'), (H, W, 3)).astype(np.float32), t * 0.16)
    d, nx, ny = sdf_rrect(W, H, 3 * SS)
    g = stitch_px * SS
    horiz = np.minimum(yy, H - 1 - yy) < np.minimum(xx, W - 1 - xx)
    run = np.where(horiz, xx, yy)
    dash = (np.mod(run, 9.0 * SS) < 5.5 * SS).astype(np.float32)
    th = band01(np.abs(d - g), -0.5, 0.75 * SS) * dash
    holes = band01(np.abs(d - g), -0.5, 1.1 * SS) * (1 - dash) * 0.6
    st = np.zeros((H, W, 4), np.float32)
    st = over(st, rgba(np.broadcast_to(hexc('#0a0604'), (H, W, 3)).astype(np.float32), holes))
    st = over(st, rgba(np.broadcast_to(hexc('#8a6a3e'), (H, W, 3)).astype(np.float32), th * 0.85))
    out = over(base, _fin(over(lightm, st)))
    out = over(out, frame(w, h, frame_px, 'iron', seed=seed + 3))
    cw, ch = int(round(w * 0.40)), int(round(32 * w / 544.0))
    ct = drop_shadow(cartouche(cw, ch, seed=seed + 5, ends=True, ears=True, notch=0.7, rhomb_gap=6), K, 2 * K, 4 * K, 0.6)
    # ozdoba kartusza (nie pusta szczelina): mosiezna podzialka z rombem srodkowym i dwoma malymi
    OW, OH = int(cw * 0.62) * SS, ch * SS
    oy, ox = np.mgrid[0:OH, 0:OW].astype(np.float32) + 0.5
    cy, cx = OH / 2.0, OW / 2.0
    fade = np.clip(1 - np.abs(ox - cx) / (OW / 2.0), 0, 1) ** 0.7
    m = band01(np.abs(oy - cy), -0.5, 0.9 * SS * (w / 544.0)) * fade
    for (rx, rr) in ((cx, OH * 0.26), (cx - OW * 0.22, OH * 0.12), (cx + OW * 0.22, OH * 0.12)):
        m = np.maximum(m, np.clip(rr - (np.abs(ox - rx) + np.abs(oy - cy)) + 0.5, 0, 1))
    orn = drop_shadow(emboss_glyph(np.zeros((OH, OW, 4), np.float32), m, depth=SS), SS, SS, SS, 0.6)
    orn = _fin(orn)
    py = int(round(4 * w / 544.0 * K)) + (ct.shape[0] - orn.shape[0]) // 2 - int(K)
    out = put(out, ct, int(round((w * K - ct.shape[1]) / 2.0)), int(round(4 * w / 544.0 * K)))
    out = put(out, orn, int(round((w * K - orn.shape[1]) / 2.0)), py)
    return out
