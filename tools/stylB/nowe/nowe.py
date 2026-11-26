# -*- coding: utf-8 -*-
# 299r1-nowe: grafika NOWYCH skorek stylu B (Skin299New*.cs) - menu glowne ROT, karty startu kampanii BK.
# Wynik: Armoury/Images/Nowe299/6_leather_iron/*.png + manifest.json ("images": file, game_w/game_h w jednostkach 1080p).
# BEZ 9-slice silnika (brzeg 9-slice silnik rysuje w px tekstury razy skala - przy teksturze 2x bylby 2x grubszy i rozmyty): kazdy obrazek
# ma rozmiar docelowy widzetu (karta BK 200 x 500 j. ~ 196 x 501 j. w oknie startu = ok. 1:1 w 4K).
# Wszystko rysowane W PELNEJ ROZDZIELCZOSCI 4K (2 px = 1 j. gry; gra 3840x2160 ze skala UI 2) - szum i ziarno liczone w docelowych pikselach,
# zadnego powiekszania. Materialy z stylB_core (zrodlo prawdy: makiety 298). Ziarna stale - ten sam wynik.
# Uruchomienie z korzenia repo: python -I tools/stylB/nowe/nowe.py
import os, sys, json
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import stylB_core as C  # noqa: E402

OUT = os.path.join(C.IMAGES, 'Nowe299', C.STYLE_DIR)
S = 2   # px na jednostke gry


def menu_strip(w=890, h=2160):
    """Lewy pas menu glownego (445 x 1080 j.): pikowana skora B (krata jak tlo ekranow, skala 4K) przyciemniona ku gorze i dolowi,
    po prawej szyna czarnego zelaza 14 j. z mosiezna listwa od strony skory i mosieznymi nitami co 120 j."""
    col = C.leather_quilt(w, h, seed=111, grid=(2 * (960.0 % 108.0), 80.0, 432.0, 288.0), k=2.0)
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32) / (h - 1)
    shade = 0.80 - 0.10 * np.exp(-((yy - 0.0) / 0.22) ** 2) - 0.14 * np.clip((yy - 0.70) / 0.30, 0, 1)
    col = col * shade[..., None]
    img = C.rgba(col)
    rail = 28
    x0 = w - rail
    # cien szyny na skorze (wewnetrzny, 24 j.)
    xx = np.mgrid[0:h, 0:w][1].astype(np.float32)
    dist = np.clip(x0 - 6 - xx, 0, None)
    sh = 0.50 * np.exp(-dist / (12.0 * S))
    img[..., :3] *= (1 - sh)[..., None]
    bar = C.iron_plate(rail, h, 'rect', 7, bw=4, vertical=True)
    img = C.place(img, bar, x0, 0)
    # mosiezna listwa 3 j. na styku skory i zelaza
    bw = 6
    bs = C.brass_surface(h, bw, 9) / 255.0
    lit = np.array([1.12, 1.05, 0.95, 0.85, 0.72, 0.55], np.float32)[None, :, None]
    img[:, x0 - bw:x0, :3] = np.clip(bs * lit, 0, 1)
    img[:, x0 - bw - 1, :3] *= 0.35
    for y in range(120 * S, h - 60 * S, 120 * S):
        img = C.put_rivet(img, x0 + rail / 2.0, y, 14, 'brass')
    img[..., 3] = 1.0
    return img


def menu_shadow(w=32, h=2160):
    """Cien rzucany przez szyne na scene (16 j. w prawo od pasa)."""
    img = np.zeros((h, w, 4), np.float32)
    img[..., :3] = C.hexc('#0e0805') / 255.0
    x = np.arange(w, dtype=np.float32)
    img[..., 3] = (0.55 * np.exp(-x / (5.0 * S)))[None, :]
    return img


def brass_shape(w, h, pts, seed=3):
    """Plaski kuty ksztalt mosiezny z wielokata (male ozdobniki): szczotkowany mosiadz, jasny rant od swiatla (lewa-gora), ciemny od cienia,
    obrys 1 px #24180a, cien kontaktowy. Bez fazy brass() - przy wysokosci kilku j. faza zjadala caly ksztalt."""
    A = C.mk(w, h, lambda d, s: d.polygon([(x * s, y * s) for x, y in pts], fill=255))
    col = C.brass_surface(h, w, seed) * 1.08
    gy, gx = np.gradient(C.gblur(A, 1.2))
    g = np.sqrt(gx * gx + gy * gy) + 1e-6
    l = C.litf(-gx / g, -gy / g)
    edge = np.clip(g * 2.2, 0, 1)
    col = C.mixc(col, '#f6e3a8', edge * np.clip(l, 0, 1) * 0.75)
    col = C.mixc(col, '#3a2810', edge * np.clip(-l, 0, 1) * 0.85)
    ring = np.clip(A - C.erode(A, 3), 0, 1)
    col = C.mixc(col, '#24180a', ring * 0.55)
    img = np.dstack([np.clip(col / 255, 0, 1), A]).astype(np.float32)
    return C.contact(img, 1, 2, 2, 0.6)


def menu_hover(w=92, h=40):
    """Znacznik najechania: mosiezny grot z rombem przy napisie (46 x 20 j.; prawy znacznik to ten sam obrazek odbity w pedzlu gry)."""
    return brass_shape(w, h, [(2, 20), (48, 16.5), (62, 5), (88, 20), (62, 35), (48, 23.5)], 3)


def menu_rule(w=720, h=28):
    """Mosiezna kreska z rombem pod herbem gry (360 x 14 j.)."""
    return brass_shape(w, h, [(8, 14), (322, 11), (360, 1.5), (398, 11), (712, 14), (398, 17), (360, 26.5), (322, 17)], 5)


def card(state, w=400, h=1000, seed=21):
    """Karta startu kampanii BK (200 x 500 j., rysowana w calosci - rozmiar karty w oknie BK 196 x ~501 j.): gladka ciemna skora B, krawedz zelaza 1 j., mosiezna obwodka 1,5 j., rowek,
    cien wewnetrzny. hover - jasniejsza skora; selected - szersza jasna obwodka i poswiata #f0d78a (bez pomaranczu)."""
    base = {'normal': '#3a2418', 'hover': '#462c1d', 'selected': '#43291b'}[state]
    col = C.leather_flat(h, w, seed=seed, base=base, S=S)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy))
    lit = (np.minimum(xx, yy) <= np.minimum(w - 1 - xx, h - 1 - yy))
    ins = np.exp(-np.clip(d - 8, 0, None) / 12.0) * 0.45
    col = col * (1 - ins)[..., None]
    img = C.rgba(col)
    bs = C.brass_surface(h, w, seed + 3) / 255.0
    rim = 5 if state == 'selected' else 3
    if state == 'selected':
        bs = np.clip(bs * 1.12, 0, 1)
    band = (d >= 2) & (d < 2 + rim)
    shade = np.where(lit, 1.06, 0.80)[..., None]
    img[..., :3] = np.where(band[..., None], np.clip(bs * shade, 0, 1), img[..., :3])
    img[..., :3] = np.where((d < 2)[..., None], np.where(lit[..., None], C.hexc('#4a4e56') / 255, C.hexc('#0b0c0e') / 255), img[..., :3])
    groove = (d >= 2 + rim) & (d < 4 + rim)
    img[..., :3] = np.where(groove[..., None], img[..., :3] * 0.45, img[..., :3])
    if state == 'selected':
        img = C.inner_glow(img, d, 4 + rim, '#f0d78a', 0.28, 10.0)
    elif state == 'hover':
        img = C.inner_glow(img, d, 4 + rim, '#f0d78a', 0.12, 8.0)
    img[..., 3] = 1.0
    return img


def main():
    os.makedirs(OUT, exist_ok=True)
    items = {
        'menu_strip': (menu_strip(), None, 'lewy pas menu glownego ROT: pikowana skora B, szyna zelaza z mosiezna listwa i nitami'),
        'menu_shadow': (menu_shadow(), None, 'cien szyny pasa na scenie'),
        'menu_hover': (menu_hover(), None, 'znacznik najechania opcji menu: mosiezny grot z rombem'),
        'menu_rule': (menu_rule(), None, 'mosiezna kreska z rombem pod herbem gry'),
        'card_normal': (card('normal'), None, 'karta startu BK: skora w mosieznej obwodce'),
        'card_hover': (card('hover'), None, 'karta startu BK: najechana'),
        'card_selected': (card('selected'), None, 'karta startu BK: wybrana - szersza obwodka i poswiata mosiadzu'),
    }
    man = {'style': C.STYLE_DIR, 'scale_px_per_unit': S, 'images': {}}
    for name, (img, nine, desc) in items.items():
        h, w = img.shape[:2]
        if w % S or h % S:
            raise RuntimeError(name + ': rozmiar nie jest wielokrotnoscia skali')
        fn = name + '.png'
        C.save_png(img, os.path.join(OUT, fn))
        e = {'file': fn, 'w': w, 'h': h, 'game_w': w // S, 'game_h': h // S, 'desc': desc}
        if nine:
            e['nine'] = nine
        man['images'][name] = e
        print('%-14s %4dx%-4d px  (%d x %d j.)' % (name, w, h, w // S, h // S))
    with open(os.path.join(OUT, 'manifest.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(man, f, indent=1, ensure_ascii=True)
    # kontrola po zapisie (dysk C zeruje pliki)
    from PIL import Image
    for name, e in man['images'].items():
        p = os.path.join(OUT, e['file'])
        im = Image.open(p); im.load()
        a = np.asarray(im)
        if im.size != (e['w'], e['h']) or a.max() == 0:
            raise RuntimeError('zly plik po zapisie: ' + p)
    print('OK ->', OUT)


if __name__ == '__main__':
    main()
