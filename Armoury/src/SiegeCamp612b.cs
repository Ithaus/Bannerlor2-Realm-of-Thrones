using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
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
    ///  (b) zgony sprzed tej wersji - JEDNORAZOWY odczyt starszych plikow logu Armoury-*.log w folderze modulu (bez pliku biezacej sesji): linie
    ///      "Straty obozu (471b-2 doba)", odcinek osady z chirurgiem "(imie bohatera gracza)" (Hero.MainHero.Name), "zmarli X" sumowane po DOBACH
    ///      (ta sama doba w kilku plikach - wygrywa nowszy plik; "razem" zeruje sie przy kazdym wczytaniu, wiec nie sumujemy "razem"), tylko doby <= doby
    ///      pierwszego wczytania z ta wersja (Ironman po awarii: doby z logu po dniu zapisu nie zdarzyly sie w tej kampanii) i tylko ostatni ciagly odcinek dob
    ///      (przerwa > 3 doby = inne oblezenie - w razie watpliwosci tylko biezace). Osada: licznik (a), inaczej oblezenie gracza teraz, inaczej ostatnia osada z logu.
    ///      Ostatnia doba z logu dalej niz 60 dob od dzis = inna kampania - bez zwrotu z logu.
    ///  N = (a) + (b), najwyzej Cap (60). Linia logu "Zwrot zmarlych na chorobe obozu (612b)" z wyliczeniem.
    /// ZWROT: N szeregowych do MemberRoster gracza jako zdrowi, typy proporcjonalnie do obecnego skladu (bez bohaterow, bez jencow; ranni licza sie do skladu)
    /// - podzial najwiekszych reszt (deterministyczny). Ksiega ludzi (E4/7): wejscie z nazwana przyczyna FBack612b "powrot zmarlych na chorobe obozu (612b)",
    /// koszyk bez pochodzenia (zmarlych zdjeto przez FDiePlague z udzialami regionow, ktorych zapis nie trzyma - korekta nazwana, nie cicha).
    /// Kiedy: pierwsza godzina mapy po wczytaniu (druzyna gracza poza bitwa). Nowa kampania (bez wczytania) - flaga od razu ustawiona, bez zwrotu.
    /// Klucz NIE - zwrot czeka (licznik (a) liczy dalej); flaga ustawia sie dopiero po zwrocie. Wyjatek = potkniecie, flaga ustawiona (bez powtorek).
    /// </summary>
    internal static class SiegeCamp612b
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        internal const int Cap = 60, GapMax = 3, FarDays = 60, MaxFiles = 12, MaxEmptyBefore = 4;
        private const string Tag = "Straty obozu (471b-2 doba)";

        private static bool On { get { var s = Settings.Current; return s != null && s.CampSicknessRefund612b; } }

        private static bool _imported, _done, _session;
        private static int _sinceDay = -1, _mineCount, _stumbles;
        private static string _mineSid;

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            try { Log.Error("SiegeCamp612b." + where + " (potkniecie " + _stumbles + ")", e); } catch { }
        }

        /// <summary>Z SiegeCamp471.Reset (konstruktor zachowania: nowa kampania i kazde wczytanie - przed Import).</summary>
        internal static void Reset() { _imported = false; _done = false; _session = false; _sinceDay = -1; _mineCount = 0; _mineSid = null; _stumbles = 0; }

        /// <summary>Zapis "1|zrobione 0/1|doba pierwszego wczytania|osada licznika|licznik".</summary>
        internal static string Export()
        {
            return "1|" + (_done ? "1" : "0") + "|" + _sinceDay.ToString(Inv) + "|" + (_mineSid ?? "") + "|" + _mineCount.ToString(Inv);
        }

        /// <summary>Wczytanie (zawsze przy wczytaniu; null = zapis sprzed 612b - zwrot do zrobienia, doba wersji ustawi SessionStart).</summary>
        internal static void Import(string v)
        {
            _imported = true;
            try
            {
                if (string.IsNullOrEmpty(v)) return;
                var p = v.Split('|');
                if (p.Length < 5 || p[0] != "1") return;
                _done = p[1] == "1";
                int d; if (int.TryParse(p[2], NumberStyles.Integer, Inv, out d)) _sinceDay = d;
                _mineSid = p[3].Length > 0 ? p[3] : null;
                int c; if (int.TryParse(p[4], NumberStyles.Integer, Inv, out c)) _mineCount = Math.Max(0, c);
            }
            catch (Exception e) { Stumble("Import", e); }
        }

        /// <summary>Z SiegeCamp471.SessionStart: nowa kampania - bez zwrotu; pierwsze wczytanie z ta wersja - doba wersji.</summary>
        internal static void SessionStart()
        {
            try
            {
                int today = (int)CampaignTime.Now.ToDays;
                if (!_imported) { _done = true; if (_sinceDay < 0) _sinceDay = today; }
                else if (_sinceDay < 0) _sinceDay = today;
                Log.Info("Zwrot zmarlych na chorobe obozu (612b start): klucz Camp Sickness Refund 612b " + (On ? "TAK" : "NIE") + " | " + (_done ? "zrobiony / nowa kampania - nic" : "do zrobienia w pierwszej godzinie mapy")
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

        /// <summary>Godzina mapy: zwrot raz na kampanie (pierwsza godzina z kluczem, druzyna poza bitwa). Nie rzuca.</summary>
        internal static void Hourly()
        {
            if (_done || _session || !On) return;
            try
            {
                var main = MobileParty.MainParty;
                if (main == null || main.MemberRoster == null || main.MapEvent != null || Hero.MainHero == null) return;
                _session = true;                                                    // jedna proba na sesje (log czytany raz)
                Refund(main);
            }
            catch (Exception e) { Stumble("Hourly", e); }
            _done = true;
        }

        private sealed class Seg { public int Day; public string Sid; public int Dead; public int Total; }

        private static void Refund(MobileParty main)
        {
            string name = Hero.MainHero.Name != null ? Hero.MainHero.Name.ToString() : "";
            string sid = _mineSid;
            string why = sid != null ? "licznik od wersji" : null;
            if (sid == null)
                try { var bc = main.BesiegerCamp; var st = bc != null && bc.SiegeEvent != null ? bc.SiegeEvent.BesiegedSettlement : null; if (st != null) { sid = st.StringId; why = "oblezenie gracza teraz"; } }
                catch (Exception e) { Stumble("Refund.Siege", e); }
            var info = new StringBuilder(400);
            int fromLog = 0;
            try { fromLog = FromLogs(name, ref sid, ref why, info); } catch (Exception e) { Stumble("Refund.Logs", e); info.Append("blad odczytu logu"); }
            int fromSave = sid != null && sid == _mineSid ? _mineCount : 0;
            int raw = fromLog + fromSave, n = Math.Min(Cap, raw);
            Settlement where = null;
            try { where = sid != null ? Settlement.Find(sid) : null; } catch { }
            int added = n > 0 ? AddMen(main.MemberRoster, n) : 0;
            if (added > 0)
            {
                try { PeopleBook.GiveNone(main.MemberRoster, added, PeopleBook.FBack612b); } catch (Exception e) { Stumble("Refund.Book", e); }
                try { Log.Player(added + " men who died of camp sickness at " + (where != null ? where.Name.ToString() : "the siege camp") + " rejoin your party.", false); } catch { }
            }
            Log.Info("Zwrot zmarlych na chorobe obozu (612b): dzien " + (int)CampaignTime.Now.ToDays + " | osada " + (sid ?? "-") + " (" + (why ?? "brak") + "), bohater gracza '" + name + "'"
                     + " | z logu (zgony sprzed wersji, doby <= " + _sinceDay + ") " + fromLog + " [" + info + "] + z zapisu (licznik od wersji) " + fromSave + " = " + raw
                     + (raw > Cap ? " (sufit " + Cap + ")" : "") + " -> dodani zdrowi " + added + " (typy proporcjonalnie do skladu druzyny) | ksiega ludzi: wejscie '" + PeopleBook.FBack612bName + "'.");
            _mineCount = 0;
        }

        /// <summary>Zgony sprzed wersji z logow. sid null - osada z ostatniej linii z chirurgiem gracza. info - opis wyliczenia.</summary>
        private static int FromLogs(string name, ref string sid, ref string why, StringBuilder info)
        {
            string dir = Log.Dir;
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir) || name.Length == 0) { info.Append("brak folderu logu"); return 0; }
            string cur = Log.PathNow;
            var files = new List<string>(Directory.GetFiles(dir, "Armoury-*.log"));
            files.Sort(StringComparer.OrdinalIgnoreCase); files.Reverse();         // nazwa = data i godzina startu sesji: najnowszy pierwszy
            string who = "(" + name + ")";
            var byDay = new Dictionary<int, Seg>();                                  // doba -> odcinek z najnowszego pliku
            int read = 0, empty = 0; bool seen = false;
            foreach (var f in files)
            {
                if (cur != null && string.Equals(Path.GetFullPath(f), Path.GetFullPath(cur), StringComparison.OrdinalIgnoreCase)) continue;
                if (read >= MaxFiles) break;
                read++;
                var segs = ReadFile(f, who);
                if (segs.Count == 0) { if (seen) break; if (++empty >= MaxEmptyBefore) break; continue; }
                seen = true;
                if (sid == null)
                {
                    Seg last = null; foreach (var s in segs) if (s.Day <= _sinceDay && (last == null || s.Day >= last.Day)) last = s;
                    if (last != null) { sid = last.Sid; why = "ostatnia osada z logu"; }
                }
                var mine = new Dictionary<int, Seg>();
                foreach (var s in segs) if (s.Sid == sid && s.Day <= _sinceDay) mine[s.Day] = s;   // w pliku pozniejsza linia wygrywa
                foreach (var kv in mine) if (!byDay.ContainsKey(kv.Key)) byDay[kv.Key] = kv.Value;  // nowszy plik wygrywa
            }
            info.Append("plikow czytanych ").Append(read);
            if (sid == null || byDay.Count == 0) { info.Append(", brak linii osady z chirurgiem ").Append(who); return 0; }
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

        /// <summary>Odcinki linii doby 471b-2 z chirurgiem gracza (who = "(imie)").</summary>
        private static List<Seg> ReadFile(string f, string who)
        {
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
                            if (sp <= 0 || seg.IndexOf(" ludzi, Med ", StringComparison.Ordinal) < 0) continue;
                            int mi = seg.IndexOf(" ludzi, Med ", StringComparison.Ordinal);
                            int wi = seg.IndexOf(who, mi, StringComparison.Ordinal);
                            if (wi < 0 || wi > seg.IndexOf(')', mi)) continue;            // chirurg obozu = bohater gracza (pierwsze nawiasy po Med)
                            int dead = Num(seg, "-> zmarli "), tot = Num(seg, ", razem ");
                            if (dead < 0) continue;
                            res.Add(new Seg { Day = day, Sid = seg.Substring(0, sp), Dead = dead, Total = Math.Max(0, tot) });
                        }
                    }
                }
            }
            catch (Exception e) { Stumble("ReadFile " + Path.GetFileName(f), e); }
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
            if (all <= 0) return 0;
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
