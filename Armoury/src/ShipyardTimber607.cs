using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace Armoury
{
    /// <summary>
    /// 607 DREWNO STOCZNI (Jeff 16.11: "7 napraw brak drewna (w stoczniach)"). Klucz ShipyardTimberOrders (dziala przy A17ShipyardBuildsFromTimber).
    /// Dowod: log Jeffa Armoury-2026-11-16_22-20-38.log, "Stocznie (A17 F5): dzien 109424" - chciane 320, brak drewna 119, brak nadwyzki kasy 51,
    /// proby pominiete TYLKO przez zapas rzemiosla 82 (z 119). NavalDLC ShipProductionCampaignBehavior.DailyTickTown (:67-91): port ponizej limitu z szansa 0.5
    /// wola CreateShip do 10 razy - prefiks A17 odmawia bez dodania statku, wiec 1 port = 10 prob; 119 prob to ok. 12 portow na dobe.
    /// Przyczyna: popyt stoczni na drewno byl dla rynku niewidzialny. (1) zapas docelowy karawan (CaravanBulk.Target) liczy drewno "BEZ budow" - port
    /// z polka na zapasie rzemiosla nie ma braku, karawana nie dowozi; (2) kontrakty i wozy kupcow 174 (MaterialOrders) ruszaja na sygnal braku warsztatow
    /// albo punkt zamowienia rzemiosla - stocznia go nie dawala (kontrakty doby: drewno 0); (3) cena drewna (RawPrice: popyt = mieszczanie + rzemioslo)
    /// nie znala stoczni - drewno po ok. 5 d (linia "Budynki (338)": "ceny miast: drewno 5.1"), wiec kontrakt nie mial marzy. Na swiecie drewna dosc
    /// (polki miast 19 642, zapas rzemiosla 7 518 - "Roboty ludu (P2)"), lezy nie tam.
    /// Regula (rynkowa, bez drewna z niczego): stocznia, ktorej zabraklo drewna na kadlub, sklada ZAMOWIENIE = pnie tego kadluba (pierwszy brak doby;
    /// zostaje do zbudowania, zapelnienia portu albo 30 dob bez proby). Zamowienie podnosi: zapas docelowy karawan portu do (zapas rzemiosla + pnie) -
    /// karawany BK dowoza i sprzedaja za kase miasta; ilosc kontraktu / wozu kupcow 174 do tego samego poziomu (sygnal braku MaterialOrders.NoteMiss);
    /// popyt ceny drewna w porcie o pnie / CaravanBulkStockDays na dobe - cena rosnie, poki statek nie powstanie. Placi kasa miasta ponad zapas kupcow
    /// (te same sciezki co kazdy surowiec), stocznia bierze dalej tylko ponad zapas rzemiosla (m103 P7a bez zmian).
    /// Linia doby "Stocznie drewno (607)": porty (rozne, nie proby) z brakiem drewna / kasy przed i po, zamowienia, zamowione i dowiezione pnie.
    /// Stan zamowien nie idzie do zapisu: po wczytaniu stocznia sklada je od nowa przy pierwszym braku (zapis zgodny wstecz).
    /// </summary>
    internal static class ShipyardTimber607
    {
        private struct Ord { public int Logs; public int Day; public int Arrived; }

        private const int ExpireDays = 30;
        private static readonly object _lock = new object();
        private static readonly Dictionary<Town, Ord> _ord = new Dictionary<Town, Ord>();
        // liczniki doby (od ostatniego Daily)
        private static readonly HashSet<Town> _tried = new HashSet<Town>(), _noWood = new HashSet<Town>(), _noGold = new HashSet<Town>(), _built = new HashSet<Town>(), _full = new HashSet<Town>();
        private static long _new, _doneBuilt, _doneFull, _expired, _ordered, _arrCaravan, _arrContract, _arrCart;
        private static int _stumble, _stumbleAll;
        private static bool _err;
        private static ItemObject _wood;

        private static Settings S { get { return Settings.Current; } }
        internal static bool On { get { var s = S; return s != null && s.ShipyardTimberOrders && s.A17ShipyardBuildsFromTimber; } }

        internal static void Reset()
        {
            lock (_lock) { _ord.Clear(); }
            _tried.Clear(); _noWood.Clear(); _noGold.Clear(); _built.Clear(); _full.Clear();
            _new = _doneBuilt = _doneFull = _expired = _ordered = _arrCaravan = _arrContract = _arrCart = 0;
            _stumble = _stumbleAll = 0; _err = false; _wood = null;
        }

        private static void Stumble(string where, Exception e)
        {
            _stumble++; _stumbleAll++;
            if (!_err) { _err = true; Log.Error("ShipyardTimber607." + where, e); }   // raz na sesje, reszta w liczniku linii
        }

        private static int Today { get { return (int)CampaignTime.Now.ToDays; } }

        internal static ItemObject Wood
        {
            get
            {
                if (_wood == null) { try { _wood = MBObjectManager.Instance.GetObject<ItemObject>("hardwood"); } catch { } }
                return _wood;
            }
        }

        // ------------------------------------------------------------ zdarzenia stoczni (A17Fix.ShipPre) - liczone takze przy wylaczonym kluczu (pomiar przed)
        internal static void NoteTry(Town t) { if (t != null) _tried.Add(t); }

        internal static void NoteFull(Town t)
        {
            if (t == null) return;
            _full.Add(t);
            try { lock (_lock) { if (_ord.Remove(t)) _doneFull++; } } catch (Exception e) { Stumble("NoteFull", e); }
        }

        internal static void NoteNoGold(Town t) { if (t != null) _noGold.Add(t); }

        /// <summary>Brak drewna na kadlub za logs pni: zamowienie (pierwszy brak) albo odswiezenie daty; sygnal braku dla kontraktow 174.</summary>
        internal static void NoteNoWood(Town t, int logs)
        {
            if (t == null) return;
            _noWood.Add(t);
            if (!On || logs <= 0) return;
            try
            {
                int day = Today;
                lock (_lock)
                {
                    Ord o;
                    if (_ord.TryGetValue(t, out o)) { o.Day = day; _ord[t] = o; }
                    else { _ord[t] = new Ord { Logs = logs, Day = day, Arrived = 0 }; _new++; }
                }
                var w = Wood;
                if (w != null) MaterialOrders.NoteMiss(t, w);   // kontrakt / woz kupcow 174 przy nastepnym Daily (ilosc - YardLack)
            }
            catch (Exception e) { Stumble("NoteNoWood", e); }
        }

        internal static void NoteBuilt(Town t)
        {
            if (t == null) return;
            _built.Add(t);
            try { lock (_lock) { if (_ord.Remove(t)) _doneBuilt++; } } catch (Exception e) { Stumble("NoteBuilt", e); }
        }

        // ------------------------------------------------------------ odczyt dla rynku (tylko odczyt, bez alokacji)
        /// <summary>Pnie zamowienia stoczni w porcie (0 - brak zamowienia albo klucz wylaczony).</summary>
        internal static int Logs(Town t)
        {
            if (t == null || _ord.Count == 0 || !On) return 0;
            try { lock (_lock) { Ord o; return _ord.TryGetValue(t, out o) ? o.Logs : 0; } }
            catch { return 0; }
        }

        /// <summary>Polka drewna, przy ktorej stocznia zbuduje zamowiony kadlub: zapas rzemiosla (gdy stocznia go zostawia - ShipyardWoodAboveCraftStock;
        /// BuildFunding.WoodReserve - sam odczyt, bez licznikow) + pnie zamowienia. 0 - brak zamowienia.</summary>
        internal static int ShelfNeed(Town t)
        {
            int logs = Logs(t);
            if (logs <= 0) return 0;
            int hold = 0;
            try { if (A17Fix.ShipWoodHoldOn && t.Settlement != null && Wood != null) hold = Math.Max(0, BuildFunding.WoodReserve(t.Settlement, Wood)); }
            catch (Exception e) { Stumble("ShelfNeed", e); }
            return hold + logs;
        }

        /// <summary>Popyt stoczni do ceny drewna (sztuki na dobe): pnie zamowienia rozlozone na CaravanBulkStockDays (ten sam horyzont co zapas docelowy).</summary>
        internal static float DemandPerDay(Town t)
        {
            int logs = Logs(t);
            if (logs <= 0) return 0f;
            var s = S;
            return logs / Math.Max(1f, s != null ? s.CaravanBulkStockDays : 10f);
        }

        // ------------------------------------------------------------ dowoz (tylko licznik linii; towar idzie sciezkami gry i 174)
        internal const int ByCaravan = 0, ByContract = 1, ByCart = 2;

        internal static void NoteArrived(Town t, int n, int how)
        {
            if (t == null || n <= 0 || _ord.Count == 0) return;
            try
            {
                lock (_lock)
                {
                    Ord o;
                    if (!_ord.TryGetValue(t, out o)) return;
                    o.Arrived += n; _ord[t] = o;
                }
                if (how == ByCaravan) _arrCaravan += n; else if (how == ByContract) _arrContract += n; else _arrCart += n;
            }
            catch (Exception e) { Stumble("NoteArrived", e); }
        }

        internal static void NoteOrdered(int n) { if (n > 0) _ordered += n; }

        // ------------------------------------------------------------ doba
        internal static void Daily()
        {
            int day = Today;
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder(900);
            try
            {
                int act = 0; long logsAll = 0, shelfAll = 0, needAll = 0;
                var worst = new List<KeyValuePair<Town, int>>();
                lock (_lock)
                {
                    if (_ord.Count > 0)
                    {
                        var drop = new List<Town>();
                        foreach (var kv in _ord) if (kv.Key == null || kv.Key.Settlement == null || day - kv.Value.Day > ExpireDays) drop.Add(kv.Key);
                        foreach (var t in drop) { _ord.Remove(t); _expired++; }
                    }
                }
                var w = Wood;
                List<KeyValuePair<Town, Ord>> snap;
                lock (_lock) { snap = new List<KeyValuePair<Town, Ord>>(_ord); }
                foreach (var kv in snap)
                {
                    var t = kv.Key;
                    act++; logsAll += kv.Value.Logs;
                    int need = ShelfNeed(t);
                    int shelf = w != null && t.Settlement != null && t.Settlement.ItemRoster != null ? t.Settlement.ItemRoster.GetItemNumber(w) : 0;
                    shelfAll += shelf; needAll += need;
                    worst.Add(new KeyValuePair<Town, int>(t, need - shelf));
                }
                worst.Sort((a, b) => b.Value.CompareTo(a.Value));
                sb.Append("Stocznie drewno (607): dzien ").Append(day).Append(" | klucz ShipyardTimberOrders ").Append(On ? "TAK" : "NIE")
                  .Append(" | porty (rozne, nie proby) probujace budowac ").Append(_tried.Count).Append(": zbudowaly ").Append(_built.Count)
                  .Append(", stoja z braku drewna ").Append(_noWood.Count).Append(", z braku kasy na place ").Append(_noGold.Count).Append(", pelne ").Append(_full.Count)
                  .Append(" (proby tej samej doby - linia Stocznie (A17 F5); NavalDLC wola stocznie do 10 razy na dobe)")
                  .Append(" | zamowienia stoczni: czynne ").Append(act).Append(" (pni ").Append(logsAll).Append("), nowe ").Append(_new)
                  .Append(", zamkniete budowa ").Append(_doneBuilt).Append(", port pelny ").Append(_doneFull).Append(", wygasle (").Append(ExpireDays).Append(" dob bez proby) ").Append(_expired)
                  .Append(" | drewno do portow z zamowieniem: zamowione kontraktem / wozem kupcow 174 ").Append(_ordered).Append(" szt., dowiezione - karawany ").Append(_arrCaravan)
                  .Append(", kontrakty ").Append(_arrContract).Append(", wozy ").Append(_arrCart)
                  .Append(" | polki tych portow ").Append(shelfAll).Append(" szt. wobec potrzeby stoczni (zapas rzemiosla + pnie) ").Append(needAll)
                  .Append(" | najwiekszy brak: ");
                int k = 0;
                foreach (var kv in worst)
                {
                    if (k >= 4 || kv.Value <= 0) break;
                    if (k > 0) sb.Append(", ");
                    sb.Append(kv.Key.Name != null ? kv.Key.Name.ToString() : kv.Key.StringId).Append(" ").Append(kv.Value);
                    k++;
                }
                if (k == 0) sb.Append("-");
                sb.Append(" | potkniecia dzis ").Append(_stumble).Append(" (razem ").Append(_stumbleAll).Append(").");
            }
            catch (Exception e) { Stumble("Daily", e); }
            if (sb.Length > 0) Log.Info(sb.ToString());
            _tried.Clear(); _noWood.Clear(); _noGold.Clear(); _built.Clear(); _full.Clear();
            _new = _doneBuilt = _doneFull = _expired = _ordered = _arrCaravan = _arrContract = _arrCart = 0;
            _stumble = 0;
        }
    }
}
