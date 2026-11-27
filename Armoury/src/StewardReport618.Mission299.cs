using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 299 - ZDJECIA W MISJI (slowo "misja299" w pliku flagi, autotest LogGate 1/2). Zachowanie ShotMission299 dodawane w OnMissionBehaviorInitialize tylko pod
    /// flaga - samo nic nie zmienia w bitwie (liczy zabitych i zapamietuje wynik). Zdjecia robi AppTick (dziala takze przy pauzie menu Esc misji):
    ///  rodzaj misji: "misja" (bitwa w polu), "oblezenie", "turniej", "arena" (walka cwiczebna), "scena" (miasto, karczma, kryjowka, inne);
    ///  kolejno (kazdy krok raz na proces i rodzaj - kolejna bitwa robi tylko brakujace): szyk (rozstawienie - autotest konczy je 2 s po gotowosci, wiec
    ///  zdjecie po 0,6 s), hud (pasek zdrowia, kompas, RBM), rozkazy (MissionOrderVM.OpenToggleOrder - pasek albo kolo wg opcji gry), tablica (tablica wynikow,
    ///  ToggleScoreboard), opcje (opcje z misji), esc (menu Esc misji - zdjecie najpozniej po 0,85 s: autotest zamyka je po 1 s); obserwowane przez cala misje:
    ///  zabici (lista zabitych - do 1,2 s po zabiciu), koniec (wynik bitwy - tablica na koniec), rozmowa (rozmowa w scenie).
    ///  Kazdy krok: limit czasu (czekanie na warunek najwyzej 60 s, na wyrenderowanie 8 s), potem "POMINIETE nazwa: powod" i dalej; koniec misji - reszta POMINIETA.
    ///  Nazwy: raport618-&lt;rodzaj&gt;-&lt;krok&gt;. Po misji (kampania, slowo misja299 albo kampania299): "przy okazji" ekrany lupu / okupu / sceny -
    ///  raport618-okazja-ekwipunek-&lt;tryb&gt;, -okazja-druzyna-&lt;tryb&gt;, -okazja-scena (raz na proces kazda).
    /// </summary>
    internal static partial class StewardReport618
    {
        internal sealed class ShotMission299 : MissionLogic
        {
            internal float LastKill = -1f;
            internal int Kills;
            internal bool Result;

            public override void AfterStart()
            {
                base.AfterStart();
                MissionStart299(this);
            }

            public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
            {
                base.OnAgentRemoved(affectedAgent, affectorAgent, agentState, blow);
                if (affectedAgent != null && affectedAgent.IsHuman && (agentState == AgentState.Killed || agentState == AgentState.Unconscious)) { Kills++; LastKill = _m299Clock; }
            }

            protected override void OnEndMission()
            {
                base.OnEndMission();
                MissionEnd299(this, "koniec misji");
            }

            public override void OnMissionResultReady(MissionResult missionResult)
            {
                base.OnMissionResultReady(missionResult);
                Result = true;
            }
        }

        private sealed class MStep299
        {
            public string Name;
            public Func<Mission, bool> When;        // warunek startu (null - od razu)
            public Func<Mission, string> Act;       // null - zrobione; inaczej powod
            public Action<Mission> Undo;
            public float Wait = 1.0f;
            public bool Quick;
            public float Limit = 60f;               // czekanie na warunek
            // 299r2: widok naprawde na ekranie tuz przed zdjeciem (null - tak; inaczej powod). Raz nie - ponowne Act i czekanie; drugi raz - POMINIETE
            // zamiast zdjecia samego HUD (kryt-r1 A1: misja-rozkazy, misja-tablica, misja-koniec)
            public Func<Mission, string> Check;
            public Func<Mission, string> Note;      // dopisek do linii zdjecia (np. liczba paskow RBM)
            public bool NoOff;                      // bez -off (spis: off nie)
            public bool Retried;
            // 299r3 recenzja (4): warunek minimalny - gdy pelny Check dwa razy nie przeszedl, a ten tak (np. menu Esc otwarte, ale mniej niz 3 przyciski
            // w pelni widoczne), zdjecie mimo to z dopiskiem zamiast POMINIETE (w R2 zdjecie bylo)
            public Func<Mission, string> Soft;
            // 299r4 (R3-83): okno szybkie z czekaniem do HoldMs na pelny warunek (menu Esc: 3 przyciski do 5 s; CrashScribe nie zamyka menu
            // w tym czasie - CsEscHold299); zamkniete w trakcie - otwarte ponownie; bez warunku - bez zdjecia, linia BLAD
            public int HoldMs;
        }

        private static ShotMission299 _m299;
        private static string _m299Kind;
        private static List<MStep299> _m299Steps, _m299Watch;
        private static int _m299I, _m299Phase, _m299OpenTick, _m299OpenFrame;
        private static float _m299Clock, _m299Acc, _m299At, _m299PhaseAt, _m299Start;
        private static bool _m299Ok, _m299RbmToggled, _m299OffOn;
        private static MStep299 _m299Watching;
        private static int _m299Reopen;
        private static bool _m299CsHold;          // 299r4 (R3-83): CrashScribe wstrzymany na czas krokow sceny / areny (bieg B)
        internal static bool _kitOk299;           // 299r4 (R3-85): zestaw bojowy na ekrany po bitwie (okazja-*)
        private static bool _kitPend299;
        private static float _kitOkQuiet299 = -1f, _kitOkStart299;
        private static readonly Steady623 _m299Drawn = new Steady623();
        private static readonly HashSet<string> _m299Done = new HashSet<string>();

        /// <summary>SubModuleMain.OnMissionBehaviorInitialize: zachowanie zdjec tylko pod flaga (misja299).</summary>
        internal static void MissionInit299(Mission mission)
        {
            try
            {
                // 299r3 (R2-69): takze misja otwarta przez widok kampanii 299 (arena, karczma) w biegu bez slowa misja299
                if (mission == null || !Flag299On || !(Want299("misja299") || _v299MisWant)) return;
                mission.AddMissionBehavior(new ShotMission299());
            }
            catch (Exception e) { Stumble("MissionInit299", e); }
        }

        private static void MissionStart299(ShotMission299 b)
        {
            if (_kitOk299) { _kitOk299 = false; Kit299Back("nastepna misja"); }   // 299r4 (R3-85)
            _m299 = b; _m299Kind = null; _m299Steps = null; _m299Watch = null; _m299I = 0; _m299Phase = 0; _m299Start = _m299Clock; _m299Watching = null; _m299At = 0f;
            _m299Drawn.Reset();
        }

        private static void MissionEnd299(ShotMission299 b, string why)
        {
            if (_m299 == null || !ReferenceEquals(b, _m299)) return;
            string kindEnd = _m299Kind;
            try { if (b.Mission != null) RbmCameraBack299(b.Mission); } catch { }   // 299r3: kamera RBM z powrotem
            // 299r2: krok przerwany koncem misji - jego okno zamykane (rozmowa, tablica z wymuszonym przelacznikiem)
            try
            {
                var cur = _m299Watching ?? (_m299Phase != 0 && _m299Steps != null && _m299I < _m299Steps.Count ? _m299Steps[_m299I] : null);
                // 299r2 recenzja (4): koniec misji w fazie -off (zdjecie z warstwa juz zrobione) - linia POMINIETE dla -off z powodem
                if (cur != null && _m299Phase >= 2) SkipM299(cur.Name + "-off", why + " (przed zdjeciem bez warstwy)");
                if (cur != null && cur.Undo != null && b.Mission != null) cur.Undo(b.Mission);
            }
            catch (Exception e) { Stumble("MissionEnd299 Undo", e); }
            ScoreForceBack299();
            OffBack299();
            HangDoneIf299(_m299Kind + "-");   // 299r1 recenzja (3): koniec misji w trakcie kroku - znacznik START nie zostaje
            if (_m299Steps != null)
            {
                for (int i = _m299I; i < _m299Steps.Count; i++)
                    if (!_m299Done.Contains(_m299Kind + "-" + _m299Steps[i].Name)) SkipM299(_m299Steps[i].Name, why);
                foreach (var w in _m299Watch)
                    if (!_m299Done.Contains(_m299Kind + "-" + w.Name) && !_m299Tried.Contains(_m299Kind + "-" + w.Name)) SkipM299(w.Name, why + " (nie wystapilo w tej misji)");
            }
            _m299 = null; _m299Steps = null; _m299Watch = null; _m299Watching = null;
            if (_m299CsHold) { _m299CsHold = false; CsRelease299("koniec misji (" + why + ")"); }   // 299r4 recenzja (5): do 60 s - zegary postoju CrashScribe od nowa
            CsEscFree299();
            // 299r4 (R3-85 "okazja-druzyna-loot: postac naga"): po bitwie w polu (bieg misja299) bohater w zestawie bojowym na ekrany lupu / jencow -
            // zestaw zakladany w pierwszej klatce bez misji (OkazjaTick299; nie w trakcie konca misji - mody zuzycia broni pisza wtedy ekwipunek),
            // wraca, gdy ekrany po bitwie zamkniete albo przy nastepnej misji
            if (!_v299Run && (kindEnd == "misja" || kindEnd == "oblezenie") && Want299("misja299")) _kitPend299 = true;
        }

        private static readonly HashSet<string> _m299Tried = new HashSet<string>();

        private static void SkipM299(string step, string why)
        {
            _m299Tried.Add(_m299Kind + "-" + step);
            Log.Info(P299 + "POMINIETE " + (_m299Kind ?? "misja") + "-" + step + ": " + why + ".");
        }

        private static void MissionGameEnd299()
        {
            // 299r2 recenzja (5): wyjscie z kampanii w trakcie kroku - okno kroku zamkniete i statyczny _forceScoreboardToggle z powrotem
            try
            {
                var cur = _m299Watching ?? (_m299Phase != 0 && _m299Steps != null && _m299I < _m299Steps.Count ? _m299Steps[_m299I] : null);
                var mis = _m299 != null ? _m299.Mission : null;
                if (cur != null && cur.Undo != null && mis != null) cur.Undo(mis);
            }
            catch (Exception e) { Stumble("MissionGameEnd299 Undo", e); }
            ScoreForceBack299();
            _m299RbmToggled = false;
            OffBack299();
            _kitOk299 = false; _kitPend299 = false; _m299CsHold = false;   // 299r4: zestaw wraca w ViewsGameEnd299 (Kit299Back)
            HangDoneIf299(_m299Kind + "-");
            MenuOffBack299();
            _m299 = null; _m299Steps = null; _m299Watch = null; _m299Watching = null;
        }

        private static object Beh299(Mission m, string typePart)
        {
            foreach (var b in m.MissionBehaviors)
                if (b != null && b.GetType().Name.IndexOf(typePart, StringComparison.Ordinal) >= 0) return b;
            return null;
        }

        private static string Kind299(Mission m)
        {
            if (Beh299(m, "TournamentBehavior") != null || Beh299(m, "TournamentFightMissionController") != null) return "turniej";
            if (Beh299(m, "ArenaPracticeFightMissionController") != null) return "arena";
            if (m.IsSiegeBattle) return "oblezenie";
            if (m.IsFieldBattle) return "misja";
            return "scena";
        }

        /// <summary>299r2 recenzja (1): null, gdy pasek rozkazow ma tresc - gracz ma oddzialy pod soba (MissionOrderVM.PlayerHasAnyTroopUnderThem)
        /// i sa zestawy rozkazow (OrderSets &gt; 0); inaczej powod (zdjecie samego HUD-u bez paska).</summary>
        private static string OrderTroops299(Mission m)
        {
            var vm = OrderVm299(m);
            if (vm == null) return "brak MissionOrderVM (widok rozkazow)";
            object has = null;
            try { has = RGet299(vm, "PlayerHasAnyTroopUnderThem"); } catch { }
            if (!Equals(has, true)) return "gracz nie ma oddzialow pod soba (PlayerHasAnyTroopUnderThem " + (has ?? "brak") + ") - pasek rozkazow pusty";
            int n = OrderSetCount299(vm);
            return n > 0 ? null : "pasek rozkazow bez zestawow (OrderSets " + n + ")";
        }

        private static int OrderSetCount299(object vm)
        {
            try { var c = RGet299(vm, "OrderSets") as System.Collections.ICollection; return c != null ? c.Count : -1; } catch { return -1; }
        }

        private static object OrderVm299(Mission m)
        {
            foreach (var b in m.MissionBehaviors)
            {
                if (b == null) continue;
                var ds = RGet299(b, "_dataSource");
                if (ds != null && RMethod299(ds.GetType(), "OpenToggleOrder", 1) != null) return ds;
            }
            return null;
        }

        private static List<MStep299> MissionSteps299(string kind, out List<MStep299> watch)
        {
            var l = new List<MStep299>();
            watch = new List<MStep299>();
            bool battle = kind == "misja" || kind == "oblezenie";
            if (battle)
                l.Add(new MStep299
                {
                    // recenzja 299: Quick - okno ma ok. 2 s, a "spokojne klatki" w bitwie 4K zwykle nie przechodza (zapas 5 s) - zdjecie po 5 klatkach / 250 ms, najpozniej 850 ms
                    Name = "szyk", Quick = true, Limit = 45f,
                    When = m =>
                    {
                        if (m.IsDeploymentFinished) return true;   // Act powie, ze za pozno
                        var dmc = Beh299(m, "DeploymentMissionController");
                        if (dmc == null) return _m299Clock - _m299Start > 4f;
                        return Equals(RGet299(dmc, "TeamSetupOver"), true);
                    },
                    Act = m => m.IsDeploymentFinished ? "rozstawienie skonczone przed zdjeciem (autotest konczy je 2 s po gotowosci)"
                               : Beh299(m, "DeploymentMissionController") == null ? "misja bez fazy rozstawienia" : null
                });
            l.Add(new MStep299
            {
                Name = "hud", Wait = 2.5f, Limit = 90f,
                When = m => (m.IsDeploymentFinished || Beh299(m, "DeploymentMissionController") == null) && Agent.Main != null && _m299Clock - _m299Start > 3f,
                Act = m =>
                {
                    var rbm = new List<string>();
                    foreach (var b in m.MissionBehaviors) if (b != null && (b.GetType().Namespace ?? "").StartsWith("RBM", StringComparison.Ordinal)) rbm.Add(b.GetType().Name);
                    Log.Info(P299 + _m299Kind + ": widoki RBM w misji (" + rbm.Count + "): " + (rbm.Count > 0 ? string.Join(", ", rbm.ToArray()) : "brak") + ".");
                    return null;
                }
            });
            // RBM: pasek stanu oddzialow (UnitStatusMissionView, wlaczany Ctrl+H) - jedyny przelaczany widok RBM; pancerz i statystyki RBM sa stale w HUD
            // 299r5 (R4-84): bez sceny cywilnej - RBM celowo nie rysuje tam paskow (scena-rbm-status bez tresci), a kamera RBM dawala NRE
            if (kind != "scena")
            l.Add(new MStep299
            {
                Name = "rbm-status", Wait = 2.0f, Limit = 20f,
                When = m => m.IsDeploymentFinished || Beh299(m, "DeploymentMissionController") == null,
                Act = m =>
                {
                    var u = Beh299(m, "UnitStatusMissionView");
                    var vm = u != null ? RGet299(u, "_dataSource") : null;
                    if (vm == null) return "brak RBM UnitStatusMissionView (pasek stanu oddzialow)";
                    // 299r3 (R2-69: 1 z 77 paskow): kamera do 30 m od wlasnej formacji - RBM pokazuje paski blisko kamery
                    RbmCamera299(m);
                    if (_m299RbmToggled) return null;   // 299r2: ponowne Act (sprawdzenie widoku) nie przelacza z powrotem
                    if (!RCallOk299(vm, "ToggleVisibility")) return "brak UnitStatusVM.ToggleVisibility";
                    _m299RbmToggled = true;
                    return null;
                },
                // 299r3 (R2-69): co najmniej 10 widocznych paskow (mniej ludzi w spisie - wszystkie)
                Check = m => { int v, n; RbmBars299(m, out v, out n); int need = Math.Max(1, Math.Min(10, n)); return v >= need ? null : "widocznych paskow RBM " + v + " z " + n + " (potrzeba " + need + ")"; },
                Note = m => { int v, n; RbmBars299(m, out v, out n); return "paski RBM widoczne " + v + " z " + n + (_m299CamNote != null ? ", kamera " + _m299CamNote : ""); },
                // 299r4 (R3-83 "brak scena-rbm-status"): w scenie (miasto, karczma) gracz nie ma oddzialow - RBM nie rysuje paskow ludzi sceny; widok
                // przelaczony - zdjecie z dopiskiem zamiast POMINIETE
                Soft = kind == "scena" ? (Func<Mission, string>)(m => _m299RbmToggled ? null : "pasek RBM nieprzelaczony") : null,
                Undo = m =>
                {
                    RbmCameraBack299(m);
                    if (!_m299RbmToggled) return;
                    _m299RbmToggled = false;
                    var u = Beh299(m, "UnitStatusMissionView");
                    var vm = u != null ? RGet299(u, "_dataSource") : null;
                    if (vm != null) RCallOk299(vm, "ToggleVisibility");
                }
            });
            if (battle)
                l.Add(new MStep299
                {
                    Name = "rozkazy", Wait = 1.2f, Limit = 30f,
                    // 299r3 (R2-69: pominiete 4x - "warunek nie wystapil"): bez warunku oddzialow pod graczem (autotest prowadzi bohatera AI - OpenToggleOrder
                    // odmawia); pasek otwierany bezposrednio przez OrderController i VM, zdjecie dopiero, gdy OrderTroopPlacer dziala (SuspendTroopPlacer NIE)
                    When = m => m.IsDeploymentFinished && Agent.Main != null && OrderVm299(m) != null,
                    Act = m =>
                    {
                        var vm = OrderVm299(m);
                        if (vm == null) return "brak MissionOrderVM (widok rozkazow)";
                        string ow = OrderOpen299(m, vm);
                        if (ow != null) return ow;
                        // 299r2: w 299r1 zdjecie misja-rozkazy bez paska rozkazow - stan VM w logu (gracz nie dowodzi = gra nie otwiera)
                        Log.Info(P299 + _m299Kind + ": rozkazy otwarte (typ wg opcji gry: " + (BannerlordConfig.OrderType == 0 ? "pasek" : "kolo") + ", IsToggleOrderShown " + RGet299(vm, "IsToggleOrderShown") + ", PlayerHasAnyTroopUnderThem " + RGet299(vm, "PlayerHasAnyTroopUnderThem") + ", zestawy rozkazow " + OrderSetCount299(vm) + ").");
                        return null;
                    },
                    Check = m =>
                    {
                        var vm = OrderVm299(m);
                        if (vm == null || !Equals(RGet299(vm, "IsToggleOrderShown"), true)) return "rozkazy zamkniete (IsToggleOrderShown NIE - gra zamknela)";
                        if (OrderSetCount299(vm) == 0) return "pasek rozkazow bez zestawow (OrderSets 0)";
                        var placer = Beh299(m, "OrderTroopPlacer");
                        if (placer != null && (Equals(RGet299(placer, "_initialized"), false) || Equals(RGet299(placer, "SuspendTroopPlacer"), true))) return "OrderTroopPlacer jeszcze wstrzymany";
                        return null;
                    },
                    Undo = m => { var vm = OrderVm299(m); if (vm != null) RCallOk299(vm, "TryCloseToggleOrder", false); try { m.IsOrderMenuOpen = false; } catch { } }
                });
            if (battle || kind == "turniej")
                l.Add(new MStep299
                {
                    Name = "tablica", Wait = 1.2f, Limit = 20f,
                    When = m => m.IsDeploymentFinished,
                    Act = ScoreOpen299,
                    Check = ScoreShown299,
                    Undo = ScoreClose299
                });
            // 299r3 (R2-69): menu Esc przed opcjami (misja trwa krotko; opcje dluzej)
            l.Add(new MStep299
            {
                Name = "esc", Quick = true, Limit = 20f, HoldMs = 10000,   // 299r5 (R4-84): do 10 s na alfe 1 przyciskow
                When = m => m.IsDeploymentFinished || Beh299(m, "DeploymentMissionController") == null,
                Act = m =>
                {
                    var e = EscBeh299(m);
                    if (e == null) return "brak menu Esc misji (MissionGauntletEscapeMenuBase)";
                    CsEscHold299(11000);   // 299r4 (R3-83), 299r5: CrashScribe nie zamyka menu Esc w czasie czekania na przyciski (10 s)
                    return RCallOk299(e, "OnEscapeMenuToggled", true) ? null : "brak OnEscapeMenuToggled";
                },
                // 299r3 (R2-69): co najmniej 3 przyciski menu w pelni widoczne (po animacji wejscia); para -off przez ponowne otwarcie (faza 3-4)
                Check = m =>
                {
                    var e = EscBeh299(m);
                    if (e == null || !Equals(RGet299(e, "IsActive"), true)) return "menu Esc zamkniete";
                    var root = LayerRoot299(e);
                    if (root == null) return null;   // bez drzewa - jak dotad (IsActive)
                    int bn = ButtonsShown299(root);
                    return bn >= 3 ? null : "menu Esc: w pelni widocznych przyciskow " + bn + " (potrzeba 3 - animacja wejscia)";
                },
                // 299r5 (R4-84 "Esc w misji i scenie - brak zdjec"): 10 s bez 3 przyciskow w pelnej alfie - zdjecie mimo to (menu otwarte) z linia BLAD
                // w raporcie (kontrola-299.txt), zeby bylo co ocenic; menu zamkniete - bez zdjecia
                Soft = m => { var e = EscBeh299(m); return e != null && Equals(RGet299(e, "IsActive"), true) ? null : "menu Esc zamkniete"; },
                Undo = m => { var e = EscBeh299(m); if (e != null && Equals(RGet299(e, "IsActive"), true)) RCallOk299(e, "OnEscapeMenuToggled", false); CsEscFree299(); }
            });
            l.Add(new MStep299
            {
                Name = "opcje", Wait = 2.0f, Limit = 20f,
                When = m => m.IsDeploymentFinished || Beh299(m, "DeploymentMissionController") == null,
                Act = m =>
                {
                    var o = Beh299(m, "MissionGauntletOptionsUIHandler");
                    if (o == null) return "brak MissionGauntletOptionsUIHandler";
                    return RCallOk299(o, "OnShowOptions") ? null : "brak OnShowOptions";
                },
                Check = m => { var o = Beh299(m, "MissionGauntletOptionsUIHandler"); return o != null && RGet299(o, "_dataSource") != null ? null : "opcje zamkniete"; },
                Undo = m => { var o = Beh299(m, "MissionGauntletOptionsUIHandler"); if (o != null && RGet299(o, "_dataSource") != null) RCallOk299(o, "OnCloseOptions"); }
            });
            // 299r2: rozmowa tylko w scenie (w bitwie i na arenie gra jej nie ma - spis ma tylko scena-rozmowa); krok sam zaczyna rozmowe
            // z najblizsza postacia (jak klikniecie F), gdy zadna nie trwa; Undo konczy ja (EndConversation)
            // (299r2 recenzja (8): PIERWSZY krok sceny - misja w scenie trwa 3-7 s (CrashScribe wychodzi), hud z -off zjadal ten czas; esc i opcje sa tez z bitwy i areny;
            // rozmowca najpierw nie-bohater (karczmarz) - mniejsze ryzyko rozmowy zadania z notablem)
            // 299r5 (R4-84): scena - kolejnosc hud (z -off), opcje, esc, rozmowa NA KONCU (rozmowa zjadala czas sceny, opcje nie zdazaly);
            // opcje przed esc; rozmowa czeka na kamere rozmowy skierowana na rozmowce (R4-83 "kamera na stol")
            if (kind == "scena")
            {
                int ie = l.FindIndex(x => x.Name == "esc"), io = l.FindIndex(x => x.Name == "opcje");
                if (ie >= 0 && io > ie) { var o = l[io]; l.RemoveAt(io); l.Insert(ie, o); }
                l.Add(new MStep299 { Name = "rozmowa", Wait = 2.5f, Limit = 20f, NoOff = true, When = m => Agent.Main != null && _m299Clock - _m299Start > 1f, Act = ConvStart299, Check = ConvFocus299,
                    Soft = m => ConvOn299() ? null : "rozmowa zamknieta",   // 299r5 recenzja (4): kamera nie na rozmowcy - zdjecie mimo to z linia BLAD (nie znika)
                    Undo = ConvEnd299 });
            }
            if (kind == "turniej")
                l.Insert(0, new MStep299 { Name = "drabinka", Wait = 2.0f, Limit = 30f, When = m => _m299Clock - _m299Start > 2f, Act = m => null });
            // obserwowane przez cala misje
            if (battle || kind == "turniej" || kind == "arena")
                // 299r4 (R3-84): lista zabitych po co najmniej 2 zabiciach (dwa wpisy, lista ulozona), zdjecie do 1,2 s po ostatnim
                // 299r5 (R4-84 "kill feed - zdjecie za pozno"): okno szybkie (bramka 2 klatki), do 1 s po zabiciu, bez czyszczenia komunikatow (KeepMsgs299)
                watch.Add(new MStep299 { Name = "zabici", Quick = true, Wait = 0f, When = m => _m299 != null && _m299.Kills >= 2 && _m299.LastKill >= 0f && _m299Clock - _m299.LastKill < 0.6f, Act = m => null });
            // 299r2: koniec - tablica wyniku otwierana (gra pokazuje ja dopiero po Tab; w 299r1 zdjecie samego HUD)
            if (battle || kind == "turniej")
                watch.Add(new MStep299 { Name = "koniec", Wait = 1.5f, When = m => _m299 != null && _m299.Result, Act = ScoreOpen299, Check = ScoreShown299, Undo = ScoreClose299 });
            return l;
        }

        // ------------------------------------------------------------ 299r2: tablica wynikow, rozmowa w scenie, paski RBM

        private static Type _m299ScoreType;
        private static object _m299ScoreForce;   // poprzednia wartosc MissionGauntletBattleScore._forceScoreboardToggle (null - nie ruszana)

        /// <summary>Tablica wynikow (SPScoreboard): ToggleScoreboard(true) otwiera ja na 1 klatke - nastepny tick zamyka, gdy Tab nie trzymany
        /// (tryb "HoldShow"). Na czas zdjecia statyczne _forceScoreboardToggle = true (tryb przelacznika jak na padzie), potem wartosc z powrotem.</summary>
        private static string ScoreOpen299(Mission m)
        {
            var sb = Beh299(m, "MissionGauntletBattleScore");
            if (sb == null) return "brak MissionGauntletBattleScore";
            if (_m299ScoreForce == null) { _m299ScoreForce = RGet299(sb.GetType(), "_forceScoreboardToggle") ?? false; _m299ScoreType = sb.GetType(); }
            if (!RSet299(sb.GetType(), "_forceScoreboardToggle", true)) Log.Info(P299 + _m299Kind + ": brak _forceScoreboardToggle - tablica moze zamknac sie po 1 klatce.");
            return RCallOk299(sb, "ToggleScoreboard", true) ? null : "brak ToggleScoreboard";
        }

        private static string ScoreShown299(Mission m)
        {
            var sb = Beh299(m, "MissionGauntletBattleScore");
            var ds = sb != null ? RGet299(sb, "_dataSource") : null;
            return ds != null && Equals(RGet299(ds, "ShowScoreboard"), true) ? null : "tablica zamknieta (ShowScoreboard NIE)";
        }

        private static void ScoreClose299(Mission m)
        {
            var sb = Beh299(m, "MissionGauntletBattleScore");
            if (sb != null) RCallOk299(sb, "ToggleScoreboard", false);
            ScoreForceBack299();
        }

        private static void ScoreForceBack299()
        {
            if (_m299ScoreForce == null) return;
            if (_m299ScoreType != null) RSet299(_m299ScoreType, "_forceScoreboardToggle", _m299ScoreForce);
            _m299ScoreForce = null;
        }

        private static bool _m299Conv;

        private static bool ConvOn299()
        {
            return Campaign.Current != null && Campaign.Current.ConversationManager != null && Campaign.Current.ConversationManager.IsConversationInProgress;
        }

        /// <summary>Rozmowa w scenie: trwajaca (np. mistrz areny) albo nowa z najblizsza przyjazna postacia (najpierw nie-bohater, np. karczmarz) -
        /// MissionConversationLogic.StartConversation jak po F. Nic nie wybiera w rozmowie; Undo konczy ja.</summary>
        private static string ConvStart299(Mission m)
        {
            if (ConvOn299()) return null;
            if (Campaign.Current == null || Campaign.Current.ConversationManager == null) return "brak ConversationManager";
            var logic = Beh299(m, "MissionConversationLogic");
            if (logic == null) return "scena bez rozmow (brak MissionConversationLogic)";
            var main = Agent.Main;
            if (main == null) return "brak postaci gracza";
            Agent best = null, bestHero = null;
            float bd = float.MaxValue, bh = float.MaxValue;
            foreach (var a in m.Agents)
            {
                if (a == null || a == main || !a.IsHuman || a.State != AgentState.Active || a.HasMount || a.IsEnemyOf(main)) continue;
                var co = a.Character as CharacterObject;
                if (co == null) continue;
                float d = a.Position.DistanceSquared(main.Position);
                if (co.IsHero) { if (d < bh) { bh = d; bestHero = a; } }
                else if (d < bd) { bd = d; best = a; }
            }
            var who = best ?? bestHero;
            if (who == null) return "brak rozmowcy w scenie";
            bool ok;
            RCall299(logic, "StartConversation", out ok, who, true, false);
            if (!ok) return "brak MissionConversationLogic.StartConversation";
            _m299Conv = true;
            _m299ConvAgent = who; _m299FocusAt = -1f;
            Log.Info(P299 + _m299Kind + ": rozmowa w scenie z " + who.Name + " (" + (int)Math.Sqrt(who == best ? bd : bh) + " m).");
            return null;
        }

        private static void ConvEnd299(Mission m)
        {
            if (!_m299Conv) return;
            _m299Conv = false; _m299ConvAgent = null;
            if (ConvOn299()) Campaign.Current.ConversationManager.EndConversation();
        }

        private static void RbmBars299(Mission m, out int visible, out int all)
        {
            visible = 0; all = 0;
            var u = Beh299(m, "UnitStatusMissionView");
            var vm = u != null ? RGet299(u, "_dataSource") : null;
            var list = vm != null ? RGet299(vm, "AgentStatus") as System.Collections.IEnumerable : null;
            if (list == null) return;
            foreach (var x in list) { all++; if (x != null && !Equals(RGet299(x, "IsHidden"), true)) visible++; }
        }

        private static object EscBeh299(Mission m)
        {
            // recenzja 299: tylko menu Esc (MissionEscapeMenuView) - te sama prywatna metode maja opcje w misji (otwiera opcje i pauzuje) i BoundaryCrossingView
            foreach (var b in m.MissionBehaviors)
                if (b is TaleWorlds.MountAndBlade.View.MissionViews.MissionEscapeMenuView && RMethod299(b.GetType(), "OnEscapeMenuToggled", 1) != null) return b;
            return null;
        }

        /// <summary>299: wejscie z StewardReport618.AppTick co klatke - zegar, klatki widokow kampanii, misja, przy okazji, menu glowne. Bez pliku flagi -
        /// jedno porownanie (Flag299On pamieta brak pliku).</summary>
        private static void Tick299(float dt)
        {
            _m299Clock += dt;
            if (!Flag299On) return;
            try
            {
                CleanFrame299();   // 299r3 (R2-70): sluchacze komunikatow, kursor po zdjeciu z powrotem
                ViewFrame299();
                MenuTick299(dt);
                if (Campaign.Current == null) return;
                MissionTick299(dt);
                if (Mission.Current == null && (Want299("misja299") || Want299("kampania299"))) OkazjaTick299(dt);
            }
            catch (Exception e) { Stumble("Tick299", e); }
        }

        /// <summary>Z Tick299 co klatke.</summary>
        private static void MissionTick299(float dt)
        {
            var b = _m299;
            if (b == null) return;
            var m = Mission.Current;
            if (m == null || !ReferenceEquals(m, b.Mission)) { MissionEnd299(b, "misja zamknieta"); return; }
            try
            {
                string key = _m299Kind + "|" + _m299I + "|" + _m299Phase + "|" + TopNote299() + "|" + m.Mode + "|" + m.IsDeploymentFinished;
                _m299Ok = _m299Drawn.Drawn(key);
            }
            catch { _m299Ok = false; }
            _m299Acc += dt;
            if (_m299Acc < 0.1f) return;
            _m299Acc = 0f;
            try { MissionStep299(m); }
            catch (Exception e)
            {
                Stumble("MissionStep299", e);
                OffBack299();
                HangDoneIf299(_m299Kind + "-");
                var s = _m299Watching ?? (_m299Steps != null && _m299I < _m299Steps.Count ? _m299Steps[_m299I] : null);
                if (s != null) { SkipM299(s.Name, "wyjatek " + e.GetType().Name); try { if (s.Undo != null) s.Undo(m); } catch { } }
                if (_m299Watching != null) _m299Watching = null; else _m299I++;
                _m299Phase = 0;
            }
        }

        private static void MissionStep299(Mission m)
        {
            if (m.CurrentState != Mission.State.Continuing) return;
            if (_m299Steps == null)
            {
                _m299Kind = Kind299(m);
                _m299Steps = MissionSteps299(_m299Kind, out _m299Watch);
                _m299I = 0; _m299Phase = 0;
                Log.Info(P299 + "misja " + m.SceneName + " - rodzaj " + _m299Kind + ", krokow " + _m299Steps.Count + " + obserwowane " + _m299Watch.Count + " (zrobione wczesniej pomijane).");
                // 299r4 (R3-83 "misja w scenie dluzsza"): w biegu B scene konczyl CrashScribe po 3-7 s, zanim powstaly scena-opcje / -esc / -rbm-status
                if ((_m299Kind == "scena" || _m299Kind == "arena") && !_v299Run && !_v299MisWant)
                {
                    _m299CsHold = CsHoldShort299();
                    Log.Info(P299 + _m299Kind + ": autotest CrashScribe " + (_m299CsHold ? "wstrzymany na czas krokow zdjec (najwyzej 60 s)" : "NIE wstrzymany (etap " + (CsStage299() ?? "-") + ")") + ".");
                }
            }
            if (_m299CsHold && (_m299I >= _m299Steps.Count || _m299Clock - _m299Start > 60f))
            {
                _m299CsHold = false;
                CsRelease299(_m299I >= _m299Steps.Count ? "kroki zdjec " + _m299Kind + " skonczone" : "kroki zdjec " + _m299Kind + " - limit 60 s");
            }
            // obserwowane: zdjecie w biegu (miedzy krokami - gdy zaden krok nie ma otwartego okna)
            if (_m299Watching == null && _m299Phase == 0)
                foreach (var w in _m299Watch)
                {
                    string k = _m299Kind + "-" + w.Name;
                    if (_m299Done.Contains(k)) continue;
                    if (w.When != null && !w.When(m)) continue;
                    // 299r2: obserwowane tez maja Act (np. koniec - otwarcie tablicy wyniku, bo gra jej sama nie pokazuje bez Tab)
                    string wr = null;
                    try { wr = w.Act != null ? w.Act(m) : null; } catch (Exception e) { wr = "wyjatek " + e.GetType().Name; }
                    if (wr != null) { SkipM299(w.Name, wr); _m299Done.Add(k); continue; }
                    _m299Watching = w; _m299Phase = 1; _m299PhaseAt = _m299Clock;
                    _m299OpenTick = Environment.TickCount; _m299OpenFrame = _frame623;
                    _m299Drawn.Reset();
                    break;
                }
            if (_m299Watching != null) { Shoot299(m, _m299Watching, true); return; }
            if (_m299I >= _m299Steps.Count) return;
            var s = _m299Steps[_m299I];
            // 299r2: "zrobione wczesniej" tylko przed startem kroku (faza 0). W 299r1 sprawdzenie dzialalo tez w fazie 2 (-off): krok po swoim
            // zdjeciu jest juz w _m299Done, wiec indeks przeskakiwal na nastepny krok i -off robilo sie pod nazwa NASTEPNEGO kroku (misja-hud ->
            // misja-rbm-status-off, rozkazy -> tablica-off, opcje -> esc-off), nastepny krok nie byl otwierany, a Undo szlo do zlego kroku
            // (rozkazy zostawaly otwarte) - stad brak misja-hud-off/-rozkazy-off/-opcje-off, arena-hud-off, scena-hud-off i "tablica = sam HUD"
            if (_m299Phase == 0 && _m299Done.Contains(_m299Kind + "-" + s.Name)) { _m299I++; return; }
            switch (_m299Phase)
            {
                case 0:
                    if (_m299At <= 0f) _m299At = _m299Clock;
                    if (s.When != null && !s.When(m))
                    {
                        if (_m299Clock - _m299At < s.Limit) return;
                        SkipM299(s.Name, "warunek nie wystapil w " + (int)s.Limit + " s");
                        _m299I++; _m299At = 0f;
                        return;
                    }
                    // 299r1: krok, na ktorym gra zawisla w poprzednim biegu - pominiety; znacznik zawieszenia; czyste komunikaty przed zdjeciem
                    string hung = HangSkip299(_m299Kind + "-" + s.Name);
                    if (hung != null) { SkipM299(s.Name, hung); _m299I++; _m299At = 0f; return; }
                    HangStart299(_m299Kind + "-" + s.Name);
                    ClearMsgs299();
                    string r = s.Act != null ? s.Act(m) : null;
                    _m299At = 0f;
                    if (r != null) { SkipM299(s.Name, r); HangDone299(); _m299I++; return; }
                    _m299Phase = 1; _m299PhaseAt = _m299Clock;
                    _m299OpenTick = Environment.TickCount; _m299OpenFrame = _frame623;
                    _m299Drawn.Reset();
                    return;
                case 2:
                    ShootOff299(m, s);
                    return;
                case 3:
                    QuickOffOpen299(m, s);
                    return;
                default:
                    Shoot299(m, s, false);
                    return;
            }
        }

        private static void Shoot299(Mission m, MStep299 s, bool watch)
        {
            float el = _m299Clock - _m299PhaseAt;
            string kind = _m299Kind + "-" + s.Name;
            bool take;
            if (s.Quick)
            {
                int ms = unchecked(Environment.TickCount - _m299OpenTick);
                int frames = unchecked(_frame623 - _m299OpenFrame);
                // 299r3 (R2-69 "misja-esc przy animacji"): zdjecie, gdy warunek widoku (np. 3 przyciski w pelni widoczne) i spokojne klatki;
                // najpozniej po 900 ms (autotest CrashScribe zamyka menu Esc po ok. 1 s) - wtedy sprawdzenie nizej (ponowne otwarcie albo POMINIETE)
                string pre = null;
                try { pre = s.Check != null ? s.Check(m) : null; } catch { pre = "?"; }
                take = (pre == null && frames >= DrawnFrames623 && ms >= DrawnMinMs623) || ms >= (s.HoldMs > 0 ? s.HoldMs : 900);
                // 299r4 (R3-83): okno zamkniete w czasie czekania (gra / autotest) - otwarte ponownie co 0,8 s
                if (!take && s.HoldMs > 0 && pre != null && pre.IndexOf("zamkniete", StringComparison.Ordinal) >= 0 && s.Act != null && unchecked(Environment.TickCount - _m299Reopen) >= 800)
                {
                    _m299Reopen = Environment.TickCount;
                    try { s.Act(m); } catch (Exception e) { Stumble("Mission299 ponowne otwarcie " + s.Name, e); }
                }
            }
            else
            {
                take = el >= s.Wait && _m299Ok;
                if (!take && el >= s.Wait + 8f)
                {
                    SkipM299(s.Name, "stan nie wyrenderowany w " + (int)(s.Wait + 8f) + " s");
                    EndStep299(m, s, watch);
                    return;
                }
            }
            if (!take) return;
            if (watch && s.When != null && s.Name == "rozmowa" && !s.When(m)) { SkipM299(s.Name, "rozmowa skonczona przed zdjeciem"); EndStep299(m, s, watch); return; }
            // 299r2: widok na ekranie? Raz nie - ponowne otwarcie (Act) i czekanie od nowa; drugi raz - POMINIETE (bez zdjecia samego HUD)
            string vis = null;
            string softNote = null;
            string skipName = _m299Phase == 4 ? s.Name + "-off" : s.Name;   // 299r3 recenzja (4): POMINIETE w fazie 4 pod nazwa -off
            try { vis = s.Check != null ? s.Check(m) : null; } catch (Exception e) { vis = "sprawdzenie: wyjatek " + e.GetType().Name; }
            if (vis != null)
            {
                if (!s.Retried && s.Act != null && s.HoldMs == 0)
                {
                    s.Retried = true;
                    string r2 = null;
                    try { r2 = s.Act(m); } catch (Exception e) { r2 = "wyjatek " + e.GetType().Name; }
                    Log.Info(P299 + kind + (_m299Phase == 4 ? "-off" : "") + ": widoku nie widac (" + vis + ") - ponowne otwarcie" + (r2 != null ? " nieudane: " + r2 : "") + ".");
                    if (r2 == null) { _m299PhaseAt = _m299Clock; _m299OpenTick = Environment.TickCount; _m299OpenFrame = _frame623; _m299Drawn.Reset(); return; }
                }
                string soft = "brak";
                try { soft = s.Soft != null ? s.Soft(m) : "brak"; } catch (Exception e) { soft = "wyjatek " + e.GetType().Name; }
                if (soft != null)
                {
                    SkipM299(skipName, (s.HoldMs > 0 ? "BLAD (R3-83): warunek widoku nie spelniony w " + (s.HoldMs / 1000) + " s - bez zdjecia (" : "widoku nie widac na ekranie (") + vis + ")");
                    EndStep299(m, s, watch);
                    return;
                }
                softNote = "warunek pelny nie spelniony: " + vis + " - zdjecie mimo to (widok otwarty)";
                Log.Info(P299 + kind + (_m299Phase == 4 ? "-off" : "") + ": " + softNote + ".");
            }
            bool keep = watch && s.Name == "zabici";
            if (keep)
            {
                // 299r5 (R4-84): zabicie starsze niz 1 s - czekamy na nastepne (zdjecie listy zabitych tylko swieze)
                if (_m299 != null && _m299Clock - _m299.LastKill > 1.0f) { _m299Watching = null; _m299Phase = 0; return; }
                KeepMsgs299 = true;
            }
            bool primed;
            try { primed = Prime299("m|" + kind + (_m299Phase == 4 ? "-off" : ""), false, s.Quick); }
            finally { if (keep) KeepMsgs299 = false; }
            if (!primed) return;
            // 299r5 recenzja (8): bramka trwala - zabicie starsze niz 1 s po bramce, czekamy na nastepne (wczesniej zdjecie do ok. 1,6 s po zabiciu)
            if (keep && _m299 != null && _m299Clock - _m299.LastKill > 1.0f) { _m299Watching = null; _m299Phase = 0; return; }
            if (softNote != null) PixReport299(kind + (_m299Phase == 4 ? "-off" : "") + "\tBLAD\t" + softNote);   // 299r5 (R4-84); bramka wyzej: 299r1/299r3 czysta klatka (w misji bez myszy)
            if (_m299Phase == 4)
            {
                // 299r3 (R2-71): para -off okna szybkiego (menu Esc) - ten sam stan, warstwa globalna wylaczona
                Log.Info(P299 + "zdjecie " + kind + "-off (warstwa globalna wylaczona, ponowne otwarcie" + (softNote != null ? "; " + softNote : "") + "): " + Shot(kind + "-off") + ".");
                OffBack299();
                EndStep299(m, s, false);
                return;
            }
            string note = null;
            try { note = s.Note != null ? s.Note(m) : null; } catch { note = null; }
            if (softNote != null) note = note != null ? note + "; " + softNote : softNote;
            if (keep) KeepMsgs299 = true;
            try { Log.Info(P299 + "zdjecie " + kind + " (ekran " + TopNote299() + ", tryb misji " + m.Mode + (_m299 != null ? ", zabitych " + _m299.Kills + ", " + (int)((_m299Clock - _m299.LastKill) * 1000f) + " ms po zabiciu" : "") + (note != null ? ", " + note : "") + ")" + _m299Drawn.Note + ": " + Shot(kind, !keep) + "."); }
            finally { KeepMsgs299 = false; }
            _m299Done.Add(kind);
            // 299r3 (R2-71): okno szybkie (menu Esc) - para -off: zamkniecie, warstwa globalna wylaczona, ponowne otwarcie (faza 3), zdjecie (faza 4)
            if (!watch && s.Quick && !s.NoOff && MisOffFor299(s.Name) && s.Undo != null)
            {
                try { s.Undo(m); } catch (Exception e) { Stumble("Mission299 zamkniecie przed -off " + s.Name, e); }
                GlobalSkin299(0);
                _m299OffOn = true;
                _m299Phase = 3; _m299PhaseAt = _m299Clock;
                _m299Drawn.Reset();
                s.Retried = false;
                return;
            }
            // recenzja 299: -off (warstwa globalna wylaczona) takze w misji - kroki zwykle (nie Quick, nie obserwowane: okno trwa)
            if (!watch && !s.Quick && !s.NoOff && MisOffFor299(s.Name))
            {
                GlobalSkin299(0);
                _m299OffOn = true;
                _m299Phase = 2; _m299PhaseAt = _m299Clock;
                _m299Drawn.Reset();
                return;
            }
            EndStep299(m, s, watch);
        }

        /// <summary>299r3 faza 3: okno szybkie otwarte ponownie przy wylaczonej warstwie globalnej (0,4 s po zamknieciu) - dalej faza 4 (zdjecie jak faza 1).</summary>
        private static void QuickOffOpen299(Mission m, MStep299 s)
        {
            if (_m299Clock - _m299PhaseAt < 0.4f) return;
            string r = null;
            try { r = s.Act != null ? s.Act(m) : null; } catch (Exception e) { r = "wyjatek " + e.GetType().Name; }
            if (r != null) { SkipM299(s.Name + "-off", "ponowne otwarcie: " + r); OffBack299(); EndStep299(m, s, false); return; }
            _m299Phase = 4; _m299PhaseAt = _m299Clock;
            _m299OpenTick = Environment.TickCount; _m299OpenFrame = _frame623;
            _m299Drawn.Reset();
        }

        // ------------------------------------------------------------ 299r3: kamera RBM i pasek rozkazow

        private static TaleWorlds.Engine.Camera _m299Cam;
        private static string _m299CamNote;

        private static object _m299RbmVm, _m299RbmCamOld;   // 299r3 recenzja: UnitStatusVM i jego kamera sprzed podmiany

        /// <summary>299r3 (R2-69): kamera specjalna MissionScreen.CustomCamera 20 m od srodka najwiekszej grupy wlasnych ludzi (18 m w tyl od wroga, 9 m w gore),
        /// patrzy na nia. Recenzja (RBM.dll UnitStatusVM.RefreshAgentStatus): pasek widoczny, gdy agent do 100 m od GRACZA (Agent.Main; bez niego od kamery)
        /// i przed kamera, a kamera to UnitStatusVM._camera (MissionScreen.CombatCamera z konstruktora, nie CustomCamera) - wiec: grupa liczona tylko
        /// z ludzi do 95 m od gracza, a _camera chwilowo podmieniona na nasza (paski w miejscu ludzi na zdjeciu). Undo zdejmuje obie.</summary>
        private static void RbmCamera299(Mission m)
        {
            try
            {
                var ms = ScreenManager.TopScreen as TaleWorlds.MountAndBlade.View.Screens.MissionScreen;
                if (ms == null || m.PlayerTeam == null) { _m299CamNote = "bez zmiany (brak MissionScreen)"; return; }
                var mainA = Agent.Main;
                var from = mainA != null ? mainA.Position : (ms.CombatCamera != null ? ms.CombatCamera.Position : TaleWorlds.Library.Vec3.Zero);
                var groups = new Dictionary<object, List<Agent>>();
                TaleWorlds.Library.Vec3 enemy = TaleWorlds.Library.Vec3.Zero;
                int en = 0;
                foreach (var a in m.Agents)
                {
                    if (a == null || !a.IsHuman || !a.IsActive()) continue;
                    if (a.Team == m.PlayerTeam)
                    {
                        if (a == Agent.Main) continue;
                        if (a.Position.Distance(from) > 95f) continue;   // RBM: pasek tylko do 100 m od gracza
                        object k = (object)a.Formation ?? "brak";
                        List<Agent> l;
                        if (!groups.TryGetValue(k, out l)) groups[k] = l = new List<Agent>();
                        l.Add(a);
                    }
                    else if (a.Team != null && a.Team.IsEnemyOf(m.PlayerTeam)) { enemy += a.Position; en++; }
                }
                List<Agent> best = null;
                foreach (var g in groups.Values) if (best == null || g.Count > best.Count) best = g;
                if (best == null || best.Count == 0) { _m299CamNote = "bez zmiany (brak wlasnych ludzi)"; return; }
                var c = TaleWorlds.Library.Vec3.Zero;
                foreach (var a in best) c += a.Position;
                c = c * (1f / best.Count);
                var dir = en > 0 ? (enemy * (1f / en) - c) : new TaleWorlds.Library.Vec3(1f, 0f, 0f);
                dir.z = 0f;
                if (dir.Length < 0.1f) dir = new TaleWorlds.Library.Vec3(1f, 0f, 0f);
                dir.Normalize();
                var pos = c - dir * 18f + new TaleWorlds.Library.Vec3(0f, 0f, 9f);
                if (_m299Cam == null) _m299Cam = TaleWorlds.Engine.Camera.CreateCamera();
                _m299Cam.LookAt(pos, c + new TaleWorlds.Library.Vec3(0f, 0f, 1f), new TaleWorlds.Library.Vec3(0f, 0f, 1f));
                _m299Cam.SetFovVertical(65f * (float)Math.PI / 180f, TaleWorlds.Engine.Screen.AspectRatio, 0.065f, 12500f);
                ms.CustomCamera = _m299Cam;
                // RBM liczy pozycje paskow i "przed kamera" z UnitStatusVM._camera - na czas zdjecia nasza kamera
                var u = Beh299(m, "UnitStatusMissionView");
                var vm = u != null ? RGet299(u, "_dataSource") : null;
                string swap = "bez podmiany kamery RBM";
                if (vm != null)
                {
                    if (_m299RbmVm == null || !ReferenceEquals(_m299RbmVm, vm)) { _m299RbmVm = vm; _m299RbmCamOld = RGet299(vm, "_camera"); }
                    swap = RSet299(vm, "_camera", _m299Cam) ? "kamera RBM podmieniona" : "brak UnitStatusVM._camera";
                }
                _m299CamNote = (int)(pos - c).Length + " m od grupy " + best.Count + " ludzi (do 95 m od gracza), " + swap;
                Log.Info(P299 + _m299Kind + ": kamera RBM " + _m299CamNote + ".");
            }
            catch (Exception e) { Stumble("RbmCamera299", e); _m299CamNote = "blad " + e.GetType().Name; }
        }

        private static void RbmCameraBack299(Mission m)
        {
            try
            {
                var ms = ScreenManager.TopScreen as TaleWorlds.MountAndBlade.View.Screens.MissionScreen;
                if (ms != null && _m299Cam != null && ReferenceEquals(ms.CustomCamera, _m299Cam)) ms.CustomCamera = null;
            }
            catch (Exception e) { Stumble("RbmCameraBack299", e); }
            try
            {
                if (_m299RbmVm != null && _m299RbmCamOld != null && ReferenceEquals(RGet299(_m299RbmVm, "_camera"), _m299Cam)) RSet299(_m299RbmVm, "_camera", _m299RbmCamOld);
            }
            catch (Exception e) { Stumble("RbmCameraBack299 _camera", e); }
            _m299RbmVm = null; _m299RbmCamOld = null;
            _m299CamNote = null;
        }

        /// <summary>299r3 (R2-69): pasek rozkazow - najpierw jak gra (OpenToggleOrder), a gdy gra odmawia (bohater prowadzony przez AI autotestu,
        /// brak oddzialow pod nim) - bezposrednio: OrderController.SelectAllFormations, PopulateOrderSets, Mission.IsOrderMenuOpen, IsToggleOrderShown,
        /// TroopController.UpdateTroops, SetActiveOrders, OnOrderShownToggle (to ostatnie wlacza warstwe i OrderTroopPlacer). null - otwarte.</summary>
        private static string OrderOpen299(Mission m, object vm)
        {
            try
            {
                var oc = m.PlayerTeam != null ? m.PlayerTeam.PlayerOrderController : null;
                if (oc == null) return "brak PlayerOrderController";
                if (oc.SelectedFormations.Count == 0) oc.SelectAllFormations();
                bool ok;
                RCall299(vm, "OpenToggleOrder", out ok, false, false);
                if (Equals(RGet299(vm, "IsToggleOrderShown"), true)) return null;
                RCall299(vm, "PopulateOrderSets", out ok);
                m.IsOrderMenuOpen = true;
                if (!RSet299(vm, "IsToggleOrderShown", true)) return "brak IsToggleOrderShown";
                var tc = RGet299(vm, "TroopController");
                if (tc != null) RCall299(tc, "UpdateTroops", out ok);
                RCall299(vm, "SetActiveOrders", out ok);
                RCall299(vm, "OnOrderShownToggle", out ok);
                Log.Info(P299 + _m299Kind + ": rozkazy otwarte bezposrednio (gra odmowila OpenToggleOrder - bohater prowadzony przez AI albo bez oddzialow; zaznaczone formacje " + oc.SelectedFormations.Count + ").");
                return null;
            }
            catch (Exception e) { return "wyjatek " + e.GetType().Name + " przy otwarciu rozkazow"; }
        }

        /// <summary>Faza 2 kroku: zdjecie -off po wyrenderowaniu bez warstwy globalnej (najwyzej 8 s), potem warstwa jak w MCM i koniec kroku.</summary>
        private static void ShootOff299(Mission m, MStep299 s)
        {
            float el = _m299Clock - _m299PhaseAt;
            string kind = _m299Kind + "-" + s.Name + "-off";
            if (el < 1.2f || !_m299Ok && el < 8f) return;
            // 299r2: -off tylko, gdy widok kroku dalej na ekranie (para w tym samym stanie - kryt-r1 A3)
            string vis = null;
            try { vis = s.Check != null ? s.Check(m) : null; } catch (Exception e) { vis = "wyjatek " + e.GetType().Name; }
            if (vis != null) { SkipM299(s.Name + "-off", "widok zamknal sie przed zdjeciem -off (" + vis + ")"); OffBack299(); EndStep299(m, s, false); return; }
            if (_m299Ok) Log.Info(P299 + "zdjecie " + kind + " (warstwa globalna wylaczona)" + _m299Drawn.Note + ": " + Shot(kind) + ".");
            else SkipM299(s.Name + "-off", "widok bez warstwy nie stanal w 8 s");
            OffBack299();
            EndStep299(m, s, false);
        }

        private static void OffBack299()
        {
            if (!_m299OffOn) return;
            _m299OffOn = false;
            GlobalSkin299(-1);
        }

        private static void EndStep299(Mission m, MStep299 s, bool watch)
        {
            try { if (s.Undo != null) s.Undo(m); } catch (Exception e) { Stumble("Mission299 Undo " + s.Name, e); }
            OffBack299();   // 299r3: warstwa globalna zawsze z powrotem (takze po -off okna szybkiego)
            if (!watch) HangDone299();
            if (watch) { _m299Done.Add(_m299Kind + "-" + s.Name); _m299Watching = null; }   // obserwowane raz (pominiete tez)
            else _m299I++;
            _m299Phase = 0;
        }

        // ------------------------------------------------------------ przy okazji: ekrany po bitwie (lup, okup, jency) i sceny

        private static readonly HashSet<string> _ok299Done = new HashSet<string>();
        private static readonly Steady623 _ok299Drawn = new Steady623();
        private static string _ok299Key;
        private static float _ok299Since;
        private static int _ok299Tick;

        private static void OkazjaGameEnd299() { _ok299Key = null; _ok299Drawn.Reset(); }

        /// <summary>299r4 (R3-85): zestaw bojowy z ekranow po bitwie zdjety, gdy mapa na wierzchu bez ekranu lupu / druzyny od 4 s i spotkanie
        /// (PlayerEncounter - menu po bitwie przed lupem) skonczone albo zdjecie okazja-druzyna-loot juz jest (recenzja (6)); zapas 180 s.</summary>
        private static void OkazjaKitBack299()
        {
            if (_kitPend299 && Mission.Current == null)
            {
                _kitPend299 = false;
                var gs = Game.Current != null ? Game.Current.GameStateManager : null;
                string top = gs != null && gs.ActiveState != null ? gs.ActiveState.GetType().Name : "-";
                Kit299Apply("ekrany po bitwie (okazja), stan " + top);
                if (_kit299Old != null) { _kitOk299 = true; _kitOkQuiet299 = -1f; _kitOkStart299 = _m299Clock; }
            }
            if (!_kitOk299) return;
            bool enc = false;
            try { enc = TaleWorlds.CampaignSystem.Encounters.PlayerEncounter.Current != null; } catch { }
            if (enc && !_ok299Done.Contains("okazja-druzyna-loot") && _m299Clock - _kitOkStart299 < 180f) { _kitOkQuiet299 = -1f; return; }
            var gsm = Game.Current != null ? Game.Current.GameStateManager : null;
            var st = gsm != null ? gsm.ActiveState : null;
            if (!(st is MapState) || Mission.Current != null) { _kitOkQuiet299 = -1f; return; }
            if (_kitOkQuiet299 < 0f) { _kitOkQuiet299 = _m299Clock; return; }
            if (_m299Clock - _kitOkQuiet299 < 4f) return;
            _kitOk299 = false;
            Kit299Back("ekrany po bitwie zamkniete");
        }

        /// <summary>Z AppTick w kampanii: ekran lupu / druzyny w trybie innym niz zwykly albo scena (SceneNotification) otwarte przez gre - zdjecie raz na tryb.</summary>
        private static void OkazjaTick299(float dt)
        {
            OkazjaKitBack299();
            if (_v299Run || _scrRun624 || _shotRun || _shotStage >= 200 && _shotStage < 210) { _ok299Key = null; return; }   // nasze wlasne otwarcia - nie "przy okazji"
            var gsm = Game.Current != null ? Game.Current.GameStateManager : null;
            if (gsm == null || gsm.ActiveState == null) return;
            string kind = null;
            try
            {
                var st = gsm.ActiveState;
                if (st is InventoryState)
                {
                    string mode = Convert.ToString(RGet299(st, "InventoryMode")) ?? "";
                    if (mode.Length > 0 && mode != "Default") kind = "okazja-ekwipunek-" + mode.ToLowerInvariant();
                }
                else if (st is PartyState)
                {
                    var logic = RGet299(st, "PartyScreenLogic");
                    string mode = Convert.ToString(RGet299(st, "PartyScreenMode") ?? (logic != null ? RGet299(logic, "PartyScreenMode") : null)) ?? "";
                    if (mode.Length > 0 && mode != "Normal") kind = "okazja-druzyna-" + mode.ToLowerInvariant();
                }
                if (kind == null && MBInformationManager.GetIsAnySceneNotificationActive() == true) kind = "okazja-scena";
            }
            catch { kind = null; }
            if (kind == null || _ok299Done.Contains(kind)) { _ok299Key = null; return; }
            if (kind != _ok299Key) { _ok299Key = kind; _ok299Since = _m299Clock; _ok299Tick = Environment.TickCount; _ok299Drawn.Reset(); }
            bool drawn = _ok299Drawn.Drawn(kind + "|" + TopNote299());
            int ms = unchecked(Environment.TickCount - _ok299Tick);
            bool quick = kind == "okazja-scena";   // scene zamyka autotest po 1 s
            if (quick ? (drawn || ms >= 700) : (drawn && _m299Clock - _ok299Since >= 0.6f))
            {
                if (!Prime299("ok|" + kind, !quick, quick)) return;   // 299r4 (R3-81): komunikaty, zwoje, dymki i kursor tuz przed zdjeciem
                _ok299Done.Add(kind);
                Log.Info(P299 + "zdjecie przy okazji " + kind + " (ekran " + TopNote299() + "): " + Shot(kind) + ".");
            }
        }

        // ------------------------------------------------------------ menu glowne i ekran ladowania (slowo menu299)

        private static bool _menu299Done, _load299Done, _menu299Off;
        private static int _menu299OffStep;   // 0 - jeszcze nie, 1 - warstwa wylaczona (czekamy), 2 - zrobione / pominiete
        private static int _menu299Clean;     // 299r1: czyszczenie komunikatow i kursora w menu glownym (0, 1, 2)
        private static float _menu299Since = -1f, _load299Since = -1f, _menu299OffAt;
        private static readonly Steady623 _menu299Drawn = new Steady623();

        /// <summary>Z AppTick poza kampania: zdjecie menu glownego (3 s po wejsciu, przed wczytaniem zapisu przez autotest po 8 s) i ekranu ladowania.</summary>
        private static void MenuTick299(float dt)
        {
            if (_menu299Done && _load299Done && _menu299OffStep != 1) return;
            if (!Flag299On || !Want299("menu299")) return;
            var gsm = GameStateManager.Current;
            var st = gsm != null ? gsm.ActiveState : null;
            // recenzja 299: menu-glowne-off - 1,2 s po zdjeciu w stylu warstwa globalna wylaczona, zdjecie, warstwa z powrotem; przed 7,5 s od wejscia
            // (autotest wczytuje zapis po 8 s); ladowanie albo wyjscie z menu - cofniecie i POMINIETE
            if (_menu299OffStep == 1)
            {
                bool inMenu = st is InitialState && Game.Current == null;
                bool drawn = inMenu && _menu299Drawn.Drawn("menu-off|" + TopNote299());
                if (!inMenu || _m299Clock - _menu299Since > 7.5f)
                {
                    MenuOffBack299();
                    _menu299OffStep = 2;
                    SkipK299("menu-glowne-off", inMenu ? "menu bez warstwy nie stanelo przed 7,5 s" : "menu glowne zamkniete przed zdjeciem -off");
                }
                else if (drawn && _m299Clock - _menu299OffAt >= 1.2f)
                {
                    Log.Info(P299 + "zdjecie menu-glowne-off (warstwa globalna wylaczona)" + _menu299Drawn.Note + ": " + Shot("menu-glowne-off") + ".");
                    MenuOffBack299();
                    _menu299OffStep = 2;
                }
                if (_menu299Done && _load299Done && _menu299OffStep != 1) return;
            }
            if (!_menu299Done)
            {
                if (st is InitialState && Game.Current == null)
                {
                    if (_menu299Since < 0f) { _menu299Since = _m299Clock; _menu299Drawn.Reset(); _menu299Clean = 0; }
                    // 299r1: kursor poza przyciskami po wejsciu; komunikaty (CrashScribe / RBM / UIExtenderEx) czyszczone tuz przed zdjeciem (Prime299)
                    if (_menu299Clean == 0) { _menu299Clean++; ClearMsgs299(); MouseAway299(); }
                    bool drawn = _menu299Drawn.Drawn("menu|" + TopNote299());
                    if (_m299Clock - _menu299Since >= 3f && drawn && Prime299("menu-glowne"))
                    {
                        _menu299Done = true;
                        Log.Info(P299 + "zdjecie menu-glowne (po " + (int)(_m299Clock - _menu299Since) + " s, ekran " + TopNote299() + ")" + _menu299Drawn.Note + ": " + Shot("menu-glowne") + ".");
                        if (_menu299OffStep == 0 && Off299 && _m299Clock - _menu299Since < 5.5f)
                        {
                            GlobalSkin299(0);
                            _menu299Off = true;
                            _menu299OffStep = 1;
                            _menu299OffAt = _m299Clock;
                            _menu299Drawn.Reset();
                        }
                    }
                    else if (_m299Clock - _menu299Since > 7f)
                    {
                        _menu299Done = true;
                        SkipK299("menu-glowne", "menu glowne nie stanelo przed 7 s (autotest wczytuje zapis po 8 s)");
                    }
                }
                else _menu299Since = -1f;
            }
            if (!_load299Done)
            {
                bool loading = false;
                try { loading = TaleWorlds.Engine.LoadingWindow.IsLoadingWindowActive; } catch { }
                if (loading)
                {
                    if (_menu299OffStep == 1) { MenuOffBack299(); _menu299OffStep = 2; SkipK299("menu-glowne-off", "ladowanie zaczelo sie przed zdjeciem -off"); }
                    if (_load299Since < 0f) _load299Since = _m299Clock;
                    if (_m299Clock - _load299Since >= 1.0f)
                    {
                        _load299Done = true;
                        Log.Info(P299 + "zdjecie menu-ladowanie (ekran ladowania " + (int)(_m299Clock - _load299Since) + " s): " + Shot("menu-ladowanie") + ".");
                    }
                }
                else _load299Since = -1f;
            }
        }

        private static void MenuOffBack299()
        {
            if (!_menu299Off) return;
            _menu299Off = false;
            GlobalSkin299(-1);
        }
    }
}
