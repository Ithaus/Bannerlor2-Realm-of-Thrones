using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 299r1 - OSLONY ZDJEC "KAZDY WIDOK" (krytyka A1/C1: widoki nie te, kursor i dymki, komunikaty na zdjeciach, zawieszenie na widoku):
    ///  1. ZAWIESZENIE: przed kazdym widokiem / krokiem plik CrashScribe\armoury-zdjecia299-widok.txt = "START|nazwa|czas", po nim "OK|nazwa|czas".
    ///     Start nastepnego procesu: zostal START i w CrashScribe jest hang-*.log albo crash*.log z czasem po starcie widoku - nazwa trafia do
    ///     CrashScribe\armoury-zdjecia299-pomijane.txt (nazwa TAB powod) i ten widok jest odtad POMINIETY z powodem (plik czyta skrypt i czlowiek;
    ///     usuniecie linii = widok znow probowany). START bez pliku zawieszenia (bieg zabity limitem, recznie) - tylko linia w logu, bez pomijania.
    ///  2. CRASHSCRIBE NA CZAS WIDOKOW KAMPANII: autotest CrashScribe w etapie Settle/Run sam prowadzi gre (bieg A 26.11: w trakcie zdjec osadzil druzyne
    ///     w The Eyrie z czekaniem x4 - widoki mapy mialy menu miasta i dymek osady pod spodem; "odblokowanie" konczylo rozmowe na mapie po 1 s).
    ///     Na czas etapow 240-247 etap CrashScribe (Autotest.Now) jest odbiciem ustawiany na Off (Tick nic nie robi poza zamykaniem okien i limitem
    ///     czasu), a na koniec wraca przez Autotest.Go(etap, teraz) - zegar etapu od nowa, bez falszywego "STOI" i "osadzanie 600 s".
    ///  3. KURSOR: przed otwarciem widoku i przed kazdym dodatkiem kursor na prawy brzeg ekranu (40% wysokosci) i zgaszony dymek - dymki nie zaslaniaja.
    ///  4. KOMUNIKATY: przed widokiem i w trakcie czekania na zdjecie InformationManager.ClearAllMessages (logi CrashScribe, RBM, UIExtenderEx, kampanii).
    /// Wszystko tylko pod flaga autotestu zdjec; wyglad gry nie jest zmieniany.
    /// </summary>
    internal static partial class StewardReport618
    {
        private const string Hang299File = "armoury-zdjecia299-widok.txt";
        private const string Skip299File = "armoury-zdjecia299-pomijane.txt";
        private static Dictionary<string, string> _hang299Skip;   // nazwa -> powod (raz na proces)
        private static string _hang299Cur;

        /// <summary>Raz na proces: wynik poprzedniego biegu (znacznik START + plik zawieszenia) i lista pomijanych.</summary>
        private static void HangLoad299()
        {
            if (_hang299Skip != null) return;
            _hang299Skip = new Dictionary<string, string>(StringComparer.Ordinal);
            string dir = ShotDir();
            try
            {
                string mark = Path.Combine(dir, Hang299File);
                if (File.Exists(mark))
                {
                    string[] p = (File.ReadAllText(mark) ?? "").Trim().Split('|');
                    if (p.Length >= 3 && p[0] == "START")
                    {
                        DateTime at;
                        if (!DateTime.TryParseExact(p[2], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out at)) at = File.GetLastWriteTime(mark);
                        string proof = HangProof299(dir, at);
                        if (proof != null)
                        {
                            string why = "gra zawisla albo padla na tym widoku w biegu " + p[2] + " (" + proof + ")";
                            File.AppendAllText(Path.Combine(dir, Skip299File), p[1] + "\t" + why + Environment.NewLine);
                            Log.Info(P299 + "ZAWIESZENIE w poprzednim biegu na " + p[1] + " (" + proof + ") - dopisane do " + Skip299File + ", odtad POMINIETE.");
                        }
                        else Log.Info(P299 + "poprzedni bieg skonczyl sie w trakcie " + p[1] + " (" + p[2] + "), ale bez hang-*.log / crash*.log - nie pomijam (limit czasu albo wyjscie).");
                    }
                    File.Delete(mark);
                }
            }
            catch (Exception e) { Stumble("HangLoad299 znacznik", e); }
            try
            {
                string f = Path.Combine(dir, Skip299File);
                if (File.Exists(f))
                    foreach (var line in File.ReadAllLines(f))
                    {
                        if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#", StringComparison.Ordinal)) continue;
                        int tab = line.IndexOf('\t');
                        string k = (tab > 0 ? line.Substring(0, tab) : line).Trim();
                        if (k.Length > 0) _hang299Skip[k] = tab > 0 ? line.Substring(tab + 1).Trim() : "zawieszenie w poprzednim biegu";
                    }
                if (_hang299Skip.Count > 0) Log.Info(P299 + "widoki pomijane po zawieszeniu (" + Skip299File + "): " + string.Join(", ", new List<string>(_hang299Skip.Keys).ToArray()) + ".");
            }
            catch (Exception e) { Stumble("HangLoad299 lista", e); }
        }

        /// <summary>Plik zawieszenia albo wywrotki CrashScribe zapisany po starcie widoku (do 15 min) - nazwa pliku; null - brak.</summary>
        private static string HangProof299(string dir, DateTime at)
        {
            foreach (var pat in new[] { "hang-*.log", "crash*.log" })
            {
                string[] fs;
                try { fs = Directory.GetFiles(dir, pat); } catch { continue; }
                foreach (var f in fs)
                {
                    DateTime w;
                    try { w = File.GetLastWriteTime(f); } catch { continue; }
                    if (w >= at.AddSeconds(-2) && w <= at.AddMinutes(15)) return Path.GetFileName(f);
                }
            }
            return null;
        }

        /// <summary>Powod pominiecia widoku z listy zawieszen; null - widok do zrobienia.</summary>
        internal static string HangSkip299(string kind)
        {
            HangLoad299();
            string why;
            return kind != null && _hang299Skip.TryGetValue(kind, out why) ? why : null;
        }

        /// <summary>Widok / krok zaczety - znacznik START (zostaje, jesli gra zawisnie).</summary>
        internal static void HangStart299(string kind)
        {
            _hang299Cur = kind;
            HangWrite299("START|" + kind + "|" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        }

        /// <summary>Widok / krok skonczony (zdjecie, pominiecie albo zamkniecie) - znacznik OK.</summary>
        internal static void HangDone299()
        {
            if (_hang299Cur == null) return;
            HangWrite299("OK|" + _hang299Cur + "|" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            _hang299Cur = null;
        }

        private static void HangWrite299(string text)
        {
            try { File.WriteAllText(Path.Combine(ShotDir(), Hang299File), text); }
            catch (Exception e) { Stumble("HangWrite299", e); }
        }

        // ------------------------------------------------------------ CrashScribe: etap Off na czas widokow kampanii

        private static object _cs299Old;     // etap CrashScribe sprzed wstrzymania (Autotest.Stage); null - nie wstrzymany
        private static FieldInfo _cs299Now;
        private static Type _cs299T;

        private static Type CsAutotest299()
        {
            if (_cs299T != null) return _cs299T;
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm.GetName().Name != "CrashScribe") continue;
                _cs299T = asm.GetType("CrashScribe.Autotest", false);
                break;
            }
            return _cs299T;
        }

        /// <summary>Etap CrashScribe (nazwa) albo null.</summary>
        internal static string CsStage299()
        {
            try
            {
                var t = CsAutotest299();
                var f = t != null ? t.GetField("Now", RF299) : null;
                var v = f != null ? f.GetValue(null) : null;
                return v != null ? v.ToString() : null;
            }
            catch { return null; }
        }

        internal static bool CsHeld299 { get { return _cs299Old != null; } }

        /// <summary>Wstrzymanie autotestu CrashScribe (tylko z etapu Settle albo Run - inne etapy: bitwa, zapis, wyjscie - bez zmian).</summary>
        private static void CsHold299()
        {
            if (_cs299Old != null) return;
            try
            {
                var t = CsAutotest299();
                _cs299Now = t != null ? t.GetField("Now", RF299) : null;
                if (_cs299Now == null) { Log.Info(P299 + "CrashScribe.Autotest.Now niedostepne - autotest CrashScribe dziala w trakcie widokow."); return; }
                var cur = _cs299Now.GetValue(null);
                string n = cur != null ? cur.ToString() : "?";
                if (n != "Settle" && n != "Run") { Log.Info(P299 + "etap CrashScribe " + n + " - bez wstrzymania."); return; }
                _cs299Old = cur;
                _cs299Now.SetValue(null, Enum.Parse(_cs299Now.FieldType, "Off"));
                Log.Info(P299 + "autotest CrashScribe WSTRZYMANY na czas widokow kampanii (etap " + n + " -> Off; limit czasu i zamykanie okien dzialaja).");
            }
            catch (Exception e) { Stumble("CsHold299", e); _cs299Old = null; }
        }

        /// <summary>Powrot etapu CrashScribe (Autotest.Go(etap, teraz, opis) - zegar etapu od nowa; zapas: samo pole Now).</summary>
        private static void CsRelease299(string why)
        {
            var old = _cs299Old;
            if (old == null) return;
            _cs299Old = null;
            try
            {
                var t = CsAutotest299();
                if (t == null || _cs299Now == null) return;
                // etap zmieniony w miedzyczasie przez CrashScribe (koniec biegu, limit) - nie cofamy
                var cur = _cs299Now.GetValue(null);
                if (cur == null || cur.ToString() != "Off") { Log.Info(P299 + "CrashScribe w etapie " + cur + " - bez powrotu do " + old + "."); return; }
                double now = 0;
                var clock = t.GetField("Clock", RF299);
                var sw = clock != null ? clock.GetValue(null) as System.Diagnostics.Stopwatch : null;
                if (sw != null) now = sw.Elapsed.TotalSeconds;
                var go = t.GetMethod("Go", RF299, null, new[] { _cs299Now.FieldType, typeof(double), typeof(string) }, null);
                if (go != null && sw != null) go.Invoke(null, new object[] { old, now, "Armoury: koniec widokow kampanii 299 (" + why + ") - powrot do etapu " + old });
                else _cs299Now.SetValue(null, old);
                foreach (var fn in new[] { "_lastMoveAt", "_lastAction", "_lastStallDiag" })
                {
                    var f = t.GetField(fn, RF299);
                    if (f != null && f.FieldType == typeof(double) && sw != null) f.SetValue(null, now);
                }
                Log.Info(P299 + "autotest CrashScribe wznowiony (etap " + old + ", " + why + ").");
            }
            catch (Exception e) { Stumble("CsRelease299", e); try { if (_cs299Now != null) _cs299Now.SetValue(null, old); } catch { } }
        }

        // ------------------------------------------------------------ kursor, dymki, komunikaty

        /// <summary>Kursor na prawy brzeg ekranu (poza panelami) i zgaszony dymek.</summary>
        internal static void MouseAway299()
        {
            try
            {
                var r = TaleWorlds.InputSystem.Input.Resolution;
                if (r.x > 10f && r.y > 10f) TaleWorlds.InputSystem.Input.SetMousePosition((int)r.x - 2, (int)(r.y * 0.4f));
            }
            catch (Exception e) { Stumble("MouseAway299", e); }
            try { InformationManager.HideTooltip(); } catch { }
        }

        /// <summary>Lista komunikatow (logi modow i kampanii) wyczyszczona przed zdjeciem.</summary>
        internal static void ClearMsgs299()
        {
            try { InformationManager.ClearAllMessages(); } catch (Exception e) { Stumble("ClearMsgs299", e); }
        }

        /// <summary>ViewModel ekranu na wierzchu: pole/wlasciwosc _dataSource albo DataSource (ekran krolestwa gry ma DataSource).</summary>
        internal static ViewModel ScreenVm299()
        {
            var scr = ScreenManager.TopScreen;
            if (scr == null) return null;
            return (RGet299(scr, "_dataSource") ?? RGet299(scr, "DataSource") ?? RGet299(scr, "_dataSource1")) as ViewModel;
        }

        /// <summary>Wlasciwosc bool ViewModelu (takze mixinu UIExtenderEx - GetPropertyValue widzi wlasciwosci mixinu): true / false;
        /// null - brak VM albo wlasciwosci nie widac (wtedy warunek nie blokuje zdjecia - zostaje czas i klatki jak dotad).</summary>
        internal static bool? VmFlag299(ViewModel vm, string prop)
        {
            if (vm == null) return false;
            try { var v = vm.GetPropertyValue(prop); return v is bool b ? b : (bool?)null; } catch { return null; }
        }
    }
}
