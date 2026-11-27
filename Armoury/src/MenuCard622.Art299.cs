using System;
using System.Collections.Generic;
using System.IO;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;
using UiTex = TaleWorlds.TwoDimension.Texture;

namespace Armoury
{
    /// <summary>
    /// 299r4 (kryt-r3 R3-69/70/71/76/78) - WLASNA GRAFIKA KART B z Images\Card5\6_leather_iron\b (generator tools/stylB/karty_b4.py): rama karty
    /// card_frame (299r5 R4-68: wspolna rama B jak 624 - zelazo 11 j. + mosiadz 3 j., kute naroza-okucia L 56 j. z guzem), cien card_shadow, suwak B (scroll_track, scroll_knob),
    /// znaki instytucji w kartuszu (emblem_bank, emblem_qohor, emblem_crown), ryciny sepia (engr_*) i mosiezny grot strzalki Esc (esc_arrow).
    /// Tabela obrazkow (rozmiar w grze, 9-slice w px PNG) jest TU, nie w manifest.json - test kopiuje do gry tylko pliki PNG.
    /// Tekstury wczytywane przy pierwszym uzyciu (walidacja bajtow - dysk C zeruje pliki), w pamieci do konca kampanii albo zmiany stylu (GameEnd).
    /// Brak/zly plik - log raz, Get = null: wolajacy zostaje przy grafice 299r3 (Ekrany624 frame_b, scroll_track...).
    /// </summary>
    internal static class CardArt299
    {
        private const string P = "Karty B (299r4): ";
        private const string Sub = "b";

        private struct Spec { public float W, H; public int L, R, T, B; }

        // nazwa -> rozmiar w grze (j.) i 9-slice (px PNG; 0 - bez); obrazki 4K (2 px na jednostke, znaki 4 px)
        private static readonly Dictionary<string, Spec> _spec = new Dictionary<string, Spec>(StringComparer.Ordinal)
        {
            { "card_frame", new Spec { W = 144f, H = 144f, L = 112, R = 112, T = 112, B = 112 } },
            { "card_shadow", new Spec { W = 104f, H = 104f, L = 104, R = 104, T = 104, B = 104 } },
            { "scroll_track", new Spec { W = 10f, H = 80f, T = 18, B = 18 } },
            { "scroll_knob", new Spec { W = 16f, H = 32f } },
            { "emblem_bank", new Spec { W = 55f, H = 67f } },
            { "emblem_qohor", new Spec { W = 55f, H = 67f } },
            { "emblem_crown", new Spec { W = 55f, H = 67f } },
            { "esc_arrow", new Spec { W = 20f, H = 26f } },   // 299r5 (R4-73): grot 20 x 26 j. bez plakietki
        };
        internal static readonly string[] Engravings = { "village", "castle", "town", "dungeon", "tavern", "keep", "camp", "hideout", "arena", "port", "barracks", "wait" };   // recenzja r5 pkt 7: czekanie w miescie/zamku - wlasna rycina

        internal const float FrameInset = 8f;     // pergamin spod ramy od 8 j. (pod listwa mosiezna, bez szpary)
        internal const float FrameW = 14f;        // rama 14 j. - tresc od 16 j.
        internal const float ShadowPad = 36f;     // card_shadow: (208 - 64) / 2 / 2 j.

        private static BarSkinAssets623 _bag;
        private static readonly Dictionary<string, Sprite> _one = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Sprite[]> _nine = new Dictionary<string, Sprite[]>(StringComparer.Ordinal);
        private static readonly Dictionary<string, int[]> _px = new Dictionary<string, int[]>(StringComparer.Ordinal);
        private static readonly HashSet<string> _bad = new HashSet<string>(StringComparer.Ordinal);
        private static string _dir;

        private static string Dir()
        {
            if (_dir != null) return _dir;
            try { _dir = StoryPictures.Dir(Path.Combine(Path.Combine(Card5.Dir, StylB299.Folder), Sub)) ?? ""; } catch { _dir = ""; }
            return _dir;
        }

        private static Spec SpecOf(string name)
        {
            Spec s;
            if (_spec.TryGetValue(name, out s)) return s;
            if (name.StartsWith("engr_", StringComparison.Ordinal)) return new Spec { W = 388f, H = 96f };
            return new Spec { W = 0f };
        }

        private static bool Tex(string name, out UiTex tex, out int tw, out int th)
        {
            tex = null; tw = th = 0;
            if (!StylB299.On || _bad.Contains(name)) return false;
            string d = Dir();
            if (string.IsNullOrEmpty(d)) { _bad.Add(name); return false; }
            try
            {
                if (_bag == null) _bag = new BarSkinAssets623();
                string why;
                tex = BarSkinAssets623.LoadTex(_bag, Path.Combine(d, name + ".png"), out tw, out th, out why);
                if (tex == null) { _bad.Add(name); Log.Info(P + "obrazek " + name + " NIE wczytany (" + why + ") - zostaje grafika 299r3."); return false; }
                return true;
            }
            catch (Exception e) { _bad.Add(name); Log.Info(P + "obrazek " + name + " NIE wczytany - " + e.GetType().Name + ": " + e.Message + "."); return false; }
        }

        private static ArmAtlasSprite623 Cut(string nm, UiTex tex, int tw, int th, double x, double y, double w, double h, double gw, double gh)
        {
            var min = new Vec2((float)((x + 0.5) / tw), (float)((y + 0.5) / th));
            var max = new Vec2((float)((x + w - 0.5) / tw), (float)((y + h - 0.5) / th));
            return new ArmAtlasSprite623(nm, tex, Math.Max(1, (int)Math.Round(gw)), Math.Max(1, (int)Math.Round(gh)), min, max);
        }

        /// <summary>Caly obrazek jako sprite (rozmiar w grze z tabeli); null - styl nie B albo brak pliku.</summary>
        internal static Sprite Get(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            Sprite s;
            if (_one.TryGetValue(name, out s)) return StylB299.On ? s : null;
            var sp = SpecOf(name);
            if (sp.W <= 0f) return null;
            UiTex tex; int tw, th;
            if (!Tex(name, out tex, out tw, out th)) return null;
            s = Cut("arm299c_" + name, tex, tw, th, 0, 0, tw, th, sp.W, sp.H);
            _one[name] = s;
            return s;
        }

        /// <summary>9 wycinkow (TL, T, TR, L, C, R, BL, B, BR) albo 3 pionowe (gora, srodek, dol - L = R = 0); brzegi w jednostkach gry.</summary>
        internal static Sprite[] Nine(string name, out float l, out float r, out float t, out float b)
        {
            l = r = t = b = 0f;
            var sp = SpecOf(name);
            if (sp.W <= 0f) return null;
            Sprite[] c;
            if (!_nine.TryGetValue(name, out c))
            {
                UiTex tex; int tw, th;
                if (!Tex(name, out tex, out tw, out th)) return null;
                double qx = sp.W / tw, qy = sp.H / th;
                double pl = sp.L, pr = sp.R, pt = sp.T, pb = sp.B, mw = tw - pl - pr, mh = th - pt - pb;
                double gl = pl * qx, gr = pr * qx, gt = pt * qy, gb = pb * qy;
                string nm = "arm299c_" + name;
                c = new Sprite[]
                {
                    Cut(nm + "_tl", tex, tw, th, 0, 0, pl, pt, gl, gt),
                    Cut(nm + "_t", tex, tw, th, pl, 0, mw, pt, Math.Max(1, sp.W - gl - gr), gt),
                    Cut(nm + "_tr", tex, tw, th, tw - pr, 0, pr, pt, gr, gt),
                    Cut(nm + "_l", tex, tw, th, 0, pt, pl, mh, gl, Math.Max(1, sp.H - gt - gb)),
                    Cut(nm + "_c", tex, tw, th, pl, pt, mw, mh, Math.Max(1, sp.W - gl - gr), Math.Max(1, sp.H - gt - gb)),
                    Cut(nm + "_r", tex, tw, th, tw - pr, pt, pr, mh, gr, Math.Max(1, sp.H - gt - gb)),
                    Cut(nm + "_bl", tex, tw, th, 0, th - pb, pl, pb, gl, gb),
                    Cut(nm + "_b", tex, tw, th, pl, th - pb, mw, pb, Math.Max(1, sp.W - gl - gr), gb),
                    Cut(nm + "_br", tex, tw, th, tw - pr, th - pb, pr, pb, gr, gb),
                };
                _nine[name] = c;
                _px[name] = new[] { tw, th };
            }
            if (!StylB299.On) return null;
            int[] wh = _px[name];
            float kx = sp.W / Math.Max(1, wh[0]), ky = sp.H / Math.Max(1, wh[1]);
            l = sp.L * kx; r = sp.R * kx; t = sp.T * ky; b = sp.B * ky;
            return c;
        }

        /// <summary>Widzet 9 wycinkow (srodek: fill - np. pergamin 4K przycinany, przy inset j. od brzegu) albo 3 wycinki pionowe.</summary>
        internal static Widget Build9(UIContext ctx, string name, Sprite fill, float inset)
        {
            if (ctx == null) return null;
            float l, r, t, b;
            var n9 = Nine(name, out l, out r, out t, out b);
            if (n9 == null) return null;
            var s = (Sprite[])n9.Clone();
            if (fill != null) s[4] = fill;
            Widget w;
            if (l <= 0f && r <= 0f)
            {
                w = new Widget(ctx) { DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
                w.AddChild(new Widget(ctx) { Sprite = s[1], DoNotAcceptEvents = true, WidthSizePolicy = SizePolicy.StretchToParent, HeightSizePolicy = SizePolicy.Fixed, SuggestedHeight = t, VerticalAlignment = VerticalAlignment.Top });
                w.AddChild(new Widget(ctx) { Sprite = s[4], DoNotAcceptEvents = true, WidthSizePolicy = SizePolicy.StretchToParent, HeightSizePolicy = SizePolicy.StretchToParent, MarginTop = t, MarginBottom = b });
                w.AddChild(new Widget(ctx) { Sprite = s[7], DoNotAcceptEvents = true, WidthSizePolicy = SizePolicy.StretchToParent, HeightSizePolicy = SizePolicy.Fixed, SuggestedHeight = b, VerticalAlignment = VerticalAlignment.Bottom });
            }
            else w = Scr624Ctx.Slices9(ctx, s, l, r, t, b, fill != null ? inset : -1f);
            if (w != null) { w.DoNotAcceptEvents = true; w.DoNotPassEventsToChildren = true; }
            return w;
        }

        /// <summary>Rycina sepia dla rodzaju miejsca (village, castle, ... ) - null, gdy brak.</summary>
        internal static Sprite Engraving(string kind) { return string.IsNullOrEmpty(kind) ? null : Get("engr_" + kind); }

        internal static void GameEnd()
        {
            _one.Clear(); _nine.Clear(); _bad.Clear(); _px.Clear(); _dir = null;
            if (_bag != null) { try { _bag.Release(); } catch { } _bag = null; }
        }

    }
}
