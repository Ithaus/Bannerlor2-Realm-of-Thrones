using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 629 - ARMIA STANNISA (Jeff 19.11: "czemu Stannis ma tak mala armie ... po zdobyciu armii Renly'ego powinien miec okolo 20 000 ludzi z garnizonami").
    /// Dowod (diagnoza 629, logi Jeffa 16-19.11 i test at-623e120b): Smocza Skala przed smiercia Renly'ego 2141 ludzi w polu, Krainy Burzy 4287 (rod Renly'ego 845);
    /// po smierci Renly'ego (dzien opowiesci 533) ROT niszczy rod Renly'ego RAZEM z ludzmi, a przez ok. 50 dob (613a jeszcze nie dzialalo) Stannis byl w pokoju -
    /// budzet 166 zszedl do pulapu pokoju i ludzie wrocili do wsi (2937 -> 638). W zapisie Jeffa: 52 rody, w polu 3271, dochod staly 2944 zl/d przy zoldzie 13 604;
    /// skarbiec stanal na zapasie wojny 500 000 (W5b bierze tylko nadwyzke). Pod Czarnym Nurtem ROT (BlackwaterSiegeEvent.SetupSiegeAttackers) stawia druzyne
    /// Stannisa SAMA pod brama Krolewskiej Przystani, a 42 druzyny chorazych w punkcie ladowania (510, 397) - Stannis (49 ludzi) rozbity, zanim doszli.
    /// Piec czesci, kazda z wlasnym kluczem (wylaczony = co do monety jak 628):
    ///  A (RenlyHostToStannis629) - prefiks ROT RenlyDeathEvent.ExecuteRenly, przed DestroyClanAction: szeregowi z druzyn rodu Renly'ego do druzyny Stannisa
    ///    (do jej limitu gry), reszta do zalogi Storm's End (ta sama osada przechodzi w ExecuteRenly do Stannisa); kiesa Renly'ego do kiesy Stannisa (nastepca -
    ///    regula (c) FallenCrown: dwor wywozi skarb). Postfiks: Florentowie (ROTclan_127) z Reach do Smoczej Skaly razem z lennami i druzynami (ksiazka, Starcie krolow).
    ///    E (ten sam klucz) - postfiks ROT BlackwaterEvent.HandleDoneButton (Stannis przegral): lenna Florentow u Stannisa przechodza do Garlana Tyrella (w ksiazce
    ///    Brightwater dostaje Garlan), rod zostaje przy Stannisie. Przed 332 (Reach do korony czyta stan nastepnej doby).
    ///  B (ClanBudgetCarryWar629) - ClanBudget.AtWar: rody, ktore RenlyDeathEvent przenosi miedzy krolestwami (Krainy Burzy -> Smocza Skala, Florentowie), oraz rody
    ///    Smoczej Skaly licza sie jako w wojnie przez BudgetHysteresisDays dob (ta sama karencja, po ktorej 166 zaczyna zwalniac) - doba miedzy smiercia Renly'ego
    ///    a otwarciem wojny 613a nie spycha ich na pulap pokoju. Tylko gdy byly w wojnie przed przejsciem.
    ///  C (BlackwaterMuster629) - "kryzys korony": stolica krolestwa (siedziba rodu panujacego) oblegana ALBO wyprawa fabularna (Smocza Skala od okna ROT "Stannis Sails
    ///    for King's Landing" do konca Czarnego Nurtu). Ta sama regula dla kazdego krolestwa, takze gracza: (1) zapas wojny skarbca (WarReserveOf) nie hamuje doplaty
    ///    W5b/W5c do zoldu rodow (KingdomTreasury.CrownSurplusPlan; pula dalej najwyzej niepokryta potrzeba rodow i tempo CrownSurplusAidDays / 613c);
    ///    (2) rody w wojnie wydaja skrzynie wojenna szybciej przy przewadze wroga w polu - ten sam pomiar co 613c (LocalFront334e.FieldBalance, p = wrog / swoi):
    ///    WarChestDays / p dob, najkrocej 1 / CrownWarAidRecruitStep (krok werbunku W5, 10 dob); (3) przy wyplynieciu (prefiks SetupSiegeAttackers, gdy ROT przenosi
    ///    armie) zalogi twierdz Smoczej Skaly (nieoblezonych) oddaja ludzi ponad GarrisonPeaceShare (0.70) do druzyn, ktore ROT zabiera pod Krolewska Przystan:
    ///    najpierw druzyny pana twierdzy, potem Stannis, potem kazda inna (do limitu gry; Davos - nie, ROT zdejmuje mu ludzi). Werbunek - zwykly werbunek gry
    ///    (ochotnicy wsi i miast, ceny gry) przy wiekszym pulapie zoldu.
    ///  D (StorySiegeLeaderWithHost629) - postfiks SetupSiegeAttackers: druzyna wodza (i gracz, gdy w niej sluzy) z bramy do punktu ladowania (510.02, 396.96), gdzie ROT
    ///    stawia chorazych; ROT dalej sam rusza na oblezenie przy sile armii >= 0.75 obroncow, szturm o 22:00 bez zmian. Prefiks: armia ma mniej niz polowe druzyn
    ///    Smoczej Skaly do przeniesienia (reszta w bitwie albo oblezeniu) - czekamy, najwyzej CampaignTime.DaysInWeek od startu wydarzenia (limit 628). Armia, ktora
    ///    po CampaignTime.DaysInWeek od ustawienia nie ruszyla (za slaba wobec 0.75 obroncow), dostaje rozkaz oblezenia - w ksiazce Stannis atakuje i przegrywa.
    /// Linie: "Stannis (629): ..." - start, sila Smoczej Skaly raz na dobe (od smierci Renly'ego do konca Czarnego Nurtu), przy ustawieniu armii ("przed oblezeniem"),
    /// zbiorka chorazych (zalogi), Renly, Florentowie, skarbce w kryzysie. Stan w pamieci sesji (bez zapisu): pobor z zalog raz na wydarzenie w sesji.
    /// </summary>
    internal static partial class StannisHost629
    {
        internal const string P = "Stannis (629): ";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private const string DragonstoneId = "dragonstone", ReachId = "empire_w", CrownId = "vlandia", StormId = "stormlands";
        private const string FlorentId = "ROTclan_127", GarlanId = "lord_1_75", StormsEndId = "town_EW3", RenlyClanId = "clan_empire_west_2", BucklerId = "clan_empire_west_4";
        private static readonly Vec2 Landing = new Vec2(510.0178f, 396.9625f);   // punkt ladowania chorazych w ROT BlackwaterSiegeEvent.SetupSiegeAttackers

        internal static bool HostOn { get { var s = Settings.Current; return s != null && s.RenlyHostToStannis629; } }
        internal static bool CarryOn { get { var s = Settings.Current; return s != null && s.ClanBudgetCarryWar629; } }
        internal static bool MusterOn { get { var s = Settings.Current; return s != null && s.BlackwaterMuster629; } }
        internal static bool LandOn { get { var s = Settings.Current; return s != null && s.StorySiegeLeaderWithHost629; } }

        private static bool _tried;
        private static string _state = "nie wpiete";
        private static int _stumbles;
        private static readonly HashSet<string> _err = new HashSet<string>(StringComparer.Ordinal);
        private static Type _tLords, _tSet, _tBwSiege, _tBwNotif, _tBw, _tRenlyEv;
        private static FieldInfo _fLeader, _fArmy, _fSetup, _fStarted;
        private static PropertyInfo _pActive, _pTotal, _pStart;

        // B: rod -> ostatnia doba, w ktorej liczy sie jako w wojnie
        private static readonly Dictionary<Clan, int> _carry = new Dictionary<Clan, int>();
        // C: dzienny pomiar - przewaga wroga (p) wedlug krolestwa; kryzys korony wedlug krolestwa (godzina)
        private static readonly Dictionary<Kingdom, double> _pDay = new Dictionary<Kingdom, double>();
        private static int _pDayN = -1;
        private static readonly Dictionary<Kingdom, bool> _crisis = new Dictionary<Kingdom, bool>();
        private static int _crisisHour = -1;
        private static bool _expedition; private static int _expHour = -1;
        // liczniki doby (linia sily)
        private static long _dChestAdd; private static int _dChestN; private static readonly Dictionary<string, long> _dUnfrozen = new Dictionary<string, long>(StringComparer.Ordinal);
        // stan wydarzenia Czarnego Nurtu w sesji
        private static double _levyStartTime = -1;   // EventStartTime wydarzenia, dla ktorego pobor juz byl
        private static double _setupAt = -1;          // godzina pierwszego ustawienia armii w wydarzeniu (D, zegar oblezenia)
        private static double _setupEv = -1;          // EventStartTime wydarzenia, dla ktorego liczy _setupAt
        private static bool _setupMoves;              // prefiks: ROT przenosi armie (warunek "flag" ROT)
        private static int _lineDay = -1, _waitDay = -1, _stallDay = -1;
        private static int _sRenly, _sFlorent, _sFiefs, _sLevy, _sLand, _sWait, _sStall;

        private static int Today { get { try { return (int)CampaignTime.Now.ToDays; } catch { return -1; } } }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            try { if (_err.Add(where)) Log.Error("StannisHost629." + where + " (potkniecie " + _stumbles + ")", e); } catch { }
        }

        private static void Line(string msg)
        {
            try { var s = Settings.Current; if (s != null && s.LogEnabled) Log.Info(P + msg); } catch { }
        }

        private static string Nm(Hero h) { try { return h != null && h.Name != null ? h.Name.ToString() : "-"; } catch { return "?"; } }
        private static string Nm(MobileParty mp) { try { return mp != null && mp.Name != null ? mp.Name.ToString() : "-"; } catch { return "?"; } }
        private static string Nm(Settlement st) { try { return st != null && st.Name != null ? st.Name.ToString() : "-"; } catch { return "?"; } }
        private static string Nm(Clan c) { try { return c != null && c.Name != null ? c.Name.ToString() : "-"; } catch { return "?"; } }

        // ================================================================ start sesji i wpiecie

        internal static void SessionStart()
        {
            _carry.Clear(); _pDay.Clear(); _pDayN = -1; _crisis.Clear(); _crisisHour = -1; _expHour = -1; _expedition = false;
            _dChestAdd = 0; _dChestN = 0; _dUnfrozen.Clear();
            _levyStartTime = -1; _setupAt = -1; _setupEv = -1; _setupMoves = false; _lineDay = -1; _waitDay = -1; _stallDay = -1;
            _refundChecked = false;   // 629b: zwrot ludzi sprawdzany przy pierwszej godzinie sesji (znacznik zapisu zostaje)
            try { EnsureHooks(); } catch (Exception e) { _state = "wyjatek " + e.GetType().Name; Stumble("EnsureHooks", e); }
            try
            {
                Line("start | klucze: ludzie Renly'ego " + (HostOn ? "TAK" : "NIE") + ", budzet wojny przy przejsciu " + (CarryOn ? "TAK" : "NIE")
                     + ", zbiorka chorazych " + (MusterOn ? "TAK" : "NIE") + ", wodz z armia " + (LandOn ? "TAK" : "NIE") + ", zwrot ludzi 629b " + (RefundOn ? "TAK" : "NIE")
                     + (_refundDone ? " (zrobiony: " + _refundMark + ")" : "") + " | " + _state
                     + " | sesja: Renly " + _sRenly + ", Florentowie " + _sFlorent + ", lenna Florentow " + _sFiefs + ", pobor zalog " + _sLevy
                     + ", wodz do ladowania " + _sLand + ", czekanie " + _sWait + ", rozkaz oblezenia " + _sStall + ".");
            }
            catch (Exception e) { Stumble("StartLine", e); }
        }

        private static void EnsureHooks()
        {
            if (_tried) return;
            _tried = true;
            _tLords = AccessTools.TypeByName("ROT.Misc.ROTLords");
            _tSet = AccessTools.TypeByName("ROT.Misc.ROTSettlements");
            var tBase = AccessTools.TypeByName("ROT.Events.EventBase");
            if (_tLords == null || tBase == null) { _state = "bez ROT (brak ROTLords / EventBase)"; return; }
            _pActive = AccessTools.Property(tBase, "IsActive");
            _pTotal = AccessTools.Property(tBase, "TotalEvents");
            _pStart = AccessTools.Property(tBase, "EventStartTime");
            var h = new Harmony("com.jeff.armoury.stannis629");
            var parts = new List<string>();
            try
            {
                _tRenlyEv = AccessTools.TypeByName("ROT.Events.RenlyDeathEvent");
                var m = _tRenlyEv != null ? AccessTools.DeclaredMethod(_tRenlyEv, "ExecuteRenly", Type.EmptyTypes) : null;
                if (m == null) parts.Add("Renly BRAK");
                else
                {
                    h.Patch(m, prefix: new HarmonyMethod(typeof(StannisHost629), nameof(RenlyPrefix)) { priority = Priority.First },
                            postfix: new HarmonyMethod(typeof(StannisHost629), nameof(RenlyPostfix)));
                    parts.Add("Renly ok");
                }
            }
            catch (Exception e) { Stumble("Patch(Renly)", e); parts.Add("Renly BLAD"); }
            try
            {
                _tBwSiege = AccessTools.TypeByName("ROT.Events.BlackwaterSiegeEvent");
                _tBwNotif = AccessTools.TypeByName("ROT.Events.BlackwaterSiegeNotificationEvent");
                _tBw = AccessTools.TypeByName("ROT.Events.BlackwaterEvent");
                if (_tBwSiege != null)
                {
                    _fLeader = AccessTools.Field(_tBwSiege, "SiegeLeaderParty");
                    _fArmy = AccessTools.Field(_tBwSiege, "SiegeArmy");
                    _fSetup = AccessTools.Field(_tBwSiege, "SetupSiegeArmy");
                    _fStarted = AccessTools.Field(_tBwSiege, "SiegeStarted");
                }
                var ms = _tBwSiege != null ? AccessTools.DeclaredMethod(_tBwSiege, "SetupSiegeAttackers", Type.EmptyTypes) : null;
                if (ms == null || _fLeader == null || _fSetup == null) parts.Add("Blackwater BRAK");
                else
                {
                    // prefiks po 628 (Priority.First) i 334c - __runOriginal mowi, czy ROT naprawde przeniesie armie; postfiks na koncu (po 334c)
                    h.Patch(ms, prefix: new HarmonyMethod(typeof(StannisHost629), nameof(SetupPrefix)) { priority = Priority.Low },
                            postfix: new HarmonyMethod(typeof(StannisHost629), nameof(SetupPostfix)) { priority = Priority.Last });
                    parts.Add("Blackwater ok");
                }
                var md = _tBw != null ? AccessTools.DeclaredMethod(_tBw, "HandleDoneButton", Type.EmptyTypes) : null;
                if (md == null) parts.Add("koniec Blackwater BRAK");
                else { h.Patch(md, postfix: new HarmonyMethod(typeof(StannisHost629), nameof(BwDonePostfix))); parts.Add("koniec Blackwater ok"); }
            }
            catch (Exception e) { Stumble("Patch(Blackwater)", e); parts.Add("Blackwater BLAD"); }
            _state = "latki: " + string.Join(", ", parts.ToArray());
        }

        // ================================================================ odczyt ROT i swiata

        private static object RotStatic(Type t, string prop)
        {
            try { var pi = t != null ? AccessTools.Property(t, prop) : null; return pi != null ? pi.GetValue(null, null) : null; }
            catch { return null; }
        }

        private static Hero Stannis() { return RotStatic(_tLords, "StannisBaratheon") as Hero; }
        private static Hero Davos() { return RotStatic(_tLords, "DavosSeaworth") as Hero; }
        private static Settlement KingsLanding() { return RotStatic(_tSet, "KingsLanding") as Settlement; }

        private static object Inst(Type t)
        {
            try { var f = t != null ? AccessTools.Field(t, "Instance") : null; return f != null ? f.GetValue(null) : null; }
            catch { return null; }
        }

        private static int Total(object ev) { try { return ev != null && _pTotal != null ? (int)_pTotal.GetValue(ev, null) : 0; } catch { return 0; } }
        private static bool Active(object ev) { try { return ev != null && _pActive != null && (bool)_pActive.GetValue(ev, null); } catch { return false; } }
        private static double StartHours(object ev) { try { return ev != null && _pStart != null ? ((CampaignTime)_pStart.GetValue(ev, null)).ToHours : -1; } catch { return -1; } }

        private static Kingdom KingdomById(string id)
        {
            try { foreach (var k in Kingdom.All) if (k != null && k.StringId == id) return k; } catch { }
            return null;
        }

        private static Clan ClanById(string id)
        {
            try { foreach (var c in Clan.All) if (c != null && c.StringId == id) return c; } catch { }
            return null;
        }

        private static Hero HeroById(string id)
        {
            try { foreach (var x in Hero.AllAliveHeroes) if (x != null && x.StringId == id) return x; } catch { }
            return null;
        }

        private static MobileParty OwnParty(Hero h)
        {
            var p = h != null ? h.PartyBelongedTo : null;
            return h != null && h.IsAlive && p != null && p.IsActive && p.LeaderHero == h ? p : null;
        }

        private static int Room(MobileParty mp)
        {
            try { return mp != null && mp.Party != null ? Math.Max(0, mp.Party.PartySizeLimit - mp.MemberRoster.TotalManCount) : 0; } catch { return 0; }
        }

        /// <summary>Szeregowi z `src` (bez bohaterow) do `dst`, najwyzej `max` ludzi; ranni proporcjonalnie. Zwraca liczbe przeniesionych.</summary>
        private static int MoveMen(TroopRoster src, TroopRoster dst, int max, double share)
        {
            if (src == null || dst == null || max <= 0) return 0;
            int moved = 0;
            foreach (var el in src.GetTroopRoster().ToList())
            {
                if (moved >= max) break;
                if (el.Character == null || el.Character.IsHero || el.Number <= 0) continue;
                int n = share >= 1.0 ? el.Number : (int)Math.Floor(el.Number * share);
                n = Math.Min(n, max - moved);
                if (n <= 0) continue;
                int w = Math.Min(el.WoundedNumber, (int)Math.Round(el.WoundedNumber * (double)n / el.Number));
                src.AddToCounts(el.Character, -n, false, -w);
                dst.AddToCounts(el.Character, n, false, w);
                moved += n;
            }
            return moved;
        }

        // ================================================================ A: smierc Renly'ego

        private static readonly List<Clan> _renlyMoved = new List<Clan>();

        /// <summary>Prefiks ROT RenlyDeathEvent.ExecuteRenly (przed DestroyClanAction): ludzie i kiesa rodu Renly'ego do Stannisa; B - rody w wojnie zapamietane. Nie rzuca.</summary>
        public static void RenlyPrefix()
        {
            _renlyMoved.Clear();
            try
            {
                int day = Today;
                // B: rody Krain Burzy i Smoczej Skaly, ktore sa teraz w wojnie - po przejsciu karencja wojny (BudgetHysteresisDays)
                if (CarryOn)
                {
                    int until = day + Math.Max(1, Settings.Current.BudgetHysteresisDays);
                    foreach (var kid in new[] { StormId, DragonstoneId, ReachId })
                    {
                        var k = KingdomById(kid);
                        if (k == null || k.IsEliminated) continue;
                        bool war = ClanBudget.AtWarPublic(k.RulingClan);
                        if (!war) continue;
                        foreach (var c in k.Clans)
                            if (c != null && !c.IsEliminated && (kid != ReachId || c.StringId == FlorentId)) _carry[c] = until;
                    }
                }
                if (!HostOn) return;
                var stannis = Stannis();
                var renlyClan = ClanById(RenlyClanId);
                if (stannis == null || !stannis.IsAlive || renlyClan == null || renlyClan.IsEliminated) { Line("Renly - nie dotyczy (Stannis " + Nm(stannis) + ", rod Renly'ego " + (renlyClan == null ? "brak" : "wyeliminowany") + ")."); return; }
                _sRenly++;
                var sp = OwnParty(stannis);
                Settlement se = null;
                try { se = Settlement.Find(StormsEndId); } catch { }
                MobileParty gar = null;
                // recenzja 629: Storm's End musi przejsc do Stannisa razem z rodami Krain Burzy (wlasciciel - rod Renly'ego, rod Krain Burzy poza Bucklerami
                // i graczem, albo juz Smocza Skala); twierdza wroga (np. zdobyta przez korone) - ludzie Renly'ego nie ida do cudzej zalogi
                bool seOurs = false;
                try
                {
                    var oc = se != null ? se.OwnerClan : null;
                    var dsk = KingdomById(DragonstoneId);
                    seOurs = oc != null && oc != Clan.PlayerClan && (oc == renlyClan || (oc.Kingdom != null && ((oc.Kingdom.StringId == StormId && oc.StringId != BucklerId) || oc.Kingdom == dsk)));   // Bucklerowie - ROT przenosi ich do Westerlands
                }
                catch (Exception e) { Stumble("Renly(wlasciciel)", e); }
                if (!seOurs) se = null;
                try { if (se != null && se.Town != null) { gar = se.Town.GarrisonParty; if (gar == null && !se.IsUnderSiege) { se.AddGarrisonParty(); gar = se.Town.GarrisonParty; } } } catch (Exception e) { Stumble("Renly(zaloga)", e); }
                int total = 0, toSt = 0, toGar = 0, skipped = 0, parties = 0;
                foreach (var wp in renlyClan.WarPartyComponents.ToList())
                {
                    var mp = wp != null ? wp.MobileParty : null;
                    if (mp == null || !mp.IsActive || mp.IsMainParty || mp == sp) continue;
                    parties++;
                    int men = 0;
                    foreach (var el in mp.MemberRoster.GetTroopRoster()) if (el.Character != null && !el.Character.IsHero) men += el.Number;
                    total += men;
                    if (mp.MapEvent != null || mp.SiegeEvent != null) { skipped += men; continue; }   // w bitwie / oblezeniu rostera nie ruszamy - przepadaja jak w ROT
                    if (sp != null && sp.MapEvent == null) toSt += MoveMen(mp.MemberRoster, sp.MemberRoster, Room(sp), 1.0);
                    if (gar != null && gar.MapEvent == null) toGar += MoveMen(mp.MemberRoster, gar.MemberRoster, int.MaxValue, 1.0);
                }
                // kiesa: glowa rodu Renly'ego -> Stannis (nastepca, regula (c) FallenCrown)
                long gold = 0;
                var renly = renlyClan.Leader;
                try { if (renly != null && renly.IsAlive && renly.Gold > 0) { gold = renly.Gold; GiveGoldAction.ApplyBetweenCharacters(renly, stannis, renly.Gold, true); } }
                catch (Exception e) { Stumble("Renly(kiesa)", e); gold = -1; }
                Line("Renly - smierc Renly'ego | dzien " + day + " | druzyn rodu " + parties + ", szeregowych " + total + ": do druzyny Stannisa " + toSt
                     + (sp == null ? " (Stannis bez druzyny)" : " (" + Nm(sp) + ", teraz " + sp.MemberRoster.TotalManCount + "/" + sp.Party.PartySizeLimit + ")")
                     + ", do zalogi Storm's End " + toGar + (!seOurs ? " (Storm's End nie przechodzi do Stannisa)" : gar == null ? " (brak zalogi)" : "") + ", w bitwie/oblezeniu (przepadaja jak w ROT) " + skipped
                     + ", zostaje bez miejsca " + Math.Max(0, total - toSt - toGar - skipped) + " | kiesa Renly'ego " + gold + " zl -> Stannis | karencja wojny 166 (B): rodow " + _carry.Count + ".");
            }
            catch (Exception e) { Stumble("RenlyPrefix", e); }
        }

        /// <summary>Postfiks ExecuteRenly: Florentowie z Reach do Smoczej Skaly (z lennami i druzynami), jak w ksiazce. Nie rzuca.</summary>
        public static void RenlyPostfix()
        {
            if (!HostOn) return;
            try
            {
                var fl = ClanById(FlorentId);
                var ds = KingdomById(DragonstoneId);
                if (fl == null || fl.IsEliminated || ds == null || ds.IsEliminated || fl == Clan.PlayerClan || fl.Kingdom == ds) { Line("Florentowie - nie dotyczy (" + (fl == null ? "brak rodu" : Nm(fl) + " w " + (fl.Kingdom != null ? fl.Kingdom.StringId : "-")) + ")."); return; }
                var old = fl.Kingdom;
                if (old == null || old.StringId != ReachId || old.RulingClan == fl) { Line("Florentowie - nie dotyczy (krolestwo " + (old != null ? old.StringId : "-") + ")."); return; }
                int fiefs = fl.Fiefs != null ? fl.Fiefs.Count : 0;
                ChangeKingdomAction.ApplyByJoinToKingdomByDefection(fl, old, ds);
                _sFlorent++;
                if (CarryOn && ClanBudget.AtWarPublic(old.RulingClan)) _carry[fl] = Today + Math.Max(1, Settings.Current.BudgetHysteresisDays);
                Line("Florentowie - " + Nm(fl) + " z Reach do Smoczej Skaly (ksiazka: po smierci Renly'ego przechodza do Stannisa) | lenn " + fiefs + ", teraz krolestwo " + (fl.Kingdom != null ? fl.Kingdom.StringId : "-") + ".");
            }
            catch (Exception e) { Stumble("RenlyPostfix", e); }
        }

        // ================================================================ E: po Czarnym Nurcie

        /// <summary>Postfiks ROT BlackwaterEvent.HandleDoneButton: Stannis przegral - lenna Florentow przy Stannisie do Garlana Tyrella (Reach). Linia sily. Nie rzuca.</summary>
        public static void BwDonePostfix(object __instance)
        {
            try { DailyStrength(true); } catch (Exception e) { Stumble("BwDone(linia)", e); }
            if (!HostOn || __instance == null) return;
            try
            {
                var fw = AccessTools.Field(__instance.GetType(), "StannisWon");
                if (fw != null && (bool)fw.GetValue(__instance)) return;
                var fl = ClanById(FlorentId);
                var ds = KingdomById(DragonstoneId);
                if (fl == null || fl.IsEliminated || ds == null || fl.Kingdom != ds || fl.Fiefs == null || fl.Fiefs.Count == 0) return;
                var reach = KingdomById(ReachId);
                var to = HeroById(GarlanId);
                if (to == null || to.IsPrisoner || to.Clan == null || to.Clan.Kingdom == null || to.Clan.Kingdom == ds)
                    to = reach != null && !reach.IsEliminated && reach.Leader != null && reach.Leader.IsAlive ? reach.Leader : null;
                if (to == null) { Line("Florentowie po Czarnym Nurcie - brak odbiorcy lenn w Reach (Garlan Tyrell i wladca Reach)."); return; }
                var names = new List<string>();
                foreach (var t in fl.Fiefs.ToList())
                {
                    var st = t != null ? t.Settlement : null;
                    if (st == null || st.IsUnderSiege) continue;
                    ChangeOwnerOfSettlementAction.ApplyByDefault(to, st);
                    names.Add(Nm(st)); _sFiefs++;
                }
                Line("Florentowie po Czarnym Nurcie - Stannis przegral: lenna " + string.Join(", ", names.ToArray()) + " -> " + Nm(to) + " (ksiazka: Brightwater dostaje Garlan Tyrell), rod "
                     + Nm(fl) + " zostaje przy Stannisie.");
            }
            catch (Exception e) { Stumble("BwDonePostfix", e); }
        }

        // ================================================================ B: karencja wojny w budzecie 166

        /// <summary>ClanBudget.AtWar: rod przeniesiony przez smierc Renly'ego liczy sie jako w wojnie do konca karencji. Nie rzuca.</summary>
        internal static bool CarryWar(Clan c)
        {
            if (c == null || _carry.Count == 0 || !CarryOn) return false;
            try
            {
                int until;
                if (!_carry.TryGetValue(c, out until)) return false;
                if (Today > until) { _carry.Remove(c); return false; }
                return true;
            }
            catch { return false; }
        }

        // ================================================================ C: kryzys korony (zapas skarbca, skrzynia wojenna rodow)

        /// <summary>Smocza Skala: od okna "Stannis Sails for King's Landing" do konca Czarnego Nurtu (wydarzenie oblezenia zakonczone). Pamiec godzinna. Nie rzuca.</summary>
        internal static bool Expedition()
        {
            int hr = -1;
            try { hr = (int)CampaignTime.Now.ToHours; } catch { }
            if (hr == _expHour) return _expedition;
            _expHour = hr; _expedition = false;
            try
            {
                if (_tBwNotif == null || _tBwSiege == null || _tBw == null) return false;
                _expedition = Total(Inst(_tBwNotif)) > 0 && Total(Inst(_tBwSiege)) == 0 && Total(Inst(_tBw)) == 0;
            }
            catch (Exception e) { Stumble("Expedition", e); }
            return _expedition;
        }

        private static Settlement CapitalOf(Kingdom k)
        {
            var rc = k != null ? k.RulingClan : null;
            var hs = rc != null ? rc.HomeSettlement : null;
            if (hs != null && hs.IsVillage && hs.Village != null) hs = hs.Village.Bound;
            // recenzja 629: siedziba w rekach wroga (HomeSettlement zostaje po utracie) to nie stolica w kryzysie - jej oblezenie przez swoich nie odmraza zapasu
            return hs != null && (hs.IsTown || hs.IsCastle) && hs.MapFaction == k ? hs : null;
        }

        /// <summary>Kryzys korony krolestwa `k`: stolica (siedziba rodu panujacego) oblegana albo wyprawa fabularna (Smocza Skala, Czarny Nurt). Klucz BlackwaterMuster629. Nie rzuca.</summary>
        internal static bool Crisis(Kingdom k, out string why)
        {
            why = null;
            if (!MusterOn || k == null || k.IsEliminated) return false;
            try
            {
                if (k.StringId == DragonstoneId && Expedition()) { why = "wyprawa na Krolewska Przystan"; return true; }
                var cap = CapitalOf(k);
                if (cap != null && cap.IsUnderSiege) { why = "stolica " + Nm(cap) + " oblegana"; return true; }
            }
            catch (Exception e) { Stumble("Crisis", e); }
            return false;
        }

        /// <summary>KingdomTreasury.CrownSurplusPlan: zapas wojny nie hamuje doplaty do zoldu rodow w kryzysie korony. Zwraca zapas do liczenia nadwyzki (0 w kryzysie). Nie rzuca.</summary>
        internal static long ReserveFor(Kingdom k, long reserve)
        {
            try
            {
                string why;
                if (reserve <= 0 || !Crisis(k, out why)) return reserve;
                _dUnfrozen[k.StringId + " (" + why + ")"] = reserve;
                return 0;
            }
            catch (Exception e) { Stumble("ReserveFor", e); return reserve; }
        }

        /// <summary>ClanBudget (rod w wojnie z skrzynia): mnoznik tempa skrzyni wojennej w kryzysie korony przy przewadze wroga w polu (pomiar 613c). 1 - bez zmian. Nie rzuca.</summary>
        internal static double ChestFactor(Clan c)
        {
            try
            {
                var k = c != null ? c.Kingdom : null;
                string why;
                if (k == null || c.IsUnderMercenaryService || !Crisis(k, out why)) return 1.0;
                var s = Settings.Current;
                int day = Today;
                if (day != _pDayN) { _pDay.Clear(); _pDayN = day; }
                double p;
                if (!_pDay.TryGetValue(k, out p))
                {
                    double own, foe; int men;
                    p = LocalFront334e.FieldBalance(k, out own, out foe, out men) && foe > 0 ? (own > 0 ? foe / own : 1e9) : 0;
                    _pDay[k] = p;
                }
                if (!(p > 1)) return 1.0;
                double days0 = Math.Max(1f, s.WarChestDays);
                double step = Math.Max(0f, Math.Min(1f, s.CrownWarAidRecruitStep));
                double floor = step > 0 ? Math.Max(1.0, Math.Min(days0, 1.0 / step)) : days0;
                double d = Math.Max(floor, days0 / p);
                return days0 / d;
            }
            catch (Exception e) { Stumble("ChestFactor", e); return 1.0; }
        }

        internal static void NoteChest(double add) { if (add > 0) { _dChestAdd += (long)add; _dChestN++; } }

        // ================================================================ C (pobor zalog) i D (wodz z armia) - SetupSiegeAttackers

        private static bool RotMoves(MobileParty mp, MobileParty leader)
        {
            return mp != null && !mp.IsMainParty && mp != leader && mp.IsActive && mp.IsLordParty && mp.LeaderHero != null && mp.MapEvent == null && mp.SiegeEvent == null;
        }

        /// <summary>Prefiks ROT BlackwaterSiegeEvent.SetupSiegeAttackers (po 628): linia sily przed oblezeniem; czekanie na polowe druzyn (D); pobor zalog (C). Nie rzuca.</summary>
        public static bool SetupPrefix(object __instance, bool __runOriginal)
        {
            _setupMoves = false;
            if (!__runOriginal || __instance == null) return true;
            try
            {
                var stannis = Stannis();
                var sp = OwnParty(stannis);
                var kl = KingsLanding();
                var ds = KingdomById(DragonstoneId);
                if (sp == null || ds == null) return true;   // 628 juz zdecydowal (wodz z druzyna) - tu tylko gdy cos nie tak; ROT bez zmian
                bool moves = sp.SiegeEvent == null || kl == null || sp.SiegeEvent != kl.SiegeEvent;
                if (!moves) return true;
                var davos = Davos();
                var ours = new List<MobileParty>();
                int all = 0;
                foreach (var c in ds.Clans)
                {
                    if (c == null || c.IsEliminated || c.WarPartyComponents == null) continue;
                    foreach (var wp in c.WarPartyComponents)
                    {
                        var mp = wp != null ? wp.MobileParty : null;
                        if (mp == null || !mp.IsActive || !mp.IsLordParty || mp.IsMainParty || mp == sp || mp.LeaderHero == null || (davos != null && mp.LeaderHero == davos)) continue;
                        all++;
                        if (RotMoves(mp, sp)) ours.Add(mp);
                    }
                }
                double waited = -1, st0 = StartHours(__instance);
                try { if (st0 >= 0) waited = (CampaignTime.Now.ToHours - st0) / 24.0; } catch { }
                // D: zabezpieczenie - mniej niz polowa druzyn wolna (bitwa, oblezenie) - czekamy, najwyzej tydzien od startu wydarzenia (limit 628)
                if (LandOn && all > 0 && ours.Count * 2 < all && waited >= 0 && waited < CampaignTime.DaysInWeek)
                {
                    _sWait++;
                    int d = Today;
                    if (d != _waitDay) { _waitDay = d; Line("Czarny Nurt - CZEKA na chorazych: do przeniesienia " + ours.Count + " z " + all + " druzyn Smoczej Skaly (reszta w bitwie albo oblezeniu) | dzien " + d + " | od startu " + waited.ToString("0.0", Inv) + " z " + CampaignTime.DaysInWeek + " dob - ROT probuje co godzine."); }
                    return false;   // SetupSiegeArmy zostaje true - ROT sprobuje za godzine
                }
                _setupMoves = true;
                try { Line("Czarny Nurt - przed oblezeniem | " + Strength(ds, sp) + " | do przeniesienia " + ours.Count + " z " + all + " druzyn."); } catch (Exception e) { Stumble("Setup(linia)", e); }
                if (MusterOn && st0 >= 0 && _levyStartTime != st0) { _levyStartTime = st0; Levy(ds, sp, ours); }
            }
            catch (Exception e) { Stumble("SetupPrefix", e); }
            return true;
        }

        /// <summary>C: zalogi twierdz Smoczej Skaly (nieoblezonych) oddaja ludzi ponad GarrisonPeaceShare do druzyn, ktore ROT przenosi pod Krolewska Przystan.</summary>
        private static void Levy(Kingdom ds, MobileParty sp, List<MobileParty> ours)
        {
            var s = Settings.Current;
            double keep = Math.Max(0f, Math.Min(1f, s.GarrisonPeaceShare));
            double share = 1.0 - keep;
            int forts = 0, taken = 0, before = 0, toLord = 0, toKing = 0, toOther = 0, left = 0;
            var notes = new List<string>();
            foreach (var st in Settlement.All)
            {
                if (st == null || !(st.IsTown || st.IsCastle) || st.Town == null || st.OwnerClan == null || st.OwnerClan.Kingdom != ds || st.IsUnderSiege) continue;
                var gar = st.Town.GarrisonParty;
                if (gar == null || !gar.IsActive || gar.MapEvent != null) continue;
                int men = 0;
                foreach (var el in gar.MemberRoster.GetTroopRoster()) if (el.Character != null && !el.Character.IsHero) men += el.Number;
                if (men <= 0) continue;
                before += men;
                int want = 0;
                foreach (var el in gar.MemberRoster.GetTroopRoster()) if (el.Character != null && !el.Character.IsHero) want += (int)Math.Floor(el.Number * share);
                if (want <= 0) continue;
                forts++;
                // kolejnosc odbiorcow: druzyny pana twierdzy, Stannis, inne druzyny (najwiecej miejsca)
                var order = new List<MobileParty>();
                foreach (var mp in ours) if (mp.ActualClan == st.OwnerClan) order.Add(mp);
                if (sp.MapEvent == null) order.Add(sp);   // recenzja 629: ROT nie sprawdza bitwy wodza przy ustawieniu - rostera w bitwie nie ruszamy
                foreach (var mp in ours.OrderByDescending(Room)) if (!order.Contains(mp)) order.Add(mp);
                int got = 0;
                foreach (var mp in order)
                {
                    if (got >= want) break;
                    int room = Room(mp);
                    if (room <= 0) continue;
                    int n = MoveMenShare(gar.MemberRoster, mp.MemberRoster, Math.Min(room, want - got), share);
                    got += n;
                    if (mp == sp) toKing += n; else if (mp.ActualClan == st.OwnerClan) toLord += n; else toOther += n;
                }
                taken += got; left += want - got;
                if (notes.Count < 12) notes.Add(Nm(st) + " " + got + "/" + men);
            }
            _sLevy += taken;
            Line("Zbiorka chorazych (629) - zalogi przy wyplynieciu | dzien " + Today + " | twierdz " + forts + ", w zalogach " + before + " ludzi, do druzyn " + taken
                 + " (ponad " + keep.ToString("0.00", Inv) + " zalogi - GarrisonPeaceShare): do druzyn panow " + toLord + ", do Stannisa " + toKing + ", do innych " + toOther
                 + ", bez miejsca (zostaja) " + left + " | Stannis teraz " + sp.MemberRoster.TotalManCount + "/" + sp.Party.PartySizeLimit
                 + (notes.Count > 0 ? " | " + string.Join(", ", notes.ToArray()) : "") + ".");
        }

        /// <summary>Jak MoveMen, ale z kazdego rodzaju najwyzej `share` stanu wyjsciowego (zaloga trzyma 70% kazdego rodzaju).</summary>
        private static int MoveMenShare(TroopRoster src, TroopRoster dst, int max, double share)
        {
            if (src == null || dst == null || max <= 0) return 0;
            int moved = 0;
            foreach (var el in src.GetTroopRoster().ToList())
            {
                if (moved >= max) break;
                if (el.Character == null || el.Character.IsHero || el.Number <= 0) continue;
                int n = Math.Min((int)Math.Floor(el.Number * share), max - moved);
                if (n <= 0) continue;
                int w = Math.Min(el.WoundedNumber, (int)Math.Round(el.WoundedNumber * (double)n / el.Number));
                src.AddToCounts(el.Character, -n, false, -w);
                dst.AddToCounts(el.Character, n, false, w);
                moved += n;
            }
            return moved;
        }

        /// <summary>Druzyna lorda, u ktorego gracz sluzy w ROT; null - nie sluzy.</summary>
        private static MobileParty EnlistedLordParty()
        {
            try
            {
                var sub = AccessTools.TypeByName("ROT.SubModule");
                var fb = sub != null ? AccessTools.Field(sub, "EnlistmentBehavior") : null;
                var beh = fb != null ? fb.GetValue(null) : null;
                if (beh == null) return null;
                var fi = AccessTools.Field(beh.GetType(), "IsEnlisted");
                var fh = AccessTools.Field(beh.GetType(), "EnlistedHero");
                if (fi == null || fh == null || !(fi.GetValue(beh) is bool b) || !b) return null;
                var h = fh.GetValue(beh) as Hero;
                return h != null ? h.PartyBelongedTo : null;
            }
            catch { return null; }
        }

        /// <summary>Postfiks SetupSiegeAttackers (po 334c): druzyna wodza z bramy Krolewskiej Przystani do punktu ladowania chorazych (D). Nie rzuca.</summary>
        public static void SetupPostfix(object __instance, bool __runOriginal)
        {
            bool moved = _setupMoves; _setupMoves = false;
            if (!__runOriginal || !moved || __instance == null) return;
            try
            {
                // recenzja 629: zegar rozkazu oblezenia od PIERWSZEGO ustawienia w tym wydarzeniu - armia rozwiazana z bezczynnosci (600) i ustawiona przez ROT
                // ponownie nie zeruje tygodnia (inaczej petla: postoj, rozpad, ponowne ustawienie - bez szturmu)
                double ev0 = StartHours(__instance);
                if (_setupAt < 0 || _setupEv != ev0) { _setupAt = CampaignTime.Now.ToHours; _setupEv = ev0; }
                var lp = _fLeader.GetValue(__instance) as MobileParty;
                var army = _fArmy != null ? _fArmy.GetValue(__instance) as Army : null;
                if (!LandOn || lp == null || !lp.IsActive || lp.MapEvent != null) return;
                int parts = 0, men = 0;
                if (army != null) foreach (var mp in army.Parties) if (mp != null) { parts++; men += mp.MemberRoster.TotalManCount; }
                var pos = new CampaignVec2(Landing, true);
                if (lp.IsTransitionInProgress) lp.CancelNavigationTransition();
                lp.Position = pos;
                lp.IsCurrentlyAtSea = false;
                var enl = EnlistedLordParty();
                if (enl != null && enl == lp && MobileParty.MainParty != null && MobileParty.MainParty.MapEvent == null)
                {
                    if (MobileParty.MainParty.IsTransitionInProgress) MobileParty.MainParty.CancelNavigationTransition();
                    MobileParty.MainParty.Position = pos;
                    MobileParty.MainParty.IsCurrentlyAtSea = false;
                }
                _sLand++;
                Line("Czarny Nurt - wodz z armia: " + Nm(lp) + " (" + lp.MemberRoster.TotalManCount + " ludzi) z bramy do punktu ladowania (510, 397) | armia partii " + parts + ", ludzi " + men
                     + " | ROT rusza na oblezenie przy sile armii >= 0.75 obroncow; bez ruszenia po " + CampaignTime.DaysInWeek + " dob - rozkaz oblezenia.");
            }
            catch (Exception e) { Stumble("SetupPostfix", e); }
        }

        // ================================================================ godzina: armia, ktora nie rusza; linia sily raz na dobe

        internal static void Hourly()
        {
            RefundOnce();   // 629b: raz na sesje, pierwsza godzina po wczytaniu (wyjatki liczy sam)
            try { Stall(); } catch (Exception e) { Stumble("Stall", e); }
            try
            {
                int d = Today;
                if (d == _lineDay) return;
                _lineDay = d;
                DailyStrength(false);
            }
            catch (Exception e) { Stumble("Hourly(linia)", e); }
        }

        private static void Stall()
        {
            if (!LandOn || _tBwSiege == null || _fLeader == null) return;
            var ev = Inst(_tBwSiege);
            if (!Active(ev)) return;
            if (_fSetup != null && (bool)_fSetup.GetValue(ev)) return;
            if (_fStarted != null && (bool)_fStarted.GetValue(ev)) return;
            var lp = _fLeader.GetValue(ev) as MobileParty;
            var kl = KingsLanding();
            if (lp == null || !lp.IsActive || lp.Army == null || lp.MapEvent != null || lp.SiegeEvent != null || kl == null) return;
            if (lp.DefaultBehavior == AiBehavior.BesiegeSettlement) return;
            double evStart = StartHours(ev);
            double since = _setupAt >= 0 && _setupEv == evStart ? _setupAt : evStart;
            if (since < 0 || CampaignTime.Now.ToHours - since < CampaignTime.DaysInWeek * 24.0) return;
            SetPartyAiAction.GetActionForBesiegingSettlement(lp, kl, MobileParty.NavigationType.Default, false);
            _sStall++;
            int d = Today;
            if (d != _stallDay)
            {
                _stallDay = d;
                Line("Czarny Nurt - armia " + Nm(lp) + " stoi " + ((CampaignTime.Now.ToHours - since) / 24.0).ToString("0.0", Inv) + " dob od ustawienia (za slaba wobec 0.75 obroncow) - rozkaz oblezenia Krolewskiej Przystani"
                     + " (ksiazka: Stannis atakuje) | armia ludzi " + lp.Army.TotalManCount + ", sila " + lp.Army.EstimatedStrength.ToString("0", Inv) + ".");
            }
        }

        /// <summary>Linia "sila Smoczej Skaly" raz na dobe - od smierci Renly'ego (Krainy Burzy nie ma) do konca Czarnego Nurtu; force - zawsze.</summary>
        private static void DailyStrength(bool force)
        {
            var s = Settings.Current;
            if (s == null || !s.LogEnabled) return;
            var ds = KingdomById(DragonstoneId);
            if (ds == null || ds.IsEliminated) return;
            if (!force)
            {
                var storm = KingdomById(StormId);
                if (storm != null && !storm.IsEliminated) return;                     // przed smiercia Renly'ego - nic
                if (_tBw != null && Total(Inst(_tBw)) > 0) return;                    // po Czarnym Nurcie - nic
            }
            var sb = new StringBuilder();
            sb.Append("sila Smoczej Skaly | dzien ").Append(Today).Append(force ? " (koniec Czarnego Nurtu)" : "").Append(" | ").Append(Strength(ds, OwnParty(Stannis())));
            var crown = KingdomById(CrownId);
            if (crown != null && !crown.IsEliminated) { int cm, cp; FieldMen(crown, out cm, out cp); sb.Append(" | korona dla porownania: druzyn ").Append(cp).Append(", ludzi w polu ").Append(cm); }
            string why;
            sb.Append(" | wyprawa (okno Stannis Sails) ").Append(Expedition() ? "TAK" : "NIE").Append(", kryzys korony ").Append(Crisis(ds, out why) ? "TAK (" + why + ")" : "NIE");
            try { long res = KingdomTreasury.WarReserveFor(ds); sb.Append(", skarbiec ").Append(ds.KingdomBudgetWallet).Append(", zapas wojny ").Append(res); } catch { }
            sb.Append(" | doba wczesniej: skrzynie rodow szybciej (C) ").Append(_dChestN).Append(" razy, +").Append(_dChestAdd).Append(" zl pulapu");
            if (_dUnfrozen.Count > 0) sb.Append(", zapas wojny bez hamulca W5b: ").Append(string.Join(", ", _dUnfrozen.Select(kv => kv.Key + " " + kv.Value).ToArray()));
            sb.Append(" | sesja: pobor zalog ").Append(_sLevy).Append(", wodz do ladowania ").Append(_sLand).Append(", czekanie ").Append(_sWait).Append(", rozkaz oblezenia ").Append(_sStall).Append(", potkniecia ").Append(_stumbles).Append('.');
            _dChestAdd = 0; _dChestN = 0; _dUnfrozen.Clear();
            Line(sb.ToString());
        }

        private static void FieldMen(Kingdom k, out int men, out int parties)
        {
            men = 0; parties = 0;
            foreach (var c in k.Clans)
            {
                if (c == null || c.IsEliminated || c.WarPartyComponents == null) continue;
                foreach (var wp in c.WarPartyComponents)
                {
                    var mp = wp != null ? wp.MobileParty : null;
                    if (mp == null || !mp.IsActive || !mp.IsLordParty) continue;
                    parties++; men += mp.MemberRoster.TotalManCount;
                }
            }
        }

        /// <summary>Rody, druzyny, ludzie w polu, w armii Stannisa, zalogi - Smocza Skala.</summary>
        private static string Strength(Kingdom ds, MobileParty sp)
        {
            int clans = 0, withParty = 0, parties = 0, men = 0, healthy = 0, garMen = 0, forts = 0, besieged = 0;
            foreach (var c in ds.Clans)
            {
                if (c == null || c.IsEliminated) continue;
                clans++;
                bool any = false;
                if (c.WarPartyComponents != null)
                    foreach (var wp in c.WarPartyComponents)
                    {
                        var mp = wp != null ? wp.MobileParty : null;
                        if (mp == null || !mp.IsActive || !mp.IsLordParty) continue;
                        any = true; parties++;
                        men += mp.MemberRoster.TotalManCount; healthy += mp.MemberRoster.TotalHealthyCount;
                    }
                if (any) withParty++;
            }
            foreach (var st in Settlement.All)
            {
                if (st == null || !(st.IsTown || st.IsCastle) || st.Town == null || st.OwnerClan == null || st.OwnerClan.Kingdom != ds) continue;
                forts++;
                if (st.IsUnderSiege) besieged++;
                var g = st.Town.GarrisonParty;
                if (g != null && g.IsActive) garMen += g.MemberRoster.TotalManCount;
            }
            int armyParts = 0, armyMen = 0;
            var army = sp != null ? sp.Army : null;
            if (army != null) foreach (var mp in army.Parties) if (mp != null) { armyParts++; armyMen += mp.MemberRoster.TotalManCount; }
            return "rody " + clans + " (z druzyna " + withParty + "), druzyny lordow " + parties + ", ludzi w polu " + men + " (zdrowych " + healthy + "), zalogi " + garMen
                   + " ludzi w " + forts + " twierdzach (oblezonych " + besieged + ") - razem " + (men + garMen)
                   + " | Stannis: " + (sp == null ? "bez druzyny" : Nm(sp) + " " + sp.MemberRoster.TotalManCount + "/" + sp.Party.PartySizeLimit)
                   + ", w armii Stannisa " + (army == null ? "brak armii" : armyParts + " partii, " + armyMen + " ludzi");
        }
    }
}
