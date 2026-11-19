# -*- coding: utf-8 -*-
"""
623 v4 - prawdziwy arras z Bayeux (domena publiczna, Wikimedia Commons, ../arras/ZRODLA.txt) jako tlo paneli stylu 1.

Z kazdej sceny brany jest tylko glowny pas (bez bordiur z bestiami), skala wyrownana do jednej wysokosci pasa,
sceny sklejone w jeden fryz z miekkim przejsciem po lnie. Kolor: stosunek do lnu danej sceny (len = brak zmiany),
nasycenie -50%, ciepla sepia (niebieski ciemnieje mocniej), najciemniejsze sciegi rozjasnione - welna "wtkana"
w pergamin mnozeniem (faktura pergaminu i haftu zostaje). Sila zalezna od miejsca: mniejsza pod wierszami liczb,
ikonami i napisami (jasniejsza poswiata), wieksza na brzegach i w przerwach.
"""
import os

import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.normpath(os.path.join(HERE, '..', 'arras'))

# glowny pas sceny (px zrodla, od gory do dolu) - zmierzone na skanach: od linii pod gorna bordiura do linii nad dolna
REGISTER = {
    's47': ('s47.png', 370, 1700),   # dom podpalany (nie bitwa - tylko lewy panel, na skraju)
    's50': ('s50.jpg', 170, 740),    # poslaniec, jezdziec na karym koniu
    's55': ('s55.png', 540, 2180),   # ksiaze Wilhelm w szarzy (zblizenie)
    's57': ('s57.png', 400, 1780),   # mur tarcz, smierc Harolda (HAROLD REX INTERFECTVS EST)
}
RH = 600          # wysokosc pasa we fryzie roboczym (px)
SEAM = 36         # przejscie miedzy scenami (px fryzu)

_cache = {}


def _scene(key):
    f, y0, y1 = REGISTER[key]
    im = Image.open(os.path.join(SRC, f)).convert('RGB')
    im = im.crop((0, y0, im.width, y1))
    im = im.resize((int(round(im.width * RH / im.height)), RH), Image.LANCZOS)
    a = np.asarray(im, np.float32) / 255.0
    lum = a.mean(axis=2)
    linen = np.median(a[lum > np.percentile(lum, 70)], axis=0)    # kolor lnu tej sceny
    return np.clip(a / linen[None, None, :], 0, 1.08)


def strip(order):
    """Fryz: stosunek do lnu (1 = len) dla scen w kolejnosci order, sklejony z przejsciem SEAM."""
    key = tuple(order)
    if key in _cache:
        return _cache[key]
    out = None
    for k in order:
        m = _scene(k)
        if out is None:
            out = m
            continue
        t = np.linspace(0, 1, SEAM, dtype=np.float32)[None, :, None]
        # przejscie przez len: obie sceny wygaszane do 1 w srodku szwu
        a_end = out[:, -SEAM:] * (1 - t) + 1.0 * t
        b_beg = 1.0 * (1 - t) + m[:, :SEAM] * t
        seam = np.minimum(a_end, b_beg)
        out = np.concatenate([out[:, :-SEAM], seam, m[:, SEAM:]], axis=1)
    _cache[key] = out
    return out


def window(order, x0f, x1f, out_w, out_h, vc=0.47):
    """Wycinek fryzu: kolumny [x0f, x1f] (ulamki dlugosci), skala tak, by wycinek mial out_w px; pas pionowy wysokosci
    out_h wokol vc (ulamek wysokosci pasa). Zwraca stosunek do lnu (out_h, out_w, 3)."""
    s = strip(order)
    W = s.shape[1]
    xa, xb = int(x0f * W), int(x1f * W)
    k = out_w / float(xb - xa)
    bh = out_h / k                                      # wysokosc wycinka w px fryzu
    if bh > RH:                                          # pas nizszy niz panel - dopelnienie lnem
        pad = int((bh - RH) / 2) + 2
        s = np.concatenate([np.ones((pad, W, 3), np.float32), s, np.ones((pad, W, 3), np.float32)], axis=0)
        vc = (vc * RH + pad) / s.shape[0]
    Hs = s.shape[0]
    ya = int(round(np.clip(vc * Hs - bh / 2, 0, Hs - bh)))
    yb = int(round(ya + bh))
    crop = s[ya:yb, xa:xb]
    ch = [np.asarray(Image.fromarray(np.ascontiguousarray(crop[..., i]), 'F').resize((out_w, out_h), Image.LANCZOS))
          for i in range(3)]
    return np.clip(np.stack(ch, axis=2), 0, 1.08)


def darkening(ratio, desat=0.5, floor=0.30):
    """Stosunek do lnu -> o ile przyciemnic pergamin (na kanal): nasycenie -50%, sepia, najciemniejsze sciegi rozjasnione."""
    m = np.clip(ratio, floor, 1.0)
    lum = (m * np.array([0.30, 0.59, 0.11], np.float32)).sum(axis=2, keepdims=True)
    m = lum + (1 - desat) * (m - lum)
    d = (1 - m) * np.array([0.88, 1.0, 1.16], np.float32)     # cieplo: niebieski ciemnieje mocniej -> sepia
    return np.clip(d, 0, 1)


def soft_boxes(w, h, boxes, base, inner, blur=9.0):
    """Mapa sily: base wszedzie, inner w prostokatach boxes (x0,y0,x1,y1) z miekkim brzegiem."""
    m = Image.new('L', (w, h), 0)
    from PIL import ImageDraw
    dr = ImageDraw.Draw(m)
    for b in boxes:
        dr.rounded_rectangle(b, radius=8, fill=255)
    m = m.filter(ImageFilter.GaussianBlur(blur))
    t = np.asarray(m, np.float32) / 255.0
    return base + (inner - base) * t


def to_png_slices(arr, l, r, png_w):
    """Obraz w przestrzeni ekranu (szerokosc wedlug ukladu gry) -> plik 3-slice: konce 1:1, srodek scisniety/rozciagniety
    odwrotnie do rozciagania w grze (po rozciagnieciu w grze rysunek ma wlasciwe proporcje)."""
    Ws = arr.shape[1]
    two = arr.ndim == 2
    a = arr[..., None] if two else arr
    mid = a[:, l:Ws - r]
    mw = png_w - l - r
    ch = [np.asarray(Image.fromarray(np.ascontiguousarray(mid[..., i]), 'F').resize((mw, a.shape[0]), Image.LANCZOS))
          for i in range(a.shape[2])]
    out = np.concatenate([a[:, :l], np.stack(ch, axis=2), a[:, Ws - r:]], axis=1)
    return out[..., 0] if two else out
