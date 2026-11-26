# -*- coding: utf-8 -*-
# 299r3-nowe-skorki: grafika rundy 3 dla Skin299New (kryt-r2 R2-21..R2-26). Wolane z nowe.py (main) - wynik w tym samym katalogu Nowe299.
#   conv_panel_*  - panel ciemnej skory B w ramie czarnego zelaza z mosiezna listwa (6 j.) i kutymi narozami: 9 wycinkow (rogi 32 j.),
#                   tlo okna rozmowy, odpowiedzi, sciany okna wydarzenia i bocznych paneli barteru;
#   conv_row_*    - wiersz odpowiedzi rozmowy 750 x 40 j.: spoczynek bez tla (tylko mosiezna kreska 1 j. u dolu), najechanie - pas pergaminu B
#                   z mosieznymi krawedziami, wcisniety - ciemniejszy pergamin;
#   conv_gold     - zloto gracza w medalionie: tabliczka skory z mosiezna obwodka, po prawej mosiezny pierscien pod monete (190 x 52 j.);
#   ev_rycina     - rycina sepia w oknie wydarzenia bez obrazu (560 x 315 j.): pergamin, sztych kreskowy Zelaznego Tronu na wachlarzu mieczy
#                   (mapa wysokosci medalionu menu), podwojna linia ramki;
#   sw_slot70     - pole herbu wojen fabularnych 70 x 63 j. (wezsze - nazwy frakcji w 1 linii);
#   sw_search_*   - pole Search wojen fabularnych: wglebiona ciemna skora z mosiezna nitka (3 wycinki, konce 24 j.);
#   menu_hbar     - najechanie opcji menu glownego: mosiezna listwa (dwie kreski 1 j. wygaszone ku koncom) i ciepla poswiata 340 x 40 j.
#   (recenzja 299r3) ev_iron_*  - rama obrazu wydarzenia: czarne zelazo 12 j. z mosiezna listwa i kutymi narozami, srodek przezroczysty (9 wycinkow,
#                   rogi 32 j.; zamiast cienkiej frame_cord grafiki ekranow B);
#   (recenzja 299r3) bt_panel_* - boczne plyty barteru: skora B z faktura (ziarno, przetarcia, cieniowanie) i slepym tloczeniem (podwojna wcisnieta
#                   linia 22 j. od ramy), rama zelazo+mosiadz, okucia w rogach (9 wycinkow, rogi 48 j.);
#   rycina (299r3) - czysty sztych: pergamin bez plam i kropek, kreski ostre bez szumu, tlo owalu z rzadkim kreskowaniem, ramka z rogami.
# Rysowane w 4K (2 px = 1 j.), ziarna stale.
# Uruchomienie: python -I nowe.py --r3 - zapisuje TYLKO obrazki tego modulu (reszta Nowe299 i manifest bez zmian poza wpisami r3).
import math
import numpy as np

import stylB_core as C  # noqa: E402
import ekrany as E  # noqa: E402

S = 2


def _d_lit(w, h):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy))
    lit = (np.minimum(xx, yy) <= np.minimum(w - 1 - xx, h - 1 - yy))
    return d, lit


def conv_panel(w=800, h=400, seed=211):
    """Panel ciemnej skory B (gladka, plamy wyciszone) w ramie zelaza 6 j. (zelazo 4 j. + mosiezna listwa 2 j.), cien wewnetrzny,
    kute okucia L w rogach (24 j.). Calosc kryjaca (alfa 1) - pod jasnym tekstem kontrast > 7:1."""
    col = C.leather_flat(h, w, seed=seed, base='#2a1a11', S=S, grad=False)
    lo = np.dstack([C.gblur(col[..., i], 30.0) for i in range(3)])
    mean = lo.reshape(-1, 3).mean(0)[None, None]
    col = (col - lo) + mean + (lo - mean) * 0.30
    d, lit = _d_lit(w, h)
    fw = 12
    col = col * (1 - np.exp(-np.clip(d - fw, 0, None) / 14.0) * 0.42)[..., None]
    img = C.rgba(col)
    img[..., 3] = 1.0
    fr = C.frame_iron(w, h, fw=fw, seed=seed + 3, brass_w=4)
    img = C.over(img, fr)
    for wc, (x, y) in (('tl', (0, 0)), ('tr', (w - 48, 0)), ('bl', (0, h - 48)), ('br', (w - 48, h - 48))):
        cp = C.corner_plate(48, seed=seed + 7, which=wc, rivets=1)
        img = C.place(img, cp, x, y)
    img[..., 3] = 1.0
    return img


def nine_pieces(name, img, c):
    """9 wycinkow (rogi c px) z jednego obrazka: name_tl, _t, _tr, _l, _c, _r, _bl, _b, _br."""
    h, w = img.shape[:2]
    xs = [(0, c), (c, w - c), (w - c, w)]
    ys = [(0, c), (c, h - c), (h - c, h)]
    keys = [['tl', 't', 'tr'], ['l', 'c', 'r'], ['bl', 'b', 'br']]
    out = {}
    for j, (y0, y1) in enumerate(ys):
        for i, (x0, x1) in enumerate(xs):
            out[name + '_' + keys[j][i]] = np.ascontiguousarray(img[y0:y1, x0:x1])
    return out


def conv_row(state, w=1500, h=80, seed=231):
    """Wiersz odpowiedzi rozmowy (750 x 40 j.)."""
    x = (np.arange(w, dtype=np.float32) - (w - 1) / 2.0) / (w / 2.0)
    fade = np.exp(-(np.abs(x) / 0.92) ** 10)
    if state == 'normal':
        img = np.zeros((h, w, 4), np.float32)
        bs = C.brass_surface(2, w, seed) / 255.0
        img[h - 3:h - 1, :, :3] = np.clip(bs * 0.85, 0, 1)
        img[h - 3:h - 1, :, 3] = (0.35 * np.exp(-(np.abs(x) / 0.75) ** 4))[None, :]
        return img
    col = C.parchment(w, h, seed=seed + 2, amp=0.45)
    if state == 'pressed':
        col = col * 0.86
    img = C.rgba(col)
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32)
    # cien u gory i u dolu pasa (pergamin wpuszczony w skore)
    sh = np.exp(-yy / 6.0) * 0.30 + np.exp(-(h - 1 - yy) / 6.0) * 0.20
    img[..., :3] *= (1 - sh)[..., None]
    bs = C.brass_surface(h, w, seed + 5) / 255.0
    for y0, k in ((0, 1.10), (h - 3, 0.80)):
        img[y0:y0 + 3, :, :3] = np.clip(bs[y0:y0 + 3] * k, 0, 1)
    img[..., 3] = fade[None, :]
    return img


def conv_gold(w=380, h=104, seed=241):
    """Zloto w medalionie (190 x 52 j.): tabliczka skory w mosieznej obwodce, po prawej mosiezny pierscien (r 22 j.) z ciemnym dnem -
    moneta gry (33 x 30 j.) siedzi w nim; liczba na skorze po lewej."""
    p = E.leather_plate(w - 8, h - 10, 'normal', seed=seed, shape='oct', rim=6, rivets=False)
    out = np.zeros((h, w, 4), np.float32)
    out = C.place(out, p, 4, 2)
    cx, cy, R = 156 * S, h / 2.0, 22 * S
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    r = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
    ring = np.clip(R - r + 0.5, 0, 1)
    hole = np.clip(R - 7 - r + 0.5, 0, 1)
    bs = C.brass_surface(h, w, seed + 3) / 255.0
    l = np.clip(((xx - cx) * -0.6 + (yy - cy) * -0.8) / max(R, 1), -1, 1)
    rc = np.clip(bs * (1.0 + 0.30 * l)[..., None], 0, 1)
    ringA = np.clip(ring - hole, 0, 1)
    out = C.over(out, np.dstack([rc, ringA]).astype(np.float32))
    dark = C.rgba_col(C.hexc('#140c07'), hole * 0.92)
    out = C.over(out, dark)
    inner_sh = np.clip(1 - (R - 7 - r) / 6.0, 0, 1) * hole * np.clip(-l, 0, 1) * 0.0 + np.clip(1 - (R - 7 - r) / 5.0, 0, 1) * hole * 0.5
    out = C.over(out, C.rgba_col(C.hexc('#000000'), inner_sh))
    return C.contact(out, 1, 2, 2, 0.45)


def menu_hbar(w=680, h=80, seed=251):
    """Najechanie opcji menu: mosiezna listwa - dwie kreski 1 j. (u gory i u dolu pasa) wygaszone ku koncom, miedzy nimi ciepla poswiata."""
    img = np.zeros((h, w, 4), np.float32)
    x = (np.arange(w, dtype=np.float32) - (w - 1) / 2.0) / (w / 2.0)
    fade = np.exp(-(np.abs(x) / 0.62) ** 4)
    yy = np.arange(h, dtype=np.float32)
    glow = np.exp(-((yy - (h - 1) / 2.0) / (h * 0.30)) ** 2)
    img[..., :3] = C.hexc('#d9b464') / 255.0
    img[..., 3] = (0.16 * glow)[:, None] * fade[None, :]
    bs = C.brass_surface(h, w, seed) / 255.0
    for y0 in (2, h - 4):
        img[y0:y0 + 2, :, :3] = np.clip(bs[y0:y0 + 2] * 1.12, 0, 1)
        img[y0:y0 + 2, :, 3] = 0.95 * fade[None, :]
        img[y0 + 2:y0 + 3, :, :3] = C.hexc('#120c06') / 255.0
        img[y0 + 2:y0 + 3, :, 3] = 0.5 * fade[None, :]
    # romb na srodku dolnej listwy
    cx, cy = w / 2.0, h - 3
    A = C.mk(w, h, lambda dd, s: dd.polygon([((cx - 10) * s, cy * s), (cx * s, (cy - 6) * s), ((cx + 10) * s, cy * s), (cx * s, (cy + 6) * s)], fill=255))
    img = C.over(img, np.dstack([np.clip(bs * 1.2, 0, 1), A]).astype(np.float32))
    return img


def sw_search(w=800, h=80, seed=261):
    """Pole Search: wglebiona ciemna skora (cien wewnetrzny od gory i z lewej, jasna warga u dolu), mosiezna nitka 1 j. dookola."""
    col = C.leather_flat(h, w, seed=seed, base='#1f140d', S=S, grad=False)
    d, lit = _d_lit(w, h)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    ins = np.exp(-np.clip(np.minimum(yy, xx) - 3, 0, None) / 7.0) * 0.55
    col = col * (1 - ins)[..., None]
    lip = np.exp(-np.clip(h - 1 - yy - 3, 0, None) / 3.0) * 0.20
    col = C.mixc(col, '#8a6a48', lip)
    img = C.rgba(col)
    bs = C.brass_surface(h, w, seed + 2) / 255.0
    band = d < 2
    img[..., :3] = np.where(band[..., None], np.clip(bs * np.where(lit, 0.70, 1.05)[..., None], 0, 1), img[..., :3])
    img[..., 3] = 1.0
    return img


def ev_iron(w=400, h=300, seed=281):
    """Rama obrazu wydarzenia (9 wycinkow, rogi 32 j.): zelazo 12 j. (mosiezna listwa 3 j. od srodka), kute okucia L 32 j. w rogach,
    srodek przezroczysty z cieniem 6 j. rzucanym przez rame na obraz (obraz osadzony w ramie, nie lezy na niej)."""
    fw = 12 * S
    img = C.frame_iron(w, h, fw=fw, seed=seed, brass_w=3 * S)
    d, lit = _d_lit(w, h)
    sh = np.exp(-np.clip(d - fw, 0, None) / (3.0 * S)) * 0.55 * (d >= fw)
    img = C.over(C.rgba_col(C.hexc('#050302'), sh), img)
    D = 32 * S
    for wc, (x, y) in (('tl', (0, 0)), ('tr', (w - D, 0)), ('bl', (0, h - D)), ('br', (w - D, h - D))):
        img = C.place(img, C.corner_plate(D, seed=seed + 7, which=wc, rivets=3), x, y)
    return img


def bt_panel(w=600, h=900, seed=291):
    """Boczna plyta barteru: skora B z faktura (bez wygladzania - ziarno, przetarcia, ciemniejszy dol), slepe tloczenie (dwie wcisniete linie
    22 i 26 j. od brzegu: ciemny rowek + jasna warga od dolu-prawej), winieta; rama zelazo 6 j. + mosiadz; okucia L 48 j. z nitami."""
    col = C.leather_flat(h, w, seed=seed, base='#30201a', S=S, grad=True)
    d, lit = _d_lit(w, h)
    for off in (22 * S, 26 * S):
        g = np.exp(-((d - off) / 1.1) ** 2)
        gl = np.exp(-((d - off - 1.6) / 1.0) ** 2)
        col = col * (1 - 0.45 * g)[..., None]
        col = C.mixc(col, '#7a5a40', gl * np.where(lit, 0.10, 0.22))
    fw = 12
    col = col * (1 - np.exp(-np.clip(d - fw, 0, None) / 18.0) * 0.40)[..., None]
    col = col * (1 - C.vignette(w, h, 0.22))[..., None]
    img = C.rgba(col)
    img[..., 3] = 1.0
    img = C.over(img, C.frame_iron(w, h, fw=fw, seed=seed + 3, brass_w=4))
    D = 96
    for wc, (x, y) in (('tl', (0, 0)), ('tr', (w - D, 0)), ('bl', (0, h - D)), ('br', (w - D, h - D))):
        img = C.place(img, C.corner_plate(D, seed=seed + 7, which=wc, rivets=3), x, y)
    img[..., 3] = 1.0
    return img


def rycina(Hm, w=1120, h=630, seed=271):
    """Rycina sepia: pergamin B, sztych kreskowy z mapy wysokosci medalionu (Zelazny Tron na wachlarzu mieczy) - kreski ukosne gestnieja
    w cieniu, krzyzowe w najglebszym cieniu, obrys konturow; tlo w owalu kreskowane poziomo i wygaszone; podwojna linia ramki."""
    col = C.parchment(w, h, seed=seed, amp=0.30, specks=False, stains=False)   # recenzja 299r3: bez plam i kropek (brudna pieczec)
    img = C.rgba(col)
    img[..., 3] = 1.0
    hm = Hm.shape[0]
    side = int(h * 0.92)
    from PIL import Image
    Hs = np.asarray(Image.fromarray(Hm.astype(np.float32), mode='F').resize((side, side), Image.BICUBIC), np.float32)
    x0, y0 = (w - side) // 2, (h - side) // 2
    H = np.zeros((h, w), np.float32)
    H[y0:y0 + side, x0:x0 + side] = Hs
    gy, gx = np.gradient(C.gblur(H, 1.2))
    k = 6.0
    nx, ny = -gx * k, -gy * k
    nn = np.sqrt(nx * nx + ny * ny + 1)
    L = C.LIGHT
    sh = (nx * L[0] + ny * L[1] + L[2]) / nn
    dark = np.clip((L[2] - sh) * 2.6, 0, 1)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    cx, cy = w / 2.0, h / 2.0
    r = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
    inside = np.clip((side * 0.47 - r) / 3.0, 0, 1)
    # kreski ukosne (odstep 5 px) i krzyzowe (najglebszy cien)
    p1 = ((xx + yy) % 5.0) / 5.0
    p2 = ((xx - yy) % 6.0) / 6.0
    line1 = np.clip((dark * 0.9 - np.abs(p1 - 0.5) * 2 + 0.25) * 3, 0, 1)
    line2 = np.clip(((dark - 0.55) * 1.6 - np.abs(p2 - 0.5) * 2 + 0.2) * 3, 0, 1)
    # kontury z gradientu wysokosci
    g = np.sqrt(gx * gx + gy * gy)
    edge = np.clip((g - 0.010) * 60, 0, 1)
    ink = np.clip(np.maximum(np.maximum(line1, line2), edge * 0.9) * inside, 0, 1)
    # tlo owalu: poziome kreski wygaszone ku brzegom
    ov = np.sqrt(((xx - cx) / (w * 0.47)) ** 2 + ((yy - cy) / (h * 0.44)) ** 2)
    bgm = np.clip((1 - ov) * 3, 0, 1) * (1 - inside)
    p3 = (yy % 6.0) / 6.0
    bg = np.clip((0.22 - np.abs(p3 - 0.5) * 2 + 0.05) * 3, 0, 1) * bgm * 0.35
    ink = np.maximum(ink, bg)   # recenzja 299r3: bez szumu w kreskach - sztych ostry
    img = C.over(img, C.rgba_col(C.hexc('#3d2412'), np.clip(ink, 0, 1) * 0.92))
    # podwojna linia ramki
    d, lit = _d_lit(w, h)
    rl = ((d >= 14) & (d < 17)) | ((d >= 22) & (d < 23))
    img = C.over(img, C.rgba_col(C.hexc('#3d2412'), rl.astype(np.float32) * 0.85))
    # rogi ramki: romby na przecieciu linii (jak w rycinach map)
    for cx2, cy2 in ((19, 19), (w - 20, 19), (19, h - 20), (w - 20, h - 20)):
        A = C.mk(w, h, lambda dd, s, a=cx2, b=cy2: dd.polygon([((a - 9) * s, b * s), (a * s, (b - 9) * s), ((a + 9) * s, b * s), (a * s, (b + 9) * s)], fill=255))
        img = C.over(img, C.rgba_col(C.hexc('#3d2412'), A * 0.9))
    img[..., 3] = 1.0
    return img


def build(nowe):
    """Slownik obrazkow rundy 3: nazwa -> (obraz RGBA, None, opis). nowe - modul nowe.py (menu_emblem, sw_slot, bar_piece_set)."""
    items = {}
    for k, v in nine_pieces('conv_panel', conv_panel(), 64).items():
        items[k] = (v, None, 'panel skory B w ramie zelazo+mosiadz (9 wycinkow, rogi 32 j.): rozmowa, okno wydarzenia, barter')
    for st in ('normal', 'hover', 'pressed'):
        items['conv_row_' + st] = (conv_row(st), None, 'wiersz odpowiedzi rozmowy 750x40 j.: ' + st)
    items['conv_gold'] = (conv_gold(), None, 'zloto gracza w medalionie 190x52 j.')
    _, Hm = nowe.menu_emblem(ret_h=True)
    items['ev_rycina'] = (rycina(Hm), None, 'rycina sepia okna wydarzenia bez obrazu 560x315 j.')
    items['sw_slot70'] = (nowe.sw_slot(140, 126), None, 'pole herbu wojen fabularnych 70x63 j.')
    for k, v in nowe.bar_piece_set('sw_search', sw_search(), 48, 48).items():
        items[k] = (v, None, 'pole Search wojen fabularnych: wglebiona skora (3 czesci, konce 24 j.)')
    items['menu_hbar'] = (menu_hbar(), None, 'najechanie opcji menu: mosiezna listwa 340x40 j.')
    for k, v in nine_pieces('ev_iron', ev_iron(), 64).items():
        items[k] = (v, None, 'rama obrazu wydarzenia: zelazo 12 j. + mosiadz, kute rogi, srodek przezroczysty (9 wycinkow, rogi 32 j.)')
    for k, v in nine_pieces('bt_panel', bt_panel(), 96).items():
        items[k] = (v, None, 'boczna plyta barteru: skora B z faktura i slepym tloczeniem w ramie (9 wycinkow, rogi 48 j.)')
    return items
