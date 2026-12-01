using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using System.Threading;
using HarmonyLib;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 592 ODSIECZ BEZ SAMOTNEGO WJAZDU W OBLEZENIE (decyzja A Jeffa 16.11; Jeff: "jedzie na slepo i widzi ze moje sily sa wieksze ale i tak jedzie bez sensu
    /// przed siebie, ja go napadam i rozbijam"; regula 25.10 "AI walczy o zycie"). Klucz ReliefWaitsWhenOutmatched.
    /// Przyczyna (audyt wf_826d0f68, punkt C; dekompilacja 1.4.8):
    ///  - MobilePartyAi.GetBehaviors :488 - obronca z DefaultBehavior DefendSettlement NIGDY nie przyjmuje inicjatywy (ucieczki ani ataku) wobec
    ///    TargetSettlement.LastAttackerParty, choc model (DefaultMobilePartyAIModel.CalculateInitiativeScoresForEnemy) daje mu ucieczke &gt; 1;
    ///  - MobilePartyAi.GetDefendSettlementBehavior :961-1095 - poza 9 jedn. od wodza obozu (SettlementDefendingNearbyPartyCheckRadius = 3 x 3) lord jedzie
    ///    GoToPoint wprost na LastAttackerParty, blizej staje w "pozycji obrony" 4.5 jedn. od obozu (GetDefendingPosition, promien 3 x 3 x 0.5) - czyli w 3R
    ///    i w zasiegu wzroku oblegajacego, sam, dopoki odsiecz pod murami nie ma 1.2 x sily obozu (GetNearbyPartyDataWhileDefendingSettlement num15);
    ///  - DefaultMobilePartyAIModel :312 - inny wrog przy oblezeniu celu obroncy ma "za plecami" oboz liczony z waga 0.2 (flag5) - obronca atakuje go
    ///    pod nosem obozu.
    ///  Zaloga a bitwa z obozem (SallyOutsCampaignBehavior.CheckSallyOut): zaloga wychodzi do bitwy odsieczy z obozem tylko, gdy (zaloga + swoi w R od
    ///  wodza obozu) &gt; 1.5 x wrogowie w R od wodza obozu - dlatego zaloga liczy sie tu tylko pod tym warunkiem (gra nie liczy jej wcale w progu 1.2).
    /// Regula (lord AI krolestwa poza rodem gracza, nie Inni, nie prolog; poza armia albo wodz armii; z DefendSettlement osady oblezonej na ladzie albo
    /// lupionej wsi; kazdy oblegajacy - gracz i AI):
    ///  - sila oblegajacych z waga 1: suma EstimatedStrength druzyn obozu (BesiegerCamp.GetInvolvedPartiesForEventType - jak gra num3/num6) albo lupiacy
    ///    (armia od wodza) + ich sojusznicy w polu w 2R od obozu (waga 1 w R, liniowo do 0 w 2R - jak b gry);
    ///  - odsiecz na miejscu (Local): lord (armia od wodza + jej niedoczepieni czlonkowie w polu do 9 jedn. od wodza - Catching, recenzja R2-3) + druzyny
    ///    z obrona tej osady (i gracz, gdy w wojnie z oblegajacymi, a nie z osada) w polu, ktore juz stoja na pierscieniu czekania albo blizej obozu
    ///    (do 1.1 x promien pierscienia - recenzja R1-3: nie ci, co jeszcze jada); zaloga (druzyny w osadzie) dochodzi, gdy razem z odsiecza
    ///    &gt; 1.5 x oblegajacy (warunek wypadu gry);
    ///  - WYRAZNIE SLABSZY (oblegajacy &gt; 1.3 x odsiecz na miejscu; 1.3 = prog 530 AiAttackEdgePercent - armia 2000 wobec 2500 jedzie); histereza
    ///    (recenzja R1-2 / R2-1): czekajacy rusza dopiero przy &lt;= 1.15 x, puszczony wraca na pierscien dopiero przy &gt; 1.6 x:
    ///    (1) czeka (postfiks Low GetDefendSettlementBehavior, po 528): zamiast GoToPoint na oboz / pozycje obrony - GoToPoint na pierscien czekania wokol obozu
    ///        (promien = wzrok wodza obozu / lupiacego + 1, nie mniej niz 4R i nie wiecej niz 6R - poza 3R inicjatywy gry), po swojej stronie (obrot do 80 st.,
    ///        punkt na ladzie i z droga jak GetDefendingPosition gry); na pierscieniu stoi. Cel DefendSettlement zostaje - OB5 liczy go jako idaca odsiecz,
    ///        334e jako zamiar, 326c/gra jako druzyne obrony. Rusza sama, gdy odsiecz na pierscieniu urosnie do &lt;= 1.15 x (zbiorka - kazdy czekajacy
    ///        liczy pozostalych) albo oblezenie / najazd sie skonczy; wtedy decyduje gra (pozycja obrony, atak przy 1.2 x, 326c C2);
    ///        594: stan czekania / puszczenia (poczatek, histereza) trwa, dopoki trwa TO SAMO oblezenie / najazd (SiegeEvent albo napastnik najazdu), a lord
    ///        spi z zapamietanym rozkazem obrony tej osady (NightRest.SleepsWithDefend) albo wraca do niej w ciagu GraceH godzin; koniec oblezenia i
    ///        zmiana celu liczone osobno;
    ///    (2) ucieka (postfiks priorytetu 50 GetBestInitiativeBehavior czynnego modelu - po 591 VeryLow, przed 335 Last, + transpiler GetBehaviors :488):
    ///        gdy model daje ucieczke &gt; 1 przed LastAttackerParty - wyjatek gry zdjety tylko dla tej decyzji (watek AI: znacznik [ThreadStatic]
    ///        partii i napastnika, zuzywany w tym samym GetBehaviors) - ucieczka gry, cel zostaje;
    ///    (3) nie atakuje innego wroga stojacego w 2R od obozu (oboz liczony przez gre z waga 0.2): EngageParty -> FleeToPoint od niego (wynik 1.01,
    ///        averageEnemyVec w strone wroga - konwencja gry), gdy ShouldConsiderAvoiding pozwala.
    ///  - pakt 386 wygrywa: PrisonerTerms384.PactBlocks(lord, napastnik) - bez czekania; ucieczka tylko gdy ShouldConsiderAvoiding (z 386 AvoidPact) - model.
    /// Migawka co godzine w watku glownym (osady z odsiecza: oboz, sily, zaloga, pierscien, odsiecz; zakres lordow), w watkach AI tylko odczyt + pozycje na zywo.
    /// Linie: "Odsiecz czeka (592): start sesji ..." i "Odsiecz czeka (592): doba N ...".
    /// 595 (tylko log, ReliefWait592.Watch595.cs): puszczeni obserwowani co godzine przez 24 h - linie "595 po puszczeniu" (lord) i "595 doba N" (podsumowanie).
    /// 596 (ReliefWait592.Hopeless596.cs): czekajacy poza armia przy oblegajacych >= x10 (klucz) przez 3 doby bez wzrostu odsieczy - zwolniony: mysl gry nie
    /// dostaje obrony tej osady przez 5 dob (linia "596 beznadziejni doba N").
    /// </summary>
    internal static partial class ReliefWait592
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private const string Tag = "Odsiecz czeka (592): ";
        private const float RDef = 3f;
        private const float Edge = 1.3f;        // oblegajacy wyraznie silniejsi: > 1.3 x odsiecz (prog 530) - poczatek czekania
        private const float EdgeGo = 1.15f;     // recenzja 592 (histereza): czekajacy rusza dopiero przy <= 1.15 x
        private const float EdgeBack = 1.6f;    // recenzja 592 (histereza): puszczony wraca na pierscien dopiero przy > 1.6 x
        private const string Id335 = "com.jeff.armoury.lordescort223";   // Harmony 335 (Init335Postfix, Priority.Last)
        private const float SallyEdge = 1.5f;   // gra: zaloga wychodzi do bitwy odsieczy przy 1.5 x (SallyOutsCampaignBehavior.CheckSallyOut num6)
        private const float Score = 1.01f;
        private const int ExMax = 4;
        private const double GraceH = 6.0;      // 594: lord bez obrony tej osady (mysl gry, cudzy rozkaz) - stan czekania trwa do 6 h

        private sealed class Site
        {
            internal Settlement St; internal MobileParty Lap, Lead; internal bool Siege;
            internal object Ev;   // 594: to samo zdarzenie - SiegeEvent oblezenia albo napastnik najazdu
            internal float Bes, Gar, Ring;
            internal readonly List<MobileParty> RP = new List<MobileParty>(8);
            internal readonly List<float> RS = new List<float>(8);
            internal readonly List<Vec2> RV = new List<Vec2>(8);
        }

        private sealed class Snap { internal Dictionary<Settlement, Site> Sites; internal HashSet<MobileParty> Scope; }

        // 594: Ev - zdarzenie (EvNow); Lost - godzina, od ktorej lord nie ma obrony tej osady i nie spi z nia (-1 = ma); Slept - przerwa byla snem
        // (pola Lost/Slept pisze tylko watek glowny w Build; HoldPostfix przenosi je do nowego obiektu tego samego czekania)
        private sealed class Hold { internal Settlement St; internal object Ev; internal CampaignVec2 Pt; internal Vec2 C; internal double H, Since, Lost = -1.0; internal bool AtRing, Slept; }

        private sealed class Ex
        {
            internal string Kind; internal MobileParty Who, Foe; internal Settlement St;
            internal float Local, Bes, Gar, Ring, D; internal bool GarIn; internal double Hours;
        }

        private static Harmony _h;
        private static bool _tried;
        private static string _hHold = "nie wpieta", _hGate = "nie wpiety", _hInit = "nie wpieta", _hFinal = "nie wpieta";
        private static readonly HashSet<MethodBase> _patchedInit = new HashSet<MethodBase>();
        private static readonly HashSet<MethodBase> _patchedFinal = new HashSet<MethodBase>();
        private static AccessTools.FieldRef<MobilePartyAi, MobileParty> _aiParty;
        private static int _anchors;
        private static Snap _snap;
        private static int _day = -1, _snapSites, _snapScope, _snapNeed;
        private static int _iEval, _iHoldStart, _iHoldTick, _iNoPoint, _iRelease, _iEnded, _iPact, _iFleeSet, _iFleeUsed, _iEngageCut, _iEngagePact, _iPlayer, _iGo, _iFar, _iReHold, _iBand, _iEngHold, _iFlagCut, _iRetarget, _iBackSleep, _iBackBreak, _sHold, _sInit, _sGate, _sOther;
        private static ConcurrentDictionary<MobileParty, Hold> _hold = new ConcurrentDictionary<MobileParty, Hold>();
        // recenzja 592 (histereza): puszczeni z czekania - osada (594: i zdarzenie, Since = poczatek czekania); nowe czekanie dla nich dopiero przy > EdgeBack
        private static ConcurrentDictionary<MobileParty, Hold> _released = new ConcurrentDictionary<MobileParty, Hold>();
        private static ConcurrentDictionary<MobileParty, byte> _dayHeld =new ConcurrentDictionary<MobileParty, byte>();
        private static readonly object ExGate = new object();
        private static readonly List<Ex> _ex = new List<Ex>(ExMax * 2);

        // recenzja 593 R2-2: boczny krok (3) "nie atakuje przy obozie" - partia -> wrog, od ktorego odchodzi (pisane w watkach AI, czytane przez 593
        // w watku glownym); to nie ucieczka o zycie (wrog moze byc slabszy) - 593 nie zdejmuje wtedy kary snu
        private static ConcurrentDictionary<MobileParty, MobileParty> _side = new ConcurrentDictionary<MobileParty, MobileParty>();

        /// <summary>593 (watek glowny): partia ucieka teraz tylko jako boczny krok (3) od tego samego wroga. Odczyt bez blokady.</summary>
        internal static bool IsSidestep(MobileParty p)
        {
            MobileParty f;
            return p != null && _side.TryGetValue(p, out f) && f != null && f == p.ShortTermTargetParty;
        }

        /// <summary>593 (watek glowny): partia juz nie ucieka - znacznik bocznego kroku zdjety (najpierw odczyt bez blokady).</summary>
        internal static void SidestepDone(MobileParty p)
        {
            MobileParty f;
            if (p != null && _side.ContainsKey(p)) _side.TryRemove(p, out f);
        }

        [ThreadStatic] private static MobileParty _tP;
        [ThreadStatic] private static MobileParty _tLap;

        internal static void Reset()
        {
            _day = -1;
            ClearDay();
            Volatile.Write(ref _snap, null);
            _hold = new ConcurrentDictionary<MobileParty, Hold>();
            _released = new ConcurrentDictionary<MobileParty, Hold>();
            _side = new ConcurrentDictionary<MobileParty, MobileParty>();
            _sHold = _sInit = _sGate = _sOther = 0;
            Reset595();
            Reset596();
        }

        private static void ClearDay()
        {
            Interlocked.Exchange(ref _iEval, 0); Interlocked.Exchange(ref _iHoldStart, 0); Interlocked.Exchange(ref _iHoldTick, 0); Interlocked.Exchange(ref _iNoPoint, 0);
            Interlocked.Exchange(ref _iRelease, 0); Interlocked.Exchange(ref _iEnded, 0); Interlocked.Exchange(ref _iPact, 0); Interlocked.Exchange(ref _iFleeSet, 0);
            Interlocked.Exchange(ref _iFleeUsed, 0); Interlocked.Exchange(ref _iEngageCut, 0); Interlocked.Exchange(ref _iEngagePact, 0); Interlocked.Exchange(ref _iPlayer, 0);
            Interlocked.Exchange(ref _iGo, 0); Interlocked.Exchange(ref _iFar, 0);
            Interlocked.Exchange(ref _iReHold, 0); Interlocked.Exchange(ref _iBand, 0); Interlocked.Exchange(ref _iEngHold, 0); Interlocked.Exchange(ref _iFlagCut, 0);
            Interlocked.Exchange(ref _iRetarget, 0); Interlocked.Exchange(ref _iBackSleep, 0); Interlocked.Exchange(ref _iBackBreak, 0);
            _dayHeld = new ConcurrentDictionary<MobileParty, byte>();
            lock (ExGate) _ex.Clear();
            ClearDay595();
            ClearDay596();
        }

        private static void Stumble(ref int counter, string where, Exception e)
        {
            int n = Interlocked.Increment(ref counter);
            try { if (n <= 3 || n % 100 == 0) Log.Error("ReliefWait592." + where + " (potkniecie " + n + ")", e); } catch { }
        }

        private static float R
        {
            get { try { var m = Campaign.Current?.Models?.EncounterModel; float r = m != null ? m.GetEncounterJoiningRadius : RDef; return r > 0f ? r : RDef; } catch { return RDef; } }
        }

        /// <summary>Sila jak w grze: wodz albo doczepiony - Army.EstimatedStrength, inaczej partia.</summary>
        private static float Str(MobileParty p)
        {
            var a = p.Army;
            return a != null && (p.AttachedTo != null || a.LeaderParty == p) ? a.EstimatedStrength : p.Party.EstimatedStrength;
        }

        private static bool Field(MobileParty x)
        {
            if (x == null || !x.IsActive || x.AttachedTo != null) return false;
            if (x.CurrentSettlement != null || x.MapEvent != null || x.BesiegerCamp != null || x.BesiegedSettlement != null) return false;
            if (x.IsCurrentlyAtSea || x.IsInRaftState || x.IsGarrison || x.IsMilitia) return false;
            return true;
        }

        /// <summary>Stala czesc zakresu (watek glowny): lord AI krolestwa, nie rod gracza, nie Inni, nie prolog; poza armia albo wodz.</summary>
        private static bool StaticScope(MobileParty p)
        {
            if (p == null || !p.IsActive || p.IsMainParty || !p.IsLordParty || p.IsDisbanding || p.IsBandit || p.IsCaravan || p.IsVillager) return false;
            var h = p.LeaderHero;
            if (h == null || !h.IsAlive) return false;
            var clan = p.ActualClan;
            if (clan == null || clan == Clan.PlayerClan || clan.IsBanditFaction) return false;
            if (p.MapFaction == null || !p.MapFaction.IsKingdomFaction) return false;
            if (p.AttachedTo != null || (p.Army != null && p.Army.LeaderParty != p)) return false;
            if (Undead.Party(p) || Prologue.Scripted(p)) return false;
            return true;
        }

        /// <summary>Osada w potrzebie wedlug galezi gry GetDefendSettlementBehavior: oblezenie na ladzie albo najazd na wies (zywy odczyt).</summary>
        private static bool Live(Settlement st, out MobileParty lead, out bool siege)
        {
            lead = null; siege = false;
            var lap = st.LastAttackerParty;
            if (lap == null || !lap.IsActive) return false;
            var se = st.SiegeEvent;
            if (st.IsFortification && se != null)
            {
                var camp = se.BesiegerCamp;
                lead = camp != null ? camp.LeaderParty : null;
                if (lead == null || !lead.IsActive || lead.IsCurrentlyAtSea) return false;
                siege = true;
                return true;
            }
            if (st.IsVillage && st.Party != null && st.Party.MapEvent != null && st.Party.MapEvent.IsRaid && !lap.IsCurrentlyAtSea) { lead = lap; return true; }
            return false;
        }

        // ------------------------------------------------------------ watek glowny: migawka
        private static void Build(Settings s)
        {
            if (!s.ReliefWaitsWhenOutmatched) { Volatile.Write(ref _snap, null); return; }
            float r = R;
            var sites = new Dictionary<Settlement, Site>();
            var scope = new HashSet<MobileParty>();
            // kazde oblezenie od razu (lord, ktory wybierze obrone w trakcie godziny, ma juz osade w migawce)
            try
            {
                var sem = Campaign.Current != null ? Campaign.Current.SiegeEventManager : null;
                var evs = sem != null ? sem.SiegeEvents : null;
                if (evs != null)
                    for (int i = 0; i < evs.Count; i++)
                    {
                        var st = evs[i] != null ? evs[i].BesiegedSettlement : null;
                        if (st != null && !sites.ContainsKey(st)) sites[st] = MakeSite(st, r);
                    }
            }
            catch (Exception e) { Stumble(ref _sOther, "Build.Sieges", e); }
            var all = MobileParty.AllLordParties;
            for (int i = 0; i < all.Count; i++)
            {
                var mp = all[i];
                try
                {
                    if (mp == null || !mp.IsActive) continue;
                    if (StaticScope(mp)) scope.Add(mp);   // wszyscy lordowie AI w zakresie (obrona wybrana w trakcie godziny tez)
                    if (mp.DefaultBehavior != AiBehavior.DefendSettlement) continue;
                    var st = mp.TargetSettlement;
                    if (st == null) continue;
                    Site site;
                    if (!sites.TryGetValue(st, out site))
                    {
                        site = MakeSite(st, r);
                        sites[st] = site;   // null = osada nie w potrzebie (zapamietane, bez ponownego liczenia)
                    }
                    if (site == null) continue;
                    if (mp.AttachedTo == null && (mp.Army == null || mp.Army.LeaderParty == mp) && Field(mp)) { site.RP.Add(mp); site.RS.Add(Str(mp) + Catching(mp)); site.RV.Add(mp.GetPosition2D); }
                }
                catch (Exception e) { Stumble(ref _sOther, "Build", e); }
            }
            var main = MobileParty.MainParty;
            var clean = new Dictionary<Settlement, Site>();
            foreach (var kv in sites)
            {
                var site = kv.Value;
                if (site == null) continue;
                try
                {
                    // gracz w polu po stronie odsieczy (nie w wojnie z osada, w wojnie z oblegajacymi) - realna sila, choc gra liczy tylko DefendSettlement
                    if (main != null && Field(main) && main.MapFaction != null && site.St.MapFaction != null && site.Lap.MapFaction != null
                        && !FactionManager.IsAtWarAgainstFaction(main.MapFaction, site.St.MapFaction) && FactionManager.IsAtWarAgainstFaction(main.MapFaction, site.Lap.MapFaction)
                        && !site.RP.Contains(main))
                    { site.RP.Add(main); site.RS.Add(Str(main)); site.RV.Add(main.GetPosition2D); }
                }
                catch (Exception e) { Stumble(ref _sOther, "Build.Main", e); }
                clean[kv.Key] = site;
            }
            int need = 0;
            foreach (var kv in clean) if (kv.Value.RP.Count > 0) need++;
            _snapSites = clean.Count; _snapNeed = need; _snapScope = scope.Count;
            Volatile.Write(ref _snap, new Snap { Sites = clean, Scope = scope });
            // 594: czekajacy / puszczeni - stan trwa przez sen i krotkie przerwy (Keep); wypis tylko przy koncu zdarzenia albo zmianie celu
            try
            {
                double now = CampaignTime.Now.ToHours;
                if (_hold.Count > 0)
                {
                    List<MobileParty> drop = null;
                    foreach (var kv in _hold)
                    {
                        int back;
                        int k = Keep(kv.Key, kv.Value, now, out back);
                        if (back == 1) Interlocked.Increment(ref _iBackSleep); else if (back == 2) Interlocked.Increment(ref _iBackBreak);
                        if (k == 0) continue;
                        if (k == 1) Interlocked.Increment(ref _iEnded); else if (!CoolRetarget(kv.Key)) Interlocked.Increment(ref _iRetarget);   // 596: lord w przerwie - liczony osobno
                        if (drop == null) drop = new List<MobileParty>();
                        drop.Add(kv.Key);
                    }
                    if (drop != null) { Hold h; foreach (var p in drop) _hold.TryRemove(p, out h); }
                }
                if (_released.Count > 0)
                {
                    List<MobileParty> drop = null;
                    foreach (var kv in _released)
                    {
                        int back;
                        if (Keep(kv.Key, kv.Value, now, out back) == 0) continue;
                        if (drop == null) drop = new List<MobileParty>();
                        drop.Add(kv.Key);
                    }
                    if (drop != null) { Hold x; foreach (var p in drop) _released.TryRemove(p, out x); }
                }
            }
            catch (Exception e) { Stumble(ref _sOther, "Build.Hold", e); }
            try { Hopeless596(s, clean, CampaignTime.Now.ToHours); } catch (Exception e) { Stumble(ref _s596, "Build.596", e); }   // 596: beznadziejnie slabi oddani do innego zadania
        }

        /// <summary>594: zdarzenie, w ktorym osada jest teraz w potrzebie (SiegeEvent oblezenia albo napastnik najazdu; null = juz nie). Zywy odczyt.</summary>
        private static object EvNow(Settlement st)
        {
            MobileParty lead; bool siege;
            if (st == null || !Live(st, out lead, out siege)) return null;
            return siege ? (object)st.SiegeEvent : st.LastAttackerParty;
        }

        /// <summary>594 (watek glowny): czy stan czekania / puszczenia h lorda p trwa. 0 = trwa, 1 = koniec oblezenia / najazdu (albo nowe zdarzenie),
        /// 2 = zmiana celu (obrona innej osady, inny cel dluzej niz GraceH, partia znikla). Sen z zapamietana obrona tej osady (NightRest) - trwa.
        /// back: 1 = wrocil do obrony po snie, 2 = po krotkiej przerwie (tylko dla czekajacych - liczniki).</summary>
        private static int Keep(MobileParty p, Hold h, double now, out int back)
        {
            back = 0;
            if (p == null || !p.IsActive || h == null) return 2;
            var ev = EvNow(h.St);
            if (ev == null || ev != h.Ev) return 1;
            if (p.DefaultBehavior == AiBehavior.DefendSettlement)
            {
                if (p.TargetSettlement != h.St) return 2;
                if (h.Lost >= 0.0) { back = h.Slept ? 1 : 2; h.Lost = -1.0; h.Slept = false; }
                return 0;
            }
            // recenzja 594 (1): sen tylko, gdy partia naprawde stoi (Hold - oboz, alarm i sen dlugu w polu ustawiaja Hold); stary wpis _orders po wylaczeniu
            // obozu (OnHourly wychodzi wczesniej, swit go nie czysci) nie moze udawac snu lorda, ktory zajal sie czyms innym - wtedy liczy sie przerwa GraceH
            if (p.DefaultBehavior == AiBehavior.Hold && NightRest.SleepsWithDefend(p, h.St)) { if (h.Lost < 0.0) h.Lost = now; h.Slept = true; return 0; }   // sen nocy / alarm / sen dlugu - swit odda obrone
            if (h.Lost < 0.0) { h.Lost = now; h.Slept = false; return 0; }
            if (h.Slept) { h.Lost = now; h.Slept = false; return 0; }   // obudzony bez obrony - przerwa liczona od teraz
            return now - h.Lost > GraceH ? 2 : 0;
        }

        /// <summary>Recenzja 592 (R2-3): czlonkowie armii wodza jeszcze niedoczepieni, w polu, w 9 jedn. od wodza (jak 326c C1) - Army.EstimatedStrength ich nie liczy.</summary>
        private static float Catching(MobileParty lead)
        {
            var a = lead.Army;
            if (a == null || a.LeaderParty != lead) return 0f;
            float rr = 9f;
            try { rr = Campaign.Current.Models.MobilePartyAIModel.SettlementDefendingNearbyPartyCheckRadius; } catch { }
            float sum = 0f;
            var lp = lead.GetPosition2D;
            var ps = a.Parties;
            for (int i = 0; i < ps.Count; i++)
            {
                var q = ps[i];
                if (q == null || q == lead || q.AttachedTo != null || !Field(q)) continue;
                if (q.GetPosition2D.Distance(lp) <= rr) sum += q.Party.EstimatedStrength;
            }
            return sum;
        }

        private static Site MakeSite(Settlement st, float r)
        {
            MobileParty lead; bool siege;
            if (!Live(st, out lead, out siege)) return null;
            var lap = st.LastAttackerParty;
            var site = new Site { St = st, Lap = lap, Lead = lead, Siege = siege, Ev = siege ? (object)st.SiegeEvent : lap };
            var sf = st.MapFaction;
            if (sf == null) return null;
            float bes = 0f;
            if (siege)
            {
                foreach (var pb in st.SiegeEvent.BesiegerCamp.GetInvolvedPartiesForEventType()) if (pb != null) bes += pb.EstimatedStrength;
                foreach (var mp in st.Parties) if (mp != null && mp.IsActive) site.Gar += mp.Party.EstimatedStrength;
            }
            else bes = Str(lap);
            // sojusznicy oblegajacych w polu w 2R od obozu (waga b gry)
            Vec2 c = lead.GetPosition2D;
            var d = MobileParty.StartFindingLocatablesAroundPosition(c, 2f * r);
            for (var e = MobileParty.FindNextLocatable(ref d); e != null; e = MobileParty.FindNextLocatable(ref d))
            {
                if (e == lap || !(e.IsLordParty || e.IsMainParty) || e.IsBandit || !Field(e) || e.MapFaction == null) continue;
                if (!(e.Aggressiveness > 0.01f) && !e.IsMainParty) continue;
                if (!FactionManager.IsAtWarAgainstFaction(e.MapFaction, sf)) continue;
                float dist = e.GetPosition2D.Distance(c);
                if (dist >= 2f * r) continue;
                bes += Str(e) * (dist < r ? 1f : 1f - (dist - r) / r);
            }
            site.Bes = bes;
            float sight = 0f;
            try { sight = Math.Max(lap.SeeingRange, lead.SeeingRange); } catch { sight = 12f; }
            site.Ring = MBMath.ClampFloat(sight + 1f, 4f * r, 6f * r);
            return site;
        }

        // ------------------------------------------------------------ watki AI
        /// <summary>Odsiecz na miejscu dla lorda p (tylko odczyt): p + odsiecz w polu, ktora juz stoi na pierscieniu albo blizej obozu (do 1.1 x pierscien -
        /// recenzja 592 R1-3: nie ci, co jeszcze jada); zaloga przy warunku wypadu gry.</summary>
        private static float Local(Site site, MobileParty p, Vec2 c, out bool garIn)
        {
            float lim = site.Ring * 1.1f;
            float sum = 0.01f;
            bool self = false;
            for (int i = 0; i < site.RP.Count; i++)
            {
                var q = site.RP[i];
                if (q == null) continue;
                if (q == p) { sum += site.RS[i]; self = true; continue; }   // z migawki - z doganiajacymi czlonkami armii (R2-3)
                if (site.RV[i].Distance(c) <= lim) sum += site.RS[i];
            }
            if (!self) sum += Str(p);
            garIn = site.Siege && sum + site.Gar > SallyEdge * site.Bes;
            return garIn ? sum + site.Gar : sum;
        }

        /// <summary>Wspolna bramka obu latek: lord w zakresie, DefendSettlement osady z migawki, osada nadal w potrzebie (ten sam napastnik). Tylko odczyt.</summary>
        private static Site Check(Snap snap, MobileParty p, out Vec2 c)
        {
            c = Vec2.Zero;
            if (snap == null || p == null || !snap.Scope.Contains(p)) return null;
            if (!p.IsActive || p.DefaultBehavior != AiBehavior.DefendSettlement || p.AttachedTo != null || (p.Army != null && p.Army.LeaderParty != p)) return null;
            if (p.CurrentSettlement != null || p.MapEvent != null || p.IsCurrentlyAtSea || p.IsInRaftState || p.BesiegerCamp != null) return null;
            if (p.IsTransitionInProgress && Sea620.ReachOn) { System.Threading.Interlocked.Increment(ref Sea620.DWait592); return null; }   // 620 (F2): w trakcie zaokretowania / wysiadania - bez pierscienia czekania
            var st = p.TargetSettlement;
            Site site;
            if (st == null || !snap.Sites.TryGetValue(st, out site)) return null;
            MobileParty lead; bool siege;
            if (!Live(st, out lead, out siege) || st.LastAttackerParty != site.Lap) return null;
            c = lead.GetPosition2D;
            return site;
        }

        /// <summary>Postfiks Priority.Low prywatnej MobilePartyAi.GetDefendSettlementBehavior (watki AI; po 528). GoToPoint na oboz / pozycje obrony -> pierscien
        /// czekania, gdy odsiecz na miejscu wyraznie slabsza. Nie rzuca.</summary>
        public static void HoldPostfix(MobilePartyAi __instance, Settlement __0, ref AiBehavior __1, ref CampaignVec2 __2, ref MobileParty __3)
        {
            try
            {
                if (__0 == null) return;
                // recenzja 592 R1-1: atak gry / 326c C2 na oboz (napastnik albo wodz obozu poza bitwa) jak ruch pod oboz - inaczej najsilniejszy atakuje sam,
                // a reszta (GoToPoint do niego) czeka; atak na wroga juz w bitwie (dolaczenie do bitwy sojusznika) zostaje
                bool eng = __1 == AiBehavior.EngageParty && __3 != null && __3.MapEvent == null;
                if (__1 != AiBehavior.GoToPoint && !eng) return;
                var snap = _snap;
                if (snap == null || _aiParty == null) return;
                var s = Settings.Current;
                if (s == null || !s.ReliefWaitsWhenOutmatched) return;
                var p = _aiParty(__instance);
                Vec2 c;
                var site = Check(snap, p, out c);
                if (site == null || p.TargetSettlement != __0) return;
                if (eng && __3 != site.Lap && __3 != site.Lead) return;
                if (eng && Volatile.Read(ref _wN) > 0) Eng595(p, false);   // 595: tylko log - galaz obrony gry chce atakowac oboz (recenzja 595 (3))
                if (PrisonerTerms384.PactBlocks(p, site.Lap)) { Interlocked.Increment(ref _iPact); return; }
                Interlocked.Increment(ref _iEval);
                bool garIn;
                float local = Local(site, p, c, out garIn);
                double now = CampaignTime.Now.ToHours;
                Hold h;
                _hold.TryGetValue(p, out h);
                // recenzja 592 R1-2 / R2-1 (histereza): czekajacy rusza przy <= 1.15 x, puszczony wraca na pierscien dopiero przy > 1.6 x, pozostali czekaja od > 1.3 x
                // 594: ten sam stan tylko w tym samym zdarzeniu (to samo oblezenie / najazd) - stan trwa przez sen i krotkie przerwy (Build/Keep)
                bool held = h != null && h.St == __0 && h.Ev == site.Ev;
                Hold rs;
                bool rel = !held && _released.TryGetValue(p, out rs) && rs != null && rs.St == __0 && rs.Ev == site.Ev;
                float edge = held ? EdgeGo : rel ? EdgeBack : Edge;
                if (!(site.Bes > edge * local))
                {
                    if (held && _hold.TryRemove(p, out h))
                    {
                        _released[p] = new Hold { St = __0, Ev = site.Ev, H = now, Since = h.Since };
                        Interlocked.Increment(ref _iRelease);
                        Note("puszczona", p, site, local, garIn, p.GetPosition2D.Distance(c), now - h.Since);
                        Watch595(p, site, local, now);   // 595: tylko log - obserwacja puszczonego przez 24 h
                    }
                    else if (rel && site.Bes > Edge * local) Interlocked.Increment(ref _iBand);
                    else Interlocked.Increment(ref _iGo);
                    return;
                }
                Vec2 pp = p.GetPosition2D;
                float dist = pp.Distance(c);
                // jeszcze daleko: droga gry w strone obozu (ten sam kierunek), czekanie zaczyna sie na pierscieniu - bez szukania sciezki z daleka
                if (dist > site.Ring * 1.1f) { Interlocked.Increment(ref _iFar); return; }
                CampaignVec2 pt;
                bool atRing;
                if (held && now - h.H < 1.0 && h.C.Distance(c) < 1f && (h.AtRing || pp.Distance(h.Pt.ToVec2()) > 0.3f)) { pt = h.Pt; atRing = h.AtRing; }
                else
                {
                    if (dist >= site.Ring * 0.97f && dist <= site.Ring * 1.1f) { pt = p.Position; atRing = true; }   // na pierscieniu - stoi
                    else if (!RingPoint(p, c, pp, dist, site.Ring, out pt)) { Interlocked.Increment(ref _iNoPoint); return; }   // brak punktu - decyduje gra
                    else atRing = false;
                    // recenzja 594 (2): powrot puszczonego (> 1.6) w tym samym zdarzeniu to nie nowe czekanie - poczatek z pierwszego czekania (Since z _released),
                    // liczony tylko w "ponownie wstrzymanych", bez nowego "czeka" i bez WSTRZYMANYCH
                    double since = now;
                    if (held) since = h.Since;
                    else if (rel) { Hold x; if (_released.TryRemove(p, out x) && x != null) { Interlocked.Increment(ref _iReHold); since = x.Since; } }
                    bool fresh = !held && !rel;
                    var nh = new Hold { St = __0, Ev = site.Ev, Pt = pt, C = c, H = now, Since = since, AtRing = atRing };
                    if (held) { nh.Lost = h.Lost; nh.Slept = h.Slept; }   // 594: powrot po snie / przerwie policzy Build
                    _hold[p] = nh;
                    if (fresh)
                    {
                        Interlocked.Increment(ref _iHoldStart);
                        if (site.Lap.IsMainParty) Interlocked.Increment(ref _iPlayer);
                        Note("czeka", p, site, local, garIn, dist, 0.0);
                    }
                }
                if (eng) { Interlocked.Increment(ref _iEngHold); if (Volatile.Read(ref _wN) > 0) Eng595(p, true); }   // 595: tylko log - atak zamieniony na czekanie
                __1 = AiBehavior.GoToPoint;
                __2 = pt;
                Interlocked.Increment(ref _iHoldTick);
                if (_dayHeld.Count < 5000) _dayHeld[p] = 1;
            }
            catch (Exception e) { Stumble(ref _sHold, "HoldPostfix", e); }
        }

        /// <summary>Punkt na pierscieniu po stronie lorda (obrot do 80 st. co 20), na ladzie i z droga - jak GetDefendingPosition gry. Tylko odczyt.</summary>
        private static bool RingPoint(MobileParty p, Vec2 c, Vec2 pp, float dist, float ring, out CampaignVec2 pt)
        {
            pt = p.Position;
            Vec2 u = dist > 0.01f ? (pp - c) * (1f / dist) : new Vec2(1f, 0f);
            var dm = Campaign.Current.Models.MapDistanceModel;
            CampaignVec2 from = p.Position;
            for (int k = 0; k <= 8; k++)
            {
                int step = (k + 1) / 2 * (k % 2 == 1 ? 1 : -1);
                Vec2 v = u;
                if (step != 0) v.RotateCCW(step * 20f * (float)Math.PI / 180f);
                var cand = new CampaignVec2(c + v * ring, true);
                if (!cand.IsValid() || !NavigationHelper.IsPositionValidForNavigationType(cand, MobileParty.NavigationType.Default)) continue;
                if (!dm.PathExistBetweenPoints(in from, in cand, MobileParty.NavigationType.Default)) continue;
                pt = cand;
                return true;
            }
            return false;
        }

        /// <summary>Postfiks (priorytet 50: po 591 VeryLow, przed 335 Last) GetBestInitiativeBehavior czynnego modelu (watki AI). Nie rzuca.</summary>
        public static void InitPostfix(MobileParty __0, ref AiBehavior __1, ref MobileParty __2, ref float __3, ref Vec2 __4)
        {
            _tP = null; _tLap = null;
            if (Volatile.Read(ref _wN) > 0) Ini595(__0, __1, __2, __3, false);   // 595: tylko log - wynik inicjatywy (po 591, przed 592/335) obserwowanego
            try
            {
                var snap = _snap;
                if (snap == null || __0 == null || __2 == null) return;
                if (__1 != AiBehavior.FleeToPoint && __1 != AiBehavior.EngageParty) return;
                if (__1 == AiBehavior.FleeToPoint) { MobileParty f0; if (_side.ContainsKey(__0)) _side.TryRemove(__0, out f0); }   // recenzja 593: ucieczka modelu - juz nie boczny krok
                var s = Settings.Current;
                if (s == null || !s.ReliefWaitsWhenOutmatched) return;
                var p = __0;
                Vec2 c;
                var site = Check(snap, p, out c);
                if (site == null) return;
                bool garIn;
                float local = Local(site, p, c, out garIn);
                if (!(site.Bes > Edge * local)) return;
                var e = __2;
                if (__1 == AiBehavior.FleeToPoint)
                {
                    // (2) model daje ucieczke przed napastnikiem celu - gra by ja zdjela (:488); znacznik dla transpilera w tym samym GetBehaviors
                    if (e != site.Lap || !(__3 > 1f)) return;
                    _tP = p; _tLap = e;
                    Interlocked.Increment(ref _iFleeSet);
                    return;
                }
                // (3) atak na innego wroga stojacego przy obozie (gra liczy oboz z waga 0.2) - ucieczka od niego
                if (e == site.Lap || !(__3 > 1f)) return;
                if (e.GetPosition2D.Distance(c) > 2f * R) return;
                if (!Campaign.Current.Models.MobilePartyAIModel.ShouldConsiderAvoiding(p, e)) { Interlocked.Increment(ref _iEngagePact); return; }   // 386 AvoidPact
                Vec2 toE = e.GetPosition2D - p.GetPosition2D;
                float l = toE.Length;
                __1 = AiBehavior.FleeToPoint;
                __3 = Score;
                _side[p] = e;   // recenzja 593: boczny krok - bez ulgi 593
                __4 = l > 0.01f ? toE * (1f / l) : Vec2.Zero;
                Interlocked.Increment(ref _iEngageCut);
                Note("nie atakuje przy obozie", p, site, local, garIn, p.GetPosition2D.Distance(c), 0.0, e);
            }
            catch (Exception ex) { Stumble(ref _sInit, "InitPostfix", ex); }
        }

        /// <summary>Recenzja 592 R2-4: postfiks Priority.Last po 335 (after = Harmony 335) - znacznik zostaje tylko, gdy KONCOWY wynik to nadal ucieczka tej
        /// partii przed tym samym napastnikiem; 335 mogl zamienic wynik na atak - wtedy wyjatek gry :488 zostaje i blokuje atak slabszego. Nie rzuca.</summary>
        public static void FinalPostfix(MobileParty __0, ref AiBehavior __1, ref MobileParty __2)
        {
            if (Volatile.Read(ref _wN) > 0) Ini595(__0, __1, __2, 0f, true);   // 595: tylko log - koncowy wynik inicjatywy (po 335) obserwowanego
            var tp = _tP;
            if (tp == null) return;
            if (tp == __0 && __1 == AiBehavior.FleeToPoint && __2 == _tLap) return;
            _tP = null; _tLap = null;
            Interlocked.Increment(ref _iFlagCut);
        }

        /// <summary>Wstawka transpilera w GetBehaviors :488 zamiast _mobileParty.TargetSettlement.LastAttackerParty: null (= wyjatek gry nie dziala) tylko gdy
        /// postfiks inicjatywy tej samej partii w tym watku zostawil znacznik dla tego napastnika. Zawsze zuzywa znacznik. Przy s == null zwraca null (gra
        /// rzucilaby NRE - tu inicjatywa przechodzi; nieosiagalne w praktyce: DefendSettlement ma cel). Nie rzuca.</summary>
        public static MobileParty Lap592(Settlement s, MobilePartyAi ai)
        {
            if (s == null) return null;
            var lap = s.LastAttackerParty;
            var tp = _tP;
            if (tp == null) return lap;
            var tl = _tLap;
            _tP = null; _tLap = null;
            try
            {
                if (lap != null && tl == lap && _aiParty != null && ai != null && _aiParty(ai) == tp) { Interlocked.Increment(ref _iFleeUsed); return null; }
            }
            catch (Exception e) { Stumble(ref _sGate, "Lap592", e); }
            return lap;
        }

        public static IEnumerable<CodeInstruction> GateTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var L = new List<CodeInstruction>(instructions);
            try
            {
                var gLap = AccessTools.PropertyGetter(typeof(Settlement), "LastAttackerParty");
                var gTs = AccessTools.PropertyGetter(typeof(MobileParty), "TargetSettlement");
                var repl = AccessTools.Method(typeof(ReliefWait592), nameof(Lap592));
                int init = -1, sw = -1;
                for (int i = 0; i < L.Count; i++)
                {
                    var mi = L[i].operand as MethodInfo;
                    if (init < 0 && mi != null && (L[i].opcode == OpCodes.Callvirt || L[i].opcode == OpCodes.Call) && mi.Name == "GetBestInitiativeBehavior") init = i;
                    if (init >= 0 && L[i].opcode == OpCodes.Switch) { sw = i; break; }
                }
                int hits = 0, at = -1;
                if (init >= 0 && sw > init)
                    for (int i = init + 1; i < sw; i++)
                        if (L[i].Calls(gLap) && i > 0 && L[i - 1].Calls(gTs)) { hits++; at = i; }
                _anchors = hits;
                if (hits != 1 || repl == null || gLap == null) return L;
                var ldThis = new CodeInstruction(OpCodes.Ldarg_0);
                ldThis.labels.AddRange(L[at].labels); L[at].labels.Clear();
                ldThis.blocks.AddRange(L[at].blocks); L[at].blocks.Clear();
                L[at].opcode = OpCodes.Call; L[at].operand = repl;
                L.Insert(at, ldThis);
            }
            catch (Exception e) { _anchors = -2; Stumble(ref _sOther, "GateTranspiler", e); }
            return L;
        }

        private static void Note(string kind, MobileParty p, Site site, float local, bool garIn, float d, double hours, MobileParty foe = null)
        {
            lock (ExGate)
            {
                if (_ex.Count >= ExMax * 2) return;
                int same = 0;
                for (int i = 0; i < _ex.Count; i++) { if (_ex[i].Kind == kind) same++; if (_ex[i].Who == p && _ex[i].Kind == kind) return; }
                if (same >= ExMax) return;
                _ex.Add(new Ex { Kind = kind, Who = p, Foe = foe ?? site.Lap, St = site.St, Local = local, Bes = site.Bes, Gar = site.Gar, GarIn = garIn, Ring = site.Ring, D = d, Hours = hours });
            }
        }

        private static string Nm(MobileParty p)
        {
            if (p == null) return "?";
            if (p.IsMainParty) return "GRACZ";
            try
            {
                var h = p.LeaderHero;
                string n = h != null ? h.Name.ToString() : p.Name.ToString();
                var f = p.MapFaction;
                return f != null ? n + " [" + f.Name + "]" : n;
            }
            catch { return "?"; }
        }

        private static string F0(float v) { return v.ToString("F0", Inv); }
        private static string F1(float v) { return v.ToString("F1", Inv); }

        // ------------------------------------------------------------ watek glowny
        internal static void Hourly()
        {
            var s = Settings.Current;
            if (s == null) return;
            try { Build(s); } catch (Exception e) { Stumble(ref _sOther, "Hourly.Build", e); }
            try { Hour595(); } catch (Exception e) { Stumble(ref _s595, "Hourly.595", e); }   // 595: tylko log - probki puszczonych
            int day = (int)CampaignTime.Now.ToDays;
            if (_day < 0) _day = day;
            else if (day != _day) { DayLine(s); Day595(s); DayLine596(s); ClearDay(); _day = day; }
        }

        private static void DayLine(Settings s)
        {
            try
            {
                int st = _sHold + _sInit + _sGate + _sOther;
                int act = Volatile.Read(ref _iHoldTick) + Volatile.Read(ref _iFleeSet) + Volatile.Read(ref _iEngageCut) + Volatile.Read(ref _iRelease);
                if (!s.ReliefWaitsWhenOutmatched && act + st == 0) return;
                // 594: czekania w toku (stan trwa przez sen i przerwy) - ile, najdluzsze (prawdziwy czas od poczatku), ile teraz w przerwie / we snie
                double now = CampaignTime.Now.ToHours, longest = 0.0;
                int inHold = 0, away = 0;
                foreach (var kv in _hold)
                {
                    var hh = kv.Value;
                    if (hh == null) continue;
                    inHold++;
                    if (hh.Lost >= 0.0) away++;
                    if (now - hh.Since > longest) longest = now - hh.Since;
                }
                var sb = new StringBuilder(1024);
                sb.Append(Tag).Append("doba ").Append(_day).Append(" | klucz ").Append(s.ReliefWaitsWhenOutmatched ? "TAK" : "NIE")
                  .Append(" | migawka: osad w potrzebie ").Append(_snapSites).Append(", z odsiecza ").Append(_snapNeed).Append(", lordow z obrona w zakresie ").Append(_snapScope)
                  .Append(" | ocen odsieczy (GoToPoint pod oboz / pozycje obrony) ").Append(Volatile.Read(ref _iEval))
                  .Append(": WSTRZYMANYCH (nowe czekanie) ").Append(Volatile.Read(ref _iHoldStart)).Append(" (przed graczem ").Append(Volatile.Read(ref _iPlayer)).Append(")")
                  .Append(", CZEKAJACYCH lordow ").Append(_dayHeld.Count).Append(" (tikow czekania ").Append(Volatile.Read(ref _iHoldTick)).Append(")")
                  .Append(", PUSZCZONYCH (odsiecz urosla, <= 1.15) ").Append(Volatile.Read(ref _iRelease))
                  .Append(", ponownie wstrzymanych (> 1.6, nie w WSTRZYMANYCH) ").Append(Volatile.Read(ref _iReHold))
                  .Append(", puszczeni w pasie 1.3-1.6 bez zawracania (tiki) ").Append(Volatile.Read(ref _iBand))
                  .Append(", atak gry / 326c na oboz zamieniony na czekanie (tiki) ").Append(Volatile.Read(ref _iEngHold))
                  .Append(", koniec oblezenia / najazdu w czasie czekania ").Append(Volatile.Read(ref _iEnded))
                  .Append(", zmiana celu w czasie czekania (obrona innej osady, inny cel > ").Append(GraceH.ToString("F0", Inv)).Append(" h, partia znikla) ").Append(Volatile.Read(ref _iRetarget))
                  .Append(", powrot do czekania po snie ").Append(Volatile.Read(ref _iBackSleep)).Append(" / po przerwie ").Append(Volatile.Read(ref _iBackBreak))
                  .Append(", czekan w toku ").Append(inHold).Append(" (teraz sen / przerwa ").Append(away).Append(", najdluzsze ").Append(longest.ToString("F0", Inv)).Append(" h)")
                  .Append(", jedzie od razu (odsiecz wystarczy, <= 1.3) ").Append(Volatile.Read(ref _iGo))
                  .Append(", slabsza jeszcze w drodze do pierscienia (tiki) ").Append(Volatile.Read(ref _iFar))
                  .Append(", bez punktu na pierscieniu (decyduje gra) ").Append(Volatile.Read(ref _iNoPoint))
                  .Append(", pakt 386 (bez czekania) ").Append(Volatile.Read(ref _iPact))
                  .Append(" | ucieczka przed napastnikiem celu (wyjatek gry :488 zdjety): znaczniki ").Append(Volatile.Read(ref _iFleeSet))
                  .Append(", zdjete po 335 (koncowy wynik nie ucieczka) ").Append(Volatile.Read(ref _iFlagCut))
                  .Append(", uzyte w GetBehaviors ").Append(Volatile.Read(ref _iFleeUsed))
                  .Append(" | atak na wroga przy obozie zamieniony na ucieczke ").Append(Volatile.Read(ref _iEngageCut)).Append(" (pakt/model bez ucieczki ").Append(Volatile.Read(ref _iEngagePact)).Append(")")
                  .Append(" | potkniecia ").Append(st).Append(".");
                lock (ExGate)
                {
                    for (int i = 0; i < _ex.Count; i++)
                    {
                        var x = _ex[i];
                        string stName = "?";
                        try { stName = x.St != null ? x.St.Name.ToString() : "?"; } catch { }
                        sb.Append(" | przyklad (").Append(x.Kind).Append("): ").Append(Nm(x.Who)).Append(" -> ").Append(stName)
                          .Append(x.Kind == "nie atakuje przy obozie" ? ", wrog " + Nm(x.Foe) : ", napastnik " + Nm(x.Foe))
                          .Append(" - odsiecz na miejscu ").Append(F0(x.Local)).Append(x.GarIn ? " (z zaloga " + F0(x.Gar) + ")" : " (zaloga " + F0(x.Gar) + " nie wyjdzie)")
                          .Append(" / oblegajacy z sojusznikami (waga 1) ").Append(F0(x.Bes)).Append(" = x").Append((x.Local > 0.01f ? x.Bes / x.Local : 0f).ToString("F2", Inv))
                          .Append(", od obozu ").Append(F1(x.D)).Append(" jedn., pierscien ").Append(F1(x.Ring));
                        if (x.Kind == "puszczona") sb.Append(", czekal ").Append(x.Hours.ToString("F1", Inv)).Append(" h (").Append((x.Hours / 24.0).ToString("F1", Inv)).Append(" dob, z nocami, od pierwszego czekania w tym oblezeniu)");
                    }
                }
                Log.Info(sb.ToString());
            }
            catch (Exception e) { Stumble(ref _sOther, "DayLine", e); }
        }

        /// <summary>OnSessionLaunched: latki MobilePartyAi raz na proces, postfiks na typie czynnego modelu (raz na typ), migawka, linia startu. Nie rzuca.</summary>
        internal static void SessionStart()
        {
            if (_h == null) _h = new Harmony("com.jeff.armoury.reliefwait592");
            Patch596();   // 596: postfiks 49 mysli AI (raz na proces)
            if (!_tried)
            {
                _tried = true;
                try
                {
                    _aiParty = AccessTools.FieldRefAccess<MobilePartyAi, MobileParty>("_mobileParty");
                    var m = AccessTools.DeclaredMethod(typeof(MobilePartyAi), "GetDefendSettlementBehavior");
                    if (m == null) _hHold = "BRAK (GetDefendSettlementBehavior)";
                    else { _h.Patch(m, postfix: new HarmonyMethod(typeof(ReliefWait592), nameof(HoldPostfix)) { priority = Priority.Low }); _hHold = "TAK (Low, po 528)"; }
                }
                catch (Exception e) { _hHold = "wyjatek " + e.GetType().Name; Stumble(ref _sOther, "SessionStart.Hold", e); }
                try
                {
                    var g = AccessTools.DeclaredMethod(typeof(MobilePartyAi), "GetBehaviors");
                    if (g == null) _hGate = "BRAK (GetBehaviors)";
                    else
                    {
                        _h.Patch(g, transpiler: new HarmonyMethod(typeof(ReliefWait592), nameof(GateTranspiler)));
                        _hGate = _anchors == 1 ? "TAK (kotwica 1/1)" : "BRAK (kotwic " + _anchors + "/1 - wyjatek gry :488 zostaje)";
                    }
                }
                catch (Exception e) { _hGate = "wyjatek " + e.GetType().Name; Stumble(ref _sOther, "SessionStart.Gate", e); }
            }
            try
            {
                var model = Campaign.Current != null && Campaign.Current.Models != null ? Campaign.Current.Models.MobilePartyAIModel : null;
                var m = PatchTarget.OfActive(model, "GetBestInitiativeBehavior",
                    new[] { typeof(MobileParty), typeof(AiBehavior).MakeByRefType(), typeof(MobileParty).MakeByRefType(), typeof(float).MakeByRefType(), typeof(Vec2).MakeByRefType() },
                    "odsiecz czeka (592)");
                if (m == null) _hInit = "BRAK (GetBestInitiativeBehavior)";
                else if (_patchedInit.Contains(m)) _hInit = "TAK (juz wczesniej w tym procesie, " + (m.DeclaringType != null ? m.DeclaringType.Name : "?") + ")";
                else
                {
                    _h.Patch(m, postfix: new HarmonyMethod(typeof(ReliefWait592), nameof(InitPostfix)) { priority = 50 });
                    _patchedInit.Add(m);
                    _hInit = "TAK (50: po 591 VeryLow, przed 335 Last; " + (m.DeclaringType != null ? m.DeclaringType.Name : "?") + ")";
                }
            }
            catch (Exception e) { _hInit = "wyjatek " + e.GetType().Name; Stumble(ref _sOther, "SessionStart.Init", e); }
            try
            {
                var model = Campaign.Current != null && Campaign.Current.Models != null ? Campaign.Current.Models.MobilePartyAIModel : null;
                var m = PatchTarget.OfActive(model, "GetBestInitiativeBehavior",
                    new[] { typeof(MobileParty), typeof(AiBehavior).MakeByRefType(), typeof(MobileParty).MakeByRefType(), typeof(float).MakeByRefType(), typeof(Vec2).MakeByRefType() },
                    "odsiecz czeka (592, znacznik po 335)");
                if (m == null) _hFinal = "BRAK";
                else if (_patchedFinal.Contains(m)) _hFinal = "TAK (juz wczesniej w tym procesie)";
                else
                {
                    _h.Patch(m, postfix: new HarmonyMethod(typeof(ReliefWait592), nameof(FinalPostfix)) { priority = Priority.Last, after = new[] { Id335 } });
                    _patchedFinal.Add(m);
                    _hFinal = "TAK (Last, po 335)";
                }
            }
            catch (Exception e) { _hFinal = "wyjatek " + e.GetType().Name; Stumble(ref _sOther, "SessionStart.Final", e); }
            var s = Settings.Current;
            try { if (s != null) Build(s); } catch (Exception e) { Stumble(ref _sOther, "SessionStart.Build", e); }
            try
            {
                float r = R;
                Log.Info(Tag + "start sesji | klucz Relief Waits When Outmatched " + (s != null && s.ReliefWaitsWhenOutmatched ? "TAK" : "NIE")
                         + " | czekanie (GetDefendSettlementBehavior) " + _hHold + " | wyjatek gry :488 (GetBehaviors) " + _hGate + " | inicjatywa " + _hInit + " | znacznik po 335 " + _hFinal
                         + " | lord AI z obrona osady oblezonej / lupionej: oblegajacy z sojusznikami w " + F1(2f * r) + " jedn. (waga 1) > 1.3 x odsiecz na pierscieniu i blizej (zaloga gdy razem > 1.5 x; czekajacy rusza przy <= 1.15, puszczony wraca przy > 1.6) -> czeka na pierscieniu "
                         + F1(4f * r) + "-" + F1(6f * r) + " jedn. od obozu (wzrok oblegajacego + 1), ucieczka przed napastnikiem dozwolona, bez ataku na wroga przy obozie; stan czekania trwa przez sen i przerwy do " + GraceH.ToString("F0", Inv) + " h (594) | migawka: osad "
                         + _snapSites + ", lordow " + _snapScope + (s != null ? Start596(s) : "") + ".");
            }
            catch (Exception e) { Stumble(ref _sOther, "SessionStart", e); }
        }
    }
}
