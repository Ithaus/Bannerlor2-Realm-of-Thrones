# -*- coding: utf-8 -*-
"""299-globalna: generator atlasu stylu B dla warstwy globalnej (Armoury GlobalSkin299).

Uruchomienie (z katalogu repo):  python -I tools/stylB/globalna/gen_globalna.py [--podglad <katalog>] [--gra <katalog gry>]
Wynik: Armoury/Images/Global299/atlas_1.png (.. atlas_N.png, max 2048x2048, RGBA) + manifest.json.

1. Rozmiary i 9-slice sprite'ow gry czytane z *SpriteData.xml aktywnych modulow (tylko odczyt, kolejnosc ladowania jak w grze -
   pozniejszy plik nadpisuje nazwe, np. ROT-Content); brak gry - rozmiary z tabeli b299/globalna.md wpisane w FALLBACK.
2. Kazdy sprite rysowany w regionie (spec.py: nine / hnine / full), 2 px odstepu z powieleniem krawedzi (filtrowanie nie bierze sasiada).
3. manifest.json: dla kazdej nazwy arkusz, prostokat, 9-slice do wpisania (null = 9-slice gry bez zmian, [] = brak, [l, r, t, b]),
   fala, grupa i rozmiar gry (kontrola w C#: Width/Height sprite'a gry musza sie zgadzac, inaczej wpis pominiety); przy arkuszu md5 pikseli
   (md5) i md5 bajtow pliku (file_md5 - sprawdzane w C# przed dekoderem: czesciowo wyzerowany plik nie przejdzie).
   Wpisy 'share' wskazuja ten sam prostokat co inny wpis; wpisy 'solo' (nakladki OverlaySprite) maja wlasny plik atlasu, w ktorym sa jedyne.
4. Kontrola zapisu: kazdy PNG po zapisie czytany ponownie (dysk C zeruje pliki) - rozmiar, nie same zera, ten sam hash pikseli.
5. --podglad: arkusz wszystkich sprite'ow B (w rozmiarze gry, 9-slice rozlozone jak w grze) + makieta popupu. Oryginalow gry nie ma na dysku
   jako PNG (arkusze gry sa tylko w skompilowanych AssetPackages *.tpac; GUI/SpriteSheets nie istnieje w zadnym module) - porownanie
   z gra robi autotest zdjec (GlobalSkin299.Photo 0 / 4 na tym samym ekranie).
"""
import hashlib
import json
import os
import re
import sys
import xml.etree.ElementTree as ET

import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import spec  # noqa: E402
import rysuj  # noqa: E402

REPO = os.path.abspath(os.path.join(HERE, '..', '..', '..'))
OUT = os.path.join(REPO, 'Armoury', 'Images', 'Global299')
GAME = r'C:/Program Files (x86)/Steam/steamapps/common/Mount & Blade II Bannerlord'
ORDER = ['Native', 'SandBoxCore', 'SandBox', 'StoryMode', 'CustomBattle', 'BannerKings.Redux', 'BetterEconomy', 'AIInfluence',
         'NavalDLC', 'RBM', 'ROT-Core', 'ROT-Content', 'DynamicTroopEquipmentReupload', 'Bannerlord.Diplomacy', 'Armoury',
         'Bannerlord.CCsBanners', 'Bannerlord.DiplomacyUI', 'Bannerlord.HeraldryStudio.CompleteCollection', 'Bannerlord.MBOptionScreen']
SHEET = 2048
PAD = 2

# rozmiar gry i 9-slice z b299/globalna.md (gdy gry brak na dysku)
FALLBACK = {}


def _rd(p):
    b = open(p, 'rb').read()
    for enc in ('utf-8-sig', 'utf-16', 'cp1252'):
        try:
            return b.decode(enc)
        except Exception:
            pass
    return b.decode('latin-1')


def game_sprites(game):
    """nazwa -> (w, h, (l, r, t, b) albo None, kategoria) - efektywnie po kolejnosci ladowania."""
    parts, sprites = {}, {}
    mods = os.path.join(game, 'Modules')
    if not os.path.isdir(mods):
        return None
    for mod in ORDER:
        gd = os.path.join(mods, mod, 'GUI')
        if not os.path.isdir(gd):
            continue
        for fn in sorted(os.listdir(gd)):
            if not fn.endswith('SpriteData.xml'):
                continue
            t = re.sub(r'^\s*<\?xml[^>]*\?>', '', _rd(os.path.join(gd, fn)))
            try:
                root = ET.fromstring(t)
            except Exception:
                continue
            for sp in root.iter('SpritePart'):
                n = sp.findtext('Name')
                if n:
                    parts[n] = (int(sp.findtext('Width') or 0), int(sp.findtext('Height') or 0), sp.findtext('CategoryName'))
            for g in root.iter('GenericSprite'):
                n = g.findtext('Name')
                if n:
                    sprites[n] = (g.findtext('SpritePartName'), None)
            for g in root.iter('NineRegionSprite'):
                n = g.findtext('Name')
                if n:
                    nine = tuple(int(g.findtext(k) or 0) for k in ('LeftWidth', 'RightWidth', 'TopHeight', 'BottomHeight'))
                    sprites[n] = (g.findtext('SpritePartName'), nine)
    # MCM: sprite'y z DLL (kategoria ui_mcm) nie sa w XML - rozmiar z tabeli
    out = {}
    for n, (pn, nine) in sprites.items():
        p = parts.get(pn)
        if p:
            out[n] = (p[0], p[1], nine, p[2])
    out.setdefault('mcm_entry', (569, 95, None, 'ui_mcm'))
    out.setdefault('mcm_entry_selected', (569, 95, None, 'ui_mcm'))
    return out


def region_of(e, gw, gh, gnine):
    """(rw, rh, nine do manifestu)."""
    m = e['mode']
    if m == 'nine':
        if gnine is None:
            # 299r3b (recenzja pkt 8): sprite gry bez 9-slice dostaje wlasny 9-slice (nine_px) - brzegi 2x ostre, srodek rozciagany
            if not e.get('nine_px'):
                raise ValueError(e['name'] + ': tryb nine, a gra nie ma 9-slice')
            gnine = tuple(e['nine_px'])
        l, r, t, b = gnine
        if e.get('nine_px'):
            # 299r2 (recenzja pkt 6): wlasny 9-slice szerszy niz gry - grubszy obrys zelaza w nierozciaganych brzegach (C# wpisuje nine z manifestu)
            l, r, t, b = [max(x, y) for x, y in zip(e['nine_px'], (l, r, t, b))]
        c = e.get('c', 16)
        if c == 'full':
            # srodek w pelnym rozmiarze gry (plotno z krata - rozciaganie rozmyloby wzor)
            return gw, gh, [l, r, t, b]
        if isinstance(c, (tuple, list)):
            # 299r3b (recenzja pkt 3): srodek (szer, wys) w px gry - gladka skora rozciagana blisko 1:1 (bez slojow)
            return l + r + int(c[0]), t + b + int(c[1]), [l, r, t, b]
        cw = c
        ch = c if c <= 64 else int(round(c * max(1, gh - t - b) / max(1, gw - l - r)))
        rw, rh = min(gw, l + r + cw) if c <= 64 else l + r + cw, min(gh, t + b + ch) if c <= 64 else t + b + ch
        rw, rh = max(rw, l + r + 2), max(rh, t + b + 2)
        return rw, rh, [l, r, t, b]
    if m == 'hnine':
        nine = e.get('nine')
        if nine == 'auto':
            k = int(round(min(gh * 0.40, gw / 4.0)))
            bx = e.get('box') or (0, 0, 0, 0)
            # konce 9-slice obejmuja margines przezroczysty z box + scieta krawedz plyty (inaczej rozciagany margines)
            nine = [min(gw // 2 - 1, k + bx[0]), min(gw // 2 - 1, k + bx[2]), 0, 0]
        elif nine == 'seal':
            k = int(round(min(gh * 0.40, gw / 4.0)))
            nine = [int(round(min(gh * 0.98, gw / 3.0))), k, 0, 0]
        return gw, gh, list(nine)
    sc = e.get('scale', 1.0)
    return max(1, int(round(gw * sc))), max(1, int(round(gh * sc))), []


def k_of(e):
    """299r1b (recenzja pkt 2): skala tekstury wzgledem px gry. Sprite'y 9-slice (nine/hnine) rysowane w 2x do arkuszy 2x -
    C# podaje silnikowi rozmiar arkusza /2, wiec 9-slice i UV zostaja w px gry, a tekstura ma piksele 4K. 'full' juz ma 'scale'."""
    return int(e.get('k', 2 if e['mode'] in ('nine', 'hnine') else 1))


def render(e, rw, rh, gw=None, gh=None):
    k = k_of(e)
    rysuj.set_k(k)
    try:
        return _render(e, rw, rh, gw, gh, k)
    finally:
        rysuj.set_k(1)


def _render(e, rw, rh, gw, gh, k):
    fn, kw = e['draw']
    box = e.get('box')
    if box:
        # 299r1: tresc tylko w czesci widocznej oryginalu (l, t, r, b w px gry) - reszta przezroczysta jak w grze (oryginaly maja
        # przezroczyste marginesy: panel edytora z lewej, rama suwaka u gory/dolu, naglowek popupu, przyciski DialogClose).
        # Skala: region / rozmiar gry (tryb full ze scale; w nine/hnine region = px gry).
        sx = rw / float(gw or rw) if e['mode'] == 'full' else 1.0
        sy = rh / float(gh or rh) if e['mode'] == 'full' else 1.0
        l, t, r, b = [int(round(v * q)) for v, q in zip(box, (sx, sy, sx, sy))]
        iw, ih = max(2, rw - l - r), max(2, rh - t - b)
        inner = fn(iw, ih, **kw)
        img = np.zeros((rh * k, rw * k, 4), np.float32)
        hh, ww = min(ih * k, inner.shape[0]), min(iw * k, inner.shape[1])
        img[t * k:t * k + hh, l * k:l * k + ww] = inner[:hh, :ww]
    else:
        img = fn(rw, rh, **kw)
    rw, rh = rw * k, rh * k
    if img.shape[0] != rh or img.shape[1] != rw:
        # rysowanie w 2x moze zgubic piksel przy nieparzystych - dopelnienie krawedzia
        out = np.zeros((rh, rw, 4), np.float32)
        hh, ww = min(rh, img.shape[0]), min(rw, img.shape[1])
        out[:hh, :ww] = img[:hh, :ww]
        if ww < rw:
            out[:, ww:] = out[:, ww - 1:ww]
        if hh < rh:
            out[hh:, :] = out[hh - 1:hh, :]
        img = out
    tint = e.get('tint')
    if tint:
        # 299r1 (G6): pedzel mnozy sprite kolorem (MCM.Setting.Item: Selected #FFC349 x1.3, Default #FFEBC1) - kolor wstepnie
        # podzielony przez barwe pedzla, zeby po mnozeniu wyszla skora B, a nie pomaranczowy zelek
        # 299r1b (recenzja pkt 7): podzial czesciowy (wykladnik tint[2], domyslnie 1) - surowy sprite nie jest fioletowy, wiec inna
        # barwa pedzla (hover, inna wersja MCM) daje skore, a nie fiolet; przy #FFC349 zostaje lekko cieplejszy odcien mosiadzu
        c = np.array([int(tint[0][i:i + 2], 16) / 255.0 for i in (1, 3, 5)], np.float32) * float(tint[1])
        c = np.maximum(c, 0.05) ** (float(tint[2]) if len(tint) > 2 else 1.0)
        img = img.copy()
        img[..., :3] = np.clip(img[..., :3] / c[None, None], 0, 1)
    return img


class Packer:
    """Polki (shelf first-fit) - wpisy posortowane malejaco po wysokosci."""

    def __init__(self, size):
        self.size = size
        self.sheets = [[]]          # arkusz = lista polek [y, h, x]

    def place(self, w, h):
        W = w + 2 * PAD
        H = h + 2 * PAD
        if W > self.size or H > self.size:
            raise ValueError('region %dx%d za duzy na arkusz %d' % (w, h, self.size))
        for i, shelves in enumerate(self.sheets):
            for s in shelves:
                if H <= s[1] and s[2] + W <= self.size:
                    x = s[2]
                    s[2] += W
                    return i, x + PAD, s[0] + PAD
            y = sum(s[1] for s in shelves)
            if y + H <= self.size:
                shelves.append([y, H, W])
                return i, PAD, y + PAD
        self.sheets.append([[0, H, W]])
        return len(self.sheets) - 1, PAD, PAD


def blit(sheet, img, x, y):
    h, w = img.shape[:2]
    sheet[y:y + h, x:x + w] = img
    # powielenie krawedzi w odstep (PAD)
    for k in range(1, PAD + 1):
        sheet[y - k, x:x + w] = img[0]
        sheet[y + h - 1 + k, x:x + w] = img[-1]
        sheet[y:y + h, x - k] = img[:, 0]
        sheet[y:y + h, x + w - 1 + k] = img[:, -1]
    sheet[y - PAD:y, x - PAD:x] = img[0, 0]
    sheet[y - PAD:y, x + w:x + w + PAD] = img[0, -1]
    sheet[y + h:y + h + PAD, x - PAD:x] = img[-1, 0]
    sheet[y + h:y + h + PAD, x + w:x + w + PAD] = img[-1, -1]


def save_checked(arr8, path):
    Image.fromarray(arr8, 'RGBA').save(path, optimize=True)
    with Image.open(path) as im:
        im.load()
        back = np.asarray(im.convert('RGBA'))
    if back.shape != arr8.shape:
        raise IOError('zly rozmiar po zapisie: ' + path)
    if not back.any():
        raise IOError('same zera po zapisie: ' + path)
    h1 = hashlib.md5(arr8.tobytes()).hexdigest()
    h2 = hashlib.md5(back.tobytes()).hexdigest()
    if h1 != h2:
        raise IOError('inne piksele po zapisie: ' + path)
    raw = open(path, 'rb').read()
    if raw[:8] != b'\x89PNG\r\n\x1a\n' or raw[25] != 6:
        raise IOError('nie PNG RGBA: ' + path)
    return h1


def nine_draw(img, nine, ow, oh):
    """Podglad: region rozlozony do rozmiaru gry jak silnik (9-slice albo rozciagniecie)."""
    h, w = img.shape[:2]
    pil = lambda a: Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8), 'RGBA')
    if not nine:
        return np.asarray(pil(img).resize((ow, oh), Image.LANCZOS), np.float32) / 255
    l, r, t, b = nine
    l, r = min(l, ow // 2), min(r, ow // 2)
    t, b = min(t, oh // 2), min(b, oh // 2)
    out = np.zeros((oh, ow, 4), np.float32)
    xs_src = [(0, nine[0]), (nine[0], w - nine[1]), (w - nine[1], w)]
    ys_src = [(0, nine[2]), (nine[2], h - nine[3]), (h - nine[3], h)]
    xs_dst = [(0, l), (l, ow - r), (ow - r, ow)]
    ys_dst = [(0, t), (t, oh - b), (oh - b, oh)]
    for (sy0, sy1), (dy0, dy1) in zip(ys_src, ys_dst):
        for (sx0, sx1), (dx0, dx1) in zip(xs_src, xs_dst):
            if sy1 <= sy0 or sx1 <= sx0 or dy1 <= dy0 or dx1 <= dx0:
                continue
            piece = pil(img[sy0:sy1, sx0:sx1]).resize((dx1 - dx0, dy1 - dy0), Image.LANCZOS)
            out[dy0:dy1, dx0:dx1] = np.asarray(piece, np.float32) / 255
    return out


def main():
    args = sys.argv[1:]
    podglad = None
    game = GAME
    if '--podglad' in args:
        podglad = args[args.index('--podglad') + 1]
    if '--gra' in args:
        game = args[args.index('--gra') + 1]
    gs = game_sprites(game)
    if gs is None:
        print('UWAGA: brak gry w', game, '- rozmiary z FALLBACK')
        gs = FALLBACK
    os.makedirs(OUT, exist_ok=True)
    pks = {1: Packer(SHEET), 2: Packer(SHEET)}
    items = []
    missing = []
    shared = []
    for e in spec.S:
        g = gs.get(e['name'])
        if g is None and e.get('own'):
            ow, oh, onine = e['own']
            g = (ow, oh, tuple(onine), 'arm_global299')
        if g is None:
            if not e.get('optional'):
                missing.append(e['name'])
            continue
        gw, gh, gnine, cat = g
        if e.get('share'):
            shared.append(dict(e=e, gw=gw, gh=gh, gnine=gnine, cat=cat))
            continue
        rw, rh, nine = region_of(e, gw, gh, gnine)
        img = render(e, rw, rh, gw, gh)
        k = k_of(e)
        if img.shape[:2] != (rh * k, rw * k):
            raise ValueError('%s: obraz %s zamiast %dx%d' % (e['name'], img.shape[:2], rw * k, rh * k))
        items.append(dict(e=e, gw=gw, gh=gh, gnine=gnine, cat=cat, rw=rw, rh=rh, nine=nine, img=img, k=k, ow=rw * k, oh=rh * k))
    packed = [it for it in items if not it['e'].get('solo')]
    solos = [it for it in items if it['e'].get('solo')]
    packed.sort(key=lambda it: (-(it['oh'] + 2 * PAD), -it['ow']))
    for it in packed:
        it['sheet'], it['x'], it['y'] = pks[it['k']].place(it['ow'], it['oh'])
    # numeracja: najpierw arkusze 1x, potem 2x (scale 2 w manifescie), potem pliki solo
    if not any(it['k'] == 1 for it in packed):
        pks[1].sheets = []
    if not any(it['k'] == 2 for it in packed):
        pks[2].sheets = []
    base = {1: 0, 2: len(pks[1].sheets)}
    for it in packed:
        it['sheet'] += base[it['k']]
        if it['k'] == 2 and (it['x'] % 2 or it['y'] % 2):
            raise ValueError(it['e']['name'] + ': nieparzyste polozenie w arkuszu 2x')
    sheet_k = [1] * len(pks[1].sheets) + [2] * len(pks[2].sheets)
    sheets = [np.zeros((SHEET, SHEET, 4), np.float32) for _ in sheet_k]
    for it in packed:
        blit(sheets[it['sheet']], it['img'], it['x'], it['y'])
    for f in os.listdir(OUT):
        if re.match(r'^atlas_\d+\.png$', f):
            os.remove(os.path.join(OUT, f))   # stare arkusze (liczba mogla sie zmienic)
    atl = []
    for i, sh in enumerate(sheets):
        # przyciecie wysokosci do uzytej (potega 2 nie jest wymagana, ale zostawiamy wielokrotnosc 64)
        used = max(it['y'] + it['oh'] + PAD for it in packed if it['sheet'] == i)
        hh = min(SHEET, ((used + 63) // 64) * 64)
        arr8 = (np.clip(sh[:hh], 0, 1) * 255 + 0.5).astype(np.uint8)
        fn = 'atlas_%d.png' % (i + 1)
        md5 = save_checked(arr8, os.path.join(OUT, fn))
        a = dict(file=fn, w=SHEET, h=hh, md5=md5, file_md5=hashlib.md5(open(os.path.join(OUT, fn), 'rb').read()).hexdigest())
        if sheet_k[i] != 1:
            a['scale'] = sheet_k[i]   # C#: rozmiar arkusza dla silnika = w/scale x h/scale (9-slice i UV w px gry)
        atl.append(a)
        print('arkusz', fn, SHEET, 'x', hh, 'px', '(2x)' if sheet_k[i] != 1 else '')
    # nakladki: wlasny plik, sprite jedyny i na calym arkuszu (silnik kafelkuje cala teksture)
    for it in solos:
        it['sheet'], it['x'], it['y'] = len(atl), 0, 0
        arr8 = (np.clip(it['img'], 0, 1) * 255 + 0.5).astype(np.uint8)
        fn = 'atlas_%d.png' % (len(atl) + 1)
        md5 = save_checked(arr8, os.path.join(OUT, fn))
        a = dict(file=fn, w=it['ow'], h=it['oh'], md5=md5, solo=it['e']['name'],
                 file_md5=hashlib.md5(open(os.path.join(OUT, fn), 'rb').read()).hexdigest())
        if it['k'] != 1:
            a['scale'] = it['k']
        atl.append(a)
        print('arkusz (jedyny sprite)', fn, it['ow'], 'x', it['oh'], 'px', '(2x)' if it['k'] != 1 else '')
    by_name = {it['e']['name']: it for it in items}
    for sh in shared:
        t = by_name.get(sh['e']['share'])
        if t is None or (t['gw'], t['gh']) != (sh['gw'], sh['gh']):
            raise ValueError(sh['e']['name'] + ': share bez celu albo inny rozmiar gry')
        it = dict(sh, rw=t['rw'], rh=t['rh'], nine=t['nine'], img=t['img'], sheet=t['sheet'], x=t['x'], y=t['y'], k=t['k'],
                  ow=t['ow'], oh=t['oh'])
        items.append(it)
    man = dict(version=1, note='299-globalna: atlas stylu B warstwy globalnej (tools/stylB/globalna/gen_globalna.py)', atlases=atl,
               sprites=[], excluded=[dict(name=k, why=v) for k, v in spec.EXCLUDED.items()])
    for it in sorted(items, key=lambda it: (it['e']['wave'], it['e']['name'])):
        e = it['e']
        kk = it['k']
        # arkusz 2x: polozenie i rozmiar w jednostkach silnika (px gry), tekstura ma kk razy wiecej pikseli
        d = dict(name=e['name'], wave=e['wave'], group=e['group'], sheet=it['sheet'] + 1, x=it['x'] // kk, y=it['y'] // kk,
                 w=it['ow'] // kk, h=it['oh'] // kk, nine=it['nine'], game_w=it['gw'], game_h=it['gh'],
                 game_nine=list(it['gnine']) if it['gnine'] else [], category=it['cat'])
        if e.get('own'):
            d['own'] = True       # nasz sprite (regula G2) - C# nie szuka go w SpriteData gry
        if e.get('share'):
            d['share'] = e['share']
        man['sprites'].append(d)
    mp = os.path.join(OUT, 'manifest.json')
    with open(mp, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(man, f, ensure_ascii=True, indent=1)
    json.loads(open(mp, encoding='utf-8').read())
    print('sprite\'ow:', len(items), 'brak w grze:', missing)
    area = sum((it['ow'] + 2 * PAD) * (it['oh'] + 2 * PAD) for it in items if not it['e'].get('share'))
    print('pole regionow: %.2f Mpx, arkuszy: %d, pamiec RGBA ok. %.0f MB' % (area / 1e6, len(atl), sum(a['w'] * a['h'] * 4 for a in atl) / 2 ** 20))
    if podglad:
        preview(items, podglad)


def gimg(it):
    """Podglad: obraz regionu w px gry (arkusze 2x zmniejszone - silnik widzi je w px gry)."""
    if it.get('k', 1) == 1:
        return it['img']
    a = Image.fromarray((np.clip(it['img'], 0, 1) * 255 + 0.5).astype(np.uint8), 'RGBA').resize((it['rw'], it['rh']), Image.LANCZOS)
    return np.asarray(a, np.float32) / 255


def _font(sz):
    for f in ('C:/Windows/Fonts/arial.ttf', 'C:/Windows/Fonts/segoeui.ttf'):
        if os.path.exists(f):
            return ImageFont.truetype(f, sz)
    return ImageFont.load_default()


def preview(items, outdir):
    """Arkusz wszystkich sprite'ow B w rozmiarze gry (9-slice rozlozone) na tle ciemnym i jasnym, z podpisem: nazwa, fala, px gry,
    9-slice, region. Oryginalow gry nie da sie wyciac (arkusze sa w skompilowanych AssetPackages *.tpac) - obok miniatura zrzutu gry
    z autotestu, gdy podano (generator podgladu w podglad.py)."""
    os.makedirs(outdir, exist_ok=True)
    f = _font(13)
    by_wave = {}
    for it in items:
        by_wave.setdefault(it['e']['wave'], []).append(it)
    for wave, its in sorted(by_wave.items()):
        cells = []
        for it in sorted(its, key=lambda i: i['e']['name']):
            ow, oh = it['gw'], it['gh']
            k = min(1.0, 700.0 / ow, 420.0 / oh)
            dw, dh = max(1, int(ow * k)), max(1, int(oh * k))
            gm = nine_draw(gimg(it), it['nine'], ow, oh)
            gm8 = Image.fromarray((np.clip(gm, 0, 1) * 255).astype(np.uint8), 'RGBA').resize((dw, dh), Image.LANCZOS)
            # wersja rozciagnieta (1.6x szerzej) - kontrola 9-slice / rozciagania
            sw = int(min(1100, ow * 1.6))
            gm2 = nine_draw(gimg(it), it['nine'], sw, oh)
            k2 = min(1.0, 700.0 / sw, 420.0 / oh)
            gm28 = Image.fromarray((np.clip(gm2, 0, 1) * 255).astype(np.uint8), 'RGBA').resize((max(1, int(sw * k2)), max(1, int(oh * k2))), Image.LANCZOS)
            cells.append((it, gm8, gm28))
        W = 1500
        rows = []
        for it, a, b in cells:
            rows.append(max(a.size[1], b.size[1]) + 40)
        H = sum(rows) + 20
        sheet = Image.new('RGBA', (W, H), (70, 66, 60, 255))
        dr = ImageDraw.Draw(sheet)
        y = 10
        for (it, a, b), rh in zip(cells, rows):
            e = it['e']
            txt = '%s  | F%d %s | gra %dx%d 9s %s | region %dx%d 9s %s | %s' % (
                e['name'], e['wave'], e['group'], it['gw'], it['gh'], list(it['gnine']) if it['gnine'] else '-', it['rw'], it['rh'],
                it['nine'] or '-', e['mode'])
            dr.text((10, y), txt, fill=(240, 230, 210, 255), font=f)
            y2 = y + 20
            # tlo: lewa polowa ciemna (jak gra), prawa szachownica (przezroczystosc)
            bg = Image.new('RGBA', (a.size[0] + 8, a.size[1] + 8), (18, 14, 10, 255))
            sheet.alpha_composite(bg, (6, y2 - 4))
            sheet.alpha_composite(a, (10, y2))
            x2 = 740
            ch = Image.new('RGBA', (b.size[0] + 8, b.size[1] + 8), (150, 140, 120, 255))
            cd = ImageDraw.Draw(ch)
            for yy in range(0, ch.size[1], 8):
                for xx in range(0, ch.size[0], 8):
                    if (xx // 8 + yy // 8) % 2:
                        cd.rectangle([xx, yy, xx + 7, yy + 7], fill=(120, 112, 98, 255))
            sheet.alpha_composite(ch, (x2 - 4, y2 - 4))
            sheet.alpha_composite(b, (x2, y2))
            y += rh
        p = os.path.join(outdir, 'fala%d.png' % wave)
        sheet.convert('RGB').save(p)
        print('podglad', p)
    mock(items, outdir)


def mock(items, outdir):
    """Makieta popupu (1920x1080 j. w skali 0.5): plotno standart_popup + rama frame_9 (Extend 18) + tytul + 2 przyciski + zamkniecie
    + wiersze + suwak - jak sklada je gra (pedzle Popup.*)."""
    m = {it['e']['name']: it for it in items}

    def lay(name, w, h):
        it = m.get(name)
        if not it:
            return None
        g = nine_draw(gimg(it), it['nine'], w, h)
        return Image.fromarray((np.clip(g, 0, 1) * 255).astype(np.uint8), 'RGBA')

    W, H = 1400, 900
    im = Image.new('RGBA', (W, H), (20, 18, 16, 255))
    x0, y0, x1, y1 = 200, 80, 1200, 820
    c = lay('StdAssets\\standart_popup', x1 - x0, y1 - y0)
    if c:
        im.alpha_composite(c, (x0, y0))
    fr = lay('frame_9', x1 - x0 + 36, y1 - y0 + 36)
    if fr:
        im.alpha_composite(fr, (x0 - 18, y0 - 18))
    hd = lay('Clan\\header', 600, 98)
    if hd:
        im.alpha_composite(hd, (400, 96))
    f = _font(30)
    d = ImageDraw.Draw(im)
    d.text((560, 125), 'POPUP TITLE', fill=(228, 197, 155, 255), font=f)
    for i, nm in enumerate(('StdAssets\\page_button_center', 'StdAssets\\page_button_center_selected', 'StdAssets\\page_button_center')):
        t = lay(nm, 230, 53)
        if t:
            im.alpha_composite(t, (300 + i * 240, 220))
    for i in range(4):
        r = lay('Clan\\clan_tuple_selected' if i == 1 else 'Clan\\clan_tuple', 760, 70)
        if r:
            im.alpha_composite(r, (320, 300 + i * 74))
            d.text((350, 320 + i * 74), 'Row %d  Name of a lord' % (i + 1), fill=(221, 195, 161, 255), font=_font(22))
    sl = [lay('SPGeneral\\SPOptions\\standart_slider_canvas', 362, 38), lay('SPGeneral\\SPOptions\\standart_slider_fill', 220, 35),
          lay('SPGeneral\\SPOptions\\standart_slider_frame', 400, 65), lay('SPGeneral\\SPOptions\\standart_slider_knob', 38, 64)]
    if all(sl):
        im.alpha_composite(sl[0], (520, 627))
        im.alpha_composite(sl[1], (528, 629))
        im.alpha_composite(sl[2], (501, 614))
        im.alpha_composite(sl[3], (730, 614))
    b1 = lay('StdAssets\\Popup\\standart_popup_button_cancel', 286, 82)
    b2 = lay('General\\Button\\main_button_done', 286, 82)
    if b1 and b2:
        im.alpha_composite(b1, (380, 710))
        im.alpha_composite(b2, (730, 710))
        d.text((470, 735), 'Cancel', fill=(248, 227, 190, 255), font=f)
        d.text((835, 735), 'Done', fill=(248, 227, 190, 255), font=f)
    cb = lay('StdAssets\\close_button', 84, 84)
    if cb:
        im.alpha_composite(cb, (1140, 60))
    for i, nm in enumerate(('StdAssets\\expanded', 'StdAssets\\collapsed', 'StdAssets\\checkbox_full', 'StdAssets\\checkbox_empty',
                            'StdAssets\\arrow_pointing_left', 'StdAssets\\plus_button')):
        t = lay(nm, 40, 40)
        if t:
            im.alpha_composite(t, (260 + i * 50, 640))
    dv = lay('StdAssets\\Popup\\divider', 600, 23)
    if dv:
        im.alpha_composite(dv, (400, 280))
    p = os.path.join(outdir, 'makieta-popup.png')
    im.convert('RGB').save(p)
    print('makieta', p)


if __name__ == '__main__':
    main()
