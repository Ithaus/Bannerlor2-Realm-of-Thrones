using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 595 LOG PUSZCZONEJ ODSIECZY (Jeff 01.12 "wszystkie 4 tak rob" na "592 B - dodac linie w logu, zeby sprawdzic, czemu odsiecz nie uderza?").
    /// TYLKO DIAGNOSTYKA - zero zmiany zachowania: nic nie zmienia rozkazow, wynikow ani stanu gry.
    /// Lord puszczony przez 592 (odsiecz urosla, &lt;= 1.15) jest obserwowany co godzine przez 24 h (watek glowny, Hourly 592): odleglosc od obozu, rozkaz
    /// dlugi / krotki z celem, ostatni wynik inicjatywy gry (po 591, przed 592/335) i koncowy (po 335) - zapis w watkach AI tylko dla obserwowanych,
    /// sila druzyn z obrona tej osady w 9 jedn. od wodza obozu (kryteria jak 326c AtWalls / gra) wobec obozu (EstimatedStrength - prog gry 1.2 x),
    /// 326c C2 (ostatnie przeliczenie godziny), armia. Linia "595 po puszczeniu" na koniec okna (24 h, koniec oblezenia, partia znikla).
    /// Linia "595 doba N": puszczeni, doszli na 9 jedn., zaatakowali, odeszli (powod) oraz porownanie odsieczy osad: OB5 zebrana / na pierscieniu / w 9 jedn.
    /// Koszt: tylko obserwowani (najwyzej WMax naraz), jeden przebieg lordow na osade obserwowana na godzine.
    /// </summary>
    internal static partial class ReliefWait592
    {
        private const int WMax = 32;           // najwiecej obserwowanych naraz
        private const int WLinesMax = 12;      // najwiecej linii "po puszczeniu" na dobe (reszta tylko w sumach)
        private const double WHours = 24.0;

        private sealed class Ini { internal AiBehavior B; internal MobileParty T; internal float S; internal double H; }

        private sealed class Watch
        {
            internal Settlement St; internal object Ev; internal MobileParty Lap; internal IFaction Fac0;
            internal double H0, Last = -1.0; internal float Ratio0;
            internal volatile Ini Raw, Fin;    // pisane w watkach AI (cala referencja naraz), czytane w watku glownym
            internal int Reach = -1, Atk = -1, LeftH = -1, Samples;
            internal int Intent = -1, Blocked = -1, HeldH, Off;   // recenzja 595: zamiar ataku gry (h), zamiar zamieniony przez 592 na czekanie (h), godziny ponownie trzymany przez 592, godziny obozu poza zasiegiem
            internal int EngF, BlkF;           // watki AI (Interlocked): galaz obrony gry wybrala atak na oboz / 592 zamienil go na czekanie - zbierane co godzine
            internal string LeftWhy;           // ostatnie odejscie (null = przy osadzie albo spi z obrona)
            internal bool Away;                // teraz bez obrony tej osady
            internal readonly StringBuilder Sb = new StringBuilder(1024);
        }

        private static ConcurrentDictionary<MobileParty, Watch> _watch = new ConcurrentDictionary<MobileParty, Watch>();
        // _wN - liczba wpisow (Count slownika wspolbieznego bierze wszystkie blokady - za drogie w watkach AI)
        private static int _wN, _wNew, _wSkip, _wClosed, _wReach, _wAtk, _wLeft, _wFell, _wLifted, _wGone, _wLines, _s595;
        private static int _wIntent, _wBlocked, _wReHeld, _wOver;   // recenzja 595: zamiar ataku gry, zamieniony przez 592, ponownie trzymani, okna zastapione nowym puszczeniem
        // recenzja 595 (6): okno zastapione nowym puszczeniem (inne zdarzenie) w watku AI - zamkniecie w watku glownym (Hour595)
        private static ConcurrentQueue<KeyValuePair<MobileParty, Watch>> _wOld = new ConcurrentQueue<KeyValuePair<MobileParty, Watch>>();
        private static readonly Dictionary<string, int> _wWhy = new Dictionary<string, int>();
        private static readonly HashSet<Settlement> _wSt = new HashSet<Settlement>();   // osady obserwowanych dzis (porownanie w linii doby najpierw)

        private static void Reset595()
        {
            _watch = new ConcurrentDictionary<MobileParty, Watch>();
            _wOld = new ConcurrentQueue<KeyValuePair<MobileParty, Watch>>();
            Interlocked.Exchange(ref _wN, 0);
            _s595 = 0;
            ClearDay595();
        }

        private static void ClearDay595()
        {
            Interlocked.Exchange(ref _wNew, 0); Interlocked.Exchange(ref _wSkip, 0);
            _wClosed = _wReach = _wAtk = _wLeft = _wFell = _wLifted = _wGone = _wLines = 0;
            _wIntent = _wBlocked = _wReHeld = 0; Interlocked.Exchange(ref _wOver, 0);
            _wWhy.Clear(); _wSt.Clear();
        }

        /// <summary>Watek AI (HoldPostfix): lord puszczony - poczatek obserwacji (jesli juz obserwowany w tym samym zdarzeniu - bez zmian). Nie rzuca.</summary>
        private static void Watch595(MobileParty p, Site site, float local, double now)
        {
            try
            {
                if (p == null || site == null) return;
                Watch w;
                if (_watch.TryGetValue(p, out w) && w != null && w.St == site.St && w.Ev == site.Ev) return;
                if (Volatile.Read(ref _wN) >= WMax) { Interlocked.Increment(ref _wSkip); return; }
                var nw = new Watch { St = site.St, Ev = site.Ev, Lap = site.Lap, H0 = now, Last = Math.Floor(now), Ratio0 = local > 0.01f ? site.Bes / local : 0f };
                try { nw.Fac0 = site.St.MapFaction; } catch { }
                if (_watch.TryAdd(p, nw)) Interlocked.Increment(ref _wN);
                else
                {
                    // inne zdarzenie - nowe okno; stare zamknie watek glowny (recenzja 595 (6)); TryUpdate - bez wyscigu z TryRemove w Hour595 (_wN zgodne)
                    Watch old;
                    if (!_watch.TryGetValue(p, out old) || !_watch.TryUpdate(p, nw, old)) return;
                    if (old != null) { _wOld.Enqueue(new KeyValuePair<MobileParty, Watch>(p, old)); Interlocked.Increment(ref _wOver); }
                }
                Interlocked.Increment(ref _wNew);
            }
            catch (Exception e) { Stumble(ref _s595, "Watch595", e); }
        }

        /// <summary>Watek AI (postfiksy inicjatywy): wynik inicjatywy obserwowanego - tylko zapis referencji. Nie rzuca.</summary>
        private static void Ini595(MobileParty p, AiBehavior b, MobileParty t, float score, bool fin)
        {
            try
            {
                Watch w;
                if (p == null || !_watch.TryGetValue(p, out w) || w == null) return;
                var x = new Ini { B = b, T = t, S = score, H = CampaignTime.Now.ToHours };
                if (fin) w.Fin = x; else w.Raw = x;
            }
            catch { }   // tylko log
        }

        /// <summary>Watek AI (HoldPostfix, recenzja 595 (3)): galaz obrony gry wybrala atak na oboz (blk = 592 zamienil go na czekanie). Tylko flaga. Nie rzuca.</summary>
        private static void Eng595(MobileParty p, bool blk)
        {
            try
            {
                Watch w;
                if (p == null || !_watch.TryGetValue(p, out w) || w == null) return;
                if (blk) Interlocked.Exchange(ref w.BlkF, 1); else Interlocked.Exchange(ref w.EngF, 1);
            }
            catch { }   // tylko log
        }

        private static float R9 { get { try { return Campaign.Current.Models.MobilePartyAIModel.SettlementDefendingNearbyPartyCheckRadius; } catch { return 9f; } } }

        /// <summary>Druzyny z obrona osady w promieniu gry od wodza obozu - kryteria jak 326c AtWalls / gra (nie doczepione, nie na morzu, nie w osadzie,
        /// DefendSettlement tej osady albo krotko EngageParty na ostatniego atakujacego; wodz armii - sila armii). Tylko odczyt.</summary>
        private static float Walls595(Settlement st, Vec2 c, float rr, out int n)
        {
            n = 0;
            float sum = 0f, r2 = rr * rr;
            var lap = st.LastAttackerParty;
            var all = MobileParty.AllLordParties;
            for (int i = 0; i < all.Count; i++)
            {
                var q = all[i];
                if (q == null || !q.IsActive || q.AttachedTo != null || q.IsCurrentlyAtSea || q.CurrentSettlement != null) continue;
                bool def = (q.DefaultBehavior == AiBehavior.DefendSettlement && q.TargetSettlement == st)
                           || (q.ShortTermBehavior == AiBehavior.EngageParty && q.ShortTermTargetParty != null && q.ShortTermTargetParty == lap);
                if (!def || q.GetPosition2D.DistanceSquared(c) > r2) continue;
                sum += q.Army != null && q.Army.LeaderParty == q ? q.Army.EstimatedStrength : q.Party.EstimatedStrength;
                n++;
            }
            return sum;
        }

        /// <summary>Sila obozu (suma EstimatedStrength druzyn obozu - jak OB5 / 326c) albo lupiacego (armia od wodza).</summary>
        private static float Camp595(Settlement st, bool siege)
        {
            float bes = 0f;
            if (siege) { foreach (var pb in st.SiegeEvent.BesiegerCamp.GetInvolvedPartiesForEventType()) if (pb != null) bes += pb.EstimatedStrength; }
            else if (st.LastAttackerParty != null) bes = Str(st.LastAttackerParty);
            return bes;
        }

        private static bool OfCamp(MobileParty t, Settlement st, MobileParty lap, MobileParty lead)
        {
            if (t == null) return false;
            if (t == lap || t == lead) return true;
            try { var se = st.SiegeEvent; return se != null && t.BesiegerCamp != null && t.BesiegerCamp == se.BesiegerCamp; } catch { return false; }
        }

        private static string Bh(AiBehavior b)
        {
            switch (b)
            {
                case AiBehavior.DefendSettlement: return "obrona";
                case AiBehavior.GoToPoint: return "punkt";
                case AiBehavior.EngageParty: return "atak";
                case AiBehavior.FleeToPoint: return "ucieczka";
                case AiBehavior.Hold: return "stoi";
                case AiBehavior.None: return "-";
                default: return b.ToString();
            }
        }

        private static string Tg(MobileParty t, Settlement st, MobileParty lap, MobileParty lead)
        {
            if (t == null) return "";
            return OfCamp(t, st, lap, lead) ? ">oboz" : ">" + Nm(t);
        }

        /// <summary>Watek glowny (Hourly 592): probka kazdego obserwowanego raz na pelna godzine; koniec okna - linia lorda. Wyjatki per lord liczone.</summary>
        private static void Hour595()
        {
            KeyValuePair<MobileParty, Watch> od;
            while (_wOld.TryDequeue(out od)) { try { if (od.Value != null) Close595(od.Key, od.Value, "nowe puszczenie (inne zdarzenie)"); } catch (Exception e) { Stumble(ref _s595, "Hour595.old", e); } }
            if (Volatile.Read(ref _wN) <= 0) return;
            double now = CampaignTime.Now.ToHours, hr = Math.Floor(now);
            float rr = R9;
            Dictionary<Settlement, float[]> cache = null;
            List<MobileParty> done = null;
            foreach (var kv in _watch)
            {
                var p = kv.Key; var w = kv.Value;
                try
                {
                    if (w == null) { (done ?? (done = new List<MobileParty>())).Add(p); continue; }
                    if (hr <= w.Last) continue;
                    w.Last = hr;
                    if (p == null || !p.IsActive) { Close595(p, w, "partia znikla"); (done ?? (done = new List<MobileParty>())).Add(p); continue; }
                    MobileParty lead; bool siege;
                    object ev = Live(w.St, out lead, out siege) ? (siege ? (object)w.St.SiegeEvent : w.St.LastAttackerParty) : null;
                    // recenzja 595 (7): oblezenie trwa (ten sam SiegeEvent), a napastnik nieaktywny / wodz obozu na morzu - probka "oboz poza zasiegiem", okno trwa
                    if (ev != w.Ev && w.Ev is SiegeEvent && w.St.SiegeEvent == w.Ev)
                    {
                        w.Off++;
                        if (w.Samples < 26) w.Sb.Append(" | h").Append((int)Math.Round(now - w.H0)).Append(": oboz poza zasiegiem (morze / brak napastnika)");
                        w.Samples++;
                        if (now - w.H0 >= WHours - 0.01) { Close595(p, w, "24 h"); (done ?? (done = new List<MobileParty>())).Add(p); }
                        continue;
                    }
                    if (ev == null || ev != w.Ev)
                    {
                        bool fell = false;
                        try { fell = w.Fac0 != null && w.St.MapFaction != w.Fac0; } catch { }
                        Close595(p, w, fell ? "osada padla" : "oblezenie / najazd skonczone");
                        (done ?? (done = new List<MobileParty>())).Add(p);
                        continue;
                    }
                    int h = (int)Math.Round(now - w.H0);
                    Vec2 c = lead.GetPosition2D;
                    var x = p.AttachedTo ?? p;   // doczepiony - ruch i rozkaz wodza armii
                    float d = x.GetPosition2D.Distance(c);
                    float[] wl;
                    if (cache == null) cache = new Dictionary<Settlement, float[]>();
                    if (!cache.TryGetValue(w.St, out wl))
                    {
                        int n;
                        float walls = Walls595(w.St, c, rr, out n);
                        wl = new[] { walls, n, Camp595(w.St, siege) };
                        cache[w.St] = wl;
                    }
                    bool def = x.DefaultBehavior == AiBehavior.DefendSettlement && x.TargetSettlement == w.St;
                    bool sleep = !def && x.DefaultBehavior == AiBehavior.Hold && NightRest.SleepsWithDefend(x, w.St);
                    bool battle = p.MapEvent != null && lead.MapEvent != null && p.MapEvent == lead.MapEvent;
                    bool eng = x.ShortTermBehavior == AiBehavior.EngageParty && OfCamp(x.ShortTermTargetParty, w.St, w.Lap, lead);
                    if (d <= rr && w.Reach < 0) w.Reach = h;
                    if ((battle || eng) && w.Atk < 0) w.Atk = h;
                    // recenzja 595 (3): zamiar ataku gry miedzy probkami - galaz obrony (HoldPostfix) albo koncowa inicjatywa (po 335) na oboz w ostatniej godzinie
                    var fi0 = w.Fin;
                    bool engF = Interlocked.Exchange(ref w.EngF, 0) != 0;
                    bool blkF = Interlocked.Exchange(ref w.BlkF, 0) != 0;
                    bool iniA = fi0 != null && now - fi0.H <= 1.0 && fi0.B == AiBehavior.EngageParty && OfCamp(fi0.T, w.St, w.Lap, lead);
                    if ((engF || iniA || eng) && w.Intent < 0) w.Intent = h;
                    if (blkF && w.Blocked < 0) w.Blocked = h;
                    // recenzja 595 (2): 592 znowu trzyma puszczonego (powrot przy > 1.6 x) - nie myli sie z podejsciem gry
                    Hold hh;
                    bool reheld = _hold.TryGetValue(p, out hh) && hh != null && hh.St == w.St && hh.Ev == w.Ev;
                    if (reheld) w.HeldH++;
                    if (!def && !sleep && !battle)
                    {
                        if (!w.Away)
                        {
                            w.Away = true;
                            if (w.LeftH < 0) w.LeftH = h;
                            string why;
                            if (p.CurrentSettlement != null) why = "w osadzie " + p.CurrentSettlement.Name;
                            else if (p.Army != null && p.Army.LeaderParty != null && p.Army.LeaderParty != p)
                                why = "w armii " + Nm(p.Army.LeaderParty) + " (" + (p.Army.IsWaitingForArmyMembers() ? "zbiorka" : Bh(p.Army.LeaderParty.DefaultBehavior)) + ")";   // recenzja 595 (5): rozkaz wodza, nie lorda
                            else if (x.DefaultBehavior == AiBehavior.DefendSettlement) why = "obrona innej osady";
                            else why = Bh(x.DefaultBehavior) + (x.TargetSettlement != null ? " (osada)" : x.TargetParty != null ? " (partia)" : "");
                            w.LeftWhy = why;
                        }
                    }
                    else w.Away = false;
                    if (w.Samples < 26)
                    {
                        var sb = w.Sb;
                        sb.Append(" | h").Append(h).Append(": ").Append(F1(d)).Append(" jedn.");
                        if (p.AttachedTo != null) sb.Append(", doczepiony");
                        else if (p.Army != null) sb.Append(", armia ").Append(p.Army.Parties.Count);
                        if (p.Army != null)
                        {
                            // recenzja 595 (5): stan armii - wodz, zachowanie, zbiorka / puszczenie 326c
                            sb.Append(" (wodz ").Append(p.Army.LeaderParty == p ? "on" : Nm(p.Army.LeaderParty)).Append(", ").Append(p.Army.IsWaitingForArmyMembers() ? "czeka na czlonkow" : Bh(p.Army.LeaderParty != null ? p.Army.LeaderParty.DefaultBehavior : AiBehavior.None));
                            var gt = ReliefStrike.GatherTarget(p.Army); var rt = ReliefStrike.ReleasedTo(p.Army);
                            if (gt != null) sb.Append(", zbiorka 326c>").Append(gt.Name);
                            if (rt != null) sb.Append(", puszczona 326c>").Append(rt.Name);
                            sb.Append(")");
                        }
                        sb.Append(", ").Append(Bh(x.DefaultBehavior)).Append(def ? "" : x.TargetSettlement != null ? ">" + x.TargetSettlement.Name : "")
                          .Append("/").Append(Bh(x.ShortTermBehavior)).Append(Tg(x.ShortTermTargetParty, w.St, w.Lap, lead));
                        if (sleep) sb.Append(", sen z obrona");
                        if (battle) sb.Append(", BITWA z obozem");
                        if (reheld) sb.Append(", 592 trzyma ponownie");
                        if (engF || iniA) sb.Append(", zamiar ataku na oboz").Append(engF ? " (obrona gry)" : " (inicjatywa)");
                        if (blkF) sb.Append(", atak zamieniony na czekanie przez 592");
                        var ri = w.Raw; var fi = w.Fin;
                        if (ri != null && now - ri.H <= 1.5) sb.Append(", ini ").Append(Bh(ri.B)).Append(Tg(ri.T, w.St, w.Lap, lead)).Append(" ").Append(ri.S.ToString("F2", Inv));
                        else sb.Append(", ini -");
                        if (fi != null && now - fi.H <= 1.5 && (ri == null || fi.B != ri.B || fi.T != ri.T)) sb.Append(" -> po 335 ").Append(Bh(fi.B)).Append(Tg(fi.T, w.St, w.Lap, lead));
                        float camp = wl[2];
                        sb.Append(", 9 jedn. ").Append(F0(wl[0])).Append(" (").Append((int)wl[1]).Append(def && d <= rr ? ", z nim" : ", bez niego").Append(") / oboz ").Append(F0(camp))
                          .Append(" = x").Append((camp > 0.01f ? wl[0] / camp : 0f).ToString("F2", Inv));
                        // recenzja 595 (4): iloraz wobec miary gry obozu (GetCustomStrength jako obronca - 326c, ostatnie przeliczenie godziny)
                        float gc = siege ? ReliefStrike.GameCamp(w.St) : -1f;
                        if (gc > 0.01f) sb.Append(" (miara gry ").Append(F0(gc)).Append(" = x").Append((wl[0] / gc).ToString("F2", Inv)).Append(")");
                        sb.Append(siege ? (ReliefStrike.Striking(w.St) ? ", C2 TAK" : ", C2 -") : "");
                    }
                    w.Samples++;
                    if (now - w.H0 >= WHours - 0.01) { Close595(p, w, "24 h"); (done ?? (done = new List<MobileParty>())).Add(p); }
                }
                catch (Exception e)
                {
                    Stumble(ref _s595, "Hour595", e);
                    if (w != null && now - w.H0 > WHours + 2.0) (done ?? (done = new List<MobileParty>())).Add(p);   // potkniecia nie trzymaja wpisu w nieskonczonosc
                }
            }
            if (done != null) { Watch y; foreach (var q in done) if (q != null && _watch.TryRemove(q, out y)) Interlocked.Decrement(ref _wN); }
        }

        /// <summary>Watek glowny: koniec okna - sumy doby i linia lorda (najwyzej WLinesMax na dobe).</summary>
        private static void Close595(MobileParty p, Watch w, string end)
        {
            _wClosed++;
            try { _wSt.Add(w.St); } catch { }
            if (w.Reach >= 0) _wReach++;
            if (w.Atk >= 0) _wAtk++;
            // recenzja 595 (1): odejscie liczone niezaleznie od konca okna (Goldentooth: odszedl h5, zamek padl h20) - "odszedl" = kiedykolwiek w oknie
            bool left = w.LeftH >= 0;
            if (w.Intent >= 0) _wIntent++;
            if (w.Blocked >= 0) _wBlocked++;
            if (w.HeldH > 0) _wReHeld++;
            if (left)
            {
                _wLeft++;
                string k = w.LeftWhy ?? "?";
                int c; _wWhy.TryGetValue(k, out c); _wWhy[k] = c + 1;
            }
            if (end == "osada padla") _wFell++;
            else if (end == "oblezenie / najazd skonczone") _wLifted++;
            else if (end == "partia znikla") _wGone++;
            if (_wLines >= WLinesMax) return;
            _wLines++;
            try
            {
                string stName = "?";
                try { stName = w.St.Name.ToString(); } catch { }
                double now = CampaignTime.Now.ToHours;
                var sb = new StringBuilder(2048);
                sb.Append(Tag).Append("595 po puszczeniu | ").Append(Nm(p)).Append(" -> ").Append(stName).Append(", napastnik ").Append(Nm(w.Lap))
                  .Append(" | puszczony przy x").Append(w.Ratio0.ToString("F2", Inv)).Append(" (oblegajacy / odsiecz na miejscu), okno ").Append((now - w.H0).ToString("F0", Inv)).Append(" h, koniec: ").Append(end)
                  .Append(" | doszedl na 9 jedn.: ").Append(w.Reach >= 0 ? "TAK (h" + w.Reach + ")" : "NIE")
                  .Append(", atak / bitwa z obozem: ").Append(w.Atk >= 0 ? "TAK (h" + w.Atk + ")" : "NIE")
                  .Append(", zamiar ataku gry: ").Append(w.Intent >= 0 ? "TAK (h" + w.Intent + ")" : "NIE")
                  .Append(w.Blocked >= 0 ? ", atak zamieniony na czekanie przez 592 (h" + w.Blocked + ")" : "")
                  .Append(", 592 trzymal ponownie ").Append(w.HeldH).Append(" h")
                  .Append(w.Off > 0 ? ", oboz poza zasiegiem " + w.Off + " h" : "")
                  .Append(", odszedl: ").Append(left ? "TAK (" + w.LeftWhy + ", od h" + w.LeftH + (w.Away ? ")" : ", potem wrocil)") : "NIE")
                  .Append(" | probki (odleglosc od wodza obozu, rozkaz dlugi/krotki, inicjatywa gry po 591 -> po 335, druzyny z obrona w 9 jedn. / oboz - gra atakuje przy x1.20, 326c C2)")
                  .Append(w.Sb.ToString()).Append(".");
                Log.Info(sb.ToString());
            }
            catch (Exception e) { Stumble(ref _s595, "Close595", e); }
        }

        /// <summary>Watek glowny (zmiana doby, przed ClearDay): linia "595 doba N" - sumy okien i porownanie odsieczy osad. Nie rzuca.</summary>
        private static void Day595(Settings s)
        {
            try
            {
                int nNew = Volatile.Read(ref _wNew);
                if (!s.ReliefWaitsWhenOutmatched && nNew + _wClosed + _watch.Count + _s595 == 0) return;
                var sb = new StringBuilder(1024);
                sb.Append(Tag).Append("595 doba ").Append(_day).Append(" (tylko log) | puszczeni dzis ").Append(nNew).Append(" (pominieci przez limit ").Append(Volatile.Read(ref _wSkip)).Append(")")
                  .Append(", pod obserwacja teraz ").Append(_watch.Count)
                  .Append(" | okna zamkniete ").Append(_wClosed).Append(": doszli na 9 jedn. ").Append(_wReach).Append(", zaatakowali oboz ").Append(_wAtk)
                  .Append(", zamiar ataku gry ").Append(_wIntent).Append(" (zamieniony na czekanie przez 592 ").Append(_wBlocked).Append(")")
                  .Append(", ponownie trzymani przez 592 ").Append(_wReHeld)
                  .Append(", odeszli ").Append(_wLeft);
                if (_wWhy.Count > 0)
                {
                    sb.Append(" (");
                    bool first = true;
                    foreach (var kv in _wWhy) { if (!first) sb.Append(", "); first = false; sb.Append(kv.Key).Append(" ").Append(kv.Value); }
                    sb.Append(")");
                }
                sb.Append(", osada padla ").Append(_wFell).Append(", oblezenie / najazd skonczone ").Append(_wLifted).Append(", partia znikla ").Append(_wGone)
                  .Append(", zastapione nowym puszczeniem ").Append(Volatile.Read(ref _wOver));
                // porownanie odsieczy: OB5 zebrana (/ wymagana) - na pierscieniu i blizej (do 1.1 x) - w 9 jedn. od wodza obozu (miara gry) - oboz
                var snap = _snap;
                if (snap != null)
                {
                    float rr = R9;
                    var list = new List<Site>();
                    foreach (var kv in snap.Sites) if (kv.Value != null && kv.Value.Siege && kv.Value.RP.Count > 0 && _wSt.Contains(kv.Key)) list.Add(kv.Value);
                    foreach (var kv in snap.Sites) if (kv.Value != null && kv.Value.Siege && kv.Value.RP.Count > 0 && !_wSt.Contains(kv.Key)) list.Add(kv.Value);
                    if (list.Count > 0) sb.Append(" | porownanie odsieczy (OB5 zebrana / wymagana; z obrona w polu; na pierscieniu i blizej; w ").Append(F0(rr)).Append(" jedn. jak gra; oboz):");
                    int shown = 0;
                    foreach (var site in list)
                    {
                        if (shown >= 8) break;
                        try
                        {
                            var se = site.St.SiegeEvent;
                            if (se == null || se.BesiegerCamp == null || se.BesiegerCamp.LeaderParty == null) continue;
                            Vec2 c = se.BesiegerCamp.LeaderParty.GetPosition2D;
                            float field = 0f, ring = 0f; int nr = 0;
                            for (int i = 0; i < site.RP.Count; i++)
                            {
                                field += site.RS[i];
                                if (site.RP[i] != null && site.RP[i].IsActive && site.RP[i].GetPosition2D.Distance(c) <= site.Ring * 1.1f) { ring += site.RS[i]; nr++; }
                            }
                            int n9;
                            float w9 = Walls595(site.St, c, rr, out n9);
                            float camp = Camp595(site.St, true);
                            sb.Append(shown == 0 ? " " : "; ").Append(site.St.Name).Append(": OB5 ").Append(BesiegedRelief.ReliefOnWay(se))
                              .Append(", w polu ").Append(F0(field)).Append(" (").Append(site.RP.Count).Append(")")
                              .Append(", na pierscieniu ").Append(F0(ring)).Append(" (").Append(nr).Append(")")
                              .Append(", w 9 jedn. ").Append(F0(w9)).Append(" (").Append(n9).Append(")")
                              .Append(", oboz ").Append(F0(camp)).Append(" (x").Append((camp > 0.01f ? w9 / camp : 0f).ToString("F2", Inv)).Append(" w 9 jedn.)");
                            shown++;
                        }
                        catch (Exception e) { Stumble(ref _s595, "Day595.site", e); }
                    }
                    if (list.Count > shown) sb.Append(" (+").Append(list.Count - shown).Append(" osad)");
                }
                sb.Append(" | potkniecia 595 ").Append(_s595).Append(".");
                Log.Info(sb.ToString());
            }
            catch (Exception e) { Stumble(ref _s595, "Day595", e); }
        }
    }
}
