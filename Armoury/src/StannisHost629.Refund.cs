using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace Armoury
{
    /// <summary>
    /// 629b - JEDNORAZOWY ZWROT LUDZI STANNISOWI (Jeff 19.11 "tak oddaj" - rekompensata bledu moda sprzed 613a).
    /// Dowod (diagnoza 629, logi Jeffa): po smierci Renly'ego (doba 109370, dzien opowiesci 533) Smocza Skala do ok. doby 109422 nie byla w zadnej wojnie (613a
    /// jeszcze nie dzialalo) - budzet rodow 166 zszedl do pulapu pokoju i rody odeslaly ludzi do wsi (FRelease166). Ludzie w polu: przed pokojem 2141 (Smocza Skala)
    /// + 4287 (Krainy Burzy) - 845 (rod Renly'ego, zniszczony przez ROT) = 5583, przy otwarciu wojny ok. 1150 - ubylo ok. 4,4 tys.
    /// Raz na zapis (znacznik "arm_629b_refund" przez SaveText.Sync), przy pierwszej godzinie sesji po wczytaniu, TYLKO gdy: klucz StannisPeaceRefund629, ROT,
    /// Stannis zyje i jest wladca Smoczej Skaly, krolestwo istnieje, Czarny Nurt nierozstrzygniety (BlackwaterSiegeEvent i BlackwaterEvent TotalEvents == 0),
    /// Renly zginal z reki RenlyDeathEvent (13-16 dni po starcie wydarzenia, jak 613a) i POMIAR Z ZAPISU: od smierci Renly'ego do pierwszej wojny Smoczej Skaly
    /// (StanceLink.WarStartDate / PeaceDeclarationDate wszystkich zywych krolestw) minelo >= CampaignTime.DaysInWeek dob (z 613a wojna rusza ok. doby po smierci,
    /// u Jeffa ok. 52 dob), a Smocza Skala jest teraz w wojnie (w pokoju 166 odeslalby ich znowu).
    /// Ilosc: PeaceLossMen629b minus to, ile Smocza Skala ma juz w polu ponad stan zapisu Jeffa (SaveFieldMen629b) - zbiorka 629 / werbunek nie zwracaja podwojnie;
    /// najwyzej pula BK (MilitaryData.Manpower) osad Smoczej Skaly. Skad: ci sami ludzie, ktorzy wrocili do wsi - pula BK osad krolestwa (lenna Smoczej Skaly i
    /// Krain Burzy, ktore ROT przeniosl do Stannisa): BK DeduceManpower (ludnosc BK maleje), ksiega ludzi jak pobor ze wsi (TakeLevy z DOM regionu + GiveNew, reszta
    /// "pobor na podlodze" GiveNone). Rodzaje wojska: sklad odbiorcy (kultura, drzewko i tiery jego obecnych szeregowych; druzyna/zaloga pusta - sklad wszystkich
    /// druzyn lordow Smoczej Skaly). Gdzie: druzyny lordow Smoczej Skaly proporcjonalnie do wolnego limitu gry (Stannis bez druzyny i wolny - druga gry SpawnLordParty,
    /// jak 277/166), nadwyzka do zalogi Storm's End, potem zamkow Smoczej Skaly, nieoblezonych (do limitu zalogi). Zold: rody-odbiorcy dostaja na glowe rodu
    /// RefundWageDays629b dob zoldu tych ludzi (PartyWageModel.GetCharacterWage) ze skarbca Smoczej Skaly (najwyzej to, co w nim jest). Nic dla innych krolestw.
    /// Linia "Stannis (629): Zwrot ludzi (629b) ..." z liczbami przed/po i gdzie trafili. Klucz wylaczony / warunek niespelniony - nic, znacznik nie powstaje.
    /// </summary>
    internal static partial class StannisHost629
    {
        // pomiar 629 (raport-629, logi Jeffa 16-19.11): ludzie w polu Smoczej Skaly i Krain Burzy doba 109368 (2141 + 4287) minus rod Renly'ego (845, zniszczony z ludzmi przez ROT)
        private const int PeaceFieldBefore629b = 5583;
        // ten sam pomiar: ludzie w polu Smoczej Skaly przy otwarciu wojny z korona (ok. doby 109422, po ok. 52 dobach pokoju)
        private const int PeaceFieldAfter629b = 1150;
        // ilu odeslal budzet 166 w pokoju sprzed 613a (ok. 4,5 tys. z raportu 629)
        private const int PeaceLossMen629b = PeaceFieldBefore629b - PeaceFieldAfter629b;
        // ludzie w polu Smoczej Skaly w zapisie Jeffa (doba 109529) - nadwyzka ponad to (zbiorka 629, werbunek) pomniejsza zwrot
        private const int SaveFieldMen629b = 3271;
        // Jeff 19.11 (629b): kieszen rodow na 30 dni zoldu zwroconych ludzi
        private const int RefundWageDays629b = 30;

        internal static bool RefundOn { get { var s = Settings.Current; return s != null && s.StannisPeaceRefund629; } }

        private static bool _refundDone;          // znacznik z zapisu: zwrot zrobiony w tej kampanii
        private static string _refundMark;        // "v1|doba|ludzi|zloto"
        private static bool _refundChecked;       // sesja: sprawdzone przy pierwszej godzinie

        /// <summary>Nowa kampania / przed wczytaniem (konstruktor ArmouryBehavior, jak 615c).</summary>
        internal static void RefundReset() { _refundDone = false; _refundMark = null; _refundChecked = false; }

        /// <summary>Znacznik do zapisu; null - zwrotu nie bylo (klucz pomijany).</summary>
        internal static string RefundExport() { return _refundDone ? (_refundMark ?? "v1") : null; }

        /// <summary>Znacznik z zapisu; brak klucza = zwrotu nie bylo.</summary>
        internal static void RefundImport(string v) { if (!string.IsNullOrEmpty(v)) { _refundDone = true; _refundMark = v; } }

        /// <summary>Z Hourly: raz na sesje, przy pierwszej godzinie po wczytaniu (swiat i wydarzenia ROT juz stoja). Nie rzuca.</summary>
        private static void RefundOnce()
        {
            if (_refundChecked) return;
            _refundChecked = true;
            try { Refund(); } catch (Exception e) { Stumble("Refund", e); }
        }

        // ================================================================ warunki i pomiar okresu pokoju

        private static bool RefundApplies(Kingdom ds, Hero stannis, out string why)
        {
            why = null;
            if (_tLords == null || _tBwSiege == null || _tBw == null) { why = "bez ROT albo bez wydarzen Czarnego Nurtu"; return false; }
            if (stannis == null || !stannis.IsAlive) { why = "Stannis nie zyje"; return false; }
            if (ds == null || ds.IsEliminated) { why = "Smoczej Skaly nie ma"; return false; }
            if (ds.Leader != stannis) { why = "wladca Smoczej Skaly " + Nm(ds.Leader) + ", nie Stannis"; return false; }
            // recenzja 629b: brak instancji wydarzenia (albo blad odczytu) to nie "0 razy" - bez pewnosci, ze Czarny Nurt nierozstrzygniety, nic
            object bwSiege = Inst(_tBwSiege), bw = Inst(_tBw);
            if (bwSiege == null || bw == null || _pTotal == null) { why = "nie widac wydarzen Czarnego Nurtu (Instance)"; return false; }
            if (Total(bwSiege) > 0 || Total(bw) > 0) { why = "Czarny Nurt juz rozstrzygniety"; return false; }
            var renly = RotStatic(_tLords, "RenlyBaratheon") as Hero;
            if (renly == null || renly.IsAlive) { why = "Renly zyje"; return false; }
            var evs = new Dictionary<string, object>();
            object ev = null;
            if (CanonCompanions.EventObjects(evs) <= 0 || !evs.TryGetValue("RenlyDeathEvent", out ev) || ev == null) { why = "nie widac RenlyDeathEvent"; return false; }
            if (Total(ev) <= 0 || Active(ev)) { why = "RenlyDeathEvent nie zakonczone"; return false; }
            var camp0 = Campaign.Current.Models.CampaignTimeModel.CampaignStartTime;
            CampaignTime t0;
            try { t0 = (CampaignTime)_pStart.GetValue(ev, null); } catch { why = "brak EventStartTime RenlyDeathEvent"; return false; }
            if (!(t0 > camp0)) { why = "RenlyDeathEvent pominiete (bez startu)"; return false; }
            // Renly zginal z reki wydarzenia (ExecuteRenly 14 dni po starcie) - ten sam warunek co 613a; bez cyklu zycia DeathDay nic nie znaczy - smierc = start + 14
            double deathH;
            double at = (renly.DeathDay - t0).ToDays;
            if (at >= 13.0 && at <= 16.0) deathH = renly.DeathDay.ToHours;
            else if (CampaignOptions.IsLifeDeathCycleDisabled) deathH = t0.ToHours + 14 * 24.0;
            else { why = "Renly zginal nie z reki RenlyDeathEvent (" + at.ToString("0.0", Inv) + " dni po starcie)"; return false; }
            // pierwsza chwila po smierci Renly'ego, w ktorej Smocza Skala byla w wojnie z zywym krolestwem
            double first = double.MaxValue; string with = null; bool warNow = false;
            foreach (var k in Kingdom.All)
            {
                if (k == null || k == ds || k.IsEliminated) continue;
                StanceLink link = null;
                try { link = ds.GetStanceWith(k); } catch { }
                if (link == null) continue;
                if (link.IsAtWar) warNow = true;
                if (link.WarStartDate == CampaignTime.Zero) continue;
                double ws = link.WarStartDate.ToHours;
                double end = link.IsAtWar ? double.MaxValue : link.PeaceDeclarationDate.ToHours;
                if (end <= deathH + 24.0) continue;                  // wojna skonczona przed smiercia Renly'ego (albo w dobie smierci)
                double from = Math.Max(ws, deathH);
                if (from < first) { first = from; with = k.StringId; }
            }
            if (!warNow) { why = "Smocza Skala teraz bez wojny (166 odeslalby ludzi znowu)"; return false; }
            double gap = ((first == double.MaxValue ? CampaignTime.Now.ToHours : first) - deathH) / 24.0;
            _refundGap = gap; _refundGapWith = with;
            if (gap < CampaignTime.DaysInWeek)
            {
                why = "pokoju po smierci Renly'ego nie bylo (pierwsza wojna z " + (with ?? "-") + " po " + gap.ToString("0.0", Inv) + " dobach, prog " + CampaignTime.DaysInWeek + " - 613a)";
                return false;
            }
            return true;
        }

        private static double _refundGap;
        private static string _refundGapWith;

        // ================================================================ BK: pula ludzi osad (MilitaryData.Manpower, DeduceManpower)

        private static object _bkPopMgr;
        private static MethodInfo _bkGetPop, _bkDeduce;
        private static PropertyInfo _bkMil, _bkManpower;
        private static bool _bkTried;

        private static bool BkResolve()
        {
            if (_bkPopMgr != null && _bkGetPop != null) return true;
            if (_bkTried) return false;
            _bkTried = true;
            try
            {
                var cfgT = AccessTools.TypeByName("BannerKings.BannerKingsConfig");
                var inst = cfgT != null ? AccessTools.Property(cfgT, "Instance")?.GetValue(null, null) : null;
                _bkPopMgr = inst != null ? (AccessTools.Field(cfgT, "PopulationManager")?.GetValue(inst) ?? AccessTools.Property(cfgT, "PopulationManager")?.GetValue(inst, null)) : null;
                if (_bkPopMgr == null) return false;
                _bkGetPop = AccessTools.Method(_bkPopMgr.GetType(), "GetPopData", new[] { typeof(Settlement) });
                return _bkGetPop != null;
            }
            catch (Exception e) { Stumble("BkResolve", e); return false; }
        }

        private sealed class Pool
        {
            public Settlement St;
            public object Pd, Md;
            public int Left;
            public int Taken;
        }

        private static Pool PoolOf(Settlement st)
        {
            var pd = _bkGetPop.Invoke(_bkPopMgr, new object[] { st });
            if (pd == null) return null;
            if (_bkMil == null) _bkMil = AccessTools.Property(pd.GetType(), "MilitaryData");
            var md = _bkMil != null ? _bkMil.GetValue(pd, null) : null;
            if (md == null) return null;
            if (_bkManpower == null) _bkManpower = AccessTools.Property(md.GetType(), "Manpower");
            if (_bkDeduce == null)
                foreach (var m in md.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (m.Name != "DeduceManpower") continue;
                    var ps = m.GetParameters();
                    if (ps.Length == 4 && ps[1].ParameterType == typeof(int) && ps[2].ParameterType == typeof(CharacterObject) && ps[3].ParameterType == typeof(Hero)) { _bkDeduce = m; break; }
                }
            if (_bkManpower == null || _bkDeduce == null) return null;
            int left = (int)Math.Floor(Convert.ToSingle(_bkManpower.GetValue(md, null)));
            return left > 0 ? new Pool { St = st, Pd = pd, Md = md, Left = left } : null;
        }

        // ================================================================ zwrot

        private static void Refund()
        {
            if (_refundDone) { Line("Zwrot ludzi (629b): juz zrobiony w tej kampanii (" + _refundMark + ") - nic."); return; }
            if (!RefundOn) return;
            var ds = KingdomById(DragonstoneId);
            var stannis = Stannis();
            string why;
            if (!RefundApplies(ds, stannis, out why)) { if (_tLords != null) Line("Zwrot ludzi (629b): nie dotyczy - " + why + "."); return; }
            int day = Today;
            int field0, parties0; FieldMen(ds, out field0, out parties0);
            int gar0 = GarrisonMen(ds);
            int over = Math.Max(0, field0 - SaveFieldMen629b);
            int need = PeaceLossMen629b - over;
            string head = "Zwrot ludzi (629b) | dzien " + day + " | pokoj po smierci Renly'ego " + _refundGap.ToString("0.0", Inv) + " dob (pierwsza wojna z " + (_refundGapWith ?? "-")
                          + ") | odeslani przez 166: " + PeaceLossMen629b + " (" + PeaceFieldBefore629b + " -> " + PeaceFieldAfter629b + "), w polu teraz " + field0 + " (zapis Jeffa " + SaveFieldMen629b
                          + ", ponad " + over + ")";
            if (need <= 0)
            {
                _refundDone = true; _refundMark = "v1|" + day + "|0|0";
                Line(head + " - nic do zwrotu (Smocza Skala odrobila juz straty).");
                return;
            }
            if (!BkResolve()) { Line(head + " - NIE: brak puli BK (BannerKings PopulationManager)."); return; }

            // pula BK osad Smoczej Skaly (fortece nieoblezone; nie osada, w ktorej stoi gracz - postfiks ksiegi DeduceManpower wzialby to za werbunek gracza)
            var pools = new List<Pool>();
            Settlement playerAt = null;
            try { playerAt = MobileParty.MainParty != null ? MobileParty.MainParty.CurrentSettlement : null; } catch { }
            foreach (var st in Settlement.All)
            {
                try
                {
                    if (st == null || st == playerAt || !(st.IsVillage || st.IsTown || st.IsCastle) || st.MapFaction != ds) continue;
                    if (st.OwnerClan == Clan.PlayerClan) continue;   // recenzja 629b: lenna gracza (wasal Stannisa) - nie ruszac jego ludzi
                    if (st.IsVillage && st.Village != null && st.Village.VillageState != Village.VillageStates.Normal) continue;   // wies lupiona/zlupiona - nie
                    if ((st.IsTown || st.IsCastle) && st.IsUnderSiege) continue;
                    var p = PoolOf(st);
                    if (p != null) pools.Add(p);
                }
                catch (Exception e) { Stumble("Refund(pula)", e); }
            }
            pools.Sort((a, b) => b.Left.CompareTo(a.Left));
            long poolAll = 0; foreach (var p in pools) poolAll += p.Left;
            if (poolAll <= 0) { Line(head + " - NIE: pula BK osad Smoczej Skaly pusta (osad " + pools.Count + ")."); return; }
            int want = (int)Math.Min(need, poolAll);

            // Stannis bez druzyny i wolny - druzyna lorda droga gry (HeroSpawnCampaignBehavior.SpawnLordParty + GiveInitialItemsToParty, jak 277/166)
            string spawn = "ma druzyne";
            var sp = OwnParty(stannis);
            if (sp == null) spawn = SpawnStannis(stannis, out sp);

            // odbiorcy: druzyny lordow Smoczej Skaly (bez gracza, najemnikow, Davosa, druzyn w bitwie) - wolny limit gry
            var davos = Davos();
            var recv = new List<MobileParty>();
            foreach (var c in ds.Clans)
            {
                if (c == null || c.IsEliminated || c == Clan.PlayerClan || c.IsUnderMercenaryService || c.WarPartyComponents == null) continue;
                foreach (var wp in c.WarPartyComponents)
                {
                    var mp = wp != null ? wp.MobileParty : null;
                    if (mp == null || !mp.IsActive || !mp.IsLordParty || mp.IsMainParty || mp.LeaderHero == null || mp.MapEvent != null || (davos != null && mp.LeaderHero == davos)) continue;
                    if (Room(mp) > 0) recv.Add(mp);
                }
            }
            // sklad wzorcowy: szeregowi wszystkich druzyn lordow Smoczej Skaly (dla odbiorcy bez szeregowych)
            var all = new Dictionary<CharacterObject, int>();
            foreach (var c in ds.Clans)
            {
                if (c == null || c.IsEliminated || c.WarPartyComponents == null) continue;
                foreach (var wp in c.WarPartyComponents)
                {
                    var mp = wp != null ? wp.MobileParty : null;
                    if (mp == null || !mp.IsActive || !mp.IsLordParty) continue;
                    AddKinds(mp.MemberRoster, all);
                }
            }

            var wage = new Dictionary<Clan, long>();
            int toParties = 0, toGar = 0, partiesGot = 0, garsGot = 0, toStannis = 0, noKinds = 0;
            var garNotes = new List<string>();
            int roomAll = 0; foreach (var mp in recv) roomAll += Room(mp);
            int forParties = Math.Min(want, roomAll);
            if (forParties > 0)
            {
                // proporcjonalnie do wolnego limitu (najwieksze reszty)
                var q = new int[recv.Count]; var rem = new double[recv.Count]; int sum = 0;
                for (int i = 0; i < recv.Count; i++) { double x = (double)forParties * Room(recv[i]) / roomAll; q[i] = (int)Math.Floor(x); rem[i] = x - q[i]; sum += q[i]; }
                foreach (int i in Enumerable.Range(0, recv.Count).OrderByDescending(i => rem[i]))
                {
                    if (sum >= forParties) break;
                    if (q[i] < Room(recv[i])) { q[i]++; sum++; }
                }
                for (int i = 0; i < recv.Count; i++)
                {
                    if (q[i] <= 0) continue;
                    int got = GiveFrom(recv[i].MemberRoster, q[i], all, pools, recv[i].ActualClan, wage, ref noKinds);
                    toParties += got;
                    if (got > 0) partiesGot++;
                    if (recv[i] == sp) toStannis += got;
                }
            }
            // nadwyzka: zaloga Storm's End, potem zamki Smoczej Skaly (nieoblezone), do limitu zalogi
            int rest = want - toParties;
            if (rest > 0)
            {
                var forts = new List<Settlement>();
                Settlement se = null;
                try { se = Settlement.Find(StormsEndId); } catch { }
                if (se != null) forts.Add(se);
                foreach (var st in Settlement.All) if (st != null && st.IsCastle && st != se) forts.Add(st);
                foreach (var st in forts)
                {
                    if (rest <= 0) break;
                    try
                    {
                        if (st.Town == null || st.MapFaction != ds || st.IsUnderSiege || st.OwnerClan == null || st.OwnerClan == Clan.PlayerClan) continue;
                        var gar = st.Town.GarrisonParty;
                        if (gar == null) { st.AddGarrisonParty(); gar = st.Town.GarrisonParty; }
                        if (gar == null || !gar.IsActive || gar.MapEvent != null) continue;
                        int n = Math.Min(rest, Room(gar));
                        if (n <= 0) continue;
                        int got = GiveFrom(gar.MemberRoster, n, all, pools, st.OwnerClan, wage, ref noKinds);
                        toGar += got; rest -= got;
                        if (got > 0) { garsGot++; if (garNotes.Count < 10) garNotes.Add(Nm(st) + " +" + got); }
                    }
                    catch (Exception e) { Stumble("Refund(zaloga)", e); }
                }
            }
            int given = toParties + toGar;

            // zold: RefundWageDays629b dob zoldu zwroconych ludzi ze skarbca Smoczej Skaly do glowy rodu-odbiorcy (najwyzej to, co w skarbcu)
            long due = 0; foreach (var kv in wage) due += kv.Value * RefundWageDays629b;
            long wallet0 = ds.KingdomBudgetWallet, paid = 0;
            int clansPaid = 0;
            if (due > 0 && wallet0 > 0)
            {
                double k = Math.Min(1.0, (double)wallet0 / due);
                foreach (var kv in wage)
                {
                    var leader = kv.Key != null ? kv.Key.Leader : null;
                    if (leader == null || !leader.IsAlive) continue;
                    int x = (int)Math.Floor(kv.Value * RefundWageDays629b * k);
                    if (x <= 0 || x > ds.KingdomBudgetWallet) continue;
                    ds.KingdomBudgetWallet -= x;                 // najpierw skarbiec, potem kiesa: kiesa dostaje dokladnie to, co zeszlo
                    leader.ChangeHeroGold(x);
                    paid += x; clansPaid++;
                }
            }
            int field1, parties1; FieldMen(ds, out field1, out parties1);
            int gar1 = GarrisonMen(ds);
            var src = pools.Where(p => p.Taken > 0).OrderByDescending(p => p.Taken).ToList();
            int srcMen = 0; foreach (var p in src) srcMen += p.Taken;
            _refundDone = given > 0;
            if (_refundDone) _refundMark = "v1|" + day + "|" + given + "|" + paid;
            Line(head + " | do zwrotu " + need + ", pula BK " + poolAll + " w " + pools.Count + " osadach -> zwrocono " + given
                 + ": do druzyn lordow " + toParties + " (" + partiesGot + " z " + recv.Count + " druzyn z wolnym miejscem " + roomAll + "; Stannis " + toStannis + ", druzyna: " + spawn
                 + (sp != null ? ", teraz " + sp.MemberRoster.TotalManCount + "/" + sp.Party.PartySizeLimit : "") + ")"
                 + ", do zalog " + toGar + (garNotes.Count > 0 ? " (" + string.Join(", ", garNotes.ToArray()) + ")" : "") + ", bez miejsca " + Math.Max(0, want - given)
                 + (noKinds > 0 ? ", bez wzorca wojska " + noKinds : "")
                 + " | skad: pula BK " + srcMen + " ludzi z " + src.Count + " osad (" + string.Join(", ", src.Take(8).Select(p => Nm(p.St) + " " + p.Taken).ToArray()) + (src.Count > 8 ? ", ..." : "") + ")"
                 + " | w polu " + field0 + " -> " + field1 + " (druzyn " + parties0 + " -> " + parties1 + "), zalogi " + gar0 + " -> " + gar1
                 + " | zold " + RefundWageDays629b + " dob: nalezne " + due + ", wyplacone " + paid + " zl do " + clansPaid + " rodow, skarbiec " + wallet0 + " -> " + ds.KingdomBudgetWallet
                 + (_refundDone ? " | znacznik w zapisie - drugi raz nie." : " | nic nie zwrocono - sprobuje przy nastepnym wczytaniu."));
        }

        private static int GarrisonMen(Kingdom ds)
        {
            int n = 0;
            foreach (var st in Settlement.All)
            {
                if (st == null || !(st.IsTown || st.IsCastle) || st.Town == null || st.MapFaction != ds) continue;
                var g = st.Town.GarrisonParty;
                if (g != null && g.IsActive) n += g.MemberRoster.TotalManCount;
            }
            return n;
        }

        private static void AddKinds(TroopRoster r, Dictionary<CharacterObject, int> into)
        {
            if (r == null) return;
            foreach (var el in r.GetTroopRoster())
            {
                if (el.Character == null || el.Character.IsHero || el.Number <= 0 || PeopleBook.IsWight(el.Character)) continue;
                if (el.Character.Occupation == Occupation.Bandit) continue;   // recenzja 629b: zwerbowani bandyci z jencow to nie ludzie wsi Smoczej Skaly
                if (el.Character.Culture != null && el.Character.Culture.StringId == "nightswatch") continue;   // Straz nie z puli wsi
                int v; into.TryGetValue(el.Character, out v); into[el.Character] = v + el.Number;
            }
        }

        /// <summary>Stannis bez druzyny: droga gry jak 277 (wolny, nie w oblezonej osadzie). Zwraca opis.</summary>
        private static string SpawnStannis(Hero h, out MobileParty sp)
        {
            sp = null;
            try
            {
                if (h == null || !h.IsAlive || h.IsPrisoner || h.PartyBelongedTo != null || h.PartyBelongedToAsPrisoner != null || h == Hero.MainHero || !(h.IsActive || h.IsNotSpawned)
                    || (h.CurrentSettlement != null && h.CurrentSettlement.IsUnderSiege))
                    return "brak (Stannis nie jest wolny: " + (h == null ? "-" : h.IsPrisoner ? "w niewoli" : h.PartyBelongedTo != null ? "w druzynie " + Nm(h.PartyBelongedTo) : h.CurrentSettlement != null && h.CurrentSettlement.IsUnderSiege ? "w oblezonej " + Nm(h.CurrentSettlement) : "stan " + h.HeroState) + ")";
                var t = typeof(HeroSpawnCampaignBehavior);
                var miSpawn = AccessTools.Method(t, "SpawnLordParty", new[] { typeof(Hero), typeof(bool) });
                var miGifts = AccessTools.Method(t, "GiveInitialItemsToParty", new[] { typeof(MobileParty) });
                var beh = Campaign.Current.GetCampaignBehavior<HeroSpawnCampaignBehavior>();
                if (miSpawn == null || miGifts == null || beh == null) return "brak (gra bez SpawnLordParty)";
                if (h.IsNotSpawned) h.ChangeState(Hero.CharacterStates.Active);
                sp = miSpawn.Invoke(beh, new object[] { h, false }) as MobileParty;
                if (sp == null) return "brak (SpawnLordParty odmowilo)";
                miGifts.Invoke(beh, new object[] { sp });
                return "NOWA (SpawnLordParty, jak 277/166)";
            }
            catch (Exception e) { Stumble("Refund(SpawnStannis)", e); sp = null; return "BLAD"; }
        }

        /// <summary>`n` ludzi do `dst` wedlug skladu `dst` (pusty - wzorzec `all`), z puli BK osad (DeduceManpower) i ksiegi ludzi (TakeLevy z DOM regionu).
        /// Zold doby liczony na rod `payer`. Zwraca liczbe dodanych.</summary>
        private static int GiveFrom(TroopRoster dst, int n, Dictionary<CharacterObject, int> all, List<Pool> pools, Clan payer, Dictionary<Clan, long> wage, ref int noKinds)
        {
            if (dst == null || n <= 0) return 0;
            var kinds = new Dictionary<CharacterObject, int>();
            AddKinds(dst, kinds);
            if (kinds.Count == 0) foreach (var kv in all) kinds[kv.Key] = kv.Value;
            if (kinds.Count == 0) { noKinds += n; return 0; }
            var list = kinds.ToList();
            long tot = 0; foreach (var kv in list) tot += kv.Value;
            var q = new int[list.Count]; var rem = new double[list.Count]; int sum = 0;
            for (int i = 0; i < list.Count; i++) { double x = (double)n * list[i].Value / tot; q[i] = (int)Math.Floor(x); rem[i] = x - q[i]; sum += q[i]; }
            foreach (int i in Enumerable.Range(0, list.Count).OrderByDescending(i => rem[i]))
            {
                if (sum >= n) break;
                q[i]++; sum++;
            }
            int got = 0;
            for (int i = 0; i < list.Count; i++)
            {
                var troop = list[i].Key;
                int k = q[i];
                foreach (var p in pools)
                {
                    if (k <= 0) break;
                    if (p.Left <= 0) continue;
                    int take = Math.Min(k, p.Left);
                    try { _bkDeduce.Invoke(p.Md, new object[] { p.Pd, take, troop, null }); }
                    catch (Exception e) { Stumble("Refund(DeduceManpower)", e); p.Left = 0; continue; }
                    p.Left -= take; p.Taken += take; k -= take; got += take;
                    dst.AddToCounts(troop, take);
                    try { Book(dst, p.St, take); } catch (Exception e) { Stumble("Refund(ksiega)", e); }
                    if (payer != null)
                    {
                        long w = 0;
                        try { w = (long)Campaign.Current.Models.PartyWageModel.GetCharacterWage(troop) * take; } catch { }
                        long v; wage.TryGetValue(payer, out v); wage[payer] = v + w;
                    }
                }
            }
            return got;
        }

        /// <summary>Ksiega ludzi jak pobor ze wsi (PeopleBook.DeducePostfix): DOM regionu osady -> SLUZBA; reszta "pobor na podlodze"; ksiega bez poboru - bez pochodzenia.</summary>
        private static void Book(TroopRoster dst, Settlement st, int n)
        {
            if (!PeopleBook.OriginLive) return;
            if (!PeopleBook.LevyLive) { PeopleBook.GiveNone(dst, n, PeopleBook.FNoneOff); return; }
            int cause = st.IsVillage ? PeopleBook.FLevyVillage : st.IsCastle ? PeopleBook.FLevyCastle : PeopleBook.FLevyTown;
            Settlement region;
            double g = PeopleBook.TakeLevy(st, n, PeopleBook.MLevyVillage, out region);
            if (g > 1e-6) PeopleBook.GiveNew(dst, region, g, cause);
            if (n - g > 1e-6) PeopleBook.GiveNone(dst, n - g, PeopleBook.FNoneFloor);
        }
    }
}
