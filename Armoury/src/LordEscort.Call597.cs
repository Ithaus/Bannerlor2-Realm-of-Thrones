using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.ObjectSystem;

namespace Armoury
{
    /// <summary>
    /// 597 WEZWANIE CHORASZYCH (Jeff 16.11: "jesli nawet jedzie sam i zobaczy wroga np. mnie, zobaczy Stark to wzywa swoich najblizszych choraszych aby go
    /// chronili i wszyscy sie zjezdzaja, KROL jest chroniony za wszelka cene!"; projekt docs/PROJEKT-594-KROL-NIE-JEZDZI-SAM.md, paczka 597). Klucz BannermenCallToLord597.
    /// Przyczyna (dekompilacja 1.4.8 + 335): gra nie zna "wezwania" - kazda partia mysli sama (AiPartyThinkBehavior.PartyHourlyAiTick :49-80, co 6 h), wrog dalej niz
    /// 3R nie istnieje dla inicjatywy (GetBestInitiativeBehavior), a 335 zbiera obroncow dopiero dla napastnika, ktory juz goni w 6R, w promieniu 22.5 jedn.
    /// i 2 h marszu; para "lacznie slabsza" odpada (Assign335) - wazny lord zostaje sam. Krol bywal obronca cudzej pary (Robb za Lanna Ryger przeciw Jeffowi).
    ///
    /// Regula (watek glowny, co godzine po migawce 596 - ta sama definicja waznego / samego / ziemi; watki AI tylko czytaja opublikowany slownik):
    ///  - WYZWALACZ: wazny (596: wladca, nastepca, glowa rodu z lennem i bez) poza armia albo wodz bez doczepionych, poza bitwa, twierdza, obozem, morzem,
    ///    widzi wroga w swoim SeeingRange (gracz jak kazdy wrog; partia lorda / armia od wodza / gracz, w polu, bez paktu 384), wrog moze go dogonic
    ///    (predkosc &gt;= 0.9 x jego - 591 CatchSpeed - albo go goni), a sila lokalna wroga (z sojusznikami w 2R, armia raz) &gt;= sila waznego z towarzyszami
    ///    w 22.5 jedn. / 1.3 (sam wobec niego - prog 530). Para waznego, ktora 335 porzucil (lacznie slabsza albo bez obroncow), przechodzi tu wprost
    ///    (napastnik 335, takze spoza wzroku).
    ///  - KOGO WZYWA: krol - lordow krolestwa; nastepca i glowa rodu - swoj rod, a gdy rod nie wystarcza (nastepca, glowa rodu z lennem) takze lordow krolestwa.
    ///    Zasieg doba drogi (CivilWorksFrontRange, linia prosta), najblizsi pierwsi, najwyzej 8 partii, az sila z wolajacym &gt;= 1.3 x sila napastnika.
    ///    Czlonek armii - wolany wodz armii (cala armia). Bez: bitwy, obozu oblezniczego, obrony oblezonej osady, najemnikow, rodu gracza, lowcow 222,
    ///    eskorty 596, par 335, slabych 223 (Exposed), glodnych / bez broni (p9), Strazy, Innych, prologu, innych waznych w wezwaniu.
    ///  - WEZWANI (postfiks Priority.Last mysli AI, po 596): EscortParty na wolajacego, ocena max(1, 1.2 x najlepsza) + 0.01 (pierwszenstwo nad zadaniami);
    ///    ustepuje tylko obronie oblezonej osady wlasnego rodu. Wodz armii (gra rozwiazuje armie przy EscortParty wodza - AiPartyThinkBehavior :135)
    ///    dostaje PatrolAroundPoint w punkcie wolajacego (patrol nie rozwiazuje armii).
    ///  - WOLAJACY: jedzie do najblizszego wezwanego, ktory jeszcze nie dojechal, a gdy wszyscy sa przy nim albo nikogo nie ma - do najblizszej twierdzy
    ///    swojej frakcji; tylko w kierunku odchylonym od wroga o wiecej niz 60 st. (jak 335, LordEscort.Guard335.cs:393), inaczej decyzja gry (ucieczka).
    ///  - INICJATYWA (postfiks Priority.Last GetBestInitiativeBehavior, po 596; para 335 ma pierwszenstwo): dopoki grupa (wolajacy + dojechani w 3R) &lt; 1.3 x
    ///    wrog - wolajacy nie atakuje napastnika, wezwany daleko od wolajacego najpierw do niego (nie wpada na wroga pojedynczo); grupa &gt;= 1.3 x wrog -
    ///    wolno atakowac razem (EngageParty na napastnika w 6R; zakaz zaczepiania 223 / p9 / 530 nie obowiazuje - GuardAllowsAttack).
    ///  - ARMIA: gdy przy wolajacym jest dojechany lord poza armia, a CanLordCreateArmy czynnego modelu (z 342 / BK) daje zgode - Kingdom.CreateArmy z
    ///    dojechanymi (Defender, cel - najblizsza twierdza swojej frakcji), proba najwyzej co 3 h.
    ///  - KONIEC: wrog 6 h poza wzrokiem, wolajacy w twierdzy nie-wroga, w armii albo w niewoli; najwyzej 3 doby.
    /// Poprawki 335 (mapa, ten sam klucz - LordEscort.Guard335.cs): wladca i nastepca nigdy obronca cudzej pary; glowa rodu (z lennem i bez) obronca cudzego
    /// rodu tylko, gdy grupa bez niego ma 1.3 x napastnik; napastnik = gracz - margines 1.3 zamiast 1.0 (P "sam da rade" i grupa broni); para waznego
    /// lacznie slabsza / bez obroncow - do 597.
    /// Linia doby: "597 wezwania: W (krol k, nastepca s, glowa rodu g) | wezwanych n, dojechalo d, sr. dojazd h | koniec: armia a / twierdza t / wrog odszedl o /
    /// pojmany przed dojazdem p | krol obronca cudzej pary 0 (zablokowane b)" + ogon.
    /// </summary>
    internal static partial class LordEscort
    {
        private const string Tag597 = "597 wezwania: ";
        private const float Edge597 = 1.3f;          // AiAttackEdgePercent 530 - przewaga lokalna, z ktora AI atakuje
        private const float Catch597 = 0.9f;         // 591 CatchSpeed: wrog dopadnie, gdy jego predkosc >= 0.9 x nasza
        private const double Lost597 = 6.0;          // godzin wroga poza wzrokiem - koniec
        private const double Max597 = 72.0;          // najwyzej 3 doby
        private const double ArmyTry597 = 3.0;       // proba zalozenia armii najwyzej co 3 h
        private const int MaxCalled597 = 8;

        private sealed class Call597
        {
            internal MobileParty Lord, Foe, Goal;
            internal Hero H;
            internal Settlement Fort;
            internal int Rank;                       // 1 krol, 2 nastepca, 3 glowa rodu
            internal double StartH, SeenH, ArmyH = -100;
            internal float FoeStr, Group;
            internal bool Strong, From335;
            internal bool ArmyMade;                  // recenzja 597: armie zalozyl 597 (koniec "armia" tylko wtedy albo przy doczepionych)
            internal MobileParty PrevGoal;           // recenzja 597: zmiana celu -> RethinkAtNextHourlyTick
            internal Settlement PrevFort;
            internal bool PrevStrong;
            internal readonly List<MobileParty> Called = new List<MobileParty>();
            internal readonly HashSet<MobileParty> Arrived = new HashSet<MobileParty>();
        }

        private sealed class Pub597 { internal int Kind; internal MobileParty Lord, Foe; internal bool Strong; internal float Group, FoeStr; }

        /// <summary>Recenzja 597: przerwa po koncu wezwania (limit 3 dob - 24 h na kazdego wroga; wrog odszedl - 12 h na tego samego wroga).</summary>
        private sealed class Cool597 { internal double Until; internal MobileParty Foe; }
        private const double CoolMax597 = 24.0, CoolLost597 = 12.0;
        private static readonly Dictionary<MobileParty, Cool597> _cool597 = new Dictionary<MobileParty, Cool597>();
        private static readonly Dictionary<MobileParty, double> _coolCalled597 = new Dictionary<MobileParty, double>();   // wezwany po limicie 3 dob - 24 h spokoju

        private static volatile Dictionary<MobileParty, Pub597> _pub597 = new Dictionary<MobileParty, Pub597>();
        private static readonly Dictionary<MobileParty, Call597> _call597 = new Dictionary<MobileParty, Call597>();
        private static readonly Dictionary<MobileParty, MobileParty> _callBy597 = new Dictionary<MobileParty, MobileParty>();
        private static readonly Dictionary<MobileParty, MobileParty> _hand597 = new Dictionary<MobileParty, MobileParty>();   // 335 -> 597 (P -> X), watek glowny
        private static string _h597Think = "nie wpieta", _h597Init = "nie wpieta";
        private static readonly HashSet<System.Reflection.MethodBase> _p597 = new HashSet<System.Reflection.MethodBase>();

        // doba (watek glowny)
        private static int _dW597, _dWk597, _dWs597, _dWg597, _dN597, _dD597, _dA597, _dT597, _dO597, _dP597, _dPp597, _dX597, _dGone597, _dNoCand597,
                           _dFrom335, _dArmyTry597, _dEx597, _dKingDef597, _dGo597, _dFort597, _dPeace597, _dCool597, _dRethink597, _dLeader597;
        private static double _dArrH597;
        private static readonly HashSet<MBGUID> _dBlk1597 = new HashSet<MBGUID>(), _dBlk2597 = new HashSet<MBGUID>(), _dCapR1597 = new HashSet<MBGUID>(), _dCapR2597 = new HashSet<MBGUID>();
        private static readonly HashSet<MBGUID> _dMargin597 = new HashSet<MBGUID>();   // recenzja 597: rozni lordowie (migawka 335 co 0.25 h liczyla te sama pare 4 razy)
        // watki AI / 335 (Interlocked)
        private static int _vEng597, _vHold597, _vGather597, _vAtk597, _vStum597;

        private static bool On597 { get { var s = Settings.Current; return s != null && s.BannermenCallToLord597; } }

        private static void S597(string where, Exception e)
        {
            Interlocked.Increment(ref _vStum597);
            Stumble("Call597." + where, e);
        }

        internal static void Call597Reset()
        {
            _pub597 = new Dictionary<MobileParty, Pub597>();
            _call597.Clear(); _callBy597.Clear(); _hand597.Clear(); _cool597.Clear(); _coolCalled597.Clear();
            Call597ClearDay();
        }

        private static void Call597ClearDay()
        {
            _dW597 = _dWk597 = _dWs597 = _dWg597 = _dN597 = _dD597 = _dA597 = _dT597 = _dO597 = _dP597 = _dPp597 = _dX597 = _dGone597 = _dNoCand597 = 0;
            _dFrom335 = _dArmyTry597 = _dEx597 = _dKingDef597 = _dGo597 = _dFort597 = 0;
            _dPeace597 = _dCool597 = _dRethink597 = _dLeader597 = 0;
            _dArrH597 = 0;
            _dBlk1597.Clear(); _dBlk2597.Clear(); _dCapR1597.Clear(); _dCapR2597.Clear(); _dMargin597.Clear();
            Interlocked.Exchange(ref _vEng597, 0); Interlocked.Exchange(ref _vHold597, 0); Interlocked.Exchange(ref _vGather597, 0);
            Interlocked.Exchange(ref _vAtk597, 0); Interlocked.Exchange(ref _vStum597, 0);
        }

        // ------------------------------------------------------------ dla 335 (watek glowny, Build335 / Assign335)

        /// <summary>335: wladca / nastepca nie jest obronca cudzej pary (klucz 597). Watek glowny.</summary>
        internal static bool NoRulerDefender597(Settings s, MobileParty d)
        {
            if (s == null || !s.BannermenCallToLord597 || d == null) return false;
            if (!Ransom178.IsRulerOrHeir(d.LeaderHero)) return false;
            _dBlk1597.Add(d.Id);
            return true;
        }

        /// <summary>335: glowa rodu (z lennem i bez) przy cudzym rodzie - obronca tylko warunkowo (grupa bez niego &gt;= 1.3 x napastnik). Watek glowny.</summary>
        internal static bool CondDefender597(Settings s, MobileParty d, MobileParty p)
        {
            if (s == null || !s.BannermenCallToLord597 || d == null || p == null || d.ActualClan == p.ActualClan) return false;
            var c = d.ActualClan;
            return c != null && c.Leader == d.LeaderHero;
        }

        internal static void CondDropped597(MobileParty d) { if (d != null) _dBlk2597.Add(d.Id); }

        /// <summary>335: margines napastnika - gracz 1.3 (klucz 597), reszta 1.0.</summary>
        internal static float Margin597(Settings s, MobileParty x) { return s != null && s.BannermenCallToLord597 && x != null && x.IsMainParty ? Edge597 : 1f; }

        internal static void Margin597Hit(MobileParty p) { if (p != null) _dMargin597.Add(p.Id); }

        /// <summary>Recenzja 597: wolajacy i wezwani nie sa obroncami par 335 (inaczej 335 ciagnie ich do innego napastnika wbrew mysli 597). Watek glowny.</summary>
        internal static bool Call597Busy(Settings s, MobileParty d)
        {
            if (s == null || !s.BannermenCallToLord597 || d == null) return false;
            return _call597.ContainsKey(d) || _callBy597.ContainsKey(d);
        }

        /// <summary>335: para waznego (596) lacznie slabsza albo bez obroncow - przekazana do 597 (napastnik X). Watek glowny.</summary>
        internal static void Hand597(MobileParty p, MobileParty x)
        {
            if (p == null || x == null || !On597) return;
            _hand597[p] = x;
        }

        /// <summary>335: wladca / nastepca jako obronca cudzej pary w migawce (przy kluczu TAK ma byc 0). Watek glowny.</summary>
        internal static void KingDefender597(MobileParty d)
        {
            if (d != null && Ransom178.IsRulerOrHeir(d.LeaderHero)) _dKingDef597++;
        }

        // ------------------------------------------------------------ miary

        private static float R597 { get { try { float r = Campaign.Current.Models.EncounterModel.GetEncounterJoiningRadius; return r > 0f ? r : 3f; } catch { return 3f; } } }

        private static bool Field597(MobileParty t)
        {
            return t != null && t.IsActive && t.CurrentSettlement == null && t.MapEvent == null && t.BesiegedSettlement == null && t.BesiegerCamp == null && !t.IsCurrentlyAtSea;
        }

        /// <summary>Wrog dla waznego: partia lorda (od wodza armii) albo gracz, w wojnie (596 - bez rozejmu krolestw 384), bez paktu 384, nie banda.</summary>
        private static bool Foe597(MobileParty t, MobileParty mp, IFaction f)
        {
            if (t == null || t == mp || !(t.IsLordParty || t.IsMainParty) || t.IsBandit) return false;
            if (t.AttachedTo != null || (t.Army != null && t.Army.LeaderParty != t)) return false;
            if (!Field597(t)) return false;
            if (!Hostile596(f, t.MapFaction)) return false;
            if (PrisonerTerms384.PactBlocks(mp, t)) return false;
            return true;
        }

        /// <summary>Sila lokalna wroga: X (armia od wodza) + wrogie partie lordow / gracz strony X w 2R od X (armia raz). Watek glowny.</summary>
        private static float FoeLocal597(MobileParty x, MobileParty mp, IFaction f, float R)
        {
            float s = Str596(x);
            Vec2 xp = x.GetPosition2D;
            HashSet<Army> seen = null;
            var data = MobileParty.StartFindingLocatablesAroundPosition(xp, 2f * R);
            for (var t = MobileParty.FindNextLocatable(ref data); t != null; t = MobileParty.FindNextLocatable(ref data))
            {
                if (t == x || !Foe597(t, mp, f) || xp.Distance(t.GetPosition2D) > 2f * R) continue;
                var a = t.Army;
                if (a != null)
                {
                    if (x.Army == a) continue;
                    if (seen == null) seen = new HashSet<Army>();
                    if (!seen.Add(a)) continue;
                }
                s += Str596(t);
            }
            return s;
        }

        /// <summary>Wrog moze dogonic waznego: goni go albo jest co najmniej 0.9 x tak szybki.</summary>
        private static bool CanCatch597(MobileParty t, MobileParty mp)
        {
            if (t.ShortTermTargetParty == mp || t.TargetParty == mp) return true;
            if (t.IsMainParty && Chasing(t, mp)) return true;
            float a = 0f, b = 0f;
            try { a = t.Speed; b = mp.Speed; } catch { }
            return a >= Catch597 * b;
        }

        /// <summary>Kierunek bezpieczny: cel w R albo kat cel / wrog &gt; 60 st. (jak 335, LordEscort.Guard335.cs:393).</summary>
        private static bool Safe597(Vec2 from, Vec2 to, Vec2 foe, float R)
        {
            Vec2 v = to - from, w = foe - from;
            float lv = v.Length, lw = w.Length;
            if (lv <= R || lw < 0.01f) return true;
            return Vec2.DotProduct(v * (1f / lv), w * (1f / lw)) < 0.5f;
        }

        /// <summary>Wezwany mozliwy: lord AI tej frakcji, nie gracz / jego rod / najemnik, wolny od bitwy, obozu, obrony oblezonej osady i innych rozkazow ochrony.</summary>
        /// <summary>Integracja 275: partia lub jej armia wiezie wladce krolestwa. Watek glowny.</summary>
        private static bool RulerIn597(MobileParty t)
        {
            if (t.LeaderHero != null && t.LeaderHero.IsKingdomLeader) return true;
            var a = t.Army;
            if (a == null) return false;
            foreach (var x in a.Parties) if (x != null && x.LeaderHero != null && x.LeaderHero.IsKingdomLeader) return true;
            return false;
        }

        private static bool CallOk597(MobileParty t, MobileParty lord)
        {
            if (t == null || t == lord || !t.IsActive || !t.IsLordParty || t.IsMainParty || t.IsDisbanding || t.LeaderHero == null || t.MapFaction != lord.MapFaction) return false;
            if (t.AttachedTo != null || (t.Army != null && t.Army.LeaderParty != t)) return false;
            if (t.Army != null && MobileParty.MainParty != null && MobileParty.MainParty.Army == t.Army) return false;
            var c = t.ActualClan;
            if (c == null || c == Clan.PlayerClan || c.IsUnderMercenaryService || c.IsBanditFaction) return false;
            if (t.MapEvent != null || t.BesiegedSettlement != null || t.BesiegerCamp != null || t.IsCurrentlyAtSea != lord.IsCurrentlyAtSea) return false;
            if (t.CurrentSettlement != null && t.CurrentSettlement.SiegeEvent != null) return false;
            if (t.Party.IsStarving || ArmsFirst.Unready(t) || ArmsFirst.CapTripActive(t) || Exposed(t)) return false;
            if (RescueHunt.HasOrder596(t) || RescueHunt.Hosts596(t)) return false;
            if (Prologue.Scripted(t) || Undead.Party(t) || CrownGifts.IsWatchParty(t)) return false;
            if (_callBy597.ContainsKey(t) || _call597.ContainsKey(t) || _escBy596.ContainsKey(t) || _escLord596.ContainsKey(t) || Guard335Busy(t)) return false;
            return true;
        }

        // ------------------------------------------------------------ godzina (watek glowny, po 596)

        private static void Call597Hourly()
        {
            var s = Settings.Current;
            if (s == null || Campaign.Current == null) return;
            if (!s.BannermenCallToLord597)
            {
                if (_call597.Count > 0 || _callBy597.Count > 0 || _pub597.Count > 0) { _call597.Clear(); _callBy597.Clear(); _pub597 = new Dictionary<MobileParty, Pub597>(); }
                _hand597.Clear(); _cool597.Clear(); _coolCalled597.Clear();
                return;
            }
            double now = Math.Floor(CampaignTime.Now.ToHours);
            float R = R597;
            try { PruneCool597(now); } catch (Exception e) { S597("Cool", e); }
            if (_call597.Count > 0) { try { Keep597(now, R); } catch (Exception e) { S597("Keep", e); } }
            try { Trigger597(s, now, R); } catch (Exception e) { S597("Trigger", e); }
            _hand597.Clear();
            try { Publish597(); } catch (Exception e) { S597("Publish", e); }
        }

        /// <summary>Recenzja 597: wygasle przerwy usuwane (slowniki male - kilka wpisow). Watek glowny.</summary>
        private static void PruneCool597(double now)
        {
            if (_cool597.Count > 0)
            {
                List<MobileParty> rm = null;
                foreach (var kv in _cool597) if (kv.Key == null || !kv.Key.IsActive || now >= kv.Value.Until) { if (rm == null) rm = new List<MobileParty>(); rm.Add(kv.Key); }
                if (rm != null) foreach (var p in rm) _cool597.Remove(p);
            }
            if (_coolCalled597.Count > 0)
            {
                List<MobileParty> rm = null;
                foreach (var kv in _coolCalled597) if (kv.Key == null || !kv.Key.IsActive || now >= kv.Value) { if (rm == null) rm = new List<MobileParty>(); rm.Add(kv.Key); }
                if (rm != null) foreach (var p in rm) _coolCalled597.Remove(p);
            }
        }

        private static void Trigger597(Settings s, double now, float R)
        {
            var map = _l596;
            if (map == null || map.Count == 0) return;
            foreach (var kv in map)
            {
                var mp = kv.Key;
                var l = kv.Value;
                try
                {
                    if (mp == null || !mp.IsActive || _call597.ContainsKey(mp) || _callBy597.ContainsKey(mp) || _escBy596.ContainsKey(mp)) continue;
                    if (mp.MapEvent != null || mp.BesiegedSettlement != null || mp.BesiegerCamp != null || mp.IsCurrentlyAtSea) continue;
                    // recenzja 597: wodz armii bez doczepionych (np. krol zbiera armie, czlonkowie daleko) jest sam jak w 596 - tez wzywa
                    if (mp.Army != null && (mp.Army.LeaderParty != mp || (mp.AttachedParties != null && mp.AttachedParties.Count > 0))) continue;
                    // recenzja 597: przerwa po koncu wezwania (limit - kazdy wrog, wrog odszedl - ten sam wrog)
                    MobileParty banned = null;
                    Cool597 cl;
                    if (_cool597.TryGetValue(mp, out cl) && now < cl.Until)
                    {
                        if (cl.Foe == null) { _dCool597++; continue; }
                        banned = cl.Foe;
                    }
                    var cs = mp.CurrentSettlement;
                    if (cs != null && (cs.IsFortification || cs.SiegeEvent != null)) continue;
                    if (RescueHunt.HasOrder596(mp) || RescueHunt.Hosts596(mp)) continue;
                    var h = mp.LeaderHero;
                    if (h == null || h.IsPrisoner) continue;
                    var f = mp.MapFaction;
                    Vec2 pos = mp.GetPosition2D;
                    MobileParty foe = null;
                    float foeStr = 0f;
                    bool from335 = false;
                    MobileParty hx;
                    if (_hand597.TryGetValue(mp, out hx) && hx != null && hx != banned && Foe597(hx, mp, f))
                    {
                        foe = hx; foeStr = FoeLocal597(hx, mp, f, R); from335 = true;
                    }
                    else
                    {
                        float see = 12f;
                        try { see = mp.SeeingRange; } catch { }
                        var data = MobileParty.StartFindingLocatablesAroundPosition(pos, see);
                        for (var t = MobileParty.FindNextLocatable(ref data); t != null; t = MobileParty.FindNextLocatable(ref data))
                        {
                            if (t == banned || !Foe597(t, mp, f) || pos.Distance(t.GetPosition2D) > see || !CanCatch597(t, mp)) continue;
                            float st = FoeLocal597(t, mp, f, R);
                            if (st > foeStr) { foeStr = st; foe = t; }
                        }
                    }
                    if (foe == null) continue;
                    if (!(l.Own < Edge597 * foeStr)) continue;            // z towarzyszami w 22.5 ma 1.3 x wroga - nie jest sam
                    if (mp.Army != null) _dLeader597++;
                    Start597(s, mp, h, l, foe, foeStr, from335, now, R);
                }
                catch (Exception e) { S597("Trigger.Party", e); }
            }
        }

        private static void Start597(Settings s, MobileParty lord, Hero h, L596 l, MobileParty foe, float foeStr, bool from335, double now, float R)
        {
            var k = lord.MapFaction as Kingdom;
            bool king = k != null && k.Leader == h;
            int rank = king ? 1 : (l.Rank == 1 ? 2 : 3);
            var c = new Call597 { Lord = lord, H = h, Foe = foe, FoeStr = foeStr, Rank = rank, StartH = now, SeenH = now, From335 = from335 };
            float need = Edge597 * foeStr, have = Str596(lord);
            var clan = lord.ActualClan;
            Vec2 pos = lord.GetPosition2D;
            float r2 = Range * Range;
            var own = new List<KeyValuePair<MobileParty, float>>();
            var realm = new List<KeyValuePair<MobileParty, float>>();
            bool ext = !king && (l.Rank == 1 || l.Rank == 2);       // nastepca i glowa rodu z lennem - krolestwo, gdy rod nie wystarcza
            var seenArmy = new HashSet<Army>();
            foreach (var t0 in MobileParty.AllLordParties)
            {
                try
                {
                    var t = t0;
                    if (t == null || t == lord || t.MapFaction != lord.MapFaction) continue;
                    if (t.Army != null && t.Army.LeaderParty != t) t = t.Army.LeaderParty;   // czlonek armii - wolany wodz armii
                    if (t == null || t == lord) continue;
                    float dd = pos.DistanceSquared(t.GetPosition2D);          // recenzja 597: tania odleglosc przed CallOk597
                    if (dd > r2) continue;
                    var ta = t.Army;
                    if (ta != null && !seenArmy.Add(ta)) continue;
                    // recenzja 597: armia idaca oblegac nie jest wolana przez nastepce / glowe rodu (krol - za wszelka cene, ale po samotnych lordach)
                    if (ta != null && !king && ta.ArmyType == Army.ArmyTypes.Besieger) continue;
                    // integracja 275: wladca nie jest obronca cudzej pary (335/597) - nastepca / glowa rodu nie wola krola ani armii, w ktorej jedzie krol (604)
                    if (!king && RulerIn597(t)) continue;
                    double cu;
                    if (_coolCalled597.TryGetValue(t, out cu) && now < cu) continue;
                    if (!CallOk597(t, lord)) continue;
                    // recenzja 597: najpierw samotni lordowie, armie dopiero gdy ich sila nie wystarcza (front nie staje)
                    float key = ta != null ? dd + 1e7f : dd;                 // dd <= 300^2 - dokladnosc float zachowana
                    if (king || t.ActualClan == clan) own.Add(new KeyValuePair<MobileParty, float>(t, key));
                    else if (ext) realm.Add(new KeyValuePair<MobileParty, float>(t, key));
                }
                catch (Exception e) { S597("Start.Cand", e); }
            }
            own.Sort((a, b) => a.Value.CompareTo(b.Value));
            foreach (var x in own) { if (have >= need || c.Called.Count >= MaxCalled597) break; c.Called.Add(x.Key); have += Str596(x.Key); }
            if (have < need && realm.Count > 0)
            {
                realm.Sort((a, b) => a.Value.CompareTo(b.Value));
                foreach (var x in realm) { if (have >= need || c.Called.Count >= MaxCalled597) break; c.Called.Add(x.Key); have += Str596(x.Key); }
            }
            _call597[lord] = c;
            _dW597++;
            if (rank == 1) _dWk597++; else if (rank == 2) _dWs597++; else _dWg597++;
            if (from335) _dFrom335++;
            if (c.Called.Count == 0) _dNoCand597++;
            _dN597 += c.Called.Count;
            foreach (var t in c.Called)
            {
                _callBy597[t] = lord;
                try { t.Ai.RethinkAtNextHourlyTick = true; } catch { }
            }
            try { lord.Ai.RethinkAtNextHourlyTick = true; } catch { }
            Goal597(c, R);
            c.PrevGoal = c.Goal; c.PrevFort = c.Fort; c.PrevStrong = c.Strong;
            if (_dEx597 < MaxExamples)
            {
                _dEx597++;
                var sb = new StringBuilder(400);
                sb.Append(Tag597).Append("wezwanie - ").Append(Hn(h)).Append(" (").Append(rank == 1 ? "krol" : (rank == 2 ? "nastepca" : "glowa rodu")).Append(", ")
                  .Append(l.Cat == 2 ? "ziemia wroga" : (l.Cat == 1 ? "pogranicze" : "ziemia wlasna")).Append(", sila z towarzyszami ").Append(F0(l.Own)).Append(") widzi ")
                  .Append(foe.IsMainParty ? "gracza" : Nm(foe)).Append(" (sila lokalna ").Append(F0(foeStr)).Append(from335 ? ", para 335" : "").Append(") | wezwanych ")
                  .Append(c.Called.Count).Append(": ");
                for (int i = 0; i < c.Called.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    var t = c.Called[i];
                    sb.Append(Hn(t.LeaderHero)).Append(t.Army != null ? " (armia)" : "").Append(' ').Append(F0(pos.Distance(t.GetPosition2D)));
                }
                sb.Append(" | razem ").Append(F0(have)).Append(have >= need ? " >= " : " < ").Append(F0(need)).Append(" | jedzie do ")
                  .Append(c.Goal != null ? Hn(c.Goal.LeaderHero) : (c.Fort != null ? Sn(c.Fort) : "- (decyzja gry)")).Append('.');
                Log.Info(sb.ToString());
            }
        }

        /// <summary>Cel wolajacego: najblizszy niedojechany wezwany w bezpiecznym kierunku, inaczej najblizsza twierdza swojej frakcji (bez oblezenia) w bezpiecznym kierunku.</summary>
        private static void Goal597(Call597 c, float R)
        {
            c.Goal = null; c.Fort = null;
            var lord = c.Lord;
            Vec2 pos = lord.GetPosition2D, fp = c.Foe != null && c.Foe.IsActive ? c.Foe.GetPosition2D : pos;
            float bd = float.MaxValue;
            foreach (var t in c.Called)
            {
                if (t == null || !t.IsActive || c.Arrived.Contains(t)) continue;
                Vec2 tp = t.GetPosition2D;
                if (!Safe597(pos, tp, fp, R)) continue;
                float d = pos.DistanceSquared(tp);
                if (d < bd) { bd = d; c.Goal = t; }
            }
            if (c.Goal != null) return;
            var f = lord.MapFaction;
            float lim = 4f * Range * Range;
            bd = float.MaxValue;
            foreach (var tw in Town.AllFiefs)
            {
                var st = tw != null ? tw.Settlement : null;
                if (st == null || st.MapFaction != f || st.IsUnderSiege) continue;
                Vec2 sp = st.GetPosition2D;
                float d = pos.DistanceSquared(sp);
                if (d > lim || d >= bd || !Safe597(pos, sp, fp, R)) continue;
                bd = d; c.Fort = st;
            }
        }

        /// <summary>Przeglad wezwan: dojazd, sila grupy, armia, koniec. Watek glowny.</summary>
        private static void Keep597(double now, float R)
        {
            List<MobileParty> end = null;
            foreach (var kv in _call597)
            {
                var lord = kv.Key; var c = kv.Value;
                int why = 0;   // 1 armia, 2 twierdza, 3 wrog odszedl, 4 pojmany, 5 limit 3 dob, 6 zniknal, 7 pokoj / rozejm / pakt z wrogiem
                try
                {
                    var h = c.H;
                    var la = lord.Army;
                    if (h != null && h.IsPrisoner) why = 4;
                    else if (h == null || !h.IsAlive || !lord.IsActive || lord.LeaderHero != h) why = 6;
                    // recenzja 597: wodz armii bez doczepionych wola dalej - koniec "armia" przy armii 597, cudzej armii albo doczepionych
                    else if (la != null && (c.ArmyMade || la.LeaderParty != lord || (lord.AttachedParties != null && lord.AttachedParties.Count > 0))) why = 1;
                    else if (c.Foe != null && (!Hostile596(lord.MapFaction, c.Foe.MapFaction) || PrisonerTerms384.PactBlocks(lord, c.Foe))) why = 7;   // recenzja 597
                    else if (lord.CurrentSettlement != null && lord.CurrentSettlement.IsFortification && !Hostile596(lord.MapFaction, lord.CurrentSettlement.MapFaction)) why = 2;
                    else if (now - c.StartH >= Max597) why = 5;
                    if (why == 0)
                    {
                        var x = c.Foe;
                        Vec2 pos = lord.GetPosition2D;
                        float see = 12f;
                        try { see = lord.SeeingRange; } catch { }
                        bool seen = x != null && x.IsActive && x.CurrentSettlement == null && x.IsCurrentlyAtSea == lord.IsCurrentlyAtSea && pos.Distance(x.GetPosition2D) <= see;
                        if (seen)
                        {
                            c.SeenH = now;
                            if (x.MapEvent == null) c.FoeStr = FoeLocal597(x, lord, lord.MapFaction, R);
                        }
                        else if (now - c.SeenH >= Lost597) why = 3;
                    }
                    // wezwani: odpadli, dojazd
                    for (int i = c.Called.Count - 1; i >= 0; i--)
                    {
                        var t = c.Called[i];
                        bool bad = t == null || !t.IsActive || t.LeaderHero == null || t.LeaderHero.IsPrisoner || t.MapFaction != lord.MapFaction
                                   || (t.Army != null && t.Army.LeaderParty != t && t.Army != lord.Army) || Exposed(t) || RescueHunt.HasOrder596(t);
                        // 620 (F1): wodz odplynal (na morzu / zaokretowuje sie) albo stoi na innej wyspie, a wezwany na ladzie bez statkow - nie dojedzie, wezwanie konczy sie
                        if (!bad && t != null && Sea620.ReachOn && Sea620.Unreachable(t, lord))
                        {
                            bad = true;
                            System.Threading.Interlocked.Increment(ref Sea620.DCall597);
                            FleetTrace.Note(t, "597", "wezwanie zakonczone: wodz " + Sea620.Nm(lord) + " na morzu / inna wyspa");
                        }
                        if (bad)
                        {
                            c.Called.RemoveAt(i); c.Arrived.Remove(t);
                            if (t != null) { _callBy597.Remove(t); _dGone597++; }
                            continue;
                        }
                        if (why == 0 && !c.Arrived.Contains(t) && lord.GetPosition2D.Distance(t.GetPosition2D) <= 3f * R)
                        {
                            c.Arrived.Add(t);
                            _dD597++;
                            _dArrH597 += now - c.StartH;
                        }
                    }
                    if (why == 0)
                    {
                        float g = Str596(lord);
                        foreach (var t in c.Arrived) if (t != null && t.IsActive && lord.GetPosition2D.Distance(t.GetPosition2D) <= 3f * R) g += Str596(t);
                        c.Group = g;
                        c.Strong = g >= Edge597 * c.FoeStr;
                        if (TryArmy597(c, now)) { c.ArmyMade = true; why = 1; }
                    }
                    if (why == 0)
                    {
                        Goal597(c, R);
                        // recenzja 597: partia spoza armii mysli co 6 h - nowy cel / zmiana sily grupy od razu w nastepnej godzinie
                        if (c.Goal != c.PrevGoal || c.Fort != c.PrevFort || c.Strong != c.PrevStrong)
                        {
                            try { lord.Ai.RethinkAtNextHourlyTick = true; _dRethink597++; } catch { }
                            c.PrevGoal = c.Goal; c.PrevFort = c.Fort; c.PrevStrong = c.Strong;
                        }
                    }
                }
                catch (Exception e) { S597("Keep.Call", e); why = 6; }
                if (why == 0) continue;
                if (end == null) end = new List<MobileParty>();
                end.Add(lord);
                switch (why)
                {
                    case 1: _dA597++; break;
                    case 2: _dT597++; break;
                    case 3: _dO597++; break;
                    case 4: _dP597++; if (c.Arrived.Count == 0) _dPp597++; break;
                    case 5: _dX597++; break;
                    case 7: _dPeace597++; break;
                    default: _dGone597++; break;
                }
                // recenzja 597: przerwa - po limicie 3 dob 24 h na kazdego wroga (i wezwani 24 h wolni), po odejsciu wroga 12 h na tego samego wroga
                if (why == 5) _cool597[lord] = new Cool597 { Until = now + CoolMax597, Foe = null };
                else if (why == 3 && c.Foe != null) _cool597[lord] = new Cool597 { Until = now + CoolLost597, Foe = c.Foe };
            }
            if (end == null) return;
            foreach (var lord in end)
            {
                Call597 c;
                if (!_call597.TryGetValue(lord, out c)) continue;
                _call597.Remove(lord);
                Cool597 cl;
                bool rest = _cool597.TryGetValue(lord, out cl) && cl.Foe == null && cl.Until > now;
                foreach (var t in c.Called)
                {
                    MobileParty who;
                    if (t != null && rest) _coolCalled597[t] = now + CoolMax597;
                    if (t != null && _callBy597.TryGetValue(t, out who) && who == lord) _callBy597.Remove(t);
                    try { if (t != null && t.IsActive) t.Ai.RethinkAtNextHourlyTick = true; } catch { }
                }
                try { if (lord.IsActive) lord.Ai.RethinkAtNextHourlyTick = true; } catch { }
            }
        }

        /// <summary>Armia z dojechanych: CanLordCreateArmy czynnego modelu (z 342 / BK) = tak -&gt; Kingdom.CreateArmy (Defender, cel - najblizsza twierdza frakcji).
        /// Tylko dojechani poza armia, ktorych model dopuszcza. Watek glowny.</summary>
        private static bool TryArmy597(Call597 c, double now)
        {
            var lord = c.Lord;
            if (lord.Army != null || now - c.ArmyH < ArmyTry597) return false;
            bool any = false;
            foreach (var t in c.Arrived) if (t != null && t.IsActive && t.Army == null) { any = true; break; }
            if (!any) return false;
            c.ArmyH = now;
            var k = lord.MapFaction as Kingdom;
            if (k == null) return false;
            _dArmyTry597++;
            try
            {
                var model = Campaign.Current.Models.ArmyManagementCalculationModel;
                MBList<MobileParty> possible;
                if (model == null || !model.CanLordCreateArmy(lord, out possible) || possible == null) return false;
                var members = new MBList<MobileParty>();
                foreach (var t in c.Arrived) if (t != null && t.IsActive && t.Army == null && possible.Contains(t)) members.Add(t);
                if (members.Count == 0) return false;
                Settlement target = c.Fort;
                if (target == null)
                {
                    float bd = float.MaxValue;
                    Vec2 pos = lord.GetPosition2D;
                    foreach (var tw in Town.AllFiefs)
                    {
                        var st = tw != null ? tw.Settlement : null;
                        if (st == null || st.MapFaction != k || st.IsUnderSiege) continue;
                        float d = pos.DistanceSquared(st.GetPosition2D);
                        if (d < bd) { bd = d; target = st; }
                    }
                }
                if (target == null) return false;
                k.CreateArmy(c.H, target, Army.ArmyTypes.Defender, members);
                return lord.Army != null;
            }
            catch (Exception e) { S597("Army", e); return false; }
        }

        /// <summary>Publikacja dla watkow AI: wolajacy (1) i wezwani (2), nowe obiekty w calosci.</summary>
        private static void Publish597()
        {
            var map = new Dictionary<MobileParty, Pub597>(_call597.Count * 4 + 1);
            foreach (var kv in _call597)
            {
                var c = kv.Value;
                map[kv.Key] = new Pub597 { Kind = 1, Lord = kv.Key, Foe = c.Foe, Strong = c.Strong, Group = c.Group, FoeStr = c.FoeStr };
                foreach (var t in c.Called) if (t != null) map[t] = new Pub597 { Kind = 2, Lord = kv.Key, Foe = c.Foe, Strong = c.Strong, Group = c.Group, FoeStr = c.FoeStr };
            }
            _pub597 = map;
        }

        // ------------------------------------------------------------ mysl (watek glowny, postfiks Last po 596)

        /// <summary>Postfiks Priority.Last CampaignEventDispatcher.AiHourlyTick (po 596): wezwani do wolajacego, wolajacy do wezwanego / twierdzy. Nie rzuca.</summary>
        public static void Think597Postfix(MobileParty party, PartyThinkParams partyThinkParams)
        {
            if (party == null || partyThinkParams == null || !party.IsLordParty || party.IsMainParty) return;
            if (_call597.Count == 0) return;
            try
            {
                var s = Settings.Current;
                if (s == null || !s.BannermenCallToLord597) return;
                var scores = partyThinkParams.AIBehaviorScores;
                if (scores == null || partyThinkParams.DoNotChangeBehavior) return;
                if (party.MapEvent != null || party.BesiegedSettlement != null || party.BesiegerCamp != null || party.IsCurrentlyAtSea) return;
                MobileParty lord;
                if (_callBy597.TryGetValue(party, out lord))
                {
                    if (lord == null || !lord.IsActive) return;
                    if (party.CurrentSettlement != null && party.CurrentSettlement.SiegeEvent != null) return;
                    AimCalled597(party, partyThinkParams, scores, lord);
                    return;
                }
                Call597 c;
                if (!_call597.TryGetValue(party, out c)) return;
                if (party.Army != null && party.Army.LeaderParty != party) return;
                if (c.Strong) return;                                       // grupa silna - decyzja gry (inicjatywa: wolno atakowac razem)
                float other = 0f;
                for (int i = 0; i < scores.Count; i++) if (scores[i].Item2 > other) other = scores[i].Item2;
                if (c.Goal != null && c.Goal.IsActive)
                {
                    // recenzja 597: wodz armii - EscortParty rozwiazuje armie (AiPartyThinkBehavior :131), wiec patrol w punkcie wezwanego
                    if (party.Army != null)
                        partyThinkParams.AddBehaviorScore((new AIBehaviorData(c.Goal.Position, AiBehavior.PatrolAroundPoint, MobileParty.NavigationType.Default, false, false, false),
                                                           Math.Max(1f, ArmsFirst.Edge * other) + 0.01f));
                    else AimEscort(partyThinkParams, scores, c.Goal, other);
                    _dGo597++;
                }
                else if (c.Fort != null) { Aim(partyThinkParams, scores, c.Fort, other); _dFort597++; }
            }
            catch (Exception e) { S597("Think", e); }
        }

        /// <summary>Wezwany: EscortParty na wolajacego (wodz armii - PatrolAroundPoint w jego punkcie, bo EscortParty rozwiazuje armie), ocena max(1, 1.2 x najlepsza)
        /// + 0.01; ustepuje tylko obronie oblezonej osady wlasnego rodu. Watek glowny.</summary>
        private static void AimCalled597(MobileParty party, PartyThinkParams p, MBReadOnlyList<(AIBehaviorData, float)> scores, MobileParty lord)
        {
            var clan = party.ActualClan;
            var fac = party.MapFaction;
            bool army = party.Army != null && party.Army.LeaderParty == party;
            // recenzja 597: przy wezwaniu nastepcy / glowy rodu wezwany ustepuje obronie kazdej oblezonej osady swojej frakcji; przy krolu - tylko wlasnego rodu
            Call597 cc;
            bool king = _call597.TryGetValue(lord, out cc) && cc.Rank == 1;
            float other = 0f, ownSiege = -1f;
            for (int i = 0; i < scores.Count; i++)
            {
                var d = scores[i].Item1;
                float v = scores[i].Item2;
                if (!army && d.AiBehavior == AiBehavior.EscortParty && ReferenceEquals(d.Party, lord)) continue;
                var st = d.Party as Settlement;
                if (d.AiBehavior == AiBehavior.DefendSettlement && st != null && st.IsUnderSiege && (st.OwnerClan == clan || (!king && st.MapFaction == fac)) && v > ownSiege) ownSiege = v;
                if (v > other) other = v;
            }
            if (ownSiege >= 0f && ownSiege >= other) return;
            float nv = Math.Max(1f, ArmsFirst.Edge * other) + 0.01f;
            if (army)
            {
                p.AddBehaviorScore((new AIBehaviorData(lord.Position, AiBehavior.PatrolAroundPoint, MobileParty.NavigationType.Default, false, false, false), nv));
                return;
            }
            for (int i = 0; i < scores.Count; i++)
            {
                var d = scores[i].Item1;
                if (d.AiBehavior != AiBehavior.EscortParty || !ReferenceEquals(d.Party, lord)) continue;
                if (scores[i].Item2 > -1f && scores[i].Item2 < nv) Set596(p, scores, i, nv);
                return;
            }
            p.AddBehaviorScore((new AIBehaviorData(lord, AiBehavior.EscortParty, MobileParty.NavigationType.Default, false, false, false), nv));
        }

        // ------------------------------------------------------------ inicjatywa (watki AI)

        /// <summary>Postfiks Priority.Last GetBestInitiativeBehavior (po 596): grupa slabsza - bez ataku na napastnika, wezwany najpierw do wolajacego; grupa &gt;= 1.3 x
        /// wrog - atak razem. Para 335 ma pierwszenstwo. Tylko odczyt. Nie rzuca.</summary>
        public static void Init597Postfix(MobileParty __0, ref AiBehavior __1, ref MobileParty __2, ref float __3)
        {
            if (__0 == null) return;
            var map = _pub597;
            if (map.Count == 0) return;
            try
            {
                Pub597 g;
                if (!map.TryGetValue(__0, out g)) return;
                if (Guard335Busy(__0)) return;
                var x = g.Foe;
                var lord = g.Lord;
                if (x == null || lord == null || !lord.IsActive) return;
                if (!Hostile596(__0.MapFaction, x.MapFaction)) return;    // recenzja 597: pokoj / rozejm w trakcie godziny - bez ataku (Keep597 konczy wezwanie)
                float R = 3f;
                try { R = Campaign.Current.Models.EncounterModel.GetEncounterJoiningRadius; } catch { }
                bool foeOk = x.IsActive && x.CurrentSettlement == null && x.IsCurrentlyAtSea == __0.IsCurrentlyAtSea;
                bool atFoe = __2 != null && (__2 == x || (x.Army != null && __2.Army == x.Army)) && (__1 == AiBehavior.EngageParty || __1 == AiBehavior.GoAroundParty);
                Vec2 lp = lord.GetPosition2D;
                bool near = g.Kind == 1 || __0.GetPosition2D.Distance(lp) <= 3f * R;
                bool strong = StrongNow597(g, x);                         // recenzja 597: 1.3 z biezacej sily wroga (posilki w ciagu godziny)
                bool flee = __1 == AiBehavior.FleeToPoint || __1 == AiBehavior.FleeToGate || __1 == AiBehavior.FleeToParty;
                // recenzja 597: "wolno atakowac", nie "musi" - wymuszenie tylko u wezwanego przy wolajacym i nie zamiast ucieczki; wolajacy (krol) decyduje sam
                if (g.Kind == 2 && strong && near && !flee && foeOk && lp.Distance(x.GetPosition2D) <= 6f * R)
                {
                    if (atFoe && __3 > 1f) return;
                    __1 = AiBehavior.EngageParty; __2 = x; __3 = Math.Max(__3, 1f) + 0.01f;
                    Interlocked.Increment(ref _vEng597);
                    return;
                }
                if (g.Kind == 1)
                {
                    if (atFoe && !strong) { __1 = AiBehavior.None; __2 = null; __3 = 0f; Interlocked.Increment(ref _vHold597); }   // nie atakuje przed zebraniem
                    return;
                }
                // wezwany daleko od wolajacego: atak (na napastnika albo inny cel) zamieniony na dojazd do wolajacego - nie wpada pojedynczo
                if (!near && __3 > 1f && (__1 == AiBehavior.EngageParty || __1 == AiBehavior.GoAroundParty) && (atFoe || !strong))
                {
                    __1 = AiBehavior.EscortParty; __2 = lord; __3 = Math.Max(__3, 1f) + 0.01f;
                    Interlocked.Increment(ref _vGather597);
                }
            }
            catch { Interlocked.Increment(ref _vStum597); }
        }

        /// <summary>GuardAllowsAttack (watki AI): wolajacy i dojechani wobec napastnika, gdy grupa ma 1.3 x wroga.</summary>
        internal static bool Call597AllowsAttack(MobileParty p, MobileParty t)
        {
            var map = _pub597;
            if (map.Count == 0 || p == null || t == null) return false;
            Pub597 g;
            if (!map.TryGetValue(p, out g) || !g.Strong || g.Foe == null) return false;
            if (t != g.Foe && !(t.Army != null && t.Army == g.Foe.Army)) return false;
            if (!Hostile596(p.MapFaction, t.MapFaction) || !StrongNow597(g, g.Foe)) return false;   // recenzja 597: pokoj w trakcie godziny, posilki wroga
            Interlocked.Increment(ref _vAtk597);
            return true;
        }

        /// <summary>Recenzja 597: grupa (z ostatniej godziny) &gt;= 1.3 x wieksza z: sila lokalna z godziny, biezaca sila napastnika (armia od wodza). Tylko odczyt.</summary>
        private static bool StrongNow597(Pub597 g, MobileParty x)
        {
            if (!g.Strong) return false;
            float fs = g.FoeStr, cur = x != null ? Str596(x) : 0f;
            if (cur > fs) fs = cur;
            return g.Group >= Edge597 * fs;
        }

        // ------------------------------------------------------------ pojmanie, doba, start

        /// <summary>LordEscort.OnPrisonerTaken: pojmani R1 / R2 przez krolestwa (porownanie A/B, takze przy kluczu NIE).</summary>
        internal static void Call597Captured(PartyBase capturer, Hero h)
        {
            try
            {
                if (h == null || capturer == null) return;
                var cf = capturer.MapFaction;
                if (cf == null || !cf.IsKingdomFaction) return;
                var clan = h.Clan;
                if (clan == null || clan == Clan.PlayerClan || clan.IsBanditFaction) return;
                int kind;
                int r = RankOf(h, clan, out kind);
                if (r == 1) _dCapR1597.Add(h.Id);
                else if (r == 2) _dCapR2597.Add(h.Id);
            }
            catch { }
        }

        /// <summary>615e (CanonWarWatch, watek glowny, tylko odczyt): stan wezwania 597 tej partii - jako wolajacy (TRWA / przerwa) albo wezwany. Nie rzuca.</summary>
        internal static string Watch597(MobileParty lord, out bool active)
        {
            active = false;
            try
            {
                if (lord == null) return "-";
                double now = Math.Floor(CampaignTime.Now.ToHours);
                var sb = new StringBuilder(200);
                Call597 c;
                if (_call597.TryGetValue(lord, out c) && c != null)
                {
                    active = true;
                    int arr = 0;
                    foreach (var t in c.Called) if (t != null && c.Arrived.Contains(t)) arr++;
                    sb.Append("TRWA (").Append(c.Rank == 1 ? "krol" : c.Rank == 2 ? "nastepca" : "glowa rodu").Append(", od ").Append(F0(now - c.StartH)).Append(" h")
                      .Append(", wrog ").Append(Nm(c.Foe)).Append(" sila ").Append(F0(c.FoeStr)).Append(", grupa ").Append(F0(c.Group)).Append(c.Strong ? " (dosc)" : " (za malo)")
                      .Append(", wezwanych ").Append(c.Called.Count).Append(" dojechalo ").Append(arr)
                      .Append(", cel ").Append(c.Goal != null ? Nm(c.Goal) : c.Fort != null && c.Fort.Name != null ? c.Fort.Name.ToString() : "-")
                      .Append(c.ArmyMade ? ", armia 597 zalozona" : "").Append(c.From335 ? ", z pary 335" : "").Append(')');
                }
                else
                {
                    Cool597 cl;
                    if (_cool597.TryGetValue(lord, out cl) && cl != null && now < cl.Until)
                        sb.Append("przerwa ").Append(F0(cl.Until - now)).Append(" h").Append(cl.Foe != null ? " (wrog " + Nm(cl.Foe) + ")" : " (po limicie 3 dob)");
                    else sb.Append("brak");
                }
                MobileParty by;
                if (_callBy597.TryGetValue(lord, out by) && by != null) sb.Append(", wezwany przez ").Append(Nm(by));
                return sb.ToString();
            }
            catch (Exception e) { S597("Watch", e); return "?"; }
        }

        /// <summary>615e (CanonWarWatch, godzina, watek glowny): wezwanie 597 tej partii trwa. Tylko odczyt.</summary>
        internal static bool Active597(MobileParty lord) { return lord != null && _call597.ContainsKey(lord); }

        internal static void Call597Daily()
        {
            try
            {
                var s = Settings.Current;
                if (s == null) return;
                var sb = new StringBuilder(600);
                sb.Append(Tag597).Append("dzien ").Append((int)CampaignTime.Now.ToDays).Append(" (klucz ").Append(s.BannermenCallToLord597 ? "TAK" : "NIE").Append(") | ")
                  .Append(_dW597).Append(" (krol ").Append(_dWk597).Append(", nastepca ").Append(_dWs597).Append(", glowa rodu ").Append(_dWg597).Append(')')
                  .Append(" | wezwanych ").Append(_dN597).Append(", dojechalo ").Append(_dD597).Append(", sr. dojazd ").Append(_dD597 > 0 ? F1(_dArrH597 / _dD597) : "-").Append(" h")
                  .Append(" | koniec: armia ").Append(_dA597).Append(" / twierdza ").Append(_dT597).Append(" / wrog odszedl ").Append(_dO597)
                  .Append(" / pojmany przed dojazdem ").Append(_dPp597).Append(" (w trakcie wezwania ").Append(_dP597).Append(')')
                  .Append(" | krol obronca cudzej pary ").Append(_dKingDef597).Append(" (zablokowane ").Append(_dBlk1597.Count).Append(')')
                  // ogon
                  .Append(" | limit 3 dob ").Append(_dX597).Append(", odpadli / znikneli ").Append(_dGone597).Append(", bez kandydatow ").Append(_dNoCand597)
                  .Append(", z par 335 ").Append(_dFrom335).Append(", proby armii ").Append(_dArmyTry597)
                  .Append(", pokoj / pakt z wrogiem ").Append(_dPeace597).Append(", wodz armii bez doczepionych ").Append(_dLeader597)
                  .Append(", pominiete (przerwa po limicie) ").Append(_dCool597).Append(", w przerwie teraz ").Append(_cool597.Count).Append(" / wezwanych ").Append(_coolCalled597.Count)
                  .Append(" | mysl: wolajacy do wezwanego ").Append(_dGo597).Append(", do twierdzy ").Append(_dFort597).Append(", zmiana celu ").Append(_dRethink597)
                  .Append(" | inicjatywa: atak razem ").Append(Volatile.Read(ref _vEng597)).Append(", wstrzymany atak przed zebraniem ").Append(Volatile.Read(ref _vHold597))
                  .Append(", wezwany najpierw do wolajacego ").Append(Volatile.Read(ref _vGather597)).Append(", wyjatki zakazu zaczepiania ").Append(Volatile.Read(ref _vAtk597))
                  .Append(" | 335: glowa rodu obronca cudzego rodu odrzucona ").Append(_dBlk2597.Count).Append(", gracz margines 1.3 (lordow) ").Append(_dMargin597.Count)
                  .Append(" | pojmani przez krolestwa: R1 ").Append(_dCapR1597.Count).Append(", R2 ").Append(_dCapR2597.Count)
                  .Append(" | teraz wezwan ").Append(_call597.Count).Append(" (wezwanych ").Append(_callBy597.Count).Append("), potkniecia ").Append(Volatile.Read(ref _vStum597)).Append('.');
                Log.Info(sb.ToString());
            }
            catch (Exception e) { S597("Daily", e); }
            Call597ClearDay();
        }

        internal static void Call597Events(CampaignBehaviorBase owner)
        {
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(owner, DayProfile.Hr("LordEscort.Call597", Call597Hourly));
            CampaignEvents.MobilePartyDestroyed.AddNonSerializedListener(owner, (mp, pb) =>
            {
                try { if (mp != null) { _callBy597.Remove(mp); _hand597.Remove(mp); _cool597.Remove(mp); _coolCalled597.Remove(mp); } } catch { }
            });
        }

        /// <summary>SessionStart 223 (po 596): postfiksy mysli i inicjatywy Last (po 596), linia startu.</summary>
        internal static void Call597SessionStart()
        {
            if (_h == null) _h = new Harmony("com.jeff.armoury.lordescort223");
            try
            {
                var m = AccessTools.Method(typeof(CampaignEventDispatcher), "AiHourlyTick", new[] { typeof(MobileParty), typeof(PartyThinkParams) });
                if (m == null) _h597Think = "BRAK (CampaignEventDispatcher.AiHourlyTick)";
                else if (_p597.Contains(m)) _h597Think = "TAK (juz wczesniej w tym procesie)";
                else { _h.Patch(m, postfix: new HarmonyMethod(typeof(LordEscort), nameof(Think597Postfix)) { priority = Priority.Last }); _p597.Add(m); _h597Think = "TAK"; }
            }
            catch (Exception e) { _h597Think = "wyjatek " + e.GetType().Name; S597("Patch.Think", e); }
            try
            {
                var m = _g335M;
                if (m == null) _h597Init = "BRAK (GetBestInitiativeBehavior - latka 335 nie wpieta)";
                else if (_p597.Contains(m)) _h597Init = "TAK (juz wczesniej w tym procesie)";
                else { _h.Patch(m, postfix: new HarmonyMethod(typeof(LordEscort), nameof(Init597Postfix)) { priority = Priority.Last }); _p597.Add(m); _h597Init = "TAK (" + (m.DeclaringType != null ? m.DeclaringType.Name : "?") + ")"; }
            }
            catch (Exception e) { _h597Init = "wyjatek " + e.GetType().Name; S597("Patch.Init", e); }
            try
            {
                var s = Settings.Current;
                Log.Info(Tag597 + "start sesji | klucz Bannermen Call To Lord " + (s != null && s.BannermenCallToLord597 ? "TAK" : "NIE") + " | latki: mysl AI " + _h597Think
                         + ", inicjatywa " + _h597Init + " | wazny (596) sam widzi wroga w swoim wzroku, wrog dogoni (>= " + F2(Catch597) + " x predkosc albo goni), wrog lokalnie >= sila / "
                         + F2(Edge597) + " -> wzywa najblizszych w " + F0(Range) + " jedn. (krol - krolestwo, nastepca i glowa rodu - rod, potem krolestwo), najwyzej " + MaxCalled597
                         + " partii, do " + F2(Edge597) + " x wroga | atak razem przy " + F2(Edge597) + " | koniec: wrog " + F0(Lost597) + " h poza wzrokiem, twierdza, armia, " + F0(Max597 / 24.0) + " doby.");
            }
            catch (Exception e) { S597("Start.Line", e); }
        }
    }
}
