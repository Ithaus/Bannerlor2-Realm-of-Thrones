# -*- coding: utf-8 -*-
# 299r4 recenzja pkt 1 (R3-76): RYCINY KART MENU od nowa - kreska miedziorytu zamiast prostego wektora:
#  - szraf rownolegly, ktorego linie GRUBIEJA w cieniu i gina w swietle (ton -> szerokosc linii), w najciemniejszych miejscach szraf krzyzowy,
#    linie lekko faluja (reka rytownika);
#  - kontury o zmiennej grubosci (nacisk: cienkie konce, grubszy srodek);
#  - malarz: kazdy ksztalt najpierw wymazuje to, co pod nim (zaslanianie), potem szraf i kontur;
#  - swiatlo z lewej gory (prawe i dolne sciany ciemniejsze), jedna perspektywa na scene (frontalna / jeden punkt zbiegu);
#  - WYNIK: sam atrament z alfa (bez papieru, bez winiety) - rycina lezy wprost na pergaminie karty; brzegi zanikaja miekko (nie pudelko).
# Uzywa karty_b4.py (engr_*.png 776 x 192 px = 388 x 96 j.).
import math
import numpy as np
from PIL import Image, ImageDraw
import stylB_core as C

GW, GH = 776, 192
SS = 3            # nadprobkowanie pola atramentu
INK = '#3a2312'


class Eng:
    def __init__(self, seed, w=GW, h=GH):
        self.w, self.h, self.S = w, h, SS
        self.W, self.H = w * SS, h * SS
        self.ink = np.zeros((self.H, self.W), np.float32)
        yy, xx = np.mgrid[0:self.H, 0:self.W].astype(np.float32)
        self.X, self.Y = (xx + 0.5) / SS, (yy + 0.5) / SS
        self.rs = np.random.RandomState(seed)
        self.seed = seed
        # falowanie szrafu (wolny szum, ok. 0,5 j.)
        self.wob = C.fnoise(self.H, self.W, 26 * SS, seed + 5) * 0.55
        self.grain = C.fnoise(self.H, self.W, 1.2 * SS, seed + 9)

    # ------------------------------------------------ maski i tony
    def mask(self, pts):
        im = Image.new('L', (self.W, self.H), 0)
        ImageDraw.Draw(im).polygon([(x * self.S, y * self.S) for x, y in pts], fill=255)
        return C.F(im) / 255.0

    def ellipse_mask(self, cx, cy, rx, ry):
        im = Image.new('L', (self.W, self.H), 0)
        S = self.S
        ImageDraw.Draw(im).ellipse([(cx - rx) * S, (cy - ry) * S, (cx + rx) * S, (cy + ry) * S], fill=255)
        return C.F(im) / 255.0

    def lin(self, x0, y0, x1, y1, t0, t1):
        """Ton liniowy od (x0,y0) = t0 do (x1,y1) = t1."""
        dx, dy = x1 - x0, y1 - y0
        L2 = dx * dx + dy * dy + 1e-6
        t = np.clip(((self.X - x0) * dx + (self.Y - y0) * dy) / L2, 0, 1)
        return t0 + (t1 - t0) * t

    def cyl(self, x0, x1, t_lit=0.12, t_dark=0.85):
        """Ton walca (wieza): jasno 1/3 od lewej, ciemno przy prawym brzegu."""
        p = np.clip((self.X - x0) / max(1e-3, x1 - x0), 0, 1)
        return t_lit + (t_dark - t_lit) * np.clip(np.abs(p - 0.30) / 0.70, 0, 1) ** 1.3

    # ------------------------------------------------ szraf (ton -> grubosc linii)
    def hatch(self, m, tone, ang=0.0, sp=3.2, wmax=0.46, cross=0.62, ang2=None, curve=0.0):
        """Linie co sp j. pod katem ang (rad); polowa grubosci = ton * sp * wmax. Ton > cross - druga warstwa pod ang2."""
        tone = np.broadcast_to(np.asarray(tone, np.float32), self.ink.shape)
        ca, sa = math.cos(ang), math.sin(ang)
        u = -self.X * sa + self.Y * ca + self.wob + curve * ((self.X * ca + self.Y * sa) / 60.0) ** 2
        d = np.abs(u - sp * np.round(u / sp))
        half = np.clip(tone, 0, 1) * sp * wmax * (1 + 0.10 * self.grain)
        line = np.clip((half - d) * self.S + 0.5, 0, 1) * (tone > 0.04)
        out = line
        if ang2 is not None or cross < 1.0:
            a2 = ang2 if ang2 is not None else ang + 1.05
            c2, s2 = math.cos(a2), math.sin(a2)
            u2 = -self.X * s2 + self.Y * c2 + self.wob * 0.8
            d2 = np.abs(u2 - sp * 1.1 * np.round(u2 / (sp * 1.1)))
            t2 = np.clip((tone - cross) / max(1e-3, 1 - cross), 0, 1)
            half2 = t2 * sp * 1.1 * wmax * 0.9
            out = np.maximum(out, np.clip((half2 - d2) * self.S + 0.5, 0, 1) * (t2 > 0.03))
        self.ink = np.maximum(self.ink, out * m)

    def clear(self, m):
        self.ink = self.ink * (1 - np.clip(m * 1.2, 0, 1))

    def shape(self, pts, tone, ang=0.0, sp=3.2, w=1.5, cross=0.62, ang2=None, outline=True):
        m = self.mask(pts)
        self.clear(m)
        self.hatch(m, tone, ang, sp, cross=cross, ang2=ang2)
        if outline:
            self.stroke(list(pts) + [pts[0]], w, taper=False)
        return m

    # ------------------------------------------------ kreska o zmiennej grubosci
    def stroke(self, pts, w=1.4, taper=True, swell=0.35):
        pts = [(float(x), float(y)) for x, y in pts]
        if len(pts) < 2:
            return
        # rownomierne probkowanie co ok. 0,6 j.
        res = [pts[0]]
        for (x0, y0), (x1, y1) in zip(pts[:-1], pts[1:]):
            L = math.hypot(x1 - x0, y1 - y0)
            n = max(1, int(L / 0.6))
            for i in range(1, n + 1):
                t = i / n
                res.append((x0 + (x1 - x0) * t, y0 + (y1 - y0) * t))
        P = np.array(res, np.float32)
        if len(P) < 2:
            return
        seg = np.diff(P, axis=0)
        L = np.concatenate([[0], np.cumsum(np.hypot(seg[:, 0], seg[:, 1]))])
        tot = max(1e-3, L[-1])
        t = L / tot
        tg = np.gradient(P, axis=0)
        tg /= (np.hypot(tg[:, 0], tg[:, 1])[:, None] + 1e-6)
        nrm = np.stack([-tg[:, 1], tg[:, 0]], 1)
        nz = 1 + 0.12 * np.sin(t * tot / 7.0 + self.rs.uniform(0, 6))
        if taper:
            prof = 0.22 + 0.78 * np.sin(np.pi * np.clip(t, 0, 1)) ** 0.55
        else:
            prof = (1 - swell * 0.5) + swell * 0.5 * np.sin(np.pi * t * max(1, tot / 40.0)) ** 2
        r = (w * 0.5) * prof * nz
        left = P + nrm * r[:, None]
        right = P - nrm * r[:, None]
        poly = np.concatenate([left, right[::-1]], 0) * self.S
        im = Image.new('L', (self.W, self.H), 0)
        d = ImageDraw.Draw(im)
        d.polygon([tuple(p) for p in poly], fill=255)
        rr = max(1, int(r.min() * self.S))
        for (x, y), rad in ((P[0], r[0]), (P[-1], r[-1])):
            q = rad * self.S
            d.ellipse([x * self.S - q, y * self.S - q, x * self.S + q, y * self.S + q], fill=255)
        self.ink = np.maximum(self.ink, C.F(im) / 255.0)

    def curve(self, fn, n=40, w=1.4, taper=True):
        self.stroke([fn(i / n) for i in range(n + 1)], w, taper)

    def dots(self, pts, r=0.7):
        im = Image.new('L', (self.W, self.H), 0)
        d = ImageDraw.Draw(im)
        S = self.S
        for x, y in pts:
            d.ellipse([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], fill=255)
        self.ink = np.maximum(self.ink, C.F(im) / 255.0)

    # ------------------------------------------------ elementy wspolne
    def ground(self, y, x0=0, x1=None, tone=0.22, depth=26, seed=0):
        x1 = self.w if x1 is None else x1
        rs = np.random.RandomState(seed + self.seed)
        pts = [(x, y + 1.6 * math.sin(x / 37.0 + seed) + rs.uniform(-0.4, 0.4)) for x in np.arange(x0, x1 + 1, 4)]
        m = self.mask(pts + [(x1, y + depth), (x0, y + depth)])
        self.clear(m)
        self.hatch(m, self.lin(0, y, 0, y + depth, tone, tone * 0.25), 0.04, 3.0, cross=1.0)
        self.stroke(pts, 1.3, taper=True)
        for k in range(int((x1 - x0) / 22)):   # kepy trawy
            gx = x0 + 8 + k * 22 + rs.uniform(-6, 6)
            gy = y + 2 + rs.uniform(0, 6)
            for dx in (-2, 0, 2):
                self.stroke([(gx + dx, gy), (gx + dx * 1.8 + rs.uniform(-1, 1), gy - 4 - rs.uniform(0, 3))], 0.7)

    def hills(self, y, amp, tone=0.14, seed=0, sp=3.6):
        pts = [(x, y - amp * (0.5 + 0.5 * math.sin(x / 90.0 + seed)) * (0.7 + 0.3 * math.sin(x / 31.0 + 2 * seed))) for x in np.arange(0, self.w + 1, 6)]
        m = self.mask(pts + [(self.w, y + 4), (0, y + 4)])
        self.clear(m)
        self.hatch(m, tone, -0.12, sp, cross=1.0)
        self.stroke(pts, 0.9, taper=True)

    def tree(self, x, base, h, tone=0.55, kind='round'):
        rs = self.rs
        self.stroke([(x, base), (x + rs.uniform(-1, 1), base - h * 0.42)], 2.0)
        if kind == 'pine':
            pts = []
            for k in range(5):
                yk = base - h * (0.25 + 0.15 * k)
                wk = h * 0.28 * (1 - k / 5.0)
                pts += [(x - wk, yk), (x, yk - h * 0.2)]
            pts += [(x, base - h)]
            right = [(2 * x - px, py) for px, py in pts[::-1]]
            poly = [(x - h * 0.28, base - h * 0.22)] + pts + right + [(x + h * 0.28, base - h * 0.22)]
            m = self.mask(poly)
            self.clear(m)
            self.hatch(m, self.lin(x - h * 0.3, 0, x + h * 0.3, 0, tone * 0.5, tone * 1.25), -1.1, 2.6, cross=0.7)
            self.stroke(poly + [poly[0]], 0.9, taper=False)
            return
        # korona z platow (lisciaste): kolka nakladane, kazde szrafowane z cieniem w prawo-dol
        blobs = [(0, -0.72, 0.30), (-0.20, -0.58, 0.24), (0.20, -0.56, 0.25), (-0.08, -0.88, 0.22), (0.14, -0.80, 0.22), (0.02, -0.50, 0.22)]
        for bx, by, br in blobs:
            cx, cy, r = x + bx * h, base + by * h, br * h
            m = self.ellipse_mask(cx, cy, r, r * 0.9)
            self.clear(m)
            t = self.lin(cx - r, cy - r, cx + r, cy + r, tone * 0.35, tone * 1.3)
            self.hatch(m, t, -0.75, 2.4, cross=0.72)
            self.curve(lambda u, cx=cx, cy=cy, r=r: (cx + r * math.cos(math.pi * (0.75 + 1.5 * u)) * (1 + 0.08 * math.sin(u * 23)),
                                                     cy + r * 0.9 * math.sin(math.pi * (0.75 + 1.5 * u)) * (1 + 0.08 * math.sin(u * 23))), 36, 0.9, True)

    def smoke(self, x, y, h):
        self.curve(lambda u: (x + 5 * math.sin(u * 7.0) * (0.3 + u), y - h * u), 40, 1.0, True)
        self.curve(lambda u: (x + 3 + 6 * math.sin(u * 7.0 + 1.2) * (0.3 + u), y - 6 - h * 0.75 * u), 40, 0.6, True)

    def flag(self, x, y, h=16, w=14, wave=1.0):
        self.stroke([(x, y), (x, y - h)], 1.1, taper=False)
        pts = [(x, y - h)] + [(x + w * u, y - h + 1.5 * wave * math.sin(u * 5)) for u in np.linspace(0.1, 1, 8)] + \
              [(x + w * u, y - h + 6 + 1.5 * wave * math.sin(u * 5 + 0.6)) for u in np.linspace(1, 0.1, 8)] + [(x, y - h + 6)]
        self.shape(pts, 0.7, 0.0, 1.6, 0.8, cross=1.0)

    def stones(self, x0, y0, x1, y1, ch=6, cw=13, w=0.55):
        """Spoiny kamienia (luzne kreski, nie siatka)."""
        rs = self.rs
        y = y0 + ch
        row = 0
        while y < y1 - 1:
            self.stroke([(x0 + rs.uniform(0, 2), y + rs.uniform(-0.3, 0.3)), (x1 - rs.uniform(0, 2), y + rs.uniform(-0.3, 0.3))], w, True)
            x = x0 + (cw * 0.5 if row % 2 else 0) + rs.uniform(2, cw)
            while x < x1 - 2:
                self.stroke([(x, y - ch + 0.8), (x + rs.uniform(-0.4, 0.4), y - 0.8)], w * 0.9, True)
                x += cw + rs.uniform(-3, 3)
            y += ch
            row += 1

    # ------------------------------------------------ budowle
    def house(self, x, base, w, h, depth=18, roof=0.9, thatch=True):
        """Chata w 3/4: front (jasny), bok w prawo (ciemny), dach strzecha (szraf wzdluz spadku)."""
        top = base - h
        rh = h * roof
        self.shape([(x, base), (x, top), (x + w, top), (x + w, base)], 0.12, 0.0, 3.2, 1.3)
        self.shape([(x + w, base), (x + w, top), (x + w + depth, top - 6), (x + w + depth, base - 6)], 0.62, 1.4, 2.6, 1.2, cross=0.7)
        ridge = (x + w / 2, top - rh)
        ridge2 = (x + w / 2 + depth, top - rh - 6)
        self.shape([(x - 4, top + 2), ridge, (x + w + 4, top + 2)], 0.30, -1.15 if thatch else 0.0, 2.6, 1.4, cross=0.9)
        self.shape([ridge, ridge2, (x + w + depth + 4, top - 4), (x + w + 4, top + 2)], 0.58, 0.55, 2.4, 1.3, cross=0.75)
        # belki szachulca i drzwi
        self.stroke([(x + w * 0.5, base), (x + w * 0.5, top + 1)], 0.8)
        self.stroke([(x + 1, top + h * 0.45), (x + w - 1, top + h * 0.45)], 0.8)
        dx = x + w * 0.18
        self.shape([(dx, base), (dx, base - h * 0.55), (dx + w * 0.22, base - h * 0.55), (dx + w * 0.22, base)], 0.78, 1.57, 1.8, 1.0, cross=0.8)
        wx = x + w * 0.64
        self.shape([(wx, top + h * 0.18), (wx + w * 0.2, top + h * 0.18), (wx + w * 0.2, top + h * 0.38), (wx, top + h * 0.38)], 0.85, 0.0, 1.6, 0.8)

    def tower(self, x, base, w, h, cone=True, crenel=False, tone=(0.10, 0.80)):
        top = base - h
        self.shape([(x, base), (x, top), (x + w, top), (x + w, base)], self.cyl(x, x + w, *tone), 1.5708, 2.4, 1.3, cross=0.7, ang2=0.0)
        self.stones(x + 1, top + 2, x + w - 1, base - 1, ch=6, cw=w / 2.2, w=0.45)
        if crenel:
            n = max(3, int(w / 7))
            cw = w / (2 * n - 1)
            for i in range(n):
                cx = x + i * 2 * cw
                self.shape([(cx, top), (cx, top - 6), (cx + cw, top - 6), (cx + cw, top)], self.cyl(x, x + w, *tone), 1.5708, 2.2, 1.0)
        if cone:
            ch = w * 1.25
            self.shape([(x - 3, top + 1), (x + w / 2, top - ch), (x + w + 3, top + 1)], self.cyl(x - 3, x + w + 3, 0.18, 0.85), 1.5708 - 0.25, 2.2, 1.3, cross=0.7)
            self.flag(x + w / 2, top - ch, 12, 11)
        # okno-strzelnica
        self.stroke([(x + w * 0.45, top + h * 0.35), (x + w * 0.45, top + h * 0.50)], 1.6, False)

    def wall(self, x0, x1, base, h, tone=0.25):
        top = base - h
        self.shape([(x0, base), (x0, top), (x1, top), (x1, base)], self.lin(0, top, 0, base, tone * 0.6, tone * 1.4), 0.0, 3.0, 1.2, cross=0.8)
        self.stones(x0 + 1, top + 2, x1 - 1, base - 1, ch=5, cw=11, w=0.45)
        x = x0
        while x < x1 - 5:
            self.shape([(x, top), (x, top - 5), (x + 6, top - 5), (x + 6, top)], tone * 0.8, 0.0, 2.6, 0.9)
            x += 11

    def render(self, fade_x=70, fade_top=10, fade_bot=14):
        ink = C.F(Image.fromarray((np.clip(self.ink, 0, 1) * 255).astype(np.uint8)).resize((self.w, self.h), Image.LANCZOS)) / 255.0
        xx = np.arange(self.w, dtype=np.float32)[None, :]
        yy = np.arange(self.h, dtype=np.float32)[:, None]
        sm = lambda t: t * t * (3 - 2 * t)
        fx = sm(np.clip(np.minimum(xx, self.w - 1 - xx) / fade_x, 0, 1))
        fy = sm(np.clip(yy / fade_top, 0, 1)) * sm(np.clip((self.h - 1 - yy) / fade_bot, 0, 1))
        a = np.clip(ink * 1.05, 0, 1) * 0.90 * fx * fy
        col = C.hexc(INK) * (1 + 0.06 * C.fnoise(self.h, self.w, 2, self.seed + 3))[..., None]
        return C.rgba(col, a.astype(np.float32))


# ---------------------------------------------------------------- sceny (388 x 96 j. = 776 x 192 px; ziemia ok. y 160)

def sc_village(e):
    g = 160
    e.hills(118, 26, 0.12, 1)
    e.ground(g, tone=0.22, seed=1)
    # pole w bruzdach zbiegajacych sie do horyzontu (z prawej)
    for k in range(9):
        e.stroke([(560 + k * 22, g + 2), (650 + k * 6, 124)], 0.7, True)
    e.tree(70, g, 92, 0.6)
    e.house(120, g, 70, 42, 20)
    e.house(250, g - 2, 86, 50, 22)
    e.smoke(276, 84, 40)
    e.tree(390, g, 74, 0.55)
    e.house(430, g, 62, 38, 18)
    # stog siana
    m = e.ellipse_mask(530, g - 16, 20, 22)
    e.clear(m)
    e.hatch(m, e.lin(512, 0, 550, 0, 0.15, 0.7), -1.3, 2.2, cross=0.8)
    e.curve(lambda u: (530 + 20 * math.cos(math.pi * (1 + u)), g - 16 + 22 * math.sin(math.pi * (1 + u))), 30, 1.2, False)
    # plot z zerdzi
    for x in range(20, 112, 12):
        e.stroke([(x, g + 1), (x + 1, g - 16)], 1.0, True)
    e.stroke([(18, g - 11), (112, g - 12)], 0.9, True)
    e.stroke([(18, g - 5), (112, g - 6)], 0.9, True)
    e.tree(712, g, 70, 0.55, 'pine')


def sc_castle(e):
    g = 162
    e.ground(g, tone=0.2, seed=2)
    # wzgorze skaliste
    hill = [(70, g)] + [(388 + 300 * math.cos(t), g - 36 * math.sin(t) ** 0.7) for t in np.linspace(math.pi, 0, 40)] + [(706, g)]
    e.shape(hill, e.lin(0, g - 36, 0, g, 0.15, 0.45), -0.35, 3.0, 1.3, cross=0.8)
    b = g - 32
    e.wall(250, 530, b, 40, 0.28)
    # brama z lukiem
    gate = [(372, b)] + [(388 + 16 * math.cos(t), b - 22 - 16 * math.sin(t)) for t in np.linspace(math.pi, 0, 16)] + [(404, b)]
    e.shape(gate, 0.92, 1.5708, 1.6, 1.3)
    for x in range(376, 404, 5):
        e.stroke([(x, b), (x, b - 30)], 0.6, False)
    e.tower(226, b, 32, 70, True)
    e.tower(522, b, 32, 70, True)
    # donzon
    e.tower(340, b - 40, 96, 46, False, True, (0.12, 0.75))
    e.flag(388, b - 92, 22, 18)


def sc_town(e):
    g = 164
    e.hills(124, 18, 0.10, 3)
    e.ground(g, tone=0.18, seed=3)
    # dachy za murem (dalszy plan - jasniejsze, rzadszy szraf)
    rs = np.random.RandomState(7)
    x = 60
    while x < 720:
        w = rs.uniform(34, 52)
        h = rs.uniform(18, 30)
        top = g - 40 - h
        e.shape([(x, g - 40), (x, top), (x + w / 2, top - h * 0.7), (x + w, top), (x + w, g - 40)], 0.18, -1.1, 3.2, 1.0, cross=0.9)
        e.shape([(x + w / 2, top - h * 0.7), (x + w, top), (x + w * 0.5, top)], 0.55, 0.6, 2.6, 0.7, cross=0.85, outline=False)
        x += w - 4
    # sept z kopula i iglica
    cx = 400
    e.shape([(cx - 26, g - 40), (cx - 26, g - 112), (cx + 26, g - 112), (cx + 26, g - 40)], e.cyl(cx - 26, cx + 26, 0.1, 0.7), 1.5708, 2.4, 1.3, cross=0.7, ang2=0.0)
    dome = [(cx - 30, g - 112)] + [(cx + 30 * math.cos(t), g - 112 - 34 * math.sin(t)) for t in np.linspace(math.pi, 0, 30)] + [(cx + 30, g - 112)]
    e.shape(dome, e.cyl(cx - 30, cx + 30, 0.12, 0.82), 0.6, 2.2, 1.4, cross=0.7)
    for k in (-14, 0, 14):
        e.curve(lambda u, k=k: (cx + k * math.sin(math.pi * u) * 1.0, g - 112 - 34 * math.sin(math.pi * 0.5 * (1 - abs(2 * u - 1)))), 20, 0.6, True)
    e.stroke([(cx, g - 146), (cx, g - 172)], 1.6, True)
    e.stroke([(cx - 7, g - 164), (cx + 7, g - 164)], 1.2, True)
    for wx in (cx - 14, cx + 6):
        e.shape([(wx, g - 70), (wx, g - 92), (wx + 8, g - 96), (wx + 8, g - 70)], 0.9, 0.0, 1.5, 0.8)
    # mur miejski z wiezami bramnymi
    e.wall(30, 746, g, 40, 0.30)
    e.tower(150, g, 34, 62, True, False)
    e.tower(600, g, 34, 62, True, False)
    gate = [(372, g)] + [(388 + 16 * math.cos(t), g - 22 - 16 * math.sin(t)) for t in np.linspace(math.pi, 0, 16)] + [(404, g)]
    e.shape(gate, 0.92, 1.5708, 1.6, 1.3)


def sc_dungeon(e):
    # korytarz sklepiony w jednym punkcie zbiegu (388, 92): luki coraz mniejsze, posadzka z plyt, krata celi, pochodnia, kajdany
    vx, vy = 388, 96
    e.shape([(0, 0), (776, 0), (776, 192), (0, 192)], 0.42, 0.9, 3.0, 0, cross=0.70, outline=False)
    arches = []
    for k, s in enumerate((1.0, 0.70, 0.49, 0.34, 0.24)):
        hw = 250 * s
        base = vy + (196 - vy) * s
        spring = base - 74 * s
        top = base - 178 * s
        arches.append((hw, base, spring, top, s))
    # najglebszy otwor jasny (swiatlo dalej w korytarzu)
    hw, base, spring, top, s = arches[-1]
    hole = [(vx - hw * 0.86, base), (vx - hw * 0.86, spring)] + [(vx + hw * 0.86 * math.cos(t), spring - (spring - top) * 0.9 * math.sin(t)) for t in np.linspace(math.pi, 0, 30)] + [(vx + hw * 0.86, base)]
    mh = e.mask(hole)
    e.clear(mh)
    e.hatch(mh, 0.12, 1.5708, 3.0, cross=1.0)
    # wnetrze najglebsze jasne (swiatlo pochodni dalej), ciemniej ku nam
    for hw, base, spring, top, s in reversed(arches):
        outer = [(vx - hw, base), (vx - hw, spring)] + [(vx + hw * math.cos(t), spring - (spring - top) * math.sin(t)) for t in np.linspace(math.pi, 0, 40)] + [(vx + hw, base)]
        inner_hw = hw * 0.86
        inner = [(vx - inner_hw, base), (vx - inner_hw, spring)] + [(vx + inner_hw * math.cos(t), spring - (spring - top) * 0.9 * math.sin(t)) for t in np.linspace(math.pi, 0, 40)] + [(vx + inner_hw, base)]
        mo = e.mask(outer)
        mi = e.mask(inner)
        ring = np.clip(mo - mi, 0, 1)
        e.clear(ring)
        e.hatch(ring, 0.35 + 0.25 * s, 1.5708, 2.6, cross=0.8)
        e.stroke(outer[1:-1], 1.0 + 0.8 * s, True)
        e.stroke(inner[1:-1], 0.7 + 0.5 * s, True)
        # klinowe kamienie luku
        for t in np.linspace(math.pi, 0, 11)[1:-1]:
            e.stroke([(vx + inner_hw * math.cos(t), spring - (spring - top) * 0.9 * math.sin(t)), (vx + hw * math.cos(t), spring - (spring - top) * math.sin(t))], 0.5 + 0.4 * s, True)

    # posadzka: linie zbiegu i poprzeczne spoiny
    floor = [(0, 176), (776, 176), (776, 192), (0, 192)]
    for k in range(-7, 8):
        e.stroke([(vx + k * 8, vy + 30), (vx + k * 110, 196)], 0.6, True)
    for yv in (132, 146, 160, 176):
        e.stroke([(vx - (yv - vy) * 3.2, yv), (vx + (yv - vy) * 3.2, yv)], 0.6, True)
    # krata celi po prawej (na scianie pierwszego luku)
    for i in range(7):
        x = 640 + i * 12
        e.stroke([(x, 186), (x, 60 + i * 2)], 2.0, False)
    e.stroke([(632, 70), (724, 76)], 1.8, False)
    e.stroke([(632, 140), (724, 142)], 1.6, False)
    # pochodnia w uchwycie po lewej
    e.stroke([(118, 112), (118, 82)], 2.6, False)
    e.stroke([(110, 100), (126, 100)], 1.4, False)
    flame = [(118, 82), (111, 70), (116, 58), (118, 46), (122, 60), (126, 70)]
    m = e.mask(flame)
    e.clear(m)
    e.stroke(flame + [(118, 82)], 1.1, False)
    e.stroke([(118, 76), (116, 66), (119, 58)], 0.7, True)
    # kajdany
    for k in range(6):
        y = 64 + k * 8
        cl = e.ellipse_mask(60, y, 3.4, 5.2)
        e.clear(cl)
        if k % 2:
            e.stroke([(60, y - 4.5), (60, y + 4.5)], 1.6, False)
        else:
            e.curve(lambda u, y=y: (60 + 3.4 * math.cos(2 * math.pi * u), y + 5.2 * math.sin(2 * math.pi * u)), 20, 1.0, False)
    e.curve(lambda u: (60 + 9 * math.cos(math.pi * (0.05 + 0.9 * u)), 112 + 8 * math.sin(math.pi * (0.05 + 0.9 * u))), 20, 1.8, False)


def sc_tavern(e):
    g = 170
    e.ground(g, tone=0.16, seed=4)
    # bruk: luki kamieni
    rs = np.random.RandomState(4)
    for y in (174, 181, 188):
        x = rs.uniform(0, 10)
        while x < 776:
            w = rs.uniform(10, 16)
            e.curve(lambda u, x=x, y=y, w=w: (x + w * u, y - 2.2 * math.sin(math.pi * u)), 8, 0.6, True)
            x += w + 2
    # fasada gospody frontem: parter kamien, pietro szachulec, nawis dachu
    x0, x1 = 210, 570
    e.shape([(x0, g), (x0, g - 56), (x1, g - 56), (x1, g)], 0.22, 0.0, 3.0, 1.4, cross=0.85)
    e.stones(x0 + 1, g - 55, x1 - 1, g - 1, 7, 16, 0.5)
    e.shape([(x0 - 10, g - 56), (x0 - 10, g - 112), (x1 + 10, g - 112), (x1 + 10, g - 56)], 0.10, 0.0, 3.4, 1.4, cross=0.9)
    for x in np.arange(x0 - 10, x1 + 11, 40):   # belki
        e.shape([(x, g - 56), (x, g - 112), (x + 4, g - 112), (x + 4, g - 56)], 0.8, 1.5708, 1.4, 0.7)
        if x + 40 <= x1 + 10:
            e.stroke([(x + 4, g - 58), (x + 38, g - 110)], 1.6, False)
    e.stroke([(x0 - 10, g - 84), (x1 + 10, g - 84)], 2.2, False)
    roof = [(x0 - 30, g - 110), (388, g - 182), (x1 + 30, g - 110)]
    e.shape(roof, e.lin(0, g - 182, 0, g - 110, 0.25, 0.55), -0.05, 2.6, 1.6, cross=0.75)
    for k in range(1, 6):   # gonty
        yy = g - 110 - k * 12
        hw = (x1 + 30 - 388) * (1 - k * 12 / 72.0)
        e.stroke([(388 - hw, yy), (388 + hw, yy)], 0.6, True)
    # okna z swiatlem (jasne, ciemna rama) i drzwi lukowe
    for wx in (250, 320, 450, 520):
        e.shape([(wx, g - 104), (wx + 22, g - 104), (wx + 22, g - 64), (wx, g - 64)], 0.0, 0, 3, 1.3)
        e.stroke([(wx + 11, g - 104), (wx + 11, g - 64)], 1.0, False)
        e.stroke([(wx, g - 84), (wx + 22, g - 84)], 1.0, False)
    door = [(370, g)] + [(388 + 18 * math.cos(t), g - 34 - 18 * math.sin(t)) for t in np.linspace(math.pi, 0, 18)] + [(406, g)]
    e.shape(door, 0.86, 1.5708, 1.8, 1.4)
    e.dots([(400, g - 22)], 1.2)
    for wx in (250, 300, 460, 510):
        e.shape([(wx, g - 44), (wx + 26, g - 44), (wx + 26, g - 18), (wx, g - 18)], 0.75, 0.0, 1.8, 1.2, cross=0.8)
    # szyld na wysiegniku z kuflem
    e.stroke([(570, g - 96), (640, g - 96)], 2.2, False)
    e.stroke([(574, g - 110), (606, g - 96)], 1.2, False)
    e.stroke([(616, g - 96), (616, g - 90)], 0.9, False); e.stroke([(636, g - 96), (636, g - 90)], 0.9, False)
    e.shape([(608, g - 90), (644, g - 90), (644, g - 54), (608, g - 54)], 0.25, 0.0, 2.4, 1.3, cross=0.9)
    e.shape([(618, g - 84), (632, g - 84), (631, g - 62), (619, g - 62)], 0.75, 1.5708, 1.4, 1.0)
    e.curve(lambda u: (632 + 5 * math.sin(math.pi * u), g - 80 + 14 * u), 12, 1.0, False)
    # beczki
    for bx in (150, 182, 166):
        by = g if bx != 166 else g - 34
        m = e.ellipse_mask(bx, by - 17, 15, 17)
        e.clear(m)
        e.hatch(m, e.cyl(bx - 15, bx + 15, 0.12, 0.8), 1.5708, 2.0, cross=0.8)
        e.curve(lambda u, bx=bx, by=by: (bx + 15 * math.cos(2 * math.pi * u), by - 17 + 17 * math.sin(2 * math.pi * u)), 40, 1.2, False)
        e.stroke([(bx - 14, by - 25), (bx + 14, by - 25)], 0.9, False)
        e.stroke([(bx - 14, by - 9), (bx + 14, by - 9)], 0.9, False)
    e.tree(700, g, 84, 0.5)


def sc_keep(e):
    g = 166
    e.hills(122, 16, 0.10, 6)
    e.ground(g, tone=0.2, seed=5)
    cx = 388
    # schody do bramy
    for k in range(5):
        e.stroke([(cx - 40 + k * 3, g - k * 4), (cx + 40 - k * 3, g - k * 4)], 1.0, False)
    # wielka wieza mieszkalna frontem z przyporami
    x0, x1, top = cx - 90, cx + 90, g - 140
    e.shape([(x0, g - 18), (x0, top), (x1, top), (x1, g - 18)], e.lin(x0, 0, x1, 0, 0.12, 0.35), 0.0, 3.0, 1.6, cross=0.85)
    e.stones(x0 + 1, top + 2, x1 - 1, g - 19, 7, 17, 0.5)
    for bx in (x0 - 6, cx - 34, cx + 28, x1 - 6):
        e.shape([(bx, g - 18), (bx, top + 8), (bx + 12, top + 8), (bx + 12, g - 18)], e.cyl(bx, bx + 12, 0.15, 0.85), 1.5708, 2.0, 1.1, cross=0.7)
    n = 13
    cw = (x1 - x0) / (2 * n - 1)
    for i in range(n):
        x = x0 + i * 2 * cw
        e.shape([(x, top), (x, top - 9), (x + cw, top - 9), (x + cw, top)], 0.25, 0.0, 2.4, 1.0)
    door = [(cx - 16, g - 18)] + [(cx + 16 * math.cos(t), g - 50 - 16 * math.sin(t)) for t in np.linspace(math.pi, 0, 16)] + [(cx + 16, g - 18)]
    e.shape(door, 0.9, 1.5708, 1.6, 1.4)
    for wx in (cx - 66, cx - 10, cx + 50):
        w = [(wx, top + 70)] + [(wx + 8 + 8 * math.cos(t), top + 40 - 8 * math.sin(t)) for t in np.linspace(math.pi, 0, 10)] + [(wx + 16, top + 70)]
        e.shape(w, 0.88, 1.5708, 1.5, 1.0)
    # wiezyczki narozne
    e.tower(x0 - 34, g - 18, 26, 96, True)
    e.tower(x1 + 8, g - 18, 26, 96, True)
    e.flag(cx, top - 9, 26, 22)


def sc_camp(e):
    g = 164
    e.hills(126, 20, 0.11, 2)
    e.ground(g, tone=0.2, seed=6)

    def tent(x, s):
        h, w = 64 * s, 50 * s
        top = (x, g - h)
        e.shape([(x - w, g), top, (x - w * 0.15, g)], e.lin(x - w, 0, x, 0, 0.10, 0.3), -1.0, 2.8, 1.4, cross=0.9)
        e.shape([(x - w * 0.15, g), top, (x + w, g)], e.lin(x, 0, x + w, 0, 0.45, 0.8), 1.0, 2.4, 1.4, cross=0.7)
        e.shape([(x - w * 0.15, g), (x - w * 0.05, g - h * 0.45), (x + w * 0.12, g)], 0.92, 1.5708, 1.5, 0.9)
        e.stroke([(x, g - h), (x, g - h - 12 * s)], 1.2, False)
        e.flag(x, g - h - 4 * s, 12 * s, 12 * s)
        for sx in (-1, 1):   # liny i sledzie
            e.stroke([(x + sx * w * 0.55, g - h * 0.45), (x + sx * (w + 18 * s), g + 2)], 0.6, True)
            e.stroke([(x + sx * (w + 18 * s), g + 4), (x + sx * (w + 17 * s), g - 2)], 1.2, False)

    tent(120, 0.9); tent(280, 1.15); tent(560, 1.0); tent(690, 0.75)
    # ognisko z kociolkiem na trojnogu
    cx = 418
    e.stroke([(cx - 22, g), (cx, g - 40)], 1.3, False); e.stroke([(cx + 22, g), (cx, g - 40)], 1.3, False)
    e.stroke([(cx, g - 40), (cx, g - 30)], 0.8, False)
    m = e.ellipse_mask(cx, g - 22, 10, 8)
    e.clear(m); e.hatch(m, e.cyl(cx - 10, cx + 10, 0.4, 0.95), 1.5708, 1.6, cross=0.6)
    e.curve(lambda u: (cx + 10 * math.cos(2 * math.pi * u), g - 22 + 8 * math.sin(2 * math.pi * u)), 30, 1.0, False)
    for k in range(5):
        a = math.pi * (0.15 + 0.7 * k / 4)
        e.stroke([(cx - 14 * math.cos(a), g + 2), (cx + 14 * math.cos(a), g - 4)], 1.6, True)
    for fx, fh in ((cx - 6, 14), (cx + 2, 18), (cx + 8, 12)):
        e.stroke([(fx, g - 4), (fx - 2, g - fh * 0.6), (fx + 1, g - fh)], 0.9, True)
    e.smoke(cx + 4, g - 46, 40)
    # kozly z wloczniami
    for sx in (470, 482, 494):
        e.stroke([(sx, g), (sx + 10, g - 70)], 1.0, True)
        e.shape([(sx + 10, g - 70), (sx + 8, g - 78), (sx + 13, g - 84), (sx + 13, g - 74)], 0.9, 0, 1.4, 0.6)
    e.stroke([(462, g - 40), (512, g - 44)], 1.0, False)


def sc_hideout(e):
    g = 166
    e.ground(g, tone=0.24, seed=7)
    # skala z wylotem jaskini: bryly z szrafem wzdluz powierzchni
    rock = [(40, g), (70, g - 60), (130, g - 92), (210, g - 118), (300, g - 138), (380, g - 128), (470, g - 142), (560, g - 112), (640, g - 84), (720, g - 40), (750, g)]
    e.shape(rock, e.lin(200, g - 140, 520, g, 0.18, 0.55), -0.5, 3.0, 1.6, cross=0.8)
    for (x0, y0), (x1, y1) in ((( 130, g - 92), (190, g - 40)), ((300, g - 138), (330, g - 70)), ((470, g - 142), (440, g - 80)), ((560, g - 112), (600, g - 50))):
        e.stroke([(x0, y0), ((x0 + x1) / 2 + 6, (y0 + y1) / 2), (x1, y1)], 1.2, True)
    mouth = [(330, g)] + [(388 + 64 * math.cos(t), g - 10 - 78 * math.sin(t) * (1 + 0.06 * math.sin(7 * t))) for t in np.linspace(math.pi, 0, 30)] + [(452, g)]
    m = e.mask(mouth)
    e.clear(m)
    e.hatch(m, e.lin(0, g - 88, 0, g, 0.98, 0.75), 0.6, 2.2, cross=0.4, ang2=-0.7)
    e.stroke(mouth, 1.8, True)
    # palisada przed wylotem
    for x in range(250, 330, 9):
        e.stroke([(x, g + 2), (x + 1, g - 30)], 1.6, False)
        e.stroke([(x - 2, g - 30), (x + 1, g - 37), (x + 4, g - 30)], 1.0, False)
    e.stroke([(246, g - 18), (334, g - 20)], 1.2, False)
    # pal z czaszka
    e.stroke([(484, g + 2), (492, g - 62)], 1.8, True)
    m = e.ellipse_mask(493, g - 68, 7, 8)
    e.clear(m); e.hatch(m, e.lin(486, 0, 500, 0, 0.05, 0.55), 1.5708, 1.6, cross=1.0)
    e.curve(lambda u: (493 + 7 * math.cos(2 * math.pi * u), g - 68 + 8 * math.sin(2 * math.pi * u)), 30, 0.9, False)
    e.dots([(490, g - 68), (496, g - 68)], 1.4)
    # martwe drzewa
    for tx, th in ((90, 92), (690, 104)):
        e.stroke([(tx, g), (tx + 3, g - th)], 2.6, True)
        for k, (a, l) in enumerate(((-0.7, 30), (0.6, 26), (-0.4, 20), (0.8, 18))):
            y = g - th * (0.45 + 0.13 * k)
            e.stroke([(tx + 2, y), (tx + 2 + l * math.sin(a), y - l * math.cos(a) * 0.7)], 1.2, True)
    e.tree(640, g, 66, 0.6, 'pine')


def sc_arena(e):
    g = 168
    e.ground(g, tone=0.14, seed=8)
    # trybuny frontem: dwa pietra arkad, ku brzegom wezsze (luk widowni)
    cx = 388
    def band(y0, y1, n, tone):
        xs = [cx + 360 * math.sin(math.pi * (k / n - 0.5)) for k in range(n + 1)]
        e.shape([(xs[0], y1), (xs[0], y0), (xs[-1], y0), (xs[-1], y1)], tone, 0.0, 3.0, 1.4, cross=0.9)
        for a, b2 in zip(xs[:-1], xs[1:]):
            w = b2 - a
            if w < 6:
                continue
            arch = [(a + w * 0.18, y1)] + [((a + b2) / 2 + w * 0.32 * math.cos(t), y0 + (y1 - y0) * 0.45 - (y1 - y0) * 0.32 * math.sin(t)) for t in np.linspace(math.pi, 0, 12)] + [(b2 - w * 0.18, y1)]
            e.shape(arch, 0.62, 1.5708, 1.8, 0.9, cross=0.9)
    band(g - 120, g - 66, 16, 0.18)
    band(g - 66, g - 10, 13, 0.26)
    e.stroke([(cx - 362, g - 120), (cx + 362, g - 120)], 1.8, False)
    for k in range(9):   # proporce na koronie
        x = cx - 320 + k * 80
        e.flag(x, g - 120, 22, 14)
    # szranki i tarcza z wloczniami na pierwszym planie
    e.shape([(0, g - 10), (776, g - 10), (776, g + 4), (0, g + 4)], 0.45, 0.0, 2.4, 1.2, cross=0.9)
    for x in range(10, 776, 30):
        e.stroke([(x, g + 4), (x, g - 12)], 1.4, False)
    for sg in (-1, 1):
        e.stroke([(cx - sg * 74, g + 12), (cx + sg * 62, g - 112)], 2.0, True)
        tx, ty = cx + sg * 62, g - 112
        e.shape([(tx, ty - 10), (tx - sg * 5, ty + 6), (tx + sg * 7, ty + 3)], 0.9, 0, 1.4, 0.8)
    m = e.ellipse_mask(cx, g - 50, 28, 32)
    e.clear(m)
    e.hatch(m, e.lin(cx - 28, g - 82, cx + 28, g - 18, 0.12, 0.7), -0.7, 2.2, cross=0.8)
    e.curve(lambda u: (cx + 28 * math.cos(2 * math.pi * u), g - 50 + 32 * math.sin(2 * math.pi * u)), 50, 1.6, False)
    e.curve(lambda u: (cx + 21 * math.cos(2 * math.pi * u), g - 50 + 25 * math.sin(2 * math.pi * u)), 50, 0.8, False)
    e.dots([(cx, g - 50)], 3.0)


def sc_port(e):
    g = 140
    # morze: linie fal grubsze blizej
    rs = np.random.RandomState(11)
    for k in range(14):
        y = g + k * 4.2
        amp = 0.8 + k * 0.12
        pts = [(x, y + amp * math.sin(x / (14 + k) + k * 1.7) + rs.uniform(-0.2, 0.2)) for x in np.arange(0, 777, 4)]
        segs = []
        x = 0
        while x < 776:
            l = rs.uniform(40, 120)
            segs.append((x, x + l))
            x += l + rs.uniform(6, 20)
        for a, b2 in segs:
            sp = [p for p in pts if a <= p[0] <= b2]
            if len(sp) > 2:
                e.stroke(sp, 0.45 + 0.08 * k, True)
    # molo na palach
    e.shape([(0, g - 12), (300, g - 12), (300, g - 4), (0, g - 4)], 0.35, 0.0, 2.2, 1.3, cross=0.9)
    for x in range(12, 300, 32):
        e.shape([(x, g - 4), (x, g + 30), (x + 6, g + 30), (x + 6, g - 4)], e.cyl(x, x + 6, 0.3, 0.9), 1.5708, 1.6, 0.9)
    # latarnia na koncu mola
    e.tower(250, g - 12, 30, 92, False, True)
    e.dots([(265, g - 94)], 3.4)
    # kotwica
    ax = 120
    e.stroke([(ax, g - 66), (ax, g - 20)], 2.4, False)
    e.curve(lambda u: (ax + 6 * math.cos(2 * math.pi * u), g - 72 + 6 * math.sin(2 * math.pi * u)), 24, 1.4, False)
    e.stroke([(ax - 16, g - 58), (ax + 16, g - 58)], 2.0, False)
    e.curve(lambda u: (ax - 22 * math.cos(math.pi * u), g - 34 + 14 * math.sin(math.pi * u)), 30, 2.2, False)
    # koga z zaglem
    sx = 530
    hull = [(sx - 120, g - 4)] + [(sx + 120 * math.cos(t), g - 4 + 22 * math.sin(t)) for t in np.linspace(math.pi, 0, 30)] + [(sx + 130, g - 16), (sx - 130, g - 16)]
    e.shape(hull, e.lin(0, g - 16, 0, g + 18, 0.25, 0.85), 0.05, 2.2, 1.6, cross=0.7)
    for k in range(3):
        e.curve(lambda u, k=k: (sx - 116 + 232 * u, g - 8 + k * 6 + 8 * math.sin(math.pi * u)), 30, 0.6, True)
    e.shape([(sx + 60, g - 16), (sx + 60, g - 36), (sx + 120, g - 36), (sx + 132, g - 16)], 0.3, 0.0, 2.4, 1.2, cross=0.9)
    e.stroke([(sx, g - 16), (sx, g - 128)], 2.2, False)
    e.stroke([(sx - 58, g - 116), (sx + 58, g - 116)], 1.8, True)
    e.stroke([(sx - 62, g - 40), (sx + 62, g - 40)], 1.4, True)
    sail = [(sx - 56 + 112 * u, g - 116) for u in np.linspace(0, 1, 8)] + \
           [(sx + 56 + 10 * math.sin(math.pi * u), g - 116 + 76 * u) for u in np.linspace(0, 1, 10)] + \
           [(sx + 60 - 120 * u, g - 40 + 3 * math.sin(math.pi * u)) for u in np.linspace(0, 1, 10)] + \
           [(sx - 60 + 10 * math.sin(math.pi * (1 - u)), g - 40 - 76 * u) for u in np.linspace(0, 1, 10)]
    e.shape(sail, e.lin(sx - 60, 0, sx + 66, 0, 0.10, 0.55), 1.5708, 2.6, 1.4, cross=0.85)
    for k in range(1, 3):
        e.curve(lambda u, k=k: (sx - 58 + 120 * u, g - 116 + k * 25 + 5 * math.sin(math.pi * u)), 20, 0.6, True)
    for sg in (-1, 1):
        e.stroke([(sx, g - 128), (sx + sg * 124, g - 18)], 0.5, True)
    e.flag(sx, g - 128, 12, 16)
    # mewy
    for gx, gy in ((660, 40), (690, 30), (120, 26)):
        e.curve(lambda u, gx=gx, gy=gy: (gx - 8 + 16 * u, gy + 4 * abs(math.sin(math.pi * 2 * u))), 16, 0.8, True)


def sc_barracks(e):
    """299r5 (R4-72): koszary - dluga sala w 3/4 (front, bok w cieniu, dach), plac cwiczen: dwa pale-manekiny (slupek, worek slomy
    przewiazany sznurem, kociolek-helm, tarcza na ramieniu), kozly z wloczniami opartymi o belke, tarcza strzelnicza na snopku;
    cienie rzucone w prawo (swiatlo z lewej gory), gesty szraf. Recenzja r5 pkt 7: nie clip-art - bez balonow i wiszacych wloczni."""
    g = 164
    e.hills(122, 14, 0.10, 9, sp=3.0)
    e.ground(g, tone=0.24, seed=9)

    def shadow(x0, x1, h=5, tone=0.75):
        """Cien rzucony na ziemie w prawo (plaska elipsa, szraf poziomy)."""
        m = e.mask([(x0, g + 1)] + [(x0 + (x1 - x0) * u, g + 1 + h * math.sin(math.pi * u)) for u in np.linspace(0, 1, 16)] + [(x1, g + 1)])
        e.hatch(m, tone, 0.0, 1.6, cross=0.6)

    # dluga sala: front, bok w cieniu, dach, belki, drzwi i okiennice
    x0, x1, top, dep = 62, 292, g - 60, 30
    shadow(x1 + dep - 6, x1 + dep + 70, 7, 0.8)
    e.shape([(x0, g), (x0, top), (x1, top), (x1, g)], e.lin(x0, 0, x1, 0, 0.10, 0.34), 0.0, 2.5, 1.5, cross=0.85)
    e.stones(x0 + 1, top + 2, x1 - 1, g - 1, 7, 17, 0.45)
    e.shape([(x1, g), (x1, top), (x1 + dep, top - 10), (x1 + dep, g - 8)], 0.72, 1.35, 2.0, 1.3, cross=0.6)
    e.stones(x1 + 1, top + 2, x1 + dep - 1, g - 9, 7, 10, 0.4)
    e.shape([(x0 - 10, top + 1), (x0 + 26, top - 38), (x1 + 4, top - 38), (x1 + 2, top + 1)], e.lin(0, top - 38, 0, top, 0.26, 0.62), -0.32, 2.2, 1.4, cross=0.75)
    e.shape([(x1 + 2, top + 1), (x1 + 4, top - 38), (x1 + dep + 10, top - 46), (x1 + dep + 10, top - 9)], 0.78, 0.9, 1.8, 1.3, cross=0.55)
    for k in range(1, 6):   # rzedy dachowek
        yy = top + 1 - 38 * k / 6
        e.stroke([(x0 - 10 + 36 * k / 6, yy), (x1 + 3, yy)], 0.6, True)
    for bx in (x0 + 2, x0 + 76, x0 + 152, x1 - 2):   # slupy szachulca
        e.stroke([(bx, g), (bx, top + 1)], 1.4, False)
    e.stroke([(x0, top + 4), (x1, top + 4)], 1.2, False)
    for dx in (114, 190):
        d = [(dx - 12, g)] + [(dx + 12 * math.cos(t), g - 30 - 12 * math.sin(t)) for t in np.linspace(math.pi, 0, 12)] + [(dx + 12, g)]
        e.shape(d, 0.9, 1.5708, 1.4, 1.3, cross=0.7)
    for wx in (80, 238, 262):
        e.shape([(wx, top + 16), (wx + 14, top + 16), (wx + 14, top + 30), (wx, top + 30)], 0.92, 0.0, 1.3, 1.0)
    e.stroke([(108, top - 30), (108, top - 50)], 2.4, False)   # komin
    e.stroke([(104, top - 50), (112, top - 50)], 1.4, False)
    e.smoke(108, top - 54, 30)
    e.flag(x1 - 10, top - 38, 24, 20)

    # pale-manekiny (pell): slupek, poprzeczka, worek slomy w pasy sznura, kociolek-helm, tarcza na lewym ramieniu
    for mx, s in ((404, 1.0), (494, 0.92)):
        shadow(mx - 2, mx + 46 * s, 4, 0.7)
        e.shape([(mx - 3 * s, g), (mx - 3 * s, g - 84 * s), (mx + 3 * s, g - 84 * s), (mx + 3 * s, g)], e.cyl(mx - 3 * s, mx + 3 * s, 0.2, 0.9), 1.5708, 1.3, 1.0, cross=0.7)
        ay = g - 62 * s
        e.shape([(mx - 30 * s, ay - 2.5), (mx + 30 * s, ay - 2.5), (mx + 30 * s, ay + 2.5), (mx - 30 * s, ay + 2.5)], 0.55, 0.0, 1.4, 0.9)
        tw, ttop, tbot = 15 * s, g - 70 * s, g - 26 * s
        sack = [(mx - tw * (0.86 + 0.14 * math.sin(math.pi * u)), ttop + (tbot - ttop) * u) for u in np.linspace(0, 1, 12)] + \
               [(mx + tw * (0.86 + 0.14 * math.sin(math.pi * u)), ttop + (tbot - ttop) * u) for u in np.linspace(1, 0, 12)]
        e.shape(sack, e.cyl(mx - tw, mx + tw, 0.14, 0.88), 1.5708, 1.7, 1.3, cross=0.62, ang2=0.5)
        for u in (0.22, 0.5, 0.78):
            yy = ttop + (tbot - ttop) * u
            e.curve(lambda v, yy=yy, mx=mx, tw=tw: (mx - tw + 2 * tw * v, yy + 2.0 * math.sin(math.pi * v)), 14, 1.1, False)
        for k in range(6):   # sloma spod worka
            e.stroke([(mx - tw * 0.7 + k * tw * 0.28, tbot), (mx - tw * 0.8 + k * tw * 0.3, tbot + 6 * s)], 0.6, True)
        hy = g - 76 * s   # kociolek-helm: kopula z rondem
        dome = [(mx - 9 * s, hy)] + [(mx + 9 * s * math.cos(t), hy - 10 * s * math.sin(t)) for t in np.linspace(math.pi, 0, 14)] + [(mx + 9 * s, hy)]
        e.shape(dome, e.cyl(mx - 9 * s, mx + 9 * s, 0.1, 0.9), 1.5708, 1.4, 1.2, cross=0.6)
        e.stroke([(mx - 13 * s, hy + 1), (mx + 13 * s, hy + 1)], 1.6, False)
        sx, sy = mx - 26 * s, ay + 1   # tarcza-latawiec na lewym ramieniu
        kite = [(sx - 9 * s, sy), (sx + 9 * s, sy), (sx + 7 * s, sy + 16 * s), (sx, sy + 28 * s), (sx - 7 * s, sy + 16 * s)]
        e.shape(kite, e.lin(sx - 9 * s, 0, sx + 9 * s, 0, 0.18, 0.7), 0.35, 1.6, 1.2, cross=0.7)
        e.stroke([(sx, sy + 2), (sx, sy + 25 * s)], 0.8, True)
        e.dots([(sx, sy + 10 * s)], 1.6)

    # kozly z wloczniami: nogi w ksztalcie A, belka, wlocznie oparte skosnie (stopka na ziemi, grot nad belka)
    rx0, rx1, ry = 566, 650, g - 46
    shadow(rx0 + 4, rx1 + 40, 5, 0.7)
    for lx in (rx0, rx1):
        e.stroke([(lx - 9, g), (lx, ry - 4)], 1.8, False)
        e.stroke([(lx + 9, g), (lx, ry - 4)], 1.8, False)
        e.stroke([(lx - 5, g - 16), (lx + 5, g - 16)], 1.0, False)
    e.shape([(rx0 - 4, ry - 3), (rx1 + 4, ry - 3), (rx1 + 4, ry + 2), (rx0 - 4, ry + 2)], 0.5, 0.0, 1.3, 1.0)
    for k, bx in enumerate((574, 588, 600, 614, 626, 640)):
        lean = 14 + (k % 2) * 4
        by2 = ry - 2
        L = math.hypot(lean, g - by2)
        ux, uy = lean / L, -(g - by2) / L
        tipx, tipy = bx + ux * (L + 40), g + uy * (L + 40)
        e.stroke([(bx, g + 1), (tipx, tipy)], 1.3, False)
        nx, ny = -uy, ux
        e.shape([(tipx + nx * 2.4, tipy + ny * 2.4), (tipx + ux * 13, tipy + uy * 13), (tipx - nx * 2.4, tipy - ny * 2.4), (tipx - ux * 3, tipy - uy * 3)], 0.85, 0.0, 1.2, 0.8)

    # tarcza strzelnicza oparta o snopek slomy
    tx, ty = 712, g - 44
    shadow(tx - 4, tx + 44, 5, 0.7)
    e.shape([(tx - 22, g), (tx - 20, g - 22), (tx + 20, g - 22), (tx + 22, g)], e.lin(tx - 22, 0, tx + 22, 0, 0.2, 0.7), 1.5708, 1.6, 1.2, cross=0.7)
    e.stroke([(tx - 21, g - 11), (tx + 21, g - 11)], 0.9, False)
    for r, tone in ((22, 0.22), (15, 0.62), (8, 0.22), (3, 0.95)):
        m = e.ellipse_mask(tx, ty, r * 0.85, r)
        e.clear(m)
        e.hatch(m, tone, 0.6, 1.7, cross=0.7)
        e.curve(lambda u, r=r: (tx + r * 0.85 * math.cos(2 * math.pi * u), ty + r * math.sin(2 * math.pi * u)), 30, 1.0, False)
    e.stroke([(tx + 34, ty - 14), (tx + 4, ty - 2)], 1.0, True)
    e.stroke([(tx + 34, ty - 14), (tx + 30, ty - 18)], 0.7, True)
    e.stroke([(tx + 34, ty - 14), (tx + 29, ty - 11)], 0.7, True)


def sc_wait(e):
    """Recenzja r5 pkt 7 (czekanie bez wlasnej ryciny): czekanie w osadzie - brama miejska z droga, przed nia lawa z klepsydra
    i tobolkiem, slup drogowy; cienie rzucone w prawo."""
    g = 164
    e.hills(118, 16, 0.10, 4, sp=3.0)
    e.ground(g, tone=0.24, seed=4)
    e.wall(150, 300, g - 4, 46, 0.26)
    e.wall(420, 600, g - 4, 46, 0.26)
    e.tower(286, g - 4, 40, 82, cone=False, crenel=True)
    e.tower(390, g - 4, 40, 82, cone=False, crenel=True)
    gx0, gx1, gt = 326, 390, g - 70
    e.shape([(gx0, g - 4), (gx0, gt), (gx1, gt), (gx1, g - 4)], e.lin(gx0, 0, gx1, 0, 0.14, 0.42), 1.5708, 2.2, 1.4, cross=0.7, ang2=0.0)
    e.stones(gx0 + 1, gt + 2, gx1 - 1, g - 5, 6, 12, 0.45)
    arch = [(gx0 + 12, g - 4)] + [(358 + 20 * math.cos(t), g - 30 - 26 * math.sin(t)) for t in np.linspace(math.pi, 0, 16)] + [(gx1 - 12, g - 4)]
    e.shape(arch, e.lin(0, g - 56, 0, g, 0.95, 0.8), 0.6, 1.7, 1.4, cross=0.4, ang2=-0.7)
    for k in range(5):   # krata brony
        e.stroke([(342 + k * 8, g - 50 + abs(k - 2) * 3), (342 + k * 8, g - 26)], 0.9, False)
    e.flag(306, g - 86, 18, 16)
    e.flag(410, g - 86, 18, 16)
    e.stroke([(338, g + 1), (250, g + 26)], 1.0, True)   # droga do bramy
    e.stroke([(378, g + 1), (470, g + 26)], 1.0, True)
    # lawa (lewy przod) z cieniem
    bx, by = 70, g - 20
    m = e.mask([(bx + 90, g + 1), (bx + 140, g + 1), (bx + 140, g + 5), (bx + 90, g + 5)])
    e.hatch(m, 0.7, 0.0, 1.6, cross=0.6)
    e.shape([(bx, by - 4), (bx + 92, by - 4), (bx + 96, by + 2), (bx + 4, by + 2)], e.lin(bx, 0, bx + 96, 0, 0.2, 0.6), 0.0, 1.5, 1.2, cross=0.7)
    for lx in (bx + 10, bx + 84):
        e.shape([(lx, by + 2), (lx + 5, by + 2), (lx + 6, g), (lx - 1, g)], 0.8, 1.5708, 1.3, 1.0)
    # klepsydra na lawie
    hx, hy = bx + 30, by - 4
    e.shape([(hx - 9, hy), (hx + 9, hy), (hx + 9, hy - 3), (hx - 9, hy - 3)], 0.7, 0.0, 1.2, 0.9)
    e.shape([(hx - 9, hy - 33), (hx + 9, hy - 33), (hx + 9, hy - 36), (hx - 9, hy - 36)], 0.7, 0.0, 1.2, 0.9)
    e.stroke([(hx - 7, hy - 3), (hx - 7, hy - 33)], 1.0, False)
    e.stroke([(hx + 7, hy - 3), (hx + 7, hy - 33)], 1.0, False)
    glass = [(hx - 5, hy - 33), (hx + 5, hy - 33), (hx + 1, hy - 18), (hx + 5, hy - 3), (hx - 5, hy - 3), (hx - 1, hy - 18)]
    e.stroke(glass + [glass[0]], 0.8, False)
    m = e.mask([(hx - 4, hy - 4), (hx + 4, hy - 4), (hx, hy - 10)])
    e.hatch(m, 0.8, 0.0, 1.0, cross=1.0)
    m = e.mask([(hx - 3, hy - 28), (hx + 3, hy - 28), (hx, hy - 21)])
    e.hatch(m, 0.8, 0.0, 1.0, cross=1.0)
    e.stroke([(hx, hy - 20), (hx, hy - 10)], 0.4, False)
    # tobolek na lawie
    m = e.ellipse_mask(bx + 64, by - 12, 14, 9)
    e.clear(m)
    e.hatch(m, e.cyl(bx + 50, bx + 78, 0.15, 0.85), 1.2, 1.6, cross=0.65)
    e.curve(lambda u: (bx + 64 + 14 * math.cos(2 * math.pi * u), by - 12 + 9 * math.sin(2 * math.pi * u)), 30, 1.1, False)
    e.stroke([(bx + 56, by - 19), (bx + 62, by - 26), (bx + 68, by - 20)], 1.0, True)
    # drzewo i slup drogowy po prawej
    e.tree(690, g, 78, 0.55, 'round')
    e.shape([(612, g), (612, g - 44), (617, g - 44), (617, g)], e.cyl(612, 617, 0.2, 0.9), 1.5708, 1.2, 1.0)
    e.shape([(605, g - 40), (640, g - 40), (646, g - 35), (640, g - 30), (605, g - 30)], 0.45, 0.0, 1.4, 1.0)


SCENES = {'barracks': sc_barracks, 'wait': sc_wait, 'village': sc_village, 'castle': sc_castle, 'town': sc_town, 'dungeon': sc_dungeon, 'tavern': sc_tavern,
          'keep': sc_keep, 'camp': sc_camp, 'hideout': sc_hideout, 'arena': sc_arena, 'port': sc_port}


def engraving(kind):
    e = Eng(len(kind) * 7 + 1)
    SCENES[kind](e)
    if kind == 'dungeon':
        return e.render(fade_x=90, fade_top=14, fade_bot=10)
    return e.render()
