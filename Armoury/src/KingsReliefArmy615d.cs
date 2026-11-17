using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Threading;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 615d ARMIA KROLA Z DRUZYN ODSIECZY (Jeff 17.11 "tak rob wszystkie 5" po raporcie o pojmaniu Stannisa; zasady Jeffa: "krol chroniony za wszelka cene,
    /// krolowie nie jezdza sami"; "AI te same zasady co gracz"). Klucz KingsReliefArmy.
    /// Przyczyna (log Jeffa Armoury-2026-11-17_00-45-46, sledztwo wf_aae0caa9): Smocza Skala miala 0 armii - 41 druzyn szlo na odsiecz Hull pojedynczo, a
    /// Stannis (204 ludzi) sam (223, LordEscort "odsiecz osady krolestwa (OB5)"). Opcja armii wladcy OB5 (BesiegedRelief, BesiegedReliefKingsArmy) nie
    /// zadzialala: "opcje armii wladcy 0 (wladca bez druzyn do wezwania 2)" - liste do wezwania daje model armii SCA (StrategicArmyManagementModel.
    /// CanLordCreateArmy :17-40): odcina wodza i czlonkow na przerwie po armii (StrategicAiState.IsArmyCreationOnCooldown - 0.75 doby po rozwiazaniu armii,
    /// 2 doby po zniszczeniu druzyny), niewypoczetych (IsRecoveredEnoughToLead: zdrowych >= 22 i sila >= 80; ToJoin: >= 10 i >= 35; swiezo odrodzona slaba
    /// druzyna), wymaga >= 2 czlonkow i sily >= 260; a SCA OnArmyCreated rozwiazuje kazda armie wodza na przerwie albo niewypoczetego.
    ///
    /// REGULA (co godzine, watek glowny; kazde krolestwo - takze krolestwo gracza; druzyna gracza i rod gracza nigdy nie sa ruszane):
    ///  - Twierdza krolestwa oblegana przez wroga (nie Innych) - druzyny ODSIECZY: druzyny lordow krolestwa z DefaultBehavior DefendSettlement tej osady
    ///    (cel OB5 / 223 / gry) w zasiegu ok. doby (droga w linii prostej / srednia predkosc lorda gry x 24 h - ta sama miara co OB5 326c-D InTime),
    ///    wolne (poza armia, bitwa, oblezeniem, morzem; nie Inni, nie prolog, nie Straz; ArmsFirst.ArmyOut - niegotowe i ranni 500-b - poza; jedzenie
    ///    ponad MinimumNeededFoodInDaysToCallToArmy gry - warunek wezwania gry).
    ///  - ARMIA DLA TEJ OSADY JUZ JEST (armia OB5 / Army.Gather z ta osada / wodz z DefendSettlement tej osady / AiBehaviorObject = osada; nie armia gracza):
    ///    druzyny odsieczy (i wolny krol obecny) DOLACZAJA do niej (MobileParty.Army = armia - droga gry jak Army.Gather). Bez drugiej armii.
    ///  - INACZEJ, gdy druzyn odsieczy (z krolem, jesli jedzie na te odsiecz) jest co najmniej 2: WODZ = krol, gdy obecny (wolny; jedzie na te odsiecz albo
    ///    stoi w dobie drogi od osady; najwyzej 2 doby), inaczej najwyzsza ranga wsrod druzyn odsieczy (rangi 596/597: LordEscort.RankOf - 1 wladca/nastepca,
    ///    2 glowa rodu z lennem, 3 znany lord, 4 lord; potem Clan.Tier, potem sila druzyny); nie najemnik, nie gracz. Kingdom.CreateArmy(wodz, osada, Defender,
    ///    druzyny) - ta sama droga gry co armia OB5 (zbiorka przy osadzie wybranej przez gre, potem OB5 / 326c / 592 / 604 jak dla kazdej armii obronnej).
    ///    WYJATEK OD SITA SCA (obrona wlasnej twierdzy): przerwa po armii, "niewypoczete" i prog 260 nie odcinaja; na czas zalozenia prefiks SCA
    ///    StrategicCampaignAI145Behavior.OnArmyCreated przepuszcza te armie (inaczej rozwiazalby ja od razu). BK CreateArmyPatch zostaje (wladca zawsze
    ///    przechodzi; odmowa BK dla innego wodza - nastepny w kolejnosci, najwyzej 3 proby).
    ///  - WPLYW: koszt gry (Army.OnAddPartyInternal: -CalculatePartyInfluenceCost wodza za kazda druzyne). Gdy rod wodza nie ma wplywu na szacunek x1.25
    ///    (losowy czynnik kosztu gry 0.75-1.25, jak 604), placi SKARBIEC KROLESTWA (KingdomBudgetWallet): pobrany wplyw wraca rodowi, skarbiec placi
    ///    zlotem po kursie gry DiplomacyModel.DenarsToInfluence (0.002 -> 500 zl za 1 wplywu). Ani rod, ani skarbiec - bez armii (jak gracz bez wplywu).
    ///  - KROL NIE JEDZIE SAM (223, LordEscort - "odsiecz osady krolestwa (OB5)"): wladca AI nie bierze samotnej odsieczy oblezonej twierdzy, gdy w dobie
    ///    drogi od niej nie ma innej wolnej druzyny odsieczy ani armii dla tej osady (migawka tej godziny, KingAlone) - idzie droga 223 (eskorta silniejszego,
    ///    twierdza); gdy towarzysze sa - jedzie, a ta regula zbiera ich pod nim w armie (albo dolacza do armii, ktora juz idzie).
    ///  - Odmowa (brak wplywu i skarbca, BK, armia rozwiazana od razu) - ta osada bez prob przez 6 h.
    /// Linie: "Armia krola z odsieczy (615d): start ...", przy kazdej armii / dolaczeniu (do 20 na dobe) i doba "Armia krola z odsieczy (615d): doba D ...".
    /// W liniach powod, czemu SCA nie dalby druzyn (przerwa, niewypoczete, prog 2 druzyn / 260) - tylko odczyt metod SCA (refleksja), watek glowny.
    /// Zapis: brak (decyzja bezstanowa - po zalozeniu zostaje armia gry).
    /// </summary>
    internal static class KingsReliefArmy615d
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private const string Tag = "Armia krola z odsieczy (615d): ";
        private const float ReachDays = 1f;          // "w zasiegu ok. doby" (Jeff) - miara OB5 326c-D
        private const float KingReachDays = 2f;      // krol jadacy na te odsiecz - najwyzej 2 doby od osady
        private const float CostMargin = 1.25f;      // losowy czynnik CalculatePartyInfluenceCost (jak 604)
        private const double QuietHours = 6.0;
        private const float ScaFloor = 260f;         // SCA StrategicArmyManagementModel.CanLordCreateArmy - tylko do linii
        private const int MaxLeaderTries = 3;
        private const int MaxLinesDay = 20;

        private static Harmony _h;
        private static string _hSca = "-";
        private static bool _creating;                // watek glowny: w toku Kingdom.CreateArmy tej reguly
        private static bool _scaTried;
        private static MethodInfo _mCool, _mLead, _mJoin;
        private static volatile HashSet<Settlement> _alone = new HashSet<Settlement>();   // oblezone osady bez towarzystwa dla krola (migawka godziny)
        private static readonly Dictionary<Settlement, double> _quiet = new Dictionary<Settlement, double>();
        private static readonly List<MobileParty> _cand = new List<MobileParty>();
        private static readonly List<MobileParty> _join = new List<MobileParty>();
        private static readonly SortedDictionary<string, int> _dNo = new SortedDictionary<string, int>(StringComparer.Ordinal);
        private static readonly List<string> _dEx = new List<string>();
        private static int _dArmies, _dKingLed, _dOtherLed, _dCalled, _dJoined, _dJoinedKing, _dTreasury, _dLines, _dScaCool, _dScaTired, _dScaFloor, _dScaEval, _dSolo, _dStumbles, _stumbles;
        private static long _dGold;
        private static float _dStr;
        private static readonly object _soloLock = new object();
        private static readonly HashSet<string> _dSoloNames = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> _err = new HashSet<string>();

        private static Settings S { get { return Settings.Current; } }
        internal static bool On { get { var s = S; return s != null && s.KingsReliefArmy; } }
        private static int Today { get { return (int)CampaignTime.Now.ToDays; } }

        internal static void Reset()
        {
            _alone = new HashSet<Settlement>();
            _quiet.Clear(); _cand.Clear(); _join.Clear();
            _creating = false;
            ResetDay();
            _stumbles = 0;
        }

        private static void ResetDay()
        {
            _dNo.Clear(); _dEx.Clear();
            _dArmies = _dKingLed = _dOtherLed = _dCalled = _dJoined = _dJoinedKing = _dTreasury = _dLines = _dScaCool = _dScaTired = _dScaFloor = _dScaEval = _dStumbles = 0;
            _dGold = 0; _dStr = 0f;
            lock (_soloLock) { _dSolo = 0; _dSoloNames.Clear(); }
        }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++; _dStumbles++;
            try { if (_err.Add(where)) Log.Error("KingsReliefArmy615d." + where, e); } catch { }
        }

        private static string Nm(Settlement st) { try { return st != null && st.Name != null ? st.Name.ToString() : "?"; } catch { return "?"; } }
        private static string Nm(IFaction f) { try { return f != null && f.Name != null ? f.Name.ToString() : "-"; } catch { return "-"; } }
        private static string Nm(Hero h) { try { return h != null && h.Name != null ? h.Name.ToString() : "-"; } catch { return "-"; } }
        private static string Nm(MobileParty p) { return p != null ? Nm(p.LeaderHero) : "-"; }
        private static string F0(float v) { return v.ToString("0", Inv); }
        private static void No(string why) { int n; _dNo.TryGetValue(why, out n); _dNo[why] = n + 1; }

        // ------------------------------------------------------------ 223: krol nie jedzie sam
        /// <summary>223 (LordEscort, mysl partii): wladca AI bierze samotna odsiecz oblezonej twierdzy krolestwa, a w dobie drogi od niej nie ma innej wolnej
        /// druzyny odsieczy ani armii dla tej osady (migawka ostatniej godziny) - true (223 nie zostawia mu tej odsieczy). Tylko odczyt + licznik. Nie rzuca.</summary>
        internal static bool KingAlone(MobileParty party, Settlement st)
        {
            try
            {
                if (party == null || st == null || !On) return false;
                var h = party.LeaderHero;
                var k = party.MapFaction as Kingdom;
                if (h == null || k == null || !ReferenceEquals(k.Leader, h) || !ReferenceEquals(st.MapFaction, k)) return false;
                var set = _alone;
                if (set == null || !set.Contains(st)) return false;
                lock (_soloLock)
                {
                    _dSolo++;
                    if (_dSoloNames.Count < 8) _dSoloNames.Add(Nm(h) + " -> " + Nm(st));
                }
                return true;
            }
            catch { return false; }
        }

        // ------------------------------------------------------------ SCA (refleksja, tylko odczyt w liniach + prefiks rozwiazania)
        private static void EnsureSca()
        {
            if (_scaTried) return;
            _scaTried = true;
            try
            {
                var st = QuartermasterLaw.FindType("StrategicCampaignAI145.StrategicAiState");
                var hp = QuartermasterLaw.FindType("StrategicCampaignAI145.StrategicAiHelpers");
                if (st != null) _mCool = AccessTools.Method(st, "IsArmyCreationOnCooldown", new[] { typeof(Hero) });
                if (hp != null)
                {
                    _mLead = AccessTools.Method(hp, "IsRecoveredEnoughToLeadArmy", new[] { typeof(MobileParty) });
                    _mJoin = AccessTools.Method(hp, "IsRecoveredEnoughToJoinArmy", new[] { typeof(MobileParty) });
                }
            }
            catch (Exception e) { Stumble("EnsureSca", e); }
        }

        private static bool Call(MethodInfo m, object arg, bool dflt)
        {
            if (m == null) return dflt;
            try { var r = m.Invoke(null, new[] { arg }); return r is bool ? (bool)r : dflt; } catch { return dflt; }
        }

        /// <summary>Prefiks StrategicCampaignAI145Behavior.OnArmyCreated: armia tej reguly (w toku jej Kingdom.CreateArmy) nie jest rozwiazywana za przerwe
        /// / niewypoczetego wodza. Inne armie - SCA bez zmian.</summary>
        public static bool ScaCreatedPrefix() { return !_creating; }

        /// <summary>Powod, czemu SCA nie dalby druzyn: wodz (przerwa / niewypoczety), czlonkowie (przerwa / niewypoczete), zostaje (druzyn, sila) wobec
        /// progu 2 druzyn i 260. Tylko odczyt, watek glowny. Nie rzuca.</summary>
        private static string ScaWhy(MobileParty lead, List<MobileParty> mem)
        {
            try
            {
                EnsureSca();
                if (_mCool == null && _mLead == null) return "SCA nieobecny";
                bool lc = lead != null && Call(_mCool, lead.LeaderHero, false), lt = lead != null && !Call(_mLead, lead, true);
                int cool = 0, tired = 0, pass = 0;
                float sum = lead != null ? lead.Party.EstimatedStrength : 0f;
                for (int i = 0; i < mem.Count; i++)
                {
                    var p = mem[i];
                    if (Call(_mCool, p.LeaderHero, false)) { cool++; continue; }
                    if (!Call(_mJoin, p, true)) { tired++; continue; }
                    pass++; sum += p.Party.EstimatedStrength;
                }
                bool floor = pass < 2 || sum < ScaFloor;
                _dScaEval++;
                if (lc || cool > 0) _dScaCool++;
                if (lt || tired > 0) _dScaTired++;
                if (floor) _dScaFloor++;
                bool refuse = lc || lt || floor;
                return "SCA: wodz przerwa " + (lc ? "TAK" : "NIE") + ", niewypoczety " + (lt ? "TAK" : "NIE")
                       + ", czlonkow odcietych za przerwe " + cool + ", niewypoczete " + tired + ", zostaje " + pass + " (sila z wodzem " + F0(sum) + ")"
                       + (floor ? " - ponizej progu 2 druzyn / 260" : "") + " -> SCA " + (refuse ? "NIE dalby armii" : "dalby armie");
            }
            catch (Exception e) { Stumble("ScaWhy", e); return "SCA ?"; }
        }

        // ------------------------------------------------------------ przeglad co godzine
        private static float Days(MobileParty mp, Settlement st, float perDay)
        {
            try { return mp.GetPosition2D.Distance(st.GetPosition2D) / perDay; } catch { return 99f; }
        }

        private static bool Free(MobileParty mp, float minFood)
        {
            try
            {
                if (mp == null || !mp.IsActive || !mp.IsLordParty || mp.IsMainParty || mp.IsDisbanding) return false;
                if (mp.Army != null || mp.AttachedTo != null || mp.MapEvent != null || mp.BesiegedSettlement != null || mp.IsCurrentlyAtSea) return false;
                if (mp.CurrentSettlement != null && mp.CurrentSettlement.SiegeEvent != null) return false;
                var h = mp.LeaderHero;
                if (h == null || !h.IsAlive || h.IsPrisoner || h == Hero.MainHero) return false;
                var c = mp.ActualClan;
                if (c == null || c == Clan.PlayerClan) return false;
                if (Undead.Party(mp) || Prologue.Scripted(mp) || CrownGifts.IsWatchParty(mp) || ArmsFirst.ArmyOut(mp)) return false;
                if (mp.GetNumDaysForFoodToLast() <= minFood) return false;   // warunek wezwania gry
                return true;
            }
            catch { return false; }
        }

        private static bool CanLead(MobileParty mp, Kingdom k)
        {
            var c = mp.ActualClan;
            return c != null && !c.IsUnderMercenaryService && ReferenceEquals(c.Kingdom, k) && mp.LeaderHero != null && mp.LeaderHero != Hero.MainHero;
        }

        /// <summary>Armia krolestwa idaca na odsiecz tej osady (OB5, Army.Gather, wodz z DefendSettlement tej osady, AiBehaviorObject); nie armia gracza.</summary>
        private static Army ArmyFor(Kingdom k, Settlement st)
        {
            var arms = k.Armies;
            if (arms == null) return null;
            for (int i = 0; i < arms.Count; i++)
            {
                var a = arms[i];
                var lp = a != null ? a.LeaderParty : null;
                if (lp == null || !lp.IsActive || lp.IsMainParty || lp.LeaderHero == null) continue;
                if (MobileParty.MainParty != null && ReferenceEquals(MobileParty.MainParty.Army, a)) continue;
                if (lp.BesiegedSettlement != null || (lp.CurrentSettlement != null && lp.CurrentSettlement.SiegeEvent != null)) continue;   // wodz w oblezonej osadzie - druzyny nie dojada do niego
                var t = BesiegedRelief.ArmyFor(a) ?? ReliefStrike.GatherTarget(a);
                if (ReferenceEquals(t, st)) return a;
                if (lp.DefaultBehavior == AiBehavior.DefendSettlement && ReferenceEquals(lp.TargetSettlement, st)) return a;
                if (ReferenceEquals(a.AiBehaviorObject, st)) return a;
            }
            return null;
        }

        /// <summary>HourlyTick (watek glowny): przeglad oblezonych twierdz krolestw - dolaczenie do armii odsieczy albo nowa armia; migawka "krol bez
        /// towarzystwa". Nie rzuca.</summary>
        internal static void Hourly()
        {
            try
            {
                if (!On) { if (_alone.Count > 0) _alone = new HashSet<Settlement>(); return; }
                var camp = Campaign.Current;
                var mgr = camp != null ? camp.SiegeEventManager : null;
                if (mgr == null) return;
                float perDay = camp.EstimatedAverageLordPartySpeed * CampaignTime.HoursInDay;
                if (perDay <= 0f) return;
                var model = camp.Models.ArmyManagementCalculationModel;
                float minFood = model != null ? model.MinimumNeededFoodInDaysToCallToArmy : 0f;
                double now = Math.Floor(CampaignTime.Now.ToHours);
                var alone = new HashSet<Settlement>();
                var evs = new List<SiegeEvent>(mgr.SiegeEvents);
                for (int i = 0; i < evs.Count; i++)
                {
                    var ev = evs[i];
                    try
                    {
                        if (ev == null || ev.ReadyToBeRemoved) continue;
                        var st = ev.BesiegedSettlement;
                        if (st == null || !st.IsFortification || st.Town == null) continue;
                        var k = st.MapFaction as Kingdom;
                        if (k == null || k.IsEliminated) continue;
                        var bc = ev.BesiegerCamp;
                        var lead = bc != null ? bc.LeaderParty : null;
                        if (lead == null || bc.MapFaction == null || !bc.MapFaction.IsAtWarWith(k)) continue;
                        bool und;
                        try { und = Undead.Party(lead) || (st.OwnerClan != null && ClanIncomeBook.IsUndeadClan(st.OwnerClan)); } catch { und = false; }
                        if (und) continue;   // Inni - oblezeniami rzadzi CrashScribe (T2c)
                        float bes = 0f;
                        try { foreach (var pb in bc.GetInvolvedPartiesForEventType()) if (pb != null) bes += pb.EstimatedStrength; } catch { }
                        Eval(k, st, bes, Nm(bc.MapFaction), now, perDay, minFood, model, alone);
                    }
                    catch (Exception e) { Stumble("Hourly.siege", e); }
                }
                _alone = alone;
            }
            catch (Exception e) { Stumble("Hourly", e); }
        }

        private static void Eval(Kingdom k, Settlement st, float bes, string besName, double now, float perDay, float minFood,
                                 TaleWorlds.CampaignSystem.ComponentInterfaces.ArmyManagementCalculationModel model, HashSet<Settlement> alone)
        {
            _cand.Clear();
            // krol (wladca AI z wlasna druzyna, wolny)
            MobileParty kingP = null;
            var r = k.Leader;
            if (r != null && r != Hero.MainHero && r.IsAlive && !r.IsPrisoner)
            {
                var rp = r.PartyBelongedTo;
                if (rp != null && rp.LeaderHero == r && Free(rp, minFood) && CanLead(rp, k)) kingP = rp;
            }
            bool kingRel = false;
            var wpcs = k.WarPartyComponents;
            for (int i = 0; i < wpcs.Count; i++)
            {
                var mp = wpcs[i] != null ? wpcs[i].MobileParty : null;
                if (mp == null || mp.DefaultBehavior != AiBehavior.DefendSettlement || !ReferenceEquals(mp.TargetSettlement, st)) continue;
                if (ReferenceEquals(mp, kingP)) { kingRel = true; continue; }
                if (!Free(mp, minFood) || Days(mp, st, perDay) > ReachDays) continue;
                _cand.Add(mp);
            }
            float kd = kingP != null ? Days(kingP, st, perDay) : 99f;
            bool kingHere = kingP != null && kd <= KingReachDays && (kingRel || kd <= ReachDays);

            // armia dla tej osady juz jest - dolaczenie
            var ex = ArmyFor(k, st);
            if (ex != null)
            {
                _join.Clear();
                _join.AddRange(_cand);
                if (kingHere && !ReferenceEquals(ex.LeaderParty, kingP)) _join.Add(kingP);
                if (_join.Count > 0) Join(ex, st, k, bes, besName, model);
                return;
            }
            if (_cand.Count == 0) alone.Add(st);   // krol nie ma z kim jechac (223: KingAlone)
            int rel = _cand.Count + (kingRel ? 1 : 0);
            if (rel < 2) return;
            double q;
            if (_quiet.TryGetValue(st, out q)) { if (now < q) return; _quiet.Remove(st); }

            // wodz: krol obecny, inaczej najwyzsza ranga (596/597), Clan.Tier, sila
            var order = new List<MobileParty>(_cand.Count);
            for (int i = 0; i < _cand.Count; i++) if (CanLead(_cand[i], k)) order.Add(_cand[i]);
            order.Sort(delegate (MobileParty a, MobileParty b)
            {
                int ra = LordEscort.Rank615d(a.LeaderHero, a.ActualClan), rb = LordEscort.Rank615d(b.LeaderHero, b.ActualClan);
                if (ra != rb) return ra.CompareTo(rb);
                int ta = a.ActualClan != null ? a.ActualClan.Tier : 0, tb = b.ActualClan != null ? b.ActualClan.Tier : 0;
                if (ta != tb) return tb.CompareTo(ta);
                return b.Party.EstimatedStrength.CompareTo(a.Party.EstimatedStrength);
            });
            if (kingHere) order.Insert(0, kingP);
            if (order.Count == 0) { No("brak wodza (sami najemnicy)"); return; }
            string lastWhy = null;
            for (int t = 0; t < order.Count && t < MaxLeaderTries; t++)
            {
                var lp = order[t];
                var mem = new List<MobileParty>(_cand.Count + 1);
                for (int i = 0; i < _cand.Count; i++) if (!ReferenceEquals(_cand[i], lp)) mem.Add(_cand[i]);
                if (kingHere && !ReferenceEquals(lp, kingP) && kingRel) mem.Add(kingP);   // (krol zawsze pierwszy - tu tylko gdy jego proba padla)
                if (mem.Count < 1) { lastWhy = "brak czlonkow"; continue; }
                string why;
                if (Create(k, st, lp, mem, ReferenceEquals(lp, kingP), bes, besName, model, out why)) return;
                lastWhy = why;
                if (why == "brak wplywu i skarbca") break;   // nastepny wodz nie zmieni skarbca
            }
            No(lastWhy ?? "?");
            _quiet[st] = now + QuietHours;
        }

        /// <summary>Wplyw: true = placi rod wodza (koszt gry), false = skarbiec krolestwa. Szacunek x1.25. Gdy ani jedno - null w why.</summary>
        private static bool Funding(Kingdom k, MobileParty lp, List<MobileParty> mem, TaleWorlds.CampaignSystem.ComponentInterfaces.ArmyManagementCalculationModel model,
                                    out bool clanPays, out float est)
        {
            clanPays = true; est = 0f;
            for (int i = 0; i < mem.Count; i++) { try { est += model.CalculatePartyInfluenceCost(lp, mem[i]); } catch { } }
            var c = lp.LeaderHero.Clan;
            if (c == null) return false;
            if (c.Influence >= est * CostMargin) return true;
            clanPays = false;
            return k.KingdomBudgetWallet >= GoldFor(est * CostMargin);
        }

        private static int GoldFor(float influence)
        {
            float rate = 0.002f;
            try { var d = Campaign.Current.Models.DiplomacyModel; if (d != null && d.DenarsToInfluence() > 0f) rate = d.DenarsToInfluence(); } catch { }
            return (int)Math.Ceiling(Math.Max(0f, influence) / rate);
        }

        /// <summary>Pobrany wplyw (roznica wokol przypisania) - przy oplacie skarbca wraca rodowi, skarbiec placi zlotem. Zwraca zloto.</summary>
        private static int Settle(Kingdom k, Clan c, float inf0, bool clanPays)
        {
            if (clanPays || c == null) return 0;
            float charged = inf0 - c.Influence;
            if (charged <= 0f) return 0;
            int gold = Math.Min(GoldFor(charged), Math.Max(0, k.KingdomBudgetWallet));
            k.KingdomBudgetWallet -= gold;
            ChangeClanInfluenceAction.Apply(c, charged);
            _dTreasury++; _dGold += gold;
            return gold;
        }

        private static bool Create(Kingdom k, Settlement st, MobileParty lp, List<MobileParty> mem, bool king, float bes, string besName,
                                   TaleWorlds.CampaignSystem.ComponentInterfaces.ArmyManagementCalculationModel model, out string why)
        {
            why = null;
            var h = lp.LeaderHero;
            var c = h.Clan;
            bool clanPays; float est;
            if (!Funding(k, lp, mem, model, out clanPays, out est)) { why = "brak wplywu i skarbca"; return false; }
            string sca = ScaWhy(lp, mem);   // przed zalozeniem (stan SCA wodza i czlonkow)
            float inf0 = c != null ? c.Influence : 0f;
            _creating = true;
            try { k.CreateArmy(h, st, Army.ArmyTypes.Defender, new MBList<MobileParty>(mem)); }
            catch (Exception e) { Stumble("CreateArmy", e); }
            finally { _creating = false; }
            var a = lp.Army;
            int gold = 0;
            try { gold = Settle(k, c, inf0, clanPays); } catch (Exception e) { Stumble("Settle", e); }
            if (a == null || !ReferenceEquals(a.LeaderParty, lp))
            {
                why = gold > 0 || (c != null && inf0 - c.Influence > 0f) ? "armia rozwiazana od razu (inny mod)" : "Kingdom.CreateArmy bez armii (BK albo inny mod)";
                return false;
            }
            BesiegedRelief.Note615d(a, st);
            int called = 0; float str = 0f;
            var names = new StringBuilder(200);
            try
            {
                foreach (var p in a.Parties)
                {
                    if (p == null) continue;
                    str += p.Party.EstimatedStrength;
                    if (ReferenceEquals(p, lp)) continue;
                    called++;
                    if (called <= 8) { if (names.Length > 0) names.Append(", "); names.Append(Nm(p)); }
                }
                if (!a.Parties.Contains(lp)) str += lp.Party.EstimatedStrength;
            }
            catch { }
            if (called > 8) names.Append(" i ").Append(called - 8).Append(" innych");
            _dArmies++; if (king) _dKingLed++; else _dOtherLed++;
            _dCalled += called; _dStr += str;
            string rk = king ? "krol" : "ranga " + LordEscort.Rank615d(h, lp.ActualClan) + " (krol " + (k.Leader == null ? "brak" : k.Leader == Hero.MainHero ? "gracz" : "nieobecny") + ")";
            string pay = clanPays ? "wplyw rodu " + F0(c != null ? inf0 - c.Influence : 0f) + " (koszt gry)" : "skarbiec krolestwa " + gold + " zl (rod bez wplywu na " + F0(est) + ")";
            if (_dEx.Count < 6) _dEx.Add(Nm(h) + " -> " + Nm(st) + " druzyn " + (called + 1) + " sila " + F0(str));
            if (_dLines++ < MaxLinesDay)
                Log.Info(Tag + "dzien " + Today + " | ARMIA OBRONNA ZALOZONA | " + Nm(k) + " | wodz " + Nm(h) + " (" + rk + ") | cel " + Nm(st) + " (" + st.StringId
                         + (st.IsTown ? ", miasto" : ", zamek") + "), oblegajacy " + besName + " sila " + F0(bes)
                         + " | druzyn " + (called + 1) + " (wodz + " + called + ": " + (names.Length > 0 ? names.ToString() : "-") + "), sila " + F0(str)
                         + " | " + pay + " | " + sca + " | miejsce zbiorki " + Nm(a.AiBehaviorObject as Settlement) + ".");
            return true;
        }

        private static void Join(Army a, Settlement st, Kingdom k, float bes, string besName, TaleWorlds.CampaignSystem.ComponentInterfaces.ArmyManagementCalculationModel model)
        {
            var lp = a.LeaderParty;
            var h = lp.LeaderHero;
            var c = h != null ? h.Clan : null;
            if (c == null || model == null) return;
            bool clanPays; float est;
            if (!Funding(k, lp, _join, model, out clanPays, out est)) { No("dolaczenie: brak wplywu i skarbca"); return; }
            float inf0 = c.Influence;
            int n = 0; bool kingIn = false;
            var names = new StringBuilder(160);
            for (int i = 0; i < _join.Count; i++)
            {
                var p = _join[i];
                try
                {
                    if (p.Army != null) continue;
                    p.Army = a;   // jak gra przy wezwaniu (Army.Gather: item.Army = this) - koszt wplywu wodza i RethinkAtNextHourlyTick w OnAddPartyInternal
                    if (!ReferenceEquals(p.Army, a)) continue;
                    n++;
                    if (k.Leader != null && ReferenceEquals(p.LeaderHero, k.Leader)) kingIn = true;
                    if (n <= 6) { if (names.Length > 0) names.Append(", "); names.Append(Nm(p)); }
                }
                catch (Exception e) { Stumble("Join", e); }
            }
            int gold = 0;
            try { gold = Settle(k, c, inf0, clanPays); } catch (Exception e) { Stumble("Settle.Join", e); }
            if (n == 0) return;
            _dJoined += n; if (kingIn) _dJoinedKing++;
            if (_dLines++ < MaxLinesDay)
                Log.Info(Tag + "dzien " + Today + " | DOLACZENIE do armii " + Nm(h) + " (" + Nm(k) + ", druzyn teraz " + a.Parties.Count + ") na odsiecz " + Nm(st)
                         + " (oblegajacy " + besName + " sila " + F0(bes) + ") | dolaczylo " + n + (kingIn ? " (z krolem)" : "") + ": " + names
                         + " | " + (clanPays ? "wplyw rodu " + F0(inf0 - c.Influence) + " (koszt gry)" : "skarbiec krolestwa " + gold + " zl") + ".");
        }

        // ------------------------------------------------------------ linie
        internal static void SessionStart()
        {
            if (_h == null)
            {
                _h = new Harmony("com.jeff.armoury.kingsrelief615d");
                try
                {
                    var t = QuartermasterLaw.FindType("StrategicCampaignAI145.StrategicCampaignAI145Behavior");
                    var m = t != null ? AccessTools.Method(t, "OnArmyCreated", new[] { typeof(Army) }) : null;
                    if (t == null) _hSca = "SCA nieobecny";
                    else if (m == null) _hSca = "BRAK (StrategicCampaignAI145Behavior.OnArmyCreated)";
                    else { _h.Patch(m, prefix: new HarmonyMethod(typeof(KingsReliefArmy615d), nameof(ScaCreatedPrefix))); _hSca = "TAK"; }
                }
                catch (Exception e) { _hSca = "wyjatek " + e.GetType().Name; Stumble("SessionStart.Sca", e); }
            }
            try
            {
                EnsureSca();
                Log.Info(Tag + "start | " + (On ? "TAK" : "NIE (KingsReliefArmy=false)")
                         + " | oblegana twierdza krolestwa + co najmniej 2 druzyny odsieczy (DefendSettlement tej osady) w dobie drogi -> armia Defender pod krolem (obecny: jedzie na te odsiecz albo w dobie drogi, najwyzej 2) albo najwyzsza ranga 596/597; armia dla tej osady juz jest -> dolaczenie"
                         + " | wyjatek od sita SCA (przerwa, niewypoczete, prog 260): prefiks SCA OnArmyCreated " + _hSca
                         + "; odczyt SCA do linii: przerwa " + (_mCool != null ? "TAK" : "BRAK") + ", wypoczecie " + (_mLead != null && _mJoin != null ? "TAK" : "BRAK")
                         + " | wplyw: rod wodza (koszt gry) albo skarbiec krolestwa (" + GoldFor(1f) + " zl za 1 wplywu - DiplomacyModel.DenarsToInfluence)"
                         + " | krol nie jedzie sam na odsiecz bez towarzystwa (223).");
            }
            catch (Exception e) { Stumble("SessionStart", e); }
        }

        internal static void Daily()
        {
            try
            {
                if (!On && _dArmies + _dJoined + _dStumbles == 0) { ResetDay(); return; }
                var sb = new StringBuilder(700);
                sb.Append(Tag).Append("doba ").Append(Today).Append(" | ").Append(On ? "TAK" : "NIE")
                  .Append(" | armie obronne zalozone ").Append(_dArmies).Append(" (pod krolem ").Append(_dKingLed).Append(", pod innym lordem ").Append(_dOtherLed)
                  .Append("), druzyn wezwanych ").Append(_dCalled).Append(", sila armii razem ").Append(F0(_dStr))
                  .Append(" | dolaczenia do armii odsieczy ").Append(_dJoined).Append(" (krol ").Append(_dJoinedKing).Append(")")
                  .Append(" | skarbiec placil ").Append(_dTreasury).Append(" razy, ").Append(_dGold).Append(" zl");
                int solo; string soloN;
                lock (_soloLock) { solo = _dSolo; soloN = string.Join(", ", new List<string>(_dSoloNames).ToArray()); }
                sb.Append(" | krol nie pojechal sam (223): ").Append(solo).Append(solo > 0 ? " (" + soloN + ")" : "");
                sb.Append(" | SCA przy tych armiach (wyjatek 615d): ocen ").Append(_dScaEval).Append(", przerwa ").Append(_dScaCool).Append(", niewypoczete ").Append(_dScaTired)
                  .Append(", ponizej 2 druzyn / 260 ").Append(_dScaFloor);
                sb.Append(" | odmowy: ");
                if (_dNo.Count == 0) sb.Append("-");
                else { bool f = true; foreach (var kv in _dNo) { if (!f) sb.Append(", "); f = false; sb.Append(kv.Key).Append(" ").Append(kv.Value); } }
                sb.Append(" | przyklady: ").Append(_dEx.Count > 0 ? string.Join("; ", _dEx.ToArray()) : "-");
                sb.Append(" | potkniecia ").Append(_dStumbles).Append(" (sesja ").Append(_stumbles).Append(").");
                Log.Info(sb.ToString());
            }
            catch (Exception e) { Stumble("Daily", e); }
            ResetDay();
        }
    }
}
