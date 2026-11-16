using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Armoury
{
    /// <summary>
    /// 594 GWARDIA PRZYBOCZNA W BITWIE (Jeff 16.11: "w bitwie dowodca nie jezdzi sam, jesli jest konno ma obstawe konnicy; jesli piechur ma obstawe piechoty nie moze
    /// byc tak ze lata sam, podazaja za nim gwardia przyboczna"; projekt docs/PROJEKT-594-KROL-NIE-JEZDZI-SAM.md). Klucz CommanderBodyguard594 (z
    /// HeroesKeepBehindTheirMen - ten sam pass 149/335, ten sam watek glowny).
    /// Przyczyna (dlaczego 335 nie domyka): RBM wylacza szyk wodza i obstawe gry (CanTeamHaveGeneralsFormationPatch; gra: GeneralsAndCaptainsAssignmentLogic
    /// .CreateGeneralFormationForTeam - obstawa = kandydaci tego samego rodzaju / 10, najwyzej 20, najmocniejsi CharacterPowerCached, szyk Bodyguard z
    /// BehaviorProtectGeneral) i przy zmianie szyku zdejmuje pozycje skryptowa (RBMAI StanceLogic.cs:2007-2013 agentsToChangeFormation -> DisableScriptedMovement);
    /// straz 335 powstaje dopiero przy zagrozeniu i nie zdaza dobiec; wodz "w obrysie" szyku (335 a/b) nie ma nikogo przy sobie.
    /// Regula:
    ///  - KTO (chroniony): bohater AI z rola 335 > 0 (RoleOf: wodz druzyny, kapitan szyku, glowa rodu, wladca, nastepca); gracz i szyki gracza nigdy.
    ///  - PRZYDZIAL (pierwszy pass po rozstawieniu; posilki - gdy sie pojawia): kandydaci = szeregowi AI tej samej druzyny (GuardOk 335: nie bohater, nie chorazy,
    ///    nie szyk gracza, nie w walce wrecz, bez cudzej pozycji skryptowej, nie wziety przez 148/204/447/test), z jego szyku albo z jego partii
    ///    (Origin.BattleCombatant), tego samego rodzaju co on (konny - jezdzcy, pieszy - piesi; pieszy strzelec za piechota wrecz); najpierw jego szyk, potem
    ///    najmocniejsi (CharacterPowerCached - jak gra). Liczba = clamp(kandydaci / 10, 3, 20), wodz druzyny i krol x1.5 (najwyzej 20). Konny, ktory ma mniej niz 3
    ///    jezdzcow do wziecia, dostaje gwardie piesza; mniej niz 3 kandydatow w ogole - bez gwardii (335 jak dotad).
    ///  - RUCH (co 0.25 s, gdy wodz przesunal sie o 2 m, zmienil kierunek do wroga o 30 st., zmienil sie sklad albo ktos zdjal pozycje): kazdy straznik ma pozycje
    ///    skryptowa (SetScriptedPosition bez NoAttack - broni sie i bije, kto podejdzie) = pozycja wodza + miejsce: konni w polkolu ZA nim i po bokach (pierscienie
    ///    5 / 8 / 11 m), piesi w polkolu PRZED nim od strony wroga i po bokach (2.5 / 3.5 / 4.5 ... m). Kierunek do wroga = mediana celu druzyny
    ///    (TeamQuerySystem.MedianTargetFormationPosition), bez niej kierunek szyku / patrzenia. Pozycja skryptowa nie zalezy od szyku - RBM moze przenosic ludzi
    ///    miedzy szykami, straznik idzie dalej za wodzem (zdjeta pozycja = przywrocona w nastepnym kroku).
    ///  - DOBOR co 10 s: polegli / uciekajacy / przejeci zastepowani z kandydatow (takze z szyku w szarzy, bez walki wrecz).
    ///  - KONIEC: wodz padl / uszedl / przejety przez gracza, klucz NIE w trakcie, koniec bitwy - pozycje zdjete (DisableScriptedMovement), ludzie wracaja do szyku.
    ///    Straznik w PANICE, odwrocie rannego 143 albo ucieczce - wypada bez dotykania (droga gry).
    ///  - JEDEN WLASCICIEL: straznik w GuardSet 335 (Summon / Rally 359 go nie wezma) i w tablicy IsBodyguardAnyThread (148, 204, 283, 311a, 333-test, 447 pomijaja).
    ///    Koniec zagrozenia 335 zwalnia tylko dowolanych (osobna lista Guards). Recenzja 594: szyk straznika w twardej roli 441 albo pod gracza - straznik zwolniony
    ///    (jak 335 why=6), wodz uciekajacy / w odwrocie szyku / pod gracza - gwardia zwolniona; jedna pula (szyk / partia, rodzaj) daje najwyzej 20% na gwardie
    ///    wszystkich chronionych, chroniony obok innego z gwardia (12 m) bez wlasnej; dobor po kontakcie tylko w 80 m; budzety: 4 przeglady na pass, 80 pozycji na krok.
    ///  - RANNY (149, ponizej 45%): przy wejsciu w tryb rannego, gdy przy nim mniej niz 3 straznikow w 12 m - dowolanie strazy 335 (Summon).
    /// Pomiar (co 0.5 s, takze klucz NIE): "z gwardia" = co najmniej 3 straznikow 594 w 12 m; uczciwa samotnosc = mniej niz 3 swoich (nie uciekajacych) w 12 m;
    /// kontakt = pierwszy wrog (nie uciekajacy) w 10 m. Linia "Gwardia (594): ..." raz na bitwe po linii 335; w autotescie wpis na bohatera.
    /// Wydajnosc: tablica strazników wielokrotnego uzytku, bez LINQ; przeglad agentow tylko przy przydziale / doborze (co 10 s na chronionego); wyjatki liczone per
    /// bohater (3 = gwardia tego bohatera zwolniona, reszta dziala).
    /// </summary>
    internal static partial class HeroCaution
    {
        internal const float BgNearR = 12f;          // "z gwardia": straznik w 12 m
        internal const int BgWith = 3;               // ... co najmniej 3
        internal const float BgRefill = 10f;         // dobor co 10 s
        internal const float BgTurnCos = 0.866f;     // nowe miejsca przy zmianie kierunku do wroga o 30 st.
        internal const float BgContactR = 10f;       // kontakt: wrog w 10 m (FoeRadius)
        private const int BgFailsOut = 3;
        private const int BgMaxIndex = 65536;
        // recenzja 594
        private const int BgScanPerPass = 4;         // przeglady m.Agents (przydzial / dobor) na pass 0.5 s - bez skoku w jednej klatce
        private const int BgMovePerStep = 80;        // nowe pozycje straznikow na krok 0.25 s (reszta w nastepnym)
        private const float BgRepathRide = 4f;       // gwardia konna: nowe miejsca przy przesunieciu wodza o 4 m (piesza 2 m - GuardRepath)
        private const float BgPoolShare = 0.2f;      // z jednej puli (szyk / partia, jeden rodzaj) najwyzej 20% na gwardie wszystkich chronionych
        private const float BgFoeFresh = 1f;         // wrog z pomiaru wazny 1 s dla kierunku gwardii
        // pierscienie: piesi przed wodzem (2.5 m, potem co 1 m), konni za nim (5 / 8 / 11 m); pojemnosc pierscienia
        private static readonly float[] BgFootR = { 2.5f, 3.5f, 4.5f, 5.5f, 6.5f };
        private static readonly int[] BgFootCap = { 7, 10, 12, 15, 999 };
        private static readonly float[] BgRideR = { 5f, 8f, 11f };
        private static readonly int[] BgRideCap = { 7, 12, 999 };
        // klasy chronionych (linia)
        private const int BcGen = 0, BcCap = 1, BcClan = 2, BcKing = 3;
        // odpadli straznicy: 0 polegl, 1 panika / ucieczka / 143, 2 przejety (inny mechanizm / gracz), 3 wodz padl / uszedl, 4 klucz NIE / potkniecia
        private const int BeDead = 0, BePanic = 1, BeTaken = 2, BeLord = 3, BeKey = 4, BeK = 5;

        private struct BodyGuard { public Agent A; public Man Of; public int Slot; }

        private static bool _bgKey;
        private static BodyGuard[] _bg = new BodyGuard[64];
        private static int _bgN;
        private static Agent[] _bgIdx;                 // migawka dla innych paczek (pisze glowny watek)

        // liczniki misji
        private static readonly int[] BgCls = new int[4];
        private static readonly int[] BgEnd = new int[BeK];
        private static int _bgProt, _bgRideRide, _bgRideFoot, _bgFoot, _bgNone, _bgStartN, _bgEndN, _bgAdded, _bgSets, _bgRestored, _bgNoNav, _bgStum, _bgDropped, _bgWound;
        private static int _bgContactN, _bgContactOk, _bgFellWith, _bgKoWith, _bgFellWithout, _bgKoWithout;
        private static float _bgLone, _bgPresent, _bgFairLone, _bgFairPresent;
        private static bool _bgEndDone;
        private static int _bgScanLeft, _bgMoveLeft, _bgRot, _bgScanDefer, _bgMoveDefer, _bgShared, _bgCapped, _bgFar;

        /// <summary>Dowolny watek (148, 204, 283, 311a, 447, test 333): czlowiek jest straznikiem gwardii 594 - nie brac go. Bez blokady.</summary>
        internal static bool IsBodyguardAnyThread(Agent a)
        {
            if (a == null) return false;
            var k = Volatile.Read(ref _bgIdx);
            if (k == null) return false;
            int i = a.Index;
            return i >= 0 && i < k.Length && ReferenceEquals(k[i], a);
        }

        private static void BgMark(Agent a, bool on)
        {
            if (a == null) return;
            int i = a.Index;
            if (i < 0 || i >= BgMaxIndex) return;
            var k = _bgIdx;
            if (k == null || i >= k.Length)
            {
                if (!on) return;
                int n = k == null ? 1024 : k.Length;
                while (n <= i) n *= 2;
                var nk = new Agent[n];
                if (k != null) Array.Copy(k, nk, k.Length);
                nk[i] = a;
                Volatile.Write(ref _bgIdx, nk);
                return;
            }
            if (on) k[i] = a;
            else if (ReferenceEquals(k[i], a)) k[i] = null;
        }

        private static void BgStumble(string where, Exception e)
        {
            _bgStum++;
            Stumble(where, e);
        }

        // ------------------------------------------------------------ zycie misji

        private static void BodyguardBegin(Settings c)
        {
            _bgKey = _key && _field && c != null && c.CommanderBodyguard594;
        }

        private static void BodyguardClear()
        {
            for (int i = 0; i < _bgN; i++) _bg[i] = default(BodyGuard);
            _bgN = 0;
            var k = _bgIdx;
            if (k != null) Array.Clear(k, 0, k.Length);
            Array.Clear(BgCls, 0, BgCls.Length);
            Array.Clear(BgEnd, 0, BgEnd.Length);
            _bgProt = _bgRideRide = _bgRideFoot = _bgFoot = _bgNone = _bgStartN = _bgEndN = _bgAdded = _bgSets = _bgRestored = _bgNoNav = _bgStum = _bgDropped = _bgWound = 0;
            _bgContactN = _bgContactOk = _bgFellWith = _bgKoWith = _bgFellWithout = _bgKoWithout = 0;
            _bgLone = _bgPresent = _bgFairLone = _bgFairPresent = 0f;
            _bgEndDone = false;
            _bgScanLeft = _bgMoveLeft = _bgRot = _bgScanDefer = _bgMoveDefer = _bgShared = _bgCapped = _bgFar = 0;
        }

        // ------------------------------------------------------------ pass (z HeroCaution.Pass, po petli 149/335)

        /// <summary>Co 0.25 s (pelny co 0.5 s): straznicy odpadli, przydzial / dobor (pelny), ruch za wodzem, pomiar (pelny, takze klucz NIE).</summary>
        private static void BodyguardStep(Mission m, float now, bool full)
        {
            if (!_bgKey)
            {
                if (_bgN > 0) BgReleaseAll(BeKey);
            }
            else
            {
                BgPrune();
                int cnt = List.Count;
                if (full)
                {
                    // recenzja 594: budzet przegladow na pass; kolejnosc - najpierw wodz druzyny i krol / nastepca (pierwszenstwo do puli), potem reszta
                    _bgScanLeft = BgScanPerPass;
                    for (int i = 0; i < cnt; i++)
                    {
                        var man = List[i];
                        if (man.Out || man.Excl || man.BgOff) continue;
                        try { BgInit(man, now); } catch (Exception e) { BgFail(man, e); }
                    }
                    for (int round = 0; round < 2; round++)
                    {
                        for (int i = 0; i < cnt; i++)
                        {
                            var man = List[i];
                            if (man.Out || man.Excl || man.BgOff || !man.BgTried) continue;
                            bool prio = man.BgBig || man.BgClass == BcKing;
                            if (prio != (round == 0)) continue;
                            try { BgAssign(man, m, now); } catch (Exception e) { BgFail(man, e); }
                        }
                    }
                }
                // ruch: budzet pozycji na krok, poczatek listy rotuje (kazdy wodz po kolei pierwszy)
                _bgMoveLeft = BgMovePerStep;
                if (cnt > 0)
                {
                    if (++_bgRot >= cnt) _bgRot = 0;
                    for (int j = 0; j < cnt; j++)
                    {
                        var man = List[(j + _bgRot) % cnt];
                        if (man.Out || man.Excl || man.BgOff || man.BgCnt <= 0) continue;
                        try { BgMove(man, m, now); } catch (Exception e) { BgFail(man, e); }
                    }
                }
            }
            if (!full) return;
            for (int i = 0; i < List.Count; i++)
            {
                var man = List[i];
                if (man.Out || man.Excl || (man.Role == RoleNone && !man.BgEver)) continue;
                try { BgMeasure(man, m, now); }
                catch (Exception e) { BgStumble("HeroCaution.Gwardia594.Pomiar", e); }
                try { LeashMeasure(man); }                                   // 595: wyprzedzenia gwardii, wodz armii w pierwszej linii (po BgMeasure - BgFoeD2)
                catch (Exception e) { _lStum++; Stumble("HeroCaution.Smycz595.Pomiar", e); }
            }
        }

        private static void BgFail(Man man, Exception e)
        {
            BgStumble("HeroCaution.Gwardia594", e);
            if (++man.BgFails >= BgFailsOut)
            {
                man.BgOff = true;
                _bgDropped++;
                try { BgReleaseOf(man, BeKey); } catch { }
            }
        }

        /// <summary>Recenzja 594: wodz nie potrzebuje juz gwardii - padl / uszedl, ucieka (panika, ucieczka, odwrot szyku na rozkaz - gwardia nie jedzie za nim
        /// do krawedzi pola), przejety przez gracza albo jego szyk / druzyna pod rozkazami gracza. Odwrot rannego 143 / 149 - gwardia zostaje.</summary>
        private static bool BgLordOff(Man o)
        {
            if (o == null || o.Out || o.BgOff || o.A == null) return true;
            var a = o.A;
            if (!a.IsActive() || !a.IsAIControlled || a.IsMainAgent) return true;
            if (a.IsRunningAway || SurvivalMode.InPanic(a) || SurvivalMode.OrderedRetreat(a, a.CommonAIComponent)) return true;
            var t = a.Team;
            var f = a.Formation;
            if (PlayerGeneralTeam(t, f)) return true;                       // 595 P9: szyk oddany AI przez gracza-wodza - gwardia zostaje
            return f != null && PlayerSide(f);
        }

        /// <summary>Straznicy, ktorzy odpadli (polegli, panika / ucieczka / 143, przejeci, szyk gracza / rola 441, wodz padl / ucieka / przejety przez gracza).</summary>
        private static void BgPrune()
        {
            for (int i = _bgN - 1; i >= 0; i--)
            {
                var g = _bg[i];
                var x = g.A;
                var o = g.Of;
                int why = -1;
                bool touch = true;
                if (x == null || !x.IsActive()) { why = BeDead; touch = false; }
                else if (x.IsRunningAway || SurvivalMode.InPanic(x) || Withdrawing(x)) { why = BePanic; touch = false; }
                else if (x.IsMainAgent || !x.IsAIControlled || HorsePursuit.HuntAnyThread(x) || HorsePursuit.RidingAnyThread(x) || HorsePursuit.TestRunAnyThread(x)
                         || Doctrine.H447AnyThread(x)) { why = BeTaken; touch = false; }   // inny mechanizm wzial czlowieka - jego pozycja
                else
                {
                    var xf = x.Formation;
                    if (xf != null && PlayerSide(xf)) why = BeTaken;   // recenzja 594: szyk gracza nigdy (takze po przydziale); 595 P9: szyk oddany AI - jak AI   // recenzja 594: szyk gracza nigdy (takze po przydziale)
                    else if (Doctrine.C441Hard(xf)) why = BeTaken;           // recenzja 594: szyk dostal role jazdy 441 - rozkaz roli prowadzi (jak 335 why=6)
                    else if (BgLordOff(o)) why = BeLord;
                }
                if (why < 0) continue;
                BgRemoveAt(i, why, touch);
            }
        }

        private static void BgRemoveAt(int i, int why, bool touch)
        {
            var g = _bg[i];
            var x = g.A;
            if (touch && x != null)
            {
                try { if (x.IsActive() && (x.GetScriptedFlags() & Agent.AIScriptedFrameFlags.GoToPosition) != 0) x.DisableScriptedMovement(); } catch { }
            }
            if (x != null) { GuardSet.Remove(x); BgMark(x, false); }
            if (g.Of != null) { g.Of.BgCnt--; g.Of.BgSetCnt = -1; }
            if (why >= 0 && why < BeK) BgEnd[why]++;
            _bgN--;
            _bg[i] = _bg[_bgN];
            _bg[_bgN] = default(BodyGuard);
        }

        private static void BgReleaseOf(Man man, int why)
        {
            for (int i = _bgN - 1; i >= 0; i--) if (ReferenceEquals(_bg[i].Of, man)) BgRemoveAt(i, why, true);
        }

        /// <summary>Klucz NIE w trakcie / koniec bitwy: wszyscy straznicy wracaja do szykow (uciekajacych nie dotykamy).</summary>
        private static void BgReleaseAll(int why)
        {
            for (int i = _bgN - 1; i >= 0; i--)
            {
                var x = _bg[i].A;
                bool touch = x != null && x.IsActive() && !x.IsRunningAway && !Withdrawing(x);
                BgRemoveAt(i, why, touch);
            }
        }

        /// <summary>EndOfBattle: liczba straznikow na koniec (linia), potem wszyscy zwolnieni.</summary>
        private static void BodyguardEnd()
        {
            if (!_bgEndDone)
            {
                _bgEndDone = true;
                _bgEndN = 0;
                for (int i = 0; i < _bgN; i++)
                {
                    var x = _bg[i].A;
                    if (x != null && x.IsActive()) _bgEndN++;
                }
                for (int i = 0; i < List.Count; i++) { var man = List[i]; if (man.BgEver) man.BgEndCnt = Math.Max(0, man.BgCnt); }
            }
            BgReleaseAll(-1);
        }

        // ------------------------------------------------------------ przydzial i dobor

        private static int BgClass(Agent a, out bool big)
        {
            big = false;
            bool gen = false, cap = false, king = false, heir = false, clan = false;
            try { gen = ReferenceEquals(a.Team.GeneralAgent, a); } catch { }
            try { var f = a.Formation; cap = f != null && ReferenceEquals(f.Captain, a); } catch { }
            try
            {
                var co = a.Character as CharacterObject;
                var h = co != null ? co.HeroObject : null;
                if (h != null)
                {
                    var k = h.MapFaction as Kingdom;
                    king = k != null && k.Leader == h;
                    heir = !king && Ransom178.IsRulerOrHeir(h);
                    clan = h.Clan != null && h.Clan.Leader == h;
                }
            }
            catch { }
            big = gen || king;                                             // wodz druzyny i krol: gwardia x1.5
            if (gen) return BcGen;
            if (king || heir) return BcKing;
            if (cap) return BcCap;
            return BcClan;
        }

        /// <summary>Pierwszy przydzial (rola > 0, pierwszy pass po rozstawieniu albo przy pojawieniu sie) i dobor co 10 s.</summary>
        private static void BgInit(Man man, float now)
        {
            if (man.BgTried || man.Role == RoleNone) return;
            var a = man.A;
            if (a == null || !a.IsActive() || !a.IsAIControlled || a.IsMainAgent) return;
            man.BgTried = true;
            bool big;
            man.BgClass = BgClass(a, out big);
            man.BgBig = big;
            man.BgNext = now;
            _bgProt++;
            BgCls[man.BgClass]++;
        }

        /// <summary>Recenzja 594: inny chroniony z gwardia (co najmniej 3) stoi w 12 m - ten jest pod jego gwardia, nie zakladamy drugiej z tej samej puli.</summary>
        private static bool BgNeighbourGuarded(Man man, Vec2 c, Team t)
        {
            float r2 = BgNearR * BgNearR;
            for (int i = 0; i < List.Count; i++)
            {
                var o = List[i];
                if (ReferenceEquals(o, man) || o.Out || o.BgOff || o.BgCnt < BgWith || o.A == null || !o.A.IsActive() || !ReferenceEquals(o.A.Team, t)) continue;
                if (o.A.Position.AsVec2.DistanceSquared(c) <= r2) return true;
            }
            return false;
        }

        private static void BgAssign(Man man, Mission m, float now)
        {
            var a = man.A;
            if (a == null || !a.IsActive() || !a.IsAIControlled || a.IsMainAgent) return;
            if (now < man.BgNext) return;
            if (man.BgEver && man.BgCnt >= man.BgWant) { man.BgNext = now + BgRefill; return; }
            if (BgLordOff(man) || Withdrawing(a)) { man.BgNext = now + BgRefill; return; }
            var t = a.Team;
            if (!MissionTeams.Valid(t)) { man.BgNext = now + BgRefill; return; }
            if (_bgScanLeft <= 0) { _bgScanDefer++; return; }                 // recenzja 594: budzet - nastepny pass (termin bez zmian)
            bool first = !man.BgEver;
            Vec2 hc2 = a.Position.AsVec2;
            if (first && hc2.IsValid && BgNeighbourGuarded(man, hc2, t))
            {
                if (!man.BgShared) { man.BgShared = true; _bgShared++; }
                man.BgNext = now + BgRefill;                                 // sprobuje, gdy sie rozejda
                return;
            }
            _bgScanLeft--;
            man.BgNext = now + BgRefill;
            bool farOk = first && !man.BgContact;                           // pierwszy przydzial przed kontaktem: cala partia; potem tylko w 80 m (GuardReach 335)
            float reach2 = GuardReach * GuardReach;
            Formation hf = a.Formation;
            IBattleCombatant hc = null;
            try { hc = a.Origin != null ? a.Origin.BattleCombatant : null; } catch { hc = null; }
            bool mounted = a.MountAgent != null;
            // przeglad agentow: kandydaci obu rodzajow (liczby), potem wybor rodzaju i lista
            int riders = 0, foot = 0;
            var ags = m.Agents;
            int n = ags != null ? ags.Count : 0;
            _gCand.Clear();
            for (int i = 0; i < n; i++)
            {
                Agent x;
                try { x = ags[i]; } catch { continue; }
                if (x == null || !ReferenceEquals(x.Team, t)) continue;
                bool own = hf != null && ReferenceEquals(x.Formation, hf);
                if (!own)
                {
                    IBattleCombatant xc = null;
                    try { xc = x.Origin != null ? x.Origin.BattleCombatant : null; } catch { xc = null; }
                    if (hc == null || !ReferenceEquals(xc, hc)) continue;
                    if (!farOk && hc2.IsValid && x.Position.AsVec2.DistanceSquared(hc2) > reach2) { _bgFar++; continue; }   // recenzja 594: nie przez cale pole
                }
                if (!GuardOk(x, a, t, true)) continue;                      // 335: szeregowy AI, nie chorazy, nie w walce wrecz, wolny (szarza dozwolona)
                bool xr = x.MountAgent != null;
                if (xr) riders++; else foot++;
                float key = (own ? 0f : 100000f) + (!xr && x.IsRangedCached ? 10000f : 0f) - Math.Max(0f, Math.Min(9999f, x.CharacterPowerCached * 100f));
                _gCand.Add(new KeyValuePair<float, Agent>(key, x));                // rodzaj filtrowany przy wyborze
            }
            bool footGuard;
            if (first)
            {
                footGuard = !mounted || riders < BgWith;                    // konny bez 3 jezdzcow - gwardia piesza
                man.BgFoot = footGuard;
            }
            else footGuard = man.BgFoot;
            int cands = footGuard ? foot : riders;
            // recenzja 594: limit puli - straznicy innych chronionych z tej samej puli (szyk / partia, ten rodzaj) + nowi najwyzej 20% puli (min. 3)
            int used = 0;
            for (int i = 0; i < _bgN; i++)
            {
                var g = _bg[i];
                if (ReferenceEquals(g.Of, man) || g.A == null || !g.A.IsActive() || (g.A.MountAgent != null) == footGuard) continue;
                bool inPool = hf != null && ReferenceEquals(g.A.Formation, hf);
                if (!inPool && hc != null)
                {
                    IBattleCombatant gc = null;
                    try { gc = g.A.Origin != null ? g.A.Origin.BattleCombatant : null; } catch { gc = null; }
                    inPool = ReferenceEquals(gc, hc);
                }
                if (inPool) used++;
            }
            int poolLeft = Math.Max(BgWith, (int)((cands + used + Math.Max(0, man.BgCnt)) * BgPoolShare)) - used;
            if (first)
            {
                if (cands < BgWith) { _gCand.Clear(); return; }             // za malo ludzi - sprobuje przy doborze (posilki), w linii "bez gwardii"
                int want = Math.Max(BgWith, Math.Min(GuardsMax, cands / 10));
                if (man.BgBig) want = Math.Min(GuardsMax, (int)Math.Ceiling(want * 1.5f));
                if (poolLeft < want)
                {
                    _bgCapped++;
                    if (poolLeft < BgWith) { _gCand.Clear(); return; }      // pula juz oddana innym chronionym - sprobuje przy doborze
                    want = poolLeft;
                }
                man.BgWant = want;
            }
            int need = Math.Min(man.BgWant, poolLeft) - Math.Max(0, man.BgCnt);
            if (need <= 0 || cands <= 0) { _gCand.Clear(); return; }
            _gCand.Sort(BgCmpI);
            int added = 0;
            for (int i = 0; i < _gCand.Count && added < need; i++)
            {
                var x = _gCand[i].Value;
                if ((x.MountAgent != null) == footGuard) continue;          // tylko wybrany rodzaj
                BgAdd(x, man);
                added++;
            }
            _gCand.Clear();
            if (added == 0) return;
            man.BgShared = false;
            if (first)
            {
                man.BgEver = true;
                man.BgStartN = added;
                _bgStartN += added;
                if (!footGuard) _bgRideRide++;
                else if (mounted) _bgRideFoot++;
                else _bgFoot++;
            }
            else _bgAdded += added;
        }

        // recenzja 594: IComparer zamiast Comparison (List.Sort(Comparison) w .NET Framework tworzy obiekt przy kazdym wywolaniu)
        private sealed class BgKeyCmp : IComparer<KeyValuePair<float, Agent>>
        {
            public int Compare(KeyValuePair<float, Agent> x, KeyValuePair<float, Agent> y) { return x.Key.CompareTo(y.Key); }
        }
        private static readonly BgKeyCmp BgCmpI = new BgKeyCmp();

        private static void BgAdd(Agent x, Man man)
        {
            if (_bgN >= _bg.Length) Array.Resize(ref _bg, _bg.Length * 2);   // rosnie raz na kilka bitew, nie w kazdym kroku
            _bg[_bgN++] = new BodyGuard { A = x, Of = man, Slot = -1 };
            GuardSet.Add(x);
            BgMark(x, true);
            man.BgCnt = Math.Max(0, man.BgCnt) + 1;
            man.BgSetCnt = -1;                                              // nowe miejsca dla calej gwardii
        }

        // ------------------------------------------------------------ ruch

        /// <summary>Kierunek do wroga dla gwardii. Recenzja 594: najpierw najblizszy wrog przy samym wodzu (pomiar, swiezy 1 s - atak z boku / tylu); potem mediana
        /// celu druzyny tylko przy MedianTargetFormation != null (gra: TeamQuerySystem.cs:307 - bez celu zwraca mediane WLASNEJ druzyny); potem srednia wroga.</summary>
        private static Vec2 BgDir(Man man, Agent a, Vec2 c, float now)
        {
            Vec2 d = Vec2.Invalid;
            if (man.BgFoeT >= 0f && now - man.BgFoeT <= BgFoeFresh && man.BgFoeAt.IsValid) d = man.BgFoeAt - c;
            if (!d.IsValid || d.LengthSquared < 1f)
            {
                try
                {
                    var q = a.Team.QuerySystem;
                    if (q != null)
                    {
                        if (q.MedianTargetFormation != null) d = q.MedianTargetFormationPosition.AsVec2 - c;
                        else { var e = q.AverageEnemyPosition; d = e.IsValid && e.LengthSquared > 0.01f ? e - c : Vec2.Invalid; }
                    }
                }
                catch { d = Vec2.Invalid; }
            }
            if (!d.IsValid || d.LengthSquared < 1f)
            {
                var f = a.Formation;
                d = f != null ? f.Direction : Vec2.Invalid;
            }
            if (!d.IsValid || d.LengthSquared < 0.0001f) { try { d = a.LookDirection.AsVec2; } catch { d = Vec2.Invalid; } }
            if (!d.IsValid || d.LengthSquared < 0.0001f) return new Vec2(0f, 1f);
            return d.Normalized();
        }

        /// <summary>Miejsce k z n: piesi w polkolu przed wodzem (od strony wroga), konni w polkolu za nim; pierscienie od srodka.</summary>
        private static Vec2 BgSlot(Vec2 c, Vec2 fwd, bool foot, int k, int n)
        {
            var radii = foot ? BgFootR : BgRideR;
            var caps = foot ? BgFootCap : BgRideCap;
            int rem = k, left = n, ring = 0, cnt = 1;
            for (ring = 0; ring < radii.Length; ring++)
            {
                cnt = Math.Min(caps[ring], left);
                if (rem < cnt || ring == radii.Length - 1) break;
                rem -= cnt;
                left -= cnt;
            }
            if (cnt <= 0) cnt = 1;
            if (rem >= cnt) rem = cnt - 1;
            float r = radii[Math.Min(ring, radii.Length - 1)];
            // kat od kierunku do wroga: piesi -90..90 st. (przod i boki), konni 90..270 st. (boki i tyl)
            float deg = (foot ? -90f : 90f) + 180f * (rem + 0.5f) / cnt;
            float rad = deg * (float)Math.PI / 180f;
            Vec2 right = fwd.RightVec();
            return c + fwd * ((float)Math.Cos(rad) * r) + right * ((float)Math.Sin(rad) * r);
        }

        private static void BgMove(Man man, Mission m, float now)
        {
            var a = man.A;
            if (a == null || !a.IsActive()) return;
            Vec2 c = a.Position.AsVec2;
            if (!c.IsValid) return;
            Vec2 fwd = BgDir(man, a, c, now);
            float rp = man.BgFoot ? GuardRepath : BgRepathRide;               // recenzja 594: gwardia konna co 4 m
            bool all = man.BgSetCnt != man.BgCnt || !man.BgAt.IsValid || c.DistanceSquared(man.BgAt) > rp * rp
                       || !man.BgDirAt.IsValid || Vec2.DotProduct(fwd, man.BgDirAt) < BgTurnCos;
            if (all && _bgMoveLeft < Math.Max(1, man.BgCnt) && _bgMoveLeft < BgMovePerStep) { _bgMoveDefer++; return; }   // budzet kroku - nastepny krok (lista rotuje)
            WorldPosition hw = WorldPosition.Invalid;
            bool hwDone = false;
            int k = 0, n = Math.Max(0, man.BgCnt);
            for (int i = 0; i < _bgN; i++)
            {
                if (!ReferenceEquals(_bg[i].Of, man)) continue;
                var x = _bg[i].A;
                int slot = k++;
                bool lost = false;
                if (!all)
                {
                    try { lost = (x.GetScriptedFlags() & Agent.AIScriptedFrameFlags.GoToPosition) == 0; } catch { lost = false; }
                    if (!lost) continue;
                }
                if (!hwDone) { hwDone = true; hw = a.GetWorldPosition(); }
                if (!hw.IsValid) return;
                Vec2 p = BgSlot(c, fwd, man.BgFoot, slot, n);
                WorldPosition w = hw;
                if (m.IsPositionInsideBoundaries(p))
                {
                    w.SetVec2(p);
                    if (!w.IsValid || w.GetNavMesh() == UIntPtr.Zero) { w = hw; _bgNoNav++; }   // miejsce poza siatka - przy samym wodzu
                }
                else w = hw;
                x.SetScriptedPosition(ref w, false, Agent.AIScriptedFrameFlags.None);   // bez NoAttack (broni sie), bez DoNotRun
                _bgMoveLeft--;
                _bg[i].Slot = slot;
                if (lost) _bgRestored++; else _bgSets++;
            }
            if (all) { man.BgAt = c; man.BgDirAt = fwd; man.BgSetCnt = man.BgCnt; }
        }

        // ------------------------------------------------------------ pomiar

        /// <summary>Straznicy 594 wodza w 12 m (wlasna lista, bez zapytan natywnych).</summary>
        private static int BgNear(Man man)
        {
            if (man.BgCnt <= 0 || man.A == null) return 0;
            Vec2 c = man.A.Position.AsVec2;
            if (!c.IsValid) return 0;
            int n = 0;
            float r2 = BgNearR * BgNearR;
            for (int i = 0; i < _bgN; i++)
            {
                if (!ReferenceEquals(_bg[i].Of, man)) continue;
                var x = _bg[i].A;
                if (x != null && x.IsActive() && x.Position.AsVec2.DistanceSquared(c) <= r2) n++;
            }
            return n;
        }

        private static void BgMeasure(Man man, Mission m, float now)
        {
            var a = man.A;
            if (a == null || !a.IsActive() || !a.IsAIControlled || a.IsMainAgent) return;
            Vec2 c = a.Position.AsVec2;
            if (!c.IsValid) return;
            int side = SideOf(a.Team);
            if (side < 0) return;
            int own = 0;
            bool foe = false;
            float fr2 = BgContactR * BgContactR;
            float best = float.MaxValue;
            Vec2 bestAt = Vec2.Invalid;
            try
            {
                m.GetNearbyAgents(c, BgNearR, _gNear);
                for (int i = 0; i < _gNear.Count; i++)
                {
                    var x = _gNear[i];
                    if (x == null || ReferenceEquals(x, a) || !x.IsHuman || !x.IsActive() || x.IsRunningAway) continue;
                    int s = SideOf(x.Team);
                    if (s < 0) continue;
                    if (s == side) { if (!SurvivalMode.InPanic(x)) own++; }
                    else if (!SurvivalMode.InPanic(x))
                    {
                        Vec2 xp = x.Position.AsVec2;
                        float d2 = xp.DistanceSquared(c);
                        if (d2 <= fr2) foe = true;
                        if (d2 < best) { best = d2; bestAt = xp; }          // recenzja 594: kierunek gwardii od najblizszego wroga
                    }
                }
            }
            finally { _gNear.Clear(); }
            if (bestAt.IsValid) { man.BgFoeAt = bestAt; man.BgFoeT = now; }
            man.BgFoeD2 = best;                                             // 595: brak wroga w 12 m = MaxValue
            man.FairPresent += PassEvery;
            _bgFairPresent += PassEvery;
            if (own < BgWith) { man.FairLone += PassEvery; _bgFairLone += PassEvery; }
            if (man.BgEver)
            {
                int near = BgNear(man);
                man.BgPresent += PassEvery;
                _bgPresent += PassEvery;
                if (near < BgWith) { man.BgLone += PassEvery; _bgLone += PassEvery; }
                if (man.BgReachedAt < 0f && near >= Math.Min(BgWith, Math.Max(1, man.BgWant))) man.BgReachedAt = now;
            }
            if (!man.BgContact && foe)
            {
                man.BgContact = true;
                if (man.BgEver)
                {
                    _bgContactN++;
                    if (man.BgReachedAt >= 0f) { man.BgContactOk = true; _bgContactOk++; }
                }
            }
        }

        /// <summary>HeroCaution.Start (wejscie w tryb rannego): mniej niz 3 straznikow 594 w 12 m - dowolanie strazy 335.</summary>
        private static void BodyguardWounded(Man man, Mission m, float now)
        {
            if (!_bgKey || !_gKey) return;
            if (BgNear(man) >= BgWith) return;
            _bgWound++;
            Summon(man, m, now, 1);
        }

        /// <summary>OnRemoved: los chronionego - z gwardia (>= 3 straznikow w 12 m) czy bez.</summary>
        private static void BodyguardRemoved(Man man, AgentState state)
        {
            if (man.Role == RoleNone && !man.BgEver && !man.BgTried) return;
            man.BgFate = state == AgentState.Killed ? 1 : state == AgentState.Unconscious ? 2 : state == AgentState.Routed ? 3 : 4;
            if (!man.BgTried || (man.BgFate != 1 && man.BgFate != 2)) return;
            int near = 0;
            try { near = BgNear(man); } catch { near = 0; }
            bool with = near >= BgWith;
            if (man.BgFate == 1) { if (with) _bgFellWith++; else _bgFellWithout++; }
            else { if (with) _bgKoWith++; else _bgKoWithout++; }
            man.BgEndCnt = Math.Max(0, man.BgCnt);
        }

        // ------------------------------------------------------------ linia

        private static readonly string[] BcName = { "wodz", "kapitan", "glowa rodu", "krol-nastepca" };

        private static string Pct(float part, float all) { return all > 0f ? F1(part / all * 100f) + "%" : "-"; }

        private static void BodyguardWrite(Settings c)
        {
            if (!_field) return;
            var sb = new StringBuilder(1200);
            sb.Append("Gwardia (594): bitwa misja ").Append(_kind).Append(", klucz ").Append(_bgKey || _bgStartN > 0 ? "TAK" : (_key ? "NIE (tylko pomiar)" : "NIE (149 NIE)"))
              .Append(" (gwardia = clamp(kandydaci/10, ").Append(BgWith).Append(", ").Append(GuardsMax).Append("), wodz/krol x1.5; z gwardia = >= ").Append(BgWith)
              .Append(" straznikow w ").Append(F0(BgNearR)).Append(" m; kontakt = wrog w ").Append(F0(BgContactR)).Append(" m)");
            sb.Append(" | chronieni ").Append(_bgProt).Append(" (").Append(BcName[BcGen]).Append(' ').Append(BgCls[BcGen]).Append(" / ").Append(BcName[BcCap]).Append(' ').Append(BgCls[BcCap])
              .Append(" / ").Append(BcName[BcClan]).Append(' ').Append(BgCls[BcClan]).Append(" / ").Append(BcName[BcKing]).Append(' ').Append(BgCls[BcKing])
              .Append("; konny z gwardia konna ").Append(_bgRideRide).Append(", konny z piesza ").Append(_bgRideFoot).Append(", pieszy z piesza ").Append(_bgFoot);
            int none = 0;
            int shared = 0;
            for (int i = 0; i < List.Count; i++) if (List[i].BgTried && !List[i].BgEver) { if (List[i].BgShared) shared++; else none++; }
            sb.Append(", bez gwardii - za malo ludzi ").Append(none).Append(", pod gwardia sasiada w ").Append(F0(BgNearR)).Append(" m ").Append(shared).Append(')');
            sb.Append(" | gwardia start ").Append(_bgStartN).Append(" koniec ").Append(_bgEndN).Append(" (dobrano ").Append(_bgAdded).Append("; odpadli: polegli ").Append(BgEnd[BeDead])
              .Append(", panika/ucieczka/143 ").Append(BgEnd[BePanic]).Append(", przejeci/szyk gracza/441 ").Append(BgEnd[BeTaken]).Append(", wodz padl/uszedl/ucieka/gracz ").Append(BgEnd[BeLord])
              .Append(", klucz NIE/potkniecia ").Append(BgEnd[BeKey]).Append(')');
            sb.Append(" | czas samotnosci ").Append(Pct(_bgLone, _bgPresent)).Append(" (cel <5%; ").Append(F1(_bgLone)).Append(" s z ").Append(F1(_bgPresent))
              .Append(" s chronionych z gwardia), uczciwa samotnosc chronionych (mniej niz ").Append(BgWith).Append(" swoich w ").Append(F0(BgNearR)).Append(" m, wszyscy, takze klucz NIE) ")
              .Append(Pct(_bgFairLone, _bgFairPresent));
            sb.Append(" | dotarla przed kontaktem ").Append(_bgContactOk).Append('/').Append(_bgContactN);
            sb.Append(" | polegli z gwardia ").Append(_bgFellWith).Append(" (nieprzytomni z gwardia ").Append(_bgKoWith).Append("), nieprzytomni bez gwardii ").Append(_bgKoWithout)
              .Append(" (polegli bez gwardii ").Append(_bgFellWithout).Append(')');
            sb.Append(" | ranny: dowolanie 335 ").Append(_bgWound).Append(" | pozycji ").Append(_bgSets).Append(", przywrocen ").Append(_bgRestored).Append(", poza siatka ").Append(_bgNoNav)
              .Append(" | budzet: przeglad odlozony ").Append(_bgScanDefer).Append(", ruch odlozony ").Append(_bgMoveDefer).Append(", pula 20% przycieta ").Append(_bgCapped)
              .Append(", sasiad z gwardia ").Append(_bgShared).Append(", dalej niz ").Append(F0(GuardReach)).Append(" m pominieci ").Append(_bgFar)
              .Append(" | potkniecia 594 ").Append(_bgStum).Append(" (wypadli ").Append(_bgDropped).Append(')');
            LeashAppend(sb);                                                // 595: dopisek smyczy
            sb.Append('.');
            Log.Info(sb.ToString());
            int mode = LogGate.Mode;
            if (mode != 1 && mode != 3) return;                            // wpis na bohatera tylko w autotescie (i trybie nierozpoznanym)
            for (int i = 0; i < List.Count; i++)
            {
                var man = List[i];
                if (!man.BgTried) continue;
                string fate = man.BgFate == 1 ? "zabity" : man.BgFate == 2 ? "nieprzytomny" : man.BgFate == 3 ? "uszedl" : man.BgFate == 4 ? "inne" : "zyje";
                Log.Info("594 " + Who(man.A) + " rola=" + BcName[Math.Max(0, Math.Min(3, man.BgClass))] + " konny=" + (man.Mounted ? "tak" : "nie")
                         + " gwardia=" + man.BgStartN + "/" + man.BgEndCnt + (man.BgEver ? (man.BgFoot ? " piesza" : " konna") : " brak")
                         + " sam=" + F1(man.BgLone) + "s/" + F1(man.BgPresent) + "s uczciwie=" + F1(man.FairLone) + "s/" + F1(man.FairPresent) + "s kontakt="
                         + (man.BgContact ? (man.BgContactOk ? "z gwardia" : "bez gwardii") : "-") + " smycz595 wyprzedzil=" + man.LOutN + " pierwsza linia=" + man.LFrontN
                         + " los=" + fate + ".");
            }
        }
    }
}
