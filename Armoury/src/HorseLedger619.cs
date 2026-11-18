using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace Armoury
{
    /// <summary>
    /// 619d - KSIEGA KONI GRACZA ("Horses worn out" w oknie przegladu armii; klucz MCM HorseLedger619, zapis arm_horse_ledger619, ostatnie 60 dni).
    /// Tylko wierzchowce pod siodlo (ItemType Horse, HorseComponent.IsMount, bez jucznych i bydla) w calym dobytku gracza: ladunek druzyny, zbrojownia wojska
    /// DTE (HorseFate.PlayerArmory) i stajnia piechoty (FootStable). Na dzien (doba gry) szesc licznikow:
    ///  - Killed: kon gracza zabity w bitwie z misja (HorseFate.ApplyMission - ta sama chwila, w ktorej zgon schodzi ze zbrojowni; Weterynarz = nie liczony);
    ///  - Lame: przyrost kulawych (modyfikator "lame", ta sama regula co HorseState.IsLame) w dobytku z doby na dobe, bez kulawych kupionych i z lupu;
    ///  - Bought / Sold: handel gracza (PlayerInventoryExchangeEvent, tylko isTrading - lup i schowki to nie handel);
    ///  - Looted: po bitwie gracza (MapEventEnded z gracza) przy pierwszej spokojnej godzinie (druzyna bez MapEvent): dobytek teraz - dobytek z ostatniej
    ///    spokojnej godziny + zabite - kupione + sprzedane w tym czasie (ujemne = 0). To RACHUNEK, nie spis lupu: konie zuzyte w tej samej godzinie na awanse
    ///    zanizaja lup (nigdy nie zawyzaja);
    ///  - ToStable: konie przeniesione do stajni piechoty (FootStable.Rebalance - przyrost koni stajni po przeniesieniu).
    /// Klucz NIE: nic nie liczy (zapis zostaje). Nic co klatke: godzina (porownanie), doba, zdarzenia. Bledy liczone, bez wylacznika.
    /// </summary>
    internal static class HorseLedger619
    {
        private const string P = "Ksiega koni (619d): ";
        internal const int Killed = 0, Lame = 1, Bought = 2, Sold = 3, Looted = 4, ToStable = 5, Kinds = 6;
        internal const int KeepDays = 60;
        internal static readonly string[] Names = { "Killed in battle", "Went lame", "Bought", "Sold", "Taken as loot", "Moved to footmen's stable" };
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static readonly SortedDictionary<int, int[]> _days = new SortedDictionary<int, int[]>();
        private static int _quiet = -1, _quietLame = -1, _lameLast = -1;
        private static bool _battle;
        private static int _sinceKilled, _sinceBought, _sinceSold, _lameIn;
        private static int _stumbles, _dNotes;
        private static string _import = "brak klucza (stary zapis albo nowa kampania)";

        internal static bool On { get { var s = Settings.Current; return s != null && s.HorseLedger619; } }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 5 || _stumbles % 50 == 0) { try { Log.Error("HorseLedger619." + where + " (potkniecie " + _stumbles + ")", e); } catch { } }
        }

        internal static int Today { get { try { return (int)Math.Floor(CampaignTime.Now.ToDays); } catch { return 0; } } }

        internal static void Reset()
        {
            _days.Clear();
            _quiet = _quietLame = _lameLast = -1; _battle = false;
            _sinceKilled = _sinceBought = _sinceSold = _lameIn = 0;
            _stumbles = 0; _dNotes = 0;
            _import = "brak klucza (stary zapis albo nowa kampania)";
        }

        // ------------------------------------------------------------ zapis: "1|dzien:a,b,c,d,e,f;..."
        internal static string Export()
        {
            if (_days.Count == 0) return "";   // 619e: pusta ksiega - pusty napis (jak historia rabunkow), bez wpisu "1|" w kazdym zapisie
            var sb = new StringBuilder("1|");
            bool first = true;
            foreach (var kv in _days)
            {
                if (!first) sb.Append(';');
                first = false;
                sb.Append(kv.Key.ToString(Inv)).Append(':');
                for (int k = 0; k < Kinds; k++) { if (k > 0) sb.Append(','); sb.Append(kv.Value[k].ToString(Inv)); }
            }
            return sb.ToString();
        }

        internal static void Import(string s)
        {
            _days.Clear();
            if (string.IsNullOrEmpty(s)) { _import = s == null ? "brak klucza (stary zapis albo nowa kampania)" : "pusta"; return; }
            int bad = 0;
            try
            {
                int bar = s.IndexOf('|');
                string body = bar >= 0 ? s.Substring(bar + 1) : s;
                foreach (var part in body.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int c = part.IndexOf(':');
                    int day;
                    if (c <= 0 || !int.TryParse(part.Substring(0, c), NumberStyles.Integer, Inv, out day)) { bad++; continue; }
                    var nums = part.Substring(c + 1).Split(',');
                    var a = new int[Kinds];
                    for (int k = 0; k < Kinds && k < nums.Length; k++) { int v; if (int.TryParse(nums[k], NumberStyles.Integer, Inv, out v)) a[k] = Math.Max(0, v); }
                    _days[day] = a;
                }
            }
            catch (Exception e) { Stumble("Import", e); }
            _import = _days.Count + " dni" + (bad > 0 ? ", zlych wpisow " + bad : "");
        }

        internal static string ImportNote { get { return _import; } }

        // ------------------------------------------------------------ zapis zdarzen
        /// <summary>622g: licznik sesji koni zabitych w bitwach (raport bitwy BattleReport622 - roznica od poprzedniego raportu); liczy takze przy kluczu NIE.</summary>
        internal static int KilledRun { get { return _killedRun; } }
        private static int _killedRun;

        internal static void Note(int kind, int n)
        {
            if (kind == Killed && n > 0) _killedRun += n;   // 622g
            if (n <= 0 || kind < 0 || kind >= Kinds || !On || Campaign.Current == null) return;
            try
            {
                int d = Today;
                int[] a;
                if (!_days.TryGetValue(d, out a)) { a = new int[Kinds]; _days[d] = a; }
                a[kind] += n;
                _dNotes++;
                if (kind == Killed) _sinceKilled += n;
                Trim(d);
            }
            catch (Exception e) { Stumble("Note", e); }
        }

        private static void Trim(int today)
        {
            if (_days.Count == 0) return;
            List<int> drop = null;
            foreach (var k in _days.Keys) { if (k > today - KeepDays) break; if (drop == null) drop = new List<int>(); drop.Add(k); }
            if (drop != null) foreach (var k in drop) _days.Remove(k);
        }

        /// <summary>Suma rodzaju za ostatnie N dni (z dzisiejszym).</summary>
        internal static int Sum(int kind, int days)
        {
            int t = Today, s = 0;
            foreach (var kv in _days) if (kv.Key > t - days) s += kv.Value[kind];
            return s;
        }

        /// <summary>Dni z wpisami, najnowszy pierwszy (do okna; kopia).</summary>
        internal static List<KeyValuePair<int, int[]>> Recent(int max)
        {
            var l = new List<KeyValuePair<int, int[]>>();
            int t = Today;
            foreach (var kv in _days) if (kv.Key > t - KeepDays) l.Add(new KeyValuePair<int, int[]>(kv.Key, (int[])kv.Value.Clone()));
            l.Reverse();
            if (l.Count > max) l.RemoveRange(max, l.Count - max);
            return l;
        }

        internal static int DaysKept { get { return _days.Count; } }

        // ------------------------------------------------------------ dobytek gracza
        private static bool IsLame(ItemModifier m)
        {
            var id = m != null ? m.StringId : null;
            return id != null && id.IndexOf("lame", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        internal static bool RidingMount(ItemObject it)
        {
            if (it == null || it.ItemType != ItemObject.ItemTypeEnum.Horse) return false;
            var hc = it.HorseComponent;
            return hc != null && !hc.IsPackAnimal && hc.IsMount;
        }

        private static void Count(ItemRoster r, ref int all, ref int lame)
        {
            if (r == null) return;
            for (int i = 0; i < r.Count; i++)
            {
                var el = r.GetElementCopyAtIndex(i);
                if (el.Amount <= 0 || !RidingMount(el.EquipmentElement.Item)) continue;
                all += el.Amount;
                if (IsLame(el.EquipmentElement.ItemModifier)) lame += el.Amount;
            }
        }

        /// <summary>Wierzchowce gracza (ladunek + zbrojownia DTE + stajnia piechoty); lame - z tego kulawe. -1 - brak druzyny.</summary>
        internal static int Holdings(out int lame)
        {
            lame = 0;
            var mp = MobileParty.MainParty;
            if (mp == null) return -1;
            int all = 0;
            Count(mp.ItemRoster, ref all, ref lame);
            try { Count(HorseFate.PlayerArmory(), ref all, ref lame); } catch (Exception e) { Stumble("Holdings.armory", e); }
            try { Count(FootStable.ForRecord(), ref all, ref lame); } catch (Exception e) { Stumble("Holdings.stable", e); }
            return all;
        }

        /// <summary>Kulawe w dobytku teraz (do okna).</summary>
        internal static int LameNow()
        {
            int lame;
            Holdings(out lame);
            return lame;
        }

        // ------------------------------------------------------------ zdarzenia kampanii
        internal static void OnPlayerExchange(List<(ItemRosterElement, int)> purchased, List<(ItemRosterElement, int)> sold, bool isTrading)
        {
            if (!isTrading || !On) return;
            try
            {
                int b = 0, s = 0, bl = 0, sl = 0;
                if (purchased != null)
                    foreach (var x in purchased)
                        if (x.Item1.Amount > 0 && RidingMount(x.Item1.EquipmentElement.Item)) { b += x.Item1.Amount; if (IsLame(x.Item1.EquipmentElement.ItemModifier)) bl += x.Item1.Amount; }
                if (sold != null)
                    foreach (var x in sold)
                        if (x.Item1.Amount > 0 && RidingMount(x.Item1.EquipmentElement.Item)) { s += x.Item1.Amount; if (IsLame(x.Item1.EquipmentElement.ItemModifier)) sl += x.Item1.Amount; }
                if (b > 0) { Note(Bought, b); _sinceBought += b; }
                if (s > 0) { Note(Sold, s); _sinceSold += s; }
                _lameIn += bl - sl;
            }
            catch (Exception e) { Stumble("Exchange", e); }
        }

        internal static void OnMapEventEnded(MapEvent me)
        {
            try { if (me != null && me.IsPlayerMapEvent && On) _battle = true; } catch (Exception e) { Stumble("MapEventEnded", e); }
        }

        /// <summary>Takt godziny: spokojna godzina (druzyna bez bitwy, bez misji) - po bitwie gracza rachunek lupu, potem nowa migawka dobytku.</summary>
        internal static void Hourly()
        {
            if (!On) { _quiet = -1; _battle = false; return; }
            try
            {
                var mp = MobileParty.MainParty;
                if (mp == null || mp.MapEvent != null || Mission.Current != null) return;
                int lame;
                int now = Holdings(out lame);
                if (now < 0) return;
                if (_battle && _quiet >= 0)
                {
                    int got = now - _quiet + _sinceKilled - _sinceBought + _sinceSold;
                    if (got > 0) Note(Looted, got);
                    int lameGot = Math.Max(0, lame - _quietLame);
                    _lameIn += Math.Min(lameGot, Math.Max(0, got));   // kulawe z lupu nie sa "okulaly"
                    Log.Info(P + "po bitwie: wierzchowcow " + _quiet + " -> " + now + " (zabite " + _sinceKilled + ", kupione " + _sinceBought + ", sprzedane " + _sinceSold
                             + ") - lup " + Math.Max(0, got) + ", kulawych " + _quietLame + " -> " + lame + ".");
                }
                _battle = false;
                _quiet = now; _quietLame = lame;
                _sinceKilled = _sinceBought = _sinceSold = 0;
            }
            catch (Exception e) { Stumble("Hourly", e); }
        }

        /// <summary>Takt doby: przyrost kulawych (bez kulawych kupionych i z lupu) i linia logu przy ruchu.</summary>
        internal static void Daily()
        {
            if (!On) { _lameLast = -1; _lameIn = 0; return; }
            try
            {
                int lame;
                if (Holdings(out lame) < 0) return;
                if (_lameLast >= 0)
                {
                    int gone = lame - _lameLast - _lameIn;
                    if (gone > 0) Note(Lame, gone);
                }
                _lameLast = lame; _lameIn = 0;
                Trim(Today);
                if (_dNotes > 0)
                {
                    var sb = new StringBuilder(P).Append("doba ").Append(Today).Append(" | 7 dni:");
                    for (int k = 0; k < Kinds; k++) sb.Append(' ').Append(Names[k]).Append(' ').Append(Sum(k, 7));
                    sb.Append(" | dni w ksiedze ").Append(_days.Count).Append(", kulawych teraz ").Append(lame).Append(", potkniecia ").Append(_stumbles).Append('.');
                    Log.Info(sb.ToString());
                }
                _dNotes = 0;
            }
            catch (Exception e) { Stumble("Daily", e); }
        }
    }
}
