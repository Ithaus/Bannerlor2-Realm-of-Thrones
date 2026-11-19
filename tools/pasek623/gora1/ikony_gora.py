# -*- coding: utf-8 -*-
"""
623p - ikony gornej nakladki (menu osady / spotkania), styl 1 "Heraldic parchment".

Ta sama rodzina co ikony paska (../styl1v2/ikony.py): drzeworyt atramentem #3B2614, kreskowanie po stronie
oswietlonej (lewa-gora), biale ciecia na szczegoly, cienki jasny brzeg, zloto tylko na monetach.
Rysowane klasa G z ikony.py (uklad 100x100 j., 4x nadprobkowanie), wysrodkowane optycznie (render z ikony.py).

Znaczenia (VM SettlementMenuOverlayVM.Refresh, rozpoznanie.md p. 5):
  walls_lvl1..3  poziom murow (WallsLevel)      - 1 wieza / mur z 2 wiezami / zamek z 3 wiezami
  shipyard       poziom stoczni (Naval)         - kotwica
  garrison       zaloga                          - helm normandzki z nosalem (zolnierz w sluzbie)
  militia        milicja                         - widly i wlocznia skrzyzowane (chlopi pod bronia)
  food           zapas zywnosci miasta           - worek zboza z klosami
  prosperity     dobrobyt (wies: ogniska)        - sakwa z monetami
  loyalty        lojalnosc                       - dlon uniesiona do przysiegi wiernosci
  security       bezpieczenstwo                  - tarcza normandzka (migdalowa) z umbem
  crime          przestepczosc gracza            - kajdany na lancuchu
  war            znak bitwy (WarIcon spotkania)  - skrzyzowane miecze (jak army_icon paska)
"""
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.normpath(os.path.join(HERE, '..', 'styl1v2')))
import ikony as K  # noqa: E402


def _rot(pts, ang, cx, cy):
    c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang))
    return [(cx + (x - cx) * c - (y - cy) * s, cy + (x - cx) * s + (y - cy) * c) for (x, y) in pts]


# ------------------------------------------------------------------ mury

def _tower(g, x0, x1, ytop, ybot, merl=3, slit=True, door=False):
    """Wieza z blankami: korpus, merl zebow, strzelnica, rzedy ciosow (ciecia), kreskowanie z lewej."""
    w = x1 - x0
    mh = max(6.0, w * 0.22)
    body = g.rect(x0, ytop + mh, x1, ybot)
    teeth = []
    n = 2 * merl - 1
    tw = w / n
    for k in range(0, n, 2):
        teeth.append(g.rect(x0 + k * tw, ytop, x0 + (k + 1) * tw, ytop + mh + 1))
    m = g.U(body, *teeth)
    g.ink(m)
    g.hatch(g.I(m, g.rect(x0, ytop - 2, x0 + w * 0.30, ybot)), 90, 2.3)
    g.cutline([(x0 + 1, ytop + mh + 3), (x1 - 1, ytop + mh + 3)], 0.9)
    yy = ytop + mh + 3
    row = 0
    while yy + 9 < ybot:
        yy += 9
        g.cutline([(x0 + w * 0.32, yy), (x1 - 1.5, yy)], 0.7)
        xs = x0 + w * (0.55 if row % 2 else 0.75)
        g.cutline([(xs, yy - 9), (xs, yy)], 0.7)
        row += 1
    if slit:
        sy = ytop + mh + 10
        g.cut(g.rect((x0 + x1) / 2 - 1.8, sy, (x0 + x1) / 2 + 1.8, sy + 12))
    if door:
        cx = (x0 + x1) / 2
        dw = w * 0.22
        g.cut(g.path('M%f %f L%f %f C%f %f %f %f %f %f L%f %f Z' % (cx - dw, ybot, cx - dw, ybot - 10, cx - dw, ybot - 22,
                                                                 cx + dw, ybot - 22, cx + dw, ybot - 10, cx + dw, ybot)))
    return m


def i_walls1(g):
    _tower(g, 30, 70, 10, 92, merl=3, door=True)


def i_walls2(g):
    wall = g.U(g.rect(28, 46, 72, 92), *[g.rect(30 + 9 * k, 40, 35 + 9 * k, 47) for k in range(5)])
    g.ink(wall)
    g.cut(g.path('M42 92 L42 76 C42 64 58 64 58 76 L58 92 Z'))
    for yy in (56, 66):
        g.cutline([(29, yy), (71, yy)], 0.7)
    t1 = g.U(g.rect(6, 22, 32, 92))
    g.knock(g.rect(6, 18, 32, 92), 1.0)
    _tower(g, 6, 32, 18, 92, merl=2)
    g.knock(g.rect(68, 18, 94, 92), 1.0)
    _tower(g, 68, 94, 18, 92, merl=2)
    del t1


def i_walls3(g):
    wall = g.U(g.rect(18, 54, 82, 92))
    g.ink(wall)
    for yy in (64, 74, 84):
        g.cutline([(19, yy), (81, yy)], 0.7)
    g.knock(g.rect(2, 28, 26, 92), 1.0)
    _tower(g, 2, 26, 28, 92, merl=2)
    g.knock(g.rect(74, 28, 98, 92), 1.0)
    _tower(g, 74, 98, 28, 92, merl=2)
    g.knock(g.rect(34, 4, 66, 92), 1.0)
    _tower(g, 34, 66, 4, 92, merl=3, door=True)


# ------------------------------------------------------------------ stocznia: kotwica

def i_anchor(g):
    ring = g.ring(50, 14, 4.2, 9.5)
    shank = g.rect(46, 20, 54, 86)
    stock = g.U(g.rect(28, 26, 72, 33), g.ell(28, 29.5, 4), g.ell(72, 29.5, 4))
    arms = g.sline('M15 58 C17 80 33 91 50 91 C67 91 83 80 85 58', 8.0)
    fl = g.U(g.poly([(6, 64), (15, 46), (24, 64), (15, 60)]), g.poly([(76, 64), (85, 46), (94, 64), (85, 60)]))
    crown = g.ell(50, 88, 7)
    allm = g.U(ring, shank, arms, fl, crown)
    g.ink(allm)
    g.hatch(g.I(g.U(ring, shank), g.rect(45, 0, 49.5, 100)), 90, 2.0)
    g.hatch(g.I(arms, g.rect(0, 70, 40, 100)), 45, 2.3)
    g.knock(stock, 1.0)
    g.ink(stock)
    g.hatch(g.I(stock, g.rect(20, 25, 72, 28.6)), 0, 2.0)
    g.cutline([(50, 36), (50, 82)], 0.8)


# ------------------------------------------------------------------ zaloga: helm z nosalem

def i_nasal_helm(g):
    cone = g.path('M50 6 C34 12 22 32 21 64 L79 64 C78 32 66 12 50 6 Z')
    band = g.path('M16 60 C36 55 64 55 84 60 L84 73 C64 68 36 68 16 73 Z')
    nasal = g.path('M45 66 L55 66 L55 80 C55 84 57 86 57 88 L43 88 C43 86 45 84 45 80 Z')
    allm = g.U(cone, band, nasal)
    g.ink(allm)
    g.hatch(g.I(cone, g.path('M50 4 C40 14 28 34 26 64 L42 64 C42 40 46 18 50 4 Z')), 70, 2.3)
    for (x0, x1) in ((50, 50), (37, 34), (63, 66)):
        g.cutline([(50 if x0 == 50 else x0, 9 if x0 == 50 else 24), (x1, 58)], 0.8)
    g.cutline([(18, 62), (82, 62)], 0.7)
    for x in (22, 30, 38, 62, 70, 78):
        g.cut(g.ell(x, 66.5, 1.6))
    g.cutline([(50, 71), (50, 84)], 0.7)


# ------------------------------------------------------------------ milicja: widly i wlocznia

def i_militia(g):
    # wlocznia: drzewce z lewej-dolu do prawej-gory, liscie grotu
    a1 = -40
    spear_shaft = g.poly(_rot([(46.2, 30), (53.8, 30), (53.8, 104), (46.2, 104)], a1, 50, 52))
    blade = g.path('M50 2 C56 12 57 22 54 32 L46 32 C43 22 44 12 50 2 Z')
    blade = g.poly(_rot([(50, 0), (57, 9), (59, 20), (55, 31), (45, 31), (41, 20), (43, 9)], a1, 50, 52))
    sock = g.poly(_rot([(46, 31), (54, 31), (53, 37), (47, 37)], a1, 50, 52))
    # widly: drzewce z prawej-dolu do lewej-gory, poprzeczka i trzy zeby
    a2 = 40
    fshaft = g.poly(_rot([(46.2, 30), (53.8, 30), (53.8, 104), (46.2, 104)], a2, 50, 52))
    cross = g.poly(_rot([(31, 27), (69, 27), (69, 35), (31, 35)], a2, 50, 52))
    tines = g.U(*[g.poly(_rot([(x - 3.4, 4), (x + 3.4, 4), (x + 3.4, 30), (x - 3.4, 30)], a2, 50, 52)) for x in (34.5, 50, 65.5)],
                *[g.ell(*_rot([(x, 4)], a2, 50, 52)[0], 3.4) for x in (34.5, 50, 65.5)])
    fork = g.U(fshaft, cross, tines)
    g.ink(fork)
    g.cut(g.I(fshaft, g.poly(_rot([(48.6, 36), (49.6, 36), (49.6, 104), (48.6, 104)], a2, 50, 52))))
    spear = g.U(spear_shaft, blade, sock)
    g.knock(spear, 1.3)
    g.ink(spear)
    g.hatch(g.I(g.ero(blade, 0.9), g.poly(_rot([(40, 0), (50, 0), (50, 34), (40, 34)], a1, 50, 52))), 90 + a1, 2.0)
    g.cut(g.line(_rot([(50, 9), (50, 28)], a1, 50, 52), 0.9, 0.8))
    for t in (0.0, 1.0):
        g.cut(g.line(_rot([(47, 33 + 2 * t), (53, 33 + 2 * t)], a1, 50, 52), 0.6, 0.7))


# ------------------------------------------------------------------ zapas zywnosci: worek z klosami

def i_grain_sack(g):
    # klosy zboza wystajace z worka: pekate klosy z ziarnami parami i wasami (osci), lodygi rozchylone
    ears = []
    awns = []
    for (bx, by, tx, ty) in ((45, 40, 30, 14), (50, 40, 50, 9), (55, 40, 70, 14)):
        ang = math.atan2(ty - by, tx - bx)
        ux, uy = math.cos(ang), math.sin(ang)
        hx_, hy_ = bx + (tx - bx) * 0.45, by + (ty - by) * 0.45
        ears.append(g.line([(bx, by), (hx_, hy_)], 2.2, 1.0))
        L = math.hypot(tx - hx_, ty - hy_)
        for k in range(4):
            t = (k + 0.6) / 4.6
            px, py = hx_ + ux * L * t, hy_ + uy * L * t
            for sgn in (-1, 1):
                nx, ny = -uy * sgn, ux * sgn
                cx, cy = px + nx * 3.2 + ux * 1.5, py + ny * 3.2 + uy * 1.5
                ears.append(g.ell(cx, cy, 4.2, 2.8, math.degrees(ang) + sgn * 30))
                awns.append(g.line([(cx, cy), (cx + (ux + nx * 0.8) * 9, cy + (uy + ny * 0.8) * 9)], 0.7, 0.8))
        ears.append(g.ell(tx, ty, 3.4, 2.4, math.degrees(ang)))
        awns.append(g.line([(tx, ty), (tx + ux * 10, ty + uy * 10)], 0.7, 0.8))
    em = g.U(*ears)
    g.ink(em)
    g.ink(g.U(*awns), 0.9)
    sack = g.path('M30 42 C16 54 14 80 22 90 C30 96 70 96 78 90 C86 80 84 54 70 42 Z')
    neck = g.path('M33 30 C40 36 60 36 67 30 L70 44 C60 47 40 47 30 44 Z')
    tie = g.path('M30 41 C40 45 60 45 70 41 L71 47 C60 51 40 51 29 47 Z')
    body = g.U(sack, neck)
    g.knock(body, 1.0)
    g.ink(body)
    g.hatch(g.I(sack, g.path('M30 42 C16 54 14 80 22 90 L36 94 C30 80 30 56 38 44 Z')), 75, 2.3)
    g.knock(tie, 0.8)
    g.ink(tie)
    for x in (36, 44, 52, 60):
        g.cut(g.I(tie, g.line([(x, 49), (x + 5, 42)], 1.0, 0.8)))
    # szew
    g.cutline([(50, 52), (50, 92)], 0.7)
    for y in (58, 66, 74, 82):
        g.cutline([(48, y), (52, y + 2)], 0.6)


# ------------------------------------------------------------------ dobrobyt: sakwa z monetami

def i_purse(g):
    bag = g.path('M30 44 C14 58 14 88 34 92 C44 94 56 94 66 92 C86 88 86 58 70 44 Z')
    ruff = g.path('M32 46 C26 36 28 26 34 22 C38 28 42 22 46 26 C50 20 54 26 56 22 C60 28 66 22 68 26 C72 32 72 40 68 46 Z')
    g.ink(g.U(bag, ruff))
    g.hatch(g.I(bag, g.path('M30 44 C14 58 14 88 34 92 L40 92 C30 80 30 58 40 46 Z')), 80, 2.3)
    for x in (38, 46, 54, 62):
        g.cutline([(x, 28), (x + (50 - x) * 0.15, 42)], 0.7)
    string = g.path('M28 44 C40 50 60 50 72 44 L72 49 C60 55 40 55 28 49 Z')
    g.knock(string, 0.8)
    g.ink(string)
    g.ink(g.U(g.line([(66, 50), (74, 62)], 2.2), g.line([(68, 50), (80, 58)], 2.2), g.ell(70, 50, 3.2)))
    # zlota moneta z pieczecia (dobrobyt = bogactwo osady)
    K._coin_face4(g, 50, 70, 13, knock=True)
    K._coin_face4(g, 30, 84, 10, knock=True)


# ------------------------------------------------------------------ lojalnosc: zlaczone dlonie

def i_hands(g):
    """Dlon uniesiona do przysiegi (wiernosc): otwarta prawa dlon wnetrzem do patrzacego, mankiet rekawa."""
    palm = g.path('M30 52 C30 44 34 40 40 40 L66 40 C70 40 72 44 72 50 L72 66 C72 76 66 82 56 82 L44 82 C36 82 30 76 30 68 Z')
    fingers = []
    for (x, top, w) in ((38, 14, 8.6), (48, 8, 9.0), (58, 11, 8.8), (67, 20, 8.0)):
        fingers.append(g.U(g.rect(x - w / 2, top + w / 2, x + w / 2, 46), g.ell(x, top + w / 2, w / 2)))
    thumb = g.poly(_rot([(26.5, 34), (35.5, 34), (35.5, 64), (26.5, 64)], -32, 31, 62))
    thumb = g.U(thumb, g.ell(*_rot([(31, 34)], -32, 31, 62)[0], 4.5))
    cuff = g.path('M38 80 L64 80 L66 96 L36 96 Z')
    hand = g.U(palm, thumb, *fingers)
    g.ink(hand)
    g.hatch(g.I(palm, g.rect(0, 0, 36, 100)), 90, 2.1)
    g.hatch(g.I(thumb, g.rect(0, 0, 100, 100)) * 0 + g.I(g.ero(thumb, 1.2), g.rect(0, 0, 27, 100)), 90, 2.1)
    for (x, y0) in ((43, 30), (53, 26), (62.5, 30)):
        g.cutline([(x, y0), (x, 47)], 0.9)
    g.cutline([(40, 58), (52, 54), (64, 58)], 0.8)
    g.cutline([(38, 66), (48, 72)], 0.7)
    g.knock(cuff, 1.0)
    g.ink(cuff)
    g.cutline([(37.5, 86), (64.5, 86)], 0.8)
    for x in (43, 51, 59):
        g.cut(g.ell(x, 91, 1.4))


# ------------------------------------------------------------------ bezpieczenstwo: tarcza normandzka

def i_kite(g):
    sh = g.path('M50 4 C68 4 82 10 84 22 C84 52 68 78 50 97 C32 78 16 52 16 22 C18 10 32 4 50 4 Z')
    g.ink(sh)
    inner = g.path('M50 10 C65 10 77 15 78 24 C78 50 64 72 50 88 C36 72 22 50 22 24 C23 15 35 10 50 10 Z')
    g.hatch(g.I(inner, g.rect(0, 0, 50, 100)), 90, 2.3)
    g.cut(g.D(g.dil(inner, 0.7), inner))
    # krzyz z okuc od umba
    arms = g.U(g.rect(47.5, 10, 52.5, 86), g.rect(22, 29.5, 78, 34.5))
    g.cut(g.I(g.dil(arms, 0.8), inner))
    g.ink(g.I(arms, inner))
    for (x, y) in ((50, 16), (50, 50), (50, 66), (28, 32), (72, 32)):
        g.cut(g.ell(x, y, 1.6))
    boss = g.ell(50, 32, 8)
    g.knock(boss, 1.0)
    g.ink(boss)
    g.cut(g.ring(50, 32, 4.4, 5.6))
    g.hatch(g.I(boss, g.rect(40, 22, 50, 42)), 45, 1.9)


# ------------------------------------------------------------------ przestepczosc: kajdany

def i_shackles(g):
    for cx in (28, 72):
        cuff = g.D(g.ell(cx, 68, 20, 17), g.ell(cx, 68, 12.5, 9.5))
        g.knock(cuff, 1.0)
        g.ink(cuff)
        g.hatch(g.I(cuff, g.rect(cx - 22, 48, cx - 4, 90)), 45, 2.2)
        g.cut(g.line([(cx - 19, 68), (cx - 12, 68)], 1.0, 0.8))     # zawias
        g.cut(g.ell(cx + 16, 60, 1.6))
    # lancuch: ogniwa luk nad kajdanami
    pts = [(36, 52), (42, 36), (50, 30), (58, 36), (64, 52)]
    for k, (x, y) in enumerate(pts):
        nx, ny = pts[min(k + 1, len(pts) - 1)]
        px, py = pts[max(k - 1, 0)]
        ang = math.degrees(math.atan2(ny - py, nx - px))
        if k % 2 == 0:
            m = g.D(g.ell(x, y, 8, 5.4, ang), g.ell(x, y, 4.4, 2.0, ang))
        else:
            m = g.ell(x, y, 8, 3.0, ang)
        g.knock(m, 0.9)
        g.ink(m)
        if k % 2 == 1:
            c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang))
            g.cut(g.line([(x - 5 * c, y - 5 * s), (x + 5 * c, y + 5 * s)], 0.9, 0.8))


# ------------------------------------------------------------------ strzalka strony, plus

def i_arrow_left(g):
    """Grot strzaly w lewo (strona listy): szeroki grot z zadziorami i krotkie drzewce z lotkami."""
    head = g.poly([(4, 50), (46, 14), (40, 40), (40, 60), (46, 86)])
    shaft = g.rect(38, 44, 84, 56)
    fl = g.U(g.poly([(70, 44), (84, 26), (96, 26), (86, 44)]), g.poly([(70, 56), (84, 74), (96, 74), (86, 56)]))
    allm = g.U(head, shaft, fl)
    g.ink(allm)
    g.hatch(g.I(head, g.poly([(4, 50), (46, 14), (40, 40), (40, 50)])), 0, 2.2)
    g.cutline([(10, 50), (38, 50)], 0.9)
    g.cutline([(44, 50), (82, 50)], 0.7)
    for k in range(3):
        g.cutline([(76 + 5 * k, 42), (84 + 5 * k, 30)], 0.6)
        g.cutline([(76 + 5 * k, 58), (84 + 5 * k, 70)], 0.6)


def i_plus(g):
    """Przycisk dodania: roundel z pergaminu w podwojnym otoku, krzyz atramentem."""
    disc = g.ell(50, 50, 46)
    g.inkcol(disc, '#efe0b8')
    g.ink(g.ring(50, 50, 42, 46))
    g.inkcol(g.ring(50, 50, 38.6, 41.2), '#b68a32')
    g.ink(g.ring(50, 50, 36.4, 38.0))
    cross = g.U(g.rect(44, 20, 56, 80), g.rect(20, 44, 80, 56))
    g.ink(cross)
    g.hatch(g.I(cross, g.U(g.rect(20, 44, 80, 49.5), g.rect(44, 20, 49.5, 80))), 45, 2.0)
    for (x, y) in ((50, 20), (50, 80), (20, 50), (80, 50)):
        g.ink(g.ell(x, y, 7.5) * g.I(g.ell(x, y, 7.5), cross + g.ell(x, y, 7.5)))
    shade = g.D(g.ell(50, 50, 36.4), g.ell(47, 47, 36.4))
    g._paint(K.hx('#4a2e18')[:3], shade * 0.25)


DRAW = {
    'walls_lvl1': i_walls1, 'walls_lvl2': i_walls2, 'walls_lvl3': i_walls3,
    'shipyard': i_anchor, 'garrison': i_nasal_helm, 'militia': i_militia, 'food': i_grain_sack,
    'prosperity': i_purse, 'loyalty': i_hands, 'security': i_kite, 'crime': i_shackles,
    'war': K.i_swords, 'arrow_left': i_arrow_left, 'plus': i_plus,
}
MEANING = {
    'walls_lvl1': 'poziom murow 1 (WallsLevel) - jedna wieza', 'walls_lvl2': 'poziom murow 2 - mur z dwiema wiezami',
    'walls_lvl3': 'poziom murow 3 - zamek z trzema wiezami', 'shipyard': 'poziom stoczni (ShipyardLbl) - kotwica',
    'garrison': 'zaloga (GarrisonLbl) - helm normandzki z nosalem', 'militia': 'milicja (MilitasLbl) - widly i wlocznia',
    'food': 'zapas zywnosci miasta (RemainingFoodText) - worek zboza z klosami',
    'prosperity': 'dobrobyt / ogniska (ProsperityLbl) - sakwa ze zlotymi monetami',
    'loyalty': 'lojalnosc (LoyaltyLbl) - dlon uniesiona do przysiegi wiernosci', 'security': 'bezpieczenstwo (SecurityLbl) - tarcza normandzka z umbem',
    'crime': 'przestepczosc gracza (CrimeLbl) - kajdany', 'war': 'znak bitwy (WarIcon) - skrzyzowane miecze',
    'arrow_left': 'strzalka strony listy (NextButton)', 'plus': 'dodaj towarzysza (+)',
}


def render(name, w, h, glyph, fit=None, **kw):
    K.DRAW[name] = DRAW[name]
    K.GOLD_OK.add('prosperity')
    K.GOLD_OK.add('war')
    return K.render(name, w, h, glyph, fit=fit, **kw)


# rozmiary (px PNG = 2x jednostek gry) i dopasowanie znaku (wysokosc, max szerokosc)
SIZES = {
    'walls_lvl1': (56, 72, (60, 44)), 'walls_lvl2': (56, 72, (52, 52)), 'walls_lvl3': (56, 72, (58, 52)),
    'war': (92, 120, (84, 88)), 'arrow_left': (78, 98, (60, 62)), 'plus': (104, 112, (92, 92)),
}
DEFAULT = (80, 80, (60, 66))


def make_all():
    out = {}
    for name in DRAW:
        w, h, fit = SIZES.get(name, DEFAULT)
        out[name] = render(name, w, h, 64, fit=fit)
        if name not in ('plus',):
            out[name + '_warn'] = render(name, w, h, 64, fit=fit, ink=K.WARN) if name in ('garrison', 'loyalty') else None
    return {k: v for k, v in out.items() if v is not None}


if __name__ == '__main__':
    from PIL import Image
    imgs = make_all()
    W = sum(i.width * 2 + 20 for i in imgs.values()) + 20
    sheet = K.parchment(W, 280)
    x = 20
    for k, im in imgs.items():
        z = im.resize((im.width * 2, im.height * 2), Image.LANCZOS)
        sheet.alpha_composite(z, (x, 20))
        x += z.width + 20
    p = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, 'ikony-gora-test.png')
    sheet.convert('RGB').save(p)
    print(p)
