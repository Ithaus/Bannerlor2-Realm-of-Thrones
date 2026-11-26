# -*- coding: utf-8 -*-
# 299: STYL B (ciemna skora z tloczona krata, rama z czarnego zelaza z mosiezna listwa, pergamin p02, mosiadz, wosk/emalia).
# Materialy przeniesione z kodu makiet 291-298 (makiety291_core.py, makiety291.py, makiety298.py - runda 298 = zrodlo prawdy):
#   brass()      = brass_tex298 + brass298 (szczotkowany mosiadz z tekstury bez szwu, faza, przetarcia, brud w rowku),
#   iron_fill()  = forged294 + iron_grade298 (grafit, mloteczkowanie, wzery, chlodny blik, rdzawy brud),
#   leather_*()  = leather3 + wall298 (pikowana skora: romby 216x144 j., szwy, przeszycia, kopulki z blikiem),
#   parchment()  = parchment (makiety291) z tekstura p02 "Lannister" wyciszona do 55%, srodek #c9aa74,
#   sheet_edge() = sheet_edge2/296 (przypalony brzeg, cien ramy 6 px), frame_iron() = frame3 + iron_grade298,
#   rivet() = rivet294, wax_seal() = wax_seal297 BEZ motywu Heraldry Studio, enamel() = red_field298.
# Bez rysunkow Heraldry Studio (licencja - tylko lokalnie) i bez sciezek scratchpada: jedyny zasob zrodlowy to zrodla/p02-lannister.png
# (tekstura proceduralna z makiet 291, tex.py). Swiatlo zawsze z lewej-gory, cien w prawo-dol. Wszystko w pikselach PNG (2 px = 1 j. gry 1080p).
import os, math
import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..'))
IMAGES = os.path.join(REPO, 'Armoury', 'Images')
STYLE_DIR = '6_leather_iron'
SRC_P02 = os.path.join(HERE, 'zrodla', 'p02-lannister.png')

LD = (-0.7071, -0.7071)
LIGHT = np.array([-0.52, -0.62, 0.59], np.float32)
LIGHT /= np.linalg.norm(LIGHT)
HALF = LIGHT + np.array([0, 0, 1], np.float32)
HALF /= np.linalg.norm(HALF)

# paleta stylu B (projekt-291.md pkt 2 i 5; kontrast liczony w sprawdz.py)
PARCH = '#c8a86f'        # srodek pergaminu B (299r1: ciemniejszy zloty, makieta B #c2a470..#caaa74; 299r2: +2% - w grze wygladal szaro)
LEATHER = '#45291a'      # skora (srodek)
IRON_MID = '#45403a'     # 299r2b: srodek zelaza ramy, naroza i guza (makieta B #3e3a35..#55504a; bylo #2b2724 - zlewalo sie ze skora)
INK_LIGHT = '#ead6a2'    # napis na skorze/zelazie
RED_TOP, RED_BOT = '#7a2219', '#3e0e0a'

PAL = {
    'brass': ['#2e200c', '#6b4f22', '#a8833e', '#d9b464', '#f6e3a8'],
    'iron4': ['#0e0f11', '#1e2024', '#34373c', '#5a5e66', '#9aa0a8'],
    'wax2': ['#4a0a08', '#82170f', '#b8291f', '#d4422c', '#f49a80'],
    'biron': ['#0a0a0c', '#18181b', '#2c2c30', '#4a4a50', '#7a7a80'],
}


# ---------------------------------------------------------------- narzedzia
def F(a):
    return np.asarray(a, np.float32)


def hexc(c):
    c = c.lstrip('#')
    return np.array([int(c[i:i + 2], 16) for i in (0, 2, 4)], np.float32)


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


def rng(seed):
    return np.random.default_rng(seed)


def fnoise(h, w, s, seed, sy=None):
    n = rng(seed).standard_normal((h, w)).astype(np.float32)
    n = gblur(n, s, sy)
    return n / (n.std() + 1e-6)


def wrap_noise(h, w, s, seed):
    """Szum bez szwu (zawijany) - do kafli rozciaganych/powtarzanych."""
    n = rng(seed).standard_normal((h, w)).astype(np.float32)
    big = np.tile(n, (3, 3))
    big = gblur(big, s)
    n = big[h:2 * h, w:2 * w]
    return n / (n.std() + 1e-6)


def mk(w, h, fn, ss=4):
    im = Image.new('L', (w * ss, h * ss), 0)
    d = ImageDraw.Draw(im)
    fn(d, ss)
    return F(im.resize((w, h), Image.LANCZOS)) / 255.0


def shift(a, dx, dy):
    out = np.zeros_like(a)
    h, w = a.shape[:2]
    out[max(dy, 0):h + min(dy, 0), max(dx, 0):w + min(dx, 0)] = a[max(-dy, 0):h - max(dy, 0), max(-dx, 0):w - max(dx, 0)]
    return out


def erode(m, k):
    from PIL import ImageFilter
    return F(Image.fromarray((np.clip(m, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(k))) / 255


def dilate(m, k):
    from PIL import ImageFilter
    return F(Image.fromarray((np.clip(m, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(k))) / 255


def rgba_col(col, a):
    out = np.zeros(a.shape + (4,), np.float32)
    out[..., :3] = np.broadcast_to(np.asarray(col, np.float32) / 255, a.shape + (3,))
    out[..., 3] = a
    return out


def rgba(col255, a=None):
    h, w = col255.shape[:2]
    return np.dstack([np.clip(col255 / 255.0, 0, 1), np.ones((h, w), np.float32) if a is None else a]).astype(np.float32)


def mixc(col, c, k):
    k = np.asarray(k, np.float32)
    if k.ndim == col.ndim - 1:
        k = k[..., None]
    return col * (1 - k) + hexc(c) * k


def band01(d, a, b):
    return np.clip(d - a + 0.5, 0, 1) * np.clip(b - d + 0.5, 0, 1)


def litf(nx, ny):
    return np.clip((nx * LD[0] + ny * LD[1]) / 0.7071, -1, 1)


def over(dst, src):
    a = src[..., 3:4]
    out = dst.copy()
    out[..., :3] = src[..., :3] * a + dst[..., :3] * (1 - a)
    out[..., 3:4] = a + dst[..., 3:4] * (1 - a)
    return out


def place(dst, src, x, y):
    """src RGBA na dst RGBA w (x, y) z przycieciem."""
    H, W = dst.shape[:2]
    h, w = src.shape[:2]
    x0, y0 = max(0, x), max(0, y)
    x1, y1 = min(W, x + w), min(H, y + h)
    if x1 <= x0 or y1 <= y0:
        return dst
    dst[y0:y1, x0:x1] = over(dst[y0:y1, x0:x1], src[y0 - y:y1 - y, x0 - x:x1 - x])
    return dst


def contact(img, dx=2, dy=3, r=3, a=0.45, col='#120c06'):
    h, w = img.shape[:2]
    al = img[..., 3]
    sh = np.zeros_like(al)
    sh[max(dy, 0):, max(dx, 0):] = al[:h - max(dy, 0), :w - max(dx, 0)]
    sh = gblur(sh, r) * a
    under = np.zeros_like(img)
    under[..., :3] = hexc(col) / 255.0
    under[..., 3] = sh
    return over(under, img)


def pad(img, p):
    h, w = img.shape[:2]
    out = np.zeros((h + 2 * p, w + 2 * p, 4), np.float32)
    out[p:p + h, p:p + w] = img
    return out


def resize(img, w, h):
    """RGBA float -> nowy rozmiar (premnozona alfa, LANCZOS)."""
    a = img.copy()
    a[..., :3] *= a[..., 3:4]
    ims = [Image.fromarray(a[..., k]).resize((w, h), Image.LANCZOS) for k in range(4)]
    out = np.dstack([F(i) for i in ims])
    out = np.clip(out, 0, 1)
    out[..., :3] = out[..., :3] / np.maximum(out[..., 3:4], 1e-5)
    return np.clip(out, 0, 1).astype(np.float32)


def to_pil(img):
    return Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8), 'RGBA')


def from_pil(im):
    return F(im.convert('RGBA')) / 255.0


def save_png(img, path):
    """Zapis PNG i kontrola (dysk C zeruje pliki): ponowny odczyt, rozmiar, nie same zera w alfie/kolorze."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    im = img if isinstance(img, Image.Image) else to_pil(img)
    im.save(path, optimize=True)
    chk = Image.open(path)
    chk.load()
    if chk.size != im.size:
        raise RuntimeError('zapis %s: rozmiar %s != %s' % (path, chk.size, im.size))
    with open(path, 'rb') as f:
        head = f.read(8)
    if head != b'\x89PNG\r\n\x1a\n':
        raise RuntimeError('zapis %s: zly naglowek' % path)
    return path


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


def plate_pts(w, h, shape, c=None):
    if shape == 'hex':
        k = h * 0.3
        return [(0, h / 2), (k, 0), (w - k, 0), (w, h / 2), (w - k, h), (k, h)]
    if shape == 'oct':
        c = c or h * 0.28
        return [(0, c), (c, 0), (w - c, 0), (w, c), (w, h - c), (w - c, h), (c, h), (0, h - c)]
    return [(0, 0), (w, 0), (w, h), (0, h)]


def sdf_circle(w, h, cx, cy, r):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32) + 0.5
    dx, dy = xx - cx, yy - cy
    rr = np.sqrt(dx * dx + dy * dy) + 1e-6
    return r - rr, dx / rr, dy / rr


def ramp(pal, t):
    cols = np.stack([hexc(c) for c in pal])
    n = len(cols) - 1
    x = np.clip(t, 0, 1) * n
    i = np.clip(np.floor(x).astype(int), 0, n - 1)
    f = (x - i)[..., None]
    return cols[i] * (1 - f) + cols[i + 1] * f


def shade(Hm, A, pal, k=3.0, spec=0.55, shin=28, ao=0.0, ao_r=6, rough=0.04, seed=0, contrast=1.6):
    gy, gx = np.gradient(Hm)
    nx, ny = -gx * k, -gy * k
    nz = np.ones_like(Hm)
    nn = np.sqrt(nx * nx + ny * ny + nz * nz)
    d = (nx * LIGHT[0] + ny * LIGHT[1] + nz * LIGHT[2]) / nn
    t = np.clip(0.5 + (d - LIGHT[2]) * contrast, 0, 1)
    h, w = Hm.shape
    if rough:
        t = t + fnoise(h, w, 1.2, seed) * rough * 0.5 + fnoise(h, w, 6, seed + 1) * rough
    col = ramp(PAL[pal], t)
    if ao:
        cav = np.clip(gblur(Hm, ao_r) - Hm, 0, None)
        col = col * (1 - np.clip(cav * ao, 0, 0.65))[..., None]
    if spec:
        s = np.clip((nx * HALF[0] + ny * HALF[1] + nz * HALF[2]) / nn, 0, 1) ** shin * spec
        col = col + s[..., None] * hexc(PAL[pal][-1])
    return np.dstack([np.clip(col, 0, 255) / 255.0, A]).astype(np.float32)


def tone(img, f):
    out = img.copy()
    out[..., :3] = np.clip(out[..., :3] * f, 0, 1)
    return out


def desat(img, k):
    out = img.copy()
    g = out[..., :3].mean(-1, keepdims=True)
    out[..., :3] = out[..., :3] * (1 - k) + g * k
    return out


def state_variant(img, state, shift_px=2):
    """Stany przycisku (projekt pkt 8): hover +8%, pressed -10% i 1 j. (2 px) w dol, disabled -60% nasycenia i alfa 0,55."""
    if state == 'hover':
        return tone(img, 1.08)
    if state == 'pressed':
        out = tone(img, 0.90)
        return shift(out, 0, shift_px) if shift_px else out
    if state == 'disabled':
        out = desat(img, 0.60)
        out[..., 3] *= 0.55
        return out
    return img


def inner_glow(img, d, rim, col='#f0d78a', a=0.30, width=6.0):
    """299 recenzja (stany): wpieczona poswiata wzdluz wewnetrznej krawedzi obwodki (d - odleglosc od brzegu ksztaltu, rim - grubosc obwodki)."""
    di = np.clip(d - rim, 0, None)
    g = np.exp(-di / width) * (d >= rim) * a
    out = img.copy()
    out[..., :3] = out[..., :3] * (1 - g[..., None]) + (hexc(col) / 255)[None, None] * g[..., None]
    return out


# ---------------------------------------------------------------- mosiadz (runda 298)
_BTEX = {}


def brass_tex(W_=1024, H_=512):
    if 'L' in _BTEX:
        return _BTEX
    r = rng(2981)

    def streak(nseg, amp, sd):
        rr = rng(sd).normal(0, 1, (H_, nseg)).astype(np.float32)
        im = Image.fromarray(np.clip(rr * 40 + 128, 0, 255).astype(np.uint8)).resize((W_, H_), Image.BICUBIC)
        return (np.asarray(im, np.float32) / 128.0 - 1.0) * amp
    L = 1 + streak(W_ // 90 + 2, 0.030, 11) + streak(W_ // 14 + 2, 0.022, 12) + streak(W_ // 4, 0.012, 13)
    L = L + 0.030 * gblur(r.normal(0, 1, (H_, W_)).astype(np.float32), 0.6)
    L = L + 0.045 * fnoise(H_, W_, 90, 14) + 0.025 * fnoise(H_, W_, 28, 15)
    sc = Image.new('L', (W_, H_), 0)
    sd = ImageDraw.Draw(sc)
    sc2 = Image.new('L', (W_, H_), 0)
    sd2 = ImageDraw.Draw(sc2)
    for i in range(int(W_ * H_ / 900)):
        x, y = r.uniform(0, W_), r.uniform(0, H_)
        L_ = r.uniform(6, 40)
        ang = r.normal(0, 0.10)
        (sd if i % 3 else sd2).line([x, y, x + L_ * math.cos(ang), y + L_ * math.sin(ang)], fill=int(r.uniform(80, 220)), width=1)
    D = np.clip((fnoise(H_, W_, 9, 16) + 0.6 * fnoise(H_, W_, 3, 17) - 0.30) * 1.4, 0, 1)

    def seam(a_):
        wx = (np.sin(np.pi * np.arange(W_) / W_) ** 2)[None, :]
        a_ = a_ * wx + np.roll(a_, W_ // 2, axis=1) * (1 - wx)
        wy = (np.sin(np.pi * np.arange(H_) / H_) ** 2)[:, None]
        return a_ * wy + np.roll(a_, H_ // 2, axis=0) * (1 - wy)
    L = 1 + (seam(L) - 1) * 1.25
    D = seam(D)
    sc = seam(np.asarray(sc, np.float32))
    sc2 = seam(np.asarray(sc2, np.float32))
    _BTEX.update(L=L.astype(np.float32), SL=np.clip(sc, 0, 255) / 255, SD=np.clip(sc2, 0, 255) / 255, D=D.astype(np.float32))
    return _BTEX


def _tex_take(a, h, w, ox, oy):
    H_, W_ = a.shape
    ys = (np.arange(h) + oy) % H_
    xs = (np.arange(w) + ox) % W_
    return a[np.ix_(ys, xs)]


def brass_surface(h, w, seed=0):
    """Plaski szczotkowany mosiadz (bez fazy) - kolor 0..255."""
    T = brass_tex()
    ox, oy = (seed * 197) % 1024, (seed * 71) % 512
    L = _tex_take(T['L'], h, w, ox, oy)
    col = hexc('#ae8846')[None, None] * L[..., None]
    col = mixc(col, '#fff0c8', _tex_take(T['SL'], h, w, ox, oy) * 0.20)
    col = mixc(col, '#3e2a10', _tex_take(T['SD'], h, w, ox, oy) * 0.22)
    return col


def brass(w, h, shape='rect', seed=0, level='hi', S=2, line=True, c=None, sdf=None):
    """brass298: plyta mosiezna z faza. sdf - (d, nx, ny) wlasnego ksztaltu (inaczej plate_pts)."""
    T = brass_tex()
    d, nx, ny = sdf if sdf is not None else sdf_poly(w, h, plate_pts(w, h, shape, c))
    A = np.clip(d + 0.5, 0, 1)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    t = yy / max(1, h - 1)
    ox, oy = (seed * 197) % 1024, (seed * 71) % 512
    L = _tex_take(T['L'], h, w, ox, oy)
    Dm = _tex_take(T['D'], h, w, ox + 311, oy + 57)
    prof = 1.05 - 0.10 * t + 0.05 * np.exp(-((t - 0.14) / 0.09) ** 2) - 0.04 * np.exp(-((t - 0.70) / 0.20) ** 2)
    col = hexc('#ae8846')[None, None] * (prof * L)[..., None]
    col = mixc(col, '#fff0c8', _tex_take(T['SL'], h, w, ox, oy) * 0.20)
    col = mixc(col, '#3e2a10', _tex_take(T['SD'], h, w, ox, oy) * 0.22)
    small = h < 36 * S
    rw, bw = (1.0 * S, 2 * S) if small else (1.5 * S, 2.5 * S)
    inner = np.clip(d - (rw + bw + 2 * S) + 0.5, 0, 1)
    g = col.mean(-1, keepdims=True)
    col = col * (1 - 0.15 * inner[..., None]) + g * 0.15 * inner[..., None]
    col = col * (1 - 0.04 * inner)[..., None]
    dirt = Dm * (0.03 + 0.09 * t) * (1 - 0.5 * inner)
    col = col * (1 - dirt[..., None]) + col * (hexc('#3a2a10') / 180.0) * dirt[..., None]
    l = litf(nx, ny)
    bm = band01(d, rw, rw + bw)
    up = np.clip(l, 0, 1)
    dn = np.clip(-l, 0, 1)
    colb = mixc(col, '#d8b878', up * 0.55)
    colb = mixc(colb, '#3a2810', dn * 0.85)
    col = col * (1 - bm[..., None]) + colb * bm[..., None]
    var = seed % 3
    wn = fnoise(h, w, (10, 16, 24)[var] * S, seed + 41)
    top_ = np.clip(-ny, 0, 1) ** 2
    worn = band01(d, rw * 0.6, rw + 0.9 * S) * top_ * np.clip((wn + (0.35, 0.15, 0.55)[var]) * 2.2, 0, 1)
    col = mixc(col, '#fff2c8', worn * 0.85)
    side_ = np.clip(np.abs(nx), 0, 1) * (ny <= 0.2)
    rub = bm * side_ * np.clip((wn - (0.25, 0.05, 0.40)[var]) * 3, 0, 1)
    col = mixc(col, '#e8cc8c', rub * 0.35)
    rim = np.clip(rw - d + 0.5, 0, 1)
    col = mixc(col, '#24180a', rim)
    occ = gblur(1 - A, 6 * S) * A
    occ = np.clip((occ - 0.10) * 3.0, 0, 1)
    groove = band01(d, rw + bw - 0.5, rw + bw + 1.8 * S)
    brk = np.clip(0.55 + 0.55 * fnoise(h, w, 3 * S, seed + 21), 0, 1)
    pat = np.clip(0.55 * occ + 0.85 * groove, 0, 1) * brk
    col = col * (1 - 0.62 * pat[..., None]) + hexc('#3a2a10') * 0.62 * pat[..., None] * 0.9
    if line and not small:
        L0 = 6 * S + 2 * S
        col = mixc(col, '#3e2e14', band01(d, L0, L0 + S) * 0.85)
        col = mixc(col, '#e6cc8c', band01(d, L0 + S, L0 + 2 * S) * 0.40)
    if level == 'mid':
        g = col.mean(-1, keepdims=True)
        col = (col * 0.93 + g * 0.07) * 0.90
    elif level == 'plate':
        # 299 recenzja: tabliczka z grawerowanym (ciemnym) napisem - mosiadz sredni (projekt: -14%), przygaszony o 18% nasycenia, bez zoltej sztaby
        g = col.mean(-1, keepdims=True)
        col = (col * 0.82 + g * 0.18) * (1 + 0.06 * inner)[..., None]
    elif level == 'text':
        # 299: tabliczka z ciemnym napisem gry (atrament) - pole jasniejsze o 30% (kontrast >= 4,5:1, sprawdz.py), faza i rant bez zmian
        col = col * (1 + 0.30 * inner)[..., None]
    return np.dstack([np.clip(col / 255, 0, 1), A]).astype(np.float32)


# ---------------------------------------------------------------- zelazo (forged294 + iron_grade298)
def iron_grade(rgb, gain=1.0):
    lum = rgb.mean(-1)
    hl = np.clip((lum - 60) / 90, 0, 1)
    sh = np.clip((48 - lum) / 34, 0, 1)
    cool = hexc('#9aa4b0')[None, None] * (lum / 150.0)[..., None]
    rgb = rgb * (1 - 0.30 * hl[..., None]) + cool * 0.30 * hl[..., None]
    rust = hexc('#4a2e1a')[None, None] * np.clip(lum / 60.0, 0.3, 1)[..., None]
    rgb = rgb * (1 - 0.32 * sh[..., None]) + rust * 0.32 * sh[..., None]
    return rgb * gain


def iron_fill(h, w, seed, vertical=True, base_c='#2b2724', S=2, horiz=None):
    if horiz is not None:
        n = np.where(horiz, fnoise(h, w, 9 * S, seed, 1.5 * S), fnoise(h, w, 1.5 * S, seed, 9 * S))
    elif vertical:
        n = fnoise(h, w, 1.5 * S, seed, 9 * S)
    else:
        n = fnoise(h, w, 9 * S, seed, 1.5 * S)
    n2 = fnoise(h, w, 0.7, seed + 1)
    col = hexc(base_c) * (1 + np.clip(0.020 * n + 0.004 * n2, -0.06, 0.06))[..., None]
    dent = fnoise(h, w, 5.5 * S, seed + 3)
    gy, gx = np.gradient(dent)
    litd = np.clip(-(gx * LD[0] + gy * LD[1]) * 9.0, -1, 1)
    col = col * (1 + 0.07 * litd)[..., None]
    col = col * (1 + 0.045 * np.clip(fnoise(h, w, 12 * S, seed + 4), -1.6, 1.6))[..., None]
    r = rng(seed + 5)
    npit = max(1, int(h * w / (S * S * 12000)))
    im = Image.new('L', (w, h), 0)
    dr = ImageDraw.Draw(im)
    for _ in range(npit):
        x, y = r.uniform(0, w), r.uniform(0, h)
        rr_ = r.uniform(0.8, 1.6) * S
        dr.ellipse([x - rr_, y - rr_ * r.uniform(0.7, 1.0), x + rr_, y + rr_], fill=255)
    pits = gblur(F(im) / 255, 0.5)
    lip = np.clip(shift(pits, S // 2 or 1, S // 2 or 1) - pits, 0, 1)
    col = col * (1 - 0.42 * pits[..., None])
    col = mixc(col, '#3a2418', pits * 0.25)
    col = mixc(col, '#5c544b', lip * 0.35)
    return col


def iron_plate(w, h, shape='rect', seed=0, bw=4, c=None, sdf=None, vertical=False, gain=1.0, base_c='#2b2724'):
    """Plyta czarnego zelaza z faza bw px (jasna gora-lewo #6a6f78, ciemna dol-prawo #0b0c0e)."""
    d, nx, ny = sdf if sdf is not None else sdf_poly(w, h, plate_pts(w, h, shape, c))
    A = np.clip(d + 0.5, 0, 1)
    col = iron_fill(h, w, seed, vertical=vertical, base_c=base_c)
    l = litf(nx, ny)
    bm = np.clip(1 - d / bw, 0, 1) * A
    colb = np.where((l > 0)[..., None], mixc(col, '#6a6f78', np.clip(l, 0, 1)), mixc(col, '#0b0c0e', np.clip(-l, 0, 1)))
    col = col * (1 - bm[..., None]) + colb * bm[..., None]
    col = mixc(col, '#0b0c0e', np.clip(1.2 - d, 0, 1) * 0.8)
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32)
    col = iron_grade(col, 1.0) * (1.05 - 0.12 * yy / max(1, h - 1))[..., None]
    return np.dstack([np.clip(col / 255, 0, 1), A]).astype(np.float32)


PAL_RIVET = {'brass': PAL['brass'], 'iron4': PAL['iron4']}
_rv_n = [0]


def rivet(D, pal='brass'):
    _rv_n[0] += 1
    rs_ = rng(1000 + _rv_n[0])
    c = D / 2 - 0.5
    yy, xx = np.mgrid[0:D, 0:D].astype(np.float32)
    dx, dy = xx - c, yy - c
    ang = np.arctan2(dy, dx)
    R = (D / 2 - 1) * (1 + 0.045 * np.sin(3 * ang + rs_.uniform(0, 6)) + 0.025 * np.sin(5 * ang + rs_.uniform(0, 6)))
    rr = np.sqrt(dx * dx + dy * dy)
    A = np.clip(R - rr + 0.5, 0, 1)
    P = PAL_RIVET[pal]
    Rm = D / 2 - 1
    l = np.clip((dx * LD[0] + dy * LD[1]) / max(Rm, 1), -1, 1)
    t = (0.5 + 0.5 * l)[..., None]
    c1, c2, c3 = hexc(P[1]), hexc(P[2]), hexc(P[3])
    col = np.where(t < 0.5, c1 * (1 - t * 2) + c2 * (t * 2), c2 * (1 - (t - 0.5) * 2) + c3 * ((t - 0.5) * 2))
    col = col * (1 + 0.05 * fnoise(D, D, 0.8, 1000 + _rv_n[0]))[..., None]
    spc = '#9aa0a8' if pal == 'iron4' else P[4]
    sx, sy = c - 0.34 * Rm + rs_.uniform(-0.6, 0.6), c - 0.34 * Rm + rs_.uniform(-0.6, 0.6)
    rs = max(1.0, 0.22 * Rm)
    sp = np.clip(rs - np.sqrt((xx - sx) ** 2 + (yy - sy) ** 2) + 0.5, 0, 1) * 0.8
    col = mixc(col, spc, sp)
    e = np.clip(1 - (R - rr) / 1.3, 0, 1) * np.clip(-l, 0, 1)
    col = mixc(col, '#0b0c0e', e * 0.6)
    return contact(np.dstack([np.clip(col / 255, 0, 1), A]).astype(np.float32), 1, 1, 1, 0.5)


def put_rivet(img, cx, cy, D, pal='brass'):
    D = max(3, int(round(D)))
    rv = rivet(D, pal)
    return place(img, rv, int(round(cx - D / 2)), int(round(cy - D / 2)))


# ---------------------------------------------------------------- skora (leather3 + wall298)
def crown_mask(w_, h_, cx, cy, cw):
    def fn(d, s):
        h = cw * 0.62
        x0, x1 = cx - cw / 2, cx + cw / 2
        yb = cy + h / 2
        band = h * 0.3
        yt = yb - band
        pts = [(x0, yb), (x0, yt - h * 0.45)]
        n = 5
        for i in range(n):
            xm = x0 + i * cw / (n - 1)
            top = cy - h / 2 + (0 if i % 2 == 0 else h * 0.16)
            if i > 0:
                pts.append((xm - cw / (n - 1) / 2, yt - h * 0.08))
            pts.append((xm, top + h * 0.12))
        pts += [(x1, yt - h * 0.45), (x1, yb)]
        d.polygon([(px * s, py * s) for px, py in pts], fill=255)
        for i in range(n):
            xm = x0 + i * cw / (n - 1)
            top = cy - h / 2 + (0 if i % 2 == 0 else h * 0.16)
            r = cw * 0.06
            d.ellipse([(xm - r) * s, (top + h * 0.12 - r * 1.8) * s, (xm + r) * s, (top + h * 0.12 + r * 0.2) * s], fill=255)
    return mk(w_, h_, fn)


def leather_quilt(w, h, seed=111, grid=(960.0 % 108.0, 40.0, 216.0, 144.0), k=1.0, crowns=True, x_off=0, y_off=0):
    """Pikowana skora (leather3 + wall298): romby lcw x lch px, szwy z jasnym rantem, przeszycia co 9 px, kopulki z blikiem,
    tloczona korona w co drugim rombie (rysunek proceduralny makiet 291, nie Heraldry Studio). k - skala (1 = 1080p)."""
    lox, loy, lcw, lch = grid
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    X, Y = xx + x_off, yy + y_off
    u = (X - lox) / lcw + (Y - loy) / lch
    v = (X - lox) / lcw - (Y - loy) / lch
    fu, fv = u - np.floor(u) - 0.5, v - np.floor(v) - 0.5
    g = math.sqrt(1 / lcw ** 2 + 1 / lch ** 2)
    du, dv = (0.5 - np.abs(fu)) / g, (0.5 - np.abs(fv)) / g
    dist = np.minimum(du, dv)
    a_, b_ = 2 * np.abs(fu), 2 * np.abs(fv)
    rr = (a_ ** 4 + b_ ** 4) ** 0.25
    Hp = np.clip(1 - rr ** 2, 0, 1) * 14.0 * k
    t = np.clip(1 - rr, 0, 1) ** 0.85
    col = hexc('#1e130d') * (1 - t[..., None]) + hexc('#3f2a1f') * t[..., None]
    gy, gx = np.gradient(Hp)
    f = 1 + np.clip(-(gx * LIGHT[0] + gy * LIGHT[1]) * 0.55 / k, -0.22, 0.22)
    iu, iv = np.floor(u), np.floor(v)
    hs = (np.sin(iu * 12.9898 + iv * 78.233) * 43758.5453) % 1
    f = f * (1 + 0.07 * (hs - 0.5))
    f = f * (1 + 0.025 * fnoise(h, w, 100 * k, seed + 9))
    f = f * (1 + 0.03 * fnoise(h, w, 1.0 * k, seed) + 0.02 * fnoise(h, w, 3.5 * k, seed + 1))
    wear = np.clip((fnoise(h, w, 38 * k, seed + 21) - 0.8) * 0.8, 0, 1)
    f = f * (1 + 0.05 * wear)
    col = col * f[..., None]
    Ls = 0.5 * math.hypot(lcw, lch)
    along = np.where(du < dv, v, u) * Ls
    st = 9 * k
    dots = np.exp(-(((along % st) - st / 2) / (1.1 * k)) ** 2) * np.exp(-((dist - 5.0 * k) / (0.8 * k)) ** 2)
    col = col * (1 - 0.55 * dots[..., None]) + hexc('#6a4a34') * 0.55 * dots[..., None]
    gm = np.clip(1.6 * k - dist, 0, 1)[..., None]
    col = col * (1 - gm) + hexc('#120a06') * gm
    top_half = (fu - fv) < 0
    lm = ((dist >= 1.4 * k) & (dist < 2.6 * k) & top_half).astype(np.float32)[..., None] * 0.4
    col = col * (1 - lm) + hexc('#4a3324') * lm
    # wall298: kopulka z blikiem przesunietym ku swiatlu, szwy glebsze, plamy w 2 skalach
    h1 = (np.sin(iu * 12.9898 + iv * 78.233) * 43758.5453) % 1
    h2 = (np.sin(iu * 93.989 + iv * 67.345) * 24634.6345) % 1
    h3 = (np.sin(iu * 41.17 + iv * 19.91) * 14634.17) % 1
    dome = np.clip((1 - (2 * fu) ** 2) * (1 - (2 * fv) ** 2), 0, 1)
    amp = 0.05 + 0.05 * h1
    f2 = 1 + amp * (dome - 0.55)
    bx, by = -0.16 + 0.10 * (h2 - 0.5), -0.10 + 0.10 * (h3 - 0.5)
    f2 = f2 + (0.035 + 0.04 * h2) * np.exp(-((fu - bx) ** 2 + (fv - by) ** 2) / 0.035)
    f2 = f2 * (1 - 0.42 * np.exp(-(dist / (1.5 * k)) ** 2))
    f2 = f2 * (1 + 0.05 * fnoise(h, w, 260 * k, seed + 91) + 0.03 * fnoise(h, w, 80 * k, seed + 92))
    col = col * f2[..., None]
    if crowns:
        cw = int(round(40 * k))
        cm = crown_mask(cw + 8, cw + 8, (cw + 8) / 2, (cw + 8) / 2, cw)
        mh, mw = cm.shape
        imin = int(math.floor((min(0, -x_off) - lox) * 2 / lcw)) - 2
        imax = int(math.ceil((w + x_off - lox) * 2 / lcw)) + 2
        jmin = int(math.floor((min(0, -y_off) - loy) * 2 / lch)) - 2
        jmax = int(math.ceil((h + y_off - loy) * 2 / lch)) + 2
        for i in range(imin, imax):
            for j in range(jmin, jmax):
                if (i + j) % 2 == 0:
                    continue
                if ((i - j - 1) // 2) % 2:
                    continue
                cx, cy = lox + lcw * i / 2 - x_off, loy + lch * j / 2 - y_off
                x0, y0 = int(round(cx - mw / 2)), int(round(cy - mh / 2))
                if x0 < 0 or y0 < 0 or x0 + mw > w or y0 + mh > h:
                    continue
                reg = col[y0:y0 + mh, x0:x0 + mw]
                s = gblur(cm, 0.8 * k)
                hi = np.clip(s - shift(s, int(round(k)) or 1, int(round(k)) or 1), 0, 1)
                lo = np.clip(shift(s, int(round(k)) or 1, int(round(k)) or 1) - s, 0, 1)
                reg = reg * (1 - 0.10 * s)[..., None]
                reg = mixc(reg, '#7a5a40', hi * 0.30)
                reg = mixc(reg, '#0c0704', lo * 0.45)
                col[y0:y0 + mh, x0:x0 + mw] = reg
    return col


def vignette(w, h, k=0.30):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    rr = np.sqrt(((xx - w / 2) / (w / 2)) ** 2 + ((yy - h / 2) / (h / 2)) ** 2) / math.sqrt(2)
    t = np.clip((rr - 0.3) / 0.7, 0, 1)
    return k * t * t * (3 - 2 * t)


def leather_flat(h, w, seed=7, base=LEATHER, S=2, grad=True):
    """Gladka ciemna skora (bez pikowania): ziarno, pory, przetarcia - pola przyciskow, belki, tla tabliczek."""
    col = hexc(base)[None, None] * np.ones((h, w, 1), np.float32)
    n = 0.05 * fnoise(h, w, 40 * S, seed) + 0.03 * fnoise(h, w, 8 * S, seed + 1) + 0.025 * fnoise(h, w, 1.2, seed + 2)
    col = col * (1 + n)[..., None]
    r = rng(seed + 3)
    im = Image.new('L', (w, h), 0)
    d = ImageDraw.Draw(im)
    for _ in range(int(w * h / (60 * S * S))):
        x, y = r.uniform(0, w), r.uniform(0, h)
        rr_ = r.uniform(0.4, 0.9) * S
        d.ellipse([x - rr_, y - rr_, x + rr_, y + rr_], fill=int(r.uniform(90, 200)))
    pores = gblur(F(im) / 255, 0.4)
    col = col * (1 - 0.18 * pores[..., None])
    wear = np.clip((fnoise(h, w, 30 * S, seed + 4) - 0.6) * 0.8, 0, 1)
    col = mixc(col, '#6a4630', wear * 0.25)
    if grad:
        yy = np.mgrid[0:h, 0:w][0].astype(np.float32)
        col = col * (1.06 - 0.14 * yy / max(1, h - 1))[..., None]
    return col


# ---------------------------------------------------------------- pergamin p02
_P02 = {}


def p02_tex(scale=1.0):
    """Tekstura p02 (1024x1024, bez szwu) przeskalowana: 768 px na kafel przy scale 1 (makiety 1080p); w PNG 2x - scale 2."""
    key = round(scale, 3)
    if key not in _P02:
        t = Image.open(SRC_P02).convert('RGB')
        n = max(64, int(round(768 * scale)))
        _P02[key] = F(t.resize((n, n), Image.LANCZOS))
    return _P02[key]


def parchment_p02(w, h, seed=3, base=PARCH, amp=0.55, scale=2.0, calm_inset=None, wrap=False):
    """Stary pergamin 299 (tekstura p02 1024 px powiekszana do 768*scale - przy 4K rozmyta). Tylko dla porownania (r1-material)."""
    T = p02_tex(scale)
    n = T.shape[0]
    reps = (h // n + 2, w // n + 2, 1)
    TT = np.tile(T, reps)
    oy, ox = (seed * 37) % n, (seed * 71) % n
    col = TT[oy:oy + h, ox:ox + w]
    m = col.reshape(-1, 3).mean(0)
    col = col / m * hexc(base)
    mean = gblur(col, 30 * scale / 2)
    return mean + (col - mean) * amp


def _wn(h, w, s, seed, sy=None, wrap=False):
    """Szum gladki: zawijany (kafel bez szwu) albo zwykly. 299r1: zwykly z zapasem 3 sigma wokol (fnoise powtarza piksel brzegu - przy duzej
    skali brzeg dostawal wariancje wielokrotnie wieksza niz srodek: ciemne pasy przy krawedzi 4K i przesunieta srednia)."""
    if not wrap:
        sy_ = s if sy is None else sy
        px, py = int(3 * s) + 2, int(3 * sy_) + 2
        n = rng(seed).standard_normal((h + 2 * py, w + 2 * px)).astype(np.float32)
        n = gblur(n, s, sy)[py:py + h, px:px + w]
        return ((n - n.mean(dtype=np.float64)) / (n.std(dtype=np.float64) + 1e-6)).astype(np.float32)
    n = rng(seed).standard_normal((h, w)).astype(np.float32)
    big = np.tile(n, (3, 3))
    big = gblur(big, s, sy)
    n = big[h:2 * h, w:2 * w]
    return n / (n.std() + 1e-6)


def _fibers_native(h, w, seed, S, wrap=False, lw=1, sets=None):
    """Wlokna w natywnej rozdzielczosci (1 px szerokosci przy kazdej skali): ciemne i jasne krotkie kreski, glownie poziome
    (jak parchment296/fibers295 z makiet), dlugosc w pikselach makiety 1080p * S. Zwraca (ciemne, jasne) 0..1."""
    out = []
    # 299r2: lw - grubosc kreski w px (wlokna widoczne takze po zmniejszeniu 4K -> 1080p), sets - wlasne zestawy (gestosc, dlugosci, jasnosc)
    for k, (dens, lmin, lmax, val) in enumerate(sets or ((520.0, 3.0, 14.0, (70, 255)), (900.0, 3.0, 10.0, (70, 230)))):
        r = rng(seed + 31 * k)
        n = int(w * h / (dens * S * S / 1.0))
        pad_ = int(lmax * S) + 2 if wrap else 0
        im = Image.new('L', (w + 2 * pad_, h + 2 * pad_), 0)
        d = ImageDraw.Draw(im)
        for _ in range(n):
            x, y = r.uniform(0, w) + pad_, r.uniform(0, h) + pad_
            a = r.normal(0.0, 0.35) + (math.pi if r.uniform() < 0.5 else 0.0)
            if r.uniform() < 0.18:
                a = r.uniform(0, 2 * math.pi)
            ln = r.uniform(lmin, lmax) * S
            cv = r.uniform(-0.10, 0.10)
            pts = [(x, y)]
            for _s in range(5):
                a += cv
                x += math.cos(a) * ln / 5
                y += math.sin(a) * ln / 5
                pts.append((x, y))
            d.line(pts, fill=int(r.uniform(*val)), width=lw)
        f = F(im) / 255.0
        if wrap and pad_:
            core = f[pad_:pad_ + h, pad_:pad_ + w].copy()
            # zawiniecie brzegow: pasy poza kaflem dodane z drugiej strony
            core[:pad_, :] += f[pad_ + h:pad_ + h + pad_, pad_:pad_ + w]
            core[-pad_:, :] += f[:pad_, pad_:pad_ + w]
            core[:, :pad_] += f[pad_:pad_ + h, pad_ + w:pad_ + w + pad_]
            core[:, -pad_:] += f[pad_:pad_ + h, :pad_]
            f = np.clip(core, 0, 1)
        out.append(gblur(f, 0.45))
    return out


def parchment(w, h, seed=3, base=PARCH, amp=0.55, scale=2.0, calm_inset=None, wrap=False, specks=True, stains=True, blob=1.0):
    """299r1: pergamin B generowany W PELNEJ rozdzielczosci (bez powiekszania tekstury): przepis parchment296 z makiety B (plamy w 2 duzych
    skalach, ziarno, wlokna kierunkowe, odcien) + ostre wlokna 1 px i plamki w natywnych pikselach. scale = px PNG na px makiety 1080p
    (2 = 4K / 2 px na jednostke gry). amp - sila faktury (0,55 = projekt 291). Srednia = base. wrap - kafel bez szwu (bez swiatla i zaciekow)."""
    Sx = float(scale)
    k = amp / 0.55
    b = hexc(base)
    nz = lambda s, sd, sy=None: _wn(h, w, s, sd, sy, wrap)
    # 299r1: plamy duzej skali wyrazniej (makieta B); 299r1b: blob < 1 - plamy mniejsze dla niskich pasow (Gora623, kafel 512 px),
    # zeby przy wysokosci obrazka mniejszej niz plama nie wychodzily pionowe pasy
    cap = 0.25 * min(w, h)   # plama nie wieksza niz 1/4 krotszego boku (inaczej pasy wzdluz dluzszego boku)
    # 299r2 (krytyka R1 M1: miekkie plamy 200-400 px, "rozciagnieta mala tekstura"): plamy niskiej czestotliwosci do ok. 40% (bylo 0,046/0,026)
    big = 0.017 * nz(min(110 * Sx * blob, cap), seed + 1) + 0.007 * nz(min(36 * Sx * blob, cap * 0.33), seed + 2)
    if not wrap:
        if calm_inset is None:
            calm_inset = 70 * Sx
        yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
        dd = np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy))
        big = big * (1 - 0.30 * np.clip((dd - calm_inset * 0.5) / max(1.0, calm_inset), 0, 1))
    mid = 0.005 * nz(8 * Sx, seed + 3) + 0.006 * nz(2.6 * Sx, seed + 4)
    grain = 0.009 * nz(0.55, seed + 5) + 0.007 * nz(1.2, seed + 6)
    # wlokna kierunkowe (parchment296: bialy szum rozmyty wzdluz krotkich odcinkow)
    r = rng(seed + 6)
    wn = r.normal(0, 1, (h, w)).astype(np.float32)
    fib = np.zeros_like(wn)
    T = int(round(3 * Sx))
    for t in range(-T, T + 1):
        fib += np.roll(wn, (int(round(t * 0.35)), t), axis=(0, 1))
    fib = gblur(fib / (2 * T + 1), 0.5)
    fib = fib / max(1e-3, np.abs(fib).std() * 2.5)
    fd, fl = _fibers_native(h, w, seed + 7, Sx, wrap)
    # 299r2: drugi zestaw wlokien grubosci 1 px ekranu 1080p (Sx px PNG), dluzszych i rzadszych - wlokno widac takze na zdjeciu 1080p
    lw = max(1, int(round(Sx)))
    fd2, fl2 = _fibers_native(h, w, seed + 17, Sx, wrap, lw=lw, sets=((2400.0, 8.0, 26.0, (60, 200)), (3600.0, 6.0, 18.0, (60, 190))))
    hue = nz(min(70 * Sx, cap), seed + 8)
    f = 1 + k * (big + mid + grain + 0.012 * np.clip(fib, -1, 1))
    col = b[None, None] * f[..., None]
    col = col * (1 - k * 0.060 * fd)[..., None] + (hexc('#f2e2bc') - col) * (k * 0.060 * fl)[..., None]
    col = col * (1 - k * 0.045 * fd2)[..., None] + (hexc('#f2e2bc') - col) * (k * 0.040 * fl2)[..., None]
    col = col * np.stack([1 + k * 0.007 * hue, np.ones_like(hue), 1 - k * 0.010 * hue], -1)   # 299r2: odcien plam do ok. 45% (pstrokatosc)
    if specks:
        # plamki: drobne ciemniejsze punkty (kurz, wtracenia) - natywne piksele, rzadkie
        rr = rng(seed + 9)
        im = Image.new('L', (w, h), 0)
        d = ImageDraw.Draw(im)
        for _ in range(int(w * h / (2600 * Sx * Sx))):
            x, y = rr.uniform(0, w), rr.uniform(0, h)
            q = rr.uniform(0.35, 1.0) * Sx * (2.2 if rr.uniform() < 0.06 else 1.0)
            d.ellipse([x - q, y - q * rr.uniform(0.6, 1.0), x + q, y + q], fill=int(rr.uniform(80, 255)))
        sp = gblur(F(im) / 255.0, 0.5)
        col = mixc(col, '#6a4a22', sp * 0.22 * k)
    if stains and not wrap:
        # zacieki wyciszone do 55%: kilka duzych, miekkich pierscieni (glownie przy brzegach)
        rr = rng(seed + 10)
        yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
        tide = np.zeros((h, w), np.float32)
        lo = nz(10 * Sx, seed + 20)
        for i in range(2):   # 299r2: 2 slabe zacieki przy brzegu (bylo 5)
            side = int(rr.integers(0, 4))
            u_ = rr.uniform(0.1, 0.9)
            m_ = 60 * Sx
            cx, cy = [(u_ * w, rr.uniform(-m_, m_)), (u_ * w, h - rr.uniform(-m_, m_)),
                      (rr.uniform(-m_, m_), u_ * h), (w - rr.uniform(-m_, m_), u_ * h)][side]
            R = rr.uniform(80, 220) * Sx
            qq = rr.uniform(0.55, 0.95)
            rad = np.sqrt(((xx - cx) / R) ** 2 + ((yy - cy) / (R * qq)) ** 2) + 0.06 * lo
            tide += np.exp(-((rad - 1) / 0.025) ** 2) * 0.50 + np.clip(1 - rad, 0, 1) ** 0.6 * 0.28
        kb = np.array([0.05, 0.075, 0.11], np.float32) * 0.30
        col = col * (1 - np.clip(tide, 0, 1)[..., None] * kb)
        g = 1.03 - 0.06 * (0.55 * xx / max(w, 1) + 0.45 * yy / max(h, 1))
        col = col * g[..., None]
    m = col.reshape(-1, 3).mean(0, dtype=np.float64).astype(np.float32)   # float64: suma float32 po 8 mln pikseli traci ok. 7% (4K)
    return np.clip(col / m * b, 0, 255)


def sheet_edge(col, frame, burn=0.22, burn_w=26, seed=7, S=2, vig=0.26, vig_d=None):
    """Brzeg arkusza (sheet_edge2): przypalenie przy ramie, brzegi ciemniejsze (vig = 26% projektu), cien ramy 6 j. (gora/lewo mocniej)."""
    h, w = col.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    dl, dr, dt, db = xx - frame, (w - 1 - frame) - xx, yy - frame, (h - 1 - frame) - yy
    d = np.minimum(np.minimum(dl, dr), np.minimum(dt, db))
    n = fnoise(h, w, 12 * S / 2, seed) * 7 * S / 2 + fnoise(h, w, 2.5 * S / 2, seed + 1) * 2 * S / 2
    edge = np.exp(-np.clip(d + n, 0, None) / (burn_w * S / 2))
    burnt = hexc('#9a7040') / 255
    col = col * (1 - burn * edge)[..., None] * (1 - 0.22 * edge[..., None]) + col * burnt * (0.22 * edge[..., None])
    v = (1 - vig * 0.55) + vig * 0.55 * np.clip(d / (vig_d or 90 * S / 2), 0, 1) ** 0.8
    col = col * v[..., None]
    lin = lambda q, L: np.clip(1 - np.clip(q, 0, None) / L, 0, 1)
    a = np.maximum(np.maximum(0.45 * lin(dt, 6 * S / 2), 0.42 * lin(dl, 6 * S / 2)), np.maximum(0.25 * lin(db, 4 * S / 2), 0.25 * lin(dr, 4 * S / 2)))
    return col * (1 - a[..., None]) + hexc('#3a2410') * a[..., None]


# ---------------------------------------------------------------- rama: zelazo na zewnatrz, mosiezna listwa wewnatrz (frame3 + iron_grade298)
def frame_iron(w, h, fw=24, seed=0, brass_w=None, open_sides=''):
    """Rama arkusza B (fw px): zewnetrzna czesc czarne zelazo z krawedziami 1 px, wewnetrzna listwa mosiezna (fw*0.25).
    open_sides: 'l','r','t','b' - bok bez ramy (styk paneli)."""
    bz = brass_w or max(4, int(round(fw * 0.25)))
    ib = fw - bz
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    dT, dB, dL, dR = yy, h - 1 - yy, xx, w - 1 - xx
    if 'l' in open_sides:
        dL = dL + 1e6
    if 'r' in open_sides:
        dR = dR + 1e6
    if 't' in open_sides:
        dT = dT + 1e6
    if 'b' in open_sides:
        dB = dB + 1e6
    d = np.minimum(np.minimum(dT, dB), np.minimum(dL, dR))
    A = (d < fw).astype(np.float32)
    horiz = (np.minimum(dT, dB) <= np.minimum(dL, dR))
    lit_side = (np.minimum(dT, dL) <= np.minimum(dB, dR))
    nh = fnoise(h, w, 18, seed, 3)
    nv = fnoise(h, w, 3, seed + 1, 18)
    n = np.where(horiz, nh, nv)
    # 299r2b (recenzja: zelazo jasnosc 25-40 zlewa sie ze skora, makieta 55-100): srodek zelaza #45403a (makieta #3e3a35..#55504a)
    col = hexc(IRON_MID) * (1 + np.clip(0.032 * n + 0.01 * fnoise(h, w, 0.7, seed + 2), -0.06, 0.06))[..., None]
    # mloteczkowanie (forged294)
    dent = fnoise(h, w, 9, seed + 3)
    gy, gx = np.gradient(dent)
    col = col * (1 + 0.06 * np.clip(-(gx * LD[0] + gy * LD[1]) * 9.0, -1, 1))[..., None]
    # profil: waleczek (jasny pas 1/3 zelaza) i rowek
    p = d / max(1, ib)
    roll = np.exp(-((p - 0.30) / 0.14) ** 2)
    col = col * (1 + 0.18 * roll * np.where(lit_side, 1.0, 0.45))[..., None]
    groove = np.exp(-((p - 0.62) / 0.07) ** 2)
    col = col * (1 - 0.35 * groove)[..., None]
    # 299r2b (recenzja: jasna obwodka 2 px #898379 = srebrna nitka w 1080p): zewnetrzny brzeg 1 px ciemny ze wszystkich stron, za nim faza
    # 5 px - blik od gory i z lewej (cieply, miekki spadek), cien od dolu i z prawej
    fz = np.clip(1 - (d - 1) / 5.0, 0, 1) * (d >= 1)
    col = np.where(lit_side[..., None], mixc(col, '#857d70', fz * 0.85), mixc(col, '#14120f', fz * 0.75))
    col = np.where((d < 1)[..., None], hexc('#14120f'), col)
    ie = (d >= ib - 2) & (d < ib)
    col = np.where((ie & lit_side)[..., None], hexc('#0b0a09'), col)
    col = np.where((ie & ~lit_side)[..., None], hexc('#55504a'), col)
    col = iron_grade(col) * 0.5 + col * 0.5
    # listwa mosiezna z tekstury mosiadzu
    bs = brass_surface(h, w, seed + 5)
    bs = bs * (0.92 + 0.08 * np.where(horiz, nh, nv))[..., None] * 0.95
    e1 = np.clip(1 - (d - ib) / 2, 0, 1)[..., None]
    e2 = np.clip(1 - (fw - 1 - d) / 2, 0, 1)[..., None]
    bl, bd = hexc('#e0c07a'), hexc('#3a2a12')
    ls = lit_side[..., None]
    bc = np.where(ls, bs * (1 - e1) + bl * e1, bs * (1 - e1) + bd * e1)
    bc = np.where(ls, bc * (1 - e2) + bd * e2, bc * (1 - e2) + bl * e2)
    col = np.where((d >= ib)[..., None], bc, col)
    return np.dstack([np.clip(col / 255, 0, 1), A]).astype(np.float32)


def corner_plate(D=100, seed=11, which='tl', rivets=3):
    """Kute okucie L (bez mieczy i bez Tronu): D px, orientacja which (tl/tr/bl/br).
    299r2b (recenzja: okucia za male, ramiona ok. 35 j. wobec ok. 70 j. makiety): dwa ramiona-plaskowniki na cala strefe rogu (do D-2 px),
    grubosc 0,30 D, koniec ramienia stopniowany (wezszy jezyk z nitem), zelazo IRON_MID z faza 4 px. Ksztalt odbijany PRZED cieniowaniem -
    blik fazy zawsze od gory i z lewej. rivets: 2 = nity na koncach ramion, 3 = + nit w rogu (gdy nie ma guza)."""
    T = D * 0.30
    P = 2
    tw = T * 0.62          # jezyk na koncu ramienia
    tl = D * 0.20          # dlugosc jezyka

    def fn(d, s):
        e = D - P
        h1 = [(P, P), (e - tl, P), (e - tl, P + (T - tw) / 2), (e - 3, P + (T - tw) / 2), (e, P + T / 2), (e - 3, P + (T + tw) / 2),
              (e - tl, P + (T + tw) / 2), (e - tl - T * 0.25, P + T), (P + T, P + T), (P + T, e - tl - T * 0.25),
              (P + (T + tw) / 2, e - tl), (P + (T + tw) / 2, e - 3), (P + T / 2, e), (P + (T - tw) / 2, e - 3), (P + (T - tw) / 2, e - tl),
              (P, e - tl)]
        d.polygon([(x * s, y * s) for x, y in h1], fill=255)
    A = mk(D, D, fn)
    fx, fy = which[1] == 'r', which[0] == 'b'
    if fx:
        A = A[:, ::-1]
    if fy:
        A = A[::-1, :]
    A = np.ascontiguousarray(A)
    col = iron_fill(D, D, seed, vertical=False, base_c=IRON_MID)
    b = gblur(A, 1.6)
    gy, gx = np.gradient(b)
    g = np.sqrt(gx * gx + gy * gy) + 1e-6
    l = litf(-gx / g, -gy / g)
    band = np.clip((1 - np.clip((gblur(A, 2.6) - 0.5) * 2, 0, 1)) * A * 1.8, 0, 1)
    colb = np.where((l > 0)[..., None], mixc(col, '#8d867a', np.clip(l, 0, 1)), mixc(col, '#0e0d0b', np.clip(-l, 0, 1)))
    col = col * (1 - band[..., None]) + colb * band[..., None]
    col = iron_grade(col, 1.06 if which[0] == 't' else 0.92) * 0.6 + col * 0.4
    out = np.dstack([np.clip(col / 255, 0, 1), A]).astype(np.float32)
    rd = max(8, int(D * 0.11))
    e = D - P
    pos = [(e - tl * 0.55, P + T / 2), (P + T / 2, e - tl * 0.55), (P + T / 2, P + T / 2)][:rivets]
    for (x, y) in pos:
        x = D - x if fx else x
        y = D - y if fy else y
        out = put_rivet(out, x, y, rd, 'brass')
    return np.ascontiguousarray(contact(out, 2, 3, 3, 0.55))


def boss_pyramid(D=76, seed=51):
    """299r2b (recenzja: guz makiety = zelazny z mosieznym rantem i piramidka, ok. 38 j.): kuty guz rogu - mosiezny rant z faza, tarcza
    zelaza IRON_MID z faza, w srodku czworoboczna piramidka (sciany gora/lewo jasne, dol/prawo ciemne) z cieniem na tarczy."""
    c = D / 2
    Dc = D + 8   # plotno z zapasem na cien w prawo/dol (cien nie uciety na brzegu obrazka); lewy gorny rog guza = lewy gorny rog plotna
    sdf = sdf_circle(Dc, Dc, c, c, c - 2)
    ring = brass(Dc, Dc, 'rect', seed, line=False, sdf=sdf)
    r2 = c - 2 - max(4, D * 0.085)
    sdf2 = sdf_circle(Dc, Dc, c, c, r2)
    disc = iron_plate(Dc, Dc, 'rect', seed + 1, bw=4, sdf=sdf2, base_c=IRON_MID)
    out = over(ring, disc)
    hs = r2 * 0.56
    faces = {'t': [(c - hs, c - hs), (c + hs, c - hs), (c, c)], 'l': [(c - hs, c - hs), (c, c), (c - hs, c + hs)],
             'r': [(c + hs, c - hs), (c + hs, c + hs), (c, c)], 'b': [(c - hs, c + hs), (c, c), (c + hs, c + hs)]}
    tone = {'t': '#a39b8c', 'l': '#6f685e', 'r': '#2a2622', 'b': '#17140f'}
    full = mk(Dc, Dc, lambda d, s: d.polygon([((c - hs) * s, (c - hs) * s), ((c + hs) * s, (c - hs) * s), ((c + hs) * s, (c + hs) * s),
                                             ((c - hs) * s, (c + hs) * s)], fill=255))
    sh = gblur(shift(full, 2, 3), 2.0) * (1 - full) * 0.6
    out[..., :3] = out[..., :3] * (1 - sh[..., None])
    n = 1 + 0.05 * fnoise(Dc, Dc, 1.2, seed + 3)
    for k, pts in faces.items():
        m = mk(Dc, Dc, lambda d, s, pts=pts: d.polygon([(x * s, y * s) for x, y in pts], fill=255))
        fc = hexc(tone[k])[None, None] * n[..., None]
        out = over(out, np.dstack([np.clip(fc / 255, 0, 1), m]).astype(np.float32))
    # krawedzie piramidki: jasna przekatna gora-lewo, ciemne obrzeze podstawy
    rim = np.clip(full - erode(full, 3), 0, 1)
    out[..., :3] = out[..., :3] * (1 - 0.45 * rim[..., None])
    out[..., 3] *= np.clip(sdf[0] + 0.5, 0, 1)   # brass/iron_plate na plotnie Dc - tylko kolo
    return contact(out, 2, 3, 4, 0.55)


# ---------------------------------------------------------------- wosk i emalia
def wax_seal(D, seed=41, pal='wax2', blank=True):
    """Pieczec woskowa (wax_seal297) - bez rysunku Heraldry Studio: pusty odcisk z pierscieniem (blank) albo proceduralna korona."""
    c = D / 2
    yy, xx = np.mgrid[0:D, 0:D].astype(np.float32)
    ang = np.arctan2(yy - c, xx - c)
    rr = np.sqrt((xx - c) ** 2 + (yy - c) ** 2)
    r = rng(seed)
    wob = sum(r.uniform(0.01, 0.03) * np.sin(k * ang + r.uniform(0, 6)) for k in (3, 5, 7, 11))
    R = (D / 2 - D * 0.07) * (1 + wob - 0.04)
    A = np.clip(R - rr + 0.5, 0, 1)
    dome = np.sqrt(np.clip(1 - (rr / R) ** 2, 0, 1)) ** 0.5
    ringc = np.exp(-((rr - R * 0.80) / (R * 0.06)) ** 2) * 0.30
    inner = np.clip((R * 0.74 - rr) / 2 + 0.5, 0, 1)
    Hm = dome * 0.6 + ringc - inner * 0.14
    s = np.zeros((D, D), np.float32)
    if not blank:
        cw = D * 0.42
        s = crown_mask(D, D, c, c + D * 0.02, cw) * inner
        Hm = gblur(Hm, 0.5) - gblur(s, 0.7) * 0.34
    wob2 = sum(r.uniform(0.03, 0.07) * np.sin(k * ang + r.uniform(0, 6)) for k in (2, 3, 5, 9))
    drip = 0.16 * np.exp(-((ang - math.pi / 2) / 0.55) ** 2) + 0.06 * np.exp(-((ang - 2.2) / 0.3) ** 2)
    R2 = (D / 2 - 2) * (1 + wob2 - 0.06 + drip) * 0.94
    A2 = np.clip(R2 - rr + 0.5, 0, 1)
    A = np.maximum(A, A2)
    Hm = np.maximum(Hm * np.clip(R - rr + 0.5, 0, 1), gblur(A2, 1.5) * 0.12)
    L = shade(Hm * D * 0.14, A, pal, k=1.0, spec=0.55, shin=40, ao=0.3, ao_r=3, rough=0.02, seed=seed, contrast=1.8)
    if not blank:
        sm = gblur(s, 0.6)
        ish = np.clip(sm - shift(sm, 2, 2), 0, 1)
        lit = np.clip(sm - shift(sm, -2, -2), 0, 1)
        L = over(L, rgba_col(hexc('#1a0302'), ish * 0.55))
        L = over(L, rgba_col(hexc('#e89a80'), lit * 0.35))
    sx, sy = c - R * 0.50, c - R * 0.55
    sp = np.clip(1 - np.sqrt(((xx - sx) / (R * 0.15)) ** 2 + ((yy - sy) / (R * 0.07)) ** 2), 0, 1) ** 0.6
    L[..., :3] = L[..., :3] + (1 - L[..., :3]) * (0.50 * sp)[..., None]
    return contact(L, 2, 3, 3, 0.55)


def enamel_fill(pl, sdf, seed, top=RED_TOP, bot=RED_BOT, inset=6):
    """red_field298: lakier/emalia wewnatrz plyty (gradient, faktura, ciemne brzegi, blik u gory, spekania)."""
    d = sdf[0]
    h2, w2 = d.shape
    inner = np.clip(d - inset + 0.5, 0, 1)
    yy = np.mgrid[0:h2, 0:w2][0].astype(np.float32)
    t = (yy / h2)[..., None]
    rc = hexc(top) * (1 - t) + hexc(bot) * t
    rc = rc * (1 + 0.045 * fnoise(h2, w2, 1.4, seed) + 0.03 * fnoise(h2, w2, 7, seed + 1) + 0.02 * fnoise(h2, w2, 30, seed + 2))[..., None]
    di = np.clip(d - inset, 0, None)
    rc = rc * (1 - 0.30 * np.exp(-di / 9.0))[..., None]
    tb = np.exp(-((yy / h2 - 0.20) / 0.10) ** 2) * np.clip(di / 10, 0, 1)
    rc = mixc(rc, '#f0b8a0', tb * 0.16)
    n1 = fnoise(h2, w2, 9, seed + 7)
    crk = np.clip(1 - np.abs(n1) / 0.025, 0, 1) * (fnoise(h2, w2, 20, seed + 8) > 0.1)
    rc = mixc(rc, '#1a0604', crk * 0.30 * inner)
    rc = rc * (1 - 0.35 * np.exp(-di / 3.0) * (yy < h2 / 2))[..., None]
    out = pl.copy()
    out[..., :3] = pl[..., :3] * (1 - inner[..., None]) + np.clip(rc / 255, 0, 1) * inner[..., None]
    return out


def framed_button(w, h, kind, seed=60, shape='oct', rim=6, rivets=True):
    """Przycisk B: obwodka mosiezna (rim px, faza) i pole: 'brass' (zwykly - mosiadz grawerowany), 'iron' (zamkniecie/Done - czarne zelazo
    z nitami), 'red' (glowny - emalia/wosk), 'leather' (skora). Pole wpuszczone o rim px; kontakt-cien w obrazku."""
    c = min(h * 0.28, 18)
    sdf = sdf_poly(w, h, plate_pts(w, h, shape, c))
    pl = brass(w, h, shape, seed, level='hi', line=False, c=c, sdf=sdf)
    d = sdf[0]
    inner = np.clip(d - rim + 0.5, 0, 1)
    if kind == 'brass':
        fld = brass(w, h, shape, seed + 3, level='text', line=False, c=c, sdf=(d - rim, sdf[1], sdf[2]))
        fld[..., :3] = np.clip(fld[..., :3] * 1.12, 0, 1)
    elif kind == 'iron':
        fld = iron_plate(w, h, shape, seed + 3, bw=3, sdf=(d - rim, sdf[1], sdf[2]))
    elif kind == 'red':
        fld = enamel_fill(pl, sdf, seed, inset=rim)
    else:
        col = leather_flat(h, w, seed + 3)
        fld = np.dstack([np.clip(col / 255, 0, 1), inner]).astype(np.float32)
    fld[..., 3] = fld[..., 3] * inner if kind != 'red' else inner
    out = over(pl, fld)
    # cien wewnetrzny pola u gory i z lewej (wpuszczenie)
    di = np.clip(d - rim, 0, None)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    ish = np.exp(-di / 3.0) * inner * 0.45
    out[..., :3] = out[..., :3] * (1 - ish[..., None])
    if rivets and kind in ('iron', 'brass') and w > 2.5 * h:
        D = max(8, int(h * 0.16))
        for ex in (rim + h * 0.32, w - rim - h * 0.32):
            out = put_rivet(out, ex, h / 2, D, 'brass')
    return out


# ---------------------------------------------------------------- ikony: sylwetka ze stylu 1 (nasze rysunki) w mosiadzu
def relief_from_alpha(alpha, metal='brass', seed=0, light=1.0, outline=True, flat=False, src=None):
    """Ikona B z maski (alfa ikony stylu 1): wypukly mosiadz (albo zelazo/wosk) z jasna warga u gory i ciemnym obrysem."""
    h, w = alpha.shape
    s = np.clip(alpha, 0, 1)
    small = min(h, w) < 44
    Hm = gblur(s, 0.9 if small else 1.6) * 6.0
    if metal == 'brass':
        col = brass_surface(h, w, seed)
        L = shade(Hm, s, 'brass', k=1.2, spec=0.40, shin=26, rough=0.0, seed=seed, contrast=1.3)
        col = col * 0.55 + L[..., :3] * 255 * 0.55
    elif metal == 'brass_dark':
        col = brass_surface(h, w, seed) * 0.62
        L = shade(Hm, s, 'brass', k=1.2, spec=0.25, shin=26, rough=0.0, seed=seed, contrast=1.3)
        col = col * 0.6 + L[..., :3] * 255 * 0.25
    elif metal == 'iron':
        col = iron_fill(h, w, seed) * 1.6
        L = shade(Hm, s, 'iron4', k=1.2, spec=0.35, shin=26, rough=0.0, seed=seed, contrast=1.4)
        col = col * 0.4 + L[..., :3] * 255 * 0.7
    else:
        L = shade(Hm, s, 'wax2', k=1.2, spec=0.40, shin=30, rough=0.0, seed=seed, contrast=1.5)
        col = L[..., :3] * 255
    if flat:
        col = col * 0 + brass_surface(h, w, seed)
    col = col * light
    out = np.dstack([np.clip(col / 255, 0, 1), s]).astype(np.float32)
    if src is not None:
        # rysunek wewnetrzny ikony stylu 1 (ciemniejsze kreski/pola niz jej srednia) jako grawer: ciemne dno, jasna warga pod spodem
        lum = src[..., :3].mean(-1)
        inside = s > 0.6
        if inside.any():
            ref = np.median(lum[inside])
            det = np.clip((ref - lum) / 0.18, 0, 1) * erode(s, 3)
            det = gblur(det, 0.5)
            out = over(out, rgba_col(hexc('#e8d098' if metal != 'iron' else '#9aa0a8'), np.clip(shift(det, 0, 1) - det, 0, 1) * 0.35))
            out = over(out, rgba_col(hexc('#1e1206'), det * 0.75))
    lip = np.clip(s - shift(s, 0, 2), 0, 1)
    out = over(out, rgba_col(hexc('#f4e0a8' if metal.startswith('brass') else '#c8ccd2'), lip * s * 0.45))
    if outline:
        ol = np.clip(dilate(s, 3) - s, 0, 1)
        out = over(rgba_col(hexc('#0c0703'), ol * (0.55 if small else 0.85)), out)
    return out


def colour_hint(img, mask_fn):
    return img


# ---------------------------------------------------------------- kontrast (WCAG)
def rel_lum(c):
    c = hexc(c) / 255.0
    c = np.where(c <= 0.03928, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
    return float(0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2])


def contrast(a, b):
    la, lb = rel_lum(a), rel_lum(b)
    hi, lo = max(la, lb), min(la, lb)
    return (hi + 0.05) / (lo + 0.05)


def mean_hex(img, x0=0.25, x1=0.75, y0=0.25, y1=0.75):
    """Sredni kolor srodka obrazka (RGBA float albo RGB 0..255) jako #rrggbb."""
    a = np.asarray(img, np.float32)
    h, w = a.shape[:2]
    reg = a[int(h * y0):max(int(h * y0) + 1, int(h * y1)), int(w * x0):max(int(w * x0) + 1, int(w * x1))]
    rgb = reg[..., :3]
    if rgb.max() <= 1.001:
        rgb = rgb * 255
    m = rgb.reshape(-1, 3).mean(0)
    return '#%02x%02x%02x' % tuple(int(round(v)) for v in np.clip(m, 0, 255))


# ---------------------------------------------------------------- zestawy: uklad (nazwy, wymiary, polozenia w atlasie, klucze) z 1_parchment
import json
import copy


class Zestaw:
    """Zestaw stylu 1 (manifest + atlas) jako wzor: B ma te same klucze, wymiary i polozenia w atlasie (sprawdz.py)."""

    def __init__(self, src_dir):
        self.src = src_dir
        with open(os.path.join(src_dir, 'manifest.json'), encoding='utf-8') as f:
            self.m = json.load(f)
        self.atlas = None
        ai = self.m.get('atlas')
        if ai:
            self.atlas = F(Image.open(os.path.join(src_dir, ai.get('file', 'atlas.png'))).convert('RGBA')) / 255.0
        self.imgs = self.m['images']

    def size(self, key):
        e = self.imgs[key]
        r = e.get('atlas')
        if r:
            return int(r['w']), int(r['h'])
        if 'w' in e and 'h' in e:
            return int(e['w']), int(e['h'])
        im = Image.open(os.path.join(self.src, e['file']))
        return im.size

    def cut(self, key):
        """Obrazek stylu 1 (RGBA float) - wycinek atlasu albo plik."""
        e = self.imgs[key]
        r = e.get('atlas')
        if r and self.atlas is not None:
            return self.atlas[r['y']:r['y'] + r['h'], r['x']:r['x'] + r['w']].copy()
        return F(Image.open(os.path.join(self.src, e['file'])).convert('RGBA')) / 255.0

    def write(self, out_dir, images, colours=None, extra=None, desc=None, hires=(), extra_images=None, override=None):
        """images: klucz -> RGBA float (rozmiar = wzor). Atlas o tych samych polozeniach, pliki "file" osobno, manifest z tymi samymi kluczami.
        299r1: hires - klucze plikow ("file") zapisanych w 2x pikseli wzoru (te same game_w/game_h - ostre w 4K); extra_images - klucz ->
        (obrazek, wpis manifestu) tylko w B (osobny plik, np. sheet_fill4k); override - klucz -> pola wpisu podmienione w B (nine_slice, fill...)."""
        os.makedirs(out_dir, exist_ok=True)
        m = copy.deepcopy(self.m)
        miss = [k for k in self.imgs if k not in images]
        if miss:
            raise RuntimeError('%s: brak obrazkow B: %s' % (out_dir, ', '.join(sorted(miss))))
        atlas = None
        ai = m.get('atlas')
        if ai:
            atlas = np.zeros((int(ai['h']), int(ai['w']), 4), np.float32)
        for k, e in m['images'].items():
            img = images[k]
            w, h = self.size(k)
            if k in hires:
                if 'file' not in e or e.get('atlas'):
                    raise RuntimeError('%s/%s: hires tylko dla osobnego pliku' % (out_dir, k))
                w, h = 2 * w, 2 * h
                if 'w' in e:
                    e['w'], e['h'] = w, h
            if img.shape[0] != h or img.shape[1] != w:
                raise RuntimeError('%s/%s: rozmiar %dx%d, wzor %dx%d' % (out_dir, k, img.shape[1], img.shape[0], w, h))
            r = e.get('atlas')
            if r is not None and atlas is not None:
                atlas[r['y']:r['y'] + h, r['x']:r['x'] + w] = img
            if 'file' in e:
                save_png(img, os.path.join(out_dir, e['file']))
            if desc and k in desc:
                e['desc'] = desc[k]
        for k, (img, e) in (extra_images or {}).items():
            if k in m['images']:
                raise RuntimeError('%s: extra_images %s juz jest we wzorze' % (out_dir, k))
            e = dict(e)
            e['file'] = e.get('file', k + '.png')
            e['w'], e['h'] = int(img.shape[1]), int(img.shape[0])
            save_png(img, os.path.join(out_dir, e['file']))
            m['images'][k] = e
        for k, kv in (override or {}).items():
            if k not in m['images']:
                raise RuntimeError('%s: override %s - brak klucza' % (out_dir, k))
            m['images'][k].update(kv)
        if atlas is not None:
            save_png(atlas, os.path.join(out_dir, ai.get('file', 'atlas.png')))
        if colours is not None:
            if set(colours.keys()) != set(m.get('colours', {}).keys()):
                raise RuntimeError('%s: klucze colours rozne od wzoru' % out_dir)
            m['colours'] = colours
        for k, v in (extra or {}).items():
            if k not in m:
                raise RuntimeError('%s: nowy klucz manifestu %s' % (out_dir, k))
            m[k] = v
        with open(os.path.join(out_dir, 'manifest.json'), 'w', encoding='utf-8', newline='\n') as f:
            json.dump(m, f, ensure_ascii=True, indent=1, sort_keys=True)
            f.write('\n')
        return m


def edge_dist(A, maxd=32):
    """Odleglosc (px) od krawedzi sylwetki (alfa > 0,5) do maxd - kolejne erozje 3x3 (bez scipy)."""
    m = np.pad((A > 0.5).astype(np.float32), 1)
    d = np.zeros_like(m)
    cur = m
    for i in range(maxd):
        d += cur
        cur = erode(cur, 3)
        if cur.max() <= 0:
            break
    return d[1:-1, 1:-1]


def framed_silhouette(A, seed=0, fw=14, fill='leather', brass_w=4, field=None):
    """Panel o ksztalcie sylwetki A (np. panel paska stylu 1): pole skory (albo field RGB 0..255), rama czarnego zelaza fw px wzdluz brzegu
    z mosiezna listwa wewnetrzna brass_w px; oswietlenie fazy z gradientu sylwetki (gora-lewo jasniej)."""
    h, w = A.shape
    d = edge_dist(A, fw + 12)
    ib = fw - brass_w
    b = gblur(A, 3.0)
    gy, gx = np.gradient(b)
    g = np.sqrt(gx * gx + gy * gy) + 1e-6
    l = gblur(litf(-gx / g, -gy / g) * (g > 1e-3), 2.0)
    if field is None:
        field = leather_flat(h, w, seed + 3)
    col = field.copy()
    # cien ramy na polu 8 px
    sh = np.clip(1 - (d - fw) / 8.0, 0, 1) * (d >= fw) * (0.45 + 0.2 * np.clip(l, 0, 1))
    col = col * (1 - sh)[..., None]
    ir = iron_fill(h, w, seed, vertical=False)
    p = d / max(1, ib)
    ir = ir * (1 + 0.18 * np.exp(-((p - 0.35) / 0.18) ** 2))[..., None]
    ir = np.where((d < 2.5)[..., None], np.where((l > 0)[..., None], mixc(ir, '#6a6f78', np.clip(l, 0, 1)), mixc(ir, '#0b0c0e', np.clip(-l, 0, 1) + 0.3)), ir)
    ir = iron_grade(ir)
    bs = brass_surface(h, w, seed + 5) * 0.95
    e1 = np.clip(1 - (d - ib) / 1.5, 0, 1)[..., None]
    e2 = np.clip(1 - (fw - d) / 1.5, 0, 1)[..., None]
    lp = (l > 0)[..., None]
    bs = np.where(lp, bs * (1 - e1) + hexc('#e0c07a') * e1, bs * (1 - e1) + hexc('#3a2a12') * e1)
    bs = np.where(lp, bs * (1 - e2) + hexc('#3a2a12') * e2, bs * (1 - e2) + hexc('#e0c07a') * e2)
    col = np.where((d < ib)[..., None], ir, np.where((d < fw)[..., None], bs, col))
    return np.dstack([np.clip(col / 255, 0, 1), np.clip(A, 0, 1)]).astype(np.float32)


# ---------------------------------------------------------------- 299r1: skora z DELIKATNYM tloczeniem (nie pikowana kanapa), natywne 4K
def leather_emboss(w, h, S=2.0, seed=111, grid=(960.0 % 108.0, 40.0, 216.0, 144.0), x_off=0, y_off=0, base='#2e1c13'):
    """Tlo ekranu B (makieta B: wall298 przy k 0,55): gladka ciemna skora z ziarnem i porami w natywnych pikselach, plytko wytloczona krata
    rombow (rowek ok. 1,5 j. z jasnym rantem po stronie swiatla), bardzo lekka wypuklosc rombu (2-3%, bez kopulek, guzikow i przeszyc),
    plamy w 2 duzych skalach. grid w jednostkach gry 1080p (jak leather_quilt), S = px PNG na jednostke."""
    lox, loy, lcw, lch = [g * S for g in grid]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    X, Y = xx + x_off, yy + y_off
    u = (X - lox) / lcw + (Y - loy) / lch
    v = (X - lox) / lcw - (Y - loy) / lch
    fu, fv = u - np.floor(u) - 0.5, v - np.floor(v) - 0.5
    g = math.sqrt(1 / lcw ** 2 + 1 / lch ** 2)
    du, dv = (0.5 - np.abs(fu)) / g, (0.5 - np.abs(fv)) / g
    dist = np.minimum(du, dv)
    del yy, xx, X, Y
    col = hexc(base)[None, None] * np.ones((h, w, 1), np.float32)
    # ziarno skory: drobne pory i mikrozmarszczki w natywnych pikselach
    n = (0.050 * _wn(h, w, 40 * S, seed) + 0.030 * _wn(h, w, 9 * S, seed + 1) + 0.022 * _wn(h, w, 1.0, seed + 2)
         + 0.016 * _wn(h, w, 2.2, seed + 3, 0.9))
    col = col * (1 + n)[..., None]
    r = rng(seed + 4)
    im = Image.new('L', (w, h), 0)
    d = ImageDraw.Draw(im)
    for _ in range(int(w * h / (55 * S * S))):
        x, y = r.uniform(0, w), r.uniform(0, h)
        q = r.uniform(0.35, 0.8) * S
        d.ellipse([x - q, y - q, x + q, y + q], fill=int(r.uniform(90, 200)))
    pores = gblur(F(im) / 255.0, 0.45)
    del im
    col = col * (1 - 0.24 * pores[..., None])   # 299r1b: pory wyrazniej
    # bardzo lekka wypuklosc rombu (2-3%) i rozne odcienie rombow (skora z kawalkow)
    iu, iv = np.floor(u), np.floor(v)
    h1 = (np.sin(iu * 12.9898 + iv * 78.233) * 43758.5453) % 1
    dome = np.clip((1 - (2 * fu) ** 2) * (1 - (2 * fv) ** 2), 0, 1)
    f = 1 + 0.025 * (dome - 0.5) + 0.035 * (h1 - 0.5)
    # 299r1b (recenzja: plaski "winyl"): delikatna poduszka rombu - srodek jasniej o ok. 7%, przy szwie ciemniej (miekki spadek 16 j.),
    # swiatlo z gory/lewej po stronie rombu, bez glebokich kopulek
    e = np.clip(dist / (16 * S), 0, 1)
    f = f * (0.90 + 0.10 * e ** 0.6)
    f = f * (1 + 0.035 * np.clip(-2 * fu, -1, 1) * np.sqrt(dome))
    # zmarszczki skory: wydluzony szum w poprzek poduszki (natywne px)
    f = f * (1 + 0.020 * _wn(h, w, 0.7, seed + 41, 3.0) * (1 - 0.5 * e))
    # rowek tloczenia: plytki (ciemniej o 30% w osi), jasny rant po stronie swiatla, ciemny po drugiej
    gw_ = 0.75 * S
    f = f * (1 - 0.38 * np.exp(-(dist / gw_) ** 2))
    lit_u = np.where(fu < 0, 1.0, -0.6)
    lit_v = np.where(fv > 0, 0.7, -0.4)
    lit = np.where(du < dv, lit_u, lit_v)
    f = f * (1 + 0.09 * np.clip(lit, 0, 1) * np.exp(-((dist - 1.9 * S) / (0.7 * S)) ** 2))
    f = f * (1 - 0.06 * np.clip(-lit, 0, 1) * np.exp(-((dist - 1.8 * S) / (0.8 * S)) ** 2))
    # plamy w 2 skalach i przetarcia
    f = f * (1 + 0.06 * _wn(h, w, 260 * S, seed + 91) + 0.035 * _wn(h, w, 80 * S, seed + 92))
    wear = np.clip((_wn(h, w, 30 * S, seed + 5) - 0.7) * 0.8, 0, 1)
    col = col * f[..., None]
    col = mixc(col, '#4e3424', wear * 0.15)
    # przeszycia: drobne, przygaszone punkty wzdluz rowka (makieta B), bez guzikow
    Ls = 0.5 * math.hypot(lcw, lch)
    along = np.where(du < dv, v, u) * Ls
    st = 9 * S
    dots = np.exp(-(((along % st) - st / 2) / (1.0 * S)) ** 2) * np.exp(-((dist - 4.2 * S) / (0.6 * S)) ** 2)
    col = mixc(col, '#5e4432', dots * 0.60)   # 299r1b: przeszycia widoczne (makieta B)
    return col


def sheet_overlay(w, h, fw, fade, top=0.28, left=0.28, bottom=0.40, right=0.38, shadow=0.42, shadow_w=12, col='#2c1a0a'):
    """299r1: winieta i cien ramy arkusza jako PRZEZROCZYSTA warstwa nad pergaminem (9-slice: zalezy tylko od odleglosci od boku, wiec
    rozciagany bok nie robi smug). fw - rama (px), fade - zanik winiety (px; konczy sie na granicy wycinkow). Swiatlo z lewej gory."""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    dl, dr, dt, db = xx - fw, (w - 1 - fw) - xx, yy - fw, (h - 1 - fw) - yy

    def side(dd, k):
        t = np.clip(dd / max(1.0, fade), 0, 1)
        return k * (1 - t * t * (3 - 2 * t)) ** 1.3

    a = 1 - (1 - side(dt, top)) * (1 - side(dl, left)) * (1 - side(db, bottom)) * (1 - side(dr, right))
    lin = lambda q, L: np.clip(1 - np.clip(q, 0, None) / L, 0, 1) ** 1.5
    sh = np.maximum(np.maximum(shadow * lin(dt, shadow_w), shadow * 0.92 * lin(dl, shadow_w)),
                    np.maximum(shadow * 0.5 * lin(db, shadow_w * 0.6), shadow * 0.5 * lin(dr, shadow_w * 0.6)))
    a = 1 - (1 - a) * (1 - sh)
    return rgba_col(hexc(col), a.astype(np.float32))


# ---------------------------------------------------------------- 299r3: WSPOLNA RAMA B i PERGAMIN (kryt-r2 R2-60, R2-61)
# Jedna rama dla ekranow 624, kart Card5, menu 624, lewego panelu osady, Esc mapy i gornej nakladki (gora.py - paczka glob-uklad):
# 9-slice 4K (2 px = 1 j. 1080p): fw 24 px = 12 j. (zelazo 9 j. z faza + mosiezna listwa 3 j.), kute naroza 104 px = 52 j. nierozciagane
# (okucie L z grotami + guz z piramidka), wewnatrz cien ramy na pergaminie. Cien arkusza (0/6 px, blur 18, alfa 0,55) to osobny 9-slice
# rama_b_shadow (rysowany POD arkuszem, z marginesem pad). Pergamin: parchment() 4K 1:1 (sheet_fill4k) + winieta brzegow -25% jako
# osobny 9-slice (vignette_b) + delikatne tloczenie pod sekcjami (emboss_b).
RAMA_FW = 24        # px PNG (12 j.)
RAMA_BRASS = 6      # px PNG (3 j.)
RAMA_CORNER = 104   # px PNG (52 j.) - strefa rogu 9-slice
IRON_DARK = '#2f2b27'   # 299r3: zelazo ramy ciemniejsze niz IRON_MID (w grze rama wygladala srebrnoszaro) - faza i blik robia kontrast


def corner_forged(D=104, seed=11, which='tl', rivets=3):
    """299r3 (R2-60): kute naroze - okucie L z grotami na koncach ramion (kowalskie, nie schodkowy jezyk), grubosc 0,30 D, faza 4 px,
    zelazo IRON_DARK. Odbite PRZED cieniowaniem (blik zawsze z lewej-gory). rivets: 2 = nity na ramionach, 3 = + nit w rogu."""
    T = D * 0.34
    P = 2
    e = D - P
    tip = D * 0.17

    def fn(d, s):
        h1 = [(P, P), (e - tip, P), (e - tip * 0.55, P - 0.0 + T * 0.10), (e, P + T / 2), (e - tip * 0.55, P + T * 0.90),
              (e - tip, P + T), (P + T + T * 0.35, P + T), (P + T, P + T + T * 0.35),
              (P + T, e - tip), (P + T * 0.90, e - tip * 0.55), (P + T / 2, e), (P + T * 0.10, e - tip * 0.55), (P, e - tip)]
        d.polygon([(x * s, y * s) for x, y in h1], fill=255)
    A = mk(D, D, fn)
    fx, fy = which[1] == 'r', which[0] == 'b'
    if fx:
        A = A[:, ::-1]
    if fy:
        A = A[::-1, :]
    A = np.ascontiguousarray(A)
    col = iron_fill(D, D, seed, vertical=False, base_c=IRON_DARK)
    b = gblur(A, 1.6)
    gy, gx = np.gradient(b)
    g = np.sqrt(gx * gx + gy * gy) + 1e-6
    l = litf(-gx / g, -gy / g)
    band = np.clip((1 - np.clip((gblur(A, 2.6) - 0.5) * 2, 0, 1)) * A * 1.8, 0, 1)
    colb = np.where((l > 0)[..., None], mixc(col, '#9a9284', np.clip(l, 0, 1)), mixc(col, '#0a0908', np.clip(-l, 0, 1)))
    col = col * (1 - band[..., None]) + colb * band[..., None]
    # grzbiet kucia wzdluz ramion (jasna linia 1/3 grubosci) - ramie wyglada na kute, nie wyciete z blachy
    ridge = np.clip(gblur(A, T * 0.22) * 1.6 - 0.9, 0, 1) * A
    col = mixc(col, '#6d665b', ridge * 0.35)
    col = iron_grade(col, 1.06 if which[0] == 't' else 0.92) * 0.6 + col * 0.4
    out = np.dstack([np.clip(col / 255, 0, 1), A]).astype(np.float32)
    rd = max(8, int(D * 0.11))
    pos = [(e - tip - rd * 0.9, P + T / 2), (P + T / 2, e - tip - rd * 0.9), (P + T / 2, P + T / 2)][:rivets]
    for (x, y) in pos:
        x = D - x if fx else x
        y = D - y if fy else y
        out = put_rivet(out, x, y, rd, 'brass')
    return np.ascontiguousarray(contact(out, 2, 3, 3, 0.55))


def rama_b(w, h, fw=RAMA_FW, brass_w=RAMA_BRASS, corner=RAMA_CORNER, corners=True, seed=3, open_sides='', inner_shadow=12):
    """299r3 (R2-60): WSPOLNA rama B (RGBA, przezroczysty srodek): zelazo IRON_DARK z faza (blik gora-lewo, cien dol-prawo), rowek,
    mosiezna listwa brass_w px, cien ramy na pergaminie inner_shadow px (przezroczysty, 9-slice bez smug), kute naroza corner px z guzem.
    Rozmiar obrazka dowolny (9-slice: boki = 1 px przekroju). Dla arkuszy 624, kart, menu i gornej nakladki (gora.py)."""
    sh = sheet_overlay(w, h, fw, 1, top=0.0, left=0.0, bottom=0.0, right=0.0, shadow=0.50, shadow_w=inner_shadow, col='#1e1208')
    fr = frame_iron(w, h, fw, seed, brass_w=brass_w, open_sides=open_sides)
    # 299r3: zelazo ciemniejsze (w grze srebrnoszare): przyciemnienie czesci zelaznej o 22%, faza zostaje
    # profil walcowy jak makieta B (zaokraglony pret: blik na 1/3 od zewnatrz, ciemne brzegi), zelazo o 22% ciemniejsze
    dd = edge_dist_box(w, h, open_sides)
    ib = fw - brass_w
    ir = dd < ib
    pp = np.clip(dd / max(1.0, ib - 1), 0, 1)
    cyl = 0.62 + 0.55 * np.clip(np.sin(np.pi * np.clip(pp * 1.05, 0, 1)), 0, 1) ** 0.8 + 0.30 * np.exp(-((pp - 0.33) / 0.10) ** 2)
    fr[..., :3] = np.where(ir[..., None], np.clip(fr[..., :3] * 0.70 * cyl[..., None], 0, 1), fr[..., :3])
    img = over(sh, fr)
    if corners:
        D = corner
        for wh, (x, y) in (('tl', (0, 0)), ('tr', (w - D, 0)), ('bl', (0, h - D)), ('br', (w - D, h - D))):
            if (wh[0] == 't' and 't' in open_sides) or (wh[0] == 'b' and 'b' in open_sides) or \
               (wh[1] == 'l' and 'l' in open_sides) or (wh[1] == 'r' and 'r' in open_sides):
                continue
            img = place(img, corner_forged(D, seed=11 + len(wh) + seed, which=wh, rivets=2), x, y)
        B = int(round(D * 0.68))   # guz ok. 35 j. (makieta B 38-40 j.) - ramiona okucia wystaja spod guza
        for wh, (x, y) in (('tl', (0, 0)), ('tr', (w - B - 7, 0)), ('bl', (0, h - B - 7)), ('br', (w - B - 7, h - B - 7))):
            if (wh[0] == 't' and 't' in open_sides) or (wh[0] == 'b' and 'b' in open_sides) or \
               (wh[1] == 'l' and 'l' in open_sides) or (wh[1] == 'r' and 'r' in open_sides):
                continue
            img = place(img, boss_pyramid(B, 51 + x + y), x, y)
    return img


def edge_dist_box(w, h, open_sides=''):
    """Odleglosc (px) od najblizszego boku prostokata w x h (boki z open_sides pominiete)."""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    big = 1e6
    dT = yy + (big if 't' in open_sides else 0)
    dB = h - 1 - yy + (big if 'b' in open_sides else 0)
    dL = xx + (big if 'l' in open_sides else 0)
    dR = w - 1 - xx + (big if 'r' in open_sides else 0)
    return np.minimum(np.minimum(dT, dB), np.minimum(dL, dR))


def rama_b_shadow(core=64, pad=72, dy=12, blur=18, alpha=0.55):
    """299r3 (R2-60): cien arkusza 0/6 j., blur 18 j. 1080p (sigma ok. 9 j. = 18 px PNG), alfa 0,55 jako 9-slice: obrazek (core + 2 pad)^2,
    prostokat arkusza od pad do pad+core; kod rysuje go POD arkuszem z marginesem -pad/2 j. (pad px PNG). nine_slice = pad + core/2."""
    n = core + 2 * pad
    # profil analityczny (tanh ~ rozmyta krawedz) w kazdym kierunku - prostokat przesuniety o dy w dol
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    def prof(t, sig):
        return 0.5 * (1 + np.tanh(t / (sig * 0.85)))
    cx = np.minimum(xx - pad, (pad + core - 1) - xx)
    cy_t = yy - (pad + dy)
    cy_b = (pad + core - 1 + dy) - yy
    a = prof(cx, blur) * prof(cy_t, blur) * prof(cy_b, blur)
    a = np.clip(a * alpha, 0, 1).astype(np.float32)
    return rgba_col(hexc('#0a0604'), a)


def vignette_b(n=512, border=240, k=0.25, seed=5):
    """299r3 (R2-61): winieta brzegow pergaminu -25% jako OSOBNY 9-slice (przezroczysty srodek): przyciemnienie przy brzegu do k (cieple),
    lekkie przypalenie (szum), zanik na border px. Rysowana nad pergaminem, pod rama."""
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    d = np.minimum(np.minimum(xx, n - 1 - xx), np.minimum(yy, n - 1 - yy))
    t = np.clip(d / float(border), 0, 1)
    a = k * (1 - t * t * (3 - 2 * t)) ** 1.6
    a = a * (1 + 0.20 * fnoise(n, n, 18, seed))
    return rgba_col(hexc('#3a2208'), np.clip(a, 0, 1).astype(np.float32))


def emboss_b(w=256, h=96, r=10, depth=0.10, seed=7):
    """299r3 (R2-61): delikatne tloczenie pod sekcja (9-slice): wglebiony prostokat - cien u gory i z lewej, blik u dolu i z prawej
    (swiatlo z lewej-gory), srodek przezroczysty. depth - sila (0,10 = ledwie widoczne)."""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    dT, dB, dL, dR = yy, h - 1 - yy, xx, w - 1 - xx
    f = lambda q: np.exp(-np.clip(q, 0, None) / 3.0)
    dark = np.maximum(f(dT), f(dL)) * (np.minimum(dT, dL) < r)
    lite = np.maximum(f(dB), f(dR)) * (np.minimum(dB, dR) < r)
    out = np.zeros((h, w, 4), np.float32)
    col = np.where((dark >= lite)[..., None], hexc('#2a1a0a') / 255.0, hexc('#fff4d8') / 255.0)
    out[..., :3] = col
    out[..., 3] = np.clip(np.maximum(dark * depth * 2.2, lite * depth * 1.6), 0, 1)
    return out


def pic_frame(n=96, iron=4, brass_w=4, inner=8, seed=9):
    """299r3 (R2-66): ramka obrazu w karcie - zelazo iron px + mosiadz brass_w px + cien wewnetrzny inner px (przezroczysty srodek, 9-slice)."""
    fr = frame_iron(n, n, iron + brass_w, seed, brass_w=brass_w)
    fr[..., :3] = fr[..., :3] * 0.85
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    fw = iron + brass_w
    d = np.minimum(np.minimum(xx, n - 1 - xx), np.minimum(yy, n - 1 - yy)) - fw
    a = np.clip(1 - np.clip(d, 0, None) / inner, 0, 1) ** 1.8 * 0.60 * (d >= 0)
    sh = rgba_col(hexc('#0a0604'), a.astype(np.float32))
    return over(sh, fr)


# ---------------------------------------------------------------- 299r4 (kryt-r3 R3-70): JEDEN PERGAMIN
# Karty B (Card5/b card_frame), ekrany 624 i arkusze biora pergamin z jednego pliku Ekrany624/6_leather_iron/sheet_fill4k.png = parchment(3840, 2160, 3)
# (ekrany.py FILL4K). Generatory nakladek (gora.py, pasek_rodzina.py) moga wziac TEN SAM pergamin wycinkiem: pergamin_wspolny(w, h, x0, y0) -
# kawalek 4K od (x0, y0) px (zawijany), bez nowego ziarna; wynik RGB 0..255 jak parchment().
_PERG4K = None


def pergamin_wspolny(w, h, x0=0, y0=0):
    global _PERG4K
    if _PERG4K is None:
        p = os.path.join(IMAGES, 'Ekrany624', STYLE_DIR, 'sheet_fill4k.png')
        if os.path.exists(p):
            _PERG4K = F(Image.open(p).convert('RGB'))
        else:
            _PERG4K = parchment(3840, 2160, 3)
    H, W = _PERG4K.shape[:2]
    yy = (np.arange(h) + y0) % H
    xx = (np.arange(w) + x0) % W
    return _PERG4K[yy][:, xx].astype(np.float32)
