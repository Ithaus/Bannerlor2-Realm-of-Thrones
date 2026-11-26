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
    /// 299r3 glob-uklad - UKLAD WARSTWY GLOBALNEJ (kryt-r2 R2-9, R2-10, R2-11, R2-12). Raz na nowy film (ok. 0.45 s po pojawieniu sie - uklad policzony,
    /// pomiar z ukladu poprzedniej klatki), tylko przy poziomie "calosc" (jak regula tla paneli), nie na ekranach 624 i nie w filmach z naszymi grafikami:
    ///  (a) PAS AKCJI (R2-9): przyciski akcji (Done/Cancel/Accept/Yes/No/OK/Back/Reset/Apply/Close... po napisie albo Id) zgrupowane w rzedy. Rama rzedu =
    ///      najwieksza widoczna oprawa (sprite albo pedzel z obrazkiem, min. 150x80 j., ponizej 85% ekranu) nad rzedem, ktorej dol siega rzedu. Dol rzedu blizej
    ///      niz 16 px od dolu ramy albo pod rama - rama (i oprawy z tym samym dolem) rysowana nizej (Widget.ExtendBottom; pedzel - Extend warstw we wlasnym
    ///      klonie): pas akcji wewnatrz ramy, uklad i klikniecia bez zmian. Przycisk blizej niz 24 px od boku ramy - przesuniety do srodka (PositionXOffset).
    ///      Bez ramy (ekran pelny): dol rzedu najwyzej 24 px nad dolem ekranu (PositionYOffset).
    ///  (b) ARKUSZ (R2-10): ekrany opcji (gra, misja, scena) i MCM - pod trescia (prostokat wszystkich napisow + 32 px) arkusz skory B Arm299\panel_leather
    ///      jako pierwsze dziecko filmu (pod trescia, nad rozmyta scena).
    ///  (c) TYTULY I X (R2-11): napis tytulu na ekranie pelnym blizej niz 24 px od gory - jego tabliczka (najblizszy przodek z oprawa) nizej; przycisk
    ///      zamkniecia (Id/pedzel Close/Exit, kwadratowy) wystajacy poza rame - do srodka, 12 px od rogu.
    ///  (d) ZWOJ POWIADOMIEN (R2-12, warstwa globalna GameNotification): ponizej y 160 (pod gorna nakladka mapy - 205 j., gdy jest), na ekranach pelnych
    ///      (skorki 624, Party, ekwipunek, postac, rod, krolestwo, encyklopedia, zadania, kuznia) schowany i wstrzymany (GameNotificationWidget.IsPaused) -
    ///      kolejka gry czeka do wyjscia z ekranu.
    /// Kazda zmiana zapisana i cofana 1:1 razem z regula tla (RulesRestore: poziom ponizej calosci, Off, potkniecia, wyjscie). Filmy warstw globalnych
    /// (okienka zapytan) tez dostaja (a) i (c) - regula tla paneli ich nie dotyczy.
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

        // ------------------------------------------------------------ zapis
        private sealed class LayRec
        {
            internal Widget W; internal int Kind;           // 1 przesuniecie, 2 Extend widzetu, 3 Extend warstw pedzla, 4 nasz widzet (do usuniecia)
            internal float PX, PY, EB;
            internal List<KeyValuePair<IBrushLayerData, float>> Layers;
        }

        private static readonly List<LayRec> _lay = new List<LayRec>();
        private static readonly HashSet<Widget> _laidMovies = new HashSet<Widget>();
        private static readonly HashSet<Widget> _globalMovies = new HashSet<Widget>();
        private static int _layLogs;

        private static LayRec Pos(Widget w)
        {
            for (int i = 0; i < _lay.Count; i++) if (_lay[i].Kind == 1 && ReferenceEquals(_lay[i].W, w)) return _lay[i];
            var r = new LayRec { W = w, Kind = 1, PX = w.PositionXOffset, PY = w.PositionYOffset };
            _lay.Add(r);
            return r;
        }

        private static void Shift(Widget w, float dxU, float dyU)
        {
            if (Math.Abs(dxU) < 0.5f && Math.Abs(dyU) < 0.5f) return;
            for (int i = 0; i < _lay.Count; i++) if (_lay[i].Kind == 1 && ReferenceEquals(_lay[i].W, w)) return;   // raz na widzet (film wraca do kolejki)
            Pos(w);
            if (Math.Abs(dxU) >= 0.5f) w.PositionXOffset += dxU;
            if (Math.Abs(dyU) >= 0.5f) w.PositionYOffset += dyU;
        }

        /// <summary>Rama rysowana nizej o du jednostek: zwykly widzet - ExtendBottom; pedzel - Extend dolu wszystkich warstw we wlasnym klonie widzetu.</summary>
        private static void ExtendDown(Widget w, float du)
        {
            if (du < 0.5f) return;
            for (int i = 0; i < _lay.Count; i++) if ((_lay[i].Kind == 2 || _lay[i].Kind == 3) && ReferenceEquals(_lay[i].W, w)) return;   // raz na widzet
            var bw = w as BrushWidget;
            if (bw == null)
            {
                _lay.Add(new LayRec { W = w, Kind = 2, EB = w.ExtendBottom });
                w.ExtendBottom += du;
                return;
            }
            var b = bw.Brush;   // klon widzetu (gra klonuje pedzel przy pierwszym zapisie)
            if (b == null) return;
            var rec = new LayRec { W = w, Kind = 3, Layers = new List<KeyValuePair<IBrushLayerData, float>>() };
            foreach (var l in b.Layers) if (l != null) { rec.Layers.Add(new KeyValuePair<IBrushLayerData, float>(l, l.ExtendBottom)); l.ExtendBottom += du; }
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                foreach (var l in st.GetLayers()) if (l != null) { rec.Layers.Add(new KeyValuePair<IBrushLayerData, float>(l, l.ExtendBottom)); l.ExtendBottom += du; }
            }
            _lay.Add(rec);
        }

        internal static void LayoutRestore(string why)
        {
            _laidMovies.Clear();
            if (_lay.Count == 0) return;
            int n = 0;
            for (int i = _lay.Count - 1; i >= 0; i--)
            {
                var r = _lay[i];
                try
                {
                    if (r.W == null) continue;
                    switch (r.Kind)
                    {
                        case 1: r.W.PositionXOffset = r.PX; r.W.PositionYOffset = r.PY; break;
                        case 2: r.W.ExtendBottom = r.EB; break;
                        case 3: foreach (var kv in r.Layers) kv.Key.ExtendBottom = kv.Value; break;
                        case 4: if (r.W.ParentWidget != null) r.W.ParentWidget.RemoveChild(r.W); break;
                    }
                    n++;
                }
                catch (Exception e) { Log.Error("GlobalSkin299.LayoutRestore", e); }
            }
            _lay.Clear();
            Log.Info(P + "uklad (pas akcji, arkusze, tytuly) cofniety (" + n + " zmian, " + why + ").");
        }

        private static void LayoutPurge()
        {
            for (int i = _lay.Count - 1; i >= 0; i--)
            {
                var w = _lay[i].W;
                if (w == null || (w.ParentWidget == null && _lay[i].Kind != 4)) _lay.RemoveAt(i);
                else if (_lay[i].Kind == 4 && w.ParentWidget == null) _lay.RemoveAt(i);
            }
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

        /// <summary>299r3 (recenzja p. 7): skorka innego zespolu (bk-dipl, nowe-skorki, misja...) zglasza film, ktory uklada sama - pas akcji, arkusz
        /// i tytuly go nie ruszaja (wywolanie w dowolnej chwili; juz przesuniety film - zmiany cofniete). Bez wywolania: film z widzetem o Id "Arm..."
        /// albo z naszym sprite'em (kategoria arm*) tez pomijany.</summary>
        internal static void SkipLayout(Widget movie)
        {
            if (movie == null) return;
            _skipMovies.Add(movie);
            if (_skipMovies.Count > 500) _skipMovies.Clear();
            bool had = false;
            for (int i = _lay.Count - 1; i >= 0; i--)
            {
                var r = _lay[i];
                bool inside = false;
                for (Widget p = r.W; p != null && !inside; p = p.ParentWidget) inside = ReferenceEquals(p, movie);
                if (!inside) continue;
                had = true;
                try
                {
                    switch (r.Kind)
                    {
                        case 1: r.W.PositionXOffset = r.PX; r.W.PositionYOffset = r.PY; break;
                        case 2: r.W.ExtendBottom = r.EB; break;
                        case 3: foreach (var kv in r.Layers) kv.Key.ExtendBottom = kv.Value; break;
                        case 4: if (r.W.ParentWidget != null) r.W.ParentWidget.RemoveChild(r.W); break;
                    }
                }
                catch (Exception e) { Log.Error("GlobalSkin299.SkipLayout", e); }
                _lay.RemoveAt(i);
            }
            if (had) Log.Info(P + "uklad: film " + MovieName(movie) + " zgloszony przez skorke ekranu - zmiany ukladu cofniete.");
        }

        /// <summary>Typy widzetow ustawianych co klatke wedlug pozycji w swiecie (tabliczki, znaczniki, celowniki) - film z nimi poza ukladem.</summary>
        private static readonly string[] WorldPinned = { "Nameplate", "Marker", "Tracker", "Crosshair", "Indicator", "Compass", "Reticle" };

        private static bool HudScreen()
        {
            var scr = ScreenManager.TopScreen;
            string sn = scr != null ? scr.GetType().Name : "";
            return sn.IndexOf("MapScreen", StringComparison.Ordinal) >= 0 || sn.IndexOf("Mission", StringComparison.Ordinal) >= 0;
        }

        // ------------------------------------------------------------ (a) pas akcji, (c) tytuly i X, (b) arkusz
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

        private static bool IsAction(ButtonWidget b)
        {
            string id = (b.Id ?? "").ToLowerInvariant();
            if (id.Contains("done") || id.Contains("cancel") || id.Contains("confirm") || id.Contains("accept")) return true;
            string t = LabelOf(b);
            if (string.IsNullOrEmpty(t) || t.Length > 24) return false;
            t = t.Trim().TrimEnd('.', '!').ToLowerInvariant();
            return Array.IndexOf(ActionWords, t) >= 0;
        }

        private static bool IsClose(ButtonWidget b, Box bx, float sc)
        {
            if (bx.Wd > 64f * sc || bx.H > 64f * sc || bx.Wd < 12f * sc) return false;
            if (Math.Abs(bx.Wd - bx.H) > 0.35f * bx.Wd) return false;
            string id = (b.Id ?? "").ToLowerInvariant();
            var rb = b.ReadOnlyBrush;
            string bn = rb != null && rb.Name != null ? rb.Name.ToLowerInvariant() : "";
            if (id.Contains("close") || id.Contains("exit") || bn.Contains("close") || bn.Contains("exit")) return true;
            string t = LabelOf(b);
            return t != null && t.Trim().ToLowerInvariant() == "x";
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

        private static void ApplyLayout(Widget movie)
        {
            if (!Geo()) return;
            var a624 = ScreenSkin624.Active;
            if (a624 != Scr624.None && ScreenSkin624.SkinOn(a624)) return;
            if (_skipMovies.Contains(movie)) return;
            var root = movie.ParentWidget;
            if (root == null) return;
            bool global = _globalMovies.Contains(movie);
            bool hud = !global && HudScreen();   // mapa i misja: tylko pas akcji i X (bez tytulow i arkusza); filmy z tabliczkami/znacznikami - wcale
            var ctx = movie.Context;
            float sc = ctx != null && ctx.Scale > 0.01f ? ctx.Scale : 1f;
            float SW = _sx(root), SH = _sy(root);
            if (SW < 100f || SH < 100f) return;
            float screenA = SW * SH;
            var frames = new List<Box>();
            var btns = new List<Box>();
            var closes = new List<Box>();
            var texts = new List<Box>();
            var scrolls = new List<Box>();
            Widget backdrop = null;
            var stack = new Stack<Widget>();
            stack.Push(movie);
            int n = 0;
            while (stack.Count > 0 && n < AuditMaxWidgets)
            {
                var w = stack.Pop();
                if (w == null || !w.IsVisible) continue;
                n++;
                var s = w.Sprite;
                if (s != null && OurArt(s)) return;   // film z naszymi grafikami (karty, skorki per ekran) - uklad ich
                if (!string.IsNullOrEmpty(w.Id) && w.Id.StartsWith("Arm", StringComparison.Ordinal)) return;   // prefab/widzet innego zespolu (Arm624Bk..., ArmParch...)
                string tn = w.GetType().Name;
                foreach (var wp in WorldPinned) if (tn.IndexOf(wp, StringComparison.Ordinal) >= 0) return;   // tabliczki, znaczniki - pozycja z ekranu
                if (backdrop == null && tn == "ScreenBackgroundBrushWidget") backdrop = w;
                if (tn.IndexOf("ScrollablePanel", StringComparison.Ordinal) >= 0) { var sb = BoxOf(w); if (sb.Wd > 100f * sc && sb.H > 100f * sc) scrolls.Add(sb); }
                var bw = w as BrushWidget;
                if (bw != null && !(w is TextWidget))
                {
                    var st = bw.ReadOnlyBrush != null ? bw.ReadOnlyBrush.DefaultStyle : null;
                    if (st != null) foreach (var sl in st.GetLayers()) if (sl != null && sl.Sprite != null && OurArt(sl.Sprite)) return;
                }
                var bx = BoxOf(w);
                var btn = w as ButtonWidget;
                if (btn != null)
                {
                    if (bx.Wd >= 40f * sc && bx.Wd <= 520f * sc && bx.H >= 18f * sc && bx.H <= 90f * sc && IsAction(btn)) btns.Add(bx);
                    else if (IsClose(btn, bx, sc)) closes.Add(bx);
                    continue;   // wnetrza przyciskow nie sa rama
                }
                if ((w is TextWidget || w is RichTextWidget) && bx.Wd > 2f && bx.H > 2f)
                {
                    var tw = w as TextWidget; var rt = w as RichTextWidget;
                    string tx = tw != null ? tw.Text : rt.Text;
                    if (!string.IsNullOrEmpty(tx)) texts.Add(bx);
                }
                else if (bx.Wd >= 150f * sc && bx.H >= 80f * sc && bx.Wd * bx.H < 0.85f * screenA && bx.B < SH - 8f * sc && Drawn(w)) frames.Add(bx);
                // ^ recenzja p. 4: oprawa dochodzaca do dolu ekranu (pas gradientu opcji 1920x150) to nie rama okna - przyciski jak na ekranie pelnym
                for (int i = w.ChildCount - 1; i >= 0; i--) stack.Push(w.GetChild(i));
            }
            int moved = 0, ext = 0, titles = 0, xs = 0;
            ActionRows(btns, frames, sc, SH, ref moved, ref ext);
            Closes(closes, frames, sc, ref xs);
            bool full = !global && !hud && BoxOf(movie).Wd * BoxOf(movie).H >= 0.85f * screenA;
            if (full) titles = Titles(texts, frames, sc, SW);
            bool sheet = full && Sheet(movie, backdrop, scrolls, texts, sc, SW, SH);
            if (moved + ext + titles + xs > 0 || sheet)
            {
                _layLogs++;
                if (_layLogs <= 40)
                    Log.Info(P + "uklad: film " + MovieName(movie) + " - pas akcji: przesuniete " + moved + ", ramy nizej " + ext + ", tytuly " + titles + ", X " + xs
                             + (sheet ? ", arkusz pod trescia" : "") + (_layLogs == 40 ? " (dalej bez tej linii)" : "") + ".");
            }
        }

        private static void ActionRows(List<Box> btns, List<Box> frames, float sc, float SH, ref int moved, ref int ext)
        {
            if (btns.Count == 0) return;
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
                Box f = default(Box);
                bool has = false;
                foreach (var c in frames)
                {
                    if (c.X > cx || c.R < cx) continue;
                    if (c.Wd < (x1 - x0) + 16f * sc || c.H < 2.5f * bh) continue;
                    if (c.Y > y0 - bh) continue;                       // rama nad rzedem
                    if (c.B < y0 - bh || c.B > y1 + 2.5f * bh) continue;  // dol ramy przy rzedzie (nie lista nad nim, nie tlo calego okna)
                    if (!has || c.Wd * c.H > f.Wd * f.H) { f = c; has = true; }
                }
                if (has)
                {
                    float need = y1 + 16f * sc - f.B;
                    if (need > 1f)
                    {
                        float du = (float)Math.Ceiling(need / sc);
                        foreach (var c in frames)
                            if (Math.Abs(c.B - f.B) <= 3f * sc && Math.Min(c.R, f.R) - Math.Max(c.X, f.X) >= 0.5f * f.Wd) { ExtendDown(c.W, du); ext++; }
                    }
                    foreach (var b in row)
                    {
                        float dx = 0f;
                        if (b.X < f.X + 24f * sc) dx = (f.X + 24f * sc - b.X);
                        else if (b.R > f.R - 24f * sc) dx = (f.R - 24f * sc - b.R);
                        if (Math.Abs(dx) < 1f) continue;
                        // nie wchodzimy na sasiedni przycisk rzedu
                        bool hit = false;
                        foreach (var o in row)
                            if (!ReferenceEquals(o.W, b.W) && b.X + dx < o.R && b.R + dx > o.X) { hit = true; break; }
                        if (hit) continue;
                        Shift(b.W, dx / sc, 0f); moved++;
                    }
                }
                else if (y1 > SH - 24f * sc && y1 <= SH + 4f * sc)
                {
                    float dy = Math.Min(120f, (y1 - (SH - 24f * sc)) / sc);
                    foreach (var b in row) { Shift(b.W, 0f, -dy); moved++; }
                }
            }
        }

        private static void Closes(List<Box> closes, List<Box> frames, float sc, ref int xs)
        {
            foreach (var b in closes)
            {
                Box f = default(Box);
                bool has = false;
                foreach (var c in frames)
                {
                    // rama, w ktorej rogu (prawy gorny) lezy X - srodek X najwyzej rozmiar X od rogu ramy
                    if (Math.Abs(b.Cx - c.R) > b.Wd * 1.2f || Math.Abs(b.Cy - c.Y) > b.H * 1.2f) continue;
                    if (!has || c.Wd * c.H > f.Wd * f.H) { f = c; has = true; }
                }
                if (!has) continue;
                float dx = Math.Min(0f, f.R - 12f * sc - b.R), dy = Math.Max(0f, f.Y + 12f * sc - b.Y);
                if (dx > -1f && dy < 1f) continue;
                Shift(b.W, dx / sc, dy / sc); xs++;
            }
        }

        private static int Titles(List<Box> texts, List<Box> frames, float sc, float SW)
        {
            int k = 0;
            foreach (var t in texts)
            {
                if (t.Y >= 24f * sc - 1f || t.Y < -4f * sc || t.H < 16f * sc || t.Wd > 0.6f * SW) continue;
                if (Math.Abs(t.Cx - SW * 0.5f) > 0.25f * SW) continue;   // tytul ekranu - u gory na srodku
                float dy = (24f * sc - t.Y) / sc;
                // tabliczka tytulu: najblizszy przodek z oprawa, ktory tez dotyka gory ekranu i jest niski (inaczej sam napis)
                Widget move = t.W;
                for (Widget p = t.W.ParentWidget; p != null && p.ParentWidget != null; p = p.ParentWidget)
                {
                    var pb = BoxOf(p);
                    if (pb.H > 140f * sc) break;
                    if (Drawn(p) && pb.Y < 24f * sc) { move = p; break; }
                }
                Shift(move, 0f, dy);
                k++;
            }
            return k;
        }

        /// <summary>(b) Ekrany opcji (gra, misja, scena) i MCM: arkusz skory B pod trescia. Prostokat = panele przewijane (ScrollablePanel - lista opcji,
        /// lista modow i opcje MCM) + 32 px, najwyzej do 16 px od brzegow; bez paneli przewijanych - napisy srodka ekranu (bez pasa tytulu/zakladek u gory
        /// i pasa przyciskow u dolu). Arkusz wstawiony ZARAZ ZA tlem ekranu (ScreenBackgroundBrushWidget - nieprzezroczyste Standard.Background), w tym samym
        /// rodzicu; bez tla - pierwsze dziecko filmu (recenzja p. 1: arkusz jako dziecko 0 filmu lezal pod tlem i byl niewidoczny).</summary>
        private static bool Sheet(Widget movie, Widget backdrop, List<Box> scrolls, List<Box> texts, float sc, float SW, float SH)
        {
            var scr = ScreenManager.TopScreen;
            string sn = scr != null ? scr.GetType().Name : "";
            string mn = MovieName(movie);
            bool opt = sn.IndexOf("Option", StringComparison.OrdinalIgnoreCase) >= 0 || mn.IndexOf("Option", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!opt || _assets == null) return false;
            SpriteGeneric panel;
            if (!_assets.Own.TryGetValue(PanelSprite, out panel) || panel == null) return false;
            var host = backdrop != null && backdrop.ParentWidget != null ? backdrop.ParentWidget : movie;
            for (int i = 0; i < host.ChildCount; i++) { var c = host.GetChild(i); if (c != null && c.Id == "Arm299Sheet") return false; }
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var t in scrolls)
            {
                if (t.Wd * t.H > 0.92f * SW * SH) continue;   // panel przewijany calego ekranu - nie tresc
                x0 = Math.Min(x0, t.X); y0 = Math.Min(y0, t.Y); x1 = Math.Max(x1, t.R); y1 = Math.Max(y1, t.B);
            }
            if (x0 >= x1 || y0 >= y1)
            {
                if (texts.Count < 4) return false;
                foreach (var t in texts)
                {
                    if (t.Y < 0.10f * SH || t.B > 0.90f * SH) continue;   // tytul i zakladki u gory, przyciski i wersja u dolu - poza arkuszem
                    x0 = Math.Min(x0, t.X); y0 = Math.Min(y0, t.Y); x1 = Math.Max(x1, t.R); y1 = Math.Max(y1, t.B);
                }
            }
            if (x0 >= x1 || y0 >= y1) return false;
            float pad = 32f * sc, edge = 16f * sc;
            x0 = Math.Max(edge, x0 - pad); y0 = Math.Max(edge, y0 - pad); x1 = Math.Min(SW - edge, x1 + pad); y1 = Math.Min(SH - edge, y1 + pad);
            if ((x1 - x0) * (y1 - y0) > 0.90f * SW * SH) return false;   // pokrylby caly ekran - bez arkusza
            var hb = BoxOf(host);
            var sheet = new Widget(movie.Context)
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

        // ------------------------------------------------------------ (d) zwoj powiadomien
        private static readonly string[] FullScreens =
        {
            "Party", "Inventory", "CharacterDeveloper", "Clan", "Kingdom", "Encyclopedia", "Quests", "Crafting", "Port", "Barter",
        };

        private static Widget _notif;
        private static float _notifTop = -1f;
        private static bool _notifHidden;
        private static PropertyInfo _pPaused;
        private static int _notifState = -1;

        /// <summary>Co 0.2 s (poziom "calosc"): zwoj GameNotification ponizej gornej nakladki; na ekranach pelnych schowany i wstrzymany.</summary>
        private static void NotifTick()
        {
            if (_notif == null || _notif.ParentWidget == null) { _notif = FindNotif(); _notifTop = _notif != null ? _notif.MarginTop : -1f; }
            if (_notif == null) return;
            float want = MenuOverlaySkin623.Kind != null ? 205f : 170f;
            if (_notif.MarginTop < want) _notif.MarginTop = want;
            var scr = ScreenManager.TopScreen;
            string sn = scr != null ? scr.GetType().Name : "";
            bool hide = false;
            var a624 = ScreenSkin624.Active;
            if (a624 != Scr624.None) hide = true;
            else foreach (var f in FullScreens) if (sn.IndexOf(f, StringComparison.Ordinal) >= 0) { hide = true; break; }
            if (hide != _notifHidden) SetNotifHidden(hide);
            int st = hide ? 1 : 0;
            if (st != _notifState) { _notifState = st; Log.Info(P + "zwoj powiadomien: " + (hide ? "wstrzymany i schowany (ekran pelny " + sn + ")" : "widoczny, gora " + want.ToString("0") + " j.") + "."); }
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
                // gra wpisuje IsPaused z VM tylko przy zmianie - nasze wstrzymanie trzyma do odkrycia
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

        private static void NotifRestore()
        {
            if (_notif == null) return;
            try
            {
                if (_notifHidden) SetNotifHidden(false);
                if (_notifTop >= 0f) _notif.MarginTop = _notifTop;
            }
            catch { }
            _notif = null; _notifTop = -1f; _notifState = -1;
        }
    }
}
