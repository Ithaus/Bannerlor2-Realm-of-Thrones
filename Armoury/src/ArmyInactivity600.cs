using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace Armoury
{
    /// <summary>
    /// 600 BEZCZYNNOSC ARMII NA DLUGI ROK (Jeff 16.11: "Armie aby szybko sie nie rozpadaly ..." -> "wydluz armie, niech sie nie rozpadaja z bezczynnosci").
    /// Klucz ArmyInactivityLongYear.
    /// Dowod: logi Jeffa 15-16.11 - linie "Spojnosc armii (AC wiek)": Inactivity to prawie wszystkie rozpady (np. sesja 16.11 03:16 - 39 z 41, srednio 19 dob),
    /// a 19:17 dzien 109407 "rozwiazane dzis 1 (Inactivity 1)".
    /// Gra 1.4.8 (Army.cs :440-476 CheckInactivity, wolane co godzine z Army.HourlyTick -> CheckArmyDispersion, tylko armie AI - armia gracza wychodzi
    /// wczesniej): gdy armia nie czeka na czlonkow - +1 za godzine wodza z DefaultBehavior Hold / PatrolAroundPoint / GoToSettlement do osady nie-wrogiej,
    /// -2 przy Assault / Raid / Besiege / DefendSettlement, -1 przy ShortTermBehavior EngageParty; clamp 0..InactivityThreshold (= 24 x 2 = 48 h);
    /// >= 48 -> DisbandArmyAction.ApplyByInactivity. Spojnosc mamy x 84 / rok (ArmyCohesionYear), a prog bezczynnosci zostal 48 h; do tego nasze celowe
    /// postoje (sen nocny, dzien odpoczynku, zostaje w twierdzy 591) gra liczyla jako bezczynnosc.
    /// Zmiana (prefiks prywatnej Army.CheckInactivity, kotwica dokladnie 1 metoda bez parametrow; brak - nic nie zmieniamy, log BRAK):
    ///  (1) prog x 364 / 84 wedlug dlugosci roku (PregnancyYear.YearFactor, jak ArmyCohesionYear; rok <= 84 dob - x1): 48 h -> 208 h (8.7 doby);
    ///  (2) godzina, ktora gra liczy jako +1, nie dodaje nic, gdy wodz stoi z NASZEGO celowego powodu:
    ///      - sen / oboz nocny / sen dlugu / alarm nocy / osada w godzinach obozu (NightRest.NightHolds - _bedPos, _debtSleep, _alarmed, _townHold, _camping;
    ///        to te zbiory, ktore NightRest, NightMarch i HoldSleepers ustawiaja razem z SetMoveModeHold);
    ///      - dzien odpoczynku armii (ArmyRestDay.Resting);
    ///      - ucieczka (MobileParty.IsFleeing - gra, 590, 591, 592 bok);
    ///      - zostaje w przyjaznej twierdzy po ucieczce 591, bo wrog z pamieci grozi (RoadSight591.StaysInFort);
    ///      - zaopatrzenie: wodz w osadzie nie-wrogiej albo jedzie do niej (GoToSettlement) i armia potrzebuje: jedzenia (wodz albo doczepiona druzyna na
    ///        < 5 dob), leczenia (ranni >= 20% ludzi armii, osada miasto / zamek) albo rekrutow (wodz < 75% limitu druzyny); najwyzej 48 h pominietych
    ///        na pobyt w jednej osadzie (recenzja 600: lacznie, noc i inne powody nie zeruja; zeruje wyjscie, inna osada albo akcja) - potem gra liczy dalej;
    ///      - bezpiecznik (recenzja 600): wszystkie pominiete godziny od ostatniej akcji (walka, oblezenie, rabunek, obrona) najwyzej 2 x prog (416 h),
    ///        potem kazda bezczynna godzina liczy sie jak w grze - armia bez celu zawsze sie kiedys rozpadnie;
    ///      Rabunek z nocnym postojem 577/578 (DefaultBehavior RaidSettlement), czekanie odsieczy 592 (DefendSettlement) i walka - gra sama liczy -2 / -1;
    ///      zbiorki (342 / OB5 / 326c) - gra pomija cala godzine (IsWaitingForArmyMembers).
    ///  (3) walka, oblezenie, rabunek, obrona - jak gra.
    /// Licznik: wlasny zmiennoprzecinkowy per armia w godzinach (startuje z gry: _inactivityCounter x skala; gdy ktos zmienil licznik gry - np. ArmyRestDay
    /// przywraca, wczytanie zapisu - zaczynamy od nowa od wartosci gry), zapis z powrotem _inactivityCounter = floor(nasz / skala) - trwa przez zapis gry bez
    /// nowego SyncData (strata ulamka < 1 h gry x skala przy wczytaniu); rozpad tylko gdy nasz >= 48 x skala. Klucz wylaczony albo wyjatek - metoda gry.
    /// Tylko watek glowny (Army.HourlyTick). Linie: "Bezczynnosc armii (600): start sesji ..." i "Bezczynnosc armii (600): dzien N ...".
    /// </summary>
    internal static class ArmyInactivity600
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private const string Tag = "Bezczynnosc armii (600): ";
        private const float FoodDays = 5f;        // jedzenie na mniej niz tyle dob - wodz jedzie / stoi po zywnosc
        private const float WoundShare = 0.2f;    // ranni >= 20% ludzi armii - leczenie w twierdzy
        private const float RecruitShare = 0.75f; // wodz ponizej 75% limitu druzyny - zaciag
        private const double SupplyCapH = 48.0;   // zaopatrzenie pomijane najwyzej tyle godzin na pobyt w jednej osadzie (recenzja 600: lacznie, noc nie zeruje)
        private const double SkipCapX = 2.0;      // bezpiecznik (recenzja 600): wszystkie pominiete godziny od ostatniej akcji najwyzej 2 x prog, potem jak gra

        // V - nasz licznik (h); Wrote - co zapisalismy do gry; SupplySt / SupplyRun - osada pobytu po zaopatrzenie i pominiete w niej godziny (lacznie);
        // SkipRun - wszystkie pominiete godziny od ostatniej akcji (walka, oblezenie, rabunek, obrona)
        private sealed class Rec { internal double V; internal int Wrote = -1; internal Settlement SupplySt; internal double SupplyRun; internal double SkipRun; internal double WaitSinceH = -1.0; internal TaleWorlds.Library.Vec2 LastPos; internal bool HasPos; }

        private static readonly string[] WhyName = { "sen / oboz nocny", "dzien odpoczynku", "ucieczka", "zostaje w twierdzy (591)", "jedzenie", "leczenie", "rekruci" };
        private const int WNight = 0, WRest = 1, WFlee = 2, WFort = 3, WFood = 4, WHeal = 5, WRecruit = 6;

        private static readonly Dictionary<Army, Rec> _rec = new Dictionary<Army, Rec>();
        private static readonly int[] _dSkip = new int[7];
        private static int _dIdle, _dCalls, _dDisband, _dSupplyCap, _dSkipCap, _errors;
        private static AccessTools.FieldRef<Army, int> _ctr;
        private static Harmony _h;
        private static bool _tried;
        private static string _hook = "nie wpieta";

        internal static bool On { get { var s = Settings.Current; return s != null && s.ArmyInactivityLongYear; } }

        /// <summary>Mnoznik progu: rok / 84 (przy roku <= 84 dob - 1).</summary>
        internal static double Scale()
        {
            double f = PregnancyYear.YearFactor();
            return f > 0.0 && f < 1.0 ? 1.0 / f : 1.0;
        }

        private static float GameThreshold() { return (float)CampaignTime.HoursInDay * 2f; }   // jak Army.InactivityThreshold

        private static void Stumble(string where, Exception e)
        {
            _errors++;
            if (_errors <= 5 || _errors % 100 == 0) Log.Error("ArmyInactivity600." + where + " (potkniecie " + _errors + ")", e);
        }

        /// <summary>Prefiks Army.CheckInactivity: false = godzina policzona przez nas (metoda gry pominieta); true = metoda gry.</summary>
        public static bool CheckPrefix(Army __instance)
        {
            if (_ctr == null || !On || __instance == null) return true;
            bool handled = false;
            try { handled = Run(__instance); }
            catch (Exception e) { Stumble("Run", e); return true; }
            return !handled;
        }

        private static bool Run(Army a)
        {
            var lead = a.LeaderParty;
            if (lead == null) return false;
            double scale = Scale();
            float thr0 = GameThreshold();
            double thr = thr0 * scale;
            ref int c = ref _ctr(a);
            Rec r;
            if (!_rec.TryGetValue(a, out r)) { r = new Rec(); _rec[a] = r; }
            if (r.Wrote != c) r.V = c * scale;   // nowa armia, wczytanie albo ktos zmienil licznik gry (ArmyRestDay przywraca) - od wartosci gry

            double d = 0.0;
            bool wait = a.IsWaitingForArmyMembers();
            bool hopeless = false;
            if (!wait) r.WaitSinceH = -1.0;
            else if (WaitHopeless(a, lead, r)) { wait = false; hopeless = true; }   // 620 (F4): czekanie bez szans (zbiorka nie ruszyla 24 h / brakujacy nie dojda) liczy sie jak gra liczy postoj
            // recenzja 620: wodz czekajacej armii stoi na rozkazie GoToPoint (punkt zbiorki gry - MoveLeaderToGatheringLocationIfNeeded); ani gra, ani 600 nie licza
            // GoToPoint jako postoju, wiec bez tego F4 nic nie liczylo. Przy czekaniu bez szans GoToPoint bez ruchu (< 0.5 jedn. od poprzedniej godziny) = postoj.
            TaleWorlds.Library.Vec2 pos620 = lead.GetPosition2D;
            bool still620 = r.HasPos && pos620.Distance(r.LastPos) < 0.5f;
            r.LastPos = pos620; r.HasPos = true;
            if (!wait)
            {
                int bas = 0;
                switch (lead.DefaultBehavior)
                {
                    case AiBehavior.Hold:
                    case AiBehavior.PatrolAroundPoint:
                        bas = 1; break;
                    case AiBehavior.GoToPoint:
                        if (hopeless && still620) bas = 1;   // recenzja 620 (F4)
                        break;
                    case AiBehavior.GoToSettlement:
                        {
                            var ts = lead.TargetSettlement;
                            if (ts != null && ts.MapFaction != null && lead.MapFaction != null && !ts.MapFaction.IsAtWarWith(lead.MapFaction)) bas = 1;
                            break;
                        }
                    case AiBehavior.AssaultSettlement:
                    case AiBehavior.RaidSettlement:
                    case AiBehavior.BesiegeSettlement:
                    case AiBehavior.DefendSettlement:
                        bas = -2; break;
                }
                bool engage = lead.ShortTermBehavior == AiBehavior.EngageParty;
                if (bas < 0 || engage) { r.SupplyRun = 0.0; r.SupplySt = null; r.SkipRun = 0.0; }   // prawdziwa akcja - limity od nowa
                else
                {
                    // pobyt po zaopatrzenie liczony na osade: zeruje tylko wyjscie z osady (bez celu GoToSettlement) albo inna osada;
                    // noc, odpoczynek, ucieczka, twierdza i godziny po limicie NIE zeruja (recenzje 600)
                    Settlement st = SupplySettlement(lead);
                    if (st == null) { r.SupplyRun = 0.0; r.SupplySt = null; }
                    else if (st != r.SupplySt) { r.SupplyRun = 0.0; r.SupplySt = st; }
                }
                if (bas > 0)
                {
                    int why = Why(a, lead, r, thr);
                    if (why >= 0)
                    {
                        _dSkip[why]++;
                        bas = 0;
                        r.SkipRun += 1.0;
                        if (why >= WFood) r.SupplyRun += 1.0;
                    }
                    else _dIdle++;
                }
                d = bas;
                if (engage) d -= 1.0;
            }

            double v = r.V + d;
            if (v < 0.0) v = 0.0;
            if (v > thr) v = thr;
            r.V = v;
            int w = (int)Math.Floor(v / scale + 1e-9);
            if (w > (int)thr0) w = (int)thr0;
            if (w < 0) w = 0;
            c = w;
            r.Wrote = w;
            _dCalls++;
            if (v >= thr - 1e-9)
            {
                _dDisband++;
                _rec.Remove(a);
                try { DisbandArmyAction.ApplyByInactivity(a); }
                catch (Exception e) { Stumble("ApplyByInactivity", e); }
            }
            return true;
        }

        // ------------------------------------------------------------ 620 (F4): czekanie na czlonkow, ktore nie moze sie udac
        private static AccessTools.FieldRef<Army, float> _gather;
        private static bool _gTried;
        private static int _dHopeClock, _dHopeSea;
        private const double HopeClockH = 24.0;

        /// <summary>Czas startu zbiorki gry (Army._armyGatheringStartTime; 0 = zbiorka nie ruszyla; -1 = brak pola).</summary>
        internal static float GatherStart(Army a)
        {
            if (!_gTried) { _gTried = true; try { _gather = AccessTools.FieldRefAccess<Army, float>("_armyGatheringStartTime"); } catch (Exception e) { Stumble("FieldRef.gather", e); } }
            try { return _gather != null && a != null ? _gather(a) : -1f; } catch { return -1f; }
        }

        /// <summary>Nasz licznik bezczynnosci armii w godzinach (-1 = brak wpisu) i licznik gry (-1 = brak pola). Dla zrzutu floty 620.</summary>
        internal static double OurHours(Army a) { Rec r; return a != null && _rec.TryGetValue(a, out r) ? r.V : -1.0; }
        internal static int GameCounter(Army a) { try { return _ctr != null && a != null ? _ctr(a) : -1; } catch { return -1; } }

        /// <summary>620 (F4, klucz ArmyWaitIdle620): armia "czeka na czlonkow", ale czekanie nie moze sie udac - zbiorka gry nie ruszyla przez 24 h
        /// (zegar zbiorki 0: wodz nie stanal przy miejscu zbiorki) albo kazdy brakujacy czlonek nie dojdzie (lad bez statkow przy wodzu na morzu, inna wyspa).
        /// Wtedy godzina liczy sie jak w grze bez czekania (postoj = bezczynnosc) - wraca wyjscie gry: rozpad z bezczynnosci po progu (ta sama regula co gracz).</summary>
        private static bool WaitHopeless(Army a, MobileParty lead, Rec r)
        {
            var s = Settings.Current;
            if (s == null || !s.ArmyWaitIdle620) return false;
            double now = CampaignTime.Now.ToHours;
            if (r.WaitSinceH < 0.0) r.WaitSinceH = now;
            string why = null;
            if (GatherStart(a) == 0f && now - r.WaitSinceH >= HopeClockH) { _dHopeClock++; why = "zbiorka nie ruszyla od " + (now - r.WaitSinceH).ToString("0", Inv) + " h"; }
            else
            {
                int miss = 0, bad = 0;
                foreach (var p in a.Parties)
                {
                    if (p == null || ReferenceEquals(p, lead) || p.AttachedTo != null) continue;
                    miss++;
                    if (Sea620.Unreachable(p, lead)) bad++;
                }
                if (miss > 0 && bad == miss) { _dHopeSea++; why = "brakujacy " + miss + " nie dojda (lad / morze, wyspa)"; }
            }
            if (why == null) return false;
            FleetTrace.Note(lead, "600", "czekanie liczone jako postoj: " + why);
            return true;
        }

        /// <summary>Powod pominiecia godziny (indeks WhyName) albo -1 = bezczynnosc jak w grze.</summary>
        private static int Why(Army a, MobileParty lead, Rec r, double thr)
        {
            if (r.SkipRun >= SkipCapX * thr) { _dSkipCap++; return -1; }   // bezpiecznik: armia bez akcji nie stoi bez konca z zadnego powodu
            if (NightRest.NightHolds(lead)) return WNight;
            if (ArmyRestDay.Resting(a)) return WRest;
            if (lead.IsFleeing()) return WFlee;
            if (RoadSight591.StaysInFort(lead)) return WFort;

            Settlement st = r.SupplySt;
            if (st == null) return -1;
            if (r.SupplyRun >= SupplyCapH) { _dSupplyCap++; return -1; }   // limit pobytu wyczerpany - zostaje >= limitu do wyjscia / innej osady / akcji
            if (Hungry(lead)) return WFood;
            if ((st.IsTown || st.IsCastle) && WoundedShare(lead) >= WoundShare) return WHeal;
            var pb = lead.Party;
            if (pb != null && pb.PartySizeLimit > 0 && lead.MemberRoster != null && lead.MemberRoster.TotalManCount < RecruitShare * pb.PartySizeLimit) return WRecruit;
            return -1;
        }

        /// <summary>Osada nie-wroga, w ktorej wodz stoi albo do ktorej jedzie (GoToSettlement); inaczej null.</summary>
        private static Settlement SupplySettlement(MobileParty lead)
        {
            Settlement st = lead.CurrentSettlement;
            if (st == null && lead.DefaultBehavior == AiBehavior.GoToSettlement) st = lead.TargetSettlement;
            if (st == null || st.MapFaction == null || lead.MapFaction == null || st.MapFaction.IsAtWarWith(lead.MapFaction)) return null;
            return st;
        }

        private static bool Hungry(MobileParty lead)
        {
            if (FoodShort(lead)) return true;
            var att = lead.AttachedParties;
            if (att == null) return false;
            for (int i = 0; i < att.Count; i++) { var p = att[i]; if (p != null && p.IsActive && FoodShort(p)) return true; }
            return false;
        }

        private static bool FoodShort(MobileParty p)
        {
            float ch = p.FoodChange;   // ujemne = zjadaja
            if (ch > -0.01f) return false;
            return p.ItemRoster.TotalFood < FoodDays * -ch;
        }

        private static float WoundedShare(MobileParty lead)
        {
            int men = 0, wnd = 0;
            if (lead.MemberRoster != null) { men += lead.MemberRoster.TotalManCount; wnd += lead.MemberRoster.TotalWounded; }
            var att = lead.AttachedParties;
            if (att != null)
                for (int i = 0; i < att.Count; i++)
                {
                    var p = att[i];
                    if (p == null || !p.IsActive || p.MemberRoster == null) continue;
                    men += p.MemberRoster.TotalManCount; wnd += p.MemberRoster.TotalWounded;
                }
            return men > 0 ? (float)wnd / men : 0f;
        }

        /// <summary>Start sesji: wpiecie prefiksu (raz na proces), pamiec od nowa, linia startu.</summary>
        internal static void SessionStart()
        {
            _rec.Clear(); ClearDay();
            if (!_tried)
            {
                _tried = true;
                try
                {
                    var found = new List<MethodInfo>();
                    foreach (var m in AccessTools.GetDeclaredMethods(typeof(Army)))
                        if (m != null && m.Name == "CheckInactivity" && !m.IsStatic && m.GetParameters().Length == 0) found.Add(m);
                    AccessTools.FieldRef<Army, int> fr = null;
                    try { fr = AccessTools.FieldRefAccess<Army, int>("_inactivityCounter"); } catch (Exception e) { Stumble("FieldRef", e); }
                    if (found.Count != 1) _hook = "BRAK (Army.CheckInactivity: " + found.Count + " metod) - gra bez zmian";
                    else if (fr == null) _hook = "BRAK (Army._inactivityCounter) - gra bez zmian";
                    else
                    {
                        if (_h == null) _h = new Harmony("com.jeff.armoury.armyinactivity600");
                        _h.Patch(found[0], prefix: new HarmonyMethod(typeof(ArmyInactivity600), nameof(CheckPrefix)));
                        _ctr = fr;
                        _hook = "wpieta Army.CheckInactivity";
                    }
                }
                catch (Exception e) { _hook = "wyjatek " + e.GetType().Name + " - gra bez zmian"; _ctr = null; Stumble("SessionStart", e); }
            }
            try
            {
                double sc = Scale();
                Log.Info(Tag + "start sesji | klucz ArmyInactivityLongYear " + (On ? "TAK" : "NIE") + " | latka: " + _hook + " | skala x" + sc.ToString("0.000", Inv)
                         + " | prog bezczynnosci " + (GameThreshold() * sc).ToString("0", Inv) + " h (gra " + GameThreshold().ToString("0", Inv) + " h)"
                         + " | bez bezczynnosci: sen/oboz nocny, dzien odpoczynku, ucieczka, zostaje w twierdzy (591), zaopatrzenie w przyjaznej osadzie (jedzenie < "
                         + FoodDays.ToString("0", Inv) + " dob, ranni >= " + (WoundShare * 100).ToString("0", Inv) + "%, wodz < " + (RecruitShare * 100).ToString("0", Inv)
                         + "% limitu; najwyzej " + SupplyCapH.ToString("0", Inv) + " h na pobyt w osadzie, noce wliczone)"
                         + " | bezpiecznik: pominiete od ostatniej akcji najwyzej " + (SkipCapX * GameThreshold() * sc).ToString("0", Inv) + " h.");
            }
            catch (Exception e) { Stumble("SessionStart.Line", e); }
        }

        private static void ClearDay()
        {
            for (int i = 0; i < _dSkip.Length; i++) _dSkip[i] = 0;
            _dIdle = _dCalls = _dDisband = _dSupplyCap = _dSkipCap = 0;
        }

        /// <summary>Linia doby: armie AI, maks. / srednia bezczynnosc vs prog, godziny pominiete wedlug powodu, rozpady z bezczynnosci dzis. Sprzata pamiec.</summary>
        internal static void Daily()
        {
            try
            {
                if (_ctr == null && !On) { ClearDay(); return; }
                double sc = Scale();
                double thr = GameThreshold() * sc;
                int n = 0;
                double max = 0, sum = 0;
                string maxName = null;
                var live = new HashSet<Army>();
                foreach (var k in Kingdom.All)
                {
                    if (k == null || k.Armies == null) continue;
                    foreach (var a in k.Armies)
                    {
                        if (a == null || a.LeaderParty == null || a.LeaderParty == MobileParty.MainParty) continue;
                        live.Add(a);
                        double v;
                        Rec r;
                        int c = _ctr != null ? _ctr(a) : 0;
                        if (_rec.TryGetValue(a, out r) && r.Wrote == c) v = r.V; else v = c * (On ? sc : 1.0);
                        n++; sum += v;
                        if (v > max || maxName == null) { max = v; maxName = a.LeaderParty.Name != null ? a.LeaderParty.Name.ToString() : "?"; }
                    }
                }
                List<Army> drop = null;
                foreach (var kv in _rec) if (!live.Contains(kv.Key)) { if (drop == null) drop = new List<Army>(); drop.Add(kv.Key); }
                if (drop != null) foreach (var a in drop) _rec.Remove(a);

                var sb = new StringBuilder();
                int skipped = 0;
                for (int i = 0; i < _dSkip.Length; i++) { skipped += _dSkip[i]; if (_dSkip[i] > 0) { if (sb.Length > 0) sb.Append(", "); sb.Append(WhyName[i]).Append(' ').Append(_dSkip[i]); } }
                Log.Info(Tag + "dzien " + (int)CampaignTime.Now.ToDays + " | klucz " + (On ? "TAK" : "NIE") + " | armie AI " + n
                         + " | bezczynnosc maks. " + max.ToString("0", Inv) + " h" + (maxName != null ? " (" + maxName + ")" : "") + ", srednio " + (n > 0 ? (sum / n).ToString("0.0", Inv) : "-")
                         + " h, prog " + (On ? thr : GameThreshold()).ToString("0", Inv) + " h"
                         + " | armio-godziny policzone " + _dCalls + ", bezczynne " + _dIdle + ", pominiete " + skipped + (sb.Length > 0 ? " (" + sb + ")" : "")
                         + (_dSupplyCap > 0 ? ", zaopatrzenie ponad " + SupplyCapH.ToString("0", Inv) + " h pobytu " + _dSupplyCap : "")
                         + (_dSkipCap > 0 ? ", bezpiecznik (pominiete ponad " + (SkipCapX * thr).ToString("0", Inv) + " h bez akcji) " + _dSkipCap : "")
                         + " | rozpady z bezczynnosci dzis (600) " + _dDisband
                         + " | czekanie bez szans liczone jako postoj (620, klucz ArmyWaitIdle620 " + (Settings.Current != null && Settings.Current.ArmyWaitIdle620 ? "TAK" : "NIE") + "): zbiorka nie ruszyla " + _dHopeClock + " h, brakujacy nie dojda " + _dHopeSea + " h"
                         + " | potkniecia " + _errors + ".");
                _dHopeClock = _dHopeSea = 0;
            }
            catch (Exception e) { Stumble("Daily", e); }
            ClearDay();
        }
    }
}
