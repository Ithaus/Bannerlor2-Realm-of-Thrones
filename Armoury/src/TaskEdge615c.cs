using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 615c DRUZYNA Z ZADANIEM NIE SKRECA NA WROGA PRZY MALEJ PRZEWADZE (Jeff 17.11 "tak rob wszystkie 5" po raporcie o pojmaniu Stannisa; regula 25.10
    /// "AI walczy o zycie"; "AI te same zasady co gracz"). Klucz TaskedLordsAvoidSmallEdge.
    /// Przyczyna (log Jeffa Armoury-2026-11-17_00-45-46, sledztwo wf_aae0caa9): druzyny Stannisa z zadaniem obrony Hull / Harvest Hall skrecaly na gracza
    /// (EngageParty z inicjatywy) przy przewadze 1.58 (sila 830 vs 526 - prog 530 to 1.30) i przegrywaly do zera; gra zaniza sile druzyny gracza, a kolejne
    /// druzyny powtarzaly ten sam blad, bo AI nie pamieta, jak skonczyla sie poprzednia bitwa z tym wodzem.
    /// Regula (postfiks DefaultMobilePartyAIModel.CalculateInitiativeScoresForEnemy, priorytet 50 - PO 500-b Low (200) i 530 VeryLow (100); w Harmony
    /// wyzszy priorytet biegnie pierwszy - recenzja 615c; postfiksy GetBestInitiativeBehavior 590 / 591 / 335 / 596 biegna pozniej i widza juz przycieta
    /// inicjatywe; watki AI, tylko odczyty). 615c widzi wiec tylko ataki, ktore 530 przepuscil:
    ///  (A) ZADANIE - lord AI (zakres 530: partia lorda, cel w polu, w wojnie) z zadaniem: DefaultBehavior GoToSettlement / DefendSettlement / EscortParty
    ///      (obrona i odsiecz osady, eskorta, dojazd do armii - niedoczepiony czlonek ma EscortParty do wodza) albo wodz armii czekajacej na zbiorke
    ///      (Army.IsWaitingForArmyMembers) - zaczepia wroga z inicjatywy tylko przy przewadze lokalnej z sojusznikami (miara 530: AttackOdds530.Count,
    ///      sojusznicy celu z innych krolestw) >= TaskEdge (2.0, nie mniej niz AiAttackEdgePercent). Bez progu (zostaje 530): wrog przy celu zadania (2R od
    ///      bramy osady albo od eskortowanego; ostatni napastnik bronionej osady), wrog na drodze (na odcinku partia-cel, najwyzej 1R od niego).
    ///      Recenzja 615c: wrog goniacy te partie NIE zdejmuje progu (gracz klikajacy druzyne Stannisa znosil prog; skret na gonca nic nie daje - jak
    ///      dogoni, bitwa i tak bedzie, a przy ataku &lt; 1 gra liczy ucieczke).
    ///  (B) PAMIEC PORAZKI - wodz X (gracz albo lord AI, ta sama zasada) wygral bitwe w polu (koniec MapEvent z wygranym, bez osady), a strata strony
    ///      przegranej (TroopCasualties: zabici, ranni, rozbici) >= MinFoeLoss ludzi, a po przegranej byla partia lorda. Recenzja 615c: liczy sie wygrana
    ///      MIMO slabszej pozycji, nie sama wygrana - stosunek strat dzielony przez przewage liczebna zwyciezcy na starcie (HealthyTroopCountAtMapEventStart
    ///      stron, gdy zwyciezca byl liczniejszy): L = (strata przegranych / strata zwyciezcow) / max(1, ludzie zwyciezcow / ludzie przegranych) >= 3.
    ///      Mnoznik m0 = min(sqrt(L), MemMultMax 3) (prawo kwadratowe: L 3 -> x1.73, L 9 -> x3); maleje liniowo do 1 w MemDays (30) dob; nowa bitwa
    ///      odnawia wpis tylko, gdy jej m0 >= stary mnoznik po wygasaniu (wiekszy z dwoch). Kazdy lord AI atakujacy partie X (albo jego armie)
    ///      potrzebuje przewagi prog x m (prog: zadanie - TaskEdge, bez zadania - prog 530, a przy wylaczonym 530 - 1). Dotyczy inicjatywy i poscigu
    ///      z mysli (postfiks 51 AiHourlyTick, po 530 52: EngageParty / GoAroundParty -> -1).
    ///  Gorny limit progu: NeedMax (4) - wrog z sojusznikami slabszy niz 1/4 wlasnej strony jest "bardzo slaby" i mozna go atakowac zawsze.
    ///  Wyjatki 530 bez zmian: obrona osady rodu, obronca / chroniony 335, lowy ratunkowe, dolaczenie do bitwy swoich (przewaga >= 1); poscig za
    ///  uciekajacym (przewaga >= 1) tylko bez zadania.
    /// Pamiec porazki w zapisie (klucz arm_615c_rout, napis; brak klucza = stary zapis, pamiec pusta). Slownik niezmienny podmieniany w watku glownym
    /// (watki AI czytaja migawke). Liczniki Interlocked, przyklady pod lockiem (najwyzej 4 na dobe). Bledy liczone (potkniecia), bez wizerunkow.
    /// </summary>
    internal static class TaskEdge615c
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private const string Tag = "Zadanie bez zaczepek (615c): ";
        internal const float TaskEdge = 2.0f;     // przewaga lokalna wymagana od lorda z zadaniem (Jeff: 1.58 to za malo - druzyny ginely do zera)
        internal const float NeedMax = 4.0f;      // gorny limit progu: wrog z sojusznikami < 1/4 wlasnej strony = bardzo slaby
        internal const float LossRatio = 3.0f;    // pamiec porazki: strata przegranych >= 3 x strata zwyciezcow
        internal const float MemMultMax = 3.0f;   // gorny limit mnoznika z pamieci
        internal const double MemDays = 30.0;     // mnoznik pamieci maleje liniowo do 1 w tyle dob
        internal const int MinFoeLoss = 20;       // najmniejsza strata przegranych, zeby bitwa sie liczyla (nie potyczka z garstka)
        private const int ExMax = 4;

        private sealed class Rec { internal string Name; internal float M0; internal double AtH; internal int Own, Foe; }
        private sealed class Ex { internal MobileParty A, T; internal float Q, Need, Mult; internal string Why; }

        private static volatile Dictionary<string, Rec> _mem = new Dictionary<string, Rec>();
        private static readonly object ExGate = new object();
        private static readonly List<Ex> _ex = new List<Ex>(ExMax);
        private static readonly List<(AIBehaviorData, float)> _copy = new List<(AIBehaviorData, float)>(32);
        private static readonly List<string> _newToday = new List<string>();

        private static Harmony _h;
        private static string _hInit = "nie wpieta", _hThink = "nie wpieta";
        private static int _day = -1;
        private static int _iVetoTask, _iVetoMem, _iOk, _iGoal, _iRoad, _iExempt, _tVeto, _tOk, _sInit, _sThink, _sEnd, _sOther;

        internal static void Reset()
        {
            _mem = new Dictionary<string, Rec>();
            lock (ExGate) { _ex.Clear(); _newToday.Clear(); }
            _copy.Clear(); _day = -1;
            ClearDay();
            _sInit = _sThink = _sEnd = _sOther = 0;
        }

        private static void ClearDay()
        {
            Interlocked.Exchange(ref _iVetoTask, 0); Interlocked.Exchange(ref _iVetoMem, 0); Interlocked.Exchange(ref _iOk, 0);
            Interlocked.Exchange(ref _iGoal, 0); Interlocked.Exchange(ref _iRoad, 0); Interlocked.Exchange(ref _iExempt, 0);
            _tVeto = _tOk = 0;
            lock (ExGate) { _ex.Clear(); _newToday.Clear(); }
        }

        private static void Stumble(ref int counter, string where, Exception e)
        {
            int n = Interlocked.Increment(ref counter);
            try { if (n <= 3 || n % 100 == 0) Log.Error("TaskEdge615c." + where + " (potkniecie " + n + ")", e); } catch { }
        }

        // ------------------------------------------------------------ czyste funkcje (opis klasy)
        /// <summary>Mnoznik pamieci po age dobach: 1 + (m0 - 1) x (1 - age / MemDays), najmniej 1.</summary>
        internal static float Fade(float m0, double ageDays)
        {
            if (!(m0 > 1f) || ageDays >= MemDays) return 1f;
            if (ageDays < 0) ageDays = 0;
            return 1f + (m0 - 1f) * (float)(1.0 - ageDays / MemDays);
        }

        /// <summary>Mnoznik z bitwy (0 = bitwa sie nie liczy; opis klasy, B): L = (strata przegranych / strata zwyciezcow) / max(1, ludzie zwyciezcow
        /// / ludzie przegranych na starcie) >= LossRatio i strata przegranych >= MinFoeLoss; wynik min(sqrt(L), MemMultMax).</summary>
        internal static float FromBattle(int ownLoss, int foeLoss, int ownStart, int foeStart)
        {
            if (foeLoss < MinFoeLoss) return 0f;
            float r = foeLoss / (float)Math.Max(1, ownLoss);
            float edge = ownStart > 0 && foeStart > 0 ? ownStart / (float)foeStart : 1f;
            float l = r / Math.Max(1f, edge);
            return l >= LossRatio ? Math.Min((float)Math.Sqrt(l), MemMultMax) : 0f;
        }

        /// <summary>Prog przewagi: baza x mnoznik, najwyzej NeedMax.</summary>
        internal static float Need(bool tasked, float edge530, float mult)
        {
            float b = tasked ? Math.Max(TaskEdge, edge530) : edge530;
            return Math.Min(NeedMax, b * Math.Max(1f, mult));
        }

        // ------------------------------------------------------------ zakres
        /// <summary>Lord z zadaniem (opis klasy, A). Tylko odczyty.</summary>
        private static bool Tasked(MobileParty a)
        {
            var army = a.Army;
            if (army != null && army.LeaderParty == a && army.IsWaitingForArmyMembers()) return true;
            var b = a.DefaultBehavior;
            return b == AiBehavior.GoToSettlement || b == AiBehavior.DefendSettlement || b == AiBehavior.EscortParty;
        }

        /// <summary>Wrog przy celu (1), na drodze (2), inaczej 0 (goniacy - bez wyjatku, recenzja 615c). Tylko odczyty.</summary>
        private static int Blocks(MobileParty a, MobileParty t)
        {
            var b = a.DefaultBehavior;
            Vec2 goal;
            if (b == AiBehavior.EscortParty)
            {
                var tg = a.TargetParty;
                if (tg == null || !tg.IsActive) return 0;
                goal = tg.GetPosition2D;
            }
            else if (b == AiBehavior.GoToSettlement || b == AiBehavior.DefendSettlement)
            {
                var ts = a.TargetSettlement;
                if (ts == null) return 0;
                if (b == AiBehavior.DefendSettlement && ts.LastAttackerParty == t) return 1;
                goal = ts.GatePosition.ToVec2();
            }
            else return 0;   // wodz armii na zbiorce - bez celu drogi
            float r = Campaign.Current.Models.EncounterModel.GetEncounterJoiningRadius;
            Vec2 ep = t.GetPosition2D, pp = a.GetPosition2D;
            if (goal.Distance(ep) <= 2f * r) return 1;
            float dT = pp.Distance(goal);
            if (dT > 0.01f)
            {
                Vec2 dir = (goal - pp) * (1f / dT);
                float along = (ep - pp).DotProduct(dir);
                if (along > 0f && along < dT && (pp + dir * along).Distance(ep) < r) return 2;
            }
            return 0;
        }

        /// <summary>Mnoznik pamieci porazki dla celu (wodz partii albo wodz jego armii; wiekszy). Dowolny watek: migawka.</summary>
        private static float MemMult(MobileParty t, out Rec rec)
        {
            rec = null;
            var mem = _mem;
            if (mem.Count == 0) return 1f;
            double nowD = CampaignTime.Now.ToDays;
            float best = 1f;
            Hero h1 = t.LeaderHero, h2 = t.Army != null && t.Army.LeaderParty != null ? t.Army.LeaderParty.LeaderHero : null;
            for (int i = 0; i < 2; i++)
            {
                var h = i == 0 ? h1 : h2;
                if (h == null || (i == 1 && h == h1)) continue;
                Rec r;
                if (!mem.TryGetValue(h.StringId, out r) || r == null) continue;
                float m = Fade(r.M0, nowD - r.AtH / 24.0);
                if (m > best) { best = m; rec = r; }
            }
            return best;
        }

        /// <summary>Decyzja: 0 atak dozwolony, 1 wstrzymany (zadanie), 2 wstrzymany (pamiec porazki). kind 0 inicjatywa, 1 mysl (tylko pamiec).</summary>
        private static int Decide(MobileParty a, MobileParty t, Settings s, int kind, out float q, out float need, out float mult)
        {
            q = 0f; need = 1f; mult = 1f;
            if (!AttackOdds530.InScope(a, t)) return 0;
            bool tasked = kind == 0 && Tasked(a);
            Rec rec;
            mult = MemMult(t, out rec);
            if (!tasked && !(mult > 1.001f)) return 0;
            float e530 = s.AiAttackOdds ? (t.IsBandit ? 1f : AttackOdds530.Edge(s)) : 1f;
            if (tasked)
            {
                int bl = Blocks(a, t);
                if (bl != 0)
                {
                    if (bl == 1) Interlocked.Increment(ref _iGoal); else Interlocked.Increment(ref _iRoad);
                    tasked = false;
                    if (!(mult > 1.001f)) return 0;
                }
            }
            need = Need(tasked, e530, mult);
            var o = AttackOdds530.Count(a, t);
            q = o.Own / Math.Max(0.01f, o.Foe);
            if (q >= need) { if (kind == 0) Interlocked.Increment(ref _iOk); else _tOk++; return 0; }
            if (q >= 1f && o.OwnBattle > 0f) { if (kind == 0) Interlocked.Increment(ref _iExempt); else _tOk++; return 0; }
            if (!tasked && q >= 1f && t.IsFleeing()) { if (kind == 0) Interlocked.Increment(ref _iExempt); else _tOk++; return 0; }
            // recenzja 615c: 530 biegnie przed nami (inicjatywa 100 > 50, mysl 52 > 51) - gdy 530 wlaczony, a przewaga < jego progu, to 530 przepuscil atak
            // tylko z wyjatku (uciekajacy / swoi w bitwie / Exempt). Uciekajacy przy zadaniu nie zwalnia; reszta tak - Exempt drugi raz nie wolamy
            // (LordEscort.GuardAllowsAttack liczy _gvAtk, licznik 335 rosl podwojnie)
            bool fleeing = q >= 1f && t.IsFleeing();
            if (s.AiAttackOdds && q < e530 && !fleeing) { if (kind == 0) Interlocked.Increment(ref _iExempt); else _tOk++; return 0; }
            if (AttackOdds530.Exempt(a, t)) { if (kind == 0) Interlocked.Increment(ref _iExempt); else _tOk++; return 0; }
            // przyczyna: zadanie, gdy bez pamieci tez by wstrzymal
            int why = tasked && q < Need(true, e530, 1f) ? 1 : 2;
            Note(a, t, q, need, mult, why == 1 ? (mult > 1.001f ? "zadanie + pamiec porazki" : "zadanie") : (kind == 0 ? "pamiec porazki" : "pamiec porazki, poscig z mysli"));
            return why;
        }

        private static void Note(MobileParty a, MobileParty t, float q, float need, float mult, string why)
        {
            lock (ExGate)
            {
                if (_ex.Count >= ExMax) return;
                for (int i = 0; i < _ex.Count; i++) if (_ex[i].A == a && _ex[i].T == t) return;
                _ex.Add(new Ex { A = a, T = t, Q = q, Need = need, Mult = mult, Why = why });
            }
        }

        // ------------------------------------------------------------ inicjatywa (watki AI)
        /// <summary>Postfiks 50 DefaultMobilePartyAIModel.CalculateInitiativeScoresForEnemy (po 530 VeryLow 100 i 500-b Low 200). atak &gt;= 1 i za mala przewaga -&gt; 0.99. Nie rzuca.</summary>
        public static void InitPostfix(MobileParty __0, MobileParty __1, ref float __3)
        {
            if (!(__3 >= 1f)) return;   // gra nie zaczepi (albo 530 / 500-b juz przyciely)
            try
            {
                var s = Settings.Current;
                if (s == null || !s.TaskedLordsAvoidSmallEdge) return;
                float q, need, mult;
                int d = Decide(__0, __1, s, 0, out q, out need, out mult);
                if (d == 0) return;
                __3 = Math.Min(__3, 0.99f);
                if (d == 1) Interlocked.Increment(ref _iVetoTask); else Interlocked.Increment(ref _iVetoMem);
            }
            catch (Exception e) { Stumble(ref _sInit, "InitPostfix", e); }
        }

        // ------------------------------------------------------------ mysl (watek glowny)
        /// <summary>Postfiks 51 CampaignEventDispatcher.AiHourlyTick (po 530 52): poscig na wodza z pamieci porazki bez przewagi -&gt; -1. Nie rzuca.</summary>
        public static void ThinkPostfix(MobileParty party, PartyThinkParams partyThinkParams)
        {
            if (party == null || partyThinkParams == null || party.IsMainParty || !party.IsLordParty) return;
            try
            {
                var s = Settings.Current;
                if (s == null || !s.TaskedLordsAvoidSmallEdge || partyThinkParams.DoNotChangeBehavior || _mem.Count == 0) return;
                var scores = partyThinkParams.AIBehaviorScores;
                if (scores == null || scores.Count == 0) return;
                bool any = false;
                for (int i = 0; i < scores.Count && !any; i++)
                {
                    var b = scores[i].Item1.AiBehavior;
                    if ((b == AiBehavior.GoAroundParty || b == AiBehavior.EngageParty) && scores[i].Item2 > 0f && scores[i].Item1.Party is MobileParty) any = true;
                }
                if (!any) return;
                _copy.Clear();
                for (int i = 0; i < scores.Count; i++) _copy.Add(scores[i]);
                for (int i = 0; i < _copy.Count; i++)
                {
                    var d = _copy[i].Item1;
                    if (!(_copy[i].Item2 > 0f) || (d.AiBehavior != AiBehavior.GoAroundParty && d.AiBehavior != AiBehavior.EngageParty)) continue;
                    var t = d.Party as MobileParty;
                    if (t == null) continue;
                    float q, need, mult;
                    if (Decide(party, t, s, 1, out q, out need, out mult) != 0) { partyThinkParams.SetBehaviorScore(in d, -1f); _tVeto++; }
                }
                _copy.Clear();
            }
            catch (Exception e) { _copy.Clear(); Stumble(ref _sThink, "ThinkPostfix", e); }
        }

        // ------------------------------------------------------------ koniec bitwy (watek glowny): pamiec porazki
        internal static void OnMapEventEnded(MapEvent me)
        {
            try
            {
                if (me == null || !me.HasWinner || me.MapEventSettlement != null || !me.IsFieldBattle) return;
                var s = Settings.Current;
                if (s == null || !s.TaskedLordsAvoidSmallEdge) return;
                var win = me.GetMapEventSide(me.WinningSide);
                var lose = win != null ? win.OtherSide : null;
                if (win == null || lose == null) return;
                var lp = win.LeaderParty;
                var hero = lp != null ? lp.LeaderHero : null;
                if (hero == null || string.IsNullOrEmpty(hero.StringId)) return;
                bool lordLost = false;
                foreach (var mep in lose.Parties)
                {
                    var mp = mep != null && mep.Party != null ? mep.Party.MobileParty : null;
                    if (mp != null && mp.IsLordParty) { lordLost = true; break; }
                }
                if (!lordLost) return;
                int own = win.TroopCasualties, foe = lose.TroopCasualties;
                int ownStart = win.HealthyTroopCountAtMapEventStart, foeStart = lose.HealthyTroopCountAtMapEventStart;
                float m0 = FromBattle(own, foe, ownStart, foeStart);
                if (!(m0 > 1f)) return;
                double nowH = CampaignTime.Now.ToHours;
                var old = _mem;
                Rec prev;
                if (old.TryGetValue(hero.StringId, out prev) && prev != null && Fade(prev.M0, nowH / 24.0 - prev.AtH / 24.0) > m0) return;   // starsza, wciaz mocniejsza
                var next = new Dictionary<string, Rec>(old);
                next[hero.StringId] = new Rec { Name = hero.Name != null ? hero.Name.ToString() : hero.StringId, M0 = m0, AtH = nowH, Own = own, Foe = foe };
                _mem = next;
                lock (ExGate) { if (_newToday.Count < 6) _newToday.Add(next[hero.StringId].Name + " " + foe + ":" + own + " przy " + ownStart + " vs " + foeStart + " (x" + m0.ToString("F1", Inv) + ")"); }
            }
            catch (Exception e) { Stumble(ref _sEnd, "OnMapEventEnded", e); }
        }

        // ------------------------------------------------------------ zapis
        /// <summary>"v1;id|imie|m0|atH|own|foe;..." - tylko wpisy jeszcze dzialajace; null = pusto (klucz pomijany).</summary>
        internal static string Export()
        {
            var mem = _mem;
            if (mem.Count == 0) return null;
            double nowD = CampaignTime.Now.ToDays;
            var sb = new StringBuilder("v1");
            foreach (var kv in mem)
            {
                var r = kv.Value;
                if (r == null || nowD - r.AtH / 24.0 >= MemDays) continue;
                sb.Append(';').Append(kv.Key.Replace("|", "").Replace(";", "")).Append('|').Append((r.Name ?? "").Replace("|", " ").Replace(";", " "))
                  .Append('|').Append(r.M0.ToString("R", Inv)).Append('|').Append(r.AtH.ToString("R", Inv)).Append('|').Append(r.Own).Append('|').Append(r.Foe);
            }
            return sb.Length > 2 ? sb.ToString() : null;
        }

        internal static void Import(string v)
        {
            var d = new Dictionary<string, Rec>();
            try
            {
                if (!string.IsNullOrEmpty(v) && v.StartsWith("v1", StringComparison.Ordinal))
                {
                    foreach (var part in v.Split(';'))
                    {
                        var f = part.Split('|');
                        if (f.Length < 6 || f[0].Length == 0) continue;
                        float m0; double at; int own, foe;
                        if (!float.TryParse(f[2], NumberStyles.Float, Inv, out m0) || !double.TryParse(f[3], NumberStyles.Float, Inv, out at)) continue;
                        int.TryParse(f[4], NumberStyles.Integer, Inv, out own); int.TryParse(f[5], NumberStyles.Integer, Inv, out foe);
                        d[f[0]] = new Rec { Name = f[1], M0 = Math.Max(1f, Math.Min(MemMultMax, m0)), AtH = at, Own = own, Foe = foe };
                    }
                }
            }
            catch (Exception e) { Stumble(ref _sOther, "Import", e); }
            _mem = d;
        }

        // ------------------------------------------------------------ godzina, start, linia doby
        internal static void Hourly()
        {
            var s = Settings.Current;
            if (s == null) return;
            int day = (int)CampaignTime.Now.ToDays;
            if (_day < 0) _day = day;
            else if (day != _day)
            {
                DayLine(s);
                ClearDay();
                _day = day;
                // wygasle wpisy pamieci precz (watek glowny, nowy slownik)
                try
                {
                    var mem = _mem;
                    bool stale = false;
                    foreach (var kv in mem) if (kv.Value == null || day - kv.Value.AtH / 24.0 >= MemDays) { stale = true; break; }
                    if (stale)
                    {
                        var next = new Dictionary<string, Rec>();
                        foreach (var kv in mem) if (kv.Value != null && day - kv.Value.AtH / 24.0 < MemDays) next[kv.Key] = kv.Value;
                        _mem = next;
                    }
                }
                catch (Exception e) { Stumble(ref _sOther, "Hourly", e); }
            }
        }

        /// <summary>OnSessionLaunched (raz na proces): dwie latki; linia startu. Nie rzuca.</summary>
        internal static void SessionStart()
        {
            if (_h == null)
            {
                _h = new Harmony("com.jeff.armoury.taskedge615c");
                var me = typeof(TaskEdge615c);
                try
                {
                    var m = AccessTools.DeclaredMethod(typeof(DefaultMobilePartyAIModel), "CalculateInitiativeScoresForEnemy");
                    var ps = m != null ? m.GetParameters() : null;
                    if (m == null) _hInit = "BRAK (DefaultMobilePartyAIModel.CalculateInitiativeScoresForEnemy)";
                    else if (ps.Length < 4 || ps[0].ParameterType != typeof(MobileParty) || ps[1].ParameterType != typeof(MobileParty)
                             || ps[3].ParameterType != typeof(float).MakeByRefType())
                        _hInit = "BRAK (inna sygnatura)";
                    else { _h.Patch(m, postfix: new HarmonyMethod(me, nameof(InitPostfix)) { priority = 50 }); _hInit = "TAK (50, po 530 VeryLow 100 i 500-b Low 200)"; }
                }
                catch (Exception e) { _hInit = "wyjatek " + e.GetType().Name; Stumble(ref _sInit, "SessionStart.Init", e); }
                try
                {
                    var m = AccessTools.DeclaredMethod(typeof(CampaignEventDispatcher), "AiHourlyTick", new[] { typeof(MobileParty), typeof(PartyThinkParams) });
                    if (m == null) _hThink = "BRAK (CampaignEventDispatcher.AiHourlyTick)";
                    else { _h.Patch(m, postfix: new HarmonyMethod(me, nameof(ThinkPostfix)) { priority = 51 }); _hThink = "TAK (51, po 530)"; }
                }
                catch (Exception e) { _hThink = "wyjatek " + e.GetType().Name; Stumble(ref _sThink, "SessionStart.Think", e); }
            }
            try
            {
                var s = Settings.Current;
                if (s == null) return;
                Log.Info(Tag + (s.TaskedLordsAvoidSmallEdge ? "TAK" : "NIE") + " (lord AI z zadaniem - obrona / odsiecz osady, eskorta, dojazd do armii, zbiorka, droga do osady -"
                         + " zaczepia wroga po drodze tylko przy przewadze lokalnej z sojusznikami >= " + TaskEdge.ToString("F1", Inv)
                         + "; wrog przy celu albo na drodze - jak 530; pamiec porazki: wodz, ktory wygral bitwe w polu ze strata wroga >= "
                         + LossRatio.ToString("F0", Inv) + " x wlasnej po odliczeniu jego przewagi liczebnej (min " + MinFoeLoss + " ludzi), wymaga od atakujacych przewagi x pierwiastek tego stosunku (najwyzej x"
                         + MemMultMax.ToString("F0", Inv) + ", maleje przez " + MemDays.ToString("F0", Inv) + " dob); prog najwyzej " + NeedMax.ToString("F0", Inv)
                         + ") | latki: inicjatywa " + _hInit + ", mysl (poscig) " + _hThink + " | pamiec porazki: wodzow " + _mem.Count + ".");
            }
            catch (Exception e) { Stumble(ref _sOther, "SessionStart", e); }
        }

        private static string Nm(MobileParty p)
        {
            if (p == null) return "?";
            try
            {
                var h = p.LeaderHero;
                string n = h != null ? h.Name.ToString() : p.Name.ToString();
                var f = p.MapFaction;
                return f != null ? n + " [" + f.Name + "]" : n;
            }
            catch { return "?"; }
        }

        private static void DayLine(Settings s)
        {
            try
            {
                int vt = Volatile.Read(ref _iVetoTask), vm = Volatile.Read(ref _iVetoMem);
                int stumbles = _sInit + _sThink + _sEnd + _sOther;
                var mem = _mem;
                if (!s.TaskedLordsAvoidSmallEdge && vt + vm + _tVeto + stumbles == 0) return;
                var sb = new StringBuilder(640);
                sb.Append(Tag).Append("doba ").Append(_day)
                  .Append(" | inicjatywa: ataki wstrzymane ").Append(vt + vm).Append(" (zadanie ").Append(vt).Append(", pamiec porazki ").Append(vm)
                  .Append("), z przewaga ").Append(Volatile.Read(ref _iOk))
                  .Append(", bez progu zadania: wrog przy celu ").Append(Volatile.Read(ref _iGoal)).Append(", na drodze ").Append(Volatile.Read(ref _iRoad))
                  .Append(", wyjatki 530 ").Append(Volatile.Read(ref _iExempt))
                  .Append(" | mysl: poscigi -1 (pamiec porazki) ").Append(_tVeto).Append(", z przewaga ").Append(_tOk)
                  .Append(" | pamiec porazki: wodzow ").Append(mem.Count);
                if (mem.Count > 0)
                {
                    double nowD = CampaignTime.Now.ToDays;
                    int n = 0;
                    sb.Append(" (");
                    foreach (var kv in mem)
                    {
                        if (kv.Value == null) continue;
                        if (n++ >= 5) { sb.Append(" ..."); break; }
                        sb.Append(kv.Value.Name).Append(" x").Append(Fade(kv.Value.M0, nowD - kv.Value.AtH / 24.0).ToString("F2", Inv))
                          .Append(" po ").Append(kv.Value.Foe).Append(":").Append(kv.Value.Own).Append("; ");
                    }
                    sb.Append(")");
                }
                lock (ExGate)
                {
                    if (_newToday.Count > 0) sb.Append(" | nowe wpisy: ").Append(string.Join(", ", _newToday));
                    if (_ex.Count > 0)
                    {
                        sb.Append(" | przyklady:");
                        foreach (var e in _ex)
                            sb.Append(" [").Append(e.Why).Append("] ").Append(Nm(e.A)).Append(" -> ").Append(Nm(e.T)).Append(" przewaga ").Append(e.Q.ToString("F2", Inv))
                              .Append(" < prog ").Append(e.Need.ToString("F2", Inv)).Append(e.Mult > 1.001f ? " (pamiec x" + e.Mult.ToString("F2", Inv) + ")" : "").Append(';');
                    }
                }
                sb.Append(" | potkniecia: inicjatywa ").Append(_sInit).Append(", mysl ").Append(_sThink).Append(", koniec bitwy ").Append(_sEnd).Append(", inne ").Append(_sOther).Append('.');
                Log.Info(sb.ToString());
            }
            catch (Exception e) { Stumble(ref _sOther, "DayLine", e); }
        }
    }
}
