# -*- coding: utf-8 -*-
"""
623 v2 - podglady paska stylu 1 (warianty A/B/C) na prawdziwym zrzucie z gry 4K.

Baza: raport618-pasek623-off-*.png (pasek gry), na nim nowe panele/przyciski/tarcza/ikony z pasek623v2/1_parchment
w miejscach, w ktorych MapBarSkin623 rysuje styl 1 (zmierzone na zrzucie raport618-pasek623-1-*.png: panele, sloty,
przyciski Army/Fleet/Ledger/Camp, tarcza, zbiorka armii; ikony - prostokat atramentu starej ikony -> skala i polozenie).
Napisy i liczby gry skopiowane ze zrzutu stylu 1 (odjete stare tlo -> alfa + kolor atramentu, nalozone na nowe tlo).
Ozdobniki wedlug orn.json (jednostki gry x2 = piksele 4K).
v4: uklad 623k (srodek 472 j., Army/Fleet -226..-162, Ledger/Camp +162..+226, nawigacja od 10 j., SpeedX 53/77/105/141, data
DateX -100 czcionka 15) - napisy przeniesione (relayout). Warianty: A = arras z Bayeux w tle + sznur, B = A + choragwie,
C = sam sznur (orn/panel_*_plain.png).

Uzycie: python -I podglad.py
"""
import json
import os
import sys

import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import panele as P  # noqa: E402  (tylko funkcje: three_slice, nine, compose, layout)

NEW = os.path.join(HERE, '1_parchment')
ORN = os.path.join(NEW, 'orn')
OLD = P.SRC
SHOTS = P.SHOTS
H, W = 2160, 3840
DCX, DCY = 1920, 2096   # srodek tarczy na zrzucie stylu 1 (obwodka 1846-1994)


def rgba(path):
    return Image.open(path).convert('RGBA')


def newp(name):
    return rgba(os.path.join(NEW, name + '.png'))


def oldp(name):
    return rgba(os.path.join(OLD, name + '.png'))


def newest(prefix):
    fs = sorted(f for f in os.listdir(SHOTS) if f.startswith(prefix))
    return os.path.join(SHOTS, fs[-1])


# ------------------------------------------------------------------ zrzuty
SHOT1 = newest('raport618-pasek623-1-')
SHOTOFF = newest('raport618-pasek623-off-')
s1 = Image.open(SHOT1).convert('RGBA')
off = Image.open(SHOTOFF).convert('RGBA')
A1 = np.asarray(s1, np.float32)[..., :3]
AO = np.asarray(off, np.float32)[..., :3]
LUM1 = A1.mean(axis=2)

# stare tlo stylu 1 bez ikon i napisow (te same wymiary co nowe - kontrakt manifestu)
oldpanels = {k: oldp(k) for k in ('panel_left', 'panel_centre', 'panel_right')}
old_slots = {sw: oldp('navslot_%d_normal' % sw) for sw in (34, 76, 90)}
recon_old = P.compose(s1, oldpanels, old_slots, oldp('btn_launch_normal'), None)
B1 = np.asarray(recon_old, np.float32)[..., :3]

# stary uklad (zrzut stylu 1) - tylko do wyciecia napisow; nowy uklad 623k (MapBarSkin623 41ad8aa3) - do skladania podgladu
Lo, Co, Ro, SLOTS_OLD, LAUNCH_OLD = P.layout(None, None)
L, C, R, SLOTS, LAUNCH = P.layout_new()
SPEED_X = {'pause': 53, 'play': 77, 'fast': 105, 'faster': 141}    # MapBarSkin623.SpeedX (j. gry od srodka tarczy)
LABEL_SRC = {'Army': (1563, 1990, 1690, 2042), 'Fleet': (1698, 1990, 1825, 2042),      # napisy przyciskow 619 ze zrzutu
             'Ledger': (2015, 1990, 2140, 2042), 'Camp': (2150, 1990, 2275, 2042)}     # bez stylu (czysty atrament na jasnym)
DATE_OLD = (1530, 2058, 1820, 2142)    # data na zrzucie stylu 1 (DateX -122, czcionka 17)
DATE_NEW_CX, DATE_K = 1920 - 200, 15.0 / 17.0   # 623k: DateX -100, czcionka 15

# zbiorka armii (MapGatherArmyButton) - zmierzone na zrzucie stylu 1
ARMY_BG = (3652, 1851, 196, 170)      # x, y, w, h (9-slice army_bg, dol schowany pod prawym panelem)
ARMY_FRONT = (3708, 1902, 150, 110)   # przycisk (9-slice army_front_normal, prawy brzeg poza ekranem)

# ------------------------------------------------------------------ ikony: (plik, prostokat szukania atramentu)
ICONS = [
    ('nav_escape_menu', (8, 2065, 62, 2150)),
    ('nav_character_developer', (100, 2065, 200, 2150)),
    ('nav_inventory', (255, 2065, 355, 2150)),
    ('nav_manage_fleet', (405, 2065, 515, 2150)),
    ('nav_party', (565, 2065, 670, 2150)),
    ('nav_quest', (720, 2065, 820, 2150)),
    ('nav_clan', (875, 2065, 980, 2150)),
    ('nav_kingdom', (1045, 2065, 1150, 2150)),
    ('info_gold', (2490, 2010, 2565, 2085)),
    ('info_speed', (2655, 2010, 2735, 2085)),
    ('info_ship_health', (2810, 2010, 2880, 2085)),
    ('info_hit_points', (2985, 2010, 3060, 2085)),
    ('info_troops', (3155, 2010, 3230, 2085)),
    ('info_food', (3325, 2010, 3375, 2085)),
    ('info_morale', (3475, 2010, 3545, 2085)),
    ('info_piety', (3630, 2010, 3700, 2085)),
    ('extend_arrow', (3770, 2015, 3830, 2070)),
    ('info_influence', (2615, 2090, 2670, 2165)),
    ('info_view_distance', (2765, 2090, 2835, 2160)),
    ('info_troop_wage', (2930, 2090, 2985, 2160)),
    ('info_armoury_horses', (3100, 2090, 3155, 2160)),
    ('info_armoury_pack', (3320, 2090, 3395, 2160)),
    ('info_armoury_weapons', (3510, 2090, 3575, 2160)),
    ('speed_play', (2090, 2070, 2130, 2125)),
    ('speed_fast', (2150, 2070, 2205, 2125)),
    ('speed_faster', (2230, 2070, 2290, 2125)),
]


def alpha_bbox(im, thr=60):
    a = np.asarray(im, np.uint8)[..., 3]
    ys, xs = np.nonzero(a > thr)
    return xs.min(), ys.min(), xs.max() + 1, ys.max() + 1


def ink_bbox(box, thr=118, use_diff=True):
    x0, y0, x1, y1 = box
    m = LUM1[y0:y1, x0:x1] < thr
    if use_diff:   # tylko piksele, ktore rozni od starego tla (bez ramek slotow)
        m &= np.abs(A1[y0:y1, x0:x1] - B1[y0:y1, x0:x1]).max(axis=2) > 30
    ys, xs = np.nonzero(m)
    if len(xs) < 8:
        return None
    return xs.min() + x0, ys.min() + y0, xs.max() + 1 + x0, ys.max() + 1 + y0


def place_icons():
    """[(nazwa, x, y, skala, prostokat_wymazania)] - polozenie plotna ikony na ekranie."""
    out = []
    for name, box in ICONS:
        ib = ink_bbox(box)
        o = oldp(name)
        if name == 'extend_arrow':   # gra rysuje strzalke odwrocona (zwiniety pasek: w dol) - jak na zrzucie
            o = o.rotate(180)
        ob = alpha_bbox(o)
        ow, oh = ob[2] - ob[0], ob[3] - ob[1]
        iw, ih = ib[2] - ib[0], ib[3] - ib[1]
        s = 1.0   # zmierzona skala starych ikon 0.96-1.01: PNG 2x = 4K 1:1
        cx = (ib[0] + ib[2]) / 2 - (ob[0] + ob[2]) / 2 * s
        cy = (ib[1] + ib[3]) / 2 - (ob[1] + ob[3]) / 2 * s
        if name.startswith('nav_'):
            # srodek slotu (szerokosc slotu w j. gry = polowa w px) - plotno 120x80, gora 2068 (zmierzone)
            k = [n for n, _ in ICONS].index(name)
            sx, sw = SLOTS[k]
            ox, osw = SLOTS_OLD[k]
            cx, cy = sx + sw - o.width / 2, 2068.0
            ib = (ox + 6, 2072, ox + 2 * osw - 6, 2142)      # wymazanie starej ikony (stare miejsce)
        if name.startswith('speed_'):
            cx = 1920 + 2 * SPEED_X[name[6:]] - newp(name).width / 2
        out.append((name, cx, cy, s, ib))
    # pauza (wybrana - jasna, slabo widoczna na pergaminie): odstep SpeedX 66 -> 95 j. = 58 px od play
    play = [o for o in out if o[0] == 'speed_play'][0]
    out.append(('speed_pause_selected', 1920 + 2 * SPEED_X['pause'] - newp('speed_pause_selected').width / 2, play[2] + 1, play[3],
                (play[4][0] - 70, play[4][1] - 4, play[4][0] - 20, play[4][3] + 4)))
    # ikona zbiorki armii (miecze) - przycieta dolem przez panel: skala z szerokosci
    ib = ink_bbox((3755, 1915, 3825, 1958), use_diff=False)
    o = oldp('army_icon')
    ob = alpha_bbox(o)
    out.append(('army_icon', (ib[0] + ib[2]) / 2 - (ob[0] + ob[2]) / 2, ib[1] - ob[1], 1.0, ib))
    return out


def scaled(im, s):
    if abs(s - 1) < 0.02:
        return im
    return im.resize((max(1, round(im.width * s)), max(1, round(im.height * s))), Image.LANCZOS)


def put(base, im, x, y):
    """alpha_composite z ujemnym/poza ekranem polozeniem."""
    x, y = int(round(x)), int(round(y))
    x0, y0 = max(0, x), max(0, y)
    x1, y1 = min(base.width, x + im.width), min(base.height, y + im.height)
    if x1 <= x0 or y1 <= y0:
        return
    base.alpha_composite(im.crop((x0 - x, y0 - y, x1 - x, y1 - y)), (x0, y0))


# ------------------------------------------------------------------ warstwa napisow (ze zrzutu stylu 1)

def text_layer(icon_boxes):
    d = np.abs(A1 - B1).max(axis=2)
    lb = B1.mean(axis=2)
    a = np.clip((lb - LUM1) / np.maximum(lb - 40.0, 30.0), 0, 1)
    # czerwien ostrzezenia (93%) - jasniejsza od atramentu: alfa takze z nasycenia
    red = np.clip((A1[..., 0] - A1[..., 2] - (B1[..., 0] - B1[..., 2])) / 60.0, 0, 1)
    a = np.maximum(a, red * (A1[..., 1] < B1[..., 1] - 25))
    m = (d > 16).astype(np.uint8) * 255
    m = np.asarray(Image.fromarray(m).filter(ImageFilter.MaxFilter(5)), np.float32) / 255
    a = a * m
    # tylko obszar paska (panele), bez ikon, bez tarczy, bez zbiorki armii
    keep = np.zeros((H, W), bool)
    keep[H - Lo['h'] + 8:, Lo['x']:Lo['x'] + Lo['w']] = True
    keep[H - Co['h'] + 10:, Co['x']:Co['x'] + Co['w']] = True
    keep[H - 196 + 10:, R['x']:W] = True
    for (x0, y0, x1, y1) in icon_boxes:
        keep[max(0, y0 - 6):y1 + 6, max(0, x0 - 6):x1 + 6] = False
    Yg, Xg = np.mgrid[0:H, 0:W]
    keep &= np.hypot(Xg - DCX, Yg - DCY) > 80
    keep[1840:2000, 3640:] = False
    a = np.where(keep, a, 0)
    a = np.where(a < 0.10, 0, a)
    # kolor premnozony: s = b(1-a) + ink*a  ->  ink*a = s - b(1-a)
    prem = A1 - B1 * (1 - a[..., None])
    prem = np.where(a[..., None] > 0, np.clip(prem, 0, 255), 0)
    return relayout(a, prem)


def relayout(a, prem):
    """623k: napisy przeniesione do nowego ukladu - data (DateX -100, czcionka 15), Army/Fleet/Ledger/Camp na nowe przyciski
    (napisy ze zrzutu bez stylu: na starym zrzucie stylu 1 Ledger i Camp byly schowane pod prawym panelem)."""
    a, prem = a.copy(), prem.copy()
    # stare napisy przyciskow 619 (Army/Fleet, ucinki Le/C) - wymazane
    for (x, y) in LAUNCH_OLD:
        a[y - 2:y + 56, x - 2:x + 130] = 0
        prem[y - 2:y + 56, x - 2:x + 130] = 0
    # data: wyciecie, zmniejszenie 15/17, nowy srodek
    x0, y0, x1, y1 = DATE_OLD
    da, dp = a[y0:y1, x0:x1].copy(), prem[y0:y1, x0:x1].copy()
    a[y0:y1, x0:x1] = 0
    prem[y0:y1, x0:x1] = 0
    w2, h2 = int(round((x1 - x0) * DATE_K)), int(round((y1 - y0) * DATE_K))

    def rs(m):
        return np.asarray(Image.fromarray(np.ascontiguousarray(m.astype(np.float32)), 'F').resize((w2, h2), Image.LANCZOS))
    nx, ny = int(round(DATE_NEW_CX - w2 / 2)), int(round((y0 + y1) / 2 - h2 / 2))
    a[ny:ny + h2, nx:nx + w2] = np.clip(rs(da), 0, 1)
    for i in range(3):
        prem[ny:ny + h2, nx:nx + w2, i] = np.clip(rs(dp[..., i]), 0, 255)
    # napisy przyciskow ze zrzutu bez stylu: atrament na jasnym polu (wnetrze ramki), kolor launch_text
    ink = np.array([0x4a, 0x2e, 0x18], np.float32)
    for (bx, by), lab in zip(LAUNCH, ('Army', 'Fleet', 'Ledger', 'Camp')):
        sx0, sy0, sx1, sy1 = LABEL_SRC[lab]
        sub = AO[sy0 + 6:sy1 - 6, sx0 + 6:sx1 - 6].mean(axis=2)
        bg = np.percentile(sub, 90)
        la = np.clip((bg - sub) / max(bg - 50.0, 30.0), 0, 1)
        la = np.where(la < 0.08, 0, la)
        ys, xs = np.nonzero(la > 0.3)
        la = la[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
        hh, ww = la.shape
        tx, ty = int(round(bx + 64 - ww / 2)), int(round(by + 27 - hh / 2))
        a[ty:ty + hh, tx:tx + ww] = np.maximum(a[ty:ty + hh, tx:tx + ww], la)
        prem[ty:ty + hh, tx:tx + ww] = ink[None, None, :] * a[ty:ty + hh, tx:tx + ww, None]
    return a, prem


# ------------------------------------------------------------------ scena

def compose_variant(variant, places, ta, tprem):
    base = off.copy()
    # gdzie pasek gry wystaje poza nasze panele, a styl 1 pokazuje tam mape - mapa ze zrzutu stylu 1
    cover = Image.new('L', (W, H), 0)
    cov = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    cov = P.compose(cov, oldpanels, old_slots, oldp('btn_launch_normal'), None)
    put(cov, P.nine(oldp('army_bg'), (32, 32, 32, 32), *ARMY_BG[2:]), ARMY_BG[0], ARMY_BG[1])
    ca = np.asarray(cov.getchannel('A').filter(ImageFilter.MaxFilter(9)), np.uint8)   # v4: z zapasem - bez krawedzi starego panelu
    diff = np.abs(A1 - AO).max(axis=2) > 10
    use1 = diff & (ca < 10)
    use1 = np.asarray(Image.fromarray((use1 * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(3)), bool)
    b = np.asarray(base, np.uint8).copy()
    b[use1, :3] = np.asarray(s1, np.uint8)[use1, :3]
    base = Image.fromarray(b, 'RGBA')

    spec = json.load(open(os.path.join(ORN, 'orn.json'), encoding='utf-8'))['pieces']
    orn = spec
    o = {k: rgba(os.path.join(ORN, v['file'])) for k, v in orn.items()}

    if variant == 'C':
        panels = {k: rgba(os.path.join(ORN, k + '_plain.png')) for k in ('panel_left', 'panel_centre', 'panel_right')}
    else:
        panels = {k: newp(k) for k in ('panel_left', 'panel_centre', 'panel_right')}

    # zbiorka armii (pod prawym panelem)
    put(base, P.nine(newp('army_bg'), (32, 32, 32, 32), *ARMY_BG[2:]), ARMY_BG[0], ARMY_BG[1])
    put(base, P.nine(newp('army_front_normal'), (26, 20, 26, 20), *ARMY_FRONT[2:]), ARMY_FRONT[0], ARMY_FRONT[1])
    for (name, x, y, s, ib) in places:
        if name == 'army_icon':
            put(base, scaled(newp(name), s), x, y)

    # srodek, przyciski Army/Fleet/Ledger/Camp, lewy panel ze slotami, prawy panel (kolejnosc jak w panele.compose)
    base.alpha_composite(P.three_slice(panels['panel_centre'], 72, 72, C['w'], C['h']), (C['x'], H - C['h']))
    for (x, y) in LAUNCH:
        base.alpha_composite(P.nine(newp('btn_launch_normal'), (26, 20, 26, 20), 128, 54), (x, y))
    base.alpha_composite(P.three_slice(panels['panel_left'], 24, 48, L['w'], L['h']), (L['x'], H - L['h']))
    for (x, sw) in SLOTS:
        base.alpha_composite(newp('navslot_%d_normal' % sw), (x, H - L['h'] + 26))
    base.alpha_composite(P.three_slice(panels['panel_right'], 48, 24, R['w'], 200), (R['x'], H - 200))

    # tarcza: obraz dnia/nocy gry (otwor) + nowa obwodka
    sc = np.asarray(base, np.float32)
    Yg, Xg = np.mgrid[0:H, 0:W]
    rr = np.hypot(Xg - DCX, Yg - DCY)
    hole = np.clip((57 - rr) / 2, 0, 1)[..., None]
    sc[..., :3] = sc[..., :3] * (1 - hole) + A1 * hole
    # napisy
    sc[..., :3] = sc[..., :3] * (1 - ta[..., None]) + tprem
    base = Image.fromarray(np.clip(sc, 0, 255).astype(np.uint8), 'RGBA')
    ring = newp('dial_ring')
    put(base, ring, DCX - ring.width / 2, DCY - ring.height / 2)

    # ikony (bez miecza zbiorki - juz pod panelem)
    for (name, x, y, s, ib) in places:
        if name != 'army_icon':
            ic = newp(name)
            if name == 'extend_arrow':
                ic = ic.rotate(180)
            put(base, scaled(ic, s), x, y)

    # ozdobniki nad panelami
    if variant == 'B':
        for k in ('pennant_left', 'pennant_right'):
            put(base, o[k], *P.orn_xy(spec[k], o[k]))
    return base.convert('RGB')


def main():
    places = place_icons()
    for p in places:
        print('%-24s x=%7.1f y=%7.1f s=%.3f ink=%s' % (p[0], p[1], p[2], p[3], p[4]))
    ta, tprem = text_layer([p[4] for p in places])
    for v in ('A', 'B', 'C'):
        im = compose_variant(v, places, ta, tprem)
        im.save(os.path.join(HERE, 'podglad-%s.png' % v), optimize=True)
        im.crop((0, H - 300, W, H)).save(os.path.join(HERE, 'podglad-%s-dol.png' % v), optimize=True)
        z = im.crop((C['x'] - 80, H - 300, C['x'] + C['w'] + 80, H))
        z.resize((z.width * 2, z.height * 2), Image.LANCZOS).save(os.path.join(HERE, 'podglad-%s-srodek.png' % v), optimize=True)
        print('zapisano', v)


if __name__ == '__main__':
    main()
