using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace Armoury
{
    /// <summary>
    /// 628 - OBLEZENIA FABULY ROT (klucz RotStorySiegeGuard628; naprawa wywrotki, nie regula balansu).
    /// Wywrotka testu at-623e120 (19.11 11:33:13, dzien opowiesci 767, doba 955): NullReferenceException "w" ROTEventBehavior.OnHourlyTick_Patch1 (Patch1 =
    /// prefiks + finalizer CrashScribe RotStoryArmies; finalizer Harmony rzuca wyjatek od nowa, wiec slad stosu konczy sie na OnHourlyTick). Prawdziwe miejsce:
    /// ROT.Events.BlackwaterSiegeEvent.SetupSiegeAttackers (dekompilacja ROT.dll 8.1.8): "SiegeLeaderParty = ROTLords.StannisBaratheon.PartyBelongedTo;
    /// if (SiegeLeaderParty.CurrentSettlement != null)" - Stannis bez druzyny -> null. Linia 334c tuz przed wywrotka: "Stannis bez druzyny".
    /// Skad Stannis bez druzyny - lancuch:
    ///  (a) SetupSiegeAttackers rozwiazuje stara armie Stannisa (DisbandArmyAction) -> StrategicCampaignAI145 OnArmyDispersed: przerwa tworzenia armii 0.75 doby dla wodza;
    ///  (b) ROT Dragonstone.CreateArmy(Stannis) - armia powstaje (Stannis jest krolem, BK CanCreateArmy = true), ale SCA OnArmyCreated (sito: przerwa albo
    ///      niewypoczety wodz) od razu ja rozwiazuje (DisbandArmyAction.ApplyByNotEnoughParty) - i znow przerwa 0.75 doby; to samo z armia CrashScribe
    ///      ("Armie fabuly ROT: ... nie powstala ... utworzona jak w grze" -> "GatherArmyAction.Apply bez armii");
    ///  (c) SiegeArmy = null, wiec 50 partii Smoczej Skaly dostaje Army = null; ROT TickEvent widzi SiegeLeaderParty.Army == null -> SetupSiegeArmy = true -> co
    ///      godzine od nowa: Stannis (51 ludzi) sam teleportowany pod brame Krolewskiej Przystani; obroncy go rozbijaja (11:33:12 "pokonal Baratheon,Stannis");
    ///  (d) nastepna godzina: SetupSiegeAttackers z druzyna null - wywrotka.
    /// Naprawa (cztery wydarzenia ROT z tym samym kodem: BlackwaterSiegeEvent / Stannis, WallSiegeEvent / Mance, BastardsSiegeEvent / Jon, HarrenhalSiegeEvent / Roose):
    ///  (1) przyczyna: prefiks SCA OnArmyCreated - armia tworzona w SetupSiegeAttackers dla wodza wydarzenia nie przechodzi przez sito SCA (armia fabuly ROT;
    ///      SCA tak samo pomija armie gracza). Prefiks SCA TryRetreatFromBadSiege - armia fabuly ROT pod celem wydarzenia nie zwija oblezenia (ROT sam prowadzi
    ///      szturm i konczy wydarzenie - w ksiazce Stannis atakuje i przegrywa);
    ///  (2) oslona: prefiks SetupSiegeAttackers - wodz bez wlasnej druzyny: (i) wodz nie zyje -> koniec wydarzenia jak w ROT (CompleteEvent); (ii) armia ROT juz
    ///      stala pod murami (SiegeLeaderParty ustawione), a druzyna wodza rozbita -> koniec wydarzenia jak w ROT (przegral pod murami - dalej BlackwaterEvent
    ///      "Stannis przegral", jak w ksiazce); (iii) przed pierwszym ustawieniem - czekamy na druzyne z gry (co godzine ta sama proba ROT
    ///      SiegeLeaderReadyToAttackTarget, ktora tez uwalnia wodza z niewoli), najwyzej tydzien gry (CampaignTime.DaysInWeek) od startu wydarzenia, potem koniec jak w ROT;
    ///  (3) prefiks CorrectMilitiaSize(true) bez armii wodza - pominiete (milicja bez zmian; ROT siega do SiegeLeaderParty.Army.TotalManCount);
    ///  (4) finalizer SetupSiegeAttackers / HourlyTickEvent / TickEvent / DailyTickEvent tych wydarzen: NullReferenceException polkniety z linia w logu; w
    ///      SetupSiegeAttackers - ponowna proba za godzine (SetupSiegeArmy = true), po 24 kolejnych - koniec wydarzenia jak w ROT.
    /// Linie: "Oblezenia fabuly ROT (628): ...".
    /// </summary>
    internal static class RotStorySiege628
    {
        internal const string P = "Oblezenia fabuly ROT (628): ";
        private const int SetupRetryMax = 24;          // kolejnych wyjatkow w SetupSiegeAttackers (raz na godzine) - potem koniec wydarzenia
        private const int LinesPerDay = 30;

        internal static bool On { get { var s = Settings.Current; return s != null && s.RotStorySiegeGuard628; } }

        private sealed class Def
        {
            public string Name, LeaderProp;
            public Type T;
            public FieldInfo Inst, LeaderParty, Army, Setup, Started;
            public MethodInfo Ready;
            public int Fails;
            public int LastWaitDay = -1;
        }

        private static readonly Dictionary<Type, Def> _defs = new Dictionary<Type, Def>();
        private static bool _tried;
        private static string _state = "nie wpiete";
        private static MethodInfo _mComplete;
        private static PropertyInfo _pActive, _pStart;
        private static Type _tLords;
        private static Def _inSetup;                    // watek glowny: trwa SetupSiegeAttackers tego wydarzenia (z druzyna wodza)
        private static Hero _inSetupLeader;
        private static int _dLines, _lineDay = -1, _stumbles;
        private static int _sScaSkip, _sRetreatSkip, _sWait, _sEnd, _sMilitia, _sSwallow;
        private static readonly HashSet<string> _errSites = new HashSet<string>(StringComparer.Ordinal);

        private static int Today { get { try { return (int)CampaignTime.Now.ToDays; } catch { return -1; } } }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            try { if (_errSites.Add(where)) Log.Error("RotStorySiege628." + where + " (potkniecie " + _stumbles + ")", e); } catch { }
        }

        private static void Line(string msg)
        {
            try
            {
                var s = Settings.Current;
                if (s == null || !s.LogEnabled) return;
                int d = Today;
                if (d != _lineDay) { _lineDay = d; _dLines = 0; }
                if (_dLines++ >= LinesPerDay) return;
                Log.Info(P + msg);
            }
            catch { }
        }

        private static string Nm(Hero h) { try { return h != null && h.Name != null ? h.Name.ToString() : "-"; } catch { return "?"; } }
        private static string Nm(MobileParty mp) { try { return mp != null && mp.Name != null ? mp.Name.ToString() : "-"; } catch { return "?"; } }

        // ================================================================ wpiecie (raz na proces) i linia startu (kazda kampania)

        internal static void SessionStart()
        {
            _inSetup = null; _inSetupLeader = null;
            foreach (var d in _defs.Values) { d.Fails = 0; d.LastWaitDay = -1; }
            try { EnsureHooks(); } catch (Exception e) { _state = "wyjatek " + e.GetType().Name; Stumble("EnsureHooks", e); }
            try
            {
                Log.Info(P + "start | klucz " + (On ? "TAK" : "NIE") + " | " + _state
                         + " | armia wodza wydarzenia bez sita SCA (przerwa / wypoczecie), bez zwijania oblezenia SCA pod celem; wodz bez druzyny: nie zyje albo rozbity pod murami - koniec wydarzenia jak w ROT,"
                         + " przed ustawieniem - czeka na druzyne najwyzej " + CampaignTime.DaysInWeek + " dob | sesja: SCA pominiete " + _sScaSkip + ", odwrot pominiety " + _sRetreatSkip
                         + ", czekanie " + _sWait + ", koniec " + _sEnd + ", milicja " + _sMilitia + ", wyjatki polkniete " + _sSwallow + ".");
            }
            catch (Exception e) { Stumble("StartLine", e); }
        }

        private static void EnsureHooks()
        {
            if (_tried) return;
            _tried = true;
            var h = new Harmony("com.jeff.armoury.rotsiege628");
            var tBase = AccessTools.TypeByName("ROT.Events.EventBase");
            _tLords = AccessTools.TypeByName("ROT.Misc.ROTLords");
            if (tBase == null || _tLords == null) { _state = "bez ROT (brak EventBase / ROTLords)"; return; }
            _mComplete = AccessTools.Method(tBase, "CompleteEvent");
            _pActive = AccessTools.Property(tBase, "IsActive");
            _pStart = AccessTools.Property(tBase, "EventStartTime");
            var parts = new List<string>();
            foreach (var pair in new[] { new[] { "BlackwaterSiegeEvent", "StannisBaratheon" }, new[] { "WallSiegeEvent", "ManceRayder" },
                                         new[] { "BastardsSiegeEvent", "JonSnow" }, new[] { "HarrenhalSiegeEvent", "RooseBolton" } })
            {
                int ok = 0;
                try
                {
                    var t = AccessTools.TypeByName("ROT.Events." + pair[0]);
                    if (t == null) { parts.Add(pair[0] + " BRAK"); continue; }
                    var d = new Def
                    {
                        Name = pair[0], LeaderProp = pair[1], T = t,
                        Inst = AccessTools.Field(t, "Instance"),
                        LeaderParty = AccessTools.Field(t, "SiegeLeaderParty"),
                        Army = AccessTools.Field(t, "SiegeArmy"),
                        Setup = AccessTools.Field(t, "SetupSiegeArmy"),
                        Started = AccessTools.Field(t, "SiegeStarted"),
                        Ready = AccessTools.DeclaredMethod(t, "SiegeLeaderReadyToAttackTarget", Type.EmptyTypes)
                    };
                    if (d.LeaderParty == null || d.Setup == null || AccessTools.Property(_tLords, pair[1]) == null) { parts.Add(pair[0] + " BRAK pol"); continue; }
                    _defs[t] = d;
                    var mSetup = AccessTools.DeclaredMethod(t, "SetupSiegeAttackers", Type.EmptyTypes);
                    if (mSetup != null)
                    {
                        h.Patch(mSetup, prefix: new HarmonyMethod(typeof(RotStorySiege628), nameof(SetupPrefix)) { priority = Priority.First },
                                finalizer: new HarmonyMethod(typeof(RotStorySiege628), nameof(SetupFinalizer)));
                        ok++;
                    }
                    var mMil = AccessTools.DeclaredMethod(t, "CorrectMilitiaSize", new[] { typeof(bool) });
                    if (mMil != null) { h.Patch(mMil, prefix: new HarmonyMethod(typeof(RotStorySiege628), nameof(MilitiaPrefix)) { priority = Priority.First }); ok++; }
                    foreach (var name in new[] { "HourlyTickEvent", "DailyTickEvent" })
                    {
                        var m = AccessTools.DeclaredMethod(t, name, Type.EmptyTypes);
                        if (m != null) { h.Patch(m, finalizer: new HarmonyMethod(typeof(RotStorySiege628), nameof(TickFinalizer))); ok++; }
                    }
                    var mTick = AccessTools.DeclaredMethod(t, "TickEvent", new[] { typeof(float) });
                    if (mTick != null) { h.Patch(mTick, finalizer: new HarmonyMethod(typeof(RotStorySiege628), nameof(TickFinalizer))); ok++; }
                    parts.Add(pair[0] + " " + ok + "/5");
                }
                catch (Exception e) { Stumble("Patch(" + pair[0] + ")", e); parts.Add(pair[0] + " BLAD " + ok); }
            }
            string sca;
            try
            {
                var ts = QuartermasterLaw.FindType("StrategicCampaignAI145.StrategicCampaignAI145Behavior");
                if (ts == null) sca = "SCA nieobecny";
                else
                {
                    var mc = AccessTools.Method(ts, "OnArmyCreated", new[] { typeof(Army) });
                    var mr = AccessTools.Method(ts, "TryRetreatFromBadSiege", new[] { typeof(Army) });
                    if (mc != null) h.Patch(mc, prefix: new HarmonyMethod(typeof(RotStorySiege628), nameof(ScaCreatedPrefix)) { priority = Priority.First });
                    if (mr != null) h.Patch(mr, prefix: new HarmonyMethod(typeof(RotStorySiege628), nameof(ScaRetreatPrefix)) { priority = Priority.First });
                    sca = "SCA OnArmyCreated " + (mc != null ? "TAK" : "BRAK") + ", TryRetreatFromBadSiege " + (mr != null ? "TAK" : "BRAK");
                }
            }
            catch (Exception e) { Stumble("Patch(SCA)", e); sca = "SCA BLAD " + e.GetType().Name; }
            _state = "latki: " + string.Join(", ", parts.ToArray()) + "; " + sca;
        }

        // ================================================================ odczyt stanu wydarzen

        private static Hero Leader(Def d)
        {
            try { var pi = AccessTools.Property(_tLords, d.LeaderProp); return pi != null ? pi.GetValue(null, null) as Hero : null; }
            catch { return null; }
        }

        private static bool Active(object ev)
        {
            try { return ev != null && _pActive != null && (bool)_pActive.GetValue(ev, null); } catch { return false; }
        }

        private static bool HasOwnParty(Hero h)
        {
            var p = h != null ? h.PartyBelongedTo : null;
            return h != null && h.IsAlive && p != null && p.IsActive && p.LeaderHero == h;
        }

        /// <summary>Armia (albo druzyna wodza) czynnego wydarzenia oblezenia fabuly ROT. Nie rzuca.</summary>
        private static bool IsStoryArmy(Army a)
        {
            if (a == null) return false;
            try
            {
                foreach (var d in _defs.Values)
                {
                    var ev = d.Inst != null ? d.Inst.GetValue(null) : null;
                    if (!Active(ev)) continue;
                    var sa = d.Army != null ? d.Army.GetValue(ev) as Army : null;
                    var lp = d.LeaderParty.GetValue(ev) as MobileParty;
                    if (ReferenceEquals(sa, a) || (lp != null && ReferenceEquals(a.LeaderParty, lp))) return true;
                }
            }
            catch (Exception e) { Stumble("IsStoryArmy", e); }
            return false;
        }

        private static void Complete(Def d, object ev, string why)
        {
            _sEnd++;
            d.Fails = 0;
            Line(d.Name + " - KONIEC WYDARZENIA jak w ROT (CompleteEvent) | dzien " + Today + " | " + why + ".");
            try { if (_mComplete != null) _mComplete.Invoke(ev, null); }
            catch (Exception e)
            {
                Stumble("Complete(" + d.Name + ")", e);
                // CompleteEvent ROT zaczyna od base (TotalEvents++, IsActive = false) - wydarzenie i tak zamkniete; reszta (rozwiazanie armii, AI) dalej w grze
            }
        }

        // ================================================================ (2) SetupSiegeAttackers

        /// <summary>Prefiks SetupSiegeAttackers: wodz bez wlasnej druzyny - czekanie albo koniec wydarzenia jak w ROT (zamiast NullReferenceException). Nie rzuca.</summary>
        public static bool SetupPrefix(object __instance)
        {
            _inSetup = null; _inSetupLeader = null;
            if (!On || __instance == null) return true;
            try
            {
                Def d;
                if (!_defs.TryGetValue(__instance.GetType(), out d)) return true;
                var h = Leader(d);
                if (HasOwnParty(h)) { _inSetup = d; _inSetupLeader = h; return true; }
                var old = d.LeaderParty.GetValue(__instance) as MobileParty;
                string who = Nm(h) + (h != null && h.IsPrisoner ? " (w niewoli)" : "");
                if (h == null || !h.IsAlive) { Complete(d, __instance, "wodz " + who + " nie zyje albo brak postaci"); return false; }
                if (old != null)
                {
                    Complete(d, __instance, "armia ROT juz stala pod murami, druzyna wodza " + who + " rozbita (" + Nm(old) + (old.IsActive ? "" : ", zniszczona")
                                            + ") - przegral pod murami" + (d.Name == "BlackwaterSiegeEvent" ? " jak w ksiazce" : "")); // recenzja 628: Jon w ksiazce/serialu wygrywa
                    return false;
                }
                // przed pierwszym ustawieniem: ta sama proba ROT (uwalnia z niewoli jak ROT na starcie wydarzenia)
                bool ready = false;
                try { if (d.Ready != null) ready = (bool)d.Ready.Invoke(null, null); } catch (Exception e) { Stumble("Ready(" + d.Name + ")", e); }
                if (ready && HasOwnParty(Leader(d))) { _inSetup = d; _inSetupLeader = Leader(d); return true; }
                double waited = -1;
                try { if (_pStart != null) waited = (CampaignTime.Now - (CampaignTime)_pStart.GetValue(__instance, null)).ToDays; } catch { }
                if (waited > CampaignTime.DaysInWeek)
                {
                    Complete(d, __instance, "wodz " + who + " bez druzyny od startu wydarzenia " + waited.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " dob (> " + CampaignTime.DaysInWeek + ")");
                    return false;
                }
                _sWait++;
                int day = Today;
                if (d.LastWaitDay != day)
                {
                    d.LastWaitDay = day;
                    Line(d.Name + " - CZEKA: wodz " + who + " bez wlasnej druzyny, armia ROT jeszcze nie ustawiona | dzien " + day + " | od startu "
                         + (waited >= 0 ? waited.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "?") + " dob z " + CampaignTime.DaysInWeek
                         + " - proba co godzine (druzyne odtwarza gra), ROT bez zmian.");
                }
                return false;   // SetupSiegeArmy zostaje true - ROT sprobuje za godzine
            }
            catch (Exception e) { Stumble("SetupPrefix", e); return true; }
        }

        /// <summary>Finalizer SetupSiegeAttackers: koniec znacznika; NullReferenceException polkniety - proba za godzine, po 24 kolejnych koniec jak w ROT.</summary>
        public static Exception SetupFinalizer(object __instance, Exception __exception)
        {
            var d = _inSetup;
            _inSetup = null; _inSetupLeader = null;
            if (__exception == null)
            {
                try { Def dd; if (__instance != null && _defs.TryGetValue(__instance.GetType(), out dd)) dd.Fails = 0; } catch { }
                return null;
            }
            if (!On || !(__exception is NullReferenceException) || __instance == null) return __exception;
            try
            {
                if (d == null && !_defs.TryGetValue(__instance.GetType(), out d)) return __exception;
                _sSwallow++;
                d.Fails++;
                Stumble("Setup(" + d.Name + ")", __exception);
                if (d.Fails >= SetupRetryMax) Complete(d, __instance, "SetupSiegeAttackers rzuca NullReferenceException " + d.Fails + " razy z rzedu");
                else
                {
                    d.Setup.SetValue(__instance, true);
                    Line(d.Name + " - SetupSiegeAttackers: NullReferenceException polkniety (" + d.Fails + "/" + SetupRetryMax + ") | dzien " + Today + " | ponowna proba za godzine.");
                }
                return null;
            }
            catch (Exception e) { Stumble("SetupFinalizer", e); return null; }
        }

        // ================================================================ (3) CorrectMilitiaSize

        /// <summary>Prefiks CorrectMilitiaSize(bool): przed szturmem bez armii wodza - pominiete (ROT siega do SiegeLeaderParty.Army). Nie rzuca.</summary>
        public static bool MilitiaPrefix(object __instance, bool battleStarting)
        {
            if (!On || !battleStarting || __instance == null) return true;
            try
            {
                Def d;
                if (!_defs.TryGetValue(__instance.GetType(), out d)) return true;
                var lp = d.LeaderParty.GetValue(__instance) as MobileParty;
                if (lp != null && lp.Army != null) return true;
                _sMilitia++;
                Line(d.Name + " - milicja przed szturmem bez zmian: druzyna wodza " + Nm(lp) + " bez armii | dzien " + Today + ".");
                return false;
            }
            catch (Exception e) { Stumble("MilitiaPrefix", e); return true; }
        }

        // ================================================================ (4) ticki wydarzen

        /// <summary>Finalizer HourlyTickEvent / TickEvent / DailyTickEvent wydarzen oblezenia: NullReferenceException polkniety z linia (gra sie nie wywraca).</summary>
        public static Exception TickFinalizer(object __instance, Exception __exception, MethodBase __originalMethod)
        {
            if (__exception == null) return null;
            if (!On || !(__exception is NullReferenceException)) return __exception;
            try
            {
                _sSwallow++;
                string n = (__instance != null ? __instance.GetType().Name : "?") + "." + (__originalMethod != null ? __originalMethod.Name : "?");
                Stumble(n, __exception);
                if (_sSwallow <= 5 || _sSwallow % 1000 == 0) Line(n + ": NullReferenceException polkniety (razem w sesji " + _sSwallow + ") | dzien " + Today + ".");
            }
            catch { }
            return null;
        }

        // ================================================================ (1) SCA

        /// <summary>Prefiks SCA OnArmyCreated: armia wodza wydarzenia tworzona w SetupSiegeAttackers - bez sita SCA (jak armia gracza). Nie rzuca.</summary>
        public static bool ScaCreatedPrefix(Army army)
        {
            try
            {
                if (!On || army == null || _inSetup == null || _inSetupLeader == null) return true;
                var lp = army.LeaderParty;
                if (lp == null || lp.LeaderHero != _inSetupLeader) return true;
                _sScaSkip++;
                Line(_inSetup.Name + " - armia " + Nm(_inSetupLeader) + " bez sita SCA (przerwa / wypoczecie) | dzien " + Today + " | " + Nm(lp) + ", ludzi " + lp.MemberRoster.TotalManCount + ".");
                return false;
            }
            catch (Exception e) { Stumble("ScaCreatedPrefix", e); return true; }
        }

        /// <summary>Prefiks SCA TryRetreatFromBadSiege: armia fabuly ROT (czynne wydarzenie) nie zwija oblezenia - szturm i koniec prowadzi ROT. Nie rzuca.</summary>
        public static bool ScaRetreatPrefix(Army army)
        {
            try
            {
                if (!On || !IsStoryArmy(army)) return true;
                _sRetreatSkip++;
                return false;
            }
            catch (Exception e) { Stumble("ScaRetreatPrefix", e); return true; }
        }

        /// <summary>Fragment linii doby (334c / wojna kanonu): liczniki sesji.</summary>
        internal static string Summary()
        {
            return "628: SCA pominiete " + _sScaSkip + ", odwrot SCA pominiety " + _sRetreatSkip + ", czekanie " + _sWait + ", koniec " + _sEnd + ", milicja " + _sMilitia + ", wyjatki " + _sSwallow;
        }
    }
}
