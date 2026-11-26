# -*- coding: utf-8 -*-
"""
624 - WSPOLNA grafika ekranow gry w stylu 623 (pergamin heraldyczny, arras z Bayeux, zloty sznur, atrament).

Wynik: Armoury/Images/Ekrany624/1_parchment/  atlas.png + screen_linen.png + top_arras.png + manifest.json
       (kontrakt C#: ScreenSkinAssets624 w Armoury/src/ScreenSkin624.Assets.cs).
PNG = 2x jednostek gry (render do 4K), sznur w zrodle >= 6 px (3 jednostki).

Wpisy manifestu:
  images.<nazwa>.atlas {x,y,w,h}  - wycinek atlasu; game_w/game_h - rozmiar w grze (jednostki 1920x1080)
  images.<nazwa>.file             - osobny PNG (duze tla: screen_linen, top_arras)
  images.<nazwa>.nine_slice       - {left,right,top,bottom} w px PNG: 3 wycinki (tylko left/right) albo 9 wycinkow
  images.<nazwa>.fill             - (9 wycinkow) nazwa obrazka srodka (osobna tekstura pergaminu, rozciagana bez szwu)
  colours                         - paleta Ink624 (C#: ScreenSkin624.Ink624)

Zrodla (tylko odczyt, w repo): Images/Card5/card5_tip_paper.png, Images/Pasek623/1_parchment (atlas: ikony drzeworytu),
  Images/Gora623/1_parchment (top_left_arras_layer.png - arras z Bayeux juz wyciety; atlas: sep_h, sep_v, portrait_slot,
  portrait_bg, page_arrow). Funkcje rysowania: ../pasek623/styl1v2/panele.py (pergamin, sznur, rozeta, tabliczka).
Uzycie (z katalogu repo):  python -I tools/ekrany624/rysuj_wspolne624.py
Wszystko z ziarna - ten sam wynik przy kazdym uruchomieniu. Zadania ekranow dokladaja wlasne wycinki w podfolderach
(Images/Ekrany624/1_parchment/<ekran>/ - atlas.png + manifest.json tego samego ksztaltu, generator tools/ekrany624/<ekran>.py).
"""
import json
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..'))
sys.path.insert(0, os.path.join(REPO, 'tools', 'pasek623', 'styl1v2'))
import panele as P   # noqa: E402

IMG = os.path.join(REPO, 'Armoury', 'Images')
OUT = os.path.join(IMG, 'Ekrany624', '1_parchment')

# paleta Ink624 (plan 624, pkt 0.5)
PAL = {
    'ink': '#2b1d12', 'ink_desc': '#4a3520', 'faded': '#76624c', 'rubric': '#7a1f17',
    'green': '#3e6b2e', 'ochre': '#a8742a', 'gold': '#b08a3e', 'light': '#f2e6cf',
}
INK, INK2, RUB, GOLD = PAL['ink'], PAL['ink_desc'], PAL['rubric'], PAL['gold']


def canvas(w, h):
    return P.Canvas(w, h)


def rng(seed):
    return np.random.default_rng(seed)


def smooth_cord_h(c, x0, x1, y0, y1, alpha=1.0):
    """Zloty sznur poziomy BEZ skretu (rozciaga sie bez znieksztalcen): walec zlota, obrysy atramentem, cien pod spodem."""
    X, Y = P.grid(c.w, c.h)
    yc, hh = (y0 + y1) / 2.0, (y1 - y0) / 2.0
    v = np.clip((Y - yc) / hh, -1, 1)
    inside = P.cover(np.abs(Y - yc) - hh) * P.cover(x0 - X) * P.cover(X - x1) * alpha
    c.paint(P.INK_D, P.band(Y, y1, y1 + 2.0) * P.cover(x0 - X) * P.cover(X - x1) * 0.25 * alpha)
    lit = np.clip(0.75 - 0.55 * np.abs(v + 0.25) - 0.15 * v, 0, 1)
    c.paint(P.lerp('#7d5a22', '#ecd391', lit), inside)
    c.paint(P.INK_D, P.band(Y, y0 - 0.6, y0 + 0.6) * P.cover(x0 - X) * P.cover(X - x1) * 0.75 * alpha)
    c.paint(P.INK_D, P.band(Y, y1 - 0.6, y1 + 0.6) * P.cover(x0 - X) * P.cover(X - x1) * 0.75 * alpha)


def cord_strip(length, thick=10, pad=3):
    """Pasek sznura (poziomy) jako obrazek RGBA - do obracania na boki ramek."""
    c = canvas(length, thick + 2 * pad)
    smooth_cord_h(c, 0, length, pad, pad + thick)
    return c.image()


def parch_img(w, h, seed, light=0.0, sx=1.0):
    t = P.parchment(w, h, rng(seed), sx, light=light)
    return P.to_img(t, np.ones((h, w), np.float32))


def frame_sheet(size, border, seed, knots, cord_inset=10, cord=10):
    """Arkusz 9-slice: pergamin, sznur na obwodzie (wciety o cord_inset), wezly celtyckie w gornych rogach (knots)."""
    w = h = size
    c = canvas(w, h)
    X, Y = P.grid(w, h)
    body = P.cover(P.sd_box(X, Y, 1, 1, w - 1, h - 1))
    # pergamin o malej zmiennosci tonu (szwy wycinkow 9-slice niewidoczne): wygladzony i rozjasniony
    t = P.parchment(w, h, rng(seed), 1.0, light=0.10)
    mean = t.reshape(-1, 3).mean(axis=0)
    t = mean + (t - mean) * 0.45
    c.paint(t, body)
    P.aged_edges(c, w, h, rng(seed + 1), depth=10, strength=0.22)
    a, b = cord_inset, cord_inset + cord
    strip = cord_strip(w - 2 * a, cord, 0)
    c.paint_img(strip, a, a)                                    # gora
    c.paint_img(strip, a, h - b)                                # dol
    vs = strip.rotate(90, expand=True)
    c.paint_img(vs, a, a)                                       # lewo
    c.paint_img(vs, w - b, a)                                   # prawo
    ros = P.rosette_img(cord * 0.9)
    for (cx, cy) in ((a + cord / 2, a + cord / 2), (w - a - cord / 2, a + cord / 2), (a + cord / 2, h - a - cord / 2), (w - a - cord / 2, h - a - cord / 2)):
        c.paint_img(ros, int(round(cx - ros.width / 2)), int(round(cy - ros.height / 2)))
    if knots:
        k = P.rosette_img(30)
        for cx in (a + cord + 34, w - a - cord - 34):
            c.paint_img(k, int(round(cx - k.width / 2)), int(round(a + cord + 34 - k.height / 2)))
    return c.image()


def fill_parchment(size, seed):
    t = P.parchment(size, size, rng(seed), 1.0, light=0.10)
    mean = t.reshape(-1, 3).mean(axis=0)
    t = mean + (t - mean) * 0.45
    return P.to_img(t, np.ones((size, size), np.float32))


def ribbon(w, h, seed):
    """Wstega tytulu (3 wycinki): pergamin z ochra, jaskolcze ogony na koncach, sznur u gory i u dolu."""
    c = canvas(w, h)
    X, Y = P.grid(w, h)
    top, bot = 14, h - 14
    notch = 34
    # ksztalt: prostokat z wcieciem w ksztalcie V na obu koncach
    d_l = notch * (1 - np.abs(Y - h / 2) / (h / 2 - top + 1e-3))
    inside = ((Y > top) & (Y < bot) & (X > d_l * 0.0 + np.clip(notch - np.abs(Y - h / 2) * notch / (h / 2 - top), 0, notch))
              & (X < w - np.clip(notch - np.abs(Y - h / 2) * notch / (h / 2 - top), 0, notch))).astype(np.float32)
    inside = np.asarray(Image.fromarray((inside * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6)), np.float32) / 255
    t = P.parchment(w, h, rng(seed), 1.0, light=0.05)
    t = t * 0.88 + P.rgb(PAL['ochre']) * 0.12
    c.paint(t, inside)
    c.paint('#5b3517', inside * np.clip(1 - np.minimum(Y - top, bot - Y) / 14, 0, 1) ** 2 * 0.25)
    smooth_cord_h(c, 60, w - 60, top, top + 8)
    smooth_cord_h(c, 60, w - 60, bot - 8, bot)
    return c.image()


def cartouche(w, h, seed):
    """Kartusz nazwy (3 wycinki): tabliczka pergaminu o zaokraglonych koncach, podwojna linia atramentem, zwoje na koncach."""
    c = canvas(w, h)
    X, Y = P.grid(w, h)
    r = h / 2 - 8
    d = P.sd_box(X, Y, 8 + r, 8, w - 8 - r, h - 8) - 0.0
    d = np.minimum(d, np.hypot(X - (8 + r), Y - h / 2) - r)
    d = np.minimum(d, np.hypot(X - (w - 8 - r), Y - h / 2) - r)
    a = P.cover(d)
    t = P.parchment(w, h, rng(seed), 1.0, light=0.18)
    c.paint(t, a)
    depth = -d
    c.paint('#5b3517', a * np.clip(1 - depth / 12, 0, 1) ** 2 * 0.30)
    c.paint(P.INK_D, a * P.band(depth, 0, 2.2))
    c.paint(GOLD, a * P.band(depth, 3.5, 6.0))
    c.paint(INK, a * P.band(depth, 7.5, 8.6) * 0.85)
    return c.image()


def plaque(w, h, state, seed):
    return P.plaque_solid(w, h, state, seed=seed)


def wax_plaque(w, h, colour, seed):
    im = P.plaque_solid(w, h, 'normal', seed=seed)
    c = canvas(w, h)
    c.paint_img(im, 0, 0)
    X, Y = P.grid(w, h)
    d = P.sd_chamfer(X, Y, 12, 12, w - 12, h - 12, 5)
    a = P.cover(d)
    mott = P.fbm(h, w, 10, rng(seed + 3), 3)
    col = P.lerp(colour, '#000000', 0.10 + 0.20 * mott)
    c.paint(col, a * 0.92)
    c.paint('#ffffff', a * np.clip(1 - (Y - 12) / 16, 0, 1) * 0.10)
    c.paint(P.INK_D, a * P.band(-d, 0, 1.6) * 0.8)
    return c.image()


def wax_seal(size, colour, seed, ring=True):
    c = canvas(size, size)
    X, Y = P.grid(size, size)
    cx = cy = size / 2
    ang = np.arctan2(Y - cy, X - cx)
    n = P.fbm(size, size, 6, rng(seed), 2)
    R = size / 2 - 4 + 2.5 * np.sin(ang * 7 + 0.7) + 1.5 * (n - 0.5)
    rr = np.hypot(X - cx, Y - cy)
    a = P.cover(rr - R)
    shade = np.clip(0.55 + 0.45 * ((cy - Y) / size + 0.2) - 0.3 * (rr / R) ** 3, 0, 1)
    c.paint(P.lerp('#3a0a06', colour, shade), a)
    if ring:
        c.paint('#2a0805', a * P.band(np.abs(rr - R * 0.68), 0, 1.6) * 0.75)
        c.paint('#e8b0a0', a * P.band(np.abs(rr - R * 0.68 + 1.8), 0, 0.9) * 0.25)
    return c.image()


def medallion(size, selected):
    c = canvas(size, size)
    X, Y = P.grid(size, size)
    cx = cy = size / 2
    rr = np.hypot(X - cx, Y - cy)
    R = size / 2 - 3
    a = P.cover(rr - R)
    t = P.parchment(size, size, rng(41), 1.0, light=0.15)
    c.paint(t, a)
    c.paint('#5b3517', a * np.clip((rr - R * 0.6) / (R * 0.4), 0, 1) ** 2 * 0.25)
    ring = RUB if selected else INK
    c.paint(ring, a * P.band(R - rr, 0, 3.0))
    c.paint(GOLD, a * P.band(R - rr, 4.5, 7.0))
    if selected:
        c.paint(RUB, a * P.band(R - rr, 8.5, 10.0) * 0.9)
    return c.image()


def frame_cord(size, border):
    c = canvas(size, size)
    strip = cord_strip(size - 8, 10, 0)
    c.paint_img(strip, 4, 4)
    c.paint_img(strip, 4, size - 14)
    vs = strip.rotate(90, expand=True)
    c.paint_img(vs, 4, 4)
    c.paint_img(vs, size - 14, 4)
    ros = P.rosette_img(9)
    for (x, y) in ((9, 9), (size - 9, 9), (9, size - 9), (size - 9, size - 9)):
        c.paint_img(ros, int(round(x - ros.width / 2)), int(round(y - ros.height / 2)))
    return c.image()


def wash(w, h, colour, alpha, lines=None, seed=0, light=None):
    c = canvas(w, h)
    if light is not None:
        t = P.parchment(w, h, rng(seed), 1.0, light=light)
        c.paint(t, np.full((h, w), alpha, np.float32))
    else:
        c.paint(colour, np.full((h, w), alpha, np.float32))
    if lines:
        X, Y = P.grid(w, h)
        c.paint(lines, P.band(Y, 0, 2.0) * 0.8)
        c.paint(lines, P.band(Y, h - 2.0, h) * 0.8)
    return c.image()


def sort_bar(w, h):
    c = canvas(w, h)
    t = P.parchment(w, h, rng(51), 1.0, light=0.0) * 0.86
    c.paint(t, np.ones((h, w), np.float32))
    smooth_cord_h(c, 0, w, h - 10, h - 2)
    return c.image()


def arrow_ink(size):
    c = canvas(size, size)
    X, Y = P.grid(size, size)
    m = size * 0.22
    # trojkat w dol
    d = np.maximum(Y - (size - m), np.maximum((X - size / 2) * 1.0 - (Y - m) * 0.5 - 0.0, -(X - size / 2) * 1.0 - (Y - m) * 0.5))
    d = np.maximum(d, m - Y)
    c.paint(INK, P.cover(d))
    return c.image()


def search_field(w, h, seed):
    c = canvas(w, h)
    X, Y = P.grid(w, h)
    d = P.sd_chamfer(X, Y, 3, 3, w - 3, h - 3, 6)
    a = P.cover(d)
    t = P.parchment(w, h, rng(seed), 1.0, light=0.0) * 0.82
    c.paint(t, a)
    c.paint('#000000', a * np.clip(1 - (Y - 3) / 14, 0, 1) * 0.22)      # wciecie: cien u gory
    c.paint(P.INK_D, a * P.band(-d, 0, 2.0))
    c.paint(GOLD, a * P.band(-d, 3.2, 4.6) * 0.8)
    return c.image()


def icon_lens(size):
    ss = 4
    S = size * ss
    im = Image.new('L', (S, S), 0)
    dr = ImageDraw.Draw(im)
    r = S * 0.26
    cx, cy = S * 0.42, S * 0.42
    dr.ellipse([cx - r, cy - r, cx + r, cy + r], outline=255, width=int(S * 0.075))
    dr.line([(cx + r * 0.72, cy + r * 0.72), (S * 0.86, S * 0.86)], fill=255, width=int(S * 0.11))
    for k in range(5):   # kreskowanie drzeworytu w szkle
        y = cy - r * 0.55 + k * r * 0.22
        dr.line([(cx - r * 0.45, y), (cx - r * 0.05, y - r * 0.25)], fill=170, width=int(S * 0.018))
    m = np.asarray(im.resize((size, size), Image.LANCZOS), np.float32) / 255
    col = np.zeros((size, size, 3), np.float32) + P.rgb(INK)
    return P.to_img(col, m)


def scroll_track(w, h):
    c = canvas(h, w)
    smooth_cord_h(c, 0, h, (w - 6) / 2, (w + 6) / 2)
    return c.image().rotate(90, expand=True)


def scroll_knob(w, h):
    c = canvas(w, h)
    X, Y = P.grid(w, h)
    d = P.sd_box(X, Y, 6, 4, w - 6, h - 4)
    d = np.minimum(d + 0, d)
    rx, ry = (w - 12) / 2, (h - 8) / 2
    e = np.hypot((X - w / 2) / rx, (Y - h / 2) / ry) - 1
    a = P.cover(e * min(rx, ry))
    lit = np.clip(0.8 - 0.6 * np.hypot((X - w * 0.4) / rx, (Y - h * 0.35) / ry), 0, 1)
    c.paint(P.lerp('#6e4c16', '#f0d896', lit), a)
    c.paint(P.INK_D, a * P.band(-e * min(rx, ry), 0, 1.6))
    return c.image()


def divider_ink(w, h):
    c = canvas(w, h)
    X, Y = P.grid(w, h)
    cy = h / 2
    line = P.band(Y, cy - 1.0, cy + 1.0) * np.clip(np.minimum(X, w - X) / 40, 0, 1)
    c.paint(INK, line * 0.85)
    dm = P.diamond_mask(X, Y, w / 2, cy, 9, 6)
    c.paint('#efe0b8', P.cover(dm * 6))
    c.paint(INK, P.cover(dm * 6) * (1 - P.cover(dm * 6 + 1.6)))
    return c.image()


def section_rule(w, h):
    c = canvas(w, h)
    smooth_cord_h(c, 22, w, h / 2 - 4, h / 2 + 4)
    ros = P.rosette_img(12)
    c.paint_img(ros, 14 - ros.width // 2 + 6, int(h / 2 - ros.height / 2))
    return c.image()


def bar(w, h, colour, empty=False):
    c = canvas(w, h)
    X, Y = P.grid(w, h)
    if empty:
        t = P.parchment(w, h, rng(61), 1.0) * 0.80
        c.paint(t, np.ones((h, w), np.float32))
        c.paint(P.INK_D, P.band(Y, 0, 2.0) * 0.85)
        c.paint(P.INK_D, P.band(Y, h - 2.0, h) * 0.85)
        c.paint('#000000', np.clip(1 - Y / 8, 0, 1) * 0.15)
    else:
        v = (Y - h / 2) / (h / 2)
        c.paint(P.lerp(colour, '#ffffff', np.clip(0.18 - 0.30 * v, 0, 0.3)) * (1 - 0.15 * np.clip(v, 0, 1)[..., None]), np.ones((h, w), np.float32))
    return c.image()


def linen(w, h, seed):
    """Len arrasu przyciemniony do ok. 35% z winieta - tlo calego ekranu (model 3D, statek i miniatury sa ciemne)."""
    r = rng(seed)
    base = P.rgb('#d6c7a0') * 0.35
    warp = P.fbm(h, w, 1.2, r, 2, aspect=0.08)       # nitki pionowe
    weft = P.fbm(h, w, 1.2, r, 2, aspect=12.0)       # nitki poziome
    tone = P.fbm(h, w, 160, r, 4)
    g = base * (0.86 + 0.10 * warp[..., None] + 0.10 * weft[..., None]) * (0.90 + 0.20 * tone[..., None])
    X, Y = P.grid(w, h)
    vx, vy = (X / w - 0.5) * 2, (Y / h - 0.5) * 2
    vig = np.clip(1 - 0.38 * (vx * vx * 0.8 + vy * vy) ** 1.2, 0.45, 1)
    g = g * vig[..., None]
    return P.to_img(np.clip(g, 0, 1), np.ones((h, w), np.float32))


def top_arras(w, h, seed):
    """Pas 150 j. u gory ekranu: pergamin, arras z Bayeux (warstwa z Gora623), dolny zloty sznur, rozety w dolnych rogach."""
    c = canvas(w, h)
    t = P.parchment(w, h, rng(seed), 1.0, light=0.05)
    c.paint(t, np.ones((h, w), np.float32))
    layer = Image.open(os.path.join(IMG, 'Gora623', '1_parchment', 'top_left_arras_layer.png')).convert('RGBA')
    ah = h - 34
    k = ah / layer.height
    lw = int(round(layer.width * k))
    lay = layer.resize((lw, ah), Image.LANCZOS)
    x = 0
    part = 0
    while x < w:
        src = lay if part % 2 == 0 else lay.crop((int(lw * 0.30), 0, lw, ah))
        c.paint_img(src, x, 6)
        x += src.width - 40
        part += 1
    P.aged_edges(c, w, h, rng(seed + 1), depth=14, strength=0.25, sides='lrt')
    cy0, cy1 = h - 26, h - 14
    smooth_cord_h(c, 0, w, cy0, cy1)
    X, Y = P.grid(w, h)
    c.paint(P.INK_D, P.band(Y, h - 8, h - 6.5) * 0.6)
    c.paint(P.INK_D, P.band(Y, h - 2, h) * 0.9)
    ros = P.rosette_img(15)
    for cx in (28, w - 28):
        c.paint_img(ros, int(cx - ros.width / 2), int((cy0 + cy1) / 2 - ros.height / 2))
    return c.image()


# ------------------------------------------------------------------ atlas

def copy_from(folder, name):
    mf = json.load(open(os.path.join(IMG, folder, 'manifest.json'), encoding='utf-8'))
    e = mf['images'][name]
    r = e['atlas']
    at = Image.open(os.path.join(IMG, folder, mf['atlas']['file'])).convert('RGBA')
    return at.crop((r['x'], r['y'], r['x'] + r['w'], r['y'] + r['h'])), e.get('game_w', r['w'] / 2), e.get('game_h', r['h'] / 2)


def pack(items, width=2048, pad=2):
    """Pakowanie polkowe: (nazwa, obraz) -> pozycje; wysokosc atlasu = potega 2."""
    order = sorted(items, key=lambda kv: (-kv[1].height, kv[0]))
    x = y = shelf = 0
    pos = {}
    for name, im in order:
        if x + im.width + pad > width:
            x = 0
            y += shelf + pad
            shelf = 0
        pos[name] = (x, y)
        x += im.width + pad
        shelf = max(shelf, im.height)
    h = 1
    while h < y + shelf:
        h *= 2
    return pos, h


def main():
    os.makedirs(OUT, exist_ok=True)
    images = {}
    meta = {}

    def add(name, im, game=None, nine=None, fill=None, desc=None):
        im = im.convert('RGBA')
        images[name] = im
        gw, gh = (im.width / 2, im.height / 2) if game is None else game
        e = {'game_w': round(gw, 2), 'game_h': round(gh, 2)}
        if nine:
            e['nine_slice'] = nine
        if fill:
            e['fill'] = fill
        if desc:
            e['desc'] = desc
        meta[name] = e

    # tla i karty
    add('sheet', frame_sheet(272, 104, 11, True), nine={'left': 104, 'right': 104, 'top': 104, 'bottom': 104}, fill='sheet_fill',
        desc='karta/panel: pergamin, sznur na obwodzie, wezly celtyckie w gornych rogach (9 wycinkow + sheet_fill)')
    add('sheet_plain', frame_sheet(120, 28, 12, False), nine={'left': 28, 'right': 28, 'top': 28, 'bottom': 28}, fill='sheet_fill',
        desc='jak sheet bez wezlow - panele waskie')
    add('sheet_fill', fill_parchment(512, 13), desc='srodek karty (rozciagany)')
    add('band_title', ribbon(640, 112, 14), nine={'left': 96, 'right': 96}, desc='wstega tytulu/imienia (3 wycinki)')
    add('cartouche', cartouche(600, 136, 15), nine={'left': 72, 'right': 72}, desc='kartusz nazwy (3 wycinki)')
    add('tab_normal', plaque(300, 104, 'normal', 16), desc='zakladka')
    add('tab_hover', plaque(300, 104, 'hover', 16), desc='zakladka - najechana')
    sel = P.Canvas(300, 104)
    sel.paint_img(plaque(300, 104, 'pressed', 16), 0, 0)
    seal = wax_seal(30, RUB, 17, ring=False)
    sel.paint_img(seal, 300 - 34, 6)
    add('tab_selected', sel.image(), desc='zakladka wybrana - ciemniejsza z czerwona pieczecia')
    # wiersze list (warstwy pedzla - plaskie, rozciagaja sie bez znieksztalcen)
    add('row_light', wash(64, 48, None, 0.35, seed=21, light=0.25), desc='wiersz jasny')
    add('row_alt', wash(64, 48, '#5b3517', 0.06), desc='wiersz co drugi (ciemniejszy o 6%)')
    add('row_hover', wash(64, 48, '#d9a441', 0.20), desc='wiersz najechany (cieply)')
    add('row_sel', wash(64, 48, RUB, 0.12, lines=INK), desc='wiersz wybrany: czerwony wash + linie atramentu u gory i u dolu')
    add('row_ext', wash(64, 48, '#5b3517', 0.12), desc='rozwiniecie wiersza (ciemniejsze)')
    add('sort_bar', sort_bar(64, 60), desc='pas naglowkow sortowania, sznur u dolu')
    add('sort_arrow_ink', arrow_ink(32), desc='strzalka sortowania')
    add('search_field', search_field(400, 80, 31), nine={'left': 24, 'right': 24}, desc='pole wyszukiwania z wcieciem (3 wycinki)')
    add('icon_lens', icon_lens(80), desc='lupa drzeworytem')
    for st in ('normal', 'hover', 'pressed', 'disabled'):
        add('btn_parch_' + st, plaque(360, 104, st, 33), nine={'left': 40, 'right': 40}, desc='tabliczka ze sznurem (jak ArmCard5Button623)')
    add('btn_wax_green', wax_plaque(360, 104, PAL['green'], 34), nine={'left': 40, 'right': 40}, desc='Done')
    add('btn_wax_red', wax_plaque(360, 104, RUB, 35), nine={'left': 40, 'right': 40}, desc='Cancel / Abdicate / Sell')
    add('seal_round', wax_seal(96, RUB, 36), desc='Reset, przycisk +')
    add('seal_wax_number', wax_seal(96, '#8e2a1e', 37), desc='pieczec z liczba (poziom, pancerz) - liczbe pisze gra')
    add('scroll_track', scroll_track(16, 128), desc='suwak: sznur (pionowo, rozciagany)')
    add('scroll_knob', scroll_knob(32, 64), desc='suwak: zlota galka')
    add('divider_ink', divider_ink(480, 24), desc='kreska z rombem')
    add('section_rule', section_rule(600, 32), nine={'left': 48, 'right': 8}, desc='sznur z wezlem: naglowki grup (3 wycinki)')
    add('medallion_normal', medallion(96, False), desc='filtry, cechy')
    add('medallion_selected', medallion(96, True), desc='filtry, cechy - wybrane')
    add('frame_cord', frame_cord(96, 24), nine={'left': 24, 'right': 24, 'top': 24, 'bottom': 24}, desc='ramka portretu/ikony (srodek przezroczysty)')
    add('fill_ochre', bar(64, 24, PAL['ochre']), desc='pasek: ochra')
    add('fill_green', bar(64, 24, PAL['green']), desc='pasek: zielen arrasu')
    add('fill_red', bar(64, 24, '#8e2a1e'), desc='pasek: czerwien Bayeux')
    add('bar_empty', bar(64, 24, None, empty=True), desc='pasek: puste lozysko')
    add('tip_paper', Image.open(os.path.join(IMG, 'Card5', 'card5_tip_paper.png')).convert('RGBA'), desc='papier dymku (card5_tip_paper)')
    # ikony drzeworytu i elementy gornej nakladki (kopie z atlasow 623 - te same obrazki, bez zgadywania nazw)
    for n in ('icon_book', 'icon_scroll', 'icon_star7', 'icon_crown', 'icon_coin', 'icon_sack', 'icon_ship', 'icon_laurel', 'rosette', 'extend_arrow', 'icon_arrow_up'):
        im, gw, gh = copy_from(os.path.join('Pasek623', '1_parchment'), n)
        add(n, im, game=(gw, gh), desc='z Pasek623/1_parchment')
    for n in ('sep_h', 'sep_v', 'portrait_slot', 'portrait_bg', 'page_arrow'):
        im, gw, gh = copy_from(os.path.join('Gora623', '1_parchment'), n)
        add(n, im, game=(gw, gh), desc='z Gora623/1_parchment')

    pos, ah = pack(list(images.items()))
    atlas = Image.new('RGBA', (2048, ah), (0, 0, 0, 0))
    for n, im in images.items():
        atlas.paste(im, pos[n])
        meta[n]['atlas'] = {'x': pos[n][0], 'y': pos[n][1], 'w': im.width, 'h': im.height}
    atlas.save(os.path.join(OUT, 'atlas.png'), optimize=True)

    # duze tla jako osobne pliki
    ln = linen(1920, 1080, 71)
    ln.save(os.path.join(OUT, 'screen_linen.png'), optimize=True)
    meta['screen_linen'] = {'file': 'screen_linen.png', 'w': ln.width, 'h': ln.height, 'game_w': 1920, 'game_h': 1080,
                            'desc': 'len arrasu, jasnosc 35%, winieta - tlo calego ekranu (alfa w grze 0,85)'}
    ta = top_arras(3840, 300, 72)
    ta.save(os.path.join(OUT, 'top_arras.png'), optimize=True)
    meta['top_arras'] = {'file': 'top_arras.png', 'w': ta.width, 'h': ta.height, 'game_w': 1920, 'game_h': 150,
                         'nine_slice': {'left': 64, 'right': 64}, 'desc': 'pas 150 j. u gory: arras, pergamin, dolny zloty sznur (3 wycinki)'}

    # 299: kolory ekranow czytane z manifestu (Ink624.Pal) - wartosci stylu 1 = stale w kodzie; styl B ma te same klucze (tools/stylB/ekrany.py)
    pal = dict(PAL)
    pal.update({'enc_faded': '#5c4936', 'quest_old': '#6b5640', 'link_hover': '#a3402c', 'inv_gold_dark': '#7a5a0e', 'inv_worn': '#6b4a3a',
                'inv_bad': '#8a4a1a', 'inv_very_good': '#2e5a1e', 'port_brass': '#8a6a2e', 'port_ochre': '#a8742acc'})
    man = {'version': '624', 'atlas': {'file': 'atlas.png', 'w': 2048, 'h': ah}, 'colours': pal, 'images': meta}
    with open(os.path.join(OUT, 'manifest.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(man, f, indent=1, sort_keys=True)
    for fn in ('atlas.png', 'screen_linen.png', 'top_arras.png'):
        im = Image.open(os.path.join(OUT, fn))
        assert im.mode == 'RGBA', fn + ' nie RGBA'
        print(fn, im.size, im.mode, os.path.getsize(os.path.join(OUT, fn)), 'B')
    print('obrazkow w atlasie:', len(images))


if __name__ == '__main__':
    main()
