# -*- coding: utf-8 -*-
# 299: karty w stylu B - Card5/6_leather_iron (card5_heraldic(_wolf), card5_heraldic_tall(_wolf), card5_tip_paper) i Raport618/6_leather_iron
# (raport618_heraldic(_wolf), raport618_scroll). Te same nazwy i wymiary co pliki stylu 1, te same polozenia elementow, na ktore licza prefaby
# (tools/raport618/rysuj_raport618.py): herb x 402..498 y 62..178 (szeroka), x 217..283 y 50..130 (waska), ozdobnik pod podtytulem top+98,
# kartusze przyciskow raportu y 868..912, x 255..435 i 465..645.
# Material: pergamin p02 (wyciszony 55%, srodek #c9aa74), rama czarnego zelaza z mosiezna listwa, kute naroza z nitami, mosiezny drazek pod herb
# gracza (herb rysuje gra), w wariancie _wolf - zelazna tarcza z mosieznym lbem wilka (nasz rysunek z rysuj_raport618.py, bez Heraldry Studio).
# 299r1: rysowane i ZAPISYWANE w 2 px/j. (ostre w 4K; prefab ma staly rozmiar w jednostkach, obrazek jest rozciagany - wymiar pliku nie zmienia
# ukladu), pergamin generowany w natywnej rozdzielczosci, rama mocniejsza z kutym guzem w rogu, zamiast proporcow - galezie czardrzewa (299r1b, bylo: mosiezny laur).
# Uruchom z korzenia repo: python -I tools/stylB/karty.py
import os, sys, math
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import stylB_core as C
import ekrany as E

OUT_CARD = os.path.join(C.IMAGES, 'Card5', C.STYLE_DIR)
OUT_REP = os.path.join(C.IMAGES, 'Raport618', C.STYLE_DIR)
S = 2
OUT_SCALE = 2.0   # 299r1: bylo 1,5 (rozmyte w 4K)
WOLF = [(0.02, 0.42), (0.10, 0.385), (0.20, 0.355), (0.31, 0.325), (0.38, 0.295), (0.44, 0.235), (0.50, 0.19), (0.555, 0.10), (0.60, 0.00),
        (0.655, 0.09), (0.70, 0.20), (0.79, 0.29), (0.86, 0.43), (0.91, 0.60), (1.00, 0.80), (0.89, 0.775), (0.95, 0.93), (0.82, 0.86),
        (0.84, 1.00), (0.72, 0.90), (0.67, 1.00), (0.60, 0.885), (0.535, 0.975), (0.48, 0.84), (0.40, 0.71), (0.33, 0.615), (0.22, 0.585),
        (0.10, 0.565), (0.075, 0.545), (0.16, 0.525), (0.31, 0.485), (0.17, 0.47), (0.06, 0.47), (0.025, 0.455)]


def u(v):
    return v * S


def poly_mask(W, H, pts):
    return C.mk(W, H, lambda d, s: d.polygon([(x * s, y * s) for x, y in pts], fill=255))


def shield_outline(cx, top, w, h):
    pts = [(cx - w / 2, top), (cx + w / 2, top)]
    hw = w / 2
    for i in range(1, 21):
        t = i / 20
        pts.append((cx + hw * (1 - t ** 2.0) ** 0.9 if t < 1 else cx, top + h * 0.45 + (h * 0.55) * t))
    for i in range(19, 0, -1):
        t = i / 20
        pts.append((cx - hw * (1 - t ** 2.0) ** 0.9, top + h * 0.45 + (h * 0.55) * t))
    return pts


def card_base(UW, UH, x0, y0, x1, y1, seed, fw=14, corner=60, shadow=(6, 9, 9)):
    """Arkusz B na przezroczystym plotnie UW x UH j. (rysowany 2x): pergamin, rama zelazo+mosiadz, kute naroza, cien."""
    W, H = u(UW), u(UH)
    w, h = u(x1 - x0), u(y1 - y0)
    col = C.parchment(w, h, seed)
    col = C.sheet_edge(col, u(fw), burn=0.18, seed=seed, vig=0.26)
    sheet = C.rgba(col)
    sheet = C.over(sheet, C.frame_iron(w, h, u(fw), seed, brass_w=max(4, int(round(u(fw) * 0.25)))))
    D = u(corner)
    for wh, (x, y) in (('tl', (0, 0)), ('tr', (w - D, 0)), ('bl', (0, h - D)), ('br', (w - D, h - D))):
        sheet = C.place(sheet, C.corner_plate(D, seed=seed + len(wh), which=wh, rivets=2), x, y)
    Bs = int(round(D * 0.55))   # 299r2b: guz zelazny z mosieznym rantem i piramidka (makieta B), ramiona okucia wystaja spod guza
    for (x, y) in ((1, 1), (w - Bs - 1, 1), (1, h - Bs - 1), (w - Bs - 1, h - Bs - 1)):
        sheet = C.place(sheet, C.boss_pyramid(Bs, seed + x % 7 + y % 5), x, y)
    out = np.zeros((H, W, 4), np.float32)
    A = np.zeros((H, W), np.float32)
    A[u(y0):u(y0) + h, u(x0):u(x0) + w] = 1
    dx, dy, r = shadow
    sh = C.gblur(C.shift(A, u(dx), u(dy)), u(r)) * 0.6
    out = C.over(out, C.rgba_col(C.hexc('#0a0604'), sh))
    out = C.place(out, sheet, u(x0), u(y0))
    return out


def divider(out, cx, cy, half):
    ln = E.line_rule(u(half * 2), u(12), diamond_x=u(half), fade=True)
    return C.place(out, ln, int(u(cx) - u(half)), int(u(cy) - u(6)))


def rod(out, cx, y, x0, x1, apex_y):
    """Mosiezny drazek z galkami i dwa mosiezne lancuszki do zaczepu (pod nim gra rysuje herb gracza)."""
    L = u(x1 - x0)
    bar = C.brass(L, u(8), 'rect', 71, line=False)
    bar = C.contact(bar, 1, 2, 2, 0.5)
    out = C.place(out, bar, u(x0), u(y) - u(4))
    for sx in (x0, x1):
        out = C.place(out, E.boss(u(13), 72, 'iron'), int(u(sx) - u(6.5)), int(u(y) - u(6.5)))
    # lancuszki: ogniwa co 5 j.
    for (ax, bx) in ((x0 + 8, cx - 2), (x1 - 8, cx + 2)):
        n = 9
        for i in range(n + 1):
            t = i / n
            px, py = ax + (bx - ax) * t, y + (apex_y - y) * t
            out = C.put_rivet(out, u(px), u(py), u(3.2), 'brass')
    out = C.put_rivet(out, u(cx), u(apex_y - 2), u(6), 'brass')
    return out


def cartouche(out, x0, y0, x1, y1, seed=77):
    """299r2b (recenzja M3: po usunieciu wienca karta bez kartusza - sam drazek): tlo herbu gry - ciemna skora w mosieznej obwodce
    (osmiokat jak tabliczki B), troche wieksza niz pole herbu (Card5: 66 x 80 j. od y 50 waskiej karty; obozowa 96 x 116 od y 68),
    z cieniem na pergaminie. Gora pod drazkiem (drazek rysowany pozniej)."""
    w, h = u(x1 - x0), u(y1 - y0)
    pl = E.leather_plate(w, h, 'normal', seed, shape='oct', rim=u(3.5), rivets=False)
    pl = C.contact(pl, 3, 5, 6, 0.55)
    return C.place(out, pl, u(x0), u(y0))


def wolf_shield(out, cx, top, w, h, seed=81):
    W, H = out.shape[1], out.shape[0]
    pts = [(u(x), u(y)) for x, y in shield_outline(cx, top, w, h)]
    A = poly_mask(W, H, pts)
    d = C.edge_dist(A, u(8))
    iron = C.iron_fill(H, W, seed, vertical=True)
    b = C.gblur(A, 3.0)
    gy, gx = np.gradient(b)
    g = np.sqrt(gx * gx + gy * gy) + 1e-6
    l = C.gblur(C.litf(-gx / g, -gy / g) * (g > 1e-3), 2.0)
    rim = (d < u(4)).astype(np.float32)
    bs = C.brass_surface(H, W, seed)
    bs = np.where((l > 0)[..., None], C.mixc(bs, '#f0d898', np.clip(l, 0, 1) * 0.5), C.mixc(bs, '#3a2810', np.clip(-l, 0, 1) * 0.7))
    col = np.where(rim[..., None] > 0, bs, C.iron_grade(iron))
    sh = C.rgba(col, A)
    s = w * 0.78
    x = cx - s / 2
    y = top + h * 0.12
    wp = [(u(x + px * s), u(y + py * s)) for px, py in WOLF]
    wm = poly_mask(W, H, wp) * C.erode(A, 5)
    wolf = C.relief_from_alpha(wm, 'brass', seed=seed)
    sh = C.over(sh, wolf)
    sh = C.contact(sh, 2, 4, 4, 0.55)
    return C.over(out, sh)


def pennants(out, cx, y_base, y_top, spread, length, hgt):
    """Dwa proporce (karmazyn, granat) na drzewcach skrzyzowanych za herbem (skos, nie V - recenzja 299), sukno z faldami w swietle,
    cien na pergaminie, mosiezne grociki i obszycie. Skrzyzowanie lezy pod herbem (herb gracza rysuje gra, wilk - nasz)."""
    W, H = out.shape[1], out.shape[0]
    for sx, colr in ((-1, ('#8a2219', '#4e0e0a')), (1, ('#2e3e5e', '#18223a'))):
        ax, ay = cx - sx * spread * 0.40, y_base
        bx, by = cx + sx * spread, y_top
        dx, dy = bx - ax, by - ay
        ln = math.hypot(dx, dy)
        nx, ny = -dy / ln, dx / ln
        pw = 3.2
        pole = [(ax + nx * pw, ay + ny * pw), (bx + nx * pw, by + ny * pw), (bx - nx * pw, by - ny * pw), (ax - nx * pw, ay - ny * pw)]
        pm = poly_mask(W, H, [(u(x), u(y)) for x, y in pole])
        pole_col = C.iron_fill(H, W, 9, vertical=False) * 1.1
        out = C.over(out, C.contact(C.rgba(C.iron_grade(pole_col), pm), u(2), u(3), u(3), 0.55))
        # grot drzewca (mosiadz) za proporcem
        tip = [(bx + dx / ln * 2, by + dy / ln * 2), (bx + dx / ln * 14 + nx * 4.5, by + dy / ln * 14 + ny * 4.5),
               (bx + dx / ln * 24, by + dy / ln * 24), (bx + dx / ln * 14 - nx * 4.5, by + dy / ln * 14 - ny * 4.5)]
        tm = poly_mask(W, H, [(u(x), u(y)) for x, y in tip])
        out = C.over(out, C.contact(C.rgba(C.brass_surface(H, W, 12) * 1.1, tm), u(1), u(2), u(2), 0.5))
        upper, lower = [], []
        top0 = (bx - dx / ln * 10, by - dy / ln * 10)
        for i in range(31):
            t = i / 30
            wv = math.sin(t * math.pi * 2.0 + 0.3) * 8 * t
            x_ = top0[0] + sx * length * t
            upper.append((x_, top0[1] + wv + 8 * t))
            lower.append((x_, top0[1] + wv + 8 * t + hgt * (1 - 0.45 * t)))
        mid = (upper[-1][0] - sx * 20, (upper[-1][1] + lower[-1][1]) / 2)
        outline = upper + [mid] + lower[::-1]
        m = poly_mask(W, H, [(u(x), u(y)) for x, y in outline])
        yy = np.mgrid[0:H, 0:W][0].astype(np.float32)
        xx = np.mgrid[0:H, 0:W][1].astype(np.float32)
        tt = np.clip((xx - u(top0[0])) * sx / u(length), 0, 1)
        # faldy: swiatlo z pochodnej fali (lewa-gora), glebsze cienie w dolinach, ciemniejszy dolny brzeg i koniec
        fold = 1 + 0.38 * np.cos(tt * math.pi * 2.0 + 0.3) * np.clip(tt * 3, 0, 1)
        vy = np.clip((yy - u(top0[1])) / u(hgt + 16), 0, 1)
        shade_ = fold * (1.08 - 0.30 * vy) * (1 - 0.25 * tt)
        cloth = (C.hexc(colr[0]) * shade_[..., None]) * (1 + 0.05 * C.fnoise(H, W, 1.2, 5))[..., None]
        cl = C.rgba(cloth, m)
        edge = np.clip(m - C.erode(m, 5), 0, 1)
        cl = C.over(cl, C.rgba_col(C.hexc(colr[1]), edge * 0.85))
        hem = np.clip(C.erode(m, 5) - C.erode(m, 9), 0, 1) * np.clip(1 - tt * 4, 0, 1)
        cl = C.over(cl, C.rgba(C.brass_surface(H, W, 14), hem * 0.9))
        sh = C.gblur(C.shift(m, u(5), u(7)), u(5)) * (1 - m) * 0.45
        out = C.over(out, C.rgba_col(C.hexc('#1a0e06'), sh))
        out = C.over(out, C.contact(cl, 1, 2, 2, 0.35))
    return out


def laurel(out, cx, cy, R, side, seed=91, a0=168.0, a1=52.0, n=7):
    """299r1 (M3): mosiezna galazka laurowa wokol herbu (zamiast generycznych proporcow): lodyga po luku R j. od srodka herbu (cx, cy),
    od kata a0 (dol) do a1 (gora, 0 = pion), liscie parami, malejace ku koncowi. Relief mosiadzu + cien na pergaminie. side -1 lewa, 1 prawa."""
    W, H = out.shape[1], out.shape[0]

    def P(t):
        th = math.radians(a0 + (a1 - a0) * t)
        return cx + side * R * math.sin(th), cy - R * math.cos(th)

    def fn(d, s_):
        pts = [P(i / 40) for i in range(41)]
        d.line([(u(x) * s_, u(y) * s_) for x, y in pts], fill=255, width=max(1, int(round(u(2.2) * s_))))
        for i in range(n):
            t = 0.10 + 0.86 * i / max(1, n - 1)
            x, y = P(t)
            x2, y2 = P(min(1.0, t + 0.01))
            ang = math.atan2(y2 - y, x2 - x)
            L = R * (0.30 - 0.12 * t)
            Wd = L * 0.30
            for sg in (-1, 1):
                a = ang + sg * math.radians(38)
                ox, oy = x + math.cos(a) * L * 0.5, y + math.sin(a) * L * 0.5
                poly = []
                for k in range(24):
                    q = 2 * math.pi * k / 24
                    ex, ey = math.cos(q) * L * 0.5, math.sin(q) * Wd * 0.5 * (1 - 0.35 * math.cos(q))
                    poly.append((u(ox + ex * math.cos(a) - ey * math.sin(a)) * s_, u(oy + ex * math.sin(a) + ey * math.cos(a)) * s_))
                d.polygon(poly, fill=255)
        xe, ye = P(1.0)
        d.ellipse([(u(xe) - u(3)) * s_, (u(ye) - u(3)) * s_, (u(xe) + u(3)) * s_, (u(ye) + u(3)) * s_], fill=255)
    m = C.mk(W, H, fn)
    br = C.relief_from_alpha(m, 'brass', seed=seed)
    br[..., :3] *= 0.86   # mosiadz przygaszony (ozdoba, nie akcent)
    sh = C.gblur(C.shift(m, u(2), u(3)), u(2.5)) * (1 - m) * 0.45
    out = C.over(out, C.rgba_col(C.hexc('#1a0e06'), sh))
    return C.over(out, br)


def weirwood(out, cx, cy, R, side, seed=91, a0=172.0, a1=62.0, n=6):
    """299r1b (M3, recenzja: laur = rzymski, nie GoT): galaz czardrzewa wokol herbu - koscianobiala, sekata kora z ciemnymi slojami
    i czerwone liscie o 5 klapach (jak drzewo serca bogow Polnocy). Galaz po luku R j. od srodka herbu (cx, cy), od a0 (dol) do a1 (gora),
    gruba u nasady, cienka na koncu; liscie na krotkich galazkach naprzemian, malejace ku koncowi. side -1 lewa, 1 prawa."""
    W, H = out.shape[1], out.shape[0]
    r = np.random.default_rng(seed)

    def P(t):
        th = math.radians(a0 + (a1 - a0) * t)
        rr = R * (1 + 0.035 * math.sin(t * 9.0 + seed))   # lekko krecona
        return cx + side * rr * math.sin(th), cy - rr * math.cos(th)

    twigs, leaves = [], []
    for i in range(n):
        t = 0.14 + 0.80 * i / max(1, n - 1)
        x, y = P(t)
        x2, y2 = P(min(1.0, t + 0.01))
        ang = math.atan2(y2 - y, x2 - x)
        sg = 1 if i % 2 == 0 else -1
        a = ang + sg * math.radians(48 + r.uniform(-8, 8))
        tl = R * (0.13 - 0.04 * t)
        ex, ey = x + math.cos(a) * tl, y + math.sin(a) * tl
        twigs.append(((x, y), (ex, ey), 2.2 - 0.8 * t))
        leaves.append((ex + math.cos(a) * R * 0.08, ey + math.sin(a) * R * 0.08, R * (0.19 - 0.06 * t), a + r.uniform(-0.3, 0.3)))
    xe, ye = P(1.0)
    leaves.append((xe, ye, R * 0.10, math.atan2(ye - P(0.97)[1], xe - P(0.97)[0])))

    def fn_b(d, s_):
        pts = [P(i / 48) for i in range(49)]
        for i in range(48):
            t = i / 48
            wd = 6.0 - 4.2 * t
            d.line([(u(pts[i][0]) * s_, u(pts[i][1]) * s_), (u(pts[i + 1][0]) * s_, u(pts[i + 1][1]) * s_)], fill=255,
                   width=max(1, int(round(u(wd) * s_))))
            q = u(wd) * s_ / 2
            d.ellipse([u(pts[i][0]) * s_ - q, u(pts[i][1]) * s_ - q, u(pts[i][0]) * s_ + q, u(pts[i][1]) * s_ + q], fill=255)
        for (a_, b_, wd) in twigs:
            d.line([(u(a_[0]) * s_, u(a_[1]) * s_), (u(b_[0]) * s_, u(b_[1]) * s_)], fill=255, width=max(1, int(round(u(wd) * s_))))

    def fn_l(d, s_):
        for (lx, ly, L, a) in leaves:
            poly = []
            for k in range(60):
                q = 2 * math.pi * k / 60
                # 5 klap z ostrymi koncami (klon/czardrzewo), dolna klapa krotsza
                z = 2.5 * q / math.pi
                lobe = 1 - 2 * abs(z - round(z))   # ostry szczyt klapy, prosty brzeg (lisc klonu)
                rad = L * (0.48 + 0.52 * lobe ** 1.6) * (1 - 0.30 * max(0.0, math.cos(q - math.pi)) ** 3)
                px, py = math.cos(q) * rad, math.sin(q) * rad
                poly.append((u(lx + px * math.cos(a + math.pi / 2) - py * math.sin(a + math.pi / 2)) * s_,
                             u(ly + px * math.sin(a + math.pi / 2) + py * math.cos(a + math.pi / 2)) * s_))
            d.polygon(poly, fill=255)
    mb = C.mk(W, H, fn_b)
    ml = C.mk(W, H, fn_l)
    # kora: koscianobiala, sloje wzdluz galezi (szum wydluzony), sinawe cienie, ciemne seki
    hb = C.gblur(mb, u(1.6))
    gy, gx = np.gradient(hb)
    g = np.sqrt(gx * gx + gy * gy) + 1e-6
    lit = C.litf(-gx / g, -gy / g) * np.clip(g * u(3), 0, 1)
    bark = C.hexc('#d9d2c2')[None, None] * np.ones((H, W, 1), np.float32)
    grain = C.fnoise(H, W, 0.8, seed + 1, 4.0) * 0.5 + C.fnoise(H, W, 4.0, seed + 2, 0.8) * 0.5
    bark = bark * (1 + 0.10 * grain)[..., None]
    bark = C.mixc(bark, '#8a8478', np.clip(-lit, 0, 1) * 0.65)
    bark = C.mixc(bark, '#f4efe4', np.clip(lit, 0, 1) * 0.45)
    knots = np.clip(C.fnoise(H, W, u(1.2), seed + 3) - 1.6, 0, 1)
    bark = C.mixc(bark, '#4a3a2a', knots * 0.8)
    edge = np.clip(mb - C.erode(mb, 3), 0, 1)
    bark = C.mixc(bark, '#3a3028', edge * 0.75)
    br = C.rgba(bark, mb)
    # liscie: karmazyn czardrzewa, jasniejsze od swiatla, ciemne zylki od srodka do klap, ciemny brzeg
    hl = C.gblur(ml, u(1.2))
    gy, gx = np.gradient(hl)
    g = np.sqrt(gx * gx + gy * gy) + 1e-6
    lit2 = C.litf(-gx / g, -gy / g) * np.clip(g * u(3), 0, 1)
    leaf = C.hexc('#9e1a12')[None, None] * (1 + 0.10 * C.fnoise(H, W, 1.5, seed + 4))[..., None]
    leaf = C.mixc(leaf, '#d0402a', np.clip(lit2, 0, 1) * 0.55)
    leaf = C.mixc(leaf, '#3e0806', np.clip(-lit2, 0, 1) * 0.6)
    vm = C.mk(W, H, lambda d, s_: [d.line([(u(lx) * s_, u(ly) * s_), (u(lx + math.cos(a + math.pi / 2 + 2 * math.pi * k / 5) * L * 0.8) * s_,
                                                                       u(ly + math.sin(a + math.pi / 2 + 2 * math.pi * k / 5) * L * 0.8) * s_)],
                                          fill=255, width=max(1, int(round(u(0.6) * s_)))) for (lx, ly, L, a) in leaves for k in range(5)])
    leaf = C.mixc(leaf, '#4a0a06', vm * ml * 0.55)
    le = np.clip(ml - C.erode(ml, 3), 0, 1)
    leaf = C.mixc(leaf, '#2a0604', le * 0.8)
    lv = C.rgba(leaf, ml)
    m = np.clip(mb + ml, 0, 1)
    sh = C.gblur(C.shift(m, u(2), u(3)), u(2.5)) * (1 - m) * 0.45
    out = C.over(out, C.rgba_col(C.hexc('#1a0e06'), sh))
    out = C.over(out, br)
    return C.over(out, lv)


def inset_box(out, x0, y0, x1, y1):
    w, h = u(x1 - x0), u(y1 - y0)
    sdf = C.sdf_poly(w, h, C.plate_pts(w, h, 'oct', u(10)))
    rim = C.brass(w, h, 'rect', 5, line=False, sdf=sdf)
    inner = np.clip(sdf[0] - u(2.5) + 0.5, 0, 1)
    f = C.parchment(w, h, 15, base='#b8985e', wrap=True)
    di = np.clip(sdf[0] - u(2.5), 0, None)
    f = f * (1 - 0.35 * np.exp(-di / u(2.0)))[..., None]
    rim = C.over(rim, C.rgba(f, inner))
    return C.place(out, rim, u(x0), u(y0))


def save_card(img, UW, UH, path):
    ow, oh = int(round(UW * OUT_SCALE)), int(round(UH * OUT_SCALE))
    C.save_png(C.resize(img, ow, oh), path)
    return path


def heraldic(wolf, card5, out_dir):
    UW, UH = 900, 1040
    # 299r2 (krytyka R1 M3: wieniec czardrzewa z czerwonymi liscmi = clipart, liscie przecinaly tytul): bez wienca - sam mosiezny drazek
    # z lancuszkami pod herbem (herb rysuje gra) albo zelazna tarcza z wilkiem; rama grubsza (M2: 10 j. zelaza + mosiezna listwa)
    img = card_base(UW, UH, 16, 18, 884, 1022, 6185 if wolf else 6186, fw=20, corner=72)
    if wolf:
        img = wolf_shield(img, 450, 58, 116, 132)
    else:
        img = cartouche(img, 392, 58, 508, 196)   # 299r2b: pole herbu 402..498 x 68..184 j.
        img = rod(img, 450, 62, 392, 508, 50)
    img = divider(img, 450, 215 + 98, 150)
    if not card5:
        for (a, b) in [(255, 435), (465, 645)]:
            img = inset_box(img, a, 868, b, 912)
    stem = ('card5_heraldic' if card5 else 'raport618_heraldic') + ('_wolf' if wolf else '')
    return save_card(img, UW, UH, os.path.join(out_dir, stem + '.png'))


def heraldic_tall(wolf, out_dir):
    UW, UH = 500, 880
    img = card_base(UW, UH, 10, 12, 490, 868, 6235 if wolf else 6236, fw=17, corner=56, shadow=(5, 7, 7))   # 299r2: bez wienca, rama 17 j.
    if wolf:
        img = wolf_shield(img, 250, 46, 80, 92)
    else:
        img = cartouche(img, 209, 42, 291, 138)   # 299r2b: pole herbu 217..283 x 50..130 j.
        img = rod(img, 250, 46, 210, 290, 36)
    img = divider(img, 250, 214, 110)
    return save_card(img, UW, UH, os.path.join(out_dir, 'card5_heraldic_tall' + ('_wolf' if wolf else '') + '.png'))


def roller(out, y, x0, x1, rad, seed):
    """Walek zwoju: zelazny cylinder z mosieznymi koncowkami (zamiast drewna)."""
    W = out.shape[1]
    L = u(x1 - x0)
    hh = u(rad * 2) // 2
    yy = np.mgrid[0:hh, 0:L][0].astype(np.float32)
    t = (yy - hh / 2) / (hh / 2)
    cyl = np.sqrt(np.clip(1 - t ** 2, 0, 1))
    col = C.iron_fill(hh, L, seed, vertical=False) * (0.55 + 0.75 * cyl)[..., None]
    col = col + 70 * np.exp(-((t + 0.45) / 0.15) ** 2)[..., None]
    col = C.iron_grade(col)
    cy_img = C.rgba(col)
    cap = u(26)
    for xs in (0, L - cap):
        b = C.brass_surface(hh, cap, seed + xs) * (0.55 + 0.75 * cyl[:, :cap])[..., None]
        b = b + 90 * np.exp(-((t[:, :cap] + 0.45) / 0.15) ** 2)[..., None]
        cy_img[:, xs:xs + cap, :3] = np.clip(b / 255, 0, 1)
        cy_img[:, xs + (cap - 2 if xs == 0 else 0):xs + (cap if xs == 0 else 2), :3] *= 0.35
    cy_img = C.contact(cy_img, 0, u(4), u(4), 0.55)
    return C.place(out, cy_img, u(x0), int(u(y) - hh / 2))


def scroll(out_dir):
    UW, UH = 900, 1040
    img = card_base(UW, UH, 94, 60, 806, 985, 6184, fw=13, corner=44, shadow=(6, 9, 9))   # 299r2: rama 13 j. (bylo 10)
    img = roller(img, 52, 72, 828, 30, 31)
    img = roller(img, 992, 72, 828, 28, 32)
    img = divider(img, 450, 140 + 98, 150)
    for (a, b) in [(255, 435), (465, 645)]:
        img = inset_box(img, a, 868, b, 912)
    seal = C.wax_seal(u(100), 41, blank=False)
    img = C.place(img, seal, u(752) - u(50), u(900) - u(50))
    return save_card(img, UW, UH, os.path.join(out_dir, 'raport618_scroll.png'))


def tip_paper(out_dir):
    tp = C.parchment(512, 256, 23, wrap=True, amp=0.40)   # 299r1: dymek rozciagany - faktura ciszej
    tp = C.sheet_edge(tp, 0, burn=0.18, seed=23, vig=0.26)
    return C.save_png(C.rgba(tp), os.path.join(out_dir, 'card5_tip_paper.png'))


def build(only=None):
    done = []
    os.makedirs(OUT_CARD, exist_ok=True)
    os.makedirs(OUT_REP, exist_ok=True)
    if not only or 'card5' in only:
        done.append(heraldic(False, True, OUT_CARD))
        done.append(heraldic(True, True, OUT_CARD))
        done.append(heraldic_tall(False, OUT_CARD))
        done.append(heraldic_tall(True, OUT_CARD))
        done.append(tip_paper(OUT_CARD))
    if not only or 'raport' in only:
        done.append(heraldic(False, False, OUT_REP))
        done.append(heraldic(True, False, OUT_REP))
        done.append(scroll(OUT_REP))
    return done


if __name__ == '__main__':
    for p in build(sys.argv[1:]):
        print(p, os.path.getsize(p))
