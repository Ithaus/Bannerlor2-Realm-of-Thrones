# -*- coding: utf-8 -*-
# 299: Ekrany624/6_leather_iron (+ postac/, port/) - te same nazwy, wymiary, polozenia w atlasie i klucze manifestu co 1_parchment.
# Zasada wyboru materialu (projekt-291 pkt 8-9, recenzja 299): klikalne (przyciski zwykle, zakladki nieaktywne, naglowki kolumn, przycisk imienia
# postaci, port/btn_side) = ciemna skora w mosieznej obwodce z JASNYM napisem (kod: Scr624Ctx.PlatePass przy stylu 6, kolory "plate*" manifestu);
# tabliczki tytulu (band_title, cartouche, roster) = mosiadz sredni z grawerowanym ciemnym napisem; tresc na pergaminie p02; Done = czarne zelazo.
# Uruchom z korzenia repo: python -I tools/stylB/ekrany.py
import os, sys, math
import numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import stylB_core as C

SRC = os.path.join(C.IMAGES, 'Ekrany624', '1_parchment')
OUT = os.path.join(C.IMAGES, 'Ekrany624', C.STYLE_DIR)

# kolory tekstu ekranow B (manifest "colours"; Ink624 czyta je przy stylu 6) - kontrast >= 4,5:1 na pergaminie #c9aa74 liczy sprawdz.py
COLOURS = {
    'ink': '#24180c',
    'ink_desc': '#3a2a16',
    'faded': '#4a3823',
    'rubric': '#5e160e',
    'green': '#1f3a17',
    'ochre': '#c9a04e',      # akcent (wypelnienie paska XP/konformizmu), nie tekst
    'gold': '#d0a850',       # akcent: suwak slotow portu na ciemnym torze (PortTrack), nie tekst
    'light': '#ead6a2',
    # kolory ekranow (Ink624.Pal) - klucze jak w 1_parchment
    'enc_faded': '#4a3823',
    'quest_old': '#4a3823',
    'link_hover': '#5e160e',
    'inv_gold_dark': '#4f3a12',
    'inv_worn': '#4a2e22',
    'inv_bad': '#5e2a0c',
    'inv_very_good': '#1f3a17',
    'port_brass': '#7e5e24',  # akcent na pergaminie: ramki slotow statku, podkreslenie nazwy statku
    # napisy na klikalnych tabliczkach skory (PlatePass, tylko styl 6) - kontrast >= 4,5:1 na skorze liczy sprawdz.py
    'plate': '#ead6a2',
    'plate_hover': '#fff0c8',
    'plate_faded': '#a8987a',
    'plate_rubric': '#f0a088',
    'plate_green': '#b4d89a',
    'port_ochre': '#8a6a2ecc',
}


def solid(w, h, col, a=1.0):
    return C.rgba_col(C.hexc(col), np.full((h, w), a, np.float32))


SHEET_FW = C.RAMA_FW    # 299r3 (R2-60): wspolna rama B 12 j. = zelazo 9 j. z faza + mosiezna listwa 3 j. (299r2: 28 px)
# 299r5 (R4-51: pergamin ekranow 624 w grze oliwkowo-ciemny wzgledem makiet - pomiar: arkusz #c2a470 przy makiecie #c7a873, w grze
# gra/ReShade przyciemnia ok. 3-4%): srodek pergaminu arkuszy 624 o 4% jasniejszy niz wspolny C.PARCH (#c8a86f)
PARCH_B = '#dac18b'   # 299r5b (recenzja: #d0b074 dalej ponizej celu #d9c08a-#e3cd9a)
FILL4K = (3840, 2160)   # 299r1: pergamin pod arkuszami: pelny ekran 4K (1920 x 1080 j. przy 2 px/j.), kod przycina go 1:1 do rozmiaru arkusza


def sheet(w=272, h=272, fw=SHEET_FW, border=104, corners=True, seed=3, fill_seed=3, fade=None):
    """299r1: arkusz B jako 9 wycinkow BEZ pergaminu w bokach: boki i rogi = rama (czarne zelazo + mosiezna listwa) i przezroczysta winieta
    z cieniem ramy (zalezy tylko od odleglosci od boku - rozciagniety bok nie robi smug). Pergamin daje kod spod ramy (sheet_fill4k,
    fill_inset = fw); srodek wycinka C zostaje pergaminem tylko na wypadek braku pliku 4K."""
    par = C.parchment(w, h, fill_seed, wrap=True)
    A = np.zeros((h, w), np.float32)
    A[border:h - border, border:w - border] = 1
    ov = C.sheet_overlay(w, h, fw, fade or (border - fw), shadow_w=12 if fw >= 20 else 6)
    img = ov.copy()   # boki: sama winieta (kolor ciemny, alfa) - C.over na przezroczystym tle mieszalby kolor z pustym pergaminem
    inner = C.over(C.rgba(par), ov)
    img[A > 0] = inner[A > 0]
    # 299r3 (R2-60): wspolna rama B (stylB_core.rama_b) - ta sama dla arkuszy 624, kart, menu i gornej nakladki
    img = C.over(img, C.rama_b(w, h, fw=fw, brass_w=max(4, int(round(fw * 0.25))), corner=104, corners=corners, seed=seed,
                               inner_shadow=12 if fw >= 20 else 4))
    return img


def band_plate(w, h, seed, shape='hex', end_boss=False):
    """Tabliczka tytulu: mosiadz sredni z grawerowanym napisem (ciemnym); end_boss - na koncach pieczecie z czerwonego wosku z korona
    (recenzja 299: zelazne krazki z nitem wygladaly jak oczy/przyciski)."""
    pl = C.brass(w, h, shape, seed, level='plate', line=True)
    if end_boss:
        D = int(h * 0.80)
        for cx in (D // 2 + 6, w - D // 2 - 6):
            pl = C.place(pl, C.wax_seal(D, seed + cx, blank=False), int(cx - D / 2), int((h - D) / 2))
    return pl


def boss(D, seed=5, field='iron'):
    """Medalion konca tabliczki: mosiezny pierscien z faza, pole czarnego zelaza (albo emalii), nit w srodku."""
    sdf = C.sdf_circle(D, D, D / 2, D / 2, D / 2 - 2)
    ring = C.brass(D, D, 'rect', seed, line=False, sdf=sdf)
    r2 = D / 2 - 2 - max(4, D * 0.14)
    sdf2 = C.sdf_circle(D, D, D / 2, D / 2, r2)
    if field == 'iron':
        f = C.iron_plate(D, D, 'rect', seed + 1, bw=3, sdf=sdf2)
    else:
        f = C.enamel_fill(np.zeros((D, D, 4), np.float32), sdf2, seed, inset=0)
        f[..., 3] = np.clip(sdf2[0] + 0.5, 0, 1)
    out = C.over(ring, f)
    out = C.put_rivet(out, D / 2, D / 2, max(8, int(D * 0.22)), 'brass')
    return C.contact(out, 2, 3, 3, 0.5)


def leather_plate(w, h, state='normal', seed=60, shape='oct', rim=6, rivets=True, ns=40):
    """Klikalna tabliczka B (projekt pkt 8): ciemna skora w mosieznej obwodce z faza, jasny napis gry. Stany: hover - skora +17%, jasniejsza
    obwodka i wpieczona poswiata #f0d78a; pressed - ciemniej i ciemniejsza obwodka; disabled - -60% nasycenia, alfa 0,55."""
    c = min(h * 0.28, 18)
    sdf = C.sdf_poly(w, h, C.plate_pts(w, h, shape, c))
    d = sdf[0]
    pl = C.brass(w, h, shape, seed, level='hi' if state == 'hover' else 'mid', line=False, c=c, sdf=sdf)
    rk = {'hover': 1.12, 'pressed': 0.82}.get(state, 1.0)
    pl[..., :3] = np.clip(pl[..., :3] * rk, 0, 1)
    inner = np.clip(d - rim + 0.5, 0, 1)
    lk = {'hover': 0.98, 'pressed': 0.70}.get(state, 0.84)
    col = C.leather_flat(h, w, seed + 3) * lk
    out = C.over(pl, C.rgba(col, inner))
    di = np.clip(d - rim, 0, None)
    out[..., :3] = out[..., :3] * (1 - np.exp(-di / 3.0) * inner * 0.45)[..., None]
    if state == 'hover':
        out = C.inner_glow(out, d, rim, a=0.32, width=7.0)
    if rivets and w > 2.5 * h:
        for ex in (ns * 0.55, w - ns * 0.55):
            out = C.put_rivet(out, ex, h / 2, 12, 'brass')
    if state == 'disabled':
        out = C.state_variant(out, 'disabled')
    return out


def button(w, h, kind, state='normal', seed=60, ns=40):
    if kind == 'leather':
        b = leather_plate(w - 4, h - 6, state, seed, ns=ns)
        out = np.zeros((h, w, 4), np.float32)
        out = C.place(out, b, 2, 1)
        return C.contact(out, 1, 2, 2, 0.45)
    b = C.framed_button(w - 4, h - 6, kind, seed=seed, rivets=False)
    if kind in ('iron', 'brass'):
        D = 12
        for ex in (ns * 0.55, w - 4 - ns * 0.55):
            b = C.put_rivet(b, ex, (h - 6) / 2, D, 'brass')
    b = C.contact(C.pad(b, 0)[:, :], 0, 0, 0, 0)
    out = np.zeros((h, w, 4), np.float32)
    out = C.place(out, b, 2, 1)
    out = C.contact(out, 1, 2, 2, 0.45)
    return C.state_variant(out, state, shift_px=0)


def tab(w, h, state, seed=300):
    c = 14

    def pts():
        return [(0, h), (0, c), (c, 0), (w - c, 0), (w, c), (w, h)]
    sdf = C.sdf_poly(w, h, pts())
    if state == 'selected':
        pl = C.brass(w, h, 'rect', seed, line=False, sdf=sdf)
        inner = np.clip(sdf[0] - 7 + 0.5, 0, 1)
        yy = np.mgrid[0:h, 0:w][0]
        inner = np.maximum(inner, (yy >= h - 8) * np.clip(sdf[0] - 7 + 0.5 + 8, 0, 1) * (np.mgrid[0:h, 0:w][1] >= 7) * (np.mgrid[0:h, 0:w][1] < w - 7))
        par = C.parchment(w, h, 299, base='#d2b47e', wrap=True)
        par = par * (1 - 0.28 * np.exp(-np.clip(sdf[0] - 7, 0, None) / 4))[..., None]
        out = C.over(pl, C.rgba(par, inner))
        # dol otwarty (wpuszczony w arkusz): bez dolnej fazy
        return out
    # nieaktywna (projekt pkt 8 / runda 293): ciemna skora, obwodka ciemnego brazu, jasny napis; hover - jasniejsza obwodka i poswiata
    rim = 5
    pl = C.brass(w, h, 'rect', seed, level='hi' if state == 'hover' else 'mid', line=False, sdf=sdf)
    pl[..., :3] = np.clip(pl[..., :3] * (1.05 if state == 'hover' else 0.72), 0, 1)
    inner = np.clip(sdf[0] - rim + 0.5, 0, 1)
    col = C.leather_flat(h, w, seed + 1) * (0.98 if state == 'hover' else 0.80)
    out = C.over(pl, C.rgba(col, inner))
    di = np.clip(sdf[0] - rim, 0, None)
    out[..., :3] = out[..., :3] * (1 - np.exp(-di / 3.0) * inner * 0.45)[..., None]
    if state == 'hover':
        out = C.inner_glow(out, sdf[0], rim, a=0.34, width=7.0)
    # okucia scietych rogow z nitem (runda 293 pkt 30)
    for cx in (c * 0.75 + 3, w - c * 0.75 - 3):
        out = C.put_rivet(out, cx, c * 0.75 + 3, 9, 'brass')
    return out


def rows():
    out = {}
    w, h = 64, 48
    out['row_light'] = solid(w, h, '#e4cc94', 0.30)
    out['row_alt'] = solid(w, h, '#5b3517', 15 / 255)
    out['row_ext'] = solid(w, h, '#5b3517', 31 / 255)
    out['row_hover'] = solid(w, h, '#f0c878', 0.26)
    sel = solid(w, h, '#f2deae', 0.34)
    br = C.brass_surface(h, w, 17) / 255
    for yy, a in ((0, 0.95), (1, 0.95), (2, 0.55), (h - 3, 0.55), (h - 2, 0.95), (h - 1, 0.95)):
        sel[yy, :, :3] = br[yy] * (0.55 if yy in (0, h - 1) else 1.0)
        sel[yy, :, 3] = a
    out['row_sel'] = sel
    return out


def sort_bar(w=64, h=60, seed=21):
    """Naglowek kolumn (projekt pkt 9): jeden pas skory z mosiezna listwa u gory i u dolu, bez szwow (kafel poziomy), jasny napis."""
    col = C.leather_flat(h, w, seed, grad=False) * 0.80
    yy = np.arange(h, dtype=np.float32)[:, None]
    col = col * (1.06 - 0.12 * yy / (h - 1))[..., None]
    img = C.rgba(col)
    bs = C.brass_surface(4, w, seed + 1) / 255
    img[0:4, :, :3] = np.clip(bs * np.array([1.25, 1.0, 0.85, 0.6], np.float32)[:, None, None], 0, 1)
    img[h - 4:, :, :3] = np.clip(bs * np.array([1.1, 0.95, 0.8, 0.45], np.float32)[:, None, None], 0, 1)
    img[4:7, :, :3] *= np.array([0.55, 0.75, 0.9], np.float32)[:, None, None]
    return img


def line_rule(w, h, diamond_x=None, fade=True, seed=4):
    out = np.zeros((h, w, 4), np.float32)
    cy = h // 2
    xx = np.arange(w, dtype=np.float32)
    a = np.ones(w, np.float32)
    if fade:
        a = np.clip(np.minimum(xx, w - 1 - xx) / (w * 0.12), 0, 1)
    if diamond_x is not None and not fade:
        a = np.clip((xx - diamond_x - 8) / 16, 0, 1) * np.clip((w - 1 - xx) / 2, 0, 1)
    out[cy - 1, :, :3] = C.hexc('#4f3a12') / 255
    out[cy - 1, :, 3] = 0.95 * a
    out[cy, :, :3] = C.hexc('#4f3a12') / 255
    out[cy, :, 3] = 0.95 * a
    out[cy + 1, :, :3] = C.hexc('#f0dca8') / 255
    out[cy + 1, :, 3] = 0.45 * a
    if diamond_x is not None:
        D = min(h - 4, 22)
        sdf = C.sdf_poly(D, D, [(D / 2, 0), (D, D / 2), (D / 2, D), (0, D / 2)])
        dm = C.brass(D, D, 'rect', seed, line=False, sdf=sdf)
        dm = C.contact(dm, 1, 1, 1, 0.5)
        C.place(out, dm, int(diamond_x - D / 2), int(cy - D / 2))
    return out


def iron_miniframe(w, h, t=6, shadow=True):
    out = np.zeros((h, w, 4), np.float32)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy))
    A = (d < t).astype(np.float32)
    lit = np.minimum(xx, yy) <= np.minimum(w - 1 - xx, h - 1 - yy)
    col = C.iron_fill(h, w, 7, vertical=False)
    col = np.where(((d < 2) & lit)[..., None], C.hexc('#7c7470'), col)
    col = np.where(((d < 2) & ~lit)[..., None], C.hexc('#0e0c0a'), col)
    col = np.where(((d >= t - 2) & (d < t) & lit)[..., None], C.hexc('#0e0c0a'), col)
    col = C.iron_grade(col)
    out = C.rgba(col, A)
    if shadow:
        ish = np.clip(1 - (d - t) / 6, 0, 1) * (d >= t) * 0.40 * np.where(lit, 1.0, 0.4)
        out = C.over(out, C.rgba_col(C.hexc('#120c06'), ish))
    return out


def icon_from(Z, key, metal='brass_dark'):
    src = Z.cut(key)
    return C.relief_from_alpha(src[..., 3], metal, seed=len(key), src=src)


def flat_from(Z, key, col):
    src = Z.cut(key)
    return C.rgba_col(C.hexc(col), src[..., 3])


def bar_groove(w=64, h=24):
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32)
    col = np.broadcast_to(C.hexc('#4a3620'), (h, w, 3)).copy()
    col = col * (1 - 0.5 * np.exp(-yy / 3))[..., None]
    col[0:2] = C.hexc('#1c120a')
    col[h - 2:] = C.hexc('#8a6a3a')
    return C.rgba(col)


def bar_fill(kind, w=64, h=24, seed=5):
    yy = np.mgrid[0:h, 0:w][0].astype(np.float32)
    t = (yy / (h - 1))[..., None]
    if kind == 'green':
        col = C.hexc('#3a6a2a') * (1 - t) + C.hexc('#1a3412') * t
    elif kind == 'red':
        col = C.hexc('#b0242a') * (1 - t) + C.hexc('#6e1014') * t
    else:
        col = C.brass_surface(h, w, seed) * (1.1 - 0.25 * t)
    col = col * (1 + 0.25 * np.exp(-((yy - h * 0.25) / 2.5) ** 2))[..., None]
    col[0] = col[0] * 0.5
    col[h - 1] = col[h - 1] * 0.55
    return C.rgba(col)


def screen_linen(w=3840, h=2160):
    """299r1: tlo ekranu B w natywnym 4K: ciemna skora z delikatnie wytloczona krata rombow (nie pikowana), winieta."""
    col = C.leather_emboss(w, h, S=2.0, seed=111)
    col = col * (1 - C.vignette(w, h, 0.30))[..., None]
    return C.rgba(col)


def top_beam(w=3840, h=300, seed=5):
    """Belka gorna B: pikowana skora (ta sama krata co screen_linen, skala 2) + dolna listwa czarnego zelaza z faza, mosiezna listwa i nity."""
    col = C.leather_emboss(w, h, S=2.0, seed=111)   # 299r1: ta sama krata i skora co screen_linen (natywne 4K)
    col = col * 0.92
    img = C.rgba(col)
    rail_h = 28
    y0 = h - rail_h
    bar = C.iron_plate(w, rail_h, 'rect', seed, bw=4, vertical=False)
    img = C.place(img, bar, 0, y0)
    # mosiezna listwa 4 px nad zelazem
    bs = C.brass_surface(4, w, seed + 2) / 255
    img[y0 - 4:y0, :, :3] = bs * np.array([1.15, 1.0, 0.85, 0.6], np.float32)[:, None, None]
    img[y0 - 5, :, :3] *= 0.4
    # nity co 240 px (w srodku 3-wycinkowego obrazka: rozciagniecie przy 4K ~1:1); 299r2 (krytyka R1 M2: listwa ucieta na krawedziach ekranu) -
    # listwa konczy sie 16 j. (32 px) od krawedzi ekranu kutym okuciem z nitem; nity nie wchodza na okucia
    for x in range(240, w - 200, 240):
        img = C.put_rivet(img, x, y0 + rail_h / 2, 12, 'brass')
    E_ = 32
    img[y0 - 5:h, :E_] = C.rgba(col[y0 - 5:h, :E_])
    img[y0 - 5:h, w - E_:] = C.rgba(col[y0 - 5:h, w - E_:])
    cap_w = 30
    for x0, wh in ((E_, 'l'), (w - E_ - cap_w, 'r')):
        cap = C.iron_plate(cap_w, rail_h + 12, 'oct', seed + x0 % 7, bw=4, c=6, vertical=True)
        cap = C.put_rivet(cap, cap_w / 2, (rail_h + 12) / 2, 14, 'brass')
        img = C.place(img, C.contact(cap, 2, 3, 3, 0.55), x0, y0 - 8)
    # cien belki na skorze tuz nad listwa
    yy = np.arange(h, dtype=np.float32)[:, None]
    sh = np.clip(1 - (y0 - 5 - yy) / 10, 0, 1) * (yy < y0 - 5) * 0.35
    img[..., :3] *= (1 - sh)[..., None]
    return img


# ---------------------------------------------------------------- 299r3: obrazki tylko w B (kryt-r2 R2-60..R2-68) - osobne pliki "b_only"
# (sprawdz.py: wpis z "b_only" i "file" nie musi byc w 1_parchment). Kod: CardDress299 (MenuCard622.Dress299.cs) i ScreenSkin624 (pas akcji).
def shield_pts(w, h, top=0.0):
    """Tarcza herbowa (heater): gora prosta, boki do 45%, luk do ostrza."""
    pts = [(0, top), (w, top)]
    hw = w / 2
    for i in range(0, 21):
        t = i / 20
        pts.append((hw + hw * (1 - t ** 2.0) ** 0.9 if t < 1 else hw, top + (h - top) * 0.45 + (h - top) * 0.55 * t))
    for i in range(19, -1, -1):
        t = i / 20
        pts.append((hw - hw * (1 - t ** 2.0) ** 0.9, top + (h - top) * 0.45 + (h - top) * 0.55 * t))
    return pts


def crest_mount(w=200, h=240, seed=71):
    """R2-63: oprawa herbu karty - mosiezny rant 7 px (3,5 j.) w ksztalcie tarczy, pole ciemnej skory pod herbem gry, mosiezny wieszak z kolkiem
    u gory (herb wisi, nie lezy). Obrazek 100 x 120 j.; herb gry 66 x 80 j. na srodku tarczy (kod: 17 j. od boku, 24 j. od gory)."""
    top = 28
    sdf = C.sdf_poly(w, h, shield_pts(w, h, top))
    rim = C.brass(w, h, 'rect', seed, level='hi', line=False, sdf=sdf)
    d = sdf[0]
    inner = np.clip(d - 7 + 0.5, 0, 1)
    col = C.leather_flat(h, w, seed + 3) * 0.55
    out = C.over(rim, C.rgba(col, inner))
    di = np.clip(d - 7, 0, None)
    out[..., :3] = out[..., :3] * (1 - np.exp(-di / 4.0) * inner * 0.55)[..., None]
    # wieszak: drazek mosiezny z dwoma nitami nad tarcza i kolko w srodku
    bar = C.brass(w - 24, 14, 'oct', seed + 5, level='hi', line=False, c=5)
    out = C.place(out, C.contact(bar, 1, 2, 2, 0.5), 12, top - 12)
    for x in (22, w - 22):
        out = C.put_rivet(out, x, top - 5, 12, 'brass')
    ring = C.sdf_circle(36, 36, 18, 18, 15)
    ring2 = C.sdf_circle(36, 36, 18, 18, 9)
    rg = C.brass(36, 36, 'rect', seed + 7, line=False, sdf=ring)
    rg[..., 3] *= 1 - np.clip(ring2[0] + 0.5, 0, 1)
    out = C.place(out, C.contact(rg, 1, 2, 2, 0.5), w // 2 - 18, 0)
    return C.contact(out, 2, 3, 4, 0.5)


def opt_bullet(D=32, seed=5, state='on'):
    """R2-65: punktor-medalion opcji (16 j.): mosiezny romb z faza i zelaznym srodkiem; 'off' - przygaszony (wylaczona opcja)."""
    sdf = C.sdf_poly(D, D, [(D / 2, 1), (D - 1, D / 2), (D / 2, D - 1), (1, D / 2)])
    pl = C.brass(D, D, 'rect', seed, level='hi', line=False, sdf=sdf)
    d = sdf[0]
    inner = np.clip(d - 5 + 0.5, 0, 1)
    col = C.iron_fill(D, D, seed + 1, vertical=False, base_c='#2f2b27')
    out = C.over(pl, C.rgba(col, inner))
    out = C.contact(out, 1, 1, 1, 0.45)
    if state == 'off':
        out = C.state_variant(out, 'disabled')
    return out


def sel_bar(w=8, h=64, seed=17):
    """R2-65: mosiezna listwa 4 j. przy zaznaczonym wierszu (pion, 3 wycinki w pionie niepotrzebne - jednolity przekroj)."""
    bs = C.brass_surface(h, w, seed) / 255
    img = np.zeros((h, w, 4), np.float32)
    prof = np.array([0.45, 1.25, 1.10, 1.0, 0.95, 0.85, 0.70, 0.40], np.float32)[:w]
    img[..., :3] = np.clip(bs * prof[None, :, None], 0, 1)
    img[..., 3] = 1.0
    return img


def bordeaux_plate(w, h, seed=64, state='normal'):
    """R2-62/R2-65: Cancel - bordowa skora w mosieznej obwodce (jasny napis)."""
    c = min(h * 0.28, 18)
    sdf = C.sdf_poly(w, h, C.plate_pts(w, h, 'oct', c))
    d = sdf[0]
    rim = 6
    pl = C.brass(w, h, 'oct', seed, level='hi' if state == 'hover' else 'mid', line=False, c=c, sdf=sdf)
    inner = np.clip(d - rim + 0.5, 0, 1)
    k = {'hover': 1.18, 'pressed': 0.80}.get(state, 1.0) * 0.78   # bordo, nie czerwien lakieru
    col = C.leather_flat(h, w, seed + 3, base='#5c1914') * k
    out = C.over(pl, C.rgba(col, inner))
    di = np.clip(d - rim, 0, None)
    out[..., :3] = out[..., :3] * (1 - np.exp(-di / 3.0) * inner * 0.45)[..., None]
    if state == 'hover':
        out = C.inner_glow(out, d, rim, a=0.30, width=7.0)
    return out


def brass_tablet(w, h, seed=65, state='normal'):
    """R2-62/R2-65: Done (akcja glowna) - mosiezna tabliczka z grawerem (ciemny napis), nity na koncach; hover jasniej."""
    b = C.framed_button(w, h, 'brass', seed=seed, rivets=False)
    if state == 'hover':
        b[..., :3] = np.clip(b[..., :3] * 1.10, 0, 1)
    elif state == 'pressed':
        b[..., :3] = b[..., :3] * 0.85
    for ex in (40 * 0.55, w - 40 * 0.55):
        b = C.put_rivet(b, ex, h / 2, 12, 'brass')
    return b


def plate_canvas(img, w, h):
    out = np.zeros((h, w, 4), np.float32)
    out = C.place(out, img, 2, 1)
    return C.contact(out, 1, 2, 2, 0.45)


def medallion_reset(D=96, seed=45):
    """R2-62: reset jako kuty medalion - zelazny krazek z mosieznym rantem i nitem (jak guz ramy, bez piramidki)."""
    return boss(D, seed, 'iron')


def engraving(kind, w=640, h=240, seed=5):
    """R2-66: rycina sepia w miejsce brakujacego obrazu (port - kotwica z lina, arena - szranki z kopiami i proporcami): papier sepia,
    kreska stalorytu (szrafowanie rownolegle), winieta. Obrazek 320 x 120 j."""
    par = C.parchment(w, h, seed + 40, base='#c9a56c', amp=0.45, wrap=False)
    S = 4
    im = Image.new('L', (w * S, h * S), 0)
    dr = ImageDraw.Draw(im)
    ink = 255

    def L(pts, wd=3):
        dr.line([(x * S, y * S) for x, y in pts], fill=ink, width=int(wd * S), joint='curve')

    cx, cy = w / 2, h / 2
    if kind == 'port':
        # morze: poziome kreski falujace
        for k in range(10):
            y = h * 0.70 + k * 6
            pts = [(x, y + 2.2 * math.sin(x / 17.0 + k)) for x in range(20, w - 20, 6)]
            L(pts, 1.1)
        # kotwica
        top = 30
        L([(cx, top + 26), (cx, h - 40)], 9)
        dr.ellipse([(cx - 16) * S, (top) * S, (cx + 16) * S, (top + 32) * S], outline=ink, width=int(7 * S))
        L([(cx - 46, top + 50), (cx + 46, top + 50)], 8)
        for sgn in (-1, 1):
            pts = [(cx, h - 40)] + [(cx + sgn * 62 * math.sin(t), (h - 40) - 50 * (1 - math.cos(t))) for t in np.linspace(0.05, 1.25, 14)]
            L(pts, 8)
            ex, ey = pts[-1]
            dr.polygon([((ex + sgn * 2) * S, (ey - 2) * S), ((ex - sgn * 18) * S, (ey - 6) * S), ((ex + sgn * 6) * S, (ey + 20) * S)], fill=ink)
        # lina
        pts = [(cx + 14 + 60 * t, top + 16 + 90 * t * t + 10 * math.sin(t * 9)) for t in np.linspace(0, 1, 30)]
        L(pts, 2.2)
        # szraf cienia z prawej strony trzonu
        for k in range(14):
            y = top + 60 + k * 8
            L([(cx + 6, y), (cx + 14, y + 4)], 1.0)
    else:
        # szranki: bariera (tilt) z ukosnym szrafem, dwie skrzyzowane kopie, proporce
        y0 = h * 0.66
        L([(40, y0), (w - 40, y0)], 6)
        L([(40, y0 + 22), (w - 40, y0 + 22)], 4)
        for x in range(60, w - 40, 70):
            L([(x, y0 - 4), (x, y0 + 40)], 5)
        for x in range(50, w - 50, 12):
            L([(x, y0 + 4), (x + 9, y0 + 18)], 1.0)
        for sgn in (-1, 1):
            L([(cx - sgn * 150, h - 30), (cx + sgn * 120, 24)], 6)
            tx, ty = cx + sgn * 120, 24
            dr.polygon([(tx * S, ty * S), ((tx - sgn * 14) * S, (ty + 4) * S), ((tx - sgn * 8) * S, (ty + 16) * S)], fill=ink)
            # proporzec przy kopii
            ax, ay = cx + sgn * 95, 40
            dr.polygon([(ax * S, ay * S), ((ax + sgn * 46) * S, (ay + 12) * S), ((ax + sgn * 8) * S, (ay + 26) * S)], outline=ink, width=int(2.5 * S))
            for k in range(5):
                L([(ax + sgn * (6 + k * 7), ay + 4 + k * 1.5), (ax + sgn * (4 + k * 6), ay + 18 - k * 1.2)], 1.0)
        dr.ellipse([(cx - 22) * S, (y0 - 70) * S, (cx + 22) * S, (y0 - 26) * S], outline=ink, width=int(4 * S))
    m = C.F(im.resize((w, h), Image.LANCZOS)) / 255.0
    col = par * (1 - 0.78 * m[..., None]) + C.hexc('#3a2410') * 0.78 * m[..., None]
    col = col * (1 - C.vignette(w, h, 0.45))[..., None]
    return C.rgba(col)


def fade_b(w=800, h=40, seed=3):
    """R2-64 (recenzja 299r3): maska zaniku dolu pola tresci karty - ten sam pergamin co sheet_fill4k (parametry), lekko przyciemniony jak winieta
    przy dole karty, alfa rosnie gladko od 0 (gora) do 0,95 (dol). Nad wierszami, pod rama."""
    col = C.parchment(w, 256, seed)[96:96 + h] * 0.96   # pasek ze srodka wiekszego kafla (wlokno w skali pergaminu karty)
    t = np.linspace(0.0, 1.0, h, dtype=np.float32)
    a = (t * t * (3 - 2 * t)) * 0.95
    out = C.rgba(col)
    out[..., 3] = np.broadcast_to(a[:, None], (h, w))
    return out


def key_plate(w=72, h=72, seed=33):
    """R2-68: plakietka klawisza (36 j.) - mosiezna kostka z faza i ciemnym polem pod litera gry (napis jasny)."""
    sdf = C.sdf_poly(w, h, C.plate_pts(w, h, 'oct', 12))
    pl = C.brass(w, h, 'oct', seed, level='hi', line=False, c=12, sdf=sdf)
    d = sdf[0]
    inner = np.clip(d - 6 + 0.5, 0, 1)
    col = C.leather_flat(h, w, seed + 3) * 0.75
    out = C.over(pl, C.rgba(col, inner))
    di = np.clip(d - 6, 0, None)
    out[..., :3] = out[..., :3] * (1 - np.exp(-di / 3.0) * inner * 0.45)[..., None]
    return C.contact(out, 1, 2, 2, 0.5)


def build_r3():
    """299r3: obrazki B-only (pliki) i ich wpisy manifestu."""
    R = {}

    def add(k, img, gw, gh, desc, nine=None, **kw):
        e = {'game_w': float(gw), 'game_h': float(gh), 'b_only': True, 'desc': desc}
        if nine:
            e['nine_slice'] = nine
        e.update(kw)
        R[k] = (img, e)

    fr = C.rama_b(256, 256, corners=True, seed=3)
    add('frame_b', fr, 128, 128, 'R2-60: wspolna rama B (zelazo 9 j. z faza + mosiadz 3 j., kute naroza 52 j., cien ramy) - srodek przezroczysty; pergamin spod ramy',
        {'left': 104, 'right': 104, 'top': 104, 'bottom': 104}, fill='sheet_fill4k', fill_fallback='sheet_fill', fill_inset=12)
    add('frame_b_plain', C.rama_b(96, 96, corners=False, seed=5), 48, 48, 'R2-60: rama B bez narozy (male okienka)',
        {'left': 36, 'right': 36, 'top': 36, 'bottom': 36}, fill='sheet_fill4k', fill_fallback='sheet_fill', fill_inset=12)
    add('frame_b_shadow', C.rama_b_shadow(80, 72, 12, 18, 0.55), 112, 112, 'R2-60: cien arkusza 0/6 j., blur 18 j., alfa 0,55 (pod arkuszem, margines -36 j.)',
        {'left': 108, 'right': 108, 'top': 108, 'bottom': 108}, pad=36)
    add('vignette_b', C.vignette_b(512, 240, 0.25), 256, 256, 'R2-61: winieta brzegow pergaminu -25% (osobny 9-slice, nad pergaminem, pod rama)',
        {'left': 240, 'right': 240, 'top': 240, 'bottom': 240})
    add('emboss_b', C.emboss_b(256, 96, 10, 0.10), 128, 48, 'R2-61: delikatne tloczenie pod sekcja (9-slice)',
        {'left': 24, 'right': 24, 'top': 24, 'bottom': 24})
    add('pic_frame', C.pic_frame(96, 4, 4, 10), 48, 48, 'R2-66: ramka obrazu - zelazo 2 j. + mosiadz 2 j. + cien wewnetrzny',
        {'left': 24, 'right': 24, 'top': 24, 'bottom': 24})
    add('crest_mount', crest_mount(), 100, 120, 'R2-63: oprawa herbu karty (mosiezny rant tarczy, skora, wieszak z kolkiem)')
    add('opt_bullet', opt_bullet(32, 5, 'on'), 16, 16, 'R2-65: punktor-medalion opcji aktywnej')
    add('opt_bullet_off', opt_bullet(32, 5, 'off'), 16, 16, 'R2-65: punktor opcji wylaczonej')
    add('sel_bar', sel_bar(8, 64), 4, 32, 'R2-65: mosiezna listwa 4 j. zaznaczonego wiersza')
    for st in ('normal', 'hover', 'pressed'):
        add('btn_b_main_' + st, plate_canvas(brass_tablet(356, 98, 65, st), 360, 104), 180, 52,
            'R2-62/65: przycisk glowny B - mosiezna tabliczka z grawerem (ciemny napis), ' + st, {'left': 40, 'right': 40})
        add('btn_b_cancel_' + st, plate_canvas(bordeaux_plate(356, 98, 64, st), 360, 104), 180, 52,
            'R2-62/65: Cancel B - bordowa skora w mosieznej obwodce (jasny napis), ' + st, {'left': 40, 'right': 40})
    add('medallion_reset', medallion_reset(96, 45), 48, 48, 'R2-62: reset - kuty medalion (zelazo, mosiezny rant, nit)')
    # recenzja 299r3 pkt 5: proporcja ramki obrazu karty B (PicW 388 x PicH 96 j.) - bez rozciagania w poziomie
    add('engr_port', engraving('port', 776, 192, 5), 388, 96, 'R2-66: rycina sepia - kotwica (port bez obrazu), 388 x 96 j. jak ramka obrazu karty')
    add('engr_arena', engraving('arena', 776, 192, 6), 388, 96, 'R2-66: rycina sepia - szranki (arena bez obrazu), 388 x 96 j. jak ramka obrazu karty')
    add('fade_b', fade_b(800, 40), 400, 20, 'R2-64: maska zaniku 20 j. u dolu przewijanego pola karty (pergamin, alfa 0 -> 0,95)')
    add('key_plate', key_plate(), 36, 36, 'R2-68: plakietka klawisza (mosiadz, ciemne pole)')
    out = {}
    for k, (img, e) in R.items():
        e = dict(e)
        e['file'] = 'b_' + k + '.png'
        out[k] = (img, e)
    return out


def build_shared():
    Z = C.Zestaw(SRC)
    I = {}
    I['sheet'] = sheet()
    I['sheet_fill'] = C.rgba(C.parchment(512, 512, 3, base=PARCH_B, wrap=True, blob=0.5))   # 299r1b: zapas (brak pliku 4K) - plamy w skali kafla
    I['sheet_plain'] = sheet(120, 120, fw=20, border=28, corners=False, seed=5)   # 299r3: rama 10 j. (R2-60: 10-12 j.; boki 9-slice 28 px)
    fill4k = C.rgba(C.parchment(FILL4K[0], FILL4K[1], 3, base=PARCH_B))
    I['band_title'] = band_plate(640, 112, 31, 'hex', end_boss=False)
    for x in (52, 640 - 52):
        I['band_title'] = C.put_rivet(I['band_title'], x, 56, 14, 'brass')
    I['cartouche'] = band_plate(600, 136, 33, 'oct', end_boss=True)
    for st in ('normal', 'hover', 'pressed', 'disabled'):
        I['btn_parch_' + st] = button(360, 104, 'leather', st, seed=61)
    I['btn_wax_green'] = button(360, 104, 'iron', 'normal', seed=62)
    I['btn_wax_red'] = button(360, 104, 'red', 'normal', seed=66)
    I['tab_normal'] = tab(300, 104, 'normal')
    I['tab_hover'] = tab(300, 104, 'hover')
    I['tab_selected'] = tab(300, 104, 'selected')
    I.update(rows())
    I['sort_bar'] = sort_bar()
    I['section_rule'] = line_rule(600, 32, diamond_x=24, fade=False)
    I['divider_ink'] = line_rule(480, 24, diamond_x=240, fade=True)
    fr = iron_miniframe(96, 96, t=8)
    I['frame_cord'] = fr
    I['medallion_normal'] = boss(96, 41, 'iron')
    I['medallion_selected'] = boss(96, 43, 'red')
    I['seal_round'] = C.wax_seal(96, 41, blank=False)
    I['seal_wax_number'] = C.wax_seal(96, 47, blank=True)
    sf = C.rgba(C.parchment(400, 80, 9, base='#b89a62', wrap=True))
    sf = C.over(sf, iron_miniframe(400, 80, t=4))
    sdf = C.sdf_poly(400, 80, C.plate_pts(400, 80, 'oct', 12))
    sf[..., 3] = np.clip(sdf[0] + 0.5, 0, 1)
    I['search_field'] = sf
    tr = C.rgba(C.leather_flat(128, 16, 3, grad=False) * 0.7)
    tr[:, 0:2, :3] *= 0.4
    tr[:, -2:, :3] *= 1.4
    I['scroll_track'] = np.clip(tr, 0, 1)
    kn = C.iron_plate(32, 64, 'oct', 9, bw=3, c=8, vertical=True)
    I['scroll_knob'] = C.put_rivet(kn, 16, 32, 10, 'brass')
    I['bar_empty'] = bar_groove()
    I['fill_green'] = bar_fill('green')
    I['fill_ochre'] = bar_fill('ochre')
    I['fill_red'] = bar_fill('red')
    for k in ('icon_arrow_up', 'icon_book', 'icon_coin', 'icon_crown', 'icon_laurel', 'icon_sack', 'icon_scroll', 'icon_ship', 'icon_star7', 'icon_lens'):
        I[k] = icon_from(Z, k, 'brass_dark')
    I['extend_arrow'] = icon_from(Z, 'extend_arrow', 'brass')
    I['page_arrow'] = icon_from(Z, 'page_arrow', 'brass')
    I['sort_arrow_ink'] = flat_from(Z, 'sort_arrow_ink', '#4f3a12')
    I['portrait_bg'] = C.rgba(np.broadcast_to(C.hexc('#24180f'), (8, 8, 3)).copy())
    ps = C.rgba(C.leather_flat(184, 250, 13) * 0.55)
    I['portrait_slot'] = C.over(ps, iron_miniframe(250, 184, t=8))
    I['rosette'] = C.rivet(20, 'brass')
    sh = np.zeros((12, 120, 4), np.float32)
    sh = C.over(sh, line_rule(120, 12, None, fade=True))
    I['sep_h'] = sh
    I['sep_v'] = np.ascontiguousarray(np.transpose(line_rule(120, 12, None, fade=True), (1, 0, 2))[:, ::-1])
    tp = C.parchment(512, 256, 23, wrap=True, amp=0.40)   # 299r1: jak card5_tip_paper (dymek rozciagany - faktura ciszej)
    tp = C.sheet_edge(tp, 0, burn=0.18, seed=23, vig=0.26)
    I['tip_paper'] = C.rgba(tp)
    I['screen_linen'] = screen_linen()
    I['top_arras'] = top_beam()
    desc = {
        'sheet': 'arkusz B: rama czarnego zelaza z mosiezna listwa, kute naroza z guzem, winieta i cien ramy (przezroczyste); pergamin sheet_fill4k spod ramy',
        'sheet_fill': 'kafel pergaminu B 512 px (wiersze, zapas pod arkuszem gdy brak sheet_fill4k)',
        'sheet_plain': 'arkusz B bez narozy (rama zelazo + mosiadz, winieta); pergamin sheet_fill4k spod ramy',
        'band_title': 'tabliczka tytulu: mosiadz sredni, grawerowany ciemny napis (3 wycinki)',
        'cartouche': 'kartusz: tabliczka z mosiadzu sredniego, na koncach pieczecie z czerwonego wosku z korona (3 wycinki)',
        'tab_normal': 'zakladka nieaktywna: skora w obwodce ciemnego brazu, okucia z nitem, jasny napis (PlatePass)',
        'tab_hover': 'zakladka najechana: jasniejsza skora, jasna obwodka, poswiata #f0d78a',
        'btn_wax_green': 'Done: czarne zelazo w mosieznej obwodce, nity (napis jasny)',
        'btn_wax_red': 'akcja glowna: czerwona emalia w mosieznej obwodce (napis jasny)',
        'tab_selected': 'zakladka aktywna: pergamin p02 w mosieznej obwodce',
        'screen_linen': 'tlo ekranu B (4K): ciemna skora, delikatnie tloczona krata rombow 216x144 j., winieta',
        'top_arras': 'belka 150 j. u gory: skora, mosiezna listwa, dolna listwa czarnego zelaza z nitami (3 wycinki)',
        'row_sel': 'wiersz wybrany: jasniejszy pergamin + mosiezne linie u gory i u dolu',
        'sort_bar': 'pas naglowkow: skora z mosiezna listwa u gory i u dolu (jasny napis - PlatePass)',
        'frame_cord': 'minirama zelazna (srodek przezroczysty)',
        'seal_round': 'pieczec woskowa z korona', 'seal_wax_number': 'pieczec woskowa bez motywu (cyfra gry)',
    }
    for k in I:
        if k.startswith('btn_parch_'):
            desc[k] = 'przycisk zwykly: skora w mosieznej obwodce (napis jasny - PlatePass), ' + k[10:]
    ex = dict(build_r3())   # 299r3: obrazki tylko w B (R2-60..R2-68)
    ex['sheet_fill4k'] = (fill4k, {'game_w': FILL4K[0] / 2, 'game_h': FILL4K[1] / 2, 'crop': 2,
                                     'desc': 'pergamin B w natywnym 4K (1920 x 1080 j.): kod przycina 1:1 do rozmiaru arkusza (bez rozciagania)'})
    ov = {'sheet': {'fill': 'sheet_fill4k', 'fill_fallback': 'sheet_fill', 'fill_inset': SHEET_FW},
          'sheet_plain': {'fill': 'sheet_fill4k', 'fill_fallback': 'sheet_fill', 'fill_inset': 20}}
    Z.write(OUT, I, colours=dict(COLOURS), extra={'version': '624-B'}, desc=desc, hires=('screen_linen',), extra_images=ex, override=ov)
    md5_b_only(OUT)
    return I


def md5_b_only(out_dir):
    """299r3: md5 pliku przy kazdym wpisie "b_only" (kontrola po zapisie - dysk C bywa, ze zeruje pliki; plik pusty/zerowy = blad)."""
    import json, hashlib
    p = os.path.join(out_dir, 'manifest.json')
    m = json.load(open(p, encoding='utf-8'))
    for k, e in m['images'].items():
        if not e.get('b_only'):
            continue
        b = open(os.path.join(out_dir, e['file']), 'rb').read()
        if len(b) < 64 or not any(b[8:]):
            raise RuntimeError('%s: plik %s pusty/wyzerowany po zapisie' % (out_dir, e['file']))
        e['md5'] = hashlib.md5(b).hexdigest()
    with open(p, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(m, f, ensure_ascii=True, indent=1, sort_keys=True)
        f.write('\n')


def build_postac():
    Z = C.Zestaw(os.path.join(SRC, 'postac'))
    I = {}

    def card(w, h, state, seed):
        """Kafel pergaminu. Stany (recenzja 299 - wyraznie rozne): zwykly - rant zelaza 3 px; hover - pergamin +7%, rant jasnego mosiadzu 4 px
        i poswiata; wybrany - mosiezny rant 3 px + pas czerwonej emalii 6 px (jak czerwona ramka zaznaczenia stylu 1)."""
        col = C.parchment(w, h, seed, base=C.PARCH, wrap=True)
        if state == 'hover':
            col = col * 1.07
        col = C.sheet_edge(col, 4, burn=0.10, seed=seed, vig=0.12, vig_d=30)
        img = C.rgba(col)
        sdf = C.sdf_poly(w, h, C.plate_pts(w, h, 'oct', 8))
        d = sdf[0]
        img[..., 3] = np.clip(d + 0.5, 0, 1)
        if state == 'sel':
            red = C.enamel_fill(np.zeros((h, w, 4), np.float32), sdf, seed, inset=3)
            red[..., 3] = np.clip(d - 3 + 0.5, 0, 1) * np.clip(9 - d + 0.5, 0, 1)
            img = C.over(img, red)
            rim = C.brass(w, h, 'rect', seed, level='hi', line=False, sdf=sdf)
            rim[..., 3] *= np.clip(3 - d + 0.5, 0, 1)
            img = C.over(img, rim)
            img[..., :3] *= (1 - 0.35 * np.exp(-np.clip(d - 9, 0, None) / 2.5) * (d >= 9))[..., None]
        elif state == 'hover':
            rim = C.brass(w, h, 'rect', seed, level='hi', line=False, sdf=sdf)
            rim[..., :3] = np.clip(rim[..., :3] * 1.15, 0, 1)
            rim[..., 3] *= np.clip(4 - d + 0.5, 0, 1)
            img = C.over(img, rim)
            img = C.inner_glow(img, d, 4, a=0.30, width=6.0)
        else:
            rim = C.iron_plate(w, h, 'rect', seed, bw=2, sdf=sdf)
            rim[..., 3] *= np.clip(1 - (d - 3), 0, 1)
            img = C.over(img, rim)
        return img
    for key, (w, h) in (('tile', (356, 274)), ('tile_s', (356, 235))):
        I[key] = card(w, h, 'normal', 71)
        I[key + '_hover'] = card(w, h, 'hover', 71)
        I[key + '_sel'] = card(w, h, 'sel', 71)
    for st, k in (('normal', 'attr'), ('hover', 'attr_hover'), ('sel', 'attr_sel')):
        a = card(120, 232, st, 73)
        for y in (14, 232 - 14):
            a = C.put_rivet(a, 60, y, 12, 'brass')
        I[k] = a
    for st, k in (('normal', 'name_btn'), ('hover', 'name_btn_hover'), ('pressed', 'name_btn_pressed')):
        I[k] = button(868, 94, 'leather', st, seed=75, ns=48)   # przycisk listy postaci: skora, jasne imie (PlatePass)
    pe = C.parchment(1000, 186, 77, wrap=True)
    pe = C.rgba(pe * 0.97)
    bs = C.brass_surface(6, 1000, 3) / 255
    pe[0:6, :, :3] = bs
    pe[6:8, :, :3] *= 0.5
    pe[-2:, :, :3] *= 0.6
    I['perk_empty'] = pe
    Z.write(os.path.join(OUT, 'postac'), I, extra={'version': '624-postac-B'} if 'version' in Z.m else None, extra_images=kit_images())
    return I


def kit_images():
    """299r4 (R3-64): JEDEN pas akcji wszystkich ekranow 624 (ScreenSkin624.Kit.cs, KitBar624) - te same przyciski co Postac B
    (tools/stylB/postacB/postacB.py btn3/round_btn): Done glowny - czarne zelazo, mosiezny rant 3 j. (nieaktywny: przygaszone zelazo,
    ciemniejsze niz aktywny, napis #8a7656 >= 3:1 - kontrola ponizej); Cancel wtorny - ciemna skora, mosiezny rant 2 j.; Reset - kuty medalion (ikone kladzie gra). Osobne pliki
    w Ekrany624/6_leather_iron/postac (wczytywane przy pierwszym uzyciu, ok. 0,4 MB w pamieci)."""
    import importlib.util
    pth = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'postacB', 'postacB.py')
    spec = importlib.util.spec_from_file_location('postacB_kit', pth)
    P = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(P)

    def f(cv):
        return np.concatenate([cv.rgb, cv.a[..., None]], -1).astype(np.float32)
    out = {}
    for st, sfx in (('n', ''), ('h', '_h'), ('p', '_p'), ('d', '_d')):
        out['kit_done' + sfx] = (f(P.btn3('iron', st, 45, 580, 104)), {'game_w': 290, 'game_h': 52, 'nine_slice': {'left': 48, 'right': 48},
                                 'b_only': True, 'desc': 'pas akcji 624: Done glowny (zelazo, mosiadz 3 j.) ' + st})
        out['kit_cancel' + sfx] = (f(P.btn3('leather', st, 46, 320, 104)), {'game_w': 160, 'game_h': 52, 'nine_slice': {'left': 40, 'right': 40},
                                   'b_only': True, 'desc': 'pas akcji 624: Cancel wtorny (skora, mosiadz 2 j.) ' + st})
    for st, sfx in (('n', ''), ('h', '_h'), ('p', '_p'), ('d', '_d')):
        out['kit_reset' + sfx] = (f(P.round_btn(100, 43, field='#2a2622', state=st)), {'game_w': 50, 'game_h': 50,
                                  'b_only': True, 'desc': 'pas akcji 624: Reset - kuty medalion ' + st})
    # 299r5 (R4-50): rama wyboru miniatury statku w porcie - mosiadz 3 j. (6 px) z ciemna linia wewnetrzna, srodek przezroczysty (9 wycinkow)
    S = 64
    cv = P.Canvas(S, S)
    A = P.m_rect(S, S, 0, 0, S, S, 3)
    inner = P.m_rect(S, S, 6, 6, S - 6, S - 6, 2)
    rim = np.clip(A - inner, 0, 1)
    P.brass_obj(cv, rim, 57, 2, dim=1.25)
    cv.paint('#1a1008', np.clip(inner - P.m_rect(S, S, 8, 8, S - 8, S - 8, 1), 0, 1) * 0.6)
    out['sel_rim3'] = (f(cv), {'game_w': 32, 'game_h': 32, 'nine_slice': {'left': 16, 'right': 16, 'top': 16, 'bottom': 16},
                               'b_only': True, 'desc': 'port: rama wybranej miniatury statku - mosiadz 3 j. (299r5, R4-50)'})
    # kontrola kontrastu nieaktywnego Done: napis #8a7656 na srodku pola (WCAG >= 3:1) i pole ciemniejsze niz aktywny
    def lum(rgb):
        v = np.where(rgb <= 0.03928, rgb / 12.92, ((rgb + 0.055) / 1.055) ** 2.4)
        return float(0.2126 * v[0] + 0.7152 * v[1] + 0.0722 * v[2])
    dd, dn = out['kit_done_d'][0], out['kit_done'][0]
    fd = dd[30:74, 120:460, :3].reshape(-1, 3).mean(0)
    fn = dn[30:74, 120:460, :3].reshape(-1, 3).mean(0)
    tl = lum(np.array([0x8a, 0x76, 0x56], np.float32) / 255.0)
    cr = (max(tl, lum(fd)) + 0.05) / (min(tl, lum(fd)) + 0.05)
    print('kit_done_d: kontrast napisu %.2f:1, jasnosc pola %.3f (aktywny %.3f)' % (cr, lum(fd), lum(fn)))
    assert cr >= 3.0, 'nieaktywny Done < 3:1'
    return out


def build_port():
    Z = C.Zestaw(os.path.join(SRC, 'port'))
    I = {}
    ro = np.zeros((182, 956, 4), np.float32)
    ro = C.place(ro, band_plate(956, 140, 81, 'oct', end_boss=True), 0, 42)
    I['roster'] = ro
    I['btn_buy'] = button(580, 112, 'iron', seed=82, ns=56)
    I['btn_sell'] = button(580, 112, 'red', seed=83, ns=56)
    I['btn_side'] = button(498, 112, 'leather', seed=84, ns=56)
    Z.write(os.path.join(OUT, 'port'), I, extra={'version': '624-port-B'})
    return I


if __name__ == '__main__':
    which = sys.argv[1:] or ['shared', 'postac', 'port']
    if 'shared' in which:
        build_shared()
        print('Ekrany624/%s: wspolne OK' % C.STYLE_DIR, flush=True)
    if 'postac' in which:
        build_postac()
        print('Ekrany624/%s/postac OK' % C.STYLE_DIR, flush=True)
    if 'port' in which:
        build_port()
        print('Ekrany624/%s/port OK' % C.STYLE_DIR, flush=True)
