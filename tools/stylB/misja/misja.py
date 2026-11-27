# -*- coding: utf-8 -*-
# 299r3-misja: grafika HUD i ekranow bitwy w stylu B (Skin299Mission*.cs) - usterki kryt-r2 R2-17..R2-20.
# Wynik: Armoury/Images/Misja299/6_leather_iron/*.png + manifest.json ("images": file, game_w/game_h w jednostkach 1080p; "nine": [l, r, t, b]
# w PIKSELACH TEKSTURY dla malych obrazkow 9-slice silnika - paski RBM nad glowami: rama 1 texel = 1 j. gry).
# Kazdy obrazek (poza paskami RBM) ma rozmiar docelowy widzetu w 4K (2 px = 1 j. gry) - rysowany bez 9-slice, rozciagniety na widzet 1:1.
# Materialy z stylB_core (skora, zelazo z mosiezna listwa, mosiadz, pergamin - te same co reszta stylu B). Ziarna stale - ten sam wynik.
# Uruchomienie z korzenia repo: python -I tools/stylB/misja/misja.py
import os, sys, json
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import stylB_core as C  # noqa: E402

OUT = os.path.join(C.IMAGES, 'Misja299', C.STYLE_DIR)
S = 2   # px na jednostke gry

MOSS, OCHRE, WAX, BLOOD = '#3f6b2a', '#a8833e', '#8a1a14', '#8e2a1a'


def leather(w, h, seed, base=C.LEATHER, k=1.0):
    col = C.leather_flat(h, w, seed, base=base)
    col = col * (1 - C.vignette(w, h, 0.28 * k))[..., None]
    return C.rgba(col)


def framed(img, fw, seed, brass_w=None):
    h, w = img.shape[:2]
    fr = C.frame_iron(w, h, fw=fw, seed=seed, brass_w=brass_w)
    out = C.over(img, fr)
    # cien ramy na skorze (wpuszczenie 3 j.)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.minimum(np.minimum(yy, h - 1 - yy), np.minimum(xx, w - 1 - xx)) - fw
    sh = np.where(d >= 0, 0.42 * np.exp(-d / (3.0 * S)), 0)
    out[..., :3] *= (1 - sh)[..., None]
    out[..., 3] = 1.0
    return out


def rivets4(img, inset, D, pal='brass'):
    """Nity w czterech rogach (inset px od krawedzi do srodka nitu)."""
    h, w = img.shape[:2]
    for x, y in ((inset, inset), (w - inset, inset), (inset, h - inset), (w - inset, h - inset)):
        img = C.put_rivet(img, x, y, D, pal)
    return img


def hud_plate(w=600, h=116):
    """Plyta grupy Posture/Stamina 300x58 j.: gladka ciemna skora (krata tloczenia za duza na plytke), rama zelazo 3 j. z mosiezna listwa 1 j.,
    nity w rogach (r3b)."""
    return rivets4(framed(leather(w, h, 301, '#3a2216'), 6, 302, 2), 10, 9)


def bar_frame(w, h, fw, bw, seed):
    """Koryto paska: ciemne wnetrze z cieniem u gory, rama zelaza z mosiezna listwa (fw px, listwa bw px)."""
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32)
    col = C.hexc('#17110c')[None, None] * (0.85 + 0.25 * yy / max(1, h - 1))[..., None]
    col = col * (1 + 0.04 * C.fnoise(h, w, 3 * S, seed))[..., None]
    img = C.rgba(col)
    return framed(img, fw, seed + 1, bw)


def fill(colhex, w=128, h=32, seed=5):
    """Wypelnienie matowe: kolor z lekkim spadkiem ku dolowi, jasniejsza linia 1 px u gory, ziarno; rozciagane w poziomie."""
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32) / (h - 1)
    base = C.hexc(colhex)[None, None]
    prof = 1.10 - 0.28 * yy + 0.10 * np.exp(-((yy - 0.18) / 0.10) ** 2)
    col = base * prof[..., None]
    col = col * (1 + 0.035 * C.fnoise(h, w, 2.0, seed, 6.0))[..., None]
    col[0:1] = col[0:1] * 1.18
    col[-1:] = col[-1:] * 0.6
    return C.rgba(np.clip(col, 0, 255))


def armor_strip(w=76, h=400):
    img = framed(leather(w, h, 311, '#33200f'), 6, 312, 2)
    for y in (12, h - 12):
        img = C.put_rivet(img, w / 2, y, 9, 'brass')
    return img


def feed_piece(part, side=None, w=None, h=58):
    """Wiersz listy zabitych (wys. 29 j.): ciemna skora, zelazna krawedz 1,5 j. u gory i dolu z mosiezna nitka; lewy koniec z listwa strony
    (mech - nasi, wosk - wrog), prawy z zelazna krawedzia. Srodek 256 j. rozciagany tylko w poziomie."""
    w = w or (20 if part != 'm' else 512)
    col = C.leather_flat(h, w, 321 + (part == 'm'), base='#2a1a11')
    img = C.rgba(col)
    img[0:3, :, :3] = C.hexc('#1d1a17') / 255
    img[-3:, :, :3] = C.hexc('#1d1a17') / 255
    img[3:4, :, :3] = C.hexc('#8a6a32') / 255
    img[-4:-3, :, :3] = C.hexc('#5a4420') / 255
    if part == 'l':
        img[:, 0:3, :3] = C.hexc('#1d1a17') / 255
        img[4:-4, 3:9, :3] = C.hexc(MOSS if side == 'ally' else WAX) / 255 * 1.1
        img[4:-4, 9:10, :3] = C.hexc('#120c06') / 255
    if part == 'r':
        img[:, -3:, :3] = C.hexc('#1d1a17') / 255
        img[3:-3, -4:-3, :3] = C.hexc('#8a6a32') / 255
    img[..., 3] = 0.94
    return img


def disc(D, seed, ring=True):
    """Krazek pod ikona klasy w liscie zabitych (38 j.): zelazny pierscien z mosiezna nitka, ciemne pole."""
    d, nx, ny = C.sdf_circle(D, D, D / 2, D / 2, D / 2 - 1)
    pl = C.iron_plate(D, D, seed=seed, bw=4, sdf=(d, nx, ny))
    inner = np.clip(d - 6 + 0.5, 0, 1)
    col = C.leather_flat(D, D, seed + 1, base='#24170f')
    fld = np.dstack([np.clip(col / 255, 0, 1), inner]).astype(np.float32)
    out = C.over(pl, fld)
    if ring:
        rb = C.band01(d, 5, 6.2)
        out[..., :3] = out[..., :3] * (1 - rb[..., None]) + (C.hexc('#a8833e') / 255) * rb[..., None]
    return out


def ring(D, seed):
    """Pierscien pod malym herbem paska sil (32 j.): zelazo z mosiezna nitka, srodek przezroczysty (herb rysuje gra)."""
    d, nx, ny = C.sdf_circle(D, D, D / 2, D / 2, D / 2 - 1)
    pl = C.iron_plate(D, D, seed=seed, bw=3, sdf=(d, nx, ny))
    rb = C.band01(d, 4, 5.2)
    pl[..., :3] = pl[..., :3] * (1 - rb[..., None]) + (C.hexc('#c9a45a') / 255) * rb[..., None]
    pl[..., 3] *= np.clip(7.5 - d, 0, 1)
    return pl


def corners(img, D, seed):
    h, w = img.shape[:2]
    for wc, (x, y) in (('tl', (0, 0)), ('tr', (w - D, 0)), ('bl', (0, h - D)), ('br', (w - D, h - D))):
        img = C.place(img, C.corner_plate(D, seed, wc, 2), x, y)
    return img


def sheet(w=2668, h=2096):
    """Arkusz tablicy wynikow 1334x1048 j. (16 j. od gory i dolu ekranu 1080): ciemna skora B z winieta, rama zelazo 12 j. z mosiezna
    listwa, kute naroza; ciemniejszy pas naglowka (tytul, herby) oddzielony mosiezna kreska."""
    # r3b: nity co ok. 160 j. na ramie, 9-slice 64 j. (naroza nie rozciagane)
    # 299r5 R4-30: srodek gladka skora (krata w romby rozbijala tabele)
    # r5b (recenzja p. 7): pas kraty przy ramie dawal uciete romby na granicach 9-slice (boki rozciagane) - zamiast niego dwie tloczone
    # linie rownolegle do ramy (rowek ciemny + swiatlo 1 px od srodka), 6 i 13 j. od ramy: wzor staly wzdluz krawedzi, 9-slice bez skazy
    col = C.leather_flat(h, w, 331, base='#3a2417').astype(np.float32)
    yy0, xx0 = np.mgrid[0:h, 0:w].astype(np.float32)
    dd = np.minimum(np.minimum(yy0, h - 1 - yy0), np.minimum(xx0, w - 1 - xx0))
    tool = np.zeros((h, w), np.float32)
    lite = np.zeros((h, w), np.float32)
    for at, wd in ((24 + 6 * S, 1.6), (24 + 13 * S, 1.1)):
        tool += np.exp(-((dd - at) / wd) ** 2)
        lite += np.exp(-((dd - at - 2.2) / 1.0) ** 2)
    col = col * (1 - 0.42 * np.clip(tool, 0, 1))[..., None] + 255 * 0.10 * np.clip(lite, 0, 1)[..., None] * (C.hexc('#c9a46a') / 255)[None, None]
    col = col * (1 - C.vignette(w, h, 0.34))[..., None]
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32)
    col = col * (1 - 0.10 * np.exp(-yy / (120.0 * S)))[..., None]
    img = framed(C.rgba(col), 24, 332, 6)
    img = corners(img, 120, 333)
    for x in np.linspace(130 * S, w - 130 * S, 7):
        img = C.put_rivet(img, x, 12, 12, 'iron4')
        img = C.put_rivet(img, x, h - 12, 12, 'iron4')
    for y in np.linspace(130 * S, h - 130 * S, 5):
        img = C.put_rivet(img, 12, y, 12, 'iron4')
        img = C.put_rivet(img, w - 12, y, 12, 'iron4')
    img[..., 3] = 0.97
    return img


def cartouche(kind, w=1120, h=144):
    """Kartusz wyniku bitwy 560x72 j. (Victory/Defeat/Retreat): mosiezna obwodka osmiokatna, pole ciemnej skory, emaliowana nitka
    wedlug wyniku (mech / wosk / ochra) pod napisem, nity po bokach."""
    c = h * 0.42
    sdf = C.sdf_poly(w, h, C.plate_pts(w, h, 'oct', c))
    pl = C.brass(w, h, 'oct', 341, level='hi', line=False, c=c, sdf=sdf)
    d = sdf[0]
    rim = 10
    inner = np.clip(d - rim + 0.5, 0, 1)
    col = C.leather_flat(h, w, 342, base='#2c1a10')
    col = col * (1 - C.vignette(w, h, 0.25))[..., None]
    out = C.over(pl, np.dstack([np.clip(col / 255, 0, 1), inner]).astype(np.float32))
    di = np.clip(d - rim, 0, None)
    out[..., :3] *= (1 - np.exp(-di / 4.0) * inner * 0.45)[..., None]
    acc = {'victory': MOSS, 'defeat': WAX, 'retreat': OCHRE}[kind]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    band = (np.abs(yy - (h - rim - 12)) < 2.0) * (np.abs(xx - w / 2) < w * 0.30) * inner
    out[..., :3] = out[..., :3] * (1 - band[..., None]) + (C.hexc(acc) / 255 * 1.25) * band[..., None]
    for ex in (rim + 34, w - rim - 34):
        out = C.put_rivet(out, ex, h / 2, 14, 'brass')
    return C.contact(out, 2, 3, 3, 0.5)


def side_plate(side, w=1240, h=112):
    """Tabliczka strony 620x56 j.: skora w ramie zelaza z mosiezna listwa, po lewej wglebienie medalionu herbu 56x56 j., u dolu listwa
    strony (mech - nasi, wosk - wrog)."""
    img = framed(leather(w, h, 351 if side == 'ally' else 352, '#3d2618'), 6, 353, 2)
    acc = C.hexc(MOSS if side == 'ally' else WAX) / 255
    # 299r5 R4-30: listwa strony 2 j. (4 px) jednolita, bez gradientu i bez rozjasnienia; ciemna nitka 1 px nad nia
    img[h - 10:h - 6, 6:w - 6, :3] = acc
    img[h - 11:h - 10, 6:w - 6, :3] = C.hexc('#120c08') / 255
    # wglebienie pod medalion herbu
    D = 104
    d, nx, ny = C.sdf_circle(w, h, 8 + D / 2, h / 2, D / 2)
    well = np.clip(d + 0.5, 0, 1)
    img[..., :3] *= (1 - 0.35 * well * np.exp(-np.clip(d, 0, None) / 10.0))[..., None]
    # r3b: nity na prawym koncu (lewy - medalion); 9-slice: lewy 64 j., prawy 12 j.
    for y in (14, h - 18):
        img = C.put_rivet(img, w - 14, y, 9, 'brass')
    return img


def medal(D=104, seed=361):
    """Mosiezny pierscien medalionu herbu strony (52 j.), srodek przezroczysty - herb strony rysuje gra pod spodem."""
    d, nx, ny = C.sdf_circle(D, D, D / 2, D / 2, D / 2 - 1)
    pl = C.brass(D, D, seed=seed, level='hi', line=False, sdf=(d, nx, ny))
    pl[..., 3] *= np.clip(9.5 - d, 0, 1)
    return C.contact(pl, 1, 2, 2, 0.45)


def party_row(state, w=1192, h=84):
    img = leather(w, h, 371, '#40281a' if state == 'normal' else '#4d3220', 0.6)
    img[0:2, :, :3] = C.hexc('#1d1a17') / 255
    img[-2:, :, :3] = C.hexc('#1d1a17') / 255
    img[-4:-2, 8:w - 8, :3] = C.hexc('#a8833e') / 255
    img[:, 0:2, :3] = C.hexc('#1d1a17') / 255
    img[:, -2:, :3] = C.hexc('#1d1a17') / 255
    img[..., 3] = 0.92
    return img


def reward_parch(w=1500, h=86):
    """Tabliczka pergaminu 'You gained ... renown' 750x43 j.: pergamin B w cienkiej ramie zelaza z mosiezna nitka."""
    p = C.rgba(C.parchment(w, h, seed=381, scale=2.0))
    img = framed(p, 4, 382, 1)
    return img


def reward_cart(w=1500, h=86):
    """299r5 R4-30: komunikat chwaly ('You gained ... renown') na kartuszu B 750x43 j.: mosiezna obwodka osmiokatna, pole ciemnej skory,
    pismo w kosci (Skin299Mission.Scoreboard)."""
    c = h * 0.40
    sdf = C.sdf_poly(w, h, C.plate_pts(w, h, 'oct', c))
    pl = C.brass(w, h, 'oct', 383, level='hi', line=False, c=c, sdf=sdf)
    d = sdf[0]
    rim = 6
    inner = np.clip(d - rim + 0.5, 0, 1)
    col = C.leather_flat(h, w, 384, base='#2c1a10')
    out = C.over(pl, np.dstack([np.clip(col / 255, 0, 1), inner]).astype(np.float32))
    out[..., :3] *= (1 - np.exp(-np.clip(d - rim, 0, None) / 3.0) * inner * 0.45)[..., None]
    for ex in (rim + 22, w - rim - 22):
        out = C.put_rivet(out, ex, h / 2, 9, 'brass')
    return C.contact(out, 1, 2, 2, 0.45)


def btn_retreat(state, w=340, h=100):
    """299r5 R4-30: przycisk niszczacy B (Retreat) 170x50 j. - zapas, gdy brak pedzla Arm299.Button.Destructive (glob-material): skora
    ciemnej krwi w ramie zelaza z mosiezna listwa, nity; najechany jasniejszy."""
    # r5b (recenzja p. 7): osmiokat w mosieznej obwodce jak przyciski B (wczesniej prostokat w ramie zelaza); 9-slice u12 - naroza stale
    base = '#4a1610' if state == 'normal' else '#5c1d14'
    c = 16
    sdf = C.sdf_poly(w, h, C.plate_pts(w, h, 'oct', c))
    pl = C.brass(w, h, 'oct', 443, level='hi', line=False, c=c, sdf=sdf)
    d = sdf[0]
    rim = 5
    inner = np.clip(d - rim + 0.5, 0, 1)
    col = C.leather_flat(h, w, 441, base=base)
    col = col * (1 - C.vignette(w, h, 0.22))[..., None]
    out = C.over(pl, np.dstack([np.clip(col / 255, 0, 1), inner]).astype(np.float32))
    out[..., :3] *= (1 - np.exp(-np.clip(d - rim, 0, None) / 3.5) * inner * 0.45)[..., None]
    return C.contact(out, 1, 2, 2, 0.5)


def card(kind, w=600, h=400):
    """Karta formacji 300x200 j.: pergamin B (sklad) albo ciemna skora (pusta) w ramie zelaza 3 j. z mosiezna listwa; wybrana - mosiezna
    poswiata wewnatrz ramy; najechana - jasniejsza."""
    if kind.startswith('parch'):
        p = C.rgba(C.parchment(w, h, seed=391, scale=2.0))
        if kind == 'parch_h':
            p[..., :3] = np.clip(p[..., :3] * 1.06, 0, 1)
    else:
        p = leather(w, h, 392, '#3b2517' if kind == 'empty' else '#47301f')
    img = framed(p, 6, 393, 2)
    img = rivets4(img, 11, 9, 'iron4')
    if kind == 'parch_sel':
        yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
        d = np.minimum(np.minimum(yy, h - 1 - yy), np.minimum(xx, w - 1 - xx))
        img = C.inner_glow(img, d, 6, '#f0d78a', 0.55, 9.0)
        band = C.band01(d, 7, 9)
        img[..., :3] = img[..., :3] * (1 - band[..., None]) + (C.hexc('#d9b464') / 255) * band[..., None]
    return img


def num_medal(w=110, h=80, seed=401):
    """Numer formacji na mosieznym medalionie (36 j.) w polu 55x40 j. (reszta przezroczysta)."""
    D = 72
    d, nx, ny = C.sdf_circle(w, h, w / 2, h / 2, D / 2)
    return C.contact(C.brass(w, h, seed=seed, level='text', line=False, sdf=(d, nx, ny)), 1, 2, 2, 0.5)


def pill(state, w=200, h=80):
    """Plakietka klasy formacji 100x40 j. (na gornej krawedzi karty): skora w mosieznej obwodce osmiokatnej."""
    c = 18
    sdf = C.sdf_poly(w, h, C.plate_pts(w, h, 'oct', c))
    pl = C.brass(w, h, 'oct', 411, level='hi', line=False, c=c, sdf=sdf)
    d = sdf[0]
    inner = np.clip(d - 5 + 0.5, 0, 1)
    col = C.leather_flat(h, w, 412, base='#2e1c12' if state == 'normal' else '#40291a')
    out = C.over(pl, np.dstack([np.clip(col / 255, 0, 1), inner]).astype(np.float32))
    out[..., :3] *= (1 - np.exp(-np.clip(d - 5, 0, None) / 3.0) * inner * 0.4)[..., None]
    return C.contact(out, 1, 2, 2, 0.5)


def key_pill(w=240, h=64):
    """r5b (recenzja p. 6): plakietka podpowiedzi klawisza 120x32 j. (wysokosc docelowa - bez skalowania w pionie): skora w mosieznej
    obwodce osmiokatnej; 9-slice u12,12,8,8 - skosy (7 j.) w narozach, szerokosc z napisu bez znieksztalcen."""
    c = 14
    sdf = C.sdf_poly(w, h, C.plate_pts(w, h, 'oct', c))
    pl = C.brass(w, h, 'oct', 413, level='hi', line=False, c=c, sdf=sdf)
    d = sdf[0]
    inner = np.clip(d - 4 + 0.5, 0, 1)
    col = C.leather_flat(h, w, 414, base='#2e1c12')
    out = C.over(pl, np.dstack([np.clip(col / 255, 0, 1), inner]).astype(np.float32))
    out[..., :3] *= (1 - np.exp(-np.clip(d - 4, 0, None) / 3.0) * inner * 0.4)[..., None]
    return C.contact(out, 1, 2, 2, 0.5)


def slider_bed(w=400, h=50):
    return bar_frame(w, h, 4, 1, 421)


def order_tile(w=150, h=150):
    """299r4 R3-28: kafel rozkazu (Order.Item.Background.Square x 0,75 = ok. 75 j.): ciemna skora w ramie zelaza 2 j. z mosiezna listwa."""
    return rivets4(framed(leather(w, h, 431, '#33201a'), 4, 432, 1), 7, 6, 'iron4')


def order_tile_sel(w=150, h=150):
    """299r4 R3-28: warstwa Highlight kafla (wybrany / aktywny rozkaz): przezroczysty srodek, mosiezna obwodka 2 j. tuz w ramie + poswiata."""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.minimum(np.minimum(yy, h - 1 - yy), np.minimum(xx, w - 1 - xx))
    img = np.zeros((h, w, 4), np.float32)
    band = C.band01(d, 3, 7)
    glow = np.exp(-np.clip(d - 7, 0, None) / 7.0) * (d > 7) * 0.45
    col = C.hexc('#d9b464') / 255
    hi = C.hexc('#f6e3a8') / 255
    t = np.clip((d - 3) / 4.0, 0, 1)[..., None]
    img[..., :3] = col * (1 - t) + hi * t
    img[..., 3] = np.clip(band + glow, 0, 1)
    gl = C.hexc('#f0d78a') / 255
    m = (glow > 0) & (band < 0.5)
    img[m, :3] = gl
    return img


def troop_card(kind, w=262, h=446):
    """299r4 R3-28: karta formacji panelu rozkazow 131x223 j. - jak karty szyku: pergamin B w ramie zelaza 3 j. (z wojskiem), wybrana -
    mosiezna poswiata, wylaczona - ciemna skora. r4b (recenzja: wybrana prawie jak zwykla): 'parch_sel'/'empty_sel' - ciemna wpuszczona
    krawedz pod rama, gruba mosiezna obwodka 3,5 j. (7 px) tuz w ramie i poswiata do srodka."""
    if not kind.endswith('_sel'):
        return card(kind, w, h)
    img = card('parch' if kind == 'parch_sel' else 'empty', w, h)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.minimum(np.minimum(yy, h - 1 - yy), np.minimum(xx, w - 1 - xx))
    # ciemna krawedz (zelazo ramy + 2 px cienia) - odcina mosiadz od ramy
    dark = C.band01(d, 6, 7) * 0.65
    img[..., :3] *= (1 - dark)[..., None]
    band = C.band01(d, 8, 14)
    col = C.hexc('#c9a24e') / 255
    hi = C.hexc('#f6e3a8') / 255
    t = (0.5 + 0.5 * np.cos((d - 11) / 3.0 * np.pi))[..., None]   # grzbiet listwy jasniejszy
    t = np.clip(t, 0, 1)
    bc = col * (1 - t) + hi * t
    img[..., :3] = img[..., :3] * (1 - band[..., None]) + bc * band[..., None]
    # cienka ciemna linia za listwa i poswiata do srodka
    img[..., :3] *= (1 - C.band01(d, 15, 15) * 0.45)[..., None]
    img = C.inner_glow(img, d, 16, '#f0d78a', 0.42 if kind == 'parch_sel' else 0.30, 14.0)
    img = rivets4(img, 11, 9, 'brass')
    img[..., 3] = 1.0
    return img


def card_hl(w=274, h=458):
    """299r4b R3-28 (recenzja: rama podswietlenia rozjechana): Order.Card.Highlight - karta 131x223 j. + ExtendLeft/Right/Top/Bottom 3 j.
    = 137x229 j.; obrazek w proporcjach karty (nie kwadrat order_tile_sel rozciagniety): mosiezna obwodka 3 j. wokol karty i slaba poswiata
    na ramie, srodek przezroczysty."""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.minimum(np.minimum(yy, h - 1 - yy), np.minimum(xx, w - 1 - xx))
    img = np.zeros((h, w, 4), np.float32)
    band = C.band01(d, 1, 6)
    glow = np.exp(-np.clip(d - 6, 0, None) / 6.0) * (d > 6) * 0.40
    col = C.hexc('#c9a24e') / 255
    hi = C.hexc('#f6e3a8') / 255
    t = np.clip(0.5 + 0.5 * np.cos((d - 3.5) / 2.5 * np.pi), 0, 1)[..., None]
    img[..., :3] = col * (1 - t) + hi * t
    m = (glow > 0) & (band < 0.5)
    img[m, :3] = C.hexc('#f0d78a') / 255
    img[..., 3] = np.clip(band + glow, 0, 1)
    return img


def unit9(kind):
    """Paski RBM nad glowami: 4x4 texele, 9-slice 1 texel = rama zelaza 1 j. gry; 'empty' - ciemne wnetrze, 'fill' - biale wnetrze
    (kolor daje warstwa pedzla), brzeg prawie czarny (po zabarwieniu dalej ciemne zelazo)."""
    img = np.zeros((4, 4, 4), np.float32)
    img[..., :3] = C.hexc('#14110e') / 255
    img[..., 3] = 1.0
    # r3b (recenzja: rama pustego paska niewidoczna): puste - tekstura razy kolor warstwy #5a5048 (Skin299Mission.Rbm UEmpty): rama biala ->
    # zelazo #5a5048, wnetrze #665a4a -> ok. #241c15; wypelnienie - brzeg przezroczysty (rama pustego widoczna na calej dlugosci)
    if kind == 'empty':
        img[..., :3] = 1.0
        img[1:3, 1:3, :3] = C.hexc('#665a4a') / 255
        img[..., 3] = 1.0
    else:
        img[..., 3] = 0.0
        img[1:3, 1:3, :3] = 1.0
        img[1:3, 1:3, 3] = 1.0
    return img


def main():
    os.makedirs(OUT, exist_ok=True)
    items = {
        'hud_plate': (hud_plate(), None, 'plyta grupy Posture/Stamina RBM 300x58 j.: skora, rama zelazo 2 j. z mosiezna listwa'),
        'bar_frame': (bar_frame(424, 36, 6, 2, 303), None, 'koryto paska gracza 212x18 j.: rama zelazo 2 j. z mosiezna listwa 1 j.'),
        'bar_frame_s': (bar_frame(428, 24, 4, 1, 305), None, 'koryto paska wroga (RBM, srodek u gory) 214x12 j.'),
        'fill_moss': (fill(MOSS), None, 'wypelnienie matowe mech #3f6b2a'),
        'fill_ochre': (fill(OCHRE), None, 'wypelnienie matowe ochra #a8833e'),
        'fill_wax': (fill(WAX), None, 'wypelnienie matowe wosk #8a1a14'),
        'fill_blood': (fill(BLOOD), None, 'wypelnienie matowe krew #8e2a1a'),
        'armor_strip': (armor_strip(), None, 'pas pod ikonami zbroi RBM 38x200 j.'),
        'feed_l_ally': (feed_piece('l', 'ally'), None, 'lista zabitych: lewy koniec, listwa mech'),
        'feed_l_enemy': (feed_piece('l', 'enemy'), None, 'lista zabitych: lewy koniec, listwa wosk'),
        'feed_m': (feed_piece('m'), None, 'lista zabitych: srodek 256 j.'),
        'feed_r': (feed_piece('r'), None, 'lista zabitych: prawy koniec'),
        'feed_disc': (disc(76, 325), None, 'krazek ikony klasy w liscie zabitych 38 j.'),
        'ring_banner': (ring(64, 327), None, 'pierscien malego herbu paska sil 32 j.'),
        'sheet': (sheet(), 'u64,64,64,64', 'arkusz tablicy wynikow 1334x1048 j.'),
        'cart_victory': (cartouche('victory'), None, 'kartusz Victory 560x72 j.'),
        'cart_defeat': (cartouche('defeat'), None, 'kartusz Defeat 560x72 j.'),
        'cart_retreat': (cartouche('retreat'), None, 'kartusz Retreat 560x72 j.'),
        'side_ally': (side_plate('ally'), 'u64,12,8,8', 'tabliczka strony gracza 620x56 j.'),
        'side_enemy': (side_plate('enemy'), 'u64,12,8,8', 'tabliczka strony wroga 620x56 j.'),
        'medal': (medal(), None, 'mosiezny pierscien medalionu herbu strony 52 j.'),
        'party_row': (party_row('normal'), None, 'wiersz druzyny 596x42 j.'),
        'party_row_h': (party_row('hover'), None, 'wiersz druzyny najechany'),
        'reward_parch': (reward_parch(), None, 'tabliczka pergaminu nagrody 750x43 j.'),
        'reward_cart': (reward_cart(), 'u24,24,4,4', '299r5: komunikat chwaly na kartuszu B 750x43 j.'),
        'btn_retreat': (btn_retreat('normal'), 'u12,12,12,12', '299r5: przycisk niszczacy B (Retreat) 170x50 j., r5b osmiokat'),
        'btn_retreat_h': (btn_retreat('hover'), 'u12,12,12,12', '299r5: przycisk niszczacy B najechany'),
        'key_pill': (key_pill(), 'u12,12,8,8', 'r5b: plakietka podpowiedzi klawisza 120x32 j. (9-slice)'),
        'card_parch': (card('parch'), 'u12,12,12,12', 'karta formacji z wojskiem 300x200 j.: pergamin B w ramie zelaza 3 j.'),
        'card_parch_h': (card('parch_h'), 'u12,12,12,12', 'karta formacji najechana'),
        'card_parch_sel': (card('parch_sel'), 'u12,12,12,12', 'karta formacji wybrana: mosiezna poswiata'),
        'card_empty': (card('empty'), 'u12,12,12,12', 'karta pustej formacji: skora w ramie zelaza'),
        'card_empty_h': (card('empty_h'), 'u12,12,12,12', 'karta pustej formacji najechana'),
        'num_medal': (num_medal(), None, 'mosiezny medalion numeru formacji 36 j. w polu 55x40 j.'),
        'pill': (pill('normal'), None, 'plakietka klasy formacji 100x40 j.'),
        'pill_h': (pill('hover'), None, 'plakietka klasy formacji najechana'),
        'slider_bed': (slider_bed(), None, 'koryto suwaka udzialu klasy 200x25 j.'),
        'order_tile': (order_tile(), None, '299r4: kafel rozkazu 75x75 j.: skora w ramie zelaza 2 j.'),
        'order_tile_sel': (order_tile_sel(), None, '299r4: warstwa wyboru kafla rozkazu: mosiezna obwodka'),
        'troop_card': (troop_card('parch'), 'u16,16,16,16', '299r4: karta formacji panelu rozkazow 131x223 j.: pergamin B'),
        'troop_card_sel': (troop_card('parch_sel'), 'u16,16,16,16', '299r4: karta formacji panelu rozkazow wybrana'),
        'troop_card_off': (troop_card('empty'), 'u16,16,16,16', '299r4: karta formacji panelu rozkazow bez wojska: skora'),
        'troop_card_off_sel': (troop_card('empty_sel'), 'u16,16,16,16', '299r4b: karta skora wybrana (okno przenoszenia wojska): mosiezna obwodka'),
        'card_hl': (card_hl(), 'u14,14,14,14', '299r4b: podswietlenie karty formacji 137x229 j.: mosiezna obwodka w proporcjach karty'),
    }
    nines = {}   # 299r5 R4-27: unit_empty9/unit_fill9 zdjete - paski RBM plaskie (bialy kwadrat gry), rama z widzetow
    man = {'style': C.STYLE_DIR, 'scale_px_per_unit': S, 'images': {}}
    for name, (img, nine, desc) in list(items.items()) + list(nines.items()):
        h, w = img.shape[:2]
        nine_u = None
        if isinstance(nine, str):   # 'u l,r,t,b' - 9-slice w jednostkach gry (obrazek 4K, sprite w jednostkach)
            nine_u = [int(v) for v in nine[1:].split(',')]
            nine = None
        if not nine and (w % S or h % S):
            raise RuntimeError(name + ': rozmiar nie jest wielokrotnoscia skali')
        fn = name + '.png'
        C.save_png(img, os.path.join(OUT, fn))
        e = {'file': fn, 'w': w, 'h': h, 'game_w': (w if nine else w // S), 'game_h': (h if nine else h // S), 'desc': desc}
        if nine:
            e['nine'] = nine
        if nine_u:
            e['nine_u'] = nine_u
        man['images'][name] = e
        print('%-14s %4dx%-4d px  (%d x %d j.)' % (name, w, h, e['game_w'], e['game_h']))
    with open(os.path.join(OUT, 'manifest.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(man, f, indent=1, ensure_ascii=True)
    from PIL import Image
    for name, e in man['images'].items():
        p = os.path.join(OUT, e['file'])
        im = Image.open(p); im.load()
        a = np.asarray(im)
        if im.size != (e['w'], e['h']) or a.max() == 0:
            raise RuntimeError('zly plik po zapisie: ' + p)
    print('OK ->', OUT)


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    main()
