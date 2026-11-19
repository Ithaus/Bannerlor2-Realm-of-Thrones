# -*- coding: utf-8 -*-
"""
624 - grafika ekranu PORTU / FLOTY Naval (GauntletPortScreen) - podfolder Images/Ekrany624/1_parchment/port/.

Kontrakt C#: ScreenSkin624.Port.cs pobiera Get("port/<nazwa>") (ScreenSkinAssets624 - manifest + atlas podfolderu przy pierwszym uzyciu).
Obrazki w DOKLADNYM rozmiarze pedzli NavalDLC (warstwa pedzla rysuje jeden sprite rozciagniety na caly przycisk - bez 9 wycinkow silnika,
wiec proporcje rogow musza sie zgadzac z rozmiarem przycisku):
  btn_side  - Repair / Repair All / Send To Clan (Port.Side.Button.Base: port_side_button_fill 249x56)  <- btn_parch_normal (tabliczka ze sznurem)
  btn_buy   - Buy  (Port.Main.Button.Base: port_main_button_fill 290x56)                                 <- btn_wax_green (zielony wosk)
  btn_sell  - Sell (290x56)                                                                               <- btn_wax_red (czerwony wosk)
  roster    - naglowki flot u gory (Port.Roster.Button.Background: port_roster_button_background 478x91) <- cartouche (kartusz nazwy)
              w dolnych 70 j. pola (przycisk wisi 21 j. nad gorna krawedzia ekranu - VisualDefinition RosterButton)
Zrodlo: wspolny atlas Images/Ekrany624/1_parchment (rysuj_wspolne624.py) - 3 wycinki (lewy rog, srodek, prawy rog) przeskalowane do nowej
wysokosci jednakowo, srodek rozciagniety w poziomie (rogi bez znieksztalcen). PNG = 2x jednostek gry, RGBA.
Uzycie (z katalogu repo):  python -I tools/ekrany624/port.py
"""
import json
import os

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..'))
SRC = os.path.join(REPO, 'Armoury', 'Images', 'Ekrany624', '1_parchment')
OUT = os.path.join(SRC, 'port')


def crop(name):
    mf = json.load(open(os.path.join(SRC, 'manifest.json'), encoding='utf-8'))
    e = mf['images'][name]
    r = e['atlas']
    at = Image.open(os.path.join(SRC, mf['atlas']['file'])).convert('RGBA')
    ns = e.get('nine_slice', {})
    return at.crop((r['x'], r['y'], r['x'] + r['w'], r['y'] + r['h'])), ns.get('left', 0), ns.get('right', 0)


def three(src, sl, sr, w, h):
    """3 wycinki: rogi przeskalowane jednakowo (k = h / wysokosc zrodla), srodek rozciagniety do szerokosci w."""
    k = h / float(src.height)
    lw, rw = max(1, round(sl * k)), max(1, round(sr * k))
    left = src.crop((0, 0, sl, src.height)).resize((lw, h), Image.LANCZOS)
    right = src.crop((src.width - sr, 0, src.width, src.height)).resize((rw, h), Image.LANCZOS)
    mid = src.crop((sl, 0, src.width - sr, src.height)).resize((max(1, w - lw - rw), h), Image.LANCZOS)
    out = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    out.paste(left, (0, 0))
    out.paste(mid, (lw, 0))
    out.paste(right, (w - rw, 0))
    return out


def main():
    os.makedirs(OUT, exist_ok=True)
    items = []
    im, l, r = crop('btn_parch_normal')
    items.append(('btn_side', three(im, l, r, 498, 112), 'Repair / Repair All / Send To Clan - tabliczka ze sznurem 249x56'))
    im, l, r = crop('btn_wax_green')
    items.append(('btn_buy', three(im, l, r, 580, 112), 'Buy - zielony wosk 290x56'))
    im, l, r = crop('btn_wax_red')
    items.append(('btn_sell', three(im, l, r, 580, 112), 'Sell - czerwony wosk 290x56'))
    im, l, r = crop('cartouche')
    # przycisk floty wisi u gory ekranu: VisualDefinition RosterButton MarginTop -21 (wybrany -5) - gorne 21 j. obrazka gry jest poza ekranem;
    # kartusz w dolnych 70 j. (gora przezroczysta), wiec caly widoczny, a wybrany naglowek zjezdza o 16 j. nizej (jak w grze)
    ros = Image.new('RGBA', (956, 182), (0, 0, 0, 0))
    ros.paste(three(im, l, r, 956, 140), (0, 42))
    items.append(('roster', ros, 'naglowek floty - kartusz 478x70 w polu 478x91 (gorne 21 j. przezroczyste)'))

    # pakowanie polkowe w 2048 szer.
    pad, width = 2, 2048
    x = y = shelf = 0
    pos = {}
    for name, img, _ in sorted(items, key=lambda t: -t[1].height):
        if x + img.width + pad > width:
            x, y, shelf = 0, y + shelf + pad, 0
        pos[name] = (x, y)
        x += img.width + pad
        shelf = max(shelf, img.height)
    ah = 1
    while ah < y + shelf:
        ah *= 2
    atlas = Image.new('RGBA', (width, ah), (0, 0, 0, 0))
    meta = {}
    for name, img, desc in items:
        atlas.paste(img, pos[name])
        meta[name] = {'atlas': {'x': pos[name][0], 'y': pos[name][1], 'w': img.width, 'h': img.height},
                      'game_w': img.width / 2.0, 'game_h': img.height / 2.0, 'desc': desc}
    atlas.save(os.path.join(OUT, 'atlas.png'), optimize=True)
    man = {'version': '624-port', 'atlas': {'file': 'atlas.png', 'w': width, 'h': ah}, 'images': meta}
    with open(os.path.join(OUT, 'manifest.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(man, f, indent=1, sort_keys=True)
    chk = Image.open(os.path.join(OUT, 'atlas.png'))
    assert chk.mode == 'RGBA', 'atlas nie RGBA'
    print('atlas.png', chk.size, chk.mode, os.path.getsize(os.path.join(OUT, 'atlas.png')), 'B;', len(items), 'obrazki')


if __name__ == '__main__':
    main()
