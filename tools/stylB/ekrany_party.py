# -*- coding: utf-8 -*-
# 299r3 (krytyka R2-54..R2-59): grafika ekranow Druzyna / Ekwipunek / Port w stylu B - Ekrany624/6_leather_iron/party/ (atlas.png + manifest.json).
# Wlasny podfolder (ladowany przez ScreenSkinAssets624 przy pierwszym "party/..."), zeby nie mieszac w atlasie wspolnym ekranow i port/
# (te generuje ekrany.py zespolu material-karty). Materialy z stylB_core (mosiadz, zelazo, skora, wosk), rysunki znakow wodnych wlasne.
# Uruchom z korzenia repo: python -I tools/stylB/ekrany_party.py   (2 px PNG = 1 j. gry 1080p, gra w 4K przy skali 2)
import os, sys, json, math
import numpy as np
from PIL import Image, ImageDraw, ImageFont
sys.stdout.reconfigure(encoding='utf-8')
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import stylB_core as C

OUT = os.path.join(C.IMAGES, 'Ekrany624', C.STYLE_DIR, 'party')
INK_WM = '#6b5535'      # znak wodny i napis 'Brak' (R2-56)
WAX = '#8a2a1e'         # plakietka ostrzezenia / przycisk niszczacy (R2-55, R2-59)


def font(px, bold=False):
    for n in (('georgiab.ttf' if bold else 'georgia.ttf'), 'times.ttf'):
        p = os.path.join(os.environ.get('WINDIR', 'C:/Windows'), 'Fonts', n)
        if os.path.exists(p):
            return ImageFont.truetype(p, px)
    return ImageFont.load_default()


def solid(w, h, col, a=1.0):
    return C.rgba_col(C.hexc(col), np.full((h, w), a, np.float32))


def leather(w, h, seed, base=None):
    col = C.leather_flat(h, w, seed, base=base or C.LEATHER)
    return C.rgba(col)


def brass_rim(w, h, t, seed, shape='rect', c=None):
    """Obwodka mosiezna t px (faza) - wnetrze przezroczyste."""
    sdf = C.sdf_poly(w, h, C.plate_pts(w, h, shape, c))
    b = C.brass(w, h, shape, seed, level='hi', line=False, c=c, sdf=sdf)
    d = sdf[0]
    b[..., 3] *= np.clip(t - d + 0.5, 0, 1)
    return b, d


def inner_shadow(img, d, t, a=0.45, width=4.0):
    k = np.exp(-np.clip(d - t, 0, None) / width) * (d >= t) * a
    img = img.copy()
    img[..., :3] *= (1 - k)[..., None]
    return img


# ------------------------------------------------------------------ naglowki sekcji i kolumn: skora z mosiezna listwa (R2-54, R2-57)
def header(w=1254, h=132, seed=301, hover=False):
    img = leather(w, h, seed)
    if hover:
        img[..., :3] = np.clip(img[..., :3] * 1.16, 0, 1)
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32)
    # recenzja r3 pkt 8: skora nie plaska - wypuklosc (jasniej w 40% wysokosci, ciemniej przy listwach)
    v = 0.80 + 0.30 * np.exp(-((yy - h * 0.40) / (h * 0.34)) ** 2)
    img[..., :3] = np.clip(img[..., :3] * v[..., None], 0, 1)
    # tloczony rowek przy listwach: ciemna kreska 2 px + jasna warga 1 px pod nia
    for y in (14, h - 24):
        img[y:y + 2, :, :3] *= 0.55
        img[y + 2:y + 3, :, :3] = np.clip(img[y + 2:y + 3, :, :3] * 1.22, 0, 1)
    # listwa dolna 12 px i gorna 5 px (mosiadz poziomy - rozciaganie w poziomie bez zmian; 6 / 2,5 j. w 1080p)
    for y0, th in ((h - 13, 12), (0, 5)):
        strip = C.brass(w, th, 'rect', seed + y0, level='hi', line=False)
        img = C.place(img, strip, 0, y0)
    img[h - 16:h - 13, :, :3] *= 0.5          # cien nad dolna listwa
    img[5:8, :, :3] *= 0.62                   # cien pod gorna listwa
    return img


# ------------------------------------------------------------------ strzalki kute (R2-54, R2-55) - grot w lewo (pedzle gry obracaja HorizontalFlip)
# 299r4 (R3-44): rysunek ok. 24 j. w polu 32 j. (margines 4 j.), grawer - ciemna bruzda wzdluz krawedzi grotu i osi trzonu z jasna warga
# pod nia, ciemny obrys z relief_from_alpha: czytelna na skorze naglowka i na pergaminie wiersza, nie plaska pomaranczowa plama.
def arrow(D=64, double=False, seed=311):
    S = 4
    u = D * S
    im = Image.new('L', (u, u), 0)
    gr = Image.new('L', (u, u), 0)
    dr = ImageDraw.Draw(im)
    dg = ImageDraw.Draw(gr)
    lo, hi = 0.13, 0.87          # rysunek w 74% pola (24 j. z 32)

    def X(t):
        return u * (lo + (hi - lo) * t)

    def head(x0):
        pts = [(X(x0), u * 0.5), (X(x0 + 0.40), u * 0.17), (X(x0 + 0.40), u * 0.35),
               (X(x0 + 0.33), u * 0.5), (X(x0 + 0.40), u * 0.65), (X(x0 + 0.40), u * 0.83)]
        dr.polygon(pts, fill=255)
        dg.line([(X(x0 + 0.08), u * 0.5), (X(x0 + 0.34), u * 0.27)], fill=255, width=int(u * 0.035))
        dg.line([(X(x0 + 0.08), u * 0.5), (X(x0 + 0.34), u * 0.73)], fill=255, width=int(u * 0.035))
    if double:
        head(0.02)
        head(0.46)
    else:
        head(0.0)
        dr.rectangle([X(0.36), u * 0.41, X(0.92), u * 0.59], fill=255)
        dr.polygon([(X(0.92), u * 0.34), (X(1.0), u * 0.5), (X(0.92), u * 0.66)], fill=255)
        dg.line([(X(0.40), u * 0.5), (X(0.90), u * 0.5)], fill=255, width=int(u * 0.035))
    m = np.asarray(im.resize((D, D), Image.LANCZOS), np.float32) / 255
    g = np.asarray(gr.resize((D, D), Image.LANCZOS), np.float32) / 255 * m
    out = C.relief_from_alpha(m, 'brass', seed, light=1.12)
    out = C.over(out, C.rgba_col(C.hexc('#f4e0a8'), np.clip(C.shift(g, 0, 1) - g, 0, 1) * 0.55))
    return C.over(out, C.rgba_col(C.hexc('#2a1606'), g * 0.80))


# ------------------------------------------------------------------ pasek zdrowia: rama zelaza (wypelnienie ochra/wosk daje kod)
def hp_frame(w=256, h=46, seed=321):
    sdf = C.sdf_poly(w, h, C.plate_pts(w, h, 'rect'))
    fr = C.iron_plate(w, h, 'rect', seed, bw=2, sdf=sdf)
    d = sdf[0]
    fr[..., 3] *= np.clip(5 - d + 0.5, 0, 1)
    rim, _ = brass_rim(w, h, 1.6, seed + 1)
    rim2 = rim.copy()
    rim2[..., 3] *= np.clip(d - 4 + 0.5, 0, 1) * np.clip(5.5 - d + 0.5, 0, 1) * 2.0   # 1 px mosiadzu na wewnetrznej krawedzi
    out = C.over(fr, rim2)
    for x in (9, w - 9):
        out = C.put_rivet(out, x, h / 2, 7, 'brass')
    return out


# ------------------------------------------------------------------ klodka (LockButton) - bez czarnych kropek
def lock(on, D=40, seed=331):
    S = 4
    im = Image.new('L', (D * S, D * S), 0)
    dr = ImageDraw.Draw(im)
    if on:
        dr.rounded_rectangle([D * S * 0.22, D * S * 0.44, D * S * 0.78, D * S * 0.90], radius=D * S * 0.08, fill=255)
        dr.arc([D * S * 0.30, D * S * 0.12, D * S * 0.70, D * S * 0.66], 180, 360, fill=255, width=int(D * S * 0.10))
        dr.line([D * S * 0.35, D * S * 0.40, D * S * 0.35, D * S * 0.46], fill=255, width=int(D * S * 0.10))
        dr.line([D * S * 0.65, D * S * 0.40, D * S * 0.65, D * S * 0.46], fill=255, width=int(D * S * 0.10))
    else:
        dr.ellipse([D * S * 0.26, D * S * 0.26, D * S * 0.74, D * S * 0.74], outline=255, width=int(D * S * 0.09))
    m = np.asarray(im.resize((D, D), Image.LANCZOS), np.float32) / 255
    out = C.relief_from_alpha(m, 'brass' if on else 'brass_dark', seed + (1 if on else 0), light=1.0 if on else 0.85)
    if not on:
        out[..., 3] *= 0.75
    return out


# ------------------------------------------------------------------ miniatura w ramce (wiersze druzyny, popup ulepszen, sloty portu)
def thumb(w=260, h=126, seed=341):
    inner = leather(w, h, seed, base='#4a3220')
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    g = np.exp(-(((xx - w / 2) / (w * 0.55)) ** 2 + ((yy - h * 0.45) / (h * 0.6)) ** 2))
    inner[..., :3] = np.clip(inner[..., :3] * (0.78 + 0.42 * g)[..., None], 0, 1)   # recenzja r3 pkt 8: poswiata, nie czarny kwadrat
    rim, d = brass_rim(w, h, 3.0, seed + 1)
    out = C.over(inner, rim)
    return inner_shadow(out, d, 3.0, 0.50, 6.0)


# ------------------------------------------------------------------ znaki wodne pustych list (R2-56) i Discard z koksownikiem (R2-55)
def _engrave(draw_fn, w, h, S=4):
    im = Image.new('L', (w * S, h * S), 0)
    draw_fn(ImageDraw.Draw(im), S)
    return np.asarray(im.resize((w, h), Image.LANCZOS), np.float32) / 255


def watermark_crest(w=520, h=400):
    """Znak wodny: herb ogolny na skrzyzowanych mieczach. Recenzja r4 pkt 10 (plaski klipart): rycina - pole tarczy szrafowane pionowo
    (heraldyczna czerwien, bez rodu), zbrocza mieczy, slepy tlok (jasna krawedz u gory-lewej, cien u dolu-prawej) zamiast plaskiej plamy."""
    def field(dr, S):
        cx = w * S / 2
        top, bot = 30 * S, 270 * S
        half = 92 * S
        inset = 22 * S
        pts = []
        for i in range(41):
            t = i / 40.0
            ang = math.pi * t
            pts.append((cx - (half - inset) * math.cos(ang), top + inset + 120 * S + (bot - top - 120 * S - inset) * math.sin(ang) ** 1.3))
        pts = [(cx - half + inset, top + inset)] + pts + [(cx + half - inset, top + inset)]
        dr.polygon(pts, fill=255)

    def draw(dr, S):
        cx = w * S / 2
        top, bot = 30 * S, 270 * S
        half = 92 * S
        lw = int(5 * S)
        # skrzyzowane miecze za tarcza
        for sgn in (-1, 1):
            x0, y0 = cx - sgn * 150 * S, 40 * S
            x1, y1 = cx + sgn * 150 * S, 250 * S
            dr.line([x0, y0, x1, y1], fill=255, width=int(12 * S))
            gx, gy = x1 - sgn * 26 * S, y1 - 18 * S
            dr.line([gx - 26 * S, gy, gx + 26 * S, gy], fill=255, width=int(10 * S))
            dr.ellipse([x1 - 9 * S, y1 - 9 * S, x1 + 9 * S, y1 + 9 * S], fill=255)   # glowica
            dr.line([x0 + sgn * 18 * S, y0 + 12 * S, x1 - sgn * 60 * S, y1 - 42 * S], fill=0, width=int(3 * S))   # zbrocze (rycina)
        # tarcza (podwojny kontur)
        def shield(inset, width, fill):
            pts = []
            for i in range(41):
                t = i / 40.0
                ang = math.pi * t
                x = cx - (half - inset) * math.cos(ang)
                y = top + inset + 120 * S + (bot - top - 120 * S - inset) * math.sin(ang) ** 1.3
                pts.append((x, y))
            pts = [(cx - half + inset, top + inset)] + pts + [(cx + half - inset, top + inset)]
            dr.polygon(pts, fill=fill, outline=None)
            dr.line(pts + [pts[0]], fill=255, width=width, joint='curve')
        shield(0, int(11 * S), 0)
        shield(16 * S, int(4 * S), 0)               # pole tarczy - szrafowanie dodane nizej (rycina, nie plaska plama)
        # krokiew i trzy kule (herb ogolny, bez rodu)
        dr.line([cx - 72 * S, 192 * S, cx, 118 * S, cx + 72 * S, 192 * S], fill=255, width=int(22 * S), joint='curve')
        for (x, y) in ((cx - 45 * S, 80 * S), (cx + 45 * S, 80 * S), (cx, 228 * S)):
            dr.ellipse([x - 15 * S, y - 15 * S, x + 15 * S, y + 15 * S], fill=255)
    m = _engrave(draw, w, h)
    fm = _engrave(field, w, h)
    xx = np.mgrid[0:h, 0:w][1].astype(np.float32)
    hatch = np.clip(1.2 - np.abs(((xx + 0.5) % 7.0) - 3.5) / 1.1, 0, 1)   # pionowe kreski co 7 px (czerwien heraldyczna)
    m = np.clip(np.maximum(m, fm * hatch * 0.55 * (1 - m)), 0, 1)
    img = C.rgba_col(C.hexc(INK_WM), m * 0.40)
    # slepy tlok: jasna warga u gory-lewej, cien u dolu-prawej (wytloczenie w pergaminie)
    lip = np.clip(C.shift(m, -1, -1) - m, 0, 1)
    sh = np.clip(C.shift(m, 1, 1) - m, 0, 1)
    img = C.over(img, C.rgba_col(C.hexc('#f6e9c4'), lip * 0.45))
    img = C.over(img, C.rgba_col(C.hexc('#3a2a16'), sh * 0.35))
    # napis 'Brak' (pelny kolor #6b5535)
    t = Image.new('L', (w, h), 0)
    dr = ImageDraw.Draw(t)
    f = font(58)
    tw = dr.textlength('Brak', font=f)
    dr.text(((w - tw) / 2, 300), 'Brak', font=f, fill=255)
    tm = np.asarray(t, np.float32) / 255
    return C.over(img, C.rgba_col(C.hexc(INK_WM), tm))


def watermark_brazier(w=560, h=520, caption='Drag items here to discard'):
    def draw(dr, S):
        cx = w * S / 2
        lw = int(10 * S)
        # misa (pole lekko zacienione, kontur gruby)
        dr.chord([cx - 150 * S, 140 * S, cx + 150 * S, 300 * S], 0, 180, fill=70, outline=255, width=lw)
        dr.line([cx - 166 * S, 220 * S, cx + 166 * S, 220 * S], fill=255, width=int(13 * S))
        for i in range(-3, 4):
            dr.line([cx + i * 40 * S, 230 * S, cx + i * 34 * S, 290 * S], fill=255, width=int(5 * S))
        # trojnog
        dr.line([cx, 300 * S, cx, 400 * S], fill=255, width=lw)
        dr.line([cx - 40 * S, 290 * S, cx - 120 * S, 410 * S], fill=255, width=lw)
        dr.line([cx + 40 * S, 290 * S, cx + 120 * S, 410 * S], fill=255, width=lw)
        dr.line([cx - 90 * S, 360 * S, cx + 90 * S, 360 * S], fill=255, width=int(7 * S))
        # plomienie: pelne jezyki (zakrzywiona lza), pole polprzezroczyste, kontur pelny
        for dx, hh, lean in ((-92, 120, -14), (-44, 178, -8), (6, 205, 4), (58, 165, 10), (104, 112, 16)):
            x = cx + dx * S
            b = 214 * S
            left, right = [], []
            for i in range(25):
                t = i / 24.0
                yv = b - hh * S * t
                half = 30 * S * math.sin(math.pi * min(1.0, t * 1.15)) * (1 - t) ** 0.35 + 2 * S * (1 - t)
                xc = x + lean * S * t * t
                left.append((xc - half, yv))
                right.append((xc + half, yv))
            pts = left + right[::-1]
            dr.polygon(pts, fill=150)
            dr.line(pts + [pts[0]], fill=255, width=int(4 * S), joint='curve')
    m = _engrave(draw, w, h)
    img = C.rgba_col(C.hexc(INK_WM), m * 0.42)
    t = Image.new('L', (w, h), 0)
    dr = ImageDraw.Draw(t)
    f = font(30)
    tw = dr.textlength(caption, font=f)
    dr.text(((w - tw) / 2, 460), caption, font=f, fill=255)
    tm = np.asarray(t, np.float32) / 255
    return C.over(img, C.rgba_col(C.hexc(INK_WM), tm))


# ------------------------------------------------------------------ wosk matowy: plakietka ostrzezenia i przycisk niszczacy
def wax_plate(w, h, seed, rim_brass=True, c=None):
    sdf = C.sdf_poly(w, h, C.plate_pts(w, h, 'oct', c or min(h * 0.22, 12)))
    d = sdf[0]
    A = np.clip(d + 0.5, 0, 1)
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32)
    col = C.mixc(C.hexc(WAX)[None, None] * np.ones((h, w, 1), np.float32), '#4a3026', 0.42)   # recenzja r3 pkt 8: matowy, mniej nasycony
    n = 0.06 * C.fnoise(h, w, 18, seed) + 0.03 * C.fnoise(h, w, 3, seed + 1)
    col = col * (1 + n)[..., None] * (0.80 - 0.14 * yy / max(1, h - 1))[..., None]   # matowy: bez blikow, ciemniejszy niz Sell gry
    l = C.litf(sdf[1], sdf[2])
    bm = np.clip(1 - d / 4.0, 0, 1) * A
    col = np.where((l > 0)[..., None], C.mixc(col, '#9a5a4a', np.clip(l, 0, 1) * bm * 0.55), C.mixc(col, '#2a0805', np.clip(-l, 0, 1) * bm))
    img = np.dstack([np.clip(col / 255, 0, 1), A]).astype(np.float32)
    if rim_brass:
        rim, _ = brass_rim(w, h, 2.2, seed + 3, 'oct', c or min(h * 0.22, 12))
        img = C.over(img, rim)
        img = inner_shadow(img, d, 2.2, 0.35, 3.0)
    return img


# ------------------------------------------------------------------ slot ekwipunku: skora + 1 j. mosiadzu (R2-55)
def slot(w=120, h=120, seed=351):
    inner = leather(w, h, seed, base='#5a3d26')   # recenzja r3 pkt 8: skora, nie czarny kwadrat
    inner[..., 3] = 0.50                         # pod spodem przyciemniony obrazek slotu gry (sylwetka)
    rim, d = brass_rim(w, h, 3.0, seed + 1)     # 1,5 j. mosiadzu - widoczny w 1080p i ostry w 4K
    out = C.over(inner, rim)
    out = inner_shadow(out, d, 3.0, 0.6, 6.0)
    return out


def badge(w=96, h=44, seed=361):
    sdf = C.sdf_poly(w, h, C.plate_pts(w, h, 'oct', 9))
    b = C.brass(w, h, 'oct', seed, level='text', line=False, c=9, sdf=sdf)
    return C.contact(b, 1, 2, 2, 0.5)


def sack_plaque(w=240, h=64, seed=371):
    pl = badge(w, h, seed)
    S = 4
    im = Image.new('L', (40 * S, 48 * S), 0)
    dr = ImageDraw.Draw(im)
    dr.ellipse([4 * S, 14 * S, 36 * S, 46 * S], fill=255)
    dr.polygon([(12 * S, 16 * S), (28 * S, 16 * S), (24 * S, 8 * S), (16 * S, 8 * S)], fill=255)
    dr.rectangle([13 * S, 4 * S, 27 * S, 8 * S], fill=255)
    m = np.asarray(im.resize((40, 48), Image.LANCZOS), np.float32) / 255
    g = C.rgba_col(C.hexc('#3a2612'), m * 0.9)
    return C.place(pl, g, 14, (h - 48) // 2)


def boss(D=96, seed=381):
    sdf = C.sdf_circle(D, D, D / 2, D / 2, D / 2 - 2)
    b = C.brass(D, D, 'rect', seed, level='hi', line=False, sdf=sdf)
    d = sdf[0]
    inner = leather(D, D, seed + 1, base='#2a1a10')
    inner[..., 3] = np.clip(d - 4 + 0.5, 0, 1)
    out = C.over(b, inner)
    out = inner_shadow(out, d, 4, 0.5, 4.0)
    return C.contact(out, 1, 2, 2, 0.5)


# ------------------------------------------------------------------ port: tabliczka floty bez pieczeci, z kotwicami (R2-59)
def anchor_mask(D=56):
    S = 4
    im = Image.new('L', (D * S, D * S), 0)
    dr = ImageDraw.Draw(im)
    c = D * S / 2
    lw = int(D * S * 0.09)
    dr.ellipse([c - D * S * 0.11, D * S * 0.04, c + D * S * 0.11, D * S * 0.24], outline=255, width=int(lw * 0.8))
    dr.line([c, D * S * 0.22, c, D * S * 0.88], fill=255, width=lw)
    dr.line([c - D * S * 0.24, D * S * 0.36, c + D * S * 0.24, D * S * 0.36], fill=255, width=lw)
    dr.arc([c - D * S * 0.40, D * S * 0.40, c + D * S * 0.40, D * S * 0.92], 20, 160, fill=255, width=lw)
    for s in (-1, 1):
        x = c + s * D * S * 0.38
        dr.polygon([(x, D * S * 0.58), (x - s * D * S * 0.02, D * S * 0.72), (x + s * D * S * 0.10, D * S * 0.66)], fill=255)
    return np.asarray(im.resize((D, D), Image.LANCZOS), np.float32) / 255


def port_roster(W=956, H=182, seed=391):
    out = np.zeros((H, W, 4), np.float32)
    ph = 140
    sdf = C.sdf_poly(W, ph, C.plate_pts(W, ph, 'oct', 26))
    pl = C.brass(W, ph, 'oct', seed, level='plate', line=True, c=26, sdf=sdf)
    pl = C.contact(pl, 2, 3, 3, 0.5)
    m = anchor_mask(60)
    an = C.relief_from_alpha(m, 'brass_dark', seed + 5, light=0.95)
    for x in (34, W - 34 - 60):
        pl = C.place(pl, an, x, (ph - 60) // 2)
    return C.place(out, pl, 0, 42)


def tip_anchor(D=44, seed=521):
    """R3-47 (recenzja r4 pkt 9): kotwica dymku czesci portu - mosiezny relief (jak kotwice tabliczki floty) z cieniem kontaktowym, 22 j."""
    m = anchor_mask(D - 4)
    an = C.relief_from_alpha(m, 'brass_dark', seed, light=0.95)
    out = C.place(np.zeros((D, D, 4), np.float32), an, 2, 2)
    return C.contact(out, 1, 1, 1, 0.45)


def port_discard(w=580, h=112, seed=401):
    return C.contact(wax_plate(w, h, seed, True, 18), 2, 3, 3, 0.45)


# ------------------------------------------------------------------ 299r4: nowe elementy (krytyka R3-42..R3-48)
def blank(D=8):
    return np.zeros((D, D, 4), np.float32)


def watermark_crest_only(w=520, h=300):
    """R3-45: znak wodny pod krotka lista - herb bez napisu (lista nie jest pusta)."""
    return watermark_crest(w, 400)[:h].copy()


def watermark_line(w=400, h=80, text='Brak'):
    """R3-44: pusta sekcja (Troops/Prisoners bez wierszy): kursywa atramentem #6b5535 miedzy dwiema kreskami z rombem."""
    t = Image.new('L', (w * 2, h * 2), 0)
    dr = ImageDraw.Draw(t)
    f = None
    for n in ('georgiai.ttf', 'timesi.ttf', 'georgia.ttf'):
        pth = os.path.join(os.environ.get('WINDIR', 'C:/Windows'), 'Fonts', n)
        if os.path.exists(pth):
            f = ImageFont.truetype(pth, 60)
            break
    f = f or font(60)
    tw = dr.textlength(text, font=f)
    cx, cy = w, h
    dr.text((cx - tw / 2, cy - 38), text, font=f, fill=255)
    for sgn in (-1, 1):
        xa = cx + sgn * (tw / 2 + 26)
        xb = cx + sgn * (tw / 2 + 170)
        dr.line([(min(xa, xb), cy + 4), (max(xa, xb), cy + 4)], fill=190, width=4)
        xd = xb + sgn * 14
        dr.polygon([(xd - 10, cy + 4), (xd, cy - 6), (xd + 10, cy + 4), (xd, cy + 14)], fill=190)
    m = np.asarray(t.resize((w, h), Image.LANCZOS), np.float32) / 255
    return C.rgba_col(C.hexc(INK_WM), m * 0.85)


def pennant(w=168, h=1000, seed=421):
    """R3-42: waski proporzec za postacia (makieta-ekwipunek): poprzeczka zelaza z mosieznymi guzami, sukno ciemnej czerwieni
    z faldami, obszycie mosiezne, haftowany romb z korona, jaskolczy ogon; 84x500 j. (2 px = 1 j.)."""
    out = np.zeros((h, w, 4), np.float32)
    S = 2
    top, tail = 46, 120
    x0, x1 = 18, w - 18
    im = Image.new('L', (w * S, h * S), 0)
    ImageDraw.Draw(im).polygon([(x0 * S, top * S), (x1 * S, top * S), (x1 * S, (h - 8) * S), ((w / 2) * S, (h - 8 - tail) * S),
                                (x0 * S, (h - 8) * S)], fill=255)
    m = np.asarray(im.resize((w, h), Image.LANCZOS), np.float32) / 255
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    fold = 0.5 + 0.5 * np.sin((xx - x0) / (x1 - x0) * math.pi * 3.0 + 0.6)
    sh = (0.70 + 0.34 * fold) * (1.0 - 0.22 * (yy / h)) * (1.0 - 0.35 * np.exp(-((yy - top) / 26.0) ** 2))
    n = 0.05 * C.fnoise(h, w, 6, seed) + 0.04 * C.fnoise(h, w, 1.2, seed + 1)
    col = C.hexc('#6e1a14')[None, None] * np.ones((h, w, 1), np.float32) * (sh * (1 + n))[..., None]
    cloth = np.dstack([np.clip(col / 255, 0, 1), m * 0.96]).astype(np.float32)
    br = C.brass_surface(h, w, seed + 3) / 255.0
    trim = np.clip(C.erode(m, 11) - C.erode(m, 19), 0, 1)
    cloth = C.over(cloth, np.dstack([np.clip(br * (0.75 + 0.35 * fold[..., None]), 0, 1), trim * 0.9]).astype(np.float32))
    em = Image.new('L', (w * 4, h * 4), 0)
    de = ImageDraw.Draw(em)
    cx, cy, R, k = w * 2, int(h * 0.36) * 4, 46 * 4, 22 * 4
    de.polygon([(cx, cy - R), (cx + R * 0.72, cy), (cx, cy + R), (cx - R * 0.72, cy)], outline=255, width=16)
    de.polygon([(cx - k, cy + k * 0.55), (cx - k, cy - k * 0.25), (cx - k * 0.5, cy + k * 0.15), (cx, cy - k * 0.6),
                (cx + k * 0.5, cy + k * 0.15), (cx + k, cy - k * 0.25), (cx + k, cy + k * 0.55)], fill=255)
    em = np.asarray(em.resize((w, h), Image.LANCZOS), np.float32) / 255
    cloth = C.over(cloth, np.dstack([np.clip(br * 0.95, 0, 1), em * 0.85]).astype(np.float32))
    out = C.over(out, cloth)
    cord = Image.new('L', (w * 4, 60 * 4), 0)
    ImageDraw.Draw(cord).line([(10 * 4, 54 * 4), (w * 2, 12 * 4), ((w - 10) * 4, 54 * 4)], fill=255, width=12)
    cm = np.asarray(cord.resize((w, 60), Image.LANCZOS), np.float32) / 255
    out = C.place(out, C.rgba_col(C.hexc('#7a5a26'), cm), 0, -16)
    out = C.place(out, C.iron_plate(w - 8, 12, 'rect', seed + 5, bw=2), 4, top - 12)
    for x in (10, w - 10):
        out = C.put_rivet(out, x, top - 6, 16, 'brass')
    out = C.put_rivet(out, w / 2, 12, 18, 'brass')
    return C.contact(out, 2, 3, 3, 0.35)


def btn_secondary(w=280, h=60, seed=431, hover=False):
    """R3-44: przycisk wtorny B (chip Custom): ciemna skora w mosieznej obwodce 1,5 j. (napis jasny daje kod).
    Recenzja r4 pkt 4: rozmiar chipa gry 140x30 j. (PartySortController) - obrazek 1:1, faza i obwodka bez rozciagania."""
    sdf = C.sdf_poly(w, h, C.plate_pts(w, h, 'oct', 10))
    d = sdf[0]
    inner = leather(w, h, seed, base='#5c3a24' if hover else '#4a2e1c')
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32)
    inner[..., :3] = np.clip(inner[..., :3] * (1.08 - 0.22 * yy / h)[..., None], 0, 1)
    inner[..., 3] = np.clip(d + 0.5, 0, 1)
    rim, _ = brass_rim(w, h, 3.0, seed + 1, 'oct', 10)
    out = inner_shadow(C.over(inner, rim), d, 3.0, 0.45, 4.0)
    return C.contact(out, 1, 2, 2, 0.4)


def search_b(w=400, h=80, seed=441):
    """R3-45: pole Search B - wglebiony pergamin (ciemniejszy od arkusza) w obwodce zelaza 1 j. z mosiezna nitka, cien wewnetrzny."""
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32)
    col = C.mixc(C.hexc('#b8955c')[None, None] * np.ones((h, w, 1), np.float32), '#8c6c3c', 0.25)
    n = 0.05 * C.fnoise(h, w, 10, seed) + 0.03 * C.fnoise(h, w, 2, seed + 1)
    col = col * (1 + n)[..., None]
    img = np.dstack([np.clip(col / 255, 0, 1), np.ones((h, w), np.float32)]).astype(np.float32)
    d = C.sdf_poly(w, h, C.plate_pts(w, h, 'rect'))[0]
    k = np.exp(-np.clip(d - 3, 0, None) / 7.0) * np.where(yy > h / 2, 0.6, 1.0)
    img[..., :3] *= (1 - 0.45 * k)[..., None]
    fr = C.iron_plate(w, h, 'rect', seed + 2, bw=1)
    fr[..., 3] *= np.clip(2.5 - d + 0.5, 0, 1)
    img = C.over(img, fr)
    rim, _ = brass_rim(w, h, 4.0, seed + 3)
    rim[..., 3] *= np.clip(d - 2.5 + 0.5, 0, 1)
    return C.over(img, rim)


def thumb_rim(D=64, seed=451):
    """R3-44/R3-46: ramka miniatury NAD obrazkiem - zelazo 1 j. + mosiadz 1,5 j., srodek przezroczysty (9 wycinkow 12 px)."""
    d = C.sdf_poly(D, D, C.plate_pts(D, D, 'rect'))[0]
    fr = C.iron_plate(D, D, 'rect', seed, bw=1)
    fr[..., 3] *= np.clip(2.0 - d + 0.5, 0, 1)
    rim, _ = brass_rim(D, D, 5.0, seed + 1)
    rim[..., 3] *= np.clip(d - 2.0 + 0.5, 0, 1)
    out = C.over(fr, rim)
    sh = np.exp(-np.clip(d - 5, 0, None) / 3.0) * (d >= 5) * 0.45
    return C.over(out, C.rgba_col(C.hexc('#120a04'), sh))


def sb_track(w=16, h=128, seed=461):
    """R3-48: lozysko suwaka B - wglebiony rowek zelaza (rozciagany w pionie)."""
    fr = C.iron_plate(w, h, 'rect', seed, bw=2, vertical=True)
    xx = np.mgrid[0:h, 0:w][1].astype(np.float32)
    fr[..., :3] *= (0.55 + 0.25 * np.abs((xx - w / 2) / (w / 2)))[..., None]
    # recenzja r4 pkt 4: lozysko rozciagane w pionie do wysokosci listy (64 -> 600+ j.) - profil tylko w poziomie (wiersz ze srodka powielony),
    # bez fazy gora/dol, ktora by sie rozmazala
    return np.repeat(fr[h // 2:h // 2 + 1], h, axis=0).copy()


def sb_handle(w=16, h=64, seed=471):
    """R3-48: galka suwaka B - mosiezna listwa z faza."""
    return C.brass(w, h, 'rect', seed, level='hi', line=False)


def pm_button(D=70, plus=True, seed=481):
    """R3-45: przyciski +/- ilosci - mosiezny medalion z grawerem znaku (35 j.)."""
    sdf = C.sdf_circle(D, D, D / 2, D / 2, D / 2 - 2)
    b = C.brass(D, D, 'rect', seed, level='hi', line=False, sdf=sdf)
    S = 4
    im = Image.new('L', (D * S, D * S), 0)
    dr = ImageDraw.Draw(im)
    c, L, T = D * S / 2, D * S * 0.22, D * S * 0.055
    dr.rectangle([c - L, c - T, c + L, c + T], fill=255)
    if plus:
        dr.rectangle([c - T, c - L, c + T, c + L], fill=255)
    g = np.asarray(im.resize((D, D), Image.LANCZOS), np.float32) / 255
    b = C.over(b, C.rgba_col(C.hexc('#f4e0a8'), np.clip(C.shift(g, 0, 1) - g, 0, 1) * 0.5))
    b = C.over(b, C.rgba_col(C.hexc('#24140a'), g * 0.9))
    return C.contact(b, 1, 2, 2, 0.45)


def slider_track(w=256, h=42, seed=491):
    """R3-45: tor suwaka ilosci - rowek zelaza z mosiezna nitka (rozciagany w poziomie)."""
    fr = C.iron_plate(w, h, 'rect', seed, bw=3)
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32)
    fr[..., :3] *= (0.62 + 0.30 * (yy / h))[..., None]
    rim, _ = brass_rim(w, h, 1.6, seed + 1)
    out = C.over(fr, rim)
    # recenzja r4 pkt 4: tor rozciagany w poziomie do szerokosci rozwiniecia wiersza (128 -> ok. 500 j.) - profil tylko w pionie
    # (kolumna ze srodka powielona): mosiezne nitki gora/dol rowne, bez rozmazanych koncow
    return np.repeat(out[:, w // 2:w // 2 + 1], w, axis=1).copy()


def slider_fill(w=64, h=42, seed=501):
    """R3-45: wypelnienie suwaka - ochra matowa."""
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32)
    col = C.hexc('#a8742a')[None, None] * np.ones((h, w, 1), np.float32) * (1.10 - 0.30 * yy / h)[..., None]
    return np.dstack([np.clip(col / 255, 0, 1), np.full((h, w), 0.92, np.float32)]).astype(np.float32)


def img_well(D=96, seed=511):
    """R3-47: wglebiona skora pod obrazkiem czesci w dymku portu (9 wycinkow 24 px)."""
    inner = leather(D, D, seed, base='#3a2416')
    d = C.sdf_poly(D, D, C.plate_pts(D, D, 'rect'))[0]
    out = inner_shadow(inner, d, 0.0, 0.65, 8.0)
    rim, _ = brass_rim(D, D, 2.0, seed + 1)
    return C.over(out, rim)


# ------------------------------------------------------------------ 299r5 (krytyka R4-39..R4-45): rama B 2 j. zelaza + 1 j. mosiadzu wszedzie
def rim_b(w, h, seed=601, iron=4, brass_w=2, shadow=6):
    """Rama B w malej skali (2 px PNG = 1 j.): zelazo iron px z faza + mosiezna listwa brass_w px, cien wewnetrzny shadow px,
    srodek przezroczysty (9 wycinkow >= iron + brass_w + shadow). Ta sama rama co arkusze (C.rama_b), tylko ciensza, bez narozy."""
    return C.rama_b(w, h, fw=iron + brass_w, brass_w=brass_w, corners=False, seed=seed, inner_shadow=shadow)


def slot_bg(w=128, h=128, seed=611):
    """R4-40: dno slotu - skora z wglebieniem (pod sylwetka gry alfa 0,35), nieprzezroczysta."""
    inner = leather(w, h, seed, base='#4e3422')
    d = C.sdf_poly(w, h, C.plate_pts(w, h, 'rect'))[0]
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32)
    inner[..., :3] = np.clip(inner[..., :3] * (1.06 - 0.16 * yy / h)[..., None], 0, 1)
    return inner_shadow(inner, d, 0.0, 0.55, 9.0)


def wax_plate_b(w=200, h=72, seed=621):
    """R4-41: plakietka ostrzezenia - matowy wosk w ramie B (zelazo 2 j. + mosiadz 1 j.), prostokat (rama B jak sloty)."""
    wx = wax_plate(w, h, seed, rim_brass=False, c=1)
    return C.over(wx, rim_b(w, h, seed + 1))


def btn_secondary_b(w=280, h=60, seed=631, hover=False):
    """R4-43: przycisk wtorny B (Custom): ciemna skora w ramie B (zelazo 2 j. + mosiadz 1 j.) - obwodka widoczna w 1080p."""
    inner = leather(w, h, seed, base='#5c3a24' if hover else '#4a2e1c')
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32)
    inner[..., :3] = np.clip(inner[..., :3] * (1.10 - 0.24 * yy / h)[..., None], 0, 1)
    return C.over(inner, rim_b(w, h, seed + 1))


def search_b2(w=400, h=80, seed=641):
    """R4-41: pole Search B - wglebiony ciemniejszy pergamin (#a8844e) z cieniem wewnetrznym u gory, rama B."""
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32)
    col = C.hexc('#a8844e')[None, None] * np.ones((h, w, 1), np.float32)
    # recenzja r5 (pole 5/10 'brudny, plamisty szum'): bez duzych plam (fnoise 10) - tylko drobne wlokno papieru 1,2% i gladki cien
    n = 0.012 * C.fnoise(h, w, 2, seed + 1)
    col = col * (1 + n)[..., None] * (0.90 + 0.10 * yy / h)[..., None]
    img = np.dstack([np.clip(col / 255, 0, 1), np.ones((h, w), np.float32)]).astype(np.float32)
    d = C.sdf_poly(w, h, C.plate_pts(w, h, 'rect'))[0]
    # cien wewnetrzny plynnie slabszy ku dolowi (r5: skok w polowie wysokosci dawal pas)
    k = np.exp(-np.clip(d - 6, 0, None) / 8.0) * (1.0 - 0.55 * np.clip(yy / h, 0, 1))
    img[..., :3] *= (1 - 0.50 * k)[..., None]
    return C.over(img, rim_b(w, h, seed + 2))


def fade_b(w=64, h=48, seed=651):
    """R4-42: zanik 24 j. okna listy - pergamin wierszy (sheet_fill4k, sr. #c8a86f) z alfa 0 u gory -> 1 u dolu (kod obraca dla gory)."""
    src = os.path.join(C.IMAGES, 'Ekrany624', C.STYLE_DIR, 'sheet_fill4k.png')
    try:
        tex = np.asarray(Image.open(src).convert('RGBA'), np.float32)[400:400 + h, 900:900 + w] / 255.0
        col = tex[..., :3].mean(axis=1, keepdims=True) * np.ones((1, w, 1), np.float32)   # bez pionowych smug przy rozciaganiu
    except Exception:
        col = np.ones((h, w, 3), np.float32) * (C.hexc('#c8a86f') / 255.0)[None, None]
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32)
    t = yy / (h - 1)
    a = t * t * (3 - 2 * t)
    return np.dstack([col, a]).astype(np.float32)


def watermark_crest_plain(w=520, h=400):
    """R4-43: znak wodny pustej listy - herb bez napisu (napis z lokalizacji gry daje kod pod herbem)."""
    # recenzja r5 pkt 1: obrazek PRZYCIETY do 520x292 px (kod: 260x146 j.) - samo zerowanie alfy zostawialo 400 px i herb byl scisniety do 73%
    img = watermark_crest(w, h).copy()
    return img[:292].copy()   # watermark_crest dopisuje 'Brak' od y 300; herb i miecze koncza sie przed y 262


def watermark_line_plain(w=520, h=80, gap=264):
    """R4-43: pusta sekcja - kreski z rombami bez napisu, srodek wolny pod napis z lokalizacji gry. Recenzja r5 pkt 8: przerwa 132 j.
    (r5: ok. 75 j. - dluzsze tlumaczenia 'Empty' wchodzily na kreski); obrazek 260x40 j."""
    t = Image.new('L', (w * 2, h * 2), 0)
    dr = ImageDraw.Draw(t)
    cx, cy = w, h
    for sgn in (-1, 1):
        xa = cx + sgn * gap
        xb = cx + sgn * (w - 36)
        dr.line([(min(xa, xb), cy + 4), (max(xa, xb), cy + 4)], fill=190, width=4)
        xd = xb + sgn * 14
        dr.polygon([(xd - 10, cy + 4), (xd, cy - 6), (xd + 10, cy + 4), (xd, cy + 14)], fill=190)
    m = np.asarray(t.resize((w, h), Image.LANCZOS), np.float32) / 255
    return C.rgba_col(C.hexc(INK_WM), m * 0.85)


def watermark_brazier_plain(w=560, h=520):
    """R4-43: pusty Discard - koksownik bez podpisu (podpis daje kod tym samym krojem co 'Empty')."""
    img = watermark_brazier(w, h, caption=' ').copy()
    return img[:440].copy()


def _icon_hat(dr, u):
    # recenzja r5 pkt 5 (bylo: 'czapka czarownicy'): kapelusz mysliwego z makiety - niska zaokraglona glowka, szerokie rondo
    # podwiniete (w gore po lewej, w dol po prawej) i pioro (lisc z choragiewka) wyrastajace z tylu glowki, wygiete w gore i w prawo
    brim = [(u * 0.04, u * 0.60), (u * 0.20, u * 0.66), (u * 0.50, u * 0.72), (u * 0.80, u * 0.70), (u * 0.96, u * 0.62),
            (u * 0.90, u * 0.74), (u * 0.62, u * 0.82), (u * 0.30, u * 0.80), (u * 0.10, u * 0.72)]
    dr.polygon(brim, fill=255)
    crown = [(u * 0.24, u * 0.70), (u * 0.28, u * 0.48), (u * 0.38, u * 0.38), (u * 0.56, u * 0.36), (u * 0.70, u * 0.42),
             (u * 0.76, u * 0.54), (u * 0.76, u * 0.70)]
    dr.polygon(crown, fill=255)
    dr.line([(u * 0.26, u * 0.62), (u * 0.76, u * 0.63)], fill=0, width=int(u * 0.035))   # tasma
    # pioro: os krzywej od tasmy (0.66, 0.60) w gore-prawo do (0.96, 0.10); choragiewka po obu stronach, najszersza w 1/2
    axis = []
    for i in range(25):
        t = i / 24.0
        axis.append((u * (0.64 + 0.30 * t + 0.04 * math.sin(t * 3.1)), u * (0.60 - 0.50 * t)))
    left, right = [], []
    for i, (x, y) in enumerate(axis):
        t = i / 24.0
        wv = u * 0.085 * math.sin(math.pi * min(1.0, t * 1.05)) ** 0.8
        if i < len(axis) - 1:
            dx, dy = axis[i + 1][0] - x, axis[i + 1][1] - y
        else:
            dx, dy = x - axis[i - 1][0], y - axis[i - 1][1]
        n = math.hypot(dx, dy) or 1.0
        nx, ny = -dy / n, dx / n
        left.append((x + nx * wv, y + ny * wv))
        right.append((x - nx * wv * 0.8, y - ny * wv * 0.8))
    dr.polygon(left + right[::-1], fill=255)
    dr.line(axis[1:-2], fill=0, width=max(1, int(u * 0.016)))   # stosina
    for i in range(5, 21, 4):   # naciecia choragiewki
        x, y = axis[i]
        dr.line([(x, y), left[i + 2]], fill=0, width=max(1, int(u * 0.012)))


def _icon_helm(dr, u):
    # helm garnczkowy (stroj bojowy)
    dr.rounded_rectangle([u * 0.24, u * 0.12, u * 0.76, u * 0.88], radius=u * 0.16, fill=255)
    dr.rectangle([u * 0.29, u * 0.40, u * 0.71, u * 0.48], fill=0)        # wizjer
    dr.rectangle([u * 0.46, u * 0.48, u * 0.54, u * 0.80], fill=0)        # nosal
    for x in (0.35, 0.41, 0.59, 0.65):
        dr.ellipse([u * (x - 0.025), u * 0.60, u * (x + 0.025), u * 0.65], fill=0)


def _icon_hood(dr, u):
    # recenzja r5 pkt 5 (bylo: 'dzwon'): glowa w kapturze z makiety - owal kaptura ze szpicem z tylu u gory, pelerynka na ramionach
    # (szersza u dolu, zaokraglone barki), ciemny owal twarzy nisko w prawo, jasny brzeg kaptura wokol twarzy (rowek)
    dr.ellipse([u * 0.24, u * 0.12, u * 0.76, u * 0.72], fill=255)                                   # kaptur
    dr.polygon([(u * 0.30, u * 0.30), (u * 0.38, u * 0.04), (u * 0.56, u * 0.16)], fill=255)          # szpic z tylu
    dr.pieslice([u * 0.10, u * 0.56, u * 0.90, u * 1.30], 180, 360, fill=255)                         # ramiona
    dr.rectangle([u * 0.10, u * 0.92, u * 0.90, u * 0.96], fill=255)
    dr.ellipse([u * 0.40, u * 0.30, u * 0.68, u * 0.70], fill=0)                                     # otwor twarzy
    dr.arc([u * 0.33, u * 0.23, u * 0.75, u * 0.77], 120, 420, fill=0, width=max(1, int(u * 0.018)))  # rowek brzegu kaptura
    dr.line([(u * 0.50, u * 0.74), (u * 0.50, u * 0.94)], fill=0, width=max(1, int(u * 0.02)))        # rozciecie peleryny


def tab_b(kind, state, w=224, h=120, seed=661):
    """R4-40: zakladka stroju (cywilny/bojowy/skryty) wg makieta-ekwipunek: skora w ramie B, ikona mosiezna; wybrana - jasniejsza skora
    i mosiezna listwa u dolu, najechana - jasniejsza skora i ikona. 112x60 j."""
    base = {'normal': '#3a2416', 'hover': '#4e3020', 'sel': '#6a4428'}[state]
    inner = leather(w, h, seed, base=base)
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32)
    inner[..., :3] = np.clip(inner[..., :3] * (1.12 - 0.26 * yy / h)[..., None], 0, 1)
    img = C.over(inner, rim_b(w, h, seed + 1))
    if state == 'sel':
        img = C.place(img, C.brass(w - 28, 6, 'rect', seed + 2, level='hi', line=False), 14, h - 15)
    D = 84
    u = D * 4
    im = Image.new('L', (u, u), 0)
    {'civ': _icon_hat, 'battle': _icon_helm, 'stealth': _icon_hood}[kind](ImageDraw.Draw(im), u)
    m = np.asarray(im.resize((D, D), Image.LANCZOS), np.float32) / 255
    ic = C.relief_from_alpha(m, 'brass_dark' if state == 'normal' else 'brass', seed + 3, light=1.15 if state == 'hover' else 1.0)
    return C.place(img, ic, (w - D) // 2, (h - D) // 2 - 3)


def arrow_b(D=64, double=False, seed=671):
    """R4-43: strzalka transferu grawerowana (24 j. w polu 32 j.): ciemny obrys 1,5 j. - nie plaska plama na pergaminie."""
    out = arrow(D, double, seed)
    a = out[..., 3]
    ol = np.clip(C.dilate(a, 3) - a, 0, 1)
    return C.over(C.rgba_col(C.hexc('#1a0e05'), ol * 0.85), out)


def discard_zone(D=192, seed=691):
    """R4-40 (slot Discard wg makieta-ekwipunek): pole upuszczania - lekko przyciemniony pergamin z podwojna linia atramentem #6b5535
    (1 j. + 0,5 j. 3 j. glebiej), 6 j. od brzegu; 9 wycinkow 48 px, w rogach male romby."""
    S = 4
    m = Image.new('L', (D * S, D * S), 0)
    dr = ImageDraw.Draw(m)
    o, L = 12 * S, D * S - 12 * S
    # linia ciagla (kreski rozciagniete 9 wycinkami do 1:10 bylyby nierowne) + druga cienka 3 j. do srodka - wglebione pole jak w makiecie
    w1 = S
    dr.rectangle([o - w1, o - w1, L + w1, L + w1], outline=255, width=2 * w1)
    o2, L2 = o + 6 * S, L - 6 * S
    dr.rectangle([o2, o2, L2, L2], outline=150, width=max(1, S // 2 + 1))
    for (cx, cy) in ((o, o), (L, o), (o, L), (L, L)):
        r = 5 * S
        dr.polygon([(cx - r, cy), (cx, cy - r), (cx + r, cy), (cx, cy + r)], fill=255)
    a = np.asarray(m.resize((D, D), Image.LANCZOS), np.float32) / 255
    img = C.rgba_col(C.hexc('#3a2a16'), np.full((D, D), 0.07, np.float32))
    return C.over(img, C.rgba_col(C.hexc(INK_WM), a * 0.55))


# ------------------------------------------------------------------ pakowanie
def pack(items, width=2048, gap=4):
    x = y = rowh = 0
    pos = {}
    for k, img in sorted(items.items(), key=lambda kv: -kv[1].shape[0]):
        h, w = img.shape[:2]
        if x + w > width:
            x = 0
            y += rowh + gap
            rowh = 0
        pos[k] = (x, y)
        x += w + gap
        rowh = max(rowh, h)
    H = y + rowh
    H = 1 << (H - 1).bit_length()
    return pos, H


def build():
    I, NS, DESC = {}, {}, {}
    I['hdr'] = header(); DESC['hdr'] = 'naglowek sekcji/kolumn: skora z mosiezna listwa (627x66 j., rozciagany w poziomie)'
    I['hdr_hover'] = header(hover=True); DESC['hdr_hover'] = 'naglowek najechany'
    I['arrow'] = arrow(); DESC['arrow'] = 'strzalka transferu kuta, grot w lewo (pedzel gry obraca)'
    I['arrow2'] = arrow(double=True); DESC['arrow2'] = 'podwojna strzalka "wszystko", grot w lewo'
    I['hp_frame'] = hp_frame(); DESC['hp_frame'] = 'rama zelaza paska zdrowia 128x23 j. (wnetrze przezroczyste)'
    I['lock_off'] = lock(False); I['lock_on'] = lock(True)
    I['thumb'] = thumb(); DESC['thumb'] = 'miniatura w ramce: ciemna skora + mosiadz 1,5 j.'
    I['wm_brak'] = watermark_crest(); DESC['wm_brak'] = "znak wodny pustej listy: herb + 'Brak' #6b5535"
    I['wm_discard'] = watermark_brazier(); DESC['wm_discard'] = 'pusty Discard: koksownik + podpis'
    I['wax'] = wax_plate(200, 72, 411); NS['wax'] = {'left': 22, 'right': 22, 'top': 20, 'bottom': 20}
    DESC['wax'] = 'plakietka ostrzezenia: wosk matowy #8a2a1e w mosieznej obwodce (9 wycinkow)'
    I['slot'] = slot(); NS['slot'] = {'left': 14, 'right': 14, 'top': 14, 'bottom': 14}
    DESC['slot'] = 'slot ekwipunku: skora + 1 j. mosiadzu (9 wycinkow, nad przyciemnionym obrazkiem gry)'
    I['badge'] = badge(); NS['badge'] = {'left': 16, 'right': 16, 'top': 14, 'bottom': 14}
    DESC['badge'] = 'plakietka tieru/pancerza: mosiadz z ciemnym grawerem (9 wycinkow)'
    I['sack'] = sack_plaque(); DESC['sack'] = 'plakietka wagi postaci z sakwa'
    I['boss'] = boss(); DESC['boss'] = 'okragla tarczka pod ikona umiejetnosci (ekwipunek)'
    I['port_roster'] = port_roster(); DESC['port_roster'] = 'tabliczka floty 478x91 j. (gorne 21 j. przezroczyste), kotwice zamiast pieczeci'
    I['port_discard'] = port_discard(); DESC['port_discard'] = 'Discard statku: przycisk niszczacy - matowy wosk 290x56 j.'
    # 299r4 (R3-42..R3-48)
    I['blank'] = blank(); DESC['blank'] = 'pusty obrazek - wolna klodka wiersza bez szarego kolka (R3-44)'
    I['pennant'] = pennant(); DESC['pennant'] = 'R3-42: proporzec za postacia ekwipunku 84x500 j.'
    I['wm_crest'] = watermark_crest_only(); DESC['wm_crest'] = 'R3-45: znak wodny pod krotka lista (herb bez napisu)'
    I['wm_line'] = watermark_line(); DESC['wm_line'] = 'R3-44: pusta sekcja - Brak miedzy kreskami 200x40 j.'
    I['btn_sec'] = btn_secondary(); DESC['btn_sec'] = 'R3-44: przycisk wtorny B (Custom) - skora w mosieznej obwodce'
    I['btn_sec_hover'] = btn_secondary(hover=True); DESC['btn_sec_hover'] = 'przycisk wtorny B najechany'
    I['search_b'] = search_b(); NS['search_b'] = {'left': 16, 'right': 16, 'top': 16, 'bottom': 16}
    DESC['search_b'] = 'R3-45: pole Search B (wglebiony pergamin, zelazo + mosiadz, 9 wycinkow)'
    I['thumb_rim'] = thumb_rim(); NS['thumb_rim'] = {'left': 12, 'right': 12, 'top': 12, 'bottom': 12}
    DESC['thumb_rim'] = 'R3-44/46: ramka miniatury nad obrazkiem (srodek przezroczysty, 9 wycinkow)'
    I['sb_track'] = sb_track(); DESC['sb_track'] = 'R3-48: lozysko suwaka B'
    I['sb_handle'] = sb_handle(); DESC['sb_handle'] = 'R3-48: galka suwaka B'
    I['pm_plus'] = pm_button(plus=True); DESC['pm_plus'] = 'R3-45: przycisk + (mosiezny medalion)'
    I['pm_minus'] = pm_button(plus=False); DESC['pm_minus'] = 'R3-45: przycisk - (mosiezny medalion)'
    I['slider_track'] = slider_track(); DESC['slider_track'] = 'R3-45: tor suwaka ilosci (zelazo + mosiadz)'
    I['slider_fill'] = slider_fill(); DESC['slider_fill'] = 'R3-45: wypelnienie suwaka (ochra)'
    I['tip_anchor'] = tip_anchor(); DESC['tip_anchor'] = 'R3-47: kotwica w gornych rogach dymku czesci portu (22 j.)'
    I['img_well'] = img_well(); NS['img_well'] = {'left': 24, 'right': 24, 'top': 24, 'bottom': 24}
    DESC['img_well'] = 'R3-47: wglebiona skora pod obrazkiem czesci (9 wycinkow)'
    # 299r5 (R4-39..R4-45): rama B 2 j. zelaza + 1 j. mosiadzu, puste listy bez napisu (tekst z lokalizacji gry), zakladki strojow, zanik
    I['slot_bg'] = slot_bg(); NS['slot_bg'] = {'left': 20, 'right': 20, 'top': 20, 'bottom': 20}
    DESC['slot_bg'] = 'R4-40: dno slotu - skora wglebiona (pod sylwetka gry alfa 0,35)'
    I['slot_rim'] = rim_b(128, 128, 681); NS['slot_rim'] = {'left': 14, 'right': 14, 'top': 14, 'bottom': 14}
    DESC['slot_rim'] = 'R4-40: rama slotu B (zelazo 2 j. + mosiadz 1 j., srodek przezroczysty)'
    # recenzja r5 pkt 6: osobny klucz - thumb_rim (r4) zostaje bez zmian dla portu (ScreenSkin624.Port.cs, inny zespol)
    I['thumb_rim_b'] = rim_b(64, 64, 451); NS['thumb_rim_b'] = {'left': 14, 'right': 14, 'top': 14, 'bottom': 14}
    DESC['thumb_rim_b'] = 'R4-43: ramka miniatury B nad obrazkiem (zelazo 2 j. + mosiadz 1 j., 9 wycinkow) - druzyna i ekwipunek'
    I['wax'] = wax_plate_b(); NS['wax'] = {'left': 22, 'right': 22, 'top': 20, 'bottom': 20}
    DESC['wax'] = 'R4-41: plakietka ostrzezenia - wosk matowy w ramie B (9 wycinkow)'
    I['btn_sec'] = btn_secondary_b(); NS['btn_sec'] = {'left': 16, 'right': 16, 'top': 16, 'bottom': 16}
    DESC['btn_sec'] = 'R4-43: przycisk wtorny B (Custom) - skora w ramie B (9 wycinkow)'
    I['btn_sec_hover'] = btn_secondary_b(hover=True); NS['btn_sec_hover'] = {'left': 16, 'right': 16, 'top': 16, 'bottom': 16}
    DESC['btn_sec_hover'] = 'przycisk wtorny B najechany'
    I['search_b'] = search_b2(); DESC['search_b'] = 'R4-41: pole Search B (wglebiony pergamin w ramie B, 9 wycinkow)'
    I['arrow'] = arrow_b(); DESC['arrow'] = 'R4-43: strzalka transferu grawerowana, grot w lewo (pedzel gry obraca)'
    I['arrow2'] = arrow_b(double=True); DESC['arrow2'] = 'R4-43: podwojna strzalka "wszystko" grawerowana'
    I['wm_brak'] = watermark_crest_plain(); DESC['wm_brak'] = 'R4-43: znak wodny pustej listy - herb (napis z lokalizacji gry w kodzie)'
    I['wm_line'] = watermark_line_plain(); DESC['wm_line'] = 'R4-43: pusta sekcja - kreski z rombami, przerwa 132 j. pod napis z lokalizacji gry (260x40 j.)'
    I['wm_discard'] = watermark_brazier_plain(); DESC['wm_discard'] = 'R4-43: pusty Discard - koksownik bez podpisu (280x220 j.)'
    I['fade'] = fade_b(); DESC['fade'] = 'R4-42: zanik 24 j. listy (pergamin wierszy, alfa 0 -> 1 w dol)'
    I['fade_top'] = fade_b()[::-1].copy(); DESC['fade_top'] = 'R4-42 (recenzja r5 pkt 3): zanik 24 j. u gory listy (alfa 1 -> 0 w dol)'
    I['discard_zone'] = discard_zone(); NS['discard_zone'] = {'left': 48, 'right': 48, 'top': 48, 'bottom': 48}
    DESC['discard_zone'] = 'R4-40: slot Discard - pole upuszczania z podwojna linia (9 wycinkow)'
    for kind in ('civ', 'battle', 'stealth'):
        for st in ('normal', 'hover', 'sel'):
            k = 'tab_%s_%s' % (kind, st)
            I[k] = tab_b(kind, st, seed=661 + len(kind))
            DESC[k] = 'R4-40: zakladka stroju %s (%s) 112x60 j.' % (kind, st)

    pos, H = pack(I)
    atlas = np.zeros((H, 2048, 4), np.float32)
    man = {'version': '299r5-party-B', 'atlas': {'file': 'atlas.png', 'w': 2048, 'h': H}, 'images': {}}
    for k, img in I.items():
        x, y = pos[k]
        atlas[y:y + img.shape[0], x:x + img.shape[1]] = img
        e = {'atlas': {'x': x, 'y': y, 'w': img.shape[1], 'h': img.shape[0]}, 'game_w': img.shape[1] / 2.0, 'game_h': img.shape[0] / 2.0,
             'desc': DESC.get(k, k)}
        if k in NS:
            e['nine_slice'] = NS[k]
        man['images'][k] = e
    os.makedirs(OUT, exist_ok=True)
    C.save_png(atlas, os.path.join(OUT, 'atlas.png'))
    with open(os.path.join(OUT, 'manifest.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(man, f, indent=1, sort_keys=True)
    # kontrola: atlas nie wyzerowany (dysk C)
    chk = np.asarray(Image.open(os.path.join(OUT, 'atlas.png')).convert('RGBA'))
    if chk[..., 3].max() == 0:
        raise RuntimeError('atlas party wyzerowany')
    return I, pos, H


if __name__ == '__main__':
    I, pos, H = build()
    print('Ekrany624/%s/party OK: %d obrazkow, atlas 2048x%d' % (C.STYLE_DIR, len(I), H), flush=True)
