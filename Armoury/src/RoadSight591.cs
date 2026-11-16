using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using HarmonyLib;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 591 WIDZI I OMIJA (Jeff 16.11: "jedzie na slepo i widzi ze moje sily sa wieksze ale i tak jedzie bez sensu przed siebie ... powinno byc ze widzi moje
    /// sily i wycofuje sie i caly czas ma w glowie ze ma dojechac do X ale niech patrzy ze wrog jest przed nim"; regula 25.10 "AI walczy o zycie").
    /// Klucz LordsAvoidStrongerOnRoad.
    /// Przyczyna (audyt wf_826d0f68, punkt B "krotki wzrok"; dekompilacja DefaultMobilePartyAIModel.GetBestInitiativeBehavior 1.4.8, linie 118 i 177):
    /// gra szuka wrogow tylko w promieniu R x (num + 1) = 3R (R = EncounterModel.GetEncounterJoiningRadius, ok. 3 jedn. - czyli ok. 9 jedn.), choc lord
    /// widzi dalej (MobileParty.SeeingRange: DefaultMapVisibilityModel.GetPartySeeingRangeBase 12 jedn. w dzien, 6 noca, plus umiejetnosci i perki). Wrog
    /// silniejszy jadacy z naprzeciwka istnieje dla AI dopiero w 3R - a wtedy gonitwa jest juz przegrana (ucieczka gry startuje z 3R, wrog szybszy albo rowny).
    /// Regula (postfiks GetBestInitiativeBehavior czynnego modelu - PatchTarget.OfActive; Priority.VeryLow, czyli PO 590 Low i PRZED 335 Last):
    ///  - kto: lord AI (nie gracz, nie rod gracza, nie bandy/karawany/wiesniacy, nie Inni - Undead.Party, nie partie prologu) poza armia albo wodz armii,
    ///    poza bitwa, osada, obozem oblezenia i morzem, z zadaniem (DefaultBehavior) GoToSettlement / DefendSettlement / EscortParty; gdy gra sama juz daje
    ///    ucieczke albo atak z wynikiem &gt; 1 - nie ruszamy (jej decyzja; 590 dotyczy niedoczepionych czlonkow armii - zakresy rozlaczne);
    ///  - kogo widzi: partie lordow, armie (od wodza) i gracza w wojnie z nim, w polu (nie osada, bitwa, oboz oblezenia, tratwa, morze, doczepieni,
    ///    ShouldBeIgnored), DALEJ niz 3R (blizej decyduje gra i 590) i nie dalej niz jego SeeingRange (migawka co godzine w watku glownym - noc i perki
    ///    jak gra); droga do wroga jak gra (DistanceHelper.FindClosestDistanceFromMobilePartyToMobileParty, limit R x 2 x 10);
    ///  - kiedy grozny: (a) PRZED nim - kat od kierunku do celu &lt;= 60 st. i nie dalej niz cel + 2R - oraz zdolny go dopasc (predkosc bazowa wroga
    ///    &gt;= 0.9 x jego) albo stojacy przy drodze (odleglosc wroga od odcinka partia-cel &lt; 2R - wjechalby mu w zasieg); albo (b) zbliza sie
    ///    (cel ruchu wroga w strone partii - cos &gt;= 0.7, albo wrog goni wlasnie ja) i jest zdolny dopasc; dla obroncy (DefendSettlement) wobec
    ///    LastAttackerParty celu - pomijany (gra i tak ignoruje inicjatywe wobec niego, MobilePartyAi.cs:488 - sprawa 592);
    ///  - przewaga lokalna wroga: (wrog + 0.9 x jego sojusznicy w 2R) / (partia + jej sojusznicy w 2R) &gt; 1.06 - prog gry: z daleka (num18 = 1) wynik
    ///    ucieczki 0.9434 x clamp(1/a) przekracza 1 dopiero przy przewadze wroga 1.06 (CalculateInitiativeScoresForEnemy); sojusznicy wg migawki (ta sama
    ///    MapFaction, agresja &gt; 0.01, nie doczepieni, poza bitwa / obozem / garnizonem / milicja; waga 1 w R, liniowo do 0 w 2R - jak b gry);
    ///    bramka ShouldConsiderAvoiding modelu (z postfiksem 386 AvoidPact - pakt rodu gracza wygrywa);
    ///  - co robi: inicjatywa FleeToPoint od najgrozniejszego (wynik 1.01), averageEnemyVec wzorem gry (osiem kierunkow, wektor W STRONE wrogow - konwencja
    ///    gry). Kierunek ruchu wybiera gra (MobilePartyAi.GetFleeBehavior / CalculateFleePosition, linie 738-930): partia szybsza od wroga objezdza go lukiem
    ///    w strone nastepnego punktu swojej drogi (NextLongTermPathPoint, obrot o kat bezpiecznego miniecia) = "omija"; wolniejsza cofa sie wprost od niego;
    ///    w obu przypadkach gra skreca do przyjaznej partii (GetNearbyPartyToFlee) albo przyjaznej twierdzy (GetBehaviorForNearbySettlementToFlee)
    ///    lezacej w kierunku ucieczki. Cel strategiczny (DefaultBehavior) NIE ruszany - gdy droga wolna, AI wraca do niego samo.
    ///  - pamiec zagrozenia 1 h (bez wahadla co 0.25 h): po wyzwoleniu ucieczka przed tym wrogiem trwa, dopoki jest w zasiegu wzroku x 1.25 i nadal
    ///    silniejszy, najdluzej 1 h od ostatniego pelnego wyzwolenia (gdy odwrocony plecami kat juz nie pasuje).
    ///  - recenzja 591: (1) czekanie najwyzej 6 h na tego samego wroga, ktory NIE zbliza sie i nie goni (epizod = wyzwolenia w odstepach &lt;= 3 h) -
    ///    potem decyduje gra w 3R (koniec wahadla na skraju wzroku); (2) lord, ktory uciekl do przyjaznej twierdzy, zostaje w niej (ucieczka gry
    ///    w osadzie = zostan, MobilePartyAi.GetFleeBehavior :741), dopoki wrog z pamieci stoi w zasiegu wzroku x 1.25 od bramy, dalej niz 3R
    ///    i nadal silniejszy (ten sam limit 6 h); (3) sojusznicy liczeni dla PARY partia-wrog jak 530 (nie w wojnie ze swoim, w wojnie z wrogiem -
    ///    sojusze Diplomacy), niedoczepieni czlonkowie tej samej armii tez (Army.EstimatedStrength liczy tylko doczepionych); (4) wrog stojacy
    ///    grozi tylko przy drodze, oddalajacy sie - tylko przy drodze albo gdy wroci; (5) wzrok w migawce takze dla lorda w osadzie.
    /// Kolizje: 590 (Low) - inny zakres; 335 (Last) moze nadpisac (obronca/chroniony - EngageParty/EscortParty wobec X); 500-b / 530 - postfiksy
    /// CalculateInitiativeScoresForEnemy dla wrogow w 3R, nie dotycza; NightRest/NightMarch - sen = AI wylaczone / Hold, inicjatywa nie biegnie.
    /// Watki AI: tylko odczyty jak gra, migawka (zakres, wzrok, sojusznicy) budowana w watku glownym i podmieniana w calosci, liczniki Interlocked,
    /// przyklady pod lockiem (3/doba, nazwy w watku glownym); bledy liczone, bez globalnego wylacznika.
    /// Linie: "Widzi i omija (591): start sesji ..." i "Widzi i omija (591): doba N ...".
    /// </summary>
    internal static class RoadSight591
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private const string Tag = "Widzi i omija (591): ";
        private const int ExMax = 3;
        private const int MaxFoes = 8;
        private const float RDef = 3f;
        private const float CosFront = 0.5f;      // kat 60 st. od kierunku do celu
        private const float CosApproach = 0.7f;   // wrog jedzie w strone partii (ok. 45 st.)
        private const float CatchSpeed = 0.9f;    // wrog dopadnie: jego predkosc >= 0.9 x nasza
        private const float FleeEdge = 1.06f;     // prog gry dla ucieczki z daleka (0.9434 x 1/a > 1)
        private const float Score = 1.01f;
        private const float MemHours = 1f;
        private const float WaitMax = 6f;         // recenzja 591: najdluzej tyle godzin czeka na niezblizajacego sie wroga
        private const float EpisodeGap = 3f;      // wyzwolenia przed tym samym wrogiem w odstepie <= 3 h = ten sam epizod czekania
        private const float CosRecede = 0.3f;     // wrog jedzie od partii

        private sealed class Nb { internal MobileParty[] P; internal float[] S; }

        private sealed class Snap
        {
            internal Dictionary<MobileParty, float> See;   // zakres reguly -> SeeingRange (watek glowny, ta godzina; takze w osadzie)
            internal Dictionary<MobileParty, Nb> Near;     // partia w polu -> partie w polu w 2R (sila x waga b), strona liczona dla pary
        }

        private sealed class Mem { internal MobileParty Foe; internal double Until, Start, Last; }

        private sealed class Ex
        {
            internal MobileParty Who, Foe;
            internal string Goal;   // tylko StringId/rodzaj - nazwy w watku glownym
            internal object GoalRef;
            internal float D, Own, FoeStr, Angle, Spd, FoeSpd, See;
            internal bool Arc, Approach;
        }

        private static Harmony _h;
        private static string _hPatch = "nie wpieta";
        private static readonly HashSet<System.Reflection.MethodBase> _patched = new HashSet<System.Reflection.MethodBase>();
        private static Snap _snap;
        private static int _day = -1;
        private static int _iEval, _iGame, _iSeen, _iPact, _iWeaker, _iSide, _iSkip592, _iFlee, _iArc, _iBack, _iMem, _iPlayer, _iStay, _iGiveUp, _sInit, _sOther;
        private static ConcurrentDictionary<MobileParty, byte> _dayLords = new ConcurrentDictionary<MobileParty, byte>();
        private static ConcurrentDictionary<MobileParty, Mem> _mem = new ConcurrentDictionary<MobileParty, Mem>();
        private static readonly object ExGate = new object();
        private static readonly List<Ex> _ex = new List<Ex>(ExMax);
        private static readonly HashSet<MobileParty> _exLords = new HashSet<MobileParty>();
        private static int _snapScope, _snapField;

        /// <summary>600 (watek glowny, tylko odczyt): lord stoi w przyjaznej osadzie po ucieczce 591, a wrog z pamieci jeszcze grozi (pamiec odswiezana
        /// przez galaz "zostaje w twierdzy" co tik AI, Until = teraz + 1 h). Bezczynnosc armii (600) nie rosnie w tej godzinie.</summary>
        internal static bool StaysInFort(MobileParty p)
        {
            Mem m;
            return p != null && p.CurrentSettlement != null && _mem.TryGetValue(p, out m) && m != null && m.Foe != null && m.Until >= CampaignTime.Now.ToHours;
        }

        internal static void Reset()
        {
            _day = -1;
            ClearDay();
            Volatile.Write(ref _snap, null);
            _mem = new ConcurrentDictionary<MobileParty, Mem>();
            _sInit = _sOther = 0;
        }

        private static void ClearDay()
        {
            Interlocked.Exchange(ref _iEval, 0); Interlocked.Exchange(ref _iGame, 0); Interlocked.Exchange(ref _iSeen, 0); Interlocked.Exchange(ref _iPact, 0);
            Interlocked.Exchange(ref _iWeaker, 0); Interlocked.Exchange(ref _iSide, 0); Interlocked.Exchange(ref _iSkip592, 0); Interlocked.Exchange(ref _iFlee, 0);
            Interlocked.Exchange(ref _iArc, 0); Interlocked.Exchange(ref _iBack, 0); Interlocked.Exchange(ref _iMem, 0); Interlocked.Exchange(ref _iPlayer, 0);
            Interlocked.Exchange(ref _iStay, 0); Interlocked.Exchange(ref _iGiveUp, 0);
            _dayLords = new ConcurrentDictionary<MobileParty, byte>();
            lock (ExGate) { _ex.Clear(); _exLords.Clear(); }
        }

        private static void Stumble(ref int counter, string where, Exception e)
        {
            int n = Interlocked.Increment(ref counter);
            try { if (n <= 3 || n % 100 == 0) Log.Error("RoadSight591." + where + " (potkniecie " + n + ")", e); } catch { }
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

        private static bool Task(AiBehavior b) { return b == AiBehavior.GoToSettlement || b == AiBehavior.DefendSettlement || b == AiBehavior.EscortParty; }

        /// <summary>Partia w polu (dla sojusznikow i wrogow): nie doczepiona, poza osada / bitwa / oblezeniem / morzem.</summary>
        private static bool Field(MobileParty x)
        {
            if (x == null || !x.IsActive || x.AttachedTo != null) return false;
            if (x.CurrentSettlement != null || x.MapEvent != null || x.BesiegerCamp != null || x.BesiegedSettlement != null) return false;
            if (x.IsCurrentlyAtSea || x.IsInRaftState || x.IsGarrison || x.IsMilitia) return false;
            return true;
        }

        // ------------------------------------------------------------ watek glowny: migawka
        /// <summary>Stala czesc zakresu (watek glowny - Undead/Prologue czytaja slowniki): lord AI, nie rod gracza, nie Inni, nie prolog.</summary>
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

        /// <summary>Co godzine (watek glowny): migawka zakresu, wzroku i sojusznikow; sprzatanie pamieci. Tania: jeden przeglad 2R na partie lorda w polu.</summary>
        private static void Build(Settings s)
        {
            if (!s.LordsAvoidStrongerOnRoad) { Volatile.Write(ref _snap, null); return; }
            float r = R;
            var see = new Dictionary<MobileParty, float>(256);
            var near = new Dictionary<MobileParty, Nb>(512);
            var np = new List<MobileParty>(16);
            var ns = new List<float>(16);
            int field = 0;
            var all = MobileParty.All;
            for (int i = 0; i < all.Count; i++)
            {
                var x = all[i];
                try
                {
                    if (x == null || !(x.IsLordParty || x.IsMainParty)) continue;
                    if (StaticScope(x)) see[x] = x.SeeingRange;   // recenzja 591 (B3): takze lord w osadzie - wyjazd na odsiecz zaczyna sie z osady
                    if (!Field(x) || x.MapFaction == null) continue;
                    field++;
                    np.Clear(); ns.Clear();
                    Vec2 xp = x.GetPosition2D;
                    var d = MobileParty.StartFindingLocatablesAroundPosition(xp, 2f * r);
                    for (var a = MobileParty.FindNextLocatable(ref d); a != null; a = MobileParty.FindNextLocatable(ref d))
                    {
                        if (a == x || a.MapFaction == null || !Field(a) || a.IsBandit) continue;
                        if (!(a.Aggressiveness > 0.01f) && !a.IsMainParty) continue;
                        // recenzja 591: bez wycinania tej samej armii - Army.EstimatedStrength (Army.cs:122) liczy tylko wodza i doczepionych,
                        // doczepieni odpadaja w Field, a niedoczepieni czlonkowie nie sa w Str(x) (gdy a wodzem - Str(a) bez x, bez podwojnego liczenia)
                        float dist = a.GetPosition2D.Distance(xp);
                        if (dist >= 2f * r) continue;
                        float w = dist < r ? 1f : 1f - (dist - r) / r;
                        np.Add(a); ns.Add(Str(a) * w);
                    }
                    if (np.Count > 0) near[x] = new Nb { P = np.ToArray(), S = ns.ToArray() };
                }
                catch (Exception e) { Stumble(ref _sOther, "Build", e); }
            }
            _snapScope = see.Count; _snapField = field;
            Volatile.Write(ref _snap, new Snap { See = see, Near = near });
            try
            {
                if (_mem.Count > 0)
                {
                    double now = CampaignTime.Now.ToHours;
                    List<MobileParty> drop = null;
                    foreach (var kv in _mem) if (kv.Key == null || !kv.Key.IsActive || Math.Max(kv.Value.Until, kv.Value.Last + EpisodeGap) < now) { if (drop == null) drop = new List<MobileParty>(); drop.Add(kv.Key); }
                    if (drop != null) { Mem m; foreach (var p in drop) _mem.TryRemove(p, out m); }
                }
            }
            catch (Exception e) { Stumble(ref _sOther, "Build.Mem", e); }
        }

        // ------------------------------------------------------------ watki AI
        /// <summary>Recenzja 591: sila stojacych obok x po stronie friend przeciw enemy - predykat jak 530 (nie w wojnie z friend, w wojnie z enemy),
        /// wiec sojusze Diplomacy wchodza, a neutralni i wrogowie obu (bandy) nie. Tylko odczyt (migawka + frakcje).</summary>
        private static float Side(Snap s, MobileParty x, IFaction friend, IFaction enemy)
        {
            Nb nb;
            if (s.Near == null || !s.Near.TryGetValue(x, out nb)) return 0f;
            float sum = 0f;
            for (int i = 0; i < nb.P.Length; i++)
            {
                var f = nb.P[i].MapFaction;
                if (f == null || FactionManager.IsAtWarAgainstFaction(f, friend) || !FactionManager.IsAtWarAgainstFaction(f, enemy)) continue;
                sum += nb.S[i];
            }
            return sum;
        }

        /// <summary>Wrog jedzie w strone punktu (toE = kierunek od punktu do wroga) albo goni wlasnie te partie.</summary>
        private static bool Approaching(MobileParty e, MobileParty p, Vec2 ep, Vec2 toE)
        {
            if (e.ShortTermTargetParty == p) return true;
            if (!e.IsMoving) return false;
            Vec2 mv = e.MoveTargetPoint.ToVec2() - ep;
            float ml = mv.Length;
            return ml > 0.01f && (mv * (1f / ml)).DotProduct(-toE) >= CosApproach;
        }

        /// <summary>Postfiks Priority.VeryLow GetBestInitiativeBehavior czynnego modelu (watki AI, co AiCheckInterval). Po 590 (Low), przed 335 (Last). Nie rzuca.</summary>
        public static void InitPostfix(MobileParty __0, ref AiBehavior __1, ref MobileParty __2, ref float __3, ref Vec2 __4)
        {
            try
            {
                var snap = _snap;
                if (snap == null || __0 == null) return;
                float see;
                if (!snap.See.TryGetValue(__0, out see)) return;
                var s = Settings.Current;
                if (s == null || !s.LordsAvoidStrongerOnRoad) return;
                var p = __0;
                if (!p.IsActive || p.MapEvent != null || p.BesiegerCamp != null || p.IsCurrentlyAtSea || p.IsInRaftState) return;
                if (p.AttachedTo != null || (p.Army != null && p.Army.LeaderParty != p)) return;
                var beh = p.DefaultBehavior;
                if (!Task(beh)) return;
                if (p.CurrentSettlement != null && (!_mem.ContainsKey(p) || p.CurrentSettlement == p.TargetSettlement)) return;   // w osadzie tylko po ucieczce 591 (recenzja 591)
                Interlocked.Increment(ref _iEval);
                if (__3 > 1f) { Interlocked.Increment(ref _iGame); return; }   // gra (albo 590) juz ucieka / atakuje - jej decyzja
                float r = R;
                if (!(see > 3f * r)) return;   // noca wzrok (6) krotszy niz 3R - gra widzi tyle samo
                var fp = p.MapFaction;
                if (fp == null) return;
                var lastAttacker = beh == AiBehavior.DefendSettlement && p.TargetSettlement != null ? p.TargetSettlement.LastAttackerParty : null;
                double now = CampaignTime.Now.ToHours;
                Mem mem;
                if (!_mem.TryGetValue(p, out mem)) mem = null;
                var model = Campaign.Current.Models.MobilePartyAIModel;

                // recenzja 591 (2): lord w przyjaznej twierdzy po ucieczce przed wrogiem z pamieci - zostaje (ucieczka gry w osadzie = GoToSettlement do
                // biezacej, MobilePartyAi.GetFleeBehavior :741), dopoki wrog stoi w zasiegu wzroku x 1.25 od bramy, dalej niz 3R i nadal silniejszy;
                // bez tego: wyjazd (gra w osadzie widzi tylko 3R) -> 591 za brama -> wjazd -> wyjazd co tik AI
                if (p.CurrentSettlement != null)
                {
                    var st = p.CurrentSettlement;
                    if (mem == null || mem.Until < now || mem.Foe == null) return;
                    if (!st.IsFortification || st.SiegeEvent != null || st.MapFaction == null || FactionManager.IsAtWarAgainstFaction(st.MapFaction, fp)) return;
                    var e = mem.Foe;
                    if (e == lastAttacker || !Field(e) || e.MapFaction == null || !FactionManager.IsAtWarAgainstFaction(e.MapFaction, fp)) return;
                    Vec2 gp = st.GatePosition.ToVec2();
                    Vec2 ep = e.GetPosition2D;
                    float d = gp.Distance(ep);
                    if (d <= 3f * r || d > see * 1.25f) return;   // blizej decyduje gra, dalej - droga wolna
                    float foe = Str(e) + 0.01f + 0.9f * Side(snap, e, e.MapFaction, fp);
                    float own = Str(p) + 0.01f;   // w osadzie bez sojusznikow z migawki (ostroznie - jak gra nie liczy zalogi)
                    if (!(foe / own > FleeEdge)) return;
                    if (!model.ShouldConsiderAvoiding(p, e)) { Interlocked.Increment(ref _iPact); return; }
                    Vec2 toE = (ep - gp) * (1f / d);
                    bool apprS = Approaching(e, p, ep, toE);
                    if (!apprS && now - mem.Start > WaitMax) { Interlocked.Increment(ref _iGiveUp); return; }
                    __1 = AiBehavior.FleeToPoint;
                    __2 = e;
                    __3 = Score;
                    __4 = toE;
                    _mem[p] = new Mem { Foe = e, Until = now + MemHours, Start = mem.Start, Last = now };
                    Interlocked.Increment(ref _iStay);
                    if (_dayLords.Count < 5000) _dayLords[p] = 1;
                    return;
                }

                Vec2 pp = p.GetPosition2D;
                Vec2 tp;
                object goalRef;
                if (beh == AiBehavior.EscortParty)
                {
                    var tg = p.TargetParty;
                    if (tg == null || !tg.IsActive) return;
                    tp = tg.GetPosition2D; goalRef = tg;
                }
                else
                {
                    var ts = p.TargetSettlement;
                    if (ts == null) return;
                    tp = ts.GatePosition.ToVec2(); goalRef = ts;
                }
                float dT = pp.Distance(tp);
                Vec2 dirT = dT > 0.01f ? (tp - pp) * (1f / dT) : Vec2.Zero;
                MobileParty memFoe = mem != null && mem.Until >= now ? mem.Foe : null;
                float spd = p.LastCalculatedBaseSpeed;
                float own0 = Str(p) + 0.01f;

                MobileParty best = null; float bestKey = 0f, bestD = 0f, bestFoe = 0f, bestOwn = 0f, bestAng = 0f, bestFs = 0f; bool bestFull = false, bestAppr = false;
                float[] fs = null; Vec2[] fv = null; int fn = 0;
                var data = MobileParty.StartFindingLocatablesAroundPosition(pp, see * 1.25f);
                for (var e = MobileParty.FindNextLocatable(ref data); e != null; e = MobileParty.FindNextLocatable(ref data))
                {
                    if (e == p || !(e.IsLordParty || e.IsMainParty) || e.IsBandit || e.IsCaravan || e.IsVillager || e.ShouldBeIgnored) continue;
                    if (!Field(e)) continue;
                    var fe = e.MapFaction;
                    if (fe == null || !FactionManager.IsAtWarAgainstFaction(fe, fp)) continue;
                    Vec2 ep = e.GetPosition2D;
                    float d = pp.Distance(ep);
                    if (d <= 3f * r) continue;   // blizej decyduje gra (i 590)
                    bool isMem = e == memFoe;
                    if (d > see && !isMem) continue;
                    if (e == lastAttacker) { Interlocked.Increment(ref _iSkip592); continue; }   // 592: obronca wobec napastnika celu - gra ignoruje inicjatywe
                    Interlocked.Increment(ref _iSeen);
                    Vec2 toE = (ep - pp) * (1f / d);
                    float cosA = dirT.DotProduct(toE);
                    float eSpd = e.LastCalculatedBaseSpeed;
                    bool fast = eSpd >= CatchSpeed * spd;
                    bool front = dT > r && cosA >= CosFront && d < dT + 2f * r;
                    bool nearRoad = false;
                    if (front)
                    {
                        // odleglosc wroga od odcinka partia-cel
                        float t = MBMath.ClampFloat((ep - pp).DotProduct(dirT), 0f, dT);
                        nearRoad = (pp + dirT * t).Distance(ep) < 2f * r;
                    }
                    bool appr = Approaching(e, p, ep, toE);
                    bool moving = e.IsMoving;
                    bool receding = false;
                    if (moving && !appr)
                    {
                        Vec2 mv = e.MoveTargetPoint.ToVec2() - ep;
                        float ml = mv.Length;
                        receding = ml > 0.01f && (mv * (1f / ml)).DotProduct(toE) > CosRecede;
                    }
                    // recenzja 591 (B2): stojacy grozi tylko przy drodze; oddalajacy sie przed nim - tylko przy drodze; predkosc bazowa ("fast") nie
                    // wystarcza sama - wrog musi jechac w nasza strone albo w poprzek drogi
                    bool full = (front && nearRoad) || (fast && (appr || (front && moving && !receding)));
                    if (!full && !(isMem && d <= see * 1.25f)) { Interlocked.Increment(ref _iSide); continue; }
                    // recenzja 591 (W1): najpierw tanie bramki (sila, pakt), sciezka na koncu
                    float foe = Str(e) + 0.01f + 0.9f * Side(snap, e, fe, fp);
                    float own = own0 + Side(snap, p, fp, fe);
                    float adv = foe / own;
                    if (!(adv > FleeEdge)) { Interlocked.Increment(ref _iWeaker); continue; }
                    if (!model.ShouldConsiderAvoiding(p, e)) { Interlocked.Increment(ref _iPact); continue; }   // 386 AvoidPact i bramki gry
                    // droga do wroga jak gra (rzeka, morze)
                    float dn, lr;
                    if (!DistanceHelper.FindClosestDistanceFromMobilePartyToMobileParty(p, e, p.NavigationCapability, r * 2f * 10f, out dn, out lr)) { Interlocked.Increment(ref _iSide); continue; }
                    float w = Math.Min(adv, 3f);
                    if (fs == null) { fs = new float[MaxFoes]; fv = new Vec2[MaxFoes]; }
                    if (fn < MaxFoes) { fs[fn] = w; fv[fn] = toE; fn++; }
                    float key = w * (see / d) * (full ? 1f : 0.5f);
                    if (key > bestKey)
                    {
                        bestKey = key; best = e; bestD = d; bestFoe = foe; bestOwn = own; bestAng = (float)(Math.Acos(MBMath.ClampFloat(cosA, -1f, 1f)) * 180.0 / Math.PI);
                        bestFull = full; bestAppr = appr; bestFs = eSpd;
                    }
                }
                if (best == null || fn == 0) return;

                // recenzja 591 (1): epizod czekania na tego samego wroga (wyzwolenia w odstepie <= 3 h); niezblizajacy sie i nie goniacy wrog
                // zatrzymuje najwyzej na 6 h - potem decyduje gra w 3R (bez wahadla na skraju wzroku w nieskonczonosc)
                double start = now;
                if (bestFull)
                {
                    if (mem != null && mem.Foe == best && now - mem.Last <= EpisodeGap) start = mem.Start;
                    if (!bestAppr && now - start > WaitMax) { Interlocked.Increment(ref _iGiveUp); return; }
                }

                // averageEnemyVec - osiem kierunkow, wzor gry (wektor w strone wrogow)
                Vec2 vec = Vec2.Zero; float top = 0f;
                for (int i = 0; i < 8; i++)
                {
                    var v = new Vec2(TaleWorlds.Library.MathF.Sin(i / 8f * (float)Math.PI * 2f), TaleWorlds.Library.MathF.Cos(i / 8f * (float)Math.PI * 2f));
                    float sum = 0f;
                    for (int j = 0; j < fn; j++)
                    {
                        float q = fv[j].DistanceSquared(v);
                        if (q > 1f) q = 1f + (q - 1f) * 0.5f;
                        sum += q * fs[j];
                    }
                    if (sum > top) { vec = -v; top = sum; }
                }
                __1 = AiBehavior.FleeToPoint;
                __2 = best;
                __3 = Score;
                __4 = vec;
                if (bestFull) _mem[p] = new Mem { Foe = best, Until = now + MemHours, Start = start, Last = now };
                else Interlocked.Increment(ref _iMem);
                Interlocked.Increment(ref _iFlee);
                bool arc = spd > bestFs;   // gra: szybszy objezdza lukiem (CalculateFleePosition), wolniejszy cofa sie
                if (arc) Interlocked.Increment(ref _iArc); else Interlocked.Increment(ref _iBack);
                if (best.IsMainParty) Interlocked.Increment(ref _iPlayer);
                if (_dayLords.Count < 5000) _dayLords[p] = 1;
                Note(p, best, goalRef, beh, bestD, bestOwn, bestFoe, bestAng, spd, bestFs, see, arc, bestAppr);
            }
            catch (Exception e) { Stumble(ref _sInit, "InitPostfix", e); }
        }

        private static void Note(MobileParty p, MobileParty e, object goal, AiBehavior beh, float d, float own, float foe, float ang, float spd, float fspd, float see, bool arc, bool appr)
        {
            lock (ExGate)
            {
                if (_ex.Count >= ExMax || !_exLords.Add(p)) return;
                _ex.Add(new Ex { Who = p, Foe = e, GoalRef = goal, Goal = beh.ToString(), D = d, Own = own, FoeStr = foe, Angle = ang, Spd = spd, FoeSpd = fspd,
                                 See = see, Arc = arc, Approach = appr });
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

        private static string GoalName(object g)
        {
            try
            {
                var mp = g as MobileParty;
                if (mp != null) return Nm(mp);
                var st = g as TaleWorlds.CampaignSystem.Settlements.Settlement;
                return st != null ? st.Name.ToString() : "?";
            }
            catch { return "?"; }
        }

        private static string F0(float v) { return v.ToString("F0", Inv); }
        private static string F1(float v) { return v.ToString("F1", Inv); }

        // ------------------------------------------------------------ watek glowny
        /// <summary>Co godzine (watek glowny): migawka, linia doby przy zmianie dnia.</summary>
        internal static void Hourly()
        {
            var s = Settings.Current;
            if (s == null) return;
            try { Build(s); } catch (Exception e) { Stumble(ref _sOther, "Hourly.Build", e); }
            int day = (int)CampaignTime.Now.ToDays;
            if (_day < 0) _day = day;
            else if (day != _day) { DayLine(s); ClearDay(); _day = day; }
        }

        private static void DayLine(Settings s)
        {
            try
            {
                int flee = Volatile.Read(ref _iFlee);
                int st = _sInit + _sOther;
                if (!s.LordsAvoidStrongerOnRoad && flee + st + Volatile.Read(ref _iStay) == 0) return;
                var sb = new StringBuilder(768);
                sb.Append(Tag).Append("doba ").Append(_day).Append(" | klucz ").Append(s.LordsAvoidStrongerOnRoad ? "TAK" : "NIE")
                  .Append(" | migawka: lordow z zadaniem w zakresie ").Append(_snapScope).Append(", partii w polu ").Append(_snapField)
                  .Append(" | ocen inicjatywy (zadanie GoToSettlement/DefendSettlement/EscortParty) ").Append(Volatile.Read(ref _iEval))
                  .Append(" (gra/590 juz uciekala albo atakowala > 1: ").Append(Volatile.Read(ref _iGame)).Append(")")
                  .Append(" | wrogow widzianych dalej niz 3R ").Append(Volatile.Read(ref _iSeen))
                  .Append(": z boku / nie dopadnie / bez drogi ").Append(Volatile.Read(ref _iSide))
                  .Append(", bez ucieczki wg modelu/paktu 386 ").Append(Volatile.Read(ref _iPact))
                  .Append(", nie silniejszy (<= 1.06) ").Append(Volatile.Read(ref _iWeaker))
                  .Append(", napastnik celu obroncy (592) ").Append(Volatile.Read(ref _iSkip592))
                  .Append(" | 591 ZMIENIL INICJATYWE ").Append(flee).Append(" razy (omija lukiem - szybszy ").Append(Volatile.Read(ref _iArc))
                  .Append(", cofa sie - wolniejszy ").Append(Volatile.Read(ref _iBack)).Append(", z pamieci 1 h ").Append(Volatile.Read(ref _iMem))
                  .Append("), zostal w twierdzy (wrog z pamieci w zasiegu) ").Append(Volatile.Read(ref _iStay))
                  .Append(", koniec czekania > 6 h (wrog sie nie zbliza - decyduje gra) ").Append(Volatile.Read(ref _iGiveUp))
                  .Append(", lordow ").Append(_dayLords.Count).Append(", przed graczem ").Append(Volatile.Read(ref _iPlayer))
                  .Append(" | potkniecia ").Append(st).Append(".");
                lock (ExGate)
                {
                    for (int i = 0; i < _ex.Count; i++)
                    {
                        var x = _ex[i];
                        sb.Append(" | przyklad: ").Append(Nm(x.Who)).Append(" (").Append(x.Goal).Append(" -> ").Append(GoalName(x.GoalRef)).Append(") ")
                          .Append(x.Arc ? "omija" : "cofa sie przed").Append(" ").Append(Nm(x.Foe)).Append(" z ").Append(F1(x.D)).Append(" jedn. (wzrok ").Append(F1(x.See))
                          .Append("), kat od drogi ").Append(F0(x.Angle)).Append(" st.").Append(x.Approach ? ", zbliza sie" : "")
                          .Append(" - sily: swoi ").Append(F0(x.Own)).Append(" / wrog z sojusznikami ").Append(F0(x.FoeStr))
                          .Append(", predkosc ").Append(F1(x.Spd)).Append(" / wroga ").Append(F1(x.FoeSpd));
                    }
                }
                Log.Info(sb.ToString());
            }
            catch (Exception e) { Stumble(ref _sOther, "DayLine", e); }
        }

        /// <summary>OnSessionLaunched: postfiks na typie czynnego modelu (raz na typ w procesie), migawka, linia startu. Nie rzuca.</summary>
        internal static void SessionStart()
        {
            try
            {
                var model = Campaign.Current != null && Campaign.Current.Models != null ? Campaign.Current.Models.MobilePartyAIModel : null;
                var m = PatchTarget.OfActive(model, "GetBestInitiativeBehavior",
                    new[] { typeof(MobileParty), typeof(AiBehavior).MakeByRefType(), typeof(MobileParty).MakeByRefType(), typeof(float).MakeByRefType(), typeof(Vec2).MakeByRefType() },
                    "widzi i omija (591)");
                if (m == null) _hPatch = "BRAK (GetBestInitiativeBehavior)";
                else if (_patched.Contains(m)) _hPatch = "TAK (juz wczesniej w tym procesie, " + (m.DeclaringType != null ? m.DeclaringType.Name : "?") + ")";
                else
                {
                    if (_h == null) _h = new Harmony("com.jeff.armoury.roadsight591");
                    _h.Patch(m, postfix: new HarmonyMethod(typeof(RoadSight591), nameof(InitPostfix)) { priority = Priority.VeryLow });
                    _patched.Add(m);
                    _hPatch = "TAK (VeryLow, po 590 Low, przed 335 Last; " + (m.DeclaringType != null ? m.DeclaringType.Name : "?") + ")";
                }
            }
            catch (Exception e) { _hPatch = "wyjatek " + e.GetType().Name; Stumble(ref _sOther, "SessionStart.Patch", e); }
            var s = Settings.Current;
            try { if (s != null) Build(s); } catch (Exception e) { Stumble(ref _sOther, "SessionStart.Build", e); }
            try
            {
                float r = R;
                Log.Info(Tag + "start sesji | klucz Lords Avoid Stronger On Road " + (s != null && s.LordsAvoidStrongerOnRoad ? "TAK" : "NIE") + " | latka " + _hPatch
                         + " | lord AI z zadaniem (GoToSettlement/DefendSettlement/EscortParty) poza armia albo wodz widzi wroga od " + F1(3f * r)
                         + " jedn. (3R) do swojego wzroku (gra: 12 dzien / 6 noc + umiejetnosci); przed nim do 60 st. albo zbliza sie, zdolny dopasc, przewaga z sojusznikami w "
                         + F1(2f * r) + " jedn. > 1.06 -> ucieczka gry (szybszy omija lukiem, wolniejszy cofa sie), cel zostaje; pamiec 1 h, czekanie na niezblizajacego sie najwyzej 6 h, w twierdzy po ucieczce zostaje | migawka: lordow "
                         + _snapScope + ", partii w polu " + _snapField + ".");
            }
            catch (Exception e) { Stumble(ref _sOther, "SessionStart", e); }
        }
    }
}
