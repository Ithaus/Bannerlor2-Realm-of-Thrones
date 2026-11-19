# -*- coding: utf-8 -*-
"""623s2: tabliczka zbiorki armii (army_front_normal/hover/pressed) z tla zbiorki WLASNEGO stylu (army_bg.png) - jak zakladka wyrastajaca ze sznura
prawego panelu: gora i boki z ramka stylu (styl 1: sznur i rozety), dol bez ramki (sam material az do krawedzi - lezy na sznurze), bez przezroczystego
marginesu (prawy brzeg = prawy brzeg panelu). Obrazki 138x92 (gra 69x46) wpisywane do plikow i do atlas.png w prostokaty z manifest.json.
Styl 1: wpis 'rosette' w manifest.json (rozeta z rogu army_bg w atlasie - rogi dziennika na pergaminie).
Uruchomienie: python -I tools/pasek623/plytka_zbiorki623s2.py <katalog Armoury/Images/Pasek623>"""
import json, os, sys
from PIL import Image, ImageEnhance

STYLES = ['1_parchment', '2_oak', '3_stone', '4_leather', '5_iron']
W, H = 138, 92
B = 30  # ramka army_bg (32 px minus 2 px przezroczystego marginesu)


def tab(bg):
    a = bg.split()[3].getbbox()
    src = bg.crop(a)                       # 186x136 bez marginesu
    sw, sh = src.size
    out = Image.new('RGBA', (W, H))
    # kolumny: lewy rog B, srodek skalowany, prawy rog B
    def cols(band, h):
        l = band.crop((0, 0, B, band.size[1])).resize((B, h), Image.LANCZOS)
        m = band.crop((B, 0, sw - B, band.size[1])).resize((W - 2 * B, h), Image.LANCZOS)
        r = band.crop((sw - B, 0, sw, band.size[1])).resize((B, h), Image.LANCZOS)
        row = Image.new('RGBA', (W, h)); row.paste(l, (0, 0)); row.paste(m, (B, 0)); row.paste(r, (W - B, 0))
        return row
    top = cols(src.crop((0, 0, sw, B)), B)                      # gora z rogami (rozety stylu 1)
    mid = cols(src.crop((0, B, sw, sh - B)), H - B)             # material z bokami az do dolu
    out.paste(top, (0, 0)); out.paste(mid, (0, B))
    return out


def shade(im, f):
    rgb = ImageEnhance.Brightness(im.convert('RGB')).enhance(f)
    rgb.putalpha(im.split()[3])
    return rgb


def main(root):
    for s in STYLES:
        d = os.path.join(root, s)
        mf = os.path.join(d, 'manifest.json')
        raw = open(mf, 'rb').read()
        crlf = b'\r\n' in raw
        m = json.loads(raw.decode('utf-8'))
        bg = Image.open(os.path.join(d, 'army_bg.png')).convert('RGBA')
        n = tab(bg)
        imgs = {'army_front_normal': n, 'army_front_hover': shade(n, 1.12), 'army_front_pressed': shade(n, 0.82)}
        atlas = Image.open(os.path.join(d, 'atlas.png')).convert('RGBA')
        for k, im in imgs.items():
            r = m['images'][k]['atlas']
            assert (r['w'], r['h']) == (W, H), (s, k, r)
            im.save(os.path.join(d, k + '.png'))
            atlas.paste(im, (r['x'], r['y']))
        if s == '1_parchment':
            # rozeta z rogu army_bg (srodek 17,17, promien ok. 8,6 px), poza kolem przezroczysta - w wolne miejsce atlasu pod wszystkimi prostokatami
            used = max(v['atlas']['y'] + v['atlas']['h'] for k, v in m['images'].items() if 'atlas' in v and k != 'rosette')
            rx, ry = 2, used + 8
            ros = Image.new('RGBA', (20, 20))
            ros.paste(bg.crop((7, 7, 27, 27)), (0, 0))
            big = Image.new('L', (80, 80))
            from PIL import ImageDraw
            ImageDraw.Draw(big).ellipse((4 * (10 - 8.7), 4 * (10 - 8.7), 4 * (10 + 8.7), 4 * (10 + 8.7)), fill=255)
            mask = big.resize((20, 20), Image.LANCZOS)
            ros.putalpha(Image.composite(ros.split()[3], Image.new('L', (20, 20)), mask))
            atlas.paste(Image.new('RGBA', (24, 24)), (rx - 2, ry - 2))
            atlas.paste(ros, (rx, ry))
            m['images']['rosette'] = {'atlas': {'x': rx, 'y': ry, 'w': 20, 'h': 20}, 'game_w': 10, 'game_h': 10, 'w': 20, 'h': 20,
                                      'note': '623s2: rozeta z rogu army_bg, poza kolem przezroczysta (rogi dziennika na pergaminie)'}
        atlas.save(os.path.join(d, 'atlas.png'))
        if s == '1_parchment':
            txt = json.dumps(m, indent=1, sort_keys=True, ensure_ascii=False)
            if crlf: txt = txt.replace('\n', '\r\n')
            open(mf, 'wb').write(txt.encode('utf-8'))   # bez konca linii na koncu pliku (jak generator 623b)
        print(s, 'ok')


if __name__ == '__main__':
    main(sys.argv[1])
