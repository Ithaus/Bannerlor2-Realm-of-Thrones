using System;
using System.Collections.Generic;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Armoury
{
    /// <summary>
    /// 595 SMYCZ WODZA (Jeff 16.11: "jesli piechur ma obstawe piechoty nie moze byc tak ze lata sam, podazaja za nim gwardia przyboczna"; projekt
    /// docs/PROJEKT-594-KROL-NIE-JEZDZI-SAM.md, paczka 595). Klucze CommanderLeash595 (z CommandersKeepCommandPost 335 i CommanderBodyguard594) oraz
    /// CommanderLeashPlayerAllies595 (P9).
    /// Przyczyna (dlaczego 594 nie wystarcza): gwardia 594 idzie ZA wodzem (pozycje wzgledem niego), ale sam wodz "w obrysie" szyku (335 a/b) nie ma zadnej
    /// kontroli - w szarzy obrys rosnie, wodz na lepszym koniu wyprzedza gwardie i swoich (log 19-17-31 20:44:21: wodz z eskorta sam 17.5 s); glowa rodu / krol /
    /// nastepca bez dowodzenia (rola 1) wracal do drogi 149 bez stanowiska (G335 GuardPass); wodz armii z eskorta konna szarzowal z jazda (regula a).
    /// Regula (macierz rola x faza):
    ///  - SMYCZ (wszyscy chronieni z gwardia >= 3, kazda faza poza zagrozeniem 335 / ranny / wyjazd 359): mniej niz 3 straznikow 594 w 12 m - pozycja skryptowa wodza
    ///    = miejsce, przy ktorym jego gwardia stoi na swoich slotach (srodek gwardii minus sredni slot); nigdy w strone wroga (cel > 3 m blizej wroga - bez smyczy,
    ///    gwardia i tak idzie do niego). Koniec, gdy 3 straznikow w 12 m.
    ///  - WODZ ARMII (Team.GeneralAgent), KROL, NASTEPCA: zawsze stanowisko c) 335 za glownym szykiem z gwardia - takze z eskorta konna (a) i w pieszym szyku (b);
    ///    nie szarzuja: glowny szyk w szarzy - stanowisko 10 m dalej; glowny szyk w odwrocie na rozkaz - 15 m dalej (odchodzi pierwszy z gwardia).
    ///  - KAPITAN, GLOWA RODU (takze bez dowodzenia): w obrysie szyku (a/b) bez stanowiska, ale: szyk w szarzy - pieszy 3-6 m za czolem swojej gwardii pieszej,
    ///    konny w drugiej linii (3-5 m za najbardziej wysunietym jezdzcem szyku); zawsze najdalej mediana szyku + 10 m w strone wroga (poscig). Ograniczenie trwa
    ///    2 s, potem nowa ocena.
    ///  - OSTATNI SZYK DRUZYNY (jedyny szyk z ludzmi): walczy jak w grze (gwardia 594 przy nim, bez stanowiska i bez smyczy).
    ///  - P9 (CommanderLeashPlayerAllies595): bohater AI w druzynie gracza-wodza, ktorego szyk prowadzi AI (oddany: IsAIControlled, bez gracza w szyku) - rola 2/1,
    ///    gwardia 594, stanowisko i smycz jak u AI. Szyk pod rozkazami gracza nigdy.
    /// Pomiar (co 0.5 s, takze klucz NIE): wyprzedzil gwardie = mniej niz 3 straznikow w 12 m i srodek gwardii dalej niz 12 m (epizody, sredni dystans);
    /// wodz armii w pierwszej linii = wrog w 3 m i zaden jego straznik nie jest blizej tego wroga (epizody, cel 0). Dopisek do linii "Gwardia (594)".
    /// Wydajnosc: petle po wlasnej tablicy gwardii (bez zapytan natywnych), czolo szyku jazdy - jeden przeglad szyku statycznym delegatem (bez alokacji)
    /// tylko u kapitana / glowy rodu konnego w szarzy.
    /// </summary>
    internal static partial class HeroCaution
    {
        internal const float LeashFwdMax = 3f;        // smycz nie ciagnie wodza w strone wroga dalej niz 3 m
        internal const float LeashRepath = 1.5f;      // nowa pozycja smyczy przy zmianie celu o 1.5 m
        internal const float LChargeBack = 10f;       // wodz armii / krol / nastepca: glowny szyk w szarzy - stanowisko 10 m dalej
        internal const float LRetreatBack = 15f;      // ... glowny szyk w odwrocie na rozkaz - 15 m dalej (odchodzi pierwszy)
        internal const float LFootBehindMin = 3f, LFootBehindMid = 4.5f;   // pieszy w szarzy: 3-6 m za czolem gwardii (cel 4.5 m)
        internal const float LRideBehindMin = 3f, LRideBehindMid = 5f;     // konny w szarzy: druga linia - 3-5 m za czolem szyku
        internal const float LPursuitAhead = 10f;     // poscig: najdalej mediana szyku + 10 m
        internal const float LCapHold = 2f;           // ograniczenie szarzy / poscigu trwa 2 s, potem nowa ocena
        internal const float LFrontContact = 3f;      // pierwsza linia: wrog w 3 m (MeleeBusy)
        private const int PKLeash = 3, PKCap = 4;

        private static bool _lKey, _lAllies;
        // liczniki misji
        private static int _lW, _lDN, _lF, _lLeash, _lCap, _lCapFoot, _lCapRide, _lCapPursuit, _lNoNav, _lFwdSkip, _lStum;
        private static int _lFDef, _lMeleeSkip, _lNoMainOwn;   // recenzja 595: pierwsza linia w obronie (335 zagrozenie / ranny), smycz wstrzymana (gwardia w walce), wysoki bez glownego szyku
        private static float _lDSum;
        private static readonly HashSet<int> LBigPeople = new HashSet<int>(), LHighPeople = new HashSet<int>(), LRetreatPeople = new HashSet<int>(),
                                              LLastPeople = new HashSet<int>(), LAllyPeople = new HashSet<int>(), LChargePeople = new HashSet<int>();
        // czolo szyku jazdy (statyczny delegat - bez alokacji)
        private static Agent _lfHero;
        private static Vec2 _lfFwd;
        private static float _lfMax;
        private static int _lfN;
        private static bool _lfFoot;                     // recenzja 595: czolo szyku pieszego (piechota bez gwardii) / jazdy (jezdzcy bez gwardii)
        private static readonly Action<Agent> LFrontVisit = LFrontOne;

        private static void LeashBegin(Settings c)
        {
            _lKey = _gKey && _bgKey && c != null && c.CommanderLeash595;
            _lAllies = _lKey && c.CommanderLeashPlayerAllies595;
        }

        private static void LeashClear()
        {
            _lW = _lDN = _lF = _lLeash = _lCap = _lCapFoot = _lCapRide = _lCapPursuit = _lNoNav = _lFwdSkip = _lStum = 0;
            _lFDef = _lMeleeSkip = _lNoMainOwn = 0;
            _lDSum = 0f;
            LBigPeople.Clear(); LHighPeople.Clear(); LRetreatPeople.Clear(); LLastPeople.Clear(); LAllyPeople.Clear(); LChargePeople.Clear();
            _lfHero = null;
        }

        // ------------------------------------------------------------ szyk gracza (P9)

        /// <summary>P9: szyk druzyny gracza-wodza oddany AI (IsAIControlled, bez gracza w szyku) przy kluczu CommanderLeashPlayerAllies595.</summary>
        private static bool Ally595(Formation f)
        {
            if (!_lAllies || f == null) return false;
            var t = f.Team;
            if (t == null || !t.IsPlayerTeam || !t.IsPlayerGeneral) return false;
            return !HorsePursuit.PlayerFormDirect(f) && !f.HasPlayerControlledTroop;
        }

        /// <summary>Szyk gracza dla 335 / 594 / 595 (jedna definicja): HasPlayerControlledTroop albo HorsePursuit.PlayerForm, chyba ze P9 (szyk oddany AI).</summary>
        private static bool PlayerSide(Formation f)
        {
            if (f == null) return false;
            if (f.HasPlayerControlledTroop) return true;
            if (!HorsePursuit.PlayerForm(f)) return false;
            return !Ally595(f);
        }

        /// <summary>Druzyna gracza-wodza - bez ruszania (gracz dowodzi), chyba ze P9 i szyk bohatera oddany AI.</summary>
        private static bool PlayerGeneralTeam(Team t, Formation f)
        {
            return t != null && t.IsPlayerTeam && t.IsPlayerGeneral && !Ally595(f);
        }

        // ------------------------------------------------------------ kto

        /// <summary>Wodz armii (Team.GeneralAgent), krol albo nastepca - nie szarzuje, zawsze stanowisko c). Krol / nastepca liczony raz na bohatera.</summary>
        private static bool LHigh(Man man, Agent a, Team t)
        {
            bool gen = false;
            try { gen = ReferenceEquals(t.GeneralAgent, a); } catch { }
            if (gen) return true;
            if (!man.LKnown)
            {
                man.LKnown = true;
                try
                {
                    var co = a.Character as CharacterObject;
                    var h = co != null ? co.HeroObject : null;
                    man.LKingHeir = h != null && Ransom178.IsRulerOrHeir(h);
                }
                catch { man.LKingHeir = false; }
            }
            return man.LKingHeir;
        }

        /// <summary>Ostatni szyk druzyny: zaden inny szyk nie ma ludzi.</summary>
        private static bool LastForm(Team t, Formation own)
        {
            var fl = t.FormationsIncludingSpecialAndEmpty;
            int nf = fl != null ? fl.Count : 0;
            for (int j = 0; j < nf; j++)
            {
                var f = fl[j];
                if (f != null && !ReferenceEquals(f, own) && f.CountOfUnits > 0) return false;
            }
            return true;
        }

        // ------------------------------------------------------------ smycz

        /// <summary>Kierunek do wroga dla ograniczen szarzy (druzyna, nie najblizszy wrog - w zwarciu najblizszy bywa z boku): mediana celu druzyny (tylko przy
        /// MedianTargetFormation - TeamQuerySystem.cs:307), srednia wroga, kierunek szyku.</summary>
        private static Vec2 LDir(Agent a, Formation f, Vec2 c)
        {
            Vec2 d = Vec2.Invalid;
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
            if ((!d.IsValid || d.LengthSquared < 1f) && f != null) d = f.Direction;
            if (!d.IsValid || d.LengthSquared < 0.0001f) return Vec2.Invalid;
            return d.Normalized();
        }

        /// <summary>Smycz (co krok): mniej niz 3 straznikow 594 w 12 m - wodz idzie tam, gdzie jego gwardia stoi na slotach. true = smycz trzyma (pozycja ustawiona).</summary>
        private static bool LeashStep(Man man, Mission m, float now)
        {
            bool on = man.Mode == ModePost && man.PostKind == PKLeash;
            if (man.BgOff || !man.BgEver || man.BgCnt < BgWith) { if (on) LeashOff(man, now); return false; }
            var a = man.A;
            Vec2 c = a.Position.AsVec2;
            if (!c.IsValid) return on;
            int near = 0, cnt = 0, melee = 0;
            float sx = 0f, sy = 0f, r2 = BgNearR * BgNearR;
            for (int i = 0; i < _bgN; i++)
            {
                if (!ReferenceEquals(_bg[i].Of, man)) continue;
                var x = _bg[i].A;
                if (x == null || !x.IsActive()) continue;
                Vec2 p = x.Position.AsVec2;
                if (!p.IsValid) continue;
                sx += p.x; sy += p.y; cnt++;
                if (p.DistanceSquared(c) <= r2) near++;
                else if (InMelee(x)) melee++;
            }
            if (cnt < BgWith || near >= BgWith) { if (on) LeashOff(man, now); return false; }
            // recenzja 595 (2.3): wodz armii / krol / nastepca nie idzie do gwardii zwiazanej walka dalej niz 12 m (jazda wroga z tylu / z boku stanowiska) -
            // kierunek BgDirAt jest z chwili ustawienia gwardii, nie od tej walki; 335 (zagrozenie, straz) broni go na miejscu
            if (melee > 0 && MissionTeams.Valid(a.Team) && LHigh(man, a, a.Team)) { _lMeleeSkip++; if (on) LeashOff(man, now); return false; }
            if (!MissionTeams.Valid(a.Team) || LastForm(a.Team, a.Formation)) { if (on) LeashOff(man, now); return false; }   // ostatni szyk - jak w grze
            Vec2 cen = new Vec2(sx / cnt, sy / cnt);
            Vec2 fwd = man.BgDirAt.IsValid ? man.BgDirAt : BgDir(man, a, c, now);
            // sredni slot (te same pierscienie co BgSlot 594) - wodz staje tam, gdzie gwardia jest juz na swoich miejscach
            float ox = 0f, oy = 0f;
            Vec2 zero = new Vec2(0f, 0f);
            for (int k = 0; k < cnt; k++) { Vec2 o = BgSlot(zero, fwd, man.BgFoot, k, cnt); ox += o.x; oy += o.y; }
            Vec2 tgt = new Vec2(cen.x - ox / cnt, cen.y - oy / cnt);
            if (Vec2.DotProduct(tgt - c, fwd) > LeashFwdMax)
            {
                _lFwdSkip++;                                                  // gwardia przed nim (od strony wroga) - nie ciagniemy go do wroga, gwardia idzie do niego
                if (on) LeashOff(man, now);
                return false;
            }
            if (!LeashSet(man, m, tgt, PKLeash)) { if (on) LeashOff(man, now); return false; }
            if (!on)
            {
                _lLeash++;
                if (man.Role == RoleBig) LBigPeople.Add(a.Index);
            }
            return true;
        }

        private static void LeashOff(Man man, float now)
        {
            Release(man);
            PostOff(man);
            man.NextEval = now;                                               // od razu pelna ocena stanowiska
        }

        /// <summary>Pozycja smyczy / ograniczenia szarzy: w polu i na siatce (bez warunku "bez wroga w 10 m" - w szarzy wrog jest zawsze blisko), bez zapytania o droge.</summary>
        private static bool LeashSet(Man man, Mission m, Vec2 p, int kind)
        {
            var a = man.A;
            bool lost = false;
            if (man.Mode == ModePost && man.Wp.IsValid) { try { lost = (a.GetScriptedFlags() & Agent.AIScriptedFrameFlags.GoToPosition) == 0; } catch { lost = false; } }
            if (man.Mode == ModePost && man.PostKind == kind && man.Target.IsValid && man.Target.DistanceSquared(p) <= LeashRepath * LeashRepath && !lost) return true;
            if (!p.IsValid || !m.IsPositionInsideBoundaries(p)) { _lNoNav++; return false; }
            WorldPosition w = a.GetWorldPosition();
            if (!w.IsValid) return false;
            w.SetVec2(p);
            if (!w.IsValid || w.GetNavMesh() == UIntPtr.Zero) { _lNoNav++; return false; }
            man.Mode = ModePost;
            man.PostKind = kind;
            man.St = StTravel;
            man.Target = p;
            man.Wp = w;
            man.EverPost = true;
            a.SetScriptedPosition(ref w, false, Agent.AIScriptedFrameFlags.None);   // bez NoAttack (broni sie), bez DoNotRun
            return true;
        }

        // ------------------------------------------------------------ szarza i poscig (kapitan, glowa rodu w obrysie szyku)

        private static void LFrontOne(Agent x)
        {
            if (x == null || ReferenceEquals(x, _lfHero) || x.IsHero || !x.IsActive() || x.IsRunningAway) return;
            if (_lfFoot ? x.MountAgent != null : x.MountAgent == null) return;
            if (GuardSet.Contains(x)) return;                                 // recenzja 595: bez gwardii (594 stawia ja wzgledem wodza - jej czolo szloby z nim)
            float d = Vec2.DotProduct(x.Position.AsVec2, _lfFwd);
            if (d > _lfMax) _lfMax = d;
            _lfN++;
        }

        /// <summary>Granica w strone wroga dla kapitana / glowy rodu w obrysie: szarza - pieszy 3 m za czolem piechoty szyku, konny 3 m za czolem jazdy szyku
        /// (recenzja 595: czolo bez gwardii 594 i bohaterow - gwardia stoi 2.5 m przed wodzem, wiec jej czolo przesuwalo sie razem z nim); zawsze mediana szyku
        /// + 10 m. false = bez ograniczenia; p = cel (pieszy 4.5 m, konny 5 m za czolem, poscig mediana + 8 m). keep (CapKeep w trakcie LCapHold): cel nadaza
        /// za czolem takze, gdy wodz jest juz za granica, ale nigdy nie ciagnie go do przodu dalej niz 1 m (zostal w tyle - koniec ograniczenia).</summary>
        private static bool CapCalc(Man man, Formation f, bool keep, out Vec2 p, out int why)
        {
            p = Vec2.Invalid;
            why = 0;
            var a = man.A;
            Vec2 c = a.Position.AsVec2;
            if (f == null || !c.IsValid) return false;
            Vec2 fwd = LDir(a, f, c);
            if (!fwd.IsValid) return false;
            float pc = Vec2.DotProduct(c, fwd);
            float lim = float.MaxValue, tgt = 0f;
            if (Charging(f))
            {
                bool foot = !man.Mounted;
                _lfHero = a; _lfFwd = fwd; _lfMax = float.MinValue; _lfN = 0; _lfFoot = foot;
                try { f.ApplyActionOnEachUnit(LFrontVisit); } finally { _lfHero = null; }
                if (_lfN >= BgWith)
                {
                    if (foot) { lim = _lfMax - LFootBehindMin; tgt = _lfMax - LFootBehindMid; why = 1; }
                    else { lim = _lfMax - LRideBehindMin; tgt = _lfMax - LRideBehindMid; why = 2; }
                }
            }
            Vec2 med = Vec2.Invalid;
            try { med = f.CachedMedianPosition.AsVec2; } catch { med = Vec2.Invalid; }
            if (med.IsValid && f.CountOfUnits >= BgWith)
            {
                float pm = Vec2.DotProduct(med, fwd) + LPursuitAhead;
                if (pm < lim) { lim = pm; tgt = pm - 2f; why = 3; }
            }
            if (why == 0) return false;
            if (keep ? pc < tgt - 1f : pc <= lim + 0.5f) return false;
            p = c - fwd * (pc - tgt);
            return true;
        }

        /// <summary>Start ograniczenia (pelna ocena, wodz w obrysie). true = ustawione na LCapHold.</summary>
        private static bool CapTry(Man man, Mission m, float now, Formation f)
        {
            Vec2 p;
            int why;
            if (!CapCalc(man, f, false, out p, out why)) return false;
            if (!LeashSet(man, m, p, PKCap)) return false;
            man.LCapUntil = now + LCapHold;
            man.NextEval = now + LCapHold;
            _lCap++;
            if (why == 1) _lCapFoot++; else if (why == 2) _lCapRide++; else _lCapPursuit++;
            if (man.Role == RoleBig) LBigPeople.Add(man.A.Index);
            return true;
        }

        /// <summary>Krok ograniczenia: do LCapHold cel nadazajacy za czolem; potem (albo gdy szyk juz nie wymaga / wodz zostal w tyle) zwolnione i pelna ocena.
        /// true = trzyma. Recenzja 595 (2.2): bez trzymania starego punktu - szyk w szarzy odjezdzal, a wodz wracal do celu sprzed 2 s.</summary>
        private static bool CapKeep(Man man, Mission m, float now)
        {
            if (now < man.LCapUntil)
            {
                Vec2 p;
                int why;
                var f = man.A.Formation;
                if (CapCalc(man, f, true, out p, out why) && LeashSet(man, m, p, PKCap)) return true;
            }
            LeashOff(man, now);
            return false;
        }

        // ------------------------------------------------------------ pomiar (co 0.5 s, takze klucz NIE)

        private static void LeashMeasure(Man man)
        {
            var a = man.A;
            if (a == null || !a.IsActive() || !a.IsAIControlled || a.IsMainAgent) return;
            Vec2 c = a.Position.AsVec2;
            if (!c.IsValid) return;
            // wyprzedzil gwardie: mniej niz 3 straznikow w 12 m i srodek gwardii dalej niz 12 m
            if (man.BgEver && man.BgCnt >= BgWith)
            {
                int near = 0, cnt = 0;
                float sx = 0f, sy = 0f, r2 = BgNearR * BgNearR;
                for (int i = 0; i < _bgN; i++)
                {
                    if (!ReferenceEquals(_bg[i].Of, man)) continue;
                    var x = _bg[i].A;
                    if (x == null || !x.IsActive()) continue;
                    Vec2 p = x.Position.AsVec2;
                    if (!p.IsValid) continue;
                    sx += p.x; sy += p.y; cnt++;
                    if (p.DistanceSquared(c) <= r2) near++;
                }
                bool outran = false;
                if (cnt > 0 && near < BgWith)
                {
                    float d = new Vec2(sx / cnt, sy / cnt).Distance(c);
                    if (d > BgNearR)
                    {
                        outran = true;
                        _lDSum += d;
                        _lDN++;
                        if (!man.LOut) { _lW++; man.LOutN++; }
                    }
                }
                man.LOut = outran;
            }
            // wodz armii w pierwszej linii: wrog w 3 m i zaden jego straznik nie jest blizej tego wroga
            bool gen = false;
            try { gen = ReferenceEquals(a.Team.GeneralAgent, a); } catch { }
            bool front = false;
            if (gen && man.BgFoeD2 <= LFrontContact * LFrontContact && man.BgFoeAt.IsValid)
            {
                front = true;
                for (int i = 0; i < _bgN; i++)
                {
                    if (!ReferenceEquals(_bg[i].Of, man)) continue;
                    var x = _bg[i].A;
                    if (x == null || !x.IsActive()) continue;
                    if (x.Position.AsVec2.DistanceSquared(man.BgFoeAt) < man.BgFoeD2) { front = false; break; }
                }
            }
            // recenzja 595 (1.3): ostatni szyk (walczy jak w grze) - nie liczony; zagrozenie 335 / ranny - osobno (w obronie, nie lamanie reguly stanowiska)
            if (front && LLastPeople.Contains(a.Index)) front = false;
            if (front && !man.LFront)
            {
                if (man.Mode == ModeThreat || man.Mode == ModeWounded) _lFDef++;
                else { _lF++; man.LFrontN++; }
            }
            man.LFront = front;
        }

        // ------------------------------------------------------------ linia (dopisek do "Gwardia (594)")

        private static void LeashAppend(StringBuilder sb)
        {
            sb.Append(" | smycz 595 (klucz ").Append(_lKey ? "TAK" : "NIE (tylko pomiar)").Append(", sojusznicy gracza ").Append(_lAllies ? "TAK" : "NIE")
              .Append("): wyprzedzil gwardie ").Append(_lW).Append(" razy, sredni dystans przed gwardia ").Append(_lDN > 0 ? F1(_lDSum / _lDN) : "-")
              .Append(" m, wodz armii w pierwszej linii ").Append(_lF).Append(" (cel 0; w obronie 335/ranny ").Append(_lFDef).Append("), chronieni bez dowodzenia ").Append(LBigPeople.Count)
              .Append(" (smycz zalozona ").Append(_lLeash).Append(", nie w strone wroga ").Append(_lFwdSkip).Append(", nie do walki gwardii ").Append(_lMeleeSkip).Append("; szarza/poscig ").Append(_lCap)
              .Append(" - pieszy za gwardia ").Append(_lCapFoot).Append(", konny w drugiej linii ").Append(_lCapRide).Append(", mediana+").Append(F0(LPursuitAhead))
              .Append(" m ").Append(_lCapPursuit).Append("; stanowisko wodza armii/krola/nastepcy ").Append(LHighPeople.Count).Append(", w tym szyk glowny w szarzy ")
              .Append(LChargePeople.Count).Append(", odwrot pierwszy ").Append(LRetreatPeople.Count).Append(", bez glownego szyku - za wlasnym ").Append(_lNoMainOwn).Append("; ostatni szyk jak gra ").Append(LLastPeople.Count)
              .Append("; bohaterowie szykow oddanych AI przez gracza ").Append(LAllyPeople.Count).Append("; poza polem/siatka ").Append(_lNoNav)
              .Append("; potkniecia 595 ").Append(_lStum).Append(')');
        }
    }
}
