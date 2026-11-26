# -*- coding: utf-8 -*-
# 299r1: podglad nowych stylow paska (6 C1, 7 B4, 8 B2, 9) zlozony z obrazkow Pasek623/<styl> tak, jak uklada je MapBarSkin623 (4K, 2 px = 1 j.),
# na prawdziwym zdjeciu 4K paska w stylu 6 (stary, = 9) z autotestu: panele z trzech wycinkow (rog, srodek rozciagany do szerokosci widzetu, rog),
# gniazda nawigacji (navslot_*) z ikonami nav_*, przyciski btn_launch_* z napisami, obwodka tarczy na obrazie dnia gry, bieg czasu speed_* (pauza
# wybrana), ikony liczb info_* w miejscach znalezionych na zdjeciu (dopasowanie wzoru) i liczby/data w kolorach manifestu (text, warning, launch_text).
# Napisy (liczby, data, Army...) to ksztalty liter wyciete ze zdjecia - gra rysuje je swoja czcionka.
# Uruchom: python -I tools/stylB/pasek_podglad.py <zdjecie_4K.png> <katalog_wyjscia> [6 7 8 9]
import os, sys, json
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import stylB_core as C

P623 = os.path.join(C.IMAGES, 'Pasek623')
FOLDERS = {6: '6_parchment_iron', 7: '7_obsidian', 8: '8_black_oak', 9: '9_leather_iron'}
# polozenia (px ekranu 3840x2160) zmierzone na zdjeciu stylu 6 (raport618-pasek623-6), jak w makietach b299/pasek-prop
LEFT = (0, 2036, 1242, 124)
CENTRE = (1452, 1990, 944, 172)
RIGHT = (2416, 1964, 1424, 200)
TILES = [(22, 88), (94, 242), (250, 398), (404, 554), (560, 710), (716, 866), (872, 1022), (1028, 1206)]
NAVS = ['escape_menu', 'character_developer', 'inventory', 'manage_fleet', 'party', 'quest', 'clan', 'kingdom']
SEL = 3
BTNS = [(1469, 2040, 1594, 2091), (1469, 2100, 1594, 2151), (2245, 2040, 2370, 2091), (2245, 2100, 2370, 2151)]
DISC = (1919.5, 2100.5)
SPEED = [('speed_pause', 53), ('speed_play', 77), ('speed_fast', 105), ('speed_faster', 141)]
DATE = (1603, 2045, 1842, 2140)
STATS = (2440, 1976, 3840, 2160)


class Style:
    def __init__(self, n):
        self.dir = os.path.join(P623, FOLDERS[n])
        self.m = json.load(open(os.path.join(self.dir, 'manifest.json'), encoding='utf-8'))
        self.at = C.F(Image.open(os.path.join(self.dir, 'atlas.png')).convert('RGBA')) / 255.0
        self.col = self.m['colours']

    def img(self, k):
        e = self.m['images'][k]
        r = e.get('atlas')
        if r:
            return self.at[r['y']:r['y'] + r['h'], r['x']:r['x'] + r['w']].copy()
        return C.F(Image.open(os.path.join(self.dir, e['file'])).convert('RGBA')) / 255.0

    def three(self, k, W, H):
        """Panel jak MapBarSkin623.Slices: rog lewy (szerokosc L), srodek rozciagany, rog prawy; wysokosc rozciagana do H."""
        img = self.img(k)
        e = self.m['images'][k]
        L, R = e['nine_slice']['left'], e['nine_slice']['right']
        h, w = img.shape[:2]
        out = np.zeros((h, W, 4), np.float32)
        out[:, :L] = img[:, :L]
        out[:, W - R:] = img[:, w - R:]
        out[:, L:W - R] = C.resize(img[:, L:w - R], W - L - R, h)
        return C.resize(out, W, H) if H != h else out


def put(cv, img, x, y):
    """RGBA na plotno RGB 0..255."""
    H, W = cv.shape[:2]
    h, w = img.shape[:2]
    x, y = int(round(x)), int(round(y))
    x0, y0, x1, y1 = max(0, x), max(0, y), min(W, x + w), min(H, y + h)
    if x1 <= x0 or y1 <= y0:
        return
    s = img[y0 - y:y1 - y, x0 - x:x1 - x]
    a = s[..., 3:4]
    cv[y0:y1, x0:x1] = s[..., :3] * 255 * a + cv[y0:y1, x0:x1] * (1 - a)


def put_c(cv, img, cx, cy):
    h, w = img.shape[:2]
    put(cv, img, cx - w / 2, cy - h / 2)


def lum(a):
    return a[..., 0] * 0.299 + a[..., 1] * 0.587 + a[..., 2] * 0.114


def text_alpha(photo, box):
    """Jasne napisy na ciemnym tle stylu 6: alfa z jasnosci ponad tlo (mediana), czerwien osobno."""
    x0, y0, x1, y1 = box
    c = photo[y0:y1, x0:x1]
    l = lum(c)
    lb = np.percentile(l, 40)
    a = np.clip((l - lb - 14) / (190 - lb - 14), 0, 1)
    red = ((c[..., 0] - c[..., 1]) > 50) & (c[..., 0] > 150)
    return a, red


def ncc_match(A, T):
    """Znormalizowana korelacja (FFT) wzoru T w A; zwraca (wynik, y, x) lewego gornego rogu."""
    H, W = A.shape
    h, w = T.shape
    t = T - T.mean()
    tn = np.sqrt((t * t).sum()) + 1e-6
    FA = np.fft.rfft2(A)
    pad = np.zeros_like(A)
    pad[:h, :w] = t
    corr = np.fft.irfft2(FA * np.conj(np.fft.rfft2(pad)), s=A.shape)
    S = np.cumsum(np.cumsum(np.pad(A, ((1, 0), (1, 0))), 0), 1)
    S2 = np.cumsum(np.cumsum(np.pad(A * A, ((1, 0), (1, 0))), 0), 1)
    def box(Sx):
        return Sx[h:H + 1, w:W + 1] - Sx[:H - h + 1, w:W + 1] - Sx[h:H + 1, :W - w + 1] + Sx[:H - h + 1, :W - w + 1]
    s1, s2 = box(S), box(S2)
    var = np.clip(s2 - s1 * s1 / (h * w), 1e-6, None)
    c = corr[:H - h + 1, :W - w + 1] / (np.sqrt(var) * tn)
    i = np.unravel_index(np.argmax(c), c.shape)
    return float(c[i]), int(i[0]), int(i[1])


# srodki ikon na zdjeciu (przyblizone, potem dopasowanie wzoru w oknie +-48 px): rzad 1 i rzad 2 liczb, strzalka rozwijania
HINTS = [('info_gold', 2545, 2044), ('info_speed', 2720, 2044), ('info_ship_health', 2860, 2044), ('info_hit_points', 3035, 2044),
         ('info_troops', 3210, 2044), ('info_food', 3350, 2044), ('info_morale', 3502, 2044), ('info_piety', 3664, 2044),
         ('info_influence', 2710, 2128), ('info_view_distance', 2870, 2128), ('info_troop_wage', 3030, 2128), ('info_armoury_horses', 3170, 2128),
         ('info_armoury_pack', 3315, 2128), ('info_armoury_weapons', 3475, 2128)]
ARROW = (3812, 2044)   # strzalka rozwijania (gra rysuje ja odwrocona w dol)


def find_icons(photo, ref):
    """Ikony liczb na zdjeciu (styl 6 = obrazki 9_leather_iron): kazda w oknie wokol przyblizonego srodka, kilka skal."""
    got = []
    for k, cx, cy in HINTS:
        T0 = ref.img(k)
        best = None
        for s in np.arange(0.80, 1.01, 0.05):
            w, h = max(4, int(round(T0.shape[1] * s))), max(4, int(round(T0.shape[0] * s)))
            x0, y0 = int(cx - w / 2 - 48), int(cy - h / 2 - 48)
            x1, y1 = min(3840, x0 + w + 96), min(2160, y0 + h + 96)
            c = photo[y0:y1, x0:x1]
            A = np.clip((lum(c) - np.percentile(lum(c), 40) - 10) / 120, 0, 1)
            T = C.resize(T0, w, h)
            Ta = np.clip((lum(T[..., :3] * 255) * T[..., 3] - 10) / 120, 0, 1)
            # wzor przyciety do kadru (rzad 2 wychodzi pod krawedz ekranu)
            hh = min(h, A.shape[0]); Ta = Ta[:hh]
            if A.shape[0] < hh or A.shape[1] < w:
                continue
            sc, yy, xx = ncc_match(A, Ta)
            if best is None or sc > best[0]:
                best = (sc, k, s, x0 + xx, y0 + yy, w, h)
        if best is not None:
            got.append(best)
    return got


def render(photo, n, ref, icons, out):
    st = Style(n)
    cv = photo.copy()
    col = lambda k: C.hexc(st.col[k][:7])
    # tekst ze zdjecia (przed zakryciem)
    date_a, _ = text_alpha(photo, DATE)
    btn_a = [text_alpha(photo, (b[0] + 6, b[1] + 6, b[2] - 6, b[3] - 6))[0] for b in BTNS]
    sa, sred = text_alpha(photo, STATS)
    sa[2141 - STATS[1]:] = 0   # dolna listwa starego panelu (nie napis)
    ax, ay = ARROW
    sa[ay - 30 - STATS[1]:ay + 30 - STATS[1], ax - 40 - STATS[0]:] = 0
    for (_, k, s, x, y, w, h) in icons:
        xs, ys = x - STATS[0], y - STATS[1]
        sa[max(0, ys - 3):ys + h + 3, max(0, xs - 3):xs + w + 3] = 0
    # panele
    for key, (x, y, W, H) in (('panel_left', LEFT), ('panel_centre', CENTRE), ('panel_right', RIGHT)):
        put(cv, st.three(key, W, H), x, y)
    # nawigacja
    for i, (a0, a1) in enumerate(TILES):
        tw = a1 - a0
        slot = 'navslot_34' if tw < 100 else ('navslot_90' if tw > 160 else 'navslot_76')
        im = st.img(slot + ('_pressed' if i == SEL else '_normal'))
        put(cv, im, (a0 + a1) / 2 - im.shape[1] / 2, 2160 - im.shape[0])
        put_c(cv, st.img('nav_' + NAVS[i]), (a0 + a1) / 2, 2108)
    # srodek: przyciski, data, tarcza, bieg
    for b, a in zip(BTNS, btn_a):
        im = st.img('btn_launch_normal')
        put_c(cv, im, (b[0] + b[2]) / 2, (b[1] + b[3]) / 2)
        reg = cv[b[1] + 6:b[3] - 6, b[0] + 6:b[2] - 6]
        reg[:] = reg * (1 - a[..., None]) + col('launch_text') * a[..., None]
    reg = cv[DATE[1]:DATE[3], DATE[0]:DATE[2]]
    reg[:] = reg * (1 - date_a[..., None]) + col('text') * date_a[..., None]
    # obraz dnia gry (ze zdjecia) zostaje pod obwodka: przywrocenie kola r=57
    yy, xx = np.mgrid[0:2160, 1800:2040].astype(np.float32)
    disc = np.hypot(xx + 0.5 - DISC[0], yy + 0.5 - DISC[1]) < 57
    sub = cv[:, 1800:2040]
    sub[disc] = photo[:, 1800:2040][disc]
    put_c(cv, st.img('dial_ring'), DISC[0], DISC[1])
    for i, (k, sx) in enumerate(SPEED):
        put_c(cv, st.img(k + ('_selected' if i == 0 else '')), DISC[0] + 2 * sx, 2098)
    # liczby i ikony
    for (_, k, s, x, y, w, h) in icons:
        put(cv, C.resize(st.img(k), w, h), x, y)
    put_c(cv, st.img('extend_arrow')[::-1].copy(), ARROW[0], ARROW[1])
    reg = cv[STATS[1]:STATS[3], STATS[0]:STATS[2]]
    tc = np.where(sred[..., None], col('warning'), col('text'))
    reg[:] = reg * (1 - sa[..., None]) + tc * sa[..., None]
    im = Image.fromarray(np.clip(cv + 0.5, 0, 255).astype(np.uint8))
    p = os.path.join(out, 'podglad-%d.jpg' % n)
    im.resize((1920, 1080), Image.LANCZOS).save(p, quality=93)
    im.crop((0, 1800, 3840, 2160)).save(os.path.join(out, 'podglad-%d-pas4k.png' % n))
    return p


if __name__ == '__main__':
    shot, out = sys.argv[1], sys.argv[2]
    styles = [int(a) for a in sys.argv[3:]] or [6, 7, 8, 9]
    os.makedirs(out, exist_ok=True)
    photo = C.F(Image.open(shot).convert('RGB'))
    ref = Style(9)
    icons = find_icons(photo, ref)
    print('ikony na zdjeciu:', ', '.join('%s %.2f s%.2f @%d,%d' % (k, sc, s, x, y) for (sc, k, s, x, y, w, h) in icons))
    for n in styles:
        print(render(photo, n, ref, icons, out), flush=True)
