using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 596 (odsiecz) BEZNADZIEJNIE SLABI ODDANI DO INNEGO ZADANIA (Jeff 01.12 "wszystkie 4 tak rob" na "slabi lordowie przy oblezeniu - po kilku dobach bez
    /// szans dac im inne zadanie?"). Nie mylic z 596 LordEscort.LoneLord596 (krol nie jezdzi sam) - inny numer z tej samej serii.
    /// Dowod (pomiar 592, logi Armoury-2026-11-26_18-38-51 .. 2026-11-27_03-47-34, 170 dob): stosunek oblegajacych do odsieczy na starcie czekania - mediana x21,
    /// powyzej x10 w 64% (258 z 403), np. Emphyria Vance 26 ludzi wobec 7500 (x290) przez ok. 20 dob na pierscieniu.
    /// Przyczyna: 592 trzyma lorda na pierscieniu, dopoki odsiecz nie urosnie albo oblezenie sie nie skonczy - bez limitu czasu; mysl gry (co 6 h,
    /// AiPartyThinkBehavior.PartyHourlyAiTick) dalej wybiera obrone tej osady (podbicie OB5 P x B - wygrywa z kazdym innym celem), wiec lord stoi tygodniami.
    /// Regula (klucze ReliefHopelessRatio - 0 = wylaczone, ReliefHopelessDays, ReliefHopelessCooldown; tylko przy ReliefWaitsWhenOutmatched):
    ///  - OKNO (watek glowny, Build 592 co godzine): lord czekajacy w 592 (wpis _hold tego samego zdarzenia), poza armia (wodz armii i czlonkowie - nie: armia
    ///    to zbiorka OB5 / 326c / 615d), obudzony z obrona tej osady; oblegajacy &gt;= Ratio x odsiecz na miejscu (Local 592 - pierscien i blizej, zaloga przy
    ///    warunku wypadu) i wobec zebranej OB5 (wieksza z nich - recenzja 596). Okno zaczyna sie od nowa, gdy odsiecz na miejscu albo zebrana OB5 (ostatnie przeliczenie godziny) urosnie o &gt;= 20% wzgledem
    ///    poczatku okna (zbiorka rosnie - nie rozbijamy jej), gdy armia krolestwa maszeruje na te osade (OB5 / 326c / 615d / wodz z obrona tej osady - zbiorka
    ///    w toku; bez armii czekajacych na czlonkow i trzymanych przez 592 na pierscieniu) albo gdy stosunek spadnie ponizej progu (okno znika).
    ///  - ZWOLNIENIE po Days dobach okna: pamiec "nie wracaj do tej odsieczy" przez Cooldown dob. Postfiks (49: po OB5 Low, 615c/530/500-b/CanonWarBalance,
    ///    przed 334 48, NorthConquest 45 i 223/596/597 Last) CampaignEventDispatcher.AiHourlyTick: oceny DefendSettlement tej osady (bez zbiorki armii -
    ///    WillGatherArmy zostaje, armia to wzrost odsieczy) -&gt; -1 (jak 615d DropLoneRelief). Gra wybiera najlepsza inna opcje sama (bez wymuszania celu).
    ///    Do czasu zmiany rozkazu lord dalej stoi na pierscieniu 592 (nie wjezdza w oboz); ucieczka przed napastnikiem jak dotad.
    ///  - PRZERWA KONCZY SIE: po Cooldown dobach, wczesniej gdy odsiecz (max na miejscu z lordem / OB5) urosnie o &gt;= 20% od zwolnienia
    ///    i ponizej progu (oblegajacy &lt; Ratio x odsiecz; sam spadek oblegajacych nie konczy - histereza),
    ///    albo gdy zdarzenie sie skonczy. Potem OB5 / gra moga go znow poslac - "powrocil", gdy znow ma obrone tej osady w tym samym zdarzeniu.
    ///    Lord w przerwie wciagniety do armii (615d dolaczenie / wodz nowej armii, OB5, gra) - przerwa zdjeta od razu (postfiks pomija partie w armii):
    ///    armia to wzrost odsieczy, zbiorki nie rozbijamy.
    /// Watki AI: tylko odczyt _cool (ConcurrentDictionary, licznik _coolN) i SetBehaviorScore na parametrach mysli tej partii; reszta w watku glownym.
    /// Linia "Odsiecz czeka (592): 596 beznadziejni doba N | ..." (zwolnieni, odeszli do innego zadania, powrocili, przyklady). Bez zapisu.
    /// </summary>
    internal static partial class ReliefWait592
    {
        private const float HGrow = 1.2f;   // wzrost odsieczy o >= 20% - zbiorka rosnie, okno od nowa
        private const int HExMax = 4;

        private sealed class HWin { internal Settlement St; internal object Ev; internal double Start; internal float BL, BC; }
        private sealed class HCool
        {
            internal Settlement St; internal object Ev; internal double At, Until; internal float Ratio, Base;   // Base: odsiecz przy zwolnieniu (max na miejscu / OB5) - histereza konca przerwy
            internal bool Gone;    // juz bez obrony tej osady (inne zadanie)
        }
        private sealed class HEx { internal string Kind; internal MobileParty Who; internal Settlement St; internal string Txt; }

        private static readonly Dictionary<MobileParty, HWin> _hWin = new Dictionary<MobileParty, HWin>();          // watek glowny
        private static ConcurrentDictionary<MobileParty, HCool> _cool = new ConcurrentDictionary<MobileParty, HCool>();   // czytane w watkach AI
        private static readonly Dictionary<MobileParty, HCool> _hBack = new Dictionary<MobileParty, HCool>();       // po przerwie - czekamy na powrot (watek glowny)
        private static int _coolN;
        private static readonly List<HEx> _hEx = new List<HEx>(HExMax * 4);
        private static int _hRel, _hGone, _hBackTime, _hBackGrow, _hReturned, _hEndedCool, _hArmyCool, _hGrowReset, _hArmy, _hCut, _hNoOther, _hRetarget, _s596;
        private static string _hThink = "nie wpieta";
        private static bool _hTried;

        private static void Reset596()
        {
            _hWin.Clear(); _hBack.Clear();
            _cool = new ConcurrentDictionary<MobileParty, HCool>();
            Interlocked.Exchange(ref _coolN, 0);
            _s596 = 0;
            ClearDay596();
        }

        private static void ClearDay596()
        {
            _hRel = _hGone = _hBackTime = _hBackGrow = _hReturned = _hEndedCool = _hArmyCool = _hGrowReset = _hArmy = _hRetarget = 0;
            Interlocked.Exchange(ref _hCut, 0); Interlocked.Exchange(ref _hNoOther, 0);
            _hEx.Clear();
        }

        private static float HRatio(Settings s) { return s != null ? s.ReliefHopelessRatio : 0f; }

        /// <summary>596 (watek glowny, Build 592): partia w przerwie - koniec przerwy usuwa wpis i licznik. Nie rzuca.</summary>
        private static void CoolDrop(MobileParty p)
        {
            HCool x;
            if (_cool.TryRemove(p, out x)) Interlocked.Decrement(ref _coolN);
        }

        /// <summary>OB5: zebrana odsiecz tej osady (ostatnie przeliczenie godziny) albo 0 (najazd, poza OB5). Watek glowny.</summary>
        private static float ObC(Site site)
        {
            if (!site.Siege) return 0f;
            try { return BesiegedRelief.Committed(site.St.SiegeEvent); } catch { return 0f; }
        }

        /// <summary>Armia krolestwa lorda MASZERUJACA na odsiecz tej osady (OB5, Army.Gather 326c, wodz z obrona tej osady, AiBehaviorObject) - zbiorka w toku. Tylko odczyt.
        /// Recenzja 596 (rec. 2 blad 1): bez armii czekajacych na czlonkow (ich wzrost lapie OB5 zebrana - okno od nowa przy >= 20%) i bez armii, ktorej wodza
        /// 592 trzyma na pierscieniu tego zdarzenia (jest juz w odsieczy na miejscu) - inaczej stojaca / wiecznie zbierajaca sie armia zamraza okna wszystkim.</summary>
        private static bool ArmyComing(MobileParty p, Settlement st, object ev)
        {
            var k = p.MapFaction as Kingdom;
            var arms = k != null ? k.Armies : null;
            if (arms == null) return false;
            for (int i = 0; i < arms.Count; i++)
            {
                var a = arms[i];
                var lp = a != null ? a.LeaderParty : null;
                if (lp == null || !lp.IsActive) continue;
                if (a.IsWaitingForArmyMembers()) continue;
                Hold lh;
                if (_hold.TryGetValue(lp, out lh) && lh != null && lh.Ev == ev) continue;
                if (ReferenceEquals(BesiegedRelief.ArmyFor(a), st) || ReferenceEquals(ReliefStrike.GatherTarget(a), st)) return true;
                if (lp.DefaultBehavior == AiBehavior.DefendSettlement && ReferenceEquals(lp.TargetSettlement, st)) return true;
                if (ReferenceEquals(a.AiBehaviorObject, st)) return true;
            }
            return false;
        }

        private static void HNote(string kind, MobileParty p, Settlement st, string txt)
        {
            int same = 0;
            for (int i = 0; i < _hEx.Count; i++) { if (_hEx[i].Kind == kind) same++; if (_hEx[i].Who == p && _hEx[i].Kind == kind) return; }
            if (same >= HExMax) return;
            _hEx.Add(new HEx { Kind = kind, Who = p, St = st, Txt = txt });
        }

        private static string StN(Settlement st) { try { return st != null ? st.Name.ToString() : "?"; } catch { return "?"; } }

        private static string TaskOf(MobileParty p)
        {
            try
            {
                string t = p.TargetSettlement != null ? " " + p.TargetSettlement.Name : p.TargetParty != null ? " " + Nm(p.TargetParty) : "";
                return p.DefaultBehavior + t + (p.Army != null ? " (w armii " + Nm(p.Army.LeaderParty) + ")" : "");
            }
            catch { return "?"; }
        }

        /// <summary>596 (watek glowny, koniec Build 592): okna beznadziejnych, zwolnienia, przerwy, powroty. Wyjatki per lord liczone.</summary>
        private static void Hopeless596(Settings s, Dictionary<Settlement, Site> sites, double now)
        {
            float ratio = HRatio(s);
            bool on = ratio > 0f && s.ReliefWaitsWhenOutmatched;
            int days = Math.Max(1, s.ReliefHopelessDays), coolDays = Math.Max(1, s.ReliefHopelessCooldown);
            List<MobileParty> drop = null;
            // (1) przerwy: odejscie do innego zadania, koniec przerwy (czas / odsiecz urosla / koniec zdarzenia)
            if (Volatile.Read(ref _coolN) > 0)
            {
                foreach (var kv in _cool)
                {
                    var p = kv.Key; var c = kv.Value;
                    try
                    {
                        if (p == null || c == null || !p.IsActive) { (drop = drop ?? new List<MobileParty>()).Add(p); continue; }
                        if (EvNow(c.St) != c.Ev) { _hEndedCool++; (drop = drop ?? new List<MobileParty>()).Add(p); continue; }
                        // w armii (615d / OB5 / gra wciagnela go do zbiorki) - armia to wzrost odsieczy: przerwa zdjeta, nie rozbijamy zbiorki
                        if (p.Army != null) { _hArmyCool++; HNote("w armii", p, c.St, "przerwa zdjeta: " + TaskOf(p)); (drop = drop ?? new List<MobileParty>()).Add(p); continue; }
                        bool defends = p.DefaultBehavior == AiBehavior.DefendSettlement && ReferenceEquals(p.TargetSettlement, c.St);
                        bool sleeps = p.DefaultBehavior == AiBehavior.Hold && NightRest.SleepsWithDefend(p, c.St);
                        if (!c.Gone && !defends && !sleeps)
                        {
                            c.Gone = true; _hGone++;
                            HNote("odszedl", p, c.St, "po " + (now - c.At).ToString("F0", Inv) + " h przerwy: " + TaskOf(p));
                        }
                        string why = null;
                        if (!on) why = "klucz";
                        else if (now >= c.Until) { why = "koniec przerwy"; _hBackTime++; }
                        else
                        {
                            Site site;
                            if (sites.TryGetValue(c.St, out site) && site != null && site.Ev == c.Ev)
                            {
                                bool garIn;
                                float rel = Math.Max(Local(site, p, site.Lead.GetPosition2D, out garIn), ObC(site));
                                // recenzja 596 (rec. 1 blad 2): histereza - tylko prawdziwy wzrost odsieczy (>= 20% od zwolnienia) ponizej progu, nie spadek oblegajacych
                                if (rel >= HGrow * c.Base && site.Bes < ratio * rel)
                                {
                                    why = "odsiecz urosla (x" + (site.Bes / rel).ToString("F1", Inv) + ", " + F0(c.Base) + " -> " + F0(rel) + ")"; _hBackGrow++;
                                }
                            }
                        }
                        if (why == null) continue;
                        (drop = drop ?? new List<MobileParty>()).Add(p);
                        if (on) _hBack[p] = c;   // czekamy na powrot do tej odsieczy (to samo zdarzenie)
                        if (why != "klucz") HNote("koniec przerwy", p, c.St, why + " po " + (now - c.At).ToString("F0", Inv) + " h" + (c.Gone ? ", teraz " + TaskOf(p) : ", nie odszedl"));
                    }
                    catch (Exception e) { Stumble(ref _s596, "Hopeless596.Cool", e); }
                }
                if (drop != null) { foreach (var p in drop) CoolDrop(p); drop = null; }
            }
            // (2) powroty po przerwie
            if (_hBack.Count > 0)
            {
                foreach (var kv in _hBack)
                {
                    var p = kv.Key; var c = kv.Value;
                    try
                    {
                        if (p == null || !p.IsActive || EvNow(c.St) != c.Ev) { (drop = drop ?? new List<MobileParty>()).Add(p); continue; }
                        if (p.DefaultBehavior == AiBehavior.DefendSettlement && ReferenceEquals(p.TargetSettlement, c.St) && c.Gone)
                        {
                            _hReturned++;
                            HNote("powrocil", p, c.St, "po " + (now - c.At).ToString("F0", Inv) + " h od zwolnienia");
                            (drop = drop ?? new List<MobileParty>()).Add(p);
                        }
                        else if (!c.Gone && !(p.DefaultBehavior == AiBehavior.DefendSettlement && ReferenceEquals(p.TargetSettlement, c.St))) c.Gone = true;   // odszedl dopiero po przerwie - powrot liczony dalej
                    }
                    catch (Exception e) { Stumble(ref _s596, "Hopeless596.Back", e); (drop = drop ?? new List<MobileParty>()).Add(p); }
                }
                if (drop != null) { foreach (var p in drop) _hBack.Remove(p); drop = null; }
            }
            if (!on) { _hWin.Clear(); return; }
            // (3) okna czekajacych w 592
            foreach (var kv in _hold)
            {
                var p = kv.Key; var h = kv.Value;
                try
                {
                    if (p == null || h == null || _cool.ContainsKey(p)) { if (p != null) _hWin.Remove(p); continue; }
                    if (p.Army != null) { _hWin.Remove(p); continue; }   // wodz armii - zbiorka OB5 / 326c / 615d, nie ruszamy
                    if (h.Lost >= 0.0) continue;                          // sen / przerwa - okno trwa bez oceny
                    if (p.DefaultBehavior != AiBehavior.DefendSettlement || !ReferenceEquals(p.TargetSettlement, h.St)) continue;
                    Site site;
                    if (!sites.TryGetValue(h.St, out site) || site == null || site.Ev != h.Ev) { _hWin.Remove(p); continue; }
                    bool garIn;
                    float local = Local(site, p, site.Lead.GetPosition2D, out garIn);
                    float oc = ObC(site);
                    // recenzja 596 (rec. 1 blad 1): stosunek wobec wiekszej z odsieczy na miejscu i zebranej OB5 (druzyny w drodze, ktore zdaza) - duza odsiecz
                    // w drodze to nie beznadzieja; zwolnienie pierwszych przybylych rozbiloby zbiorke OB5 (f12 / rest >= Need)
                    float rel = Math.Max(local, oc);
                    float q = site.Bes / rel;
                    if (!(q >= ratio)) { _hWin.Remove(p); continue; }
                    HWin w;
                    if (!_hWin.TryGetValue(p, out w) || w.St != h.St || w.Ev != h.Ev)
                    {
                        _hWin[p] = new HWin { St = h.St, Ev = h.Ev, Start = now, BL = local, BC = oc };
                        continue;
                    }
                    if (local >= HGrow * w.BL || (oc > 0f && oc >= HGrow * w.BC))
                    {
                        _hGrowReset++;
                        w.Start = now; w.BL = local; w.BC = oc;
                        continue;
                    }
                    if (ArmyComing(p, h.St, h.Ev)) { _hArmy++; w.Start = now; w.BL = local; w.BC = oc; continue; }
                    if (now - w.Start < days * 24.0) continue;
                    // zwolnienie: pamiec "nie wracaj do tej odsieczy" - zostaje na pierscieniu do czasu zmiany rozkazu przez mysl gry
                    var c = new HCool { St = h.St, Ev = h.Ev, At = now, Until = now + coolDays * 24.0, Ratio = q, Base = rel };
                    if (_cool.TryAdd(p, c)) Interlocked.Increment(ref _coolN);
                    _hWin.Remove(p);
                    _hBack.Remove(p);
                    _hRel++;
                    HNote("zwolniony", p, h.St, "odsiecz na miejscu " + F0(local) + (garIn ? " (z zaloga)" : "") + " / oblegajacy " + F0(site.Bes) + " = x" + q.ToString("F1", Inv)
                          + (site.Siege ? ", OB5 zebrana " + F0(oc) : ", najazd") + " (stosunek wobec " + F0(rel) + "), " + days + " dob bez wzrostu, czekal " + ((now - h.Since) / 24.0).ToString("F1", Inv) + " dob, przerwa " + coolDays + " dob");
                }
                catch (Exception e) { Stumble(ref _s596, "Hopeless596.Win", e); }
            }
            // okna lordow, ktorych juz nie ma w czekaniu 592
            if (_hWin.Count > 0)
            {
                foreach (var p in _hWin.Keys) if (!_hold.ContainsKey(p)) (drop = drop ?? new List<MobileParty>()).Add(p);
                if (drop != null) foreach (var p in drop) _hWin.Remove(p);
            }
        }

        /// <summary>596 (Build 592, petla czekajacych): wpis czekania zrzucony przez zmiane celu - lord w przerwie liczony osobno ("odszedl", nie "zmiana celu").</summary>
        private static bool CoolRetarget(MobileParty p)
        {
            if (p == null || Volatile.Read(ref _coolN) == 0 || !_cool.ContainsKey(p)) return false;
            Interlocked.Increment(ref _hRetarget);
            return true;
        }

        /// <summary>Postfiks 49 CampaignEventDispatcher.AiHourlyTick (watki mysli): lord w przerwie 596 - oceny obrony tej osady (bez zbiorki armii) -&gt; -1.
        /// Tylko parametry mysli tej partii. Nie rzuca.</summary>
        public static void ThinkPostfix596(MobileParty party, PartyThinkParams partyThinkParams)
        {
            if (Volatile.Read(ref _coolN) == 0 || party == null || partyThinkParams == null) return;
            try
            {
                HCool c;
                if (!_cool.TryGetValue(party, out c) || c == null) return;
                if (party.Army != null) return;    // w armii (wodz 615d / OB5 albo czlonek) - zbiorki nie rozbijamy; wpis zdejmie watek glowny
                var s = Settings.Current;
                if (s == null || !s.ReliefWaitsWhenOutmatched || !(HRatio(s) > 0f)) return;
                if (EvNow(c.St) != c.Ev) return;   // zdarzenie skonczone - wpis zdejmie watek glowny
                var scores = partyThinkParams.AIBehaviorScores;
                if (scores == null || scores.Count == 0) return;
                List<AIBehaviorData> cut = null;
                bool other = false;
                for (int i = 0; i < scores.Count; i++)
                {
                    var e = scores[i];
                    if (e.Item1.AiBehavior == AiBehavior.DefendSettlement && !e.Item1.WillGatherArmy && ReferenceEquals(e.Item1.Party, c.St))
                    {
                        if (e.Item2 > -1f) (cut = cut ?? new List<AIBehaviorData>(2)).Add(e.Item1);
                    }
                    else if (e.Item2 > -1f) other = true;
                }
                if (cut == null) return;
                for (int i = 0; i < cut.Count; i++) { var d = cut[i]; partyThinkParams.SetBehaviorScore(in d, -1f); }
                Interlocked.Increment(ref _hCut);
                if (!other) Interlocked.Increment(ref _hNoOther);
            }
            catch (Exception e) { Stumble(ref _s596, "ThinkPostfix596", e); }
        }

        /// <summary>596: latka mysli raz na proces (SessionStart 592). Nie rzuca.</summary>
        private static void Patch596()
        {
            if (_hTried) return;
            _hTried = true;
            try
            {
                var m = AccessTools.DeclaredMethod(typeof(CampaignEventDispatcher), "AiHourlyTick", new[] { typeof(MobileParty), typeof(PartyThinkParams) });
                if (m == null) { _hThink = "BRAK (CampaignEventDispatcher.AiHourlyTick)"; return; }
                _h.Patch(m, postfix: new HarmonyMethod(typeof(ReliefWait592), nameof(ThinkPostfix596)) { priority = 49 });
                _hThink = "TAK (49: po OB5 Low i wetach 50+, przed 334 48 i Last)";
            }
            catch (Exception e) { _hThink = "wyjatek " + e.GetType().Name; Stumble(ref _s596, "Patch596", e); }
        }

        private static string Start596(Settings s)
        {
            float r = HRatio(s);
            return " | 596 beznadziejni: " + (r > 0f ? "oblegajacy >= x" + r.ToString("F1", Inv) + " odsieczy (wieksza z: na miejscu / OB5 zebrana) przez " + s.ReliefHopelessDays + " dob bez wzrostu (>= 20% na miejscu albo OB5, armia krolestwa w marszu = zbiorka) -> zwolniony, bez tej odsieczy przez "
                                       + s.ReliefHopelessCooldown + " dob (wczesniej, gdy odsiecz urosnie o >= 20% i ponizej progu); tylko lordowie poza armia" : "WYLACZONE (Relief Hopeless Ratio 0)")
                   + ", mysl " + _hThink;
        }

        private static void DayLine596(Settings s)
        {
            try
            {
                int st = _s596;
                int act = _hRel + _hGone + _hReturned + Volatile.Read(ref _hCut) + Volatile.Read(ref _coolN) + _hWin.Count + _hBack.Count;
                if (act + st == 0) return;
                double now = CampaignTime.Now.ToHours, longest = 0.0;
                foreach (var w in _hWin.Values) if (now - w.Start > longest) longest = now - w.Start;
                var sb = new StringBuilder(768);
                sb.Append(Tag).Append("596 beznadziejni doba ").Append(_day).Append(" | prog x").Append(HRatio(s).ToString("F1", Inv)).Append(", ").Append(s.ReliefHopelessDays)
                  .Append(" dob, przerwa ").Append(s.ReliefHopelessCooldown).Append(" dob | ZWOLNIENI ").Append(_hRel)
                  .Append(", odeszli do innego zadania ").Append(_hGone).Append(" (wpis czekania zrzucony zmiana celu ").Append(_hRetarget).Append(")")
                  .Append(", POWROCILI do tej odsieczy ").Append(_hReturned)
                  .Append(", koniec przerwy: czas ").Append(_hBackTime).Append(" / odsiecz urosla ").Append(_hBackGrow).Append(" / koniec oblezenia ").Append(_hEndedCool).Append(" / w armii (zbiorka) ").Append(_hArmyCool)
                  .Append(" | mysli z obrona tej osady zdjeta ").Append(Volatile.Read(ref _hCut)).Append(" (bez innej opcji - zostaje ").Append(Volatile.Read(ref _hNoOther)).Append(")")
                  .Append(" | okna: od nowa (odsiecz urosla >= 20%) ").Append(_hGrowReset).Append(", wstrzymane (armia krolestwa w marszu) ").Append(_hArmy)
                  .Append(", w toku ").Append(_hWin.Count).Append(" (najdluzsze ").Append(longest.ToString("F0", Inv)).Append(" h)")
                  .Append(", w przerwie teraz ").Append(Volatile.Read(ref _coolN)).Append(", czeka na powrot ").Append(_hBack.Count)
                  .Append(" | potkniecia ").Append(st).Append(".");
                for (int i = 0; i < _hEx.Count; i++)
                {
                    var x = _hEx[i];
                    sb.Append(" | przyklad (").Append(x.Kind).Append("): ").Append(Nm(x.Who)).Append(" -> ").Append(StN(x.St)).Append(" - ").Append(x.Txt);
                }
                Log.Info(sb.ToString());
            }
            catch (Exception e) { Stumble(ref _s596, "DayLine596", e); }
        }
    }
}
