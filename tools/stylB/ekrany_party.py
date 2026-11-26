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
def arrow(D=64, double=False, seed=311):
    S = 4
    im = Image.new('L', (D * S, D * S), 0)
    dr = ImageDraw.Draw(im)
    def head(x0):
        pts = [(x0, D * S * 0.5), (x0 + D * S * 0.36, D * S * 0.16), (x0 + D * S * 0.36, D * S * 0.34),
               (x0 + D * S * 0.30, D * S * 0.5), (x0 + D * S * 0.36, D * S * 0.66), (x0 + D * S * 0.36, D * S * 0.84)]
        dr.polygon(pts, fill=255)
    if double:
        head(D * S * 0.10)
        head(D * S * 0.46)
    else:
        head(D * S * 0.16)
        dr.rectangle([D * S * 0.44, D * S * 0.40, D * S * 0.86, D * S * 0.60], fill=255)
        dr.polygon([(D * S * 0.86, D * S * 0.34), (D * S * 0.92, D * S * 0.5), (D * S * 0.86, D * S * 0.66)], fill=255)
    m = np.asarray(im.resize((D, D), Image.LANCZOS), np.float32) / 255
    return C.relief_from_alpha(m, 'brass', seed, light=1.08)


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
        shield(16 * S, int(4 * S), 70)              # pole tarczy lekko zacienione (rycina, nie sam kontur)
        # krokiew i trzy kule (herb ogolny, bez rodu)
        dr.line([cx - 72 * S, 192 * S, cx, 118 * S, cx + 72 * S, 192 * S], fill=255, width=int(22 * S), joint='curve')
        for (x, y) in ((cx - 45 * S, 80 * S), (cx + 45 * S, 80 * S), (cx, 228 * S)):
            dr.ellipse([x - 15 * S, y - 15 * S, x + 15 * S, y + 15 * S], fill=255)
    m = _engrave(draw, w, h)
    img = C.rgba_col(C.hexc(INK_WM), m * 0.42)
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


def port_discard(w=580, h=112, seed=401):
    return C.contact(wax_plate(w, h, seed, True, 18), 2, 3, 3, 0.45)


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

    pos, H = pack(I)
    atlas = np.zeros((H, 2048, 4), np.float32)
    man = {'version': '299r3-party-B', 'atlas': {'file': 'atlas.png', 'w': 2048, 'h': H}, 'images': {}}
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
