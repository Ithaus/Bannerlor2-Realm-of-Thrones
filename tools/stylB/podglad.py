# -*- coding: utf-8 -*-
# 299: arkusze podgladu (JPG) wszystkich obrazkow stylu B: kazdy obrazek z manifestu na tle skory (B) i obok ten sam ze stylu 1,
# plus proba "ekranu" (tlo, belka, arkusz, przyciski, wiersze z tekstem) do porownania z makietami 298.
# Uruchom: python -I tools/stylB/podglad.py <katalog_wyjscia>
import os, sys, json
import numpy as np
from PIL import Image, ImageDraw, ImageFont
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import stylB_core as C

SETS = [('Ekrany624', ''), ('Ekrany624', 'postac'), ('Ekrany624', 'port'), ('Pasek623', ''), ('Gora623', '')]
FONT = 'C:/Windows/Fonts/arial.ttf'


def font(sz):
    try:
        return ImageFont.truetype(FONT, sz)
    except Exception:
        return ImageFont.load_default()


def checker(w, h, a='#3a5a3a', b='#466646', s=16):
    yy, xx = np.mgrid[0:h, 0:w]
    m = ((yy // s + xx // s) % 2)[..., None]
    return np.where(m, C.hexc(a), C.hexc(b)).astype(np.uint8)


def sheet_for(root, sub, out_path, maxw=2400):
    d1 = os.path.join(C.IMAGES, root, '1_parchment', sub)
    dB = os.path.join(C.IMAGES, root, C.STYLE_DIR, sub)
    Z1, ZB = C.Zestaw(d1), C.Zestaw(dB)
    keys = sorted(ZB.imgs.keys())
    cells = []
    for k in keys:
        b = ZB.cut(k)
        o = Z1.cut(k)
        h, w = b.shape[:2]
        s = min(1.0, 460.0 / max(w, h * 2.2))
        nw, nh = max(1, int(w * s)), max(1, int(h * s))
        cells.append((k, C.to_pil(o).resize((nw, nh), Image.LANCZOS), C.to_pil(b).resize((nw, nh), Image.LANCZOS)))
    x = y = 0
    rowh = 0
    pos = []
    for k, o, b in cells:
        cw, ch = max(o.width * 2 + 12, 150), o.height + 22
        if x + cw > maxw:
            x = 0
            y += rowh + 10
            rowh = 0
        pos.append((x, y))
        x += cw + 14
        rowh = max(rowh, ch)
    H = y + rowh + 10
    canvas = Image.fromarray(checker(maxw, H)).convert('RGBA')
    dr = ImageDraw.Draw(canvas)
    f = font(13)
    for (k, o, b), (x, y) in zip(cells, pos):
        canvas.alpha_composite(o, (x, y + 18))
        canvas.alpha_composite(b, (x + o.width + 12, y + 18))
        dr.text((x, y + 2), k + ' %dx%d' % ZB.size(k), font=f, fill=(255, 255, 255, 255))
    canvas.convert('RGB').save(out_path, quality=88)
    return out_path


def mock_screen(out_path):
    """Proba ekranu w B ze wspolnych obrazkow (polozenia jak w makiecie Krolestwa 1:1 w jednostkach 1080p, obrazki 2x zmniejszone)."""
    dB = os.path.join(C.IMAGES, 'Ekrany624', C.STYLE_DIR)
    Z = C.Zestaw(dB)
    W, H = 1920, 1080
    base = Z.cut('screen_linen')
    top = Z.cut('top_arras')
    base = C.place(base, C.resize(top, 1920, 150), 0, 0)

    def nine(key, w, h):
        e = Z.imgs[key]
        ns = e['nine_slice']
        img = Z.cut(key)
        if e.get('fill'):
            fill = Z.cut(e['fill'])
        else:
            fill = None
        L, R, T, B = ns['left'], ns['right'], ns.get('top', 0), ns.get('bottom', 0)
        sh, sw = img.shape[:2]
        W2, H2 = w * 2, h * 2
        out = np.zeros((H2, W2, 4), np.float32)
        if T == 0:
            out = C.place(out, C.resize(img[:, :L], L, H2), 0, 0)
            out = C.place(out, C.resize(img[:, L:sw - R], W2 - L - R, H2), L, 0)
            out = C.place(out, C.resize(img[:, sw - R:], R, H2), W2 - R, 0)
        else:
            mid = C.resize(fill if fill is not None else img[T:sh - B, L:sw - R], W2 - L - R, H2 - T - B)
            out = C.place(out, mid, L, T)
            out = C.place(out, C.resize(img[:T, L:sw - R], W2 - L - R, T), L, 0)
            out = C.place(out, C.resize(img[sh - B:, L:sw - R], W2 - L - R, B), L, H2 - B)
            out = C.place(out, C.resize(img[T:sh - B, :L], L, H2 - T - B), 0, T)
            out = C.place(out, C.resize(img[T:sh - B, sw - R:], R, H2 - T - B), W2 - R, T)
            out = C.place(out, img[:T, :L], 0, 0)
            out = C.place(out, img[:T, sw - R:], W2 - R, 0)
            out = C.place(out, img[sh - B:, :L], 0, H2 - B)
            out = C.place(out, img[sh - B:, sw - R:], W2 - R, H2 - B)
        return C.resize(out, w, h)

    def put(key, x, y, w, h, nine_ok=True):
        e = Z.imgs[key]
        img = nine(key, w, h) if (nine_ok and 'nine_slice' in e) else C.resize(Z.cut(key), w, h)
        C.place(base, img, x, y)

    put('sheet', 20, 192, 692, 762)
    put('sheet', 712, 192, 1188, 762)
    put('cartouche', 760, 40, 400, 68)
    for i, t in enumerate(['normal', 'selected', 'hover', 'normal', 'normal']):
        put('tab_' + t, 320 + i * 184, 108 + (0 if t == 'selected' else 6), 176, 52 if t == 'selected' else 46)
    put('sort_bar', 44, 216, 640, 40, False)
    for i in range(7):
        y = 262 + i * 88
        put('row_sel' if i == 0 else ('row_alt' if i % 2 else 'row_light'), 44, y, 620, 80, False)
        put('portrait_slot', 58, y + 4, 76, 72, False)
    put('band_title', 1160, 180, 300, 40)
    put('btn_wax_red', 1478, 610, 340, 46)
    put('btn_parch_normal', 1478, 680, 340, 46)
    put('btn_wax_green', 810, 1000, 300, 56)
    put('section_rule', 1080, 236, 300, 16)
    put('divider_ink', 1480, 236, 300, 12)
    put('medallion_normal', 1210, 30, 48, 48, False)
    put('seal_round', 1478, 608, 52, 52, False)
    for i, k in enumerate(['icon_coin', 'icon_crown', 'icon_book', 'icon_scroll', 'icon_star7', 'icon_ship']):
        put(k, 1080 + i * 50, 300, 40, 40, False)
    put('bar_empty', 920, 690, 320, 16, False)
    put('fill_green', 920, 690, 120, 16, False)
    put('search_field', 1080, 360, 300, 40)
    put('frame_cord', 760, 260, 220, 520)
    im = C.to_pil(base).convert('RGB')
    dr = ImageDraw.Draw(im)
    cols = json.load(open(os.path.join(dB, 'manifest.json'), encoding='utf-8'))['colours']
    f = ImageFont.truetype('C:/Windows/Fonts/bahnschrift.ttf', 23) if os.path.exists('C:/Windows/Fonts/bahnschrift.ttf') else font(23)
    names = ['Crakehall', 'Cornfield', "Clegane's Keep", 'Maidenpool', 'Sweetport', 'Stonedance', 'Red Keep']
    for i, n in enumerate(names):
        dr.text((150, 262 + i * 88 + 26), n, font=f, fill=cols['ink'])
        dr.text((500, 262 + i * 88 + 26), str(2185 + i * 311), font=f, fill=cols['ink'])
    y = 420
    for k in ('ink', 'ink_desc', 'faded', 'rubric', 'green'):   # ochre/gold to akcenty (paski, suwaki), nie tekst
        dr.text((1080, y), 'Walls  2185 (+14)  %s %s' % (k, cols[k]), font=f, fill=cols[k])
        y += 32
    dr.text((1560, 618), 'PROPOSE', font=f, fill=cols['light'])
    dr.text((1560, 688), 'GOVERNOR', font=f, fill=cols['plate'])   # 299 recenzja: skora - jasny napis (PlatePass)
    dr.text((915, 1012), 'DONE', font=f, fill=cols['light'])
    dr.text((350, 122), 'CLANS', font=f, fill=cols['plate'])
    dr.text((718, 122), 'BANNERKINGS', font=f, fill=cols['plate_hover'])
    dr.text((902, 122), 'FACTIONS', font=f, fill=cols['plate'])
    dr.text((534, 116), 'FIEFS', font=f, fill=cols['ink'])
    dr.text((860, 60), 'HOUSE BARATHEON', font=f, fill=cols['ink'])
    dr.text((1200, 188), 'CRAKEHALL', font=f, fill=cols['ink'])
    dr.text((60, 226), 'TYPE   NAME          OWNER   PROSP.', font=font(18), fill=cols['plate'])
    im.save(out_path, quality=90)
    return out_path


def mock_bar(out_path):
    """Proba dolnego paska B na skorze ekranu (1920x220 j. 1080p): panele 3-wycinkowe, gniazda z ikonami, tarcza, liczby."""
    dP = os.path.join(C.IMAGES, 'Pasek623', '9_leather_iron')   # 299r1: dawny styl 6 (nowe style paska - pasek_rodzina.py --podglad)
    Z = C.Zestaw(dP)
    dE = os.path.join(C.IMAGES, 'Ekrany624', C.STYLE_DIR)
    lin = C.Zestaw(dE).cut('screen_linen')
    base = lin[860:1080].copy()

    def three(key, w, h):
        img = Z.cut(key)
        ns = Z.imgs[key]['nine_slice']
        L, R = ns['left'], ns['right']
        sh, sw = img.shape[:2]
        W2 = w * 2
        out = np.zeros((sh, W2, 4), np.float32)
        out = C.place(out, img[:, :L], 0, 0)
        out = C.place(out, C.resize(img[:, L:sw - R], W2 - L - R, sh), L, 0)
        out = C.place(out, img[:, sw - R:], W2 - R, 0)
        return C.resize(out, w, h)
    C.place(base, three('panel_left', 610, 62), 10, 150)
    C.place(base, three('panel_centre', 560, 86), 680, 132)
    C.place(base, three('panel_right', 600, 100), 1310, 118)
    navs = ['kingdom', 'clan', 'inventory', 'manage_fleet', 'party', 'quest', 'memory_book', 'character_developer']
    for i, n in enumerate(navs):
        st = 'pressed' if i == 2 else 'normal'
        C.place(base, C.resize(Z.cut('navslot_76_' + st), 70, 48), 24 + i * 74, 157)
        C.place(base, C.resize(Z.cut('nav_' + n + ('_hover' if i == 2 else '')), 60, 40), 29 + i * 74, 161)
    C.place(base, C.resize(Z.cut('dial_full'), 75, 75), 922, 137)
    C.place(base, C.resize(Z.cut('dial_sun'), 30, 30), 945, 145)
    for i, k in enumerate(['speedbtn_pause_normal', 'speedbtn_play_pressed', 'speedbtn_fast_normal', 'speedbtn_faster_normal']):
        C.place(base, C.resize(Z.cut(k), 26, 26), 1010 + i * 30, 160)
    for i, k in enumerate(['btn_launch_normal', 'btn_launch_hover']):
        C.place(base, C.resize(Z.cut(k), 64, 28), 720 + i * 70, 160)
    infos = ['info_gold', 'info_influence', 'info_morale', 'info_hit_points', 'info_troops', 'info_food', 'info_speed', 'info_view_distance']
    for i, k in enumerate(infos):
        C.place(base, C.resize(Z.cut(k), 26, 26), 1340 + (i % 4) * 140, 140 + (i // 4) * 40)
    im = C.to_pil(base).convert('RGB')
    dr = ImageDraw.Draw(im)
    cols = json.load(open(os.path.join(dP, 'manifest.json'), encoding='utf-8'))['colours']
    f = ImageFont.truetype('C:/Windows/Fonts/bahnschrift.ttf', 19) if os.path.exists('C:/Windows/Fonts/bahnschrift.ttf') else font(19)
    vals = ['951k', '1.0', '100%', '100%', '43', '230', '73.8', '15.0']
    for i, v in enumerate(vals):
        dr.text((1372 + (i % 4) * 140, 142 + (i // 4) * 40), v, font=f, fill=cols['text'])
    dr.text((735, 165), 'ARMY', font=font(13), fill=cols['launch_text'])
    dr.text((805, 165), 'FLEET', font=font(13), fill=cols['launch_text'])
    im.save(out_path, quality=90)
    return out_path


if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(C.HERE, '_podglad')
    os.makedirs(out, exist_ok=True)
    only = sys.argv[2:] or None
    done = []
    for root, sub in SETS:
        name = 'B-%s%s.jpg' % (root, ('-' + sub) if sub else '')
        if only and root not in only and (sub or '') not in only:
            continue
        if not os.path.isdir(os.path.join(C.IMAGES, root, C.STYLE_DIR, sub)):
            continue
        done.append(sheet_for(root, sub, os.path.join(out, name)))
    if not only or 'ekran' in only:
        done.append(mock_screen(os.path.join(out, 'B-proba-ekranu.jpg')))
    if not only or 'pasek' in only:
        done.append(mock_bar(os.path.join(out, 'B-proba-paska.jpg')))
    for p in done:
        print(p)
