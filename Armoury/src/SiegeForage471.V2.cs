using System;
using System.Collections.Generic;
using System.Text;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 610-furaz (klucz SiegeForageV2; Jeff 16.11 "jak jest oblezenie, to wojsko rabuje okoliczne wsie w celu zdobycia jedzenia"). FURAZERZY OBOZU OBLEZNICZEGO AI.
    /// DOWOD (logi 16.11, The Rills): furaz 471b-3 bral tylko zboze i tylko z jednej wsi okregu twierdzy, 26-52 szt./dobe, karmil 3-5 z 15 druzyn, a zapas obozu spadl
    /// 15.92 -> 9.83 doby w 13 dob; wies nie tracila zlota, towaru, stada ani ludzi. Prog 5 dob byl staly (nie z gry).
    /// ODTAD raz na dobe dla kazdego obozu AI (ta sama regula 471: SiegeWalls.Acts471; wodzem nie gracz - gracz: 611):
    ///  - zapas obozu = suma jedzenia / suma zuzycia druzyn obozu; furaz, gdy zapas &lt; NeededFoodsInDaysThresholdForSiege (model gry, 12 dob - ten sam prog,
    ///    od ktorego gra w ogole pozwala lordowi zaczac oblezenie); potrzeba = braki druzyn do progu (kazda do swojego zuzycia x prog);
    ///  - oddzial (wirtualny, bez partii): ludzi = waga potrzebnego zboza / udzwig czlowieka z modelu udzwigu gry (roznica pojemnosci wodza z 1 czlowiekiem wiecej),
    ///    co najmniej milicja pierwszej wsi + 1 (furazerzy ida w sile); najwyzej tylu, by oboz bez nich dalej spelnial KONTYNUUJ 334e (q_obl bez oddzialu &lt;= 0.8 -
    ///    ostatni sad obozu z pelnym obozem, bez sadu: zaloga / oboz) i najwyzej pol obozu (reszta trzyma szance i machiny); inaczej furazu nie ma (oboz za slaby);
    ///  - cele: wsie wroga w promieniu R = pol doby marszu (model predkosci gry dla wodza x 12 h); najpierw wsie okregu oblezonej osady, potem od najblizszej;
    ///    zlupione / wypalone / pusty spichlerz na koniec; Zelazni ze statkami - takze wsie osiagalne morzem w pol doby zeglugi (AiHelper: droga morska);
    ///    wies, ktora zaplacila okup frakcji (RaidTribute), i wies gracza przy 471b-5 NIE - pominieta;
    ///  - ryzyko: wroga druzyna lorda w zasiegu wzroku wsi silniejsza niz oddzial - wies pominieta; milicja wsi wieksza niz oddzial - odparci: polegli
    ///    0.2 x oddzial x milicja / (oddzial + milicja) z druzyn obozu (ksiega ludzi FDieBattle), bez lupu, oddzial wraca;
    ///  - lup: DistrictRaid.ForageStrike (te same funkcje co rabunek 609): ludzie okregu, zboze do potrzeb i udzwigu, stado, towar, zloto sR do wodza obozu; najwyzej
    ///    3 wsie na dobe; opinia jak 471b-3 (-1 relacji wodza z notablami wsi na dobe, najwyzej 20 na oblezenie);
    ///  - oddzial poza obozem 1 dobe: sad oblezenia 334e liczy oboz bez niego (AwayFrac - pamiec sesji, bez zapisu).
    /// RECENZJA 610: granica oddzialu z zalogi i odsieczy, ktora zdazy w czasie nieobecnosci (nie z calej odsieczy), ODSTAP - brak; zwiad przed wyjsciem (milicja ponad
    /// sily, silniejszy wrog - wies pominieta; oddzial w przewadze 1.25 nad milicja; odparcie tylko przy niepewnej przewadze, szansa = udzial milicji w sile);
    /// doba dzielona miedzy wsie planu (u = 1/n); okolica wyczerpana - raz doba marszu (2 doby poza obozem), dalej nic - oboz glodnieje; towar do wolnych taborow obozu;
    /// promien z predkosci pieszej modelu gry; decyzja GLOD 334e jak dotad z jedzenia wodza, wiersz pokazuje oboz.
    /// Klucz NIE - 471b-3 jak dotad. Wyjatek per oboz - licznik potkniec (One).
    /// </summary>
    internal static partial class SiegeForage471
    {
        internal static bool V2On { get { var s = Settings.Current; return s != null && s.SiegeForageV2; } }
        /// <summary>610: furaz V2 czynny (klucz 471b-3, klucz V2, spichlerze wsi).</summary>
        internal static bool V2Active { get { return On && V2On && Famine.On; } }
        private const double HalfDayHours = 12.0, MaxAwayFrac = 0.5, NoJudgeFrac = 0.25, RepelLoss = 0.2;
        private const int MaxVillagesDay = 3, MaxSeaChecks = 12, MaxLines = 40;

        // 610: oddzial poza obozem - oblezenie -> (godzina powrotu, ulamek sily obozu). Zapis w watku glownym (Daily), odczyt takze z mysli AI (LocalFront334e) - pod zamkiem
        private static readonly object _awayLk = new object();
        private static readonly Dictionary<SiegeEvent, KeyValuePair<double, double>> _away = new Dictionary<SiegeEvent, KeyValuePair<double, double>>();
        private static int _vCamps, _vForaged, _vWeak, _vNoVill, _vRepelled, _vLost, _vVill, _vLooted, _vLines, _vMen, _vSkipFoe, _vStrong, _vOut, _vFar;
        private static long _vGrain, _vHerd, _vGoods, _vGold, _vBurn;
        private static double _vBal, _vHit;

        private static void ZeroV2()
        {
            _vCamps = _vForaged = _vWeak = _vNoVill = _vRepelled = _vLost = _vVill = _vLooted = _vLines = _vMen = _vSkipFoe = _vStrong = _vOut = _vFar = 0;
            _vGrain = _vHerd = _vGoods = _vGold = _vBurn = 0; _vBal = _vHit = 0.0;
        }
        private static void ResetV2() { lock (_awayLk) _away.Clear(); ZeroV2(); Reset611(); }

        /// <summary>610: ulamek sily obozu, ktory jest teraz na furazu (0 - nikt). Sad oblezenia 334e (JudgeCore). Nie rzuca, dowolny watek (tylko odczyt).</summary>
        internal static double AwayFrac(SiegeEvent ev)
        {
            try
            {
                if (ev == null || !V2Active) return 0.0;
                double now = CampaignTime.Now.ToHours;
                lock (_awayLk)
                {
                    KeyValuePair<double, double> a;
                    if (!_away.TryGetValue(ev, out a) || now >= a.Key) return 0.0;
                    return a.Value;
                }
            }
            catch { return 0.0; }
        }

        private static void DropAway(List<SiegeEvent> gone)
        {
            lock (_awayLk)
            {
                if (gone != null) foreach (var ev in gone) _away.Remove(ev);
                if (_away.Count == 0) return;
                double now = CampaignTime.Now.ToHours;
                List<SiegeEvent> old = null;
                foreach (var kv in _away) if (kv.Key == null || now >= kv.Value.Key) { if (old == null) old = new List<SiegeEvent>(); old.Add(kv.Key); }
                if (old != null) foreach (var ev in old) _away.Remove(ev);
            }
        }

        /// <summary>610: prog zapasu oblezenia z modelu gry (NeededFoodsInDaysThresholdForSiege, 12); bez modelu - 12.</summary>
        internal static double SiegeThreshold()
        {
            try { var c = Campaign.Current; if (c != null && c.Models != null && c.Models.MobilePartyAIModel != null) { double t = c.Models.MobilePartyAIModel.NeededFoodsInDaysThresholdForSiege; if (t > 0.0) return t; } } catch { }
            return 12.0;
        }

        /// <summary>610: udzwig jednego czlowieka z modelu gry (pojemnosc wodza z 1 pieszym wiecej - bez; perki wodza wliczone). Bez modelu - 20 kg (2 x 10 gry).</summary>
        private static double CarryPerMan(MobileParty lead)
        {
            try
            {
                var m = Campaign.Current.Models.InventoryCapacityModel;
                double a = m.CalculateInventoryCapacity(lead, false, false, 0).ResultNumber, b = m.CalculateInventoryCapacity(lead, false, false, 1).ResultNumber;
                if (b - a > 0.5) return b - a;
            }
            catch (Exception e) { Stumble("CarryPerMan", e); }
            return 20.0;
        }

        /// <summary>610: promien furazu - pol doby (x mult) marszu PIESZEGO (recenzja R1-7: model predkosci gry BaseSpeed - piechota bez premii konnicy; wodz wolniejszy -
        /// jego predkosc), mapa w jednostkach na godzine x 12 h.</summary>
        private static float LandRadius(MobileParty lead, double mult)
        {
            float sp = 0f, foot = 0f;
            try { var m = Campaign.Current.Models.PartySpeedCalculatingModel; foot = m.BaseSpeed; sp = m.CalculateBaseSpeed(lead).ResultNumber; } catch (Exception e) { Stumble("LandRadius", e); }
            if (foot > 0.05f && (!(sp > 0.05f) || foot < sp)) sp = foot;
            if (!(sp > 0.05f)) { try { sp = Campaign.Current.EstimatedAverageLordPartySpeed; } catch { sp = 3f; } }
            return (float)(sp * HalfDayHours * mult);
        }

        private sealed class Cand { public Village V; public float D; public bool Bound, Spent, Sea; public double Food, Mil; }

        /// <summary>610: druzyna obozu liczona do zapasu i furazu (ta sama miara co SiegeWalls2.CampFoodDays): aktywna, nie gracz, nie w bitwie, z taborem, nie nieumarli.</summary>
        internal static bool CampFoodOk(MobileParty mp)
        {
            try { return mp != null && mp.IsActive && !mp.IsMainParty && mp.MapEvent == null && mp.ItemRoster != null && !Undead.Party(mp); } catch { return false; }
        }

        /// <summary>610: wsie wroga w promieniu rL (ladem) / rS (morzem, Zelazni ze statkami); wsie okregu oblezonej osady zawsze. Tylko odczyt.</summary>
        private static List<Cand> Gather(Settlement st, MobileParty lead, IFaction kf, bool iron, float rL, float rS, bool playerOk)
        {
            var cand = new List<Cand>();
            var pos = st.GetPosition2D;
            float rMax = Math.Max(rL, rS);
            int seaChecks = 0;
            foreach (var v in Village.All)
            {
                var vs = v != null ? v.Settlement : null;
                if (vs == null) continue;
                bool bound = v.Bound == st;
                float dd = pos.Distance(vs.GetPosition2D);
                if (!bound && dd > rMax) continue;
                var vf = vs.MapFaction;
                if (vf == null || !FactionManager.IsAtWarAgainstFaction(vf, kf)) continue;   // tylko wsie wroga
                if ((vs.Party != null && vs.Party.MapEvent != null) || v.VillageState == Village.VillageStates.BeingRaided) continue;
                if (vs.OwnerClan == Clan.PlayerClan && !playerOk) continue;
                if (RaidTribute.SparedNow(vs, kf)) continue;
                bool sea = false;
                if (!bound && dd > rL)
                {
                    if (!iron || dd > rS || seaChecks >= MaxSeaChecks) continue;
                    seaChecks++;
                    MobileParty.NavigationType nav; float dist; bool fp;
                    AiHelper.GetBestNavigationTypeAndAdjustedDistanceOfSettlementForMobileParty(lead, vs, false, out nav, out dist, out fp);
                    if (nav != MobileParty.NavigationType.Naval && nav != MobileParty.NavigationType.All) continue;
                    sea = true;
                }
                double fd;
                if (!Famine.FoodOf(v, out fd)) fd = 0.0;
                cand.Add(new Cand { V = v, D = dd, Bound = bound, Spent = DistrictRaid.ForageSpent(v) || fd < RationsPerGrain, Sea = sea, Food = fd, Mil = Math.Max(0f, vs.Militia) });
            }
            cand.Sort((x, y) =>
            {
                if (x.Spent != y.Spent) return x.Spent ? 1 : -1;
                if (x.Bound != y.Bound) return x.Bound ? -1 : 1;
                return x.D.CompareTo(y.D);
            });
            return cand;
        }

        private static bool AnyFresh(List<Cand> c) { foreach (var x in c) if (!x.Spent) return true; return false; }

        /// <summary>
        /// 610 (recenzja R1-1, R1-4, R2-3): najwiekszy ulamek obozu, ktory moze odejsc na `days` dob. Ostatni sad 334e: ODSTAP (4) - nic; inaczej oboz bez oddzialu
        /// ma dalej KONTYNUUJ wobec tego, co moze go uderzyc, zanim oddzial wroci: (zaloga + odsiecz z przyjazdem &lt;= days) / (oboz pelny x (1 - f)) &lt;= 0.8.
        /// Odsiecz dalsza nie zdazy (stan 3 KONTYNUUJ-NIE-ZDAZY tez trzyma oboz pod murami). Bez sadu z 24 h: ta sama regula z sama zaloga i najwyzej 1/4 obozu
        /// (odsieczy nie znamy). Zawsze najwyzej pol obozu (reszta trzyma szance i machiny).
        /// </summary>
        private static double FracMax(SiegeEvent ev, IFaction kf, Settlement st, double str, double days, out double qb, out string why)
        {
            int state; double gar, rel, campF;
            why = null; qb = 0.0;
            double cap = MaxAwayFrac;
            if (LocalFront334e.LastForageBase(ev, kf, days, out state, out gar, out rel, out campF))
            {
                if (state == 4) { why = "sad 334e ODSTAP"; qb = 99.0; return 0.0; }
            }
            else
            {
                gar = 0.0; rel = 0.0; campF = str;
                foreach (var pb in st.GetInvolvedPartiesForEventType(TaleWorlds.CampaignSystem.MapEvents.MapEvent.BattleTypes.Siege)) if (pb != null) gar += Math.Max(0f, pb.EstimatedStrength);
                cap = NoJudgeFrac;
                why = "bez sadu 334e";
            }
            qb = campF > 0.0 ? (gar + rel) / campF : 99.0;
            return Math.Max(0.0, Math.Min(cap, 1.0 - qb / LocalFront334e.OpenQ));
        }

        /// <summary>611: plan furazu jednego obozu (wynik Prepare, wejscie Execute) - ten sam rachunek dla AI (tryb 0) i gracza (1 - wodz obozu, 2 - druzyna gracza w obozie AI).</summary>
        private sealed class Ctx
        {
            public SiegeEvent Ev; public Settlement St; public MobileParty Lead, Strike; public IFaction Kf; public string Tag, Extra;
            public double D0, Food, Use, Thr, Days, Gw, CarryMan, PlanGrain; public int Healthy, Men, Want, Mode;
            public List<MobileParty> Es, CampP; public int[] Qa; public List<Cand> Plan;
        }

        /// <summary>610: jeden oboz na dobe. Rzuca - Daily liczy potkniecie (One).
        /// 611: regula ForageRule611 (gracz w obozie AI albo w oblezonej osadzie nie wstrzymuje furazu AI - klucz SiegeForagePlayerMenu; NIE - Acts471 jak 610);
        /// oboz gracza - automat SiegeForagePlayerAuto (domyslnie NIE: furaz tylko z menu).</summary>
        private static void OneV2(SiegeEvent ev, ItemObject grain, StringBuilder sb)
        {
            bool p611 = PlayerMenuOn;
            if (!p611) { if (SiegeWalls.Acts471(ev) != null) return; }
            else
            {
                string why = SiegeWalls.ForageRule611(ev);
                if (why == "gracz") { if (PlayerAutoOn) PlayerAuto(ev, grain, 1); return; }
                if (why != null) return;
            }
            string pl, en;
            var c = Prepare(ev, grain, 0, true, out pl, out en);
            if (c != null) Execute(c, true, sb);
            if (p611 && PlayerAutoOn && PlayerIn(ev)) PlayerAuto(ev, grain, 2);   // druzyna gracza w obozie AI - automat dla siebie
        }

        /// <summary>
        /// 610/611: rachunek furazu obozu (zapas, potrzeby, oddzial, cele, zwiad). mode 0 - oboz AI (gracz pominiety, jak 610); 1 - gracz wodzem obozu (gracz i druzyny jego armii);
        /// 2 - druzyna gracza w obozie AI (jedzenie i potrzeby tylko gracza, granica oddzialu z calego obozu i z ludzi gracza). live: liczniki i linie 610 (AI);
        /// false - tylko rachunek (menu gracza, bez skutkow). pl - powod (log), en - powod dla gracza (napis). Tylko odczyt stanu gry. Rzuca.
        /// </summary>
        private static Ctx Prepare(SiegeEvent ev, ItemObject grain, int mode, bool live, out string pl, out string en)
        {
            pl = en = null;
            var st = ev != null ? ev.BesiegedSettlement : null;
            var camp = ev != null ? ev.BesiegerCamp : null;
            var lead = camp != null ? camp.LeaderParty : null;
            var main = MobileParty.MainParty;
            if (st == null || camp == null || lead == null) { en = "There is no siege camp here."; return null; }
            if (mode == 0 && lead.IsMainParty) return null;   // oboz gracza - 611
            if (mode == 1 && !lead.IsMainParty) return null;
            if (mode != 0 && main == null) return null;
            var kf = lead.MapFaction;
            if (kf == null) return null;
            // druzyny obozu: jedzenie, zuzycie, zdrowi, sila (ta sama miara co wiersz 334e - CampFoodOk); wodz pierwszy na liscie taborow
            // 611: tryb 1 liczy tez gracza; tryb 2 - jedzenie, potrzeby i tabory tylko gracza, sila i zdrowi calego obozu (granica FracMax)
            var eaters = new List<MobileParty>();
            var campP = new List<MobileParty>();
            var need = new List<double>();
            double food = 0.0, use = 0.0, str = 0.0;
            int healthy = 0, regs = 0;
            var seen = new HashSet<MobileParty>();
            foreach (var pb in camp.GetInvolvedPartiesForEventType())
            {
                var mp = pb != null ? pb.MobileParty : null;
                if (mp == null || !seen.Add(mp)) continue;
                bool isMain = mp.IsMainParty;
                if (isMain ? (mode == 0 || !MainFoodOk(mp)) : !CampFoodOk(mp)) continue;
                str += Math.Max(0f, pb.EstimatedStrength);
                healthy += Math.Max(0, pb.NumberOfHealthyMembers);
                if (mode == 2 && !isMain) continue;
                float ch = mp.FoodChange;
                food += Math.Max(0f, mp.Food);
                if (mp == lead || (mode == 2 && isMain)) campP.Insert(0, mp); else campP.Add(mp);
                if (ch < 0f) { use += -ch; eaters.Add(mp); need.Add(-ch); }
                if (mode != 0) regs += HealthyRegulars(mp);
            }
            if (!(use > 0.0) || eaters.Count == 0) { en = "Your men eat nothing here."; return null; }
            double thr = SiegeThreshold();
            double d0 = food / use;
            // Integracja 277 (recenzja 610/611): srednia obozu zakrywa male druzyny bez jedzenia (wodz z 30 dobami) - a CampFedOnly zabiera im furaz marszu.
            // Furaz rusza takze, gdy ktorakolwiek druzyna ma wlasny zapas ponizej KeepDays (5 dob); przydzialy nizej i tak sa na druzyne.
            double dMin = double.MaxValue;
            for (int i = 0; i < eaters.Count; i++) { double di = Math.Max(0f, eaters[i].Food) / need[i]; if (di < dMin) dMin = di; }
            if (d0 >= thr && dMin >= KeepDays) { en = "Enough food for " + F(d0, "0") + " days (foragers go below " + F(thr, "0") + ")."; return null; }
            if (live) _vCamps++;
            string tag = st.StringId + " (" + st.Name + ")";
            // oddzial jeszcze poza obozem (furaz dalszy - 2 doby): nowego nie ma (gracz - wlasna pamiec, PlayerAway)
            if (mode == 0 && AwayFrac(ev) > 0.0) { if (live) { _vOut++; Line(tag, d0, d0, thr, 0, null, 0, 0, null, "oddzial jeszcze poza obozem"); } return null; }
            // braki druzyn do progu; najglodniejsze (najmniej dob) najpierw
            var idx = new List<int>();
            for (int i = 0; i < eaters.Count; i++) idx.Add(i);
            idx.Sort((a, b) => (Math.Max(0f, eaters[a].Food) / need[a]).CompareTo(Math.Max(0f, eaters[b].Food) / need[b]));
            var es = new List<MobileParty>(); var quota = new List<int>();
            int want = 0;
            foreach (int i in idx)
            {
                int q = (int)Math.Ceiling(thr * need[i] - Math.Max(0f, eaters[i].Food));
                if (q <= 0) continue;
                es.Add(eaters[i]); quota.Add(q); want += q;
            }
            if (want <= 0) { en = "Enough food for now."; return null; }
            var qa = quota.ToArray();
            double gw = Math.Max(0.1, (double)grain.Weight);
            double carryMan = CarryPerMan(lead);
            int menNeed = (int)Math.Ceiling(want * gw / carryMan);
            // cele: wsie wroga w promieniu pol doby marszu pieszego (+ morzem u Zelaznych ze statkami); okolica wyczerpana - raz dalej (doba marszu, 2 doby poza obozem)
            var s = Settings.Current;
            bool playerOk = mode != 0 || (s != null && s.SiegeTimeRulesPlayerHoldings);
            bool iron = ReaverLaw.RaidGroup(lead.Party) >= 0 && lead.Ships != null && lead.Ships.Count > 0;
            float rS0 = 0f;
            if (iron) { try { rS0 = (float)(Campaign.Current.EstimatedAverageLordPartyNavalSpeed * HalfDayHours); } catch { rS0 = 0f; } }
            float rL = LandRadius(lead, 1.0), rS = rS0;
            double days = 1.0;
            var cand = Gather(st, lead, kf, iron, rL, rS, playerOk);
            if (!AnyFresh(cand))
            {
                rL = LandRadius(lead, 2.0); rS = 2f * rS0; days = 2.0;   // recenzja R1-3: blisko nic - doba marszu w jedna strone
                cand = Gather(st, lead, kf, iron, rL, rS, playerOk);
                if (AnyFresh(cand) && live) _vFar++;
            }
            if (!AnyFresh(cand))
            {
                pl = (cand.Count == 0 ? "brak wsi wroga" : "okolica wyczerpana (" + cand.Count + " wsi zlupionych, wypalonych albo bez zboza)") + " w promieniu "
                     + F(rL, "0.0") + (iron ? "/" + F(rS, "0.0") + " morzem" : "");
                en = cand.Count == 0 ? "No enemy village within a day's march." : "The countryside is stripped bare.";
                if (live) { _vNoVill++; Line(tag, d0, d0, thr, 0, null, 0, 0, null, pl + " - oddzial nie wychodzi, oboz glodnieje (sad 334e: GLOD/odstap)"); }
                return null;
            }
            // gorna granica oddzialu: oboz bez niego KONTYNUUJ wobec zalogi i odsieczy, ktora zdazy w czasie nieobecnosci
            double qb; string why;
            double fracMax = FracMax(ev, kf, st, str, days, out qb, out why);
            int menMax = (int)Math.Floor(healthy * fracMax);
            if (mode != 0) menMax = Math.Min(menMax, regs);   // 611: gracz wysyla zdrowych szeregowych (tryb 2 - tylko swoich)
            // recenzja 611 (B3): tryb 2 - oddzial AI tego obozu moze byc juz poza obozem (AwayFrac); razem nie wiecej niz granica sadu FracMax
            if (mode == 2) menMax = Math.Min(menMax, (int)Math.Floor(healthy * Math.Max(0.0, fracMax - AwayFrac(ev))));
            if (menMax < 1)
            {
                pl = "oboz za slaby na furaz (" + (why != null ? why + ", " : "") + "zaloga + odsiecz do " + F(days, "0") + " dob / oboz " + F(qb, "0.00")
                     + ", bez oddzialu > " + F(LocalFront334e.OpenQ, "0.0") + ")";
                en = "The camp is too weak to spare foragers.";
                if (live) { _vWeak++; Line(tag, d0, d0, thr, 0, null, 0, 0, null, pl); }
                return null;
            }
            // wrogie druzyny lordow w poblizu (zasieg wzroku wodza wokol wsi) - raz na oboz
            var pos = st.GetPosition2D;
            float rMax = Math.Max(rL, rS);
            float see = 0f;
            try { see = lead.SeeingRange; } catch { see = 0f; }
            if (!(see > 0f)) see = rL * 0.5f;
            var foes = new List<KeyValuePair<Vec2, float>>();
            foreach (var mp in MobileParty.AllLordParties)
            {
                if (mp == null || !mp.IsActive || mp.MapFaction == null || mp.BesiegerCamp == camp || mp.CurrentSettlement == st) continue;
                if (mp.Army != null && mp.Army.LeaderParty != mp && mp.AttachedTo != null) continue;   // doczepieni - w sile wodza armii
                if (!FactionManager.IsAtWarAgainstFaction(mp.MapFaction, kf)) continue;
                var p = mp.GetPosition2D;
                if (pos.Distance(p) > rMax + see) continue;
                float fs = 0f;
                try { fs = mp.Army != null && mp.Army.LeaderParty == mp ? mp.Army.EstimatedStrength : mp.Party.EstimatedStrength; } catch { fs = 0f; }
                if (fs > 0f) foes.Add(new KeyValuePair<Vec2, float>(p, fs));
            }
            // PLAN (recenzja R1-2, R2-1, R2-2): zwiad przed wyjsciem - oddzial idzie tylko na wsie, ktore moze wziac. Wies, na ktorej milicje nie starczy ludzi
            // (milicja + 1 > granica), i wies ze silniejszym wrogiem w poblizu - pominiete (jak gracz: widzi milicje i wroga przed atakiem). Oddzial idzie w przewadze
            // 1.25 (AbandonQ 334e) nad najsilniejsza milicja planu, gdy granica pozwala. Plan konczy sie, gdy spichlerze planu pokryja potrzebe albo MaxVillagesDay.
            double perMan = healthy > 0 ? str / healthy : 0.0;
            int men = Math.Min(menMax, Math.Max(1, menNeed));
            var plan = new List<Cand>();
            double planGrain = 0.0;
            int strong = 0, skipped = 0;
            foreach (var c in cand)
            {
                if (plan.Count >= MaxVillagesDay || planGrain >= want) break;
                if (c.Spent) continue;
                int minMen = (int)Math.Ceiling(c.Mil) + 1;
                if (minMen > menMax) { strong++; continue; }
                int m2 = Math.Max(men, Math.Min(menMax, Math.Max(minMen, (int)Math.Ceiling(LocalFront334e.AbandonQ * c.Mil) + 1)));
                double near = 0.0;
                var vp = c.V.Settlement.GetPosition2D;
                foreach (var fe in foes) if (vp.Distance(fe.Key) <= see) near += fe.Value;
                if (near > perMan * m2) { skipped++; continue; }   // silniejszy wrog przy wsi - furazerzy jej nie ruszaja
                men = m2;
                plan.Add(c);
                planGrain += Math.Floor(c.Food / RationsPerGrain);
            }
            if (live) { _vSkipFoe += skipped; _vStrong += strong; }
            string extra = (skipped > 0 ? "silniejszy wrog przy " + skipped + " wsiach - pominiete" : null);
            if (strong > 0) extra = (extra != null ? extra + "; " : "") + "milicja za silna w " + strong + " wsiach - pominiete";
            if (days > 1.0) extra = (extra != null ? extra + "; " : "") + "blisko pusto - furaz o dobe marszu (2 doby poza obozem)";
            if (plan.Count == 0)
            {
                pl = (extra ?? "bez celu") + " - oddzial nie wychodzi";
                en = skipped > 0 ? "Enemy troops guard the nearby villages." : strong > 0 ? "The village militias are too strong." : "No village to forage.";
                if (live) Line(tag, d0, d0, thr, 0, null, 0, 0, null, pl);
                return null;
            }
            return new Ctx
            {
                Ev = ev, St = st, Lead = lead, Strike = mode == 0 ? lead : main, Kf = kf, Tag = tag, Extra = extra, D0 = d0, Food = food, Use = use, Thr = thr, Days = days,
                Gw = gw, CarryMan = carryMan, PlanGrain = planGrain, Healthy = healthy, Men = men, Want = want, Mode = mode, Es = es, CampP = campP, Qa = qa, Plan = plan
            };
        }

        /// <summary>
        /// 610/611: wyjscie oddzialu wedlug planu Prepare - uderzenia ForageStrike, odparcie przez milicje, opinia, oddzial poza obozem. AI (tryb 0): pamiec AwayFrac
        /// (sad 334e), liczniki i linia 610; gracz (1, 2): wodzem uderzenia gracz (zloto, stado, towar - jego tabory), ludzie oddzialu ranni na dobe (PlayerAway - nie walcza),
        /// partie nakarmione (Fed) - bez furazu ScorchedEarth tej doby. Zwraca wynik lupu. Rzuca.
        /// </summary>
        private static DistrictRaid.ForageOut Execute(Ctx c, bool live, StringBuilder sb)
        {
            var ev = c.Ev; var st = c.St;
            int men = c.Men;
            double carry = men * c.CarryMan;
            double u = 1.0 / c.Plan.Count;
            Rec rec;
            if (!_recs.TryGetValue(ev, out rec)) { rec = new Rec(); _recs[ev] = rec; }
            var o = new DistrictRaid.ForageOut();
            var names = new List<string>();
            int repelled = 0, lost = 0, tried = 0;
            var qa = c.Qa;
            var qa0 = qa != null ? (int[])qa.Clone() : null;   // recenzja 611 (B2): przydzialy przed uderzeniami - NoteFed tylko dla nakarmionych
            foreach (var cd in c.Plan)
            {
                if (carry < c.Gw) break;
                bool anyNeed = false; for (int i = 0; i < qa.Length; i++) if (qa[i] > 0) { anyNeed = true; break; }
                if (!anyNeed) break;
                var v = cd.V; var vs = v.Settlement;
                tried++;
                double mil = Math.Max(0f, vs.Militia);
                // odparcie tylko przy niepewnej przewadze (milicja > 0.8 x oddzial - granica nie pozwolila na 1.25): szansa milicji = jej udzial w sile obu stron
                if (mil > LocalFront334e.OpenQ * men && MBRandom.RandomFloat < mil / (men + mil))
                {
                    repelled++;
                    int k = (int)Math.Round(RepelLoss * men * mil / (men + mil));
                    lost += Kill(c.CampP, k);
                    names.Add(vs.StringId + " odparci");
                    if (c.Mode != 0) _pRepelledBy = vs.Name != null ? vs.Name.ToString() : vs.StringId;
                    break;
                }
                DistrictRaid.ForageStrike(v, men, u, c.Strike, c.Es, qa, c.CampP, ref carry, o);
                names.Add(vs.StringId + (cd.Bound ? "*" : "") + (cd.Sea ? " morzem" : ""));
                rec.Vill.Add(vs.StringId);
                Opinion(rec, c.Strike.LeaderHero, v);
                if (c.Mode != 0) _pVills.Add(vs.Name != null ? vs.Name.ToString() : vs.StringId);
                if (c.Mode == 0 && vs.OwnerClan != null && vs.OwnerClan == Clan.PlayerClan && _told.Add(st.StringId + "|" + vs.StringId + "|" + ev.SiegeStartTime.ToHours.ToString("0.0", Inv)))   // 471b-5 (D5)
                    try { Log.Player("The besiegers of " + st.Name + " are foraging your village " + vs.Name + ".", true); } catch { }
            }
            // oddzial poza obozem (takze odparty) - sad 334e liczy oboz bez niego: 1 doba, furaz dalszy 2 doby; gracz - ludzie ranni do powrotu (PlayerAway)
            if (tried > 0)
            {
                if (c.Mode == 0)
                {
                    double frac = c.Healthy > 0 ? Math.Min(1.0, men / (double)c.Healthy) : 0.0;
                    lock (_awayLk) _away[ev] = new KeyValuePair<double, double>(CampaignTime.Now.ToHours + 24.0 * c.Days, frac);
                }
                else SendAway(ev, c.CampP, Math.Max(0, men - lost), c.Days);
                NoteFed(c.Es, qa0, qa);
            }
            double d1 = (c.Food + o.Grain) / c.Use;
            rec.Pieces += o.Grain;
            if (o.Grain > 0 || o.Gold > 0 || o.Goods > 0 || o.Herd > 0) { rec.Days++; if (live) { _dSieges++; _vForaged++; } }
            rec.Men += tried > 0 ? men : 0; rec.Rep += repelled; rec.Lost += lost; rec.Herd += o.Herd; rec.Goods += o.Goods; rec.Gold += o.Gold;
            if (c.Mode != 0) { _pMen = tried > 0 ? men : 0; _pLost = lost; _pD1 = d1; _pNames = names; }
            if (!live) return o;
            _vRepelled += repelled; _vLost += lost; _vVill += o.Strikes; _vLooted += o.Looted; _vMen += tried > 0 ? men : 0;
            _vGrain += o.Grain; _vHerd += o.Herd; _vGoods += o.Goods; _vGold += o.Gold; _vBurn += o.Burn; _vBal += o.Bal; _vHit += o.Hit;
            _dPieces += o.Grain;
            Line(c.Tag, c.D0, d1, c.Thr, tried > 0 ? men : 0, names, repelled, lost, o, c.Extra);
            if (sb != null && sb.Length < 2500)
                sb.Append(sb.Length > 0 ? "; " : "").Append(st.StringId).Append(' ').Append(F(c.D0, "0.0")).Append("->").Append(F(d1, "0.0")).Append(" d, oddzial ").Append(tried > 0 ? men : 0).Append(", zboze ").Append(o.Grain);
            return o;
        }

        /// <summary>610: linia jednego obozu (najwyzej MaxLines na dobe).</summary>
        private static void Line(string tag, double d0, double d1, double thr, int men, List<string> vills, int rep, int lost, DistrictRaid.ForageOut o, string note)
        {
            if (!LogOn || _vLines >= MaxLines) return;
            _vLines++;
            var b = new StringBuilder(400);
            b.Append("Furaz obozu (610): oblezenie ").Append(tag).Append(" | zapas obozu ").Append(F(d0, "0.00")).Append(" -> ").Append(F(d1, "0.00")).Append(" dob (prog ").Append(F(thr, "0")).Append(')');
            b.Append(" | oddzial ").Append(men).Append(" ludzi, wsie [").Append(vills == null ? "" : string.Join(", ", vills)).Append("], odparci ").Append(rep).Append(", straty ").Append(lost);
            if (o != null)
                b.Append(" | zboze ").Append(o.Grain).Append(" szt., stado ").Append(o.Herd).Append(", towar ").Append(o.Goods).Append(" szt. (spalone ").Append(o.Burn).Append("), zloto ").Append(o.Gold)
                 .Append(" | ludzie okregu trafieni ").Append(F(o.Hit, "0.0")).Append(" (zabici ").Append(F(o.Dead, "0.0")).Append("), spichlerz spalony ").Append(F(o.FoodBurn, "0")).Append(" racji, sR sr. ")
                 .Append(o.Strikes > 0 ? F(o.SRSum / o.Strikes, "0.000") : "-").Append(o.Looted > 0 ? ", wypalone " + o.Looted : "")
                 .Append(" | bilans przybylo-ubylo ").Append(F(o.Bal, "0.0"));
            if (note != null) b.Append(" | ").Append(note);
            Log.Info(b.Append('.').ToString());
        }

        /// <summary>610: polegli odpartego oddzialu - zdrowi szeregowi druzyn obozu po kolei (wedlug liczebnosci), ksiega ludzi FDieBattle. Zwraca zabitych.</summary>
        private static int Kill(List<MobileParty> parties, int n)
        {
            if (parties == null || parties.Count == 0 || n <= 0) return 0;
            int all = 0;
            foreach (var mp in parties) if (mp != null && mp.MemberRoster != null) all += Math.Max(0, mp.MemberRoster.TotalRegulars - mp.MemberRoster.TotalWoundedRegulars);
            if (all <= 0) return 0;
            int left = n, dead = 0;
            foreach (var mp in parties)
            {
                if (left <= 0) break;
                try
                {
                    var r = mp != null ? mp.MemberRoster : null;
                    if (r == null) continue;
                    int share = (int)Math.Ceiling(n * Math.Max(0, r.TotalRegulars - r.TotalWoundedRegulars) / (double)all);
                    int want = Math.Min(left, share), k = 0;
                    for (int i = r.Count - 1; i >= 0 && k < want; i--)   // recenzja R1-5: od konca - wyzerowana pozycja znika z rostera i nie przesuwa nieodwiedzonych
                    {
                        var e = r.GetElementCopyAtIndex(i);
                        if (e.Character == null || e.Character.IsHero || Undead.Character(e.Character)) continue;
                        int h = e.Number - e.WoundedNumber;
                        int x = Math.Min(h, want - k);
                        if (x <= 0) continue;
                        r.AddToCounts(e.Character, -x);
                        k += x;
                    }
                    if (k > 0) { try { PeopleBook.DieShares(PeopleBook.Take(r, k, PeopleBook.FDieBattle), PeopleBook.FDieBattle); } catch (Exception e) { Stumble("Kill.PeopleBook", e); } }
                    left -= k; dead += k;
                }
                catch (Exception e) { Stumble("Kill", e); }
            }
            return dead;
        }

        /// <summary>610: linia doby furazu V2.</summary>
        private static void DayLineV2()
        {
            if (!LogOn) return;
            Log.Info("Furaz obozu (610 doba): dzien " + (int)CampaignTime.Now.ToDays + " | oboz ponizej progu " + F(SiegeThreshold(), "0") + " dob: " + _vCamps + ", z lupem " + _vForaged + ", za slabych " + _vWeak + ", bez wsi " + _vNoVill
                     + " | oddzialy " + _vMen + " ludzi, uderzenia we wsie " + _vVill + ", odparci " + _vRepelled + " (polegli " + _vLost + "), wsie pominiete (silniejszy wrog) " + _vSkipFoe + ", (milicja za silna) " + _vStrong + ", wypalone " + _vLooted + ", furaz o dobe marszu " + _vFar + ", oddzial jeszcze poza obozem " + _vOut
                     + " | zboze " + _vGrain + " szt., stado " + _vHerd + ", towar " + _vGoods + " szt. (spalone " + _vBurn + "), zloto " + _vGold + ", ludzie trafieni " + F(_vHit, "0.0")
                     + " | bilans przybylo-ubylo " + F(_vBal, "0.0") + " | relacja z notablami -" + _dRel + (_stumbles > 0 ? " | potkniecia " + _stumbles : "") + ".");
        }
    }
}
