using System;
using System.Collections.Generic;
using System.IO;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>
    /// 299r3-misja: HUD I EKRANY BITWY W STYLU B (krytyka kryt-r2 R2-17..R2-20):
    ///   R2-17 (Skin299Mission.Hud.cs) - Posture/Stamina RBM na plycie skory w ramie zelaza z mosiezna listwa, paski w korytach zelaza, wypelnienie mech
    ///         #3f6b2a / ochra #a8833e, liczby skrocone (5.5k), grupa 16 j. od krawedzi ekranu; paski wroga RBM u gory w tych samych korytach; gorny pasek
    ///         sil w ramie zelaza z mosiezna listwa (ochra - nasi, wosk #8a1a14 - wrog), male herby w zelaznych pierscieniach; lista zabitych na ciemnej
    ///         skorze z obwodka zelaza i listwa strony, ikony w sepii; ikony zbroi RBM w palecie B na skorzanym pasie 16 j. od prawej krawedzi.
    ///   R2-18 (Skin299Mission.Scoreboard.cs) - tablica wynikow i koniec bitwy: arkusz ciemnej skory w ramie B 16 j. od gory i dolu ekranu, tabliczki stron
    ///         z herbem strony w mosieznym medalionie (wielkie proporce konca bitwy zdjete), separatory 1 j., liczby w kosci, straty czerwien, zyski mech,
    ///         Victory/Defeat/Retreat na kartuszu, nagrody ('You gained ... renown') na tabliczkach pergaminu.
    ///   R2-19 (Skin299Mission.Deploy.cs) - szyk przed bitwa: karty formacji z pergaminu B w ramie zelaza (puste - skora, napis kapitalikami), numer na
    ///         mosieznym medalionie, plakietka klasy w skorze, panel portretow w ramce mosieznej, Posture/Stamina i ikony zbroi ukryte, pas Ready/Reset wyzej.
    ///   R2-20 (Skin299Mission.Rbm.cs) - paski zycia RBM nad glowami: ukryte bez linii widzenia (promien kamera-glowa) i w scenach cywilnych, rama zelaza
    ///         1 j. (9-slice 1 texel), wypelnienie matowe mech/krew. Latka Harmony na UnitStatusVM.Tick wpinana PO STARCIE MISJI (nie w OnSubModuleLoad).
    /// DROGA: tylko zmiany w czasie dzialania na zywym drzewie widzetow misji z ZAPISEM (Rec: wartosci widzetow, klony pedzli, nasze widzety Id
    /// "ArmScr624_m299_..."). Prefaby, pedzle fabryki i VM gry nietkniete. Grafika wlasna Images/Misja299 (tools/stylB/misja/misja.py).
    /// Klucz: NewSkins299 (MCM) i styl B (pasek mapy 6..9). Off, koniec misji, wyjscie z gry - kazda zmiana z zapisu z powrotem, nasze widzety zdjete.
    /// 8 potkniec - wszystko z powrotem i koniec do konca sesji. Wpiecie: SubModuleMain.Global299Tick (jedna linia).
    /// </summary>
    internal static partial class Skin299Mission
    {
        internal const string P = "Misja B (299r4): ";
        internal const string OurId = "ArmScr624_m299_";

        internal static readonly Color Bone = Color.ConvertStringToColor("#EAD6A2FF");
        internal static readonly Color BrassLight = Color.ConvertStringToColor("#F6E3A8FF");
        internal static readonly Color Brass = Color.ConvertStringToColor("#D9B464FF");
        internal static readonly Color BrassMid = Color.ConvertStringToColor("#A8833EFF");
        internal static readonly Color Sepia = Color.ConvertStringToColor("#C9A46AFF");
        internal static readonly Color SepiaDark = Color.ConvertStringToColor("#4A3520FF");
        internal static readonly Color InkDark = Color.ConvertStringToColor("#2B1D12FF");
        internal static readonly Color Iron = Color.ConvertStringToColor("#1B1815FF");
        internal static readonly Color Pit = Color.ConvertStringToColor("#120D09FF");
        internal static readonly Color Gain = Color.ConvertStringToColor("#8FB35AFF");   // zysk na ciemnej skorze (mech #3f6b2a rozjasniony do kontrastu 4,5:1)
        internal static readonly Color Loss = Color.ConvertStringToColor("#C4553FFF");   // strata (krew #8e2a1a rozjasniona do kontrastu 4,5:1)
        internal static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

        private static Skin299MissionAssets _art;
        private static int _artFail;
        private static bool _dead, _mcmBroken, _lastOn = true, _inMission;
        private static int _stumbles;
        private static float _acc = 1f, _missionAge;

        // ------------------------------------------------------------ klucz

        private static bool Key()
        {
            var s = Settings.Current;
            bool on = s == null || s.NewSkins299;
            if (!_mcmBroken)
            {
                try { McmKey(ref on); }
                catch (Exception e) { _mcmBroken = true; Log.Error("Skin299Mission.Key (MCM)", e); }
            }
            if (!on) return false;
            try { return StylB299.On; } catch { return false; }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void McmKey(ref bool on)
        {
            var i = McmSettings.Instance;
            if (i != null) on = i.NewSkins299;
        }

        internal static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 8) Log.Error("Skin299Mission." + where + " (potkniecie " + _stumbles + ")", e);
            if (_stumbles >= 8 && !_dead)
            {
                _dead = true;
                Log.Info(P + "8 potkniec - HUD i ekrany bitwy w wygladzie gry do konca sesji.");
                DropAll("potkniecia");
                ReleaseArt();
            }
        }

        // ------------------------------------------------------------ klatka (SubModuleMain.Global299Tick)

        internal static void AppTick(float dt)
        {
            if (_dead) return;
            try
            {
                var m = Mission.Current;
                if (m == null)
                {
                    if (_inMission) { _inMission = false; DropAll("koniec misji"); ReleaseArt(); }
                    return;
                }
                if (!_inMission) { _inMission = true; _missionAge = 0f; _acc = 1f; _staminaLogged = false; RbmMissionStart(); }
                _missionAge += dt;
                _acc += dt;
                bool sweep = _acc >= 0.2f;
                if (sweep)
                {
                    _acc = 0f;
                    bool on = Key();
                    if (on != _lastOn) { Log.Info(P + (on ? "wlaczone." : "wylaczone - wyglad gry.")); _lastOn = on; }
                    if (!on) { DropAll("Off"); return; }
                    if (Art() == null) return;
                    Discover(ScreenManager.TopScreen);
                    // R2-20: latka paskow RBM po starcie misji (1 s po wejsciu - drzewo misji i warstwy RBM juz sa)
                    if (_missionAge > 1f) RbmEnsure();
                }
                if (!_lastOn || _art == null) return;
                FrameAll(dt, sweep);
            }
            catch (Exception e) { Stumble("AppTick", e); }
        }

        /// <summary>Wyjscie z gry: wszystko z powrotem, tekstury zwolnione.</summary>
        internal static void Shutdown()
        {
            DropAll("wyjscie");
            ReleaseArt();
        }

        private static void ReleaseArt()
        {
            try { if (_art != null) _art.Release(); } catch { }
            _art = null; _artFail = 0;
        }

        internal static Skin299MissionAssets Art()
        {
            if (_art != null || _artFail == 1) return _art;
            string why;
            _art = Skin299MissionAssets.Load(out why);
            _artFail = _art != null ? 2 : 1;
            Log.Info(P + (_art != null ? "grafika wczytana - " + _art.Note + "." : "grafika NIE wczytana - " + why + "; HUD i ekrany bitwy w wygladzie gry."));
            return _art;
        }

        internal static Sprite Spr(string name) { var a = _art; return a != null ? a.Get(name) : null; }

        // ------------------------------------------------------------ widoki misji

        /// <summary>Jeden widok (film na warstwie misji): zapisy zmian, korzen filmu (znacznik), warstwa.</summary>
        internal sealed class View
        {
            internal readonly string Name;
            internal readonly Rec R;
            internal Widget Mark;
            internal GauntletLayer Layer;
            internal bool Logged, Dead;
            internal int Stumbles;
            internal View(string name) { Name = name; R = new Rec(name); }

            internal bool Live
            {
                get
                {
                    if (Mark == null || Layer == null || Layer.UIContext == null) return false;
                    var root = Layer.UIContext.Root;
                    for (Widget p = Mark; p != null; p = p.ParentWidget) if (ReferenceEquals(p, root)) return true;
                    return false;
                }
            }

            internal void Stumble(string where, Exception e)
            {
                Stumbles++;
                if (Stumbles <= 4) Log.Error("Skin299Mission[" + Name + "]." + where + " (potkniecie " + Stumbles + ")", e);
                if (Stumbles >= 8 && !Dead)
                {
                    Dead = true;
                    Log.Info(P + Name + ": 8 potkniec - ten widok w wygladzie gry do konca sesji.");
                    try { R.Restore("potkniecia"); } catch { }
                    Mark = null; Layer = null;
                }
            }
        }

        private static readonly View _hud = new View("Posture/Stamina RBM");
        private static readonly View _armor = new View("ikony zbroi RBM");
        private static readonly View _feed = new View("lista zabitych");
        private static readonly View _board = new View("tablica wynikow");
        private static readonly View _deploy = new View("szyk");
        private static readonly View _order = new View("panel rozkazow");
        private static readonly View[] _views = { _hud, _armor, _feed, _board, _deploy, _order };

        private static void DropAll(string why)
        {
            for (int i = 0; i < _views.Length; i++)
            {
                var v = _views[i];
                try { v.R.Restore(why); } catch (Exception e) { Log.Error("Skin299Mission.Drop " + v.Name, e); }
                v.Mark = null; v.Layer = null; v.Logged = false;
            }
            try { _dupRec.Restore(why); } catch (Exception e) { Log.Error("Skin299Mission.Drop duplikat", e); }
            _dupRec.Root = null; _dupLogged = false;
            ForgetHud(); ForgetBoard(); ForgetDeploy(); ForgetOrder();
            _kind.Clear(); _noneUntil.Clear();
            try { RbmOff(why); } catch (Exception e) { Log.Error("Skin299Mission.RbmOff", e); }
        }

        private static readonly List<Widget> _scan = new List<Widget>();

        // 299r4 R3-24: rodzaje korzeni prefabow (klasyfikacja raz na korzen - zestaw dzieci filmu staly)
        private const int KNone = 0, KHud = 1, KArmor = 2, KFeed = 3, KBoard = 4, KDeploy = 5, KOrder = 6, KCount = 7;
        private static readonly Dictionary<Widget, int> _kind = new Dictionary<Widget, int>();
        // r4b (recenzja: KNone zapamietane na cala misje): korzen bez rozpoznanego widoku sprawdzany ponownie co 2 s (listy panelu rozkazow
        // i innych filmow wypelniaja sie po utworzeniu filmu); tu czas misji, po ktorym wolno znow klasyfikowac
        private static readonly Dictionary<Widget, float> _noneUntil = new Dictionary<Widget, float>();
        private const float NoneRecheck = 2f;
        private static readonly Widget[] _found = new Widget[KCount];
        private static readonly GauntletLayer[] _foundLayer = new GauntletLayer[KCount];
        private static readonly List<Widget> _cls = new List<Widget>();
        private static bool _diagLogged;

        /// <summary>Przeglad warstw ekranu misji (co 0,2 s). 299r4 R3-24 (przyczyna "skorka misji w ogole nie dziala"): dziecko UIContext.Root to
        /// WEZEL FILMU GauntletMovie (_movieRootNode, zwykly Widget), a korzen PREFABU (ScoreboardScreenWidget, OrderOfBattleScreenWidget, Widget
        /// CombatUI z paskami FillBar RBM, Widget PlayerArmorStatus z ikonami, Widget z SingleplayerGeneralKillFeedWidget) jest jego dzieckiem -
        /// r3 sprawdzal poziom wyzej i nie znajdowal niczego. Teraz klasyfikowany jest kazdy korzen prefabu (i dla pewnosci sam wezel filmu);
        /// znacznik widoku = korzen prefabu (jak zakladaja HudFrame/ArmorFrame/FeedFrame/BoardFrame/DeploySweep/OrderFrame). Bez nazw warstw
        /// (RBM uzywa "GauntletLayer"). Widok, ktorego film zniknal - zapisy z powrotem.</summary>
        private static void Discover(ScreenBase top)
        {
            for (int i = 0; i < KCount; i++) { _found[i] = null; _foundLayer[i] = null; }
            _hudDup.Clear();
            if (_kind.Count > 256) { _kind.Clear(); _noneUntil.Clear(); }
            var ls = top != null ? top.Layers : null;
            if (ls != null)
                for (int i = 0; i < ls.Count; i++)
                {
                    var g = ls[i] as GauntletLayer;
                    var root = g != null && g.UIContext != null ? g.UIContext.Root : null;
                    if (root == null || g.Name == "AgentStatusLayer") continue;
                    for (int k = 0; k < root.ChildCount; k++)
                    {
                        var mv = root.GetChild(k);
                        if (mv == null || Scr624Ctx.IsOurs(mv)) continue;
                        Found(mv, g);
                        for (int j = 0; j < mv.ChildCount; j++)
                        {
                            var pr = mv.GetChild(j);
                            if (pr != null && !Scr624Ctx.IsOurs(pr)) Found(pr, g);
                        }
                    }
                }
            StaminaDiag(ls);
            Bind(_hud, _found[KHud], _foundLayer[KHud]);
            Bind(_armor, _found[KArmor], _foundLayer[KArmor]);
            Bind(_feed, _found[KFeed], _foundLayer[KFeed]);
            Bind(_board, _found[KBoard], _foundLayer[KBoard]);
            Bind(_deploy, _found[KDeploy], _foundLayer[KDeploy]);
            Bind(_order, _found[KOrder], _foundLayer[KOrder]);
            try { if (!_hud.Dead) HideHudDups(); } catch (Exception e) { Stumble("HideHudDups", e); }
            // diagnoza raz na sesje: po 8 s bitwy bez HUD RBM i bez tablicy - lista warstw i korzeni prefabow do logu
            if (!_diagLogged && _missionAge > 8f && _found[KHud] == null && _found[KBoard] == null && ls != null)
            {
                _diagLogged = true;
                var sb = new StringBuilder();
                for (int i = 0; i < ls.Count && sb.Length < 1500; i++)
                {
                    var g = ls[i] as GauntletLayer;
                    var root = g != null && g.UIContext != null ? g.UIContext.Root : null;
                    if (root == null) continue;
                    sb.Append(" [").Append(g.Name).Append(':');
                    for (int k = 0; k < root.ChildCount; k++)
                    {
                        var mv = root.GetChild(k);
                        if (mv == null) continue;
                        for (int j = 0; j < mv.ChildCount && j < 3; j++) { var pr = mv.GetChild(j); if (pr != null) sb.Append(' ').Append(pr.GetType().Name).Append('/').Append(pr.ChildCount); }
                    }
                    sb.Append(']');
                }
                Log.Info(P + "8 s bitwy bez filmu CombatUI RBM i SPScoreboard - warstwy:" + sb);
            }
        }

        // 299r5 R4-24: raz na misje (po 4 s) do logu wszystkie filmy z napisem 'Stamina' (warstwa, korzen, liczba napisow) - drugi pasek
        // staminy z innej warstwy/modu bylby tu widoczny
        private static bool _staminaLogged;
        private static readonly List<Widget> _diagW = new List<Widget>();

        private static void StaminaDiag(MBReadOnlyList<ScreenLayer> ls)
        {
            if (_staminaLogged || _missionAge < 4f || ls == null) return;
            _staminaLogged = true;
            var sb = new StringBuilder();
            int films = 0;
            for (int i = 0; i < ls.Count; i++)
            {
                var g = ls[i] as GauntletLayer;
                var root = g != null && g.UIContext != null ? g.UIContext.Root : null;
                if (root == null) continue;
                for (int k = 0; k < root.ChildCount; k++)
                {
                    var mv = root.GetChild(k);
                    if (mv == null) continue;
                    Walk(mv, _diagW, 3000);
                    int n = 0;
                    for (int j = 0; j < _diagW.Count; j++) { var t = _diagW[j] as TextWidget; if (t != null && t.Text == "Stamina") n++; }
                    if (n == 0) continue;
                    films++;
                    var pr = mv.ChildCount > 0 ? mv.GetChild(0) : null;
                    sb.Append(" [warstwa ").Append(i).Append(' ').Append(g.Name).Append(", film ").Append(k).Append(", korzen ")
                      .Append(pr != null ? pr.GetType().Name : "?").Append(", napisow ").Append(n)
                      .Append(ReferenceEquals(pr, _hud.Mark) || ReferenceEquals(mv, _hud.Mark) ? ", NASZ HUD" : "").Append(']');
                }
            }
            _diagW.Clear();
            Log.Info(P + "filmy z napisem 'Stamina': " + films + sb);
        }

        private static void Found(Widget w, GauntletLayer g)
        {
            int k;
            float until;
            if (!_kind.TryGetValue(w, out k) || (k == KNone && _noneUntil.TryGetValue(w, out until) && _missionAge >= until))
            {
                k = Classify(w);
                _kind[w] = k;
                if (k == KNone) _noneUntil[w] = _missionAge + NoneRecheck; else _noneUntil.Remove(w);
            }
            if (k != KNone && _found[k] == null) { _found[k] = w; _foundLayer[k] = g; }
            else if (k == KHud && !ReferenceEquals(_found[k], w)) _hudDup.Add(w);   // 299r5 R4-24: drugi film CombatUI (np. dwa StanceVisualLogic)
        }

        private static readonly List<Widget> _hudDup = new List<Widget>();
        private static readonly Rec _dupRec = new Rec("duplikat Posture/Stamina RBM");

        /// <summary>299r5 R4-24: kazdy dodatkowy film CombatUI przy nalozonym panelu B - paski, napisy i tla ukryte (nasza plyta jest jedna).</summary>
        private static void HideHudDups()
        {
            if (_hudDup.Count == 0) { if (_dupRec.Count > 0) _dupRec.Restore("duplikat zniknal"); return; }
            _dupRec.Prune();
            for (int d = 0; d < _hudDup.Count; d++)
            {
                var m = _hudDup[d];
                if (_dupRec.Root == null) { for (Widget p = m; p != null; p = p.ParentWidget) _dupRec.Root = p; }
                for (int i = 0; i < m.ChildCount; i++)
                {
                    var c = m.GetChild(i);
                    if (c == null || Scr624Ctx.IsOurs(c)) continue;
                    if (c is BrushWidget) HideBrush(_dupRec, c); else _dupRec.Put(c, Rec.F.Alpha, 0f);
                }
            }
            if (!_dupLogged) { _dupLogged = true; Log.Info(P + "drugi film CombatUI RBM (" + _hudDup.Count + ") - ukryty pod panelem B."); }
        }

        private static bool _dupLogged;

        private static int Classify(Widget w)
        {
            var t = w.GetType();
            if (Scr624Ctx.IsType(t, "ScoreboardScreenWidget")) return KBoard;
            if (Scr624Ctx.IsType(t, "OrderOfBattleScreenWidget")) return KDeploy;
            for (int j = 0; j < w.ChildCount; j++)
            {
                var c = w.GetChild(j);
                if (c == null) continue;
                var tn = c.GetType();
                if (Scr624Ctx.IsType(tn, "ScoreboardScreenWidget") || Scr624Ctx.IsType(tn, "OrderOfBattleScreenWidget")) return KNone;   // wezel filmu - korzen prefabu nizej
                if (Scr624Ctx.IsType(tn, "SingleplayerGeneralKillFeedWidget")) return KFeed;
                if (Scr624Ctx.IsType(tn, "FillBar") && BrushName(c) == "PlayerPostureBarBrush") return KHud;
                if (w.ChildCount <= 8 && c.Sprite != null && c.Sprite.Name != null && c.Sprite.Name.EndsWith("equipment_type_head_armor", StringComparison.Ordinal)) return KArmor;
            }
            // panel rozkazow (film OrderBar): karta formacji albo kafel rozkazu w glebi (najwyzej 400 widzetow); wezel filmu (jedno dziecko -
            // korzen prefabu) pomijany, zeby znacznikiem byl korzen prefabu
            if (w.ChildCount == 1 && w.GetChild(0) != null && w.GetChild(0).ChildCount > 0 && w.ParentWidget != null && w.ParentWidget.ParentWidget == null) return KNone;
            Walk(w, _cls, 400);
            for (int i = 1; i < _cls.Count; i++)
            {
                var tn = _cls[i].GetType();
                if (Scr624Ctx.IsType(tn, "OrderOfBattleScreenWidget") || Scr624Ctx.IsType(tn, "ScoreboardScreenWidget")) return KNone;
                if (Scr624Ctx.IsType(tn, "OrderTroopItemBrushWidget") || Scr624Ctx.IsType(tn, "OrderItemButtonWidget")) return KOrder;
            }
            return KNone;
        }

        private static void Bind(View v, Widget mark, GauntletLayer layer)
        {
            if (v.Dead) return;
            if (mark == null || !ReferenceEquals(mark, v.Mark) || !ReferenceEquals(layer, v.Layer))
            {
                if (v.R.Count > 0) v.R.Restore(mark == null ? "zamkniete" : "nowe drzewo");
                if (ReferenceEquals(v, _hud)) ForgetHud();
                if (ReferenceEquals(v, _board)) ForgetBoard();
                if (ReferenceEquals(v, _deploy)) ForgetDeploy();
                if (ReferenceEquals(v, _order)) ForgetOrder();
                v.Mark = mark; v.Layer = layer; v.Logged = false;
                if (mark != null) Log.Info(P + v.Name + ": film znaleziony (warstwa " + (layer != null ? layer.Name : "?") + ", korzen " + mark.GetType().Name + ").");
                v.R.Root = layer != null && layer.UIContext != null ? layer.UIContext.Root : null;
            }
        }

        // r3b (recenzja p. 8): delegaty bez domkniec (stan klatki w polach) - zero alokacji na klatke; szyk co drugi przeglad (0,4 s)
        private static bool _fSweep, _fDeploying;
        private static int _sweepNo;
        private static readonly Action<View> _aHud = v => HudFrame(v, _fSweep, _fDeploying);
        private static readonly Action<View> _aArmor = v => ArmorFrame(v, _fSweep, _fDeploying);
        private static readonly Action<View> _aFeed = FeedFrame;
        private static readonly Action<View> _aBoard = v => BoardFrame(v, _fSweep);
        private static readonly Action<View> _aDeploy = DeploySweep;
        private static readonly Action<View> _aOrder = v => OrderFrame(v, _fSweep);

        private static void FrameAll(float dt, bool sweep)
        {
            _fSweep = sweep;
            _fDeploying = DeployActive();
            Run(_hud, _aHud);
            Run(_armor, _aArmor);
            Run(_feed, _aFeed);
            Run(_board, _aBoard);
            if (sweep && (++_sweepNo & 1) == 0) Run(_deploy, _aDeploy);
            if (sweep) Run(_order, _aOrder);
            if (sweep) RbmBarsSweep();
        }

        private static void Run(View v, Action<View> f)
        {
            if (v.Dead || v.Mark == null) return;
            if (!v.Live) { v.R.Restore("drzewo zniknelo"); v.Mark = null; v.Layer = null; return; }
            int before = v.R.Changes;
            try { f(v); }
            catch (Exception e) { v.Stumble("klatka", e); }
            if (!v.Logged && v.R.Changes > before)
            {
                v.Logged = true;
                Log.Info(P + v.Name + ": styl B nalozony: " + v.R.Count + " elementow (zapisy, nasze widzety i klony pedzli).");
            }
        }

        /// <summary>Tryb rozstawienia (szyk przed bitwa) - HUD postawy i zbroi chowany (R2-19: karta 8 nie przykrywa paskow).</summary>
        private static bool DeployActive()
        {
            var m = Mission.Current;
            try { if (m != null && m.Mode == TaleWorlds.Core.MissionMode.Deployment) return true; } catch { }
            var d = _deploy.Mark;
            return d != null && d.IsVisible && _deploy.Live;
        }

        // ------------------------------------------------------------ pomocniki

        internal static string BrushName(Widget w)
        {
            var bw = w as BrushWidget;
            if (bw == null) return null;
            Brush b = null;
            if (!_fOrigTried)
            {
                _fOrigTried = true;
                try
                {
                    var fi = typeof(BrushWidget).GetField("_originalBrush", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (fi != null && fi.FieldType == typeof(Brush))
                    {
                        // r3b (recenzja p. 8): skompilowany odczyt pola zamiast FieldInfo.GetValue (tysiace odczytow na przeglad szyku)
                        var arg = Expression.Parameter(typeof(BrushWidget), "w");
                        _fOrig = Expression.Lambda<Func<BrushWidget, Brush>>(Expression.Field(arg, fi), arg).Compile();
                    }
                }
                catch (Exception e) { Log.Error("Skin299Mission.BrushName", e); }
            }
            try { if (_fOrig != null) b = _fOrig(bw); } catch { }
            if (b == null) b = bw.ReadOnlyBrush;
            return Scr624Ctx.BaseName(b);
        }

        private static Func<BrushWidget, Brush> _fOrig;
        private static bool _fOrigTried;

        internal static string SpriteName(Widget w) { var s = w != null ? w.Sprite : null; return s != null ? s.Name : null; }

        internal static void Walk(Widget w, List<Widget> into, int max = 5000)
        {
            into.Clear();
            if (w == null) return;
            into.Add(w);
            for (int i = 0; i < into.Count && into.Count < max; i++)
            {
                var x = into[i];
                for (int k = 0; k < x.ChildCount; k++)
                {
                    var ch = x.GetChild(k);
                    if (ch != null && !Scr624Ctx.IsOurs(ch)) into.Add(ch);
                }
            }
        }

        internal static Widget Ancestor(Widget w, Func<Widget, bool> f, int max = 12)
        {
            for (int i = 0; i < max && w != null; i++, w = w.ParentWidget) if (f(w)) return w;
            return null;
        }

        /// <summary>Rozmiar widzetu w jednostkach UI (piksele razy odwrotna skala kontekstu).</summary>
        internal static float WU(Widget w) { return w == null ? 0f : Geom624.SizeX(w) * Kof(w); }
        internal static float HU(Widget w) { return w == null ? 0f : Geom624.SizeY(w) * Kof(w); }
        private static float Kof(Widget w) { var c = w.Context; return c != null && c.CustomInverseScale > 0f ? c.CustomInverseScale : 1f; }

        /// <summary>Liczba skrocona: 5465 -&gt; 5.5k, 12000 -&gt; 12k, ponizej 1000 bez zmian.</summary>
        internal static string Short(int v)
        {
            if (v < 1000) return v.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (v < 10000) return (v / 1000f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "k";
            return Math.Round(v / 1000f).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "k";
        }

        // odczyt wlasciwosci widzetow z zestawow bez referencji (FillBar, PowerLevelComparerWidget, OrderOfBattle...) - raz skompilowane wyrazenia
        private static readonly Dictionary<string, Func<object, double>> _nums = new Dictionary<string, Func<object, double>>(StringComparer.Ordinal);

        internal static double Num(object o, string prop, double def = 0)
        {
            if (o == null) return def;
            var t = o.GetType();
            string k = t.FullName + "." + prop;
            Func<object, double> f;
            if (!_nums.TryGetValue(k, out f))
            {
                f = null;
                try
                {
                    var p = t.GetProperty(prop, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (p != null && p.CanRead && (p.PropertyType == typeof(int) || p.PropertyType == typeof(float) || p.PropertyType == typeof(double) || p.PropertyType == typeof(bool)))
                    {
                        var arg = Expression.Parameter(typeof(object), "o");
                        Expression body = Expression.Property(Expression.Convert(arg, t), p);
                        if (p.PropertyType == typeof(bool)) body = Expression.Condition(body, Expression.Constant(1.0), Expression.Constant(0.0));
                        else body = Expression.Convert(body, typeof(double));
                        f = Expression.Lambda<Func<object, double>>(body, arg).Compile();
                    }
                }
                catch (Exception e) { Log.Error("Skin299Mission.Num " + k, e); }
                if (f == null) Log.Info(P + "brak wlasciwosci " + k + " - element zostaje jak w grze.");
                _nums[k] = f;
            }
            if (f == null) return def;
            try { return f(o); } catch { return def; }
        }

        // ------------------------------------------------------------ nasze widzety

        internal static Widget Box(Rec r, Widget parent, string key, Sprite s, float w, float h, HorizontalAlignment ha, VerticalAlignment va,
                                   float ml = 0, float mt = 0, float mr = 0, float mb = 0, int index = -1)
        {
            if (parent == null) return null;
            string id = OurId + key;
            Widget x = null;
            for (int i = 0; i < parent.ChildCount; i++) { var c = parent.GetChild(i); if (c != null && c.Id == id) { x = c; break; } }
            if (x == null)
            {
                x = new Widget(parent.Context) { Id = id, DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
                if (index < 0 || index >= parent.ChildCount) parent.AddChild(x); else parent.AddChildAtIndex(x, Math.Max(0, index));
                r.Own(x);
            }
            if (!ReferenceEquals(x.Sprite, s)) x.Sprite = s;
            Lay(x, w, h, ha, va, ml, mt, mr, mb);
            return x;
        }

        /// <summary>w/h &lt; 0 - StretchToParent.</summary>
        internal static void Lay(Widget x, float w, float h, HorizontalAlignment ha, VerticalAlignment va, float ml, float mt, float mr, float mb)
        {
            var wp = w < 0 ? SizePolicy.StretchToParent : SizePolicy.Fixed;
            var hp = h < 0 ? SizePolicy.StretchToParent : SizePolicy.Fixed;
            if (x.WidthSizePolicy != wp) x.WidthSizePolicy = wp;
            if (x.HeightSizePolicy != hp) x.HeightSizePolicy = hp;
            if (w >= 0 && x.SuggestedWidth != w) x.SuggestedWidth = w;
            if (h >= 0 && x.SuggestedHeight != h) x.SuggestedHeight = h;
            if (x.HorizontalAlignment != ha) x.HorizontalAlignment = ha;
            if (x.VerticalAlignment != va) x.VerticalAlignment = va;
            if (x.MarginLeft != ml) x.MarginLeft = ml;
            if (x.MarginTop != mt) x.MarginTop = mt;
            if (x.MarginRight != mr) x.MarginRight = mr;
            if (x.MarginBottom != mb) x.MarginBottom = mb;
        }

        internal static Widget Solid(Rec r, Widget parent, string key, Color c, float w, float h, HorizontalAlignment ha, VerticalAlignment va,
                                     float ml = 0, float mt = 0, float mr = 0, float mb = 0)
        {
            var x = Box(r, parent, key, White(parent), w, h, ha, va, ml, mt, mr, mb);
            if (x != null && x.Color != c) x.Color = c;
            return x;
        }

        private static Sprite _white;
        internal static Sprite White(Widget any)
        {
            if (_white != null) return _white;
            try { _white = any != null && any.Context != null ? any.Context.SpriteData.GetSprite("BlankWhiteSquare_9") : null; } catch { }
            return _white;
        }

        /// <summary>Nasz napis: klon pedzla src (kroj pisma gry), kolor, rozmiar, cien (jasne pismo na skorze).</summary>
        internal static TextWidget Text(Rec r, Widget parent, string key, Brush src, int size, Color col, float w, float h, HorizontalAlignment ha,
                                        VerticalAlignment va, float ml, float mt, float mr, float mb, TextHorizontalAlignment tha, bool shade)
        {
            if (parent == null || src == null) return null;
            string id = OurId + key;
            TextWidget t = null;
            for (int i = 0; i < parent.ChildCount; i++) { var c = parent.GetChild(i) as TextWidget; if (c != null && c.Id == id) { t = c; break; } }
            if (t == null)
            {
                t = new TextWidget(parent.Context) { Id = id, DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
                var br = src.Clone();
                br.TextHorizontalAlignment = tha;
                br.TextVerticalAlignment = TextVerticalAlignment.Center;
                foreach (var st in br.Styles)
                {
                    if (st == null) continue;
                    st.FontSize = size;
                    st.FontColor = col;
                    st.TextGlowRadius = 0f;
                    st.TextBlur = 0f;
                    st.TextShadowOffset = shade ? 1f : 0f;
                    st.TextOutlineAmount = shade ? 0.1f : 0f;
                    if (shade) st.TextOutlineColor = new Color(0.03f, 0.02f, 0.01f, 1f);
                    st.TextAlphaFactor = 1f;
                }
                t.Brush = br;
                parent.AddChild(t);
                r.Own(t);
            }
            Lay(t, w, h, ha, va, ml, mt, mr, mb);
            return t;
        }

        internal static void SetText(TextWidget t, string s) { if (t != null && t.Text != s) t.Text = s; }

        internal static void Show(Widget w, bool v) { if (w != null && w.IsVisible != v) w.IsVisible = v; }

        /// <summary>299r5 R4-24 (przyczyna duplikatu staminy): BrushWidget (FillBar, TextWidget, MaskedTextureWidget, przyciski) NIE uzywa
        /// Widget.AlphaFactor przy rysowaniu - BrushRenderer bierze alfe warstw stylu i Brush.GlobalAlphaFactor. Rec.Put(Alpha, 0) na takim
        /// widzecie nic nie dawal (jaskrawy pasek RBM 'Stamina 5465/5465' i zielony kwadrat paska postawy spod plyty B). Ukrycie: wlasny klon
        /// pedzla (zapis w Rec - Off oddaje pedzel gry), alfa 0 na kazdej warstwie i pismie we wszystkich stylach. Zmiana tylko, gdy inna (wersja
        /// stylu nie rosnie co klatke). Widzet zostaje w drzewie (wiazania VM i nasze lustra czytaja jego wartosci).</summary>
        internal static void HideBrush(Rec r, Widget w)
        {
            var bw = w as BrushWidget;
            if (bw == null) { if (w != null) r.Put(w, Rec.F.Alpha, 0f); return; }
            var b = r.OwnBrush(bw);
            if (b == null) return;
            foreach (var l in b.Layers) if (l != null && l.AlphaFactor != 0f) l.AlphaFactor = 0f;
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                if (st.TextAlphaFactor != 0f) st.TextAlphaFactor = 0f;
                foreach (var l in st.GetLayers()) if (l != null && l.AlphaFactor != 0f) l.AlphaFactor = 0f;
            }
        }

        /// <summary>Alfa calego poddrzewa tak, jak robi to gra (SetGlobalAlphaRecursively): zwykly widzet - AlphaFactor, BrushWidget -
        /// Brush.GlobalAlphaFactor (wlasny klon pedzla widzetu, getter Brush go tworzy).</summary>
        internal static void AlphaTree(Widget w, float a, int depth = 0)
        {
            if (w == null || depth > 12) return;
            var bw = w as BrushWidget;
            if (bw != null) { var b = bw.Brush; if (b != null && b.GlobalAlphaFactor != a) b.GlobalAlphaFactor = a; }
            else if (w.AlphaFactor != a) w.AlphaFactor = a;
            for (int i = 0; i < w.ChildCount; i++) AlphaTree(w.GetChild(i), a, depth + 1);
        }

        /// <summary>Pozycja gornej krawedzi widzetu w jednostkach UI (z ostatniego ukladu).</summary>
        internal static float TopU(Widget w) { return w == null ? 0f : Geom624.PosY(w) * Kof(w); }

        /// <summary>Pasek-lustro: koryto (obrazek frame), wypelnienie (obrazek fill) szerokosci wnetrza razy udzial, napis wartosci posrodku.</summary>
        internal static void Mirror(Rec r, Widget parent, string key, string frame, string fill, float w, float h, float inset, HorizontalAlignment ha,
                                    VerticalAlignment va, float ml, float mt, float mr, float mb, float ratio, string value, Brush font, int fontSize, bool visible)
        {
            var box = Box(r, parent, key, Spr(frame), w, h, ha, va, ml, mt, mr, mb);
            if (box == null) return;
            Show(box, visible);
            if (!visible) return;
            if (float.IsNaN(ratio) || ratio < 0f) ratio = 0f;
            if (ratio > 1f) ratio = 1f;
            float iw = Math.Max(0f, w - 2 * inset);
            var f = Box(r, box, key + "_f", Spr(fill), (float)Math.Round(iw * ratio, 1), h - 2 * inset, HorizontalAlignment.Left, VerticalAlignment.Top, inset, inset);
            Show(f, ratio > 0.001f);
            if (value != null && font != null)
            {
                var t = Text(r, box, key + "_t", font, fontSize, Bone, -1, -1, HorizontalAlignment.Left, VerticalAlignment.Top, 0, 0, 0, 1,
                             TextHorizontalAlignment.Center, true);
                SetText(t, value);
            }
        }
    }

    // ================================================================ zapisy zmian (wartosci widzetow, klony pedzli, nasze widzety)

    /// <summary>299r3-misja: zapis pierwszej wartosci gry kazdej zmienionej wlasciwosci, wlasne klony pedzli (BrushWidget._clonedBrush), nasze widzety.
    /// Restore = dokladnie wyglad gry (gdy gra sama nie zmienila wartosci po nas). Widzety, ktore wypadly z drzewa, usuwane przy przegladzie (Prune).</summary>
    internal sealed class Rec
    {
        internal enum F { Alpha, MB, MR, MT, ML, SW, SH, PX, PY, Count }
        private sealed class Snap { public int Mask; public readonly float[] V = new float[(int)F.Count]; public bool HasVis, Vis, HasSpr, HasCol; public Sprite Spr; public Color Col; }

        private readonly string _name;
        private readonly Dictionary<Widget, Snap> _snaps = new Dictionary<Widget, Snap>();
        private readonly Dictionary<BrushWidget, Brush[]> _brushes = new Dictionary<BrushWidget, Brush[]>();
        private readonly List<Widget> _own = new List<Widget>();
        private readonly Dictionary<TextWidget, string> _texts = new Dictionary<TextWidget, string>();
        private readonly Dictionary<Widget, VisualDefinition> _vdefs = new Dictionary<Widget, VisualDefinition>();
        internal Widget Root;
        internal int Changes;

        internal Rec(string name) { _name = name; }
        internal int Count { get { return _snaps.Count + _brushes.Count + _own.Count + _texts.Count + _vdefs.Count; } }

        private Snap S(Widget w) { Snap s; if (!_snaps.TryGetValue(w, out s)) { s = new Snap(); _snaps[w] = s; } return s; }

        private static float Get(Widget w, F f)
        {
            switch (f)
            {
                case F.Alpha: return w.AlphaFactor;
                case F.MB: return w.MarginBottom;
                case F.MR: return w.MarginRight;
                case F.MT: return w.MarginTop;
                case F.ML: return w.MarginLeft;
                case F.SW: return w.SuggestedWidth;
                case F.SH: return w.SuggestedHeight;
                case F.PX: return w.PositionXOffset;
                case F.PY: return w.PositionYOffset;
            }
            return 0f;
        }

        private static void Set(Widget w, F f, float v)
        {
            switch (f)
            {
                case F.Alpha: w.AlphaFactor = v; break;
                case F.MB: w.MarginBottom = v; break;
                case F.MR: w.MarginRight = v; break;
                case F.MT: w.MarginTop = v; break;
                case F.ML: w.MarginLeft = v; break;
                case F.SW: w.SuggestedWidth = v; break;
                case F.SH: w.SuggestedHeight = v; break;
                case F.PX: w.PositionXOffset = v; break;
                case F.PY: w.PositionYOffset = v; break;
            }
        }

        internal void Put(Widget w, F f, float v)
        {
            if (w == null) return;
            var s = S(w);
            int bit = 1 << (int)f;
            float cur = Get(w, f);
            if ((s.Mask & bit) == 0) { s.Mask |= bit; s.V[(int)f] = cur; }
            if (cur != v) { Set(w, f, v); Changes++; }
        }

        /// <summary>Pierwsza wartosc gry (z zapisu, gdy juz zmieniona).</summary>
        internal float Orig(Widget w, F f)
        {
            Snap s;
            return w != null && _snaps.TryGetValue(w, out s) && (s.Mask & (1 << (int)f)) != 0 ? s.V[(int)f] : (w != null ? Get(w, f) : 0f);
        }

        internal void PutVis(Widget w, bool v) { if (w == null) return; var s = S(w); if (!s.HasVis) { s.HasVis = true; s.Vis = w.IsVisible; } if (w.IsVisible != v) { w.IsVisible = v; Changes++; } }
        internal void PutSpr(Widget w, Sprite spr) { if (w == null || spr == null || w is BrushWidget) return; var s = S(w); if (!s.HasSpr) { s.HasSpr = true; s.Spr = w.Sprite; } if (!ReferenceEquals(w.Sprite, spr)) { w.Sprite = spr; Changes++; } }
        internal void PutCol(Widget w, Color c) { if (w == null) return; var s = S(w); if (!s.HasCol) { s.HasCol = true; s.Col = w.Color; } if (w.Color != c) { w.Color = c; Changes++; } }
        /// <summary>Gra (RBM) sama zmienila kolor po nas - nowa wartosc gry do przywrocenia (Off wraca do biezacego stanu, nie pierwszego).</summary>
        internal void RebaseCol(Widget w, Color c) { Snap s; if (w != null && _snaps.TryGetValue(w, out s) && s.HasCol) s.Col = c; }
        internal Color OrigCol(Widget w) { Snap s; return w != null && _snaps.TryGetValue(w, out s) && s.HasCol ? s.Col : (w != null ? w.Color : Color.White); }

        internal void PutText(TextWidget t, string v)
        {
            if (t == null || v == null) return;
            if (!_texts.ContainsKey(t)) _texts[t] = t.Text;
            if (t.Text != v) { t.Text = v; Changes++; }
        }

        internal void Own(Widget ours) { _own.Add(ours); Changes++; }

        private static FieldInfo _fCloned;
        private static bool _tried;

        /// <summary>Wlasny klon pedzla widzetu (z widzetu - takze pedzle bez warstwy "Default": FillBar, napisy) w BrushWidget._clonedBrush.
        /// Gra podmienila pedzel (np. klasa formacji) - nowy klon. null - pole niedostepne.</summary>
        internal Brush OwnBrush(BrushWidget w)
        {
            if (w == null) return null;
            if (!_tried)
            {
                _tried = true;
                _fCloned = typeof(BrushWidget).GetField("_clonedBrush", BindingFlags.Instance | BindingFlags.NonPublic);
                if (_fCloned == null || _fCloned.FieldType != typeof(Brush)) { _fCloned = null; Log.Info(Skin299Mission.P + "pole BrushWidget._clonedBrush nie istnieje - pedzle misji jak w grze."); }
            }
            if (_fCloned == null) return null;
            Brush[] rec;
            if (_brushes.TryGetValue(w, out rec))
            {
                if (ReferenceEquals(_fCloned.GetValue(w), rec[1])) return rec[1];
                _brushes.Remove(w);
            }
            var cur = w.Brush;
            if (cur == null) return null;
            var mine = cur.Clone();
            _fCloned.SetValue(w, mine);
            _brushes[w] = new[] { cur, mine };
            Changes++;
            try { w.OnBrushChanged(); } catch { }
            return mine;
        }

        /// <summary>r5b (recenzja p. 2): pedzel gry z powrotem na jednym widzecie (nasz klon porzucony) - np. Done po bitwie bez pedzla B.</summary>
        internal void RestoreBrush(BrushWidget w)
        {
            Brush[] rec;
            if (w == null || _fCloned == null || !_brushes.TryGetValue(w, out rec)) return;
            _brushes.Remove(w);
            if (!ReferenceEquals(_fCloned.GetValue(w), rec[1])) return;
            try { _fCloned.SetValue(w, rec[0]); w.OnBrushChanged(); Changes++; } catch { }
        }

        /// <summary>r5b (recenzja p. 5): animacja stanu gry (VisualDefinition: wysokosc/marginesy przez 0,45-0,6 s) wylaczona na widzecie,
        /// ktorego uklad ustawiamy - bez skakania arkusza i bez zapisu wartosci z polowy animacji. Restore: VisualDefinition z powrotem
        /// i wartosci koncowe biezacego stanu (jak po skonczonej animacji gry).</summary>
        internal void PutVisDef(Widget w)
        {
            if (w == null || w.VisualDefinition == null || _vdefs.ContainsKey(w)) return;
            _vdefs[w] = w.VisualDefinition;
            w.VisualDefinition = null;
            Changes++;
        }

        private static void EndState(Widget w, VisualDefinition vd)
        {
            var vs = vd.GetVisualState(w.CurrentState);
            if (vs == null) return;
            if (vs.GotPositionXOffset) w.PositionXOffset = vs.PositionXOffset;
            if (vs.GotPositionYOffset) w.PositionYOffset = vs.PositionYOffset;
            if (vs.GotSuggestedWidth) w.SuggestedWidth = vs.SuggestedWidth;
            if (vs.GotSuggestedHeight) w.SuggestedHeight = vs.SuggestedHeight;
            if (vs.GotMarginTop) w.MarginTop = vs.MarginTop;
            if (vs.GotMarginBottom) w.MarginBottom = vs.MarginBottom;
            if (vs.GotMarginLeft) w.MarginLeft = vs.MarginLeft;
            if (vs.GotMarginRight) w.MarginRight = vs.MarginRight;
        }

        internal bool Mine(BrushWidget w)
        {
            Brush[] rec;
            return w != null && _fCloned != null && _brushes.TryGetValue(w, out rec) && ReferenceEquals(_fCloned.GetValue(w), rec[1]);
        }

        private bool Alive(Widget w)
        {
            if (w == null || Root == null) return false;
            for (int i = 0; i < 80 && w != null; i++, w = w.ParentWidget) if (ReferenceEquals(w, Root)) return true;
            return false;
        }

        private readonly List<Widget> _dead = new List<Widget>();

        /// <summary>Zapisy widzetow spoza drzewa (wiersze listy zabitych, wiersze tablicy) - usuwane.</summary>
        internal void Prune()
        {
            _dead.Clear();
            foreach (var kv in _snaps) if (!Alive(kv.Key)) _dead.Add(kv.Key);
            for (int i = 0; i < _dead.Count; i++) _snaps.Remove(_dead[i]);
            _dead.Clear();
            foreach (var kv in _brushes) if (!Alive(kv.Key)) _dead.Add(kv.Key);
            for (int i = 0; i < _dead.Count; i++) _brushes.Remove((BrushWidget)_dead[i]);
            _dead.Clear();
            foreach (var kv in _texts) if (!Alive(kv.Key)) _dead.Add(kv.Key);
            for (int i = 0; i < _dead.Count; i++) _texts.Remove((TextWidget)_dead[i]);
            _dead.Clear();
            foreach (var kv in _vdefs) if (!Alive(kv.Key)) _dead.Add(kv.Key);
            for (int i = 0; i < _dead.Count; i++) _vdefs.Remove(_dead[i]);
            _own.RemoveAll(w => w == null || !Alive(w));
        }

        internal void Restore(string why)
        {
            int n = Count;
            if (n == 0) return;
            foreach (var kv in _snaps)
            {
                try
                {
                    var w = kv.Key; var s = kv.Value;
                    for (int i = 0; i < (int)F.Count; i++) if ((s.Mask & (1 << i)) != 0) Set(w, (F)i, s.V[i]);
                    if (s.HasVis) w.IsVisible = s.Vis;
                    if (s.HasSpr) w.Sprite = s.Spr;
                    if (s.HasCol) w.Color = s.Col;
                }
                catch { }
            }
            if (_fCloned != null)
                foreach (var kv in _brushes)
                {
                    try
                    {
                        if (!ReferenceEquals(_fCloned.GetValue(kv.Key), kv.Value[1])) continue;
                        _fCloned.SetValue(kv.Key, kv.Value[0]);
                        kv.Key.OnBrushChanged();
                    }
                    catch { }
                }
            foreach (var kv in _texts) { try { kv.Key.Text = kv.Value; } catch { } }
            foreach (var kv in _vdefs) { try { kv.Key.VisualDefinition = kv.Value; EndState(kv.Key, kv.Value); } catch { } }
            for (int i = 0; i < _own.Count; i++) { try { var w = _own[i]; if (w != null && w.ParentWidget != null) w.ParentWidget.RemoveChild(w); } catch { } }
            _snaps.Clear(); _brushes.Clear(); _own.Clear(); _texts.Clear(); _vdefs.Clear();
            Log.Info(Skin299Mission.P + _name + ": wyglad gry (" + why + ") - przywrocone zapisy: " + n + ".");
        }
    }

    // ================================================================ grafika Images/Misja299

    /// <summary>299r3-misja: grafika z Modules\Armoury\Images\Misja299\6_leather_iron (generator tools/stylB/misja/misja.py): PNG w 4K (2 px = 1 j.)
    /// + manifest.json. Obrazek = cala tekstura rysowana rozciagnieta na widzet (bez 9-slice), poza wpisami "nine" (paski RBM - 9-slice silnika
    /// w texelach: rama 1 texel = 1 j.). Pliki przy pierwszym uzyciu, walidacja bajtow (dysk C zeruje pliki); brak - null, element jak w grze.</summary>
    internal sealed class Skin299MissionAssets
    {
        internal const string Folder = "Misja299";
        private string _dir;
        private readonly BarSkinAssets623 _bag = new BarSkinAssets623();
        private readonly Dictionary<string, Dictionary<string, object>> _info = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        private readonly Dictionary<string, Sprite> _s = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private readonly HashSet<string> _failed = new HashSet<string>(StringComparer.Ordinal);
        internal string Note = "";

        internal static Skin299MissionAssets Load(out string why)
        {
            why = null;
            string dir = StoryPictures.Dir(Path.Combine(Folder, StylB299.Folder));
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) { why = "brak katalogu " + dir; return null; }
            string mf = Path.Combine(dir, "manifest.json");
            if (!File.Exists(mf)) { why = "brak manifest.json w " + dir; return null; }
            try
            {
                var root = MiniJson623.Parse(File.ReadAllText(mf, Encoding.UTF8)) as Dictionary<string, object>;
                var images = root != null ? MiniJson623.Obj(root, "images") : null;
                if (images == null) { why = "manifest.json bez 'images'"; return null; }
                var a = new Skin299MissionAssets { _dir = dir };
                foreach (var kv in images)
                {
                    var d = kv.Value as Dictionary<string, object>;
                    if (d != null && MiniJson623.Str(d, "file") != null) a._info[kv.Key] = d;
                }
                foreach (var need in new[] { "hud_plate", "bar_frame", "sheet", "card_parch" })
                    if (!a._info.ContainsKey(need)) { why = "manifest bez '" + need + "'"; return null; }
                a.Note = Folder + "/" + StylB299.Folder + ": " + a._info.Count + " obrazkow (pliki przy pierwszym uzyciu)";
                return a;
            }
            catch (Exception e) { why = "blad " + e.GetType().Name + ": " + e.Message; return null; }
        }

        internal Sprite Get(string name)
        {
            Sprite s;
            if (name == null) return null;
            if (_s.TryGetValue(name, out s)) return s;
            if (_failed.Contains(name)) return null;
            Dictionary<string, object> d;
            if (!_info.TryGetValue(name, out d)) { _failed.Add(name); Log.Info(Skin299Mission.P + "brak obrazka '" + name + "' w manifescie."); return null; }
            int tw, th; string why;
            var tex = BarSkinAssets623.LoadTex(_bag, Path.Combine(_dir, MiniJson623.Str(d, "file")), out tw, out th, out why);
            if (tex == null) { _failed.Add(name); Log.Info(Skin299Mission.P + "obrazek '" + name + "' NIE wczytany - " + why + "."); return null; }
            object nv;
            var nine = d.TryGetValue("nine", out nv) ? nv as List<object> : null;
            if (nine != null && nine.Count == 4)
            {
                var np = new SpriteNinePatchParameters((int)(double)nine[0], (int)(double)nine[1], (int)(double)nine[2], (int)(double)nine[3]);
                s = new Nine299Sprite("arm_m299_" + name, tex, tw, th, np);
            }
            else
            {
                int gw = Math.Max(1, (int)Math.Round(MiniJson623.Num(d, "game_w", tw / 2.0)));
                int gh = Math.Max(1, (int)Math.Round(MiniJson623.Num(d, "game_h", th / 2.0)));
                // r3b: "nine_u" - 9-slice w jednostkach gry (sprite w jednostkach, tekstura 4K): arkusz i tabliczki stron przy innych proporcjach
                // ekranu rozciagaja tylko srodek (naroza, nity i medalion bez znieksztalcen)
                var nu = d.TryGetValue("nine_u", out nv) ? nv as List<object> : null;
                var np = nu != null && nu.Count == 4
                    ? new SpriteNinePatchParameters((int)(double)nu[0], (int)(double)nu[1], (int)(double)nu[2], (int)(double)nu[3])
                    : SpriteNinePatchParameters.Empty;
                s = new Nine299Sprite("arm_m299_" + name, tex, gw, gh, np);
            }
            _s[name] = s;
            return s;
        }

        internal void Release()
        {
            _bag.Release();
            _s.Clear();
        }
    }
}
