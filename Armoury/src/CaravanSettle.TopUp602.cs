using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace Armoury
{
    /// <summary>
    /// 602 (16.11, Jeff "tak rob naprawe karawany") - WYPLATA KARAWANY (259) BEZ DOPLAT RODU (klucz CaravanPayoutAfterTopUps).
    /// Dowod (Armoury-2026-11-16_19-17-31.log:21089, 'Convoy of Amanda', dzien 109410): od zakupu wyplaty 9 690, doplaty rodu 18 000 (BK EconomyPatches
    /// PartyExpensesPrefix :363-366 - kiesa ponizej 5 000: zwrot zoldu + 200 zl/dobe; gra DefaultClanFinanceModel :847 - dopelnienie do progu), wartosc 34 671
    /// przy kapitale 30 000. Wartosc byla nad kapitalem tylko dzieki doplatom, wiec 259 "wyplacala zysk" (XP handlu, slawa Great Investor, zdarzenie
    /// OnPlayerEarnedGoldFromAsset, komunikat "caravan profit"), choc to byl zwrot pieniedzy rodu - karawana po koszcie realnie -3,6 tys.
    /// Regula (jedna dla gracza i lordow - karawany rozliczane przez 259):
    ///   doplata = zmiana kiesy w oknie DailyTickClan rodu (TickPre / TickPost, Priority.First) + wyplata 259 z tego okna, gdy dodatnia (rod dal wiecej, niz
    ///             karawana zaplacila zoldu); ujemna = zold z kiesy, nie dlug. Dlug doplat rosnie o te kwote.
    ///   wyplata 259 - ta sama kwota co dotad (Formula: min(wartosc - kapital, kiesa - podloga)), ale najpierw jest SPLATA dlugu: splacone = min(dlug, wyplata),
    ///             zysk = wyplata - splacone. Rownowaznie: zysk = max(0, min(wartosc - kapital - dlug, kiesa - podloga - splacone)) - tylko nadwyzka ponad kapital
    ///             i niezwrocone doplaty. Gotowka do rodu ta sama (nic z niczego, nic nie znika), zmienia sie co jest zyskiem: XP handlu, slawa Great Investor
    ///             i zdarzenie gracza tylko od zysku; komunikat gracza rozroznia splate i zysk.
    /// Istniejaca karawana gracza bez zapisu 602: dlug = doplaty - wyplaty od zakupu (rekord 259, linia "od zakupu"; Convoy of Amanda 18 000 - 9 690 = 8 310).
    /// Karawany lordow bez zapisu - dlug 0 (brak danych o dawnych doplatach). Zapis: klucz arm_602_dlug (id|dlug|doplaty|splacone).
    /// Wylaczony klucz - bez licznika i bez podzialu (wszystko jak dotad). Wyjatek per wywolanie - licznik potkniec 259.
    /// </summary>
    internal static partial class CaravanSettle
    {
        private const string P602 = "Karawany rodow - doplaty rodu i wyplata zysku (602): ";

        private sealed class DebtRec { public long Debt, TopAll, RepAll, DTop, DRep, DPro; }

        private static readonly Dictionary<string, DebtRec> _debt = new Dictionary<string, DebtRec>(StringComparer.Ordinal);
        private static int _debtImp, _debtImpBad, _debtSeeded;
        private static bool _debtHad;
        // doba (linia swiata 259)
        private static int _d602TopN, _d602RepN, _d602ProN, _d602HeldN;
        private static long _d602Top, _d602Rep, _d602Pro;
        // okno rozliczenia rodu (DailyTickClan) - dowolny rod
        private static Clan _t602Clan;
        private static readonly Dictionary<MobileParty, int> _t602Purse = new Dictionary<MobileParty, int>();
        private static readonly Dictionary<MobileParty, int> _t602Pay = new Dictionary<MobileParty, int>();

        internal static bool TopOn { get { var s = S; return s != null && s.CaravanPayoutAfterTopUps; } }

        private static void Reset602()
        {
            lock (_debt) { _debt.Clear(); _debtImp = _debtImpBad = _debtSeeded = 0; _debtHad = false; }
            lock (_lk) { _d602TopN = _d602RepN = _d602ProN = _d602HeldN = 0; _d602Top = _d602Rep = _d602Pro = 0; }
            _t602Clan = null; _t602Purse.Clear(); _t602Pay.Clear();
        }

        /// <summary>Dlug startowy karawany bez rekordu 602: karawana rodu gracza z rekordem 259 - doplaty - wyplaty od zakupu; inaczej 0.</summary>
        private static long Seed602(MobileParty mp)
        {
            try
            {
                if (mp.ActualClan != Clan.PlayerClan) return 0;
                CarRec r;
                if (_cars.TryGetValue(mp.StringId, out r) && r != null) return Math.Max(0L, r.Topup - r.Paid);
            }
            catch { }
            return 0;
        }

        private static DebtRec Debt602(MobileParty mp, bool create)
        {
            if (mp == null || mp.StringId == null) return null;
            DebtRec d;
            lock (_debt) { if (_debt.TryGetValue(mp.StringId, out d) || !create) return d; }
            long seed = Seed602(mp);
            lock (_debt)
            {
                if (_debt.TryGetValue(mp.StringId, out d)) return d;
                d = new DebtRec { Debt = seed };
                _debt[mp.StringId] = d;
            }
            if (seed > 0) lock (_lk) _debtSeeded++;
            return d;
        }

        /// <summary>Compute (tylko odczyt): dlug doplat karawany teraz (bez rekordu - dlug startowy, bez zapisu).</summary>
        private static long DebtNow(MobileParty mp)
        {
            var d = Debt602(mp, false);
            if (d != null) lock (_debt) return d.Debt;
            return mp != null && mp.StringId != null ? Seed602(mp) : 0;
        }

        /// <summary>IncomePrefix (po zdjeciu kiesy): splata dlugu z wyplaty; zwraca splacone. Liczniki doby.</summary>
        private static int Settle602(MobileParty mp, Calc c, int moved)
        {
            if (!TopOn) return 0;
            int rep = 0;
            if (moved > 0)
            {
                var d = Debt602(mp, true);
                if (d != null)
                    lock (_debt)
                    {
                        rep = (int)Math.Min(d.Debt, (long)moved);
                        d.Debt -= rep; d.RepAll += rep; d.DRep += rep; d.DPro += moved - rep;
                    }
            }
            lock (_lk)
            {
                if (rep > 0) { _d602RepN++; _d602Rep += rep; }
                if (moved - rep > 0) { _d602ProN++; _d602Pro += moved - rep; }
                else if (rep > 0) _d602HeldN++;   // recenzja 602: cala wyplata poszla na splate doplat (zysk 0 przez dlug); brak gotowki (moved 0) nie liczy sie tu
            }
            Note602Pay(mp, moved);
            return rep;
        }

        private static void Note602Pay(MobileParty mp, int moved)
        {
            if (_t602Clan == null || moved <= 0 || !_t602Purse.ContainsKey(mp)) return;
            int p0; _t602Pay.TryGetValue(mp, out p0); _t602Pay[mp] = p0 + moved;
        }

        /// <summary>TickPre (kazdy rod): kiesy karawan rozliczanych przez 259 przed rozliczeniem rodu.</summary>
        private static void Tick602Pre(Clan c)
        {
            _t602Clan = null; _t602Purse.Clear(); _t602Pay.Clear();
            try
            {
                if (c == null || !TopOn || !_wIncome || !On || !Live) return;
                foreach (var mp in ClanCaravans(c)) if (Classify(mp) == WOk) _t602Purse[mp] = mp.PartyTradeGold;
                if (_t602Purse.Count > 0) _t602Clan = c;
            }
            catch (Exception e) { _t602Clan = null; _t602Purse.Clear(); Stumble("Tick602Pre", e); }
        }

        /// <summary>TickPost (kazdy rod, przed czescia gracza): doplata = kiesa po - kiesa przed + wyplata 259 w oknie, gdy dodatnia.</summary>
        private static void Tick602Post(Clan c)
        {
            try
            {
                if (_t602Clan == null || c != _t602Clan) return;
                foreach (var kv in _t602Purse)
                {
                    try
                    {
                        var mp = kv.Key;
                        if (mp == null || !mp.IsActive) continue;
                        int pay; _t602Pay.TryGetValue(mp, out pay);
                        long top = (long)mp.PartyTradeGold - kv.Value + pay;
                        if (top <= 0) continue;
                        var d = Debt602(mp, true);
                        if (d == null) continue;
                        lock (_debt) { d.Debt += top; d.TopAll += top; d.DTop += top; }
                        lock (_lk) { _d602TopN++; _d602Top += top; }
                    }
                    catch (Exception e) { Stumble("Tick602Post(karawana)", e); }
                }
            }
            catch (Exception e) { Stumble("Tick602Post", e); }
            finally { _t602Clan = null; _t602Purse.Clear(); _t602Pay.Clear(); }
        }

        /// <summary>Linia swiata 259 (Daily, pod _lk): liczniki doby 602; zeruje.</summary>
        private static void DayText602(StringBuilder sb)
        {
            long all = 0; int n = 0, cnt;
            lock (_debt) { cnt = _debt.Count; foreach (var d in _debt.Values) if (d.Debt > 0) { n++; all += d.Debt; } }
            sb.Append(" | klucz Caravan Payout After Top Ups ").Append(TopOn ? "TAK" : "NIE").Append("): doplaty dzis ").Append(_d602TopN).Append(" za ").Append(_d602Top)
              .Append(", splacone ").Append(_d602RepN).Append(" za ").Append(_d602Rep).Append(", wyplata zysku ").Append(_d602ProN).Append(" za ").Append(_d602Pro)
              .Append(", zysk wstrzymany dlugiem ").Append(_d602HeldN).Append(" | dlug razem ").Append(all).Append(" w ").Append(n).Append(" karawanach (rekordow ").Append(cnt)
              .Append(", z zapisu ").Append(_debtImp).Append(", bledne ").Append(_debtImpBad).Append(_debtHad ? "" : ", brak klucza arm_602_dlug").Append(", startowych z rekordu gracza ").Append(_debtSeeded).Append(')');
            _d602TopN = _d602RepN = _d602ProN = _d602HeldN = 0; _d602Top = _d602Rep = _d602Pro = 0;
        }

        /// <summary>PlayerDaily: czesc linii karawany gracza (bez zerowania - zeruje Daily602).</summary>
        private static string Line602(MobileParty mp)
        {
            if (!TopOn) return "";
            var d = Debt602(mp, false);
            if (d == null) return " | 602 doplaty rodu: dlug " + Seed602(mp) + " (bez rekordu)";
            lock (_debt)
                return " | 602 doplaty rodu: dlug " + d.Debt + " (dzis: doplata +" + d.DTop + ", splacone " + d.DRep + ", wyplata zysku " + d.DPro
                       + "; od zapisu 602: doplaty " + d.TopAll + ", splacone " + d.RepAll + ")";
        }

        /// <summary>PlayerDaily: splacone i zysk dzis oraz dlug (komunikat).</summary>
        private static void Day602(MobileParty mp, out long rep, out long debt)
        {
            rep = 0; debt = 0;
            var d = Debt602(mp, false);
            if (d == null) return;
            lock (_debt) { rep = d.DRep; debt = d.Debt; }
        }

        /// <summary>Daily (po PlayerDaily): zero licznikow dnia, rekordy karawan, ktorych juz nie ma.</summary>
        private static void Daily602()
        {
            // recenzja 602: klucz WYL - bez rekordow, zeby po ponownym wlaczeniu dlug odtworzyl sie od nowa (gracz: doplaty - wyplaty od zakupu,
            // lordowie 0), a nie z nieaktualnego rekordu bez doplat i wyplat z okresu wylaczenia
            if (!TopOn) { lock (_debt) _debt.Clear(); return; }
            var live = new HashSet<string>(StringComparer.Ordinal);
            foreach (var mp in MobileParty.AllCaravanParties) if (mp != null && mp.IsActive && mp.StringId != null) live.Add(mp.StringId);
            lock (_debt)
            {
                var gone = new List<string>();
                foreach (var kv in _debt) { if (!live.Contains(kv.Key)) gone.Add(kv.Key); else { kv.Value.DTop = kv.Value.DRep = kv.Value.DPro = 0; } }
                foreach (var k in gone) _debt.Remove(k);
            }
        }

        internal static string Export602()
        {
            var sb = new StringBuilder(256);
            var inv = CultureInfo.InvariantCulture;
            lock (_debt)
                foreach (var kv in _debt)
                    sb.Append(kv.Key).Append('|').Append(kv.Value.Debt.ToString(inv)).Append('|').Append(kv.Value.TopAll.ToString(inv)).Append('|').Append(kv.Value.RepAll.ToString(inv)).Append('\n');
            return sb.ToString();
        }

        internal static void Import602(string s)
        {
            lock (_debt)
            {
                _debt.Clear(); _debtImp = _debtImpBad = 0; _debtHad = s != null;
                if (string.IsNullOrEmpty(s)) return;
                foreach (var line in s.Split('\n'))
                {
                    if (line.Length == 0) continue;
                    var p = line.Split('|');
                    long a, b, c;
                    if (p.Length == 4 && p[0].Length > 0 && long.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out a) && a >= 0
                        && long.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out b) && long.TryParse(p[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out c))
                    { _debt[p[0]] = new DebtRec { Debt = a, TopAll = b, RepAll = c }; _debtImp++; }
                    else _debtImpBad++;
                }
            }
        }
    }
}
