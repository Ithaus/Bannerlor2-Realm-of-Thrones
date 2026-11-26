using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 624z - PISMO NA PERGAMINIE dla krolestwa i encyklopedii (wady z przegladu zdjec at-623z2):
    ///  - kolory znaczeniowe zostaja: jasna zielen gry (zmiana dodatnia "(+5)") -&gt; zielen arrasu, jasna czerwien -&gt; rubryka; reszta jasnego pisma -&gt; atrament;
    ///  - linki (style "Link*") -&gt; rubryka zawsze, takze ciemniejsze niz prog 0,6 (Link.Clan #5876A3 - blady niebieski na pergaminie);
    ///  - pismo przemalowane na atrament traci obrys, poswiate, rozmycie i cien gry (Kingdom.NameTitle.Text: obrys 0,5; Clan.Leader.Text: rozmycie 0,5) -
    ///    przy ciemnym pismie zlewaly litery w plame.
    /// Tylko we WLASNYCH klonach pedzli (Scr624Ctx.Own/CloneOf) - wylaczenie przywraca pedzle gry.
    /// </summary>
    internal static partial class ScreenSkin624
    {
        // ------------------------------------------------------------ 299r4 (R3-65): PISMO B - kapitaliki szeryfowe jako czcionka gry

        internal const string PismoName = "ArmPismoB";
        private static TaleWorlds.TwoDimension.Font _pismo;
        private static bool _pismoTried;
        private static readonly BarSkinAssets623 _pismoBag = new BarSkinAssets623();

        /// <summary>299r4 (R3-65, kryt-r3: "kroj sans vanilla w naglowkach kafli, tytule, zakladkach, FOCUS POINTS"): czcionka bitmapowa
        /// "ArmPismoB" z Ekrany624/6_leather_iron/postac/pismo_b.fnt + pismo_b.png (tools/stylB/postacB/pismo.py: Palatino Bold jak makieta,
        /// male litery = kapitaliki). Gra laduje czcionki tylko z arkuszy sprite - tu wlasny SpriteCategory z jedna tekstura (LoadTex z kontrola
        /// bajtow) i SpritePart na caly arkusz; Font.TryLoadFontFromPath czyta .fnt (XML), FontSprite ustawiany odbiciem, czcionka dopisana do
        /// FontFactory (_bitmapFonts) - GetMappedFontForLocalization szuka po nazwie. Raz na sesje gry. Brak plikow / odbicia / tekstury - null
        /// (log raz; ChBSerifFont zostaje przy Galahad). Czcionka bez arkusza NIGDY nie trafia do fabryki (pusty FontSprite = wywrotka napisu).</summary>
        internal static TaleWorlds.TwoDimension.Font PismoFont()
        {
            if (_pismoTried) return _pismo;
            _pismoTried = true;
            string why = null;
            try
            {
                var ff = UIResourceManager.FontFactory;
                if (ff == null) { why = "brak FontFactory"; return null; }
                var fBitmap = typeof(FontFactory).GetField("_bitmapFonts", BindingFlags.Instance | BindingFlags.NonPublic);
                var fonts = fBitmap != null ? fBitmap.GetValue(ff) as Dictionary<string, TaleWorlds.TwoDimension.Font> : null;
                if (fonts == null) { why = "FontFactory._bitmapFonts nie istnieje"; return null; }
                TaleWorlds.TwoDimension.Font have;
                if (fonts.TryGetValue(PismoName, out have) && have != null && have.FontSprite != null && have.FontSprite.Texture != null) { _pismo = have; return _pismo; }
                string dir = StoryPictures.Dir(Path.Combine("Ekrany624", Path.Combine("6_leather_iron", "postac")));
                string fnt = Path.Combine(dir, "pismo_b.fnt"), png = Path.Combine(dir, "pismo_b.png");
                if (!File.Exists(fnt)) { why = "brak " + fnt; return null; }
                int w, h;
                var tex = BarSkinAssets623.LoadTex(_pismoBag, png, out w, out h, out why);
                if (tex == null) return null;
                var cat = new TaleWorlds.TwoDimension.SpriteCategory("arm_pismo_b", 1);
                cat.SheetSizes[0] = new Vec2i(w, h);
                cat.SpriteSheets.Add(tex);
                var pLoaded = typeof(TaleWorlds.TwoDimension.SpriteCategory).GetProperty("IsLoaded", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var setLoaded = pLoaded != null ? pLoaded.GetSetMethod(true) : null;
                if (setLoaded == null) { why = "SpriteCategory.IsLoaded bez settera"; return null; }
                setLoaded.Invoke(cat, new object[] { true });
                var part = new TaleWorlds.TwoDimension.SpritePart("arm_pismo_b", cat, w, h) { SheetID = 1, SheetX = 0, SheetY = 0 };
                part.UpdateInitValues();
                if (part.Texture == null) { why = "arkusz pisma bez tekstury"; return null; }
                var f = new TaleWorlds.TwoDimension.Font(PismoName);
                if (!f.TryLoadFontFromPath(fnt, UIResourceManager.SpriteData ?? new TaleWorlds.TwoDimension.SpriteData("arm_pismo"))) { why = "zly plik " + fnt; return null; }
                var pSprite = typeof(TaleWorlds.TwoDimension.Font).GetProperty("FontSprite", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var setSprite = pSprite != null ? pSprite.GetSetMethod(true) : null;
                if (setSprite == null) { why = "Font.FontSprite bez settera"; return null; }
                setSprite.Invoke(f, new object[] { part });
                if (f.FontSprite == null || f.Size <= 0 || f.Characters == null || f.Characters.Count < 60 || !f.Characters.ContainsKey(0)) { why = "czcionka niepelna"; return null; }
                fonts[PismoName] = f;
                _pismo = f;
                Log.Info(P + "pismo B (kapitaliki szeryfowe) wczytane: " + f.Characters.Count + " znakow, arkusz " + w + "x" + h + " (R3-65).");
                return _pismo;
            }
            catch (Exception e) { why = e.GetType().Name + ": " + e.Message; _pismo = null; return null; }
            finally
            {
                if (_pismo == null && why != null) Log.Info(P + "pismo B NIE wczytane - " + why + "; naglowki w kroju Galahad.");
            }
        }

        private static readonly Color PzLinkHoverDef = Color.ConvertStringToColor("#A3402CFF");
        private static Color PzLinkHover { get { return Ink624.Pal("link_hover", PzLinkHoverDef); } }   // 299: z manifestu stylu ekranow
        private static readonly List<Widget> _pzWalk = new List<Widget>();

        /// <summary>Jasna zielen (zmiana dodatnia gry).</summary>
        private static bool PzGreen(Color c) { return c.Green > c.Red + 0.12f && c.Green > c.Blue + 0.12f; }

        /// <summary>Jasna czerwien (ostrzezenie gry).</summary>
        private static bool PzRed(Color c) { return c.Red > c.Green + 0.25f && c.Red > c.Blue + 0.25f; }

        private static bool PzLink(Style st) { return st != null && st.Name != null && st.Name.StartsWith("Link", StringComparison.Ordinal); }

        /// <summary>Pedzel gry ma jasne pismo (prog 0,6) - albo link (links), ktory na pergaminie i tak dostaje rubryke.</summary>
        private static bool PzNeeds(Brush game, bool links)
        {
            if (game == null) return false;
            foreach (var st in game.Styles)
            {
                if (st == null) continue;
                if (Ink624.Lum(st.FontColor) > 0.6f) return true;
                if (links && PzLink(st) && !PzInkLike(st.FontColor)) return true;
            }
            return false;
        }

        /// <summary>Kolor juz atramentowy (nasz) - bez ponownej zmiany.</summary>
        private static bool PzInkLike(Color c)
        {
            return c == Ink624.Text || c == Ink624.Rubric || c == Ink624.Green || c == PzLinkHover || c == Ink624.Desc || c == Ink624.Faded;
        }

        /// <summary>We wlasnym klonie own: kolory pisma z pedzla gry game (styl o tej samej nazwie) - jasne -&gt; atrament/zielen/rubryka, linki -&gt; rubryka;
        /// alfa pisma gry zostaje. Gdy cos przemalowane - bez obrysu, poswiaty, rozmycia i cienia we wszystkich stylach. Zwraca true, gdy przemalowane.</summary>
        internal static bool PzInkBrush(Brush own, Brush game, bool links)
        {
            if (own == null) return false;
            bool any = false;
            foreach (var st in own.Styles)
            {
                if (st == null) continue;
                var gs = game != null ? game.GetStyle(st.Name) : null;
                var src = gs != null ? gs.FontColor : st.FontColor;
                Color to;
                if (links && PzLink(st))
                {
                    if (PzInkLike(src)) continue;
                    to = st.Name.IndexOf("MouseOver", StringComparison.Ordinal) >= 0 ? PzLinkHover : Ink624.Rubric;
                }
                else if (Ink624.Lum(src) > 0.6f) to = PzGreen(src) ? Ink624.Green : PzRed(src) ? Ink624.Rubric : Ink624.Text;
                else continue;
                var nc = new Color(to.Red, to.Green, to.Blue, src.Alpha);
                if (st.FontColor != nc) st.FontColor = nc;
                any = true;
            }
            if (any) PzStrip(own);
            return any;
        }

        /// <summary>Bez obrysu, poswiaty, rozmycia i cienia (pismo atramentem na jasnym tle) - we wszystkich stylach wlasnego klonu.</summary>
        internal static void PzStrip(Brush b)
        {
            if (b == null) return;
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                if (st.TextOutlineAmount != 0f) st.TextOutlineAmount = 0f;
                if (st.TextGlowRadius != 0f) st.TextGlowRadius = 0f;
                if (st.TextBlur != 0f) st.TextBlur = 0f;
                if (st.TextShadowOffset != 0f) st.TextShadowOffset = 0f;
            }
        }

        /// <summary>Jeden napis: wlasny klon z pismem na pergamin (PzInkBrush). Pismo gry ciemne (bez potrzeby przemalowania) - bez zmian.</summary>
        internal static void PzInkOne(Scr624Ctx c, BrushWidget w, bool links)
        {
            if (w == null) return;
            var game = c.GameBrush(w);
            if (game == null) return;
            if (!PzNeeds(game, links)) return;
            var b = c.Own(w);
            if (b != null) PzInkBrush(b, game, links);
        }

        /// <summary>Zamiast InkPass (krolestwo): kazdy TextWidget/RichTextWidget pod root z jasnym pismem albo linkiem - PzInkBrush we wlasnym klonie.
        /// except - poddrzewa na ciemnym tle. Widzet raz na przeglad (SeenNow). Zwraca liczbe przemalowanych napisow.</summary>
        internal static int PzInk(Scr624Ctx c, Widget root, Func<Widget, bool> except, bool links)
        {
            if (c == null || root == null) return 0;
            int n = 0;
            _pzWalk.Clear();
            _pzWalk.Add(root);
            for (int i = 0; i < _pzWalk.Count && _pzWalk.Count < 6000; i++)
            {
                var w = _pzWalk[i];
                if (except != null && except(w)) continue;
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) _pzWalk.Add(ch); }
                if (!(w is TextWidget) && !(w is RichTextWidget)) continue;
                if (c.SeenNow(w)) continue;
                var bw = (BrushWidget)w;
                var game = c.GameBrush(bw);
                if (!PzNeeds(game, links)) continue;
                var b = c.Own(bw);
                if (b != null && PzInkBrush(b, game, links)) n++;
            }
            _pzWalk.Clear();
            return n;
        }
    }
}
