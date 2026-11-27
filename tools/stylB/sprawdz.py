# -*- coding: utf-8 -*-
# 299: kontrola stylu B wzgledem stylu 1 - wynik musi byc "0 bledow" przed wgraniem.
#  1. Zestawy z manifestem (Ekrany624 + postac/ + port/, Pasek623, Gora623): te same klucze manifestu (gora i kazdego obrazka), te same polozenia
#     w atlasie, game_w/h, nine_slice, fill, file, rozmiar atlasu; kazdy plik "file" istnieje i ma wymiary wzoru; klucze "colours" te same.
#  2. Card5 i Raport618: kazdy PNG stylu 1 ma odpowiednik o tej samej nazwie i wymiarach w 6_leather_iron.
#  3. Kazdy PNG B: walidacja jak StoryPictures.Validate w grze (sygnatura, bloki, CRC, IHDR RGBA typ 6, IDAT, IEND, nie same zera),
#     otwiera sie w PIL, nie jest calkiem przezroczysty.
#  4. Kontrast (WCAG) kolorow TEKSTU z "colours" na srednim kolorze tla, na ktorym stoja (zmierzonym w obrazkach B): min. 4,5:1;
#     akcenty (ochre, gold, port_brass) min. 1,5:1 na lozysku paska; plate_faded (napis wylaczony) min. 3:1.
# Uruchom z korzenia repo: python -I tools/stylB/sprawdz.py [--log Armoury-*.log]   (kod wyjscia 0 = 0 bledow)
import os, sys, json, struct, zlib
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import stylB_core as C

B = C.STYLE_DIR
A1 = '1_parchment'
# 299r1: pasek mapy - rodzina B 6..9 (9 = dawny styl 6); w 6-9 panele maja rozmiar ekranu 4K (inne w, game_w, nine_slice niz wzor)
PASEK_B = ['6_parchment_iron', '7_obsidian', '8_black_oak', '9_leather_iron']
PANELS = ('panel_left', 'panel_centre', 'panel_right')
ERR = []
INFO = []
MAX_SIDE = 8192


# 299r3: swiadome odstepstwa od wzoru (glob-uklad R2-13): tlo portretu przezroczyste, top_right z wlasnym 9-slice
CELOWO_PRZEZROCZYSTE = {'Gora623/6_leather_iron/portrait_bg'}
DOZWOLONE_ROZNICE = {'Gora623/6_leather_iron/top_right': ('nine_slice', 'note_299r3')}

def err(msg):
    ERR.append(msg)


def validate(b):
    """Jak StoryPictures.Validate (gra): None = dobry plik."""
    if not b:
        return 'pusty plik'
    if not any(b[i] for i in range(0, len(b), 509)) and b[-1] == 0:
        return 'same zera (plik wyzerowany na dysku)'
    if b[:8] != b'\x89PNG\r\n\x1a\n':
        return 'nie PNG'
    pos, ihdr, idat, iend = 8, False, False, False
    while pos + 12 <= len(b):
        ln = struct.unpack('>I', b[pos:pos + 4])[0]
        if ln > 0x7FFFFFFF or pos + 12 + ln > len(b):
            return 'blok PNG poza plikiem przy bajcie %d' % pos
        typ = b[pos + 4:pos + 8]
        if not all(65 <= c <= 90 or 97 <= c <= 122 for c in typ):
            return 'zly typ bloku PNG przy bajcie %d' % pos
        crc = struct.unpack('>I', b[pos + 8 + ln:pos + 12 + ln])[0]
        if zlib.crc32(b[pos + 4:pos + 8 + ln]) & 0xFFFFFFFF != crc:
            return 'zla suma CRC bloku %s' % typ.decode('ascii')
        if not ihdr:
            if typ != b'IHDR' or ln < 13:
                return 'pierwszy blok to nie IHDR'
            ihdr = True
            w, h = struct.unpack('>II', b[pos + 8:pos + 16])
            if not (0 < w <= MAX_SIDE and 0 < h <= MAX_SIDE):
                return 'wymiary %dx%d' % (w, h)
            if b[pos + 17] != 6:
                return 'PNG bez alfy (typ koloru %d, wymagany 6 = RGBA)' % b[pos + 17]
        elif typ == b'IDAT':
            idat = True
        elif typ == b'IEND':
            iend = True
            break
        pos += 12 + ln
    if not idat:
        return 'brak IDAT'
    if not iend:
        return 'brak IEND'
    return None


def check_png(path, size=None):
    try:
        b = open(path, 'rb').read()
    except Exception as e:
        err('%s: nie czyta sie (%s)' % (path, e))
        return None
    why = validate(b)
    if why:
        err('%s: %s' % (path, why))
        return None
    try:
        im = Image.open(path)
        im.load()
    except Exception as e:
        err('%s: PIL nie otwiera (%s)' % (path, e))
        return None
    if size is not None and tuple(im.size) != tuple(size):
        err('%s: wymiary %dx%d, wzor %dx%d' % (path, im.size[0], im.size[1], size[0], size[1]))
    a = np.asarray(im.convert('RGBA'))
    if a[..., 3].max() == 0 and not any(path.replace(chr(92), '/').endswith(c.split('/', 1)[0] + '/' + c.split('/', 1)[1] + '.png') for c in CELOWO_PRZEZROCZYSTE):
        err('%s: calkiem przezroczysty' % path)
    return a


def rel(p):
    return os.path.relpath(p, C.IMAGES).replace('\\', '/')


def compare_set(root, sub='', folder=None, free=()):
    d1 = os.path.join(C.IMAGES, root, A1, sub)
    dB = os.path.join(C.IMAGES, root, folder or B, sub)
    name = '%s/%s%s' % (root, folder or B, ('/' + sub) if sub else '')
    if not os.path.isfile(os.path.join(dB, 'manifest.json')):
        err('%s: brak manifest.json' % name)
        return None
    m1 = json.load(open(os.path.join(d1, 'manifest.json'), encoding='utf-8'))
    mB = json.load(open(os.path.join(dB, 'manifest.json'), encoding='utf-8'))
    if set(m1) != set(mB):
        err('%s: klucze manifestu %s != %s' % (name, sorted(mB), sorted(m1)))
    if set(m1.get('colours', {})) != set(mB.get('colours', {})):
        err('%s: klucze colours rozne: brak %s, nadmiar %s' % (name, sorted(set(m1['colours']) - set(mB['colours'])), sorted(set(mB['colours']) - set(m1['colours']))))
    if m1.get('atlas') != mB.get('atlas'):
        err('%s: atlas %s != %s' % (name, mB.get('atlas'), m1.get('atlas')))
    i1, iB = m1['images'], mB['images']
    # 299r1: dozwolone tylko w B - osobne pliki 4K przycinane 1:1 ("crop" = px PNG na jednostke gry) i pola pergaminu spod ramy
    # (fill = obrazek "crop" z tego zestawu, fill_fallback = obrazek wzoru, fill_inset w px), pliki "file" w 2x pikseli wzoru
    onlyB = sorted(k for k in set(iB) - set(i1) if 'crop' in iB[k] and 'file' in iB[k])
    # 299r3 (R2-60..R2-68): obrazki tylko w B ("b_only" + osobny plik): rama B, cien, winieta, tloczenie, oprawa herbu, przyciski B, ryciny
    bOnly = sorted(k for k in set(iB) - set(i1) - set(onlyB) if iB[k].get('b_only') and 'file' in iB[k])
    for k in bOnly:
        e = iB[k]
        if abs(e['w'] - 2 * e['game_w']) > 0.5 or abs(e['h'] - 2 * e['game_h']) > 0.5:
            err('%s/%s: b_only %sx%s px nie jest 2 px/j. (game %sx%s)' % (name, k, e['w'], e['h'], e['game_w'], e['game_h']))
        ns = e.get('nine_slice')
        if ns and (ns.get('left', 0) + ns.get('right', 0) >= e['w'] or ns.get('top', 0) + ns.get('bottom', 0) >= max(e['h'], 1) + (0 if 'top' in ns else 10 ** 6)):
            err('%s/%s: b_only nine_slice %s nie miesci sie w %sx%s' % (name, k, ns, e['w'], e['h']))
        if 'fill' in e and (e['fill'] not in onlyB or e.get('fill_fallback') not in i1):
            err('%s/%s: b_only zle fill/fill_fallback %s/%s' % (name, k, e.get('fill'), e.get('fill_fallback')))
    onlyB = sorted(set(onlyB) | set(bOnly))
    if set(i1) != set(iB) - set(onlyB):
        err('%s: obrazki - brak %s, nadmiar %s' % (name, sorted(set(i1) - set(iB)), sorted(set(iB) - set(i1) - set(onlyB))))
    for k in onlyB:
        e = iB[k]
        if 'crop' not in e:
            continue
        if abs(e['w'] - e['game_w'] * e['crop']) > 0.5 or abs(e['h'] - e['game_h'] * e['crop']) > 0.5:
            err('%s/%s: crop %s nie zgadza sie z w/h %sx%s i game %sx%s' % (name, k, e['crop'], e['w'], e['h'], e['game_w'], e['game_h']))
    extraF = ('fill_fallback', 'fill_inset')
    for k in sorted(set(i1) & set(iB)):
        e1, eB = i1[k], iB[k]
        dozw = DOZWOLONE_ROZNICE.get(name + '/' + k, ())   # 299r3: swiadome odstepstwa od wzoru
        if set(e1) - set(dozw) != set(eB) - set(extraF) - set(dozw):
            err('%s/%s: klucze %s != %s' % (name, k, sorted(eB), sorted(e1)))
        if 'fill_inset' in eB or 'fill_fallback' in eB:
            if eB.get('fill') not in onlyB or 'crop' not in iB.get(eB.get('fill'), {}) or eB.get('fill_fallback') not in i1 or not (0 < eB.get('fill_inset', 0) < min(eB['nine_slice'].values() or [1]) + 1):
                err('%s/%s: zle fill/fill_fallback/fill_inset %s/%s/%s' % (name, k, eB.get('fill'), eB.get('fill_fallback'), eB.get('fill_inset')))
        for f in ('atlas', 'game_w', 'game_h', 'nine_slice', 'fill', 'file', 'w', 'h'):
            if f in dozw:
                continue
            if k in free and f in ('game_w', 'nine_slice', 'w'):
                if f == 'game_w' and eB.get('w') != 2 * eB.get('game_w', 0):
                    err('%s/%s: game_w %s nie jest polowa w %s' % (name, k, eB.get('game_w'), eB.get('w')))
                continue
            elif f == 'fill' and 'fill_inset' in eB:
                continue
            elif f in ('w', 'h') and 'file' in eB and eB.get(f) == 2 * (e1.get(f) or -1):
                continue
            if e1.get(f) != eB.get(f):
                err('%s/%s: %s = %s, wzor %s' % (name, k, f, eB.get(f), e1.get(f)))
    atlas = None
    if mB.get('atlas'):
        ai = mB['atlas']
        atlas = check_png(os.path.join(dB, ai.get('file', 'atlas.png')), (ai['w'], ai['h']))
    n = 0
    for k, e in iB.items():
        if 'file' in e:
            p = os.path.join(dB, e['file'])
            if 'w' in e and 'h' in e:
                size = (e['w'], e['h'])
            elif 'atlas' in e:
                size = (e['atlas']['w'], e['atlas']['h'])
            else:
                size = Image.open(os.path.join(d1, e['file'])).size
                pb = Image.open(p).size if os.path.isfile(p) else size
                if pb == (2 * size[0], 2 * size[1]):
                    size = pb   # 299r1: plik w 2x pikseli (ostry w 4K), game_w/h jak wzor
            if not os.path.isfile(p):
                err('%s: brak pliku %s' % (name, e['file']))
            else:
                check_png(p, size)
                n += 1
        if 'atlas' in e and atlas is not None:
            r = e['atlas']
            cut = atlas[r['y']:r['y'] + r['h'], r['x']:r['x'] + r['w']]
            if cut[..., 3].max() == 0 and (name + '/' + k) not in CELOWO_PRZEZROCZYSTE:
                err('%s/%s: wycinek atlasu pusty' % (name, k))
    INFO.append('%s: %d obrazkow w manifescie, %d plikow, atlas %s - porownane z %s' % (name, len(iB), n, 'TAK' if atlas is not None else '-', A1))
    return mB


def compare_files(root):
    d1 = os.path.join(C.IMAGES, root)
    dB = os.path.join(d1, B)
    n = 0
    for f in sorted(os.listdir(d1)):
        if not f.lower().endswith('.png'):
            continue
        p1 = os.path.join(d1, f)
        pB = os.path.join(dB, f)
        if not os.path.isfile(pB):
            err('%s/%s: brak %s' % (root, B, f))
            continue
        s1 = Image.open(p1).size
        sB = Image.open(pB).size
        # 299r1: karty B w 2 px/j. (wzor 1,5 px/j.) - ta sama proporcja, wiecej pikseli (prefab ma staly rozmiar, obrazek rozciagany)
        if sB != s1 and abs(sB[0] / s1[0] - sB[1] / s1[1]) < 0.01 and sB[0] > s1[0]:
            s1 = sB
        check_png(pB, s1)
        n += 1
    extra = [f for f in os.listdir(dB) if f.lower().endswith('.png') and not os.path.isfile(os.path.join(d1, f))]
    if extra:
        err('%s/%s: pliki bez odpowiednika w stylu 1: %s' % (root, B, extra))
    INFO.append('%s/%s: %d plikow o nazwach i wymiarach stylu 1' % (root, B, n))


def mean_of(path_or_arr, box=(0.3, 0.7, 0.3, 0.7), atlas_rect=None):
    a = path_or_arr
    if isinstance(a, str):
        a = np.asarray(Image.open(a).convert('RGBA'))
    if atlas_rect is not None:
        r = atlas_rect
        a = a[r['y']:r['y'] + r['h'], r['x']:r['x'] + r['w']]
    h, w = a.shape[:2]
    reg = a[int(h * box[2]):max(int(h * box[2]) + 1, int(h * box[3])), int(w * box[0]):max(int(w * box[0]) + 1, int(w * box[1]))]
    rgb = reg[..., :3].reshape(-1, 3).astype(np.float64)
    al = reg[..., 3].reshape(-1).astype(np.float64) / 255
    if al.sum() <= 0:
        return None
    m = (rgb * al[:, None]).sum(0) / al.sum()
    return '#%02x%02x%02x' % tuple(int(round(v)) for v in m)


def over_hex(fg, a, bg):
    f, b = C.hexc(fg), C.hexc(bg)
    m = f * a + b * (1 - a)
    return '#%02x%02x%02x' % tuple(int(round(v)) for v in m)


def need(col, bg, label, minimum=4.5):
    if bg is None:
        err('kontrast %s: brak tla' % label)
        return
    c = C.contrast(col[:7], bg)
    line = 'kontrast %-44s %s na %s = %.2f:1' % (label, col[:7], bg, c)
    if c < minimum:
        err(line + ' (< %.1f)' % minimum)
    else:
        INFO.append(line)


def contrast_checks(mE, mP, mG):
    dE = os.path.join(C.IMAGES, 'Ekrany624', B)
    at = np.asarray(Image.open(os.path.join(dE, 'atlas.png')).convert('RGBA'))
    im = mE['images']
    cE = mE['colours']
    parch = mean_of(at, atlas_rect=im['sheet_fill']['atlas'])
    INFO.append('tlo: srodek pergaminu B (sheet_fill) = %s (projekt %s)' % (parch, C.PARCH))
    # 299 recenzja: tylko kolory TEKSTU (ochre, gold, port_brass to akcenty - pasek XP, suwak, ramki slotow; osobny prog nizej)
    ink_keys = ['ink', 'ink_desc', 'faded', 'rubric', 'green', 'enc_faded', 'quest_old', 'link_hover', 'inv_gold_dark', 'inv_worn',
                'inv_bad', 'inv_very_good']
    for k in ink_keys:
        need(cE[k], parch, 'Ekrany %s na pergaminie' % k)
        need(cE[k], C.PARCH, 'Ekrany %s na %s (projekt)' % (k, C.PARCH))
    # wiersze listy (polprzezroczyste nakladki na pergaminie)
    for rk in ('row_light', 'row_alt', 'row_ext', 'row_hover', 'row_sel'):
        r = im[rk]['atlas']
        cut = at[r['y']:r['y'] + r['h'], r['x']:r['x'] + r['w']]
        a = float(cut[r['h'] // 2, r['w'] // 2, 3]) / 255
        fg = '#%02x%02x%02x' % tuple(int(v) for v in cut[r['h'] // 2, r['w'] // 2, :3])
        bg = over_hex(fg, a, parch)
        for k in ('ink', 'ink_desc', 'rubric', 'green'):
            need(cE[k], bg, 'Ekrany %s na %s' % (k, rk))
    # akcenty (nie tekst): widoczne na pergaminie i na lozysku paska (PtBarBack #2B1D12 alfa 0x66) - min. 1,5:1
    need(cE['ochre'], over_hex('#2b1d12', 0x66 / 255.0, parch), 'akcent ochre na lozysku paska XP (PtBarBack)', 1.5)
    need(cE['gold'], over_hex('#2b1d12', 0x80 / 255.0, parch), 'akcent gold (suwak) na torze PortTrack', 1.5)
    need(cE['port_brass'], parch, 'akcent port_brass (ramki, podkreslenie) na pergaminie', 2.0)
    # ciemny atrament na tabliczkach z grawerem (mosiadz sredni) i na zakladce aktywnej (pergamin)
    for k in ('tab_selected', 'band_title', 'cartouche', 'search_field'):
        bg = mean_of(at, box=(0.35, 0.65, 0.35, 0.65), atlas_rect=im[k]['atlas'])
        need(cE['ink'], bg, 'Ekrany ink na %s' % k)
    # jasny napis (PlatePass, kolory plate*) na klikalnej skorze: przyciski zwykle, zakladki nieaktywne, naglowki kolumn
    for k in ('btn_parch_normal', 'btn_parch_hover', 'btn_parch_pressed', 'tab_normal', 'tab_hover', 'sort_bar'):
        bg = mean_of(at, box=(0.35, 0.65, 0.35, 0.65), atlas_rect=im[k]['atlas'])
        for pk in ('plate', 'plate_hover', 'plate_rubric', 'plate_green'):
            need(cE[pk], bg, 'Ekrany %s na %s' % (pk, k))
        need(cE['plate_faded'], bg, 'Ekrany plate_faded na %s' % k, 3.0)
    # jasny napis na Done (zelazo) i akcji glownej (emalia)
    for k in ('btn_wax_green', 'btn_wax_red'):
        bg = mean_of(at, box=(0.35, 0.65, 0.35, 0.65), atlas_rect=im[k]['atlas'])
        need('#f6ebd3', bg, 'napis na %s (FgOnWax)' % k)
        need(cE['light'], bg, 'Ekrany light na %s' % k)
    # postac: atrament na kaflach
    dPo = os.path.join(dE, 'postac')
    mPo = json.load(open(os.path.join(dPo, 'manifest.json'), encoding='utf-8'))
    atPo = np.asarray(Image.open(os.path.join(dPo, 'atlas.png')).convert('RGBA'))
    for k in ('name_btn', 'name_btn_hover', 'name_btn_pressed'):
        bg = mean_of(atPo, box=(0.3, 0.7, 0.3, 0.7), atlas_rect=mPo['images'][k]['atlas'])
        need(cE['plate'], bg, 'postac plate (imie) na %s' % k)
    for k in ('tile', 'tile_hover', 'tile_sel', 'attr', 'attr_sel', 'perk_empty'):
        bg = mean_of(atPo, box=(0.3, 0.7, 0.3, 0.7), atlas_rect=mPo['images'][k]['atlas'])
        need(cE['ink'], bg, 'postac ink na %s' % k)
        if k.startswith('attr'):
            need(cE['rubric'], bg, 'postac rubric (liczba) na %s' % k)
    # port: przyciski
    dPt = os.path.join(dE, 'port')
    mPt = json.load(open(os.path.join(dPt, 'manifest.json'), encoding='utf-8'))
    atPt = np.asarray(Image.open(os.path.join(dPt, 'atlas.png')).convert('RGBA'))
    need(cE['plate'], mean_of(atPt, box=(0.35, 0.65, 0.35, 0.65), atlas_rect=mPt['images']['btn_side']['atlas']), 'port plate na btn_side')
    need(cE['ink'], mean_of(atPt, box=(0.3, 0.7, 0.55, 0.8), atlas_rect=mPt['images']['roster']['atlas']), 'port ink na roster (kartusz)')
    need('#f6ebd3', mean_of(atPt, box=(0.35, 0.65, 0.35, 0.65), atlas_rect=mPt['images']['btn_buy']['atlas']), 'napis na btn_buy')
    need('#f6ebd3', mean_of(atPt, box=(0.35, 0.65, 0.35, 0.65), atlas_rect=mPt['images']['btn_sell']['atlas']), 'napis na btn_sell')
    # dymek: papier
    tip = mean_of(os.path.join(C.IMAGES, 'Card5', B, 'card5_tip_paper.png'))
    need(cE['ink'], tip, 'atrament na papierze dymku (card5_tip_paper)')
    need('#4a2e18', tip, 'tekst dymku #4A2E18 na papierze')
    # Pasek: jasny tekst na panelach
    for fd, mPx in mP.items():
        dP = os.path.join(C.IMAGES, 'Pasek623', fd)
        cP = mPx['colours']
        for pk in ('panel_left', 'panel_centre', 'panel_right'):
            bg = mean_of(os.path.join(dP, pk + '.png'), box=(0.1, 0.9, 0.35, 0.8))
            for k in ('text', 'icon', 'warning'):
                # 299r1: czerwien ostrzezenia na jasnym pergaminie C1 - 3:1 (jak styl 1: kolor + liczba, nie sam tekst)
                need(cP[k], bg, 'Pasek %s %s na %s' % (fd[:2], k, pk), 3.0 if k == 'warning' else 4.5)
        for k in ('btn_launch_normal', 'btn_launch_hover', 'btn_launch_pressed'):
            need(cP['launch_text'], mean_of(os.path.join(dP, k + '.png'), box=(0.3, 0.7, 0.3, 0.7)), 'Pasek %s launch_text na %s' % (fd[:2], k))
    # Gora: ciemny tekst na pergaminie paneli
    dG = os.path.join(C.IMAGES, 'Gora623', B)
    cG = mG['colours']
    for pk, keys in (('top_left', ('text', 'text_dark', 'change_positive', 'change_negative', 'warning_text', 'gold')),
                     ('top_right', ('text', 'name_player', 'name_ally', 'name_enemy', 'name_neutral', 'hover')),
                     ('enc_half_l', ('text', 'name_ally', 'name_enemy')), ('enc_half_r', ('text', 'name_ally', 'name_enemy')),
                     ('enc_centre', ('text', 'text_dark', 'change_positive', 'change_negative'))):
        bg = mean_of(os.path.join(dG, pk + '.png'), box=(0.2, 0.8, 0.2, 0.6))
        for k in keys:
            need(cG[k], bg, 'Gora %s na %s' % (k, pk))
    atG = np.asarray(Image.open(os.path.join(dG, 'atlas.png')).convert('RGBA'))
    need(cG['strip_chars'], mean_of(atG, atlas_rect=mG['images']['strip_chars']['atlas']), 'Gora strip_chars na strip_chars')
    need(cG['strip_parties'], mean_of(atG, atlas_rect=mG['images']['strip_parties']['atlas']), 'Gora strip_parties na strip_parties')
    # karty: atrament (Card5 #4A2E18 i Ink624) na srodku kart
    for f in ('Card5/%s/card5_heraldic.png', 'Card5/%s/card5_heraldic_tall.png', 'Raport618/%s/raport618_heraldic.png', 'Raport618/%s/raport618_scroll.png'):
        bg = mean_of(os.path.join(C.IMAGES, f % B), box=(0.3, 0.7, 0.35, 0.75))
        need('#4a2e18', bg, 'karta %s - atrament #4A2E18' % (f % B).split('/')[-1])
        need(cE['ink'], bg, 'karta %s - ink' % (f % B).split('/')[-1])


# 299r5 (kryt-r4 R4-71): etykiety przyciskow kart w 1 linii - przycisk B 200 j. (napis 156 j.) albo sam w rzedzie 404 j. (napis 360 j.),
# pismo 20 (Galahad ok. 0,47 pisma na znak). Dluzsza niz szeroki przycisk = BLAD (bylaby przycieta z wielokropkiem); dluzsza niz waski = INFO.
LABEL_NARROW = int(156 * 0.95 / (20 * 0.47))
LABEL_WIDE = int(360 * 0.95 / (20 * 0.47))
LABEL_RX = __import__('re').compile(r'(?:new\s+Card5ButtonVM\(|CloseButton\(\s*vm\s*,\s*\w+\s*,\s*)"([^"\\]{1,120})"')


def check_labels():
    src = os.path.join(os.path.dirname(C.IMAGES), 'src')
    n = wide = 0
    for fn in sorted(os.listdir(src)):
        if not fn.endswith('.cs'):
            continue
        with open(os.path.join(src, fn), encoding='utf-8', errors='replace') as f:
            txt = f.read()
        for m in LABEL_RX.finditer(txt):
            t = m.group(1)
            n += 1
            if len(t) > LABEL_WIDE:
                err('etykieta przycisku karty za dluga (%d > %d znakow, nawet szeroki przycisk): %s "%s"' % (len(t), LABEL_WIDE, fn, t))
            elif len(t) > LABEL_NARROW:
                wide += 1
    INFO.append('etykiety przyciskow kart: %d sprawdzonych, %d na szeroki przycisk (> %d znakow), limit %d' % (n, wide, LABEL_NARROW, LABEL_WIDE))


# recenzja r5 pkt 3: napisy przyciskow z gry i kroniki (nie stale z kodu) - Card5.LogClipped pisze do logu Armoury linie
# "przycisk B przyciety (N znakow): 'pelny' -> 'widoczny'". --log <Armoury-*.log> (albo najnowszy log z Modules/Armoury gry) - kazdy taki napis = UWAGA.
CLIP_RX = __import__('re').compile(r"przycisk B przyciety \((\d+) znakow\): '(.*)' -> '(.*)'\.")
GAME_MOD = r'C:/Program Files (x86)/Steam/steamapps/common/Mount & Blade II Bannerlord/Modules/Armoury'


def check_game_log(path=None):
    import glob
    if path is None:
        logs = sorted(glob.glob(os.path.join(GAME_MOD, 'Armoury-*.log')), key=os.path.getmtime)
        path = logs[-1] if logs else None
    if not path or not os.path.isfile(path):
        INFO.append('log gry: brak - napisy przyciskow z gry niesprawdzone')
        return
    seen = {}
    with open(path, encoding='utf-8', errors='replace') as f:
        for ln in f:
            m = CLIP_RX.search(ln)
            if m:
                seen[m.group(2)] = m.group(3)
    INFO.append('log gry %s: %d napisow przyciskow B przycietych' % (os.path.basename(path), len(seen)))
    for full, shown in sorted(seen.items()):
        INFO.append('  UWAGA przycisk przyciety (%d znakow): "%s" -> "%s"' % (len(full), full, shown))


def check_card_b():
    """299r5: grafika kart B (Card5/6_leather_iron/b) - rama 9-slice 112 px, ryciny dla kazdego rodzaju z kodu (CardArt299.Engravings)."""
    import json, re
    d = os.path.join(C.IMAGES, 'Card5', B, 'b')
    try:
        man = json.load(open(os.path.join(d, 'manifest.json'), encoding='utf-8'))['images']
    except Exception as e:
        err('Card5/b: manifest (%s)' % e)
        return
    fr = man.get('card_frame')
    if not fr or fr.get('nine') != [112, 112, 112, 112] or (fr.get('w'), fr.get('h')) != (288, 288):
        err('Card5/b card_frame: zly 9-slice/rozmiar %s' % (fr,))
    art = os.path.join(os.path.dirname(C.IMAGES), 'src', 'MenuCard622.Art299.cs')
    kinds = []
    try:
        m = re.search(r'Engravings\s*=\s*\{([^}]*)\}', open(art, encoding='utf-8').read())
        kinds = re.findall(r'"(\w+)"', m.group(1)) if m else []
    except Exception as e:
        err('Art299: %s' % e)
    for k in kinds:
        e = man.get('engr_' + k)
        if not e:
            err('Card5/b: brak ryciny engr_%s (CardArt299.Engravings)' % k)
            continue
        check_png(os.path.join(d, e['file']), (e['w'], e['h']))
    for k, e in man.items():
        check_png(os.path.join(d, e['file']), (e['w'], e['h']))


def main():
    check_labels()
    log = sys.argv[sys.argv.index('--log') + 1] if '--log' in sys.argv[:-1] else None
    check_game_log(log)
    check_card_b()
    mE = compare_set('Ekrany624')
    compare_set('Ekrany624', 'postac')
    compare_set('Ekrany624', 'port')
    mP = {}
    for fd in PASEK_B:
        mx = compare_set('Pasek623', folder=fd, free=PANELS)
        if mx is not None:
            mP[fd] = mx
    mG = compare_set('Gora623')
    compare_files('Card5')
    compare_files('Raport618')
    # tip_paper Ekrany == card5_tip_paper (ten sam papier)
    if mE is not None:
        r = mE['images']['tip_paper']['atlas']
        at = np.asarray(Image.open(os.path.join(C.IMAGES, 'Ekrany624', B, 'atlas.png')).convert('RGBA')).astype(int)
        tp = np.asarray(Image.open(os.path.join(C.IMAGES, 'Card5', B, 'card5_tip_paper.png')).convert('RGBA')).astype(int)
        dmax = np.abs(at[r['y']:r['y'] + r['h'], r['x']:r['x'] + r['w']] - tp).max()
        if dmax > 2:
            err('tip_paper (Ekrany) rozny od Card5/card5_tip_paper (max roznica %d)' % dmax)
    if mE is not None and mP and mG is not None:
        contrast_checks(mE, mP, mG)
    for l in INFO:
        print(l)
    print('')
    for e in ERR:
        print('BLAD: ' + e)
    print('sprawdz.py (299 styl B): %d bledow' % len(ERR))
    return 1 if ERR else 0


if __name__ == '__main__':
    sys.exit(main())
