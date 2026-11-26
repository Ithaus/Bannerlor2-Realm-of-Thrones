# -*- coding: utf-8 -*-
# 299r1-nowe: grafika NOWYCH skorek stylu B (Skin299New*.cs) - menu glowne ROT, karty startu kampanii BK.
# 299r2-nowe: naroza, separatory i rycina menu (N9), wiersze i pola herbow wojen fabularnych ROT (N3).
# Wynik: Armoury/Images/Nowe299/6_leather_iron/*.png + manifest.json ("images": file, game_w/game_h w jednostkach 1080p).
# BEZ 9-slice silnika (brzeg 9-slice silnik rysuje w px tekstury razy skala - przy teksturze 2x bylby 2x grubszy i rozmyty): kazdy obrazek
# ma rozmiar docelowy widzetu (karta BK 200 x 500 j. ~ 196 x 501 j. w oknie startu = ok. 1:1 w 4K).
# Wszystko rysowane W PELNEJ ROZDZIELCZOSCI 4K (2 px = 1 j. gry; gra 3840x2160 ze skala UI 2) - szum i ziarno liczone w docelowych pikselach,
# zadnego powiekszania. Materialy z stylB_core (zrodlo prawdy: makiety 298). Ziarna stale - ten sam wynik.
# Uruchomienie z korzenia repo: python -I tools/stylB/nowe/nowe.py
import os, sys, json, math
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import stylB_core as C  # noqa: E402
import ekrany as E  # noqa: E402  (przyciski i zakladki B - te same funkcje co wspolna grafika ekranow)

OUT = os.path.join(C.IMAGES, 'Nowe299', C.STYLE_DIR)
S = 2   # px na jednostke gry


def menu_strip(w=890, h=2160):
    """Lewy pas menu glownego (445 x 1080 j.): pikowana skora B (krata jak tlo ekranow, skala 4K) przyciemniona ku gorze i dolowi,
    po prawej szyna czarnego zelaza 14 j. z mosiezna listwa od strony skory i mosieznymi nitami co 120 j."""
    col = C.leather_quilt(w, h, seed=111, grid=(2 * (960.0 % 108.0), 80.0, 432.0, 288.0), k=2.0)
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32) / (h - 1)
    # recenzja 299r1: szwy pikowania za mocne (czarne linie pod napisami) - pikowanie zmiekczone (mieszanka z rozmyta wersja, kontrast szwu
    # kilka-kilkanascie poziomow wg projekt-291), pod lista opcji (0,22-0,78 wysokosci) gladszy i ciemniejszy pas
    soft = np.dstack([C.gblur(col[..., i], 7.0 * S) for i in range(3)])
    band = np.clip((yy - 0.20) / 0.06, 0, 1) * np.clip((0.80 - yy) / 0.06, 0, 1)
    wgt = (0.55 + 0.30 * band)[..., None]
    col = col * (1 - wgt) + soft * wgt
    shade = 0.80 - 0.10 * np.exp(-((yy - 0.0) / 0.22) ** 2) - 0.14 * np.clip((yy - 0.70) / 0.30, 0, 1) - 0.08 * band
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


def menu_cartouche(w=800, h=264):
    """Kartusz pod herbem gry w menu (400 x 132 j.; recenzja 299r1 / kryt-a1 N1): ciemna skora w mosieznej obwodce z faza i nitami,
    srodek przyciemniony (zloty herb ROT czytelny), cien kontaktowy."""
    p = E.leather_plate(w - 8, h - 10, 'normal', seed=131, shape='oct', rim=8, rivets=True, ns=48)
    yy, xx = np.mgrid[0:h - 10, 0:w - 8].astype(np.float32)
    cx, cy = (w - 8) / 2.0, (h - 10) / 2.0
    rr = np.sqrt(((xx - cx) / cx) ** 2 + ((yy - cy) / cy) ** 2)
    p[..., :3] *= (0.78 + 0.10 * np.clip(rr, 0, 1))[..., None]
    out = np.zeros((h, w, 4), np.float32)
    out = C.place(out, p, 4, 2)
    return C.contact(out, 2, 3, 3, 0.55)


# rozmiary przyciskow akcji z kopii Arm624Bk (SuggestedWidth x SuggestedHeight; StretchToParent x 40 -> 360 x 40) - Skin299New.Bk wybiera najblizszy
BK_BUTTONS = [(280, 48), (240, 48), (200, 48), (150, 60), (120, 40), (360, 40)]


def bk_button(w, h, state, seed=61):
    """Przycisk akcji okien BK w ROZMIARZE DOCELOWYM (w x h px = w/2 x h/2 j.) - skora w mosieznej obwodce jak btn_parch, bez rozciagania."""
    return E.button(w, h, 'leather', state, seed=seed, ns=min(40, int(h * 0.8)))


def bk_tab(state, w=320, h=120):
    """Zakladka okien BK (160 x 60 j. - rozmiar zakladek PopulationWindow) - ten sam ksztalt i stany co tab_* ekranow Clan i Kingdom."""
    return E.tab(w, h, state)


def bk_leather(w=2400, h=1400, seed=41):
    """Tlo oryginalnych okien BK (ReligionPopup 1045x700, VillageProjectWindow 1200x700): gladka ciemna skora B (jasny napis BK czytelny),
    plamy wyciszone, winieta brzegow; rame daje warstwa globalna (frame_9 -> zelazo B)."""
    col = C.leather_flat(h, w, seed=seed, base='#33201a', S=S, grad=False)
    lo = np.dstack([C.gblur(col[..., i], 40.0) for i in range(3)])
    mean = lo.reshape(-1, 3).mean(0)[None, None]
    col = (col - lo) + mean + (lo - mean) * 0.35
    col = col * (1 - C.vignette(w, h, 0.30))[..., None]
    img = C.rgba(col)
    img[..., 3] = 1.0
    return img


def bar_piece_set(name, img, l, r):
    """Trzy pliki (lewy koniec, srodek, prawy koniec) z jednego obrazka - Skin299New sklada je jak 3 wycinki (konce nierozciagane)."""
    return {name + '_l': img[:, :l].copy(), name + '_m': img[:, l:img.shape[1] - r].copy(), name + '_r': img[:, img.shape[1] - r:].copy()}


def log_head(w=800, h=60, seed=23):
    """Belka naglowka dziennika (30 j. wysokosci, srodek ok. 370 j. - tyle co panel): skora z mosiezna listwa u gory i u dolu,
    na koncach kute okucia czarnego zelaza z mosieznym nitem (16 j.)."""
    img = E.sort_bar(w, h, seed)
    img[..., 3] = 1.0
    for x0 in (0, w - 32):
        cap = C.iron_plate(32, h, 'rect', seed + 5, bw=3)
        img = C.place(img, cap, x0, 0)
        img = C.put_rivet(img, x0 + 16, h / 2.0, 12, 'brass')
    img[..., 3] = 1.0
    return img


def log_plaque(w=240, h=64, seed=27):
    """Plakietka zamknietego dziennika (32 j. wysokosci): skora w mosieznej obwodce (jak btn_parch), konce 20 j."""
    return E.button(w, h, 'leather', 'normal', seed=seed, ns=36)


def card(state, w=400, h=1000, seed=21):
    """Karta startu kampanii BK (200 x 500 j., rysowana w calosci - rozmiar karty w oknie BK 196 x ~501 j.): gladka ciemna skora B, krawedz zelaza 1 j., mosiezna obwodka 1,5 j., rowek,
    cien wewnetrzny. hover - jasniejsza skora; selected - szersza jasna obwodka i poswiata #f0d78a (bez pomaranczu)."""
    base = {'normal': '#3a2418', 'hover': '#462c1d', 'selected': '#553624'}[state]
    col = C.leather_flat(h, w, seed=seed, base=base, S=S)
    # recenzja 299r1: karta plamista - duze plamy wyciszone do 35% (zostaje drobne ziarno), skora wytloczona: faza wzdluz obwodki
    lo = np.dstack([C.gblur(col[..., i], 24.0) for i in range(3)])
    mean = lo.reshape(-1, 3).mean(0)[None, None]
    col = (col - lo) + mean + (lo - mean) * 0.35
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy))
    lit = (np.minimum(xx, yy) <= np.minimum(w - 1 - xx, h - 1 - yy))
    ins = np.exp(-np.clip(d - 8, 0, None) / 12.0) * 0.45
    col = col * (1 - ins)[..., None]
    rim0 = 6 if state == 'selected' else 3
    bev = np.clip((d - (4 + rim0)) / 4.0, 0, 1) * np.clip(((4 + rim0) + 14 - d) / 4.0, 0, 1)
    col = col * (1 + np.where(lit, 0.16, -0.20) * bev)[..., None]
    img = C.rgba(col)
    bs = C.brass_surface(h, w, seed + 3) / 255.0
    rim = rim0
    if state == 'selected':
        bs = np.clip(bs * 1.20, 0, 1)
    band = (d >= 2) & (d < 2 + rim)
    shade = np.where(lit, 1.06, 0.80)[..., None]
    img[..., :3] = np.where(band[..., None], np.clip(bs * shade, 0, 1), img[..., :3])
    img[..., :3] = np.where((d < 2)[..., None], np.where(lit[..., None], C.hexc('#4a4e56') / 255, C.hexc('#0b0c0e') / 255), img[..., :3])
    groove = (d >= 2 + rim) & (d < 4 + rim)
    img[..., :3] = np.where(groove[..., None], img[..., :3] * 0.45, img[..., :3])
    if state == 'selected':
        img = C.inner_glow(img, d, 4 + rim, '#f0d78a', 0.45, 16.0)
        # druga, wewnetrzna mosiezna kreska 1 j. - wybrana karta rozpoznawalna z daleka
        l2 = (d >= 4 + rim + 14) & (d < 4 + rim + 16)
        img[..., :3] = np.where(l2[..., None], np.clip(bs * 1.05, 0, 1), img[..., :3])
    elif state == 'hover':
        img = C.inner_glow(img, d, 4 + rim, '#f0d78a', 0.12, 8.0)
    img[..., 3] = 1.0
    return img


# ---------------------------------------------------------------- 299r2-nowe: menu (N9), wojny fabularne ROT (N3)

def menu_corner(which, D=96, seed=17):
    """Kute naroze pasa menu (48 x 48 j.; kryt-r1 N9: brak narozy) - plyta L czarnego zelaza z faza i mosieznymi nitami (corner_plate)."""
    return C.corner_plate(D, seed=seed, which=which, rivets=3)


def menu_sep(w=600, h=4):
    """Separator opcji menu (300 x 2 j.): mosiezna kreska 1 j. z ciemnym cieniem pod spodem, wygaszona ku koncom."""
    img = np.zeros((h, w, 4), np.float32)
    bs = C.brass_surface(h, w, 13) / 255.0
    img[:2, :, :3] = np.clip(bs[:2] * 0.95, 0, 1)
    img[2:, :, :3] = C.hexc('#120c06') / 255.0
    x = (np.arange(w, dtype=np.float32) - (w - 1) / 2.0) / (w / 2.0)
    fade = np.exp(-(x / 0.55) ** 4)
    img[:2, :, 3] = (0.70 * fade)[None, :]
    img[2:, :, 3] = (0.45 * fade)[None, :]
    return img


def _deboss(mask, depth=1.0, blur=2.0, lit_a=0.30, dark_a=0.55, floor_a=0.22):
    """Tloczenie w skorze jako nakladka RGBA (bez wlasnego tla - lezy na skorze): dno ciemniejsze, sciana od swiatla (lewa-gora)
    w cieniu, sciana od cienia jasna - sepia, bez mosiadzu."""
    A = np.clip(mask, 0, 1)
    b = C.gblur(A, blur)
    gy, gx = np.gradient(b)
    g = np.sqrt(gx * gx + gy * gy) + 1e-6
    l = C.litf(-gx / g, -gy / g)
    edge = np.clip(g * 3.0, 0, 1) * depth
    dark = np.clip(A * floor_a + edge * np.clip(l, 0, 1) * dark_a, 0, 1)
    light = np.clip(edge * np.clip(-l, 0, 1) * lit_a, 0, 1)
    out = C.rgba_col(C.hexc('#0e0805'), dark)
    out = C.over(out, C.rgba_col(C.hexc('#e8c890'), light))
    return out


def _ring(w, h, cx, cy, r0, r1):
    def fn(d, s):
        d.ellipse([(cx - r1) * s, (cy - r1) * s, (cx + r1) * s, (cy + r1) * s], fill=255)
        d.ellipse([(cx - r0) * s, (cy - r0) * s, (cx + r0) * s, (cy + r0) * s], fill=0)
    return C.mk(w, h, fn)


def _star(w, h, cx, cy, ro, ri, n=7):
    pts = []
    for i in range(2 * n):
        a = -math.pi / 2 + i * math.pi / n
        r = ro if i % 2 == 0 else ri
        pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return C.mk(w, h, lambda d, s: d.polygon([(x * s, y * s) for x, y in pts], fill=255))


def menu_emblem(w=480, h=480):
    """Rycina w dolnej pustce pasa menu (240 x 240 j.; kryt-r1 N9): medalion wytloczony w skorze (sepia) - podwojny pierscien, korona
    i siedmioramienna gwiazda pod nia; cienki mosiezny pierscien zewnetrzny (polowa krycia). Nakladka z alfa - skora pasa przeswituje."""
    cx, cy = w / 2.0, h / 2.0
    R = w * 0.46
    m = np.clip(_ring(w, h, cx, cy, R * 0.86, R * 0.90) + _ring(w, h, cx, cy, R * 0.74, R * 0.76), 0, 1)
    m = np.clip(m + C.crown_mask(w, h, cx, cy - R * 0.16, R * 0.86), 0, 1)
    m = np.clip(m + _star(w, h, cx, cy + R * 0.40, R * 0.17, R * 0.075), 0, 1)
    out = _deboss(m, 1.0, 2.2)
    br = _ring(w, h, cx, cy, R * 0.985, R)
    bs = C.brass_surface(h, w, 29) / 255.0
    out = C.over(out, np.dstack([np.clip(bs * 0.9, 0, 1), br * 0.55]).astype(np.float32))
    return out


def _edges(w, h):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy))
    lit = (np.minimum(xx, yy) <= np.minimum(w - 1 - xx, h - 1 - yy))
    return d, lit


def sw_row(state, w=1494, h=130, seed=71):
    """Wiersz listy wojen fabularnych ROT (747 x 65 j., Popup.SelectionElement.Tuple; kryt-r1 N3): ciemna skora B w cienkiej ramie
    zelaza z mosiezna listwa 1 j. Wybrany (wojna wlaczona) - waska emaliowana listwa wojny 6 j. z lewej i jasniejsza obwodka;
    hover - jasniejsza skora; zwykly (wojna wylaczona) - bez listwy, ciemniej."""
    base = {'normal': '#2c1c14', 'hover': '#3d271b', 'selected': '#38241a'}[state]
    col = C.leather_flat(h, w, seed=seed, base=base, S=S)
    lo = np.dstack([C.gblur(col[..., i], 20.0) for i in range(3)])
    mean = lo.reshape(-1, 3).mean(0)[None, None]
    col = (col - lo) + mean + (lo - mean) * 0.35
    d, lit = _edges(w, h)
    col = col * (1 - np.exp(-np.clip(d - 6, 0, None) / 10.0) * 0.40)[..., None]
    img = C.rgba(col)
    img[..., :3] = np.where((d < 2)[..., None], np.where(lit[..., None], C.hexc('#4a4e56') / 255, C.hexc('#0b0c0e') / 255), img[..., :3])
    bs = C.brass_surface(h, w, seed + 3) / 255.0 * (1.10 if state != 'normal' else 0.80)
    band = (d >= 2) & (d < 4)
    img[..., :3] = np.where(band[..., None], np.clip(bs * np.where(lit, 1.06, 0.78)[..., None], 0, 1), img[..., :3])
    img[..., :3] = np.where(((d >= 4) & (d < 5))[..., None], img[..., :3] * 0.45, img[..., :3])
    if state == 'selected':
        x0, x1 = 8, 20
        pw, ph = x1 - x0, h - 16
        pl = np.zeros((ph, pw, 4), np.float32)
        pl[..., 3] = 1.0
        sd = C.sdf_poly(pw, ph, C.plate_pts(pw, ph, 'rect'))
        en = C.enamel_fill(pl, sd, seed + 9, inset=1)
        img = C.place(img, en, x0, 8)
        img[8:h - 8, x1:x1 + 2, :3] *= 0.45
        img = C.inner_glow(img, d, 5, '#f0d78a', 0.14, 10.0)
    elif state == 'hover':
        img = C.inner_glow(img, d, 5, '#f0d78a', 0.20, 10.0)
    img[..., 3] = 1.0
    return img


def sw_slot(w=172, h=126, seed=73):
    """Pole herbu/portretu w wierszu wojen (86 x 63 j., tuple_portrait_slot gry; kryt-r1 N3: czarne puste kwadraty): wglebiona
    ciemna skora w mosieznej obwodce 1 j. z wytloczona pusta tarcza - portret/herb gry (gdy jest) rysuje sie na niej."""
    col = C.leather_flat(h, w, seed=seed, base='#24170f', S=S)
    d, lit = _edges(w, h)
    col = col * (1 - np.exp(-np.clip(d - 3, 0, None) / 8.0) * 0.55)[..., None]
    img = C.rgba(col)
    bs = C.brass_surface(h, w, seed + 1) / 255.0
    img[..., :3] = np.where((d < 2)[..., None], np.clip(bs * np.where(lit, 0.70, 1.05)[..., None], 0, 1), img[..., :3])
    cx, cy, sw_, sh_ = w / 2.0, h / 2.0, h * 0.50, h * 0.62
    pts = [(cx - sw_ / 2, cy - sh_ / 2), (cx + sw_ / 2, cy - sh_ / 2), (cx + sw_ / 2, cy + sh_ * 0.05),
           (cx, cy + sh_ / 2), (cx - sw_ / 2, cy + sh_ * 0.05)]
    A = C.mk(w, h, lambda dd, s: dd.polygon([(x * s, y * s) for x, y in pts], fill=255))
    img = C.over(img, _deboss(np.clip(A - C.erode(A, 5), 0, 1), 1.0, 1.2, 0.22, 0.50, 0.10))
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
        'card_selected': (card('selected'), None, 'karta startu BK: wybrana - szersza obwodka, jasniejsza skora, poswiata i druga kreska mosiadzu'),
        'menu_cartouche': (menu_cartouche(), None, 'kartusz pod herbem menu: ciemna skora w mosieznej obwodce z nitami'),
        'bk_leather': (bk_leather(), None, 'tlo oryginalnych okien BK (religia, projekty wsi): gladka ciemna skora B z winieta, 1200 x 700 j.'),
    }
    for st in ('normal', 'hover', 'selected'):
        items['bk_tab_' + st] = (bk_tab(st), None, 'zakladka okien BK 160x60 j.: ' + st)
    for (bw_, bh_) in BK_BUTTONS:
        for st in ('normal', 'hover', 'pressed'):
            items['bk_btn_%dx%d_%s' % (bw_, bh_, st)] = (bk_button(bw_ * S, bh_ * S, st), None, 'przycisk akcji BK %dx%d j.: %s' % (bw_, bh_, st))
    for k, v in bar_piece_set('log_head', log_head(), 32, 32).items():
        items[k] = (v, None, 'belka naglowka dziennika (3 czesci: konce 16 j., srodek rozciagany ok. 1:1)')
    for k, v in bar_piece_set('log_plaque', log_plaque(), 40, 40).items():
        items[k] = (v, None, 'plakietka zamknietego dziennika (3 czesci: konce 20 j.)')
    # 299r2-nowe: menu (N9) i wojny fabularne ROT (N3)
    for wc in ('tl', 'tr', 'bl', 'br'):
        items['menu_corner_' + wc] = (menu_corner(wc), None, 'kute naroze pasa menu 48x48 j.: ' + wc)
    items['menu_sep'] = (menu_sep(), None, 'separator opcji menu: mosiezna kreska 1 j. wygaszona ku koncom, 300x2 j.')
    items['menu_emblem'] = (menu_emblem(), None, 'rycina w dolnej pustce pasa menu: medalion tloczony w skorze (sepia), korona i gwiazda, 240x240 j.')
    for st in ('normal', 'hover', 'selected'):
        items['sw_row_' + st] = (sw_row(st), None, 'wiersz wojen fabularnych ROT 747x65 j.: ' + st)
    items['sw_slot'] = (sw_slot(), None, 'pole herbu w wierszu wojen fabularnych 86x63 j.: wglebiona skora, mosiezna obwodka, tloczona tarcza')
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
