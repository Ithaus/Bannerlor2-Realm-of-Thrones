using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 299r1 - OSLONY ZDJEC "KAZDY WIDOK" (krytyka A1/C1: widoki nie te, kursor i dymki, komunikaty na zdjeciach, zawieszenie na widoku):
    ///  1. ZAWIESZENIE: przed kazdym widokiem / krokiem plik CrashScribe\armoury-zdjecia299-widok.txt = "START|nazwa|czas", po nim "OK|nazwa|czas".
    ///     Start nastepnego procesu: zostal START i w CrashScribe jest hang-*.log albo crash*.log z czasem po starcie widoku - nazwa trafia do
    ///     CrashScribe\armoury-zdjecia299-pomijane.txt (nazwa TAB powod TAB data) i ten widok jest POMINIETY z powodem przez 24 h od daty (potem
    ///     jedna proba od nowa - zawieszenie z innej przyczyny nie wylacza widoku na zawsze; linia bez daty = recznie, na stale; usuniecie linii =
    ///     widok znow probowany). START bez pliku zawieszenia (bieg zabity limitem, recznie) - tylko linia w logu, bez pomijania.
    ///  2. CRASHSCRIBE NA CZAS WIDOKOW KAMPANII: autotest CrashScribe w etapie Settle/Run sam prowadzi gre (bieg A 26.11: w trakcie zdjec osadzil druzyne
    ///     w The Eyrie z czekaniem x4 - widoki mapy mialy menu miasta i dymek osady pod spodem; "odblokowanie" konczylo rozmowe na mapie po 1 s).
    ///     Na czas etapow 240-247 kroki StepRun/StepSettle CrashScribe sa pomijane latka Harmony (etap zostaje - te same odpowiedzi okienek),
    ///     druzyna wychodzi z osady osadzonej przez CrashScribe, czas STOP; na koniec zerowanie jak PhotosOver CrashScribe (miasto od nowa, doba niepelna).
    ///  3. KURSOR: przed otwarciem widoku, przed kazdym dodatkiem i tuz przed zdjeciem kursor w lewy gorny rog (1,1) i zgaszony dymek.
    ///  4. KOMUNIKATY: InformationManager.ClearAllMessages, gdy widok gotowy, a zdjecie w nastepnym kroku (Prime299).
    /// Wszystko tylko pod flaga autotestu zdjec; wyglad gry nie jest zmieniany.
    /// </summary>
    internal static partial class StewardReport618
    {
        private const string Hang299File = "armoury-zdjecia299-widok.txt";
        private const string Skip299File = "armoury-zdjecia299-pomijane.txt";
        private static Dictionary<string, string> _hang299Skip;   // nazwa -> powod (raz na proces)
        private static string _hang299Cur;
        private const int Skip299Hours = 24;   // wpis zawieszenia wazny dobe (recenzja 299r1 pkt 13)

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
                            File.AppendAllText(Path.Combine(dir, Skip299File), p[1] + "\t" + why + "\t" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + Environment.NewLine);
                            Log.Info(P299 + "ZAWIESZENIE w poprzednim biegu na " + p[1] + " (" + proof + ") - dopisane do " + Skip299File + ", POMINIETE przez " + Skip299Hours + " h.");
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
                var old = new List<string>();
                if (File.Exists(f))
                    foreach (var line in File.ReadAllLines(f))
                    {
                        if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#", StringComparison.Ordinal)) continue;
                        string[] c = line.Split('\t');
                        string k = c[0].Trim();
                        if (k.Length == 0) continue;
                        DateTime added;
                        if (c.Length >= 3 && DateTime.TryParseExact(c[2].Trim(), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out added)
                            && DateTime.Now - added > TimeSpan.FromHours(Skip299Hours))
                        {
                            _hang299Skip.Remove(k);   // starszy wpis tego samego widoku wygasl - liczy sie najnowszy
                            if (old.IndexOf(k) < 0) old.Add(k);
                            continue;
                        }
                        old.Remove(k);
                        _hang299Skip[k] = c.Length >= 2 && c[1].Trim().Length > 0 ? c[1].Trim() : "zawieszenie w poprzednim biegu";
                    }
                old.RemoveAll(x => _hang299Skip.ContainsKey(x));
                if (old.Count > 0) Log.Info(P299 + "wpisy zawieszen starsze niz " + Skip299Hours + " h (" + Skip299File + ") - widoki probowane znow: " + string.Join(", ", old.ToArray()) + ".");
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

        /// <summary>Znacznik OK tylko, gdy biezacy START ma ten przedrostek (koniec misji nie kasuje znacznika widoku kampanii).</summary>
        internal static void HangDoneIf299(string prefix)
        {
            if (_hang299Cur != null && prefix != null && _hang299Cur.StartsWith(prefix, StringComparison.Ordinal)) HangDone299();
        }

        private static void HangWrite299(string text)
        {
            try { File.WriteAllText(Path.Combine(ShotDir(), Hang299File), text); }
            catch (Exception e) { Stumble("HangWrite299", e); }
        }

        // ------------------------------------------------------------ CrashScribe: kroki Settle/Run wstrzymane na czas widokow kampanii

        // 299r1 recenzja: etap CrashScribe ZOSTAJE (Settle/Run) - PreferDecline dalej true, okienka dostaja te same odpowiedzi co w biegu;
        // latka Harmony (prefiks) na Autotest.StepRun / StepSettle zwraca false, gdy wstrzymane (duze metody - bez ryzyka wklejenia przez JIT,
        // w przeciwienstwie do malego gettera PreferDecline). Limit czasu i zamykanie okien (Tick -> AutotestUi.Handle) dzialaja jak dotad.
        private static bool _cs299Held, _cs299Patched, _cs299PatchFail;
        private static string _cs299Stage;    // etap z chwili wstrzymania (do logu)
        private static string _cs299Said;     // ostatnia linia "bez wstrzymania" - raz, nie przy kazdym widoku
        private static int _cs299LeaveTries;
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

        internal static bool CsHeld299 { get { return _cs299Held; } }

        /// <summary>Prefiks Harmony na CrashScribe.Autotest.StepRun / StepSettle: false = krok pominiety (wstrzymany na czas widokow 299).</summary>
        private static bool CsStepPrefix299() { return !_cs299Held; }

        private static bool CsPatch299(Type t)
        {
            if (_cs299Patched) return true;
            if (_cs299PatchFail) return false;
            try
            {
                var pre = new HarmonyMethod(typeof(StewardReport618).GetMethod(nameof(CsStepPrefix299), BindingFlags.NonPublic | BindingFlags.Static));
                var h = new Harmony("armoury.zdjecia299.crashscribe");
                int n = 0;
                foreach (var name in new[] { "StepRun", "StepSettle" })
                {
                    var m = t.GetMethod(name, RF299);
                    if (m == null) { Log.Info(P299 + "CrashScribe.Autotest." + name + " niedostepne."); continue; }
                    h.Patch(m, prefix: pre);
                    n++;
                }
                if (n == 0) { _cs299PatchFail = true; return false; }
                _cs299Patched = true;
                return true;
            }
            catch (Exception e) { Stumble("CsPatch299", e); _cs299PatchFail = true; return false; }
        }

        private static void CsSay299(string text)
        {
            if (text == _cs299Said) return;
            _cs299Said = text;
            Log.Info(P299 + text);
        }

        /// <summary>Wstrzymanie krokow autotestu CrashScribe (tylko etap Settle albo Run - bitwa, zapis, wyjscie bez zmian) i czas kampanii STOP.</summary>
        private static void CsHold299()
        {
            if (_cs299Held) return;
            try
            {
                var t = CsAutotest299();
                string n = CsStage299();
                if (t == null || n == null) { CsSay299("CrashScribe.Autotest niedostepne - autotest CrashScribe dziala w trakcie widokow."); return; }
                if (n != "Settle" && n != "Run") { CsSay299("etap CrashScribe " + n + " - bez wstrzymania."); return; }
                if (!CsPatch299(t)) { CsSay299("latka CrashScribe StepRun/StepSettle nieudana - autotest CrashScribe dziala w trakcie widokow."); return; }
                _cs299Held = true;
                _cs299Stage = n;
                _cs299Said = null;
                _cs299LeaveTries = 0;
                StopTime299();
                Log.Info(P299 + "autotest CrashScribe WSTRZYMANY na czas widokow kampanii (etap " + n + " zostaje, kroki Settle/Run pominiete; limit czasu, zamykanie okien i odpowiedzi okienek jak w biegu; czas STOP).");
            }
            catch (Exception e) { Stumble("CsHold299", e); _cs299Held = false; }
        }

        /// <summary>299r3 recenzja (R2-69 gora623p-spotkanie): krotkie wstrzymanie krokow CrashScribe na czas pary zdjec nakladki w menu spotkania
        /// (CrashScribe w etapie Run wychodzi ze spotkania, zanim bramka zdazy). true - wstrzymane przez wolajacego (zwolnic CsFreeShort299);
        /// false - juz wstrzymane przez widoki 299 albo nie da sie.</summary>
        internal static bool CsHoldShort299()
        {
            if (_cs299Held) return false;
            CsHold299();
            return _cs299Held;
        }

        /// <summary>Zwolnienie krotkiego wstrzymania - bez zerowania zegarow i osadzenia (para zdjec trwa kilka sekund), czas zostaje jak jest.</summary>
        internal static void CsFreeShort299(string why)
        {
            if (!_cs299Held) return;
            _cs299Held = false;
            _cs299Said = null;
            Log.Info(P299 + "autotest CrashScribe wznowiony po krotkim wstrzymaniu (" + why + ").");
        }

        /// <summary>Powrot krokow CrashScribe. Jak CrashScribe.Autotest.PhotosOver: miasto do osadzenia od nowa (bez wpisu do BadTowns), zegary postoju
        /// i etapu od teraz, doba biezaca niepelna (bez zawyzonej sredniej s/dobe).</summary>
        private static void CsRelease299(string why)
        {
            if (!_cs299Held) return;
            _cs299Held = false;
            _cs299Said = null;
            try
            {
                var t = CsAutotest299();
                string cur = CsStage299();
                if (t == null) return;
                if (cur != "Settle" && cur != "Run") { Log.Info(P299 + "CrashScribe w etapie " + cur + " - kroki wznowione bez zerowania (" + why + ")."); return; }
                double now = 0;
                var clock = t.GetField("Clock", RF299);
                var sw = clock != null ? clock.GetValue(null) as System.Diagnostics.Stopwatch : null;
                if (sw != null) now = sw.Elapsed.TotalSeconds;
                CsSet299(t, "_placedTown", null);
                CsSet299(t, "_waitingLogged", false);
                CsSet299(t, "_lastAction", 0.0);
                CsSet299(t, "_placeTries", 0);
                CsSet299(t, "_partialNote", "niepelna - widoki Armoury 299 w trakcie doby");
                CsSet299(t, "_firstPartial", true);
                if (sw != null)
                {
                    foreach (var fn in new[] { "_lastMoveAt", "_lastStallDiag", "_lastDayAt", "_stageSince" }) CsSet299(t, fn, now);
                }
                try
                {
                    var c = Campaign.Current;
                    if (c != null)
                    {
                        CsSet299(t, "_stallTicks", c.CurrentTickCount);
                        CsSet299(t, "_lastTicks", CampaignTime.Now.ToMilliseconds);
                    }
                }
                catch { }
                Log.Info(P299 + "autotest CrashScribe wznowiony (etap " + cur + ", przed wstrzymaniem " + _cs299Stage + ", " + why + ").");
                CsTrimDays299(t);
            }
            catch (Exception e) { Stumble("CsRelease299", e); }
        }

        /// <summary>299r2 recenzja (3): widoki 299 zjadaja ok. 8 min biegu przy czasie STOP - bieg A konczyl sie "NIE DOTARL (miekki limit)" na dobie 942/960.
        /// Cel dob CrashScribe (Autotest.Days) skracany do tylu dob, ile zmiesci sie w pozostalym miekkim limicie (25 s na dobe jak skrypt biegu,
        /// zapas 180 s na zapis i wyjscie); najmniej 1 doba po widokach. Bez limitu albo gdy cel i tak sie miesci - bez zmian. Linia w logu.</summary>
        private static void CsTrimDays299(Type t)
        {
            try
            {
                float left = LimitLeft299();
                if (left >= float.MaxValue / 2) return;
                var fd = t.GetField("Days", RF299);
                var fl = t.GetField("_lastDay", RF299);
                if (fd == null || fl == null || fd.FieldType != typeof(int) || fl.FieldType != typeof(int)) { Log.Info(P299 + "cel dob CrashScribe bez zmian (brak pola Days/_lastDay)."); return; }
                int days = (int)fd.GetValue(null), last = (int)fl.GetValue(null);
                if (last < 0) return;
                int fit = Math.Max(1, (int)Math.Floor((left - 180f) / 25f));
                if (last + fit >= days) { Log.Info(P299 + "cel dob CrashScribe " + days + " miesci sie w limicie (doba " + last + ", zostalo " + (int)left + " s) - bez zmian."); return; }
                fd.SetValue(null, last + fit);
                Log.Info(P299 + "cel dob CrashScribe skrocony z " + days + " do " + (last + fit) + " (doba " + last + ", do miekkiego limitu " + (int)left
                         + " s, 25 s na dobe, zapas 180 s) - widoki 299 zjadly czas biegu; bieg konczy sie \"dotarl\" zamiast miekkiego limitu.");
            }
            catch (Exception e) { Stumble("CsTrimDays299", e); }
        }

        private static void CsSet299(Type t, string name, object v)
        {
            try
            {
                var f = t.GetField(name, RF299);
                if (f == null) return;
                if (v == null) { if (!f.FieldType.IsValueType) f.SetValue(null, null); return; }
                if (f.FieldType.IsInstanceOfType(v)) f.SetValue(null, v);
            }
            catch { }
        }

        private static void StopTime299()
        {
            try
            {
                var c = Campaign.Current;
                if (c != null && !c.TimeControlModeLock && c.TimeControlMode != CampaignTimeControlMode.Stop) c.TimeControlMode = CampaignTimeControlMode.Stop;
            }
            catch (Exception e) { Stumble("StopTime299", e); }
        }

        /// <summary>299r1 recenzja: druzyna w osadzie, ktorej nie wybral etap widokow (CrashScribe osadza ja w town_wait_menus z czasem x4) -
        /// koniec czekania, wyjazd jak "Leave", czas STOP. true - cos zrobione (nastepny krok za chwile); false - druzyna na mapie albo 4 proby za nami.</summary>
        private static bool LeaveForeign299()
        {
            var mp = MobileParty.MainParty;
            if (mp == null) return false;
            if (mp.CurrentSettlement == null && PlayerEncounter.Current == null) { _cs299LeaveTries = 0; return false; }
            if (mp.MapEvent != null || mp.SiegeEvent != null) return false;   // bitwa / oblezenie - nie przerywamy (widoki i tak czekaja na mape)
            if (++_cs299LeaveTries > 4)
            {
                if (_cs299LeaveTries == 5) Log.Info(P299 + "druzyna nie wychodzi z osady " + (mp.CurrentSettlement != null ? mp.CurrentSettlement.Name.ToString() : "-") + " (menu " + (Cur624() ?? "-") + ") - widoki mapy moga miec menu osady pod spodem.");
                return false;
            }
            try
            {
                StopTime299();
                var mc = Campaign.Current != null ? Campaign.Current.CurrentMenuContext : null;
                string id = Cur624();
                if (mc != null && mc.GameMenu != null && id != null && id.IndexOf("wait", StringComparison.Ordinal) >= 0) { try { mc.GameMenu.EndWait(); } catch { } }
                string where = mp.CurrentSettlement != null ? mp.CurrentSettlement.Name.ToString() : "spotkanie";
                if (PlayerEncounter.Current != null)
                {
                    if (mp.CurrentSettlement != null) PlayerEncounter.LeaveSettlement();
                    PlayerEncounter.Finish(true);
                }
                else if (mp.CurrentSettlement != null) PlayerEncounter.LeaveSettlement();
                _s624Entered = false;
                StopTime299();
                Log.Info(P299 + "wyjazd z osady " + where + " (menu " + (id ?? "-") + ", osadzona przez autotest CrashScribe) - widoki mapy bez menu osady, czas STOP.");
            }
            catch (Exception e) { Stumble("LeaveForeign299", e); }
            return true;
        }

        // ------------------------------------------------------------ kursor, dymki, komunikaty

        /// <summary>Kursor w lewy gorny rog ekranu (1,1) i zgaszony dymek. Recenzja 299r1: prawy brzeg na 40% wysokosci trafial w kolumne
        /// powiadomien mapy i w druzyny/osady; lewy gorny rog: na mapie skraj nieba/terenu bez tabliczek, na ekranach pelnych - ozdobna rama,
        /// okna BK i karty sa wysrodkowane. 299r3 recenzja (R2-70): lewy gorny rog lezy na gornym pasku (dymek paska) - teraz lewy brzeg na 55% wysokosci
        /// (pod gornym paskiem i nad dolnym, z dala od kolumny powiadomien po prawej; okna i karty wysrodkowane).</summary>
        internal static void MouseAway299()
        {
            try
            {
                var r = TaleWorlds.InputSystem.Input.Resolution;
                if (r.x > 10f && r.y > 10f) TaleWorlds.InputSystem.Input.SetMousePosition(1, (int)(r.y * 0.55f));
            }
            catch (Exception e) { Stumble("MouseAway299", e); }
            try { InformationManager.HideTooltip(); } catch { }
        }

        /// <summary>299r1 recenzja (8): przygotowanie zdjecia - komunikaty wyczyszczone, kursor w rogu, dymek zgaszony, a zdjecie w NASTEPNYM kroku.
        /// true - przygotowane wczesniej dla tego klucza (rob zdjecie teraz); false - wlasnie przygotowane (wolajacy wraca za 0,1 s).</summary>
        internal static bool Prime299(string key, bool mouse = true, bool quick = false, bool tips = false)
        {
            // 299r3 (R2-70): bramka czystej klatki (StewardReport618.Clean299.cs) - komunikaty, zwoje, dymki i portrety sprawdzane do skutku (zapas 3 s)
            return Clean299(key, mouse, quick, tips);
        }
        private static string _prime299;
        internal static bool KeepMsgs299;   // 299r5 (R4-84): na czas zdjecia listy zabitych (misja-zabici) bez czyszczenia komunikatow

        /// <summary>Lista komunikatow (logi modow i kampanii) wyczyszczona przed zdjeciem.</summary>
        internal static void ClearMsgs299()
        {
            if (KeepMsgs299) return;   // 299r5 (R4-84): zdjecie listy zabitych - wpisy zostaja
            try { InformationManager.ClearAllMessages(); } catch (Exception e) { Stumble("ClearMsgs299", e); }
            // 299r3 (R2-70): takze zwoj szybkiej informacji (poza zdjeciem samej szybkiej informacji)
            if (!KeepQuick299) { try { TaleWorlds.Core.MBInformationManager.ClearQuickInformations(); } catch { } }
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
