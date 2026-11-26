# -*- coding: utf-8 -*-
# 299: Pasek623/9_leather_iron (299r1: dawny styl 6, teraz styl paska 9; nowe 6-8 - pasek_rodzina.py) - dolny pasek mapy w stylu B (125 obrazkow: te same nazwy, polozenia w atlasie i klucze co 1_parchment; panele szersze - nizej).
# Panele: ksztalt (sylwetka alfy) paneli stylu 1, pole ciemnej skory, rama czarnego zelaza z mosiezna listwa; napisy jasne (#ead6a2, manifest).
# Ikony: nasze rysunki stylu 1 (alfa + rysunek wewnetrzny jako grawer) w mosiadzu; gniazda nawigacji z zelaza, aktywne w mosieznej ramce.
# 299r1 (recenzja): panele w rozmiarze ekranu 4K jak w pasek_rodzina.py (lewy 1240, srodek 944, prawy 1440 px; marginesy 32/72/48) - sylwetka
# stylu 1 poszerzona tylko w srodkowej (i tak rozciaganej) czesci, rogi bez zmian; tekstura skory generowana w docelowym rozmiarze (bez powiekszania).
# Uruchom z korzenia repo: python -I tools/stylB/pasek.py
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import stylB_core as C

SRC = os.path.join(C.IMAGES, 'Pasek623', '1_parchment')
OUT = os.path.join(C.IMAGES, 'Pasek623', '9_leather_iron')   # 299r1: styl paska 9

COLOURS = {
    'icon': '#d9c38f',
    'icon_hover': '#f0d78a',
    'icon_selected': '#f6e3a8',
    'launch_text': '#ead6a2',
    'launch_text_disabled': '#ead6a280',
    'sun': '#e0b85a',
    'text': '#ead6a2',
    'warning': '#f07a66',
}


def reddish(src):
    a = src[..., 3] > 0.5
    if not a.any():
        return False
    m = src[..., :3][a].mean(0)
    return m[0] > m[1] * 1.35 and m[0] > 0.35


def icon(Z, key, light=1.0, metal=None):
    src = Z.cut(key)
    if metal is None:
        metal = 'wax' if reddish(src) else 'brass'
    return C.relief_from_alpha(src[..., 3], metal, seed=len(key), light=light, src=src)


def well(w, h, state, seed=0, rim=4):
    """Gniazdo / przycisk paska: zelazo wpuszczone w mosiezna obwodke; hover - jasny mosiadz obwodki, zelazo +35% i wpieczona poswiata
    #f0d78a (recenzja 299: hover byl nie do odroznienia), pressed (aktywny) - skora i jasniejszy mosiadz."""
    sdf = C.sdf_poly(w, h, C.plate_pts(w, h, 'oct', min(8, h * 0.18)))
    pl = C.brass(w, h, 'rect', seed, level='hi' if state in ('pressed', 'hover') else 'mid', line=False, sdf=sdf)
    if state in ('pressed', 'hover'):
        pl[..., :3] = np.clip(pl[..., :3] * (1.12 if state == 'pressed' else 1.20), 0, 1)
    d = sdf[0]
    inner = np.clip(d - rim + 0.5, 0, 1)
    if state == 'pressed':
        col = C.leather_flat(h, w, seed + 3) * 0.85
        f = C.rgba(col, inner)
    else:
        f = C.iron_plate(w, h, 'rect', seed + 3, bw=2, sdf=(d - rim, sdf[1], sdf[2]))
        if state == 'hover':
            f[..., :3] = np.clip(f[..., :3] * 1.35, 0, 1)
        f[..., 3] *= inner
    out = C.over(pl, f)
    di = np.clip(d - rim, 0, None)
    out[..., :3] *= (1 - np.exp(-di / 3.0) * inner * 0.5)[..., None]
    if state == 'hover':
        out = C.inner_glow(out, d, rim, a=0.38, width=max(3.0, min(w, h) * 0.10))
    return out


def glyph_on(btn, Z, gkey, frac=0.62, light=1.0):
    g = Z.cut(gkey)
    h, w = btn.shape[:2]
    gh, gw = g.shape[:2]
    s = min(w * frac / gw, h * frac / gh)
    nw, nh = max(1, int(round(gw * s))), max(1, int(round(gh * s)))
    gs = C.resize(g, nw, nh)
    gi = C.relief_from_alpha(gs[..., 3], 'brass', seed=3, light=light * 1.15)
    return C.place(btn.copy(), gi, (w - nw) // 2, (h - nh) // 2)


def dial_parts(Z):
    ring_src = Z.cut('dial_ring')
    full_src = Z.cut('dial_full')
    A_ring = ring_src[..., 3]
    ring = C.framed_silhouette(A_ring, seed=91, fw=10, brass_w=4,
                               field=C.brass_surface(A_ring.shape[0], A_ring.shape[1], 92) * 0.85)
    A_full = full_src[..., 3]
    h, w = A_full.shape
    # 299r1b: pasek mapy przypiety do pergaminu sprzed 299r1 (parchment_p02) - Jeff wybiera styl paska osobno; ponowne uruchomienie
    # pasek.py nie moze zmienic jego wygladu przy okazji zmian pergaminu arkuszy
    face = C.parchment_p02(w, h, 93, base='#c4a46c', wrap=True)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    rr = np.sqrt((xx - w / 2 + 0.5) ** 2 + (yy - h / 2 + 0.5) ** 2)
    face = face * (1 - 0.30 * np.clip((rr - w * 0.25) / (w * 0.25), 0, 1) ** 2)[..., None]
    full = C.rgba(face, A_full)
    full = C.over(full, ring)
    # znaczniki godzin: 12 kresek zelaza na tarczy
    import math
    for k in range(12):
        a = k * math.pi / 6
        r0, r1 = w * 0.30, w * 0.36
        for t in np.linspace(0, 1, 12):
            r_ = r0 + (r1 - r0) * t
            x, y = w / 2 + r_ * math.cos(a), h / 2 + r_ * math.sin(a)
            xi, yi = int(x), int(y)
            if 0 <= xi < w - 1 and 0 <= yi < h - 1:
                full[yi:yi + 2, xi:xi + 2, :3] = C.hexc('#2a1d12') / 255
    full = C.put_rivet(full, w / 2, h / 2, 8, 'iron4')
    return ring, full


# rozmiar paneli w px PNG (= px ekranu 4K) i marginesy rogow - jak pasek_rodzina.PANELS
PANELS = {'panel_left': (1240, 124, 32, 48), 'panel_centre': (944, 172, 72, 72), 'panel_right': (1440, 200, 48, 32)}


def widen(A, W, L0, R0):
    """Sylwetka alfy o szerokosci W: lewe L0 i prawe R0 kolumn bez zmian, srodek (jednolity w poziomie - nine_slice) rozciagniety."""
    h, w = A.shape
    mid = A[:, L0:w - R0]
    xs = np.linspace(0, mid.shape[1] - 1, W - L0 - R0)
    x0 = np.floor(xs).astype(int)
    x1 = np.minimum(x0 + 1, mid.shape[1] - 1)
    t = (xs - x0)[None, :].astype(np.float32)
    m = mid[:, x0] * (1 - t) + mid[:, x1] * t
    return np.concatenate([A[:, :L0], m, A[:, w - R0:]], axis=1).astype(np.float32)


def build():
    Z = C.Zestaw(SRC)
    I = {}
    for k in ('panel_left', 'panel_centre', 'panel_right'):
        src = Z.cut(k)
        e0 = Z.imgs[k]['nine_slice']
        W, H, L, R = PANELS[k]
        A = widen(src[..., 3], W, e0['left'], e0['right'])
        h0, w0 = A.shape
        pnl = C.framed_silhouette(A, seed=len(k) * 7, fw=16, brass_w=4, field=C.leather_flat(h0, w0, len(k)) * 0.78)
        h, w = A.shape
        # nity w rogach (w nierozciaganych wycinkach)
        for x in (min(L - 10, 14), w - min(R - 10, 14)):
            for y in (h - 14,):
                if A[int(y), int(x)] > 0.5:
                    pnl = C.put_rivet(pnl, x, y, 10, 'brass')
        I[k] = pnl
    for k in Z.imgs:
        if k in I:
            continue
        w, h = Z.size(k)
        if k.startswith('navslot_'):
            st = k.rsplit('_', 1)[1]
            I[k] = well(w, h, st, seed=w)
        elif k.startswith('btn_nav_') or k.startswith('btn_speed_'):
            st = k.rsplit('_', 1)[1]
            I[k] = well(w, h, st, seed=w + 1, rim=4 if w > 60 else 3)
        elif k.startswith('btn_launch_'):
            st = k.rsplit('_', 1)[1]
            b = well(w, h, 'pressed' if st == 'pressed' else ('hover' if st == 'hover' else 'normal'), seed=7, rim=4)
            if st == 'disabled':
                b = C.state_variant(b, 'disabled')
            I[k] = b
        elif k.startswith('speedbtn_'):
            _, name, st = k.split('_')
            b = well(w, h, st, seed=11, rim=3)
            I[k] = glyph_on(b, Z, 'speed_' + name, 0.60, light=1.15 if st == 'hover' else 1.0)
        elif k.startswith('speed_'):
            parts = k.split('_')
            st = parts[2] if len(parts) > 2 else 'normal'
            light = {'normal': 0.85, 'hover': 1.10, 'selected': 1.25}[st]
            I[k] = C.relief_from_alpha(Z.cut(k)[..., 3], 'brass', seed=len(k), light=light)
        elif k.startswith('nav_'):
            # najechana = ten sam rysunek co zwykla (styl 1 mial w czesci najechanych pelna czerwien bez kreski), jasniejszy mosiadz
            base = k[:-6] if k.endswith('_hover') and k[:-6] in Z.imgs else k
            I[k] = icon(Z, base, light=1.22 if base != k else 0.92, metal='brass')
        elif k.startswith('icon_') or k.startswith('info_') or k in ('extend_arrow', 'army_icon', 'dial_sun'):
            I[k] = icon(Z, k, light=1.1 if k == 'dial_sun' else 1.0)
        elif k == 'army_bg':
            A = Z.cut(k)[..., 3]
            if A.min() > 0.5:
                sdf = C.sdf_poly(w, h, C.plate_pts(w, h, 'oct', 12))
                A = np.clip(sdf[0] + 0.5, 0, 1)
            I[k] = C.framed_silhouette(A, seed=5, fw=10, brass_w=3)
        elif k.startswith('army_front_'):
            st = k.rsplit('_', 1)[1]
            I[k] = well(w, h, 'pressed' if st == 'pressed' else ('hover' if st == 'hover' else 'normal'), seed=13, rim=4)
        elif k == 'rosette':
            I[k] = C.rivet(w, 'brass')
    ring, full = dial_parts(Z)
    I['dial_ring'] = ring
    I['dial_full'] = full
    # wzor (styl 1) ma mniejsze panele: rozmiar, game_w i marginesy paneli wedlug PANELS (kod czyta je z manifestu)
    for k, (W, H, L, R) in PANELS.items():
        e = Z.imgs[k]
        e['w'], e['h'], e['game_w'], e['game_h'] = W, H, W // 2, H // 2
        e['nine_slice'] = dict(e['nine_slice'], left=L, right=R)
        e['note'] = e.get('note', '') + ' (299r1: size of the panel on a 4K screen, the stretched middle is not enlarged)'
    Z.write(OUT, I, colours=dict(COLOURS), extra={'name': 'Leather and black iron (B, former 6)', 'style': 9})
    return I


if __name__ == '__main__':
    build()
    print('Pasek623/9_leather_iron OK', flush=True)
