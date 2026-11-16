using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Map;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.ObjectSystem;

namespace Armoury
{
    /// <summary>
    /// 604 - LACZENIE ARMII I ZASADA SPOJNOSCI (Jeff 16.11: "jak sa dwie armie to lacza sie pod dowodztwem krola aby byla silniejsza armia ale niech sprawdza
    /// czy krol nie jest na wyczerpaniu bo jak jest to Tywin przejmuje dowodzenie"; dopisek: "spojnosc armii - zeby nie bylo ze polacza sie a armia krola
    /// miala spojnosc 2 i sie zaraz rozpadnie. Trzeba na to dac jakas zasade"). Klucz MCM ArmiesMergeUnderKing (domyslnie tak).
    ///
    /// Gra (dekompilacja 1.4.8): nikt nie laczy armii; wodza armii nie da sie zmienic (Army.LeaderParty private set, wyjscie wodza = rozpad
    /// ApplyByLeaderPartyRemoved). "Przejecie dowodztwa" = druzyny armii wchlanianej przechodza (MobileParty.Army = dow), potem jej wodz zostaje sam
    /// i jego armia jest rozwiazana (ApplyByObjectiveFinished), a on dolacza jako czlonek. Wejscie do armii kosztuje wplyw rodu wodza
    /// (Army.OnAddPartyInternal: -CalculatePartyInfluenceCost) - zwracamy dokladnie to, co pobralo kazde przypisanie (roznica wplywu wokol setera),
    /// bo te druzyny juz zaplacily wezwanie.
    ///
    /// PRZEGLAD co godzine (watek glowny, po ArmyRestDay): pary armii AI jednego krolestwa (n armii na krolestwo ok. 1-5, pary O(n^2)).
    ///   BRAMKA (wszystko naraz): bez gracza (MainParty w armii albo wodzem - gracz dolacza sam, jak dotad), bez Innych, bez bitwy (MapEvent wodza, osady
    ///   oblezenia), bez szturmu (ShortTermBehavior AssaultSettlement), bez morza, bez ucieczki (IsFleeing - gra / 590-593), bez poscigu (EngageParty);
    ///   blisko: ten sam oboz oblezenia albo ta sama oblezona osada (obroncy), inaczej armie STOJA RAZEM: odleglosc^2 wodzow < prog gry
    ///   MaximumAllowedLandDistanceForEncounteringMobilePartyInArmy (1.5, Army.Tick doczepia przy tym samym progu - wszyscy czlonkowie od razu przy wodzu,
    ///   bez ponownego czekania na zbiorke, recenzja 604); armia w obozie oblezenia albo w oblezonej osadzie laczy sie TYLKO z armia z tego samego
    ///   obozu / osady (wodz spoza obozu odpialby druzyny z obozu - SetAttachedToInternal zdejmuje BesiegerCamp, oboz bez druzyn = koniec oblezenia);
    ///   blokada morska: nie, gdy czlonek wchlanianej ma statki (zdjecie go z obozu wylacza blokade, RemoveSiegePartyInternal).
    ///   CELE (recenzja 604): cel = zachowanie wodza (oblega / idzie oblegac / broni / rabuje) albo Army.AiBehaviorObject (zbiorka, obrona, patrol - gra
    ///   prowadzi wtedy wodza GoToPoint/Patrol); "brak celu" tylko bez jednego i drugiego. Zgodne: brak celu z kazdym, ta sama osada; reszta NIE.
    ///   FRONTY (recenzja 604): laczy sie para, w ktorej jest wladca albo marszalek, albo para z TYM SAMYM celem (jeden front) - dwie armie lordow
    ///   bez wspolnego celu zostaja osobno (334e: sila lokalna, wiele frontow).
    ///   WYCZERPANIE wodza (progi wylacznie z gry i moda): W1 HP <= AiWoundedRestHp (20 = prog rannego gry, E3 500-b; 500-b nie trzyma stanu wodzow armii),
    ///   W2 rana Grave w lozu (HeroWounds), W3 spojnosc armii < 50 (gra: od 50 ThinkAboutCohesionBoost, < 30 rozpad), W4 ponad polowa druzyn glodna,
    ///   W5 morale armii <= 25 (gra: prog "low morale" w modelu spojnosci). Dlug snu tylko w linii.
    ///   DOWODZI: niewyczerpany przed wyczerpanym, potem ranga (R0 wladca, R1 marszalek BK rodu panujacego, R2 glowa rodu, R3 lord), Clan.Tier,
    ///   sila wlasnej armii, Leadership + Tactics, StringId. Wyczerpany krol zostaje czlonkiem armii (chroni go armia i gwardia 594/335).
    ///   KROL JAKO CZLONEK (recenzja 604): gra zawsze robi wladce wodzem obozu i strony bitwy (GetLeaderOfEventInternal: IsKingdomLeader), a szturm zaczyna
    ///   tylko wodz obozu (GetBesiegeBehavior) - postfiks na DefaultEncounterModel.GetLeaderOfSiegeEvent / GetLeaderOfMapEvent: wladca AI, ktory jest
    ///   CZLONKIEM cudzej armii AI, oddaje dowodzenie wodzowi tej armii (gdy ten jest po tej samej stronie). Po scaleniu w obozie wodz obozu liczony od nowa.
    ///   ZASADA SPOJNOSCI: spojnosc po scaleniu = srednia wazona DRUZYNAMI (nA*CA + nB*CB)/(nA+nB) - gra liczy spojnosc na druzyne: spadek -0.25 za druzyne AI
    ///   (CalculateCohesionChangeInternal), cena dokupu = suma CalculatePartyInfluenceCost po druzynach, a model gry CalculateNewCohesion laczy spojnosc
    ///   wlasnie srednia po liczbie druzyn. Wymagane minimum = max(50, 30 + |spadek po scaleniu| x doby do celu) (50 - prog dokupu gry, 30 - prog rozpadu;
    ///   w oblezeniu doby = 0, bo gra nie rozwiazuje armii w oblezeniu). Brak -> dowodca dokupuje roznice metoda gry BoostCohesionWithInfluence za wplyw
    ///   wyliczony modelem gry (CalculateTotalInfluenceCost), gdy rod ma wplyw (szacunek z gory x1.25); inaczej NIE - armia o niskiej spojnosci nie
    ///   wchlania i nie jest wchlaniana (rozpadnie sie wedlug gry, wolne druzyny dolacza pojedynczo za zwykly koszt wezwania).
    ///   Spadek po scaleniu: d_M = d_dow x (2.375 + 0.25 x (attM - 1)) / (2.375 + 0.25 x (att_dow - 1)) - skala z rzeczywistego spadku armii dowodzacej
    ///   (zostaja czynniki AC, BK, SCA); 2.375 = baza 2 + 3 x 0.125 (czlony glodu/morale/malych druzyn przy zerze).
    ///   Najwyzej jedno scalenie na krolestwo na godzine. Odmowa pary jest pamietana 6 h (bez ponownego liczenia), chyba ze zmieni sie spojnosc, HP wodza,
    ///   zachowanie wodza albo cel armii.
    /// Log: linia przy kazdej decyzji pary ("Laczenie armii (604): dzien D | ..."; odmowa tej samej pary z tym samym powodem raz na dobe) i linia doby.
    /// Gracz: komunikat po angielsku tylko dla jego krolestwa. Zapis: brak (decyzja bezstanowa - po scaleniu zostaje jedna armia).
    /// </summary>
    internal static class ArmyMerge604
    {
        private const float SafeCohesion = 50f;    // gra: Army.CheckingForBoostingCohesionThreshold (ThinkAboutCohesionBoost)
        private const float DisbandCohesion = 30f; // gra: Army.DisbandCohesionThreshold
        private const float LowMorale = 25f;       // gra: CalculateCohesionChangeInternal (Morale <= 25)
        private const float AiCostShare = 0.25f;   // gra: CalculateTotalInfluenceCost - armia AI placi 25%
        private const float CostMargin = 1.25f;    // zapas szacunku dokupu (losowy czynnik CalculatePartyInfluenceCost 0.75-1.25)
        private const float BaseDrop = 2.375f;     // -2 baza + 3 x 0.125 (czlony glodu/morale/malych druzyn przy zerze, x0.25 AI)
        private const double QuietHours = 6.0;     // odmowa pary bez zmian - ponowne liczenie najwczesniej po 6 h
        private const int MaxStumblesPerArmy = 5;

        private const int GNone = 0, GBesiegeCamp = 1, GGoBesiege = 2, GDefend = 3, GRaid = 4, GBusy = 5, GArmyObj = 6;

        // kategorie odmow (klucz linii doby i "raz na dobe")
        private const string RFronts = "osobne fronty (bez wladcy/marszalka i bez wspolnego celu)";
        private const string RGoals = "rozne cele";
        private const string RGoalUnknown = "cel nieznany";
        private const string RCohesion = "spojnosc po scaleniu ponizej progu";
        private const string RFar = "do celu za daleko";
        private const string RCamp = "oboz oblezenia - tylko armie z tego samego obozu";
        private const string RTown = "oblezona osada - tylko armie w tej samej osadzie";
        private const string RBlockade = "blokada morska - czlonek ze statkami";

        private sealed class Info
        {
            public Army A; public MobileParty L; public Hero H;
            public int N, Att, Men, Rank, Tier, Goal;
            public float C, D, Str, Spd;
            public bool Ex; public string Why;
            public IMapPoint Obj; public Settlement GoalS; public Army.ArmyTypes Type;
            public void Clear() { A = null; L = null; H = null; Obj = null; GoalS = null; Why = null; Ex = false; N = Att = Men = Rank = Tier = Goal = 0; C = D = Str = Spd = 0f; Type = Army.ArmyTypes.Patrolling; }
        }

        private struct Quiet
        {
            public double Until; public float Ca, Cb; public int HpA, HpB; public AiBehavior Ba, Bb; public IMapPoint Oa, Ob;
        }

        private static readonly List<Army> _armies = new List<Army>();
        private static readonly List<MobileParty> _move = new List<MobileParty>();
        private static readonly List<bool> _wasCamp = new List<bool>();
        private static readonly Info _ia = new Info(), _ib = new Info();
        private static readonly HashSet<long> _pairsDay = new HashSet<long>();
        private static readonly HashSet<long> _toldDay = new HashSet<long>();
        private static readonly Dictionary<long, Quiet> _quiet = new Dictionary<long, Quiet>();
        private static readonly Dictionary<Army, int> _bad = new Dictionary<Army, int>();
        private static readonly SortedDictionary<string, int> _dNo = new SortedDictionary<string, int>(StringComparer.Ordinal);
        private static readonly SortedDictionary<string, int> _dExWhy = new SortedDictionary<string, int>(StringComparer.Ordinal);
        private static int _dPairH, _dCamp, _dMerged, _dUnderRuler, _dHandover, _dBoost, _dParties, _dErr, _dOffPairs, _dQuiet, _dArmiesStart = -1;
        private static float _dBoostInf, _dRefund;
        private static int _stumbles;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // BK: marszalek rady rodu panujacego (bufor na dobe na krolestwo)
        private static bool _bkTried, _bkOk;
        private static PropertyInfo _pCfgInstance, _pCourt, _pPositions, _pMember;
        private static MethodInfo _mGetCouncil;
        private static readonly Dictionary<Kingdom, Hero> _marshal = new Dictionary<Kingdom, Hero>();
        private static int _marshalDay = -1;
        private static FieldInfo _fInf;
        private static bool _fInfTried;
        // wodz obozu (BesiegerCamp._leaderParty / _faction / ChangeSiegeStrategyIfNeeded)
        private static FieldInfo _fCampLeader, _fCampFaction;
        private static MethodInfo _mCampStrategy;
        private static bool _campTried;

        internal static void Reset()
        {
            _armies.Clear(); _move.Clear(); _wasCamp.Clear(); _pairsDay.Clear(); _toldDay.Clear(); _quiet.Clear(); _bad.Clear(); _marshal.Clear();
            _marshalDay = -1;
            ResetDay();
        }

        private static void ResetDay()
        {
            _dNo.Clear(); _dExWhy.Clear(); _pairsDay.Clear(); _toldDay.Clear(); _bad.Clear(); _quiet.Clear();
            _dPairH = _dCamp = _dMerged = _dUnderRuler = _dHandover = _dBoost = _dParties = _dErr = _dOffPairs = _dQuiet = 0;
            _dArmiesStart = -1;
            _dBoostInf = 0f; _dRefund = 0f;
        }

        private static void Stumble(string where, Army a, Exception e)
        {
            _stumbles++; _dErr++;
            if (a != null) { int n; _bad.TryGetValue(a, out n); _bad[a] = n + 1; }
            if (_stumbles <= 3 || _stumbles % 100 == 0)
            {
                string who = "?";
                try { who = a != null && a.LeaderParty != null ? a.LeaderParty.StringId : "?"; } catch { }
                Log.Error("ArmyMerge604." + where + " (armia " + who + ", potkniecie " + _stumbles + ")", e);
            }
        }

        private static void Bump(SortedDictionary<string, int> d, string k) { int v; d.TryGetValue(k, out v); d[k] = v + 1; }

        private static string F1(float v) { return v.ToString("0.#", Inv); }

        private static string Nm(MobileParty p)
        {
            try { return p != null ? (p.LeaderHero != null ? p.LeaderHero.Name.ToString() : p.Name.ToString()) : "-"; } catch { return "?"; }
        }

        private static string Nm(IMapPoint o)
        {
            try { return o != null && o.Name != null ? o.Name.ToString() : "-"; } catch { return "?"; }
        }

        private static int CountArmies()
        {
            int n = 0;
            try { foreach (var k in Kingdom.All) if (k != null && !k.IsEliminated && k.Armies != null) n += k.Armies.Count; } catch { }
            return n;
        }

        // ------------------------------------------------------------ tick godzinowy (ArmouryBehavior, po ArmyRestDay.Hourly)
        internal static void Hourly()
        {
            try
            {
                var s = Settings.Current;
                if (s == null || Campaign.Current == null) return;
                int day = (int)CampaignTime.Now.ToDays;
                if (_dArmiesStart < 0) _dArmiesStart = CountArmies();
                bool on = s.ArmiesMergeUnderKing;
                double nowH = CampaignTime.Now.ToHours;
                foreach (var k in Kingdom.All)
                {
                    if (k == null || k.IsEliminated) continue;
                    var src = k.Armies;
                    if (src == null || src.Count < 2) continue;
                    _armies.Clear();
                    for (int i = 0; i < src.Count; i++) _armies.Add(src[i]);
                    bool merged = false;
                    for (int i = 0; i < _armies.Count && !merged; i++)
                    {
                        for (int j = i + 1; j < _armies.Count && !merged; j++)
                        {
                            var a = _armies[i]; var b = _armies[j];
                            if (Skipped(a) || Skipped(b)) continue;
                            try { merged = Pair(k, a, b, s, on, day, nowH); }
                            catch (Exception e) { Stumble("Pair", a, e); if (b != null) { int n; _bad.TryGetValue(b, out n); _bad[b] = n + 1; } }
                        }
                    }
                    _armies.Clear();
                }
            }
            catch (Exception e) { Stumble("Hourly", null, e); }
        }

        private static bool Skipped(Army a) { int n; return a == null || (_bad.TryGetValue(a, out n) && n >= MaxStumblesPerArmy); }

        /// <summary>Armia moze w ogole wchodzic w laczenie (bramka bez drugiej armii).</summary>
        private static bool Eligible(Army a, Kingdom k)
        {
            var l = a.LeaderParty;
            if (l == null || !l.IsActive || l.LeaderHero == null || l.IsMainParty) return false;
            if (MobileParty.MainParty != null && MobileParty.MainParty.Army == a) return false;   // gracz w armii - dolacza i odchodzi sam
            if (l.MapFaction != k || l.LeaderHero.IsPrisoner) return false;
            if (Undead.Party(l)) return false;
            if (RescueHunt.Hosts596(l)) return false;   // integracja 275: armia ratunkowa regenta 222/376 - nie laczona (222 stracilby HostArmy)
            if (l.IsCurrentlyAtSea) return false;
            return true;
        }

        private static bool Busy(Army a, out string why)
        {
            var l = a.LeaderParty;
            why = null;
            if (l.MapEvent != null) { why = "bitwa"; return true; }
            if (l.ShortTermBehavior == AiBehavior.AssaultSettlement || l.DefaultBehavior == AiBehavior.AssaultSettlement) { why = "szturm"; return true; }
            if (l.IsFleeing()) { why = "ucieczka"; return true; }
            if (l.DefaultBehavior == AiBehavior.EngageParty || l.ShortTermBehavior == AiBehavior.EngageParty) { why = "poscig"; return true; }
            var camp = l.BesiegerCamp;
            if (camp != null && camp.SiegeEvent != null)
            {
                var bs = camp.SiegeEvent.BesiegedSettlement;
                if (bs != null && bs.Party != null && bs.Party.MapEvent != null) { why = "bitwa pod murami"; return true; }
            }
            var cs = l.CurrentSettlement;
            if (cs != null && cs.Party != null && cs.Party.MapEvent != null) { why = "bitwa w osadzie"; return true; }
            return false;
        }

        private static Settlement BesiegedIn(MobileParty l)
        {
            var cs = l.CurrentSettlement;
            return cs != null && cs.SiegeEvent != null ? cs : null;
        }

        private static long Key(MobileParty x, MobileParty y)
        {
            int h1 = x.GetHashCode(), h2 = y.GetHashCode();
            if (h1 > h2) { int t = h1; h1 = h2; h2 = t; }
            return ((long)h1 << 32) | (uint)h2;
        }

        /// <summary>Pierwsza odmowa tej pary z tym powodem dzis (klucz liczbowy, bez napisu).</summary>
        private static bool FirstTell(long key, string reason)
        {
            return _toldDay.Add(unchecked(key * 397L) ^ reason.GetHashCode());
        }

        private static void Refuse(long key, string reason, string line)
        {
            if (!FirstTell(key, reason)) return;
            Bump(_dNo, reason);
            if (line != null) Log.Info(line);
        }

        private static bool QuietNow(long key, MobileParty la, MobileParty lb, Army a, Army b, double nowH)
        {
            Quiet q;
            if (!_quiet.TryGetValue(key, out q)) return false;
            bool same = nowH < q.Until && Math.Abs(a.Cohesion - q.Ca) < 1f && Math.Abs(b.Cohesion - q.Cb) < 1f
                        && la.LeaderHero.HitPoints == q.HpA && lb.LeaderHero.HitPoints == q.HpB
                        && la.DefaultBehavior == q.Ba && lb.DefaultBehavior == q.Bb && a.AiBehaviorObject == q.Oa && b.AiBehaviorObject == q.Ob;
            if (!same) _quiet.Remove(key);
            return same;
        }

        private static void SetQuiet(long key, MobileParty la, MobileParty lb, Army a, Army b, double nowH)
        {
            _quiet[key] = new Quiet
            {
                Until = nowH + QuietHours, Ca = a.Cohesion, Cb = b.Cohesion, HpA = la.LeaderHero.HitPoints, HpB = lb.LeaderHero.HitPoints,
                Ba = la.DefaultBehavior, Bb = lb.DefaultBehavior, Oa = a.AiBehaviorObject, Ob = b.AiBehaviorObject
            };
        }

        private static float NearSq()
        {
            float near = 1.5f;
            try { near = Campaign.Current.Models.EncounterModel.MaximumAllowedLandDistanceForEncounteringMobilePartyInArmy; } catch { }
            return near;
        }

        // ------------------------------------------------------------ para
        private static bool Pair(Kingdom k, Army a, Army b, Settings s, bool on, int day, double nowH)
        {
            if (a == b || !Eligible(a, k) || !Eligible(b, k)) return false;
            var la = a.LeaderParty; var lb = b.LeaderParty;
            // blisko: ten sam oboz / osada albo armie stoja razem (prog doczepiania gry)
            var campA = la.BesiegerCamp; var campB = lb.BesiegerCamp;
            var inA = BesiegedIn(la); var inB = BesiegedIn(lb);
            bool sameCamp = campA != null && campA == campB;
            bool sameTown = inA != null && inA == inB;
            float distSq = la.GetPosition2D.DistanceSquared(lb.GetPosition2D);
            if (!sameCamp && !sameTown && distSq >= NearSq()) return false;
            float dist = (float)Math.Sqrt(distSq);
            long key = Key(la, lb);
            bool firstToday = _pairsDay.Add(key);
            _dPairH++;
            if (sameCamp) _dCamp++;
            if (!on) { if (firstToday) _dOffPairs++; return false; }

            string busy;
            if (Busy(a, out busy) || Busy(b, out busy)) { Refuse(key, busy, null); return false; }
            // oboz / oblezona osada tylko razem (poprawka projektu)
            if ((campA != null || campB != null) && !sameCamp) { Refuse(key, RCamp, null); return false; }
            if ((inA != null || inB != null) && !sameTown) { Refuse(key, RTown, null); return false; }
            if (sameCamp && campA.SiegeEvent != null && campA.SiegeEvent.IsBlockadeActive && MemberWithShips(a, b)) { Refuse(key, RBlockade, null); return false; }

            if (QuietNow(key, la, lb, a, b, nowH)) { _dQuiet++; return false; }

            Fill(_ia, a, k, s); Fill(_ib, b, k, s);
            string goalWhy;
            if (!GoalsMatch(_ia, _ib, out goalWhy))
            {
                string cat = goalWhy == RGoalUnknown ? RGoalUnknown : RGoals;
                if (FirstTell(key, cat)) { Bump(_dNo, cat); Log.Info(ShortLine(day, k, dist) + " | DECYZJA nie | powod: " + goalWhy + "."); }
                SetQuiet(key, la, lb, a, b, nowH);
                return false;
            }
            bool sameFront = _ia.Goal != GNone && _ib.Goal != GNone;
            bool royal = _ia.Rank <= 1 || _ib.Rank <= 1;
            if (!sameFront && !royal)
            {
                if (FirstTell(key, RFronts)) { Bump(_dNo, RFronts); Log.Info(ShortLine(day, k, dist) + " | DECYZJA nie | powod: " + RFronts + "."); }
                SetQuiet(key, la, lb, a, b, nowH);
                return false;
            }

            // kto dowodzi
            bool aCommands = Better(_ia, _ib);
            var dow = aCommands ? _ia : _ib;
            var wch = aCommands ? _ib : _ia;

            // spojnosc po scaleniu (srednia wazona druzynami)
            int nM = dow.N + wch.N;
            float cM = nM > 0 ? (dow.N * dow.C + wch.N * wch.C) / nM : dow.C;
            int attM = dow.Att + wch.Att;
            float dM = dow.D;
            if (dow.D < 0f) dM = dow.D * (BaseDrop + 0.25f * (attM - 1)) / (BaseDrop + 0.25f * Math.Max(0, dow.Att - 1));
            // doby do celu - predkosc najwolniejszej druzyny obu armii (model gry liczy predkosc armii z udzialow, wiec po scaleniu nie wolniej niz ona)
            Settlement target = dow.GoalS ?? wch.GoalS;
            float T = 0f; float road = 0f;
            if (!sameCamp && !sameTown && target != null)
            {
                road = RoadTo(dow.L, target);
                float spd = Math.Min(dow.Spd, wch.Spd);
                T = road / Math.Max(0.1f, spd * CampaignTime.HoursInDay);
            }
            float need = SafeCohesion;
            if (dM < 0f) need = Math.Max(need, DisbandCohesion + (-dM) * T);

            var clan = dow.H.Clan;
            float infl = clan != null ? clan.Influence : 0f;
            float boost = 0f; int estCost = 0;
            string decision = null, why = null, cat2 = null;
            if (need > 100f) { cat2 = RFar; why = "do celu za daleko: wymagana spojnosc " + F1(need) + " > 100"; }
            else if (cM >= need) { decision = "polacz"; why = "spojnosc po scaleniu " + F1(cM) + " >= " + F1(need); }
            else
            {
                boost = need - cM;
                estCost = EstimateCost(dow.L, a, b, boost);
                if (clan != null && infl >= estCost) { decision = "polacz z dokupem"; why = "spojnosc po scaleniu " + F1(cM) + " < " + F1(need) + ", dokup " + F1(boost) + " za ok. " + estCost + " wplywu (rod ma " + F1(infl) + ")"; }
                else { cat2 = RCohesion; why = "spojnosc po scaleniu " + F1(cM) + " < " + F1(need) + ", brak wplywu na dokup " + F1(boost) + " (ok. " + estCost + ", rod ma " + F1(infl) + ")"; }
            }

            Settlement where = sameCamp ? (campA.SiegeEvent != null ? campA.SiegeEvent.BesiegedSettlement : null) : sameTown ? inA : null;
            if (decision == null)
            {
                if (FirstTell(key, cat2))
                {
                    Bump(_dNo, cat2);
                    Log.Info(Head(day, k, _ia, _ib, dist, where, dow, wch, cM, nM, dM, T, sameCamp || sameTown, target, road) + " | DECYZJA nie | powod: " + why + ".");
                }
                SetQuiet(key, la, lb, a, b, nowH);
                return false;
            }

            // scalenie
            string head = Head(day, k, _ia, _ib, dist, where, dow, wch, cM, nM, dM, T, sameCamp || sameTown, target, road);
            float refund; float paid; string check;
            bool ok = Merge(dow, wch, sameCamp, boost, out refund, out paid, out check);
            _quiet.Remove(key);
            _dMerged++; _dParties += wch.N;
            if (dow.Rank == 0) _dUnderRuler++;
            if (wch.Rank < dow.Rank && wch.Ex) { _dHandover++; Bump(_dExWhy, wch.Why); }
            _dRefund += refund;
            if (paid > 0f) { _dBoost++; _dBoostInf += paid; }
            if (!ok) _dErr++;
            float cAfter = 0f; float dAfter = 0f;
            try { cAfter = dow.A.Cohesion; dAfter = dow.A.DailyCohesionChange; } catch { }
            Log.Info(head + " | wplyw: zwrot kosztu wejscia " + F1(refund) + (paid > 0f ? ", dokup za " + F1(paid) : boost > 0f ? ", dokup NIEUDANY" : "")
                     + " | DECYZJA " + decision + " | powod: " + why + " | po: spojnosc " + F1(cAfter) + ", zmiana " + dAfter.ToString("0.##", Inv) + "/d, druzyn " + SafeCount(dow.A)
                     + ", cel armii " + Nm(dow.A.AiBehaviorObject) + " | kontrola " + check + ".");
            Tell(k, dow, wch);
            return true;
        }

        private static int SafeCount(Army a) { try { return a.Parties.Count; } catch { return -1; } }

        /// <summary>Blokada: czlonek (nie wodz) ktorejkolwiek armii ze statkami - zdjecie go z obozu wylaczyloby blokade (RemoveSiegePartyInternal).</summary>
        private static bool MemberWithShips(Army a, Army b)
        {
            for (int t = 0; t < 2; t++)
            {
                var ar = t == 0 ? a : b;
                var ps = ar.Parties;
                for (int i = 0; i < ps.Count; i++)
                {
                    var p = ps[i];
                    if (p == null || p == ar.LeaderParty) continue;
                    try { if (p.Ships != null && p.Ships.Count > 0) return true; } catch { }
                }
            }
            return false;
        }

        // ------------------------------------------------------------ stan armii
        private static void Fill(Info x, Army a, Kingdom k, Settings s)
        {
            x.Clear();
            x.A = a; x.L = a.LeaderParty; x.H = x.L.LeaderHero;
            x.N = a.Parties.Count; x.Att = a.LeaderPartyAndAttachedPartiesCount;
            int men = 0, starving = 0; float mor = 0f;
            x.Spd = SpeedOf(x.L);
            var ps = a.Parties;
            for (int i = 0; i < ps.Count; i++)
            {
                var p = ps[i];
                if (p == null || p.Party == null) continue;
                men += p.Party.MemberRoster != null ? p.Party.MemberRoster.TotalManCount : 0;
                if (p.Party.IsStarving) starving++;
                mor += p.Morale;
                if (p != x.L && p.AttachedTo == null) { float v = SpeedOf(p); if (v < x.Spd) x.Spd = v; }   // doczepione ida z wodzem (jego predkosc je liczy)
            }
            x.Men = men;
            x.C = a.Cohesion;
            try { x.D = a.DailyCohesionChange; } catch { x.D = 0f; }
            try { x.Str = a.EstimatedStrength; } catch { x.Str = 0f; }
            float avgMor = x.N > 0 ? mor / x.N : 100f;
            // wyczerpanie
            var h = x.H;
            int restHp = Math.Max(1, s.AiWoundedRestHp);
            if (h.HitPoints <= restHp) { x.Ex = true; x.Why = "W1 ranny (HP " + h.HitPoints + " <= " + restHp + ")"; }
            else if (HeroWounds.GradeOf(h) == HeroWounds.Grave) { x.Ex = true; x.Why = "W2 rana ciezka (loze)"; }
            else if (x.C < SafeCohesion) { x.Ex = true; x.Why = "W3 spojnosc " + F1(x.C) + " < 50"; }
            else if (x.N > 0 && starving * 2 > x.N) { x.Ex = true; x.Why = "W4 glod (" + starving + "/" + x.N + " druzyn)"; }
            else if (avgMor <= LowMorale) { x.Ex = true; x.Why = "W5 morale " + F1(avgMor) + " <= 25"; }
            // ranga
            x.Tier = h.Clan != null ? h.Clan.Tier : 0;
            if (k.Leader == h) x.Rank = 0;
            else if (Marshal(k) == h) x.Rank = 1;
            else if (h.Clan != null && h.Clan.Leader == h) x.Rank = 2;
            else x.Rank = 3;
            // cel: zachowanie wodza, inaczej cel armii (zbiorka / obrona / patrol - wodz idzie wtedy GoToPoint / Patrol)
            var l = x.L;
            x.Obj = a.AiBehaviorObject;
            x.Type = a.ArmyType;
            if (l.BesiegerCamp != null && l.BesiegerCamp.SiegeEvent != null) { x.Goal = GBesiegeCamp; x.GoalS = l.BesiegerCamp.SiegeEvent.BesiegedSettlement; }
            else if (BesiegedIn(l) != null) { x.Goal = GDefend; x.GoalS = l.CurrentSettlement; }
            else if (l.DefaultBehavior == AiBehavior.BesiegeSettlement) { x.Goal = GGoBesiege; x.GoalS = l.TargetSettlement; }
            else if (l.DefaultBehavior == AiBehavior.DefendSettlement) { x.Goal = GDefend; x.GoalS = l.TargetSettlement; }
            else if (l.DefaultBehavior == AiBehavior.RaidSettlement) { x.Goal = GRaid; x.GoalS = l.TargetSettlement; }
            else if (x.Obj != null) { x.Goal = GArmyObj; x.GoalS = ObjSettlement(x.Obj); }
            else x.Goal = GNone;
            if (x.Goal != GNone && x.GoalS == null) x.Goal = GBusy;
        }

        private static Settlement ObjSettlement(IMapPoint o)
        {
            var st = o as Settlement;
            if (st != null) return st;
            var mp = o as MobileParty;
            if (mp != null) return mp.CurrentSettlement ?? mp.TargetSettlement;
            return null;
        }

        private static string GoalText(Info x)
        {
            switch (x.Goal)
            {
                case GBesiegeCamp: return "oblega " + Nm(x.GoalS);
                case GGoBesiege: return "idzie oblegac " + Nm(x.GoalS);
                case GDefend: return "broni " + Nm(x.GoalS);
                case GRaid: return "rabuje " + Nm(x.GoalS);
                case GArmyObj: return "cel armii " + Nm(x.GoalS) + " (" + x.L.DefaultBehavior + ")";
                case GBusy: return "zajeta (cel armii " + Nm(x.Obj) + ")";
                default: return "brak celu (" + x.L.DefaultBehavior + ")";
            }
        }

        private static bool GoalsMatch(Info a, Info b, out string why)
        {
            why = null;
            if (a.Goal == GBusy || b.Goal == GBusy) { why = RGoalUnknown; return false; }
            if (a.Goal == GNone || b.Goal == GNone) return true;
            bool siegeA = a.Goal == GBesiegeCamp || a.Goal == GGoBesiege;
            bool siegeB = b.Goal == GBesiegeCamp || b.Goal == GGoBesiege;
            if (siegeA && siegeB) { if (a.GoalS == b.GoalS) return true; why = "oblegaja rozne osady (" + GoalText(a) + " / " + GoalText(b) + ")"; return false; }
            if (a.Goal == GArmyObj || b.Goal == GArmyObj)
            {
                if (a.GoalS == b.GoalS) return true;
                why = "rozne cele armii (" + GoalText(a) + " / " + GoalText(b) + ")";
                return false;
            }
            if (a.Goal == b.Goal && a.GoalS == b.GoalS) return true;
            why = "rozne cele (" + GoalText(a) + " / " + GoalText(b) + ")";
            return false;
        }

        private static float Skills(Hero h)
        {
            try { return h.GetSkillValue(DefaultSkills.Leadership) + h.GetSkillValue(DefaultSkills.Tactics); } catch { return 0f; }
        }

        /// <summary>true = a dowodzi.</summary>
        private static bool Better(Info a, Info b)
        {
            if (a.Ex != b.Ex) return !a.Ex;
            if (a.Rank != b.Rank) return a.Rank < b.Rank;
            if (a.Tier != b.Tier) return a.Tier > b.Tier;
            if (Math.Abs(a.Str - b.Str) > 0.5f) return a.Str > b.Str;
            float sa = Skills(a.H), sb = Skills(b.H);
            if (sa != sb) return sa > sb;
            return string.CompareOrdinal(a.L.StringId, b.L.StringId) <= 0;
        }

        private static string RankText(int r) { return r == 0 ? "wladca" : r == 1 ? "marszalek" : r == 2 ? "glowa rodu" : "lord"; }

        private static string CommandWhy(Info dow, Info wch)
        {
            if (wch.Ex && !dow.Ex) return "wyczerpanie " + Nm(wch.L) + ": " + wch.Why + (wch.Rank < dow.Rank ? " (wyzsza ranga oddaje dowodztwo)" : "");
            if (dow.Rank != wch.Rank) return "ranga " + RankText(dow.Rank) + (dow.Ex ? " (obaj wyczerpani)" : "");
            if (dow.Tier != wch.Tier) return "ranga rodu " + dow.Tier + " > " + wch.Tier;
            return "sila armii / umiejetnosci";
        }

        private static string ShortLine(int day, Kingdom k, float dist)
        {
            var sb = new StringBuilder(384);
            sb.Append("Laczenie armii (604): dzien ").Append(day).Append(" | ").Append(k.Name).Append(" | A: ");
            Side(sb, _ia); sb.Append(" | B: "); Side(sb, _ib);
            sb.Append(" | odleglosc ").Append(F1(dist)).Append(" | cele: ").Append(GoalText(_ia)).Append(" / ").Append(GoalText(_ib));
            return sb.ToString();
        }

        private static string Head(int day, Kingdom k, Info a, Info b, float dist, Settlement where, Info dow, Info wch, float cM, int nM, float dM, float T, bool siege, Settlement target, float road)
        {
            var sb = new StringBuilder(512);
            sb.Append("Laczenie armii (604): dzien ").Append(day).Append(" | ").Append(k.Name).Append(" | A: ");
            Side(sb, a); sb.Append(" | B: "); Side(sb, b);
            sb.Append(" | odleglosc ").Append(F1(dist)).Append(where != null ? " (ten sam oboz/osada " + Nm(where) + ")" : "");
            sb.Append(" | cele: ").Append(GoalText(a)).Append(" / ").Append(GoalText(b));
            sb.Append(" | dowodzi ").Append(Nm(dow.L)).Append(" (").Append(CommandWhy(dow, wch)).Append(')');
            sb.Append(" | spojnosc po (").Append(a.N).Append(" x ").Append(F1(a.C)).Append(" + ").Append(b.N).Append(" x ").Append(F1(b.C)).Append(")/").Append(nM).Append(" = ").Append(F1(cM));
            float reserve = dM < 0f ? (cM - DisbandCohesion) / (-dM) : 9999f;
            string tWhy = siege ? "oblezenie (gra nie rozwiazuje armii)" : target == null ? "brak celu" : Nm(target) + " " + F1(road) + " jedn.";
            sb.Append(" | zmiana po ~").Append(dM.ToString("0.##", Inv)).Append("/d, do celu ").Append(F1(T)).Append(" dob (").Append(tWhy).Append("), zapas do 30: ").Append(reserve >= 9999f ? "bez spadku" : F1(reserve) + " dob");
            return sb.ToString();
        }

        private static void Side(StringBuilder sb, Info x)
        {
            sb.Append(Nm(x.L)).Append(" (").Append(RankText(x.Rank)).Append(", typ ").Append(x.Type).Append(", cel armii ").Append(Nm(x.Obj))
              .Append(", druzyn ").Append(x.N).Append(", ludzi ").Append(x.Men)
              .Append(", spojnosc ").Append(F1(x.C)).Append(", zmiana ").Append(x.D.ToString("0.##", Inv)).Append("/d, HP ").Append(x.H.HitPoints).Append('/').Append(x.H.MaxHitPoints)
              .Append(", dlug snu ").Append(SleepDebt(x.L)).Append(", wyczerpany ").Append(x.Ex ? "TAK: " + x.Why : "NIE").Append(')');
        }

        private static string SleepDebt(MobileParty p)
        {
            try { return NightRest.DebtOf(p).ToString(Inv); } catch { return "?"; }
        }

        private static float SpeedOf(MobileParty p)
        {
            float v = 0f;
            try { v = p.Speed; } catch { }
            if (v <= 0.1f) { try { v = Campaign.Current.EstimatedAverageLordPartySpeed; } catch { v = 4f; } }
            return v;
        }

        private static float RoadTo(MobileParty p, Settlement st)
        {
            try
            {
                float lr;
                float d = Campaign.Current.Models.MapDistanceModel.GetDistance(p, st, false, p.NavigationCapability, out lr);
                if (d > 0f && d < 1e6f) return d;
            }
            catch { }
            return p.GetPosition2D.Distance(st.GetPosition2D);
        }

        /// <summary>Szacunek dokupu z gory: 0.25 x suma CalculatePartyInfluenceCost(wodz dowodzacy, druzyna) po druzynach obu armii x brak/100 x zapas 1.25,
        /// bez znizek (RoyalCommissions, Encirclement) i z obecna odlegloscia - zawyzony, nie zanizony.</summary>
        private static int EstimateCost(MobileParty dowLead, Army a, Army b, float boost)
        {
            var m = Campaign.Current.Models.ArmyManagementCalculationModel;
            float sum = 0f;
            for (int t = 0; t < 2; t++)
            {
                var ps = (t == 0 ? a : b).Parties;
                for (int i = 0; i < ps.Count; i++)
                {
                    var p = ps[i];
                    if (p == null || p.IsMainParty || p == dowLead || p.LeaderHero == null) continue;
                    try { sum += m.CalculatePartyInfluenceCost(dowLead, p); } catch { }
                }
            }
            return (int)Math.Ceiling(sum * AiCostShare * boost / 100f * CostMargin);
        }

        // ------------------------------------------------------------ marszalek BK
        private static Hero Marshal(Kingdom k)
        {
            int day = (int)CampaignTime.Now.ToDays;
            if (day != _marshalDay) { _marshalDay = day; _marshal.Clear(); }
            Hero h;
            if (_marshal.TryGetValue(k, out h)) return h;
            h = null;
            try
            {
                if (BkResolve() && k.RulingClan != null)
                {
                    var cfg = _pCfgInstance.GetValue(null, null);
                    var court = cfg != null ? _pCourt.GetValue(cfg, null) : null;
                    var council = court != null ? _mGetCouncil.Invoke(court, new object[] { k.RulingClan }) : null;
                    var list = council != null ? _pPositions.GetValue(council, null) as IList : null;
                    if (list != null)
                        foreach (var pos in list)
                        {
                            var mb = pos as MBObjectBase;
                            if (mb == null || mb.StringId != "Marshall") continue;
                            h = _pMember.GetValue(pos, null) as Hero;
                            break;
                        }
                }
            }
            catch (Exception e) { _bkOk = false; Stumble("Marshal", null, e); }
            _marshal[k] = h;
            return h;
        }

        private static bool BkResolve()
        {
            if (_bkTried) return _bkOk;
            _bkTried = true;
            try
            {
                var cfgT = AccessTools.TypeByName("BannerKings.BannerKingsConfig");
                var memT = AccessTools.TypeByName("BannerKings.Managers.Court.CouncilMember");
                if (cfgT == null || memT == null) return _bkOk = false;
                _pCfgInstance = AccessTools.Property(cfgT, "Instance");
                _pCourt = AccessTools.Property(cfgT, "CourtManager");
                var cmT = _pCourt != null ? _pCourt.PropertyType : null;
                _mGetCouncil = cmT != null ? AccessTools.Method(cmT, "GetCouncil", new[] { typeof(Clan) }) : null;
                var cdT = _mGetCouncil != null ? _mGetCouncil.ReturnType : null;
                _pPositions = cdT != null ? AccessTools.Property(cdT, "Positions") : null;
                _pMember = AccessTools.Property(memT, "Member");
                _bkOk = _pCfgInstance != null && _pCourt != null && _mGetCouncil != null && _pPositions != null && _pMember != null;
            }
            catch (Exception e) { _bkOk = false; Log.Error("ArmyMerge604: rada BK (marszalek) niedostepna - ranga R1 pominieta", e); }
            return _bkOk;
        }

        // ------------------------------------------------------------ wplyw
        /// <summary>Zwrot wplywu: dodaje kwote do BIEZACEJ wartosci (nie nadpisuje migawka - inne zmiany wplywu w miedzyczasie zostaja).</summary>
        private static void AddInfluenceRaw(Clan c, float add)
        {
            if (c == null || add == 0f) return;
            if (!_fInfTried) { _fInfTried = true; try { _fInf = AccessTools.Field(typeof(Clan), "_influence"); } catch { _fInf = null; } }
            if (_fInf != null)
            {
                try { _fInf.SetValue(c, c.Influence + add); return; } catch { }
            }
            try { ChangeClanInfluenceAction.Apply(c, add); } catch { }
        }

        // ------------------------------------------------------------ wodz obozu
        /// <summary>Po scaleniu w obozie: wodz obozu liczony od nowa modelem gry (z postfiksem 604 - wladca-czlonek oddaje wodzowi armii), jak
        /// BesiegerCamp.AddSiegePartyInternal. Bez tego wodzem zostaje wodz wchlonietej armii (brak Add/Remove) i nikt nie zaczyna szturmu.</summary>
        private static void FixCampLeader(BesiegerCamp camp)
        {
            if (camp == null || camp.SiegeEvent == null) return;
            if (!_campTried)
            {
                _campTried = true;
                try
                {
                    _fCampLeader = AccessTools.Field(typeof(BesiegerCamp), "_leaderParty");
                    _fCampFaction = AccessTools.Field(typeof(BesiegerCamp), "_faction");
                    _mCampStrategy = AccessTools.Method(typeof(BesiegerCamp), "ChangeSiegeStrategyIfNeeded");
                }
                catch { }
                if (_fCampLeader == null || _fCampFaction == null) Log.Info("Laczenie armii (604): BRAK pol BesiegerCamp._leaderParty/_faction - wodz obozu bez przeliczenia.");
            }
            if (_fCampLeader == null || _fCampFaction == null) return;
            var h = Campaign.Current.Models.EncounterModel.GetLeaderOfSiegeEvent(camp.SiegeEvent, BattleSideEnum.Attacker);
            var p = h != null ? h.PartyBelongedTo : null;
            if (p == null || p == camp.LeaderParty) return;
            _fCampLeader.SetValue(camp, p);
            _fCampFaction.SetValue(camp, p.MapFaction);
            if (_mCampStrategy != null) { try { _mCampStrategy.Invoke(camp, null); } catch { } }
        }

        // ------------------------------------------------------------ scalenie
        private static bool Merge(Info dow, Info wch, bool sameCamp, float boost, out float refund, out float paid, out string check)
        {
            refund = 0f; paid = 0f;
            var dA = dow.A; var wA = wch.A;
            var dL = dow.L; var wL = wch.L;
            var clan = dow.H.Clan;
            float cM = (dow.N * dow.C + wch.N * wch.C) / Math.Max(1, dow.N + wch.N);
            var camp = sameCamp ? dL.BesiegerCamp : null;
            IMapPoint wObj = wA.AiBehaviorObject;
            Settlement wGoal = wch.GoalS; int wGoalKind = wch.Goal;
            Settlement campTarget = camp != null && camp.SiegeEvent != null ? camp.SiegeEvent.BesiegedSettlement : null;
            float near = NearSq();
            // 1. czlonkowie (bez wodza) - od razu do armii dowodzacej; w obozie doczepiani od razu tylko ci, ktorzy w nim byli (bez teleportu jadacych)
            _move.Clear(); _wasCamp.Clear();
            var ps = wA.Parties;
            for (int i = 0; i < ps.Count; i++)
            {
                var p = ps[i];
                if (p == null || p == wL) continue;
                _move.Add(p);
                _wasCamp.Add(camp != null && (p.BesiegerCamp == camp || p.AttachedTo == wL));
            }
            int moved = 0, attached = 0, left = 0, attachedCamp = 0;
            for (int i = 0; i < _move.Count; i++)
            {
                var p = _move[i];
                try
                {
                    if (!p.IsActive || p.MapEvent != null || p.IsMainParty || p.MapFaction != dL.MapFaction) { left++; continue; }
                    float b0 = clan != null ? clan.Influence : 0f;
                    p.Army = dA;
                    if (clan != null) { float d = b0 - clan.Influence; if (d > 0f) refund += d; }
                    moved++;
                    if (AttachNow(p, dL, _wasCamp[i], near)) { dA.AddPartyToMergedParties(p); attached++; if (camp != null) attachedCamp++; }
                }
                catch (Exception e) { left++; Stumble("Merge.Member", wA, e); }
            }
            // 2. armia wchlaniana (zostal sam wodz) - rozwiazana, wodz dolacza jako czlonek
            bool leaderIn = false;
            try
            {
                bool wInCamp = camp != null && wL.BesiegerCamp == camp;
                if (wL.Army == wA) DisbandArmyAction.ApplyByObjectiveFinished(wA);
                if (wL.IsActive && wL.Army == null && wL.MapEvent == null)
                {
                    float b0 = clan != null ? clan.Influence : 0f;
                    wL.Army = dA; leaderIn = true; moved++;
                    if (clan != null) { float d = b0 - clan.Influence; if (d > 0f) refund += d; }
                    if (AttachNow(wL, dL, wInCamp, near)) { dA.AddPartyToMergedParties(wL); attached++; if (camp != null) attachedCamp++; }
                }
            }
            catch (Exception e) { Stumble("Merge.Leader", wA, e); }
            // 3. zwrot kosztu wejscia (druzyny juz zaplacily wezwanie) - dokladnie pobrana kwota, do biezacego wplywu
            if (clan != null && refund > 0f) AddInfluenceRaw(clan, refund);
            // 4. spojnosc = srednia wazona druzynami, dokup metoda gry
            dA.Cohesion = cM;
            if (boost > 0f && clan != null)
            {
                try
                {
                    var m = Campaign.Current.Models.ArmyManagementCalculationModel;
                    int cost = m.CalculateTotalInfluenceCost(dA, boost);
                    float b = boost;
                    if (clan.Influence < cost && cost > 0)
                    {
                        b = boost * Math.Max(0f, clan.Influence - 1f) / cost;
                        cost = m.CalculateTotalInfluenceCost(dA, b);
                    }
                    float before = clan.Influence;
                    if (b > 0f) dA.BoostCohesionWithInfluence(b, cost);
                    paid = before - clan.Influence;
                }
                catch (Exception e) { Stumble("Merge.Boost", dA, e); }
            }
            // 5. cel: dowodzacy zachowuje swoj; tylko armia BEZ celu (ani zachowania, ani AiBehaviorObject) przejmuje cel wchlonietej
            try
            {
                if (dow.Goal == GNone && dow.Obj == null && wGoalKind != GNone && wGoal != null)
                {
                    dA.AiBehaviorObject = wObj ?? wGoal;
                    if (wGoalKind == GGoBesiege || wGoalKind == GBesiegeCamp) dL.SetMoveBesiegeSettlement(wGoal, dL.NavigationCapability);
                    else dL.Ai.RethinkAtNextHourlyTick = true;
                }
            }
            catch (Exception e) { Stumble("Merge.Goal", dA, e); }
            // 6. oboz: wodz obozu od nowa (szturm zaczyna tylko on - MobilePartyAi.GetBesiegeBehavior), dowodzacy oblega
            bool campLead = true;
            if (camp != null)
            {
                try
                {
                    if (campTarget != null && dL.DefaultBehavior != AiBehavior.BesiegeSettlement && dL.DefaultBehavior != AiBehavior.AssaultSettlement)
                        dL.SetMoveBesiegeSettlement(campTarget, dL.NavigationCapability);
                    FixCampLeader(camp);
                }
                catch (Exception e) { Stumble("Merge.Camp", dA, e); }
                campLead = camp.LeaderParty == dL;
            }
            // 7. kontrola
            int inArmy = 0, inCamp = 0;
            for (int i = 0; i < _move.Count; i++) { var p = _move[i]; if (p.Army == dA) { inArmy++; if (camp != null && p.BesiegerCamp == camp) inCamp++; } }
            if (leaderIn && wL.Army == dA) { inArmy++; if (camp != null && wL.BesiegerCamp == camp) inCamp++; }
            bool ok = inArmy == moved && dL.Army == dA && dA.LeaderParty == dL;
            if (camp != null) ok = ok && dL.BesiegerCamp == camp && inCamp >= attachedCamp && campLead;
            check = (ok ? "OK" : "BLAD") + " (przeniesione " + inArmy + "/" + (_move.Count + 1) + ", doczepione od razu " + attached + ", zostaly poza " + left
                    + (camp != null ? ", w obozie " + inCamp + "/" + attachedCamp + " doczepionych, wodz obozu " + Nm(camp.LeaderParty) : "") + (leaderIn ? "" : ", wodz NIE dolaczyl") + ")";
            _move.Clear(); _wasCamp.Clear();
            return ok;
        }

        /// <summary>Doczepienie od razu (jak Army.Tick gry): ta sama osada (albo obie poza); druzyna, ktora byla w obozie - od razu; inaczej odleglosc^2 &lt; prog
        /// gry MaximumAllowedLandDistanceForEncounteringMobilePartyInArmy (gra porownuje LengthSquared). Dalej druzyna dojezdza sama.</summary>
        private static bool AttachNow(MobileParty p, MobileParty lead, bool wasInCamp, float near)
        {
            if (p.AttachedTo != null || p.CurrentSettlement != lead.CurrentSettlement || p.IsCurrentlyAtSea != lead.IsCurrentlyAtSea) return false;
            if (wasInCamp) return true;
            return p.GetPosition2D.DistanceSquared(lead.GetPosition2D) < near;
        }

        private static void Tell(Kingdom k, Info dow, Info wch)
        {
            try
            {
                if (Clan.PlayerClan == null || Clan.PlayerClan.Kingdom != k) return;
                string d = dow.H.Name.ToString(), w = wch.H.Name.ToString();
                string text;
                if (wch.Ex && wch.Rank < dow.Rank)
                    text = w + " is " + ExEnglish(wch) + " - " + d + " takes command, and " + w + "'s host joins " + d + "'s army.";
                else if (dow.Rank == 0)
                    text = w + "'s army joins the host of " + (dow.H.IsFemale ? "Queen " : "King ") + d + ".";
                else
                    text = w + "'s army joins " + d + "'s host.";
                InformationManager.DisplayMessage(new InformationMessage(text, Color.FromUint(0xFF9ACD65u)));
            }
            catch { }
        }

        private static string ExEnglish(Info x)
        {
            if (x.Why == null) return "spent";
            if (x.Why.StartsWith("W1", StringComparison.Ordinal) || x.Why.StartsWith("W2", StringComparison.Ordinal)) return "wounded";
            if (x.Why.StartsWith("W3", StringComparison.Ordinal)) return "commanding a host about to break up";
            if (x.Why.StartsWith("W4", StringComparison.Ordinal)) return "commanding a starving host";
            return "commanding a host with broken morale";
        }

        // ------------------------------------------------------------ wladca-czlonek cudzej armii (postfiks modelu spotkan)
        private static int _leadSwaps;
        internal static int LeadSwaps { get { return _leadSwaps; } }

        /// <summary>Wladca AI, ktory jest CZLONKIEM cudzej armii AI (tylko po scaleniu 604 - gra sama nigdy nie wzywa wladcy, CanLordCreateArmy),
        /// oddaje dowodzenie zdarzenia wodzowi tej armii, gdy ten jest po tej samej stronie. Gracz i jego armia bez zmian.</summary>
        internal static Hero ArmyLeaderInstead(Hero h, Func<MobileParty, bool> onSide)
        {
            if (h == null || !h.IsKingdomLeader || h == Hero.MainHero) return null;
            var p = h.PartyBelongedTo;
            if (p == null || p.IsMainParty) return null;
            var ar = p.Army;
            if (ar == null) return null;
            var al = ar.LeaderParty;
            if (al == null || al == p || al.IsMainParty || al.LeaderHero == null || al.LeaderHero == Hero.MainHero) return null;
            if (!onSide(al)) return null;
            _leadSwaps++;
            return al.LeaderHero;
        }

        // ------------------------------------------------------------ linia doby
        internal static void Daily()
        {
            try
            {
                var s = Settings.Current;
                if (s == null) return;
                int day = (int)CampaignTime.Now.ToDays;
                var sb = new StringBuilder(256);
                sb.Append("Laczenie armii (604): dzien ").Append(day).Append(" | klucz ").Append(s.ArmiesMergeUnderKing ? "TAK" : "NIE")
                  .Append(" | armii krolestw ").Append(_dArmiesStart < 0 ? "?" : _dArmiesStart.ToString(Inv)).Append(" -> ").Append(CountArmies())
                  .Append(" | par blisko ").Append(_pairsDay.Count).Append(" (para-godzin ").Append(_dPairH).Append(", w jednym obozie ").Append(_dCamp)
                  .Append(", odmowy z pamieci 6 h ").Append(_dQuiet).Append(')');
                if (!s.ArmiesMergeUnderKing) sb.Append(" | bez laczenia (klucz NIE), par ").Append(_dOffPairs);
                sb.Append(" | polaczone ").Append(_dMerged).Append(" (pod wladca ").Append(_dUnderRuler).Append(", druzyn przeniesionych ").Append(_dParties)
                  .Append(", zmiana dowodcy po wyczerpaniu ").Append(_dHandover);
                if (_dExWhy.Count > 0) { sb.Append(':'); foreach (var kv in _dExWhy) sb.Append(' ').Append(kv.Key).Append(" x").Append(kv.Value).Append(';'); }
                sb.Append(") | odmowy:");
                if (_dNo.Count == 0) sb.Append(" 0");
                else foreach (var kv in _dNo) sb.Append(' ').Append(kv.Key).Append(' ').Append(kv.Value).Append(';');
                sb.Append(" | dokup spojnosci ").Append(_dBoost).Append(" razy, wplyw ").Append(F1(_dBoostInf))
                  .Append(" | zwrot wplywu za wejscie ").Append(F1(_dRefund))
                  .Append(" | wladca-czlonek oddal dowodzenie zdarzenia (od startu) ").Append(_leadSwaps)
                  .Append(" | potkniecia ").Append(_dErr).Append('.');
                Log.Info(sb.ToString());
            }
            catch (Exception e) { Stumble("Daily", null, e); }
            finally { ResetDay(); }
        }
    }

    /// <summary>604 (recenzja): wladca-czlonek cudzej armii nie jest wodzem obozu oblezenia (szturm zaczyna tylko wodz obozu).</summary>
    [HarmonyPatch(typeof(DefaultEncounterModel), "GetLeaderOfSiegeEvent")]
    internal static class ArmyMerge604SiegeLeaderPatch
    {
        private static int _err;
        [HarmonyPriority(Priority.Low)]
        private static void Postfix(SiegeEvent siegeEvent, BattleSideEnum side, ref Hero __result)
        {
            try
            {
                if (__result == null || !__result.IsKingdomLeader || siegeEvent == null) return;
                var camp = siegeEvent.BesiegerCamp;
                var town = siegeEvent.BesiegedSettlement;
                var h = side == BattleSideEnum.Attacker
                    ? ArmyMerge604.ArmyLeaderInstead(__result, al => camp != null && al.BesiegerCamp == camp)
                    : ArmyMerge604.ArmyLeaderInstead(__result, al => town != null && al.CurrentSettlement == town);
                if (h != null) __result = h;
            }
            catch (Exception e) { if (++_err <= 3) Log.Error("ArmyMerge604SiegeLeaderPatch", e); }
        }
    }

    /// <summary>604 (recenzja): wladca-czlonek cudzej armii nie jest dowodca strony bitwy - dowodzi wodz jego armii (Tywin).</summary>
    [HarmonyPatch(typeof(DefaultEncounterModel), "GetLeaderOfMapEvent")]
    internal static class ArmyMerge604MapEventLeaderPatch
    {
        private static int _err;
        [HarmonyPriority(Priority.Low)]
        private static void Postfix(MapEvent mapEvent, BattleSideEnum side, ref Hero __result)
        {
            try
            {
                if (__result == null || !__result.IsKingdomLeader || mapEvent == null) return;
                var ms = mapEvent.GetMapEventSide(side);
                var h = ArmyMerge604.ArmyLeaderInstead(__result, al => al.Party != null && al.Party.MapEventSide == ms);
                if (h != null) __result = h;
            }
            catch (Exception e) { if (++_err <= 3) Log.Error("ArmyMerge604MapEventLeaderPatch", e); }
        }
    }
}
