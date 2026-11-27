# -*- coding: utf-8 -*-
"""299r4 (kryt-r3 R3-79, R3-84) - kontrola pikselowa zdjec autotestu poza gra.

Te same kontrole co w grze (Armoury/src/StewardReport618.Pix299.cs), liczone na folderze zdjec
(raport618-*.png z CrashScribe - BMP mimo rozszerzenia - albo jpg po zmniejszeniu do 1080p):
  (a) srodek - srodek ekranu (25-75%): bloki 8x8 bez faktury jednego koloru (kosze 16, +-1) w > 60% = alarm; ciemne tlo gry
      (opcje, zapis) albo swiat gry (mapa, scena, menu osady - lista WORLD) - tylko uwaga; pergamin (cieply jasny kolor) - alarm
      tylko bez pary -off albo gdy srodek o 15 pp i wiecej wiekszy niz w -off;
  (b) gora  - pas y 0-16 px (1080p): gestosc krawedzi wieksza niz w -off (2x + 0,01) = alarm (tekst/rama ucieta u gory);
      przy napisie ReShade bez lewych 30% szerokosci;
  (c) tekst - encyklopedia i zadania: kreski tekstu (ciemny piksel przy krawedzi) w obszarze tresci < 0,8% albo < 0,6 x -off = alarm
      (ciemne piksele L < 80 - w raporcie);
  (r) ReShade - ciemnoszara belka z jasnym napisem w lewym gornym rogu (napis programu Jeffa) - 299r5: tylko uwaga (napisu nie oceniamy - Jeff);
  299r5 (kryt-r4 R4-83, R4-85, R4-87):
  (p) para -on = -off: pikseli z silna zmiana jasnosci (|dL| > 40, bez pasa ReShade y 0-60) < 0,4% = alarm (warstwa nie zadzialala albo widok nie ten -
      np. powiadomienie niewywolane, -off misji = on);
  (s) misja/arena/scena: pas y 1060-1080 z nasycona zolcia (stary pasek Stamina, #ffff00) > 0,5% = alarm;
  (g) kontrole z gry: kontrola-299-regresje.txt (FORGE Orders/Free Build, FINANCE rodu, Manage Troops, tekst podwojny, X w ramie, Stamina,
      naglowki >= 16 px) i linie BLAD z kontrola-299.txt (zanieczyszczenia: menu Esc, Game Tips, Saving...) - z tego samego folderu.
Wynik: raport markdown z lista alarmow (domyslnie <folder>/kontrola-zdjec.md) i kod wyjscia 0 (alarmy nie przerywaja).

Uzycie: python -I kontrola_zdjec.py <folder> [<folder2> ...] [--out plik.md]
"""
import sys
import os
import glob

sys.stdout.reconfigure(encoding='utf-8')

try:
    from PIL import Image
    import numpy as np
except ImportError:
    print('brak PIL/numpy')
    sys.exit(2)

# progi - te same co w StewardReport618.Pix299.cs
CENTER_MAX = 0.60
TOP_PX = 16          # w 1080p
TEXT_DARK_MIN = 0.05   # ciemne piksele (opis krytyki) - tylko w raporcie
TEXT_STROKE_MIN = 0.008  # kreski tekstu - alarm ponizej
TEXT_EDGE_MIN = 0.6  # x -off
PARCH_PP = 0.15      # (a) pergamin: alarm tylko bez -off albo 15 pp ponad -off (299r4 recenzja (3))
EDGE_STEP = 40       # roznica jasnosci sasiadow = krawedz
# widoki, w ktorych srodek ekranu to swiat gry (mapa, scena, misja) - jednolity srodek to tylko uwaga (morze, sniag, noc)
WORLD = ('karta5-menu-', 'gora623p-', 'pasek623', 'dziennik623', 'dymek623n-', 'misja-hud', 'misja-szyk', 'misja-zabici', 'misja-rozkazy',
         'arena-hud', 'arena-zabici', 'scena-hud', 'kampania-powiadomienie', 'kampania-szybkie-info', 'kampania-nakladka-armii',
         'osada-miasto', 'osada-czekanie', 'osada-wies', 'osada-zamek', 'osada-kryjowka', 'osada-arena', 'osada-zaulki', 'osada-lochy',
         'osada-twierdza', 'osada-port-menu', 'karta5-pasek')


def parch(rgb):
    # 299r4 recenzja (3): kolor pergaminu - jak PixParch299 w grze
    r, g, b = rgb
    return r >= 150 and r >= g >= b and r - b >= 40


def world(k):
    return k.startswith(WORLD) and not k.startswith(('osada-zamek-werbunek',))


def kind_of(path):
    b = os.path.splitext(os.path.basename(path))[0]
    if b.startswith('raport618-'):
        b = b[len('raport618-'):]
        # przyrostek -HHmmss
        p = b.rsplit('-', 1)
        if len(p) == 2 and len(p[1]) == 6 and p[1].isdigit():
            b = p[0]
    return b


def load(path):
    im = Image.open(path).convert('RGB')
    if im.size[1] > 1080:
        im = im.resize((im.size[0] * 1080 // im.size[1], 1080), Image.BILINEAR)
    return np.asarray(im).astype(np.int16)


def lum(a):
    return (a[..., 0] * 3 + a[..., 1] * 6 + a[..., 2]) // 10


def center_share(a):
    """Srodek 25-75%: bloki 8x8 (1080p) bez faktury (odchylenie jasnosci < 6), kolor bloku w koszach po 16;
    udzial blokow w najczestszym kolorze (+-1 kosz). Zwraca (udzial, (r, g, b) srodka kosza, ciemne_tlo)."""
    h, w, _ = a.shape
    c = a[h // 4: h * 3 // 4, w // 4: w * 3 // 4]
    bh, bw = c.shape[0] // 8, c.shape[1] // 8
    c = c[:bh * 8, :bw * 8]
    L = lum(c).reshape(bh, 8, bw, 8)
    sd = L.std(axis=(1, 3))
    q = (c.reshape(bh, 8, bw, 8, 3).mean(axis=(1, 3)) // 16).astype(int)
    flat = sd < 6
    if not flat.any():
        return 0.0, (0, 0, 0), False
    key = q[..., 0] * 256 + q[..., 1] * 16 + q[..., 2]
    cnt = np.bincount(key[flat].ravel(), minlength=4096)
    m = int(cnt.argmax())
    mr, mg, mb = m // 256, (m // 16) % 16, m % 16
    near = flat & (np.abs(q[..., 0] - mr) <= 1) & (np.abs(q[..., 1] - mg) <= 1) & (np.abs(q[..., 2] - mb) <= 1)
    rgb = (mr * 16 + 8, mg * 16 + 8, mb * 16 + 8)
    mx, mn = max(rgb), min(rgb)
    dark = mx <= 24 or (mx - mn < 16 and mx < 40)
    return float(near.mean()), rgb, dark


def edge_density(a, y0, y1, x0, x1):
    L = lum(a[y0:y1, x0:x1])
    if L.shape[1] < 3 or L.shape[0] < 1:
        return 0.0
    d = np.abs(L[:, 1:] - L[:, :-1]) > EDGE_STEP
    return float(d.mean())


def top_band(a, skip_left=False):
    """Gestosc krawedzi w pasie y 0-16 px (1080p); skip_left - bez lewych 30% (napis ReShade)."""
    h, w = a.shape[0], a.shape[1]
    y1 = max(1, TOP_PX * h // 1080)
    return edge_density(a, 0, y1, w * 30 // 100 if skip_left else 0, w)


def corner_diff(a, b):
    """Srednia roznica jasnosci lewego gornego rogu (0-27% x 0-5,4%) dwoch zdjec (R3-84: rog -on inny niz -off)."""
    if a.shape != b.shape:
        return -1.0
    h, w = a.shape[0], a.shape[1]
    ra, rb = lum(a[0:h * 54 // 1000, 0:w * 27 // 100]), lum(b[0:h * 54 // 1000, 0:w * 27 // 100])
    return float(np.abs(ra - rb).mean())


def text_area(a):
    """Obszar tresci (20-80% x 15-85%): ciemne piksele (L < 80) i piksele kresek tekstu (L < 110 przy krawedzi > 40)."""
    h, w, _ = a.shape
    y0, y1, x0, x1 = h * 15 // 100, h * 85 // 100, w * 20 // 100, w * 80 // 100
    L = lum(a[y0:y1, x0:x1])
    dark = float((L < 80).mean())
    dx = np.abs(L[:, 1:] - L[:, :-1]) > EDGE_STEP
    e = np.zeros(L.shape, bool)
    e[:, 1:] |= dx
    e[:, :-1] |= dx
    return dark, float(((L < 110) & e).mean())


def reshade(a):
    """Belka ReShade: lewy gorny rog (0-27% szer., 0,4-5% wys.) - ciemnoszary neutralny w wiekszosci i jasny neutralny napis."""
    h, w, _ = a.shape
    r = a[max(1, h * 4 // 1000): h * 50 // 1000, 0: w * 27 // 100]
    mx = r.max(axis=2)
    mn = r.min(axis=2)
    L = lum(r)
    neutral = (mx - mn) < 16
    dark = float((neutral & (L >= 18) & (L <= 80)).mean())
    bright = float((neutral & (L >= 160)).mean())
    return dark, bright, dark > 0.55 and 0.01 < bright < 0.30


PAIR_MIN = 0.004     # (p) udzial pikseli z silna zmiana (|dL| > 40) pary -on/-off ponizej = alarm (ruch swiata daje slabe zmiany, skorka - silne)
YELLOW_MAX = 0.005   # (s) udzial nasyconej zolci w pasie y 1060-1080
MISSION = ('misja-', 'arena-', 'scena-', 'turniej-', 'oblezenie-')


def pair_diff(a, b):
    """(p) udzial pikseli z silna zmiana jasnosci (|dL| > 40) dwoch zdjec, bez pasa y 0-60 (napis ReShade); -1 - inne wymiary.
    Proby na zdjeciach R4: misja-tablica 0,32% (on = off), misja-hud 0,97%, okienko-lista 1,6%, powiadomienie 3,4%, osada 38%."""
    if a.shape != b.shape:
        return -1.0
    h = a.shape[0]
    y0 = h * 60 // 1080
    return float((np.abs(lum(a[y0:]) - lum(b[y0:])) > 40).mean())


def yellow_band(a):
    """(s) udzial nasyconej zolci (r, g > 170, b < 90, r - b > 110) w pasie y 1060-1080 (1080p)."""
    h = a.shape[0]
    r = a[h * 1060 // 1080: h]
    if r.shape[0] < 1:
        return 0.0
    m = (r[..., 0] > 170) & (r[..., 1] > 170) & (r[..., 2] < 90) & ((r[..., 0] - r[..., 2]) > 110)
    return float(m.mean())


def game_checks(dirs):
    """(g) linie ALARM/UWAGA z kontrola-299-regresje.txt i BLAD z kontrola-299.txt (ostatni bieg w pliku)."""
    out_a, out_n = [], []
    for d in dirs:
        f = os.path.join(d, 'kontrola-299-regresje.txt')
        if os.path.exists(f):
            lines = open(f, encoding='utf-8', errors='replace').read().splitlines()
            last = max([i for i, x in enumerate(lines) if x.startswith('=== bieg')] or [-1])
            for x in lines[last + 1:]:
                p = x.split('	')
                if len(p) >= 4 and p[2] == 'ALARM':
                    out_a.append((p[0], 'g', p[1] + ': ' + p[3]))
                elif len(p) >= 4 and p[2] == 'UWAGA':
                    out_n.append((p[0], 'g', p[1] + ': ' + p[3]))
        f = os.path.join(d, 'kontrola-299.txt')
        if os.path.exists(f):
            lines = open(f, encoding='utf-8', errors='replace').read().splitlines()
            last = max([i for i, x in enumerate(lines) if x.startswith('=== bieg')] or [-1])
            for x in lines[last + 1:]:
                p = x.split('	')
                if len(p) >= 4 and p[2] == 'BLAD':
                    out_a.append((p[1], 'g', 'BLAD ' + p[3]))
    return out_a, out_n


def analyse(path):
    a = load(path)
    s = {'img': a}
    s['center'], s['rgb'], s['dark_bg'] = center_share(a)
    s['rs_dark'], s['rs_bright'], s['reshade'] = reshade(a)
    s['top'] = top_band(a, s['reshade'])
    k = kind_of(path)
    if k.startswith(MISSION):
        s['yellow'] = yellow_band(a)
    if 'encyklopedia' in k or 'zadania' in k:
        s['dark'], s['edge'] = text_area(a)
    return s


def main(argv):
    out = None
    dirs = []
    i = 0
    while i < len(argv):
        if argv[i] == '--out' and i + 1 < len(argv):
            out = argv[i + 1]
            i += 2
            continue
        dirs.append(argv[i])
        i += 1
    if not dirs:
        print(__doc__)
        return 2
    files = []
    for d in dirs:
        for ext in ('*.png', '*.jpg', '*.bmp'):
            files += glob.glob(os.path.join(d, ext))
    res = {}
    for f in sorted(files):
        try:
            res[kind_of(f)] = (f, analyse(f))
        except Exception as e:  # noqa
            print('blad', f, e)
    alarms, notes = [], []
    for k, (f, s) in sorted(res.items()):
        off = None
        if not k.endswith('-off') and (k + '-off') in res:
            off = res[k + '-off'][1]
        if s['reshade']:
            notes.append((k, 'r', 'napis ReShade w lewym gornym rogu (ciemne %.2f, jasne %.2f) - nie oceniamy (299r5)' % (s['rs_dark'], s['rs_bright'])))
        if off is not None:
            pd = pair_diff(s['img'], off['img'])
            if 0 <= pd < PAIR_MIN:
                alarms.append((k, 'p', 'para -on = -off (silnie zmienionych pikseli %.2f%% < %.1f%%) - warstwa nie zadzialala albo widok nie ten' % (pd * 100, PAIR_MIN * 100)))
        if 'yellow' in s and s['yellow'] > YELLOW_MAX:
            alarms.append((k, 's', 'pas y 1060-1080: nasycona zolc %.1f%% (stary pasek Stamina)' % (s['yellow'] * 100)))
        if s['center'] > CENTER_MAX and not k.endswith('-off'):
            txt = 'srodek ekranu %.0f%% jednym kolorem rgb%s (> %.0f%%)%s' % (s['center'] * 100, s['rgb'], CENTER_MAX * 100,
                  '' if off is None else ', -off %.0f%%' % (off['center'] * 100))
            if s['dark_bg'] or world(k):
                notes.append((k, 'a', txt + (' - ciemne tlo gry' if s['dark_bg'] else ' - swiat gry')))
            elif parch(s['rgb']) and off is not None and s['center'] - off['center'] < PARCH_PP:
                notes.append((k, 'a', txt + ' - pergamin, nie wiecej niz gra (< 15 pp)'))
            else:
                alarms.append((k, 'a', txt + (' - pergamin o 15 pp i wiecej ponad gre' if parch(s['rgb']) and off is not None
                                              else ' - pergamin bez pary -off' if parch(s['rgb']) else '')))
        if off is not None and (s['reshade'] or off['reshade']):
            s['top'] = top_band(s['img'], True)
            off['top'] = top_band(off['img'], True)
        if off is not None:
            cd = corner_diff(s['img'], off['img'])
            if cd > 20 and s['reshade'] != off['reshade']:
                notes.append((k, 'r', 'lewy gorny rog rozni sie od -off (%.0f) - napis ReShade tylko na jednym z pary' % cd))
            if s['top'] > off['top'] * 2 + 0.01:
                alarms.append((k, 'b', 'pas y 0-%d: krawedzi %.3f, -off %.3f - tekst/rama ucieta u gory' % (TOP_PX, s['top'], off['top'])))
        elif s['top'] > 0.06 and not k.endswith('-off'):
            notes.append((k, 'b', 'pas y 0-%d: krawedzi %.3f (bez -off do porownania)' % (TOP_PX, s['top'])))
        if 'dark' in s and not k.endswith('-off'):
            if s['edge'] < TEXT_STROKE_MIN:
                alarms.append((k, 'c', 'tresc: kresek tekstu %.2f%% (< %.1f%%), ciemnych pikseli %.1f%%' % (s['edge'] * 100, TEXT_STROKE_MIN * 100, s['dark'] * 100)))
            elif off is not None and 'edge' in off and s['edge'] < off['edge'] * TEXT_EDGE_MIN:
                alarms.append((k, 'c', 'tresc: kresek tekstu %.2f%%, -off %.2f%% - mniej tresci niz w grze' % (s['edge'] * 100, off['edge'] * 100)))
    ga, gn = game_checks(dirs)
    alarms += ga
    notes += gn
    lines = ['# Kontrola zdjec (299r4 R3-79/R3-84, 299r5 R4-83/R4-85/R4-87)', '',
             'Zdjec: %d, alarmow: %d, uwag: %d.' % (len(res), len(alarms), len(notes)), '',
             '## Alarmy', '']
    lines += ['- %s [%s] %s' % a for a in alarms] or ['- brak']
    lines += ['', '## Uwagi', '']
    lines += ['- %s [%s] %s' % a for a in notes] or ['- brak']
    lines += ['', '## Wszystkie zdjecia', '', '| zdjecie | srodek | gora | ReShade | tekst ciemne | tekst krawedzie |', '|---|---|---|---|---|---|']
    for k, (f, s) in sorted(res.items()):
        lines.append('| %s | %.2f | %.3f | %s | %s | %s |' % (k, s['center'], s['top'], 'TAK' if s['reshade'] else '-',
                     '%.3f' % s['dark'] if 'dark' in s else '', '%.3f' % s['edge'] if 'edge' in s else ''))
    if out is None:
        out = os.path.join(dirs[0], 'kontrola-zdjec.md')
    with open(out, 'w', encoding='utf-8', newline='\n') as fh:
        fh.write('\n'.join(lines) + '\n')
    print('zdjec %d, alarmow %d, uwag %d -> %s' % (len(res), len(alarms), len(notes), out))
    for a in alarms:
        print('ALARM %s [%s] %s' % a)
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv[1:]))
