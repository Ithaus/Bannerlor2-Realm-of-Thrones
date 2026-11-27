using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 299r4 (kryt-r3 R3-79..R3-84) - KONTROLA ZDJEC AUTOTESTU I CZYSTA KLATKA, tylko pod flaga autotestu zdjec (wyglad gry bez zmian):
    ///  1. KONTROLA PIKSELOWA (R3-79): kazde zdjecie (Shot) idzie do kolejki; gdy silnik zapisze plik (BMP mimo .png, rozmiar staly 0,3 s), watek
    ///     w tle czyta go co n-ty wiersz/piksel (skala 1080p) i liczy: (a) srodek ekranu 25-75% - udzial plaskich blokow 8x8 jednego koloru
    ///     (> 60% = ALARM; ciemne tlo gry albo swiat gry - mapa, scena - tylko uwaga), (b) pas y 0-16 px - gestosc krawedzi (tekst/rama ucieta)
    ///     porownana z para -off (2x + 0,01 = ALARM), (c) encyklopedia i zadania - kreski tekstu w obszarze tresci (&lt; 0,8% albo &lt; 0,6 x -off
    ///     = ALARM; ciemne piksele w raporcie), (r) napis ReShade w lewym gornym rogu (ciemnoszara belka z jasnym napisem) i lewy gorny rog
    ///     rozny od -off (R3-84). Wynik: linia "KONTROLA" w logu (alarmy "KONTROLA ALARM"), plik CrashScribe\zdjecia\raport618\kontrola-299.txt
    ///     (wszystkie zdjecia) i kontrola-299-alarmy.txt (lista alarmow biegu, nadpisywana). Ten sam algorytm poza gra: tools/raport618/kontrola_zdjec.py.
    ///  2. RESHADE (R3-84): zdjecia dopiero 15 s po starcie procesu; napis ReShade wykryty na zdjeciu przy dobrym ReShade.ini - kolejne zdjecia czekaja
    ///     12 s; ReShade.ini pusty / bez TutorialProgress - linia UWAGA raz (napis wtedy stoi stale - poprawka pliku gry recznie).
    ///  3. POWIADOMIENIA MAPY (R3-81): kolumna powiadomien (widzet Id "Notifications") ukryta na czas lancucha zdjec (poza zdjeciem samego
    ///     powiadomienia), z powrotem po lancuchu.
    ///  4. DYMKI (R3-80): TipAlpha299 - alfa widocznego dymka gry (warstwa Tooltip GauntletInformationView, animacja TooltipWidget); TipWait299 -
    ///     zdjecie dopiero, gdy dymek ma pelna alfe od 500 ms (pokazanie ponowne tylko, gdy dymka nie ma - bez restartu animacji).
    ///  5. KURSOR (R3-80): Calm299 - przed zdjeciami paska / dziennika / karty paska kursor ukryty w neutralnym miejscu (kolejne punkty, gdy pod
    ///     kursorem jest dymek osady), dymek zgaszony od 400 ms.
    ///  6. PARY -off (R3-82): CamStill299 - kamera mapy stoi od 0,6 s; CrashScribe: krok "Attack" w menu spotkania i zamykanie menu Esc misji
    ///     wstrzymywane na krotko latka Harmony (AutotestBattle.StepAttack, AutotestUi.HandleMissionEscMenu) - para zdjec w tym samym stanie.
    /// </summary>
    internal static partial class StewardReport618
    {
        // ------------------------------------------------------------ 1. kontrola pikselowa

        private sealed class PixJob299
        {
            public string Kind, Path;
            public int At, SizeAt;
            public long Size = -1;
        }

        private sealed class PixRes299
        {
            public string Kind, Path, Err;
            public int W, H;
            public double Center;
            public int R, G, B;
            public bool DarkBg;
            public double Top, TopNoLeft;
            public double Top60, Top60NoLeft;   // 299r4 recenzja (12): pas y 0-60 (jak kryt-r3) obok pasa 0-16
            public bool PendA;                   // 299r4 recenzja (3): srodek > 60% pergaminem - ocena dopiero przy parze -off
            public long At;                      // czas oceny (Ms299) - zalegle -on bez -off
            public double RsDark, RsBright;
            public bool Reshade;
            public double TextDark = -1, TextStroke = -1;
            public byte[] Corner;
            public int CornerW, CornerH;
        }

        private const double PixCenterMax299 = 0.60;
        private const double PixStrokeMin299 = 0.008;
        private const double PixStrokeOff299 = 0.6;
        private static readonly string[] PixWorld299 =
        {
            "karta5-menu-", "gora623p-", "pasek623", "dziennik623", "dymek623n-", "misja-hud", "misja-szyk", "misja-zabici", "misja-rozkazy",
            "arena-hud", "arena-zabici", "scena-hud", "kampania-powiadomienie", "kampania-szybkie-info", "kampania-nakladka-armii",
            "osada-miasto", "osada-czekanie", "osada-wies", "osada-zamek", "osada-kryjowka", "osada-arena", "osada-zaulki", "osada-lochy",
            "osada-twierdza", "osada-port-menu", "karta5-pasek"
        };

        private static readonly List<PixJob299> _pixJobs299 = new List<PixJob299>();
        private static readonly List<PixRes299> _pixDone299 = new List<PixRes299>();
        private static readonly object _pixLock299 = new object();
        // 299r4 recenzja (10): -on czekajace na -off (kolejnosc dodania - przy przepelnieniu usuwany najstarszy) i -off, ktore przyszly przed -on (2 watki)
        private static readonly Dictionary<string, PixRes299> _pixOn299 = new Dictionary<string, PixRes299>(StringComparer.Ordinal);
        private static readonly List<string> _pixOnOrder299 = new List<string>();
        private static readonly Dictionary<string, PixRes299> _pixOffEarly299 = new Dictionary<string, PixRes299>(StringComparer.Ordinal);
        private static readonly Dictionary<string, bool> _pixRs299 = new Dictionary<string, bool>(StringComparer.Ordinal);   // rodzaj -> napis ReShade (wynik ostatniego zdjecia)
        private static readonly List<string> _pixAlarmList299 = new List<string>();
        private static int _pixShots299, _pixBusy299, _pixPumpAt299;
        private static bool _pixHeader299;
        // 299r4 recenzja (1): czasy w ms z Stopwatch (long) - bez przekrecenia int TickCount po 12,4 doby pracy komputera
        private static long _reshadeSeenAt299 = -1;
        private static bool _reshadeIniChecked299, _reshadeIniBad299;

        /// <summary>Milisekundy monotoniczne (Stopwatch, long) - do wstrzyman i okien czasu liczonych od zdarzen sprzed dlugiego czasu.</summary>
        internal static long Ms299() { return System.Diagnostics.Stopwatch.GetTimestamp() / Math.Max(1L, System.Diagnostics.Stopwatch.Frequency / 1000L); }

        private static bool PixWorldKind299(string k)
        {
            if (k.StartsWith("osada-zamek-werbunek", StringComparison.Ordinal)) return false;
            foreach (var p in PixWorld299) if (k.StartsWith(p, StringComparison.Ordinal)) return true;
            return false;
        }

        private static bool PixTextKind299(string k)
        {
            return k.IndexOf("encyklopedia", StringComparison.Ordinal) >= 0 || k.IndexOf("zadania", StringComparison.Ordinal) >= 0;
        }

        /// <summary>Z Shot: zdjecie do kontroli (plik powstaje w nastepnych klatkach).</summary>
        private static void PixQueue299(string kind, string full)
        {
            try
            {
                ReshadeIniCheck299();
                lock (_pixLock299) _pixJobs299.Add(new PixJob299 { Kind = kind, Path = full, At = Environment.TickCount });
                _pixRs299.Remove(kind);
                _pixShots299++;
            }
            catch (Exception e) { Stumble("PixQueue299", e); }
        }

        /// <summary>299r4 recenzja (2): wynik kontroli ReShade ostatniego zdjecia rodzaju - 0 jeszcze nie ma, 1 bez napisu (albo bez kontroli), 2 napis ReShade.</summary>
        internal static int PixRsState299(string kind)
        {
            bool rs;
            if (!_pixRs299.TryGetValue(kind, out rs)) return 0;
            return rs ? 2 : 1;
        }

        /// <summary>299r4 recenzja (2): napis ReShade wykryty przy dobrym ReShade.ini - zdjecie warto powtorzyc (przy pustym ini napis stoi stale).</summary>
        internal static bool PixRsRetake299 { get { return !_reshadeIniBad299; } }

        /// <summary>Co klatke z AppTick (co 200 ms): pliki gotowe - do watku w tle; wyniki - ocena, log i raport.</summary>
        private static void PixPump299()
        {
            int now = Environment.TickCount;
            if (unchecked(now - _pixPumpAt299) < 200) return;
            _pixPumpAt299 = now;
            List<PixRes299> done = null;
            lock (_pixLock299)
            {
                if (_pixDone299.Count > 0) { done = new List<PixRes299>(_pixDone299); _pixDone299.Clear(); }
            }
            if (done != null) foreach (var r in done) { try { PixJudge299(r); } catch (Exception e) { Stumble("PixJudge299", e); } }
            if (_pixJobs299.Count == 0) return;
            for (int i = 0; i < _pixJobs299.Count; i++)
            {
                var j = _pixJobs299[i];
                int age = unchecked(now - j.At);
                if (age < 600) continue;
                long len = -1;
                try { var fi = new FileInfo(j.Path); if (fi.Exists) len = fi.Length; } catch { len = -1; }
                if (len <= 0 || len != j.Size)
                {
                    j.Size = len; j.SizeAt = now;
                    if (age > 30000)
                    {
                        _pixJobs299.RemoveAt(i--);
                        PixJudge299(new PixRes299 { Kind = j.Kind, Path = j.Path, Err = "plik nie powstal albo rosnie po 30 s" });
                    }
                    continue;
                }
                if (unchecked(now - j.SizeAt) < 300 || _pixBusy299 >= 2) continue;
                _pixJobs299.RemoveAt(i--);
                Interlocked.Increment(ref _pixBusy299);
                var job = j;
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    PixRes299 r;
                    try { r = PixAnalyse299(job.Kind, job.Path); }
                    catch (Exception e) { r = new PixRes299 { Kind = job.Kind, Path = job.Path, Err = e.GetType().Name + ": " + e.Message }; }
                    lock (_pixLock299) _pixDone299.Add(r);
                    Interlocked.Decrement(ref _pixBusy299);
                });
            }
        }

        /// <summary>Watek w tle: BMP z silnika czytany co n-ty wiersz i piksel (skala ok. 1080p), metryki (a), (b), (c), (r). Bez API gry.</summary>
        private static PixRes299 PixAnalyse299(string kind, string path)
        {
            var r = new PixRes299 { Kind = kind, Path = path };
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                var h = new byte[54];
                if (fs.Read(h, 0, 54) != 54) { r.Err = "plik za krotki"; return r; }
                if (h[0] != (byte)'B' || h[1] != (byte)'M') { r.Err = h[0] == 0x89 && h[1] == (byte)'P' ? "PNG - kontrola poza gra: tools/raport618/kontrola_zdjec.py" : "nieznany format (nie BMP)"; return r; }
                int off = BitConverter.ToInt32(h, 10), w = BitConverter.ToInt32(h, 18), hh = BitConverter.ToInt32(h, 22), bpp = BitConverter.ToInt16(h, 28);
                bool up = hh > 0;
                int H = Math.Abs(hh);
                if (w < 64 || H < 64 || (bpp != 24 && bpp != 32)) { r.Err = "BMP " + w + "x" + H + " " + bpp + " bit - nieobslugiwany"; return r; }
                int stride = ((w * bpp + 31) / 32) * 4, bpx = bpp / 8;
                int step = Math.Max(1, (int)Math.Round(H / 1080.0));
                int sw = w / step, sh = H / step;
                var rgb = new byte[sw * sh * 3];
                var L = new byte[sw * sh];
                var row = new byte[stride];
                for (int y = 0; y < sh; y++)
                {
                    int fr = up ? H - 1 - y * step : y * step;
                    fs.Position = off + (long)fr * stride;
                    int got = 0;
                    while (got < stride) { int n = fs.Read(row, got, stride - got); if (n <= 0) break; got += n; }
                    if (got < stride) { r.Err = "BMP uciety (wiersz " + fr + ")"; return r; }
                    for (int x = 0; x < sw; x++)
                    {
                        int s = x * step * bpx, d = y * sw + x;
                        byte bb = row[s], gg = row[s + 1], rr = row[s + 2];
                        rgb[d * 3] = rr; rgb[d * 3 + 1] = gg; rgb[d * 3 + 2] = bb;
                        L[d] = (byte)((rr * 3 + gg * 6 + bb) / 10);
                    }
                }
                r.W = sw; r.H = sh;
                PixCenter299(r, rgb, L, sw, sh);
                int ty = Math.Max(1, 16 * sh / 1080);
                r.Top = PixEdges299(L, sw, 0, ty, 0, sw);
                r.TopNoLeft = PixEdges299(L, sw, 0, ty, sw * 30 / 100, sw);
                int t60 = Math.Max(1, 60 * sh / 1080);
                r.Top60 = PixEdges299(L, sw, 0, t60, 0, sw);
                r.Top60NoLeft = PixEdges299(L, sw, 0, t60, sw * 30 / 100, sw);
                PixReshade299(r, rgb, L, sw, sh);
                int cw = sw * 27 / 100, ch = Math.Max(1, sh * 54 / 1000);
                r.Corner = new byte[cw * ch]; r.CornerW = cw; r.CornerH = ch;
                for (int y = 0; y < ch; y++) Buffer.BlockCopy(L, y * sw, r.Corner, y * cw, cw);
                if (PixTextKind299(kind)) PixText299(r, L, sw, sh);
            }
            return r;
        }

        private static void PixCenter299(PixRes299 r, byte[] rgb, byte[] L, int sw, int sh)
        {
            int x0 = sw / 4, y0 = sh / 4;
            int bw = (sw * 3 / 4 - x0) / 8, bh = (sh * 3 / 4 - y0) / 8;
            if (bw <= 0 || bh <= 0) return;
            var key = new int[bw * bh];
            var flat = new bool[bw * bh];
            var cnt = new int[4096];
            bool any = false;
            for (int by = 0; by < bh; by++)
                for (int bx = 0; bx < bw; bx++)
                {
                    double s = 0, s2 = 0, sr = 0, sg = 0, sb = 0;
                    for (int y = 0; y < 8; y++)
                        for (int x = 0; x < 8; x++)
                        {
                            int d = (y0 + by * 8 + y) * sw + x0 + bx * 8 + x;
                            double l = L[d];
                            s += l; s2 += l * l;
                            sr += rgb[d * 3]; sg += rgb[d * 3 + 1]; sb += rgb[d * 3 + 2];
                        }
                    double m = s / 64.0, sd = Math.Sqrt(Math.Max(0, s2 / 64.0 - m * m));
                    int qr = (int)(sr / 64.0 / 16), qg = (int)(sg / 64.0 / 16), qb = (int)(sb / 64.0 / 16);
                    int i = by * bw + bx;
                    key[i] = qr * 256 + qg * 16 + qb;
                    flat[i] = sd < 6;
                    if (flat[i]) { cnt[key[i]]++; any = true; }
                }
            if (!any) return;
            int mk = 0;
            for (int k = 1; k < 4096; k++) if (cnt[k] > cnt[mk]) mk = k;
            int mr = mk / 256, mg = (mk / 16) % 16, mb = mk % 16, near = 0;
            for (int i = 0; i < key.Length; i++)
            {
                if (!flat[i]) continue;
                int k = key[i];
                if (Math.Abs(k / 256 - mr) <= 1 && Math.Abs((k / 16) % 16 - mg) <= 1 && Math.Abs(k % 16 - mb) <= 1) near++;
            }
            r.Center = (double)near / key.Length;
            r.R = mr * 16 + 8; r.G = mg * 16 + 8; r.B = mb * 16 + 8;
            int mx = Math.Max(r.R, Math.Max(r.G, r.B)), mn = Math.Min(r.R, Math.Min(r.G, r.B));
            r.DarkBg = mx <= 24 || (mx - mn < 16 && mx < 40);
        }

        private static double PixEdges299(byte[] L, int sw, int y0, int y1, int x0, int x1)
        {
            long n = 0, e = 0;
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1 - 1; x++) { n++; if (Math.Abs(L[y * sw + x + 1] - L[y * sw + x]) > 40) e++; }
            return n > 0 ? (double)e / n : 0;
        }

        private static void PixReshade299(PixRes299 r, byte[] rgb, byte[] L, int sw, int sh)
        {
            int y0 = Math.Max(1, sh * 4 / 1000), y1 = sh * 50 / 1000, x1 = sw * 27 / 100;
            long n = 0, dark = 0, bright = 0;
            for (int y = y0; y < y1; y++)
                for (int x = 0; x < x1; x++)
                {
                    int d = y * sw + x;
                    int a = rgb[d * 3], b = rgb[d * 3 + 1], c = rgb[d * 3 + 2];
                    int mx = Math.Max(a, Math.Max(b, c)), mn = Math.Min(a, Math.Min(b, c));
                    n++;
                    if (mx - mn >= 16) continue;
                    if (L[d] >= 18 && L[d] <= 80) dark++;
                    else if (L[d] >= 160) bright++;
                }
            if (n == 0) return;
            r.RsDark = (double)dark / n; r.RsBright = (double)bright / n;
            r.Reshade = r.RsDark > 0.55 && r.RsBright > 0.01 && r.RsBright < 0.30;
        }

        private static void PixText299(PixRes299 r, byte[] L, int sw, int sh)
        {
            int y0 = sh * 15 / 100, y1 = sh * 85 / 100, x0 = sw * 20 / 100, x1 = sw * 80 / 100;
            long n = 0, dark = 0, stroke = 0;
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    int d = y * sw + x;
                    int l = L[d];
                    n++;
                    if (l < 80) dark++;
                    if (l >= 110) continue;
                    bool e = (x > x0 && Math.Abs(l - L[d - 1]) > 40) || (x < x1 - 1 && Math.Abs(L[d + 1] - l) > 40);
                    if (e) stroke++;
                }
            if (n == 0) return;
            r.TextDark = (double)dark / n; r.TextStroke = (double)stroke / n;
        }

        private static string Pct299(double v) { return (v * 100).ToString("0", Inv) + "%"; }

        /// <summary>Ocena wyniku (watek gry): alarmy wlasne zdjecia od razu, alarmy pary (a pergamin, b, c wzgledem -off, rog ReShade) przy parze
        /// -on/-off (299r4 recenzja (10): -off moze przyjsc przed -on - czeka na nie).</summary>
        private static void PixJudge299(PixRes299 r)
        {
            var alarms = new List<string>();
            var notes = new List<string>();
            string k = r.Kind;
            bool isOff = k.EndsWith("-off", StringComparison.Ordinal);
            string line;
            r.At = Ms299();
            if (r.Err != null)
            {
                _pixRs299[k] = false;
                line = "KONTROLA " + k + ": bez kontroli (" + r.Err + ")";
                Log.Info(P299 + line + ".");
                PixReport299(k + "\tBLAD\t" + r.Err);
                return;
            }
            _pixRs299[k] = r.Reshade;
            if (r.Reshade)
            {
                alarms.Add("[r] napis ReShade w lewym gornym rogu (ciemne " + Pct299(r.RsDark) + ", jasne " + Pct299(r.RsBright) + ") - zdjecie do powtorzenia"
                           + (_reshadeIniBad299 ? " (ReShade.ini pusty - napis stoi stale)" : ""));
                if (!_reshadeIniBad299) _reshadeSeenAt299 = Ms299();
            }
            if (!isOff && r.Center > PixCenterMax299)
            {
                string t = "[a] srodek ekranu " + Pct299(r.Center) + " jednym kolorem rgb(" + r.R + "," + r.G + "," + r.B + ") (> 60%)";
                if (r.DarkBg) notes.Add(t + " - ciemne tlo gry");
                else if (PixWorldKind299(k)) notes.Add(t + " - swiat gry (mapa, scena)");
                else if (PixParch299(r.R, r.G, r.B)) { r.PendA = true; notes.Add(t + " - pergamin, ocena przy parze -off"); }   // 299r4 recenzja (3)
                else alarms.Add(t);
            }
            if (!isOff && r.TextStroke >= 0 && r.TextStroke < PixStrokeMin299)
                alarms.Add("[c] tresc: kresek tekstu " + (r.TextStroke * 100).ToString("0.00", Inv) + "% (< 0,8%), ciemnych pikseli " + Pct299(r.TextDark));
            string pairKind = null;
            if (isOff)
            {
                string bk = k.Substring(0, k.Length - 4);
                PixRes299 on;
                if (_pixOn299.TryGetValue(bk, out on)) { PixOnDrop299(bk); pairKind = bk; PixPair299(bk, on, r); }
                else
                {
                    _pixOffEarly299[bk] = r;   // -on jeszcze w watku w tle - para przy jego ocenie
                    if (_pixOffEarly299.Count > 64) _pixOffEarly299.Clear();
                }
            }
            else
            {
                PixRes299 off;
                if (_pixOffEarly299.TryGetValue(k, out off)) { _pixOffEarly299.Remove(k); pairKind = k; PixPair299(k, r, off); }
                else
                {
                    // -on czeka na -off (rog, pas gorny, tekst, pergamin srodka); przepelnienie - najstarszy wpis wylatuje (zalegly alarm [a])
                    _pixOn299[k] = r;
                    _pixOnOrder299.Remove(k);
                    _pixOnOrder299.Add(k);
                    while (_pixOnOrder299.Count > 64) PixOnFlush299(_pixOnOrder299[0], "przepelnienie kolejki par");
                }
            }
            line = "KONTROLA " + k + ": srodek " + Pct299(r.Center) + " rgb(" + r.R + "," + r.G + "," + r.B + ")" + (r.DarkBg ? " ciemne tlo" : "")
                   + ", gora 0-16 " + r.Top.ToString("0.000", Inv) + " / 0-60 " + r.Top60.ToString("0.000", Inv) + ", ReShade " + (r.Reshade ? "TAK" : "NIE")
                   + (r.TextStroke >= 0 ? ", tekst: kreski " + (r.TextStroke * 100).ToString("0.00", Inv) + "% ciemne " + Pct299(r.TextDark) : "")
                   + " (" + r.W + "x" + r.H + ")" + (alarms.Count > 0 ? " - ALARMOW " + alarms.Count : "") + (notes.Count > 0 ? "; uwagi: " + string.Join("; ", notes.ToArray()) : "");
            Log.Info(P299 + line + ".");
            foreach (var a in alarms) PixAlarm299(k, a);
            PixReport299(k + "\t" + Pct299(r.Center) + "\trgb(" + r.R + "," + r.G + "," + r.B + ")\t" + r.Top.ToString("0.000", Inv) + "/" + r.Top60.ToString("0.000", Inv) + "\t" + (r.Reshade ? "ReShade" : "-")
                         + "\t" + (r.TextStroke >= 0 ? (r.TextStroke * 100).ToString("0.00", Inv) + "%" : "-") + "\t" + (alarms.Count > 0 ? "ALARM " + string.Join(" | ", alarms.ToArray()) : "ok")
                         + (notes.Count > 0 ? "\tuwagi: " + string.Join(" | ", notes.ToArray()) : "") + (pairKind != null ? "\tpara " + pairKind : ""));
        }

        /// <summary>299r4 recenzja (3): kolor pergaminu (cieply jasny: r &gt;= 150, r &gt;= g &gt;= b, r - b &gt;= 40) - duzy plaski srodek to zwykla strona.</summary>
        private static bool PixParch299(int r, int g, int b) { return r >= 150 && r >= g && g >= b && r - b >= 40; }

        private static void PixOnDrop299(string k) { _pixOn299.Remove(k); _pixOnOrder299.Remove(k); }

        /// <summary>-on bez pary -off (przepelnienie albo koniec biegu): srodek pergaminem &gt; 60% bez porownania z gra - alarm [a].</summary>
        private static void PixOnFlush299(string k, string why)
        {
            PixRes299 on;
            if (_pixOn299.TryGetValue(k, out on) && on.PendA)
                PixAlarm299(k, "[a] srodek ekranu " + Pct299(on.Center) + " jednym kolorem rgb(" + on.R + "," + on.G + "," + on.B + ") (> 60%) - pergamin bez pary -off (" + why + ")");
            PixOnDrop299(k);
        }

        /// <summary>Koniec etapu: -on bez -off starsze niz 60 s - zalegle alarmy [a] (widoki bez pary -off: NoOff, Off299 wylaczone).</summary>
        private static void PixOnFlushOld299(string why)
        {
            long now = Ms299();
            foreach (var k in new List<string>(_pixOnOrder299))
            {
                PixRes299 on;
                if (_pixOn299.TryGetValue(k, out on) && now - on.At > 60000) PixOnFlush299(k, why);
            }
        }

        /// <summary>Alarmy pary -on / -off: (a) pergamin srodka o 15 pp ponad gre, (b) pas 0-16 (liczby 0-60 w logu), (c) tresc wzgledem gry, (r) rog.</summary>
        private static void PixPair299(string bk, PixRes299 on, PixRes299 r)
        {
            var pa = new List<string>();
            if (on.PendA && on.Center - r.Center >= 0.15)
                pa.Add("[a] srodek ekranu " + Pct299(on.Center) + " jednym kolorem rgb(" + on.R + "," + on.G + "," + on.B + ") (> 60%), -off " + Pct299(r.Center) + " - o 15 pp i wiecej ponad gre");
            bool rs = on.Reshade || r.Reshade;
            double tOn = rs ? on.TopNoLeft : on.Top, tOff = rs ? r.TopNoLeft : r.Top;
            double sOn = rs ? on.Top60NoLeft : on.Top60, sOff = rs ? r.Top60NoLeft : r.Top60;
            if (tOn > tOff * 2 + 0.01) pa.Add("[b] pas y 0-16: krawedzi " + tOn.ToString("0.000", Inv) + ", -off " + tOff.ToString("0.000", Inv) + " (pas 0-60: " + sOn.ToString("0.000", Inv) + " / " + sOff.ToString("0.000", Inv) + ") - tekst/rama ucieta u gory");
            double cd = PixCorner299(on, r);
            if (cd > 20 && on.Reshade != r.Reshade) pa.Add("[r] lewy gorny rog rozny od -off (" + cd.ToString("0", Inv) + ") - napis ReShade tylko na " + (on.Reshade ? "-on" : "-off"));
            if (on.TextStroke >= 0 && r.TextStroke > 0 && on.TextStroke < r.TextStroke * PixStrokeOff299)
                pa.Add("[c] tresc: kresek tekstu " + (on.TextStroke * 100).ToString("0.00", Inv) + "%, -off " + (r.TextStroke * 100).ToString("0.00", Inv) + "% - mniej tresci niz w grze");
            foreach (var a in pa) PixAlarm299(bk, a);
            if (pa.Count == 0) Log.Info(P299 + "KONTROLA para " + bk + " / -off: bez alarmow (srodek " + Pct299(on.Center) + " / " + Pct299(r.Center) + ", gora 0-16 " + tOn.ToString("0.000", Inv) + " / " + tOff.ToString("0.000", Inv)
                                         + ", 0-60 " + sOn.ToString("0.000", Inv) + " / " + sOff.ToString("0.000", Inv) + ", rog " + cd.ToString("0", Inv) + ").");
        }

        private static double PixCorner299(PixRes299 a, PixRes299 b)
        {
            if (a.Corner == null || b.Corner == null || a.CornerW != b.CornerW || a.CornerH != b.CornerH) return -1;
            long s = 0;
            for (int i = 0; i < a.Corner.Length; i++) s += Math.Abs(a.Corner[i] - b.Corner[i]);
            return a.Corner.Length > 0 ? (double)s / a.Corner.Length : -1;
        }

        private static void PixAlarm299(string kind, string text)
        {
            string a = kind + " " + text;
            _pixAlarmList299.Add(a);
            Log.Info(P299 + "KONTROLA ALARM " + a + ".");
            try
            {
                string dir = Path.Combine(Path.Combine(ShotDir(), "zdjecia"), "raport618");
                Directory.CreateDirectory(dir);
                var sb = new StringBuilder();
                sb.Append("# Kontrola pikselowa zdjec 299 (R3-79/R3-84) - alarmy biegu ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", Inv))
                  .Append(" (zdjec ").Append(_pixShots299).Append(", alarmow ").Append(_pixAlarmList299.Count).Append(")\n");
                foreach (var x in _pixAlarmList299) sb.Append(x).Append('\n');
                File.WriteAllText(Path.Combine(dir, "kontrola-299-alarmy.txt"), sb.ToString());
            }
            catch (Exception e) { Stumble("PixAlarm299", e); }
        }

        private static void PixReport299(string line)
        {
            try
            {
                string dir = Path.Combine(Path.Combine(ShotDir(), "zdjecia"), "raport618");
                Directory.CreateDirectory(dir);
                string f = Path.Combine(dir, "kontrola-299.txt");
                string head = "";
                if (!_pixHeader299)
                {
                    _pixHeader299 = true;
                    head = "=== bieg " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", Inv) + " - zdjecie\tsrodek\tkolor\tgora 0-16\tReShade\tkreski tekstu\twynik ===\n";
                }
                File.AppendAllText(f, head + DateTime.Now.ToString("HH:mm:ss", Inv) + "\t" + line + "\n");
            }
            catch (Exception e) { Stumble("PixReport299", e); }
        }

        /// <summary>Podsumowanie kontroli do logu (koniec etapu widokow / gry).</summary>
        internal static void PixSummary299(string why)
        {
            RegSummary299(why);   // 299r5 (R4-87)
            if (_pixShots299 == 0) return;
            try { PixOnFlushOld299(why); } catch (Exception e) { Stumble("PixOnFlushOld299", e); }   // 299r4 recenzja (3): pergamin bez pary -off
            int pend;
            lock (_pixLock299) pend = _pixJobs299.Count + _pixDone299.Count + _pixBusy299;
            Log.Info(P299 + "KONTROLA PIKSELI (" + why + "): zdjec " + _pixShots299 + ", alarmow " + _pixAlarmList299.Count + (pend > 0 ? ", w kolejce " + pend : "")
                     + " - lista w CrashScribe\\zdjecia\\raport618\\kontrola-299-alarmy.txt, wszystkie w kontrola-299.txt.");
        }

        // ------------------------------------------------------------ 2. ReShade

        /// <summary>Raz na proces: ReShade w katalogu gry i jego ReShade.ini (tylko odczyt). Pusty plik / bez TutorialProgress = napis na kazdym zdjeciu.</summary>
        private static void ReshadeIniCheck299()
        {
            if (_reshadeIniChecked299) return;
            _reshadeIniChecked299 = true;
            try
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                if (string.IsNullOrEmpty(dir) || !File.Exists(Path.Combine(dir, "dxgi.dll"))) return;
                string ini = Path.Combine(dir, "ReShade.ini");
                string why = null;
                if (!File.Exists(ini)) why = "brak ReShade.ini";
                else
                {
                    var fi = new FileInfo(ini);
                    if (fi.Length == 0) why = "ReShade.ini ma 0 bajtow (wyzerowany " + fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm", Inv) + ")";
                    else if (File.ReadAllText(ini).IndexOf("TutorialProgress=4", StringComparison.OrdinalIgnoreCase) < 0) why = "ReShade.ini bez TutorialProgress=4";
                }
                if (why == null) { Log.Info(P299 + "ReShade: ReShade.ini w porzadku - napis ReShade tylko chwile po starcie (zdjecia od 15 s procesu)."); return; }
                _reshadeIniBad299 = true;
                var baks = new List<string>();
                foreach (var f in Directory.GetFiles(dir, "ReShade.ini.bak*")) baks.Add(Path.GetFileName(f) + " " + new FileInfo(f).Length + " B");
                Log.Info(P299 + "UWAGA ReShade (R3-84): " + why + " - ReShade pokazuje napis 'installed successfully / Press Home' STALE na gorze kazdego zdjecia (55 px)"
                         + " i nie laduje presetu. Poprawka recznie (autotest nie zmienia plikow gry): przywrocic ReShade.ini z kopii"
                         + (baks.Count > 0 ? " (" + string.Join(", ", baks.ToArray()) + ")" : "") + ". Kontrola pikselowa oznacza takie zdjecia alarmem [r].");
            }
            catch (Exception e) { Stumble("ReshadeIniCheck299", e); }
        }

        private static long _procStart299 = long.MinValue;

        /// <summary>false - zdjecie jeszcze nie: proces mlodszy niz 15 s (napis ReShade po starcie) albo napis wykryty na zdjeciu w ostatnich 12 s (przy dobrym ReShade.ini).
        /// 299r4 recenzja (1): czas z Ms299 (long) - bez przekrecenia po 12,4 doby pracy komputera.</summary>
        internal static bool ReshadeOk299()
        {
            try
            {
                long now = Ms299();
                if (_procStart299 == long.MinValue)
                {
                    double up = (DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMilliseconds;
                    _procStart299 = now - (long)Math.Max(0, Math.Min(up, 1e12));
                }
                if (now - _procStart299 < 15000) return false;
                if (!_reshadeIniBad299 && _reshadeSeenAt299 >= 0 && now - _reshadeSeenAt299 < 12000) return false;
            }
            catch { }
            return true;
        }

        // ------------------------------------------------------------ 3. powiadomienia mapy

        private static Widget _notif299;
        private static bool _notifHidden299;
        private static int _notifAt299;
        internal static bool NoticeShow299;   // widok kampania-powiadomienie - kolumna zostaje

        /// <summary>Co klatke z AppTick: kolumna powiadomien mapy ukryta w trakcie lancucha zdjec (raz na 1 s szukana), po nim z powrotem.</summary>
        private static void NoticeFrame299()
        {
            bool want;
            try { want = _want == 1 && !_shotDone && _shotStage > 0 && !NoticeShow299 && Campaign.Current != null && TaleWorlds.MountAndBlade.Mission.Current == null; }
            catch { want = false; }
            if (!want) { NoticesBack299(); return; }
            int now = Environment.TickCount;
            if (_notifHidden299 && _notif299 != null && _notif299.ConnectedToRoot && !_notif299.IsVisible) return;
            if (unchecked(now - _notifAt299) < 1000) return;
            _notifAt299 = now;
            try
            {
                if (!(ScreenManager.TopScreen is SandBox.View.Map.MapScreen)) return;
                foreach (var root in Roots299())
                {
                    var w = FindId299(root, "Notifications");
                    if (w == null || !w.IsVisible) continue;
                    w.IsVisible = false;
                    if (!_notifHidden299) Log.Info(P299 + "kolumna powiadomien mapy ukryta na czas zdjec (R3-81).");
                    _notif299 = w; _notifHidden299 = true;
                    return;
                }
            }
            catch (Exception e) { Stumble("NoticeFrame299", e); }
        }

        internal static void NoticesBack299()
        {
            if (!_notifHidden299) return;
            _notifHidden299 = false;
            try { if (_notif299 != null) _notif299.IsVisible = true; } catch { }
            _notif299 = null;
        }

        // ------------------------------------------------------------ 4. dymki: alfa i czekanie na pelna alfe

        private static Type _tipView299;

        /// <summary>Alfa widocznego dymka gry 0..1 (animacja wejscia TooltipWidget: _animationState / _animationProgress); -1 - brak dymka.</summary>
        internal static float TipAlpha299()
        {
            try
            {
                if (_tipView299 == null) _tipView299 = RType299("TaleWorlds.MountAndBlade.GauntletUI.GauntletInformationView");
                var cur = _tipView299 != null ? RGet299(_tipView299, "_current") : null;
                var layer = cur != null ? RGet299(cur, "_layerAsGauntletLayer") as TaleWorlds.Engine.GauntletUI.GauntletLayer : null;
                var root = layer != null && layer.UIContext != null ? layer.UIContext.Root : null;
                return TipAlphaIn299(root, 1f, 0);
            }
            catch { return -1f; }
        }

        private static float TipAlphaIn299(Widget w, float alpha, int depth)
        {
            if (w == null || !w.IsVisible || depth > 30) return -1f;
            float a = alpha * w.AlphaFactor;
            float best = -1f;
            string n = w.GetType().Name;
            if ((n.IndexOf("Tooltip", StringComparison.Ordinal) >= 0 || n.IndexOf("Hint", StringComparison.Ordinal) >= 0) && (w.Right - w.Left) > 8f && (w.Bottom - w.Top) > 8f)
            {
                float own = a;
                var st = RGet299(w, "_animationState");
                if (st != null && st.ToString() != "Finished")
                {
                    object pr = RGet299(w, "_animationProgress");
                    own = Math.Min(own, pr is float ? (float)pr : 0f);
                }
                best = own;
            }
            for (int i = 0; i < w.ChildCount; i++) best = Math.Max(best, TipAlphaIn299(w.GetChild(i), a, depth + 1));
            return best;
        }

        /// <summary>Czekanie na dymek w pelnej alfie od 500 ms; pokazanie ponowne tylko, gdy dymka nie ma od 0,7 s (najwyzej 4 razy). 1 - zdjecie, 0 - czekaj, -1 - porazka (6 s).</summary>
        private sealed class TipWait299
        {
            private int _start, _full = -1, _shown;
            private int _shows;
            internal string Note = "";

            internal void Reset() { _start = 0; _full = -1; _shows = 0; Note = ""; }

            internal int Step(Action show)
            {
                int now = Environment.TickCount;
                if (_start == 0) { _start = now; _shown = now; }
                float a = TipAlpha299();
                bool act = false;
                try { act = InformationManager.GetIsAnyTooltipActive(); } catch { }
                if (a >= 0.98f)
                {
                    if (_full < 0) _full = now;
                    if (unchecked(now - _full) >= 500) { Note = "dymek w pelnej alfie od " + unchecked(now - _full) + " ms, pokazan ponownych " + _shows; return 1; }
                    return 0;
                }
                _full = -1;
                if (a < 0f && !act && unchecked(now - _shown) > 700 && _shows < 4 && show != null) { show(); _shows++; _shown = now; }
                if (unchecked(now - _start) > 6000)
                {
                    Note = "dymek nie stanal w pelnej alfie przez 6 s (alfa " + (a < 0 ? "brak dymka" : a.ToString("0.00", Inv)) + ", aktywny " + (act ? "TAK" : "NIE") + ", pokazan ponownych " + _shows + ")";
                    return -1;
                }
                return 0;
            }
        }

        // ------------------------------------------------------------ 5. kursor w neutralnym miejscu

        private static string _calmKey299;
        private static long _calmAt299, _calmTipOff299 = -1;
        private static int _calmSpot299, _calmTipSeen299;

        /// <summary>Kursor w punkcie i (0 lewy gorny rog, potem inne rogi i srodki krawedzi) - pod kursorem bez dymka osady / druzyny.</summary>
        internal static void MouseSpot299(int i)
        {
            try
            {
                var r = TaleWorlds.InputSystem.Input.Resolution;
                if (r.x <= 10f || r.y <= 10f) return;
                int w = (int)r.x, h = (int)r.y;
                int[][] p = { new[] { 1, 1 }, new[] { w - 2, 1 }, new[] { w / 2, 1 }, new[] { 1, h / 2 }, new[] { w - 2, h / 2 }, new[] { w / 2, h - 2 } };
                var q = p[Math.Max(0, i) % p.Length];
                TaleWorlds.InputSystem.Input.SetMousePosition(q[0], q[1]);
            }
            catch (Exception e) { Stumble("MouseSpot299", e); }
            try { InformationManager.HideTooltip(); } catch { }
        }

        /// <summary>R3-80: bramka zdjec paska, dziennika i karty paska - kursor ukryty w neutralnym miejscu, dymek zgaszony od 400 ms
        /// (dymek wraca - nastepny punkt), komunikaty czyszczone (bez dziennika), ReShade. true - zdjecie teraz.</summary>
        internal static bool Calm299(string key, bool clearMsgs)
        {
            long now = Ms299();
            if (_calmKey299 != key)
            {
                _calmKey299 = key; _calmAt299 = now; _calmSpot299 = 0; _calmTipOff299 = -1; _calmTipSeen299 = 0; CalmSkip299 = null;
                MouseSpot299(0);
                CursorHide299();
                if (clearMsgs) ClearMsgs299();
                return false;
            }
            bool tip = false;
            try { tip = InformationManager.GetIsAnyTooltipActive(); } catch { }
            if (!tip) tip = TipAlpha299() > 0.02f;
            if (tip)
            {
                _calmTipOff299 = -1;
                try { InformationManager.HideTooltip(); } catch { }
                if (++_calmTipSeen299 >= 2 && _calmSpot299 < 6) { _calmSpot299++; _calmTipSeen299 = 0; MouseSpot299(_calmSpot299); }
            }
            else if (_calmTipOff299 < 0) _calmTipOff299 = now;
            if (clearMsgs) ClearMsgs299();
            bool rsOk = ReshadeOk299();
            string dirty = Dirty299(key, true);   // 299r5 (R4-83): menu Esc / Game Tips zamykane, zapis gry (Saving...) - czekamy do 10 s
            bool ok = !tip && _calmTipOff299 >= 0 && now - _calmTipOff299 >= 400 && now - _calmAt299 >= 300 && rsOk && dirty == null;
            // 5 s na spokoj (dymek); napis ReShade (start procesu / wykryty na zdjeciu) - do 15 s
            if (!ok && (now - _calmAt299 < 5000 || (!rsOk && now - _calmAt299 < 15000) || (dirty != null && now - _calmAt299 < 10000))) return false;
            if (!ok)
            {
                // 299r4 recenzja (8): bez "zdjecia mimo to" - wolajacy pomija zdjecie z linia BLAD (CalmSkip299)
                CalmSkip299 = "czysta klatka nie stanela w " + ((now - _calmAt299) / 1000) + " s (dymek " + (tip ? "TAK" : "NIE") + ", punkt kursora " + _calmSpot299 + (rsOk ? "" : ", napis ReShade") + (dirty != null ? ", " + dirty : "") + ")";
                Log.Info(P299 + "BLAD: zdjecie " + key + " POMINIETE - " + CalmSkip299 + ".");
                PixReport299(key + "\tBLAD\tPOMINIETE - " + CalmSkip299);
            }
            _calmKey299 = null;
            return true;
        }

        /// <summary>299r4 recenzja (8): po Calm299 == true - null: zdjecie teraz; inaczej powod pominiecia (bez zdjecia).</summary>
        internal static string CalmSkip299;

        // ------------------------------------------------------------ 6. kamera mapy i krotkie wstrzymania CrashScribe

        private static Vec3 _cam299;
        private static bool _camHas299;
        private static int _camAt299;

        /// <summary>true - kamera mapy stoi od ms (albo nie ma mapy na wierzchu). Wolane co krok przed zdjeciem pary -on/-off.</summary>
        internal static bool CamStill299(int ms = 600)
        {
            try
            {
                var map = ScreenManager.TopScreen as SandBox.View.Map.MapScreen;
                var cv = map != null ? map.MapCameraView : null;
                var c = cv != null ? cv.Camera : null;
                if (c == null) return true;
                var p = c.Position;
                int now = Environment.TickCount;
                if (!_camHas299 || p.Distance(_cam299) > 0.05f) { _cam299 = p; _camHas299 = true; _camAt299 = now; return false; }
                return unchecked(now - _camAt299) >= ms;
            }
            catch { return true; }
        }

        // 299r4 recenzja (1), (4): wstrzymania CrashScribe na zegarze Ms299 (long) - bez przekrecenia int po 12,4 doby; Attack z osobnym wpisem na
        // wlasciciela (gora623 - nakladka, menu622 - karta menu): zwolnienie jednego nie zwalnia drugiego; "od kiedy" zerowane, gdy wlasciciel
        // przestal wolac na dluzej niz 5 s (nowe spotkanie - nowy limit 30 s)
        private sealed class CsHoldOwner299 { public long Until, Since; }
        private static readonly Dictionary<string, CsHoldOwner299> _csAttack299 = new Dictionary<string, CsHoldOwner299>(StringComparer.Ordinal);
        private static long _csEscUntil299 = -1;
        private static bool _csUiPatched299, _csUiPatchFail299;

        private static bool CsAttackPrefix299()
        {
            long now = Ms299();
            foreach (var o in _csAttack299.Values) if (now < o.Until) return false;
            return true;
        }

        private static bool CsEscPrefix299() { return _csEscUntil299 < 0 || Ms299() >= _csEscUntil299; }

        private static bool CsUiPatch299()
        {
            if (_csUiPatched299) return true;
            if (_csUiPatchFail299) return false;
            try
            {
                Assembly cs = null;
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "CrashScribe") { cs = a; break; }
                if (cs == null) { _csUiPatchFail299 = true; return false; }
                var h = new Harmony("armoury.zdjecia299.crashscribe.ui");
                int n = 0;
                var bt = cs.GetType("CrashScribe.AutotestBattle", false);
                var m1 = bt != null ? bt.GetMethod("StepAttack", RF299) : null;
                if (m1 != null) { h.Patch(m1, prefix: new HarmonyMethod(typeof(StewardReport618).GetMethod(nameof(CsAttackPrefix299), BindingFlags.NonPublic | BindingFlags.Static))); n++; }
                var ut = cs.GetType("CrashScribe.AutotestUi", false);
                var m2 = ut != null ? ut.GetMethod("HandleMissionEscMenu", RF299) : null;
                if (m2 != null) { h.Patch(m2, prefix: new HarmonyMethod(typeof(StewardReport618).GetMethod(nameof(CsEscPrefix299), BindingFlags.NonPublic | BindingFlags.Static))); n++; }
                Log.Info(P299 + "CrashScribe: latki krotkiego wstrzymania - Attack w menu spotkania " + (m1 != null ? "TAK" : "NIE") + ", zamykanie menu Esc misji " + (m2 != null ? "TAK" : "NIE") + ".");
                if (n == 0) { _csUiPatchFail299 = true; return false; }
                _csUiPatched299 = true;
                return true;
            }
            catch (Exception e) { Stumble("CsUiPatch299", e); _csUiPatchFail299 = true; return false; }
        }

        /// <summary>R3-82: CrashScribe nie klika "Attack" w menu spotkania przez ms (para zdjec nakladki / karty spotkania w tym samym stanie).
        /// owner - kto wstrzymuje (zwolnienie tylko swojego wpisu); lacznie najwyzej 30 s od pierwszego wstrzymania wlasciciela.</summary>
        internal static void CsAttackHold299(string owner, int ms)
        {
            long now = Ms299();
            CsHoldOwner299 o;
            if (!_csAttack299.TryGetValue(owner, out o)) o = null;
            if (o != null && now < o.Until) return;   // trwa - bez przedluzania
            if (o != null && now - o.Until > 5000) o.Since = 0;   // wygaslo dawno - nowe spotkanie, nowy limit
            // zdjecie, ktore nie wychodzi, nie zatrzymuje biegu CrashScribe dluzej niz 30 s
            if (o != null && o.Since != 0 && now - o.Since > 30000) return;
            if (!CsUiPatch299()) return;
            if (o == null) { o = new CsHoldOwner299(); _csAttack299[owner] = o; }
            if (o.Since == 0) o.Since = now;
            o.Until = now + Math.Min(ms, 15000);
        }

        internal static void CsAttackFree299(string owner) { _csAttack299.Remove(owner); }

        internal static void CsAttackFreeAll299() { _csAttack299.Clear(); }

        /// <summary>R3-83: CrashScribe nie zamyka menu Esc misji przez ms (czekanie do 5 s na 3 przyciski).</summary>
        internal static void CsEscHold299(int ms)
        {
            if (!CsUiPatch299()) return;
            _csEscUntil299 = Ms299() + Math.Min(ms, 10000);
        }

        internal static void CsEscFree299() { _csEscUntil299 = -1; }

        // 299r4 recenzja (7): zatrzymanie czasu na pare -on/-off z zapamietanym trybem - wlasciciele (gora623, menu622); po ostatnim tryb wraca
        // (tylko gdy czas nadal stoi - zmiany gry / CrashScribe w trakcie zostaja); zapas: 20 s bez odswiezenia - powrot (CleanFrame299)
        private static readonly Dictionary<string, long> _pairFreeze299 = new Dictionary<string, long>(StringComparer.Ordinal);
        private static CampaignTimeControlMode _pairMode299;
        private static bool _pairModeHas299;

        /// <summary>R3-82: przed zdjeciem -on pary - czas kampanii STOP (bez ruchu druzyn i kamery za druzyna). owner null - widoki 299
        /// (CrashScribe juz wstrzymany, czas i tak STOP - bez powrotu trybu).</summary>
        internal static void PairFreeze299(string owner = null)
        {
            if (TaleWorlds.MountAndBlade.Mission.Current != null || Campaign.Current == null) return;
            if (owner != null)
            {
                try
                {
                    var c = Campaign.Current;
                    if (_pairFreeze299.Count == 0 && !_pairModeHas299 && c.TimeControlMode != CampaignTimeControlMode.Stop) { _pairMode299 = c.TimeControlMode; _pairModeHas299 = true; }
                }
                catch { }
                _pairFreeze299[owner] = Ms299();
            }
            StopTime299();
        }

        /// <summary>Koniec pary wlasciciela - po ostatnim tryb czasu sprzed zatrzymania z powrotem.</summary>
        internal static void PairThaw299(string owner)
        {
            if (owner == null || !_pairFreeze299.Remove(owner) || _pairFreeze299.Count > 0) return;
            PairThawAll299("para " + owner + " za nami");
        }

        private static void PairThawAll299(string why)
        {
            _pairFreeze299.Clear();
            if (!_pairModeHas299) return;
            _pairModeHas299 = false;
            try
            {
                var c = Campaign.Current;
                if (c == null || TaleWorlds.MountAndBlade.Mission.Current != null || _cs299Held) return;   // widoki 299 trzymaja czas STOP same
                if (c.TimeControlMode == CampaignTimeControlMode.Stop && !c.TimeControlModeLock)
                {
                    c.TimeControlMode = _pairMode299;
                    Log.Info(P299 + "czas kampanii z powrotem " + _pairMode299 + " (" + why + ").");
                }
            }
            catch (Exception e) { Stumble("PairThawAll299", e); }
        }

        /// <summary>Z CleanFrame299: wlasciciel zatrzymania nie odswiezal go od 20 s (para porzucona bez konca) - tryb czasu z powrotem.</summary>
        private static void PairFreezeFrame299()
        {
            if (_pairFreeze299.Count == 0) return;
            long now = Ms299();
            foreach (var t in _pairFreeze299.Values) if (now - t < 20000) return;
            PairThawAll299("20 s bez pary");
        }
    }
}
