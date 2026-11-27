# -*- coding: utf-8 -*-
# 299r5-nowe-skorki: grafika rundy 5 dla Skin299New (kryt-r4 R4-21..R4-23). Wolane z nowe.py --r5 - zapis TYLKO tych obrazkow i ich wpisow w manifescie.
#   menu_strip - lewy pas menu glownego ROT: GLADKA skora B (bez kraty pikowania - R4-21), szyny zelaza z mosiezna listwa i nitami jak dotad;
#   menu_hbar  - najechanie opcji menu: mosiezna listwa wyrazniejsza (kreski 2 j., poswiata 0,30 - R4-21 "brak hover");
#   log_btn_*  - przyciski zwin/rozwin/zamknij dziennika: mosiezne groty 20 j. (R4-23 - zamiast ciemnych kwadratow).
# Rysowane w 4K (2 px = 1 j.), ziarna stale.
import numpy as np
import stylB_core as C


def menu_hbar(w=680, h=80, seed=251):
    """Najechanie opcji menu (340 x 40 j.): dwie mosiezne kreski 2 j. wygaszone ku koncom, ciepla poswiata 0,30, romb na dolnej kresce."""
    img = np.zeros((h, w, 4), np.float32)
    x = (np.arange(w, dtype=np.float32) - (w - 1) / 2.0) / (w / 2.0)
    fade = np.exp(-(np.abs(x) / 0.66) ** 4)
    yy = np.arange(h, dtype=np.float32)
    glow = np.exp(-((yy - (h - 1) / 2.0) / (h * 0.34)) ** 2)
    img[..., :3] = C.hexc('#d9b464') / 255.0
    img[..., 3] = (0.30 * glow)[:, None] * fade[None, :]
    bs = C.brass_surface(h, w, seed) / 255.0
    for y0 in (2, h - 6):
        img[y0:y0 + 4, :, :3] = np.clip(bs[y0:y0 + 4] * 1.18, 0, 1)
        img[y0:y0 + 4, :, 3] = 1.0 * fade[None, :]
        img[y0 + 4:y0 + 5, :, :3] = C.hexc('#120c06') / 255.0
        img[y0 + 4:y0 + 5, :, 3] = 0.55 * fade[None, :]
    cx, cy = w / 2.0, h - 4
    A = C.mk(w, h, lambda dd, s: dd.polygon([((cx - 14) * s, cy * s), (cx * s, (cy - 8) * s), ((cx + 14) * s, cy * s), (cx * s, (cy + 8) * s)], fill=255))
    img = C.over(img, np.dstack([np.clip(bs * 1.25, 0, 1), A]).astype(np.float32))
    return img


def _grot(kind, D=40, seed=301, state='normal'):
    """Mosiezny grot 20 x 20 j. (40 px) w relefie: 'min' - grot w dol (zwin), 'max' - grot w gore (rozwin), 'x' - dwa skrzyzowane groty
    (zamknij). Ciemny obrys 1 j. (czytelny na skorze i pergaminie), hover - jasniejszy mosiadz, pressed - ciemniejszy."""
    c = D / 2.0
    if kind == 'min':
        polys = [[(c - 15, c - 6), (c + 15, c - 6), (c, c + 11)]]
    elif kind == 'max':
        polys = [[(c - 15, c + 8), (c + 15, c + 8), (c, c - 9)]]
    else:
        t = 4.2
        polys = [[(c - 15 + t, c - 15), (c + 15, c + 15 - t), (c + 15 - t, c + 15), (c - 15, c - 15 + t)],
                 [(c + 15 - t, c - 15), (c + 15, c - 15 + t), (c - 15 + t, c + 15), (c - 15, c + 15 - t)]]

    def draw(dd, s):
        for pts in polys:
            dd.polygon([(x * s, y * s) for x, y in pts], fill=255)
    A = C.mk(D, D, draw).astype(np.float32)
    img = C.relief_from_alpha(A, metal='brass', seed=seed, light=1.15 if state == 'hover' else (0.78 if state == 'pressed' else 1.0), outline=True)
    return img


def lg_fade(w=64, h=48):
    """Zanik u dolu listy ksiegi BEE (24 j.): kolor sredni pergaminu arkusza B (sheet_fill4k wspolnej grafiki ekranow), alfa 0 -> 0,92 ku dolowi
    (wygladzone smoothstep) - ostatni wiersz wygasa zamiast twardego ciecia. Rozciagany w poziomie (jednolity kolor - bez smug)."""
    import os
    from PIL import Image
    src = os.path.join(C.IMAGES, 'Ekrany624', C.STYLE_DIR, 'sheet_fill4k.png')
    try:
        im = np.asarray(Image.open(src).convert('RGB'), np.float32) / 255.0
        col = im.reshape(-1, 3).mean(0)
    except Exception:
        col = C.hexc('#cdb07c') / 255.0
    img = np.zeros((h, w, 4), np.float32)
    img[..., :3] = col
    t = np.linspace(0.0, 1.0, h, dtype=np.float32)
    a = t * t * (3 - 2 * t) * 0.92
    img[..., 3] = a[:, None]
    return img


def build(nowe):
    """Slownik obrazkow rundy 5: nazwa -> (obraz RGBA, None, opis). nowe - modul nowe.py."""
    items = {}
    items['menu_strip'] = (nowe.menu_strip(smooth=True), None, 'lewy pas menu glownego ROT 445x1080 j.: gladka skora B, szyny zelaza z mosiezna listwa i nitami (299r5)')
    items['menu_hbar'] = (menu_hbar(), None, 'najechanie opcji menu: mosiezna listwa 340x40 j. (299r5: kreski 2 j., poswiata 0,30)')
    for k in ('min', 'max', 'x'):
        for st in ('normal', 'hover', 'pressed'):
            items['log_btn_%s_%s' % (k, st)] = (_grot(k, state=st), None, 'dziennik: mosiezny grot 20x20 j. (%s, %s) (299r5)' % (k, st))
    items['lg_fade'] = (lg_fade(), None, 'ksiega BEE: zanik pergaminu u dolu listy 24 j. (299r5)')
    return items
