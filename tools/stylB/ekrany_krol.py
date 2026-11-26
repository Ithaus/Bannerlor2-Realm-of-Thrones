# -*- coding: utf-8 -*-
# 299r3 (paczka s624-krol-encyk, kryt-r2 R2-34..R2-40): grafika ekranow KROLESTWO / ENCYKLOPEDIA / ZADANIA w stylu B, ktorej nie ma we
# wspolnym zestawie Ekrany624/6_leather_iron: tabliczka nazwy osady (mosiadz), rama obrazu B (zelazo + listwa), linia 1 j. i romb sekcji,
# przycisk niszczacy (matowy wosk), zakladki 44 j. (aktywna jasna z trojkatem), rama i wypelnienie paska poparcia (wosk/ochra/ziel matowe),
# kamienie i rama paska postepu zadania, pole szukania (wglebiona skora z 1 j. mosiadzu), lista rozwijana B, pole wyboru B, kafel osady
# (drzeworyt zamku), stopka 48 j. encyklopedii, ciemna tabliczka tytulu (QUESTS), mosiezna ramka okienka zleceniodawcy.
# Wynik: Armoury/Images/Ekrany624/6_leather_iron/krolestwo/atlas.png + manifest.json (ksztalt jak inne podfoldery: atlas {x,y,w,h},
# game_w/game_h w jednostkach gry, nine_slice w px PNG). PNG = 2 px na jednostke (ostre w 4K). Tylko styl B - w stylu 1 podfolderu nie ma,
# kod (ScreenSkin624.Kingdom/Encyclopedia/Quests) wtedy zostaje przy grafice wspolnej.
# Uruchom z korzenia repo: python -I tools/stylB/ekrany_krol.py
import json
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import stylB_core as C

OUT = os.path.join(C.IMAGES, 'Ekrany624', C.STYLE_DIR, 'krolestwo')
S = 2   # px PNG na jednostke gry

INK = '#24180c'
INK_DESC = '#3a2a16'
WAX_M = '#6e2a20'     # wosk matowy (nie jaskrawa czerwien gry)
OCHRE_M = '#9c7a3c'
GREEN_M = '#3d5a2c'


def rgba_solid(w, h, col, a=1.0):
    return C.rgba_col(C.hexc(col), np.full((h, w), a, np.float32))


def thin_rim(W, H, width, seed=0):
    """Cienka obwodka mosiadzu (width px): ciemny brzeg 1 px na zewnatrz, jasniejszy blik od gory/lewej, ciemniej od dolu/prawej."""
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    d = np.minimum(np.minimum(yy, H - 1 - yy), np.minimum(xx, W - 1 - xx))
    lit = (np.minimum(yy, xx) <= np.minimum(H - 1 - yy, W - 1 - xx))
    col = np.where(lit[..., None], C.hexc('#d8b46a'), C.hexc('#9a7432'))
    col = col * (1 + 0.05 * C.fnoise(H, W, 4, seed + 7))[..., None]
    col = np.where((d < 1)[..., None], C.hexc('#2a1c0a'), col)
    A = (d < width).astype(np.float32)
    return np.dstack([np.clip(col / 255, 0, 1), A]).astype(np.float32)


# ------------------------------------------------------------------ elementy

def name_plate(w=400, h=48):
    """Tabliczka nazwy osady: mosiadz sredni (grawer ciemnym pismem), szesciokat, nity na koncach."""
    W, H = w * S, h * S
    pl = C.brass(W, H, 'hex', seed=17, level='plate')
    for ex in (H * 0.55, W - H * 0.55):
        pl = C.put_rivet(pl, ex, H / 2, max(8, int(H * 0.16)), 'brass')
    return C.contact(pl, 2, 3, 3, 0.45)


def dark_plate(w=240, h=52):
    """Ciemna tabliczka tytulu (QUESTS jak SKILLS): skora w mosieznej obwodce, jasne pismo #ead6a2 (3 wycinki)."""
    return C.framed_button(w * S, h * S, 'leather', seed=23, shape='hex', rim=6)


def frame_b(n=64, fw=10, seed=5):
    """Rama B obrazu (9 wycinkow, srodek przezroczysty): czarne zelazo z mosiezna listwa i guzami w rogach."""
    W = n * S
    img = C.frame_iron(W, W, fw * S, seed, brass_w=max(4, int(round(fw * S * 0.3))))
    B = 14 * S // 2 * 2
    for (x, y) in ((0, 0), (W - B, 0), (0, W - B), (W - B, W - B)):
        img = C.place(img, C.boss_pyramid(B - 4, 61 + x + y)[:B, :B], x, y)
    return img


def brass_frame(n=64, fw=6, seed=9):
    """Mosiezna ramka z pergaminem w srodku (okienko 'Quest Given By'): rant mosiadzu 6 j. z faza, pergamin p02."""
    W = n * S
    par = C.parchment(W, W, seed=31, wrap=True)
    out = C.rgba(par)
    yy, xx = np.mgrid[0:W, 0:W].astype(np.float32)
    d = np.minimum(np.minimum(yy, W - 1 - yy), np.minimum(xx, W - 1 - xx))
    ring = C.brass(W, W, 'rect', seed, level='hi', line=False)
    m = (d < fw * S).astype(np.float32)
    ring[..., 3] *= m
    # cien wewnetrzny pod rantem
    sh = np.exp(-np.clip(d - fw * S, 0, None) / 4.0) * (d >= fw * S) * 0.35
    out[..., :3] *= (1 - sh[..., None])
    return C.over(out, ring)


def rule(w=8, h=1, col=INK_DESC, a=0.6):
    return rgba_solid(w * S, h * S, col, a)


def diamond(n=12, col=INK_DESC):
    W = n * S
    c = W / 2
    A = C.mk(W, W, lambda d, s: d.polygon([(c * s, 1 * s), ((W - 1) * s, c * s), (c * s, (W - 1) * s), (1 * s, c * s)], fill=255))
    return C.rgba_col(C.hexc(col), A * 0.85)


def _state(img, state):
    if state == 'hover':
        return C.tone(img, 1.10)
    if state == 'pressed':
        return C.tone(img, 0.88)
    if state == 'disabled':
        return C.tone(C.desat(img, 0.85), 0.72)   # pelne krycie - jasny napis czytelny, bez przeswitu pergaminu
    return img


def wax_button(w, h, seed, recess=None):
    """Przycisk z czerwonego wosku (makieta B: Leave Kingdom, Propose): emalia/wosk w mosieznej obwodce, odcisk pieczeci z korona na lewym
    koncu; recess=(x0, x1) j. - ciemna wneka na koszt (skora, 1 j. mosiadzu, cien wewnetrzny)."""
    W, H = w * S, h * S
    img = C.framed_button(W, H, 'red', seed=seed, shape='oct', rim=6)
    img = C.desat(img, 0.10)
    img = C.tone(img, 0.94)
    D = int(H * 1.0) // 2 * 2
    seal = C.wax_seal(D, seed + 7, pal='wax2', blank=False)
    img = C.place(img, seal, int(2 * S), (H - D) // 2)
    if recess:
        x0, x1 = int(recess[0] * S), int(recess[1] * S)
        y0, y1 = int(8 * S), H - int(8 * S)
        rw, rh = x1 - x0, y1 - y0
        col = C.leather_flat(rh, rw, seed=seed + 11, base='#2a1a10', grad=False)
        well = C.rgba(col)
        yy, xx = np.mgrid[0:rh, 0:rw].astype(np.float32)
        ish = (np.exp(-yy / (3 * S)) * 0.55 + np.exp(-xx / (3 * S)) * 0.25)
        well[..., :3] *= (1 - np.clip(ish, 0, 0.7)[..., None])
        well = C.over(well, thin_rim(rw, rh, 1 * S + 1, seed + 13))
        img = C.place(img, well, x0, y0)
    return img


def btn_kill(state='normal', w=260, h=52):
    """Przycisk niszczacy (Leave Kingdom): czerwony wosk z pieczecia (makieta B), nie jaskrawa czerwien gry; nieaktywny - szary wosk."""
    return _state(wax_button(w, h, 71), state)


def btn_prop(state='normal', w=300, h=48):
    """Propose (lenna): czerwony wosk z pieczecia i ciemna wneka kosztu po prawej (x 214..286 j.)."""
    return _state(wax_button(w, h, 81, recess=(214, 286)), state)


def btn_dark(state='normal', w=240, h=52):
    """Przycisk B na ciemnej skorze gory ekranu (Storyline Wars): skora w mosieznej obwodce, mosiezny medalion na lewym koncu (3 wycinki)."""
    W, H = w * S, h * S
    img = C.framed_button(W, H, 'leather', seed=91, shape='oct', rim=6)
    D = int(H * 0.64)
    cx, cy = 6 * S + H * 0.42, H / 2
    img = C.put_rivet(img, cx, cy, D, 'brass')
    # medalion: mosiezny pierscien z ciemna wneka i guzem w srodku (nie gola kropla)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    rr = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
    hole = np.clip(D * 0.31 - rr + 0.5, 0, 1)
    well = C.rgba_col(C.hexc('#24160c'), hole)
    img = C.over(img, well)
    sh = np.clip(D * 0.31 - rr, 0, None) * hole
    img[..., :3] *= (1 - 0.35 * np.exp(-sh / (2 * S)) * hole)[..., None]
    img = C.put_rivet(img, cx, cy, D * 0.34, 'brass')
    if state == 'hover':
        img = C.tone(img, 1.18)
    elif state == 'pressed':
        img = C.tone(img, 0.88)
    elif state == 'disabled':
        img = C.tone(C.desat(img, 0.6), 0.8)
    return img


def list_frame(n=64, fw=8, seed=13):
    """Rama lewej listy zakladki (9 wycinkow, srodek przezroczysty): zelazo z cienka listwa mosiezna i guzami w rogach."""
    W = n * S
    img = C.frame_iron(W, W, fw * S, seed, brass_w=2 * S)
    B = 10 * S // 2 * 2
    for (x, y) in ((0, 0), (W - B, 0), (0, W - B), (W - B, W - B)):
        img = C.place(img, C.boss_pyramid(B - 2, 71 + x + y)[:B, :B], x, y)
    return img


def hdr_strip(w=200, h=40):
    """Listwa skory pod naglowkami kolumn listy: ciemna skora, obwodka 2 j. mosiadzu (3 wycinki 16 px)."""
    W, H = w * S, h * S
    col = C.leather_flat(H, W, seed=171, base='#3a2416')
    out = C.rgba(col)
    return C.over(out, thin_rim(W, H, 2 * S, 173))


def eng_crest(w=200, h=240):
    """Grawer atramentem (puste pole karty zadania): tarcza z dwoma skrzyzowanymi mieczami i korona nad nia, kreska + szrafura; alfa w kodzie."""
    W, H = w * S, h * S
    U = W / 100.0   # jednostka rysunku: 1/100 szerokosci

    def shield(d, s):
        u = U * s
        pts = [(22, 52), (78, 52), (78, 84), (70, 104), (50, 116), (30, 104), (22, 84)]
        d.polygon([(x * u, y * u) for x, y in pts], fill=255)

    def crown(d, s):
        u = U * s
        d.polygon([(28 * u, 46 * u), (28 * u, 28 * u), (37 * u, 36 * u), (44 * u, 20 * u), (50 * u, 32 * u), (56 * u, 20 * u),
                   (63 * u, 36 * u), (72 * u, 28 * u), (72 * u, 46 * u)], fill=255)

    def swords(d, s):
        u = U * s
        lw = int(2.6 * u)
        for (a, b) in (((8, 40), (92, 112)), ((92, 40), (8, 112))):
            d.line([(a[0] * u, a[1] * u), (b[0] * u, b[1] * u)], fill=255, width=lw)
        # jelce
        d.line([(14 * u, 108 * u), (24 * u, 98 * u)], fill=255, width=lw)
        d.line([(86 * u, 108 * u), (76 * u, 98 * u)], fill=255, width=lw)
    Sh = C.mk(W, H, shield)
    Cr = C.mk(W, H, crown)
    Sw = C.mk(W, H, swords)
    edge = np.clip(Sh - C.erode(Sh, 7), 0, 1)
    inner = np.clip(C.erode(Sh, 15) - C.erode(Sh, 17), 0, 1)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    hatch = ((((xx - yy) / S) % 6) < 1.4).astype(np.float32)
    half = (xx > W * 0.5).astype(np.float32)
    shield_ink = np.clip(edge + inner * 0.8 + C.erode(Sh, 19) * hatch * half * 0.7, 0, 1)
    sw = np.clip(Sw * (1 - C.dilate(Sh, 3)), 0, 1)
    cr_edge = np.clip(Cr - C.erode(Cr, 5), 0, 1) + C.erode(Cr, 5) * hatch * 0.6
    A = np.clip(np.maximum(np.maximum(shield_ink, sw), cr_edge), 0, 1)
    return C.rgba_col(C.hexc(INK), A)


def tab(state='normal', w=150, h=44):
    """Zakladka 44 j.: nieaktywna - ciemna skora z cienka obwodka mosiadzu (jasny napis); najechana - jasniejsza; aktywna - jasny mosiadz
    (ciemny napis) z trojkatem 12 j. pod spodem (obrazek 56 j., kod daje warstwie ExtendBottom 12)."""
    W, H = w * S, h * S
    if state == 'selected':
        body = C.brass(W, H, 'rect', seed=33, level='text', line=False)
        tri_h = 12 * S
        out = np.zeros((H + tri_h, W, 4), np.float32)
        out[:H] = body
        cx = W / 2
        A = C.mk(W, H + tri_h, lambda d, s: d.polygon([((cx - 14 * S) * s, (H - 2) * s), ((cx + 14 * S) * s, (H - 2) * s),
                                                        (cx * s, (H + tri_h - 2) * s)], fill=255))
        tri = C.brass(W, H + tri_h, 'rect', seed=35, level='hi', line=False)
        tri[..., 3] = A
        out = C.over(out, tri)
        return out
    col = C.leather_flat(H, W, seed=41)
    out = C.rgba(col)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    d = np.minimum(np.minimum(yy, H - 1 - yy), np.minimum(xx, W - 1 - xx))
    out = C.over(out, thin_rim(W, H, 2 * S, 37))
    if state == 'hover':
        out = C.tone(out, 1.22)
    return out


def bar_frame(w=400, h=65):
    """Rama paska poparcia (zamiast SPKingdom\\progress_bar_frame 400x65): zelazna listwa z kanalem 350 x 21 j. (x 25..375, y 22..43)
    i mosieznym brzegiem kanalu; poza rama przezroczyste."""
    W, H = w * S, h * S
    out = np.zeros((H, W, 4), np.float32)
    x0, y0, x1, y1 = 12 * S, 14 * S, W - 12 * S, H - 14 * S
    plate = C.iron_plate(x1 - x0, y1 - y0, 'oct', seed=81, bw=4, c=8 * S)
    out = C.place(out, plate, x0, y0)
    cx0, cy0, cx1, cy1 = 24 * S, 21 * S, W - 24 * S, H - 21 * S
    lip = C.brass(cx1 - cx0 + 4 * S, cy1 - cy0 + 4 * S, 'rect', seed=83, level='mid', line=False)
    out = C.place(out, lip, cx0 - 2 * S, cy0 - 2 * S)
    well = rgba_solid(cx1 - cx0, cy1 - cy0, '#1a120c', 1.0)
    out = C.place(out, well, cx0, cy0)
    # kanal przezroczysty dla wypelnienia (rysowane PRZED rama? nie - rama jest osobnym widzetem nad suwakiem): wneka ciemna 35%
    out[cy0:cy1, cx0:cx1, 3] = 0.35
    for ex in (x0 + 8 * S, x1 - 8 * S):
        out = C.put_rivet(out, ex, H / 2, 6 * S, 'brass')
    return C.contact(out, 2, 3, 3, 0.4)


def support_fill(w=350, h=65):
    """Wypelnienie paska poparcia: matowy wosk (lewo) -> ochra -> ziel (prawo) w pasie y 22..43 j., faktura, bez polysku."""
    W, H = w * S, h * S
    out = np.zeros((H, W, 4), np.float32)
    y0, y1 = 22 * S, 43 * S
    t = np.linspace(0, 1, W, dtype=np.float32)[None, :, None]
    a, b, c = C.hexc(WAX_M), C.hexc(OCHRE_M), C.hexc(GREEN_M)
    col = np.where(t < 0.5, a * (1 - t * 2) + b * (t * 2), b * (1 - (t - 0.5) * 2) + c * ((t - 0.5) * 2))
    col = np.broadcast_to(col, (y1 - y0, W, 3)).copy()
    n = 1 + 0.06 * C.fnoise(y1 - y0, W, 3 * S, 91) + 0.03 * C.fnoise(y1 - y0, W, 0.8, 92)
    col = col * n[..., None]
    yy = np.mgrid[0:y1 - y0, 0:W][0].astype(np.float32) / (y1 - y0)
    col = col * (0.82 + 0.22 * np.sin(yy * math.pi))[..., None]
    out[y0:y1, :, :3] = np.clip(col / 255, 0, 1)
    out[y0:y1, :, 3] = 1.0
    return out


def stone(kind='full', n=32):
    """Kamien paska postepu zadania: pelny - wosk/ochra matowa w zelaznej oprawie; pusty - ciemna wneka zelaza."""
    W = n * S
    sdf = C.sdf_poly(W, W, C.plate_pts(W, W, 'oct', W * 0.22))
    base = C.iron_plate(W, W, 'oct', seed=101, bw=3, c=W * 0.22, sdf=sdf)
    d = sdf[0]
    inner = np.clip(d - 4 * S + 0.5, 0, 1)
    if kind == 'full':
        yy = np.mgrid[0:W, 0:W][0].astype(np.float32) / W
        col = C.hexc(OCHRE_M) * (1 - yy[..., None]) + C.hexc(WAX_M) * yy[..., None]
        col = col * (1 + 0.06 * C.fnoise(W, W, 2 * S, 103))[..., None]
        fld = np.dstack([np.clip(col / 255, 0, 1), inner]).astype(np.float32)
    else:
        fld = np.dstack([np.broadcast_to(C.hexc('#17110c') / 255, (W, W, 3)), inner * 0.9]).astype(np.float32)
    out = C.over(base, fld)
    ish = np.exp(-np.clip(d - 4 * S, 0, None) / 2.5) * inner * 0.45
    out[..., :3] *= (1 - ish[..., None])
    return out


def prog_frame(n=48, fw=6):
    """Rama paska postepu zadania (9 wycinkow, srodek przezroczysty): zelazo z listwa mosiezna."""
    W = n * S
    return C.frame_iron(W, W, fw * S, 111, brass_w=2 * S)


def search_well(w=200, h=40):
    """Pole szukania: wglebiona ciemna skora, obwodka 1 j. mosiadzu, cien wewnetrzny u gory (3 wycinki 24 px)."""
    W, H = w * S, h * S
    col = C.leather_flat(H, W, seed=121, base='#2a1a10', grad=False)
    out = C.rgba(col)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    d = np.minimum(np.minimum(yy, H - 1 - yy), np.minimum(xx, W - 1 - xx))
    ish = (np.exp(-yy / (3 * S)) * 0.55 + np.exp(-xx / (3 * S)) * 0.25)
    out[..., :3] *= (1 - np.clip(ish, 0, 0.7)[..., None])
    return C.over(out, thin_rim(W, H, 1 * S + 1, 123))


def drop_b(state='normal', w=200, h=40):
    """Lista rozwijana B: skora w mosieznej obwodce 2 j., mosiezna strzalka w prawym wycinku (3 wycinki: lewy 24 px, prawy 64 px)."""
    W, H = w * S, h * S
    col = C.leather_flat(H, W, seed=131)
    out = C.rgba(col)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    d = np.minimum(np.minimum(yy, H - 1 - yy), np.minimum(xx, W - 1 - xx))
    out = C.over(out, thin_rim(W, H, 2 * S, 133))
    cx, cy = W - 16 * S, H / 2
    A = C.mk(W, H, lambda dr, s: dr.polygon([((cx - 6 * S) * s, (cy - 3 * S) * s), ((cx + 6 * S) * s, (cy - 3 * S) * s), (cx * s, (cy + 4 * S) * s)], fill=255))
    arrow = C.brass(W, H, 'rect', seed=135, level='hi', line=False)
    arrow[..., 3] = A
    out = C.over(out, arrow)
    if state == 'hover':
        out = C.tone(out, 1.18)
    return out


def chk_box(n=32):
    """299r4 (kryt-r3 R3-56: filtry byly czarnymi kwadratami): pole wyboru B - jasna wneka pergaminu (ciemniejsza niz arkusz o ok. 12%),
    obwodka atramentu 2 j. z blikiem mosiadzu od dolu, cien wewnetrzny od gory/lewej. W grze 20 j. (PNG 64 px - ostre w 4K)."""
    W = n * S
    yy, xx = np.mgrid[0:W, 0:W].astype(np.float32)
    base = C.hexc('#b89c66')[None, None] * (1 + 0.05 * C.fnoise(W, W, 3, 147))[..., None]
    d = np.minimum(np.minimum(yy, W - 1 - yy), np.minimum(xx, W - 1 - xx))
    rim = 2.0 * S
    # cien wewnetrzny od gory i lewej (wglebienie)
    # recenzja r4 (plaskie pole): cien wewnetrzny mocniejszy i szerszy (0.48, 4 j.)
    ish = np.clip(1 - (np.minimum(yy, xx) - rim) / (4.0 * S), 0, 1) * 0.48 * (d >= rim)
    col = base * (1 - ish[..., None])
    # obwodka: atrament, dolna/prawa krawedz z waskim blikiem mosiadzu
    lo = (np.maximum(yy, xx) >= W - 1 - rim) & (np.minimum(yy, xx) > 1)
    edge = np.where(lo[..., None], C.hexc('#8a6a32'), C.hexc('#2b1d12'))
    col = np.where((d < rim)[..., None], edge, col)
    col = np.where((d < 1)[..., None], C.hexc('#1a1008'), col)
    return C.rgba(col)


def chk_mark(n=32):
    """299r4 (R3-56): znacznik pola wyboru - ptaszek atramentem (na jasnej wnece; mosiadz byl nieczytelny)."""
    W = n * S
    pts = [(0.22, 0.52), (0.42, 0.72), (0.80, 0.26)]
    A = C.mk(W, W, lambda d, s: d.line([(x * W * s, y * W * s) for x, y in pts], fill=255, width=int(4.6 * S * s), joint='curve'))
    m = C.rgba_col(C.hexc('#24180c'), A.astype(np.float32) if A.dtype != np.float32 else A)
    return m


def cartouche_med():
    """299r4 (kryt-r3 R3-52: tytul krolestwa miedzy czerwonymi pieczeciami): kartusz tytulu B (wspolny 'cartouche' stylu 6, 300 x 68 j.) z
    MEDALIONAMI zamiast woskowych pieczeci - mosiezny pierscien (R 22.5 j., miesci sie miedzy pasami fazy) z wneka ciemnej skory (r 18 j.);
    w srodku medalionu kod gry kladzie herb krolestwa (26 x 30 j.). Srodek medalionu 27 j. od konca, konce 3 wycinkow 56 j.
    Poprawka recenzji r4: konce kartusza (strefa dawnych pieczeci) ODBUDOWANE z profilu srodka - kazdy piksel bierze kolor z kolumny srodka
    w odleglosci od obrysu osmiokata (pas fazy biegnie wzdluz obrysu, bez kopii pikseli wosku i bez poszarpanego obrysu kropli)."""
    from scipy import ndimage
    src = os.path.join(C.IMAGES, 'Ekrany624', C.STYLE_DIR)
    m = json.load(open(os.path.join(src, 'manifest.json'), encoding='utf-8'))
    e = m['images']['cartouche']['atlas']
    at = np.asarray(Image.open(os.path.join(src, m['atlas']['file'])).convert('RGBA')).astype(np.float32) / 255.0
    img = at[e['y']:e['y'] + e['h'], e['x']:e['x'] + e['w']].copy()
    H, W = img.shape[:2]
    cy = H / 2.0
    # odleglosc od obrysu (alfa, z ramka 1 px przezroczystosci) i kierunek do najblizszego obrysu
    A = np.pad(img[..., 3] > 0.5, 1)
    dist, ind = ndimage.distance_transform_edt(A, return_indices=True)
    dist = dist[1:-1, 1:-1]
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    dy = (ind[0][1:-1, 1:-1] - 1).astype(np.float32) - yy
    dx = (ind[1][1:-1, 1:-1] - 1).astype(np.float32) - xx
    nrm = np.maximum(np.hypot(dx, dy), 1e-3)
    tb = np.clip(dy / nrm * 0.5 + 0.5, 0, 1)   # 0 = obrys u gory (blik), 1 = u dolu (cien)
    # profil: kolumny srodka (x 200..399) - wiersz od gory = odleglosc, wiersz od dolu = H-1-odleglosc
    row = np.clip(np.round(dist - 1), 0, H // 2).astype(np.int32)
    colx = (200 + (xx.astype(np.int32) * 7 + 13) % 200)
    top = img[row, colx]
    bot = img[H - 1 - row, colx]
    reb = top * (1 - tb[..., None]) + bot * tb[..., None]
    reb[..., 3] = img[..., 3]
    # strefa przebudowy: konce 0..124 px (pieczec konczy sie na 109 px), przejscie 124..148 px
    ex = np.minimum(xx, W - 1 - xx)
    k = np.clip((148.0 - ex) / 24.0, 0, 1)[..., None]
    img = reb * k + img * (1 - k)
    for cx in (27.0 * S, W - 27.0 * S):
        R, r = 22.5 * S, 18.0 * S
        d, nx, ny = C.sdf_circle(W, H, cx, cy, R)
        ring = C.brass(W, H, 'rect', seed=211 + int(cx) % 7, level='hi', sdf=(d, nx, ny))
        img = C.over(img, C.contact(ring, 1, 2, 3, 0.45))
        d2, nx2, ny2 = C.sdf_circle(W, H, cx, cy, r)
        lea = C.leather_flat(H, W, seed=219, base='#3a2416', grad=False)
        A2 = np.clip(d2 + 0.5, 0, 1)
        # wneka: cien wewnetrzny od gory
        sh = np.clip(1 - (d2 / (5.0 * S)), 0, 1) * np.clip(-ny2 * 0.6 + 0.5, 0, 1) * 0.55
        lcol = lea * (1 - sh[..., None]) if lea.ndim == 3 and lea.shape[2] == 3 else lea
        inner = C.rgba(lcol if lcol.max() > 1.5 else lcol * 255.0, A2)
        img = C.over(img, inner)
        # cienka ciemna krawedz wneki
        edge = C.band01(d2, 0, 1.2 * S)
        img = C.over(img, C.rgba_col(C.hexc('#1e1208'), (edge * 0.8).astype(np.float32)))
    return img


def castle_tile(n=80):
    """Kafel osady bez obrazka gry (encyklopedia, osady rodu ROT): drzeworyt zamku atramentem na pergaminie."""
    W = n * S
    par = C.parchment(W, W, seed=151, wrap=True)
    out = C.rgba(par)

    def fn(d, s):
        u = W * s / 100.0
        R = lambda x0, y0, x1, y1: d.rectangle([x0 * u, y0 * u, x1 * u, y1 * u], fill=255)
        R(14, 52, 86, 86)                       # mur
        R(10, 34, 28, 86); R(72, 34, 90, 86)    # wieze boczne
        R(38, 22, 62, 86)                       # donzon
        for x in (10, 16, 22):
            R(x, 28, x + 4, 34)
        for x in (72, 78, 84):
            R(x, 28, x + 4, 34)
        for x in (38, 44, 50, 56):
            R(x, 16, x + 4, 22)
        for x in (30, 66):
            R(x - 2, 46, x + 2, 52)
        d.polygon([(46 * u, 22 * u), (50 * u, 6 * u), (54 * u, 22 * u)], fill=255)
    A = C.mk(W, W, fn)

    def gate(d, s):
        u = W * s / 100.0
        d.rectangle([44 * u, 66 * u, 56 * u, 86 * u], fill=255)
        d.ellipse([44 * u, 60 * u, 56 * u, 72 * u], fill=255)
        for y in (40, 50):
            d.rectangle([16 * u, y * u, 20 * u, (y + 6) * u], fill=255)
            d.rectangle([80 * u, y * u, 84 * u, (y + 6) * u], fill=255)
        d.rectangle([48 * u, 32 * u, 52 * u, 40 * u], fill=255)
    G = C.mk(W, W, gate)
    body = np.clip(A - G, 0, 1)
    # kreskowanie (drzeworyt): ukosne linie w cieniu prawej strony
    yy, xx = np.mgrid[0:W, 0:W].astype(np.float32)
    hatch = ((((xx + yy) / S) % 5) < 1.6).astype(np.float32)
    shade = body * np.where(xx > W * 0.5, 1.0, 0.45)
    ink = np.clip(body * 0.55 + shade * hatch * 0.45, 0, 1)
    edge = np.clip(body - C.erode(body, 3), 0, 1)
    ink = np.clip(ink + edge * 0.6, 0, 1) * 0.9
    out = C.over(out, C.rgba_col(C.hexc(INK), ink))
    gl = np.clip(C.gblur((np.minimum(np.minimum(yy, W - 1 - yy), np.minimum(xx, W - 1 - xx)) < 3 * S).astype(np.float32), 2), 0, 1)
    out[..., :3] *= (1 - 0.35 * gl[..., None])
    return out


def footer(w=200, h=48):
    """Stopka encyklopedii (Previous/Next): ciemniejszy pergamin z linia 1 j. atramentu i romb na srodku gornej krawedzi (3 wycinki 24 px)."""
    W, H = w * S, h * S
    par = C.parchment(W, H, seed=161, wrap=True)
    out = C.rgba(par * 0.90)
    yy = np.mgrid[0:H, 0:W][0].astype(np.float32)
    out[..., :3] *= (0.96 + 0.04 * yy / H)[..., None]
    out[:S, :, :3] = C.hexc(INK_DESC) / 255
    out[S:2 * S, :, :3] *= 0.8
    return out


# ------------------------------------------------------------------ atlas i manifest

def build():
    items = [
        # klucz, obrazek, game_w, game_h, nine_slice (px) albo None, opis
        ('name_plate', name_plate(), 400, 48, None, 'tabliczka nazwy osady (mosiadz, grawer ciemnym pismem)'),
        ('dark_plate', dark_plate(), 240, 52, {'left': 44, 'right': 44}, 'ciemna tabliczka tytulu ekranu (jasne pismo), 3 wycinki'),
        ('frame_b', frame_b(), 64, 64, {'left': 28, 'right': 28, 'top': 28, 'bottom': 28}, 'rama B obrazu osady (srodek przezroczysty)'),
        ('brass_frame', brass_frame(), 64, 64, {'left': 20, 'right': 20, 'top': 20, 'bottom': 20}, 'mosiezna ramka z pergaminem (okienko zleceniodawcy)'),
        ('rule', rule(), 8, 1, None, 'linia 1 j. atramentu (sekcje, wiersze)'),
        ('diamond', diamond(), 12, 12, None, 'romb naglowka sekcji'),
        ('btn_kill', btn_kill('normal'), 260, 52, {'left': 112, 'right': 40}, 'przycisk niszczacy: czerwony wosk z pieczecia (makieta B)'),
        ('btn_kill_h', btn_kill('hover'), 260, 52, {'left': 112, 'right': 40}, 'przycisk niszczacy: najechany'),
        ('btn_kill_p', btn_kill('pressed'), 260, 52, {'left': 112, 'right': 40}, 'przycisk niszczacy: wcisniety'),
        ('btn_kill_d', btn_kill('disabled'), 260, 52, {'left': 112, 'right': 40}, 'przycisk niszczacy: nieaktywny (szary wosk)'),
        ('btn_prop', btn_prop('normal'), 300, 48, {'left': 104, 'right': 180}, 'Propose: czerwony wosk z pieczecia, wneka kosztu x 214..286 j.'),
        ('btn_prop_h', btn_prop('hover'), 300, 48, {'left': 104, 'right': 180}, 'Propose: najechany'),
        ('btn_prop_p', btn_prop('pressed'), 300, 48, {'left': 104, 'right': 180}, 'Propose: wcisniety'),
        ('btn_prop_d', btn_prop('disabled'), 300, 48, {'left': 104, 'right': 180}, 'Propose: nieaktywny (szary wosk)'),
        ('btn_dark', btn_dark('normal'), 240, 52, {'left': 76, 'right': 32}, 'przycisk B na skorze gory (Storyline Wars): medalion po lewej'),
        ('btn_dark_h', btn_dark('hover'), 240, 52, {'left': 76, 'right': 32}, 'przycisk B na skorze: najechany'),
        ('btn_dark_p', btn_dark('pressed'), 240, 52, {'left': 76, 'right': 32}, 'przycisk B na skorze: wcisniety'),
        ('btn_dark_d', btn_dark('disabled'), 240, 52, {'left': 76, 'right': 32}, 'przycisk B na skorze: nieaktywny'),
        ('list_frame', list_frame(), 64, 64, {'left': 24, 'right': 24, 'top': 24, 'bottom': 24}, 'rama lewej listy zakladki (srodek przezroczysty)'),
        ('hdr_strip', hdr_strip(), 200, 40, {'left': 16, 'right': 16, 'top': 8, 'bottom': 8}, 'listwa skory pod naglowkami kolumn listy'),
        ('eng_crest', eng_crest(), 200, 240, None, 'grawer atramentem: tarcza, miecze, korona (puste pole karty zadania)'),
        ('tab', tab('normal'), 150, 44, None, 'zakladka 44 j. nieaktywna (ciemna skora, jasny napis)'),
        ('tab_h', tab('hover'), 150, 44, None, 'zakladka najechana'),
        ('tab_s', tab('selected'), 150, 56, None, 'zakladka aktywna: jasny mosiadz + trojkat 12 j. pod spodem (ExtendBottom 12)'),
        ('bar_frame', bar_frame(), 400, 65, None, 'rama paska poparcia (kanal x 25..375, y 22..43)'),
        ('support_fill', support_fill(), 350, 65, None, 'wypelnienie paska poparcia: wosk -> ochra -> ziel, matowe'),
        ('stone_full', stone('full'), 32, 32, None, 'kamien paska postepu: osiagniety'),
        ('stone_empty', stone('empty'), 32, 32, None, 'kamien paska postepu: brak'),
        ('prog_frame', prog_frame(), 48, 48, {'left': 20, 'right': 20, 'top': 20, 'bottom': 20}, 'rama paska postepu zadania'),
        ('search_well', search_well(), 200, 40, {'left': 24, 'right': 24}, 'pole szukania: wglebiona skora, 1 j. mosiadzu'),
        ('drop_b', drop_b('normal'), 200, 40, {'left': 24, 'right': 64}, 'lista rozwijana B'),
        ('drop_b_h', drop_b('hover'), 200, 40, {'left': 24, 'right': 64}, 'lista rozwijana B: najechana'),
        ('chk_box', chk_box(), 32, 32, None, 'pole wyboru B: jasna wneka pergaminu, obwodka atramentu (299r4)'),
        ('chk_mark', chk_mark(), 32, 32, None, 'znacznik pola wyboru: ptaszek atramentem (299r4)'),
        ('cartouche_med', cartouche_med(), 300, 68, {'left': 112, 'right': 112}, 'kartusz tytulu krolestwa z medalionami herbu zamiast pieczeci (299r4)'),
        ('castle_tile', castle_tile(), 80, 80, None, 'kafel osady bez obrazka: drzeworyt zamku'),
        ('footer', footer(), 200, 48, {'left': 24, 'right': 24}, 'stopka 48 j. encyklopedii'),
    ]
    # polki: sortowanie po wysokosci, szerokosc atlasu 2048, odstep 4 px
    AW = 2048
    pad = 4
    order = sorted(items, key=lambda t: -t[1].shape[0])
    x = y = shelf = 0
    pos = {}
    for k, img, gw, gh, ns, desc in order:
        h, w = img.shape[:2]
        if x + w > AW:
            x = 0
            y += shelf + pad
            shelf = 0
        pos[k] = (x, y)
        x += w + pad
        shelf = max(shelf, h)
    AH = y + shelf
    AH = int(2 ** math.ceil(math.log2(max(AH, 1))))
    atlas = np.zeros((AH, AW, 4), np.float32)
    images = {}
    for k, img, gw, gh, ns, desc in items:
        px, py = pos[k]
        h, w = img.shape[:2]
        atlas[py:py + h, px:px + w] = img
        e = {'atlas': {'x': px, 'y': py, 'w': w, 'h': h}, 'game_w': gw, 'game_h': gh, 'desc': desc}
        if ns:
            e['nine_slice'] = ns
        images[k] = e
    os.makedirs(OUT, exist_ok=True)
    C.save_png(atlas, os.path.join(OUT, 'atlas.png'))
    m = {'version': 1, 'atlas': {'file': 'atlas.png', 'w': AW, 'h': AH}, 'images': images, 'colours': {}}
    with open(os.path.join(OUT, 'manifest.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(m, f, ensure_ascii=True, indent=1, sort_keys=True)
        f.write('\n')
    # kontrola (dysk C bywa, ze zeruje pliki): ponowny odczyt, niepuste wycinki
    chk = np.asarray(Image.open(os.path.join(OUT, 'atlas.png')).convert('RGBA'))
    bad = [k for k, e in images.items() if chk[e['atlas']['y']:e['atlas']['y'] + e['atlas']['h'], e['atlas']['x']:e['atlas']['x'] + e['atlas']['w'], 3].max() == 0]
    if bad:
        raise RuntimeError('puste wycinki atlasu: %s' % bad)
    print('krolestwo: %d obrazkow, atlas %dx%d, %d bajtow' % (len(images), AW, AH, os.path.getsize(os.path.join(OUT, 'atlas.png'))))
    return images


if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    build()
