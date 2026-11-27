using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>
    /// 299r3/299r4 glob-okna - UKLAD WARSTWY GLOBALNEJ (kryt-r3 R3-1..R3-8). Tylko przy poziomie "calosc", nie w filmach z naszymi grafikami.
    /// 299r4: uklad w TRZECH przejsciach na film (ok. 0.15 s po pojawieniu sie, potem po 4 klatkach i ok. 0.9 s - pomiar zawsze z ukladu poprzedniej
    /// klatki); w R3 jedno przejscie po 0.7 s bylo po zdjeciu autotestu (zdjecia po 0.5 s) i po "skoku" okna na oczach gracza. Kazda zmiana raz na widzet
    /// i cel (znacznik), zapis i cofanie 1:1 (RulesRestore: poziom ponizej calosci, Off, potkniecia, wyjscie; SkipLayout; nowy ekran - zapisy zamknietych
    /// filmow zapominane). Ekrany 624 (pergamin innych zespolow): tylko filmy otwarte PO wejsciu na ekran (okienka, np. armia w krolestwie).
    ///  (1) ZA WYSOKIE OKNO (R3-5, R3-6): rama okna (oprawa >= 75% ekranu, poza ekranem albo przy krawedzi) - najblizszy przodek o stalej wysokosci
    ///      skracany do 90% ekranu i ustawiany na srodku; tresc (dzieci rozciagniete do rodzica) dostaje pas akcji na dole (przycisk + 2x16 px).
    ///  (2) LISTY (R3-2..R3-6): lista krotsza niz okno - przodek o stalej wysokosci skracany do tresci + 16 px (wysokosc okienka z tresci); lista
    ///      przewijana - przyciecie (maska) na granicy pelnego wiersza; przycisk (Delete, Done...) nachodzacy na liste - maska konczy sie 16 px nad nim.
    ///  (3) PAS AKCJI (R3-1, R3-2): rzad przyciskow (Done/Cancel/Yes/No/OK/...) wewnatrz ramy - dol ramy rysowany do rzedu + 16 px; dol ramy najwyzej
    ///      24 px nad paskiem mapy / dolem ekranu - gdy brak miejsca, cale okno w gore (do 16 px od gory), reszta - rzad w gore do wolnego pasa.
    ///      Ekran pelny bez ramy: rzad 24 px nad dolem ekranu. Przycisk blizej niz 24 px od boku ramy - do srodka.
    ///  (4) X I IKONY W ROGU (R3-2, R3-3, R3-5): kwadratowy przycisk (X, '+') wystajacy z prawego gornego rogu ramy - 12 px do wewnatrz.
    ///  (5) RAMA DO TRESCI (R3-5, R3-8): oprawa z pustym dolem > 64 px (ranking, panel wygladu) - rysowana do tresci + 24 px (ExtendBottom, bez zmiany ukladu).
    ///  (6) EKRAN PELNY: tytuly (R3-4, R3-8) - zaden napis w pasie 0-24 px od gory (tabliczka albo sam napis nizej); belka u dolu (R3-4) - liczby >= 16 px
    ///      od dolu, napisy nad belka (Day/Level) 16 px nad nia; arkusz (R3-3) - skora B pod trescia ekranow opcji i MCM, 16 px od bokow ekranu.
    ///  (7) TYTUL OKNA wersalikami, kolo projektu bez obrazu ukryte (R3-5).
    ///  (8) ZWOJ POWIADOMIEN (R3-7, warstwa globalna GameNotification): wstrzymany i schowany (kolejka gry czeka), gdy otwarta karta Card5 / karta obozu
    ///      na srodku / ekran 624 / ekran pelny / okienko z zaciemnieniem; na mapie gora >= 170 j. (205 pod gorna nakladka), w misji pozycja z gry; tekst
    ///      najwyzej 2 linie (mniejsza czcionka), portret w wysokosci zwoju.
    /// 299r5 (kryt-r4 R4-1..R4-9):
    ///  - Manage Troops / Chosen Crew (sprite troop_selection_panel): przebudowa ukladu wylaczona (Keep) - tylko rama do pasa akcji + 16 px.
    ///  - dopasowanie okna do listy tylko dla calego okna (przodek z najwieksza rama, przyciski akcji w nim); X kotwiczony do ramy po zmianie
    ///    (Nudge - kazde przejscie poprawia, opakowanie X razem); plotno okienka przyciete do linii ramy frame_9; warstwy oprawy do tego samego dolu.
    ///  - lista: przeciety wiersz chowany tylko do 24 px, inaczej zanik 24 j. (Arm299Fade); maska 16 px nad przyciskiem jak dotad.
    ///  - okno z zaciemnieniem na mapie wyzsze niz miejsce nad paskiem mapy: filmy paska schowane do zamkniecia okna (BarsTick), pas w ramie.
    ///  - ekran pelny rozpoznawany takze po dziecku na caly ekran (Options, SaveLoad byly "oknem"); tytuly: jeden kartusz, srodek y 65 px;
    ///    belka 24 px od dolu; rzad akcji 24 px nad dolem; MCM: lista od naglowka + 16 px, separatory mosiezne, '+' 12 px w ramie.
    ///  - okno armii: nazwy partii najwyzej 2 linie (czcionka); kolo projektu bez gotowego obrazu ukryte.
    ///  - zwoj: kotwica 140 j. na mapie, obok karty po lewej (+24 px), w misji do 3 linii.
    /// </summary>
    internal static partial class GlobalSkin299
    {
        // ------------------------------------------------------------ geometria (GlobalPosition/Size to System.Numerics.Vector2 - wyrazenia, raz)
        private static Func<Widget, float> _gx, _gy, _sx, _sy;
        private static bool _geoTried;

        private static bool Geo()
        {
            if (_geoTried) return _gx != null;
            _geoTried = true;
            try
            {
                _gx = Comp("GlobalPosition", "X"); _gy = Comp("GlobalPosition", "Y");
                _sx = Comp("Size", "X"); _sy = Comp("Size", "Y");
            }
            catch (Exception e) { _gx = null; Log.Info(P + "uklad: pozycja widzetow niedostepna (" + e.GetType().Name + ") - pas akcji i tytuly jak w grze."); }
            return _gx != null;
        }

        private static Func<Widget, float> Comp(string prop, string field)
        {
            var p = System.Linq.Expressions.Expression.Parameter(typeof(Widget), "w");
            var v = System.Linq.Expressions.Expression.Property(p, prop);
            var x = System.Linq.Expressions.Expression.PropertyOrField(v, field);
            return System.Linq.Expressions.Expression.Lambda<Func<Widget, float>>(x, p).Compile();
        }

        private struct Box
        {
            internal Widget W; internal float X, Y, R, B;
            internal float Wd { get { return R - X; } }
            internal float H { get { return B - Y; } }
            internal float Cx { get { return (X + R) * 0.5f; } }
            internal float Cy { get { return (Y + B) * 0.5f; } }
        }

        private static Box BoxOf(Widget w)
        {
            float x = _gx(w), y = _gy(w);
            return new Box { W = w, X = x, Y = y, R = x + _sx(w), B = y + _sy(w) };
        }

        /// <summary>299r3: prostokat widzetu na ekranie (piksele, uklad poprzedniej klatki) - takze dla NameplateDim (R2-15).</summary>
        internal static bool RectOf(Widget w, out float x, out float y, out float r, out float b)
        {
            x = y = r = b = 0f;
            if (w == null || !Geo()) return false;
            x = _gx(w); y = _gy(w); r = x + _sx(w); b = y + _sy(w);
            return true;
        }

        internal static bool DrawnFrame(Widget w) { return Drawn(w); }

        // ------------------------------------------------------------ zapis (jeden rekord na widzet i rodzaj; znaczniki celow przesuniec)
        private sealed class LayRec
        {
            internal Widget W; internal int Kind;
            // 1 przesuniecie (PX, PY), 2 ExtendBottom widzetu, 3 ExtendBottom warstw pedzla, 4 nasz widzet (do usuniecia), 5 SuggestedHeight,
            // 6 MarginTop, 7 MarginBottom, 8 IsVisible, 9 tekst, 10 SuggestedWidth, 11 FontSize pedzla widzetu, 12 Sprite, 13 Color
            internal float PX, PY, EB, V;
            internal bool Bv;
            internal string S;
            internal int I;
            internal Sprite Sp;
            internal Color Col;
            internal List<KeyValuePair<IBrushLayerData, float>> Layers;
        }

        private static readonly List<LayRec> _lay = new List<LayRec>();
        private static readonly Dictionary<Widget, int> _layPass = new Dictionary<Widget, int>();   // film -> liczba wykonanych przejsc ukladu
        private static readonly Dictionary<Widget, int> _layFrame = new Dictionary<Widget, int>();  // film -> klatka ostatniego przejscia
        private static readonly HashSet<Widget> _globalMovies = new HashSet<Widget>();
        private static readonly HashSet<string> _tags = new HashSet<string>(StringComparer.Ordinal);
        // 299r4 (recenzja p. 7): numery widzetow w slabej tabeli - zamkniete okna nie zostaja w pamieci przez znaczniki
        private sealed class WidId { internal int Id; }
        private static System.Runtime.CompilerServices.ConditionalWeakTable<Widget, WidId> _wid = new System.Runtime.CompilerServices.ConditionalWeakTable<Widget, WidId>();
        private static int _widNext, _layLogs, _skipLogs;
        internal const int LayoutPasses = 3;

        private static string Tag(Widget w, string what)
        {
            WidId id;
            if (!_wid.TryGetValue(w, out id)) { id = new WidId { Id = ++_widNext }; _wid.Add(w, id); }
            return what + "#" + id.Id;
        }

        private static LayRec Find(Widget w, int kind)
        {
            for (int i = 0; i < _lay.Count; i++) if (_lay[i].Kind == kind && ReferenceEquals(_lay[i].W, w)) return _lay[i];
            return null;
        }

        /// <summary>Przesuniecie widzetu o (dxU, dyU) jednostek - raz na widzet i cel (kolejne przejscia nie dokladaja tego samego).</summary>
        private static bool Shift(Widget w, float dxU, float dyU, string what)
        {
            if (w == null || (Math.Abs(dxU) < 0.5f && Math.Abs(dyU) < 0.5f)) return false;
            if (!_tags.Add(Tag(w, what))) return false;
            if (Find(w, 1) == null) _lay.Add(new LayRec { W = w, Kind = 1, PX = w.PositionXOffset, PY = w.PositionYOffset });
            if (Math.Abs(dxU) >= 0.5f) w.PositionXOffset += dxU;
            if (Math.Abs(dyU) >= 0.5f) w.PositionYOffset += dyU;
            return true;
        }

        /// <summary>Wlasciwosc ukladu (5 SuggestedHeight, 6 MarginTop, 7 MarginBottom, 10 SuggestedWidth) - zapis oryginalu raz, potem nowa wartosc.</summary>
        private static void SetV(Widget w, int kind, float v)
        {
            if (Find(w, kind) == null)
            {
                float o = kind == 5 ? w.SuggestedHeight : kind == 6 ? w.MarginTop : kind == 7 ? w.MarginBottom : w.SuggestedWidth;
                _lay.Add(new LayRec { W = w, Kind = kind, V = o });
            }
            switch (kind)
            {
                case 5: w.SuggestedHeight = v; break;
                case 6: w.MarginTop = v; break;
                case 7: w.MarginBottom = v; break;
                case 10: w.SuggestedWidth = v; break;
            }
        }

        private static void SetVisible(Widget w, bool v)
        {
            if (w.IsVisible == v) return;
            if (Find(w, 8) == null) _lay.Add(new LayRec { W = w, Kind = 8, Bv = w.IsVisible });
            w.IsVisible = v;
        }

        /// <summary>Rama rysowana nizej (du &gt; 0) albo wyzej (du &lt; 0) o du jednostek: zwykly widzet - ExtendBottom; pedzel - Extend dolu warstw
        /// we wlasnym klonie widzetu. Raz na widzet.</summary>
        private static bool ExtendBy(Widget w, float du)
        {
            if (Math.Abs(du) < 0.0005f) return false;
            if (Find(w, 2) != null || Find(w, 3) != null) return false;
            var bw = w as BrushWidget;
            if (bw == null)
            {
                _lay.Add(new LayRec { W = w, Kind = 2, EB = w.ExtendBottom });
                w.ExtendBottom += du;
                return true;
            }
            var b = bw.Brush;   // klon widzetu (gra klonuje pedzel przy pierwszym zapisie)
            if (b == null) return false;
            var rec = new LayRec { W = w, Kind = 3, Layers = new List<KeyValuePair<IBrushLayerData, float>>() };
            foreach (var l in b.Layers) if (l != null) { rec.Layers.Add(new KeyValuePair<IBrushLayerData, float>(l, l.ExtendBottom)); l.ExtendBottom += du; }
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                foreach (var l in st.GetLayers()) if (l != null) { rec.Layers.Add(new KeyValuePair<IBrushLayerData, float>(l, l.ExtendBottom)); l.ExtendBottom += du; }
            }
            _lay.Add(rec);
            return true;
        }

        private static readonly Dictionary<Widget, float> _trimNow = new Dictionary<Widget, float>();   // rama -> biezace skrocenie dolu (j., <= 0)
        private static readonly HashSet<Widget> _liveMovies = new HashSet<Widget>();                    // filmy z rama do tresci - pomiar co 0.5 s
        private static readonly Dictionary<Widget, long> _liveSig = new Dictionary<Widget, long>();     // film -> podpis tresci ram (liczba i wysokosci widzetow)

        /// <summary>(5) Dol ramy rysowany o du jednostek od oryginalu (bezwzglednie - pomiar co 0.5 s moze zmienic). Rama rozciagnieta przez pas akcji - nie.</summary>
        private static bool ExtendAbs(Widget w, float du)
        {
            float cur;
            bool had = _trimNow.TryGetValue(w, out cur);
            if (!had)
            {
                if (Math.Abs(du) < 0.5f) return false;
                if (!ExtendBy(w, 0.001f)) return false;   // zapis oryginalu (rekord 2 albo 3), wartosc ustawiana nizej
                cur = 0f;
            }
            if (had && Math.Abs(du - cur) < 2f) return false;
            var r2 = Find(w, 2); var r3 = Find(w, 3);
            if (r2 != null) w.ExtendBottom = r2.EB + du;
            else if (r3 != null) foreach (var kv in r3.Layers) kv.Key.ExtendBottom = kv.Value + du;
            else return false;
            _trimNow[w] = du;
            return true;
        }

        private static void Undo(LayRec r)
        {
            if (r.W == null) return;
            switch (r.Kind)
            {
                case 1: r.W.PositionXOffset = r.PX; r.W.PositionYOffset = r.PY; break;
                case 2: r.W.ExtendBottom = r.EB; break;
                case 3: foreach (var kv in r.Layers) kv.Key.ExtendBottom = kv.Value; break;
                case 4: if (r.W.ParentWidget != null) r.W.ParentWidget.RemoveChild(r.W); break;
                case 5: r.W.SuggestedHeight = r.V; break;
                case 6: r.W.MarginTop = r.V; break;
                case 7: r.W.MarginBottom = r.V; break;
                case 8: r.W.IsVisible = r.Bv; break;
                case 9:
                    {
                        var tw = r.W as TextWidget; var rt = r.W as RichTextWidget;
                        string cur = tw != null ? tw.Text : rt != null ? rt.Text : null;
                        // tylko gdy nadal nasz napis (VM mogl w miedzyczasie wpisac nowy - jego zostawiamy)
                        if (cur != null && r.S != null && cur == r.S.ToUpperInvariant())
                        {
                            if (tw != null) tw.Text = r.S; else rt.Text = r.S;
                        }
                        break;
                    }
                case 10: r.W.SuggestedWidth = r.V; break;
                case 11: { var bw = r.W as BrushWidget; if (bw != null && bw.Brush != null) bw.Brush.FontSize = r.I; break; }
                case 12: r.W.Sprite = r.Sp; break;
                case 13: r.W.Color = r.Col; break;
            }
        }

        /// <summary>299r5: sprite widzetu (12) albo kolor (13) - zapis oryginalu raz.</summary>
        private static void SetSprite(Widget w, Sprite s)
        {
            if (Find(w, 12) == null) _lay.Add(new LayRec { W = w, Kind = 12, Sp = w.Sprite });
            w.Sprite = s;
        }

        private static void SetColor(Widget w, Color c)
        {
            if (Find(w, 13) == null) _lay.Add(new LayRec { W = w, Kind = 13, Col = w.Color });
            w.Color = c;
        }

        /// <summary>299r5 (R4-2, R4-7): przesuniecie DO celu - kolejne przejscia poprawiaja (pomiar z nowego ukladu), najwyzej 4 razy na widzet i cel.
        /// Zapis oryginalnej pozycji raz (rekord 1).</summary>
        private static readonly Dictionary<string, int> _nudges = new Dictionary<string, int>(StringComparer.Ordinal);

        private static bool Nudge(Widget w, float dxU, float dyU, string what)
        {
            if (w == null || (Math.Abs(dxU) < 0.5f && Math.Abs(dyU) < 0.5f)) return false;
            string tag = Tag(w, what);
            int n;
            _nudges.TryGetValue(tag, out n);
            if (n >= 4) return false;
            _nudges[tag] = n + 1;
            if (_nudges.Count > 4000) _nudges.Clear();
            if (Find(w, 1) == null) _lay.Add(new LayRec { W = w, Kind = 1, PX = w.PositionXOffset, PY = w.PositionYOffset });
            if (Math.Abs(dxU) >= 0.5f) w.PositionXOffset += dxU;
            if (Math.Abs(dyU) >= 0.5f) w.PositionYOffset += dyU;
            return true;
        }

        internal static void LayoutRestore(string why)
        {
            _layPass.Clear(); _layFrame.Clear(); _tags.Clear(); _trimNow.Clear(); _liveMovies.Clear(); _liveSig.Clear(); _nudges.Clear();
            _wid = new System.Runtime.CompilerServices.ConditionalWeakTable<Widget, WidId>();
            BarsShow(null, why);
            _fades.Clear();
            if (_lay.Count == 0) return;
            int n = 0;
            for (int i = _lay.Count - 1; i >= 0; i--)
            {
                try { Undo(_lay[i]); n++; }
                catch (Exception e) { Log.Error("GlobalSkin299.LayoutRestore", e); }
            }
            _lay.Clear();
            Log.Info(P + "uklad (pas akcji, listy, ramy, arkusze, tytuly) cofniety (" + n + " zmian, " + why + ").");
        }

        private static void LayoutPurge()
        {
            for (int i = _lay.Count - 1; i >= 0; i--)
            {
                var w = _lay[i].W;
                if (w == null || w.ParentWidget == null) _lay.RemoveAt(i);
            }
            _layPass.Clear(); _layFrame.Clear(); _liveMovies.Clear(); _liveSig.Clear();
            var drop = new List<Widget>();
            foreach (var kv in _trimNow) if (kv.Key.ParentWidget == null) drop.Add(kv.Key);
            foreach (var w in drop) _trimNow.Remove(w);
            if (_tags.Count > 8000) _tags.Clear();
        }

        /// <summary>299r4 (recenzja p. 7): film zamkniety (bez rodzica) - jego zapisy, liczniki przejsc i rama do tresci zapominane od razu
        /// (na mapie zmiana ekranu bywa rzadko; inaczej drzewa zamknietych okien zostaja w pamieci). Widzety juz odpiete - cofanie zbedne.</summary>
        private static void ForgetMovie(Widget movie)
        {
            _layPass.Remove(movie); _layFrame.Remove(movie); _liveMovies.Remove(movie); _liveSig.Remove(movie); _globalMovies.Remove(movie);
            _skipMovies.Remove(movie); _baseMovies.Remove(movie);
            BarsShow(movie, "okno zamkniete");
            for (int i = _lay.Count - 1; i >= 0; i--)
            {
                var w = _lay[i].W;
                Widget top = w;
                for (var p = w; p != null; p = p.ParentWidget) top = p;
                if (w == null || ReferenceEquals(top, movie)) { _trimNow.Remove(w ?? movie); _lay.RemoveAt(i); }
            }
        }

        /// <summary>299r4: uklad jeszcze nie skonczony (film czeka na przejscie albo ostatnie przejscie mniej niz 3 klatki temu) - do PhotoReady.</summary>
        internal static bool LayoutBusy()
        {
            if (!_rulesOn) return false;
            foreach (var kv in _pending)
            {
                if (kv.Key.ParentWidget == null) continue;
                int p;
                if (!_layPass.TryGetValue(kv.Key, out p) || p < 2) return true;
                int f;
                if (_layFrame.TryGetValue(kv.Key, out f) && _frame - f < 3) return true;
            }
            return false;
        }

        // ------------------------------------------------------------ warstwy globalne (okienka zapytan, powiadomienia)
        private static FieldInfo _fGlobal;
        private static bool _globalTried;

        private static IEnumerable GlobalLayers()
        {
            if (!_globalTried)
            {
                _globalTried = true;
                _fGlobal = typeof(ScreenManager).GetField("_globalLayers", BindingFlags.Static | BindingFlags.NonPublic);
                if (_fGlobal == null) Log.Info(P + "uklad: ScreenManager._globalLayers niedostepne - okienka warstw globalnych i zwoj powiadomien jak w grze.");
            }
            return _fGlobal != null ? _fGlobal.GetValue(null) as IEnumerable : null;
        }

        private static void ScanGlobal(int now)
        {
            var gls = GlobalLayers();
            if (gls == null) return;
            foreach (var o in gls)
            {
                var g = o as GlobalLayer;
                var gl = g != null ? g.Layer as GauntletLayer : null;
                var root = gl != null && gl.UIContext != null ? gl.UIContext.Root : null;
                if (root == null) continue;
                for (int i = 0; i < root.ChildCount; i++)
                {
                    var m = root.GetChild(i);
                    if (m == null || _seenMovies.Contains(m) || _pending.ContainsKey(m)) continue;
                    _pending[m] = now;
                    _globalMovies.Add(m);
                }
            }
            if (_globalMovies.Count > 500) _globalMovies.Clear();
        }

        // ------------------------------------------------------------ filmy poza ukladem (scalanie z innymi zespolami)
        private static readonly HashSet<Widget> _skipMovies = new HashSet<Widget>();
        private static readonly HashSet<Widget> _baseMovies = new HashSet<Widget>();   // filmy obecne przy wejsciu na ekran (ekrany 624 - ich)

        /// <summary>299r3 (recenzja p. 7): skorka innego zespolu (bk-dipl, nowe-skorki, misja...) zglasza film, ktory uklada sama - uklad go nie rusza
        /// (wywolanie w dowolnej chwili; juz zmieniony film - zmiany cofniete). Bez wywolania: film z widzetem o Id "Arm..." albo z naszym sprite'em
        /// (kategoria arm*) tez pomijany - takze gdy taka grafika pojawi sie po pierwszym przejsciu (wtedy zmiany cofane).</summary>
        internal static void SkipLayout(Widget movie)
        {
            if (movie == null) return;
            _skipMovies.Add(movie);
            if (_skipMovies.Count > 500) _skipMovies.Clear();
            BarsShow(movie, "SkipLayout");
            if (UndoMovie(movie) > 0) Log.Info(P + "uklad: film " + MovieName(movie) + " zgloszony przez skorke ekranu - zmiany ukladu cofniete.");
        }

        private static int UndoMovie(Widget movie)
        {
            int had = 0;
            for (int i = _lay.Count - 1; i >= 0; i--)
            {
                var r = _lay[i];
                bool inside = false;
                for (Widget p = r.W; p != null && !inside; p = p.ParentWidget) inside = ReferenceEquals(p, movie);
                if (!inside) continue;
                had++;
                try { Undo(r); } catch (Exception e) { Log.Error("GlobalSkin299.UndoMovie", e); }
                _trimNow.Remove(r.W);
                _lay.RemoveAt(i);
            }
            return had;
        }

        /// <summary>Typy widzetow ustawianych co klatke wedlug pozycji w swiecie (tabliczki, znaczniki, celowniki) - film z nimi poza ukladem.</summary>
        private static readonly string[] WorldPinned = { "Nameplate", "Marker", "Tracker", "Crosshair", "Compass", "Reticle", "PartyNameplate", "MapEvent" };

        private static bool HudScreen()
        {
            var scr = ScreenManager.TopScreen;
            string sn = scr != null ? scr.GetType().Name : "";
            return sn.IndexOf("MapScreen", StringComparison.Ordinal) >= 0 || sn.IndexOf("Mission", StringComparison.Ordinal) >= 0;
        }

        private static bool MissionScreenTop()
        {
            var scr = ScreenManager.TopScreen;
            return scr != null && scr.GetType().Name.IndexOf("Mission", StringComparison.Ordinal) >= 0;
        }

        // ------------------------------------------------------------ rozpoznawanie
        private static readonly string[] ActionWords =
        {
            "done", "cancel", "accept", "confirm", "ok", "okay", "yes", "no", "back", "apply", "defaults", "reset", "close", "continue", "decline", "return",
        };

        private static string LabelOf(Widget b)
        {
            var st = new Stack<KeyValuePair<Widget, int>>();
            st.Push(new KeyValuePair<Widget, int>(b, 0));
            while (st.Count > 0)
            {
                var kv = st.Pop();
                var w = kv.Key;
                if (w == null || !w.IsVisible) continue;
                var tw = w as TextWidget;
                if (tw != null && !string.IsNullOrEmpty(tw.Text)) return tw.Text;
                var rt = w as RichTextWidget;
                if (rt != null && !string.IsNullOrEmpty(rt.Text)) return rt.Text;
                if (kv.Value < 3) for (int i = w.ChildCount - 1; i >= 0; i--) st.Push(new KeyValuePair<Widget, int>(w.GetChild(i), kv.Value + 1));
            }
            return null;
        }

        private static bool IsAction(ButtonWidget b, string label)
        {
            string id = (b.Id ?? "").ToLowerInvariant();
            if (id.Contains("done") || id.Contains("cancel") || id.Contains("confirm") || id.Contains("accept")) return true;
            string t = label;
            if (string.IsNullOrEmpty(t) || t.Length > 24) return false;
            t = t.Trim().TrimEnd('.', '!').ToLowerInvariant();
            return Array.IndexOf(ActionWords, t) >= 0;
        }

        /// <summary>Kwadratowy przycisk rogu: X (Id/pedzel Close/Exit, napis "x" albo "+"). Ikona bez napisu - osobno (IsBareSquare, FilterBare).</summary>
        private static bool IsBareSquare(Box bx, float sc)
        {
            if (bx.Wd > 64f * sc || bx.H > 64f * sc || bx.Wd < 12f * sc) return false;
            return Math.Abs(bx.Wd - bx.H) <= 0.35f * bx.Wd;
        }

        private static bool IsCorner(ButtonWidget b, Box bx, float sc, string label)
        {
            if (bx.Wd > 64f * sc || bx.H > 64f * sc || bx.Wd < 12f * sc) return false;
            if (Math.Abs(bx.Wd - bx.H) > 0.35f * bx.Wd) return false;
            string id = (b.Id ?? "").ToLowerInvariant();
            var rb = b.ReadOnlyBrush;
            string bn = rb != null && rb.Name != null ? rb.Name.ToLowerInvariant() : "";
            if (id.Contains("close") || id.Contains("exit") || bn.Contains("close") || bn.Contains("exit")) return true;
            if (label == null) return false;   // 299r4 (recenzja p. 1): ikona bez napisu - tylko gdy wystaje z ramy okna (BareCorners, FilterBare)
            string t = label.Trim().ToLowerInvariant();
            return t == "x" || t == "+";
        }

        /// <summary>Widzet z oprawa (obrazek, nie bialy kwadrat barwiony kolorem ani tekst) - kandydat na rame.</summary>
        private static bool Drawn(Widget w)
        {
            if (w is TextWidget || w is RichTextWidget || w is ButtonWidget) return false;
            var bw = w as BrushWidget;
            if (bw == null)
            {
                var s = w.Sprite;
                if (s == null) return false;
                return s.Name == PanelSprite || !(s.Name ?? "").StartsWith("BlankWhite", StringComparison.Ordinal);
            }
            var st = bw.ReadOnlyBrush != null ? bw.ReadOnlyBrush.DefaultStyle : null;
            if (st == null) return false;
            foreach (var l in st.GetLayers())
                if (l != null && !l.IsHidden && l.Sprite != null && !(l.Sprite.Name ?? "").StartsWith("BlankWhite", StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>Cos widocznego do pomiaru tresci ramy: napis, obrazek (sprite, tekstura, pedzel z obrazkiem).</summary>
        private static bool Paints(Widget w)
        {
            if (w is TextWidget || w is RichTextWidget) return true;
            if (w is TextureWidget) return true;
            if (w.Sprite != null) return true;
            var bw = w as BrushWidget;
            if (bw == null) return false;
            var st = bw.ReadOnlyBrush != null ? bw.ReadOnlyBrush.DefaultStyle : null;
            if (st == null) return false;
            foreach (var l in st.GetLayers()) if (l != null && !l.IsHidden && l.Sprite != null) return true;
            return false;
        }

        /// <summary>299r5 (R4-7): obraz naprawde gotowy - sprite z tekstura i wczytana kategoria (widzet albo dziecko 1. poziomu).</summary>
        private static bool HasImage(Widget w)
        {
            if (SpriteReady(w.Sprite)) return true;
            for (int i = 0; i < w.ChildCount; i++) { var c = w.GetChild(i); if (c != null && c.IsVisible && SpriteReady(c.Sprite)) return true; }
            return false;
        }

        private static bool SpriteReady(Sprite s)
        {
            if (s == null || s.Texture == null) return false;
            var g = s as SpriteGeneric;
            var cat = g != null && g.SpritePart != null ? g.SpritePart.Category : null;
            return cat == null || cat.IsLoaded;
        }

        private static bool IsUnder(Widget w, Widget anc)
        {
            for (var p = w; p != null; p = p.ParentWidget) if (ReferenceEquals(p, anc)) return true;
            return false;
        }

        private static float FontPx(Widget w, float sc)
        {
            var bw = w as BrushWidget;
            var b = bw != null ? bw.ReadOnlyBrush : null;
            return b != null && b.FontSize > 0 ? b.FontSize * sc : 0f;
        }

        // ------------------------------------------------------------ zebrany film
        private sealed class Scene
        {
            internal Widget Movie;
            internal float Sc, SW, SH;
            internal bool Global, Hud, Full, Mission;
            internal readonly List<Box> Frames = new List<Box>();        // ramy (oprawa >= 150x80 j., nie do dolu ekranu)
            internal readonly List<Box> Tall = new List<Box>();          // oprawy >= 75% wysokosci (za wysokie okna)
            internal readonly List<Box> BottomBars = new List<Box>();    // oprawy przy dolnej krawedzi ekranu (belka statystyk)
            internal readonly List<Box> Btns = new List<Box>();          // przyciski akcji
            internal readonly List<Box> AllBtns = new List<Box>();       // wszystkie przyciski z napisem (Delete...)
            internal readonly List<Box> Corners = new List<Box>();       // X i ikony rogu
            internal readonly List<Box> BareCorners = new List<Box>();   // kwadratowe przyciski bez napisu (checkbox, ikony, '+') - kandydaci na rog
            internal readonly List<Box> BareBtns = new List<Box>();      // przyciski bez napisu 12-90 px (okragly reset armii miedzy Cancel i Done)
            internal readonly List<Box> Texts = new List<Box>();         // napisy (poza przyciskami)
            internal readonly List<bool> TextInScroll = new List<bool>();
            internal readonly List<Box> Scrolls = new List<Box>();       // ScrollablePanel
            internal readonly List<Box> Paint = new List<Box>();         // wszystko, co rysuje (z przycieciem do maski) - pomiar tresci ram
            internal readonly List<Box> Lines = new List<Box>();         // 299r5: cienkie poziome linie (separatory grup MCM)
            internal Widget Backdrop, ProjectCircle;
            internal bool Keep;                                          // 299r5 (R4-1): Manage Troops - uklad gry, tylko pas akcji w ramie
            internal bool Dim;                                           // okno z zaciemnieniem (PopupLike)
            internal readonly Dictionary<Widget, Box> BareFrame = new Dictionary<Widget, Box>();   // 299r5: ikona rogu bez napisu -> jej rama
        }

        // ------------------------------------------------------------ przejscie ukladu
        private static void ApplyLayout(Widget movie, int pass)
        {
            if (!Geo()) return;
            if (_skipMovies.Contains(movie)) return;
            var a624 = ScreenSkin624.Active;
            if (a624 != Scr624.None && ScreenSkin624.SkinOn(a624) && _baseMovies.Contains(movie)) return;   // pergamin 624 - film ekranu jest jego
            var root = movie.ParentWidget;
            if (root == null) return;
            var sn = new Scene { Movie = movie, Global = _globalMovies.Contains(movie) };
            // 299r4 (recenzja p. 8): na ekranie 624 tylko okienka z zaciemnieniem (armia w krolestwie) - strony encyklopedii i inne filmy ladowane
            // pozniej naleza do pergaminu (inaczej uklad przed jego grafika, potem cofniecie i skok)
            if (a624 != Scr624.None && ScreenSkin624.SkinOn(a624) && !sn.Global && !PopupLike(sn))
            {
                if (pass == 1 && _skipLogs < 30) { _skipLogs++; Log.Info(P + "uklad: film " + MovieName(movie) + " pominiety - ekran 624 bez zaciemnienia."); }
                _skipMovies.Add(movie);
                return;
            }
            var ctx = movie.Context;
            sn.Sc = ctx != null && ctx.Scale > 0.01f ? ctx.Scale : 1f;
            sn.SW = _sx(root); sn.SH = _sy(root);
            if (sn.SW < 100f || sn.SH < 100f) return;
            string why = Collect(sn);
            if (why != null)
            {
                // grafika innego zespolu pojawila sie po wczesniejszym przejsciu - nasze zmiany w tym filmie z powrotem
                int undone = UndoMovie(movie);
                BarsShow(movie, "film pominiety");
                if ((undone > 0 || pass == 1) && _skipLogs < 30) { _skipLogs++; Log.Info(P + "uklad: film " + MovieName(movie) + " pominiety - " + why + (undone > 0 ? " (cofniete " + undone + " zmian)" : "") + "."); }
                _skipMovies.Add(movie);
                return;
            }
            FilterBare(sn);
            float sc = sn.Sc, SW = sn.SW, SH = sn.SH;
            bool hudScreen = !sn.Global && HudScreen();
            string mn = MovieName(movie);
            bool optMovie = mn.IndexOf("Option", StringComparison.OrdinalIgnoreCase) >= 0;
            // 299r5 (R4-5, R4-6, R4-8): film bywa opakowaniem bez rozmiaru (Options, SaveLoadScreen byly "oknem" - bez tytulow, belki i arkusza);
            // ekran na caly ekran = film albo jedno z pierwszych dzieci na >= 85% ekranu
            var mb0 = BoxOf(movie);
            bool big = mb0.Wd * mb0.H >= 0.85f * SW * SH;   // jak w R4: sam film na caly ekran
            // recenzja R5 p. 5: dziecko na >= 85% ekranu (opakowanie bez rozmiaru) liczy sie tylko na znanych ekranach pelnych
            if (!big)
            {
                bool child = false;
                for (int i = 0; i < Math.Min(3, movie.ChildCount) && !child; i++)
                {
                    var w = movie.GetChild(i);
                    if (w == null || !w.IsVisible) continue;
                    var b = BoxOf(w);
                    child = b.Wd * b.H >= 0.85f * SW * SH;
                }
                if (child)
                {
                    var scrF = ScreenManager.TopScreen;
                    string scnF = scrF != null ? scrF.GetType().Name : "";
                    bool known = false;
                    foreach (var k0 in FullNames)
                        if (scnF.IndexOf(k0, StringComparison.OrdinalIgnoreCase) >= 0 || mn.IndexOf(k0, StringComparison.OrdinalIgnoreCase) >= 0) { known = true; break; }
                    if (known) big = true;
                    else if (pass == 1 && _fullLogs < 20 && _fullSeen.Add(scnF + "/" + mn)) { _fullLogs++; Log.Info(P + "uklad: film " + mn + " na ekranie " + scnF + " - dziecko na caly ekran, ale ekran spoza listy (nie ekran pelny)."); }
                }
            }
            sn.Mission = MissionScreenTop();
            bool popup = PopupLike(sn);
            sn.Dim = popup;
            // ekran pelny: film na caly ekran poza mapa/misja; w misji i na mapie tylko opcje (misja-opcje to warstwa ekranu misji)
            sn.Full = !sn.Global && big && (!hudScreen || optMovie) && !popup;
            // HUD mapy/misji i warstwy globalne bez zaciemnienia (pasek, logi, dymki): tylko pas akcji i rogi, jak w R3
            sn.Hud = !sn.Full && !popup && (hudScreen || sn.Global);
            if (sn.Keep) { sn.Full = false; sn.Hud = false; }

            int tall = 0, lists = 0, moved = 0, ext = 0, xs = 0, trims = 0, titles = 0, bars = 0, caps = 0, canv = 0, lines = 0, gaps = 0, names = 0;
            bool sheet = false;
            // (1) i (2) zmieniaja rozmiary - reszta w nastepnym przejsciu (pomiar z nowego ukladu)
            if (!sn.Full && !sn.Hud && !sn.Keep) tall = TooTall(sn);
            if (!sn.Hud && !sn.Keep) lists = Lists(sn, tall > 0 ? 0f : 1f);
            if (!sn.Full && !sn.Hud && !sn.Keep) { canv = PopupCanvas(sn); names = NameFit(sn); }
            if (sn.Full && OptScreen(sn)) { gaps = HeaderGap(sn); lines = Separators(sn); }
            if (tall == 0 && lists == 0 && canv == 0 && gaps == 0 || pass >= 3)
            {
                ActionRows(sn, ref moved, ref ext);
                if (!sn.Keep) Corners(sn, ref xs);
                if (pass >= 2 && !sn.Hud && !sn.Keep) trims = FrameTrim(sn);
                if (sn.Full)
                {
                    titles = Titles(sn);
                    bars = BottomBar(sn);
                    sheet = Sheet(sn);
                }
                if (!sn.Hud && !sn.Keep) caps = PopupTitles(sn);
            }
            if (tall + lists + moved + ext + xs + trims + titles + bars + caps + canv + lines + gaps + names > 0 || sheet)
            {
                _layLogs++;
                if (_layLogs <= 80)
                    Log.Info(P + "uklad (przejscie " + pass + "): film " + mn + (sn.Keep ? " [wybor oddzialow - uklad gry]" : sn.Full ? " [ekran pelny]" : sn.Hud ? " [okno na mapie/misji]" : " [okno]")
                             + " - za wysokie " + tall + ", listy " + lists + ", pas akcji: przesuniete " + moved + ", ramy " + ext + ", rogi " + xs
                             + ", ramy do tresci " + trims + ", tytuly " + titles + ", belka " + bars + ", wersaliki " + caps
                             + ", plotno " + canv + ", separatory " + lines + ", luka pod naglowkiem " + gaps + ", nazwy " + names
                             + (sheet ? ", arkusz pod trescia" : "") + (_barHides.Count > 0 ? ", pasek mapy schowany" : "") + (_layLogs == 80 ? " (dalej bez tej linii)" : "") + ".");
            }
        }

        // recenzja R5 p. 5: ekrany pelne z opakowaniem filmu bez rozmiaru (nazwa typu ekranu albo filmu)
        private static readonly string[] FullNames = { "Option", "SaveLoad", "BannerEditor", "BannerBuilder", "CharacterCreation", "FaceGen", "Barber", "MCM", "ModOption" };
        private static readonly HashSet<string> _fullSeen = new HashSet<string>();
        private static int _fullLogs;

        private static bool OptScreen(Scene sn)
        {
            var scr = ScreenManager.TopScreen;
            string scn = scr != null ? scr.GetType().Name : "";
            string mn = MovieName(sn.Movie);
            return scn.IndexOf("Option", StringComparison.OrdinalIgnoreCase) >= 0 || mn.IndexOf("Option", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>299r4 (recenzja p. 1): ikona bez napisu jest rogiem tylko przy prawym gornym rogu RAMY OKNA (najwieksza rama filmu) i tylko gdy
        /// faktycznie wystaje poza nia (prawo albo gora) - checkboxy, ikony list i reset armii wewnatrz ram zostaja na miejscu.</summary>
        private static void FilterBare(Scene sn)
        {
            if (sn.BareCorners.Count == 0 || sn.Frames.Count == 0) return;
            // 299r5 (R4-5): kazda rama >= 200 px (lewy panel 'Mods' w MCM), nie tylko najwieksza - ale ikona bez napisu jest rogiem TYLKO, gdy
            // wystaje poza rame (recenzja R5 p. 1: regula 12 px od krawedzi lapala reset armii, checkboxy i ikony paneli); rog kotwiczony do
            // tej ramy, przy ktorej go znaleziono (BareFrame), nie do najwiekszej w zasiegu
            foreach (var b in sn.BareCorners)
                foreach (var F in sn.Frames)
                {
                    if (F.Wd < 200f * sn.Sc || IsUnder(F.W, b.W)) continue;
                    if (Math.Abs(b.Cx - F.R) > b.Wd * 1.2f || Math.Abs(b.Cy - F.Y) > b.H * 1.2f) continue;
                    if (b.R > F.R + 0.5f || b.Y < F.Y - 0.5f) { sn.Corners.Add(b); sn.BareFrame[b.W] = F; break; }
                }
        }

        /// <summary>Film na caly ekran z zaciemnieniem (dziecko na caly film z BlankWhite i ciemnym kolorem) - okno, nie ekran pelny.</summary>
        private static bool PopupLike(Scene sn)
        {
            var m = sn.Movie;
            for (int i = -1; i < Math.Min(3, m.ChildCount); i++)
            {
                var w = i < 0 ? m : m.GetChild(i);
                if (w == null || !w.IsVisible || w is BrushWidget) continue;
                var s = w.Sprite;
                if (s == null || !(s.Name ?? "").StartsWith("BlankWhite", StringComparison.Ordinal)) continue;
                var c = w.Color;
                if (c.Red < 0.15f && c.Green < 0.15f && c.Blue < 0.15f && c.Alpha * w.AlphaFactor >= 0.3f) return true;
            }
            return false;
        }

        /// <summary>Jedno przejscie drzewa: ramy, przyciski, napisy, listy, rysowane elementy (z maska). null - mozna ukladac; inaczej powod pominiecia.</summary>
        private static string Collect(Scene sn)
        {
            float sc = sn.Sc, SW = sn.SW, SH = sn.SH;
            float screenA = SW * SH;
            var stack = new Stack<KeyValuePair<Widget, float>>();   // widzet, dol maski (ClipContents przodkow)
            var scrollW = new HashSet<Widget>();
            stack.Push(new KeyValuePair<Widget, float>(sn.Movie, float.MaxValue));
            int n = 0;
            while (stack.Count > 0 && n < AuditMaxWidgets)
            {
                var kv = stack.Pop();
                var w = kv.Key;
                if (w == null || !w.IsVisible) continue;
                n++;
                if (w.Id == "Arm299Sheet" || w.Id == FadeId) continue;   // nasz arkusz pod trescia (b) i zanik listy - nie tresc i nie "widzet innego zespolu"
                var s = w.Sprite;
                if (s != null && OurArt(s)) return "nasza grafika (karta, skorka ekranu)";
                // 299r5 (R4-1): okno wyboru oddzialow (Manage Troops / Chosen Crew) - przebudowa ukladu wylaczona
                if (s != null && (s.Name ?? "").IndexOf("troop_selection_panel", StringComparison.OrdinalIgnoreCase) >= 0) sn.Keep = true;
                if (!string.IsNullOrEmpty(w.Id) && w.Id.StartsWith("Arm", StringComparison.Ordinal)) return "widzet innego zespolu " + w.Id;
                string tn = w.GetType().Name;
                foreach (var wp in WorldPinned) if (tn.IndexOf(wp, StringComparison.Ordinal) >= 0) return "tabliczki/znaczniki (" + tn + ")";
                if (sn.Backdrop == null && tn == "ScreenBackgroundBrushWidget") sn.Backdrop = w;
                var bw = w as BrushWidget;
                if (bw != null && !(w is TextWidget))
                {
                    var st = bw.ReadOnlyBrush != null ? bw.ReadOnlyBrush.DefaultStyle : null;
                    if (st != null) foreach (var sl in st.GetLayers()) if (sl != null && sl.Sprite != null && OurArt(sl.Sprite)) return "nasza grafika w pedzlu";
                }
                var bx = BoxOf(w);
                float clipB = kv.Value;
                if (w.Id == "CurrentProjectVisualWidget" && sn.ProjectCircle == null && !HasImage(w))
                    sn.ProjectCircle = w.ParentWidget;   // kolo projektu bez obrazu (czarne) - 299r5: takze sprite z niewczytanej kategorii / w pedzlu
                if (s != null && !(w is BrushWidget) && !(w is TextWidget) && !(w is ButtonWidget) && bx.H > 0.2f && bx.H <= 4f * sc && bx.Wd >= 200f * sc)
                    sn.Lines.Add(bx);
                var sp = w as ScrollablePanel;
                if (sp != null && bx.Wd > 100f * sc && bx.H > 60f * sc) { sn.Scrolls.Add(bx); scrollW.Add(w); }
                var btn = w as ButtonWidget;
                if (btn != null)
                {
                    string label = LabelOf(btn);
                    if (bx.Wd >= 40f * sc && bx.Wd <= 520f * sc && bx.H >= 18f * sc && bx.H <= 90f * sc && IsAction(btn, label)) sn.Btns.Add(bx);
                    else if (IsCorner(btn, bx, sc, label)) sn.Corners.Add(bx);
                    else if (label == null && IsBareSquare(bx, sc)) sn.BareCorners.Add(bx);
                    if (label == null && bx.Wd >= 12f * sc && bx.H >= 12f * sc && bx.Wd <= 120f * sc && bx.H <= 90f * sc) sn.BareBtns.Add(bx);
                    if (label != null && bx.Wd > 2f && bx.H > 2f) sn.AllBtns.Add(bx);
                    if (bx.Wd > 1f && bx.H > 1f && bx.Y < clipB) sn.Paint.Add(new Box { W = w, X = bx.X, Y = bx.Y, R = bx.R, B = Math.Min(bx.B, clipB) });
                    continue;   // wnetrza przyciskow nie sa rama
                }
                bool isText = w is TextWidget || w is RichTextWidget;
                if (isText && bx.Wd > 2f && bx.H > 2f)
                {
                    var tw = w as TextWidget; var rt = w as RichTextWidget;
                    string tx = tw != null ? tw.Text : rt.Text;
                    if (!string.IsNullOrEmpty(tx))
                    {
                        sn.Texts.Add(bx);
                        bool inScroll = false;
                        for (var p = w.ParentWidget; p != null && !inScroll; p = p.ParentWidget) inScroll = scrollW.Contains(p);
                        sn.TextInScroll.Add(inScroll);
                    }
                }
                else if (!isText && Drawn(w))
                {
                    float a = bx.Wd * bx.H;
                    if (bx.Wd >= 150f * sc && bx.H >= 80f * sc && a < 0.85f * screenA && bx.B < SH - 8f * sc) sn.Frames.Add(bx);
                    // ^ recenzja p. 4: oprawa do dolu ekranu (pas gradientu opcji 1920x150) to nie rama okna
                    if (bx.H >= 0.75f * SH && bx.Wd >= 0.25f * SW && bx.Wd <= 0.95f * SW) sn.Tall.Add(bx);
                    if (bx.B >= SH - 8f * sc && bx.H < 0.25f * SH && bx.Wd >= 0.15f * SW && bx.Wd < 0.95f * SW) sn.BottomBars.Add(bx);
                }
                if (bx.Wd > 1f && bx.H > 1f && bx.Y < clipB && Paints(w) && bx.Wd * bx.H < 0.5f * screenA)
                    sn.Paint.Add(new Box { W = w, X = bx.X, Y = bx.Y, R = bx.R, B = Math.Min(bx.B, clipB) });
                float childClip = w.ClipContents ? Math.Min(clipB, bx.B) : clipB;
                for (int i = w.ChildCount - 1; i >= 0; i--) stack.Push(new KeyValuePair<Widget, float>(w.GetChild(i), childClip));
            }
            return null;
        }

        // ------------------------------------------------------------ (1) za wysokie okno
        private static int TooTall(Scene sn)
        {
            float sc = sn.Sc, SH = sn.SH;
            Box f = default(Box);
            bool has = false;
            foreach (var c in sn.Tall)
            {
                if (c.Y >= 16f * sc && c.B <= SH - 16f * sc && c.H <= 0.92f * SH) continue;   // miesci sie
                if (!has || c.Wd * c.H > f.Wd * f.H) { f = c; has = true; }
            }
            if (!has) return 0;
            // przodek o stalej wysokosci z (prawie) tym samym prostokatem
            Widget A = null;
            int up = 0;
            for (var w = f.W; w != null && !ReferenceEquals(w, sn.Movie) && up < 4; w = w.ParentWidget, up++)
            {
                var wb = BoxOf(w);
                if (Math.Abs(wb.H - f.H) > 48f * sc) break;
                if (w.HeightSizePolicy == SizePolicy.Fixed) { A = w; break; }
                if (w.HeightSizePolicy != SizePolicy.StretchToParent) break;
            }
            if (A == null || A.SuggestedHeight < 100f) return 0;
            var ab = BoxOf(A);
            // granice: 5% od gory (tabliczka tytulu wystaje nad rame), dol - pasek mapy / belka innego filmu - 24 px, najwyzej 95% ekranu
            float topY = 0.05f * SH;
            float limitB = Math.Min(0.95f * SH, ObstacleTop(sn, ab.X, ab.R) - 24f * sc);
            float target = Math.Min(0.9f * SH, limitB - topY);
            float cut = ab.H - target;
            if (target < 0.5f * SH || cut < 8f * sc || !_tags.Add(Tag(A, "tall"))) return 0;
            SetV(A, 5, A.SuggestedHeight - cut / sc);
            // okno miedzy granicami (Center: po skroceniu srodek zostaje; Top/Bottom - przesuniecie)
            float newY = A.VerticalAlignment == VerticalAlignment.Top ? ab.Y : A.VerticalAlignment == VerticalAlignment.Bottom ? ab.Y + cut : ab.Y + cut * 0.5f;
            float wantY = Math.Max(topY, limitB - target);
            float dyA = wantY - newY;
            Shift(A, 0f, dyA / sc, "tallc");
            float dTop = wantY - ab.Y;            // przesuniecie gornej krawedzi okna (X w rogu)
            float newB = wantY + target;
            // X przy gornym rogu (pozycja od srodka ekranu, poza oknem) - za gorna krawedzia
            foreach (var x in sn.Corners)
                if (!IsUnder(x.W, A) && x.Cx > ab.X && x.Cx < ab.R + x.Wd && Math.Abs(x.Cy - ab.Y) < 1.5f * x.H + 40f * sc) Shift(x.W, 0f, dTop / sc, "tallx");
            // pas akcji w ramie: rzad przyciskow pod nowym dolem - tresc (dzieci rozciagniete) konczy sie wyzej o przycisk + 2x16 px, rzad w pas
            float bh = 0f;
            foreach (var b in sn.Btns) if (b.Cx > ab.X && b.Cx < ab.R && b.B > newB - 16f * sc && b.Y < SH + 300f * sc) bh = Math.Max(bh, b.H);
            if (bh > 0f)
            {
                float band = bh + 32f * sc;
                for (int i = 0; i < A.ChildCount; i++)
                {
                    var c = A.GetChild(i);
                    if (c == null || !c.IsVisible || c.HeightSizePolicy != SizePolicy.StretchToParent) continue;
                    var cb = BoxOf(c);
                    if (cb.H < 0.4f * ab.H || ab.B - cb.B > 80f * sc) continue;   // tylko tresc do dolu okna (nie tlo calego okna)
                    if (Drawn(c) && cb.H > 0.9f * ab.H) continue;                 // oprawa okna zostaje do dolu
                    float need = band - (ab.B - cb.B);
                    if (need > 1f && _tags.Add(Tag(c, "band"))) SetV(c, 7, c.MarginBottom + need / sc);
                }
                foreach (var b in sn.Btns)
                {
                    if (b.Cx <= ab.X || b.Cx >= ab.R || b.B <= newB - 16f * sc || b.Y >= SH + 300f * sc) continue;
                    if (IsUnder(b.W, A)) continue;   // przycisk w oknie jedzie z oknem - drugie przejscie (pas akcji) z nowego ukladu
                    float dy = newB - 16f * sc - b.B;
                    if (Math.Abs(dy) >= 1f) Shift(b.W, 0f, dy / sc, "tallrow");
                }
            }
            return 1;
        }

        // ------------------------------------------------------------ (2) listy: wysokosc z tresci, pelne wiersze, maska nad przyciskiem
        private static int Lists(Scene sn, float allowShrink)
        {
            float sc = sn.Sc, SH = sn.SH;
            int k = 0;
            foreach (var s in sn.Scrolls)
            {
                var sp = s.W as ScrollablePanel;
                if (sp == null) continue;
                var clip = sp.ClipRect ?? sp;
                var inner = sp.InnerPanel;
                if (inner == null || !inner.IsVisible) continue;
                var cb = BoxOf(clip);
                var ib = BoxOf(inner);
                if (cb.H < 60f * sc) continue;
                float content = ib.H;
                float slack = cb.H - content;
                // (a) lista krotsza niz okno - przodek o stalej wysokosci krotszy (okienko-lista, wybor oddzialu, werbunek)
                if (allowShrink > 0f && !sn.Full && content > 4f * sc && slack > 40f * sc)
                {
                    Widget A = null;
                    for (Widget w = sp; w != null && !ReferenceEquals(w, sn.Movie); w = w.ParentWidget)
                    {
                        if (w.HeightSizePolicy == SizePolicy.Fixed) { A = w; break; }
                        if (w.HeightSizePolicy != SizePolicy.StretchToParent) break;
                    }
                    float maxFw = 0f;
                    Box FF = default(Box);
                    foreach (var fr in sn.Frames) if (fr.Wd * fr.H > FF.Wd * FF.H) FF = fr;
                    maxFw = FF.Wd;
                    // tylko cale okno (okienko-lista) - nie jeden z paneli okna (prawy panel armii zostaje rowny z lewym).
                    // 299r5 (R4-1, R4-7): okno = przodek zawierajacy najwieksza rame filmu, a przyciski akcji pod nim naleza do niego
                    // (werbunek: lewy panel nie jest oknem; wybor oddzialow: rzad Cancel/Done poza panelem - tam skracanie rozsypywalo okno)
                    bool whole = A != null && FF.W != null && (ReferenceEquals(FF.W, A) || IsUnder(FF.W, A));
                    if (whole)
                    {
                        var ab0 = BoxOf(A);
                        foreach (var b in sn.Btns)
                            if (!IsUnder(b.W, A) && b.Cx > ab0.X && b.Cx < ab0.R && b.Y > ab0.B - 80f * sc && b.Y < ab0.B + 200f * sc) { whole = false; break; }
                    }
                    if (whole && !ReferenceEquals(A, sn.Movie) && BoxOf(A).Wd >= 0.7f * maxFw)
                    {
                        var ab = BoxOf(A);
                        float cut = Math.Min(slack - 16f * sc, ab.H - 200f * sc);
                        if (ab.H < 0.95f * SH && cut > 16f * sc && _tags.Add(Tag(A, "fit")))
                        {
                            SetV(A, 5, A.SuggestedHeight - cut / sc);
                            // X przy gornym rogu (pozycja od srodka ekranu, nie z okna) - za gorna krawedzia okna
                            float dTop = A.VerticalAlignment == VerticalAlignment.Top ? 0f : A.VerticalAlignment == VerticalAlignment.Bottom ? cut : cut * 0.5f;
                            float dBot = dTop - cut;
                            foreach (var x in sn.Corners)
                                if (!IsUnder(x.W, A) && x.Cx > ab.X && x.Cx < ab.R + x.Wd && Math.Abs(x.Cy - ab.Y) < 1.5f * x.H + 40f * sc) Shift(x.W, 0f, dTop / sc, "fitx");
                            // przyciski poza oknem pod jego dolem (Done od srodka ekranu) - za dolem
                            foreach (var b in sn.Btns)
                                if (!IsUnder(b.W, A) && b.Cx > ab.X && b.Cx < ab.R && b.Y >= ab.B - 24f * sc && b.Y < ab.B + 120f * sc) Shift(b.W, 0f, dBot / sc, "fitb");
                            k++;
                            continue;
                        }
                    }
                }
                // (b) maska: 16 px nad przyciskiem nachodzacym na liste (Delete w zapisie), potem granica pelnego wiersza
                float cutB = 0f;
                foreach (var b in sn.AllBtns)
                {
                    if (IsUnder(b.W, clip)) continue;
                    float ov = Math.Min(b.R, cb.R) - Math.Max(b.X, cb.X);
                    if (ov < 0.5f * b.Wd) continue;
                    if (b.Y < cb.B && b.Y > cb.Y + 0.4f * cb.H) cutB = Math.Max(cutB, cb.B - (b.Y - 16f * sc));
                }
                float viewB = cb.B - cutB;
                if (content > cb.H + 2f * sc)
                {
                    // wiersz przecinany przez dol maski - maska konczy sie na jego gorze (pelne wiersze); wiersz = najwyzej zaczynajacy sie
                    // przeciety widzet listy nizszy niz 30% okna listy (grupy zapisow sa wyzsze - liczy sie wpis w grupie)
                    float rowY = float.MaxValue;
                    var st = new Stack<KeyValuePair<Widget, int>>();
                    st.Push(new KeyValuePair<Widget, int>(inner, 0));
                    int seen = 0;
                    while (st.Count > 0 && seen++ < 3000)
                    {
                        var kv = st.Pop();
                        var r = kv.Key;
                        if (r == null || !r.IsVisible) continue;
                        if (!ReferenceEquals(r, inner))
                        {
                            var rb = BoxOf(r);
                            if (rb.B < cb.Y || rb.Y > viewB) continue;
                            if (rb.H >= 12f * sc && rb.H <= 0.3f * cb.H && rb.Y < viewB - 2f * sc && rb.B > viewB + 2f * sc && rb.Y > cb.Y + 40f * sc)
                                rowY = Math.Min(rowY, rb.Y);
                        }
                        if (kv.Value < 4) for (int i = 0; i < r.ChildCount; i++) st.Push(new KeyValuePair<Widget, int>(r.GetChild(i), kv.Value + 1));
                    }
                    // 299r5 (R4-3, R4-7): wiersz przecinany chowany tylko, gdy widac z niego najwyzej 24 px (skrawek); inaczej zostaje widoczny,
                    // a dol listy przechodzi w zanik 24 px (opcje kampanii: maska chowala caly 'Hero Battle Death Chance', ranking - 8. miejsce)
                    if (rowY < float.MaxValue && viewB - rowY <= 24f * sc && viewB - rowY < 0.5f * cb.H) cutB += viewB - rowY;
                    if (AddFade(clip, sp)) k++;
                }
                if (cutB < 2f * sc || cutB > 0.5f * cb.H) continue;
                if (!_tags.Add(Tag(clip, "mask"))) continue;
                if (!ReferenceEquals(clip, sp) && clip.HeightSizePolicy == SizePolicy.StretchToParent) SetV(clip, 7, clip.MarginBottom + cutB / sc);
                else if (clip.HeightSizePolicy == SizePolicy.Fixed) SetV(clip, 5, clip.SuggestedHeight - cutB / sc);
                else if (sp.HeightSizePolicy == SizePolicy.StretchToParent) SetV(sp, 7, sp.MarginBottom + cutB / sc);
                else continue;
                k++;
            }
            return k;
        }

        // ------------------------------------------------------------ (3) pas akcji
        /// <summary>Gorna krawedz paska mapy / belki innego filmu pod oknem (x0..x1); SH - brak. owners (gdy nie null) - filmy (dzieci korzeni warstw)
        /// z tymi belkami (do schowania paska mapy pod oknem z zaciemnieniem).</summary>
        private static float ObstacleTop(Scene sn, float x0, float x1, List<Widget> owners = null)
        {
            float best = sn.SH;
            var scr = ScreenManager.TopScreen;
            if (scr == null || scr.Layers == null) return best;
            float sc = sn.Sc;
            int n = 0;
            foreach (var layer in scr.Layers)
            {
                var gl = layer as GauntletLayer;
                var root = gl != null && gl.UIContext != null ? gl.UIContext.Root : null;
                if (root == null || !root.IsVisible || IsUnder(sn.Movie, root)) continue;
                for (int mi = 0; mi < root.ChildCount; mi++)
                {
                    var movie = root.GetChild(mi);
                    if (movie == null || !movie.IsVisible) continue;
                    var stack = new Stack<KeyValuePair<Widget, int>>();
                    stack.Push(new KeyValuePair<Widget, int>(movie, 0));
                    bool found = false;
                    while (stack.Count > 0 && n < 6000)
                    {
                        var kv = stack.Pop();
                        var w = kv.Key;
                        if (w == null || !w.IsVisible) continue;
                        n++;
                        var b = BoxOf(w);
                        if (b.Y > sn.SH || b.R < x0 || b.X > x1) continue;
                        if (b.B >= sn.SH - 6f * sc && b.H < 0.25f * sn.SH && b.Y > 0.6f * sn.SH && b.Wd >= 60f * sc && Drawn(w)) { best = Math.Min(best, b.Y); found = true; }
                        if (kv.Value < 10) for (int i = 0; i < w.ChildCount; i++) stack.Push(new KeyValuePair<Widget, int>(w.GetChild(i), kv.Value + 1));
                    }
                    if (found && owners != null && !owners.Contains(movie)) owners.Add(movie);
                }
            }
            return best;
        }

        // ------------------------------------------------------------ 299r5 (R4-4, R4-7, R4-1): pasek mapy pod oknem z zaciemnieniem
        private sealed class BarHide { internal Widget Bar, Popup; internal bool Vis; }
        private static readonly List<BarHide> _barHides = new List<BarHide>();
        private static int _barLogs;

        /// <summary>Okno z zaciemnieniem na mapie, ktorego pas akcji nie miesci sie nad paskiem mapy: filmy paska (pod zaciemnieniem, i tak nieklikalne)
        /// chowane do zamkniecia okna (BarsTick, ForgetMovie). Tylko IsVisible filmu w warstwie paska (MapBarSkin623 chowa korzen warstwy - inny widzet).
        /// Zwraca nowa granice dolu (dol ekranu - 24 px) albo limit bez zmian.</summary>
        private static float HideBarsFor(Scene sn, float x0, float x1, float limit)
        {
            if (!sn.Dim || sn.Global || sn.Full || !HudScreen() || MissionScreenTop()) return limit;
            var owners = new List<Widget>();
            float top = ObstacleTop(sn, x0, x1, owners);
            if (owners.Count == 0 || top >= sn.SH) return limit;
            // recenzja R5 p. 7: chowany tylko film paska mapy (ListPanel 'MapBar' / CenterPanel / InfoBarWidget), nie dziennik czatu i inne
            // nakladki u dolu; gdy cos innego zostaje u dolu - granica bez zmian (pas akcji nad nim)
            int all = owners.Count;
            owners.RemoveAll(o => !IsMapBarMovie(o));
            if (owners.Count == 0) return limit;
            foreach (var o in owners)
            {
                bool had = false;
                foreach (var h in _barHides) if (ReferenceEquals(h.Bar, o)) { had = true; break; }
                if (had) continue;
                _barHides.Add(new BarHide { Bar = o, Popup = sn.Movie, Vis = o.IsVisible });
                o.IsVisible = false;
            }
            if (_barLogs < 20) { _barLogs++; Log.Info(P + "uklad: pasek mapy schowany pod oknem " + MovieName(sn.Movie) + " (" + owners.Count + " filmow) - pas akcji w ramie nad dolem ekranu."); }
            return owners.Count == all ? Math.Max(limit, sn.SH - 24f * sn.Sc) : limit;
        }

        private static bool IsMapBarMovie(Widget m)
        {
            return FindChildId(m, "MapBar") != null || FindChildId(m, "InfoBarWidget") != null || FindChildId(m, "MapBarScreenCenterScopeTarget") != null;
        }

        /// <summary>Pasek z powrotem: okno popup zamkniete (null - wszystkie). Tylko gdy nadal schowany przez nas.</summary>
        private static void BarsShow(Widget popup, string why)
        {
            if (_barHides.Count == 0) return;
            int n = 0;
            for (int i = _barHides.Count - 1; i >= 0; i--)
            {
                var h = _barHides[i];
                if (popup != null && !ReferenceEquals(h.Popup, popup)) continue;
                try { if (h.Bar != null && !h.Bar.IsVisible) h.Bar.IsVisible = h.Vis; n++; } catch { }
                _barHides.RemoveAt(i);
            }
            if (n > 0 && _barLogs < 40) { _barLogs++; Log.Info(P + "uklad: pasek mapy z powrotem (" + why + ")."); }
        }

        /// <summary>Co 0.05-0.2 s: okno, pod ktorym schowano pasek, zamkniete albo niewidoczne, albo inny ekran - pasek wraca.</summary>
        internal static void BarsTick()
        {
            if (_fades.Count > 0) FadesTick();
            if (_barHides.Count == 0) return;
            bool map = HudScreen() && !MissionScreenTop();
            for (int i = _barHides.Count - 1; i >= 0; i--)
            {
                var p = _barHides[i].Popup;
                if (!map || p == null || p.ParentWidget == null || !p.IsVisible || (p.ParentWidget != null && !p.ParentWidget.IsVisible)) BarsShow(p, "okno zamkniete");
            }
        }

        private static Widget Lca(Widget a, Widget b)
        {
            for (var p = a; p != null; p = p.ParentWidget) if (IsUnder(b, p)) return p;
            return null;
        }

        /// <summary>299r5 (R4-2, R4-8): widoczny dol ramy - oprawa frame_9 rysowana poza widzetem (ExtendBottom), a jej linia 14 j. do wewnatrz.</summary>
        private static float VisB(Box c, float sc)
        {
            var s = c.W.Sprite;
            if (s != null && s.Name == "frame_9" && !(c.W is BrushWidget) && c.W.ExtendBottom >= 14f) return c.B + (c.W.ExtendBottom - 14f) * sc;
            return c.B;
        }

        private static void ActionRows(Scene sn, ref int moved, ref int ext)
        {
            var btns = sn.Btns;
            if (btns.Count == 0) return;
            float sc = sn.Sc, SH = sn.SH;
            btns.Sort((p, q) => p.Cy.CompareTo(q.Cy));
            var used = new bool[btns.Count];
            for (int i = 0; i < btns.Count; i++)
            {
                if (used[i]) continue;
                var row = new List<Box> { btns[i] };
                used[i] = true;
                for (int j = i + 1; j < btns.Count; j++)
                    if (!used[j] && Math.Abs(btns[j].Cy - btns[i].Cy) < 0.5f * btns[i].H) { row.Add(btns[j]); used[j] = true; }
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue, bh = 0f;
                foreach (var b in row) { x0 = Math.Min(x0, b.X); y0 = Math.Min(y0, b.Y); x1 = Math.Max(x1, b.R); y1 = Math.Max(y1, b.B); bh = Math.Max(bh, b.H); }
                float cx = (x0 + x1) * 0.5f;
                // 299r4 (recenzja p. 2): przyciski bez napisu w pasie rzedu (okragly reset armii miedzy Cancel i Done) jada z rzedem w gore
                var rider = new List<Box>();
                foreach (var o in sn.BareBtns)
                    if (o.Cy > y0 && o.Cy < y1 && o.Cx > x0 - 40f * sc && o.Cx < x1 + 40f * sc && !IsUnderAny(o.W, row)) rider.Add(o);
                // 299r5 (R4-5): ekran pelny (Opcje, MCM, misja-opcje) - rzad zawsze 24 px nad dolem ekranu, takze gdy stoi w ramie
                if (sn.Full && y1 > SH - 24f * sc && y1 <= SH + 40f * sc)
                {
                    float dy = Math.Min(160f * sc, y1 - (SH - 24f * sc));
                    foreach (var b in row) if (Shift(b.W, 0f, -dy / sc, "rowscr")) moved++;
                    foreach (var o in rider) Shift(o.W, 0f, -dy / sc, "rowscrr");
                    y0 -= dy; y1 -= dy;
                }
                Box f = default(Box);
                bool has = false;
                float fVisB = 0f;
                foreach (var c in sn.Frames)
                {
                    if (c.X > cx || c.R < cx) continue;
                    if (c.Wd < (x1 - x0) + 16f * sc || c.H < 2.5f * bh) continue;
                    if (c.Y > y0 - bh) continue;                                   // rama nad rzedem
                    float vb = VisB(c, sc);
                    if (vb < y0 - 2f * bh || vb > y1 + 2.5f * bh) continue;       // dol ramy przy rzedzie (nie lista nad nim, nie tlo calego okna)
                    if (!has || c.Wd * c.H > f.Wd * f.H) { f = c; has = true; fVisB = vb; }
                }
                if (!has)
                {
                    // okno bez ramy przy rzedzie: rzad 24 px nad dolem ekranu (jak w R3)
                    if (!sn.Full && !sn.Keep && y1 > SH - 24f * sc && y1 <= SH + 40f * sc)
                    {
                        float dy = Math.Min(160f * sc, y1 - (SH - 24f * sc));
                        foreach (var b in row) if (Shift(b.W, 0f, -dy / sc, "rowscr")) moved++;
                    }
                    continue;
                }
                // granica dolu: pasek mapy / belka innego filmu - 24 px; inaczej dol ekranu - 24 px (okno) albo 16 px (ekran pelny)
                float limit = Math.Min(SH - (sn.Full ? 16f : 24f) * sc, ObstacleTop(sn, f.X, f.R) - 24f * sc);
                float needB = Math.Max(fVisB, y1 + 16f * sc);
                // 299r5: okno z zaciemnieniem na mapie wiecej niz siega pasek mapy - pasek schowany pod oknem (do zamkniecia), granica = dol ekranu - 24 px
                if (needB > limit && !sn.Full) limit = HideBarsFor(sn, f.X, f.R, limit);
                float lift = 0f, rowUp = 0f;
                if (sn.Keep)
                {
                    // R4-1: uklad gry nietkniety (kolejnosc dzieci, wyrownanie, pozycje) - tylko rama rysowana do rzedu + 16 px, najwyzej do granicy
                    needB = Math.Min(needB, Math.Max(fVisB, limit));
                }
                else if (needB > limit && !sn.Full)
                {
                    float over = needB - limit;
                    // cale okno w gore do 16 px od gory (najwyzszy element okna: rama, tabliczka tytulu, napisy, rogi)
                    float top = f.Y;
                    foreach (var t in sn.Texts) if (t.Cx > f.X && t.Cx < f.R && t.B > f.Y - 200f * sc && t.Y < f.Y + 200f * sc) top = Math.Min(top, t.Y);
                    foreach (var c in sn.Frames) if (c.Cx > f.X && c.Cx < f.R && c.B > f.Y && c.Y < f.Y + 40f * sc) top = Math.Min(top, c.Y);
                    foreach (var c in sn.Corners) if (Math.Abs(c.Cx - f.R) < 80f * sc && Math.Abs(c.Cy - f.Y) < 80f * sc) top = Math.Min(top, c.Y);
                    lift = Math.Max(0f, Math.Min(over, top - 16f * sc));
                    if (lift >= 1f && LiftPopup(sn, f, row, lift)) { moved++; }
                    else lift = 0f;
                    over -= lift;
                    if (over > 1f)
                    {
                        // reszta: rzad w gore do wolnego pasa nad nim (napisy, listy i ramy w szerokosci rzedu)
                        float free = float.MinValue;
                        foreach (var t in sn.Texts) if (t.R > x0 && t.X < x1 && t.B <= y0 + 2f * sc && t.Y >= f.Y) free = Math.Max(free, t.B);
                        foreach (var s in sn.Scrolls) if (s.R > x0 && s.X < x1 && s.B <= y0 + 2f * sc && s.Y >= f.Y) free = Math.Max(free, s.B);
                        float room = free > float.MinValue ? (y0 - free) - 16f * sc : 0f;
                        rowUp = Math.Max(0f, Math.Min(over, room));
                        if (rowUp >= 1f) { foreach (var b in row) if (Shift(b.W, 0f, -rowUp / sc, "rowup")) moved++; }
                        else rowUp = 0f;
                        over -= rowUp;
                        // 299r4 (recenzja p. 3, R3-1): dalej brak miejsca - lista nad rzedem krotsza o pelne wiersze, rzad w gore o reszte
                        if (over > 1f)
                        {
                            float got = ShrinkListAbove(sn, f, x0, x1, y0 - rowUp, over);
                            if (got >= 1f)
                            {
                                foreach (var b in row) if (Shift(b.W, 0f, -got / sc, "rowup2")) moved++;
                                rowUp += got;
                            }
                        }
                        if (rowUp >= 1f) foreach (var o in rider) Shift(o.W, 0f, -rowUp / sc, "rowupr");
                    }
                }
                // dol ramy (po podniesieniu okna i rzedu) = rzad + 16 px
                float fB = fVisB - lift, rB = y1 - lift - rowUp;
                float du = (sn.Keep ? needB : rB + 16f * sc) - fB;
                if (du > 1f)
                {
                    float target = fVisB + du;   // widoczny dol ramy (uklad sprzed podniesienia - warstwy okna jada razem)
                    // 299r5 (R4-2, R4-8): wszystkie warstwy oprawy okna (plotno + rama frame_9 z wlasnym Extend) do tego samego widocznego dolu,
                    // inaczej skora wystawala pod rame albo rama pod skore
                    foreach (var c in sn.Frames)
                    {
                        if (Math.Min(c.R, f.R) - Math.Max(c.X, f.X) < 0.5f * f.Wd) continue;
                        float vb = VisB(c, sc);
                        // recenzja R5 p. 4: tylko warstwy oprawy samego okna (ten sam prostokat co rama +-3 px albo plotno standart_popup),
                        // nie panele wewnetrzne (tlo panelu armii wchodzilo pod przyciski)
                        bool layer = (Math.Abs(c.X - f.X) <= 3f * sc && Math.Abs(c.R - f.R) <= 3f * sc && Math.Abs(c.Y - f.Y) <= 3f * sc)
                                     || (c.W.Sprite != null && c.W.Sprite.Name == "StdAssets\\standart_popup");
                        bool same = Math.Abs(vb - fVisB) <= 3f * sc && layer || ReferenceEquals(c.W, f.W) || (layer && c.H >= 0.7f * f.H && Math.Abs(vb - fVisB) <= 24f * sc);
                        if (!same) continue;
                        float d = (float)Math.Ceiling((target - vb) / sc);
                        if (d >= 1f && ExtendBy(c.W, d)) ext++;
                    }
                }
                if (sn.Keep) continue;
                foreach (var b in row)
                {
                    float dx = 0f;
                    if (b.X < f.X + 24f * sc) dx = (f.X + 24f * sc - b.X);
                    else if (b.R > f.R - 24f * sc) dx = (f.R - 24f * sc - b.R);
                    if (Math.Abs(dx) < 1f) continue;
                    bool hit = false;
                    foreach (var o in row)
                        if (!ReferenceEquals(o.W, b.W) && b.X + dx < o.R && b.R + dx > o.X) { hit = true; break; }
                    if (hit) continue;
                    if (Shift(b.W, dx / sc, 0f, "rowx")) moved++;
                }
            }
        }

        private static bool IsUnderAny(Widget w, List<Box> row)
        {
            foreach (var b in row) if (IsUnder(w, b.W) || IsUnder(b.W, w)) return true;
            return false;
        }

        /// <summary>299r4 (R3-1): lista (ScrollablePanel) w ramie nad rzedem - maska krotsza o pelne wiersze (co najmniej need px); zwraca o ile rzad moze
        /// pojsc w gore (need, gdy maska skrocona; 0 - brak listy albo za malo wierszy).</summary>
        private static float ShrinkListAbove(Scene sn, Box f, float x0, float x1, float rowTop, float need)
        {
            float sc = sn.Sc;
            Box best = default(Box);
            bool has = false;
            foreach (var s in sn.Scrolls)
            {
                if (s.R <= x0 || s.X >= x1 || s.Y < f.Y || s.B > rowTop + 2f * sc) continue;
                if (!has || s.B > best.B) { best = s; has = true; }
            }
            if (!has) return 0f;
            var sp = best.W as ScrollablePanel;
            if (sp == null || sp.InnerPanel == null) return 0f;
            var clip = sp.ClipRect ?? sp;
            var cb = BoxOf(clip);
            // napisy poza lista miedzy nia a rzedem - tam lista nie siega, skrocenie nic nie da
            for (int i = 0; i < sn.Texts.Count; i++)
            {
                var t = sn.Texts[i];
                if (sn.TextInScroll[i] || t.R <= x0 || t.X >= x1) continue;
                if (t.Y >= cb.B - 2f * sc && t.B <= rowTop + 2f * sc) return 0f;
            }
            float gap = rowTop - cb.B;                       // obecny odstep listy od rzedu
            float cut = need - Math.Max(0f, gap - 16f * sc); // ile maska musi oddac, by rzad mial 16 px pod lista
            if (cut <= 0f) return need;
            float rowH = RowHeight(sp.InnerPanel, cb, sc);
            if (rowH < 12f * sc) return 0f;
            cut = (float)Math.Ceiling(cut / rowH) * rowH;
            if (cut > 0.5f * cb.H || !_tags.Add(Tag(clip, "mask2"))) return 0f;
            if (!ReferenceEquals(clip, sp) && clip.HeightSizePolicy == SizePolicy.StretchToParent) SetV(clip, 7, clip.MarginBottom + cut / sc);
            else if (clip.HeightSizePolicy == SizePolicy.Fixed) SetV(clip, 5, clip.SuggestedHeight - cut / sc);
            else if (sp.HeightSizePolicy == SizePolicy.StretchToParent) SetV(sp, 7, sp.MarginBottom + cut / sc);
            else return 0f;
            return need;
        }

        /// <summary>Najczestsza wysokosc wiersza listy (widzety na >= 60% szerokosci, 12 px - 30% okna listy).</summary>
        private static float RowHeight(Widget inner, Box cb, float sc)
        {
            var cnt = new Dictionary<int, int>();
            var st = new Stack<KeyValuePair<Widget, int>>();
            st.Push(new KeyValuePair<Widget, int>(inner, 0));
            int seen = 0;
            while (st.Count > 0 && seen++ < 1500)
            {
                var kv = st.Pop();
                var r = kv.Key;
                if (r == null || !r.IsVisible) continue;
                if (!ReferenceEquals(r, inner))
                {
                    var rb = BoxOf(r);
                    if (rb.Wd >= 0.6f * cb.Wd && rb.H >= 12f * sc && rb.H <= 0.3f * cb.H)
                    {
                        int h = (int)Math.Round(rb.H);
                        int c; cnt.TryGetValue(h, out c); cnt[h] = c + 1;
                        continue;   // wiersz - bez jego wnetrza
                    }
                }
                if (kv.Value < 3) for (int i = 0; i < r.ChildCount; i++) st.Push(new KeyValuePair<Widget, int>(r.GetChild(i), kv.Value + 1));
            }
            int best = 0, bc = 0;
            foreach (var kv in cnt) if (kv.Value > bc || (kv.Value == bc && kv.Key > best)) { best = kv.Key; bc = kv.Value; }
            return best;
        }

        /// <summary>Okno (rama + rzad przyciskow + rogi) w gore o dy px: dzieci wspolnego przodka ramy i rzedu, ktore leza na oknie (bez zaciemnienia).</summary>
        private static bool LiftPopup(Scene sn, Box f, List<Box> row, float dy)
        {
            var P = f.W;
            foreach (var b in row) { P = Lca(P, b.W); if (P == null) return false; }
            if (ReferenceEquals(P, sn.Movie.ParentWidget)) return false;
            float sc = sn.Sc;
            if (ReferenceEquals(P, f.W)) return Shift(P, 0f, -dy / sc, "lift");
            return LiftChildren(sn, P, f, row, dy, 0);
        }

        /// <summary>299r5 (R4-7): dzieci na oknie w gore; dziecko na caly ekran (opakowanie z zaciemnieniem), w ktorym lezy rama albo rzad - jego dzieci
        /// (wczesniej pomijane w calosci - zarzadzanie osada bez podniesienia).</summary>
        private static bool LiftChildren(Scene sn, Widget P, Box f, List<Box> row, float dy, int depth)
        {
            float sc = sn.Sc;
            bool any = false;
            float ex = 80f * sc;
            for (int i = 0; i < P.ChildCount; i++)
            {
                var c = P.GetChild(i);
                if (c == null || !c.IsVisible) continue;
                var cb = BoxOf(c);
                bool path = IsUnder(f.W, c);
                foreach (var b in row) path |= IsUnder(b.W, c);
                if (cb.Wd * cb.H >= 0.85f * sn.SW * sn.SH)
                {
                    // zaciemnienie / tlo na caly ekran zostaje; opakowanie okna - w glab
                    if (path && depth < 3) any |= LiftChildren(sn, c, f, row, dy, depth + 1);
                    continue;
                }
                bool onPopup = cb.R > f.X - ex && cb.X < f.R + ex && cb.B > f.Y - ex && cb.Y < f.B + 3f * ex;
                if (!onPopup && !path) continue;
                any |= Shift(c, 0f, -dy / sc, "lift");
            }
            return any;
        }

        // ------------------------------------------------------------ (4) X i ikony rogu
        private static void Corners(Scene sn, ref int xs)
        {
            float sc = sn.Sc;
            foreach (var b in sn.Corners)
            {
                Box f = default(Box);
                bool has = sn.BareFrame.TryGetValue(b.W, out f);
                float reach = Math.Max(1.5f * Math.Max(b.Wd, b.H), 60f * sc);
                if (!has) foreach (var c in sn.Frames)
                {
                    // 299r5 (R4-2): rama, przy ktorej prawym gornym rogu lezy przycisk - takze gdy okno skrocone po dopasowaniu wysokosci
                    // (X 30-50 px nad nowa gora ramy); rama nie moze zawierac samego przycisku jako tla
                    if (c.Wd < 150f * sc || IsUnder(c.W, b.W)) continue;
                    if (Math.Abs(b.Cx - c.R) > reach || Math.Abs(b.Cy - c.Y) > reach) continue;
                    if (!has || c.Wd * c.H > f.Wd * f.H) { f = c; has = true; }
                }
                if (!has) continue;
                // 299r5: X kotwiczony DO prostokata ramy (12 px wewnatrz naroza) - w obie strony, kazde przejscie poprawia (Nudge), opakowanie X
                // (staly widzet od srodka ekranu z jednym przyciskiem) przesuwane razem z nim
                float dx = f.R - 12f * sc - b.R, dy = f.Y + 12f * sc - b.Y;
                if (Math.Abs(dx) < 1f && Math.Abs(dy) < 1f) continue;
                var mv = CornerHost(b.W, sc);
                if (!Nudge(mv, dx / sc, dy / sc, "x")) continue;
                xs++;
                if (_cornerLogs < 12) { _cornerLogs++; Log.Info(P + "uklad: rog " + (b.W.Id ?? "") + " w " + MovieName(sn.Movie) + " - o " + dx.ToString("0") + "," + dy.ToString("0") + " px do ramy " + f.X.ToString("0") + "," + f.Y.ToString("0") + "-" + f.R.ToString("0") + "."); }
            }
        }

        private static int _cornerLogs;

        /// <summary>Opakowanie przycisku rogu o tym samym prostokacie (Widget od srodka ekranu z jednym dzieckiem) - przesuwane zamiast przycisku.</summary>
        private static Widget CornerHost(Widget b, float sc)
        {
            var bb = BoxOf(b);
            Widget best = b;
            for (var p = b.ParentWidget; p != null && p.ParentWidget != null; p = p.ParentWidget)
            {
                if (p.ChildCount > 3) break;
                var pb = BoxOf(p);
                if (Math.Abs(pb.X - bb.X) > 4f * sc || Math.Abs(pb.Y - bb.Y) > 4f * sc || Math.Abs(pb.R - bb.R) > 4f * sc || Math.Abs(pb.B - bb.B) > 4f * sc) break;
                best = p;
            }
            return best;
        }

        // ------------------------------------------------------------ (5) rama do tresci
        private static int FrameTrim(Scene sn)
        {
            float sc = sn.Sc, SW = sn.SW, SH = sn.SH;
            int k = 0;
            foreach (var f in sn.Frames)
            {
                if (f.H < 200f * sc || f.Wd * f.H >= 0.5f * SW * SH || f.Wd >= 0.6f * SW) continue;
                bool known = _trimNow.ContainsKey(f.W);
                if (!known && (Find(f.W, 2) != null || Find(f.W, 3) != null)) continue;   // rama pasa akcji
                float contentB = float.MinValue;
                int items = 0;
                bool rich = false;
                foreach (var p in sn.Paint)
                {
                    if (ReferenceEquals(p.W, f.W) || IsUnder(f.W, p.W)) continue;                       // sama rama i jej przodkowie
                    if (p.Cx < f.X || p.Cx > f.R || p.Y < f.Y - 2f * sc || p.Y >= f.B) continue;
                    if (p.H > 0.8f * f.H && Math.Abs(p.B - f.B) < 8f * sc) continue;                    // warstwy ramy / tlo z tym samym dolem
                    contentB = Math.Max(contentB, p.B);
                    items++;
                    if (sn.Full && p.W is RichTextWidget && IsUnder(p.W, f.W)) rich = true;
                }
                float du = 0f;
                float slack = f.B - contentB;
                // 299r4 (recenzja p. 6): panel opisu w ekranie pelnym (Opcje, MCM - opis zmienia sie po najechaniu) - rama zostaje cala
                if (items >= 2 && slack > 64f * sc && !rich)
                {
                    // nie skracac ramy nad przyciskiem/rzedem tuz pod nia (pas akcji ma pierwszenstwo)
                    bool rowBelow = false;
                    foreach (var b in sn.Btns) if (b.Cx > f.X && b.Cx < f.R && b.Y >= contentB && b.Y < f.B + 60f * sc) rowBelow = true;
                    if (!rowBelow) du = -(float)Math.Floor((slack - 24f * sc) / sc);
                }
                if ((du < 0f || known) && ExtendAbs(f.W, du)) k++;
            }
            if (k > 0 || HasTrim(sn.Movie)) _liveMovies.Add(sn.Movie);
            return k;
        }

        private static bool HasTrim(Widget movie)
        {
            foreach (var kv in _trimNow) if (kv.Value < -0.5f && IsUnder(kv.Key, movie)) return true;
            return false;
        }

        /// <summary>Co 0.6 s: filmy z rama do tresci - tresc mogla urosnac (zakladka wygladu, nowe wiersze) albo zmalec; rama za trescia.
        /// 299r4 (recenzja p. 5): pelny pomiar filmu tylko gdy zmienil sie podpis tresci skracanych ram (liczba widocznych widzetow i ich wysokosci
        /// w poddrzewach ram) - na wygladzie (FaceGen) i w MCM bez pelnego przejscia co 0.6 s. Przy okazji: zapisy zamknietych filmow zapominane.</summary>
        private static void LiveTrimTick()
        {
            PurgeClosed();
            if (_liveMovies.Count == 0 || !Geo()) return;
            List<Widget> gone = null;
            foreach (var m in new List<Widget>(_liveMovies))
            {
                var root = m.ParentWidget;
                if (root == null || !m.IsVisible || _skipMovies.Contains(m)) { (gone ?? (gone = new List<Widget>())).Add(m); continue; }
                long sig = TrimSig(m);
                long old;
                if (_liveSig.TryGetValue(m, out old) && old == sig) continue;
                _liveSig[m] = sig;
                var sn = new Scene { Movie = m, Global = _globalMovies.Contains(m) };
                var ctx = m.Context;
                sn.Sc = ctx != null && ctx.Scale > 0.01f ? ctx.Scale : 1f;
                sn.SW = _sx(root); sn.SH = _sy(root);
                if (sn.SW < 100f || sn.SH < 100f) continue;
                string why = Collect(sn);
                if (why != null) { UndoMovie(m); _skipMovies.Add(m); (gone ?? (gone = new List<Widget>())).Add(m); continue; }
                FrameTrim(sn);
            }
            if (gone != null) foreach (var m in gone) { _liveMovies.Remove(m); _liveSig.Remove(m); }
            if (_liveMovies.Count > 50) { _liveMovies.Clear(); _liveSig.Clear(); }
        }

        /// <summary>Podpis tresci ram filmu ze skroconym dolem: liczba widocznych widzetow i suma ich wysokosci (piksele) w poddrzewach tych ram.</summary>
        private static long TrimSig(Widget movie)
        {
            long sig = 17;
            int n = 0;
            var st = new Stack<Widget>();
            foreach (var kv in _trimNow)
            {
                if (kv.Key.ParentWidget == null || !IsUnder(kv.Key, movie)) continue;
                // tresc ramy to zwykle rodzenstwo oprawy (oprawa i tresc w jednym rodzicu) - podpis z rodzica ramy
                var top = kv.Key.ParentWidget ?? kv.Key;
                st.Push(top);
                while (st.Count > 0 && n < 6000)
                {
                    var w = st.Pop();
                    if (w == null || !w.IsVisible) continue;
                    n++;
                    sig = sig * 31 + (long)Math.Round(_sy(w)) + 7;
                    for (int i = 0; i < w.ChildCount; i++) st.Push(w.GetChild(i));
                }
                st.Clear();
            }
            return sig;
        }

        /// <summary>Filmy, ktore mialy uklad, a sa juz zamkniete (bez rodzica) - zapomniane (ForgetMovie).</summary>
        private static void PurgeClosed()
        {
            List<Widget> dead = null;
            foreach (var kv in _layPass) if (kv.Key.ParentWidget == null) (dead ?? (dead = new List<Widget>())).Add(kv.Key);
            if (dead != null) foreach (var m in dead) ForgetMovie(m);
        }

        // ------------------------------------------------------------ (6) ekran pelny: tytuly, belka u dolu, arkusz
        /// <summary>299r5 (R4-6): tytuly ekranow pelnych (OPTIONS, MOD OPTIONS, SAVED CAMPAIGNS, BANNER EDITOR, CHARACTER CUSTOMIZATION...).
        /// Duzy napis albo napis w tabliczce przy gorze: srodek napisu y 60-70 px (65), gora >= 16 px; JEDEN kartusz - oprawa nad tabliczka
        /// (tabbar_long pod tabliczka z nazwa = druga pusta tabliczka w stylu B) bez obrazka. Napisy tuz pod (wersja pod 'Modules') jada razem,
        /// potem osobny wiersz 16 px pod tytulem (R4-8). Przesuniecie ograniczone wolnym miejscem pod grupa (listy, przyciski, napisy, ramy).
        /// Maly napis poza tabliczka - jak w R3 (pas 0-24 px bez tekstu na srodku, 0-16 poza nim).</summary>
        private static int Titles(Scene sn)
        {
            float sc = sn.Sc, SW = sn.SW;
            int k = 0;
            var scr0 = ScreenManager.TopScreen;
            if (scr0 != null && scr0.GetType().Name.IndexOf("Initial", StringComparison.Ordinal) >= 0) return 0;   // menu glowne - uklad gry (bez oceny R4)
            var moved = new HashSet<Widget>();
            for (int i = 0; i < sn.Texts.Count; i++)
            {
                var t = sn.Texts[i];
                if (sn.TextInScroll[i] || t.B <= 0f || t.Wd > 0.6f * SW || t.Cy > 110f * sc) continue;
                float fp = FontPx(t.W, sc);
                float glyphTop = fp > 0f ? Math.Min(t.Y, t.Cy - 0.5f * fp) : t.Y;
                bool centre = Math.Abs(t.Cx - SW * 0.5f) <= 0.25f * SW;
                // tabliczka (p1) i oprawa nad nia (p2): przodkowie z oprawa, niscy, przy gorze ekranu
                Widget p1 = null, p2 = null;
                bool inBtn = false;
                for (Widget p = t.W.ParentWidget; p != null && p.ParentWidget != null && !ReferenceEquals(p, sn.Movie); p = p.ParentWidget)
                {
                    var pb = BoxOf(p);
                    if (pb.H > 200f * sc || pb.Wd > 0.7f * SW) break;
                    if (p is ButtonWidget) { inBtn = true; break; }   // recenzja R5 p. 6: napis w przycisku (zakladka) nie jest tytulem
                    if (Drawn(p) && pb.Y < 60f * sc)
                    {
                        if (p1 == null) p1 = p;
                        else { p2 = p; break; }
                    }
                }
                if (inBtn) continue;
                bool title = p1 != null || fp >= 26f * sc;
                float dy;
                if (title)
                {
                    if (t.Cy >= 55f * sc && glyphTop >= 16f * sc - 1f) continue;
                    dy = Math.Max(65f * sc - t.Cy, 16f * sc - glyphTop);
                }
                else
                {
                    float want = 24f * sc;
                    if (glyphTop >= want - 1f) continue;
                    if (!centre && glyphTop >= 16f * sc - 1f) continue;   // poza srodkiem wystarczy pas 0-16 bez tekstu
                    dy = want - glyphTop;
                }
                if (dy < 1f || dy > 80f * sc) continue;
                Widget move = p2 ?? p1 ?? t.W;
                if (move != t.W && p2 == null && p1 != null && Collides(sn, p1, BoxOf(p1), dy)) move = t.W;   // tabliczka na zakladkach - sam napis
                if (moved.Contains(move)) continue;
                var mb = BoxOf(move);
                // napisy tuz pod (wersja pod 'Modules') - jada razem; ich dol liczy sie do wolnego miejsca
                var carried = new List<Box>();
                float groupB = mb.B;
                for (int j = 0; j < sn.Texts.Count; j++)
                {
                    var u = sn.Texts[j];
                    if (ReferenceEquals(u.W, t.W) || IsUnder(u.W, move) || sn.TextInScroll[j]) continue;
                    if (u.R < mb.X || u.X > mb.R || u.Y < mb.B - 6f * sc || u.Y > mb.B + 40f * sc || u.Y <= t.Y) continue;
                    carried.Add(u);
                    groupB = Math.Max(groupB, u.B);
                }
                float room = FreeBelow(sn, move, mb, groupB, carried);
                float minDy = Math.Max(0f, 16f * sc - glyphTop);
                if (dy > room) dy = Math.Max(minDy, room);
                if (dy < 1f) continue;
                if (!Shift(move, 0f, dy / sc, "title")) continue;
                moved.Add(move);
                k++;
                foreach (var u in carried) Shift(u.W, 0f, dy / sc, "title2");
                // jeden kartusz: oprawa nad tabliczka z nazwa bez obrazka (tabliczka z napisem zostaje)
                // recenzja R5 p. 6: tylko znana pusta tabliczka gry (tabbar_long / tabbar_standart) nad tabliczka z innym obrazkiem
                if (p1 != null && p2 != null && !(p2 is BrushWidget) && p2.Sprite != null && PlateNames.Contains(p2.Sprite.Name ?? "")
                    && (p1.Sprite == null || p1.Sprite.Name != p2.Sprite.Name) && _tags.Add(Tag(p2, "plate2"))) SetSprite(p2, null);
                // R4-8: napis pod tytulem (wersja gry) osobnym wierszem 16 px pod nim, jesli jest miejsce
                float tB = t.B + dy;
                foreach (var u in carried)
                {
                    float need = tB + 16f * sc - (u.Y + dy);
                    if (need < 1f || need > 40f * sc) continue;
                    if (u.B + dy + need > groupB + room) continue;   // brak miejsca nad lista - zostaje
                    Shift(u.W, 0f, need / sc, "title3");
                }
            }
            return k;
        }

        private static readonly HashSet<string> PlateNames = new HashSet<string> { "StdAssets\\tabbar_long", "StdAssets\\tabbar_standart" };

        /// <summary>Wolne miejsce pod grupa tytulu (px): najblizszy element ponizej (przyciski, napisy, ramy, listy) w szerokosci grupy - 8 px.</summary>
        private static float FreeBelow(Scene sn, Widget move, Box mb, float groupB, List<Box> carried)
        {
            float sc = sn.Sc;
            float minY = float.MaxValue;
            foreach (var L in new[] { sn.AllBtns, sn.Texts, sn.Frames, sn.Scrolls })
                foreach (var o in L)
                {
                    if (IsUnder(o.W, move) || IsUnder(move, o.W)) continue;
                    bool c = false;
                    foreach (var u in carried) if (ReferenceEquals(u.W, o.W)) { c = true; break; }
                    if (c) continue;
                    if (o.R <= mb.X || o.X >= mb.R) continue;
                    if (o.Y < groupB - 2f * sc) continue;
                    minY = Math.Min(minY, o.Y);
                }
            return minY == float.MaxValue ? 80f * sc : minY - groupB - 8f * sc;
        }

        private static bool Collides(Scene sn, Widget plate, Box pb, float dy)
        {
            float sc = sn.Sc;
            foreach (var L in new[] { sn.AllBtns, sn.Texts, sn.Frames })
                foreach (var o in L)
                {
                    if (IsUnder(o.W, plate) || IsUnder(plate, o.W)) continue;
                    if (o.R <= pb.X || o.X >= pb.R) continue;
                    if (o.Y >= pb.B - 2f * sc && o.Y < pb.B + dy) return true;
                }
            return false;
        }

        /// <summary>R3-4/R4-8: belka statystyk u dolu (zapis/wczytaj): liczby >= 24 px od dolu (belka w gore), napisy nad belka (Day/Level) 16 px nad nia.</summary>
        private static int BottomBar(Scene sn)
        {
            float sc = sn.Sc, SH = sn.SH;
            int k = 0;
            var tops = new List<Box>();
            var lifted = new List<KeyValuePair<Widget, float>>();   // pojemnik belki -> o ile w gore (px)
            for (int i = 0; i < sn.Texts.Count; i++)
            {
                var t = sn.Texts[i];
                if (sn.TextInScroll[i] || t.B <= SH - 24f * sc || t.Y >= SH) continue;   // 299r5 (R4-8): liczby belki >= 24 px od dolu
                // pojemnik belki: najwyzszy przodek niski (< 25% ekranu) i siegajacy dolu ekranu
                Widget C = null;
                for (Widget p = t.W.ParentWidget; p != null && !ReferenceEquals(p, sn.Movie); p = p.ParentWidget)
                {
                    var pb = BoxOf(p);
                    if (pb.H >= 0.25f * SH || pb.B < SH - 30f * sc) break;
                    C = p;
                }
                if (C == null) continue;
                float dy = t.B - (SH - 24f * sc);
                if (dy > 60f * sc) continue;
                var cb = BoxOf(C);
                if (Shift(C, 0f, -dy / sc, "bar"))
                {
                    k++; lifted.Add(new KeyValuePair<Widget, float>(C, dy)); tops.Add(new Box { W = C, X = cb.X, Y = cb.Y - dy, R = cb.R, B = cb.B - dy });
                    BarFill(C, cb, dy, sc);
                }
            }
            foreach (var b in sn.BottomBars)
            {
                float dy = 0f;
                foreach (var kv in lifted) if (IsUnder(b.W, kv.Key)) { dy = kv.Value; break; }
                tops.Add(new Box { W = b.W, X = b.X, Y = b.Y - dy, R = b.R, B = b.B - dy });
            }
            for (int i = 0; i < sn.Texts.Count; i++)
            {
                var u = sn.Texts[i];
                if (sn.TextInScroll[i]) continue;
                float need = 0f;
                foreach (var bar in tops)
                {
                    if (IsUnder(u.W, bar.W)) { need = 0f; break; }
                    float ov = Math.Min(u.R, bar.R) - Math.Max(u.X, bar.X);
                    if (ov < 0.3f * u.Wd) continue;
                    if (u.Cy >= bar.Y) continue;                       // napis w belce albo pod jej gora
                    float n = u.B - (bar.Y - 16f * sc);
                    if (n > need) need = n;
                }
                if (need < 1f || need > 80f * sc) continue;
                if (Shift(u.W, 0f, -need / sc, "bar2")) k++;
            }
            return k;
        }

        /// <summary>299r4 (recenzja p. 4): belka podniesiona w calosci - jej tlo (oprawy do dolu belki) rysowane nizej o te same dy px, do dolu ekranu
        /// (bez pasa sceny pod belka). Napisy i ikony zostaja podniesione.</summary>
        private static void BarFill(Widget C, Box cb, float dy, float sc)
        {
            var st = new Stack<KeyValuePair<Widget, int>>();
            st.Push(new KeyValuePair<Widget, int>(C, 0));
            int n = 0;
            while (st.Count > 0 && n++ < 400)
            {
                var kv = st.Pop();
                var w = kv.Key;
                if (w == null || !w.IsVisible) continue;
                if (Drawn(w))
                {
                    var b = BoxOf(w);
                    if (b.B >= cb.B - 4f * sc && b.H >= 0.4f * cb.H && b.Wd >= 0.5f * cb.Wd) { ExtendBy(w, (float)Math.Ceiling(dy / sc)); continue; }
                }
                if (kv.Value < 3) for (int i = 0; i < w.ChildCount; i++) st.Push(new KeyValuePair<Widget, int>(w.GetChild(i), kv.Value + 1));
            }
        }

        /// <summary>(b) Ekrany opcji (gra, misja, scena) i MCM: arkusz skory B pod trescia, 16 px od bokow ekranu, od dolu paska zakladek do pasa akcji.
        /// Arkusz wstawiony ZARAZ ZA tlem ekranu (ScreenBackgroundBrushWidget), w tym samym rodzicu; bez tla - pierwsze dziecko filmu.</summary>
        private static bool Sheet(Scene sn)
        {
            var scr = ScreenManager.TopScreen;
            string scn = scr != null ? scr.GetType().Name : "";
            string mn = MovieName(sn.Movie);
            bool opt = scn.IndexOf("Option", StringComparison.OrdinalIgnoreCase) >= 0 || mn.IndexOf("Option", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!opt || _assets == null) return false;
            SpriteGeneric panel;
            if (!_assets.Own.TryGetValue(PanelSprite, out panel) || panel == null) return false;
            var backdrop = sn.Backdrop;
            var host = backdrop != null && backdrop.ParentWidget != null ? backdrop.ParentWidget : sn.Movie;
            for (int i = 0; i < host.ChildCount; i++) { var c = host.GetChild(i); if (c != null && c.Id == "Arm299Sheet") return false; }
            float sc = sn.Sc, SW = sn.SW, SH = sn.SH;
            float edge = 16f * sc;
            // gora: pod paskiem tytulu i zakladek (najnizszy dol elementu w gornych 20% ekranu)
            float y0 = edge;
            foreach (var t in sn.Texts) if (t.B < 0.2f * SH && t.Wd < 0.95f * SW) y0 = Math.Max(y0, t.B + 8f * sc);
            foreach (var b in sn.AllBtns) if (b.B < 0.2f * SH) y0 = Math.Max(y0, b.B + 8f * sc);
            foreach (var f in sn.Frames) if (f.B < 0.2f * SH && f.Wd > 0.3f * SW) y0 = Math.Max(y0, f.B + 4f * sc);
            // dol: 16 px nad rzedem akcji (po przesunieciu 24 px nad dol ekranu), bez rzedu - 16 px od dolu
            float y1 = SH - edge;
            foreach (var b in sn.Btns) if (b.Y > 0.75f * SH) y1 = Math.Min(y1, Math.Min(b.Y, SH - 24f * sc - b.H) - 16f * sc);
            if (y1 - y0 < 0.3f * SH) return false;
            float x0 = edge, x1 = SW - edge;
            var hb = BoxOf(host);
            var sheet = new Widget(sn.Movie.Context)
            {
                Id = "Arm299Sheet", DoNotAcceptEvents = true, Sprite = panel, Color = new Color(1f, 1f, 1f, 0.94f),
                WidthSizePolicy = SizePolicy.Fixed, HeightSizePolicy = SizePolicy.Fixed,
                SuggestedWidth = (x1 - x0) / sc, SuggestedHeight = (y1 - y0) / sc,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                MarginLeft = (x0 - hb.X) / sc, MarginTop = (y0 - hb.Y) / sc,
            };
            int at = backdrop != null && ReferenceEquals(backdrop.ParentWidget, host) ? host.GetChildIndex(backdrop) + 1 : 0;
            host.AddChildAtIndex(sheet, Math.Max(0, Math.Min(at, host.ChildCount)));
            _lay.Add(new LayRec { W = sheet, Kind = 4 });
            return true;
        }

        // ------------------------------------------------------------ 299r5: plotno okienek, zanik list, nazwy armii, MCM (luka, separatory)
        internal const string FadeId = "Arm299Fade";
        // recenzja R5 p. 3: tylko gradient przewijania gry (w prefabach na dole listy, bez odwrocenia); scrollable_field_gradient to tlo wiersza
        // (ciemna smuga na pergaminie) - wypadl. Brak tekstury = bez zaniku (wiersz i tak widoczny).
        private static readonly string[] FadeSprites = { "General\\CharacterCreation\\character_creation_scroll_gradient" };

        /// <summary>R4-3, R4-7: zanik 24 j. na dole przewijanej listy (zamiast chowania przecietego wiersza). Tylko zwykly Widget maski (ClipRect) z ClipContents -
        /// nasz widzet (zapis 4, usuwany przy cofaniu), bez zdarzen. Gradient gry (StdAssets - kategoria zawsze wczytana), nic gdy brak tekstury.</summary>
        private static bool AddFade(Widget clip, ScrollablePanel sp)
        {
            if (clip == null || ReferenceEquals(clip, sp) || clip.GetType() != typeof(Widget) || !clip.ClipContents) return false;
            for (int i = 0; i < clip.ChildCount; i++) { var c = clip.GetChild(i); if (c != null && c.Id == FadeId) return false; }
            var sd = UIResourceManager.SpriteData;
            if (sd == null || sd.Sprites == null) return false;
            Sprite g = null;
            foreach (var n in FadeSprites)
            {
                Sprite s;
                if (sd.Sprites.TryGetValue(n, out s) && SpriteReady(s)) { g = s; break; }
            }
            if (g == null || !_tags.Add(Tag(clip, "fade"))) return false;
            var f = new Widget(clip.Context)
            {
                Id = FadeId, DoNotAcceptEvents = true, Sprite = g, Color = new Color(1f, 1f, 1f, 0.9f),
                WidthSizePolicy = SizePolicy.StretchToParent, HeightSizePolicy = SizePolicy.Fixed, SuggestedHeight = 24f,
                VerticalAlignment = VerticalAlignment.Bottom,
            };
            clip.AddChild(f);
            _lay.Add(new LayRec { W = f, Kind = 4 });
            _fades.Add(new KeyValuePair<Widget, ScrollablePanel>(f, sp));
            FadeState(f, sp);
            return true;
        }

        private static readonly List<KeyValuePair<Widget, ScrollablePanel>> _fades = new List<KeyValuePair<Widget, ScrollablePanel>>();

        /// <summary>recenzja R5 p. 3: zanik widoczny tylko, gdy pod widokiem jest jeszcze tresc (pasek przewijania widoczny i nie na koncu).</summary>
        private static void FadeState(Widget f, ScrollablePanel sp)
        {
            var sb = sp != null ? sp.VerticalScrollbar : null;
            bool on = sb != null && sb.IsVisible && sb.MaxValue > 0f && sb.ValueFloat < sb.MaxValue - 2f;
            if (f.IsVisible != on) f.IsVisible = on;
        }

        /// <summary>Co 0.05-0.2 s: stan zaniku list (zamkniete filmy - wpis znika).</summary>
        private static void FadesTick()
        {
            for (int i = _fades.Count - 1; i >= 0; i--)
            {
                var kv = _fades[i];
                if (kv.Key == null || kv.Key.ParentWidget == null || kv.Value == null || kv.Value.ParentWidget == null) { _fades.RemoveAt(i); continue; }
                FadeState(kv.Key, kv.Value);
            }
        }

        /// <summary>R4-2: plotno okienka (StdAssets\standart_popup, Margin -18) wystawalo 14 j. nad i pod linie ramy frame_9 (rama w stylu B ma obrys
        /// 14 j. do wewnatrz od krawedzi Extend 18). Plotno przyciete do linii ramy (+2 px do wewnatrz): MarginTop/MarginBottom plotna. Raz na plotno.</summary>
        private static int PopupCanvas(Scene sn)
        {
            float sc = sn.Sc;
            int k = 0;
            foreach (var c in sn.Frames)
            {
                var cs = c.W.Sprite;
                if (cs == null || cs.Name != "StdAssets\\standart_popup" || c.W is BrushWidget || c.W.HeightSizePolicy != SizePolicy.StretchToParent) continue;
                var par = c.W.ParentWidget;
                if (par == null) continue;
                Widget fr = null;
                for (int i = 0; i < par.ChildCount; i++)
                {
                    var o = par.GetChild(i);
                    if (o == null || !o.IsVisible || o is BrushWidget || o.Sprite == null || o.Sprite.Name != "frame_9") continue;
                    if (!IsOurs(o.Sprite) || o.ExtendTop < 14f || o.ExtendBottom < 14f) continue;
                    fr = o; break;
                }
                if (fr == null || !_tags.Add(Tag(c.W, "canvas"))) continue;
                var fb = BoxOf(fr);
                float lineT = fb.Y - (fr.ExtendTop - 14f) * sc, lineB = fb.B + (fr.ExtendBottom - 14f) * sc;
                float dT = (lineT + 2f * sc) - c.Y, dB = c.B - (lineB - 2f * sc);
                if (dT > 1f) SetV(c.W, 6, c.W.MarginTop + dT / sc);
                if (dB > 1f) SetV(c.W, 7, c.W.MarginBottom + dB / sc);
                if (dT > 1f || dB > 1f) k++;
            }
            return k;
        }

        /// <summary>R4-4: okno armii - nazwa partii (ArmyManagement.Army.Tuple.Name, kolumna 167 j.) najwyzej 2 linie: czcionka mniejsza wedlug dlugosci
        /// napisu (szacunek szerokosci znaku 0.46 rozmiaru czcionki), nie mniej niz 75% oryginalu. Raz na widzet.</summary>
        private static int NameFit(Scene sn)
        {
            float sc = sn.Sc;
            int k = 0;
            foreach (var t in sn.Texts)
            {
                var tw = t.W as TextWidget;
                if (tw == null || string.IsNullOrEmpty(tw.Text)) continue;
                var rb = tw.ReadOnlyBrush;
                if (rb == null || rb.Name != "ArmyManagement.Army.Tuple.Name" || rb.FontSize <= 0 || t.Wd < 20f) continue;
                if (!_tags.Add(Tag(t.W, "namefit"))) continue;
                int orig = rb.FontSize;
                float charW = orig * sc * 0.46f;
                float lines = tw.Text.Length * charW / (t.Wd * 0.97f);
                if (lines <= 2f) continue;
                int want = Math.Max((int)Math.Round(orig * 0.75f), (int)Math.Floor(orig * 2f / lines));
                if (want >= orig) continue;
                var b = tw.Brush;
                if (b == null) continue;
                _lay.Add(new LayRec { W = tw, Kind = 11, I = b.FontSize });
                b.FontSize = want;
                k++;
            }
            return k;
        }

        /// <summary>R4-5: lista pod naglowkiem w opcjach/MCM ('Mods' - 120 px pustki): lista od dolu naglowka + 16 px. Gora listy (najwyzszy przodek
        /// listy z ta sama gora, w waskiej kolumnie) - MarginTop mniejszy (rozciagniety) albo w gore i wyzszy (staly). Raz na liste.</summary>
        private static int HeaderGap(Scene sn)
        {
            float sc = sn.Sc, SW = sn.SW;
            int k = 0;
            foreach (var s in sn.Scrolls)
            {
                if (s.Wd > 0.45f * SW) continue;
                Box h = default(Box);
                bool has = false;
                for (int i = 0; i < sn.Texts.Count; i++)
                {
                    var t = sn.Texts[i];
                    if (sn.TextInScroll[i] || t.B > s.Y || t.Cx < s.X || t.Cx > s.R || s.Y - t.B > 220f * sc) continue;
                    if (FontPx(t.W, sc) < 22f * sc) continue;
                    if (!has || t.B > h.B) { h = t; has = true; }
                }
                if (!has) continue;
                float gap = s.Y - h.B;
                if (gap <= 48f * sc) continue;
                // nic klikalnego ani napisu miedzy naglowkiem a lista
                bool blocked = false;
                foreach (var L in new[] { sn.Texts, sn.AllBtns, sn.BareBtns })
                    foreach (var o in L)
                        if (!ReferenceEquals(o.W, h.W) && o.R > s.X && o.X < s.R && o.Y >= h.B - 1f && o.B <= s.Y + 1f && !IsUnder(o.W, s.W)) { blocked = true; break; }
                if (blocked) continue;
                float d = gap - 16f * sc;
                Widget top = s.W;
                for (var p = s.W.ParentWidget; p != null && p.ParentWidget != null && !ReferenceEquals(p, sn.Movie); p = p.ParentWidget)
                {
                    var pb = BoxOf(p);
                    if (Math.Abs(pb.Y - s.Y) > 16f * sc || pb.Wd > 0.45f * SW || IsUnder(h.W, p)) break;
                    top = p;
                }
                if (!_tags.Add(Tag(top, "hgap"))) continue;
                if (top.HeightSizePolicy == SizePolicy.StretchToParent && top.MarginTop * sc >= d - 1f) SetV(top, 6, top.MarginTop - d / sc);
                else if (top.HeightSizePolicy == SizePolicy.Fixed)
                {
                    // recenzja R5 p. 2: wyzszy o d, gora w gore o d przy zachowanym dole - przesuniecie wedlug wyrownania (Top -d, Center -d/2, Bottom 0)
                    float sh = top.VerticalAlignment == VerticalAlignment.Bottom ? 0f : top.VerticalAlignment == VerticalAlignment.Center ? -0.5f * d : -d;
                    SetV(top, 5, top.SuggestedHeight + d / sc);
                    if (sh < -0.5f) Shift(top, 0f, sh / sc, "hgapy");
                }
                else continue;
                k++;
            }
            return k;
        }

        /// <summary>R4-5: separatory grup MCM (cienkie poziome linie <= 4 px, >= 200 px) - mosiezna linia (BlankWhiteSquare_9 barwiony #B08D4A, alfa 0.7).
        /// Raz na widzet; zapis sprite'a i koloru.</summary>
        private static int Separators(Scene sn)
        {
            if (sn.Lines.Count == 0) return 0;
            var sd = UIResourceManager.SpriteData;
            Sprite white;
            if (sd == null || sd.Sprites == null || !sd.Sprites.TryGetValue("BlankWhiteSquare_9", out white) || white == null) return 0;
            int k = 0;
            foreach (var l in sn.Lines)
            {
                if (l.W.Id == "Arm299Sheet" || !_tags.Add(Tag(l.W, "sep"))) continue;
                SetSprite(l.W, white);
                SetColor(l.W, new Color(0.69f, 0.55f, 0.29f, 0.7f));
                k++;
            }
            return k;
        }

        // ------------------------------------------------------------ (7) tytul okna wersalikami, kolo projektu
        private static int PopupTitles(Scene sn)
        {
            int k = 0;
            if (sn.ProjectCircle != null && _tags.Add(Tag(sn.ProjectCircle, "circle"))) { SetVisible(sn.ProjectCircle, false); k++; }
            if (sn.Full || sn.Frames.Count == 0) return k;
            float sc = sn.Sc;
            Box F = default(Box);
            bool has = false;
            foreach (var c in sn.Frames) if (!has || c.Wd * c.H > F.Wd * F.H) { F = c; has = true; }
            // 299r4 (recenzja p. 10): tylko JEDEN tytul okna - najwyzszy duzy napis na srodku gory ramy (nie kazdy duzy napis przy gorze)
            int best = -1;
            for (int i = 0; i < sn.Texts.Count; i++)
            {
                var t = sn.Texts[i];
                if (sn.TextInScroll[i] || Math.Abs(t.Cy - F.Y) > 90f * sc || Math.Abs(t.Cx - F.Cx) > 0.2f * F.Wd) continue;
                if (FontPx(t.W, sc) < 28f * sc) continue;
                if (best < 0 || t.Y < sn.Texts[best].Y) best = i;
            }
            if (best >= 0)
            {
                var t = sn.Texts[best];
                var tw = t.W as TextWidget; var rt = t.W as RichTextWidget;
                string s = tw != null ? tw.Text : rt != null ? rt.Text : null;
                if (!string.IsNullOrEmpty(s) && s.Length <= 40 && s.IndexOf('<') < 0)
                {
                    string up = s.ToUpperInvariant();
                    if (up != s && _tags.Add(Tag(t.W, "caps")))
                    {
                        _lay.Add(new LayRec { W = t.W, Kind = 9, S = s });
                        if (tw != null) tw.Text = up; else rt.Text = up;
                        k++;
                    }
                }
            }
            return k;
        }

        // ------------------------------------------------------------ (8) zwoj powiadomien
        private static readonly string[] FullScreens =
        {
            "Party", "Inventory", "CharacterDeveloper", "Clan", "Kingdom", "Encyclopedia", "Quests", "Crafting", "Port", "Barter",
        };

        private static Widget _notif, _notifText, _notifPic, _notifName;
        private static float _notifTop = -1f;
        private static bool _notifHidden, _notifPlaced;
        private static PropertyInfo _pPaused;
        private static string _notifState;
        private static string _notifLastText;
        private static readonly List<LayRec> _notifRecs = new List<LayRec>();

        /// <summary>Co 0.2 s (poziom "calosc"): zwoj GameNotification - kolejka przy kartach/okienkach/ekranach pelnych, pozycja, 2 linie, portret.</summary>
        private static void NotifTick()
        {
            if (_notif == null || _notif.ParentWidget == null)
            {
                NotifForget();
                _notif = FindNotif();
                if (_notif == null) return;
                _notifTop = -1f;   // 299r4 (recenzja p. 9): MarginTop gry brany przy pierwszym odkryciu bez karty (BannerTick623 mogl go juz przesunac)
                _notifText = FindChildId(_notif, "TextWidget");
                _notifPic = FindChildId(_notif, "AnnouncerImageIdentifier");
                _notifName = _notifPic != null && _notifPic.ChildCount > 0 ? _notifPic.GetChild(0) : null;
                NotifShape();
            }
            var scr = ScreenManager.TopScreen;
            string sn = scr != null ? scr.GetType().Name : "";
            string why = null;
            if (ScreenSkin624.Active != Scr624.None) why = "ekran 624";
            else
            {
                foreach (var f in FullScreens) if (sn.IndexOf(f, StringComparison.Ordinal) >= 0) { why = "ekran pelny " + sn; break; }
            }
            if (why == null && Card5.IsOpen) why = "karta Card5";
            if (why == null && CampMenuCard619.CentreTop623 >= 0f) why = "karta menu na srodku";
            if (why == null && ModalOpen()) why = "okienko z zaciemnieniem";
            bool hide = why != null;
            if (hide != _notifHidden) SetNotifHidden(hide);
            // pozycja: w misji jak w grze; na mapie ponizej gornej nakladki (karta na srodku przesuwa baner sama - MenuCard622 BannerTick623, wtedy schowany)
            bool mission = MissionScreenTop();
            if (!hide)
            {
                if (_notifTop < 0f && !_notifPlaced) _notifTop = _notif.MarginTop;
                // 299r5 (R4-9): na mapie kotwica 140 j. (170 zaslanialo plakietke osady pod zwojem), pod gorna nakladka jak dotad 205
                float want = mission ? _notifTop : (MenuOverlaySkin623.Kind != null ? 205f : 140f);
                if (want >= 0f && Math.Abs(_notif.MarginTop - want) >= 0.5f) { _notif.MarginTop = want; _notifPlaced = true; }
                NotifCardShift(mission);
                NotifLines(mission ? 3 : 2);   // R4-9: w misji do 3 linii (2 linie ucinaly tekst)
            }
            else if (_notifDx != 0f) NotifCardShift(true);
            string st = hide ? "wstrzymany i schowany (" + why + ")" : (mission ? "widoczny, pozycja z gry (misja)" : "widoczny, gora " + _notif.MarginTop.ToString("0") + " j.");
            if (st != _notifState) { _notifState = st; Log.Info(P + "zwoj powiadomien: " + st + "."); }
        }

        /// <summary>Okienko z zaciemnieniem na ekranie albo w warstwie globalnej (zapytania) - zwoj czeka.</summary>
        private static bool ModalOpen()
        {
            var scr = ScreenManager.TopScreen;
            if (scr != null && scr.Layers != null)
                foreach (var layer in scr.Layers)
                {
                    var gl = layer as GauntletLayer;
                    if (gl != null && DimIn(gl)) return true;
                }
            var gls = GlobalLayers();
            if (gls != null)
                foreach (var o in gls)
                {
                    var g = o as GlobalLayer;
                    var gl = g != null ? g.Layer as GauntletLayer : null;
                    if (gl == null || gl.Name == "GameNotification") continue;
                    if (DimIn(gl)) return true;
                }
            return false;
        }

        private static bool DimIn(GauntletLayer gl)
        {
            var root = gl.UIContext != null ? gl.UIContext.Root : null;
            if (root == null || !root.IsVisible) return false;
            float W = root.Right - root.Left, H = root.Bottom - root.Top;
            if (W < 10f || H < 10f) return false;
            for (int i = 0; i < root.ChildCount; i++)
            {
                var m = root.GetChild(i);
                if (m == null || !m.IsVisible) continue;
                for (int j = -1; j < Math.Min(3, m.ChildCount); j++)
                {
                    var w = j < 0 ? m : m.GetChild(j);
                    if (w == null || !w.IsVisible || w is BrushWidget) continue;
                    var s = w.Sprite;
                    if (s == null || !(s.Name ?? "").StartsWith("BlankWhite", StringComparison.Ordinal)) continue;
                    var c = w.Color;
                    if (c.Red > 0.15f || c.Green > 0.15f || c.Blue > 0.15f || c.Alpha * w.AlphaFactor < 0.3f) continue;
                    if ((w.Right - w.Left) * (w.Bottom - w.Top) >= 0.85f * W * H) return true;
                }
            }
            return false;
        }

        /// <summary>Portret w wysokosci zwoju (bez wystawania 40 px), podpis w portrecie.</summary>
        private static void NotifShape()
        {
            if (_notifPic != null && _notifPic.SuggestedHeight > 80f)
            {
                NotifRec(_notifPic, 5, _notifPic.SuggestedHeight); NotifRec(_notifPic, 10, _notifPic.SuggestedWidth); NotifRec(_notifPic, 1, 0f);
                float k = 72f / _notifPic.SuggestedHeight;
                _notifPic.SuggestedWidth = (float)Math.Round(_notifPic.SuggestedWidth * k);
                _notifPic.SuggestedHeight = 72f;
                _notifPic.PositionYOffset = 0f;
            }
            if (_notifName != null && _notifName.PositionYOffset > 4f)
            {
                NotifRec(_notifName, 1, 0f);
                _notifName.PositionYOffset = 2f;
            }
        }

        // ------------------------------------------------------------ 299r5 (R4-9): zwoj obok karty menu po lewej
        private static float _notifDx, _notifCardR = -1f;
        private static int _notifCardAt;

        /// <summary>Karta menu po lewej (prisoner_wait, osada - karta 622 / menu gry) zachodzila 35 px na zwoj: lewa krawedz zwoju >= prawa krawedz karty
        /// + 24 px (przesuniecie w prawo, PositionXOffset - zapis i cofanie z NotifRestore). Bez karty / w misji / schowany - z powrotem.
        /// Pomiar karty co ok. 1 s (przejscie warstw ekranu, do 4000 widzetow).</summary>
        private static void NotifCardShift(bool reset)
        {
            if (_notif == null) return;
            float cardR = -1f;
            if (!reset)
            {
                int now = Environment.TickCount;
                if (_notifCardR < -0.5f || unchecked(now - _notifCardAt) >= 1000) { _notifCardAt = now; _notifCardR = LeftCardRight(); }
                cardR = _notifCardR;
            }
            float want = 0f;
            float x, y, r, b;
            if (cardR > 0f && RectOf(_notif, out x, out y, out r, out b))
            {
                var ctx = _notif.Context;
                float sc = ctx != null && ctx.Scale > 0.01f ? ctx.Scale : 1f;
                float baseX = x - _notifDx * sc;                 // lewa krawedz bez naszego przesuniecia
                float need = cardR + 24f * sc - baseX;
                if (need > 0f) want = (float)Math.Ceiling(need / sc);
            }
            if (Math.Abs(want - _notifDx) < 0.5f) return;
            NotifRec(_notif, 1, 0f);
            _notif.PositionXOffset += want - _notifDx;
            _notifDx = want;
        }

        /// <summary>Prawa krawedz karty po lewej stronie ekranu (oprawa >= 35% wysokosci, od lewej krawedzi, szer. 12-40% ekranu); -1 brak.</summary>
        private static float LeftCardRight()
        {
            var scr = ScreenManager.TopScreen;
            if (scr == null || scr.Layers == null || !Geo()) return -1f;
            float best = -1f;
            int n = 0;
            foreach (var layer in scr.Layers)
            {
                var gl = layer as GauntletLayer;
                var root = gl != null && gl.UIContext != null ? gl.UIContext.Root : null;
                if (root == null || !root.IsVisible) continue;
                float SW = _sx(root), SH = _sy(root);
                if (SW < 100f || SH < 100f) continue;
                var st = new Stack<KeyValuePair<Widget, int>>();
                st.Push(new KeyValuePair<Widget, int>(root, 0));
                while (st.Count > 0 && n < 4000)
                {
                    var kv = st.Pop();
                    var w = kv.Key;
                    if (w == null || !w.IsVisible) continue;
                    n++;
                    var bx = BoxOf(w);
                    if (bx.X < 0.06f * SW && bx.Wd >= 0.12f * SW && bx.Wd <= 0.4f * SW && bx.H >= 0.35f * SH && bx.Y < 0.35f * SH && bx.B < SH - 4f
                        && (w.Sprite != null || w is BrushWidget) && Paints(w))
                    {
                        best = Math.Max(best, bx.R);
                        continue;
                    }
                    if (kv.Value < 8) for (int i = 0; i < w.ChildCount; i++) st.Push(new KeyValuePair<Widget, int>(w.GetChild(i), kv.Value + 1));
                }
            }
            return best;
        }

        /// <summary>Tekst najwyzej maxLines linii (mapa 2, misja 3 - 299r5 R4-9): wysokosc napisu &gt; maxLines + 0.4 linii - czcionka od razu policzona na 2 linie (jedna zmiana, bez krokow; do 75%),
        /// dalej za dlugi - tekst przyciety z wielokropkiem (299r4, recenzja p. 9); nowy krotki tekst - czcionka z powrotem.</summary>
        private static void NotifLines(int maxLines)
        {
            var tw = _notifText as BrushWidget;
            if (tw == null) return;
            var rt = _notifText as RichTextWidget; var tt = _notifText as TextWidget;
            string text = rt != null ? rt.Text : tt != null ? tt.Text : null;
            var b = tw.Brush;
            if (b == null) return;
            var ctx = tw.Context;
            float sc = ctx != null && ctx.Scale > 0.01f ? ctx.Scale : 1f;
            LayRec rec = null;
            foreach (var r in _notifRecs) if (r.Kind == 11 && ReferenceEquals(r.W, tw)) rec = r;
            if (text != _notifLastText)
            {
                _notifLastText = text;
                if (rec != null && b.FontSize != rec.I) b.FontSize = rec.I;   // nowy tekst - od rozmiaru z gry
                return;   // pomiar po ukladzie nowego tekstu (nastepne 0.2 s)
            }
            if (!Geo()) return;
            float h = _sy(tw);
            float line = b.FontSize * sc * 1.2f;
            if (line < 4f || h <= (maxLines + 0.4f) * line) return;
            int orig = rec != null ? rec.I : b.FontSize;
            int floor = (int)Math.Round(orig * 0.75f);
            float lines = h / line;
            // liczba linii rosnie z czcionka (szerokosc znakow) - rozmiar na 2 linie: obecny x 2/linie, z zapasem
            int next = Math.Max(floor, (int)Math.Floor(b.FontSize * (float)maxLines / lines * 0.97f));
            if (next < b.FontSize)
            {
                if (rec == null) _notifRecs.Add(new LayRec { W = tw, Kind = 11, I = b.FontSize });
                b.FontSize = next;
                return;   // pomiar po nowym ukladzie
            }
            // juz najmniejsza czcionka, nadal > 2 linie - tekst przyciety (bez znacznikow; wpis gry, kolejny tekst nadpisze)
            if (string.IsNullOrEmpty(text) || text.IndexOf('<') >= 0 || text.Length < 20) return;
            int keep = (int)Math.Floor(text.Length * (float)maxLines / lines * 0.92f) - 1;
            if (keep < 12 || keep >= text.Length) return;
            int sp = text.LastIndexOf(' ', keep);
            if (sp > keep / 2) keep = sp;
            string cut = text.Substring(0, keep).TrimEnd(' ', ',', ';', ':') + "...";
            if (rt != null) rt.Text = cut; else if (tt != null) tt.Text = cut;
            _notifLastText = cut;
        }

        private static void NotifRec(Widget w, int kind, float unused)
        {
            foreach (var r in _notifRecs) if (r.Kind == kind && ReferenceEquals(r.W, w)) return;
            var rec = new LayRec { W = w, Kind = kind, PX = w.PositionXOffset, PY = w.PositionYOffset };
            if (kind == 5) rec.V = w.SuggestedHeight; else if (kind == 10) rec.V = w.SuggestedWidth;
            _notifRecs.Add(rec);
        }

        private static Widget FindChildId(Widget root, string id)
        {
            var stack = new Stack<Widget>();
            stack.Push(root);
            int n = 0;
            while (stack.Count > 0 && n++ < 200)
            {
                var w = stack.Pop();
                if (w == null) continue;
                if (w.Id == id) return w;
                for (int i = 0; i < w.ChildCount; i++) stack.Push(w.GetChild(i));
            }
            return null;
        }

        private static void SetNotifHidden(bool hide)
        {
            _notifHidden = hide;
            if (_notif == null) return;
            var p = _notif.ParentWidget;
            if (p != null) p.IsVisible = !hide;
            if (_pPaused == null) _pPaused = _notif.GetType().GetProperty("IsPaused");
            if (_pPaused != null && _pPaused.PropertyType == typeof(bool) && _pPaused.CanWrite)
            {
                // gra wpisuje IsPaused z VM tylko przy zmianie - nasze wstrzymanie trzyma do odkrycia (zwoj pokazany po zamknieciu karty/okienka)
                try { _pPaused.SetValue(_notif, hide, null); } catch { }
            }
        }

        private static Widget FindNotif()
        {
            var gls = GlobalLayers();
            if (gls == null) return null;
            foreach (var o in gls)
            {
                var g = o as GlobalLayer;
                var gl = g != null ? g.Layer as GauntletLayer : null;
                if (gl == null || gl.Name != "GameNotification" || gl.UIContext == null || gl.UIContext.Root == null) continue;
                var stack = new Stack<Widget>();
                stack.Push(gl.UIContext.Root);
                int n = 0;
                while (stack.Count > 0 && n++ < 200)
                {
                    var w = stack.Pop();
                    if (w == null) continue;
                    if (w.GetType().Name == "GameNotificationWidget") return w;
                    for (int i = 0; i < w.ChildCount; i++) stack.Push(w.GetChild(i));
                }
            }
            return null;
        }

        private static void NotifForget()
        {
            _notif = _notifText = _notifPic = _notifName = null;
            _notifTop = -1f; _notifState = null; _notifHidden = false; _notifPlaced = false; _notifLastText = null; _notifDx = 0f; _notifCardR = -1f;
            _notifRecs.Clear();
        }

        private static void NotifRestore()
        {
            if (_notif == null) return;
            try
            {
                if (_notifHidden) SetNotifHidden(false);
                if (_notifPlaced && _notifTop >= 0f) _notif.MarginTop = _notifTop;
                for (int i = _notifRecs.Count - 1; i >= 0; i--)
                {
                    var r = _notifRecs[i];
                    if (r.Kind == 1) { r.W.PositionXOffset = r.PX; r.W.PositionYOffset = r.PY; }
                    else Undo(r);
                }
            }
            catch { }
            NotifForget();
        }
    }
}
