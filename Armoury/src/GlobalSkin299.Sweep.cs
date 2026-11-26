using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>
    /// 299-globalna G2 - AUDYT (klucz GlobalSweep299: Off / audyt): przy kazdym nowym drzewie (nowy ekran ScreenManager.TopScreen albo nowy film
    /// = nowe dziecko korzenia warstwy Gauntlet, takze popupy i okna innych modow) jedno przejscie drzewa widocznych widzetow, ok. 1 s po
    /// pojawieniu sie (uklad policzony). Zbiera sprite'y oprawy (Widget.Sprite, warstwy domyslnego stylu pedzla - ReadOnlyBrush, bez klonowania)
    /// i liczy powierzchnie: w stylu B (G0 albo skorki per ekran ArmAtlasSprite623) / cala oprawa. Ikony, herby, portrety, czcionki, BlankWhite*
    /// (wykluczenia jak G0) nie sa oprawa. Wynik: linia w logu Armoury i w pliku Documents\Mount and Blade II Bannerlord\CrashScribe\
    /// armoury-g299-audyt.log (ekran, film, widzetow, % powierzchni oprawy w B, lista niepokrytych sprite'ow z udzialem powierzchni) - autotest
    /// liczy z niego pokrycie, a lista niepokrytych to kandydaci do nastepnej fali. Tylko odczyt - nic w drzewie nie zmieniamy.
    /// </summary>
    internal static partial class GlobalSkin299
    {
        private const int AuditMaxWidgets = 20000;
        private const int AuditMaxLinesPerSession = 3000;
        private static readonly HashSet<Widget> _seenMovies = new HashSet<Widget>();
        private static readonly Dictionary<Widget, int> _pending = new Dictionary<Widget, int>();   // film -> TickCount pojawienia sie
        private static ScreenBase _sweepScreen;
        private static int _sweepLevel = -1, _auditLines;
        private static string _auditFile;
        private static bool _auditFileBroken;
        private static readonly CultureInfo InvA = CultureInfo.InvariantCulture;

        private static void SweepTick(int sweep)
        {
            if (sweep != _sweepLevel)
            {
                _sweepLevel = sweep;
                _seenMovies.Clear(); _pending.Clear();
                if (sweep == 0) return;
                Log.Info(P + "audyt pokrycia wlaczony (log + CrashScribe\\armoury-g299-audyt.log).");
            }
            if (sweep == 0) return;
            Scan();
            Audit();
        }

        /// <summary>Miedzy taktami 1 s: nic (tanio). Skan i audyt idzie z SweepTick.</summary>
        private static void SweepFrame() { }

        private static void Scan()
        {
            var scr = ScreenManager.TopScreen;
            if (!ReferenceEquals(scr, _sweepScreen))
            {
                _sweepScreen = scr;
                // nowy ekran - filmy starego juz niewidoczne; slownik czyscimy (bez trzymania drzew w pamieci)
                _seenMovies.Clear(); _pending.Clear();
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
                }
            }
            if (_seenMovies.Count > 2000) _seenMovies.Clear();
        }

        private static void Audit()
        {
            if (_pending.Count == 0) return;
            int now = Environment.TickCount;
            List<Widget> ready = null;
            foreach (var kv in _pending)
                if (unchecked(now - kv.Value) >= 900) { if (ready == null) ready = new List<Widget>(); ready.Add(kv.Key); }
            if (ready == null) return;
            foreach (var m in ready)
            {
                _pending.Remove(m);
                _seenMovies.Add(m);
                if (m.ParentWidget == null) continue;   // film juz zamkniety
                try { AuditMovie(m); }
                catch (Exception e) { Log.Error("GlobalSkin299.Audit", e); }
            }
        }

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
                                if (sl != null && !sl.IsHidden) Count(sl.Sprite, area, miss, ref inB, ref all);
                    }
                    else Count(w.Sprite, area, miss, ref inB, ref all);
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
              .Append(" (").Append(Note()).Append(")");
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

        private static void Count(Sprite s, double area, Dictionary<string, Cov> miss, ref double inB, ref double all)
        {
            if (s == null) return;
            if (s is ArmAtlasSprite623) { inB += area; all += area; return; }   // skorki per ekran (623/624) - nasz styl
            var g = s as SpriteGeneric;
            string cat = g != null && g.SpritePart != null && g.SpritePart.Category != null ? g.SpritePart.Category.Name : null;
            if (g != null && _assets != null && g.SpritePart != null && _assets.Parts.Contains(g.SpritePart)) { inB += area; all += area; return; }
            if (g == null) return;                         // tekstury z kodu (SpriteFromTexture, obrazki) - nie oprawa
            if (Excluded(s.Name, cat)) return;
            if (_assets != null && _assets.Excluded.Contains(s.Name)) return;
            all += area;
            Cov c;
            if (!miss.TryGetValue(s.Name, out c)) { c = new Cov(); miss[s.Name] = c; }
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
