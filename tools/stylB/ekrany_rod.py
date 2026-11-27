# -*- coding: utf-8 -*-
"""
299r3/299r4 - grafika EKRANU RODU i KUZNI w stylu B (paczka s624-rod-kuznia, usterki R2-41..R2-46): nisza lukowa za postacia, ornamenty naglowkow,
medaliony (poziom rodu, herb przy tytule, korona partii), mosiezny pasek renomy, wyrozniony wiersz Finance, ramka Stags/Expected, sloty Assignees,
pole wyboru i lista rozwijana B, karty ciemnej skory z mosiezna ramka (okienka kuzni), studnia listy, przyciski kuzni (mosiadz, glowny w zelazie,
wyrazny nieaktywny), okno podgladu broni (gladkie tlo z winieta w ramie), punktor mosiezny, karta "Village works", rama herbu.

Materialy (zelazo, mosiadz, pergamin, skora, wosk) z tools/stylB/postacB/postacB.py (import - te same funkcje, ta sama paleta; ten skrypt NIC tam
nie zmienia). Wynik: Armoury/Images/Ekrany624/6_leather_iron/rod/  atlas.png + manifest.json (+ niche.png) - ten sam ksztalt manifestu co postacB
(atlas {x,y,w,h}, game_w/game_h, nine_slice w px PNG, "file"). PNG = 2x jednostek gry (4K). Kod: ScreenSkin624.Clan.cs / .Forge.cs ("rod/...").

Uzycie (z katalogu repo):  python -I tools/stylB/ekrany_rod.py
"""
import hashlib
import importlib.util
import json
import os
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
OUT = os.path.join(ROOT, 'Armoury', 'Images', 'Ekrany624', '6_leather_iron', 'rod')

_spec = importlib.util.spec_from_file_location('postacB_mat', os.path.join(HERE, 'postacB', 'postacB.py'))
P = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(P)

Canvas, blur, m_rect, m_ellipse, m_poly, m_chamfer = P.Canvas, P.blur, P.m_rect, P.m_ellipse, P.m_poly, P.m_chamfer
shadow, iron_obj, brass_obj, rivet, lit, hexc, shrink = P.shadow, P.iron_obj, P.brass_obj, P.rivet, P.lit, P.hexc, P.shrink
tex_parch, tex_leather, tex_wax, tex_brass_smooth, noise = P.tex_parch, P.tex_leather, P.tex_wax, P.tex_brass_smooth, P.noise
BRASS_LO, BRASS_HI, INK = P.BRASS_LO, P.BRASS_HI, P.INK


# ------------------------------------------------------------------ rod

def niche(seed):
    """Nisza lukowa za postacia: wnetrze ciemny gradient (cieplejszy srodek nizej, winieta), luk polokragly, rama kutego zelaza 12 j. z mosiezna
    listwa 2 j. po wewnetrznej, zwornik z mosieznym nitem. 9 wycinkow: gora 160 j. (luk), boki 20 j., dol 20 j."""
    W, H = 600, 1000
    c = Canvas(W, H)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx, top, spring = W / 2.0, 8.0, 300.0
    R = cx - 8

    def inside(off):
        r = R - off
        arch = ((xx - cx) ** 2 + (yy - spring) ** 2 <= r * r) & (yy < spring)
        body = (yy >= spring) & (xx >= 8 + off) & (xx <= W - 8 - off) & (yy <= H - 8 - off)
        return (arch | body).astype(np.float32)

    outer = blur(inside(0), 0.8)
    band_in = blur(inside(24), 0.8)
    strip_in = blur(inside(28), 0.8)
    shadow(c, outer, 0, 6, 8, 0.55)
    # wnetrze: gradient
    u, v = xx / W, yy / H
    base, warm = hexc('#20170f'), hexc('#6a5238')
    d = np.sqrt(((u - 0.5) / 0.70) ** 2 + ((v - 0.45) / 0.75) ** 2)
    glow = np.clip(1 - d, 0, 1) ** 1.1
    t = base[None, None] + (warm - base)[None, None] * glow[..., None]
    t = t * (1 + noise(H, W, 40, seed, 3)[..., None] * 0.035)
    c.paint(np.clip(t, 0, 1), strip_in)
    c.paint('#000000', blur(np.clip(1 - strip_in, 0, 1), 14) * strip_in * 0.55)
    iron_obj(c, np.clip(outer - band_in, 0, 1), seed + 1, 5, base='#2a2622')
    brass_obj(c, np.clip(band_in - strip_in, 0, 1), seed + 2, 2)
    ks = m_poly(W, H, [(cx - 20, top - 2), (cx + 20, top - 2), (cx + 13, top + 44), (cx - 13, top + 44)])
    shadow(c, ks, 2, 3, 3, 0.6)
    iron_obj(c, ks, seed + 3, 4, base='#3a3631')
    rivet(c, cx, top + 20, 10, 'brass', seed + 4)
    for y in (420, 700):
        rivet(c, 20, y, 8, 'iron', seed + y)
        rivet(c, W - 20, y, 8, 'iron', seed + y + 1)
    return c


def orn(seed):
    """Ornament naglowka (* TRAITS *): mosiezny romb 7 j. z krotka kreska (lewa wersja: kreska z lewej)."""
    W, H = 56, 24
    c = Canvas(W, H)
    rule = m_rect(W, H, 0, 11, 34, 13, 0)
    c.paint('#8a6a30', rule * 0.9)
    D = m_poly(W, H, [(44, 3), (53, 12), (44, 21), (35, 12)])
    shadow(c, D, 1, 1, 1, 0.5)
    brass_obj(c, D, seed, 2)
    return c


def medal(D, seed, enamel='#6a140e', emblem=None):
    """Medalion: mosiezna obrecz, emalia (czerwien laku), opcjonalnie godlo (tarcza herbowa / korona) w mosiadzu."""
    c = Canvas(D, D)
    A = m_ellipse(D, D, 2, 2, D - 2, D - 2)
    shadow(c, A, 0, 2, 2, 0.6)
    brass_obj(c, A, seed, max(2, D * 0.05))
    m = max(4, int(D * 0.13))
    inner = m_ellipse(D, D, m, m, D - m, D - m)
    t = lit(tex_wax(D, D, seed, enamel), inner, D * 0.06, -1.0, 0.35, 0.45)
    c.paint(t, inner)
    c.paint('#000000', blur(np.clip(1 - inner, 0, 1), D * 0.05) * inner * 0.55)
    if emblem == 'shield':
        x0, x1, y0, y1 = D * 0.33, D * 0.67, D * 0.28, D * 0.74
        cxm = D / 2
        S = m_poly(D, D, [(x0, y0), (x1, y0), (x1, y0 + (y1 - y0) * 0.5), (cxm, y1), (x0, y0 + (y1 - y0) * 0.5)])
        shadow(c, S, 1, 1, 1, 0.5)
        brass_obj(c, S, seed + 5, 2)
        bar = m_rect(D, D, cxm - D * 0.025, y0 + 2, cxm + D * 0.025, y1 - 4, 0)
        c.paint('#5e160e', bar * S * 0.8)
        bar2 = m_rect(D, D, x0 + 2, y0 + (y1 - y0) * 0.33, x1 - 2, y0 + (y1 - y0) * 0.33 + D * 0.05, 0)
        c.paint('#5e160e', bar2 * S * 0.8)
    return c


def medal_iron(D, seed):
    """Maly medalion pod korone (Assignees): zelazo z mosiezna obwodka, ciemny srodek."""
    c = Canvas(D, D)
    A = m_ellipse(D, D, 2, 2, D - 2, D - 2)
    shadow(c, A, 0, 2, 2, 0.5)
    brass_obj(c, A, seed, 2)
    inner = m_ellipse(D, D, 5, 5, D - 5, D - 5)
    iron_obj(c, inner, seed + 1, 3, base='#2c2622', rim=False)
    return c


def groove(seed):
    W, H = 480, 28
    c = Canvas(W, H)
    A = m_rect(W, H, 2, 2, W - 2, H - 2, 6)
    shadow(c, A, 0, 1, 1, 0.5)
    iron_obj(c, A, seed, 3, base='#24201c', rim=False)
    hole = m_rect(W, H, 6, 7, W - 6, H - 7, 3)
    c.paint('#120b06', hole)
    c.paint('#000000', blur(np.clip(1 - hole, 0, 1), 2) * hole * 0.6)
    return c


def hl_row(seed):
    """Wyrozniony wiersz (Daily Change): ciemniejszy pergamin, mosiezna listwa z lewej 3 j., cienka linia atramentu."""
    W, H = 96, 64
    c = Canvas(W, H)
    A = m_rect(W, H, 0, 0, W, H, 2)
    c.paint(tex_parch(W, H, seed, '#97784c', 0.5), A * 0.82)   # recenzja: przygaszone (bylo #a8875a 0.92 - za jasne)
    bar = m_rect(W, H, 0, 0, 6, H, 0)
    brass_obj(c, bar, seed + 1, 2)
    rim = np.clip(A - m_rect(W, H, 1, 1, W - 1, H - 1, 1), 0, 1)
    c.paint('#3a2410', rim * 0.55)
    return c


def box(seed):
    """Ramka atramentu 1,5 j. (Stags/Expected), srodek przezroczysty."""
    S = 48
    c = Canvas(S, S)
    A = m_rect(S, S, 1, 1, S - 1, S - 1, 2)
    c.paint('#2a1a0c', np.clip(A - m_rect(S, S, 4, 4, S - 4, S - 4, 0), 0, 1) * 0.85)
    c.paint('#f0dcb0', np.clip(m_rect(S, S, 4, 4, S - 4, S - 4, 0) - m_rect(S, S, 5, 5, S - 5, S - 5, 0), 0, 1) * 0.35)
    return c


def slot(seed):
    """Slot Assignees: pergamin wglebiony (pod portretem)."""
    S = 64
    c = Canvas(S, S)
    A = m_rect(S, S, 0, 0, S, S, 2)
    c.paint(tex_parch(S, S, seed, '#b39463', 0.5), A)
    c.paint('#2a1a0c', blur(np.clip(1 - m_rect(S, S, 4, 4, S - 4, S - 4, 2), 0, 1), 3) * A * 0.55)
    return c


def slot_rim(seed):
    """Rama slotu: mosiadz 2 j. (4 px), cien wewnetrzny, srodek przezroczysty."""
    S = 64
    c = Canvas(S, S)
    A = m_rect(S, S, 0, 0, S, S, 2)
    hole = m_rect(S, S, 4, 4, S - 4, S - 4, 1)
    ring = np.clip(A - hole, 0, 1)
    brass_obj(c, ring, seed, 2)
    c.paint('#000000', np.clip(hole - shrink(hole, 3), 0, 1) * 0.35)
    return c


def chk(seed, st='n'):
    """Pole wyboru: pergamin w mosieznej obreczy. st: n zwykle, h najechane (cieplejszy pergamin, jasniejsza obrecz), d nieaktywne (szare)."""
    S = 80
    c = Canvas(S, S)
    A = m_rect(S, S, 6, 6, S - 6, S - 6, 4)
    shadow(c, A, 0, 2, 2, 0.5)
    ring = np.clip(A - m_rect(S, S, 11, 11, S - 11, S - 11, 2), 0, 1)
    brass_obj(c, ring, seed, 2)
    if st == 'h':
        c.paint('#ffe7a0', ring * 0.30)
    well = m_rect(S, S, 11, 11, S - 11, S - 11, 2)
    c.paint(tex_parch(S, S, seed + 1, {'n': '#c4a36c', 'h': '#d8b97c', 'd': '#9a8f7c'}[st], 0.5), well)
    c.paint('#2a1a0c', blur(np.clip(1 - well, 0, 1), 3) * well * 0.55)
    if st == 'd':
        c.paint('#5a5248', A * 0.35)
    return c


def tick(seed):
    S = 80
    c = Canvas(S, S)
    T = m_poly(S, S, [(20, 40), (28, 32), (36, 44), (58, 18), (66, 26), (36, 58)])
    shadow(c, T, 1, 1, 1, 0.3)
    c.paint('#24180c', T)
    return c


def field(seed, hover=False):
    """Pole listy rozwijanej (Store Outputs, Extravagance): pergamin wglebiony, mosiezna obwodka 2 j."""
    W, H = 120, 72
    c = Canvas(W, H)
    A = m_rect(W, H, 2, 2, W - 2, H - 2, 4)
    shadow(c, A, 0, 2, 2, 0.45)
    brass_obj(c, np.clip(A - m_rect(W, H, 6, 6, W - 6, H - 6, 2), 0, 1), seed, 2)
    well = m_rect(W, H, 6, 6, W - 6, H - 6, 2)
    c.paint(tex_parch(W, H, seed + 1, '#d2b37c' if hover else '#c4a36c', 0.5), well)
    c.paint('#2a1a0c', blur(np.clip(1 - well, 0, 1), 3) * well * 0.5)
    return c


def inset(seed):
    """Karta na pergaminie (Village works): ciemniejszy pergamin, cienka mosiezna linia, cien wewnetrzny."""
    S = 96
    c = Canvas(S, S)
    A = m_rect(S, S, 0, 0, S, S, 3)
    c.paint(tex_parch(S, S, seed, '#bb9a63', 0.5), A)
    c.paint('#8a6a30', np.clip(A - m_rect(S, S, 2, 2, S - 2, S - 2, 2), 0, 1) * 0.9)
    c.paint('#2a1a0c', blur(np.clip(1 - m_rect(S, S, 3, 3, S - 3, S - 3, 2), 0, 1), 4) * A * 0.35)
    return c


def banner_frame(seed):
    """Rama herbu rodu (u gory ekranu): zelazo 6 j. z mosiezna listwa i nitami w rogach, srodek przezroczysty."""
    W, H = 240, 360
    c = Canvas(W, H)
    A = m_rect(W, H, 4, 4, W - 4, H - 4, 4)
    hole = m_rect(W, H, 18, 18, W - 18, H - 18, 2)
    shadow(c, A, 0, 4, 5, 0.55)
    iron_obj(c, np.clip(A - hole, 0, 1), seed, 4)
    brass_obj(c, np.clip(m_rect(W, H, 15, 15, W - 15, H - 15, 2) - hole, 0, 1), seed + 1, 1.5)
    for x, y in ((11, 11), (W - 11, 11), (11, H - 11), (W - 11, H - 11)):
        rivet(c, x, y, 8, 'brass', seed + x + y)
    return c


def m_shield(W, H, x0, y0, w, h):
    """299r4 (R3-60): maska tarczy (heater): gora prosta z zaokraglonymi rogami, boki proste do 52% wysokosci, dol lukami do ostrza."""
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    u = (xx + 0.5 - x0) / w
    v = (yy + 0.5 - y0) / h
    k = 0.52
    t = np.clip((v - k) / (1 - k), 0, 1)
    hw = np.where(v < k, 0.5, 0.5 * np.sqrt(np.clip(1 - t ** 1.6, 0, 1)))
    inside = (np.abs(u - 0.5) <= hw) & (v >= 0) & (v <= 1)
    m = inside.astype(np.float32)
    # rogi u gory zaokraglone (promien 6% szerokosci)
    r = 0.06
    for cx in (r, 1 - r):
        corner = (v < r) & (np.abs(u - cx) > 0) & (((u < r) & (cx == r)) | ((u > 1 - r) & (cx != r)))
        d = np.sqrt(((u - cx) * w) ** 2 + ((v - r) * h) ** 2)
        m = np.where(corner & (d > r * w), 0.0, m)
    return blur(m, 0.7)


def shield(seed):
    """299r4 (R3-60): maska herbu rodu - biala tarcza (alfa = ksztalt); tekstura herbu z gry nakladana w kodzie (MaskedTextureWidget)."""
    W, H = 210, 252
    c = Canvas(W, H)
    c.paint('#ffffff', m_shield(W, H, 0, 0, W, H))
    return c


def shield_frame(seed):
    """299r4 (R3-60): rama tarczy herbu: kute zelazo 7 j. z mosiezna listwa 1,5 j. po wewnetrznej i nitami w rogach; srodek przezroczysty
    (otwor = maska tarczy 105x126 j. przesunieta o 8 j. - rama zachodzi 1 j. na brzeg herbu)."""
    W, H = 242, 284
    c = Canvas(W, H)
    pad = 16
    outer = m_shield(W, H, 2, 2, W - 4, H - 4)
    hole = m_shield(W, H, pad + 2, pad + 2, W - 2 * pad - 4, H - 2 * pad - 4)
    strip = m_shield(W, H, pad - 2, pad - 2, W - 2 * pad + 4, H - 2 * pad + 4)
    shadow(c, outer, 0, 4, 5, 0.55)
    iron_obj(c, np.clip(outer - strip, 0, 1), seed, 4)
    brass_obj(c, np.clip(strip - hole, 0, 1), seed + 1, 1.5)
    for x, y in ((13, 13), (W - 13, 13)):
        rivet(c, x, y, 9, 'brass', seed + x + y)
    rivet(c, W / 2.0, H - 12, 8, 'brass', seed + 7)
    return c


# ------------------------------------------------------------------ kuznia

def card(state, seed):
    """Karta okienek kuzni (zlecenia, kowale, historia, szablony): ciemna skora, mosiezna ramka 2 j. 3 j. od brzegu."""
    S = 96
    c = Canvas(S, S)
    A = m_rect(S, S, 0, 0, S, S, 4)
    base = {'n': '#3a2619', 'h': '#4a3120', 's': '#4e3422'}[state]
    c.paint(lit(tex_leather(S, S, seed, base), A, 4, 1.0, 0.25, 0.35), A)
    c.paint(base, A * 0.65)   # srodek prawie gladki: 9 wycinkow rozciaga srodek kafla (smugi faktury na wysokiej karcie)
    c.paint('#000000', np.clip(A - m_rect(S, S, 1, 1, S - 1, S - 1, 3), 0, 1) * 0.8)
    ring = np.clip(m_rect(S, S, 6, 6, S - 6, S - 6, 3) - m_rect(S, S, 10, 10, S - 10, S - 10, 2), 0, 1)
    brass_obj(c, ring, seed + 1, 1.5, dim=1.15 if state == 's' else (1.0 if state == 'h' else 0.85))
    if state == 's':
        c.paint('#f2dc9a', blur(np.clip(m_rect(S, S, 10, 10, S - 10, S - 10, 2) - shrink(m_rect(S, S, 10, 10, S - 10, S - 10, 2), 6), 0, 1), 2) * 0.18)
    return c


def well(seed):
    """Studnia listy w okienku (zamiast scrollable_field_9): ciemniejsza skora wglebiona, mosiezna linia 1 j."""
    S = 96
    c = Canvas(S, S)
    A = m_rect(S, S, 0, 0, S, S, 3)
    c.paint(tex_leather(S, S, seed, '#241710'), A)
    c.paint('#241710', A * 0.65)
    c.paint('#8a6a30', np.clip(A - m_rect(S, S, 2, 2, S - 2, S - 2, 2), 0, 1) * 0.85)
    c.paint('#000000', blur(np.clip(1 - m_rect(S, S, 3, 3, S - 3, S - 3, 2), 0, 1), 7) * A * 0.55)
    return c


def fbtn(state, seed):
    """Przycisk kuzni (Orders/Free Build, typ broni, warianty): mosiezna tabliczka z nitami mosieznymi (bez czarnych kropek)."""
    W, H = 240, 64
    c = Canvas(W, H)
    A = m_chamfer(W, H, 2, 3, W - 2, H - 3, 10)
    shadow(c, A, 0, 2, 3, 0.5)
    dim = {'n': 0.95, 'h': 1.1, 'p': 0.82, 'd': 0.55}[state]
    brass_obj(c, A, seed, 3, dim=dim)
    inner = m_chamfer(W, H, 8, 9, W - 8, H - 9, 7)
    c.paint(tex_brass_smooth(W, H, seed + 1) * dim, inner * 0.6)
    c.paint(BRASS_LO, np.clip(inner - shrink(inner, 2), 0, 1) * 0.7)
    for x in (16, W - 16):
        rivet(c, x, H / 2, 7, 'brass', seed + x)
    if state == 'd':
        g = c.rgb.mean(-1, keepdims=True)
        c.rgb = c.rgb * 0.45 + g * 0.55
    return c


def act(state, seed):
    """Glowny przycisk kuzni (FORGE/SMELT/REFINE/CRAFT) i Done: mosiadz w ramie zelaza; nieaktywny - samo ciemne zelazo z wglebieniem skory
    (wyraznie inny niz aktywny, napis jasny wyblakly)."""
    W, H = 580, 104
    c = Canvas(W, H)
    A = m_chamfer(W, H, 4, 6, W - 4, H - 6, 22)
    shadow(c, A, 0, 4, 5, 0.6)
    iron_obj(c, A, seed, 5, base='#24211e' if state != 'd' else '#1c1a18')
    inner = m_chamfer(W, H, 14, 16, W - 14, H - 16, 16)
    if state == 'd':
        c.paint(tex_leather(W, H, seed + 3, '#2a1c13'), inner)
        c.paint('#000000', blur(np.clip(1 - inner, 0, 1), 6) * inner * 0.6)
    else:
        dim = {'n': 1.0, 'h': 1.1, 'p': 0.86}[state]
        t = lit(tex_brass_smooth(W, H, seed), inner, 6, 1.0, 0.45, 0.45) * dim
        c.paint(np.clip(t, 0, 1), inner)
        c.paint(BRASS_LO, np.clip(inner - shrink(inner, 4), 0, 1) * 0.7)
    for x in (34, W - 34):
        rivet(c, x, H / 2, 9, 'brass' if state != 'd' else 'iron', seed + x)
    return c


def main_btn(state, seed):
    """299r4 (R3-10/R3-62/R3-63): przycisk GLOWNY B (glowny przycisk kuzni, Done okienek): plyta kutego zelaza, mosiezny rant 3 j. wewnatrz
    zelaznej krawedzi, mosiezne nity; napis jasny #ead6a2 (kod). Nieaktywny: samo zelazo (rant zelazny, bez mosiadzu), ciemniej."""
    W, H = 580, 104
    c = Canvas(W, H)
    A = m_chamfer(W, H, 4, 6, W - 4, H - 6, 22)
    shadow(c, A, 0, 4, 5, 0.6)
    base = {'n': '#34302b', 'h': '#403a33', 'p': '#29261f', 'd': '#22201d'}[state]
    iron_obj(c, A, seed, 5, base=base)
    rim_o = m_chamfer(W, H, 10, 12, W - 10, H - 12, 18)
    rim_i = m_chamfer(W, H, 16, 18, W - 16, H - 18, 14)
    if state == 'd':
        iron_obj(c, np.clip(rim_o - rim_i, 0, 1), seed + 2, 2, base='#2c2925', rim=False)
    else:
        dim = {'n': 1.0, 'h': 1.15, 'p': 0.85}[state]
        brass_obj(c, np.clip(rim_o - rim_i, 0, 1), seed + 2, 2, dim=dim)
    c.paint('#000000', blur(np.clip(1 - rim_i, 0, 1), 5) * rim_i * 0.35)
    for x in (34, W - 34):
        rivet(c, x, H / 2, 9, 'brass' if state != 'd' else 'iron', seed + x)
    return c


def sec_btn(state, seed):
    """299r4 (R3-10/R3-63): przycisk WTORNY B (Cancel okienek kuzni): gladka ciemna skora, mosiezny rant 2 j.; napis jasny #ead6a2 (kod)."""
    W, H = 240, 64
    c = Canvas(W, H)
    A = m_chamfer(W, H, 2, 3, W - 2, H - 3, 10)
    shadow(c, A, 0, 2, 3, 0.5)
    dim = {'n': 1.0, 'h': 1.15, 'p': 0.85, 'd': 0.7}[state]
    brass_obj(c, A, seed, 2, dim=dim if state != 'd' else 0.6)
    inner = m_chamfer(W, H, 6, 7, W - 6, H - 7, 8)
    c.paint(np.clip(tex_leather(W, H, seed + 3, '#3a2619') * dim, 0, 1), inner)
    c.paint('#000000', blur(np.clip(1 - inner, 0, 1), 3) * inner * 0.4)
    if state == 'd':
        g = c.rgb.mean(-1, keepdims=True)
        c.rgb = c.rgb * 0.5 + g * 0.5
    return c


def view(seed):
    """Okno podgladu broni: gladkie cieple tlo z winieta, rama zelaza 6 j. z mosiezna listwa 1 j. (9 wycinkow 32 j.)."""
    S = 256
    c = Canvas(S, S)
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    d = np.sqrt(((xx / S - 0.5) / 0.55) ** 2 + ((yy / S - 0.5) / 0.55) ** 2)
    base, warm = hexc('#140e09'), hexc('#4a3a28')
    t = base[None, None] + (warm - base)[None, None] * (np.clip(1 - d, 0, 1) ** 1.3)[..., None]
    A = m_rect(S, S, 0, 0, S, S, 3)
    c.paint(np.clip(t, 0, 1), A)
    band = np.clip(A - m_rect(S, S, 12, 12, S - 12, S - 12, 0), 0, 1)
    iron_obj(c, band, seed, 4)
    brass_obj(c, np.clip(m_rect(S, S, 12, 12, S - 12, S - 12, 0) - m_rect(S, S, 14, 14, S - 14, S - 14, 0), 0, 1), seed + 1, 1)
    c.paint('#000000', blur(np.clip(1 - m_rect(S, S, 14, 14, S - 14, S - 14, 0), 0, 1), 8) * m_rect(S, S, 14, 14, S - 14, S - 14, 0) * 0.5)
    return c


def dot(seed):
    S = 16
    c = Canvas(S, S)
    A = m_ellipse(S, S, 3, 3, S - 3, S - 3)
    shadow(c, A, 0, 1, 1, 0.5)
    brass_obj(c, A, seed, 1.5)
    return c


def bar_well(seed):
    """Loze paska trudnosci kuzni: matowe zelazo, wglebienie; wypelnienie kolorem z kodu (#3f6b2a matowa zielen)."""
    W, H = 64, 128
    c = Canvas(W, H)
    A = m_rect(W, H, 2, 2, W - 2, H - 2, 8)
    shadow(c, A, 0, 2, 3, 0.5)
    iron_obj(c, A, seed, 4, base='#2a2622', vertical=True)
    hole = m_rect(W, H, 12, 12, W - 12, H - 12, 4)
    c.paint('#120b06', hole)
    brass_obj(c, np.clip(m_rect(W, H, 10, 10, W - 10, H - 10, 5) - hole, 0, 1), seed + 1, 1)
    return c


# ------------------------------------------------------------------ 299r5 (R4-60..R4-63)

def fade_dark(seed):
    """299r5 (R4-63): zanik 24 j. u dolu listy w studni okienka kuzni - kolor studni (rod/well), alfa 0 -> 0,95 (zamiast twardego ciecia)."""
    W, H = 96, 48
    c = Canvas(W, H)
    yy = np.mgrid[0:H, 0:W][0].astype(np.float32) / (H - 1)
    a = np.clip(yy, 0, 1) ** 1.3 * 0.95
    c.paint(tex_leather(W, H, seed, '#241710'), a)
    c.paint('#241710', a * 0.65)
    return c


def act_band(seed):
    """299r5 (R4-62): pas akcji okna wyniku pod podgladem broni - kute zelazo z mosiezna listwa 2 j. u gory (Done na pasie, nie na modelu)."""
    W, H = 128, 96
    c = Canvas(W, H)
    A = m_rect(W, H, 0, 0, W, H, 2)
    iron_obj(c, A, seed, 2)
    c.paint('#1c140d', A * 0.35)
    top = m_rect(W, H, 0, 0, W, 4, 0)
    c.paint('#8a6a30', top * 0.95)
    c.paint('#d9b464', m_rect(W, H, 0, 0, W, 1.5, 0) * 0.6)
    c.paint('#000000', blur(m_rect(W, H, 0, 4, W, 12, 0), 3) * A * 0.45)
    return c


def back_btn(state, seed):
    """299r5 (R4-62): przycisk powrotu kuzni (zamiast kamiennego naroznika ROT ucietego na krawedzi ekranu) - przycisk wtorny B (skora + mosiezny
    rant 2 j.) z mosiezna strzalka w lewo; 64 x 50 j."""
    W, H = 128, 100
    c = Canvas(W, H)
    A = m_chamfer(W, H, 2, 3, W - 2, H - 3, 10)
    shadow(c, A, 0, 2, 3, 0.5)
    dim = {'n': 1.0, 'h': 1.15, 'p': 0.85}[state]
    brass_obj(c, A, seed, 2, dim=dim)
    inner = m_chamfer(W, H, 6, 7, W - 6, H - 7, 8)
    c.paint(np.clip(tex_leather(W, H, seed + 3, '#3a2619') * dim, 0, 1), inner)
    c.paint('#000000', blur(np.clip(1 - inner, 0, 1), 3) * inner * 0.4)
    cx, cy = W * 0.5, H * 0.5
    head = m_poly(W, H, [(cx - 30, cy), (cx - 6, cy - 20), (cx - 6, cy + 20)])
    shaft = m_rect(W, H, cx - 8, cy - 6, cx + 30, cy + 6, 2)
    arrow = np.clip(head + shaft, 0, 1)
    shadow(c, arrow, 0, 2, 2, 0.55)
    brass_obj(c, arrow, seed + 5, 1.5, dim=dim)
    return c


# ------------------------------------------------------------------ atlas i manifest

def main():
    sys.stdout.reconfigure(encoding='utf-8')
    os.makedirs(OUT, exist_ok=True)
    images, meta, files = {}, {}, {}

    def add(name, c, game, desc, ns=None):
        im = c.image() if isinstance(c, Canvas) else Image.fromarray(np.clip(c * 255 + 0.5, 0, 255).astype(np.uint8), 'RGBA')
        images[name] = im
        meta[name] = {'game_w': game[0], 'game_h': game[1], 'desc': desc}
        if ns:
            meta[name]['nine_slice'] = ns

    def add_file(name, c, game, desc, ns=None):
        im = c.image()
        fn = name + '.png'
        im.save(os.path.join(OUT, fn), optimize=True)
        files[name] = fn
        meta[name] = {'file': fn, 'game_w': game[0], 'game_h': game[1], 'desc': desc}
        if ns:
            meta[name]['nine_slice'] = ns

    def n9(s):
        return {'left': s, 'right': s, 'top': s, 'bottom': s}

    add_file('niche', niche(201), (300, 500), 'nisza lukowa za postacia (gradient + rama zelaza z mosiezna listwa)',
             {'left': 40, 'right': 40, 'top': 320, 'bottom': 40})
    add('orn', orn(202), (28, 12), 'ornament naglowka: mosiezny romb z kreska (lewy; prawy = odbicie w kodzie przez orn_r)')
    add('orn_r', np.ascontiguousarray(orn(202).rgba()[:, ::-1]), (28, 12), 'ornament naglowka prawy')
    add('plate', P.plate_from_src(), (200, 34), 'mosiezna tabliczka (CLAN TIER, LEADER, tytuly paneli)', {'left': 40, 'right': 40})
    add('title', P.plate_from_src(104), (306, 52), 'mosiezna tabliczka nazwy rodu', {'left': 62, 'right': 62})
    add('medal', medal(64, 203), (32, 32), 'medalion poziomu rodu (mosiadz + czerwony lak)')
    add('medal_herb', medal(112, 204, enamel='#3a1410'), (56, 56), 'medalion herbu przy nazwie rodu - pusta ciemna emalia, herb rodu klonem z gry (kod)')
    add('medal_s', medal_iron(48, 205), (24, 24), 'maly medalion pod korone (Assignees, lider partii)')
    add('groove', groove(206), (240, 14), 'loze paska renomy (zelazo, wglebienie)', {'left': 16, 'right': 16})
    add('fill', P.fill_brass(64, 20, 207), (32, 10), 'wypelnienie paska renomy - mosiadz')
    add('hl', hl_row(208), (48, 32), 'wyrozniony wiersz Finance (Daily Change)', {'left': 16, 'right': 8, 'top': 8, 'bottom': 8})
    add('box', box(209), (24, 24), 'ramka atramentu Stags/Expected', n9(12))
    add('slot', slot(210), (32, 32), 'slot Assignees - pergamin wglebiony', n9(12))
    add('slot_rim', slot_rim(211), (32, 32), 'slot Assignees - rama mosiezna 2 j.', n9(12))
    add('chk', chk(212), (40, 40), 'pole wyboru B (pergamin w mosiadzu)')
    add('chk_h', chk(212, 'h'), (40, 40), 'pole wyboru B - najechane')
    add('chk_d', chk(212, 'd'), (40, 40), 'pole wyboru B - nieaktywne')
    add('tick', tick(213), (40, 40), 'znacznik pola wyboru (atrament)')
    add('field', field(214), (60, 36), 'pole listy rozwijanej B', n9(20))
    add('field_h', field(214, True), (60, 36), 'pole listy rozwijanej B - hover', n9(20))
    add('inset', inset(215), (48, 48), 'karta na pergaminie (Village works)', n9(24))
    add('banner_frame', banner_frame(216), (120, 180), 'rama herbu rodu', {'left': 40, 'right': 40, 'top': 40, 'bottom': 40})
    add('shield', shield(217), (105, 126), '299r4: maska herbu rodu - tarcza (warstwa Default pedzla MaskedTextureWidget)')
    add('shield_frame', shield_frame(218), (121, 142), '299r4: rama tarczy herbu (zelazo, mosiezna listwa, nity)')
    for st, sfx in (('n', ''), ('h', '_h'), ('s', '_s')):
        add('card' + sfx, card(st, 220), (48, 48), 'karta okienka kuzni ' + st, n9(24))
    add('well', well(221), (48, 48), 'studnia listy okienka kuzni', n9(24))
    for st, sfx in (('n', ''), ('h', '_h'), ('p', '_p'), ('d', '_d')):
        add('fbtn' + sfx, fbtn(st, 222), (120, 32), 'przycisk kuzni (mosiadz) ' + st, {'left': 36, 'right': 36})
        add('act' + sfx, act(st, 223), (290, 52), 'glowny przycisk kuzni / Done ' + st, {'left': 48, 'right': 48})
    add('view', view(224), (128, 128), 'okno podgladu broni: tlo z winieta w ramie', n9(64))
    for st, sfx in (('n', ''), ('h', '_h'), ('p', '_p'), ('d', '_d')):
        add('main' + sfx, main_btn(st, 227), (290, 52), '299r4: przycisk glowny B (zelazo + mosiezny rant 3 j.) ' + st, {'left': 48, 'right': 48})
        add('sec' + sfx, sec_btn(st, 228), (120, 32), '299r4: przycisk wtorny B (ciemna skora + mosiezny rant 2 j.) ' + st, {'left': 36, 'right': 36})
    add('dot', dot(225), (8, 8), 'punktor mosiezny')
    add('bar_well', bar_well(226), (32, 64), 'loze paska trudnosci kuzni (matowe zelazo)', {'left': 16, 'right': 16, 'top': 16, 'bottom': 16})
    add('fade_dark', fade_dark(229), (48, 24), '299r5 (R4-63): zanik 24 j. u dolu listy w studni okienka kuzni', {'left': 8, 'right': 8})
    add('act_band', act_band(230), (64, 48), '299r5 (R4-62): pas akcji okna wyniku (zelazo, mosiezna listwa u gory)', {'left': 16, 'right': 16, 'top': 12, 'bottom': 8})
    for st, sfx in (('n', ''), ('h', '_h'), ('p', '_p')):
        add('back' + sfx, back_btn(st, 231), (64, 50), '299r5 (R4-62): przycisk powrotu kuzni (skora, mosiezny rant i strzalka) ' + st)

    best = None
    for aw in (1024, 1280, 1536, 2048):
        if max(im.width for im in images.values()) > aw:
            continue
        pos_, ah_ = P.pack(list(images.items()), aw)
        if best is None or aw * ah_ < best[0] * best[2]:
            best = (aw, pos_, ah_)
    aw, pos, ah = best
    atlas = Image.new('RGBA', (aw, ah), (0, 0, 0, 0))
    for n, im in images.items():
        atlas.paste(im, pos[n])
        meta[n]['atlas'] = {'x': pos[n][0], 'y': pos[n][1], 'w': im.width, 'h': im.height}
    atlas.save(os.path.join(OUT, 'atlas.png'), optimize=True)
    man = {'version': '299r5-rod', 'atlas': {'file': 'atlas.png', 'w': aw, 'h': ah}, 'images': meta,
           'colours': {'head': '#6b4a2a', 'ochre': '#c9a04e', 'diff': '#3f6b2a', 'on_iron': '#e6d2a0', 'on_iron_off': '#a8987a'}}
    with open(os.path.join(OUT, 'manifest.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(man, f, indent=1, sort_keys=True)
    # kontrola: dysk C zeruje pliki - kazdy PNG otwarty ponownie, niepusty, z niezerowa alfa
    for fn in ['atlas.png'] + list(files.values()):
        p = os.path.join(OUT, fn)
        im = Image.open(p)
        im.load()
        a = np.asarray(im.convert('RGBA'))
        assert a[..., 3].max() > 0, fn + ' pusty'
        print(fn, im.size, im.mode, os.path.getsize(p), 'B', hashlib.sha1(open(p, 'rb').read()).hexdigest()[:10])
    used = sum(im.width * im.height for im in images.values())
    print('obrazkow w atlasie:', len(images), 'atlas', aw, 'x', ah, 'zajete %.0f%%' % (100.0 * used / (aw * ah)))


if __name__ == '__main__':
    main()
