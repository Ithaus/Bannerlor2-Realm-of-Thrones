# -*- coding: utf-8 -*-
"""
299r4 (R3-65): PISMO B - kapitaliki szeryfowe (makieta: Palatino Linotype Bold, ozdoby291/makiety291_core.py PAL_B) jako czcionka bitmapowa
gry (format .fnt BMFont XML, jeden arkusz PNG, biale glify w alfie - kolor daje pedzel).
299r4 recenzja pkt 2: POLE ODLEGLOSCI jak czcionki gry (Galahad/Fira: smooth="1", size 32, padding 10 = zasieg pola, xoffset -10):
alfa = 0,5 + odleglosc_ze_znakiem / (2 * zasieg) w pikselach arkusza (glif rysowany 8x wiekszy, odleglosc euklidesowa scipy, probka w srodku
piksela). Gra progiem smoothingConstant robi ostra krawedz w kazdej skali - bez schodkow przy pomniejszeniu 2-3x w 1080p (bitmapa smooth="0"
bez mipmap dawala poszarpane krawedzie). Zasieg/rozmiar jak w grze (10/32 ~ 0,3).
Male litery = KAPITALIKI (wersaliki 0,78 wysokosci na tej samej linii bazowej), wiec napis gry "One Handed" wyglada jak na makiecie
bez zmiany tekstu; rozstrzelenie +5% (kapitaliki). Polskie litery, srodkowa kropka (183), wielokropek (8230), pauzy.

Wynik: Armoury/Images/Ekrany624/6_leather_iron/postac/pismo_b.fnt + pismo_b.png. Kod: ScreenSkin624.Pismo.cs (PismoFont: wlasny
SpriteCategory + SpritePart, czcionka "ArmPismoB" dopisana do FontFactory gry; brak plikow - zostaje Galahad).

Uzycie (z katalogu repo):  python -I tools/stylB/postacB/pismo.py
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..', '..'))
OUT = os.path.join(ROOT, 'Armoury', 'Images', 'Ekrany624', '6_leather_iron', 'postac')
FONT = 'C:/Windows/Fonts/palab.ttf'
SIZE = 40          # em w px pola odleglosci (gra: 32; napis 20 j. w 4K ok. 31 px em -> ok. 1:1, w 1080p 2,5x mniej - pole to znosi)
SC = 0.78          # kapitaliki: wysokosc wersalika malej litery
TRACK = 0.05       # rozstrzelenie
CSCALE = 0.78      # customScale: gra liczy Size = size / customScale - wersaliki Palatino przy tym samym FontSize ok. 5% szersze niz Galahad (nie 33%)
PAD = 12           # zasieg pola odleglosci = margines glifu (gra: 10 przy size 32)
SS = 8             # nadprobkowanie rysunku glifu do liczenia odleglosci
SMOOTH_C = 0.49    # prog krawedzi (gra: 0,475..0,485 - minimalnie grubsza kreska; Palatino Bold juz gruby)
ATLAS_W = 1024

UPPER_EXTRA = 'ĄĆĘŁŃÓŚŹŻÀÁÂÄÇÈÉÊËÌÍÎÏÑÒÔÖÙÚÛÜÝ'
LOWER_EXTRA = 'ąćęłńóśźżàáâäçèéêëìíîïñòôöùúûüýß'
OTHER = '·…–—’‘“”«»×°§'


_hi = {}


def sdf_glyph(src, f, is_small, l, t, W, H):
    """Glif jako pole odleglosci W x H (L 0..255): rysunek SS razy wiekszy, odleglosc ze znakiem w pikselach arkusza, 0,5 = krawedz."""
    key = (SIZE * SS, int(round(SIZE * SC)) * SS)
    if key not in _hi:
        _hi[key] = (ImageFont.truetype(FONT, key[0]), ImageFont.truetype(FONT, key[1]))
    hf = _hi[key][1] if is_small else _hi[key][0]
    im = Image.new('L', (W * SS, H * SS), 0)
    ImageDraw.Draw(im).text(((PAD - l) * SS, (PAD - t) * SS), src, font=hf, fill=255, anchor='ls')
    a = np.asarray(im) > 127
    d_out = ndimage.distance_transform_edt(~a)
    d_in = ndimage.distance_transform_edt(a)
    sd = np.where(a, d_in - 0.5, -(d_out - 0.5)) / SS
    c = SS // 2
    sd = sd[c::SS, c::SS][:H, :W]
    v = np.clip(0.5 + sd / (2.0 * PAD), 0.0, 1.0)
    return Image.fromarray((v * 255.0 + 0.5).astype(np.uint8), 'L')


def chars():
    cs = [chr(c) for c in range(32, 127)] + list(UPPER_EXTRA) + list(LOWER_EXTRA) + list(OTHER)
    seen, out = set(), []
    for ch in cs:
        if ch not in seen:
            seen.add(ch)
            out.append(ch)
    return out


def main():
    sys.stdout.reconfigure(encoding='utf-8')
    if not os.path.exists(FONT):
        raise SystemExit('brak ' + FONT)
    big = ImageFont.truetype(FONT, SIZE)
    small = ImageFont.truetype(FONT, int(round(SIZE * SC)))
    asc, desc = big.getmetrics()
    track = int(round(SIZE * TRACK))
    glyphs = []
    for ch in chars():
        src = ch
        f = big
        if ch.islower() and ch.upper() != ch and len(ch.upper()) == 1:
            src = ch.upper()
            f = small
        elif ch == 'ß':
            src, f = 'SS', small
        adv = int(round(f.getlength(src))) + (track if ch != ' ' else 0)
        l, t, r, b = f.getbbox(src, anchor='ls')
        w, h = max(0, r - l), max(0, b - t)
        img = None
        if w > 0 and h > 0:
            W, H = w + 2 * PAD, h + 2 * PAD
            img = sdf_glyph(src, f, ch.islower() and f is small or ch == 'ß', l, t, W, H)
            xo, yo = l - PAD, asc + t - PAD
        else:
            xo, yo = 0, asc
        glyphs.append((ord(ch), img, xo, yo, adv))
    # znak 0 (brak w czcionce): pusty, szerokosc spacji
    sp = [g for g in glyphs if g[0] == 32][0]
    glyphs.insert(0, (0, None, 0, asc, sp[4]))
    # pakowanie w rzedy
    x = y = 0
    rowh = 0
    pos = {}
    for cid, img, xo, yo, adv in glyphs:
        if img is None:
            continue
        if x + img.width > ATLAS_W:
            x, y = 0, y + rowh + 2
            rowh = 0
        pos[cid] = (x, y)
        x += img.width + 2
        rowh = max(rowh, img.height)
    H = 1
    while H < y + rowh + 1:
        H *= 2
    A = Image.new('L', (ATLAS_W, H), 0)
    for cid, img, xo, yo, adv in glyphs:
        if img is not None:
            A.paste(img, pos[cid])
    rgba = Image.merge('RGBA', (Image.new('L', A.size, 255),) * 3 + (A,))
    os.makedirs(OUT, exist_ok=True)
    png = os.path.join(OUT, 'pismo_b.png')
    rgba.save(png, optimize=True)
    lines = ['<?xml version="1.0"?>', '<font>',
             '    <info aa="1" bold="1" charset="" face="ArmPismoB" italic="0" padding="%d,%d,%d,%d" size="%d" smooth="1" spacing="-%d,-%d" stretchH="100" unicode="1" smoothingConstant="%.3f" customScale="%.2f"/>' % (PAD, PAD, PAD, PAD, SIZE, 2 * PAD, 2 * PAD, SMOOTH_C, CSCALE),
             '    <common base="%d" lineHeight="%d" packed="0" pages="1" scaleH="%d" scaleW="%d"/>' % (asc, asc + desc, H, ATLAS_W),
             '    <pages>', '        <page file="pismo_b.png" id="0"/>', '    </pages>',
             '    <chars count="%d">' % len(glyphs)]
    for cid, img, xo, yo, adv in glyphs:
        px, py = pos.get(cid, (0, 0))
        w, h = (img.width, img.height) if img is not None else (0, 0)
        lines.append('        <char id="%d" x="%d" y="%d" width="%d" height="%d" xadvance="%d" xoffset="%d" yoffset="%d" page="0" chnl="0"/>'
                     % (cid, px, py, w, h, adv, xo, yo))
    lines += ['    </chars>', '</font>', '']
    fnt = os.path.join(OUT, 'pismo_b.fnt')
    with open(fnt, 'w', encoding='utf-8', newline='\n') as fh:
        fh.write('\n'.join(lines))
    # kontrola (dysk C zeruje pliki)
    chk = Image.open(png)
    chk.load()
    assert np.asarray(chk)[..., 3].max() > 0, 'pismo_b.png pusty'
    assert os.path.getsize(fnt) > 1000, 'pismo_b.fnt pusty'
    print('pismo_b.png', chk.size, os.path.getsize(png), 'B; pismo_b.fnt', len(glyphs), 'znakow, base', asc, 'lineHeight', asc + desc)
    # podglad: pole odleglosci progowane jak shader gry (smoothstep wokol SMOOTH_C), skale 1080p (em 15,6 px), 4K (31 px), duza (62 px)
    sheet = np.asarray(A).astype(np.float32) / 255.0
    rows = []
    text = 'One Handed · Focus Points · Łucznictwo Żółć 1234 Cancel Done'
    for em in (15.6, 31.2, 62.4):
        k = em / SIZE
        Wd = int(sum(g[4] for g in glyphs for chx in text if g[0] == ord(chx)) * k) + 40
        Hd = int((asc + desc + 2 * PAD) * k) + 20
        canvas = np.zeros((Hd, Wd), np.float32)
        cx = 20.0
        for chx in text:
            g = next((g for g in glyphs if g[0] == ord(chx)), glyphs[0])
            cid, img, xo, yo, adv = g
            if img is not None:
                px, py = pos[cid]
                sub = Image.fromarray((sheet[py:py + img.height, px:px + img.width] * 255).astype(np.uint8))
                tw, th = max(1, int(round(img.width * k))), max(1, int(round(img.height * k)))
                sub = np.asarray(sub.resize((tw, th), Image.BILINEAR)).astype(np.float32) / 255.0
                w_ = 0.7 / (2 * PAD * k)    # szerokosc przejscia ok. 0,7 px ekranu
                al = np.clip((sub - (SMOOTH_C - w_)) / (2 * w_), 0, 1)
                x0, y0 = int(round(cx + xo * k)), int(round(10 + (PAD + yo) * k))
                x1, y1 = min(Wd, x0 + tw), min(Hd, y0 + th)
                if x1 > x0 and y1 > y0 and x0 >= 0 and y0 >= 0:
                    canvas[y0:y1, x0:x1] = np.maximum(canvas[y0:y1, x0:x1], al[:y1 - y0, :x1 - x0])
            cx += adv * k
        rows.append(canvas)
    PW = max(r.shape[1] for r in rows)
    PH = sum(r.shape[0] for r in rows)
    prev = np.zeros((PH, PW, 3), np.float32)
    prev[:] = (201, 170, 116)
    yy = 0
    for r in rows:
        a3 = r[..., None]
        prev[yy:yy + r.shape[0], :r.shape[1]] = prev[yy:yy + r.shape[0], :r.shape[1]] * (1 - a3) + np.array((36, 24, 12)) * a3
        yy += r.shape[0]
    pv = os.path.join(ROOT, '..', 'b299', 'r4-s624-postac-kit')
    if os.path.isdir(pv):
        Image.fromarray(prev.astype(np.uint8)).save(os.path.join(pv, 'pismo_podglad.png'))


if __name__ == '__main__':
    main()
