# -*- coding: utf-8 -*-
# 299r1-nowe: grafika NOWYCH skorek stylu B (Skin299New*.cs) - menu glowne ROT, karty startu kampanii BK.
# 299r2-nowe: naroza, separatory i rycina menu (N9), wiersze i pola herbow wojen fabularnych ROT (N3); po recenzji: medalion w reliefie
# (Zelazny Tron), symetryczna tarcza pola herbu, wyrazny wiersz wybranej wojny, zakladki i Close ksiegi Living Economy w rozmiarze docelowym.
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
sys.path.insert(0, HERE)   # 299r3: nowe_r3.py obok
import stylB_core as C  # noqa: E402
import ekrany as E  # noqa: E402  (przyciski i zakladki B - te same funkcje co wspolna grafika ekranow)

OUT = os.path.join(C.IMAGES, 'Nowe299', C.STYLE_DIR)
S = 2   # px na jednostke gry


def menu_strip(w=890, h=2160, smooth=False):
    """Lewy pas menu glownego (445 x 1080 j.): pikowana skora B (krata jak tlo ekranow, skala 4K) przyciemniona ku gorze i dolowi,
    po prawej szyna czarnego zelaza 14 j. z mosiezna listwa od strony skory i mosieznymi nitami co 120 j.
    299r5 (kryt-r4 R4-21: krata w panelu): smooth=True - GLADKA ciemna skora B (leather_flat, plamy wyciszone jak conv_panel), bez pikowania."""
    if smooth:
        col = C.leather_flat(h, w, seed=111, base='#2e1c13', S=S, grad=False)
        lo = np.dstack([C.gblur(col[..., i], 40.0) for i in range(3)])
        mean = lo.reshape(-1, 3).mean(0)[None, None]
        col = (col - lo) + mean + (lo - mean) * 0.35
    else:
        col = C.leather_quilt(w, h, seed=111, grid=(2 * (960.0 % 108.0), 80.0, 432.0, 288.0), k=2.0)
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32) / (h - 1)
    # recenzja 299r1: szwy pikowania za mocne (czarne linie pod napisami) - pikowanie zmiekczone (mieszanka z rozmyta wersja, kontrast szwu
    # kilka-kilkanascie poziomow wg projekt-291), pod lista opcji (0,22-0,78 wysokosci) gladszy i ciemniejszy pas
    soft = np.dstack([C.gblur(col[..., i], 7.0 * S) for i in range(3)])
    band = np.clip((yy - 0.20) / 0.06, 0, 1) * np.clip((0.80 - yy) / 0.06, 0, 1)
    # 299r5 (recenzja: pas gladki prawie czarny, faktury nie widac): gladka skora bez rozmycia ziarna, srodek pasa do ok. #2A1D14 + ziarno
    wgt = (0.55 + 0.30 * band)[..., None] if not smooth else (0.10 + 0.10 * band)[..., None]
    col = col * (1 - wgt) + soft * wgt
    shade = 0.80 - 0.10 * np.exp(-((yy - 0.0) / 0.22) ** 2) - 0.14 * np.clip((yy - 0.70) / 0.30, 0, 1) - 0.08 * band
    col = col * shade[..., None]
    if smooth:
        grain = 0.06 * C.fnoise(h, w, 3.0 * S, 117) + 0.035 * C.fnoise(h, w, 1.0, 118) + 0.04 * C.fnoise(h, w, 24.0 * S, 119)
        col = col * (1 + grain)[..., None]
        mid = col[int(h * 0.2):int(h * 0.8), w // 8:w - w // 8].reshape(-1, 3).mean(0)
        col = col * (C.hexc('#2a1d14') / np.maximum(mid, 1e-3))[None, None]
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
    # 299r3 (kryt-r2 R2-26: nity tylko z prawej): lustrzana szyna zelaza z mosiezna listwa i nitami po LEWEJ - pas ma w grze MarginLeft -10 j.,
    # wiec szyna od 10 j. (20 px) od lewej krawedzi obrazka; cien szyny na skorze w prawo
    lx0 = 10 * S
    dist = np.clip(xx - (lx0 + rail + 6), 0, None)
    shl = 0.50 * np.exp(-dist / (12.0 * S)) * (xx >= lx0 + rail)
    img[..., :3] *= (1 - shl)[..., None]
    barl = C.iron_plate(rail, h, 'rect', 8, bw=4, vertical=True)
    img = C.place(img, barl, lx0, 0)
    img[:, :lx0, :3] = img[:, :lx0, :3] * 0.6
    img[:, lx0 + rail:lx0 + rail + bw, :3] = np.clip(bs * lit[:, ::-1], 0, 1)
    img[:, lx0 + rail + bw, :3] *= 0.35
    for y in range(120 * S, h - 60 * S, 120 * S):
        img = C.put_rivet(img, lx0 + rail / 2.0, y, 14, 'brass')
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

def menu_corner(which, D=128, seed=17):
    """Kute naroze pasa menu (299r3: 64 x 64 j., bylo 48; kryt-r1 N9: brak narozy) - plyta L czarnego zelaza z faza i mosieznymi nitami (corner_plate)."""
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


def _edges(w, h):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy))
    lit = (np.minimum(xx, yy) <= np.minimum(w - 1 - xx, h - 1 - yy))
    return d, lit


# ---------------------------------------------------------------- 299r2-nowe (recenzja): medalion menu w reliefie, tarcza pola herbu, wiersze wojen

def _relief_overlay(Hm, inside, k=7.0, dark_k=2.4, lit_k=2.0, seed=0, gilt=0.0):
    """Relief z mapy wysokosci jako NAKLADKA na skore (bez wlasnego tla): normalne z gradientu, swiatlo z lewej-gory (LIGHT), cien
    i swiatlo wzgledem plaskiej skory; polysk na wypuklosciach, przetarte zloto (gilt) na najwyzszych miejscach, cien w zaglebieniach."""
    gy, gx = np.gradient(Hm)
    nx, ny, nz = -gx * k, -gy * k, np.ones_like(Hm)
    nn = np.sqrt(nx * nx + ny * ny + nz * nz)
    L = C.LIGHT
    d = (nx * L[0] + ny * L[1] + nz * L[2]) / nn - L[2]
    hh, ww = Hm.shape
    d = d + C.fnoise(hh, ww, 1.4, seed) * 0.012
    dark = np.clip(-d * dark_k, 0, 0.88)
    lit = np.clip(d * lit_k, 0, 0.62)
    cav = np.clip(C.gblur(Hm, 7.0) - Hm, 0, None)
    dark = np.clip(dark + np.clip(cav * 2.2, 0, 0.45), 0, 0.92)
    Hs = C.HALF
    sp = np.clip((nx * Hs[0] + ny * Hs[1] + nz * Hs[2]) / nn, 0, 1) ** 30 * np.clip(Hm * 1.6, 0, 1) * 0.55
    out = C.rgba_col(C.hexc('#080503'), dark * inside)
    if gilt:
        worn = np.clip(0.55 + C.fnoise(hh, ww, 3.0, seed + 5) * 0.35, 0, 1)
        g = np.clip((Hm - 0.35) / 0.45, 0, 1) * worn * gilt
        bs = C.brass_surface(hh, ww, seed + 7) / 255.0
        out = C.over(out, np.dstack([np.clip(bs * 0.95, 0, 1), g * inside]).astype(np.float32))
    out = C.over(out, C.rgba_col(C.hexc('#e6c48a'), lit * inside))
    out = C.over(out, C.rgba_col(C.hexc('#fff0c8'), np.clip(sp, 0, 0.6) * inside))
    return out


def _poly(w, h, pts):
    return C.mk(w, h, lambda dd, s: dd.polygon([(x * s, y * s) for x, y in pts], fill=255))


def menu_emblem(w=480, h=480, ret_h=False):
    """Rycina w dolnej pustce pasa menu (do 240 x 240 j.; recenzja 299r2: korona z clipartu = zaslepka): medalion w PRAWDZIWYM reliefie -
    Zelazny Tron (siedzisko ze schodami i oparciem) na wachlarzu 13 mieczy (klingi z grzbietem, jelce), w zaglebionym polu, w toczonym
    pierscieniu z 24 nitami. Mapa wysokosci -> normalne -> swiatlo z lewej-gory, cien w zaglebieniach, przetarte zloto na wypuklosciach.
    Nakladka z alfa - skora pasa przeswituje (bez wlasnego tla)."""
    cx, cy = w / 2.0, h / 2.0
    R = w * 0.47
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32) + 0.5
    r = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
    Hm = np.zeros((h, w), np.float32)
    # pierscien toczony (0,88..1,0 R) i cienka perelka wewnetrzna (0,84 R)
    rim = np.clip(1 - ((r - 0.94 * R) / (0.06 * R)) ** 2, 0, 1)
    Hm += np.sqrt(rim) * 0.75
    bead = np.clip(1 - ((r - 0.845 * R) / (0.012 * R)) ** 2, 0, 1)
    Hm += np.sqrt(bead) * 0.35
    for i in range(24):
        a = i * 2 * math.pi / 24 + math.pi / 24
        sx, sy = cx + 0.94 * R * math.cos(a), cy + 0.94 * R * math.sin(a)
        dd = np.sqrt((xx - sx) ** 2 + (yy - sy) ** 2) / (0.032 * R)
        Hm = np.maximum(Hm, np.sqrt(np.clip(1 - dd * dd, 0, 1)) * 1.0 + 0.0)
    field = np.clip((0.83 * R - r) / 1.5, 0, 1)
    Hm -= field * 0.18                       # pole zaglebione w skore
    # wachlarz mieczy (os w dole tronu)
    px, py = cx, cy + 0.36 * R
    sw = np.zeros((h, w), np.float32)
    ridge = np.zeros((h, w), np.float32)
    n = 13
    for i in range(n):
        ang = math.radians(-78 + 156 * i / (n - 1))
        ux, uy = math.sin(ang), -math.cos(ang)
        vx, vy = -uy, ux
        L0, L1 = 0.30 * R, (0.80 if i % 2 == 0 else 0.70) * R
        bw = 0.040 * R
        tip = (px + ux * L1, py + uy * L1)
        base1 = (px + ux * L0 + vx * bw, py + uy * L0 + vy * bw)
        base2 = (px + ux * L0 - vx * bw, py + uy * L0 - vy * bw)
        sh1 = (px + ux * (L1 - 0.10 * R) + vx * bw * 0.85, py + uy * (L1 - 0.10 * R) + vy * bw * 0.85)
        sh2 = (px + ux * (L1 - 0.10 * R) - vx * bw * 0.85, py + uy * (L1 - 0.10 * R) - vy * bw * 0.85)
        sw = np.maximum(sw, _poly(w, h, [base1, sh1, tip, sh2, base2]))
        gl, gw = L0 - 0.01 * R, 0.10 * R
        gt = 0.018 * R
        g = [(px + ux * (gl - gt) + vx * gw, py + uy * (gl - gt) + vy * gw), (px + ux * (gl + gt) + vx * gw, py + uy * (gl + gt) + vy * gw),
             (px + ux * (gl + gt) - vx * gw, py + uy * (gl + gt) - vy * gw), (px + ux * (gl - gt) - vx * gw, py + uy * (gl - gt) - vy * gw)]
        sw = np.maximum(sw, _poly(w, h, g))
        ridge = np.maximum(ridge, C.mk(w, h, lambda dd, s, a=(px + ux * L0, py + uy * L0), b=tip:
                                       dd.line([(a[0] * s, a[1] * s), (b[0] * s, b[1] * s)], fill=255, width=max(1, int(1.6 * s)))))
    sw = sw * field
    Hsw = C.gblur(sw, 2.2) * 0.55 + C.gblur(ridge * sw, 1.0) * 0.30
    # tron: oparcie z zebami u gory, siedzisko, schody
    t = np.zeros((h, w), np.float32)
    bx0, bx1 = cx - 0.20 * R, cx + 0.20 * R
    top = cy - 0.20 * R
    back = [(bx0, cy + 0.26 * R), (bx0, top + 0.06 * R)]
    m = 5
    for i in range(m):
        x0 = bx0 + (bx1 - bx0) * i / m
        x1 = bx0 + (bx1 - bx0) * (i + 1) / m
        hi = top - (0.10 * R if i == m // 2 else 0.05 * R)
        back += [(x0 + (x1 - x0) * 0.2, top + 0.02 * R), ((x0 + x1) / 2, hi), (x1 - (x1 - x0) * 0.2, top + 0.02 * R)]
    back += [(bx1, top + 0.06 * R), (bx1, cy + 0.26 * R)]
    t = np.maximum(t, _poly(w, h, back))
    seat = [(cx - 0.29 * R, cy + 0.24 * R), (cx + 0.29 * R, cy + 0.24 * R), (cx + 0.27 * R, cy + 0.34 * R), (cx - 0.27 * R, cy + 0.34 * R)]
    t = np.maximum(t, _poly(w, h, seat))
    arms = [[(cx - 0.29 * R, cy + 0.06 * R), (cx - 0.22 * R, cy + 0.06 * R), (cx - 0.22 * R, cy + 0.24 * R), (cx - 0.29 * R, cy + 0.24 * R)],
            [(cx + 0.22 * R, cy + 0.06 * R), (cx + 0.29 * R, cy + 0.06 * R), (cx + 0.29 * R, cy + 0.24 * R), (cx + 0.22 * R, cy + 0.24 * R)]]
    for a_ in arms:
        t = np.maximum(t, _poly(w, h, a_))
    steps = []
    for j, (hw_, y0, y1) in enumerate(((0.24, 0.34, 0.42), (0.33, 0.42, 0.50), (0.42, 0.50, 0.58))):
        steps.append(_poly(w, h, [(cx - hw_ * R, cy + y0 * R), (cx + hw_ * R, cy + y0 * R), (cx + hw_ * R, cy + y1 * R), (cx - hw_ * R, cy + y1 * R)]))
    st_h = np.zeros((h, w), np.float32)
    for j, sm in enumerate(steps):
        st_h = np.maximum(st_h, C.gblur(sm, 1.6) * (0.55 - 0.10 * j))
    t = t * field
    # rzezba oparcia: wglebiona plyta i pionowe zlobienia
    panel = _poly(w, h, [(cx - 0.13 * R, cy - 0.08 * R), (cx + 0.13 * R, cy - 0.08 * R), (cx + 0.13 * R, cy + 0.20 * R), (cx - 0.13 * R, cy + 0.20 * R)])
    flutes = np.zeros((h, w), np.float32)
    for i in range(-2, 3):
        x = cx + i * 0.05 * R
        flutes = np.maximum(flutes, C.mk(w, h, lambda dd, s, x=x: dd.line([(x * s, (cy - 0.05 * R) * s), (x * s, (cy + 0.17 * R) * s)], fill=255, width=max(1, int(2 * s)))))
    Ht = C.gblur(t, 2.6) * 0.95 - C.gblur(panel, 1.6) * 0.18 - C.gblur(flutes * panel, 0.8) * 0.12
    throne = np.clip(C.gblur(t, 1.0) * 1.2, 0, 1)
    rel = np.maximum(Hsw * (1 - throne), Ht * throne)
    rel = np.maximum(rel, st_h * field)
    Hm = Hm + rel
    # cien rzucany przez relief na dno pola (w prawo-dol)
    occ = np.clip(np.maximum(np.maximum(sw, t), np.maximum.reduce(steps)) * field, 0, 1)
    cast = np.clip(C.gblur(C.shift(occ, 5, 6), 3.0) - occ, 0, 1) * field
    inside = np.clip((1.0 * R + 2 - r) / 2.0, 0, 1)
    out = _relief_overlay(Hm, inside, seed=31, gilt=0.30)
    shadow = C.rgba_col(C.hexc('#050302'), cast * 0.45)
    out = C.over(shadow, out)
    # dno pola ciemniejsze (tloczenie w skorze) i lekka poswiata pierscienia na skorze wokol (cien zewnetrzny w prawo-dol)
    floor = C.rgba_col(C.hexc('#0a0604'), field * 0.20 * (1 - np.clip(rel * 3, 0, 1)))
    out = C.over(floor, out)
    ring_m = np.clip((1.0 * R - r) / 1.5, 0, 1)
    oshadow = np.clip(C.gblur(C.shift(ring_m, 4, 5), 4.0) - ring_m, 0, 1) * 0.55
    out = C.over(C.rgba_col(C.hexc('#050302'), oshadow), out)
    if ret_h:
        return out.astype(np.float32), Hm   # 299r3: mapa wysokosci dla ryciny sepia okna wydarzenia
    return out.astype(np.float32)


def sw_slot(w=172, h=126, seed=73):
    """Pole herbu/portretu w wierszu wojen (86 x 63 j., tuple_portrait_slot gry): wglebiona ciemna skora w mosieznej obwodce 1 j.
    z SYMETRYCZNA tarcza (recenzja 299r2: szpic w prawo i tarcza ledwo widoczna) - plaskorzezba z mapy wysokosci (fazowany brzeg, swiatlo
    z lewej-gory po obu stronach jednakowe), kontrast ok. +20% (ciemne dno, jasna warga); portret/herb gry rysuje sie na niej."""
    col = C.leather_flat(h, w, seed=seed, base='#2a1a11', S=S)
    d, lit = _edges(w, h)
    col = col * (1 - np.exp(-np.clip(d - 3, 0, None) / 8.0) * 0.55)[..., None]
    img = C.rgba(col)
    bs = C.brass_surface(h, w, seed + 1) / 255.0
    img[..., :3] = np.where((d < 2)[..., None], np.clip(bs * np.where(lit, 0.75, 1.05)[..., None], 0, 1), img[..., :3])
    cx, cy = w / 2.0, h / 2.0
    sw_, sh_ = 56.0, 78.0
    x0, x1, y0 = cx - sw_ / 2, cx + sw_ / 2, cy - sh_ / 2
    pts = [(x0, y0), (x1, y0), (x1, y0 + sh_ * 0.48)]
    for i in range(1, 12):
        t = i / 12.0
        a = t * math.pi / 2
        pts.append((x1 - (sw_ / 2) * (1 - math.cos(a)) * 1.0, y0 + sh_ * 0.48 + sh_ * 0.52 * math.sin(a)))
    pts.append((cx, y0 + sh_))
    left = [(2 * cx - x, y) for (x, y) in reversed(pts[2:-1])]
    pts = pts + left + [(x0, y0 + sh_ * 0.48)]
    A = _poly(w, h, pts)
    inner = C.erode(A, 7)
    Hm = C.gblur(A, 1.4) * 0.55 - C.gblur(inner, 1.6) * 0.30
    ov = _relief_overlay(Hm, np.ones_like(Hm), k=9.0, dark_k=2.6, lit_k=2.4, seed=seed + 4, gilt=0.0)
    img = C.over(img, ov)
    img = C.over(img, C.rgba_col(C.hexc('#0c0704'), np.clip(inner - C.erode(inner, 3), 0, 1) * 0.25 + inner * 0.18))
    img[..., 3] = 1.0
    return img


def sw_row(state, w=1494, h=130, seed=71, bar=True):
    """Wiersz listy wojen fabularnych ROT (747 x 65 j.): ciemna skora B w ramie zelaza z mosiezna listwa 1 j.
    Recenzja 299r2: wybrany (wojna wlaczona) - listwa wojny 7 j. z nasyconego szkarlatu w mosieznej krawedzi, skora o ok. 10% jasniejsza niz
    najechany, mosiezna obwodka 2 j. i poswiata mosiadzu; najechany - jasniejsza skora, obwodka 1 j.; zwykly (wylaczona) - ciemny, bez listwy."""
    base = {'normal': '#2a1b13', 'hover': '#3b261a', 'selected': '#45301f'}[state]
    col = C.leather_flat(h, w, seed=seed, base=base, S=S)
    lo = np.dstack([C.gblur(col[..., i], 20.0) for i in range(3)])
    mean = lo.reshape(-1, 3).mean(0)[None, None]
    col = (col - lo) + mean + (lo - mean) * 0.35
    d, lit = _edges(w, h)
    col = col * (1 - np.exp(-np.clip(d - 6, 0, None) / 10.0) * 0.40)[..., None]
    img = C.rgba(col)
    img[..., :3] = np.where((d < 2)[..., None], np.where(lit[..., None], C.hexc('#4a4e56') / 255, C.hexc('#0b0c0e') / 255), img[..., :3])
    bw_ = 4 if state == 'selected' else 2
    bs = C.brass_surface(h, w, seed + 3) / 255.0 * {'normal': 0.72, 'hover': 1.02, 'selected': 1.22}[state]
    band = (d >= 2) & (d < 2 + bw_)
    img[..., :3] = np.where(band[..., None], np.clip(bs * np.where(lit, 1.08, 0.80)[..., None], 0, 1), img[..., :3])
    e = 2 + bw_
    img[..., :3] = np.where(((d >= e) & (d < e + 1))[..., None], img[..., :3] * 0.45, img[..., :3])
    if state == 'selected' and not bar:
        # 299r4 (kryt-r3 R3-32): wybrany bez szkarlatnej listwy - mosiezna obwodka 2 j. i poswiata mosiadzu
        img = C.inner_glow(img, d, e, '#f0d78a', 0.26, 14.0)
    elif state == 'selected':
        x0, x1 = 10, 24                       # listwa 7 j.
        pw, ph = x1 - x0, h - 2 * 10
        # mosiezna krawedz 1 j. wokol listwy
        fr = np.zeros((ph + 4, pw + 4, 4), np.float32)
        fr[..., :3] = np.clip(C.brass_surface(ph + 4, pw + 4, seed + 11) / 255.0 * 1.1, 0, 1)
        fr[..., 3] = 1.0
        img = C.place(img, fr, x0 - 2, 8)
        pl = np.zeros((ph, pw, 4), np.float32)
        pl[..., 3] = 1.0
        sd = C.sdf_poly(pw, ph, C.plate_pts(pw, ph, 'rect'))
        en = C.enamel_fill(pl, sd, seed + 9, top='#c0271b', bot='#7a120c', inset=1)
        img = C.place(img, en, x0, 10)
        img[10:h - 10, x1 + 2:x1 + 5, :3] *= 0.45
        img = C.inner_glow(img, d, e, '#f0d78a', 0.22, 12.0)
    elif state == 'hover':
        img = C.inner_glow(img, d, e, '#f0d78a', 0.16, 10.0)
    img[..., 3] = 1.0
    return img


def bee_tab(state, w=290, h=80):
    """Zakladka ksiegi Living Economy 145 x 40 j. (recenzja 299r2: obrazek 120 j. rozciagany do 145 j. - zdeformowana obwodka) - ten sam
    ksztalt i stany co zakladki B ekranow (aktywna: pergamin w mosieznej obwodce)."""
    return E.tab(w, h, state)


def main_r3(modname='nowe_r3'):
    """299r3 (recenzja: nowe.py przegenerowywal zatwierdzone obrazki): tylko obrazki nowe_r3 - zapis ich PNG i ich wpisow w manifescie,
    reszta katalogu bez zmian. 299r4: modname='nowe_r4' (--r4) - tak samo dla obrazkow rundy 4."""
    import importlib
    items = importlib.import_module(modname).build(sys.modules[__name__])
    mp = os.path.join(OUT, 'manifest.json')
    with open(mp, encoding='utf-8') as f:
        man = json.load(f)
    from PIL import Image
    for name, (img, nine, desc) in items.items():
        h, w = img.shape[:2]
        if w % S or h % S:
            raise RuntimeError(name + ': rozmiar nie jest wielokrotnoscia skali')
        fn = name + '.png'
        C.save_png(img, os.path.join(OUT, fn))
        man['images'][name] = {'file': fn, 'w': w, 'h': h, 'game_w': w // S, 'game_h': h // S, 'desc': desc}
        im = Image.open(os.path.join(OUT, fn)); im.load()
        if im.size != (w, h) or np.asarray(im).max() == 0:
            raise RuntimeError('zly plik po zapisie: ' + fn)
        print('%-16s %4dx%-4d px  (%d x %d j.)' % (name, w, h, w // S, h // S))
    with open(mp, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(man, f, indent=1, ensure_ascii=True)
    print('OK', modname, '->', OUT)


def main():
    if '--r3' in sys.argv:
        main_r3()
        return
    if '--r4' in sys.argv:
        main_r3('nowe_r4')
        return
    if '--r5' in sys.argv:
        main_r3('nowe_r5')
        return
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
        items['menu_corner_' + wc] = (menu_corner(wc), None, 'kute naroze pasa menu 64x64 j.: ' + wc)
    items['menu_sep'] = (menu_sep(), None, 'separator opcji menu: mosiezna kreska 1 j. wygaszona ku koncom, 300x2 j.')
    items['menu_emblem'] = (menu_emblem(), None, 'rycina w dolnej pustce pasa menu: medalion w reliefie - Zelazny Tron na wachlarzu mieczy, pierscien z nitami, do 240x240 j.')
    for st in ('normal', 'hover', 'selected'):
        items['sw_row_' + st] = (sw_row(st), None, 'wiersz wojen fabularnych ROT 747x65 j.: ' + st)
    items['sw_slot'] = (sw_slot(), None, 'pole herbu w wierszu wojen fabularnych 86x63 j.: wglebiona skora, mosiezna obwodka, tloczona tarcza')
    # 299r2-nowe (recenzja): ksiega Living Economy - zakladki 145x40 j. i Close 140x40 j. w rozmiarze docelowym
    for st in ('normal', 'hover', 'selected'):
        items['bee_tab_145x40_' + st] = (bee_tab(st), None, 'zakladka ksiegi Living Economy 145x40 j.: ' + st)
    for st in ('normal', 'hover', 'pressed'):
        items['bk_btn_140x40_' + st] = (bk_button(280, 80, st), None, 'przycisk 140x40 j. (Close ksiegi Living Economy): ' + st)
    # 299r3-nowe-skorki (kryt-r2 R2-21..R2-26): rozmowa, barter, okno wydarzenia, wojny fabularne, menu
    import nowe_r3
    items.update(nowe_r3.build(sys.modules[__name__]))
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
