# -*- coding: utf-8 -*-
"""
623p - GORNA nakladka menu osady i spotkania w stylu 1 "Heraldic parchment" (ten sam jezyk co dolny pasek 623m).

Pergamin z paska (panele.parchment), prawdziwy arras z Bayeux wtkany w tlo (arras_bayeux, te same 4 skany,
ALE inne wycinki i zblizenie ok. 2-3x wieksze niz na dole: lewy pas = las i poslaniec na karym koniu + mur tarcz,
prawy panel = podpalany dom + szarza ksiecia Wilhelma, spotkanie: atakujacy = szarza Wilhelma, obroncy = smierc Harolda),
ta sama sepia i desaturacja. Arras slabszy pod napisami/liczbami (mapa sily), zloty skrecony sznur na DOLE
(gora nakladki jest przy krawedzi ekranu), podwojna linia atramentem ze zlota posrodku, rozety w dolnych narozach.

Elementy (rozpoznanie: scratchpad/gora623/rozpoznanie.md; PNG = 2x jednostek gry przy 1920x1080):
  top_left[_plain|_bare]  1906x200  3-slice L48/R96 - sprite settlement_info_header (lewy pas)
  top_left_arras_layer    1906x200  sam arras jako warstwa RGBA (opcja na 21:9: osobny widzet ze stala proporcja)
  top_right[_plain|_bare] 1934x336  jeden obraz - settlement_parties_characters_header (RightPanel: rysowane 967x168 z Extend 11)
  portrait_slot           250x184   9-slice 16 - army_bar_portrait_slot
  portrait_bg             8x8       tlo portretu (GameMenu.Tableau.Background.*)
  strip_chars/parties     696x110   parties_characters_group_background (karmazyn = postacie, atrament = oddzialy)
  strip_frame             750x162   parties_characters_group_frame (prawe 696x110 przezroczyste)
  page_arrow, plus_button, war_icon, icon_* (ikony_gora.py)
  enc_half_l/_r[_plain|_bare] 1970x380 3-slice L96/R96 - army_bar (polowy spotkania; lewa juz odwrocona - bez HorizontalFlip)
  enc_centre[_plain]      658x402   battle_header
  sep_v / sep_h           separatory
Wynik: Armoury/Images/Gora623/1_parchment/ + manifest.json + atlas.png. Pomiar kontrastu napisow -> manifest["contrast"].

Uzycie:  python -I gora.py            (arras z GORA_ARRAS albo domyslnej sciezki ARRAS nizej)
"""
import json
import math
import os
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
STYL = os.path.normpath(os.path.join(HERE, '..', 'styl1v2'))
sys.path.insert(0, STYL)
sys.path.insert(0, HERE)
import panele as P          # noqa: E402
import arras_bayeux as AB   # noqa: E402
import ikony_gora as IG     # noqa: E402

ARRAS = os.environ.get('GORA_ARRAS', r'C:/Users/GAME/AppData/Local/Temp/claude/5d18f27799668334/346c126f-e69c-4687-a0b1-b511e0f22641/scratchpad/arras')
if not os.path.isdir(AB.SRC):
    AB.SRC = ARRAS
OUT = os.path.normpath(os.path.join(HERE, '..', '..', '..', 'Armoury', 'Images', 'Gora623', '1_parchment'))

INK, INK_D, CRIMSON = P.INK, P.INK_D, P.CRIMSON
GOLD, GOLD_L = P.GOLD, P.GOLD_L
CORD = 10           # grubosc sznura (px PNG), jak na dole (3..13)
RULE_T = 17.0       # odleglosc podwojnej linii od krawedzi ze sznurem


# ------------------------------------------------------------------ narzedzia

def comp(c, d):
    """Nalozenie plotna d (alfa premnozona) na c."""
    c.P = d.P + c.P * (1 - d.P[..., 3:4])


def flip_v(c):
    c.P = np.ascontiguousarray(c.P[::-1])


def flip_h(c):
    c.P = np.ascontiguousarray(c.P[:, ::-1])


def strength(w, h, free, zones, blur=9.0):
    """Mapa sily arrasu: free wszedzie, w strefach (x0,y0,x1,y1,s) miekko opuszczona do s (minimum stref)."""
    sm = np.full((h, w), free, np.float32)
    for (x0, y0, x1, y1, s) in zones:
        t = AB.soft_boxes(w, h, [(x0, y0, x1, y1)], 0.0, 1.0, blur)
        sm = np.minimum(sm, free - (free - s) * t)
    return sm


def tap_layer(w, h, region, order, fa, fb, vc, free, zones, fade=8.0):
    """Przyciemnienie pergaminu (h, w, 3) z arrasu w prostokacie region (x0,y0,x1,y1), sila wedlug stref."""
    x0, y0, x1, y1 = region
    rat = AB.window(order, fa, fb, x1 - x0, y1 - y0, vc)
    d = AB.darkening(rat)
    full = np.zeros((h, w, 3), np.float32)
    full[y0:y1, x0:x1] = d
    X, Y = P.grid(w, h)
    edge = np.clip(np.minimum(np.minimum(X - x0, x1 - X), np.minimum(Y - y0, y1 - Y)) / fade, 0, 1)
    return full * (strength(w, h, free, zones) * edge)[..., None]


def paper(w, h, seed, sides, tap=None, light=0.0):
    rng = np.random.default_rng(seed)
    c = P.Canvas(w, h)
    c.paint(P.parchment(w, h, rng, 1.0, light), 1.0)
    if tap is not None:
        c.P[..., :3] *= (1 - tap)
    P.aged_edges(c, w, h, rng, sides=sides)
    return c


def deco_bottom(w, h, skip_left=False, skip_right=False, cord=True, rules=True, ros=('l', 'r'), ros_r=17, rule_t=RULE_T):
    """Ozdoby panelu przy GORNEJ krawedzi ekranu: podwojna linia (boki + dol), sznur na dole, rozety w dolnych narozach.
    rule_t < 0 - podwojna linia tylko po bokach (bez poziomej nad sznurem: niski panel, napisy tuz nad sznurem)."""
    d = P.Canvas(w, h)
    if rules:
        P.frame_rules(d, w, h, rule_t, skip_left=skip_left, skip_right=skip_right)
        flip_v(d)
    if cord:
        P.cord_layer(d, w, h - 3 - CORD, h - 3)
    r = P.rosette_img(ros_r)
    if 'l' in ros:
        P.place_rosette(d, r, ros_r + 5, h - ros_r - 3)
    if 'r' in ros:
        P.place_rosette(d, r, w - ros_r - 5, h - ros_r - 3)
    return d


def arras_rgba(tap):
    """Arras jako osobna warstwa RGBA (atrament #2e1c0e z alfa = sila przyciemnienia): bg*(1-a)+ciemny*a ~ mnozenie."""
    a = np.clip(tap.mean(axis=2) * 1.05, 0, 1)
    col = np.broadcast_to(P.rgb('#3a2412'), tap.shape)
    tint = np.clip(1 - tap / np.maximum(a[..., None], 1e-4), 0, 1)       # odcien sciegow (cieplejszy przy slabym niebieskim)
    rgbv = col * 0.55 + tint * col * 0.45
    out = np.concatenate([rgbv, a[..., None]], axis=2)
    return Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), 'RGBA')


def pad_h(img, H):
    """Obraz o widocznej wysokosci img.height dopelniony przezroczystymi wierszami do H (prostokat rysowania gry wyzszy niz widoczny panel)."""
    out = Image.new('RGBA', (img.width, H), (0, 0, 0, 0))
    out.paste(img, (0, 0))
    return out


def fade_x(img, left=48, right=150):
    """Alfa warstwy wygaszana do 0 przy lewym i prawym brzegu (smoothstep, px PNG): na ekranie szerszym niz 16:9 arras konczy sie
    miekko w pergaminie, bez pionowej krawedzi przez mur tarcz (recenzja 623p)."""
    a = np.array(img.convert('RGBA'), np.float32)
    w = a.shape[1]
    x = np.arange(w, dtype=np.float32) + 0.5
    t = np.clip(np.minimum(x / left, (w - x) / right), 0, 1)
    f = t * t * (3 - 2 * t)
    a[..., 3] *= f[None, :]
    return Image.fromarray(np.clip(a + 0.5, 0, 255).astype(np.uint8), 'RGBA')


# ------------------------------------------------------------------ 1. lewy pas osady

TL_W, TL_H = 1906, 200
# 623s4: widoczny pergamin tylko do 88 j. (y ekranu -6..82 jak ciemny pas gry; wczesniej do 94 = 12 j. nizej niz gra) - reszta przezroczysta.
# Zmiany dzienne "(+13)" koncza sie ok. y 79 j. obrazka, wiec bez poziomej podwojnej linii: sam sznur 76..81 j. pod nimi.
TL_VIS = 176
# strefy (px PNG; y = (y ekranu + 6) * 2): ikony y 12..92, liczby i zmiany y 84..168, nazwa x 216..790
TL_ZONES = [
    (200, 34, 800, 156, 0.18),     # nazwa (Galahad 36, do 255 j.)
    (520, 84, 1890, 170, 0.16),    # wartosci 18 + zmiany 15 (od ok. 260 j. przy krotkiej nazwie)
    (520, 6, 1890, 92, 0.36),      # ikony (sylwetki atramentem)
    (34, 0, 206, 200, 0.40),       # choragiew (nieprzezroczysta - arras zakryty, tylko brzegi)
]


def top_left_tap():
    reg = (14, 12, TL_W, TL_VIS - 3 - CORD - 4)
    return tap_layer(TL_W, TL_VIS, reg, ('s50', 's57'), 0.0, 0.92, 0.40, 0.52, TL_ZONES)


def top_left(mode='tap'):
    tap = top_left_tap() if mode == 'tap' else None
    c = paper(TL_W, TL_VIS, 31, 'lb', tap)
    comp(c, deco_bottom(TL_W, TL_VIS, skip_right=True, cord=(mode != 'bare'), ros=('l',), ros_r=14, rule_t=-40))
    return pad_h(c.image(), TL_H)


# ------------------------------------------------------------------ 2. prawy panel osady (postacie / oddzialy)

# 623s4: gra rysuje sprite RightPanel w prostokacie 967x168 od x 953, y -6 (widzet 956x157 + Extend 11 z lewej i z dolu) - obrazek
# dokladnie w tym rozmiarze (wczesniej 978x179 - sciskany o 6 %, pas imion konczyl sie nad 2. linia imienia, linia pod imionami
# przecinala "Ironmonger"). y obrazka = y ekranu + 6: okna portretow 4..96, imiona (2 linie FS16) w polu 97..142, liczby "1/2" do 143.
# Widoczny pergamin do 155 j. (= y ekranu 149, jak dol panelu gry), dalej przezroczysto: nakladka nie siega nizej niz w grze.
TR_W, TR_H = 1934, 336
TR_VIS = 310
SLOT_X = [2 * (71 + 137 * k) for k in range(6)]               # lewy brzeg okna portretu (px PNG): x ekranu 1024 + 137k
SLOT_Y0, SLOT_Y1 = 20, 204
NAMES = (120, 200, 1770, 300)                                    # pas imion: pole 103..148 j. obrazka (2 linie), bez arrasu
COL = (1776, 0, 1934, 300)                                       # plus / strzalka / "1/2"


def top_right_tap():
    reg = (14, 12, TR_W - 14, TR_VIS - 3 - CORD - 4)
    zones = [(NAMES[0], NAMES[1], NAMES[2], NAMES[3], 0.0), (COL[0], COL[1], COL[2], COL[3], 0.18)]
    zones += [(x - 4, SLOT_Y0 - 4, x + 254, SLOT_Y1 + 4, 0.30) for x in SLOT_X]
    return tap_layer(TR_W, TR_VIS, reg, ('s47', 's55'), 0.0, 1.0, 0.45, 0.55, zones)


def top_right(mode='tap'):
    tap = top_right_tap() if mode == 'tap' else None
    c = paper(TR_W, TR_VIS, 32, 'lrb', tap)
    # 623s4: bez linii pod imionami i bez poziomej podwojnej linii - 2. linia imienia siega y 142 ekranu, sznur zaraz pod nia (143..148)
    d = deco_bottom(TR_W, TR_VIS, cord=(mode != 'bare'), ros_r=13, rule_t=-40)
    comp(c, d)
    return pad_h(c.image(), TR_H)


# ------------------------------------------------------------------ 3-4. okno portretu i tlo

def portrait_slot():
    w, h = 250, 184
    c = P.Canvas(w, h)
    X, Y = P.grid(w, h)
    inner = P.cover(P.sd_box(X, Y, 0, 0, w, h))
    c.paint(INK_D, inner)
    # cien wewnetrzny tylko w pasie 16 px (srodek 9-slice jednolity)
    e = np.minimum(np.minimum(X, w - X), np.minimum(Y, h - Y))
    c.paint('#140b04', np.clip(1 - (e - 6) / 9, 0, 1) * 0.55)
    for (i0, i1, col, a) in ((0, 3.2, INK, 1.0), (3.2, 5.4, P.lerp(GOLD, GOLD_L, 0.4), 1.0), (5.4, 6.6, INK, 1.0),
                             (8.6, 9.4, GOLD, 0.45)):
        ring = P.cover(P.sd_box(X, Y, i0, i0, w - i0, h - i0)) * (1 - P.cover(P.sd_box(X, Y, i1, i1, w - i1, h - i1)))
        c.paint(col, ring * a)
    # zlote znaczki w rogach (w obrebie 16 px)
    for (cx, cy) in ((11, 11), (w - 11, 11), (11, h - 11), (w - 11, h - 11)):
        dm = P.diamond_mask(X, Y, cx, cy, 3.4, 3.4)
        c.paint(P.lerp(GOLD, GOLD_L, 0.5), P.cover(dm * 3.4))
        c.paint(INK, P.cover(np.abs(dm * 3.4) - 0.5) * 0.7)
    return c.image()


def portrait_bg():
    return Image.new('RGBA', (8, 8), tuple(int(v * 255) for v in P.rgb(INK_D)) + (255,))


# ------------------------------------------------------------------ 5-6. pasek postaci / oddzialow i rama

STRIP_VAR = {'chars': CRIMSON, 'parties': INK_D}


def strip(var):
    w, h = 696, 110
    col = STRIP_VAR[var]
    c = paper(w, h, 41 if var == 'chars' else 42, 'lrtb', light=0.12)
    X, Y = P.grid(w, h)
    # wneka na 7 miniatur 45x30 (od x 15 j., dol 15 j.): lekko zabarwiona w kolorze wariantu
    well = P.cover(P.sd_box(X, Y, 24, 14, w - 10, 86))
    c.paint(col, well * 0.16)
    c.paint(INK, P.cover(np.abs(P.sd_box(X, Y, 24, 14, w - 10, 86)) - 0.6) * 0.7)
    for (i0, i1, cl, a) in ((0, 3.0, INK, 1.0), (3.0, 6.6, col, 1.0), (6.6, 7.6, P.lerp(GOLD, GOLD_L, 0.3), 0.95),
                            (7.6, 8.6, INK, 0.8)):
        ring = P.cover(P.sd_box(X, Y, i0, i0, w - i0, h - i0)) * (1 - P.cover(P.sd_box(X, Y, i1, i1, w - i1, h - i1)))
        c.paint(cl, ring * a)
    # romb w kolorze wariantu przed miniaturami
    dm = P.diamond_mask(X, Y, 17, 50, 5.5, 9)
    c.paint(INK, P.cover(dm * 6 - 1.2))
    c.paint(col, P.cover(dm * 6 + 0.4))
    c.paint(GOLD_L, P.cover(P.diamond_mask(X, Y, 16, 47, 1.6, 2.6) * 2) * 0.8)
    return c.image()


def strip_frame():
    w, h = 750, 162
    bx, by = 54, 110                      # przycisk 348x55 j. = prawe 696x110 px - przezroczyste
    # 623s4: bez szerokiej wargi pod przyciskiem (siegala y 159 ekranu, 22 j. nizej niz pasek gry, i wisiala nad mapa) - sam sznur
    # na dolnej krawedzi przycisku: rama widoczna do 59 j. (y ekranu 137, jak w grze), reszta przezroczysta
    vis = 118
    c = P.Canvas(w, h)
    X, Y = P.grid(w, h)
    rng = np.random.default_rng(43)
    P.cord_layer(c, w, by - 4, by - 4 + CORD, x0=30)
    # zwoj z lewej: walec pionowy (zawiniety pergamin) z koncami w ksztalcie slimacznicy
    rx0, rx1 = 6, 50
    u = np.clip((X - rx0) / (rx1 - rx0), 0, 1)
    roll = P.cover(P.sd_box(X, Y, rx0, 10, rx1, vis - 10))
    shade = 0.55 + 0.45 * np.sin(np.pi * np.clip(u * 0.9 + 0.05, 0, 1)) ** 0.7
    rcol = P.lerp('#8a6a3c', '#f1e2bb', shade)
    rcol = rcol * (0.96 + 0.06 * P.fbm(h, w, 6, rng, 2, aspect=0.2)[..., None])
    c.paint(rcol, roll)
    for k in range(1, 6):                               # zwoje widoczne na walcu (linie zawiniecia)
        c.paint(INK, P.band(X, rx0 + k * 7.0, rx0 + k * 7.0 + 0.8) * roll * 0.18)
    c.paint(INK, P.cover(np.abs(P.sd_box(X, Y, rx0, 10, rx1, vis - 10)) - 1.0) * 0.95)
    for cy in (10, vis - 10):                             # konce walca: elipsy ze slimacznica
        el = ((X - (rx0 + rx1) / 2) / ((rx1 - rx0) / 2)) ** 2 + ((Y - cy) / 9.0) ** 2
        c.paint('#e9d6a6', np.clip((1 - el) * 12, 0, 1))
        c.paint(INK, np.clip(1 - np.abs(np.sqrt(el) - 0.92) * 14, 0, 1))
        ang = np.arctan2((Y - cy) / 9.0, (X - (rx0 + rx1) / 2) / ((rx1 - rx0) / 2))
        rr = np.sqrt(el)
        sp = np.abs(np.mod(rr * 3.2 - ang / (2 * np.pi), 1.0) - 0.5) < 0.09
        c.paint(INK, sp * (rr < 0.85) * 0.8)
        c.paint(P.lerp(GOLD, GOLD_L, 0.4), np.clip(1 - el / 0.05, 0, 1))
    # przycisk: przezroczysty prostokat (tu gra rysuje przycisk paska); pod ramka (od vis) przezroczysto
    c.P[:by - 4, bx:] = 0
    c.P[vis:] = 0
    return c.image()


# ------------------------------------------------------------------ 7-8. strzalka, plus, separatory

def sep_v():
    w, h = 12, 120
    c = P.Canvas(w, h)
    X, Y = P.grid(w, h)
    fade = np.clip(np.minimum(Y, h - Y) / 18, 0, 1)
    c.paint(INK, P.band(X, 3.4, 4.6) * fade * 0.85)
    c.paint(P.lerp(GOLD, GOLD_L, 0.35), P.band(X, 5.4, 6.6) * fade)
    c.paint(INK, P.band(X, 7.4, 8.6) * fade * 0.85)
    dm = P.diamond_mask(X, Y, 6, h / 2, 5, 9)
    c.paint(INK, P.cover(dm * 5))
    c.paint(GOLD, P.cover(P.diamond_mask(X, Y, 6, h / 2, 2.6, 5.2) * 2.6))
    return c.image()


def sep_h():
    return sep_v().rotate(90, expand=True)


# ------------------------------------------------------------------ 10-11. spotkanie

EH_W, EH_H = 1970, 380
# prawa polowa (obroncy): lewy koniec pod srodkiem (x ekranu 935), portrety 125x150 co 140 od 180 j. od srodka
EP_X = [2 * (960 + 180 - 935 + 140 * k) for k in range(5)]       # 410 + 280k
EP_Y0, EP_Y1 = 24, 324
EP_PORT = 208                                                     # okno 125x92 -> imiona ponizej (y 208..324)


def enc_tap(side):
    reg = (0, 6, EH_W - 14, EH_H - 3 - CORD - 8)
    zones = [(x - 6, EP_PORT - 6, x + 256, EP_Y1 + 6, 0.16) for x in EP_X]           # imiona / liczebnosc
    zones += [(x - 4, EP_Y0 - 4, x + 254, EP_PORT, 0.30) for x in EP_X]             # pod oknem portretu
    zones += [(300, 20, 470, 340, 0.18),                                              # kolumna oblezenia (morale, zywnosc, mury)
              (1800, 20, 1960, 300, 0.16)]                                            # strzalka i "1/2"
    zones += [(0, 0, 340, EH_H, 0.25)]                                                # pod srodkiem (zakryte)
    if side == 'l':
        zones = [(EH_W - x1, y0, EH_W - x0, y1, s) for (x0, y0, x1, y1, s) in zones]
        reg = (14, 6, EH_W, EH_H - 3 - CORD - 8)
        return tap_layer(EH_W, EH_H, reg, ('s55', 's50'), 0.0, 0.62, 0.50, 0.55, zones)
    return tap_layer(EH_W, EH_H, reg, ('s57',), 0.0, 1.0, 0.50, 0.55, zones)


def enc_half(side, mode='tap'):
    tap = enc_tap(side) if mode == 'tap' else None
    c = paper(EH_W, EH_H, 51 if side == 'r' else 52, 'rb' if side == 'r' else 'lb', tap)
    d = deco_bottom(EH_W, EH_H, skip_left=True, cord=(mode != 'bare'), ros=('r',))
    if side == 'l':
        flip_h(d)
    comp(c, d)
    return c.image()


EC_W, EC_H = 658, 402


def enc_centre_shape(X, Y, inset=0.0):
    """Tarcza naglowka: prostokat ze scietymi dolnymi rogami i grotem na srodku dolu."""
    w = EC_W
    i = inset
    d_rect = P.sd_box(X, Y, i, -50, w - i, 350 - i)
    # sciete rogi dolne
    ch = 26
    r2 = math.sqrt(2)
    d_ch = np.maximum(d_rect, (ch - (X - i) - (350 - i - Y)) / r2)
    d_ch = np.maximum(d_ch, (ch - (w - i - X) - (350 - i - Y)) / r2)
    # grot na srodku dolu: (278,350)-(329,398)-(380,350), pomniejszony o inset
    cx = w / 2
    tip = 398 - i * 1.6
    tri = np.maximum(330 - Y, (Y - (tip - np.abs(X - cx) * 48 / 51)) * 51 / math.hypot(48, 51))
    return np.minimum(d_ch, tri)


def enc_centre(mode='tap'):
    w, h = EC_W, EC_H
    X, Y = P.grid(w, h)
    rng = np.random.default_rng(61)
    tap = None
    if mode == 'tap':
        zones = [(60, 20, w - 60, 130, 0.0),          # tytul FS45 (y 15..60 j.)
                 (90, 150, w - 90, 250, 0.06),        # liczby wojsk FS34 i znak bitwy
                 (70, 290, w - 70, 346, 0.10)]        # porownanie sil 250x16
        tap = tap_layer(w, h, (14, 4, w - 14, 340), ('s47',), 0.12, 0.88, 0.46, 0.30, zones)
    c = P.Canvas(w, h)
    pap = P.parchment(w, h, rng, 1.0, 0.10)
    if tap is not None:
        pap = pap * (1 - tap)
    sh = enc_centre_shape(X, Y)
    c.paint(pap, P.cover(sh))
    e = -sh
    c.paint('#5b3517', np.clip(1 - e / 14, 0, 1) ** 2 * 0.30 * P.cover(sh))
    c.paint('#2e1a0b', np.clip(1 - e / 2.2, 0, 1) * 0.85 * P.cover(sh))
    for (i0, i1, col, a) in ((6, 8.2, INK, 0.92), (10, 11.4, P.lerp(GOLD, GOLD_L, 0.35), 1.0), (13, 13.9, INK, 0.75)):
        ring = P.cover(enc_centre_shape(X, Y, i0)) * (1 - P.cover(enc_centre_shape(X, Y, i1)))
        c.paint(col, ring * a)
    if mode != 'bare':
        P.cord_layer(c, w, 316, 316 + CORD, x0=40, x1=w - 40)
    r = P.rosette_img(19)
    P.place_rosette(c, r, w // 2, 362)
    return c.image()


# ------------------------------------------------------------------ zapis, atlas, manifest, kontrast

def lum(rgbv):
    a = np.asarray(rgbv, np.float32)
    a = np.where(a <= 0.03928, a / 12.92, ((a + 0.055) / 1.055) ** 2.4)
    return a[..., 0] * 0.2126 + a[..., 1] * 0.7152 + a[..., 2] * 0.0722


def contrast(img, box, colour, pct=1.0):
    """Kontrast WCAG koloru napisu wobec tla w prostokacie (percentyl pct jasnosci tla = prawie najgorszy piksel)."""
    a = np.asarray(img.convert('RGBA'), np.float32)[box[1]:box[3], box[0]:box[2]] / 255.0
    a = a[a[..., 3] > 0.98]
    L = np.percentile(lum(a[:, :3]), pct)
    Lt = float(lum(P.rgb(colour)))
    return round(float((max(L, Lt) + 0.05) / (min(L, Lt) + 0.05)), 2)


# kolory napisow przyciemnione wzgledem propozycji z rozpoznania (#2f5f1a, #8a2a1e, #1f5e46, #2e6b22 mialy 3.3-4.4:1 na pergaminie)
TEXT = {'ink': '#4a2e18', 'warn': '#7a1e14', 'pos': '#24491a', 'player': '#174a37', 'ally': '#22501a', 'hover': '#7a1e14'}


def main():
    os.makedirs(OUT, exist_ok=True)
    items = {}

    def put(name, img, game, nine=None, target='', note='', atlas=False):
        img.save(os.path.join(OUT, name + '.png'), optimize=True)
        e = {'file': name + '.png', 'w': img.width, 'h': img.height, 'game_w': game[0], 'game_h': game[1], 'target': target}
        if nine:
            e['nine_slice'] = dict(zip(('left', 'right', 'top', 'bottom'), nine))
        if note:
            e['note'] = note
        if atlas:
            e['_atlas'] = True
        items[name] = (e, img)
        print('  ', name, img.size)

    t_sl = 'SettlementOverlay: TopListPanel dziecko 0 (sprite settlement_info_header) - HideSprite + tlo Slices jako dziecko 0'
    tl = top_left('tap')
    put('top_left', tl, (953, 100), (48, 96, 0, 32), t_sl, 'lewy pas osady: arras + sznur (domyslnie); prawy koniec 96 px wchodzi pod prawy panel; widoczny do 88 j. (y ekranu 82, jak w grze)')
    put('top_left_plain', top_left('plain'), (953, 100), (48, 96, 0, 32), t_sl, 'opcja Cord only')
    put('top_left_bare', top_left('bare'), (953, 100), (48, 96, 0, 32), t_sl, 'opcja None')
    put('top_left_arras_layer', pad_h(fade_x(arras_rgba(top_left_tap())), TL_H), (953, 100), None, 'opcja 21:9: top_left_plain jako tlo + ta warstwa w widzecie ClipContents o stalej proporcji 953x100 (kafel)',
        'arras jako ciemna warstwa alfa (bg*(1-a) + #3a2412*a ~ mnozenie); brzegi wygaszone (lewy 48 px, prawy 150 px)')
    t_tr = 'SettlementOverlay: RightPanel (sprite settlement_parties_characters_header; widzet 956x157 + Extend 11 gry = rysowane 967x168)'
    tr = top_right('tap')
    put('top_right', tr, (967, 168), None, t_tr, 'jeden obraz = prostokat rysowania gry 967x168 (x 953, y -6); okna portretow x = 71 + 137k j., '
        'pas imion bez arrasu (pole 103..148 j. obrazka, 2 linie); widoczny pergamin do 155 j. (y ekranu 149, jak w grze), dalej przezroczysto')
    put('top_right_plain', top_right('plain'), (967, 168), None, t_tr, 'opcja Cord only')
    put('top_right_bare', top_right('bare'), (967, 168), None, t_tr, 'opcja None')
    put('portrait_slot', portrait_slot(), (125, 92), (16, 16, 16, 16),
        'Widget.Sprite slotow army_bar_portrait_slot (6 w osadzie, 2x5 w spotkaniu; w spotkaniu ten sam 9-slice)', atlas=True)
    put('portrait_bg', portrait_bg(), (4, 4), (2, 2, 2, 2), 'PartyBackgroundBrush/CharacterBackgroundBrush (klon GameMenu.Tableau.Background.*; alfa stanow 0.5/0.4/0.3 zostaje)', atlas=True)
    put('strip_chars', strip('chars'), (348, 55), None, 'klon SettlementOverlay.CharacterList.Button -> wlasciwosc CharacterListButtonBrush (sprite parties_characters_group_background)',
        'karmazyn = postacie (zamiast ROT #f76868); kolor pedzla na bialy, stany ColorFactor', atlas=True)
    put('strip_parties', strip('parties'), (348, 55), None, 'klon SettlementOverlay.PartyList.Button -> PartyListButtonBrush', 'atrament = oddzialy (zamiast ROT #595959)', atlas=True)
    put('strip_frame', strip_frame(), (375, 81), None, 'Widget 375x81 w ToggleButton (sprite parties_characters_group_frame)',
        'prawe 348x55 j. przezroczyste; lewe 27 j. = zwoj; sznur na dolnej krawedzi przycisku 53..58 j., widoczne do 59 j. (y ekranu 137, jak w grze)', atlas=True)
    icons = {}
    for name in IG.DRAW:
        w, h, fit = IG.SIZES.get(name, IG.DEFAULT)
        icons[name] = IG.render(name, w, h, 64, fit=fit)
    icons['loyalty_warn'] = IG.render('loyalty', 80, 80, 64, fit=IG.DEFAULT[2], ink=IG.K.WARN)
    icons['garrison_warn'] = IG.render('garrison', 80, 80, 64, fit=IG.DEFAULT[2], ink=IG.K.WARN)
    IG.K.DRAW.setdefault('laurel', IG.K.ICONS['laurel'])
    icons['siege_morale'] = IG.K.render('laurel', 80, 80, 64, fit=IG.DEFAULT[2])
    put('page_arrow', icons.pop('arrow_left'), (39, 49), None,
        'klony EncounterDefenderPageButton / EncounterAttackerPageButton w NextButton (Own); obrazek wskazuje w lewo, HorizontalFlip jak w grze',
        'stany ColorFactor 1.5 / 0.85', atlas=True)
    put('plus_button', icons.pop('plus'), (52, 56), None, 'klon SettlementAddCompanionButton (plus_button)', 'stany Hovered 1.5, Pressed 0.85, Disabled 0.2', atlas=True)
    put('war_icon', icons.pop('war'), (46, 60), None, 'EncounterOverlay WarIcon (opcja)', atlas=True)
    MEAN = dict(IG.MEANING, siege_morale='morale oblezenia (kolumna oblezenia spotkania) - wieniec laurowy jak morale paska')
    TGT = {
        'walls_lvl1': 'SettlementWallsIconBrush (klon, warstwy icon_walls_lvl1/2/3), widget 28x36',
        'walls_lvl2': 'SettlementWallsIconBrush - warstwa lvl2', 'walls_lvl3': 'SettlementWallsIconBrush - warstwa lvl3',
        'shipyard': 'Widget.Sprite Map\\anchor_stroked (kolumna stoczni Naval)', 'garrison': 'Widget.Sprite General\\Icons\\Garrison (kolumna zalogi)',
        'militia': 'General\\Icons\\Militia', 'food': 'General\\Icons\\Food (kolumna zywnosci; takze oblezenie)',
        'prosperity': 'General\\Icons\\Prosperity', 'loyalty': 'General\\Icons\\Morale (kolumna lojalnosci)',
        'security': 'SPGeneral\\MapOverlay\\Settlement\\icon_security', 'crime': 'SPGeneral\\MapOverlay\\Settlement\\icon_crime',
        'siege_morale': 'Morale@2x w kolumnie oblezenia spotkania', 'loyalty_warn': 'lojalnosc - klatka ostrzezenia (bunt)',
        'garrison_warn': 'zaloga - klatka ostrzezenia (brak zalogi)',
    }
    for name, img in icons.items():
        game = (28, 36) if name.startswith('walls') else (40, 40)
        put('icon_' + name, img, game, None, TGT.get(name, ''), MEAN.get(name.replace('_warn', ''), ''), atlas=True)
    put('sep_v', sep_v(), (6, 60), (0, 0, 24, 24), 'separator pionowy (opcja: miedzy kolumna stron a portretami)', atlas=True)
    put('sep_h', sep_h(), (60, 6), (24, 24, 0, 0), 'separator poziomy (opcja)', atlas=True)
    t_eh = 'EncounterOverlay: Widget ze sprite SPGeneral\\MapOverlay\\army_bar (szukac po nazwie); lewa polowa: ten obrazek BEZ HorizontalFlip'
    for side in ('l', 'r'):
        for mode, suf in (('tap', ''), ('plain', '_plain'), ('bare', '_bare')):
            put('enc_half_%s%s' % (side, suf), enc_half(side, mode), (985, 190), (96, 96, 0, 32), t_eh,
                ('atakujacy (lewa)' if side == 'l' else 'obroncy (prawa)') + {'tap': '', 'plain': ' - Cord only', 'bare': ' - None'}[mode])
    t_ec = 'EncounterOverlay: Widget 329x201 sprite SPGeneral\\MapOverlay\\Encounter\\battle_header'
    put('enc_centre', enc_centre('tap'), (329, 201), None, t_ec, 'tytul FS45 y 15, WarIcon y 83, liczby +-65 y 85, porownanie sil y 152..168 - bez arrasu')
    put('enc_centre_plain', enc_centre('plain'), (329, 201), None, t_ec, 'opcja Cord only')
    put('enc_centre_bare', enc_centre('bare'), (329, 201), None, t_ec, 'opcja None')

    # atlas: male elementy w jednym arkuszu 1024 szer. (polki)
    small = [(k, e, im) for k, (e, im) in items.items() if e.pop('_atlas', False)]
    small.sort(key=lambda t: -t[2].height)
    AW, x, y, rowh = 1024, 2, 2, 0
    for k, e, im in small:
        if x + im.width + 2 > AW:
            x, y, rowh = 2, y + rowh + 2, 0
        e['atlas'] = {'x': x, 'y': y, 'w': im.width, 'h': im.height}
        x += im.width + 2
        rowh = max(rowh, im.height)
    AH = 1 << int(math.ceil(math.log2(y + rowh + 2)))
    atlas = Image.new('RGBA', (AW, AH), (0, 0, 0, 0))
    for k, e, im in small:
        atlas.alpha_composite(im, (e['atlas']['x'], e['atlas']['y']))
    atlas.save(os.path.join(OUT, 'atlas.png'), optimize=True)

    # kontrast napisow (WCAG, percentyl 1 tla w strefie napisu)
    C = {}
    C['top_left nazwa (ink)'] = contrast(tl, (216, 40, 760, 150), TEXT['ink'])
    C['top_left wartosci (ink)'] = contrast(tl, (530, 90, 1880, 130), TEXT['ink'])
    C['top_left zmiany + (%s)' % TEXT['pos']] = contrast(tl, (530, 126, 1880, 162), TEXT['pos'])
    C['top_left zmiany - / ostrzezenie (%s)' % TEXT['warn']] = contrast(tl, (530, 90, 1880, 162), TEXT['warn'])
    for k in ('ink', 'player', 'warn', 'ally'):
        C['top_right imiona (%s)' % TEXT[k]] = contrast(tr, (130, 206, 1760, 292), TEXT[k])
    C['top_right "1/2" (ink)'] = contrast(tr, (1780, 198, 1910, 290), TEXT['ink'])
    for side in ('l', 'r'):
        im = items['enc_half_' + side][1]
        xs = EP_X if side == 'r' else [EH_W - x - 250 for x in EP_X]
        C['enc_half_%s imiona (ink)' % side] = min(contrast(im, (x, 212, x + 250, 320), TEXT['ink']) for x in xs)
        C['enc_half_%s imiona (%s)' % (side, TEXT['warn'])] = min(contrast(im, (x, 212, x + 250, 320), TEXT['warn']) for x in xs)
    ec = items['enc_centre'][1]
    C['enc_centre tytul (ink)'] = contrast(ec, (70, 30, EC_W - 70, 120), TEXT['ink'])
    C['enc_centre liczby (ink)'] = contrast(ec, (100, 166, EC_W - 100, 240), TEXT['ink'])
    C['strip_chars tlo vs ink'] = contrast(items['strip_chars'][1], (30, 20, 680, 80), TEXT['ink'])
    for k, v in C.items():
        print('  kontrast %-44s %5.2f %s' % (k, v, 'OK' if v >= 4.5 else 'ZA MALO'))

    man = {
        'name': '1_parchment', 'style': 1, 'png_scale': 2,
        'note': '623p - gorna nakladka (SettlementOverlay / EncounterOverlay) w stylu 1. Rozmiary game_* w jednostkach gry '
                'przy 1920x1080; nine_slice w px PNG (Panel(): l/r x 0.5). Male elementy w atlas.png (prostokaty "atlas"), '
                'duze panele jako osobne pliki. Warianty _plain/_bare = MapBarOrnaments623 Cord only / None.',
        'atlas': {'file': 'atlas.png', 'w': AW, 'h': AH},
        'colours': {
            'text': '#4a2e18', 'text_dark': '#2e1c0e', 'hover': '#7a1e14', 'warning': TEXT['warn'],
            'change_positive': TEXT['pos'], 'change_negative': TEXT['warn'],
            'name_player': TEXT['player'], 'name_enemy': TEXT['warn'], 'name_ally': TEXT['ally'], 'name_neutral': TEXT['ink'],
            'warning_anim': ['#4a2e18', TEXT['warn']], 'warning_text': TEXT['warn'], 'strip_chars': CRIMSON, 'strip_parties': INK_D,
            'gold_dark': '#6e4c16', 'gold': '#b68a32', 'gold_light': '#ecd391',
            'count_on_portrait': '#ecd391',   # liczebnosc NA portrecie (EncounterTextBrush w rogu okna) zostaje jasna - atrament na ciemnym oknie nieczytelny
        },
        'arras': 'Bayeux (domena publiczna, Wikimedia Commons; ../styl1v2/ZRODLA-arras.txt): top_left = s50 las+poslaniec+kary kon, '
                 's57 mur tarcz (zblizenie x3 wzgledem dolu); top_right = s47 podpalany dom + s55 szarza Wilhelma; '
                 'enc_half_l = s55 + s50 (atakujacy), enc_half_r = s57 smierc Harolda (obroncy); enc_centre = slad s47 w rogach',
        'contrast': C,
        'images': {k: e for k, (e, im) in items.items()},
    }
    with open(os.path.join(OUT, 'manifest.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(man, f, indent=1, ensure_ascii=False, sort_keys=True)
    print('wynik:', OUT, len(items), 'obrazkow, atlas', AW, 'x', AH)


if __name__ == '__main__':
    main()
