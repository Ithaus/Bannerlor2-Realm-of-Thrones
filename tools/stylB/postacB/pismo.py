# -*- coding: utf-8 -*-
"""
299r4 (R3-65): PISMO B - kapitaliki szeryfowe (makieta: Palatino Linotype Bold, ozdoby291/makiety291_core.py PAL_B) jako czcionka bitmapowa
gry (format .fnt BMFont XML jak "Game of Thrones" ROT: smooth="0", jeden arkusz PNG, biale glify w alfie - kolor daje pedzel).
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

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..', '..'))
OUT = os.path.join(ROOT, 'Armoury', 'Images', 'Ekrany624', '6_leather_iron', 'postac')
FONT = 'C:/Windows/Fonts/palab.ttf'
SIZE = 64          # em w px (rozmiar "size" czcionki gry; napis 20 j. w 4K = 40 px -> pomniejszenie 1,6x)
SC = 0.78          # kapitaliki: wysokosc wersalika malej litery
TRACK = 0.05       # rozstrzelenie
CSCALE = 0.78      # customScale: gra liczy Size = size / customScale - wersaliki Palatino przy tym samym FontSize ok. 5% szersze niz Galahad (nie 33%)
PAD = 3
ATLAS_W = 1024

UPPER_EXTRA = 'ĄĆĘŁŃÓŚŹŻÀÁÂÄÇÈÉÊËÌÍÎÏÑÒÔÖÙÚÛÜÝ'
LOWER_EXTRA = 'ąćęłńóśźżàáâäçèéêëìíîïñòôöùúûüýß'
OTHER = '·…–—’‘“”«»×°§'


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
            im = Image.new('L', (W, H), 0)
            ImageDraw.Draw(im).text((PAD - l, PAD - t), src, font=f, fill=255, anchor='ls')
            img = im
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
            x, y = 0, y + rowh + 1
            rowh = 0
        pos[cid] = (x, y)
        x += img.width + 1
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
             '    <info aa="1" bold="1" charset="" face="ArmPismoB" italic="0" padding="%d,%d,%d,%d" size="%d" smooth="0" spacing="1,1" stretchH="100" unicode="1" smoothingConstant="0.5" customScale="%.2f"/>' % (PAD, PAD, PAD, PAD, SIZE, CSCALE),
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
    # podglad
    prev = Image.new('RGB', (1400, 260), (201, 170, 116))
    d = ImageDraw.Draw(prev)
    cx = 20
    for row, text in enumerate(('One Handed · Vig', 'Focus Points  Skills  Decisions  Education  Faith', 'Łucznictwo Żółć 1234 Cancel Done')):
        cx, cy = 20, 20 + row * 80
        for ch in text:
            g = next((g for g in glyphs if g[0] == ord(ch)), glyphs[0])
            cid, img, xo, yo, adv = g
            if img is not None:
                col = Image.new('RGB', img.size, (36, 24, 12))
                prev.paste(col, (cx + xo, cy + yo), img)
            cx += adv
    pv = os.path.join(ROOT, '..', 'b299', 'r4-s624-postac-kit')
    if os.path.isdir(pv):
        prev.save(os.path.join(pv, 'pismo_podglad.png'))


if __name__ == '__main__':
    main()
