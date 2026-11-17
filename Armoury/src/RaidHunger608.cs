using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 608-zelazni - GLOD WYBIERA RABUNEK, CELE WZDLUZ WYBRZEZA (klucze RaidWhenHungry, IronCoastTargets).
    /// DOWOD (logi 16.11, doby 109327-109436, linia "Balans wojny (334): Zelazni"): partie Wysp z opcja rabunku 12-38 na dobe, rabunkow z lupem 0-3 na dobe;
    /// ponizej progu jedzenia 1-15 z 44-52 partii; "Z1 do portu" 0-67 (mysli, nie druzyny - patrz C w WarFront334.Iron); Greydon Goodbrother (lad Polnocy,
    /// 2.5 dnia jedzenia, wies Whitebrook 21 drogi) - opcji rabunku 0, plynie do Sisterton. PRZYCZYNA: AiMilitaryBehavior.GetFoodScoreForActionType (:179-202) -
    /// Raider przy dniach jedzenia ponizej NeededFoodsInDaysThresholdForRaid (8) daje ocene 0, wiec glodna druzyna nie rabuje nigdy; sredniowieczna wojna
    /// robi odwrotnie - glod pcha wojsko do rabunku najblizszej wroga wsi (furaz).
    ///  A (RaidWhenHungry, wszyscy lordowie AI w wojnie): po mysli gry (WarFront334.ThinkPostfix, priorytet 48) druzyna poza armia albo wodz armii, bez
    ///    MapEvent i oblezenia, nie w twierdzy, z dniami jedzenia gry (wodz armii - srednia jak gra) ponizej progu Raider: najblizsza wroga wies Normal
    ///    (wojna z frakcja druzyny), ze spichlerzem okregu (Famine) >= potrzeba do progu (zuzycie x prog - zapas, x 20 racji), nie wypalona (DistrictRaid
    ///    BurnedOutNow), bez okupu dla tej frakcji (RaidTribute), bez weta teatru 334 (kampania kanonu), w zasiegu rabunku gry (5 x srednia odleglosc dwoch
    ///    najblizszych miast), sila wroga przy wsi (migawka godziny: druzyny lordow w wojnie z druzyna w zasiegu wzroku napastnika od wsi; ta sama miara co 334e
    ///    StrOf) ponizej sily druzyny / 1.15 (RaidThreatMargin609). Rabunek, gdy droga do wsi (AiHelper - lad / morze) nie dluzsza od drogi do rynku (Zelazni -
    ///    port Z1, inni - najblizsze przyjazne miasto z jedzeniem dla druzyny) albo pan bez zlota na rynek (kiesa rodziny 166) albo rynku brak. Ocena
    ///    CanonWarBalance.Edge x max(najlepsza, FloorBase); odsiecz wlasnej oblezonej twierdzy (DefendSettlement z ocena &gt; 0) wygrywa - bez oferty.
    ///    W trakcie rabunku z glodu (MapEvent rabunku, druzyna poza armia) mysl dostaje te sama ocene tej wsi (bez niej pierwsza mysl konczyla rabunek -
    ///    ocena gry dla glodnego = 0), chyba ze wrog przy wsi jest silniejszy. Zboze do taboru daje 609 (RaidFoodToCapacity) - po kroku dni jedzenia rosna.
    ///  B (IronCoastTargets, Zelazni w wojnie z Polnoca, druzyna ze statkami): najblizsza wies Polnocy nie jest Normal (sito "stan wsi") - oferta RaidSettlement
    ///    na wsie wroga Normal dalej, w zasiegu floty (prosto &lt;= 2 x doba zeglugi: srednia predkosc morska lordow x min(24, safe-sail modelu statku)),
    ///    droga gry z odcinkiem morskim (Naval / All), kolejnosc wedlug ReaverLaw.LootEstimate (Naval); ocena = model celu gry (TargetScoreCalculatingModel,
    ///    Raider; postfiks 334e daje swoja miare sily) x mnoznik odleglosci gry jak przy rabunku armii (580b). Opcji z wynikiem gry nie obniza.
    /// Watek mysli (moze isc rownolegle) czyta tylko migawke godziny (watek glowny: Hourly) - wsie (stan, spichlerz, wypalenie, lup) i druzyny (polozenie, sila).
    /// Linie doby: "Glod -&gt; rabunek (608)" i "Zelazni - cele (608)". Wyjatki per miejsce liczone (Stumble), bez globalnego wylacznika.
    /// </summary>
    internal static class RaidHunger608
    {
        private const string Tag608 = "Glod -> rabunek (608): ";
        private const double Rations = 20.0;              // DistrictRaid.RationsPerGrain: 1 sztuka jedzenia = 20 racji
        private const int Near = 4;                         // kandydaci z prostej odleglosci do sprawdzenia droga gry (AiHelper)
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static Settings S { get { return Settings.Current; } }
        internal static bool HungerOn { get { var s = S; return s != null && s.RaidWhenHungry; } }
        internal static bool CoastOn { get { var s = S; return s != null && s.IronCoastTargets && WarFront334.IronOn; } }

        private sealed class VS { public Settlement St; public IFaction F; public Vec2 Pos; public bool Normal; public bool HasFood; public double Food; public bool Burned; public double LootSea; public float MilStr; }
        private sealed class US { public MobileParty Lead; public IFaction F; public Vec2 Pos; public float Str; }
        private sealed class HRec { public Settlement V; public int H; public float Before; public bool Saw; }

        private static readonly object _lk = new object();
        private static VS[] _vills = new VS[0];
        private static US[] _units = new US[0];
        private static int _snapH = int.MinValue;
        private static double _snapMs;
        private static float _range = -1f;
        private static readonly Dictionary<MobileParty, HRec> _track = new Dictionary<MobileParty, HRec>();
        private static readonly HashSet<MobileParty> _dHungry = new HashSet<MobileParty>(), _dRaid = new HashSet<MobileParty>(), _dPort = new HashSet<MobileParty>(), _dNoWay = new HashSet<MobileParty>();
        private static readonly HashSet<MobileParty> _dThreat = new HashSet<MobileParty>(), _dRelief = new HashSet<MobileParty>(), _dCoast = new HashSet<MobileParty>();
        private static readonly List<float> _dBefore = new List<float>(), _dAfter = new List<float>();
        private static int _dKeep, _dCoastOffers, _dStumbles, _stumbles, _dSmall, _dVeto;
        private static readonly List<string> _dEx = new List<string>();
        private static readonly HashSet<string> _err = new HashSet<string>();

        internal static void Reset()
        {
            lock (_lk)
            {
                _vills = new VS[0]; _units = new US[0]; _snapH = int.MinValue; _range = -1f; _track.Clear(); _stumbles = 0; _err.Clear();
                ZeroDay();
            }
        }

        private static void ZeroDay()
        {
            _dHungry.Clear(); _dRaid.Clear(); _dPort.Clear(); _dNoWay.Clear(); _dThreat.Clear(); _dRelief.Clear(); _dCoast.Clear();
            _dBefore.Clear(); _dAfter.Clear(); _dEx.Clear(); _dKeep = _dCoastOffers = _dStumbles = _dSmall = _dVeto = 0;
        }

        private static void Stumble(string where, Exception e)
        {
            bool first;
            lock (_lk) { _dStumbles++; _stumbles++; first = _err.Add(where); }
            if (first) { try { Log.Error("RaidHunger608." + where, e); } catch { } }
        }

        private static string Nm(Settlement st) { try { return st != null && st.Name != null ? st.Name.ToString() : "-"; } catch { return "?"; } }
        private static string Nm(MobileParty mp) { try { return mp != null && mp.Name != null ? mp.Name.ToString() : "-"; } catch { return "?"; } }
        private static int Hour { get { return (int)CampaignTime.Now.ToHours; } }

        // ================================================================ migawka godziny (watek glowny)
        /// <summary>ArmouryBehavior HourlyTick: migawka wsi i druzyn dla mysli tej godziny, pamiec rabunkow z glodu (dni jedzenia po rabunku). Nie rzuca.</summary>
        internal static void Hourly()
        {
            try
            {
                var c = Campaign.Current;
                if (c == null || !c.GameStarted) return;
                if (!HungerOn && !CoastOn) return;
                int h = Hour;
                bool fresh;
                lock (_lk) fresh = _snapH == h;
                if (!fresh) BuildSnap(h);
                TrackAfter(h);
            }
            catch (Exception e) { Stumble("Hourly", e); }
        }

        private static void BuildSnap(int h)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var vl = new List<VS>(1024);
            foreach (var v in Village.All)
            {
                try
                {
                    var st = v != null ? v.Settlement : null;
                    if (st == null || st.MapFaction == null) continue;
                    var x = new VS { St = st, F = st.MapFaction, Pos = st.GetPosition2D, Normal = v.VillageState == Village.VillageStates.Normal };
                    if (x.Normal)
                    {
                        double food;
                        x.HasFood = Famine.FoodOf(v, out food);
                        x.Food = food;
                        bool burned;
                        x.LootSea = ReaverLaw.LootEstimate(st, MobileParty.NavigationType.Naval, out burned);   // ta sama pamiec godziny co WW3 (wypalenie - DistrictRaid.BurnedOutNow)
                        x.Burned = burned;
                        // recenzja 608: milicja wsi broni jej przy rabunku - sila jak PartyBase.EstimatedStrength (sam tier: P(t) = (2+t)(10+t) x 0.02, DefaultMilitaryPowerModel)
                        int t = 2;
                        try { var mt = st.Culture != null ? st.Culture.MeleeMilitiaTroop : null; if (mt != null) t = mt.Tier; } catch { }
                        x.MilStr = Math.Max(0f, st.Militia) * (2 + t) * (10 + t) * 0.02f;
                    }
                    vl.Add(x);
                }
                catch (Exception e) { Stumble("BuildSnap.village", e); }
            }
            var ul = new List<US>(512);
            foreach (var mp in MobileParty.AllLordParties)
            {
                try
                {
                    if (mp == null || !mp.IsActive || mp.Party == null || mp.AttachedTo != null || mp.MapFaction == null) continue;
                    if (mp.Army != null && mp.Army.LeaderParty != mp) continue;
                    ul.Add(new US { Lead = mp, F = mp.MapFaction, Pos = mp.GetPosition2D, Str = StrOf(mp) });
                }
                catch (Exception e) { Stumble("BuildSnap.unit", e); }
            }
            try
            {
                var main = MobileParty.MainParty;
                if (main != null && main.IsActive && main.AttachedTo == null && main.MapFaction != null && (main.Army == null || main.Army.LeaderParty == main))
                    ul.Add(new US { Lead = main, F = main.MapFaction, Pos = main.GetPosition2D, Str = StrOf(main) });
            }
            catch (Exception e) { Stumble("BuildSnap.main", e); }
            float range = -1f;
            try { range = 5f * Campaign.Current.GetAverageDistanceBetweenClosestTwoTownsWithNavigationType(MobileParty.NavigationType.All); } catch { }
            lock (_lk)
            {
                _vills = vl.ToArray(); _units = ul.ToArray(); _snapH = h;
                if (range > 0f) _range = range;
                _snapMs = sw.Elapsed.TotalMilliseconds;
            }
        }

        /// <summary>Sila jednostki: druzyna (PartyBase.EstimatedStrength) albo wodz armii z doczepionymi - ta sama miara co 334e StrOf.</summary>
        private static float StrOf(MobileParty mp)
        {
            var a = mp.Army;
            if (a != null && a.LeaderParty == mp)
            {
                float s = 0f;
                foreach (var p in a.Parties)
                {
                    if (p == null || !p.IsActive || p.Party == null) continue;
                    if (p != mp && p.AttachedTo != mp) continue;
                    s += p.Party.EstimatedStrength;
                }
                return s;
            }
            return mp.Party.EstimatedStrength;
        }

        /// <summary>Pamiec rabunku z glodu: druzyna zaczela rabunek tej wsi (Saw), po koncu zdarzenia - dni jedzenia "po" do mediany doby. Watek glowny.</summary>
        private static void TrackAfter(int h)
        {
            List<KeyValuePair<MobileParty, HRec>> l;
            lock (_lk) { if (_track.Count == 0) return; l = new List<KeyValuePair<MobileParty, HRec>>(_track); }
            var drop = new List<MobileParty>();
            foreach (var kv in l)
            {
                try
                {
                    var mp = kv.Key; var r = kv.Value;
                    if (mp == null || !mp.IsActive) { drop.Add(mp); continue; }
                    var me = mp.MapEvent;
                    bool raiding = me != null && me.IsRaid && me.MapEventSettlement == r.V;
                    if (raiding) { r.Saw = true; continue; }
                    if (r.Saw)
                    {
                        float after = FoodDaysGame(mp);
                        lock (_lk) _dAfter.Add(after);
                        drop.Add(mp);
                        continue;
                    }
                    if (h - r.H > 72) drop.Add(mp);   // nie doszla w 3 doby - mysl wybrala co innego
                }
                catch (Exception e) { Stumble("TrackAfter", e); drop.Add(kv.Key); }
            }
            lock (_lk) foreach (var mp in drop) if (mp != null) _track.Remove(mp);
        }

        // ================================================================ A: glod -> rabunek (watek mysli)
        /// <summary>Dni jedzenia jak w grze (AiMilitaryBehavior.GetFoodScoreForActionType): druzyna, wodz armii - srednia z doczepionymi (dzielenie calkowite).</summary>
        private static int FoodDaysGame(MobileParty mp)
        {
            int d = mp.GetNumDaysForFoodToLast();
            var a = mp.Army;
            if (a != null && a.LeaderParty == mp && mp.AttachedParties != null && mp.AttachedParties.Count > 0)
            {
                foreach (var ap in mp.AttachedParties) if (ap != null) d += ap.GetNumDaysForFoodToLast();
                d /= mp.AttachedParties.Count + 1;
            }
            return d;
        }

        /// <summary>Jednostki jedzenia do progu dni (dzienne zuzycie x prog - zapas), wodz armii z doczepionymi. Co najmniej 1.</summary>
        private static double NeedUnits(MobileParty mp, float days)
        {
            double use = Math.Max(0f, -mp.FoodChange), have = Math.Max(0f, mp.Food);
            var a = mp.Army;
            if (a != null && a.LeaderParty == mp && mp.AttachedParties != null)
                foreach (var ap in mp.AttachedParties) if (ap != null) { use += Math.Max(0f, -ap.FoodChange); have += Math.Max(0f, ap.Food); }
            return Math.Max(1.0, use * days - have);
        }

        private static float Threshold()
        {
            try { return Campaign.Current.Models.MobilePartyAIModel.NeededFoodsInDaysThresholdForRaid; } catch { return 8f; }
        }

        /// <summary>
        /// A: mysl druzyny lorda AI (WarFront334.ThinkPostfix, po wecie teatru). true - oferta rabunku z glodu dodana (Z1 tej godziny nie dodaje portu).
        /// iron - druzyna Wysp pod zamkiem _ironLock (port Z1 z WarFront334.HungerPort). Nie rzuca.
        /// </summary>
        internal static bool Think(MobileParty party, PartyThinkParams p, bool canon, bool iron)
        {
            if (party == null || p == null || !HungerOn) return false;
            try
            {
                if (p.DoNotChangeBehavior || p.AIBehaviorScores == null) return false;
                if (party.Army != null && party.Army.LeaderParty != party) return false;
                var lead = party.LeaderHero;
                var f = party.MapFaction;
                if (lead == null || f == null) return false;
                if (party.MapEvent != null) return Keep(party, p, f);
                if (party.SiegeEvent != null || party.BesiegedSettlement != null || party.BesiegerCamp != null) return false;
                var cs = party.CurrentSettlement;
                if (cs != null && (cs.IsFortification || cs.SiegeEvent != null)) return false;   // w twierdzy - rynek gry przy wejsciu
                float thr = Threshold();
                int days = FoodDaysGame(party);
                if (!(days < thr)) return false;
                if (Vetoed(party, f)) { lock (_lk) { _dHungry.Add(party); _dVeto++; } return false; }   // Integracja 277: zakaz innej reguly
                // recenzja 608: druzyna < 10 ludzi bez jedzenia nie rusza na wies z milicja - zachowanie gry (port Z1 / D tez jej nie prowadza)
                int men = party.MemberRoster != null ? party.MemberRoster.TotalManCount : 0;
                if (men < WarFront334.StuckSmallMen608 && !(party.Food > 0f)) { lock (_lk) { _dHungry.Add(party); _dNoWay.Add(party); _dSmall++; } return false; }
                VS[] vills; US[] units; float range;
                lock (_lk) { vills = _vills; units = _units; range = _range; _dHungry.Add(party); }
                if (vills.Length == 0) return false;
                var scores = p.AIBehaviorScores;
                float best = 0f;
                for (int i = 0; i < scores.Count; i++)
                {
                    var e = scores[i];
                    if (e.Item1.AiBehavior == AiBehavior.DefendSettlement && e.Item2 > 0f && e.Item1.Party is Settlement ds && ds.MapFaction == f && ds.IsUnderSiege)
                    { lock (_lk) _dRelief.Add(party); return false; }   // odsiecz wlasnej twierdzy wygrywa
                    if (e.Item2 > best) best = e.Item2;
                }
                double needR = NeedUnits(party, thr) * Rations;
                var pos = party.GetPosition2D;
                float mine = StrOf(party);
                float see = 1f;
                try { see = Math.Max(1f, party.SeeingRange); } catch { }
                // kandydaci: Near najblizszych prosto, potem droga gry
                var cand = new List<KeyValuePair<float, VS>>(Near + 1);
                for (int i = 0; i < vills.Length; i++)
                {
                    var x = vills[i];
                    if (!x.Normal || x.Burned) continue;
                    if (x.HasFood && x.Food < needR) continue;
                    if (x.F == f || !FactionManager.IsAtWarAgainstFaction(x.F, f)) continue;
                    float d2 = pos.DistanceSquared(x.Pos);
                    if (cand.Count == Near && d2 >= cand[Near - 1].Key) continue;
                    if (RaidTribute.SparedNow(x.St, f)) continue;
                    if (canon && WarFront334.TheatreVeto(f, x.St) != 0) continue;
                    if (CrossingLaw.AimBlocks(party, x.St)) continue;   // Integracja 277: cel zablokowany na przeprawie (CrossingLaw AimPostfix)
                    int k = cand.Count;
                    while (k > 0 && cand[k - 1].Key > d2) k--;
                    cand.Insert(k, new KeyValuePair<float, VS>(d2, x));
                    if (cand.Count > Near) cand.RemoveAt(Near);
                }
                VS pick = null; float pd = float.MaxValue; MobileParty.NavigationType pnav = MobileParty.NavigationType.None; bool pfp = false; bool threat = false;
                foreach (var kv in cand)
                {
                    MobileParty.NavigationType nav; float dist; bool fp;
                    AiHelper.GetBestNavigationTypeAndAdjustedDistanceOfSettlementForMobileParty(party, kv.Value.St, false, out nav, out dist, out fp);
                    if (nav == MobileParty.NavigationType.None || !(dist >= 0f)) continue;
                    if (range > 0f && dist > range) continue;
                    if (dist >= pd) continue;
                    if (Foe(units, kv.Value.Pos, see, f, party) + kv.Value.MilStr >= mine / LocalFront334e.RaidThreatMargin609) { threat = true; continue; }
                    pick = kv.Value; pd = dist; pnav = nav; pfp = fp;
                }
                // rynek: Zelazni - port Z1, inni - najblizsze przyjazne miasto z jedzeniem
                float md = -1f;
                Settlement market = iron && WarFront334.IronOn ? WarFront334.HungerPort(party, (float)(needR / Rations)) : NearestMarket(party, needR / Rations);
                if (market != null)
                {
                    MobileParty.NavigationType mn; float mdist; bool mfp;
                    AiHelper.GetBestNavigationTypeAndAdjustedDistanceOfSettlementForMobileParty(party, market, false, out mn, out mdist, out mfp);
                    if (mn != MobileParty.NavigationType.None && mdist >= 0f) md = mdist;
                }
                bool poor = lead.Gold <= CanonWarBalance.FamilyFloor;
                if (pick == null || !(md < 0f || pd <= md || poor))
                {
                    lock (_lk)
                    {
                        if (threat) _dThreat.Add(party);
                        if (md >= 0f && !poor) _dPort.Add(party); else _dNoWay.Add(party);
                    }
                    return false;
                }
                var d = new AIBehaviorData(pick.St, AiBehavior.RaidSettlement, pnav, false, pfp, false);
                float v = CanonWarBalance.Edge * Math.Max(best, CanonWarBalance.FloorBase);
                float old;
                if (p.TryGetBehaviorScore(in d, out old))
                {
                    if (old <= -1f) { lock (_lk) _dNoWay.Add(party); return false; }   // cudze weto (okup, przeprawa) - nie ruszamy
                    if (old < v) p.SetBehaviorScore(in d, v);
                }
                else p.AddBehaviorScore((d, v));
                lock (_lk)
                {
                    _dRaid.Add(party);
                    HRec r;
                    if (!_track.TryGetValue(party, out r) || r.V != pick.St) { _track[party] = new HRec { V = pick.St, H = Hour, Before = days }; _dBefore.Add(days); }
                    if (_dEx.Count < 6) _dEx.Add(Nm(party) + " -> " + Nm(pick.St) + " (" + days + " dni, droga " + pd.ToString("0", Inv) + (md >= 0f ? " / rynek " + md.ToString("0", Inv) : " / rynku brak") + (poor ? ", pan bez zlota" : "") + ")");
                }
                return true;
            }
            catch (Exception e) { Stumble("Think", e); return false; }
        }

        /// <summary>A: rabunek z glodu w toku (druzyna poza armia - armie podtrzymuje 580b) - mysl dostaje ocene tej wsi; wrog silniejszy przy wsi - bez oferty.</summary>
        /// <summary>
        /// Integracja 277 (recenzja 608): gra nie daje glodnej druzynie zadnej opcji rabunku, wiec latki przed nami (postfiksy AiHourlyTick o wyzszym priorytecie)
        /// nie maja czego zgasic - ich zakazy sprawdzamy tu sami: Straz nie pali wsi (WatchLaw H1), partia bez broni najpierw po bron (p9 ArmsFirst: Unready,
        /// wyjazd po sprzet), ranny wodz albo poturbowana partia w drodze do twierdzy (HeroWounds 408 / 500-b). p9 i rany ustepuja glodowi (IsStarving) - jak u nich.
        /// Tylko odczyt, nie rzuca.
        /// </summary>
        private static bool Vetoed(MobileParty party, IFaction f)
        {
            try
            {
                var s = S;
                if (s != null && s.WatchDoesNotRaid && party.IsLordParty && !party.IsMainParty && CrownGifts.IsWatch(f)) return true;
                if (party.Party != null && party.Party.IsStarving) return false;
                if (ArmsFirst.Unready(party) || ArmsFirst.CapTripActive(party)) return true;
                if (HeroWounds.RestingParty(party) || AiWounded500b.WantsFort(party)) return true;
                return false;
            }
            catch { return false; }
        }

        private static bool Keep(MobileParty party, PartyThinkParams p, IFaction f)
        {
            { var s0 = S; if (s0 != null && s0.WatchDoesNotRaid && party.IsLordParty && !party.IsMainParty && CrownGifts.IsWatch(f)) return false; }   // Integracja 277: Straz nie przedluza rabunku
            var me = party.MapEvent;
            if (me == null || !me.IsRaid || party.Army != null || party.IsCurrentlyAtSea) return false;
            var v = me.MapEventSettlement;
            if (v == null || !v.IsVillage || me.AttackerSide == null || me.AttackerSide.LeaderParty != party.Party) return false;
            US[] units;
            bool mine;
            lock (_lk)
            {
                HRec r;
                mine = _track.TryGetValue(party, out r) && r.V == v;
                units = _units;
            }
            // rabunek z glodu (nasza oferta) albo rabunek, w ktorym druzyna zglodniala (ocena gry dla glodnego = 0 - pierwsza mysl konczylaby rabunek)
            if (!mine && !(FoodDaysGame(party) < Threshold())) return false;
            if (!mine) { float b0 = FoodDaysGame(party); lock (_lk) { _track[party] = new HRec { V = v, H = Hour, Before = b0, Saw = true }; _dBefore.Add(b0); } }   // recenzja 608: ta sama grupa przed/po
            if (v.MapFaction == null || !FactionManager.IsAtWarAgainstFaction(v.MapFaction, f)) return false;
            float see = 1f;
            try { see = Math.Max(1f, party.SeeingRange); } catch { }
            if (Foe(units, v.GetPosition2D, see, f, party) >= StrOf(party) / LocalFront334e.RaidThreatMargin609) return false;
            var scores = p.AIBehaviorScores;
            float best = 0f;
            for (int i = 0; i < scores.Count; i++)
            {
                var e = scores[i];
                if (e.Item1.AiBehavior == AiBehavior.DefendSettlement && e.Item2 > 0f && e.Item1.Party is Settlement ds && ds.MapFaction == f && ds.IsUnderSiege)
                { lock (_lk) _dRelief.Add(party); return false; }   // recenzja 608: odsiecz wlasnej twierdzy (OB5 podbita wczesniej) wygrywa tez z rabunkiem w toku
                if (e.Item1.AiBehavior == AiBehavior.RaidSettlement && ReferenceEquals(e.Item1.Party, v) && (e.Item2 > 0f || e.Item2 <= -1f)) return false;   // gra ocenia sama albo cudze weto
                if (e.Item2 > best) best = e.Item2;
            }
            float val = CanonWarBalance.Edge * Math.Max(best, CanonWarBalance.FloorBase);
            var d = new AIBehaviorData(v, AiBehavior.RaidSettlement, party.IsCurrentlyAtSea ? MobileParty.NavigationType.Naval : MobileParty.NavigationType.Default, false, false, false);
            float old;
            if (p.TryGetBehaviorScore(in d, out old)) { if (old <= -1f) return false; p.SetBehaviorScore(in d, val); }
            else p.AddBehaviorScore((d, val));
            lock (_lk) _dKeep++;
            return true;
        }

        /// <summary>Sila druzyn lordow w wojnie z f w promieniu r od pos (migawka godziny), bez samej druzyny.</summary>
        private static double Foe(US[] units, Vec2 pos, float r, IFaction f, MobileParty self)
        {
            double s = 0.0; float r2 = r * r;
            for (int i = 0; i < units.Length; i++)
            {
                var u = units[i];
                if (u == null || u.Lead == self || u.F == null || u.F == f) continue;
                if (u.Pos.DistanceSquared(pos) > r2) continue;
                if (!FactionManager.IsAtWarAgainstFaction(u.F, f)) continue;
                s += u.Str;
            }
            return s;
        }

        /// <summary>Najblizsze przyjazne miasto (swoje albo nie w wojnie, nieoblezone) z rynkiem, ktory pokrywa potrzebe; gdy zadnego - najblizsze z jakimkolwiek jedzeniem.</summary>
        private static Settlement NearestMarket(MobileParty party, double units)
        {
            var pos = party.GetPosition2D; var f = party.MapFaction;
            Settlement best = null, any = null; float bd = float.MaxValue, ad = float.MaxValue;
            foreach (var t in Town.AllTowns)
            {
                var st = t != null ? t.Settlement : null;
                if (st == null || st.IsUnderSiege || st.MapFaction == null || st.ItemRoster == null) continue;
                if (st.MapFaction != f && FactionManager.IsAtWarAgainstFaction(st.MapFaction, f)) continue;
                int tf = st.ItemRoster.TotalFood;
                if (tf <= 0) continue;
                float d = pos.DistanceSquared(st.GetPosition2D);
                if (d < ad) { ad = d; any = st; }
                if (tf >= units && d < bd) { bd = d; best = st; }
            }
            return best ?? any;
        }

        // ================================================================ B: Zelazni - cele wzdluz wybrzeza (watek mysli, pod _ironLock)
        /// <summary>Zasieg floty druzyny (prosto): 2 x srednia predkosc morska lordow x min(24, safe-sail modelu statku) godzin. -1 - bez statkow.</summary>
        private static float FleetReach(MobileParty mp)
        {
            if (mp.Ships == null || mp.Ships.Count == 0) return -1f;
            float safe = 24f;
            try { float x = Campaign.Current.Models.CampaignShipDamageModel.GetEstimatedSafeSailDuration(mp); if (x >= 0f) safe = Math.Min(24f, x); } catch { }
            float sp = 1f;
            try { sp = Campaign.Current.EstimatedAverageLordPartyNavalSpeed; } catch { }
            if (!(sp > 0.05f)) sp = 1f;
            return 2f * sp * Math.Max(1f, safe);
        }

        internal static void Coast(MobileParty party, PartyThinkParams p, IFaction north)
        {
            if (party == null || p == null || north == null || !CoastOn) return;
            try
            {
                if (p.DoNotChangeBehavior || p.AIBehaviorScores == null) return;
                if (party.Army != null && party.Army.LeaderParty != party) return;
                if (party.MapEvent != null || party.SiegeEvent != null || party.BesiegedSettlement != null) return;
                var f = party.MapFaction;
                if (f == null || !FactionManager.IsAtWarAgainstFaction(f, north)) return;
                if (Vetoed(party, f)) { lock (_lk) _dVeto++; return; }   // Integracja 277: zakaz innej reguly
                float reach = FleetReach(party);
                if (!(reach > 0f)) return;
                VS[] vills;
                lock (_lk) vills = _vills;
                if (vills.Length == 0) return;
                var pos = party.GetPosition2D;
                // sito "stan wsi": najblizsza wies Polnocy nie Normal
                VS nn = null; float nd = float.MaxValue;
                for (int i = 0; i < vills.Length; i++) { var x = vills[i]; if (x.F != north) continue; float d2 = pos.DistanceSquared(x.Pos); if (d2 < nd) { nd = d2; nn = x; } }
                if (nn == null || nn.Normal) return;
                float r2 = reach * reach;
                var cand = new List<VS>();
                for (int i = 0; i < vills.Length; i++)
                {
                    var x = vills[i];
                    if (!x.Normal || x.Burned || x.F == f || !FactionManager.IsAtWarAgainstFaction(x.F, f)) continue;
                    if (pos.DistanceSquared(x.Pos) > r2) continue;
                    if (RaidTribute.SparedNow(x.St, f) || WarFront334.TheatreVeto(f, x.St) != 0) continue;
                    if (CrossingLaw.AimBlocks(party, x.St)) continue;   // Integracja 277: przeprawa
                    cand.Add(x);
                }
                if (cand.Count == 0) return;
                cand.Sort((a, b) => b.LootSea.CompareTo(a.LootSea));
                float range;
                lock (_lk) range = _range;
                if (!(range > 0f)) range = reach;
                float str = 0f;
                try { str = party.GetTotalLandStrengthWithFollowers(false); } catch { str = party.Party.EstimatedStrength; }
                int tried = 0;
                foreach (var x in cand)
                {
                    if (++tried > Near) break;
                    MobileParty.NavigationType nav; float dist; bool fp;
                    AiHelper.GetBestNavigationTypeAndAdjustedDistanceOfSettlementForMobileParty(party, x.St, false, out nav, out dist, out fp);
                    if (nav != MobileParty.NavigationType.Naval && nav != MobileParty.NavigationType.All) continue;
                    if (!(dist >= 0f)) continue;
                    float ds = 0.1f + 0.9f * MBMath.ClampFloat(0.75f - Math.Min(dist, range) / range, 0f, 1f);   // mnoznik odleglosci jak 580b (GetDistanceScoreForRaiding)
                    float s = Campaign.Current.Models.TargetScoreCalculatingModel.GetTargetScoreForFaction(x.St, Army.ArmyTypes.Raider, party, str) * ds;
                    if (!(s > 0f)) continue;
                    var d = new AIBehaviorData(x.St, AiBehavior.RaidSettlement, nav, false, fp, false);
                    float old;
                    if (p.TryGetBehaviorScore(in d, out old)) { if (old <= -1f || old >= s) continue; p.SetBehaviorScore(in d, s); }
                    else p.AddBehaviorScore((d, s));
                    lock (_lk) { _dCoastOffers++; _dCoast.Add(party); }
                    return;
                }
            }
            catch (Exception e) { Stumble("Coast", e); }
        }

        // ================================================================ linie doby (watek glowny, ArmouryBehavior.OnDailyTick po WarFront334.Daily)
        private static double Med(List<float> xs)
        {
            if (xs.Count == 0) return double.NaN;
            var a = new List<float>(xs); a.Sort();
            int n = a.Count;
            return (n % 2) == 1 ? a[n / 2] : 0.5 * (a[n / 2 - 1] + a[n / 2]);
        }

        private static string M(double x) { return double.IsNaN(x) ? "-" : x.ToString("0.0", Inv); }

        internal static void Daily()
        {
            var s = S;
            try
            {
                if (s == null || Campaign.Current == null || !s.LogEnabled) return;
                int day = (int)CampaignTime.Now.ToDays;   // recenzja 608: ten sam numer doby co linia 334 (WarFront334.Today)
                lock (_lk)
                {
                    var sb = new StringBuilder(600);
                    sb.Append(Tag608).Append("dzien ").Append(day).Append(" | klucz ").Append(s.RaidWhenHungry ? "TAK" : "NIE").Append(", prog jedzenia ").Append(Threshold().ToString("0.#", Inv)).Append(" dni")
                      .Append(" | glodnych ").Append(_dHungry.Count).Append(", rabunek ").Append(_dRaid.Count).Append(", port ").Append(_dPort.Count).Append(", bez wyjscia ").Append(_dNoWay.Count)
                      .Append(" (wrog silniejszy przy wsi ").Append(_dThreat.Count).Append(", odsiecz wlasnej twierdzy ").Append(_dRelief.Count).Append(", mala druzyna bez jedzenia ").Append(_dSmall).Append(" mysli, zakaz innej reguly ").Append(_dVeto).Append(" mysli)")
                      .Append(" | mediana dni jedzenia przed/po rabunku ").Append(M(Med(_dBefore))).Append('/').Append(M(Med(_dAfter))).Append(" (").Append(_dBefore.Count).Append('/').Append(_dAfter.Count).Append(')')
                      .Append(", podtrzymanie rabunku z glodu (mysli) ").Append(_dKeep).Append(", w toku ").Append(_track.Count)
                      .Append(" | migawka ").Append(_vills.Length).Append(" wsi, ").Append(_units.Length).Append(" druzyn, ").Append(_snapMs.ToString("0.0", Inv)).Append(" ms")
                      .Append(" | potkniecia ").Append(_dStumbles).Append(" (sesja ").Append(_stumbles).Append(')');
                    sb.Append(" | ").Append(SiegeHunger(Threshold()));
                    if (_dEx.Count > 0) sb.Append(" | przyklady: ").Append(string.Join("; ", _dEx.ToArray()));
                    Log.Info(sb.Append('.').ToString());
                }
                try { CoastLine(day, s); } catch (Exception e) { Stumble("CoastLine", e); }
            }
            catch (Exception e) { Stumble("Daily", e); }
            finally { lock (_lk) ZeroDay(); }
        }

        /// <summary>
        /// Recenzja 608 (pomiar, watek glowny): druzyny lordow w obozach oblezniczych - A ich nie odciaga od oblezenia; furaz obozu ze wsi okregu daje 471b-3
        /// (SiegeCampForage, do KeepDays 5 dni - ponizej progu Raider 8, wiec licza sie do "ponizej progu" linii 334).
        /// </summary>
        private static string SiegeHunger(float thr)
        {
            int n = 0, low = 0, keep = 0;
            try
            {
                foreach (var mp in MobileParty.AllLordParties)
                {
                    if (mp == null || !mp.IsActive || mp.BesiegerCamp == null) continue;
                    n++;
                    int d = mp.GetNumDaysForFoodToLast();
                    if (d < thr) low++;
                    if (d < SiegeForage471.KeepDays) keep++;
                }
            }
            catch (Exception e) { Stumble("SiegeHunger", e); }
            return "w obozach oblezniczych " + n + " druzyn, ponizej progu " + low + " (ponizej " + SiegeForage471.KeepDays.ToString("0", Inv) + " dni " + keep + " - furaz 471b-3 " + (SiegeForage471.On ? "TAK" : "NIE") + ", oboz nie rusza na rabunek z glodu)";
        }

        /// <summary>B: wsie wroga w zasiegu floty druzyn Wysp (suma bez powtorzen) - Normal N, nie Normal M, srednia czujnosc d (RaidAlertMaxDays) zlupionych.</summary>
        private static void CoastLine(int day, Settings s)
        {
            Kingdom iron = null;
            foreach (var k in Kingdom.All) if (k != null && k.StringId == WarFront334.IronId) { iron = k; break; }
            if (iron == null) return;
            VS[] vills;
            lock (_lk) vills = _vills;
            var norm = new HashSet<Settlement>(); var bad = new HashSet<Settlement>();
            int parties = 0;
            foreach (var mp in MobileParty.AllLordParties)
            {
                if (mp == null || !mp.IsActive || mp.MapFaction != iron || mp.IsMainParty) continue;
                float reach = FleetReach(mp);
                if (!(reach > 0f)) continue;
                parties++;
                var pos = mp.GetPosition2D; float r2 = reach * reach;
                for (int i = 0; i < vills.Length; i++)
                {
                    var x = vills[i];
                    if (x.F == iron || !FactionManager.IsAtWarAgainstFaction(x.F, iron) || pos.DistanceSquared(x.Pos) > r2) continue;
                    if (x.Normal && !x.Burned) norm.Add(x.St); else bad.Add(x.St);
                }
            }
            double al = 0; int an = 0;
            foreach (var st in bad) { int left = DistrictRaid.AlertLeft(st); if (left > 0) { al += left; an++; } }
            Log.Info("Zelazni - cele (608): dzien " + day + " | klucz " + (s.IronCoastTargets ? "TAK" : "NIE") + " | druzyn ze statkami " + parties + " | wsie Normal w zasiegu floty " + norm.Count
                     + ", zlupione " + bad.Count + ", srednia czujnosc " + (an > 0 ? (al / an).ToString("0.0", Inv) : "-") + " dob (" + an + " z czujnoscia, najwyzej " + s.RaidAlertMaxDays + ")"
                     + " | oferty wybrzeza " + _dCoastOffers + " (druzyn " + _dCoast.Count + ").");
        }
    }
}
