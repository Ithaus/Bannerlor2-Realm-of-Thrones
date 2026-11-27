# -*- coding: utf-8 -*-
# 299r1: rodzina B dolnego paska mapy - trzy nowe style z makiet b299/pasek-prop (decyzja Jeffa):
#   6 = "C1 Pergamin w zelazie" (domyslny)  -> Pasek623/6_parchment_iron   (makieta C1, skrypt _c/paskiC.py)
#   7 = "B4 Obsydian Smoczej Skaly"          -> Pasek623/7_obsidian         (makieta B4, skrypt _b/pasekB.py)
#   8 = "B2 Czarny dab i zelazo"             -> Pasek623/8_black_oak        (makieta B2, skrypt _b/pasekB.py)
#   9 = dawny styl 6 "Skora i czarne zelazo" -> Pasek623/9_leather_iron     (pasek.py; panele jak tu - PANELS)
# Te same nazwy, klucze manifestu, polozenia w atlasie co 9_leather_iron / 1_parchment. Inne niz wzor sa TYLKO szerokosci paneli (w, game_w,
# nine_slice): panele maja rozmiar, w jakim kod je rysuje na ekranie 4K (2 px PNG = 1 j. gry = 1 px ekranu 3840x2160 przy skali 2), zeby srodek
# panelu nie byl powiekszany (skarga Jeffa: "brzydkie piksele/plamy" pergaminu = mala tekstura rozciagnieta). Lewy 1240 px (nawigacja ok. 620 j.),
# srodek 944 px (MapBarSkin623.CW = 472 j.), prawy 1440 px (liczby ok. 712 j.); wysokosci jak wzor (62 / 86 / 100 j.).
# Ikony: B4 i B2 - mosiezne ikony stylu 9 (jak na makietach). C1 - nawigacja i przycisk zbiorki w mosiadzu (stoja w gniazdach z zelaza), a ikony
# liczb (info_*) i strzalka rozwijania stoja na pergaminie - ciemny atrament z jasnym brzegiem (makieta C1, tryb 'ink'); bieg czasu (speed_*) od 299r4 mosiadz.
# Napisy C1: liczby i data ciemnym atramentem (manifest colours.text), przyciski Army/Fleet/Ledger/Camp (299r5: skora w mosiadzu jak styl 9) z jasnym napisem.
# Uruchom z korzenia repo: python -I tools/stylB/pasek_rodzina.py [6 7 8] [--podglad <zdjecie 4K stylu 6> <katalog>]
import os, sys, math, json, copy
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import stylB_core as C
import pasek as Pk

P623 = os.path.join(C.IMAGES, 'Pasek623')
SRC9 = os.path.join(P623, '9_leather_iron')
FOLDER = {6: '6_parchment_iron', 7: '7_obsidian', 8: '8_black_oak'}
NAME = {6: 'C1 Parchment in iron (B)', 7: 'B4 Dragonstone obsidian (B)', 8: 'B2 Black oak and iron (B)'}
# rozmiar paneli w px PNG (= px ekranu 4K) i marginesy rogow (nie rozciagane)
# 299r2b (recenzja: okucie L 44 px wchodzilo w rozciagany srodek, nit na granicy 32 px): boki 9-slice min. 48 px
PANELS = {'panel_left': (1240, 124, 48, 48), 'panel_centre': (944, 172, 72, 72), 'panel_right': (1440, 200, 48, 48)}

C.PAL.update({
    'gold': ['#3a2808', '#7a5a18', '#c9a23f', '#e8c868', '#fff0b8'],
    'dsteel': ['#101114', '#202329', '#3a3d44', '#626872', '#b4bac4'],
    'brass_dk': ['#1c1406', '#433016', '#7a5c2c', '#9c7c46', '#c8aa70'],
    'biron': ['#0a0a0c', '#18181b', '#2c2c30', '#4a4a50', '#8a8a90'],
})
hexc, gblur, fnoise = C.hexc, C.gblur, C.fnoise


# ---------------------------------------------------------------- pomocnicze
def grid(h, w):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    return yy + 0.5, xx + 0.5


def sdf_rrect(h, w, x0, y0, x1, y1, r):
    """Odleglosc ze znakiem od brzegu prostokata z zaokraglonymi rogami (dodatnia w srodku)."""
    yy, xx = grid(h, w)
    cx, cy, hx, hy = (x0 + x1) / 2, (y0 + y1) / 2, (x1 - x0) / 2, (y1 - y0) / 2
    qx = np.abs(xx - cx) - (hx - r)
    qy = np.abs(yy - cy) - (hy - r)
    out = np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r
    return -out


def sdf_chamfer(h, w, x0, y0, x1, y1, c):
    pts = [(x0 + c, y0), (x1 - c, y0), (x1, y0 + c), (x1, y1 - c), (x1 - c, y1), (x0 + c, y1), (x0, y1 - c), (x0, y0 + c)]
    return C.sdf_poly(w, h, pts)[0]


def cov(d):
    return np.clip(d + 0.5, 0, 1)


def blend(cv, rgb, a):
    a = np.clip(a, 0, 1)[..., None]
    cv[:] = cv * (1 - a) + rgb * a


def ramp(pal, t):
    return C.ramp(pal, t)


def metal(Hm, pal, k=1.0, spec=0.55, shin=22, seed=0, rough=0.035, contrast=1.7):
    """Metal z mapy wysokosci (paskiC.metal): RGB 0..255."""
    h, w = Hm.shape
    gy, gx = np.gradient(Hm)
    nx, ny = -gx * k, -gy * k
    nn = np.sqrt(nx * nx + ny * ny + 1)
    L, Hf = C.LIGHT, C.HALF
    d = (nx * L[0] + ny * L[1] + L[2]) / nn
    t = np.clip(0.5 + (d - L[2]) * contrast, 0, 1)
    if rough:
        t = t + fnoise(h, w, 0.8, seed) * rough * 0.5 + fnoise(h, w, 5, seed + 1, 1.2) * rough
    col = ramp(C.PAL[pal], t)
    s = np.clip((nx * Hf[0] + ny * Hf[1] + Hf[2]) / nn, 0, 1) ** shin * spec
    return col + s[..., None] * hexc(C.PAL[pal][-1])


def lightmap(Hm, k=1.0):
    LV = np.array([-0.45, -0.65, 0.61], np.float32); LV /= np.linalg.norm(LV)
    HV = LV + np.array([0, 0, 1], np.float32); HV /= np.linalg.norm(HV)
    gy, gx = np.gradient(Hm)
    nx, ny = -gx * k, -gy * k
    nn = np.sqrt(nx * nx + ny * ny + 1)
    d = (nx * LV[0] + ny * LV[1] + LV[2]) / nn
    s = np.clip((nx * HV[0] + ny * HV[1] + HV[2]) / nn, 0, 1)
    return d / LV[2], s


def bevel_d(d, r):
    """Wypuklosc od brzegu ksztaltu (d - odleglosc do brzegu): 0 na brzegu -> 1 po r px."""
    return np.clip(d / r, 0, 1) * cov(d)


def rivet_img(D, pal, seed=0):
    yy, xx = np.mgrid[0:D, 0:D].astype(np.float32)
    c = D / 2 - 0.5
    rr = np.sqrt((xx - c) ** 2 + (yy - c) ** 2)
    R = D / 2 - 1
    Hm = np.sqrt(np.clip(R * R - rr * rr, 0, None)) * 0.8
    A = np.clip(R - rr + 0.5, 0, 1)
    col = metal(Hm, pal, k=1.0, spec=0.9, shin=26, seed=seed, rough=0.02)
    return np.dstack([np.clip(col / 255, 0, 1), A]).astype(np.float32)


def put_rivet(cv, A, cx, cy, D, pal, seed=0, shadow=0.6):
    """Nit na plotnie RGB (cv 0..255) z cieniem w prawo-dol; A - alfa panelu (nit poza panelem nie istnieje)."""
    h, w = cv.shape[:2]
    rv = rivet_img(D, pal, seed)
    x, y = int(round(cx - D / 2)), int(round(cy - D / 2))
    if shadow:
        sh = np.zeros((h, w), np.float32)
        x0, y0 = x + 1, y + 2
        xs0, ys0, xs1, ys1 = max(0, x0), max(0, y0), min(w, x0 + D), min(h, y0 + D)
        if xs1 > xs0 and ys1 > ys0:
            sh[ys0:ys1, xs0:xs1] = rv[ys0 - y0:ys1 - y0, xs0 - x0:xs1 - x0, 3]
        cv *= (1 - gblur(sh, 1.6) * shadow)[..., None]
    x0, y0, x1, y1 = max(0, x), max(0, y), min(w, x + D), min(h, y + D)
    if x1 <= x0 or y1 <= y0:
        return
    s = rv[y0 - y:y1 - y, x0 - x:x1 - x]
    a = s[..., 3:4]
    cv[y0:y1, x0:x1] = s[..., :3] * 255 * a + cv[y0:y1, x0:x1] * (1 - a)


def to_rgba(col255, A):
    return np.dstack([np.clip(col255 / 255.0, 0, 1), np.clip(A, 0, 1)]).astype(np.float32)


# ---------------------------------------------------------------- materialy (pelna rozdzielczosc docelowa, bez skalowania)
def parchment_c1(h, w, seed=3, base='#ab874f'):
    """Pergamin C1 (paskiC.parchment). Baza jasniejsza niz makieta (#94713e) - kontrast atramentu liczb >= 4,5:1."""
    b = hexc(base)
    n = (fnoise(h, w, 90, seed) * 0.055 + fnoise(h, w, 26, seed + 1) * 0.035 + fnoise(h, w, 7, seed + 2) * 0.016 +
         fnoise(h, w, 1.6, seed + 4) * 0.008 + fnoise(h, w, 0.6, seed + 7) * 0.006)
    fib = fnoise(h, w, 4, seed + 3, 0.7) * 0.006 + fnoise(h, w, 0.7, seed + 8, 4) * 0.005
    spots = np.clip(fnoise(h, w, 10, seed + 5) - 2.5, 0, None) * 0.06 + np.clip(fnoise(h, w, 30, seed + 9) - 2.0, 0, None) * 0.05
    col = b * (1 + n + fib - spots)[..., None]
    warm = np.clip(fnoise(h, w, 60, seed + 6), 0, None) * 0.05
    col[..., 2] *= (1 - warm)
    col[..., 1] *= (1 - warm * 0.4)
    return col


def solid_iron(h, w, seed=41):
    b = hexc('#1c1c20')
    brush = fnoise(h, w, 10, seed, 0.6) * 0.022 + fnoise(h, w, 0.7, seed + 1) * 0.012 + fnoise(h, w, 40, seed + 2) * 0.05
    return b * (1 + brush)[..., None]


def obsidian(h, w, seed, ox=0):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    X = xx + ox
    n1 = fnoise(h, w, 120, seed, 60)
    n2 = fnoise(h, w, 30, seed + 1, 20)
    t = np.clip(0.4 + 0.08 * n1 + 0.05 * n2, 0, 1)
    col = ramp(['#060608', '#0d0d11', '#16161c', '#22222a'], t)
    tur = (np.abs(fnoise(h, w, 90, seed + 2, 60)) * 0.5 + np.abs(fnoise(h, w, 30, seed + 3, 20)) * 0.3
           + np.abs(fnoise(h, w, 8, seed + 5, 6)) * 0.02)
    v1 = np.sin((X * 0.0021 + yy * 0.0050) * 2 * np.pi + tur * 4.2)
    v2 = np.sin((X * 0.0047 - yy * 0.0031) * 2 * np.pi + tur * 6.0 + 1.7)
    vein = np.exp(-(np.abs(v1) / 0.06) ** 2) * 0.30 + np.exp(-(np.abs(v2) / 0.03) ** 2) * 0.07
    vein *= np.clip(0.35 + 0.7 * fnoise(h, w, 110, seed + 4, 70), 0, 1)
    cloud = np.clip(fnoise(h, w, 45, seed + 6, 30), 0, None) * 0.05
    vein = gblur(vein, 1.6) + cloud
    # recenzja 299r1: zylki w grze prawie niewidoczne (pole za plaskie) - mocniejsze i jasniejsze niz makieta (x1.9, kontrast przez potege)
    vein = np.clip(vein, 0, None) ** 0.85
    return col + vein[..., None] * hexc('#8a8692') * 1.05


def oak(h, w, seed, plank=44, off=0, dark=1.0):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    yyo = yy + off
    pid = np.floor(yyo / plank)
    r = np.random.default_rng(seed)
    pv = r.uniform(-1, 1, 64)
    pshift = r.uniform(0, 2000, 64)
    idx = pid.astype(int) % 64
    warp = fnoise(h, w, 220, seed, 14) * 9 + fnoise(h, w, 60, seed + 9, 6) * 2.5
    ph = (yyo + warp + pshift[idx]) * (0.30 + 0.12 * (pv[idx] + 1) / 2)
    g = np.sin(ph) * 0.6 + np.sin(ph * 2.3 + 1.0) * 0.4
    fib = fnoise(h, w, 30, seed + 2, 0.9)
    fine = fnoise(h, w, 1.2, seed + 3, 0.8)
    t = 0.47 + 0.11 * g + 0.06 * fib   # recenzja 299r1: sloje jasniejsze i wyrazniejsze (bylo 0.45 + 0.09) + 0.03 * fine + 0.06 * pv[idx]
    t += np.clip(fnoise(h, w, 9, seed + 4, 0.8) - 1.9, 0, None) * 0.25
    col = ramp(['#0b0806', '#17110c', '#231a12', '#33261a'], np.clip(t, 0, 1)) * dark * 1.13
    fy = yyo % plank
    seam = np.exp(-(fy / 1.3) ** 2) + np.exp(-((fy - plank) / 1.3) ** 2)
    bump = 0.25 * g + 0.5 * fib + 0.08 * fine + np.clip(np.minimum(fy, plank - fy) / 4.0, 0, 1) * 4.0
    col *= (1 - 0.55 * np.clip(seam, 0, 1))[..., None]
    return col, bump


# ---------------------------------------------------------------- panele
def panel_c1(key, W, H, seed):
    """Panel C1: pergamin, rama czarnego zelaza (walek), nity, winieta i przypalenie przy ramie; dol otwarty (pod krawedzia ekranu, jak makieta).
    299r2 (krytyka R1 M5: rama 3-4 px bez nitow i narozy): rama 20 px PNG = 10 j. (lewy 16 px - nad gniazdami nawigacji), mosiezna listwa
    3 px po wewnetrznej stronie, nity co 160 px, kute okucia L z nitami na gornych rogach."""
    fw = 16 if key == 'panel_left' else 20
    d = sdf_rrect(H, W, 0, 0, W, H + 40, 16)
    A = cov(d)
    # 299r2b (recenzja M1: pasek #a9844c ciemniejszy i bardziej pomaranczowy od arkuszy #c8a86f na tym samym ekranie): wspolny pergamin B
    # (C.parchment, srodek C.PARCH) - jakosc, styl paska bez zmian; parchment_c1 zostaje tylko dla porownan
    cv = C.parchment(W, H, seed)
    v = np.exp(-np.clip(d - fw, 0, None) / 34) * 0.32
    cv *= (1 - v * A)[..., None]
    s = np.where(d > fw, np.exp(-np.clip(d - fw, 0, None) / 5.0), 0) * 0.5
    cv *= (1 - s)[..., None]
    if key != 'panel_left':
        al = np.clip(1.4 - np.abs(d - (fw + 7)), 0, 1)
        blend(cv, hexc('#3a2814'), al * 0.85)
    # rama: walek z rowkiem (paskiC.frame_ring 'roll')
    tt = np.clip(d / fw, 0, 1)
    Af = cov(d) * np.clip(fw - d + 0.5, 0, 1)
    hgt = np.where(tt < 0.62, np.clip(np.sin(np.pi * tt / 0.62), 0, 1) ** 0.7,
                   0.55 * np.clip(np.sin(np.pi * np.clip((tt - 0.68) / 0.32, 0, 1)), 0, 1) ** 0.8)
    blend(cv, metal(gblur(hgt * fw * 0.42, 0.6), 'biron', seed=seed + 3), Af)
    # mosiezna listwa 3 px na wewnetrznym brzegu ramy (jak arkusze B)
    bl = cov(d - (fw - 3)) * np.clip(fw - d + 0.5, 0, 1)
    blend(cv, metal(gblur(np.clip((d - (fw - 3)) / 3, 0, 1) * 2.0, 0.6), 'brass', spec=0.6, seed=seed + 5, rough=0.03), bl)
    c = (fw - 3) / 2
    # kute okucia L na gornych rogach (zelazo z faza) - zakrywaja zaokraglony rog ramy
    cw = 44   # w gornym wycinku 9-slice (top 44 px)
    for sx in (0, 1):
        m = np.zeros((H, W), np.float32)
        X = 0 if sx == 0 else W - cw
        m[0:fw + 4, X:X + cw] = 1
        XX = 0 if sx == 0 else W - fw - 4
        m[0:min(H, cw), XX:XX + fw + 4] = 1
        m = gblur(m, 0.6) * A
        Hb = gblur(m, 2.5) * 2 + fnoise(H, W, 5, seed + 40 + sx) * 0.06
        blend(cv, metal(Hb * 3, 'biron', k=0.8, spec=0.5, seed=seed + 41 + sx, rough=0.02), m)
        sh = gblur(C.shift(m, 2, 3), 2.5) * (1 - m) * 0.45 * A
        cv *= (1 - sh)[..., None]
        put_rivet(cv, A, (fw + 4) / 2 if sx == 0 else W - (fw + 4) / 2, (fw + 4) / 2, 13, 'brass', seed=7 + sx)
        put_rivet(cv, A, cw - 14 if sx == 0 else W - cw + 14, (fw + 4) / 2, 10, 'brass', seed=9 + sx)   # 299r2b: nit w stalym wycinku (< 48 px)
        if H > cw + 4:
            put_rivet(cv, A, (fw + 4) / 2 if sx == 0 else W - (fw + 4) / 2, cw - 12, 10, 'brass', seed=11 + sx)
    step = 160
    for x in np.arange(cw + step * 0.6, W - cw - step * 0.3, step):
        put_rivet(cv, A, x, c, 11, 'biron', seed=int(x))
    return to_rgba(cv, A)


def panel_b(var, key, W, H, seed):
    """Panel B4 / B2 (pasekB.build bez gniazd i napisow): pole, oswietlenie, obrzeze, intarsja, nity, okucia, rozety."""
    FW = 11
    oy = {'panel_left': 2036, 'panel_centre': 1990, 'panel_right': 1964}[key]
    ox = {'panel_left': 0, 'panel_centre': 1452, 'panel_right': 2416}[key]
    if var == 'B2':
        col, bump = oak(H, W, seed, off=oy % 44)
    else:
        col, bump = obsidian(H, W, seed, ox=ox), np.zeros((H, W), np.float32)
    col = col.astype(np.float32)
    d_out = sdf_rrect(H, W, 0, 0, W, H, 10)
    d_in = sdf_rrect(H, W, FW, FW, W - FW, H - FW, 5)
    outer, inner = cov(d_out), cov(d_in)
    rim = np.clip(outer - inner, 0, 1)
    Hm = bump * (0.12 if var != 'B4' else 0.02)
    dmap, smap = lightmap(Hm, 1.0)
    gloss = 0.06 if var == 'B2' else 0.0
    col = col * np.clip(1 + (dmap - 1) * 1.1, 0.3, 1.8)[..., None] + (smap ** 30 * gloss * 255)[..., None]
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    if var == 'B4':
        refl = np.clip(1 - yy / (H * 0.55), 0, 1) ** 2 * 0.10
        diag = np.exp(-(((xx + (yy + oy) * 1.6 + ox) % 900 - 450) / 120) ** 2) * 0.05
        col = col + (refl + diag)[..., None] * hexc('#c8c8d4') * inner[..., None]
    sh = C.shift(1 - inner, 3, 3)
    col *= (1 - 0.55 * gblur(sh * inner, 3.0))[..., None]
    if var == 'B4':
        Hr = bevel_d(d_out, 4) * 1.5
        dm, sm = lightmap(Hr * 3, 1.0)
        oc = obsidian(H, W, seed + 9, ox=ox)
        rc = oc * 1.4 * np.clip(1 + (dm - 1) * 1.5, 0.2, 2.5)[..., None] + (sm ** 40 * 0.55 * 255)[..., None]
        blend(col, rc, rim)
    else:
        Hr = bevel_d(d_out, 3) + bevel_d(np.minimum(d_out, FW - d_out), 3)
        Hr += fnoise(H, W, 5, seed + 11) * 0.06 + fnoise(H, W, 30, seed + 12) * 0.08
        blend(col, metal(Hr * 3, 'biron', k=0.8, spec=0.5, seed=seed + 13, rough=0.02, contrast=1.6), rim)
    # intarsja (B4 zloto, B2 ciemny mosiadz) wewnatrz obrzeza
    il = np.clip(cov(sdf_rrect(H, W, FW + 2, FW + 2, W - FW - 2, H - FW - 2, 4)) - cov(sdf_rrect(H, W, FW + 5, FW + 5, W - FW - 5, H - FW - 5, 3)), 0, 1)
    if key == 'panel_left':
        il[20:, :] = 0   # jak makieta: pod gornym brzegiem gniazd nawigacji bez listwy (gniazda sa osobnymi obrazkami)
        il[20:, :FW + 6] = np.clip(cov(sdf_rrect(H, W, FW + 2, FW + 2, W - FW - 2, H - FW - 2, 4)) - cov(sdf_rrect(H, W, FW + 5, FW + 5, W - FW - 5, H - FW - 5, 3)), 0, 1)[20:, :FW + 6]
        il[20:, W - FW - 6:] = np.clip(cov(sdf_rrect(H, W, FW + 2, FW + 2, W - FW - 2, H - FW - 2, 4)) - cov(sdf_rrect(H, W, FW + 5, FW + 5, W - FW - 5, H - FW - 5, 3)), 0, 1)[20:, W - FW - 6:]
    blend(col, metal(gblur(il, 0.7) * 4.0, 'gold' if var == 'B4' else 'brass_dk', spec=0.8, seed=seed + 21, rough=0.03), il)
    if var == 'B2':
        pts = [(FW / 2 + 1, FW / 2 + 1), (W - FW / 2 - 1, FW / 2 + 1)]
        for x in np.arange(150, W - 75, 150):
            pts.append((x, FW / 2 + 0.5))
        for px, py in pts:
            if key == 'panel_centre' and abs(px - W / 2) < 90:
                continue
            put_rivet(col, outer, px, py, 12, 'biron', seed=int(px))
        # okucia naroznikowe L z zelaza na gornych rogach
        cw = 46
        for sx in (0, 1):
            X = 0 if sx == 0 else W - cw
            XX = 0 if sx == 0 else W - FW
            m = np.zeros((H, W), np.float32)
            m[0:FW, X:X + cw] = 1
            m[0:min(H, cw), XX:XX + FW] = 1
            m = gblur(m, 0.6) * outer
            Hb = gblur(m, 2.5) * 2 + fnoise(H, W, 5, seed + 40 + sx) * 0.06
            blend(col, metal(Hb * 3, 'biron', k=0.8, spec=0.5, seed=seed + 41 + sx, rough=0.02), m)
            put_rivet(col, outer, (FW / 2 + 1) if sx == 0 else W - FW / 2 - 1, FW / 2 + 1, 10, 'biron')
            put_rivet(col, outer, 30 if sx == 0 else W - 30, FW / 2 + 0.5, 8, 'biron')
            if H > 40:
                put_rivet(col, outer, (FW / 2 + 0.5) if sx == 0 else W - FW / 2 - 0.5, 32, 8, 'biron')
    if var == 'B4':
        D = 27
        ry, rx = np.mgrid[0:D, 0:D].astype(np.float32)
        rr = np.sqrt((rx - D / 2 + 0.5) ** 2 + (ry - D / 2 + 0.5) ** 2)
        ang = np.arctan2(ry - D / 2 + 0.5, rx - D / 2 + 0.5)
        petal = (D / 2 - 1) * (0.72 + 0.28 * np.cos(ang * 8))
        Ar = np.clip(petal - rr + 0.5, 0, 1)
        Hb = np.sqrt(np.clip(1 - (rr / (D / 2)) ** 2, 0, 1)) * 3 + np.cos(ang * 8) * 0.4
        Lr = metal(Hb * 2, 'gold', spec=0.9, seed=seed + 60)
        for px in (FW + 10, W - FW - 10):
            x0, y0 = int(px - D / 2), int(FW + 3.5 - D / 2)
            reg = col[y0:y0 + D, x0:x0 + D]
            a = Ar[:reg.shape[0], :reg.shape[1], None]
            reg[:] = Lr[:reg.shape[0], :reg.shape[1]] * a + reg * (1 - a)
    return to_rgba(np.clip(col, 0, 255), outer)


# ---------------------------------------------------------------- gniazda nawigacji, przyciski
def well_c1(w, h, st, seed):
    """Gniazdo C1 (paskiC.tile_well): zelazo, cien od gory-lewej, rant 3,5 px; dol otwarty. pressed - mosiezny rant + poswiata, hover - jasniejszy rant."""
    dt = sdf_rrect(h, w, 1, 1, w - 1, h + 20, 6)
    ins = cov(dt)
    fill = solid_iron(h, w, seed)
    if st == 'pressed':
        fill = fill * 1.15
    elif st == 'hover':
        fill = fill * 1.22
    cv = fill.copy()
    o = 1 - ins
    o2 = np.maximum(C.shift(o, 3, 3), o)
    cv *= (1 - gblur(o2, 4.5) * ins * 0.75)[..., None]
    if st in ('pressed', 'hover'):
        g = np.exp(-np.clip(dt, 0, None) / 12) * ins * (0.30 if st == 'pressed' else 0.16)
        cv = cv + hexc('#b8862e' if st == 'pressed' else '#c9a860')[None, None] * g[..., None]
    rw = 3.5
    A = np.clip(-dt + rw + 0.5, 0, 1) * ins
    hh = np.clip(np.sin(np.pi * np.clip(dt / rw, 0, 1)), 0, 1) ** 0.7
    pal = 'brass' if st == 'pressed' else 'biron'
    rc = metal(gblur(hh * 2.2, 0.5), pal, seed=7 + seed)
    if st == 'hover':
        rc = rc * 1.45
    blend(cv, rc, A)
    return to_rgba(cv, ins)


def well_b(var, w, h, st, seed):
    """Gniazdo B4/B2 (pasekB): wneka w materiale pola (sciete rogi 7 px), cien wneki, ring 3 px (B4 zloto, B2 zelazo); pressed ciemniej
    + jasny ring i poswiata, hover jasniejszy ring."""
    d = sdf_chamfer(h, w, 1, 2, w - 1, h - 2, 7)
    m = cov(d)
    if var == 'B2':
        col, _ = oak(h, w, seed, off=seed % 44)
        dk = 0.72
    else:
        col = obsidian(h, w, seed, ox=seed * 7)
        dk = 0.85
    dk *= 0.72 if st == 'pressed' else 1.0
    col = col * dk
    if st == 'hover':
        col = col * 1.25
    occl = np.clip(m - gblur(C.shift(m, 4, 4), 2.5), 0, 1)
    col *= (1 - 0.55 * occl)[..., None]
    ring = cov(d) * np.clip(3.5 - d, 0, 1)
    # 299r5 (kryt-r4 R4-81): B2 - gniazda z mosieznym rantem (jak plakietki), jeden material z akcentem mosiadzu
    pal = 'gold' if var == 'B4' else 'brass_dk'
    rc = metal(gblur(ring, 0.8) * 2.5, pal, spec=0.5, seed=seed + 31, rough=0.04)
    if st == 'hover':
        rc = rc * 1.3
    blend(col, rc, ring * (0.9 if var != 'B4' else 0.85))
    if st in ('pressed', 'hover'):
        g = np.exp(-np.clip(d - 3, 0, None) / 10) * (d > 3) * (0.22 if st == 'pressed' else 0.12)
        col = col + hexc('#c9a23f')[None, None] * g[..., None]
    return to_rgba(np.clip(col, 0, 255), m)


def button(style, w, h, st, seed):
    """Przycisk (Army/Fleet/Ledger/Camp, zbiorka, przyciski biegu): C1 zelazo w zelaznym rancie, B4 obsydian w zlotym, B2 dab w zelaznym."""
    if style == 6:
        dt = sdf_rrect(h, w, 2, 2, w - 3, h - 4, 7)
        ins = cov(dt)
        cv = solid_iron(h, w, seed) * 1.1
        top = np.clip(np.mgrid[0:h, 0:w][0].astype(np.float32) / h, 0, 1)
        cv *= (1 + (0.10 - 0.2 * top) * ins)[..., None]
        rw = 4.0
        A = ins * np.clip(rw - dt + 0.5, 0, 1)
        hh = np.clip(np.sin(np.pi * np.clip(dt / rw, 0, 1)), 0, 1) ** 0.7
        blend(cv, metal(gblur(hh * 2.6, 0.5), 'biron', seed=seed), A)
        s = np.where(dt > rw, np.exp(-np.clip(dt - rw, 0, None) / 3), 0) * 0.35
        cv *= (1 - s)[..., None]
        sh = gblur(C.shift(ins, 2, 3), 4) * 0.6 * (1 - ins)
        img = to_rgba(cv, ins)
        under = np.zeros_like(img); under[..., 3] = sh
        img = C.over(under, img)
        d = dt
    else:
        var = 'B4' if style == 7 else 'B2'
        d = sdf_chamfer(h, w, 2, 2, w - 3, h - 4, 6)
        m = cov(d)
        insd = d - 3
        ins = cov(insd)
        ring = np.clip(m - ins, 0, 1)
        if var == 'B2':
            pc, _ = oak(h, w, seed + 70, plank=400, dark=1.25)
            pc *= (1 + 0.15 * np.clip(fnoise(h, w, 2, seed), -1, 1))[..., None]
            rp = 'brass_dk'   # 299r5 (R4-81): plakietki B2 w mosieznym rancie (bylo zelazo - szara plytka)
        else:
            pc = obsidian(h, w, seed + 70, ox=300 + seed)
            yy = np.mgrid[0:h, 0:w][0].astype(np.float32)
            pc = pc * 1.25 + (np.clip(1 - yy / (h * 0.5), 0, 1) ** 2 * 0.10)[..., None] * 200
            rp = 'gold'
        cv = pc.copy()
        blend(cv, metal(gblur(ring, 0.8) * 3, rp, spec=0.8 if rp == 'gold' else 0.5, seed=seed + 71), ring)
        sh = gblur(C.shift(m, 2, 3), 3) * 0.6 * (1 - m)
        img = to_rgba(np.clip(cv, 0, 255), m)
        under = np.zeros_like(img); under[..., 3] = sh
        img = C.over(under, img)
    if st == 'hover':
        img = C.inner_glow(C.tone(img, 1.18), d, 3.5, a=0.30, width=max(3.0, min(w, h) * 0.10))
    elif st == 'pressed':
        img = C.state_variant(img, 'pressed')
    elif st == 'disabled':
        img = C.state_variant(img, 'disabled')
    return img


# ---------------------------------------------------------------- tarcza
def dial(style, size=150, full=False, face_src=None):
    """Obwodka tarczy (srodek r=56 px przezroczysty - gra przycina obraz dnia/nocy na r=29 j.): C1 zelazny walek z 48 karbami, B4 dwa zlote
    waleczki z rowkiem, B2 zelazo z 8 nitami. full - z tarcza z pergaminu (dial_full)."""
    h = w = size
    c = size / 2
    yy, xx = grid(h, w)
    rr = np.hypot(xx - c, yy - c)
    r0 = 56.0
    r1 = {6: 75.0, 7: 70.0, 8: 72.0}[style]
    r1 = min(r1, c - 1.0)
    cv = np.zeros((h, w, 3), np.float32)
    A = np.zeros((h, w), np.float32)
    if full:
        face = C.parchment(w, h, 93, base=C.PARCH, wrap=True)
        face = face * (1 - 0.30 * np.clip((rr - w * 0.25) / (w * 0.25), 0, 1) ** 2)[..., None]
        fa = np.clip(r0 + 2 - rr, 0, 1)
        blend(cv, face, fa)
        A = np.maximum(A, fa)
        for k in range(12):
            a = k * math.pi / 6
            for t in np.linspace(0, 1, 12):
                r_ = r0 * 0.70 + r0 * 0.15 * t
                x, y = int(c + r_ * math.cos(a)), int(c + r_ * math.sin(a))
                cv[y:y + 2, x:x + 2] = hexc('#2a1d12')
    # cien wewnatrz tarczy (obraz gry pod spodem) - polprzezroczysty
    ish = np.clip((rr - (r0 - 10)) / 10, 0, 1) * (rr < r0 + 0.5) * 0.45
    if full:
        cv *= (1 - ish)[..., None]
    else:
        A = np.maximum(A, ish)
        if style == 6:
            # 299r2b (recenzja: w srodku tarczy widac granatowy krag gry): cieply polprzezroczysty filtr sepii na obrazie dnia/nocy
            # (obraz dalej czytelny), mocniejszy przy obwodce; kolor pod cieniem ish = ciemny braz zamiast czerni
            sep = np.clip(r0 + 0.5 - rr, 0, 1) * (0.38 + 0.22 * np.clip((rr - r0 * 0.5) / (r0 * 0.5), 0, 1))
            cv[:] = hexc('#4a3218') * (sep / np.maximum(np.maximum(sep, ish), 1e-6))[..., None]
            A = np.maximum(A, sep)
    t = np.clip((rr - r0) / (r1 - r0), 0, 1)
    Ar = np.clip(rr - r0 + 0.5, 0, 1) * np.clip(r1 - rr + 0.5, 0, 1)
    ang = np.arctan2(yy - c, xx - c)
    if style == 6:
        hh = np.where(t < 0.6, np.clip(np.sin(np.pi * t / 0.6), 0, 1) ** 0.7, 0.5 * np.clip(np.sin(np.pi * np.clip((t - 0.66) / 0.34, 0, 1)), 0, 1) ** 0.8)
        tk = (np.abs(((ang / (2 * np.pi) * 48) % 1) - 0.5) > 0.42) & (t > 0.72) & (t < 0.95)
        hh = hh - tk * 0.35
        rc = metal(gblur(hh * (r1 - r0) * 0.45, 0.6), 'brass', spec=0.7, seed=9, rough=0.03)   # 299r2: mosiadz (bylo czarne zelazo)
    else:
        prof = np.sqrt(np.clip(1 - ((rr - (r0 + r1) / 2) / ((r1 - r0) / 2)) ** 2, 0, 1))
        if style == 7:
            Hr = prof * 2.6 - np.exp(-((rr - (r0 + r1) / 2) / 1.1) ** 2) * 1.4
            rc = metal(Hr * 2.5, 'gold', spec=0.7, seed=91, rough=0.02, contrast=2.1)
        else:
            Hr = prof * 2.0
            for k in range(8):
                a = k * np.pi / 4 + np.pi / 8
                px, py = c + math.cos(a) * (r0 + r1) / 2, c + math.sin(a) * (r0 + r1) / 2
                Hr = Hr + np.sqrt(np.clip(1 - ((xx - px) ** 2 + (yy - py) ** 2) / 16.0, 0, 1)) * 2.5
            rc = metal(Hr * 2.5, 'biron', spec=0.5, seed=91, rough=0.02)
    # cien rzucony przez obwodke na zewnatrz
    osh = gblur(np.clip(r1 + 2 - np.hypot(xx - c - 2, yy - c - 3), 0, 1) * (rr > r1 - 1), 3) * 0.55
    if not full:
        cv = cv * (1 - Ar[..., None])
    A = np.maximum(A, osh)
    cv *= (1 - osh * (rr > r1))[..., None] if full else 1
    blend(cv, rc, Ar)
    A = np.maximum(A, Ar)
    # kolor pod cieniem = czern
    return to_rgba(cv, A)


# ---------------------------------------------------------------- ikony C1 (atrament na pergaminie)
def ink_icon(src, level='normal'):
    """Ikona mosiezna stylu 9 -> atrament (makieta C1 'ink'): jasne czesci mosiadzu = najciemniejszy atrament, grawer jasniejszy braz; czarny obrys
    ikony -> jasny brzeg (pergamin rozjasniony), czerwien (wosk) -> ciemna czerwien."""
    A = src[..., 3]
    rgb = src[..., :3] * 255
    l = rgb[..., 0] * 0.299 + rgb[..., 1] * 0.587 + rgb[..., 2] * 0.114
    red = ((rgb[..., 0] - rgb[..., 1]) > 55) & (rgb[..., 0] > 120)
    pal = {'normal': ['#6e4a28', '#40280f', '#1e1208'], 'soft': ['#7a5430', '#4e321a', '#2e1c0c'],
           'hover': ['#5a2a14', '#3a160a', '#1a0804'], 'selected': ['#3a1e0c', '#22100a', '#100604']}[level]
    t = np.clip((l - 60) / 150, 0, 1)
    col = ramp(pal, t)
    col = np.where(red[..., None], hexc('#8e1a12') * np.clip(l / 170, 0.6, 1.1)[..., None], col)
    core = A * np.clip((l - 30) / 25, 0, 1)            # obrys mosiezny (prawie czarny) poza rdzeniem
    rim = np.clip(C.dilate(core, 3) - core, 0, 1) * np.clip(A + 0.3, 0, 1)
    out = to_rgba(np.full(A.shape + (3,), 0, np.float32) + hexc('#f2e2b6'), rim * (0.55 if level != 'selected' else 0.75))
    out = C.over(out, to_rgba(col, core))
    return out


def brass_state(src, level):
    """299r4 (recenzja): stan ikony biegu czasu z czystej ikony mosieznej. Spoczynek: jasnosc 0,74 i cieplejszy odcien (nie szary);
    najechanie: 1,0 i jasna poswiata 0,30; wybrany: 1,10 i ciemny obrys atramentem 0,55 (jasna poswiata na pergaminie ginie)."""
    A = src[..., 3]
    rgb = src[..., :3].copy()
    k, glow = {'rest': (0.74, 0.0), 'hover': (1.0, 0.45), 'selected': (1.10, 0.55)}[level]
    rgb = np.clip(rgb * k, 0, 1)
    if level == 'rest':
        warm = np.array([1.0, 0.93, 0.78], np.float32)
        rgb = np.clip(rgb * warm[None, None], 0, 1)
    body = to_rgba(rgb * 255, A)
    if glow <= 0:
        return body
    halo = np.clip(0.55 * C.dilate(A, 3) + 0.45 * C.dilate(A, 5) - A, 0, 1) * glow
    ring = hexc('#2a1808') if level == 'selected' else hexc('#fff0c0')   # wybrany: ciemny obrys atramentem (na pergaminie widac), najechanie: jasna poswiata
    out = to_rgba(np.zeros(A.shape + (3,), np.float32) + ring, halo)
    return C.over(out, body)


# ---------------------------------------------------------------- zestaw
def load9():
    with open(os.path.join(SRC9, 'manifest.json'), encoding='utf-8') as f:
        m = json.load(f)
    at = C.F(Image.open(os.path.join(SRC9, 'atlas.png')).convert('RGBA')) / 255.0
    return m, at


def cut9(m, at, k):
    r = m['images'][k]['atlas']
    return at[r['y']:r['y'] + r['h'], r['x']:r['x'] + r['w']].copy()


COLOURS = {
    6: {'icon': '#1e1208', 'icon_hover': '#5a2a14', 'icon_selected': '#f6e3a8', 'launch_text': '#ead6a2', 'launch_text_disabled': '#ead6a280',
        'sun': '#e0b85a', 'text': '#1e1208', 'warning': '#681207'},
    7: {'icon': '#d9c38f', 'icon_hover': '#f0d78a', 'icon_selected': '#f6e3a8', 'launch_text': '#ecd9a6', 'launch_text_disabled': '#ecd9a680',
        'sun': '#e8c868', 'text': '#ecd9a6', 'warning': '#f07a66'},
    8: {'icon': '#d9c38f', 'icon_hover': '#f0d78a', 'icon_selected': '#f6e3a8', 'launch_text': '#ead6a2', 'launch_text_disabled': '#ead6a280',
        'sun': '#e0b85a', 'text': '#ead6a2', 'warning': '#f07a66'},
}


def warm_leather(img):
    """299r5 (R4-81): skora stylu 9 jest szarobrazowa - w stylu 6 ocieplona do brazu garbowanej skory (piksele malo nasycone; mosiezny rant
    i napisy/ikony nasycone - bez zmian). img: float 0..1 RGBA."""
    o = img.copy()
    rgb = o[..., :3]
    mx, mn = rgb.max(-1), rgb.min(-1)
    sat = (mx - mn) / np.maximum(mx, 1e-4)
    k = np.clip((0.30 - sat) / 0.15, 0, 1)[..., None]          # 1 dla skory (sat < 0.15), 0 dla mosiadzu (sat > 0.30)
    warm = rgb * np.array([1.30, 1.02, 0.70], np.float32) + np.array([0.010, 0.004, 0.0], np.float32)
    o[..., :3] = np.clip(rgb * (1 - k) + warm * k, 0, 1)
    return o


def build(style):
    m9, at9 = load9()
    var = {7: 'B4', 8: 'B2'}.get(style)
    I = {}
    seed0 = style * 100
    for k, (W, H, L, R) in PANELS.items():
        sd = seed0 + len(k)
        I[k] = panel_c1(k, W, H, sd) if style == 6 else panel_b(var, k, W, H, sd)
    for k, e in m9['images'].items():
        if k in I:
            continue
        w, h = e['atlas']['w'], e['atlas']['h']
        sd = seed0 + w + h
        st = k.rsplit('_', 1)[-1]
        if style == 6 and (k.startswith('navslot_') or k.startswith('btn_launch_') or k.startswith('army_front_') or k.startswith('btn_nav_') or k == 'army_bg'):
            # 299r5 (kryt-r4 R4-81: trzy materialy w jednym pasku - pergamin, zelazne plytki z bialym napisem, zelazne gniazda): w stylu 6 plakietki
            # Army/Fleet/Ledger/Camp, gniazda nawigacji, tabliczka zbiorki i przyciski nawigacji = wtorny material B: skora w mosieznym rancie
            # (te same obrazki co styl 9 - pasek.py), napis serif #ead6a2 (colours.launch_text)
            I[k] = warm_leather(cut9(m9, at9, k))
        elif k.startswith('navslot_'):
            I[k] = well_c1(w, h, st, sd) if style == 6 else well_b(var, w, h, st, sd)
        elif k.startswith('btn_launch_') or k.startswith('army_front_') or k.startswith('btn_nav_') or k.startswith('btn_speed_'):
            I[k] = button(style, w, h, st, sd)
        elif k.startswith('speedbtn_'):
            _, name, st = k.split('_')
            b = button(style, w, h, st, sd)
            g = cut9(m9, at9, 'speed_' + name + ('_hover' if st == 'hover' else ''))
            gh, gw = g.shape[:2]
            s = min(w * 0.6 / gw, h * 0.6 / gh)
            nw, nh = max(1, int(round(gw * s))), max(1, int(round(gh * s)))
            I[k] = C.place(b, C.resize(g, nw, nh), (w - nw) // 2, (h - nh) // 2 - (0 if st != 'pressed' else -2))
        elif k == 'army_bg':
            I[k] = button(style, w, h, 'normal', sd)
        elif k == 'dial_ring':
            I[k] = dial(style, w)
        elif k == 'dial_full':
            I[k] = dial(style, w, full=True)
        elif style == 6 and (k.startswith('info_') or k == 'extend_arrow'):
            I[k] = ink_icon(cut9(m9, at9, k), 'normal')
        elif style == 6 and k.startswith('speed_'):
            # 299r4 (kryt-r3 R3-22) + recenzja: bieg czasu stylu 6 w mosiadzu z czystej wersji 'selected' stylu 9 (bez kreskowania spoczynku);
            # stany rozne jasnoscia i poswiata: spoczynek ciemny cieply mosiadz, najechanie jasny + slaba poswiata, wybrany najjasniejszy + poswiata
            parts = k.split('_')
            lv = parts[-1] if parts[-1] in ('hover', 'selected') else 'rest'
            I[k] = brass_state(cut9(m9, at9, 'speed_' + parts[1] + '_selected'), lv)
        else:
            I[k] = cut9(m9, at9, k)   # ikony nawigacji, ikony ogolne, slonce, zbiorka, rozeta - mosiadz stylu 9 (jak makiety)
    return m9, I


def write(style, m9, I):
    out = os.path.join(P623, FOLDER[style])
    os.makedirs(out, exist_ok=True)
    m = copy.deepcopy(m9)
    ai = m['atlas']
    atlas = np.zeros((ai['h'], ai['w'], 4), np.float32)
    for k, e in m['images'].items():
        img = I[k]
        if k in PANELS:
            W, H, L, R = PANELS[k]
            assert img.shape[:2] == (H, W), (k, img.shape)
            e['w'], e['h'], e['game_w'], e['game_h'] = W, H, W // 2, H // 2
            e['nine_slice'] = dict(e['nine_slice'], left=L, right=R)
            nt = ' (299r1: size of the panel on a 4K screen, the stretched middle is not enlarged)'
            if nt not in e.get('note', ''):   # wzor 9 ma juz ten dopisek
                e['note'] = e.get('note', '') + nt
        else:
            r = e['atlas']
            assert img.shape[:2] == (r['h'], r['w']), (k, img.shape, r)
            atlas[r['y']:r['y'] + r['h'], r['x']:r['x'] + r['w']] = img
        if 'file' in e:
            C.save_png(img, os.path.join(out, e['file']))
    C.save_png(atlas, os.path.join(out, ai.get('file', 'atlas.png')))
    m['colours'] = dict(COLOURS[style])
    m['name'] = NAME[style]
    m['style'] = style
    with open(os.path.join(out, 'manifest.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(m, f, ensure_ascii=True, indent=1, sort_keys=True)
        f.write('\n')
    # kontrola zapisu (dysk C bywa, ze zeruje pliki): kazdy PNG czyta sie, ma wymiary i nie jest pusty
    bad = []
    for fn in os.listdir(out):
        p = os.path.join(out, fn)
        if os.path.getsize(p) < 64:
            bad.append(fn)
        elif fn.endswith('.png'):
            a = np.asarray(Image.open(p).convert('RGBA'))
            if a[..., 3].max() == 0:
                bad.append(fn)
    if bad:
        raise RuntimeError('%s: zle pliki po zapisie: %s' % (out, bad))
    return out


if __name__ == '__main__':
    args = [a for a in sys.argv[1:]]
    styles = [int(a) for a in args if a.isdigit()] or [6, 7, 8]
    for s in styles:
        m9, I = build(s)
        print(write(s, m9, I), flush=True)
