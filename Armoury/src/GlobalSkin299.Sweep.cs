using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>
    /// 299-globalna G2 - nowe drzewa widzetow (nowy ekran ScreenManager.TopScreen albo nowy film = nowe dziecko korzenia warstwy Gauntlet, takze
    /// popupy i okna innych modow), skan co 0.2 s:
    /// (a) REGULA TLA PANELI (przy poziomie "calosc", recenzja 299 / globalna.md 4.3): widzet (nie BrushWidget) ze sprite'em BlankWhiteSquare_9 barwionym
    ///     na braz (#5A4033, #4A2E18 z dowolna alfa) albo na nieprzezroczysta czern, co najmniej 120x80 j. i ponizej 60% powierzchni filmu (zaciemnienia
    ///     pod popupami zostaja) = tlo panelu BK / Diplomacy / AIInfluence... -> nasz sprite Arm299\panel_leather (9-slice skory B) i kolor bialy z alfa
    ///     oryginalu. Zapis (widzet, sprite, kolor) i cofanie 1:1 (poziom ponizej "calosc", Off, potkniecia, wyjscie). Raz na film ok. 0.2-0.4 s po
    ///     pojawieniu sie (uklad policzony). NIE na ekranach ze skorka 624 (pergamin - ScreenSkin624.Active) i NIE w filmach z naszymi grafikami
    ///     (karty na pergaminie: sprite spoza SpriteGeneric albo z kategorii arm*) - tam brazowe podklady sa celowe.
    /// (b) AUDYT (klucz GlobalSweep299, domyslnie Off - narzedzie autotestu): ok. 1 s po pojawieniu sie jedno przejscie drzewa widocznych widzetow - sprite'y
    ///     oprawy (Widget.Sprite, warstwy domyslnego stylu pedzla - ReadOnlyBrush, bez klonowania) i powierzchnia: w stylu B (G0, regula (a) albo skorki
    ///     per ekran ArmAtlasSprite623) / cala oprawa. Ikony, herby, portrety, czcionki, BlankWhite* (poza objetymi regula) nie sa oprawa. Wynik: linia
    ///     w logu Armoury i w pliku Documents\Mount and Blade II Bannerlord\CrashScribe\armoury-g299-audyt.log - autotest liczy z niego pokrycie.
    /// </summary>
    internal static partial class GlobalSkin299
    {
        private const int AuditMaxWidgets = 20000;
        private const int AuditMaxLinesPerSession = 3000;
        private static readonly HashSet<Widget> _seenMovies = new HashSet<Widget>();
        private static readonly HashSet<Widget> _ruledMovies = new HashSet<Widget>();
        private static readonly Dictionary<Widget, int> _pending = new Dictionary<Widget, int>();   // film -> TickCount pojawienia sie
        private static ScreenBase _sweepScreen;
        private static int _sweepLevel = -1, _auditLines;
        private static bool _rulesOn;
        private static float _sweepAcc, _notifAcc;
        private static int _screenAt, _liveN;
        private static int _photoSweep = -1;                   // autotest: -1 klucz gracza, 0/1 audyt chwilowo
        private static string _auditFile;
        private static bool _auditFileBroken;
        private static readonly CultureInfo InvA = CultureInfo.InvariantCulture;

        private sealed class RuleRec { internal Widget W; internal Sprite Old; internal Color OldColor; }
        private static readonly List<RuleRec> _rules = new List<RuleRec>();
        private const string PanelSprite = "Arm299\\panel_leather";

        /// <summary>Autotest zdjec: -1 klucz gracza, 0/1 audyt pokrycia chwilowo (klucz MCM nietkniety).</summary>
        internal static void PhotoSweep(int on) { _photoSweep = on < 0 ? -1 : (on > 0 ? 1 : 0); _acc = 1f; }

        /// <summary>Co 1 s: klucze audytu i reguly (wlaczenie/wylaczenie).</summary>
        private static void SweepTick(int sweep, bool rules)
        {
            if (_photoSweep >= 0) sweep = _photoSweep;
            if (sweep != _sweepLevel)
            {
                _sweepLevel = sweep;
                _seenMovies.Clear(); _pending.Clear();
                if (sweep == 1) Log.Info(P + "audyt pokrycia wlaczony (log + CrashScribe\\armoury-g299-audyt.log).");
            }
            if (rules != _rulesOn)
            {
                _rulesOn = rules;
                _ruledMovies.Clear(); _pending.Clear(); _seenMovies.Clear();
                if (!rules) RulesRestore("poziom ponizej calosci");
            }
        }

        /// <summary>Co klatke (tanio): skan i obsluga nowych filmow co 0.2 s.</summary>
        private static void SweepFrame(float dt)
        {
            if (_sweepLevel != 1 && !_rulesOn) return;
            _sweepAcc += dt;
            _notifAcc += dt;
            // 299r4: filmy czekajace na uklad - co 0.05 s (przejscia ukladu po klatkach, przed zdjeciem autotestu po 0.5 s); inaczej co 0.2 s
            if (_sweepAcc < (_pending.Count > 0 ? 0.05f : 0.2f)) return;
            _sweepAcc = 0f;
            Scan();
            Process();
            if (_rulesOn && _notifAcc >= 0.2f) { _notifAcc = 0f; try { NotifTick(); } catch (Exception e) { Stumble("NotifTick", e); } }   // 299r3 (R2-12), 299r4 (R3-7)
            try { BarsTick(); } catch (Exception e) { Stumble("BarsTick", e); }   // 299r5: pasek mapy schowany pod oknem - z powrotem po zamknieciu
            if (_rulesOn && _notifAcc == 0f && ++_liveN >= 3) { _liveN = 0; try { LiveTrimTick(); } catch (Exception e) { Stumble("LiveTrimTick", e); } }   // 299r4: rama do tresci co ok. 0.6 s
        }

        private static void Scan()
        {
            var scr = ScreenManager.TopScreen;
            if (!ReferenceEquals(scr, _sweepScreen))
            {
                _sweepScreen = scr;
                _screenAt = Environment.TickCount;
                _baseMovies.Clear();
                // nowy ekran - filmy starego juz niewidoczne; zbiory czyscimy (bez trzymania drzew w pamieci)
                _seenMovies.Clear(); _pending.Clear(); _ruledMovies.Clear();
                RulesPurge();
                LayoutPurge();   // 299r3: filmy warstw globalnych wracaja do kolejki - zapis widzetu chroni przed drugim przesunieciem
            }
            if (scr == null || scr.Layers == null) return;
            int now = Environment.TickCount;
            foreach (var layer in scr.Layers)
            {
                var gl = layer as GauntletLayer;
                var root = gl != null && gl.UIContext != null ? gl.UIContext.Root : null;
                if (root == null) continue;
                for (int i = 0; i < root.ChildCount; i++)
                {
                    var m = root.GetChild(i);
                    if (m == null || _seenMovies.Contains(m) || _pending.ContainsKey(m)) continue;
                    _pending[m] = now;
                    // 299r4: filmy obecne przy wejsciu na ekran (do 0.5 s) - na ekranach 624 naleza do pergaminu; pozniejsze to okienka (armia...)
                    if (unchecked(now - _screenAt) < 500) _baseMovies.Add(m);
                }
            }
            if (_baseMovies.Count > 200) _baseMovies.Clear();
            if (_rulesOn) ScanGlobal(now);   // 299r3: okienka zapytan (warstwy globalne) - tylko uklad, bez reguly tla
            if (_seenMovies.Count > 2000) _seenMovies.Clear();
            if (_ruledMovies.Count > 2000) _ruledMovies.Clear();
        }

        private static void Process()
        {
            if (_pending.Count == 0) return;
            int now = Environment.TickCount;
            List<Widget> done = null;
            foreach (var kv in _pending)
            {
                var m = kv.Key;
                int age = unchecked(now - kv.Value);
                if (m.ParentWidget == null) { (done ?? (done = new List<Widget>())).Add(m); try { ForgetMovie(m); } catch { } continue; }   // film juz zamkniety (299r4: zapisy zapomniane)
                if (_rulesOn && age >= 100 && !_ruledMovies.Contains(m))
                {
                    _ruledMovies.Add(m);
                    if (!_globalMovies.Contains(m))
                    {
                        try { ApplyRules(m); } catch (Exception e) { Stumble("ApplyRules", e); }
                    }
                }
                // 299r4: uklad w trzech przejsciach - ok. 0.15 s (uklad policzony, przed zdjeciem po 0.5 s), po 4 klatkach od poprzedniego (pomiar
                // z nowego ukladu po zmianach rozmiaru) i ok. 0.9 s (spozniona tresc; grafika innego zespolu - zmiany cofane). R3: jedno przejscie po 0.7 s.
                int lp, lf;
                _layPass.TryGetValue(m, out lp);
                _layFrame.TryGetValue(m, out lf);
                if (_rulesOn && lp < LayoutPasses && _ruledMovies.Contains(m))
                {
                    bool go = lp == 0 ? age >= 150 : lp == 1 ? _frame - lf >= 4 && age >= 250 : age >= 900 && _frame - lf >= 4;
                    if (go)
                    {
                        _layPass[m] = lp + 1;
                        _layFrame[m] = _frame;
                        try { ApplyLayout(m, lp + 1); } catch (Exception e) { Stumble("ApplyLayout", e); }
                        lp++;
                    }
                }
                if (age >= 1500 || (_sweepLevel != 1 && _ruledMovies.Contains(m) && (!_rulesOn || lp >= LayoutPasses)))
                {
                    if (_sweepLevel == 1)
                    {
                        try { AuditMovie(m); } catch (Exception e) { Log.Error("GlobalSkin299.Audit", e); }
                    }
                    (done ?? (done = new List<Widget>())).Add(m);
                }
            }
            if (done != null)
                foreach (var m in done) { _pending.Remove(m); _seenMovies.Add(m); }
        }

        // ------------------------------------------------------------ (a) regula tla paneli BlankWhiteSquare_9
        private static void ApplyRules(Widget movie)
        {
            if (_assets == null) return;
            SpriteGeneric panel;
            if (!_assets.Own.TryGetValue(PanelSprite, out panel) || panel == null) return;
            var a624 = ScreenSkin624.Active;
            if (a624 != Scr624.None && ScreenSkin624.SkinOn(a624)) return;   // pergamin 624 - brazowe podklady i atrament sa jego
            float mw = movie.Right - movie.Left, mh = movie.Bottom - movie.Top;
            if (mw < 1f || mh < 1f) return;
            var ctx = movie.Context;
            float sc = ctx != null && ctx.Scale > 0.01f ? ctx.Scale : 1f;   // px na jednostke ukladu (4K, skala UI 2 -> ok. 4)
            var cands = new List<Widget>();
            var stack = new Stack<Widget>();
            stack.Push(movie);
            int n = 0;
            while (stack.Count > 0 && n < AuditMaxWidgets)
            {
                var w = stack.Pop();
                if (w == null) continue;
                n++;
                var s = w.Sprite;
                if (s != null && OurArt(s)) return;   // film z naszymi grafikami (karta na pergaminie) - nic nie ruszamy
                var bw = w as BrushWidget;
                if (bw != null)
                {
                    var st = bw.ReadOnlyBrush != null ? bw.ReadOnlyBrush.DefaultStyle : null;
                    if (st != null)
                        foreach (var sl in st.GetLayers())
                            if (sl != null && sl.Sprite != null && OurArt(sl.Sprite)) return;
                }
                else if (s != null && s.Name == "BlankWhiteSquare_9") cands.Add(w);
                for (int i = w.ChildCount - 1; i >= 0; i--) stack.Push(w.GetChild(i));
            }
            int put = 0;
            foreach (var w in cands)
            {
                float ww = w.Right - w.Left, hh = w.Bottom - w.Top;
                if (ww < 120f * sc || hh < 80f * sc) continue;
                if (ww * hh >= 0.6f * mw * mh) continue;              // zaciemnienie ekranu pod popupem / tlo calego filmu
                var c = w.Color;
                if (!PanelColor(c)) continue;
                _rules.Add(new RuleRec { W = w, Old = w.Sprite, OldColor = c });
                w.Sprite = panel;
                w.Color = new Color(1f, 1f, 1f, c.Alpha);
                put++;
            }
            if (put > 0) Log.Info(P + "regula tla paneli: " + put + " tel BlankWhiteSquare_9 na skore B (film " + MovieName(movie) + ", razem " + _rules.Count + ").");
        }

        /// <summary>Brazy z prefabow BK/Diplomacy/AIInfluence (#5A4033, #4A2E18, tolerancja 12/255) z dowolna alfa albo nieprzezroczysta czern.</summary>
        private static bool PanelColor(Color c)
        {
            if (c.Alpha < 0.35f) return false;
            if (c.Red < 0.02f && c.Green < 0.02f && c.Blue < 0.02f) return c.Alpha >= 0.95f;
            return Near(c, 0x5A, 0x40, 0x33) || Near(c, 0x4A, 0x2E, 0x18);
        }

        private static bool Near(Color c, int r, int g, int b)
        {
            const float t = 12f / 255f;
            return Math.Abs(c.Red - r / 255f) <= t && Math.Abs(c.Green - g / 255f) <= t && Math.Abs(c.Blue - b / 255f) <= t;
        }

        /// <summary>Nasze grafiki kart (pergamin 623/624, pliki) - nie SpriteGeneric gry albo czesc z kategorii arm* innej niz warstwa globalna.</summary>
        private static bool OurArt(Sprite s)
        {
            var g = s as SpriteGeneric;
            if (g == null) return true;
            var cat = g.SpritePart != null && g.SpritePart.Category != null ? g.SpritePart.Category.Name : null;
            return cat != null && cat != GlobalSkinAssets299.CategoryName && cat.StartsWith("arm", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Cofniecie reguly: tylko gdy widzet nadal ma nasz sprite (inaczej ktos inny go zmienil - jego wersja zostaje).</summary>
        internal static void RulesRestore(string why)
        {
            try { LayoutRestore(why); } catch (Exception e) { Log.Error("GlobalSkin299.LayoutRestore", e); }   // 299r3: uklad razem z regula
            try { NotifRestore(); } catch { }
            if (_rules.Count == 0) return;
            int n = 0;
            foreach (var r in _rules)
            {
                try
                {
                    if (r.W != null && _assets != null && r.W.Sprite != null && IsOursPanel(r.W.Sprite)) { r.W.Sprite = r.Old; r.W.Color = r.OldColor; n++; }
                    else if (r.W != null && _assets == null && r.W.Sprite != null && r.W.Sprite.Name == PanelSprite) { r.W.Sprite = r.Old; r.W.Color = r.OldColor; n++; }
                }
                catch (Exception e) { Log.Error("GlobalSkin299.RulesRestore", e); }
            }
            _rules.Clear();
            _ruledMovies.Clear();
            Log.Info(P + "regula tla paneli cofnieta (" + n + " tel, " + why + ").");
        }

        private static bool IsOursPanel(Sprite s)
        {
            SpriteGeneric p;
            return _assets != null && _assets.Own.TryGetValue(PanelSprite, out p) && ReferenceEquals(s, p);
        }

        /// <summary>Nowy ekran: zapisy widzetow odpietych od drzewa (zamkniete filmy) zapominamy.</summary>
        private static void RulesPurge()
        {
            for (int i = _rules.Count - 1; i >= 0; i--)
            {
                var w = _rules[i].W;
                if (w == null || w.ParentWidget == null) _rules.RemoveAt(i);
            }
        }

        // ------------------------------------------------------------ (b) audyt
        private sealed class Cov { internal double Area; internal int Count; }

        private static void AuditMovie(Widget movie)
        {
            var miss = new Dictionary<string, Cov>(StringComparer.Ordinal);
            double inB = 0, all = 0;
            int widgets = 0;
            var stack = new Stack<Widget>();
            stack.Push(movie);
            while (stack.Count > 0 && widgets < AuditMaxWidgets)
            {
                var w = stack.Pop();
                if (w == null || !w.IsVisible) continue;
                widgets++;
                double area = Math.Max(0.0, (double)(w.Right - w.Left)) * Math.Max(0.0, (double)(w.Bottom - w.Top));   // Size to System.Numerics.Vector2 (brak referencji)
                if (area > 0.5)
                {
                    var bw = w as BrushWidget;
                    if (bw != null)
                    {
                        var b = bw.ReadOnlyBrush;
                        var st = b != null ? b.DefaultStyle : null;
                        if (st != null)
                            foreach (var sl in st.GetLayers())
                                if (sl != null && !sl.IsHidden) Count(sl.Sprite, area, miss, ref inB, ref all, null);
                    }
                    else Count(w.Sprite, area, miss, ref inB, ref all, w);
                }
                for (int i = w.ChildCount - 1; i >= 0; i--) stack.Push(w.GetChild(i));
            }
            if (all <= 0.0 && miss.Count == 0) return;
            double pct = all > 0 ? 100.0 * inB / all : 100.0;
            var sb = new StringBuilder();
            sb.Append("audyt: ekran ").Append(_sweepScreen != null ? _sweepScreen.GetType().Name : "-")
              .Append(", film ").Append(MovieName(movie))
              .Append(", widzetow ").Append(widgets.ToString(InvA))
              .Append(", oprawa w stylu B ").Append(pct.ToString("0.0", InvA)).Append("% powierzchni")
              .Append(" (").Append(Note()).Append(", regula tel ").Append(_rules.Count.ToString(InvA)).Append(")");
            if (miss.Count > 0)
            {
                sb.Append(", niepokryte: ");
                int k = 0;
                foreach (var kv in miss.OrderByDescending(x => x.Value.Area))
                {
                    if (k++ >= 15) { sb.Append(", ... +").Append((miss.Count - 15).ToString(InvA)); break; }
                    if (k > 1) sb.Append(", ");
                    sb.Append(kv.Key).Append('(').Append(kv.Value.Count.ToString(InvA)).Append(", ")
                      .Append((all > 0 ? 100.0 * kv.Value.Area / all : 0).ToString("0.0", InvA)).Append("%)");
                }
            }
            else sb.Append(", niepokryte: brak");
            string line = sb.ToString();
            Log.Info(P + line);
            AuditFile(line);
        }

        private static string MovieName(Widget m)
        {
            string id = m.Id;
            if (!string.IsNullOrEmpty(id)) return id;
            for (int i = 0; i < m.ChildCount && i < 3; i++)
            {
                var c = m.GetChild(i);
                if (c != null && !string.IsNullOrEmpty(c.Id)) return m.GetType().Name + "/" + c.Id;
            }
            return m.GetType().Name;
        }

        /// <summary>w - widzet (nie BrushWidget) do reguly BlankWhiteSquare_9: tlo panelu wedlug reguly (a) liczone jako oprawa
        /// (objete - B, nieobjete - "BlankWhiteSquare_9 (tlo panelu)"); inne BlankWhite* to paski/zaciemnienia - nie oprawa.</summary>
        private static void Count(Sprite s, double area, Dictionary<string, Cov> miss, ref double inB, ref double all, Widget w)
        {
            if (s == null) return;
            if (s is ArmAtlasSprite623) { inB += area; all += area; return; }   // skorki per ekran (623/624) - nasz styl
            var g = s as SpriteGeneric;
            string cat = g != null && g.SpritePart != null && g.SpritePart.Category != null ? g.SpritePart.Category.Name : null;
            if (g != null && _assets != null && g.SpritePart != null && _assets.Parts.Contains(g.SpritePart)) { inB += area; all += area; return; }
            if (g == null) return;                         // tekstury z kodu (SpriteFromTexture, obrazki) - nie oprawa
            string name = s.Name;
            if (name == "BlankWhiteSquare_9" && w != null && PanelColor(w.Color))
            {
                var ctx = w.Context;
                float sc = ctx != null && ctx.Scale > 0.01f ? ctx.Scale : 1f;
                if ((w.Right - w.Left) >= 120f * sc && (w.Bottom - w.Top) >= 80f * sc) name = "BlankWhiteSquare_9 (tlo panelu)";
                else return;
            }
            else if (Excluded(name, cat)) return;
            if (_assets != null && _assets.Excluded.Contains(name)) return;
            all += area;
            Cov c;
            if (!miss.TryGetValue(name, out c)) { c = new Cov(); miss[name] = c; }
            c.Area += area; c.Count++;
        }

        private static void AuditFile(string line)
        {
            if (_auditFileBroken || _auditLines >= AuditMaxLinesPerSession) return;
            try
            {
                if (_auditFile == null)
                {
                    string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                    string dir = Path.Combine(Path.Combine(docs, "Mount and Blade II Bannerlord"), "CrashScribe");
                    if (!Directory.Exists(dir)) { _auditFileBroken = true; return; }
                    _auditFile = Path.Combine(dir, "armoury-g299-audyt.log");
                    // plik z poprzedniej sesji: zostawiamy najwyzej 2 MB (dalej nowa sesja od zera)
                    if (File.Exists(_auditFile) && new FileInfo(_auditFile).Length > 2L * 1024 * 1024) File.Delete(_auditFile);
                    File.AppendAllText(_auditFile, "=== sesja " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", InvA) + " ===" + Environment.NewLine, new UTF8Encoding(false));
                }
                _auditLines++;
                File.AppendAllText(_auditFile, "[" + DateTime.Now.ToString("HH:mm:ss", InvA) + "] " + line + Environment.NewLine, new UTF8Encoding(false));
            }
            catch (Exception e) { _auditFileBroken = true; Log.Error("GlobalSkin299.AuditFile", e); }
        }
    }
}
