# -*- coding: utf-8 -*-
"""299-globalna: materialy stylu B dla warstwy globalnej (wlasne kopie uproszczonych funkcji z makiety298.py / makiety291_core.py).

Kopia celowa (zadanie 299: inny zespol robi tools/stylB/core - pozniej zlaczymy). Te same zasady co runda 293-5:
- skora tla: romby z tloczona krata, kazdy romb inna wypuklosc, szwy z jasnym rantem od swiatla, plamy w 2 skalach (wall298);
- czarne zelazo: kute (wgniecenia mlotkiem, wzery), chlodne odbicie na wypuklosciach, brazowy brud w zaglebieniach (forged294 + iron_grade298);
- mosiadz: probka bezszwowej tekstury zasoby/mosiadz_tekstura.png (brass_tex298), faza lita od lewej-gory, brud w rowku;
- czerwien akcji: lakier #7a2219 -> #3e0e0a z faktura, ciemniejszymi brzegami, blikiem u gory i spekaniami (red_field298).
Swiatlo zawsze z lewej-gory. Wszystko w float32, RGB 0..255, alfa 0..1.
"""
import math
import os

import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
LD = (-0.7071, -0.7071)   # kierunek DO swiatla (lewa-gora)


# ---------------------------------------------------------------- podstawy
def hexc(c):
    c = c.lstrip('#')
    return np.array([int(c[0:2], 16), int(c[2:4], 16), int(c[4:6], 16)], np.float32)


def rng(seed):
    return np.random.default_rng(seed)


def _box1(a, r, axis):
    if r < 1:
        return a
    a = np.moveaxis(a, axis, 0)
    p = np.concatenate([np.repeat(a[:1], r + 1, 0), a, np.repeat(a[-1:], r, 0)], 0)
    c = np.cumsum(p, 0, dtype=np.float64)
    out = (c[2 * r + 1:] - c[:-2 * r - 1]) / (2 * r + 1)
    return np.moveaxis(out.astype(np.float32), 0, axis)


def gblur(a, sx, sy=None):
    if sy is None:
        sy = sx
    rx, ry = max(0, int(round(sx - 0.5))), max(0, int(round(sy - 0.5)))
    for _ in range(3):
        a = _box1(a, rx, 1)
        a = _box1(a, ry, 0)
    return a


def fnoise(h, w, s, seed, sy=None):
    n = rng(seed).standard_normal((h, w)).astype(np.float32)
    n = gblur(n, s, sy)
    return n / (n.std() + 1e-6)


def mixc(col, c, k):
    k = np.asarray(k, np.float32)
    if k.ndim == col.ndim - 1:
        k = k[..., None]
    cc = hexc(c) if isinstance(c, str) else c
    return col * (1 - k) + cc * k


def band01(d, a, b):
    return np.clip(d - a + 0.5, 0, 1) * np.clip(b - d + 0.5, 0, 1)


def litf(nx, ny):
    return np.clip((nx * LD[0] + ny * LD[1]) / 0.7071, -1, 1)


def shift(a, dx, dy):
    out = np.zeros_like(a)
    h, w = a.shape[:2]
    ys0, ys1 = max(0, dy), min(h, h + dy)
    xs0, xs1 = max(0, dx), min(w, w + dx)
    out[ys0:ys1, xs0:xs1] = a[ys0 - dy:ys1 - dy, xs0 - dx:xs1 - dx]
    return out


def over(dst, src):
    a = src[..., 3:4]
    out = dst.copy()
    out[..., :3] = src[..., :3] * a + dst[..., :3] * (1 - a)
    out[..., 3:4] = a + dst[..., 3:4] * (1 - a)
    return out


def rgba(col, a):
    return np.dstack([np.clip(col / 255.0, 0, 1), np.clip(a, 0, 1)]).astype(np.float32)


def solid(h, w, c, a):
    col = np.broadcast_to(hexc(c), (h, w, 3)).astype(np.float32)
    return rgba(col, a)


def down(rgba_, k):
    """Zmniejszenie k-krotne z alfa premnozona (supersampling)."""
    if k == 1:
        return rgba_
    h, w = rgba_.shape[:2]
    h2, w2 = h // k, w // k
    a = rgba_[:h2 * k, :w2 * k].copy()
    a[..., :3] *= a[..., 3:4]
    a = a.reshape(h2, k, w2, k, 4).mean((1, 3))
    out = a.copy()
    out[..., :3] = a[..., :3] / np.maximum(a[..., 3:4], 1e-5)
    return out


# ---------------------------------------------------------------- ksztalty (odleglosc dodatnia wewnatrz, normalna zewnetrzna)
def sdf_poly(w, h, pts):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32) + 0.5
    cx = sum(p[0] for p in pts) / len(pts)
    cy = sum(p[1] for p in pts) / len(pts)
    d = np.full((h, w), 1e9, np.float32)
    nx = np.zeros((h, w), np.float32)
    ny = np.zeros((h, w), np.float32)
    for k in range(len(pts)):
        ax, ay = pts[k]
        bx, by = pts[(k + 1) % len(pts)]
        L = math.hypot(bx - ax, by - ay)
        if L < 1e-6:
            continue
        mx, my = -(by - ay) / L, (bx - ax) / L
        if (cx - ax) * mx + (cy - ay) * my < 0:
            mx, my = -mx, -my
        de = (xx - ax) * mx + (yy - ay) * my
        sel = de < d
        d = np.where(sel, de, d)
        nx = np.where(sel, -mx, nx)
        ny = np.where(sel, -my, ny)
    return d, nx, ny


def sdf_rrect(w, h, r, inset=0.0):
    """Zaokraglony prostokat wpisany w (inset..w-inset, inset..h-inset)."""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32) + 0.5
    hx, hy = w / 2.0 - inset, h / 2.0 - inset
    px, py = xx - w / 2.0, yy - h / 2.0
    qx, qy = np.abs(px) - (hx - r), np.abs(py) - (hy - r)
    ox, oy = np.maximum(qx, 0), np.maximum(qy, 0)
    outside = np.sqrt(ox * ox + oy * oy)
    inside = np.minimum(np.maximum(qx, qy), 0)
    sd = outside + inside - r
    d = -sd
    # normalna zewnetrzna
    ln = np.maximum(outside, 1e-6)
    nx = np.where(outside > 0, ox / ln, np.where(qx > qy, 1.0, 0.0)) * np.sign(px)
    ny = np.where(outside > 0, oy / ln, np.where(qx > qy, 0.0, 1.0)) * np.sign(py)
    return d.astype(np.float32), nx.astype(np.float32), ny.astype(np.float32)


def oct_pts(w, h, c, inset=0.0):
    i = inset
    return [(i, c + i), (c + i, i), (w - c - i, i), (w - i, c + i), (w - i, h - c - i), (w - c - i, h - i), (c + i, h - i), (i, h - c - i)]


def circle_sdf(D, cx=None, cy=None, R=None):
    yy, xx = np.mgrid[0:D, 0:D].astype(np.float32) + 0.5
    cx = D / 2.0 if cx is None else cx
    cy = D / 2.0 if cy is None else cy
    R = D / 2.0 - 0.5 if R is None else R
    dx, dy = xx - cx, yy - cy
    rr = np.sqrt(dx * dx + dy * dy)
    ln = np.maximum(rr, 1e-6)
    return (R - rr).astype(np.float32), (dx / ln).astype(np.float32), (dy / ln).astype(np.float32)


# ---------------------------------------------------------------- materialy
_BTEX = {}


def brass_tex():
    if 'T' not in _BTEX:
        im = Image.open(os.path.join(HERE, 'src', 'mosiadz_tekstura.png')).convert('RGB')
        _BTEX['T'] = np.asarray(im, np.float32)
    return _BTEX['T']


def take(a, h, w, ox, oy):
    H_, W_ = a.shape[:2]
    ys = (np.arange(h) + oy) % H_
    xs = (np.arange(w) + ox) % W_
    return a[np.ix_(ys, xs)]


def brass(h, w, seed=0, level=1.0):
    """Mosiadz z tekstury 298 (szczotkowanie poziome), profil odbicia w pionie, srodek -15% nasycenia."""
    T = brass_tex()
    col = take(T, h, w, (seed * 197) % T.shape[1], (seed * 71) % T.shape[0]).copy()
    t = (np.arange(h, dtype=np.float32) / max(1, h - 1))[:, None]
    prof = 1.06 - 0.12 * t + 0.06 * np.exp(-((t - 0.14) / 0.09) ** 2) - 0.04 * np.exp(-((t - 0.70) / 0.20) ** 2)
    col = col * prof[..., None] * level
    # tekstura zapisana z #b08a48 - lekko ku #ae8846 i bez przepalen
    g = col.mean(-1, keepdims=True)
    col = col * 0.92 + g * 0.08
    return np.clip(col, 0, 255)


def iron(h, w, seed=0, base='#2b2724', S=1.0):
    """Czarne zelazo kute (forged294 uproszczone + iron_grade298)."""
    n = fnoise(h, w, 1.5 * S, seed, 9 * S)
    col = hexc(base)[None, None] * (1 + np.clip(0.02 * n, -0.06, 0.06))[..., None]
    dent = fnoise(h, w, 5.5 * S, seed + 3)
    gy, gx = np.gradient(dent)
    litd = np.clip(-(gx * LD[0] + gy * LD[1]) * 9.0, -1, 1)
    col = col * (1 + 0.07 * litd)[..., None]
    col = col * (1 + 0.045 * np.clip(fnoise(h, w, 12 * S, seed + 4), -1.6, 1.6))[..., None]
    r = rng(seed + 5)
    npit = max(1, int(h * w / (S * S * 9000)))
    im = Image.new('L', (w, h), 0)
    dr = ImageDraw.Draw(im)
    for _ in range(npit):
        x, y = r.uniform(0, w), r.uniform(0, h)
        rr_ = r.uniform(0.6, 1.3) * S
        dr.ellipse([x - rr_, y - rr_, x + rr_, y + rr_], fill=255)
    pits = gblur(np.asarray(im, np.float32) / 255, 0.5)
    col = col * (1 - 0.40 * pits[..., None])
    col = mixc(col, '#3a2418', pits * 0.25)
    return col


def iron_grade(rgb):
    lum = rgb.mean(-1)
    hl = np.clip((lum - 60) / 90, 0, 1)
    sh = np.clip((48 - lum) / 34, 0, 1)
    cool = hexc('#9aa4b0')[None, None] * (lum / 150.0)[..., None]
    rgb = rgb * (1 - 0.30 * hl[..., None]) + cool * 0.30 * hl[..., None]
    rust = hexc('#4a2e1a')[None, None] * np.clip(lum / 60.0, 0.3, 1)[..., None]
    rgb = rgb * (1 - 0.32 * sh[..., None]) + rust * 0.32 * sh[..., None]
    return rgb


def leather(h, w, seed=111, cell=(108.0, 72.0), base='#3a2416', ox=0.0, oy=0.0, deep=1.0):
    """Skora tla B: tloczona krata rombow (wall298), cell = (szerokosc, wysokosc) rombu w px."""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    lcw, lch = cell
    u = (xx - ox) / lcw + (yy - oy) / lch
    v = (xx - ox) / lcw - (yy - oy) / lch
    fu, fv = u - np.floor(u) - 0.5, v - np.floor(v) - 0.5
    gq = math.sqrt(1 / lcw ** 2 + 1 / lch ** 2)
    du, dv = (0.5 - np.abs(fu)) / gq, (0.5 - np.abs(fv)) / gq
    iu, iv = np.floor(u), np.floor(v)
    h1 = (np.sin(iu * 12.9898 + iv * 78.233) * 43758.5453) % 1
    h2 = (np.sin(iu * 93.989 + iv * 67.345) * 24634.6345) % 1
    h3 = (np.sin(iu * 41.17 + iv * 19.91) * 14634.17) % 1
    dome = np.clip((1 - (2 * fu) ** 2) * (1 - (2 * fv) ** 2), 0, 1)
    amp = (0.05 + 0.05 * h1) * deep
    f = 1 + amp * (dome - 0.55)
    bx, by = -0.16 + 0.10 * (h2 - 0.5), -0.10 + 0.10 * (h3 - 0.5)
    f = f + (0.035 + 0.04 * h2) * deep * np.exp(-((fu - bx) ** 2 + (fv - by) ** 2) / 0.035)
    sc = max(0.5, min(lcw, lch) / 72.0)
    dist = np.minimum(du, dv)
    f = f * (1 - 0.42 * deep * np.exp(-(dist / (1.5 * sc)) ** 2))
    lit_u = np.where(fu < 0, 1.0, -0.6)
    lit_v = np.where(fv > 0, 0.7, -0.4)
    lit = np.where(du < dv, lit_u, lit_v)
    f = f * (1 + 0.10 * deep * np.clip(lit, 0, 1) * np.exp(-((dist - 3.2 * sc) / (1.2 * sc)) ** 2))
    f = f * (1 - 0.08 * deep * np.clip(-lit, 0, 1) * np.exp(-((dist - 3.0 * sc) / (1.6 * sc)) ** 2))
    big = max(8.0, min(h, w) / 3.0)
    f = f * (1 + 0.05 * fnoise(h, w, big, seed + 91) + 0.03 * fnoise(h, w, max(4.0, big / 3), seed + 92))
    grain = 0.03 * fnoise(h, w, 0.7, seed + 93)
    col = hexc(base)[None, None] * (f * (1 + grain))[..., None]
    return col


def leather_plain(h, w, seed=5, base='#3a2416'):
    """Skora bez kraty (wiersze, przyciski): ziarno + plamy."""
    f = 1 + 0.035 * fnoise(h, w, 0.8, seed) + 0.05 * fnoise(h, w, max(3.0, min(h, w) / 4), seed + 1) \
        + 0.03 * fnoise(h, w, max(6.0, w / 6), seed + 2)
    pores = np.clip(fnoise(h, w, 0.6, seed + 3) - 1.6, 0, 1)
    col = hexc(base)[None, None] * f[..., None]
    return col * (1 - 0.25 * pores[..., None])


def lacquer(h, w, seed=66, top='#7a2219', bot='#3e0e0a'):
    t = (np.arange(h, dtype=np.float32) / max(1, h - 1))[:, None, None]
    rc = hexc(top) * (1 - t) + hexc(bot) * t
    rc = rc * (1 + 0.045 * fnoise(h, w, 1.4, seed) + 0.03 * fnoise(h, w, 7, seed + 1)
               + 0.02 * fnoise(h, w, 30, seed + 2))[..., None]
    n1 = fnoise(h, w, 9, seed + 7)
    crk = np.clip(1 - np.abs(n1) / 0.025, 0, 1) * (fnoise(h, w, 20, seed + 8) > 0.1)
    rc = mixc(rc, '#1a0604', crk * 0.25)
    tb = np.exp(-((t[..., 0] - 0.20) / 0.10) ** 2)
    rc = mixc(rc, '#f0b8a0', tb * 0.12)
    return rc


def parchment_b(h, w, seed=3):
    """Pergamin B (p02 wyciszony, srodek #c9aa74) - proceduralnie (tylko male pola)."""
    f = 1 + 0.04 * fnoise(h, w, max(4.0, w / 10), seed) + 0.025 * fnoise(h, w, 1.2, seed + 1)
    return hexc('#c9aa74')[None, None] * f[..., None]


# ---------------------------------------------------------------- elementy zlozone
def bevel_rim(col, d, nx, ny, rw, bw, seed=0, rim='brass', hi=0.55, lo=0.85):
    """Faza (pasmo rw..rw+bw od brzegu) lita od lewej-gory + ciemna krawedz 0..rw."""
    l = litf(nx, ny)
    bm = band01(d, rw, rw + bw)
    up, dn = np.clip(l, 0, 1), np.clip(-l, 0, 1)
    if rim == 'brass':
        colb = mixc(col, '#e8cc8c', up * hi)
        colb = mixc(colb, '#3a2810', dn * lo)
    else:
        colb = mixc(col, '#8a929c', up * hi * 0.8)
        colb = mixc(colb, '#0b0c0e', dn * lo)
    col = col * (1 - bm[..., None]) + colb * bm[..., None]
    edge = np.clip(rw - d + 0.5, 0, 1)
    col = mixc(col, '#1a1208' if rim == 'brass' else '#0a0a0b', edge)
    return col


def rivet(D, pal='brass', seed=0):
    d, nx, ny = circle_sdf(D)
    A = np.clip(d + 0.5, 0, 1)
    l = litf(nx, ny) * np.clip((D / 2 - d) / (D / 2), 0, 1)
    t = (0.5 + 0.5 * l)[..., None]
    if pal == 'brass':
        c1, c2, c3, spc = hexc('#4a3412'), hexc('#a8833e'), hexc('#f6e3a8'), '#fff4d0'
    else:
        c1, c2, c3, spc = hexc('#141312'), hexc('#3e3a35'), hexc('#9a958c'), '#c8ccd2'
    col = np.where(t < 0.5, c1 * (1 - t * 2) + c2 * (t * 2), c2 * (1 - (t - 0.5) * 2) + c3 * ((t - 0.5) * 2))
    yy, xx = np.mgrid[0:D, 0:D].astype(np.float32) + 0.5
    c = D / 2.0
    R = D / 2 - 1
    sp = np.clip(max(1.0, 0.22 * R) - np.sqrt((xx - (c - 0.34 * R)) ** 2 + (yy - (c - 0.34 * R)) ** 2) + 0.5, 0, 1) * 0.8
    col = mixc(col, spc, sp)
    return rgba(col, A)


def put(dst, src, x, y):
    """Nalozenie src (RGBA) na dst w (x, y) z przycieciem."""
    h, w = src.shape[:2]
    H, W = dst.shape[:2]
    x0, y0, x1, y1 = max(0, x), max(0, y), min(W, x + w), min(H, y + h)
    if x0 >= x1 or y0 >= y1:
        return dst
    dst[y0:y1, x0:x1] = over(dst[y0:y1, x0:x1], src[y0 - y:y1 - y, x0 - x:x1 - x])
    return dst


def drop_shadow(rgba_, dx, dy, r, a):
    al = rgba_[..., 3]
    sh = gblur(shift(al, dx, dy), r) * a
    under = np.zeros_like(rgba_)
    under[..., :3] = hexc('#0c0805') / 255.0
    under[..., 3] = sh
    return over(under, rgba_)


def glyph_mask(kind, D, ss=4, zoom=1.0):
    """Znaki w medalionach: x, left, right, down, plus, check, door (maska 0..1, D x D)."""
    S = D * ss
    im = Image.new('L', (S, S), 0)
    dr = ImageDraw.Draw(im)
    c = S / 2.0
    k = S / 100.0 * zoom
    if kind == 'x':
        w_ = 11 * k
        for a in (45, -45):
            ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
            L = 26 * k
            pts = []
            for sx, sy in ((-L, -w_ / 2), (L, -w_ / 2), (L, w_ / 2), (-L, w_ / 2)):
                pts.append((c + sx * ca - sy * sa, c + sx * sa + sy * ca))
            dr.polygon(pts, fill=255)
    elif kind in ('left', 'right', 'down', 'up'):
        pts = [(c + 14 * k, c - 24 * k), (c + 14 * k, c + 24 * k), (c - 20 * k, c)]
        rot = {'left': 0, 'down': -90, 'right': 180, 'up': 90}[kind]
        ca, sa = math.cos(math.radians(rot)), math.sin(math.radians(rot))
        pts = [(c + (x - c) * ca - (y - c) * sa, c + (x - c) * sa + (y - c) * ca) for x, y in pts]
        dr.polygon(pts, fill=255)
    elif kind == 'dleft':
        for off in (-12, 14):
            pts = [(c + (off + 10) * k, c - 22 * k), (c + (off + 10) * k, c + 22 * k), (c + (off - 16) * k, c)]
            dr.polygon(pts, fill=255)
    elif kind == 'plus':
        dr.rectangle([c - 6 * k, c - 26 * k, c + 6 * k, c + 26 * k], fill=255)
        dr.rectangle([c - 26 * k, c - 6 * k, c + 26 * k, c + 6 * k], fill=255)
    elif kind == 'check':
        dr.line([(c - 26 * k, c + 2 * k), (c - 8 * k, c + 22 * k), (c + 28 * k, c - 24 * k)], fill=255, width=int(12 * k))
    elif kind == 'reset':
        # 299r3 (R2-3): kuty medalion resetu - luk ok. 290 st. ze strzalka
        R0, wl = 24 * k, 9 * k
        dr.arc([c - R0, c - R0, c + R0, c + R0], start=-60, end=230, fill=255, width=int(wl))
        a = math.radians(-60)
        ex, ey = c + R0 * math.cos(a), c + R0 * math.sin(a)
        tx, ty = -math.sin(a), math.cos(a)
        nx_, ny_ = math.cos(a), math.sin(a)
        L = 15 * k
        dr.polygon([(ex - tx * L * 0.9, ey - ty * L * 0.9), (ex + nx_ * L, ey + ny_ * L), (ex - nx_ * L, ey - ny_ * L)], fill=255)
    elif kind == 'door':
        dr.rectangle([c - 16 * k, c - 26 * k, c + 16 * k, c + 26 * k], outline=255, width=int(7 * k))
        dr.polygon([(c - 34 * k, c), (c - 14 * k, c - 14 * k), (c - 14 * k, c + 14 * k)], fill=255)
        dr.rectangle([c - 22 * k, c - 4 * k, c + 4 * k, c + 4 * k], fill=255)
    im = im.resize((D, D), Image.LANCZOS)
    return np.asarray(im, np.float32) / 255.0


def emboss_glyph(base, m, col='#d8b468', depth=1):
    """Znak z mosiadzu (wypukly): jasna warga gora-lewo, cien dol-prawo."""
    h, w = m.shape
    hi = np.clip(m - shift(m, depth, depth), 0, 1)
    lo = np.clip(shift(m, depth, depth) - m, 0, 1)
    br = brass(h, w, seed=13)
    br = mixc(br, col, 0.25)
    base = over(base, rgba(np.broadcast_to(hexc('#0a0604'), (h, w, 3)).astype(np.float32), gblur(lo, 1.0) * 0.8))
    lay = rgba(br, m)
    base = over(base, lay)
    base = over(base, rgba(np.broadcast_to(hexc('#fff0c0'), (h, w, 3)).astype(np.float32), hi * m * 0.55))
    return base
