using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.ObjectSystem;

namespace Armoury
{
    /// <summary>
    /// 596 WAZNI LORDOWIE NIE JEZDZA SAMI PO ZIEMI WROGA + ESKORTA PO ROZPADZIE ARMII (Jeff 16.11: "nigdy krol nie zapuszcza sie na ziemie wroga sam, czy dowodca
    /// rodu ... krol czy dowodcy rodow zbieraja armie i one sie zapuszczaja na teren wroga"; projekt docs/PROJEKT-594-KROL-NIE-JEZDZI-SAM.md, paczka 596).
    /// Klucze NoLoneLordsInEnemyLand596 i EscortAfterArmyDispersed596.
    /// Przyczyna (dekompilacja 1.4.8): AiMilitaryBehavior.AiHourlyTick (:487-541) daje kazdej partii lorda poza armia opcje najazdu (Raider - :158-176, "goto default"
    /// po wszystkich wrogich frakcjach) i samotnego oblezenia (Besieger bez WillGatherArmy - :533-540, druga petla z p.WillGatherAnArmy = false);
    /// AiPatrollingBehavior (:244, :263) - patrol wokol wrogich osad; GetBestInitiativeBehavior - poscig bez patrzenia na ziemie. 223 dziala tylko na slabego
    /// (wypelnienie &lt; 0.6 albo slabszy od zagrozenia) i zostawia odsiecz osady krolestwa (keepKin); 335 reaguje dopiero na napastnika w 6R.
    ///
    /// Definicje (watek glowny, migawka co godzine; watki AI tylko czytaja opublikowane obiekty):
    ///  - WAZNY: lord AI w regule 223 (Covered: krolestwo w wojnie, nie gracz i jego rod, nie najemnik, nie Straz / Inni / prolog) z ranga R1 (wladca, nastepca),
    ///    R2 (glowa rodu z lennem) albo glowa rodu bez lenna (R3 rodzaj 1) - RankOf; poza armia albo wodz armii bez doczepionych; nie na morzu.
    ///  - ZIEMIA: wlasciciel (MapFaction) najblizszej twierdzy (miasto / zamek, linia prosta). Tablica twierdz (pozycja, frakcja) i tablica osad (osada -> najblizsza
    ///    twierdza) liczone raz na dobe i przy OnSettlementOwnerChanged. Ziemia wroga = najblizsza twierdza frakcji w wojnie z lordem (bez rozejmu krolestw 384);
    ///    POGRANICZE = najblizsza twierdza nie-wroga, ale wroga twierdza blizej niz Campaign.GetAverageDistanceBetweenClosestTwoTownsWithNavigationType(Default).
    ///  - SAM: sila wlasna + sojusznicze partie lordow tej samej frakcji w polu w FleeToNearbySettlementRadius (22.5, promien 335 dla R1-R3) &lt; 1.3 (AiAttackEdgePercent 530)
    ///    x sila lokalna wroga. Sila lokalna wroga = max(suma wrogich partii lordow / armii / gracza w polu w CivilWorksFrontRange (doba drogi, armia raz),
    ///    sila wlasna) - na wojnie wrog moze zawsze wystawic przynajmniej tyle co lord; bez towarzystwa (sojusznicy &lt; 0.3 x sila wlasna) wazny jest zawsze "sam".
    /// Regula (klucz NoLoneLordsInEnemyLand596; postfiks Priority.Last CampaignEventDispatcher.AiHourlyTick wpiety PO 223 - w kolejnosci Harmony po nim):
    ///  wazny sam: najazd -1; oblezenie / szturm bez WillGatherArmy -1; patrol wokol osady frakcji wrogiej -1 (bez WillGatherArmy); odsiecz osady innego rodu,
    ///  gdy osada na ziemi wroga -1 (recenzja: nie z samego pogranicza); poscig (EngageParty / GoAroundParty) na ziemi wroga przy przewadze &lt; 1.3 -1.
    ///  Zebranie armii (WillGatherArmy) x1.5 (nie w stanie 223 - recenzja) na pograniczu / ziemi wroga, w eskorcie albo gdy cos zablokowano (na wlasnej ziemi bez zakazu - jak gra). Na ziemi wroga (i w eskorcie po rozpadzie armii), gdy nie zostaje zebranie armii ani obrona osady wlasnego rodu:
    ///  cel = najblizsza bezpieczna twierdza (Fort 223 - najpierw wlasnego rodu), ocena p9 (max(0.5, 1.2 x najlepsza) + 0.01). 223 w stanie narazenia prowadzi
    ///  sam (bez drugiego celu). Wymuszenie przemyslenia (RethinkAtNextHourlyTick) raz na 6 h, gdy wazny sam ma juz taki rozkaz - nie czeka 6 h do mysli gry.
    ///  Postfiks Priority.Last GetBestInitiativeBehavior (po 335): wazny sam nie sciga celu na ziemi wroga przy przewadze &lt; 1.3 (bez obrony przed goniacym,
    ///  bez par 335, bez lowow 222).
    ///  Wyjatki: bitwa, oboz oblezniczy, morze, glod, DoNotChangeBehavior, p9 / 159c, wodz armii ratunkowej 222/376 i lowcy z rozkazem 222, prolog (Covered).
    ///  Ucieczka (inicjatywa ucieczki) i jazda do domu / twierdzy nie sa ruszane.
    /// Eskorta (klucz EscortAfterArmyDispersed596): CampaignEvents.ArmyDispersed (Army.DisperseInternal :773 - przed zdjeciem czlonkow) -> w nastepnej godzinie:
    ///  wodz wazny na pograniczu / ziemi wroga poza twierdza: najblizsi (dawni czlonkowie armii, jego rod, dla wladcy krolestwa - lordowie krolestwa) w dobie
    ///  drogi dostaja EscortParty na niego (ocena max(1, 1.2 x najlepsza) + 0.01), az sila razem &gt;= 1.3 x sila wroga w zasiegu (pogranicze bez wroga - bez eskorty; ziemia wroga - najmniej sila wlasna; najwyzej 6 partii; bez najemnikow, lowcow 222 i wodza armii regenta); wodz jedzie
    ///  do najblizszej twierdzy (regula wyzej). Koniec: wlasna ziemia albo twierdza nie-wroga (dojechal), AiArmsWaitMaxDays dob, niewola, nowa armia.
    /// Linia doby: "596 sami wazni: pogranicze A (R1 a1) / ziemia wroga B (R1 b1) | najazd r, oblezenie s, patrol p, odsiecz d, poscig c | zablokowane Z,
    /// do domu H, armia G | eskorta E (dojechali e)" + ogon (godziny, 223 keepKin, 222, recenzja, przemyslenia, potkniecia). Liczone takze przy kluczu NIE (A/B).
    /// </summary>
    internal static partial class LordEscort
    {
        private const string Tag596 = "596 sami wazni: ";
        private const float Edge596 = 1.3f;          // AiAttackEdgePercent 530 (130) - przewaga lokalna, z ktora AI atakuje
        private const float CompanyRadius596 = 22.5f; // FleeToNearbySettlementRadius gry (promien obroncow 335 dla R1-R3)
        private const int MaxEscorts596 = 6;
        private const double RethinkGap596 = 6.0;    // AiPartyThinkBehavior: mysl partii poza armia co 6 h

        private sealed class L596 { internal int Rank, Cat; internal bool Alone, R1; internal float Own, Foe; internal IFaction F; }
        private sealed class Forts596 { internal Settlement[] St; internal Vec2[] Pos; internal IFaction[] Fac; internal Dictionary<Settlement, int> Near; }
        private sealed class Esc596 { internal MobileParty Lord; internal double StartH; internal float Need, Have; internal readonly List<MobileParty> Escorts = new List<MobileParty>(); }
        private sealed class Disp596 { internal MobileParty Lord; internal MobileParty[] Members; }

        private static volatile Dictionary<MobileParty, L596> _l596 = new Dictionary<MobileParty, L596>();
        private static volatile Forts596 _f596;
        private static float _avg596 = 50f;
        private static int _f596Day = -1;
        private static string _h596Think = "nie wpieta", _h596Init = "nie wpieta";
        private static readonly HashSet<System.Reflection.MethodBase> _p596 = new HashSet<System.Reflection.MethodBase>();
        private static readonly Dictionary<MobileParty, double> _rethink596 = new Dictionary<MobileParty, double>();
        private static readonly Dictionary<MobileParty, Esc596> _escLord596 = new Dictionary<MobileParty, Esc596>();
        private static readonly Dictionary<MobileParty, MobileParty> _escBy596 = new Dictionary<MobileParty, MobileParty>();
        private static readonly List<Disp596> _disp596 = new List<Disp596>();

        // doba (watek glowny, poza oznaczonymi)
        private static readonly HashSet<MBGUID> _dA596 = new HashSet<MBGUID>(), _dA1596 = new HashSet<MBGUID>(), _dB596 = new HashSet<MBGUID>(), _dB1596 = new HashSet<MBGUID>(),
                                                _dZ596 = new HashSet<MBGUID>(), _dH596 = new HashSet<MBGUID>(), _dG596 = new HashSet<MBGUID>();
        private static int _dAh596, _dBh596, _dRaid596, _dSiege596, _dPatrol596, _dDef596, _dEngT596, _dE596, _de596, _dEnd596, _dNoEsc596, _dEscMen596, _dRethink596, _dEx596, _dNoFort596, _dDrop596, _dNoFoe596;
        private static int _vChase596, _vKin596, _v222596, _vStum596;   // Interlocked (watki AI, 222)

        private static bool On596 { get { var s = Settings.Current; return s != null && s.NoLoneLordsInEnemyLand596; } }
        private static bool Esc596On { get { var s = Settings.Current; return s != null && s.EscortAfterArmyDispersed596; } }

        private static void S596(string where, Exception e)
        {
            Interlocked.Increment(ref _vStum596);
            Stumble("Lone596." + where, e);
        }

        internal static void Lone596Reset()
        {
            _l596 = new Dictionary<MobileParty, L596>();
            _f596 = null; _f596Day = -1;
            _rethink596.Clear(); _escLord596.Clear(); _escBy596.Clear(); _disp596.Clear();
            Lone596ClearDay();
        }

        private static void Lone596ClearDay()
        {
            _dA596.Clear(); _dA1596.Clear(); _dB596.Clear(); _dB1596.Clear(); _dZ596.Clear(); _dH596.Clear(); _dG596.Clear();
            _dAh596 = _dBh596 = _dRaid596 = _dSiege596 = _dPatrol596 = _dDef596 = _dEngT596 = _dE596 = _de596 = _dEnd596 = _dNoEsc596 = _dEscMen596 = _dRethink596 = _dEx596 = _dNoFort596 = _dDrop596 = _dNoFoe596 = 0;
            Interlocked.Exchange(ref _vChase596, 0); Interlocked.Exchange(ref _vKin596, 0); Interlocked.Exchange(ref _v222596, 0);
            Interlocked.Exchange(ref _vStum596, 0);
        }

        // ------------------------------------------------------------ ziemia

        /// <summary>Wrog w sensie ziemi: inna frakcja w wojnie z f, bez uczciwego rozejmu krolestw 384. Tylko odczyt (dowolny watek).</summary>
        private static bool Hostile596(IFaction f, IFaction o)
        {
            if (f == null || o == null || ReferenceEquals(f, o)) return false;
            try { return f.IsAtWarWith(o) && !PrisonerTerms384.RealmTruce(f, o); } catch { return false; }
        }

        /// <summary>Tablice twierdz (pozycja, frakcja) i osad (osada -> indeks najblizszej twierdzy). Watek glowny: raz na dobe i przy zmianie wlasciciela.</summary>
        private static void BuildForts596()
        {
            var st = new List<Settlement>(256);
            foreach (var tw in Town.AllFiefs)
            {
                var x = tw != null ? tw.Settlement : null;
                if (x != null && x.IsFortification) st.Add(x);
            }
            var fs = new Forts596 { St = st.ToArray(), Pos = new Vec2[st.Count], Fac = new IFaction[st.Count] };
            for (int i = 0; i < fs.St.Length; i++) { fs.Pos[i] = fs.St[i].GetPosition2D; fs.Fac[i] = fs.St[i].MapFaction; }
            var old = _f596;
            // pozycje osad sie nie zmieniaja - tablica osad przeliczana tylko, gdy zmienil sie zbior twierdz
            bool same = old != null && old.St.Length == fs.St.Length;
            if (same) for (int i = 0; i < fs.St.Length; i++) if (!ReferenceEquals(old.St[i], fs.St[i])) { same = false; break; }
            if (same) fs.Near = old.Near;
            else
            {
                var near = new Dictionary<Settlement, int>(1024);
                foreach (var x in Settlement.All)
                {
                    if (x == null || !(x.IsVillage || x.IsFortification)) continue;
                    Vec2 p = x.GetPosition2D;
                    int bi = -1; float bd = float.MaxValue;
                    for (int i = 0; i < fs.Pos.Length; i++) { float d = p.DistanceSquared(fs.Pos[i]); if (d < bd) { bd = d; bi = i; } }
                    if (bi >= 0) near[x] = bi;
                }
                fs.Near = near;
            }
            try { float a = Campaign.Current.GetAverageDistanceBetweenClosestTwoTownsWithNavigationType(MobileParty.NavigationType.Default); if (a > 1f) _avg596 = a; } catch { }
            _f596 = fs;
        }

        /// <summary>Kategoria ziemi punktu dla frakcji f: 0 wlasna / neutralna, 1 pogranicze, 2 ziemia wroga. Tylko odczyt tablic (dowolny watek).</summary>
        private static int Cat596(Vec2 pos, IFaction f, Forts596 fs, float avg)
        {
            if (fs == null || f == null || fs.Pos.Length == 0) return 0;
            int i0 = -1; float d0 = float.MaxValue, dh = float.MaxValue;
            for (int i = 0; i < fs.Pos.Length; i++)
            {
                float d = pos.DistanceSquared(fs.Pos[i]);
                bool h = d < dh || d < d0 ? Hostile596(f, fs.Fac[i]) : false;
                if (d < d0) { d0 = d; i0 = i; }
                if (h && d < dh) dh = d;
            }
            if (i0 < 0) return 0;
            if (Hostile596(f, fs.Fac[i0])) return 2;
            return dh < avg * avg ? 1 : 0;
        }

        /// <summary>Osada na ziemi wroga frakcji f (tablica osad: wlasciciel najblizszej twierdzy). Watek glowny.</summary>
        private static bool EnemyLand596(Settlement st, IFaction f, Forts596 fs)
        {
            if (st == null || fs == null || fs.Near == null) return false;
            int i;
            if (!fs.Near.TryGetValue(st, out i) || i < 0 || i >= fs.Fac.Length) return false;
            return Hostile596(f, fs.Fac[i]);
        }

        /// <summary>Wazny wedlug 596: R1, R2 albo glowa rodu bez lenna (R3 rodzaj 1). Watek glowny.</summary>
        private static int Important596(MobileParty mp)
        {
            // 596b (Jeff 16.11: "zelazni ludzie nie maja tej zasady, tam ma byc lupienie i podbijanie"): Zelazni (sturgia = Iron Islands w ROT)
            // poza regula - ich glowy rodow lupia i oblegaja same jak dotad (ReaverLaw, 334e); gwardia 594/595, wezwanie 597 i 598 dalej ich dotycza.
            var fk = mp.ActualClan != null ? (IFaction)mp.ActualClan.Kingdom : null;
            fk = fk ?? mp.MapFaction;
            if (fk != null && fk.StringId == ReaverLaw.IronId) return 0;
            int kind;
            int r = RankOf(mp.LeaderHero, mp.ActualClan, out kind);
            if (r <= 2) return r;
            return r == 3 && kind == 1 ? 3 : 0;
        }

        private static float Str596(MobileParty p)
        {
            try
            {
                var a = p.Army;
                if (a != null && (a.LeaderParty == p || p.AttachedTo != null)) return a.EstimatedStrength;
                return p.Party != null ? p.Party.EstimatedStrength : 0f;
            }
            catch { return 0f; }
        }

        /// <summary>Sila wlasna z sojusznikami w CompanyRadius596 i sila lokalna wroga (suma w Range, armia raz) przy punkcie. Watek glowny.</summary>
        private static void Local596(MobileParty mp, Vec2 pos, IFaction f, out float own, out float foe)
        {
            float raw;
            Local596(mp, pos, f, out own, out foe, out raw);
        }

        /// <summary>Jak wyzej + raw = sama suma wroga w Range (bez dolnej granicy sily wlasnej) - dla eskorty (recenzja 596, uwaga 3). Watek glowny.</summary>
        private static void Local596(MobileParty mp, Vec2 pos, IFaction f, out float own, out float foe, out float raw)
        {
            own = Str596(mp);
            float allies = 0f, sum = 0f, r = Range;
            HashSet<Army> seen = null;
            var data = MobileParty.StartFindingLocatablesAroundPosition(pos, r);
            for (var t = MobileParty.FindNextLocatable(ref data); t != null; t = MobileParty.FindNextLocatable(ref data))
            {
                try
                {
                    if (t == mp || !t.IsActive || !(t.IsLordParty || t.IsMainParty)) continue;
                    if (t.CurrentSettlement != null || t.MapEvent != null || t.IsCurrentlyAtSea != mp.IsCurrentlyAtSea) continue;
                    var a = t.Army;
                    if (a != null && mp.Army == a) continue;
                    float d = pos.Distance(t.GetPosition2D);
                    if (d > r) continue;
                    bool friend = t.MapFaction == f;
                    if (!friend && !Hostile596(f, t.MapFaction)) continue;
                    if (friend && d > CompanyRadius596) continue;
                    float st;
                    if (a != null)
                    {
                        if (seen == null) seen = new HashSet<Army>();
                        if (!seen.Add(a)) continue;
                        st = a.EstimatedStrength;
                    }
                    else st = t.Party != null ? t.Party.EstimatedStrength : 0f;
                    if (friend) { if (t.BesiegedSettlement == null) allies += st; }
                    else sum += st;
                }
                catch (Exception e) { S596("Local", e); }
            }
            raw = sum;
            foe = Math.Max(sum, own);
            own += allies;
        }

        // ------------------------------------------------------------ godzina (watek glowny)

        private static void Lone596Hourly()
        {
            var s = Settings.Current;
            if (s == null || Campaign.Current == null) return;
            double now = Math.Floor(CampaignTime.Now.ToHours);
            int day = (int)CampaignTime.Now.ToDays;
            try { if (_f596 == null || _f596Day != day) { BuildForts596(); _f596Day = day; } }
            catch (Exception e) { S596("Forts", e); }
            try { Build596(s, now); } catch (Exception e) { S596("Build", e); }
            if (!s.EscortAfterArmyDispersed596)
            {
                if (_escLord596.Count > 0 || _escBy596.Count > 0 || _disp596.Count > 0) { _escLord596.Clear(); _escBy596.Clear(); _disp596.Clear(); }
                return;
            }
            if (_disp596.Count > 0)
            {
                var q = _disp596.ToArray();
                _disp596.Clear();
                foreach (var d in q) { try { StartEscort596(d, now, s); } catch (Exception e) { S596("StartEscort", e); } }
            }
            if (_escLord596.Count > 0) { try { KeepEscorts596(now, s); } catch (Exception e) { S596("KeepEscorts", e); } }
        }

        /// <summary>Migawka waznych (ranga, ziemia, sam, sily) - publikowana w calosci; liczniki A/B (takze przy kluczu NIE); wymuszenie przemyslenia (klucz TAK).</summary>
        private static void Build596(Settings s, double now)
        {
            var fs = _f596;
            if (fs == null) return;
            bool on = s.NoLoneLordsInEnemyLand596;
            float avg = _avg596;
            var map = new Dictionary<MobileParty, L596>(128);
            foreach (var mp in MobileParty.AllLordParties)
            {
                try
                {
                    if (!Covered(mp) || mp.IsCurrentlyAtSea) continue;
                    if (mp.Army != null && (mp.Army.LeaderParty != mp || (mp.AttachedParties != null && mp.AttachedParties.Count > 0))) continue;
                    int r = Important596(mp);
                    if (r == 0) continue;
                    var f = mp.MapFaction;
                    Vec2 pos = mp.GetPosition2D;
                    int cat = Cat596(pos, f, fs, avg);
                    float own, foe;
                    Local596(mp, pos, f, out own, out foe);
                    var l = new L596 { Rank = r, Cat = cat, Own = own, Foe = foe, F = f, R1 = r == 1, Alone = own < Edge596 * foe };
                    map[mp] = l;
                    if (!l.Alone || cat == 0) continue;
                    // w twierdzy nie-wroga nie jedzie sam po ziemi wroga (postoj, werbunek)
                    var cs = mp.CurrentSettlement;
                    if (cs != null && cs.IsFortification && !Hostile596(f, cs.MapFaction)) continue;
                    if (cat == 1) { _dA596.Add(mp.Id); if (l.R1) _dA1596.Add(mp.Id); _dAh596++; }
                    else { _dB596.Add(mp.Id); if (l.R1) _dB1596.Add(mp.Id); _dBh596++; }
                    if (on && mp.MapEvent == null && mp.BesiegedSettlement == null && Bad596(mp, l, fs))
                    {
                        double last;
                        if (!_rethink596.TryGetValue(mp, out last) || now - last >= RethinkGap596)
                        {
                            _rethink596[mp] = now;
                            mp.Ai.RethinkAtNextHourlyTick = true;
                            _dRethink596++;
                        }
                    }
                }
                catch (Exception e) { S596("Build.Party", e); }
            }
            _l596 = map;
            if (_rethink596.Count > 400) _rethink596.Clear();
        }

        /// <summary>Wazny sam juz ma rozkaz, ktory 596 zabrania (najazd, samotne oblezenie, patrol wokol cudzej osady, odsiecz cudzej osady za granica, poscig
        /// na ziemi wroga) - przemyslenie w nastepnej godzinie. Watek glowny.</summary>
        private static bool Bad596(MobileParty mp, L596 l, Forts596 fs)
        {
            var ts = mp.TargetSettlement;
            switch (mp.DefaultBehavior)
            {
                case AiBehavior.RaidSettlement:
                    return true;
                case AiBehavior.BesiegeSettlement:
                case AiBehavior.AssaultSettlement:
                    return mp.Army == null;
                case AiBehavior.PatrolAroundPoint:
                    return ts != null && Hostile596(l.F, ts.MapFaction);
                case AiBehavior.DefendSettlement:
                    return ts != null && ts.OwnerClan != mp.ActualClan && EnemyLand596(ts, l.F, fs);
                case AiBehavior.EngageParty:
                case AiBehavior.GoAroundParty:
                    var t = mp.TargetParty;
                    return l.Cat == 2 && t != null && l.Own < Edge596 * Str596(t);
                default:
                    return false;
            }
        }

        // ------------------------------------------------------------ mysl (watek glowny, postfiks Last po 223)

        /// <summary>Opcja zakazana dla waznego samego: 0 nie, 1 najazd, 2 oblezenie, 3 patrol, 4 odsiecz, 5 poscig.</summary>
        private static int Block596(in AIBehaviorData d, MobileParty party, L596 l, Forts596 fs)
        {
            switch (d.AiBehavior)
            {
                case AiBehavior.RaidSettlement:
                    return 1;
                case AiBehavior.BesiegeSettlement:
                case AiBehavior.AssaultSettlement:
                    return d.WillGatherArmy ? 0 : 2;
                case AiBehavior.PatrolAroundPoint:
                {
                    if (d.WillGatherArmy) return 0;
                    var st = d.Party as Settlement;
                    return st != null && Hostile596(l.F, st.MapFaction) ? 3 : 0;   // recenzja 596 (2/3): tylko osada wroga, nie pokoj / rozejm 384
                }
                case AiBehavior.DefendSettlement:
                {
                    var st = d.Party as Settlement;
                    if (st == null || st.OwnerClan == party.ActualClan) return 0;
                    return EnemyLand596(st, l.F, fs) ? 4 : 0;   // recenzja 596 (2/2): odsiecz osady po wlasnej stronie granicy zostaje, takze z pogranicza
                }
                case AiBehavior.EngageParty:
                case AiBehavior.GoAroundParty:
                {
                    var t = d.Party as MobileParty;
                    if (t == null || l.Cat != 2) return 0;
                    return l.Own < Edge596 * Str596(t) ? 5 : 0;
                }
                default:
                    return 0;
            }
        }

        /// <summary>Postfiks Priority.Last CampaignEventDispatcher.AiHourlyTick (wpiety po 223): eskorta po rozpadzie armii, zakazy waznego samego, do domu. Nie rzuca.</summary>
        public static void Think596Postfix(MobileParty party, PartyThinkParams partyThinkParams)
        {
            if (party == null || partyThinkParams == null || !party.IsLordParty || party.IsMainParty) return;
            try
            {
                var s = Settings.Current;
                if (s == null) return;
                var scores = partyThinkParams.AIBehaviorScores;
                if (scores == null) return;
                if (party.MapEvent != null || party.BesiegedSettlement != null || party.IsCurrentlyAtSea || partyThinkParams.DoNotChangeBehavior) return;
                if (party.Party.IsStarving || ArmsFirst.Unready(party) || ArmsFirst.CapTripActive(party)) return;
                if (party.CurrentSettlement != null && party.CurrentSettlement.SiegeEvent != null) return;
                // eskorta po rozpadzie armii (klucz EscortAfterArmyDispersed596)
                MobileParty lord;
                if (s.EscortAfterArmyDispersed596 && _escBy596.Count > 0 && _escBy596.TryGetValue(party, out lord))
                {
                    // recenzja 596 (1/2): lowca 222, wodz armii regenta i partia w stanie 223 (oslabla w drodze) - koniec eskorty, decyduje 222 / 223
                    if (Exposed(party) || RescueHunt.HasOrder596(party) || RescueHunt.Hosts596(party)) Drop596(party, lord);
                    else
                    {
                        if (party.Army == null && lord != null && lord.IsActive) AimEscort596(party, partyThinkParams, scores, lord);
                        return;
                    }
                }
                if (!s.NoLoneLordsInEnemyLand596) return;
                var map = _l596;
                L596 l;
                if (map.Count == 0 || !map.TryGetValue(party, out l)) return;
                if (party.Army != null && party.Army.LeaderParty != party) return;
                if (RescueHunt.Hosts596(party) || RescueHunt.HasOrder596(party)) return;   // wodz armii ratunkowej 222/376, lowca z rozkazem 222
                bool escorted = _escLord596.ContainsKey(party);
                if (!l.Alone && !escorted) return;
                var fs = _f596;
                if (fs == null) return;
                var clan = party.ActualClan;
                float other = -1f, gather = -1f, ownDef = -1f;
                bool blocked = false;
                for (int i = 0; i < scores.Count; i++)
                {
                    var e = scores[i];
                    if (!(e.Item2 > -1f)) continue;
                    var d = e.Item1;
                    int why = Block596(in d, party, l, fs);
                    if (why > 0)
                    {
                        Set596(partyThinkParams, scores, i, -1f);
                        blocked = true;
                        if (why == 1) _dRaid596++; else if (why == 2) _dSiege596++; else if (why == 3) _dPatrol596++; else if (why == 4) _dDef596++; else _dEngT596++;
                    }
                }
                // zebranie armii x1.5 - na pograniczu / ziemi wroga, w eskorcie albo gdy wazny chcial isc sam (zakaz wyzej); na wlasnej ziemi bez zakazu jak gra
                // recenzja 596 (1/1): lord w stanie 223 (narazony) - decyzja 223 (twierdza / za silniejszym), bez mnoznika, ktory przebijal 1.2 x najlepsza
                bool boost = !Exposed(party) && (l.Cat >= 1 || escorted || blocked);
                for (int i = 0; i < scores.Count; i++)
                {
                    var e = scores[i];
                    if (!(e.Item2 > -1f)) continue;
                    var d = e.Item1;
                    float v = e.Item2;
                    if (d.WillGatherArmy)
                    {
                        if (boost) { v = e.Item2 * 1.5f; Set596(partyThinkParams, scores, i, v); }
                        if (v > gather) gather = v;
                    }
                    if (ArmsFirst.IsOwnDefend(in d, clan) && v > ownDef) ownDef = v;
                    if (v > other) other = v;
                }
                if (blocked) _dZ596.Add(party.Id);
                if (gather >= 0f && boost) _dG596.Add(party.Id);
                if ((l.Cat == 2 || escorted) && gather < 0f && ownDef < 0f && !Exposed(party) && !_joinQ.ContainsKey(party))
                {
                    var cs = party.CurrentSettlement;
                    if (cs != null && cs.IsFortification && !Hostile596(l.F, cs.MapFaction)) return;   // juz w twierdzy nie-wroga
                    double now = Math.Floor(CampaignTime.Now.ToHours);
                    var fort = Fort(party, now, s, null, false);
                    if (fort == null) { _dNoFort596++; return; }
                    Aim(partyThinkParams, scores, fort, Math.Max(0f, other));
                    if (_dH596.Add(party.Id) && _dEx596 < MaxExamples)
                    {
                        _dEx596++;
                        Log.Info(Tag596 + "do domu - " + Hn(party.LeaderHero) + " (" + (l.R1 ? "wladca/nastepca" : (l.Rank == 2 ? "glowa rodu" : "glowa rodu bez lenna")) + ", "
                                 + (escorted ? "eskorta po rozpadzie armii" : "sam na ziemi wroga") + ", sila z sojusznikami " + F0(l.Own) + " / wrog lokalnie " + F0(l.Foe)
                                 + ") -> " + Sn(fort) + (fort.OwnerClan == clan ? " (wlasna)" : " (krolestwa)") + ".");
                    }
                }
            }
            catch (Exception e) { S596("Think", e); }
        }

        /// <summary>Ocena pozycji i (recenzja 596, uwaga 4): SetBehaviorScore zmienia pierwsza rowna pozycje - duplikat opcji (np. najazd armii 334e) zostalby
        /// z ocena ponad -1, a mnoznik x1.5 trafialby kilka razy w ten sam wpis. Lista ocen to MBList - zapis po indeksie; inaczej jak gra. Watek glowny.</summary>
        private static void Set596(PartyThinkParams p, MBReadOnlyList<(AIBehaviorData, float)> scores, int i, float v)
        {
            var list = scores as MBList<(AIBehaviorData, float)>;
            if (list != null && i >= 0 && i < list.Count) { list[i] = (list[i].Item1, v); return; }
            var d = scores[i].Item1;
            p.SetBehaviorScore(in d, v);
        }

        /// <summary>Zdjecie partii z eskorty (lowca 222, wodz armii regenta, stan 223). Watek glowny.</summary>
        private static void Drop596(MobileParty party, MobileParty lord)
        {
            _escBy596.Remove(party);
            Esc596 e;
            if (lord != null && _escLord596.TryGetValue(lord, out e)) e.Escorts.Remove(party);
            _dDrop596++;
        }

        /// <summary>Eskorta: EscortParty na wodza max(1, 1.2 x najlepsza inna) + 0.01; obrona osady wlasnego rodu jako najlepsza wygrywa. Watek glowny.</summary>
        private static void AimEscort596(MobileParty party, PartyThinkParams p, MBReadOnlyList<(AIBehaviorData, float)> scores, MobileParty lord)
        {
            // 620 (F1): eskorta ladowa bez statkow do wodza na morzu / na innej wyspie - bez wymuszonej oceny (gra decyduje sama)
            if (Sea620.ReachOn && Sea620.Unreachable(party, lord))
            {
                System.Threading.Interlocked.Increment(ref Sea620.DEsc596);
                FleetTrace.Note(party, "596", "eskorta bez oceny: wodz " + Sea620.Nm(lord) + " na morzu / inna wyspa");
                return;
            }
            var clan = party.ActualClan;
            float other = 0f, ownDef = -1f;
            for (int i = 0; i < scores.Count; i++)
            {
                var d = scores[i].Item1;
                float v = scores[i].Item2;
                if (d.AiBehavior == AiBehavior.EscortParty && ReferenceEquals(d.Party, lord)) continue;
                if (ArmsFirst.IsOwnDefend(in d, clan) && v > ownDef) ownDef = v;
                if (v > other) other = v;
            }
            if (ownDef >= 0f && ownDef >= other) return;
            float nv = Math.Max(1f, ArmsFirst.Edge * other) + 0.01f;
            for (int i = 0; i < scores.Count; i++)
            {
                var d = scores[i].Item1;
                if (d.AiBehavior != AiBehavior.EscortParty || !ReferenceEquals(d.Party, lord)) continue;
                if (scores[i].Item2 > -1f && scores[i].Item2 < nv) p.SetBehaviorScore(in d, nv);
                return;
            }
            p.AddBehaviorScore((new AIBehaviorData(lord, AiBehavior.EscortParty, MobileParty.NavigationType.Default, false, false, false), nv));
        }

        // ------------------------------------------------------------ inicjatywa (watki AI)

        /// <summary>Postfiks Priority.Last GetBestInitiativeBehavior (po 335): wazny sam nie sciga celu na ziemi wroga przy przewadze &lt; 1.3. Tylko odczyt migawki. Nie rzuca.</summary>
        public static void Init596Postfix(MobileParty __0, ref AiBehavior __1, ref MobileParty __2, ref float __3)
        {
            if (__0 == null || __2 == null || !(__3 > 1f) || (__1 != AiBehavior.EngageParty && __1 != AiBehavior.GoAroundParty)) return;
            try
            {
                var s = Settings.Current;
                if (s == null || !s.NoLoneLordsInEnemyLand596) return;
                var map = _l596;
                L596 l;
                if (map.Count == 0 || !map.TryGetValue(__0, out l) || !l.Alone) return;
                if (Guard335Busy(__0)) return;                       // para 335 (obrona / chroniony) - decyzja 335
                if (__2.ShortTermTargetParty == __0) return;          // obrona przed goniacym
                if (RescueHunt.Chases(__0, __2)) return;              // lowy 222 licza sile same
                if (l.Own >= Edge596 * Str596(__2)) return;          // recenzja 596 (2/5): tanie porownanie przed petla po twierdzach
                var fs = _f596;
                if (fs == null || Cat596(__2.GetPosition2D, l.F, fs, _avg596) != 2) return;
                __1 = AiBehavior.None;
                __2 = null;
                __3 = 0f;
                Interlocked.Increment(ref _vChase596);
            }
            catch { Interlocked.Increment(ref _vStum596); }
        }

        // ------------------------------------------------------------ dla 223 / 222

        /// <summary>223: odsiecz osady krolestwa (keepKin) nie zostaje dla R1-R3 ponizej progu wypelnienia (klucz 596). Watek glowny.</summary>
        internal static bool NoKeepKin596(int rank, bool low)
        {
            if (!(rank <= 3 && low) || !On596) return false;
            Interlocked.Increment(ref _vKin596);
            return true;
        }

        /// <summary>222: wladca / nastepca poza armia nie jest lowca (klucz 596); regentCase - lowy na wladce z armia regenta 376 (kandydat na regenta zostaje). Watek glowny.</summary>
        internal static bool NoHunter596(MobileParty mp, bool regentCase)
        {
            if (regentCase || mp == null || mp.Army != null || !On596) return false;
            if (!Ransom178.IsRulerOrHeir(mp.LeaderHero)) return false;
            Interlocked.Increment(ref _v222596);
            return true;
        }

        // ------------------------------------------------------------ eskorta po rozpadzie armii

        private static void OnArmyDispersed596(Army army, Army.ArmyDispersionReason reason, bool isPlayersArmy)
        {
            try
            {
                if (isPlayersArmy || army == null || !Esc596On) return;
                var lp = army.LeaderParty;
                if (lp == null || lp.IsMainParty || !lp.IsActive) return;
                var m = new List<MobileParty>(army.Parties.Count);
                foreach (var p in army.Parties) if (p != null && p != lp) m.Add(p);
                // integracja 275: wladca / nastepca - czlonek armii (604 wciela wyczerpanego krola pod Tywina) - wlasna eskorta z reszty armii, przed wodzem
                foreach (var p in m)
                {
                    try
                    {
                        if (!p.IsActive || p.IsMainParty || Important596(p) != 1) continue;
                        var rest = new List<MobileParty>(m.Count) { lp };
                        foreach (var x in m) if (x != p) rest.Add(x);
                        _disp596.Add(new Disp596 { Lord = p, Members = rest.ToArray() });
                    }
                    catch (Exception e) { S596("ArmyDispersed.R1", e); }
                }
                _disp596.Add(new Disp596 { Lord = lp, Members = m.ToArray() });
            }
            catch (Exception e) { S596("ArmyDispersed", e); }
        }

        private static bool EscortOk596(MobileParty t, MobileParty lord)
        {
            if (t == null || t == lord || !t.IsActive || !t.IsLordParty || t.IsMainParty || t.LeaderHero == null || t.MapFaction != lord.MapFaction) return false;
            var c = t.ActualClan;
            if (c == null || c == Clan.PlayerClan || c.IsUnderMercenaryService) return false;   // recenzja 596 (1/2): najemnik nie jest choragwia
            if (RescueHunt.HasOrder596(t) || RescueHunt.Hosts596(t)) return false;              // lowca 222, wodz armii regenta 222/376
            if (Ransom178.IsRulerOrHeir(t.LeaderHero)) return false;                            // integracja 275: wladca / nastepca nigdy eskorta cudzej pary (zasada 335/597; po 604 krol bywa czlonkiem armii)
            if (t.Army != null || t.MapEvent != null || t.BesiegedSettlement != null || t.IsCurrentlyAtSea != lord.IsCurrentlyAtSea) return false;
            if (t.CurrentSettlement != null && t.CurrentSettlement.SiegeEvent != null) return false;
            if (t.Party.IsStarving || ArmsFirst.Unready(t) || ArmsFirst.CapTripActive(t) || Exposed(t)) return false;
            if (Prologue.Scripted(t) || Undead.Party(t) || CrownGifts.IsWatchParty(t)) return false;
            if (_escBy596.ContainsKey(t) || _escLord596.ContainsKey(t)) return false;
            return true;
        }

        private static void StartEscort596(Disp596 d, double now, Settings s)
        {
            var lord = d.Lord;
            if (lord == null || !lord.IsActive || lord.Army != null || lord.MapEvent != null || lord.IsCurrentlyAtSea || !Covered(lord)) return;
            var h = lord.LeaderHero;
            if (h == null || h.IsPrisoner || _escLord596.ContainsKey(lord)) return;
            if (_escBy596.ContainsKey(lord)) return;   // integracja 275: juz eskortuje wladce / nastepce z tej samej armii - jedzie z nim, bez wlasnej eskorty
            int r = Important596(lord);
            if (r == 0) return;
            var cs = lord.CurrentSettlement;
            if (cs != null && cs.IsFortification) return;
            var f = lord.MapFaction;
            var fs = _f596;
            Vec2 pos = lord.GetPosition2D;
            int cat = Cat596(pos, f, fs, _avg596);
            if (cat == 0) return;
            float own, foe, raw;
            Local596(lord, pos, f, out own, out foe, out raw);
            // recenzja 596 (1/3): potrzeba z samej sumy wroga w zasiegu wzroku (projekt 594 :106); pogranicze bez wroga - bez eskorty; ziemia wroga - najmniej sila wlasna
            if (cat == 1 && !(raw > 0f)) { _dNoFoe596++; return; }
            float need = Edge596 * (cat == 2 ? foe : raw), have = own;
            var e = new Esc596 { Lord = lord, StartH = now, Need = need };
            if (have < need)
            {
                var k = f as Kingdom;
                bool ruler = k != null && k.Leader == h;
                var clan = lord.ActualClan;
                float r2 = Range * Range;
                var cand = new List<KeyValuePair<MobileParty, float>>();
                var mem = new HashSet<MobileParty>(d.Members);
                foreach (var t in MobileParty.AllLordParties)
                {
                    try
                    {
                        if (!(mem.Contains(t) || t.ActualClan == clan || ruler)) continue;
                        if (!EscortOk596(t, lord)) continue;
                        float dd = pos.DistanceSquared(t.GetPosition2D);
                        if (dd > r2) continue;
                        cand.Add(new KeyValuePair<MobileParty, float>(t, dd));
                    }
                    catch (Exception ex) { S596("Escort.Cand", ex); }
                }
                cand.Sort((a, b) => a.Value.CompareTo(b.Value));
                foreach (var c in cand)
                {
                    if (have >= need || e.Escorts.Count >= MaxEscorts596) break;
                    e.Escorts.Add(c.Key);
                    have += Str596(c.Key);
                }
            }
            e.Have = have;
            if (e.Escorts.Count == 0)
            {
                _dNoEsc596++;
                if (have >= need) return;   // sam silny dosc - bez eskorty (regula "do domu" i tak, gdy sam na ziemi wroga)
            }
            _escLord596[lord] = e;
            _dE596++;
            foreach (var t in e.Escorts)
            {
                _escBy596[t] = lord;
                _dEscMen596 += t.MemberRoster != null ? t.MemberRoster.TotalManCount : 0;
                try { t.Ai.RethinkAtNextHourlyTick = true; } catch { }
            }
            try { lord.Ai.RethinkAtNextHourlyTick = true; } catch { }
            if (_dEx596 < MaxExamples)
            {
                _dEx596++;
                var sb = new StringBuilder(300);
                sb.Append(Tag596).Append("eskorta po rozpadzie armii - ").Append(Hn(h)).Append(" (").Append(r == 1 ? "wladca/nastepca" : (r == 2 ? "glowa rodu" : "glowa rodu bez lenna"))
                  .Append(", ").Append(cat == 2 ? "ziemia wroga" : "pogranicze").Append(", sila ").Append(F0(own)).Append(" / potrzeba ").Append(F0(need)).Append(") | eskorta ")
                  .Append(e.Escorts.Count).Append(": ");
                for (int i = 0; i < e.Escorts.Count; i++) { if (i > 0) sb.Append(", "); sb.Append(Hn(e.Escorts[i].LeaderHero)); }
                sb.Append(" | razem ").Append(F0(have)).Append(have >= need ? "" : " (mniej niz potrzeba - wszyscy w zasiegu)").Append('.');
                Log.Info(sb.ToString());
            }
        }

        private static void KeepEscorts596(double now, Settings s)
        {
            List<MobileParty> end = null;
            var fs = _f596;
            double max = ArmsFirst.WaitDays(s) * 24.0;
            foreach (var kv in _escLord596)
            {
                var lord = kv.Key; var e = kv.Value;
                bool stop = false, arrived = false;
                try
                {
                    var h = lord.LeaderHero;
                    if (!lord.IsActive || h == null || !h.IsAlive || h.IsPrisoner || lord.Army != null || now - e.StartH > max) stop = true;
                    else
                    {
                        var cs = lord.CurrentSettlement;
                        if (cs != null && cs.IsFortification && !Hostile596(lord.MapFaction, cs.MapFaction)) { stop = true; arrived = true; }
                        else if (Cat596(lord.GetPosition2D, lord.MapFaction, fs, _avg596) == 0) { stop = true; arrived = true; }
                    }
                    for (int i = e.Escorts.Count - 1; i >= 0; i--)
                    {
                        var t = e.Escorts[i];
                        if (t == null || !t.IsActive || t.Army != null || t.LeaderHero == null || t.LeaderHero.IsPrisoner) { e.Escorts.RemoveAt(i); if (t != null) _escBy596.Remove(t); }
                    }
                }
                catch (Exception ex) { S596("Keep", ex); stop = true; }
                if (stop)
                {
                    if (end == null) end = new List<MobileParty>();
                    end.Add(lord);
                    _dEnd596++;
                    if (arrived) _de596++;
                }
            }
            if (end == null) return;
            foreach (var lord in end)
            {
                Esc596 e;
                if (!_escLord596.TryGetValue(lord, out e)) continue;
                _escLord596.Remove(lord);
                foreach (var t in e.Escorts)
                {
                    _escBy596.Remove(t);
                    try { if (t != null && t.IsActive) t.Ai.RethinkAtNextHourlyTick = true; } catch { }
                }
            }
        }

        // ------------------------------------------------------------ doba, start, zdarzenia

        internal static void Lone596Daily()
        {
            try
            {
                var s = Settings.Current;
                if (s == null) return;
                var sb = new StringBuilder(500);
                sb.Append(Tag596).Append("dzien ").Append((int)CampaignTime.Now.ToDays).Append(" (klucze ").Append(s.NoLoneLordsInEnemyLand596 ? "TAK" : "NIE").Append('/')
                  .Append(s.EscortAfterArmyDispersed596 ? "TAK" : "NIE").Append(") | ")
                  .Append("pogranicze ").Append(_dA596.Count).Append(" (R1 ").Append(_dA1596.Count).Append(") / ziemia wroga ").Append(_dB596.Count).Append(" (R1 ").Append(_dB1596.Count).Append(')')
                  .Append(" | najazd ").Append(_dRaid596).Append(", oblezenie ").Append(_dSiege596).Append(", patrol ").Append(_dPatrol596).Append(", odsiecz ").Append(_dDef596)
                  .Append(", poscig ").Append(Volatile.Read(ref _vChase596) + _dEngT596)
                  .Append(" | zablokowane ").Append(_dZ596.Count).Append(", do domu ").Append(_dH596.Count).Append(", armia ").Append(_dG596.Count)
                  .Append(" | eskorta ").Append(_dE596).Append(" (dojechali ").Append(_de596).Append(')')
                  // ogon (szczegoly): godziny samotnych waznych, eskorta, 223/222/recenzja, przemyslenia, potkniecia
                  .Append(" | godzin: pogranicze ").Append(_dAh596).Append(", ziemia wroga ").Append(_dBh596)
                  .Append(" | poscig: inicjatywa ").Append(Volatile.Read(ref _vChase596)).Append(", mysl ").Append(_dEngT596)
                  .Append(" | eskorta: zakonczone ").Append(_dEnd596).Append(", bez eskorty w zasiegu ").Append(_dNoEsc596).Append(", ludzi eskorty ").Append(_dEscMen596)
                  .Append(", teraz eskortowanych ").Append(_escLord596.Count).Append(" (partii eskorty ").Append(_escBy596.Count).Append(')')
                  .Append(" | bez twierdzy w zasiegu ").Append(_dNoFort596).Append(", przemyslenia wymuszone ").Append(_dRethink596)
                  .Append(" | 223 bez odsieczy krolestwa (R1-R3 ponizej progu) ").Append(Volatile.Read(ref _vKin596))
                  .Append(", 222 wladcy/nastepcy pominieci jako lowcy ").Append(Volatile.Read(ref _v222596))
                  .Append(" | recenzja: zdjeci z eskorty (222/223) ").Append(_dDrop596).Append(", pogranicze bez wroga - bez eskorty ").Append(_dNoFoe596)
                  .Append(" | waznych w migawce ").Append(_l596.Count).Append(", potkniecia ").Append(Volatile.Read(ref _vStum596)).Append('.');
                Log.Info(sb.ToString());
            }
            catch (Exception e) { S596("Daily", e); }
            Lone596ClearDay();
        }

        internal static void Lone596Events(CampaignBehaviorBase owner)
        {
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(owner, DayProfile.Hr("LordEscort.Lone596", Lone596Hourly));
            CampaignEvents.ArmyDispersed.AddNonSerializedListener(owner, OnArmyDispersed596);
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(owner, (st, open, newOwner, oldOwner, capturer, detail) =>
            {
                try { if (st != null && st.IsFortification && _f596 != null) BuildForts596(); } catch (Exception e) { S596("OwnerChanged", e); }
            });
            CampaignEvents.MobilePartyDestroyed.AddNonSerializedListener(owner, (mp, pb) =>
            {
                try { if (mp != null) { _escBy596.Remove(mp); _rethink596.Remove(mp); } } catch { }
            });
        }

        /// <summary>SessionStart 223 (po 223 i 335): postfiks mysli Last (po ThinkPostfix 223) i inicjatywy Last (po 335), linia startu.</summary>
        internal static void Lone596SessionStart()
        {
            if (_h == null) _h = new Harmony("com.jeff.armoury.lordescort223");
            try
            {
                var m = AccessTools.Method(typeof(CampaignEventDispatcher), "AiHourlyTick", new[] { typeof(MobileParty), typeof(PartyThinkParams) });
                if (m == null) _h596Think = "BRAK (CampaignEventDispatcher.AiHourlyTick)";
                else if (_p596.Contains(m)) _h596Think = "TAK (juz wczesniej w tym procesie)";
                else { _h.Patch(m, postfix: new HarmonyMethod(typeof(LordEscort), nameof(Think596Postfix)) { priority = Priority.Last }); _p596.Add(m); _h596Think = "TAK"; }
            }
            catch (Exception e) { _h596Think = "wyjatek " + e.GetType().Name; S596("Patch.Think", e); }
            try
            {
                var m = _g335M;   // ten sam cel co 335 (PatchTarget.OfActive czynnego modelu)
                if (m == null) _h596Init = "BRAK (GetBestInitiativeBehavior - latka 335 nie wpieta)";
                else if (_p596.Contains(m)) _h596Init = "TAK (juz wczesniej w tym procesie)";
                else { _h.Patch(m, postfix: new HarmonyMethod(typeof(LordEscort), nameof(Init596Postfix)) { priority = Priority.Last }); _p596.Add(m); _h596Init = "TAK (" + (m.DeclaringType != null ? m.DeclaringType.Name : "?") + ")"; }
            }
            catch (Exception e) { _h596Init = "wyjatek " + e.GetType().Name; S596("Patch.Init", e); }
            try { BuildForts596(); _f596Day = (int)CampaignTime.Now.ToDays; } catch (Exception e) { S596("Start.Forts", e); }
            try
            {
                var s = Settings.Current;
                var fs = _f596;
                Log.Info(Tag596 + "start sesji | klucze: No Lone Lords In Enemy Land " + (s != null && s.NoLoneLordsInEnemyLand596 ? "TAK" : "NIE") + ", Escort After Army Dispersed "
                         + (s != null && s.EscortAfterArmyDispersed596 ? "TAK" : "NIE") + " | latki: mysl AI " + _h596Think + ", inicjatywa " + _h596Init
                         + " | twierdz " + (fs != null ? fs.St.Length : 0) + ", osad w tablicy ziemi " + (fs != null && fs.Near != null ? fs.Near.Count : 0)
                         + " | pogranicze: wroga twierdza blizej niz " + F1(_avg596) + " jedn. (srednia odleglosc dwoch najblizszych miast) | sam: sila z sojusznikami w "
                         + F1(CompanyRadius596) + " jedn. < " + F2(Edge596) + " x wrog w " + F0(Range) + " jedn. (najmniej sila wlasna) | eskorta najwyzej " + MaxEscorts596
                         + " partii, do " + (s != null ? ArmsFirst.WaitDays(s) : 12) + " dob.");
            }
            catch (Exception e) { S596("Start.Line", e); }
        }
    }
}
