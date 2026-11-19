# -*- coding: utf-8 -*-
"""
623p - podglady gornej nakladki stylu 1 na zrzutach Jeffa (skala ekranu 2000 px = 1920 j. gry, 1 j. = 1,0417 px).

  podglad-osada.png     menu osady (Meereen ze zrzutu: choragiew, portrety i miniatury wziete z jeff-gora-osada)
  podglad-spotkanie.png spotkanie 1 na 1 (polowy z arrasem, srodek z tytulem, znakiem bitwy i porownaniem sil)
  podglad-armia.png     spotkanie armii przy oblezeniu (2x5 portretow, strony 1/2, kolumna oblezenia)
  podglad-calosc.png    caly ekran: gora osady + dolny pasek 623m (jeff-dol-623m) na mapie z autotestu

Uzycie: python -I podglad_gora.py [katalog_scratchpad]   (zrzuty: jeff-gora-osada.webp, jeff-dol-623m.webp, z623q/zw-full.jpg)
Napisy: Constantia / Bahnschrift z Windows w miejsce Galahad / Fira gry - tylko do podgladu.
"""
import os
import sys

from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
SCR = sys.argv[1] if len(sys.argv) > 1 else os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
IMG = os.path.normpath(os.path.join(HERE, '..', '..', '..', 'Armoury', 'Images', 'Gora623', '1_parchment'))
OUTD = os.path.join(SCR, 'gora623')
S = 2000 / 1920.0

INK = (0x4a, 0x2e, 0x18, 255)
POS = (0x24, 0x49, 0x1a, 255)
WARN = (0x7a, 0x1e, 0x14, 255)
GOLD_L = (0xec, 0xd3, 0x91, 255)    # liczebnosc NA portrecie: jasna (atrament na ciemnym oknie nieczytelny)


def png(name):
    return Image.open(os.path.join(IMG, name + '.png')).convert('RGBA')


def font(f, units):
    return ImageFont.truetype('C:/Windows/Fonts/' + f, max(6, int(round(units * S))))


def put(cv, im, x, y, w, h, flip=False):
    im = im.resize((max(1, int(round(w * S))), max(1, int(round(h * S)))), Image.LANCZOS)
    if flip:
        im = im.transpose(Image.FLIP_LEFT_RIGHT)
    px, py = int(round(x * S)), int(round(y * S))
    if py < 0:
        im = im.crop((0, -py, im.width, im.height))
        py = 0
    cv.alpha_composite(im, (px, py))


def text(cv, xy, s, f, fill=INK, anchor='mm', spacing=0):
    ImageDraw.Draw(cv).multiline_text((xy[0] * S, xy[1] * S), s, font=f, fill=fill, anchor=anchor, align='center', spacing=spacing)


def backdrop(h_px):
    full = Image.open(os.path.join(SCR, 'z623q', 'zw-full.jpg')).convert('RGBA').resize((2000, 1125), Image.LANCZOS)
    return full if h_px is None else full.crop((0, 0, 2000, h_px))


def shot():
    return Image.open(os.path.join(SCR, 'jeff-gora-osada.webp')).convert('RGBA')


def banner_from_shot(sh):
    """Choragiew Meereen ze zrzutu (czarne plotno + czerwony smok); gora zrzutu zaslonieta napisem - dopelniona plotnem."""
    b = sh.crop((17, 25, 99, 108))
    px = b.load()
    m = Image.new('L', b.size, 0)
    mp = m.load()
    for y in range(b.height):
        for x in range(b.width):
            r, g, bb, _ = px[x, y]
            if max(r, g, bb) < 34 or (r > g + 35 and r > 70):
                mp[x, y] = 255
    from PIL import ImageFilter
    m = m.filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.MinFilter(3))
    out = Image.new('RGBA', (b.width, b.height + 33), (0, 0, 0, 0))
    out.paste(Image.new('RGBA', (b.width - 4, 33), (14, 12, 12, 255)), (2, 0))
    cut = b.copy()
    cut.putalpha(m)
    out.alpha_composite(cut, (0, 33))
    return out


def portraits(sh):
    """6 portretow ze zrzutu (gorna czesc zaslonieta napisem zrzutu - zostaje ciemne wnetrze okna)."""
    out = []
    for k in range(6):
        x0 = 1069 + 142.7 * k + 12
        out.append(sh.crop((int(x0), 27, int(x0 + 96), 97)).resize((117 * 3, 85 * 3), Image.LANCZOS))
    return out


def thumbs(sh):
    return [sh.crop((int(688 + 52 * k), 94, int(688 + 52 * k + 48), 126)) for k in range(3)]


# ------------------------------------------------------------------ osada

COLS = [275 + 70 * k for k in range(8)]
STATS = [('icon_walls_lvl2', '2', ''), ('icon_shipyard', '3', ''), ('icon_garrison', '565', ''), ('icon_militia', '424', '(+4)'),
         ('icon_food', '48418', '(+87)'), ('icon_prosperity', '10608', '(+2)'), ('icon_loyalty', '70', ''), ('icon_security', '100', '(+10)')]
NAMES = ['Yorko the Cooper', 'Alios the\nIronmonger', 'Phario the Steward', 'Red Priest Kun', 'Pathseeker\nPhamynor', 'Faceless Man\nXhondo']


def draw_settlement(cv, sh):
    # 623s4: prostokaty rysowania zmierzone na zdjeciu gry (1920x1080): lewy pas 964x100 od y -6, prawy panel 967x168 od x 953 (widzet 956x157 + Extend 11),
    # pasek miniatur 348x55 od x 641, y 78, rama 375x81 od x 614
    # pasek miniatur (ToggleButton) w grze POD gornym panelem
    put(cv, png('strip_chars'), 641, 78, 348, 55)
    put(cv, png('strip_frame'), 614, 78, 375, 81)
    for k, t in enumerate(thumbs(sh)):
        put(cv, t, 659 + 51 * k, 88, 45, 30)
    put(cv, png('top_left'), 0, -6, 964, 100)
    put(cv, png('top_right'), 953, -6, 967, 168)
    # choragiew (gra rysuje herb rodu jak dotad)
    b = banner_from_shot(sh)
    cv.alpha_composite(b, (17, 25 - 33))
    text(cv, (108, 30), 'Meereen', font('constan.ttf', 36), anchor='lm')
    fv, fc = font('bahnschrift.ttf', 18), font('bahnschrift.ttf', 15)
    for cx, (ic, v, ch) in zip(COLS, STATS):
        if 'walls' in ic:
            put(cv, png(ic), cx - 14, 2, 28, 36)
        else:
            put(cv, png(ic), cx - 20, 0, 40, 40)
        text(cv, (cx, 49), v, fv)
        if ch:
            text(cv, (cx, 66), ch, fc, fill=POS)
    slot = png('portrait_slot')
    fn = font('bahnschrift.ttf', 16)
    for k, (p, n) in enumerate(zip(portraits(sh), NAMES)):
        x = 1024 + 137 * k
        put(cv, slot, x, 4, 125, 92)
        put(cv, p, x + 4, 8, 117, 85)
        text(cv, (x + 62.5, 118), n, fn, spacing=0)
    put(cv, png('plus_button'), 1853, -11, 52, 56)
    put(cv, png('page_arrow'), 1861, 46, 39, 49, flip=True)
    text(cv, (1879, 118), '1/2', font('bahnschrift.ttf', 26))


# ------------------------------------------------------------------ spotkanie

def shield(cv, x, y, field, charge):
    w, h = 73, 114
    im = Image.new('RGBA', (w * 4, h * 4), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    pts = [(8, 8), (w * 4 - 8, 8), (w * 4 - 8, h * 2.2), (w * 2, h * 4 - 8), (8, h * 2.2)]
    d.polygon(pts, fill=INK)
    pts2 = [(20, 20), (w * 4 - 20, 20), (w * 4 - 20, h * 2.15), (w * 2, h * 4 - 30), (20, h * 2.15)]
    d.polygon(pts2, fill=field)
    if charge == 'cross':
        d.rectangle((w * 2 - 18, 20, w * 2 + 18, h * 4 - 40), fill=INK)
        d.rectangle((20, h * 1.4 - 18, w * 4 - 20, h * 1.4 + 18), fill=INK)
    else:
        d.polygon([(30, h * 2.6), (w * 2, h * 1.2), (w * 4 - 30, h * 2.6), (w * 4 - 30, h * 3.0), (w * 2, h * 1.65), (30, h * 3.0)],
                  fill=(236, 226, 200, 255))
    put(cv, im, x, y, w, h)


def draw_encounter(cv, sh, n, title, counts, page, siege=False):
    put(cv, png('enc_half_l'), 0, 0, 985, 190)
    put(cv, png('enc_half_r'), 935, 0, 985, 190)
    put(cv, png('enc_centre'), 795.5, 0, 329, 201)
    ps = portraits(sh)
    slot = png('portrait_slot')
    fn = font('bahnschrift.ttf', 16)
    att = ['Ser Jorah\'s Party', 'Daario\'s Stormcrows', 'Grey Worm', 'Ser Barristan', 'Brown Ben Plumm']
    dfn = ['Lord of Meereen', 'Great Masters', 'Sons of the Harpy', 'Pit Fighters', 'City Watch']
    for k in range(n):
        for side, xs, nm in (('a', 960 - 180 - 125 - 140 * k, att), ('d', 960 + 180 + 140 * k, dfn)):
            put(cv, slot, xs, 12, 125, 92)
            p = ps[(k * 2 + (side == 'd')) % 6]
            put(cv, p, xs + 4, 16, 117, 85)
            text(cv, (xs + 62.5, 120), nm[k].replace(' ', '\n', 1) if len(nm[k]) > 14 else nm[k], fn,
                 fill=WARN if side == 'd' else (0x17, 0x4a, 0x37, 255))
            text(cv, (xs + 118, 20), str([37, 120, 64, 45, 88][k] if n > 1 else counts[0 if side == 'a' else 1]), font('bahnschrift.ttf', 18), anchor='rm', fill=GOLD_L)
    fp = font('bahnschrift.ttf', 24)
    put(cv, png('page_arrow'), 20, 20, 39, 49)
    text(cv, (40, 87), page, fp)
    put(cv, png('page_arrow'), 1861, 20, 39, 49, flip=True)
    text(cv, (1880, 87), page, fp)
    text(cv, (960, 38), title, font('constan.ttf', 45 if len(title) < 8 else 34))
    put(cv, png('war_icon'), 937, 83, 46, 60)
    f34 = font('bahnschrift.ttf', 34)
    text(cv, (895, 113), str(counts[0]), f34)
    text(cv, (1025, 113), str(counts[1]), f34)
    shield(cv, 795 + 8 + 6, 6, (214, 170, 40, 255), 'cross')
    shield(cv, 1125 - 8 - 73 - 6, 6, (150, 30, 28, 255), 'chevron')
    # porownanie sil (rysuje gra) - tylko orientacyjnie
    d = ImageDraw.Draw(cv)
    x0, y0 = 835 * S, 152 * S
    wa = 250 * counts[0] / float(sum(counts))
    d.rectangle((x0, y0, x0 + wa * S, y0 + 16 * S), fill=(176, 140, 40, 255))
    d.rectangle((x0 + wa * S, y0, x0 + 250 * S, y0 + 16 * S), fill=(140, 36, 30, 255))
    d.rectangle((x0, y0, x0 + 250 * S, y0 + 16 * S), outline=INK, width=2)
    if siege:
        for k, (ic, v) in enumerate((('icon_siege_morale', '72'), ('icon_food', '1240'), ('icon_walls_lvl3', '3'))):
            y = 20 + 50 * k
            if 'walls' in ic:
                put(cv, png(ic), 1132 - 10, y, 20, 26)
            else:
                put(cv, png(ic), 1132 - 13, y, 26, 26)
            text(cv, (1132, y + 34), v, font('bahnschrift.ttf', 14))


def main():
    sh = shot()
    os.makedirs(OUTD, exist_ok=True)
    cv = backdrop(250)
    draw_settlement(cv, sh)
    cv.convert('RGB').save(os.path.join(OUTD, 'podglad-osada.png'))
    cv = backdrop(240)
    draw_encounter(cv, sh, 1, 'Battle', (37, 61), '1/1')
    cv.convert('RGB').save(os.path.join(OUTD, 'podglad-spotkanie.png'))
    cv = backdrop(240)
    draw_encounter(cv, sh, 5, 'Siege', (412, 386), '1/2', siege=True)
    cv.convert('RGB').save(os.path.join(OUTD, 'podglad-armia.png'))
    cv = backdrop(None)
    draw_settlement(cv, sh)
    dol = Image.open(os.path.join(SCR, 'jeff-dol-623m.webp')).convert('RGBA')
    cv.alpha_composite(dol, (0, 1125 - dol.height))
    cv.convert('RGB').save(os.path.join(OUTD, 'podglad-calosc.png'))
    print('podglady:', OUTD)


if __name__ == '__main__':
    main()
