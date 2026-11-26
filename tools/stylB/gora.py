# -*- coding: utf-8 -*-
# 299: Gora623/6_leather_iron - gorna nakladka menu osady i spotkania w stylu B (te same nazwy, wymiary, polozenia w atlasie i klucze co 1_parchment).
# Panele: ksztalt paneli stylu 1 (sylwetka alfy - okna, wciecia i przezroczyste pasy zostaja), pole pergaminu p02, rama czarnego zelaza z mosiezna
# listwa (bez arrasu i bez sznura). Napisy ciemne jak dotad (kolory z manifestu, kontrast liczony na srodku pergaminu B).
# Warianty _plain/_bare = ten sam obrazek (ozdobniki MapBarOrnaments623 dotycza tylko stylu 1); top_left_arras_layer = kopia top_left (styl B go nie uzywa).
# Uruchom z korzenia repo: python -I tools/stylB/gora.py
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import stylB_core as C
import ekrany as E

SRC = os.path.join(C.IMAGES, 'Gora623', '1_parchment')
OUT = os.path.join(C.IMAGES, 'Gora623', C.STYLE_DIR)

COLOURS = {
    'change_negative': '#5e160e',
    'change_positive': '#22401a',
    'count_on_portrait': '#ecd391',
    'gold': '#47330f',   # 299r1b: ciemniej (pergamin bez zawijania ciemniejszy przy szerszej ramie - kontrast >= 4,5)
    'gold_dark': '#3e2c0c',
    'gold_light': '#ecd391',
    'hover': '#5e160e',
    'name_ally': '#22401a',
    'name_enemy': '#5e160e',
    'name_neutral': '#3a2410',
    'name_player': '#123a2a',
    'strip_chars': '#5e160e',
    'strip_parties': '#24180c',
    'text': '#3a2410',
    'text_dark': '#24180c',
    'warning': '#5e160e',
    'warning_anim': ['#3a2410', '#5e160e'],
    'warning_text': '#5e160e',
}


def panel(Z, key, seed, base=C.PARCH, fw=18, corners=('tl', 'tr', 'bl', 'br'), D=44):
    """299r1b (recenzja M2/P2): pergamin bez zawijania (plamy izotropowe - kafel zawijany o wysokosci ~200-400 px dawal pionowe pasy),
    rama 9 j. czarne zelazo + mosiezna listwa 2,5 j., kute naroza z nitami w rogach sylwetki (D px, w wycinkach 9-slice nierozciaganych)."""
    src = Z.cut(key)
    A = src[..., 3]
    h, w = A.shape
    field = C.parchment(w, h, seed, base=base, amp=0.45, wrap=False, stains=False, blob=0.45)
    d = C.edge_dist(A, 60)
    field = field * (0.86 + 0.14 * np.clip((d - fw) / 50.0, 0, 1) ** 0.8)[..., None]
    img = C.framed_silhouette(A, seed=seed, fw=fw, brass_w=5, field=field)
    ys, xs = np.where(A > 0.5)
    if len(ys):
        y0, y1, x0, x1 = int(ys.min()), int(ys.max()), int(xs.min()), int(xs.max())
        pos = {'tl': (x0, y0), 'tr': (x1 + 1 - D, y0), 'bl': (x0, y1 + 1 - D), 'br': (x1 + 1 - D, y1 + 1 - D)}
        for wh in corners:
            x, y = pos[wh]
            cx_, cy_ = (x0 + 3 if wh[1] == 'l' else x1 - 3), (y0 + 3 if wh[0] == 't' else y1 - 3)
            if wh[0] == 't' and y0 == 0:
                continue   # gorny brzeg na brzegu ekranu - bez narozy
            if A[cy_, cx_] < 0.5:
                continue   # rog sylwetki wyciety (okno, skos) - bez narozy
            cp = C.corner_plate(D, seed=seed + len(wh), which=wh, rivets=3)   # 299r2b: bez guza - nit takze w rogu
            img = C.place(img, cp, x, y)
        img[..., 3] = np.minimum(img[..., 3], np.clip(A, 0, 1))   # naroza nie wychodza poza sylwetke stylu 1 (uklad gry)
    return img


def brass_slot(w, h, t=6, seed=17):   # 299r4 (R3-18): t 6 px - sam mosiadz 4 px = 2 px przy 1080p (bylo 4: mosiadz 1 px)
    """299r3: ramka mosiezna t px (2 j. gry przy 2x): plaski szczotkowany mosiadz, 1 px ciemny rant na zewnatrz, 1 px jasna faza od srodka,
    pod nia 1 px ciemna linia i miekki cien 4 px do srodka; srodek przezroczysty (kolory 0..1 - hexc daje 0..255, dzielimy)."""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy))
    ring_col = np.clip(C.brass_surface(h, w, seed) / 255.0, 0, 1)
    ring_col = np.where((d < 1)[..., None], C.hexc('#2a1c0a')[None, None] / 255.0, ring_col)                       # rant zewnetrzny
    ring_col = np.where(((d >= t - 1) & (d < t))[..., None], C.hexc('#e6cc8c')[None, None] / 255.0 * 0.92, ring_col)  # faza od srodka
    out = np.zeros((h, w, 4), np.float32)
    ring = (d < t)
    dark = (d >= t) & (d < t + 1)
    sh = np.clip(1.0 - (d - t - 1) / 4.0, 0, 1) * (d >= t + 1)
    col = C.hexc('#1a1008') / 255.0
    out[..., :3] = np.where(ring[..., None], ring_col, col[None, None])
    out[..., 3] = np.where(ring, 1.0, np.maximum(dark * 0.70, sh * 0.22))
    # 299r4 (recenzja: plaska listwa 6/10): faza - gorny i lewy bok jasniejszy, dolny i prawy ciemniejszy (swiatlo z lewej gory),
    # ukosne styki w rogach (najblizszy brzeg); w rogach nity mosiezne 11 px (w komorce rogu 16 px 9-slice - nie rozciagane)
    side_tl = np.minimum(xx, yy) <= np.minimum(w - 1 - xx, h - 1 - yy)
    body = ring & (d >= 1) & (d < t - 1)
    k = np.where(side_tl, 1.16, 0.74)
    out[..., :3] = np.where(body[..., None], np.clip(out[..., :3] * k[..., None], 0, 1), out[..., :3])
    n0 = C._rv_n[0]   # licznik nitow bez zmian - pozostale obrazki Gora623 (panele) zostaja piksel w piksel
    for (x, y) in ((0, 0), (w - 11, 0), (0, h - 11), (w - 11, h - 11)):
        out = C.place(out, C.rivet(11), x, y)
    C._rv_n[0] = n0
    return out.astype(np.float32)


def bottom_band(img, seed, band=20, shadow=12):
    """299r3 (R2-14): dolna listwa zelazo + mosiadz (10 j. = 20 px przy 2x) na dole sylwetki i cien pod nia (tam, gdzie obrazek ma przezroczysty pas)."""
    h, w = img.shape[:2]
    A = img[..., 3]
    cols = np.where(A.max(axis=0) > 0.5)[0]
    if len(cols) == 0:
        return img
    rows = np.where(A[:, w // 2] > 0.5)[0]
    yb = int(rows.max()) + 1 if len(rows) else h
    y0 = max(0, yb - band)
    out = img.copy()
    colmask = (A[max(0, yb - 2), :] > 0.5).astype(np.float32)
    iron = C.iron_fill(band, w, seed, vertical=False)
    if iron.shape[-1] == 4:
        iron = iron[..., :3]
    if iron.max() > 1.5:
        iron = iron / 255.0   # iron_fill daje skale 0..255
    seg = out[y0:yb]
    m = colmask[None, :, None]
    seg[..., :3] = seg[..., :3] * (1 - m) + iron[:yb - y0] * m
    # mosiezna listwa 3 px na gornej krawedzi pasa i 1 px ciemna pod nia
    br = np.clip(C.brass_surface(4, w, seed) / 255.0, 0, 1)   # plaski mosiadz (brass() przy 4 px to sam ciemny rant)
    seg[:3, :, :3] = seg[:3, :, :3] * (1 - m[:1]) + br[:3] * m[:1]
    seg[3:4, :, :3] = seg[3:4, :, :3] * (1 - m[:1]) + (C.hexc('#120c06') / 255.0)[None, None] * m[:1]
    out[y0:yb] = seg
    for i in range(min(shadow, h - yb)):
        a = 0.40 * (1 - i / float(shadow)) ** 1.5
        row = out[yb + i]
        na = row[..., 3] + (1 - row[..., 3]) * a * colmask
        row[..., :3] = np.where(row[..., 3:4] > 0, row[..., :3], (C.hexc('#0a0604') / 255.0)[None])
        row[..., 3] = na
    return out


def build():
    Z = C.Zestaw(SRC)
    I = {}
    for base in ('top_left', 'top_right', 'enc_half_l', 'enc_half_r', 'enc_centre'):
        cor = ('tl', 'tr', 'bl') if base == 'top_left' else ('tl', 'tr', 'bl', 'br')   # prawy koniec top_left lezy pod prawym panelem
        D = 48 if base == 'top_left' else 72   # top_left: lewy wycinek 9-slice ma 48 px
        img = panel(Z, base + '_bare', seed=len(base) * 5, corners=cor, D=D)
        if base == 'enc_centre':
            # dolny grot (os srodka) - medalion zelaza z nitem w miejscu wezla stylu 1
            h, w = img.shape[:2]
            ys = np.where(Z.cut(base)[..., 3][:, w // 2] > 0.5)[0]
            yb = int(ys.max()) if len(ys) else h - 20
            img = C.place(img, E.boss(30, 7, 'iron'), w // 2 - 15, yb - 34)
        if base in ('enc_half_l', 'enc_half_r'):
            img = bottom_band(img, seed=len(base) * 3)
        I[base] = img
        I[base + '_bare'] = img
        I[base + '_plain'] = img
    I['top_left_arras_layer'] = I['top_left']
    for k in Z.imgs:
        if k in I:
            continue
        w, h = Z.size(k)
        src = Z.cut(k)
        if k.startswith('icon_') or k == 'war_icon':
            I[k] = C.relief_from_alpha(src[..., 3], 'wax' if k.endswith('_warn') else 'brass_dark', seed=len(k), src=src)
        elif k in ('page_arrow', 'plus_button'):
            I[k] = C.relief_from_alpha(src[..., 3], 'brass', seed=len(k), src=src)
        elif k == 'portrait_bg':
            # 299r3 (R2-13): tlo okna portretu przezroczyste - pod twarza nic nie malujemy (czarny prostokat, gdy obraz postaci jeszcze nie gotowy)
            I[k] = np.zeros((h, w, 4), np.float32)
        elif k == 'portrait_slot':
            # 299r3 (R2-13), 299r4 (R3-18): ramka mosiezna 3 j. (6 px: rant, 4 px mosiadzu, faza) z cienkim cieniem do srodka, srodek przezroczysty (pusty slot nie jest czarna plyta)
            I[k] = brass_slot(w, h)
        elif k == 'sep_h':
            I[k] = E.line_rule(w, h, None, fade=True)
        elif k == 'sep_v':
            I[k] = np.ascontiguousarray(np.transpose(E.line_rule(h, w, None, fade=True), (1, 0, 2))[:, ::-1])
        elif k in ('strip_chars', 'strip_parties'):
            base = '#c9a076' if k == 'strip_chars' else '#bfa274'
            field = C.parchment(w, h, len(k), base=base, wrap=False, stains=False, blob=0.45)   # 299r1b: bez pionowych pasow kafla
            A = src[..., 3]
            I[k] = C.framed_silhouette(A, seed=len(k), fw=8, brass_w=3, field=field)
        elif k == 'strip_frame':
            A = src[..., 3]
            field = C.iron_fill(h, w, 3, vertical=True) * 1.2
            I[k] = C.framed_silhouette(A, seed=21, fw=6, brass_w=2, field=field)
        else:
            raise RuntimeError('Gora623: brak przepisu dla ' + k)
    m = Z.m
    con = {}
    for k in m.get('contrast', {}):
        con[k] = m['contrast'][k]
    # kontrast w B: kolor napisu z opisu klucza na srodku pergaminu B (#c9aa74)
    pairs = {'ink': COLOURS['text'], '#7a1e14': COLOURS['change_negative'], '#24491a': COLOURS['change_positive'], '#174a37': COLOURS['name_player'],
             '#22501a': COLOURS['name_ally'], '#4a2e18': COLOURS['name_neutral']}
    for k in con:
        col = COLOURS['text']
        for tag, c in pairs.items():
            if '(' + tag + ')' in k:
                col = c
        bg = '#c9a076' if k.startswith('strip_chars') else C.PARCH
        con[k] = round(C.contrast(col, bg), 2)
    Z.write(OUT, I, colours=dict(COLOURS), extra={'name': 'Leather and black iron (B)', 'style': 6, 'contrast': con,
                                                  'arras': 'brak - styl B bez arrasu (pergamin p02, rama zelazo + mosiadz)'},
            override={'top_right': {'nine_slice': {'left': 96, 'right': 96, 'top': 0, 'bottom': 0},
                                    'note_299r3': 'trzy wycinki poziome - panel notabli zwezany do liczby portretow (MenuOverlaySkin623.FitRightPanel)'}})
    return I


if __name__ == '__main__':
    build()
    print('Gora623/%s OK' % C.STYLE_DIR, flush=True)
