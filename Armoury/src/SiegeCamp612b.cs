using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace Armoury
{
    /// <summary>
    /// 612b (Jeff 17.11 o zmarlych na choroby obozu pod Sweetport przed poprawka 612: "i oddaj mi tych zabitych ludzi"). JEDNORAZOWY ZWROT, raz na kampanie
    /// (flaga w zapisie, klucz MCM CampSicknessRefund612b): zolnierze gracza zmarli na chorobe obozu 471b-2 w biezacym (ostatnim) oblezeniu wracaja do druzyny.
    /// SKAD LICZBA: 471b-2 trzyma licznik zmarlych ("razem N") tylko w pamieci sesji (SiegeCamp471.Acc, kasowany przy kazdym wczytaniu) i na caly oboz,
    /// nie na druzyne - zapis go nie ma. Dlatego:
    ///  (a) od tej wersji TRWALY licznik zgonow druzyny gracza z 471b-2 (osada oblezenia + liczba; zapis "arm_612b_refund"; nowe oblezenie gracza = licznik od nowa);
    ///  (b) zgony sprzed tej wersji - JEDNORAZOWY odczyt starszych plikow logu Armoury-*.log w folderze modulu (bez pliku biezacej sesji; najwyzej MaxFiles
    ///      plikow - tyle trzyma Log; pusty plik pomijany, nie przerywa - recenzja 612b): linie "Straty obozu (471b-2 doba)", odcinek osady z chirurgiem
    ///      "(imie bohatera gracza)" (Hero.MainHero.Name), "zmarli X" sumowane po DOBACH (ta sama doba w kilku plikach - wygrywa nowszy plik; "razem"
    ///      zeruje sie przy kazdym wczytaniu, wiec nie sumujemy "razem"), tylko doby <= doby pierwszego wczytania z ta wersja i tylko ostatni ciagly odcinek
    ///      dob (przerwa > 3 doby = inne oblezenie). Odczyt w watku tla (logi maja do ok. 180 MB na sesje - bez zaciecia mapy); wynik bierze godzina mapy.
    ///      Recenzja 612b: OSADA = osada ostatniej doby z logu z chirurgiem gracza; dopiero bez linii w logu licznik (a), na koncu oblezenie gracza teraz
    ///      (gracz pod innym zamkiem w chwili wgrania nie kasuje zmarlych spod Sweetport).
    ///      Recenzja 612b (ryzyko rotacji logow i autotestow na kopii kampanii): doby spisane z logu Jeffa Armoury-2026-11-16_23-26-01.log (castle_EW8,
    ///      chirurg Przemyslaw, doby 109432..109441, razem 8) sa dolna granica - wchodza tylko przy tym samym bohaterze i osadzie, doba z logu wygrywa,
    ///      gdy jest wieksza (log moze zniknac z rotacji 12 plikow albo zostac nadpisany przez bieg autotestu z innym losowaniem).
    ///      Ostatnia doba dalej niz 60 dob od dzis = inna kampania - bez zwrotu z logu.
    ///  N = (b) + (a) tej samej osady, najwyzej Cap (60). Linia logu "Zwrot zmarlych na chorobe obozu (612b)" z wyliczeniem.
    /// ZWROT: szeregowi do MemberRoster gracza jako zdrowi, typy proporcjonalnie do obecnego skladu (bez bohaterow, bez jencow; ranni licza sie do skladu)
    /// - podzial najwiekszych reszt (deterministyczny). Recenzja 612b: TYLKO DO LIMITU DRUZYNY gry (PartySizeLimitModel czynnego modelu wprost, jak 555b) -
    /// gra zdejmuje co dobe 25% nadwyzki ponad limit (DefaultPartyDesertionModel + DesertionCampaignBehavior, W4c odsyla do wsi), zwrot ponad limit
    /// rozplynalby sie. Reszta CZEKA w zapisie (liczba + osada) i dochodzi w kolejnych godzinach mapy, gdy w druzynie zwolni sie miejsce; flaga "zrobione"
    /// dopiero po oddaniu wszystkich. Ksiega ludzi (E4/7): wejscie z nazwana przyczyna FBack612b "powrot zmarlych na chorobe obozu (612b)",
    /// koszyk bez pochodzenia (zmarlych zdjeto przez FDiePlague z udzialami regionow, ktorych zapis nie trzyma - korekta nazwana, nie cicha).
    /// Kiedy: godziny mapy po wczytaniu (druzyna gracza poza bitwa). Nowa kampania (bez wczytania) - flaga od razu ustawiona, bez zwrotu.
    /// Klucz NIE - zwrot czeka (licznik (a) liczy dalej). Wyjatek = potkniecie; po MaxStumbles potknieciach flaga ustawiona (bez powtorek).
    /// </summary>
    internal static class SiegeCamp612b
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        internal const int Cap = 60, GapMax = 3, FarDays = 60, MaxFiles = 12, MaxStumbles = 3;
        private const string Tag = "Straty obozu (471b-2 doba)";

        // recenzja 612b: dolna granica z logu Jeffa Armoury-2026-11-16_23-26-01.log (zmarli po dobach 109432..109441, razem 8) - tylko ten bohater i ta osada
        private const string SeedSid = "castle_EW8", SeedHero = "Przemyslaw";
        private const int SeedDay0 = 109432;
        private static readonly int[] SeedDead = { 0, 1, 1, 0, 1, 1, 1, 1, 1, 1 };

        private static bool On { get { var s = Settings.Current; return s != null && s.CampSicknessRefund612b; } }

        private static bool _imported, _done, _waitNoted;
        private static int _sinceDay = -1, _mineCount, _stumbles, _pend = -1;   // _pend: -1 = N jeszcze nie policzone; >= 0 = ilu jeszcze do oddania
        private static string _mineSid, _pendSid;

        // odczyt logow w tle (jeden na sesje): 0 nie ruszony, 1 w toku, 2 gotowy
        private static int _scan;
        private static ScanResult _res;

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            try { Log.Error("SiegeCamp612b." + where + " (potkniecie " + _stumbles + ")", e); } catch { }
        }

        /// <summary>Z SiegeCamp471.Reset (konstruktor zachowania: nowa kampania i kazde wczytanie - przed Import).</summary>
        internal static void Reset()
        {
            _imported = false; _done = false; _waitNoted = false; _sinceDay = -1; _mineCount = 0; _mineSid = null; _stumbles = 0; _pend = -1; _pendSid = null;
            Volatile.Write(ref _scan, 0); _res = null;
        }

        /// <summary>Zapis "2|zrobione 0/1|doba pierwszego wczytania|osada licznika|licznik|do oddania (-1 nie policzone)|osada zwrotu".</summary>
        internal static string Export()
        {
            return "2|" + (_done ? "1" : "0") + "|" + _sinceDay.ToString(Inv) + "|" + (_mineSid ?? "") + "|" + _mineCount.ToString(Inv)
                   + "|" + _pend.ToString(Inv) + "|" + (_pendSid ?? "");
        }

        /// <summary>Wczytanie (zawsze przy wczytaniu; null = zapis sprzed 612b - zwrot do zrobienia, doba wersji ustawi SessionStart). Czyta "1|" (5 pol) i "2|" (7 pol).</summary>
        internal static void Import(string v)
        {
            _imported = true;
            try
            {
                if (string.IsNullOrEmpty(v)) return;
                var p = v.Split('|');
                if (p.Length < 5 || (p[0] != "1" && p[0] != "2")) return;
                _done = p[1] == "1";
                int d; if (int.TryParse(p[2], NumberStyles.Integer, Inv, out d)) _sinceDay = d;
                _mineSid = p[3].Length > 0 ? p[3] : null;
                int c; if (int.TryParse(p[4], NumberStyles.Integer, Inv, out c)) _mineCount = Math.Max(0, c);
                if (p[0] == "2" && p.Length >= 7)
                {
                    int q; if (int.TryParse(p[5], NumberStyles.Integer, Inv, out q)) _pend = Math.Max(-1, Math.Min(Cap, q));
                    _pendSid = p[6].Length > 0 ? p[6] : null;
                }
            }
            catch (Exception e) { Stumble("Import", e); }
        }

        /// <summary>Z SiegeCamp471.SessionStart (i z Hourly, gdy SessionStart nie doszedl): nowa kampania - bez zwrotu; pierwsze wczytanie z ta wersja - doba wersji.</summary>
        internal static void SessionStart()
        {
            try
            {
                int today = (int)CampaignTime.Now.ToDays;
                if (!_imported) { _done = true; if (_sinceDay < 0) _sinceDay = today; }
                else if (_sinceDay < 0) _sinceDay = today;
                Log.Info("Zwrot zmarlych na chorobe obozu (612b start): klucz Camp Sickness Refund 612b " + (On ? "TAK" : "NIE") + " | "
                         + (_done ? "zrobiony / nowa kampania - nic" : _pend >= 0 ? "czeka do oddania " + _pend + " (" + (_pendSid ?? "-") + ") - dochodza, gdy druzyna ma miejsce" : "do zrobienia w godzinach mapy")
                         + " | doba wersji " + _sinceDay + ", licznik od wersji: " + (_mineSid ?? "-") + " " + _mineCount + ".");
            }
            catch (Exception e) { Stumble("SessionStart", e); }
        }

        /// <summary>Z SiegeCamp471.One: zmarli druzyny gracza tej doby w oblezeniu osady st (licznik trwaly; nowa osada - od nowa).</summary>
        internal static void NoteMine(Settlement st, int k)
        {
            try
            {
                if (k <= 0 || st == null) return;
                if (_mineSid != st.StringId) { _mineSid = st.StringId; _mineCount = 0; }
                _mineCount += k;
            }
            catch (Exception e) { Stumble("NoteMine", e); }
        }

        /// <summary>Godzina mapy: policzenie N (raz na kampanie, logi w tle) i oddawanie do limitu druzyny. Nie rzuca.</summary>
        internal static void Hourly()
        {
            if (_done || !On) return;
            try
            {
                if (_sinceDay < 0) { SessionStart(); if (_done || _sinceDay < 0) return; }   // recenzja 612b: SessionStart pominiety (wyjatek w SiegeWalls) - stan jak przy starcie
                var main = MobileParty.MainParty;
                if (main == null || main.MemberRoster == null || main.Party == null || main.MapEvent != null || Hero.MainHero == null) return;
                if (_pend < 0)
                {
                    if (!Compute(main)) return;                                     // logi jeszcze czytane w tle
                    if (_pend <= 0) { _done = true; return; }
                }
                Give(main);
            }
            catch (Exception e) { Stumble("Hourly", e); if (_stumbles >= MaxStumbles) _done = true; }
        }

        private sealed class Seg { public int Day; public string Sid; public int Dead; public int Total; }

        private sealed class ScanResult
        {
            public List<Seg> Segs = new List<Seg>();                                // (osada, doba) z najnowszego pliku; doby <= doby wersji
            public int Read, WithLines; public string Err;
        }

        /// <summary>Policz N (raz). false - odczyt logow jeszcze trwa. Po policzeniu _pend i _pendSid ustawione, linia logu z wyliczeniem.</summary>
        private static bool Compute(MobileParty main)
        {
            string name = Hero.MainHero.Name != null ? Hero.MainHero.Name.ToString() : "";
            int st = Volatile.Read(ref _scan);
            if (st == 0)
            {
                string dir = Log.Dir, cur = Log.PathNow, who = "(" + name + ")"; int since = _sinceDay;
                Volatile.Write(ref _scan, 1);
                try
                {
                    ThreadPool.QueueUserWorkItem(_ =>
                    {
                        ScanResult r;
                        try { r = Scan(dir, cur, who, since); }
                        catch (Exception e) { r = new ScanResult { Err = e.GetType().Name + ": " + e.Message }; }
                        _res = r; Volatile.Write(ref _scan, 2);
                    });
                }
                catch (Exception e) { Stumble("Compute.Queue", e); _res = Scan(dir, cur, who, since); Volatile.Write(ref _scan, 2); }
                return false;
            }
            if (st == 1) return false;

            var res = _res ?? new ScanResult { Err = "brak wyniku" };
            var info = new StringBuilder(400);
            info.Append("plikow czytanych ").Append(res.Read).Append(", z liniami ").Append(res.WithLines);
            if (res.Err != null) { info.Append(", blad odczytu: ").Append(res.Err); _stumbles++; }

            // dolna granica z logu Jeffa (recenzja 612b): tylko ten bohater; doba z logu wygrywa, gdy wieksza
            int seeded = 0;
            if (name == SeedHero && SeedDay0 + SeedDead.Length - 1 <= _sinceDay)
                for (int i = 0; i < SeedDead.Length; i++)
                {
                    Seg have = null; foreach (var s in res.Segs) if (s.Sid == SeedSid && s.Day == SeedDay0 + i) { have = s; break; }
                    if (have == null) { res.Segs.Add(new Seg { Day = SeedDay0 + i, Sid = SeedSid, Dead = SeedDead[i] }); seeded++; }
                    else if (have.Dead < SeedDead[i]) { have.Dead = SeedDead[i]; seeded++; }
                }
            if (seeded > 0) info.Append(", dob z dolnej granicy (log 16.11 23:26) ").Append(seeded);

            // osada: ostatnia doba z logu z chirurgiem gracza, potem licznik od wersji, potem oblezenie gracza teraz
            string sid = null, why = null;
            Seg last = null; foreach (var s in res.Segs) if (last == null || s.Day > last.Day) last = s;
            if (last != null) { sid = last.Sid; why = "ostatnia doba z logu"; }
            else if (_mineSid != null) { sid = _mineSid; why = "licznik od wersji"; }
            else
                try { var bc = main.BesiegerCamp; var se = bc != null && bc.SiegeEvent != null ? bc.SiegeEvent.BesiegedSettlement : null; if (se != null) { sid = se.StringId; why = "oblezenie gracza teraz"; } }
                catch (Exception e) { Stumble("Compute.Siege", e); }

            int fromLog = sid != null ? Sum(res.Segs, sid, info) : 0;
            int fromSave = sid != null && sid == _mineSid ? _mineCount : 0;
            int raw = fromLog + fromSave, n = Math.Min(Cap, raw);
            _pend = n; _pendSid = sid; _mineCount = 0;
            Log.Info("Zwrot zmarlych na chorobe obozu (612b): dzien " + (int)CampaignTime.Now.ToDays + " | osada " + (sid ?? "-") + " (" + (why ?? "brak") + "), bohater gracza '" + name + "'"
                     + " | z logu (zgony sprzed wersji, doby <= " + _sinceDay + ") " + fromLog + " [" + info + "] + z zapisu (licznik od wersji) " + fromSave + " = " + raw
                     + (raw > Cap ? " (sufit " + Cap + ")" : "") + " -> do oddania " + n + " (zdrowi, typy proporcjonalnie do skladu druzyny, tylko do limitu druzyny - reszta czeka na miejsce)"
                     + " | ksiega ludzi: wejscie '" + PeopleBook.FBack612bName + "'.");
            return true;
        }

        /// <summary>Suma "zmarli" po dobach ostatniego ciaglego odcinka osady sid (przerwa > GapMax = starsze oblezenie; dalej niz FarDays = inna kampania).</summary>
        private static int Sum(List<Seg> segs, string sid, StringBuilder info)
        {
            var byDay = new Dictionary<int, Seg>();
            foreach (var s in segs) if (s.Sid == sid) byDay[s.Day] = s;
            if (byDay.Count == 0) { info.Append(", brak dob osady ").Append(sid).Append(" w logu"); return 0; }
            var days = new List<int>(byDay.Keys); days.Sort(); days.Reverse();
            if (_sinceDay - days[0] > FarDays) { info.Append(", ostatnia doba ").Append(days[0]).Append(" dalej niz ").Append(FarDays).Append(" dob od dzis - inna kampania"); return 0; }
            int sum = 0, from = days[0], prev = days[0], maxTotal = 0;
            foreach (int d in days)
            {
                if (prev - d > GapMax) { info.Append(", przerwa ").Append(prev - d).Append(" dob przed doba ").Append(prev).Append(" - starsze oblezenie pominiete"); break; }
                sum += byDay[d].Dead; from = d; prev = d; if (byDay[d].Total > maxTotal) maxTotal = byDay[d].Total;
            }
            info.Append(", doby ").Append(from).Append("..").Append(days[0]).Append(", suma 'zmarli' po dobach ").Append(sum).Append(" (najwieksze 'razem' w sesji ").Append(maxTotal).Append(")");
            return sum;
        }

        /// <summary>Oddaj tyle, ile miesci limit druzyny (model czynny wprost, jak 555b); reszta czeka. Komunikat po angielsku przy kazdym oddaniu.</summary>
        private static void Give(MobileParty main)
        {
            int limitN = (int)Campaign.Current.Models.PartySizeLimitModel.GetPartyMemberSizeLimit(main.Party).ResultNumber;
            int allN = main.Party.NumberOfAllMembers;
            int room = Math.Max(0, limitN - allN);
            string place = PlaceName();
            if (room <= 0)
            {
                if (!_waitNoted)
                {
                    _waitNoted = true;
                    try { Log.Player(_pend + " men who died of camp sickness at " + place + " will rejoin your party when it has room.", false); } catch { }
                    Log.Info("Zwrot zmarlych na chorobe obozu (612b): czeka " + _pend + " - druzyna pelna (" + allN + "/" + limitN + "), dochodza, gdy zwolni sie miejsce.");
                }
                return;
            }
            int k = Math.Min(_pend, room);
            int added = AddMen(main.MemberRoster, k);
            if (added <= 0)
            {
                if (!_waitNoted) { _waitNoted = true; Log.Info("Zwrot zmarlych na chorobe obozu (612b): czeka " + _pend + " - brak szeregowych w druzynie (typy wedlug skladu)."); }
                return;
            }
            _pend -= added;
            try { PeopleBook.GiveNone(main.MemberRoster, added, PeopleBook.FBack612b); } catch (Exception e) { Stumble("Give.Book", e); }
            try
            {
                Log.Player(added + " men who died of camp sickness at " + place + " rejoin your party."
                           + (_pend > 0 ? " " + _pend + " more will rejoin when your party has room." : ""), false);
            }
            catch { }
            Log.Info("Zwrot zmarlych na chorobe obozu (612b): dzien " + (int)CampaignTime.Now.ToDays + " | dodani zdrowi " + added + " (druzyna " + allN + " -> " + main.Party.NumberOfAllMembers
                     + ", limit " + limitN + "), czeka jeszcze " + _pend + (_pend <= 0 ? " - zwrot zakonczony" : " - dochodza, gdy zwolni sie miejsce") + ".");
            _waitNoted = true;                                                 // reszta zapowiedziana w komunikacie wyzej
            if (_pend <= 0) _done = true;
        }

        private static string PlaceName()
        {
            try { var s = _pendSid != null ? Settlement.Find(_pendSid) : null; if (s != null && s.Name != null) return s.Name.ToString(); } catch { }
            return "the siege camp";
        }

        /// <summary>Watek tla: linie doby 471b-2 z chirurgiem gracza ze starszych plikow logu (bez biezacego), doby <= since; (osada, doba) z najnowszego pliku.
        /// Bez obiektow gry.</summary>
        private static ScanResult Scan(string dir, string cur, string who, int since)
        {
            var res = new ScanResult();
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir) || who.Length <= 2) { res.Err = "brak folderu logu albo imienia"; return res; }
            var files = new List<string>(Directory.GetFiles(dir, "Armoury-*.log"));
            files.Sort(StringComparer.OrdinalIgnoreCase); files.Reverse();         // nazwa = data i godzina startu sesji: najnowszy pierwszy
            var have = new HashSet<string>(StringComparer.Ordinal);                 // "osada|doba" juz z nowszego pliku
            foreach (var f in files)
            {
                if (cur != null && string.Equals(Path.GetFullPath(f), Path.GetFullPath(cur), StringComparison.OrdinalIgnoreCase)) continue;
                if (res.Read >= MaxFiles) break;
                res.Read++;
                string err;
                var segs = ReadFile(f, who, out err);
                if (err != null && res.Err == null) res.Err = Path.GetFileName(f) + ": " + err;
                if (segs.Count == 0) continue;                                      // recenzja 612b: pusty plik (sesja bez dob, inny zapis) nie przerywa
                res.WithLines++;
                var mine = new Dictionary<string, Seg>(StringComparer.Ordinal);
                foreach (var s in segs) if (s.Day <= since) mine[s.Sid + "|" + s.Day.ToString(Inv)] = s;   // w pliku pozniejsza linia wygrywa
                foreach (var kv in mine) if (have.Add(kv.Key)) res.Segs.Add(kv.Value);                       // nowszy plik wygrywa
            }
            return res;
        }

        /// <summary>Odcinki linii doby 471b-2 z chirurgiem gracza (who = "(imie)").</summary>
        private static List<Seg> ReadFile(string f, string who, out string err)
        {
            err = null;
            var res = new List<Seg>();
            try
            {
                using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var rd = new StreamReader(fs, Encoding.UTF8))
                {
                    string line;
                    while ((line = rd.ReadLine()) != null)
                    {
                        if (line.IndexOf(Tag, StringComparison.Ordinal) < 0 || line.IndexOf(who, StringComparison.Ordinal) < 0) continue;
                        int di = line.IndexOf("dzien ", StringComparison.Ordinal);
                        if (di < 0) continue;
                        int de = di + 6; while (de < line.Length && char.IsDigit(line[de])) de++;
                        int day; if (!int.TryParse(line.Substring(di + 6, de - di - 6), NumberStyles.Integer, Inv, out day)) continue;
                        var parts = line.Split(new[] { " | " }, StringSplitOptions.None);
                        if (parts.Length < 3) continue;
                        string body = parts[2]; if (body.EndsWith(".")) body = body.Substring(0, body.Length - 1);
                        foreach (var seg in body.Split(new[] { "; " }, StringSplitOptions.None))
                        {
                            int sp = seg.IndexOf(' ');
                            int mi = seg.IndexOf(" ludzi, Med ", StringComparison.Ordinal);
                            if (sp <= 0 || mi < 0) continue;
                            int wi = seg.IndexOf(who, mi, StringComparison.Ordinal);
                            if (wi < 0 || wi > seg.IndexOf(')', mi)) continue;            // chirurg obozu = bohater gracza (pierwsze nawiasy po Med)
                            int dead = Num(seg, "-> zmarli "), tot = Num(seg, ", razem ");
                            if (dead < 0) continue;
                            res.Add(new Seg { Day = day, Sid = seg.Substring(0, sp), Dead = dead, Total = Math.Max(0, tot) });
                        }
                    }
                }
            }
            catch (Exception e) { err = e.GetType().Name + ": " + e.Message; }
            return res;
        }

        private static int Num(string s, string key)
        {
            int i = s.IndexOf(key, StringComparison.Ordinal);
            if (i < 0) return -1;
            int a = i + key.Length, b = a; while (b < s.Length && char.IsDigit(s[b])) b++;
            int v; return b > a && int.TryParse(s.Substring(a, b - a), NumberStyles.Integer, Inv, out v) ? v : -1;
        }

        /// <summary>n zdrowych szeregowych wedlug proporcji skladu (bez bohaterow; ranni licza sie do skladu) - podzial najwiekszych reszt. Zwraca, ilu dodano.</summary>
        private static int AddMen(TroopRoster r, int n)
        {
            var types = new List<CharacterObject>(); var cnt = new List<int>(); int all = 0;
            for (int i = 0; i < r.Count; i++)
            {
                var ch = r.GetCharacterAtIndex(i);
                if (ch == null || ch.IsHero) continue;
                int c = r.GetElementNumber(i);
                if (c <= 0) continue;
                types.Add(ch); cnt.Add(c); all += c;
            }
            if (all <= 0 || n <= 0) return 0;
            var give = new int[types.Count]; var rem = new double[types.Count]; int used = 0;
            for (int i = 0; i < types.Count; i++) { double q = n * (double)cnt[i] / all; give[i] = (int)Math.Floor(q); rem[i] = q - give[i]; used += give[i]; }
            while (used < n)
            {
                int best = 0;
                for (int i = 1; i < types.Count; i++) if (rem[i] > rem[best] || rem[i] == rem[best] && cnt[i] > cnt[best]) best = i;
                give[best]++; rem[best] = -1.0; used++;
            }
            int added = 0;
            for (int i = 0; i < types.Count; i++) if (give[i] > 0) { r.AddToCounts(types[i], give[i]); added += give[i]; }
            return added;
        }
    }
}
