using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Map;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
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
    /// (Army.OnAddPartyInternal: -CalculatePartyInfluenceCost) - zwracamy go (migawka Clan._influence, wzor KingInTheNorth.Fold332), bo te druzyny
    /// juz zaplacily wezwanie.
    ///
    /// PRZEGLAD co godzine (watek glowny, po ArmyRestDay): pary armii AI jednego krolestwa (n armii na krolestwo ok. 1-5, pary O(n^2)).
    ///   BRAMKA (wszystko naraz): bez gracza (MainParty w armii albo wodzem - gracz dolacza sam, jak dotad), bez Innych, bez bitwy (MapEvent wodza, osady
    ///   oblezenia), bez szturmu (ShortTermBehavior AssaultSettlement), bez morza, bez ucieczki (IsFleeing - gra / 590-593), bez poscigu (EngageParty);
    ///   blisko: ten sam oboz oblezenia albo ta sama oblezona osada (obroncy), inaczej odleglosc wodzow <= 2 x GatheringPositionMaxDistanceToTheSettlement
    ///   (0.4 sredniej odleglosci miast - gra uznaje 0.2 za "dojechal na zbiorke", Army.cs :373); armia w obozie oblezenia albo w oblezonej osadzie laczy sie
    ///   TYLKO z armia z tego samego obozu / osady (POPRAWKA projektu: wodz spoza obozu odpialby druzyny z obozu - SetAttachedToInternal zdejmuje BesiegerCamp,
    ///   oboz bez druzyn = koniec oblezenia, BesiegerCamp.RemoveSiegePartyInternal); cele zgodne: brak celu z kazdym, oblega/idzie oblegac ta sama osade,
    ///   broni tej samej, rabuje te sama; reszta NIE (kazda armia ma swoj front - 334e).
    ///   WYCZERPANIE wodza (progi wylacznie z gry i moda): W1 HP <= AiWoundedRestHp (20 = prog rannego gry, E3 500-b), W2 rana Grave w lozu (HeroWounds),
    ///   W3 spojnosc armii < 50 (gra: od 50 ThinkAboutCohesionBoost, < 30 rozpad), W4 ponad polowa druzyn glodna (gra: ApplyByFoodProblem),
    ///   W5 morale armii <= 25 (gra: prog "low morale" w modelu spojnosci). Dlug snu tylko w linii (armie stojace razem spia w tym samym obozie).
    ///   DOWODZI: niewyczerpany przed wyczerpanym, potem ranga (R0 wladca, R1 marszalek BK rodu panujacego, R2 glowa rodu, R3 lord), Clan.Tier,
    ///   sila wlasnej armii, Leadership + Tactics, StringId. Wyczerpany krol zostaje czlonkiem armii (chroni go armia i gwardia 594/335), dowodztwo nie
    ///   wraca w trakcie (bez wahadla) - po rozpadzie armii krol zaklada swoja zwykla droga.
    ///   ZASADA SPOJNOSCI: spojnosc po scaleniu = srednia wazona DRUZYNAMI (nA*CA + nB*CB)/(nA+nB) - gra liczy spojnosc na druzyne: spadek -0.25 za druzyne AI
    ///   (CalculateCohesionChangeInternal), cena dokupu = suma CalculatePartyInfluenceCost po druzynach, a model gry CalculateNewCohesion laczy spojnosc
    ///   wlasnie srednia po liczbie druzyn. Wymagane minimum = max(50, 30 + |spadek po scaleniu| x doby do celu) (50 - prog dokupu gry, 30 - prog rozpadu;
    ///   w oblezeniu doby = 0, bo gra nie rozwiazuje armii w oblezeniu). Brak -> dowodca dokupuje roznice metoda gry BoostCohesionWithInfluence za wplyw
    ///   wyliczony modelem gry (CalculateTotalInfluenceCost), gdy rod ma wplyw (szacunek z gory x1.25); inaczej NIE - armia o niskiej spojnosci nie
    ///   wchlania i nie jest wchlaniana (rozpadnie sie wedlug gry, wolne druzyny dolacza pojedynczo za zwykly koszt wezwania).
    ///   Spadek po scaleniu: d_M = d_dow x (2.375 + 0.25 x (attM - 1)) / (2.375 + 0.25 x (att_dow - 1)) - skala z rzeczywistego spadku armii dowodzacej
    ///   (zostaja czynniki AC, BK, SCA); 2.375 = baza 2 + 3 x 0.125 (czlony glodu/morale/malych druzyn przy zerze).
    ///   Najwyzej jedno scalenie na krolestwo na godzine.
    /// Log: linia przy kazdej decyzji pary blisko ("Laczenie armii (604): dzien D | ..."; odmowa tej samej pary z tym samym powodem raz na dobe) i linia doby.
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
        private const int MaxStumblesPerArmy = 5;

        private const int GNone = 0, GBesiegeCamp = 1, GGoBesiege = 2, GDefend = 3, GRaid = 4, GBusy = 5;

        private sealed class Info
        {
            public Army A; public MobileParty L; public Hero H;
            public int N, Att, Men, Rank, Tier, Goal;
            public float C, D, Str;
            public bool Ex; public string Why;
            public IMapPoint Obj; public Settlement GoalS;
            public void Clear() { A = null; L = null; H = null; Obj = null; GoalS = null; Why = null; Ex = false; N = Att = Men = Rank = Tier = Goal = 0; C = D = Str = 0f; }
        }

        private static readonly List<Army> _armies = new List<Army>();
        private static readonly List<MobileParty> _move = new List<MobileParty>();
        private static readonly Info _ia = new Info(), _ib = new Info();
        private static readonly HashSet<long> _pairsDay = new HashSet<long>();
        private static readonly HashSet<string> _toldDay = new HashSet<string>(StringComparer.Ordinal);
        private static readonly Dictionary<Army, int> _bad = new Dictionary<Army, int>();
        private static readonly SortedDictionary<string, int> _dNo = new SortedDictionary<string, int>(StringComparer.Ordinal);
        private static readonly SortedDictionary<string, int> _dExWhy = new SortedDictionary<string, int>(StringComparer.Ordinal);
        private static int _dPairH, _dCamp, _dMerged, _dUnderRuler, _dHandover, _dBoost, _dParties, _dErr, _dOffPairs;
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

        internal static void Reset()
        {
            _armies.Clear(); _move.Clear(); _pairsDay.Clear(); _toldDay.Clear(); _bad.Clear(); _marshal.Clear();
            _marshalDay = -1;
            ResetDay();
        }

        private static void ResetDay()
        {
            _dNo.Clear(); _dExWhy.Clear(); _pairsDay.Clear(); _toldDay.Clear(); _bad.Clear();
            _dPairH = _dCamp = _dMerged = _dUnderRuler = _dHandover = _dBoost = _dParties = _dErr = _dOffPairs = 0;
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

        // ------------------------------------------------------------ tick godzinowy (ArmouryBehavior, po ArmyRestDay.Hourly)
        internal static void Hourly()
        {
            try
            {
                var s = Settings.Current;
                if (s == null || Campaign.Current == null) return;
                int day = (int)CampaignTime.Now.ToDays;
                bool on = s.ArmiesMergeUnderKing;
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
                            try { merged = Pair(k, a, b, s, on, day); }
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

        // ------------------------------------------------------------ para
        private static bool Pair(Kingdom k, Army a, Army b, Settings s, bool on, int day)
        {
            if (a == b || !Eligible(a, k) || !Eligible(b, k)) return false;
            var la = a.LeaderParty; var lb = b.LeaderParty;
            // blisko
            var campA = la.BesiegerCamp; var campB = lb.BesiegerCamp;
            var inA = BesiegedIn(la); var inB = BesiegedIn(lb);
            bool sameCamp = campA != null && campA == campB;
            bool sameTown = inA != null && inA == inB;
            float dist = la.GetPosition2D.Distance(lb.GetPosition2D);
            if (!sameCamp && !sameTown)
            {
                float near;
                try { near = 2f * a.GatheringPositionMaxDistanceToTheSettlement; } catch { near = 0f; }
                if (near <= 0f || dist > near) return false;
            }
            long key = Key(la, lb);
            bool firstToday = _pairsDay.Add(key);
            _dPairH++;
            if (sameCamp) _dCamp++;
            if (!on) { if (firstToday) _dOffPairs++; return false; }

            string busy;
            if (Busy(a, out busy) || Busy(b, out busy)) { Refuse(day, la, lb, busy, null); return false; }
            // oboz / oblezona osada tylko razem (poprawka projektu)
            if ((campA != null || campB != null) && !sameCamp) { Refuse(day, la, lb, "oboz oblezenia - tylko armie z tego samego obozu", null); return false; }
            if ((inA != null || inB != null) && !sameTown) { Refuse(day, la, lb, "oblezona osada - tylko armie w tej samej osadzie", null); return false; }

            Fill(_ia, a, k, s); Fill(_ib, b, k, s);
            string goalWhy;
            if (!GoalsMatch(_ia, _ib, out goalWhy)) { Refuse(day, la, lb, goalWhy, null); return false; }

            // kto dowodzi
            bool aCommands = Better(_ia, _ib);
            var dow = aCommands ? _ia : _ib;
            var wch = aCommands ? _ib : _ia;
            string cmdWhy = CommandWhy(dow, wch);

            // spojnosc po scaleniu (srednia wazona druzynami)
            int nM = dow.N + wch.N;
            float cM = nM > 0 ? (dow.N * dow.C + wch.N * wch.C) / nM : dow.C;
            int attM = dow.Att + wch.Att;
            float dM = dow.D;
            if (dow.D < 0f) dM = dow.D * (BaseDrop + 0.25f * (attM - 1)) / (BaseDrop + 0.25f * Math.Max(0, dow.Att - 1));
            // doby do celu
            Settlement target = dow.GoalS ?? wch.GoalS;
            float T = 0f; string tWhy;
            if (sameCamp || sameTown) tWhy = "oblezenie (gra nie rozwiazuje armii)";
            else if (target == null) tWhy = "brak celu";
            else
            {
                float road = RoadTo(dow.L, target);
                float spd = Math.Min(SpeedOf(la), SpeedOf(lb));
                T = road / Math.Max(0.1f, spd * CampaignTime.HoursInDay);
                tWhy = Nm(target) + " " + F1(road) + " jedn.";
            }
            float need = SafeCohesion;
            if (dM < 0f) need = Math.Max(need, DisbandCohesion + (-dM) * T);
            float reserve = dM < 0f ? (cM - DisbandCohesion) / (-dM) : 9999f;

            var clan = dow.H.Clan;
            float infl = clan != null ? clan.Influence : 0f;
            float boost = 0f; int estCost = 0;
            string decision = null, why = null;
            if (need > 100f) { why = "do celu za daleko: wymagana spojnosc " + F1(need) + " > 100"; }
            else if (cM >= need) { decision = "polacz"; why = "spojnosc po scaleniu " + F1(cM) + " >= " + F1(need); }
            else
            {
                boost = need - cM;
                estCost = EstimateCost(dow.L, a, b, boost);
                if (clan != null && infl >= estCost) { decision = "polacz z dokupem"; why = "spojnosc po scaleniu " + F1(cM) + " < " + F1(need) + ", dokup " + F1(boost) + " za ok. " + estCost + " wplywu (rod ma " + F1(infl) + ")"; }
                else why = "spojnosc po scaleniu " + F1(cM) + " < " + F1(need) + ", brak wplywu na dokup " + F1(boost) + " (ok. " + estCost + ", rod ma " + F1(infl) + ")";
            }

            Settlement where = sameCamp ? (campA.SiegeEvent != null ? campA.SiegeEvent.BesiegedSettlement : null) : sameTown ? inA : null;
            string head = Head(day, k, _ia, _ib, dist, where, dow, cmdWhy, cM, nM, dM, T, tWhy, reserve);
            if (decision == null)
            {
                Refuse(day, la, lb, why.StartsWith("do celu", StringComparison.Ordinal) ? "do celu za daleko" : "spojnosc po scaleniu ponizej progu", head + " | DECYZJA nie | powod: " + why + ".");
                return false;
            }

            // scalenie
            float refund; float paid; string check;
            bool ok = Merge(dow, wch, sameCamp, boost, out refund, out paid, out check);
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
                     + " | kontrola " + check + ".");
            Tell(k, dow, wch);
            return true;
        }

        private static int SafeCount(Army a) { try { return a.Parties.Count; } catch { return -1; } }

        private static void Refuse(int day, MobileParty la, MobileParty lb, string reason, string line)
        {
            string tag = la.StringId + "|" + lb.StringId + "|" + reason;
            if (!_toldDay.Add(tag)) return;   // ta sama para z tym samym powodem - raz na dobe (licznik i linia)
            Bump(_dNo, reason);
            if (line != null) Log.Info(line);
        }

        // ------------------------------------------------------------ stan armii
        private static void Fill(Info x, Army a, Kingdom k, Settings s)
        {
            x.Clear();
            x.A = a; x.L = a.LeaderParty; x.H = x.L.LeaderHero;
            x.N = a.Parties.Count; x.Att = a.LeaderPartyAndAttachedPartiesCount;
            int men = 0, starving = 0; float mor = 0f;
            var ps = a.Parties;
            for (int i = 0; i < ps.Count; i++)
            {
                var p = ps[i];
                if (p == null || p.Party == null) continue;
                men += p.Party.MemberRoster != null ? p.Party.MemberRoster.TotalManCount : 0;
                if (p.Party.IsStarving) starving++;
                mor += p.Morale;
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
            // cel
            var l = x.L;
            x.Obj = a.AiBehaviorObject;
            if (l.BesiegerCamp != null && l.BesiegerCamp.SiegeEvent != null) { x.Goal = GBesiegeCamp; x.GoalS = l.BesiegerCamp.SiegeEvent.BesiegedSettlement; }
            else if (BesiegedIn(l) != null) { x.Goal = GDefend; x.GoalS = l.CurrentSettlement; }
            else if (l.DefaultBehavior == AiBehavior.BesiegeSettlement) { x.Goal = GGoBesiege; x.GoalS = l.TargetSettlement; }
            else if (l.DefaultBehavior == AiBehavior.DefendSettlement) { x.Goal = GDefend; x.GoalS = l.TargetSettlement; }
            else if (l.DefaultBehavior == AiBehavior.RaidSettlement) { x.Goal = GRaid; x.GoalS = l.TargetSettlement; }
            else x.Goal = GNone;
            if (x.Goal != GNone && x.GoalS == null) x.Goal = GBusy;
        }

        private static string GoalText(Info x)
        {
            switch (x.Goal)
            {
                case GBesiegeCamp: return "oblega " + Nm(x.GoalS);
                case GGoBesiege: return "idzie oblegac " + Nm(x.GoalS);
                case GDefend: return "broni " + Nm(x.GoalS);
                case GRaid: return "rabuje " + Nm(x.GoalS);
                case GBusy: return "zajeta";
                default: return "brak celu (" + x.L.DefaultBehavior + ")";
            }
        }

        private static bool GoalsMatch(Info a, Info b, out string why)
        {
            why = null;
            if (a.Goal == GBusy || b.Goal == GBusy) { why = "cel nieznany"; return false; }
            if (a.Goal == GNone || b.Goal == GNone) return true;
            bool siegeA = a.Goal == GBesiegeCamp || a.Goal == GGoBesiege;
            bool siegeB = b.Goal == GBesiegeCamp || b.Goal == GGoBesiege;
            if (siegeA && siegeB) { if (a.GoalS == b.GoalS) return true; why = "oblegaja rozne osady"; return false; }
            if (a.Goal == b.Goal && a.GoalS == b.GoalS) return true;
            why = "rozne cele (" + GoalText(a) + " / " + GoalText(b) + ")";
            return false;
        }

        private static float Skills(Hero h)
        {
            try { return h.GetSkillValue(TaleWorlds.Core.DefaultSkills.Leadership) + h.GetSkillValue(TaleWorlds.Core.DefaultSkills.Tactics); } catch { return 0f; }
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

        private static string Head(int day, Kingdom k, Info a, Info b, float dist, Settlement where, Info dow, string cmdWhy, float cM, int nM, float dM, float T, string tWhy, float reserve)
        {
            var sb = new StringBuilder(512);
            sb.Append("Laczenie armii (604): dzien ").Append(day).Append(" | ").Append(k.Name).Append(" | A: ");
            Side(sb, a); sb.Append(" | B: "); Side(sb, b);
            sb.Append(" | odleglosc ").Append(F1(dist)).Append(where != null ? " (ten sam oboz/osada " + Nm(where) + ")" : "");
            sb.Append(" | cele: ").Append(GoalText(a)).Append(" / ").Append(GoalText(b));
            sb.Append(" | dowodzi ").Append(Nm(dow.L)).Append(" (").Append(cmdWhy).Append(')');
            sb.Append(" | spojnosc po (").Append(a.N).Append(" x ").Append(F1(a.C)).Append(" + ").Append(b.N).Append(" x ").Append(F1(b.C)).Append(")/").Append(nM).Append(" = ").Append(F1(cM));
            sb.Append(" | zmiana po ~").Append(dM.ToString("0.##", Inv)).Append("/d, do celu ").Append(F1(T)).Append(" dob (").Append(tWhy).Append("), zapas do 30: ").Append(reserve >= 9999f ? "bez spadku" : F1(reserve) + " dob");
            return sb.ToString();
        }

        private static void Side(StringBuilder sb, Info x)
        {
            sb.Append(Nm(x.L)).Append(" (").Append(RankText(x.Rank)).Append(", druzyn ").Append(x.N).Append(", ludzi ").Append(x.Men)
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
        private static bool SetInfluenceRaw(Clan c, float v)
        {
            if (!_fInfTried) { _fInfTried = true; try { _fInf = AccessTools.Field(typeof(Clan), "_influence"); } catch { _fInf = null; } }
            if (_fInf == null || c == null) return false;
            try { _fInf.SetValue(c, v); return true; } catch { return false; }
        }

        // ------------------------------------------------------------ scalenie
        private static bool Merge(Info dow, Info wch, bool sameCamp, float boost, out float refund, out float paid, out string check)
        {
            refund = 0f; paid = 0f;
            var dA = dow.A; var wA = wch.A;
            var dL = dow.L; var wL = wch.L;
            var clan = dow.H.Clan;
            float inf0 = clan != null ? clan.Influence : 0f;
            float cM = (dow.N * dow.C + wch.N * wch.C) / Math.Max(1, dow.N + wch.N);
            var camp = sameCamp ? dL.BesiegerCamp : null;
            IMapPoint wObj = wA.AiBehaviorObject;
            Settlement wGoal = wch.GoalS; int wGoalKind = wch.Goal;
            float near = 1.5f;
            try { near = Campaign.Current.Models.EncounterModel.MaximumAllowedLandDistanceForEncounteringMobilePartyInArmy; } catch { }
            // 1. czlonkowie (bez wodza) - od razu do armii dowodzacej
            _move.Clear();
            var ps = wA.Parties;
            for (int i = 0; i < ps.Count; i++) { var p = ps[i]; if (p != null && p != wL) _move.Add(p); }
            int moved = 0, attached = 0, left = 0;
            for (int i = 0; i < _move.Count; i++)
            {
                var p = _move[i];
                try
                {
                    if (!p.IsActive || p.MapEvent != null || p.IsMainParty || p.MapFaction != dL.MapFaction) { left++; continue; }
                    p.Army = dA;
                    moved++;
                    if (AttachNow(p, dL, sameCamp, near)) { dA.AddPartyToMergedParties(p); attached++; }
                }
                catch (Exception e) { left++; Stumble("Merge.Member", wA, e); }
            }
            // 2. armia wchlaniana (zostal sam wodz) - rozwiazana, wodz dolacza jako czlonek
            bool leaderIn = false;
            try
            {
                if (wL.Army == wA) DisbandArmyAction.ApplyByObjectiveFinished(wA);
                if (wL.IsActive && wL.Army == null && wL.MapEvent == null)
                {
                    wL.Army = dA; leaderIn = true; moved++;
                    if (AttachNow(wL, dL, sameCamp, near)) { dA.AddPartyToMergedParties(wL); attached++; }
                }
            }
            catch (Exception e) { Stumble("Merge.Leader", wA, e); }
            // 3. zwrot kosztu wejscia (druzyny juz zaplacily wezwanie)
            if (clan != null)
            {
                float now = clan.Influence;
                refund = inf0 - now;
                if (refund != 0f && !SetInfluenceRaw(clan, inf0)) { try { ChangeClanInfluenceAction.Apply(clan, refund); } catch { } }
            }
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
            // 5. cel: dowodzacy zachowuje swoj; bez celu - przejmuje cel wchlonietej
            try
            {
                if (dow.Goal == GNone && wGoalKind != GNone && wGoal != null)
                {
                    dA.AiBehaviorObject = wObj ?? wGoal;
                    if (wGoalKind == GGoBesiege || wGoalKind == GBesiegeCamp) dL.SetMoveBesiegeSettlement(wGoal, dL.NavigationCapability);
                    else dL.Ai.RethinkAtNextHourlyTick = true;
                }
            }
            catch (Exception e) { Stumble("Merge.Goal", dA, e); }
            // 6. kontrola
            int inArmy = 0, inCamp = 0;
            for (int i = 0; i < _move.Count; i++) { var p = _move[i]; if (p.Army == dA) { inArmy++; if (camp != null && p.BesiegerCamp == camp) inCamp++; } }
            if (leaderIn && wL.Army == dA) { inArmy++; if (camp != null && wL.BesiegerCamp == camp) inCamp++; }
            bool ok = inArmy == moved && dL.Army == dA && dA.LeaderParty == dL;
            if (camp != null) ok = ok && dL.BesiegerCamp == camp && inCamp == inArmy;
            check = (ok ? "OK" : "BLAD") + " (przeniesione " + inArmy + "/" + (_move.Count + 1) + ", doczepione od razu " + attached + ", zostaly poza " + left
                    + (camp != null ? ", w obozie " + inCamp + "/" + inArmy : "") + (leaderIn ? "" : ", wodz NIE dolaczyl") + ")";
            _move.Clear();
            return ok;
        }

        /// <summary>Doczepienie od razu (jak Army.Tick gry): ta sama osada (albo obie poza), w obozie - ten sam oboz, w polu - odleglosc^2 &lt; prog gry
        /// MaximumAllowedLandDistanceForEncounteringMobilePartyInArmy (gra porownuje LengthSquared). Dalej druzyna dojezdza sama (RethinkAtNextHourlyTick).</summary>
        private static bool AttachNow(MobileParty p, MobileParty lead, bool sameCamp, float near)
        {
            if (p.AttachedTo != null || p.CurrentSettlement != lead.CurrentSettlement || p.IsCurrentlyAtSea != lead.IsCurrentlyAtSea) return false;
            if (sameCamp) return true;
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
                  .Append(" | par blisko ").Append(_pairsDay.Count).Append(" (para-godzin ").Append(_dPairH).Append(", w jednym obozie ").Append(_dCamp).Append(')');
                if (!s.ArmiesMergeUnderKing) sb.Append(" | bez laczenia (klucz NIE), par ").Append(_dOffPairs);
                sb.Append(" | polaczone ").Append(_dMerged).Append(" (pod wladca ").Append(_dUnderRuler).Append(", druzyn przeniesionych ").Append(_dParties)
                  .Append(", zmiana dowodcy po wyczerpaniu ").Append(_dHandover);
                if (_dExWhy.Count > 0) { sb.Append(':'); foreach (var kv in _dExWhy) sb.Append(' ').Append(kv.Key).Append(" x").Append(kv.Value).Append(';'); }
                sb.Append(") | odmowy:");
                if (_dNo.Count == 0) sb.Append(" 0");
                else foreach (var kv in _dNo) sb.Append(' ').Append(kv.Key).Append(' ').Append(kv.Value).Append(';');
                sb.Append(" | dokup spojnosci ").Append(_dBoost).Append(" razy, wplyw ").Append(F1(_dBoostInf))
                  .Append(" | zwrot wplywu za wejscie ").Append(F1(_dRefund)).Append(" | potkniecia ").Append(_dErr).Append('.');
                Log.Info(sb.ToString());
            }
            catch (Exception e) { Stumble("Daily", null, e); }
            finally { ResetDay(); }
        }
    }
}
