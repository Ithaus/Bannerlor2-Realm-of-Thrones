using System;
using System.Collections.Generic;
using System.Globalization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 620 FLOTA AI (Jeff 17.11: "stoja na lodziach i tak stoja i nic nie robia ... jak plyne sam dalej to gonia mnie"; armia AI 979 ludzi na statkach przy
    /// Rambton). Wspolne sprawdzenia lad / morze dla 615d, 597, 596, 592, 600 i straznika 620. Klucz ArmySeaReach620 (wezwania i armie tylko z druzyn, ktore
    /// moga dojechac do wodza). Zasada Jeffa: AI te same kary co gracz - nic tu nie skraca przejscia, nie daje statkow, nie przenosi partii.
    /// Gra 1.4.8: IsCurrentlyAtSea zmienia sie dopiero na koncu przejscia (FinishNavigationTransitionInternal), wiec "w drodze na morze" = na morzu XOR
    /// w przejsciu (zaokretowanie: lad + przejscie; na morzu bez przejscia), plus tratwa.
    /// </summary>
    internal static class Sea620
    {
        internal static int DCall597, DEsc596, DWait592, DCap334;   // doba: wezwania 597 zakonczone, eskorty 596 bez oceny, 592 pominiete w przejsciu, 334c koniec z osady

        internal static bool ReachOn { get { var s = Settings.Current; return s != null && s.ArmySeaReach620; } }

        /// <summary>Wodz jest na morzu albo w trakcie zaokretowania (albo na tratwie) - druzyna ladowa bez statkow do niego nie dojdzie.</summary>
        internal static bool SeaBound(MobileParty l)
        {
            try { return l != null && (l.IsInRaftState || (l.IsCurrentlyAtSea != l.IsTransitionInProgress)); } catch { return false; }
        }

        internal static int Island(CampaignVec2 p)
        {
            try { var f = p.Face; return f.IsValid() ? f.FaceIslandIndex : -1; } catch { return -1; }
        }

        /// <summary>Czlonek / wezwany na ladzie bez zdolnosci zeglugi nie dojdzie do wodza: wodz na morzu albo zaokretowuje sie, albo wodz na ladzie innej wyspy.</summary>
        internal static bool Unreachable(MobileParty m, MobileParty l)
        {
            try
            {
                if (m == null || l == null || ReferenceEquals(m, l) || m.AttachedTo != null) return false;
                if (m.IsCurrentlyAtSea || m.IsTransitionInProgress || m.IsInRaftState) return false;   // czlonek sam na morzu - gra (Army.Tick) laczy go na morzu
                if (m.HasNavalNavigationCapability) return false;
                if (SeaBound(l)) return true;
                if (l.IsCurrentlyAtSea) return false;   // wodz wysiada na lad - czlonkowie na ladzie poczekaja
                int a = Island(m.Position), b = Island(l.Position);
                return a >= 0 && b >= 0 && a != b;
            }
            catch { return false; }
        }

        internal static string Nm(MobileParty mp)
        {
            try { return mp == null ? "-" : mp.Name != null ? mp.Name.ToString() : mp.StringId; } catch { return "?"; }
        }

        internal static string Nm(Settlement st)
        {
            try { return st == null ? "-" : st.Name != null ? st.Name.ToString() : st.StringId; } catch { return "?"; }
        }

        internal static string Nm(IFaction f)
        {
            try { return f == null ? "-" : f.Name != null ? f.Name.ToString() : f.StringId; } catch { return "?"; }
        }

        internal static string Nm(Hero h)
        {
            try { return h == null ? "-" : h.Name != null ? h.Name.ToString() : h.StringId; } catch { return "?"; }
        }

        // ------------------------------------------------------------ licznik anulowanych przejsc 334c (F3)
        private sealed class Cancel { internal int N; internal double LastH; }
        private static readonly Dictionary<MobileParty, Cancel> _cancel = new Dictionary<MobileParty, Cancel>();
        private static readonly object _lk = new object();
        internal static bool CapOn { get { var s = Settings.Current; return s != null && s.TransitionCancelCap620; } }
        internal const double CancelRunH = 72.0;   // anulowania dalej niz 72 h od poprzedniego - nowa seria

        /// <summary>334c anulowalo przejscie bez konca - licznik serii (watek glowny). Zwraca numer anulowania w serii.</summary>
        internal static int CountCancel(MobileParty mp)
        {
            double now = Now();
            lock (_lk)
            {
                Cancel c;
                if (!_cancel.TryGetValue(mp, out c)) { c = new Cancel(); _cancel[mp] = c; }
                if (now - c.LastH > CancelRunH) c.N = 0;
                c.N++;
                c.LastH = now;
                if (_cancel.Count > 2000) Prune(now);
                return c.N;
            }
        }

        /// <summary>Ile razy 334c anulowalo przejscie tej partii w biezacej serii (0 = brak).</summary>
        internal static int Cancels(MobileParty mp)
        {
            lock (_lk)
            {
                Cancel c;
                if (mp == null || !_cancel.TryGetValue(mp, out c)) return 0;
                return Now() - c.LastH > CancelRunH ? 0 : c.N;
            }
        }

        private static void Prune(double now)
        {
            var del = new List<MobileParty>();
            foreach (var kv in _cancel) if (now - kv.Value.LastH > CancelRunH || kv.Key == null || !kv.Key.IsActive) del.Add(kv.Key);
            foreach (var k in del) _cancel.Remove(k);
        }

        internal static double Now() { try { return CampaignTime.Now.ToHours; } catch { return 0.0; } }

        internal static void ResetSession() { lock (_lk) _cancel.Clear(); }
    }

    /// <summary>620 (F7): ostatnia decyzja naszego kodu dla partii (tylko ostatni wpis) - zrodlo pola "ostatnia decyzja" w zrzucie floty 620.
    /// Wolane z 615d, 597, 596, 592, 334c, 600 i 620. Bezpieczne watkowo (592 wola z watkow AI).</summary>
    internal static class FleetTrace
    {
        private struct E { internal double H; internal string Tag; internal string Text; }
        private static readonly Dictionary<MobileParty, E> _last = new Dictionary<MobileParty, E>();
        private static readonly object _lk = new object();

        internal static void Note(MobileParty mp, string tag, string text)
        {
            if (mp == null) return;
            try
            {
                double h = Sea620.Now();
                lock (_lk)
                {
                    _last[mp] = new E { H = h, Tag = tag, Text = text };
                    if (_last.Count > 4000) Prune(h);
                }
            }
            catch { }
        }

        internal static string Get(MobileParty mp)
        {
            if (mp == null) return "-";
            lock (_lk)
            {
                E e;
                if (!_last.TryGetValue(mp, out e)) return "-";
                double age = Sea620.Now() - e.H;
                return e.Tag + " " + age.ToString("0", CultureInfo.InvariantCulture) + " h temu: " + e.Text;
            }
        }

        private static void Prune(double now)
        {
            var del = new List<MobileParty>();
            foreach (var kv in _last) if (kv.Key == null || !kv.Key.IsActive || now - kv.Value.H > 24.0 * 30.0) del.Add(kv.Key);
            foreach (var k in del) _last.Remove(k);
        }

        internal static void ResetSession() { lock (_lk) _last.Clear(); }
    }

    /// <summary>
    /// 620 (F5) STRAZNIK FLOTY - armia AI, ktorej wodz stoi na morzu albo w przejsciu i nie rusza sie (klucz FleetStall620, domyslnie wl.).
    /// Wykrycie (co godzine, watek glowny): wodz armii AI (nie armia gracza) na morzu / w przejsciu / na tratwie, bez bitwy, oblezenia i osady, przesunal sie
    /// mniej niz 2 jedn. od punktu, w ktorym stanal. Kroki (kazdy raz na postoj, wszystko drogami gry):
    ///  1. po 12 h: zwolnienie czlonkow, ktorzy nie dojda (lad bez statkow przy wodzu na morzu, inna wyspa) - MobileParty.Army = null (droga gry);
    ///     gra liczy wtedy sile armii od nowa i sama przestaje czekac.
    ///  2. po 24 h: wodz na morzu (bez przejscia) bez celu oblezenia (340 trzyma cel Wysp) - plynie do najblizszego portu swojej frakcji
    ///     (SetMoveGoToSettlement z NavigationType.Naval) - zwykle ladowanie gry.
    ///  3. po 72 h x skala roku (MaximumWaitTime gry, skala jak 600): rozwiazanie armii jak przy bezczynnosci (DisbandArmyAction.ApplyByInactivity) - ta sama
    ///     regula co dla armii gracza.
    /// Linie: "Straznik floty (620): ..." przy kazdym kroku (do 30 na dobe) i doba w zrzucie floty.
    /// </summary>
    internal static class FleetStall620
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private const string Tag = "Straznik floty (620): ";
        private const float MoveEps = 2f;
        private const double ReleaseH = 12.0, PortH = 24.0, DisbandBaseH = 72.0;
        private const int MaxLinesDay = 30;

        private sealed class St { internal Vec2 P; internal double SinceH; internal int Step; }
        private static readonly Dictionary<Army, St> _st = new Dictionary<Army, St>();
        private static Campaign _camp;
        private static int _day = -1, _lines;
        internal static int DReleased, DPort, DDisband, DStalled;

        internal static bool On { get { var s = Settings.Current; return s != null && s.FleetStall620; } }

        /// <summary>Godziny postoju armii na morzu (-1 = nie stoi / nie sledzona).</summary>
        internal static double StallHours(Army a)
        {
            St s;
            if (a == null || !_st.TryGetValue(a, out s)) return -1.0;
            return Sea620.Now() - s.SinceH;
        }

        private static void Say(string msg)
        {
            int d = (int)CampaignTime.Now.ToDays;
            if (d != _day) { _day = d; _lines = 0; }
            if (_lines++ < MaxLinesDay) Log.Info(Tag + "dzien " + d + " | " + msg);
        }

        internal static void Hourly()
        {
            if (!ReferenceEquals(_camp, Campaign.Current)) { _camp = Campaign.Current; _st.Clear(); }
            if (!On) { if (_st.Count > 0) _st.Clear(); return; }
            double now = Sea620.Now();
            var seen = new HashSet<Army>();
            var main = MobileParty.MainParty;
            var kingdoms = new List<Kingdom>(Kingdom.All);
            foreach (var k in kingdoms)
            {
                if (k == null || k.IsEliminated || k.Armies == null) continue;
                var arms = new List<Army>(k.Armies);
                foreach (var a in arms)
                {
                    try { One(a, now, main, seen); }
                    catch (Exception e) { Log.Error("FleetStall620.One", e); }
                }
            }
            if (_st.Count > seen.Count)
            {
                var del = new List<Army>();
                foreach (var kv in _st) if (!seen.Contains(kv.Key)) del.Add(kv.Key);
                foreach (var a in del) _st.Remove(a);
            }
        }

        private static void One(Army a, double now, MobileParty main, HashSet<Army> seen)
        {
            var lp = a != null ? a.LeaderParty : null;
            if (lp == null || !lp.IsActive || lp.IsMainParty || (main != null && ReferenceEquals(main.Army, a))) return;
            bool sea = lp.IsCurrentlyAtSea || lp.IsTransitionInProgress || lp.IsInRaftState;
            if (!sea || lp.MapEvent != null || lp.SiegeEvent != null || lp.BesiegedSettlement != null || lp.CurrentSettlement != null) return;
            seen.Add(a);
            Vec2 pos = lp.GetPosition2D;
            St s;
            if (!_st.TryGetValue(a, out s)) { _st[a] = new St { P = pos, SinceH = now }; return; }
            if (pos.Distance(s.P) > MoveEps) { s.P = pos; s.SinceH = now; s.Step = 0; return; }
            double h = now - s.SinceH;
            if (h >= ReleaseH && s.Step < 1)
            {
                s.Step = 1;
                DStalled++;
                int n = 0;
                var names = new List<string>();
                var mem = new List<MobileParty>(a.Parties);
                foreach (var p in mem)
                {
                    if (p == null || ReferenceEquals(p, lp) || !Sea620.Unreachable(p, lp)) continue;
                    try
                    {
                        p.Army = null;
                        if (p.Army == null) { n++; if (names.Count < 6) names.Add(Sea620.Nm(p)); FleetTrace.Note(p, "620", "zwolniony z armii " + Sea620.Nm(lp) + " (nie dojdzie do wodza na morzu)"); }
                    }
                    catch (Exception e) { Log.Error("FleetStall620.Release", e); }
                }
                DReleased += n;
                FleetTrace.Note(lp, "620", "postoj " + h.ToString("0", Inv) + " h, zwolnieni " + n);
                Say("armia " + Sea620.Nm(lp) + " (" + Sea620.Nm(lp.MapFaction) + ") stoi na morzu " + h.ToString("0", Inv) + " h"
                    + (lp.IsTransitionInProgress ? " (w przejsciu)" : "") + " | zwolnieni czlonkowie bez drogi: " + n + (names.Count > 0 ? " (" + string.Join(", ", names) + ")" : "")
                    + " | druzyn teraz " + a.Parties.Count + ".");
            }
            if (h >= PortH && s.Step < 2 && lp.IsCurrentlyAtSea && !lp.IsTransitionInProgress && !lp.IsInRaftState && lp.DefaultBehavior != AiBehavior.BesiegeSettlement)
            {
                s.Step = 2;
                Settlement port = NearestPort(lp, pos);
                if (port != null)
                {
                    try
                    {
                        lp.SetMoveGoToSettlement(port, MobileParty.NavigationType.Naval, true);
                        DPort++;
                        FleetTrace.Note(lp, "620", "do portu " + Sea620.Nm(port));
                        Say("armia " + Sea620.Nm(lp) + " stoi na morzu " + h.ToString("0", Inv) + " h (" + lp.DefaultBehavior + ", cel " + Sea620.Nm(lp.TargetSettlement)
                            + ") -> plynie do portu " + Sea620.Nm(port) + " (" + pos.Distance(port.GetPosition2D).ToString("0", Inv) + " jedn.).");
                    }
                    catch (Exception e) { Log.Error("FleetStall620.Port", e); }
                }
                else Say("armia " + Sea620.Nm(lp) + " stoi na morzu " + h.ToString("0", Inv) + " h - brak portu swojej frakcji.");
            }
            double lim = DisbandBaseH * ArmyInactivity600.Scale();
            if (h >= lim && s.Step < 3)
            {
                s.Step = 3;
                DDisband++;
                FleetTrace.Note(lp, "620", "armia rozwiazana po " + h.ToString("0", Inv) + " h postoju na morzu");
                Say("armia " + Sea620.Nm(lp) + " stoi na morzu " + h.ToString("0", Inv) + " h (limit " + lim.ToString("0", Inv) + " h) -> rozwiazana jak przy bezczynnosci.");
                _st.Remove(a);
                DisbandArmyAction.ApplyByInactivity(a);
            }
        }

        private static Settlement NearestPort(MobileParty lp, Vec2 pos)
        {
            Settlement best = null; float bd = float.MaxValue;
            var f = lp.MapFaction;
            if (f == null) return null;
            foreach (var st in Settlement.All)
            {
                if (st == null || !st.IsFortification || !st.HasPort || st.MapFaction != f || st.IsUnderSiege) continue;
                float d = pos.DistanceSquared(st.GetPosition2D);
                if (d < bd) { bd = d; best = st; }
            }
            return best;
        }
    }
}
