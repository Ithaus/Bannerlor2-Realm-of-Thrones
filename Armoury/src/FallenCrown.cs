using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace Armoury
{
    /// <summary>
    /// A14 / G14 (audyt integracji 14.10, obieg Z2; drobne2) - SKARBIEC KROLESTWA, KTORE UPADA. Klucz FallenCrownTreasury (wylaczony = stan 449d453: skarbiec
    /// wypada ze swiata z krolestwem - linia "w cieniu" mowi, ile i komu by poszlo).
    ///
    /// DOWOD: gra konczy krolestwo bez osad w tym samym zdarzeniu zmiany pana ostatniej twierdzy (FactionDiscontinuationCampaignBehavior.OnSettlementOwnerChanged ->
    /// DiscontinueKingdom: rody wychodza, DestroyKingdomAction) albo Diplomacy przy pokoju (SoftlyDestroyKingdomAction); KingdomBudgetWallet zostaje na martwym
    /// krolestwie, ksiega liczy go jako ujscie ("skarbce upadlych krolestw", CirculationWindows.OnKingdomDestroyed), dlug Banku przepada (CrownBorrow, "Bank stracil").
    /// Bieg dwuletni W50: House Targaryen, Aegon d109294 (pokoj z Volantis) -682 021, Stormlands d109371 -575 987, dlug 90 826; razem 7 upadkow, 1.26 mln zl
    /// i 107 929 dlugu; 6 z 7 upadkow tuz po pokoju (linia E7/0 "POKOJ" w tej samej sekundzie co "KROLESTWO ZNISZCZONE" - Diplomacy, krolestwo bez lenn). Nasluchy gry biegna od OSTATNIO dopisanego (MbEvent), wiec przy szturmie ostatniej twierdzy-stolicy nasz L5b-1 (CapitalTreasury) bierze
    /// 1/3 nadwyzki, a zapas wojny i reszta i tak przepadaja chwile pozniej.
    ///
    /// REGULA (nasluch KingdomDestroyedEvent dopisany PO ksiedze obiegu - biegnie PRZED nia, ksiega widzi skarbiec juz pusty):
    ///  1. dlug korony w Banku pierwszy (CrownBorrow.RepayOnFall: skarbiec -> kapital Banku, do wysokosci skarbca);
    ///  2. reszta - komu: (a) krolestwo upada w oknie szturmu swojej twierdzy (CapitalTreasury.SiegeWinnerOf) - do zdobywcy: skarbiec jego krolestwa (migawka 165
    ///     przesunieta jak L5b-1), zdobywca bez krolestwa - kiesa glowy jego rodu; Inni - nie (trup monety nie bierze, dalej (b)); (b) upadek przy stole pokoju
    ///     (pokoj z krolestwem k w tej samej godzinie - Diplomacy konczy krolestwo bez lenn przy pokoju) - do skarbca drugiej strony tego pokoju (zwyciezca wojny);
    ///     (c) inaczej (smierc wladcy, bunt, upadek bez szturmu i pokoju) - do kiesy glowy rodu panujacego (rod wychodzi z krolestwa zywy - dwor wywozi skarbiec);
    ///     (c2) 613b (klucz FallenCrownTreasuryToHeir): nikt z (a)-(c) - do skarbca krolestwa, do ktorego przeszla wiekszosc rodow upadlego (rody, ktore wyszly z niego
    ///     w ostatniej dobie przed upadkiem i dalej sa w tym krolestwie; wiecej rodow wygrywa, remis - wiecej lenn, potem StringId). Liczba RODOW, nie sila ani lenna:
    ///     Jeff "do ktorego przeszla wiekszosc jego rodow"; lenna rozstrzygaja tylko remis. Dowod: Renly d109370 (RenlyDeathEvent: rod panujacy zniszczony, rody ->
    ///     Dragonstone, Buckler -> King's Landing; S11: 11 z 12 rodow z lennem do Dragonstone) - skarbiec 640 023 poszedl do Banku, bo nie bylo zywej glowy dworu;
    ///     (d) brak zywego odbiorcy - do kapitalu Banku (nic nie znika).
    /// 613b ZWROT (klucz FallenCrownRefund613): jednorazowo przy wczytaniu kampanii, w ktorej Stormlands juz upadlo (przed 613b) - 640 023 z kapitalu Banku do skarbca
    ///     Dragonstone (wladca Stannis lord_1_11), najwyzej tyle, ile Bank ma; flaga w zapisie arm_613b_refund; Stormlands zywe przy wczytaniu = nie dotyczy (flaga od razu).
    /// OBIEG: skarbiec -> Bank / skarbiec / kiesa w jednej chwili, zdjete = dopisane (kontrola w linii); "Pieniadz swiata" bez zmiany (odbiorcy sa w swiecie, skarbiec
    /// wypada pusty). Linia "Skarbiec upadlego krolestwa (G14)" przy kazdym upadku z niepustym skarbcem. Stan: pamiec rodow panujacych (pamiec sesji, bez zapisu).
    /// Wyjatek per zdarzenie - licznik potkniec w linii, bez globalnego wylacznika.
    /// </summary>
    internal static class FallenCrown
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly Dictionary<string, Clan> _ruler = new Dictionary<string, Clan>(StringComparer.Ordinal);   // id krolestwa -> rod panujacy w chwili wyjscia
        private static readonly Dictionary<string, KeyValuePair<IFaction, double>> _peace = new Dictionary<string, KeyValuePair<IFaction, double>>(StringComparer.Ordinal);   // id krolestwa -> druga strona ostatniego pokoju, godzina
        private static int _stumbles;
        private static readonly HashSet<string> _err = new HashSet<string>();
        private static readonly Dictionary<string, List<KeyValuePair<Clan, double>>> _left = new Dictionary<string, List<KeyValuePair<Clan, double>>>(StringComparer.Ordinal);   // 613b: id krolestwa -> rody, ktore z niego wyszly, godzina (ostatnie 48 h; pamiec sesji)
        private const double HeirWindowHours = 24.0;   // 613b: rody wychodza w tej samej chwili co upadek (DiscontinueKingdom, RenlyDeathEvent) - doba z zapasem
        private static bool _refundDone;               // 613b: zwrot 640 023 zrobiony albo nie dotyczy (zapis arm_613b_refund)
        internal const long Refund613Amount = 640023;  // log Jeffa Armoury-2026-11-16_16-31-45.log:40017 "reszta 640023 -> kapital Banku (brak zywego odbiorcy)"

        internal static bool On { get { var s = Settings.Current; return s != null && s.FallenCrownTreasury; } }
        internal static bool HeirOn { get { var s = Settings.Current; return s != null && s.FallenCrownTreasuryToHeir; } }

        private static string _refundMsg;              // recenzja 613b: komunikat zwrotu - pokazany w pierwszej godzinie gry (przy starcie sesji ginie na ekranie wczytywania)
        internal static void Reset() { _ruler.Clear(); _peace.Clear(); _stumbles = 0; _err.Clear(); _left.Clear(); _refundDone = false; _refundMsg = null; }

        /// <summary>Recenzja 613b: pierwsza godzina po wczytaniu - komunikat zwrotu dla gracza (raz). Nie rzuca.</summary>
        internal static void Hourly()
        {
            if (_refundMsg == null) return;
            string m = _refundMsg; _refundMsg = null;
            try { Log.Player(m); } catch (Exception e) { Stumble("Refund613(wiadomosc)", e); }
        }

        /// <summary>613b: zapis flagi zwrotu "1"/"0"; brak klucza (stary zapis) = zwrot jeszcze nie sprawdzony.</summary>
        internal static string ExportRefund() { return _refundDone ? "1" : "0"; }
        internal static void ImportRefund(string v) { _refundDone = v == "1"; }

        /// <summary>Nasluch MakePeace: ostatni pokoj kazdego krolestwa (druga strona i godzina) - upadek przy stole pokoju (b). Tylko pamiec.</summary>
        internal static void OnMakePeace(IFaction a, IFaction b, MakePeaceAction.MakePeaceDetail detail)
        {
            try
            {
                double h = CampaignTime.Now.ToHours;
                var ka = a as Kingdom; var kb = b as Kingdom;
                if (ka != null && ka.StringId != null) _peace[ka.StringId] = new KeyValuePair<IFaction, double>(b, h);
                if (kb != null && kb.StringId != null) _peace[kb.StringId] = new KeyValuePair<IFaction, double>(a, h);
            }
            catch (Exception e) { Stumble("OnMakePeace", e); }
        }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            try { if (_err.Add(where)) Log.Error("FallenCrown." + where, e); } catch { }
        }

        private static string Nm(IFaction f) { try { return f != null && f.Name != null ? f.Name.ToString() : "-"; } catch { return "?"; } }

        /// <summary>Nasluch OnClanChangedKingdomEvent: rod panujacy wychodzi z krolestwa (gra przy DiscontinueKingdom zeruje RulingClan dopiero PO wyjsciu rodow) -
        /// zapamietany jako dwor krolestwa. Tylko pamiec.</summary>
        internal static void OnClanChangedKingdom(Clan clan, Kingdom oldKingdom, Kingdom newKingdom, ChangeKingdomAction.ChangeKingdomActionDetail detail, bool notify)
        {
            try
            {
                if (clan != null && oldKingdom != null && oldKingdom.StringId != null && ReferenceEquals(oldKingdom.RulingClan, clan)) _ruler[oldKingdom.StringId] = clan;
                // 613b: kazdy rod wychodzacy z krolestwa (dokad poszedl - czytane przy upadku z clan.Kingdom); stare wpisy (> 48 h) wycinane
                if (clan != null && oldKingdom != null && oldKingdom.StringId != null && !ReferenceEquals(oldKingdom, newKingdom))
                {
                    double h = CampaignTime.Now.ToHours;
                    List<KeyValuePair<Clan, double>> l;
                    if (!_left.TryGetValue(oldKingdom.StringId, out l)) { l = new List<KeyValuePair<Clan, double>>(); _left[oldKingdom.StringId] = l; }
                    l.RemoveAll(x => h - x.Value > 2 * HeirWindowHours);
                    l.Add(new KeyValuePair<Clan, double>(clan, h));
                }
            }
            catch (Exception e) { Stumble("OnClanChangedKingdom", e); }
        }

        /// <summary>613b: krolestwo, do ktorego przeszla wiekszosc rodow upadajacego `k` (rody wychodzace w ostatniej dobie, ktore dalej w nim sa); null - brak.
        /// Liczba rodow, remis - lenna, potem StringId. Krolestwo Innych - nie (monety nie bierze). Nie rzuca.</summary>
        private static Kingdom HeirOf(Kingdom k, out int nBest, out int nAll, out int fBest, out string tally)
        {
            nBest = 0; nAll = 0; fBest = 0; tally = "";
            try
            {
                List<KeyValuePair<Clan, double>> l;
                if (k == null || k.StringId == null || !_left.TryGetValue(k.StringId, out l)) return null;
                double now = CampaignTime.Now.ToHours;
                var seen = new HashSet<string>(StringComparer.Ordinal);
                var cnt = new Dictionary<Kingdom, int[]>();
                for (int i = l.Count - 1; i >= 0; i--)
                {
                    var c = l[i].Key;
                    if (c == null || c.StringId == null || now - l[i].Value > HeirWindowHours || !seen.Add(c.StringId)) continue;
                    nAll++;
                    if (c.IsEliminated) continue;
                    var nk = c.Kingdom;
                    if (nk == null || nk.IsEliminated || ReferenceEquals(nk, k)) continue;
                    bool undead = false;
                    try { undead = nk.RulingClan != null && ClanIncomeBook.IsUndeadClan(nk.RulingClan); } catch { undead = false; }
                    if (undead) continue;
                    int[] r;
                    if (!cnt.TryGetValue(nk, out r)) { r = new int[2]; cnt[nk] = r; }
                    r[0]++;
                    try { r[1] += c.Fiefs != null ? c.Fiefs.Count : 0; } catch { }
                }
                Kingdom best = null;
                var sb = new StringBuilder();
                foreach (var kv in cnt)
                {
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append(Nm(kv.Key)).Append(' ').Append(kv.Value[0]).Append(" (lenna ").Append(kv.Value[1]).Append(')');
                    if (best == null || kv.Value[0] > nBest || (kv.Value[0] == nBest && (kv.Value[1] > fBest || (kv.Value[1] == fBest && string.CompareOrdinal(kv.Key.StringId, best.StringId) < 0))))
                    { best = kv.Key; nBest = kv.Value[0]; fBest = kv.Value[1]; }
                }
                tally = sb.ToString();
                return best;
            }
            catch (Exception e) { Stumble("HeirOf", e); return null; }
        }

        private static Kingdom FindKingdom(string id)
        {
            foreach (var x in Kingdom.All) if (x != null && x.StringId == id) return x;
            return null;
        }

        /// <summary>613b ZWROT: przy starcie sesji (po wczytaniu zapisu) - raz na kampanie (flaga arm_613b_refund). Skarbiec Renly'ego (640 023) poszedl przed 613b
        /// do kapitalu Banku (brak zywego odbiorcy); teraz z kapitalu Banku do skarbca Dragonstone (krol Stannis), najwyzej tyle, ile Bank ma. Obieg: Bank -x, skarbiec +x.
        /// Stormlands zywe przy wczytaniu (nowa kampania, zapis sprzed upadku) - nie dotyczy, flaga od razu (upadek pojdzie regula 613b). Nie rzuca.</summary>
        internal static void Refund613()
        {
            try
            {
                if (_refundDone) return;
                int day = (int)CampaignTime.Now.ToDays;
                const string tag = "Zwrot skarbca Renly'ego (613b): dzien ";
                Kingdom storm = FindKingdom("stormlands"), drag = FindKingdom("dragonstone");
                if (storm == null || !storm.IsEliminated)
                {
                    _refundDone = true;
                    Log.Info(tag + day + " | nie dotyczy: Stormlands " + (storm == null ? "brak w swiecie" : "istnieje") + " - upadek pojdzie regula 613b; flaga ustawiona.");
                    return;
                }
                var s = Settings.Current;
                string wait = null;
                Hero king = null;
                try { king = drag != null ? drag.Leader : null; } catch { king = null; }
                if (s == null || !s.FallenCrownRefund613) wait = "klucz Fallen Crown Refund 613 wylaczony";
                else if (!IronBank.On) wait = "Bank Zelazny wylaczony";
                else if (drag == null || drag.IsEliminated) wait = "krolestwo Dragonstone nie istnieje";
                else if (king == null || king.StringId != "lord_1_11" || !king.IsAlive) wait = "wladca Dragonstone to nie Stannis (" + (king != null ? king.Name.ToString() : "-") + ")";
                else if (IronBank.CapitalNow <= 0) wait = "Bank bez kapitalu";
                if (wait != null) { Log.Info(tag + day + " | CZEKA (" + wait + ") - flaga nie ustawiona, proba przy nastepnym wczytaniu."); return; }
                // recenzja 613b: zwrot tylko gdy Stormlands upadlo przez smierc Renly'ego (RenlyDeathEvent: najpierw ginie Renly i jego rod, potem rody odchodza,
                // na koncu krolestwo znika - skarbiec bez zywego odbiorcy do Banku). Upadek po szturmie / przy pokoju (Renly zywy albo rod zywy) - skarbiec poszedl
                // zdobywcy albo drugiej stronie, nie do Banku: nie dotyczy, flaga ustawiona (stan sie nie zmieni - upadek juz byl).
                Hero renly = null;
                foreach (var h in Hero.AllAliveHeroes) if (h != null && h.StringId == "lord_1_9") { renly = h; break; }
                if (renly == null) foreach (var h in Hero.DeadOrDisabledHeroes) if (h != null && h.StringId == "lord_1_9") { renly = h; break; }
                bool renlyFell = renly != null && !renly.IsAlive && (renly.Clan == null || renly.Clan.IsEliminated);
                if (!renlyFell)
                {
                    _refundDone = true;
                    Log.Info(tag + day + " | nie dotyczy: Stormlands upadlo, ale nie przez smierc Renly'ego (Renly " + (renly == null ? "brak w swiecie" : renly.IsAlive ? "zywy" : "martwy, rod zywy")
                             + ") - skarbiec nie poszedl wtedy do Banku; flaga ustawiona.");
                    return;
                }
                long cap0 = IronBank.CapitalNow;
                long amt = Math.Min(Refund613Amount, cap0);
                long w0 = drag.KingdomBudgetWallet;
                IronBank.CapitalAdd(-amt);
                IronBank.NoteCapitalOutNoLoss(amt);
                drag.KingdomBudgetWallet += (int)amt;
                long got = (long)drag.KingdomBudgetWallet - w0;
                CrownIncome.ShiftSnapshot(drag, got, 'k');                                   // przejety skarb, nie wplyw dnia
                _refundDone = true;
                long cap1 = IronBank.CapitalNow;
                Log.Info(tag + day + " | Stormlands upadlo przed 613b, skarbiec 640023 poszedl do kapitalu Banku | do zwrotu " + Refund613Amount + ", Bank ma " + cap0
                         + (amt < Refund613Amount ? " (mniej - zwrot tyle, ile ma)" : "") + " | kapital Banku " + cap0 + " -> " + cap1 + " | skarbiec " + Nm(drag) + " (krol " + king.Name + ") "
                         + w0 + " -> " + drag.KingdomBudgetWallet + " | kontrola: Bank -" + (cap0 - cap1) + ", skarbiec +" + got + " = " + (cap0 - cap1 - got) + " | flaga ustawiona | potkniecia " + _stumbles + '.');
                _refundMsg = "Renly's treasury, held by the Iron Bank, passes to King Stannis (" + got.ToString("N0", Inv) + " denars).";   // recenzja 613b: pokaze Hourly()
            }
            catch (Exception e) { Stumble("Refund613", e); }
        }

        private static Hero LiveHead(Clan c)
        {
            try { return c != null && !c.IsEliminated && c.Leader != null && c.Leader.IsAlive && !CirculationWindows.OutOfWorld(c.Leader) ? c.Leader : null; }
            catch { return null; }
        }

        /// <summary>Nasluch KingdomDestroyedEvent (dopisany po CirculationWindows.OnKingdomDestroyed - biegnie przed nim). Nie rzuca.</summary>
        internal static void OnKingdomDestroyed(Kingdom k)
        {
            try
            {
                if (k == null) return;
                long w0 = k.KingdomBudgetWallet;
                if (w0 <= 0) return;
                int day = (int)CampaignTime.Now.ToDays;
                bool on = On;
                Clan royal = null;
                try { royal = k.RulingClan; } catch { royal = null; }
                Clan mem;
                if ((royal == null || royal.IsEliminated) && k.StringId != null && _ruler.TryGetValue(k.StringId, out mem)) royal = mem;
                IFaction wf = CapitalTreasury.SiegeWinnerOf(k);
                bool atPeace = false;
                if (wf == null && k.StringId != null)
                {
                    KeyValuePair<IFaction, double> pz;
                    var pk = _peace.TryGetValue(k.StringId, out pz) ? pz.Key as Kingdom : null;
                    if (pk != null && !pk.IsEliminated && !ReferenceEquals(pk, k) && CampaignTime.Now.ToHours - pz.Value < 1.0) { wf = pk; atPeace = true; }
                }
                bool undead = false;
                try { var wc = wf as Clan; undead = wc != null && ClanIncomeBook.IsUndeadClan(wc); } catch { undead = false; }
                var wk = wf as Kingdom;
                if (wk != null && (wk.IsEliminated || ReferenceEquals(wk, k))) wk = null;
                Hero wHead = wf != null && wk == null && !undead ? LiveHead(wf as Clan) : null;
                Hero rHead = LiveHead(royal);
                double debt = CrownBorrow.DebtOf(k);
                // 613b: nikt z (a)-(c) - krolestwo, do ktorego przeszla wiekszosc rodow (klucz FallenCrownTreasuryToHeir; wylaczony - linia w cieniu, Bank jak dotad)
                Kingdom hk = null; int hN = 0, hAll = 0, hF = 0; string hTally = "";
                if (wk == null && wHead == null && rHead == null) hk = HeirOf(k, out hN, out hAll, out hF, out hTally);
                bool heirOn = HeirOn;
                string heirNote = hk != null ? "wiekszosc rodow - skarbiec krolestwa " + Nm(hk) + " (rodow " + hN + " z " + hAll + " wychodzacych w dobie, lenna " + hF + "; wszyscy: " + hTally + ")" : null;
                Kingdom rk = wk ?? (heirOn ? hk : null);                                   // krolestwo-odbiorca (zdobywca/pokoj albo 613b)
                // komu reszta (ten sam wybor przy kluczu i w cieniu)
                string to;
                if (wk != null) to = (atPeace ? "druga strona pokoju" : "zdobywca") + " - skarbiec krolestwa " + Nm(wk);
                else if (wHead != null) to = "zdobywca bez krolestwa - kiesa glowy rodu " + wHead.Name;
                else if (rHead != null) to = "dwor - kiesa glowy rodu panujacego " + Nm(royal) + " (" + rHead.Name + ")";
                else if (rk != null) to = "613b " + heirNote;
                else to = "kapital Banku (brak zywego odbiorcy)" + (heirNote != null ? " [613b W CIENIU - klucz Fallen Crown Treasury To Heir wylaczony; z kluczem: " + heirNote + "]" : "");
                string why = atPeace ? "upadek przy stole pokoju (pokoj z " + Nm(wf) + " w tej godzinie)"
                             : wf != null ? "szturm ostatniej twierdzy (zdobywca " + Nm(wf) + (undead ? ", Inni - monety nie biora" : "") + ")" : "upadek bez szturmu i bez pokoju (smierc wladcy, bunt, inne)";
                var sb = new StringBuilder(600);
                sb.Append("Skarbiec upadlego krolestwa (G14): dzien ").Append(day).Append(" | ").Append(Nm(k)).Append(" (").Append(k.StringId).Append(") | ").Append(why)
                  .Append(" | skarbiec ").Append(w0).Append(", dlug Banku ").Append((long)Math.Ceiling(debt));
                if (!on)
                {
                    sb.Append(" | W CIENIU (klucz Fallen Crown Treasury wylaczony) - skarbiec wypada ze swiata jak dotad; z kluczem: Bankowi ").Append(Math.Min(w0, (long)Math.Ceiling(debt)))
                      .Append(", reszta ").Append(Math.Max(0, w0 - (long)Math.Ceiling(debt))).Append(" -> ").Append(to).Append('.');
                    Log.Info(sb.ToString());
                    return;
                }
                // 1. dlug Banku
                long paid = CrownBorrow.RepayOnFall(k, w0);
                if (paid > 0) k.KingdomBudgetWallet -= (int)paid;
                long rest = Math.Max(0, (long)k.KingdomBudgetWallet);
                long moved = 0, got = 0;
                bool pGot = false;
                if (rest > 0)
                {
                    int ir = (int)Math.Min(int.MaxValue, rest);
                    k.KingdomBudgetWallet -= ir;                                  // najpierw skarbiec, potem odbiorca: odbiorca dostaje dokladnie to, co zeszlo
                    moved = ir;
                    if (rk != null)
                    {
                        long v0 = rk.KingdomBudgetWallet;
                        rk.KingdomBudgetWallet += ir;
                        got = (long)rk.KingdomBudgetWallet - v0;
                        CrownIncome.ShiftSnapshot(rk, got, 'k');                       // 165: skarb przejety, nie wplyw dnia (jak L5b-1)
                        pGot = Clan.PlayerClan != null && ReferenceEquals(Clan.PlayerClan.Kingdom, rk);
                    }
                    else
                    {
                        Hero h = wHead ?? rHead;
                        if (h != null)
                        {
                            long v0 = h.Gold;
                            h.ChangeHeroGold(ir);
                            got = (long)h.Gold - v0;
                            CirculationWindows.NoteHeroGold(h, got);
                            if (h != Hero.MainHero) ClanIncomeBook.NoteInflow(h, (int)got, ClanIncomeBook.KRansom);   // jednorazowy wplyw od prawdziwego platnika
                            pGot = h == Hero.MainHero;
                        }
                        else { IronBank.CapitalAdd(ir); IronBank.NoteCapitalNoProfit(ir); got = ir; }   // f20-d3 (recenzja): kapital wlasny Banku, nie zysk do Braavos
                    }
                }
                long w1 = k.KingdomBudgetWallet;
                sb.Append(" | splacone Bankowi ").Append(paid).Append(" | reszta ").Append(moved).Append(" -> ").Append(to)
                  .Append(" | skarbiec po ").Append(w1).Append(" | kontrola: zdjete ").Append(paid + moved).Append(" - dopisane ").Append(paid + got).Append(" = ").Append(moved - got)
                  .Append(" | gracz ").Append(pGot ? "odbiorca" : "-").Append(" | potkniecia ").Append(_stumbles).Append('.');
                Log.Info(sb.ToString());
                if (pGot && got > 0)
                {
                    try
                    {
                        Log.Player("The realm of " + Nm(k) + " is no more: " + got.ToString("N0", Inv) + " denars from its royal treasury "
                                   + (rk != null ? "pass to the treasury of " + Nm(rk) + "." : "are now in your purse."));
                    }
                    catch (Exception e) { Stumble("OnKingdomDestroyed(wiadomosc)", e); }
                }
            }
            catch (Exception e) { Stumble("OnKingdomDestroyed", e); }
        }
    }
}
