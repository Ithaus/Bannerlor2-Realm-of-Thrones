using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 624m-e - DUZE OKNA BANNER KINGS NA PERGAMINIE (klucz MCM BkWindowsParchment624, domyslnie TAK; czytany przy kazdym otwarciu okna).
    /// Okna: Demesne management (film PopulationWindow - zakladki Overview / Economy / Demesne / Military / Religion), Demesne hierarchy (TitlesWindow),
    /// Estates (EstatesWindow), Culture (CultureTabWindow). Village projects (VillageProjectWindow) zostaje oknem BK - w srodku sa ciemne karty
    /// projektow z prefabow gry (DevelopmentItem), napis atramentem bylby na nich nieczytelny.
    /// DROGA (dekompilacja BK BannerKingsMapView.CreateLayout): BK tworzy warstwe "BannerKingsMapView" i wola GauntletLayer.LoadMovie(nazwa filmu, VM BK).
    /// Prefiks Harmony na GauntletLayer.LoadMovie(string, ViewModel): tylko gdy warstwa to "BannerKingsMapView", VM jest z BK i film jest jednym z czterech -
    /// wczytuje NASZA kopie prefabu (GUI/Prefabs/Arm624Bk*.xml, ten sam VM, te same wiazania i komendy; kopie robi mechanicznie
    /// tools/bk624/gen_bk_parch.py: jasne napisy -> klony pedzli atramentem, ciemne tlo -> papier arm_tip623_paper na kolorze pergaminu, ramka gry -> ramka
    /// atramentem, przyciski -> lekki cien atramentu ze stanami najechania/wylaczenia). Okna BK, VM i dane - bez zmian; nic w zapisie.
    /// ZAPAS (zawsze okno BK, linia logu raz na okno):
    ///   - suma SHA-256 ktoregokolwiek oryginalnego prefabu BK tego okna inna niz przy robieniu kopii (aktualizacja BK) albo plik nieczytelny;
    ///   - brak naszego pliku albo prefab nieznany fabryce widzetow;
    ///   - pedzle Arm624Bk.* nieudane (pedzel zrodlowy gry nie istnieje);
    ///   - wyjatek przy wczytaniu naszej kopii - okno BK od razu, nasza kopia tego okna wylaczona do konca sesji.
    /// Klucz NIE = dokladnie okna BK (prefiks przepuszcza wywolanie).
    /// </summary>
    internal static class BkParch624
    {
        internal const string LayerName = "BannerKingsMapView";
        internal const string Prefix = "Arm624Bk";
        private const string BkModule = "BannerKings.Redux";

        private struct Src
        {
            public readonly string Rel, Sha;
            public Src(string rel, string sha) { Rel = rel; Sha = sha; }
            public string Short { get { string f = Rel.Substring(Rel.LastIndexOf('/') + 1); return f.Substring(0, f.Length - 4); } }
        }

        // sumy oryginalow BK 2026-11-19 (tools/bk624/gen_bk_parch.py wypisuje je przy robieniu kopii)
        private static readonly Src[] Sources =
        {
            new Src("PopulationWindow.xml", "7c8501c5cda2e107"),
            new Src("Settlements/Management/OverviewPanel.xml", "6e2015af725d6750"),
            new Src("Settlements/Management/EconomyPanel.xml", "9e384363940fb1da"),
            new Src("Settlements/Management/DemesnePanel.xml", "269cc78180ca4f18"),
            new Src("Settlements/Management/MilitaryPanel.xml", "f9a8be2c8be9d51f"),
            new Src("Settlements/Management/ReligionPanel.xml", "c034dc7551a0a041"),
            new Src("Items/InformationElement.xml", "0778792a48bbafb3"),
            new Src("Items/CultureElement.xml", "c5d9dd6df6150594"),
            new Src("Items/PopulationClassElement.xml", "dd6bf243c8f411df"),
            new Src("Settlements/TitlesWindow.xml", "b02034418444caee"),
            new Src("Kingdom/Demesne/DemesneHierarchy.xml", "a1db4bdd877ea73e"),
            new Src("Items/TitleElement.xml", "57003d23ab2a5311"),
            new Src("Settlements/EstatesWindow.xml", "86756ce30807bb3a"),
            new Src("Innovation/CultureTabWindow.xml", "3d7e4737b25b9014"),
            new Src("Innovation/InnovationsTree.xml", "838ace21910eb5eb"),
            new Src("Innovation/InnovationElement.xml", "15c992e1292bc8bd"),
        };

        private sealed class Win
        {
            public readonly string Movie;
            public readonly string[] Parts;   // krotkie nazwy prefabow BK, z ktorych sklada sie okno (pierwszy = film)
            public int State;                 // 0 nie sprawdzano, 1 gotowe, -1 zapas (okno BK) do konca sesji
            public int Shown;
            public Win(string movie, params string[] parts) { Movie = movie; Parts = parts; }
        }

        private static readonly Win[] Windows =
        {
            new Win("PopulationWindow", "PopulationWindow", "OverviewPanel", "EconomyPanel", "DemesnePanel", "MilitaryPanel", "ReligionPanel",
                    "InformationElement", "CultureElement", "PopulationClassElement"),
            new Win("TitlesWindow", "TitlesWindow", "DemesneHierarchy", "TitleElement", "InformationElement"),
            new Win("EstatesWindow", "EstatesWindow", "InformationElement"),
            new Win("CultureTabWindow", "CultureTabWindow", "InnovationsTree", "InnovationElement", "InformationElement"),
        };

        // pedzle napisow BK/gry -> klon atramentem "Arm624Bk." + nazwa (lista = INK w gen_bk_parch.py)
        private static readonly string[] InkBrushes =
        {
            "Clan.Leader.Text", "Clan.TabControl.Text", "Encyclopedia.SubPage.Info.Text", "Encyclopedia.SubPage.Title.Text",
            "Encyclopedia.SubPage.Header.Text", "Encyclopedia.SubPage.Element.Name.Text", "OverlayPopup.ButtonText",
            "TownManagement.Project.Name.Text", "TownManagement.Description.Title.Text", "TownManagement.Description.Value.Text",
            "Settlement.Property.PositiveChange.Text",
        };
        private const string BrushNegative = "Arm624Bk.Negative";
        private const string BrushButton = "Arm624Bk.Button";
        private const string BrushLine = "Arm624Bk.Line";
        private const string BrushLineAlt = "Arm624Bk.LineAlt";

        private static bool _inside;
        private static bool _brushTried, _brushOk;
        private static int _swapped, _fallbacks, _stumbles;
        private static readonly Dictionary<string, string> _shaCache = new Dictionary<string, string>();

        /// <summary>Stan do raportu/autotestu (G, etap 206).</summary>
        internal static string StatusText
        {
            get
            {
                var sb = new System.Text.StringBuilder();
                sb.Append(BkParch624Patch.Patched ? "latka wpieta" : "latka NIE wpieta");
                sb.Append(", podmian ").Append(_swapped).Append(", zapasow ").Append(_fallbacks);
                foreach (var w in Windows) sb.Append(", ").Append(w.Movie).Append(' ').Append(w.State > 0 ? "gotowe" : w.State < 0 ? "ZAPAS" : "-");
                return sb.ToString();
            }
        }

        // ------------------------------------------------------------ latka (wolana z BkParch624Patch.Prefix)

        /// <summary>true = przepusc do oryginalu; false = wczytana nasza kopia (result ustawiony).</summary>
        internal static bool Pre(GauntletLayer layer, string movieName, ViewModel dataSource, ref GauntletMovieIdentifier result)
        {
            if (_inside || layer == null || movieName == null || dataSource == null) return true;
            Win w = null;
            try
            {
                for (int i = 0; i < Windows.Length; i++) if (Windows[i].Movie == movieName) { w = Windows[i]; break; }
                if (w == null || w.State < 0) return true;
                if (layer.Name != LayerName) return true;
                string ns = dataSource.GetType().Namespace;
                if (ns == null || !ns.StartsWith("BannerKings", StringComparison.Ordinal)) return true;
                if (!Settle624.BkWindowsParchment) return true;
                if (w.State == 0) w.State = Check(w);
                if (w.State < 0) return true;
                if (!Brushes()) { Fallback(w, "pedzle Arm624Bk nieudane", true); return true; }
                try { ParchTip623.Paper(); } catch { }   // papier w SpriteData (brak pliku = sam kolor pergaminu pod spodem)
            }
            catch (Exception e) { Stumble("Pre", e); return true; }

            string ours = Prefix + movieName;
            // recenzja 624m-e: GauntletMovie.Load dokleja wezel filmu do UIContext.Root zanim zbuduje widzety - przy wyjatku w polowie zostalby
            // (z czescia naszego okna) pod oknem BK; zapamietac liczbe dzieci i po bledzie odczepic wszystko, co doszlo
            Widget root = null;
            int before = -1;
            try { root = layer.UIContext != null ? layer.UIContext.Root : null; before = root != null ? root.ChildCount : -1; } catch { root = null; }
            _inside = true;
            try
            {
                var id = layer.LoadMovie(ours, dataSource);
                if (id != null && id.Movie != null && id.Movie.IsLoaded)
                {
                    result = id;
                    _swapped++;
                    if (w.Shown++ == 0) Log.Info("Okna BK na pergaminie (624m-e): " + movieName + " -> " + ours + " (VM " + dataSource.GetType().Name + ").");
                    return false;
                }
                if (id != null) { try { layer.ReleaseMovie(id); } catch { } }
                Detach(root, before);
                Fallback(w, "LoadMovie " + ours + " bez filmu", true);
            }
            catch (Exception e)
            {
                Log.Error("BkParch624.LoadMovie " + ours, e);
                Detach(root, before);
                Fallback(w, "wyjatek " + e.GetType().Name + " przy wczytaniu " + ours, true);
            }
            finally { _inside = false; }
            return true;
        }

        /// <summary>Po wyjatku w LoadMovie: odczepia od korzenia warstwy wezly dodane w trakcie nieudanego wczytania (okno BK wczyta sie na czysto).</summary>
        private static void Detach(Widget root, int before)
        {
            if (root == null || before < 0) return;
            try
            {
                for (int i = root.ChildCount - 1; i >= before; i--)
                {
                    var c = root.GetChild(i);
                    if (c != null) c.ParentWidget = null;
                }
            }
            catch (Exception e) { Stumble("Detach", e); }
        }

        private static void Fallback(Win w, string why, bool forSession)
        {
            _fallbacks++;
            if (forSession && w != null) w.State = -1;
            Log.Info("Okna BK na pergaminie (624m-e): " + (w != null ? w.Movie : "?") + " - " + why + "; okno Banner Kings" + (forSession ? " do konca sesji." : "."));
        }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 3) Log.Error("BkParch624." + where + " (potkniecie " + _stumbles + ") - okno BK", e);
        }

        // ------------------------------------------------------------ gotowosc okna: nasze pliki + sumy oryginalow BK

        private static int Check(Win w)
        {
            string why = null;
            try
            {
                foreach (string part in w.Parts)
                {
                    string ours = Prefix + part;
                    string file = MapVillageTooltip.ModulePath("GUI", "Prefabs", ours + ".xml");
                    if (file == null || !File.Exists(file)) { why = "brak pliku GUI/Prefabs/" + ours + ".xml"; break; }
                    if (!MovieKnown(ours)) { why = "prefab " + ours + " nieznany fabryce widzetow"; break; }
                    Src src = default(Src);
                    bool found = false;
                    foreach (var s in Sources) if (s.Short == part) { src = s; found = true; break; }
                    if (!found) { why = "brak sumy dla " + part; break; }
                    string have = Sha(src.Rel);
                    if (have != src.Sha)
                    {
                        why = "Banner Kings zmienil " + src.Rel + " (suma " + (have ?? "brak pliku") + ", kopia z " + src.Sha + ") - kopie odswiezyc tools/bk624/gen_bk_parch.py";
                        break;
                    }
                }
            }
            catch (Exception e) { why = "blad " + e.GetType().Name; }
            Log.Info("Okna BK na pergaminie (624m-e): " + w.Movie + (why == null ? " gotowe (" + w.Parts.Length + " prefabow, sumy BK zgodne)." : " - " + why + "; okno Banner Kings."));
            if (why != null) _fallbacks++;
            return why == null ? 1 : -1;
        }

        private static string Sha(string rel)
        {
            string h;
            if (_shaCache.TryGetValue(rel, out h)) return h;
            h = null;
            try
            {
                string p = Path.Combine(BasePath.Name, "Modules", BkModule, "GUI", "Prefabs");
                foreach (string s in rel.Split('/')) p = Path.Combine(p, s);
                if (File.Exists(p))
                {
                    byte[] b = File.ReadAllBytes(p);
                    using (var sha = System.Security.Cryptography.SHA256.Create())
                    {
                        byte[] d = sha.ComputeHash(b);
                        var sb = new System.Text.StringBuilder(16);
                        for (int i = 0; i < 8; i++) sb.Append(d[i].ToString("x2"));
                        h = sb.ToString();
                    }
                }
            }
            catch { h = null; }
            _shaCache[rel] = h;
            return h;
        }

        private static bool MovieKnown(string movie)
        {
            try
            {
                var pi = typeof(UIResourceManager).GetProperty("WidgetFactory", BindingFlags.Public | BindingFlags.Static);
                var wf = pi != null ? pi.GetValue(null, null) : null;
                var m = wf != null ? wf.GetType().GetMethod("IsCustomType", new[] { typeof(string) }) : null;
                return m != null && (bool)m.Invoke(wf, new object[] { movie });
            }
            catch { return false; }
        }

        // ------------------------------------------------------------ pedzle Arm624Bk.* (klony pedzli gry, raz na proces; przeladowanie pedzli = odtworzenie)

        private static Dictionary<string, Brush> BrushDict()
        {
            var bf = UIResourceManager.BrushFactory;
            if (bf == null) return null;
            var f = typeof(BrushFactory).GetField("_brushes", BindingFlags.NonPublic | BindingFlags.Instance);
            return f != null ? f.GetValue(bf) as Dictionary<string, Brush> : null;
        }

        private static bool Brushes()
        {
            var dict = BrushDict();
            if (dict == null) return false;
            if (_brushOk && dict.ContainsKey(BrushButton) && dict.ContainsKey(BrushLineAlt) && dict.ContainsKey("Arm624Bk.OverlayPopup.ButtonText")) return true;
            if (_brushTried && !_brushOk) return false;
            _brushTried = true;
            _brushOk = false;
            var bf = UIResourceManager.BrushFactory;
            bool ok = true;
            foreach (string n in InkBrushes) ok &= MakeInk(dict, bf, "Arm624Bk." + n, n, false);
            ok &= MakeInk(dict, bf, BrushNegative, "Encyclopedia.SubPage.Info.Text", true);
            ok &= MakeButton(dict, bf);
            ok &= MakeLine(dict, bf, BrushLine, "Encyclopedia.CharacterTree.Line");
            ok &= MakeLine(dict, bf, BrushLineAlt, "Encyclopedia.CharacterTree.Line.Alternative");
            _brushOk = ok;
            if (!ok) Log.Info("Okna BK na pergaminie (624m-e): czesc pedzli gry nie istnieje - okna Banner Kings.");
            return ok;
        }

        /// <summary>Klon pedzla napisu: kazdy styl atramentem (ParchGameTip623.Ink - odcien zostaje: zloto -> ciemny bursztyn, zielen -> ciemna zielen,
        /// biel -> atrament), bez poswiaty, obrysu, cienia i rozmycia (na jasnym papierze brudza). Pismo i rozmiar bez zmian. red = calosc ciemna czerwien.</summary>
        private static bool MakeInk(Dictionary<string, Brush> dict, BrushFactory bf, string name, string src, bool red)
        {
            try
            {
                var b = bf.GetBrush(src);
                if (b == null) { Log.Info("Okna BK na pergaminie (624m-e): brak pedzla gry " + src + "."); return false; }
                var c = b.Clone();
                c.Name = name;
                var ds = c.DefaultStyle;
                // style inne niz Default najpierw - ich wartosci odziedziczone czytamy, zanim zmieni sie Default
                foreach (var st in c.Styles) if (!ReferenceEquals(st, ds)) Ink(st, red);
                Ink(ds, red);
                dict[name] = c;
                return true;
            }
            catch (Exception e) { Log.Error("BkParch624.MakeInk " + name, e); return false; }
        }

        private static void Ink(Style st, bool red)
        {
            Color c = st.FontColor;
            st.FontColor = red ? new Color(ParchGameTip623.InkRed.Red, ParchGameTip623.InkRed.Green, ParchGameTip623.InkRed.Blue, c.Alpha) : ParchGameTip623.Ink(c);
            st.TextGlowRadius = 0f;
            st.TextOutlineAmount = 0f;
            st.TextShadowOffset = 0f;
            st.TextBlur = 0f;
        }

        /// <summary>Klon ButtonBrush2 (przyciski akcji i zakladki BK): warstwy na BlankWhiteSquare_9 w kolorze atramentu - lekki cien pod napisem, mocniejszy
        /// przy najechaniu, wcisnieciu i wybranej zakladce, prawie zaden przy wylaczonym przycisku. Dzwieki i stany jak w pedzlu gry.</summary>
        private static bool MakeButton(Dictionary<string, Brush> dict, BrushFactory bf)
        {
            try
            {
                var b = bf.GetBrush("ButtonBrush2");
                var white = UIResourceManager.SpriteData != null ? UIResourceManager.SpriteData.GetSprite("BlankWhiteSquare_9") : null;
                if (b == null || white == null || b.GetLayer("Default") == null || b.GetLayer("HoverLayer") == null)
                {
                    Log.Info("Okna BK na pergaminie (624m-e): brak pedzla ButtonBrush2 / sprite'u BlankWhiteSquare_9.");
                    return false;
                }
                var c = b.Clone();
                c.Name = BrushButton;
                Color ink = Color.FromUint(0xFF4A2E18u);
                foreach (var l in c.Layers)
                {
                    l.Sprite = white;
                    l.Color = ink;
                    l.ColorFactor = 1f;
                    l.HueFactor = 0f; l.SaturationFactor = 0f; l.ValueFactor = 0f;
                    l.ExtendLeft = 0f; l.ExtendRight = 0f; l.ExtendTop = 0f; l.ExtendBottom = 0f;
                }
                foreach (var st in c.Styles)
                {
                    foreach (var sl in st.GetLayers())
                    {
                        sl.HueFactor = 0f; sl.SaturationFactor = 0f; sl.ValueFactor = 0f; sl.ColorFactor = 1f;
                    }
                }
                Alpha(c, "Default", 0.10f, 0f);
                Alpha(c, "Hovered", 0f, 0.22f);
                Alpha(c, "Selected", 0f, 0.24f);
                Alpha(c, "Pressed", 0.30f, 0f);
                Alpha(c, "Disabled", 0.04f, 0f);
                dict[BrushButton] = c;
                return true;
            }
            catch (Exception e) { Log.Error("BkParch624.MakeButton", e); return false; }
        }

        private static void Alpha(Brush b, string style, float main, float hover)
        {
            var st = b.GetStyle(style);
            if (st == null) return;
            var d = st.GetLayer("Default");
            var h = st.GetLayer("HoverLayer");
            if (d != null) d.AlphaFactor = main;
            if (h != null) h.AlphaFactor = hover;
        }

        /// <summary>Klon linii drzewa (tytuly, innowacje): ta sama grafika, zabarwiona atramentem - jasna linia gry na papierze prawie niewidoczna.</summary>
        private static bool MakeLine(Dictionary<string, Brush> dict, BrushFactory bf, string name, string src)
        {
            try
            {
                var b = bf.GetBrush(src);
                if (b == null) { Log.Info("Okna BK na pergaminie (624m-e): brak pedzla gry " + src + "."); return false; }
                var c = b.Clone();
                c.Name = name;
                Color ink = Color.FromUint(0xFF5A4430u);
                foreach (var l in c.Layers) { l.Color = ink; l.HueFactor = 0f; l.SaturationFactor = 0f; l.ColorFactor = 1f; }
                foreach (var st in c.Styles) foreach (var sl in st.GetLayers()) { sl.HueFactor = 0f; sl.SaturationFactor = 0f; sl.ColorFactor = 1f; }
                dict[name] = c;
                return true;
            }
            catch (Exception e) { Log.Error("BkParch624.MakeLine " + name, e); return false; }
        }
    }

    /// <summary>624m-e: prefiks na GauntletLayer.LoadMovie(string, ViewModel) - wpina PatchAll (OnSubModuleLoad). Prepare: bez metody (inna wersja gry) latka
    /// pominieta, reszta PatchAll dziala. Cala logika i zapas w BkParch624.Pre; wyjatek w prefiksie = oryginal.</summary>
    [HarmonyPatch]
    internal static class BkParch624Patch
    {
        internal static bool Patched;

        private static MethodBase Target()
        {
            return AccessTools.Method(typeof(GauntletLayer), "LoadMovie", new[] { typeof(string), typeof(ViewModel) });
        }

        private static bool Prepare()
        {
            bool ok = Target() != null;
            if (!ok) { try { Log.Info("Okna BK na pergaminie (624m-e): brak GauntletLayer.LoadMovie(string, ViewModel) - okna Banner Kings."); } catch { } }
            return ok;
        }

        private static MethodBase TargetMethod() { Patched = true; return Target(); }

        private static bool Prefix(GauntletLayer __instance, string movieName, ViewModel dataSource, ref GauntletMovieIdentifier __result)
        {
            try { return BkParch624.Pre(__instance, movieName, dataSource, ref __result); }
            catch { return true; }
        }
    }
}
