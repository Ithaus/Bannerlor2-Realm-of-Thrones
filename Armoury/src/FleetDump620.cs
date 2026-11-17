using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 620 ZRZUT FLOTY (diagnoza: armia AI 979 ludzi stoi na statkach przy Rambton, potem goni gracza na morzu). Tylko odczyt stanu gry.
    /// Klucz FleetDump620 (linia doby, domyslnie wl.). Plik flagi Documents\Mount and Blade II Bannerlord\CrashScribe\armoury-flota620.flag - zrzut co godzine
    /// (sprawdzenie pliku najwyzej raz na godzine), do 300 linii partii + wszyscy utknieci ponad 48 h z pelna lista czlonkow; bez flagi - raz na dobe, do 40 linii.
    /// Kto: aktywne partie (nie gracz) na morzu / w przejsciu / na tratwie; wodz armii, gdy ktorys czlonek jest na morzu / w przejsciu. Bandyci i karawany -
    /// tylko w liczbach (szczegoly pod flaga).
    /// Stan (co godzine, nie zapisywany - "od wczytania"): podpis (morze, przejscie, DefaultBehavior, cel, pozycja co 1 jedn.) i godzina jego zmiany; liczba
    /// rozpoczetych przejsc (zmiana NavigationTransitionStartTime).
    /// Linie: "Flota (620): dzien D godz H | ..." (naglowek) i "Flota (620): ..." (partie).
    /// </summary>
    internal static class FleetDump620
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private const string Tag = "Flota (620): ";
        internal const string FlagName = "armoury-flota620.flag";
        private const int DailyLines = 40, FlagLines = 300;
        private const double StuckH = 24.0, StuckFullH = 48.0;

        private sealed class St { internal string Sig; internal double SinceH; internal double TransStart = -1; internal int Starts; internal double SeenH; }
        private static readonly Dictionary<string, St> _st = new Dictionary<string, St>();
        private static Campaign _camp;
        private static double _loadH = -1;
        private static bool _flag;
        private static double _flagCheckedH = -1e9;
        private static int _errors;

        internal static bool On { get { var s = Settings.Current; return s != null && s.FleetDump620; } }

        private static string FlagPath()
        {
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            return Path.Combine(Path.Combine(Path.Combine(docs, "Mount and Blade II Bannerlord"), "CrashScribe"), FlagName);
        }

        private static void Stumble(string where, Exception e)
        {
            _errors++;
            if (_errors <= 5 || _errors % 100 == 0) Log.Error("FleetDump620." + where + " (potkniecie " + _errors + ")", e);
        }

        private static bool Watched(MobileParty mp)
        {
            return mp != null && mp.IsActive && !mp.IsMainParty && (mp.IsCurrentlyAtSea || mp.IsTransitionInProgress || mp.IsInRaftState);
        }

        /// <summary>HourlyTick (watek glowny): stan partii na morzu; pod flaga - zrzut. Nie rzuca.</summary>
        internal static void Hourly()
        {
            try
            {
                if (!ReferenceEquals(_camp, Campaign.Current)) { _camp = Campaign.Current; _st.Clear(); _loadH = Sea620.Now(); FleetTrace.ResetSession(); Sea620.ResetSession(); }
                double now = Sea620.Now();
                if (now - _flagCheckedH >= 1.0)
                {
                    _flagCheckedH = now;
                    try { _flag = File.Exists(FlagPath()); } catch { _flag = false; }
                }
                if (!On && !_flag) { if (_st.Count > 0) _st.Clear(); return; }
                Track(now);
                if (_flag) Dump(true);
            }
            catch (Exception e) { Stumble("Hourly", e); }
        }

        /// <summary>Takt doby: linia naglowka i do 40 linii (bez flagi; pod flaga zrzut idzie co godzine). Nie rzuca.</summary>
        internal static void Daily()
        {
            try
            {
                if (!On || _flag) { ClearDay(); return; }
                Dump(false);
            }
            catch (Exception e) { Stumble("Daily", e); }
            ClearDay();
        }

        private static void ClearDay()
        {
            Sea620.DCall597 = Sea620.DEsc596 = Sea620.DWait592 = Sea620.DCap334 = 0;
            FleetStall620.DReleased = FleetStall620.DPort = FleetStall620.DDisband = FleetStall620.DStalled = 0;
        }

        private static string Sig(MobileParty mp)
        {
            string tgt = mp.TargetSettlement != null ? mp.TargetSettlement.StringId : mp.TargetParty != null ? mp.TargetParty.StringId : "-";
            Vec2 p = mp.GetPosition2D;
            return (mp.IsCurrentlyAtSea ? "M" : "L") + (mp.IsTransitionInProgress ? "T" : "-") + (int)mp.DefaultBehavior + ":" + tgt + ":" + (int)Math.Round(p.x) + "," + (int)Math.Round(p.y);
        }

        private static void Track(double now)
        {
            foreach (var mp in MobileParty.All)
            {
                try
                {
                    if (!Watched(mp)) continue;
                    string id = mp.StringId;
                    St s;
                    string sig = Sig(mp);
                    if (!_st.TryGetValue(id, out s)) { s = new St { Sig = sig, SinceH = now }; _st[id] = s; }
                    else if (s.Sig != sig) { s.Sig = sig; s.SinceH = now; }
                    s.SeenH = now;
                    if (mp.IsTransitionInProgress)
                    {
                        double ts = mp.NavigationTransitionStartTime.ToHours;
                        if (Math.Abs(ts - s.TransStart) > 1e-3) { s.TransStart = ts; s.Starts++; }
                    }
                }
                catch (Exception e) { Stumble("Track", e); }
            }
            if (_st.Count > 0)
            {
                List<string> del = null;
                foreach (var kv in _st) if (now - kv.Value.SeenH > 1.5) { if (del == null) del = new List<string>(); del.Add(kv.Key); }
                if (del != null) foreach (var k in del) _st.Remove(k);
            }
        }

        private static double Age(MobileParty mp, double now)
        {
            St s;
            return mp != null && _st.TryGetValue(mp.StringId, out s) ? now - s.SinceH : -1.0;
        }

        private static bool Minor(MobileParty mp) { return mp.IsBandit || mp.IsCaravan || mp.IsVillager || mp.IsMilitia; }

        private static void Dump(bool flag)
        {
            double now = Sea620.Now();
            if (!flag) Track(now);
            var main = MobileParty.MainParty;
            var list = new List<MobileParty>();
            var leaders = new HashSet<MobileParty>();
            int nSea = 0, nArmy = 0, nLord = 0, nOther = 0, nTrans = 0, nStuck = 0;
            double longest = -1; MobileParty longestP = null;
            foreach (var mp in MobileParty.All)
            {
                try
                {
                    if (mp == null || !mp.IsActive || mp.IsMainParty) continue;
                    bool w = Watched(mp);
                    if (w)
                    {
                        if (mp.IsTransitionInProgress) nTrans++;
                        if (mp.IsCurrentlyAtSea)
                        {
                            nSea++;
                            if (mp.Army != null && ReferenceEquals(mp.Army.LeaderParty, mp)) nArmy++;
                            else if (mp.IsLordParty) nLord++;
                            else nOther++;
                        }
                        double age = Age(mp, now);
                        if (age > StuckH) nStuck++;
                        if (age > longest) { longest = age; longestP = mp; }
                    }
                    var a = mp.Army;
                    if (a != null && a.LeaderParty != null)
                    {
                        if (w || (a.LeaderParty.IsActive && Watched(a.LeaderParty))) leaders.Add(a.LeaderParty);
                        if (!ReferenceEquals(a.LeaderParty, mp)) continue;   // czlonkowie armii - pod wodzem
                    }
                    if (!w) continue;
                    if (!flag && Minor(mp)) continue;
                    list.Add(mp);
                }
                catch (Exception e) { Stumble("Dump.scan", e); }
            }
            foreach (var l in leaders) if (!list.Contains(l) && !l.IsMainParty) list.Add(l);
            list.Sort(delegate (MobileParty x, MobileParty y)
            {
                int px = x.Army != null ? 0 : x.IsLordParty ? 1 : 2, py = y.Army != null ? 0 : y.IsLordParty ? 1 : 2;
                if (px != py) return px.CompareTo(py);
                return Age(y, now).CompareTo(Age(x, now));
            });

            int day = (int)CampaignTime.Now.ToDays;
            int hour = (int)Math.Floor(now - Math.Floor(now / CampaignTime.HoursInDay) * CampaignTime.HoursInDay);
            var s0 = Settings.Current;
            Log.Info(Tag + "dzien " + day + " godz " + hour + " | na morzu " + nSea + " (armie " + nArmy + ", lordowie " + nLord + ", inni " + nOther + ") | w przejsciu " + nTrans
                     + " | utknieci >" + StuckH.ToString("0", Inv) + "h " + nStuck + " | najdluzej " + (longestP != null ? longest.ToString("0", Inv) + " h (" + Sea620.Nm(longestP) + ")" : "-")
                     + " | stan od wczytania " + (_loadH >= 0 ? (now - _loadH).ToString("0", Inv) + " h" : "-") + " | flaga " + (flag ? "TAK" : "NIE")
                     + " | klucze: ArmySeaReach620 " + YN(s0 != null && s0.ArmySeaReach620) + ", TransitionCancelCap620 " + YN(s0 != null && s0.TransitionCancelCap620)
                     + ", ArmyWaitIdle620 " + YN(s0 != null && s0.ArmyWaitIdle620) + ", FleetStall620 " + YN(s0 != null && s0.FleetStall620)
                     + " | " + (flag ? "od doby" : "doba") + ": wezwania 597 zakonczone (wodz na morzu) " + Sea620.DCall597 + ", eskorty 596 bez oceny " + Sea620.DEsc596
                     + ", 592 pominiete w przejsciu " + Sea620.DWait592 + ", 334c koniec z osady " + Sea620.DCap334
                     + " | straznik 620: postoje " + FleetStall620.DStalled + ", zwolnieni " + FleetStall620.DReleased + ", do portu " + FleetStall620.DPort + ", rozwiazane " + FleetStall620.DDisband + ".");
            int cap = flag ? FlagLines : DailyLines, n = 0;
            foreach (var mp in list)
            {
                if (n >= cap) break;
                try { Log.Info(Tag + Line(mp, now, main, flag && Age(mp, now) > StuckFullH)); n++; }
                catch (Exception e) { Stumble("Dump.line", e); }
            }
            if (list.Count > n) Log.Info(Tag + "... i " + (list.Count - n) + " innych (limit " + cap + ").");
            if (flag)
            {
                // autotest: kazdy utkniety ponad 48 h poza limitem - z pelna lista czlonkow
                for (int j = n; j < list.Count; j++)
                {
                    var mp = list[j];
                    if (Age(mp, now) > StuckFullH)
                        try { Log.Info(Tag + "UTKNIETY " + Line(mp, now, main, true)); } catch (Exception e) { Stumble("Dump.stuck", e); }
                }
            }
        }

        private static string YN(bool b) { return b ? "TAK" : "NIE"; }
        private static string F0(float v) { return v.ToString("0", Inv); }
        private static string F1(double v) { return v.ToString("0.0", Inv); }
        private static string V(CampaignVec2 v) { try { return v.IsValid() ? "(" + F0(v.X) + "," + F0(v.Y) + ")" : "Invalid"; } catch { return "?"; } }

        private static string Line(MobileParty mp, double now, MobileParty main, bool allMembers)
        {
            var sb = new StringBuilder(900);
            var h = mp.LeaderHero;
            var fac = mp.MapFaction;
            // kto
            sb.Append(Sea620.Nm(mp)).Append(" [").Append(mp.StringId).Append("] wodz ").Append(Sea620.Nm(h)).Append(", rod ").Append(Sea620.Nm(mp.ActualClan))
              .Append(", krolestwo ").Append(Sea620.Nm(mp.ActualClan != null ? mp.ActualClan.Kingdom : null));
            bool hostile = false;
            try { hostile = fac != null && main != null && main.MapFaction != null && fac.IsAtWarWith(main.MapFaction); } catch { }
            sb.Append(" | wrog gracza ").Append(YN(hostile));
            if (main != null) sb.Append(", do gracza ").Append(F0(mp.GetPosition2D.Distance(main.GetPosition2D))).Append(" (gracz na morzu ").Append(YN(main.IsCurrentlyAtSea)).Append(")");
            // sila
            int healthy = 0, wounded = 0;
            try { healthy = mp.MemberRoster.TotalHealthyCount; wounded = mp.MemberRoster.TotalWounded; } catch { }
            sb.Append(" | ludzie ").Append(healthy).Append("/").Append(wounded).Append(" ran., sila ").Append(F0(mp.Party.EstimatedStrength));
            int ships = 0; float hp = 0f, hpMax = 0f;
            try { var sh = mp.Ships; if (sh != null) { ships = sh.Count; foreach (var x in sh) if (x != null) { hp += x.HitPoints; hpMax += x.MaxHitPoints; } } } catch { }
            bool nav = false, land = true;
            try { nav = mp.HasNavalNavigationCapability; land = mp.HasLandNavigationCapability; } catch { }
            sb.Append(" | statki ").Append(ships).Append(" kadlub ").Append(F0(hp)).Append("/").Append(F0(hpMax)).Append(", zegluga ").Append(YN(nav)).Append(", lad ").Append(YN(land));
            // gdzie
            Vec2 p = mp.GetPosition2D;
            sb.Append(" | poz (").Append(F0(p.x)).Append(",").Append(F0(p.y)).Append(") wyspa ").Append(Sea620.Island(mp.Position));
            Settlement near = null; float nd = float.MaxValue;
            foreach (var st in Settlement.All)
            {
                if (st == null || (!st.IsFortification && !st.IsVillage)) continue;
                float d = p.DistanceSquared(st.GetPosition2D);
                if (d < nd) { nd = d; near = st; }
            }
            if (near != null) sb.Append(", najblizej ").Append(Sea620.Nm(near)).Append(" ").Append(F0((float)Math.Sqrt(nd))).Append(" jedn. (port ").Append(YN(near.HasPort)).Append(")");
            sb.Append(", w osadzie ").Append(Sea620.Nm(mp.CurrentSettlement));
            // morze
            sb.Append(" | morze ").Append(YN(mp.IsCurrentlyAtSea)).Append(", przejscie ").Append(YN(mp.IsTransitionInProgress));
            if (mp.IsTransitionInProgress)
            {
                double ts = mp.NavigationTransitionStartTime.ToHours, dur = mp.NavigationTransitionDuration.ToHours;
                sb.Append(" (start ").Append(F1(ts)).Append(" h, trwa ").Append(F1(dur)).Append(" h, minelo ").Append(F1(now - ts)).Append(" h, koniec ").Append(V(mp.EndPositionForNavigationTransition)).Append(")");
            }
            sb.Append(", wyjscie z portu nast. klatka ").Append(YN(mp.StartTransitionNextFrameToExitFromPort)).Append(", tratwa ").Append(YN(mp.IsInRaftState));
            try
            {
                var an = mp.Anchor;
                if (an != null) sb.Append(", kotwica ").Append(V(an.Position)).Append(" cel ").Append(V(an.TargetPosition))
                                  .Append(an.ArrivalTime != CampaignTime.Zero ? " przybycie " + F1(an.ArrivalTime.ToHours - now) + " h" : "");
            }
            catch { }
            // AI
            sb.Append(" | AI ").Append(mp.DefaultBehavior).Append("/").Append(mp.ShortTermBehavior).Append(", nawigacja ").Append(mp.DesiredAiNavigationType)
              .Append(", do portu ").Append(YN(mp.IsTargetingPort)).Append(", cel osada ").Append(Sea620.Nm(mp.TargetSettlement)).Append(", cel partia ").Append(Sea620.Nm(mp.TargetParty))
              .Append(", cel punkt ").Append(V(mp.TargetPosition)).Append(", ruch do ").Append(V(mp.MoveTargetPoint))
              .Append(", krotki cel ").Append(Sea620.Nm(mp.ShortTermTargetParty)).Append("/").Append(Sea620.Nm(mp.ShortTermTargetSettlement));
            try { var ai = mp.Ai; if (ai != null) sb.Append(", bez nowych decyzji ").Append(YN(ai.DoNotMakeNewDecisions)).Append(", AI wyl. ").Append(YN(ai.IsDisabled)); } catch { }
            // armia
            var a = mp.Army;
            if (a != null)
            {
                sb.Append(" | ARMIA wodz ").Append(Sea620.Nm(a.LeaderParty)).Append(", typ ").Append(a.ArmyType);
                string obj = "-";
                try { var o = a.AiBehaviorObject; if (o is Settlement) obj = Sea620.Nm((Settlement)o); else if (o is MobileParty) obj = Sea620.Nm((MobileParty)o); else if (o != null) obj = o.ToString(); } catch { }
                sb.Append(", cel ").Append(obj).Append(", spojnosc ").Append(F0(a.Cohesion));
                bool wait = false; try { wait = a.IsWaitingForArmyMembers(); } catch { }
                float g = ArmyInactivity600.GatherStart(a);
                sb.Append(", czeka na czlonkow ").Append(YN(wait)).Append(", zbiorka ").Append(g < 0f ? "?" : g == 0f ? "0 (nie ruszyla)" : F1(now - g) + " h temu");
                sb.Append(", bezczynnosc 600 nasza ").Append(F1(ArmyInactivity600.OurHours(a))).Append(" h / gra ").Append(ArmyInactivity600.GameCounter(a));
                double stall = FleetStall620.StallHours(a);
                if (stall >= 0) sb.Append(", postoj 620 ").Append(F0((float)stall)).Append(" h");
                int bad = 0, i = 0, lim = allMembers ? int.MaxValue : 8;
                var lp = a.LeaderParty;
                sb.Append(", czlonkowie ").Append(a.Parties.Count).Append(": ");
                foreach (var m in a.Parties)
                {
                    if (m == null || ReferenceEquals(m, lp)) continue;
                    bool un = Sea620.Unreachable(m, lp);
                    if (un) bad++;
                    if (i++ < lim)
                    {
                        int ms = 0; try { ms = m.Ships != null ? m.Ships.Count : 0; } catch { }
                        bool mn = false; try { mn = m.HasNavalNavigationCapability; } catch { }
                        sb.Append(Sea620.Nm(m)).Append("[").Append(m.IsCurrentlyAtSea ? "morze" : "lad").Append("/").Append(m.IsTransitionInProgress ? "przejscie" : "-")
                          .Append("/st ").Append(ms).Append("/zegl ").Append(YN(mn)).Append("/").Append(m.AttachedTo != null ? "doczepiony" : "luzem")
                          .Append("/").Append(lp != null ? F0(m.GetPosition2D.Distance(lp.GetPosition2D)) : "?").Append(un ? "/NIE DOJDZIE" : "").Append("] ");
                    }
                }
                if (i > lim) sb.Append("+").Append(i - lim).Append(" ");
                sb.Append("| nie dojda ").Append(bad);
            }
            // zapasy
            float food = 0f; try { food = mp.GetNumDaysForFoodToLast(); } catch { }
            sb.Append(" | jedzenie ").Append(F0(food)).Append(" dob, morale ").Append(F0(mp.Morale));
            // wiek stanu
            St s;
            if (_st.TryGetValue(mp.StringId, out s)) sb.Append(" | stan bez zmian ").Append(F0((float)(now - s.SinceH))).Append(" h (od wczytania), przejsc rozpoczetych ").Append(s.Starts);
            else sb.Append(" | stan bez zmian - (na ladzie)");
            sb.Append(", anulowan 334c ").Append(Sea620.Cancels(mp));
            sb.Append(" | ostatnia decyzja ").Append(FleetTrace.Get(mp));
            return sb.ToString();
        }
    }
}
