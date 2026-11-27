using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>299r3-misja R2-20: paski zycia RBM nad glowami (RBM.AgentStatusBar). Postfix na UnitStatusVM.Tick (po RBM, ta sama klatka - przed
    /// rysowaniem): pasek ukryty, gdy promien kamera-glowa trafia w sciane, filar albo strop (Scene.RayCastForClosestEntityOrTerrain z flagami
    /// kolizji kamery - trawa i krzaki nie zaslaniaja; wynik na postac odswiezany co 0,25 s, najwyzej 24 promienie na klatke) oraz w scenach
    /// cywilnych (tryb misji StartUp/Conversation/Barter/CutScene - karczma, miasto). Kolory: wypelnienie matowe mech #3f6b2a (nasi) / krew
    /// #8e2a1a (wrog), puste: kolor warstwy #5a5048 (rama zelaza widoczna na ciemnym tle) razy tekstura (wnetrze ciemne #241c15); obrazki warstw pedzli pasow - 9-slice 1 texel = rama zelaza 1 j. (Images/Misja299 unit_*9).
    /// Latka wpinana z AppTick po starcie misji (nie w OnSubModuleLoad - lekcja 23.10: latki na Agent przed akcjami psuly animacje). RBM bez
    /// tych typow (inna wersja) - log raz, paski jak w RBM. Off - kolory RBM przywrocone (setter TeamColor), obrazki warstw z zapisu.</summary>
    internal static partial class Skin299Mission
    {
        private static bool _rbmTried, _rbmPatched;
        internal static bool UnitOn;
        private static int _rbmErr;
        private static FieldInfo _fMap, _fCam, _fTeamColor, _fAgentOfVm;
        private static PropertyInfo _pHidden, _pTeamColor, _pEmpty, _pPostFill, _pPostEmpty, _pStaFill, _pStaEmpty;
        private static WeakReference _lastUnitVm;
        // r3b (recenzja p. 5): IsHidden czytany i ustawiany co klatke na kazdym pasku - skompilowane delegaty zamiast PropertyInfo (bez pakowania)
        private static Func<object, bool> _getHidden;
        private static Action<object, bool> _setHidden;
        private static readonly HashSet<object> _colored = new HashSet<object>();
        private static readonly Dictionary<Agent, float[]> _los = new Dictionary<Agent, float[]>();
        private static readonly Dictionary<Widget, Sprite[]> _unitBars = new Dictionary<Widget, Sprite[]>();

        private static uint U(string hex) { return Color.ConvertStringToColor(hex).ToUnsignedInteger(); }
        // 299r5 R4-27: plaskie matowe kolory na bialym kwadracie gry (BlankWhiteSquare - bez tekstury z gradientem): zycie mech #3f6b2a (nasi) /
        // krew #8e2a1a (wrog), postawa ochra #9a7a2e, stamina ciemny mosiadz #6e5a36, puste tlo #1e140c; rama 1 j. wokol calej grupy (UnitFrame299)
        private static readonly uint UMoss = U("#3F6B2AFF"), UBlood = U("#8E2A1AFF"), UEmpty = U("#1E140CF0"), UPosture = U("#9A7A2EFF"), UStamina = U("#6E5A36FF");
        private static readonly Color UnitFrameCol = Color.ConvertStringToColor("#0B0806F2");
        // RBM 84 (wysokosc paska = 84 / odleglosc ekranowa); r5b (recenzja p. 3): 36 dawalo 2-3 j. (w 4K ok. 1 px wizualnie) - 66: pasek ok. 5-6 j.
        // na typowej odleglosci bitwy, grupa 3 paskow z rama ok. 17 j. (RBM 84: ok. 7 j. na pasek)
        private const float UnitBarHeight = 66f;
        private static FieldInfo _fBarHeight;
        private static float _barHeightOrig = -1f;

        private static void RbmEnsure()
        {
            if (_rbmTried) { UnitOn = _rbmPatched; return; }
            _rbmTried = true;
            try
            {
                var t = AccessTools.TypeByName("RBM.AgentStatusBar.UnitStatusVM");
                var vt = AccessTools.TypeByName("RBM.AgentStatusBar.AgentStatusVM");
                if (t == null || vt == null) { Log.Info(P + "RBM bez paskow nad glowami (UnitStatusVM) - R2-20 nieaktywne."); return; }
                const BindingFlags I = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                _fMap = t.GetField("_agentStatusMap", I);
                _fCam = t.GetField("_camera", I);
                _fTeamColor = vt.GetField("_teamColor", I);
                _fAgentOfVm = vt.GetField("_agent", I);
                _pHidden = vt.GetProperty("IsHidden", I);
                _pTeamColor = vt.GetProperty("TeamColor", I);
                _pEmpty = vt.GetProperty("EmptyColor", I);
                _pPostFill = vt.GetProperty("PostureFillColor", I);
                _pPostEmpty = vt.GetProperty("PostureEmptyColor", I);
                _pStaFill = vt.GetProperty("StaminaFillColor", I);
                _pStaEmpty = vt.GetProperty("StaminaEmptyColor", I);
                var m = AccessTools.Method(t, "Tick", new[] { typeof(float) });
                if (_fMap == null || _pHidden == null || m == null) { Log.Info(P + "RBM: inna budowa UnitStatusVM - paski nad glowami jak w RBM."); return; }
                if (!_pHidden.CanRead || !_pHidden.CanWrite || _pHidden.PropertyType != typeof(bool)) { Log.Info(P + "RBM: IsHidden bez get/set - paski nad glowami jak w RBM."); return; }
                var o = Expression.Parameter(typeof(object), "o");
                var vv = Expression.Parameter(typeof(bool), "v");
                _getHidden = Expression.Lambda<Func<object, bool>>(Expression.Property(Expression.Convert(o, vt), _pHidden), o).Compile();
                _setHidden = Expression.Lambda<Action<object, bool>>(Expression.Assign(Expression.Property(Expression.Convert(o, vt), _pHidden), vv), o, vv).Compile();
                var post = typeof(Skin299Mission).GetMethod("RbmPostfix", BindingFlags.Static | BindingFlags.NonPublic);
                new Harmony("armoury.skin299mission.rbm").Patch(m, postfix: new HarmonyMethod(post));
                _rbmPatched = true;
                UnitOn = true;
                Log.Info(P + "paski RBM nad glowami: latka UnitStatusVM.Tick wpieta (po starcie misji).");
            }
            catch (Exception e) { Log.Error("Skin299Mission.RbmEnsure", e); }
        }

        // 299r4 R3-27: logi nalozenia (raz na misje) - postfix na 1. ticku z liczba paskow, obrazki paskow z liczba, brak warstwy RBM
        private static bool _rbmLogged, _rbmMissLogged, _rbmApplyLogged;

        private static void RbmMissionStart() { _rbmLogged = false; _rbmMissLogged = false; _rbmApplyLogged = false; }

        private static void RbmPostfix(object __instance)
        {
            if (!UnitOn || _dead) return;
            try { RbmApply(__instance); }
            catch (Exception e)
            {
                _rbmErr++;
                if (_rbmErr <= 3) Log.Error("Skin299Mission.RbmPostfix (potkniecie " + _rbmErr + ")", e);
                if (_rbmErr >= 8 && _rbmPatched)
                {
                    // r3b (recenzja p. 10): obrazki i kolory paskow z powrotem (RbmOff), potem wylaczenie do konca sesji
                    try { RbmOff("8 potkniec"); } catch { }
                    UnitOn = false; _rbmPatched = false;
                    Log.Info(P + "paski RBM: 8 potkniec - jak w RBM do konca sesji.");
                }
            }
        }

        private static bool Civil(Mission m)
        {
            var mode = m.Mode;
            return mode == MissionMode.StartUp || mode == MissionMode.Conversation || mode == MissionMode.Barter || mode == MissionMode.CutScene;
        }

        private static void RbmApply(object inst)
        {
            var map = _fMap.GetValue(inst) as IDictionary;
            var mis = Mission.Current;
            if (map == null || mis == null) return;
            if (_lastUnitVm == null || !ReferenceEquals(_lastUnitVm.Target, inst)) { _lastUnitVm = new WeakReference(inst); _colored.Clear(); _los.Clear(); }
            var cam = _fCam != null ? _fCam.GetValue(inst) as Camera : null;
            bool civil = Civil(mis);
            if (!_rbmApplyLogged)
            {
                _rbmApplyLogged = true;
                Log.Info(P + "paski RBM nad glowami: 1. tick latki - " + map.Count + " paskow, scena " + (civil ? "cywilna (paski ukryte)" : "bitwy (ukrywanie za przeszkoda)") + ".");
            }
            var scene = mis.Scene;
            // r3b (recenzja p. 6): czas misji zamiast Environment.TickCount (licznik ujemny po 24,8 doby pracy komputera)
            float now = mis.CurrentTime;
            int budget = 24;
            var it = map.GetEnumerator();
            while (it.MoveNext())
            {
                var vm = it.Value;
                var agent = it.Key as Agent;
                if (vm == null || agent == null) continue;
                if (_colored.Add(vm)) Recolor(vm, agent);
                if (_getHidden(vm)) continue;
                if (civil) { _setHidden(vm, true); continue; }
                if (cam == null || scene == null) continue;
                float[] c;
                if (!_los.TryGetValue(agent, out c)) { c = new[] { 0f, 1f }; _los[agent] = c; }
                if (c[0] - now > 1f) c[0] = 0f;   // nowa misja / cofniety czas - odswiez
                if (now >= c[0] && budget > 0)
                {
                    budget--;
                    c[0] = now + 0.25f;
                    c[1] = Sight(scene, cam.Position, agent) ? 1f : 0f;
                }
                if (c[1] < 0.5f) _setHidden(vm, true);
            }
            if (_los.Count > 2048) _los.Clear();
        }

        /// <summary>Linia widzenia kamera -&gt; glowa (jezdziec wyzej): brak trafienia albo trafienie dalej niz 0,6 m przed glowa = widoczny.
        /// 299r4 R3-27: flagi pociskow zamiast flag kamery - flagi kamery pomijaja cialo z DontCollideWithCamera (pnie i korony drzew, przez ktore
        /// kamera przechodzi), wiec paski bylo widac przez drzewa; pocisk w drzewo trafia.</summary>
        private static bool Sight(Scene scene, Vec3 src, Agent a)
        {
            if (!a.IsActive()) return true;
            var tgt = a.Position;
            tgt.z += a.HasMount ? 2.6f : 1.7f;
            float dist = src.Distance(tgt);
            if (dist < 2f) return true;
            float cd;
            bool hit = scene.RayCastForClosestEntityOrTerrain(src, tgt, out cd, 0.01f, BodyFlags.CommonCollisionExcludeFlagsForMissile);
            return !hit || cd >= dist - 0.6f;
        }

        private static void Recolor(object vm, Agent agent)
        {
            bool ally = agent.Team != null && agent.Team.IsPlayerAlly;
            if (_fTeamColor != null)
            {
                _fTeamColor.SetValue(vm, ally ? UMoss : UBlood);
                var v = vm as ViewModel;
                if (v != null) v.OnPropertyChanged("TeamColor");
            }
            if (_pEmpty != null) _pEmpty.SetValue(vm, UEmpty, null);
            if (_pPostFill != null) _pPostFill.SetValue(vm, UPosture, null);
            if (_pPostEmpty != null) _pPostEmpty.SetValue(vm, UEmpty, null);
            if (_pStaFill != null) _pStaFill.SetValue(vm, UStamina, null);
            if (_pStaEmpty != null) _pStaEmpty.SetValue(vm, UEmpty, null);
        }

        /// <summary>299r5 R4-27: paski nad glowami bez obrazkow z gradientem (rama 1 texel w 4x4 dawala pasy jasne/ciemne na pasku 2-3 px) -
        /// warstwy pedzli zostaja na bialym kwadracie gry (plaski kolor z VM), wokol calej grupy pasow AgentStatusWidget nasza rama 1 j.
        /// (UnitFrame299 - rozmiar z paskow RBM po ich ulozeniu), wysokosc paska RBM 84 -> 36 (AgentStatusWidget.BAR_HEIGHT, Off - z powrotem).</summary>
        private static void RbmBarsSweep()
        {
            if (!UnitOn) return;
            var l = Skin299New.FindLayer(ScreenManager.TopScreen, "AgentStatusLayer");
            var root = l != null && l.UIContext != null ? l.UIContext.Root : null;
            if (root == null)
            {
                if (!_rbmMissLogged && _missionAge > 3f) { _rbmMissLogged = true; Log.Info(P + "paski RBM: brak warstwy AgentStatusLayer na ekranie misji - paski jak w RBM."); }
                return;
            }
            BarHeight(true);
            if (_unitBars.Count > 600)
            {
                var gone = new List<Widget>();
                foreach (var kv in _unitBars) if (kv.Key.ParentWidget == null) gone.Add(kv.Key);
                foreach (var g in gone) _unitBars.Remove(g);
            }
            Walk(root, _scan, 8000);
            int added = 0;
            for (int i = 0; i < _scan.Count; i++)
            {
                var w = _scan[i];
                if (w == null || _unitBars.ContainsKey(w) || !Scr624Ctx.IsType(w.GetType(), "AgentStatusWidget") || w.ChildCount < 1) continue;
                var fr = new UnitFrame299(w.Context) { Id = OurId + "unit_frame", DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
                fr.Build(White(w), UnitFrameCol);
                w.AddChild(fr);   // po paskach (indeksy 0..2 czyta RBM)
                _unitBars[w] = null;
                added++;
            }
            if (added > 0 && !_rbmLogged)
            {
                _rbmLogged = true;
                Log.Info(P + "paski RBM nad glowami: styl B na " + added + " postaciach (plaskie kolory, rama 1 j., wysokosc " + UnitBarHeight + ").");
            }
        }

        private static void BarHeight(bool on)
        {
            try
            {
                if (_fBarHeight == null)
                {
                    if (!on) return;
                    var t = AccessTools.TypeByName("RBM.AgentStatusBar.AgentStatusWidget");
                    _fBarHeight = t != null ? t.GetField("BAR_HEIGHT", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) : null;
                    if (_fBarHeight == null || _fBarHeight.FieldType != typeof(float)) { _fBarHeight = null; return; }
                }
                float cur = (float)_fBarHeight.GetValue(null);
                if (on)
                {
                    if (_barHeightOrig < 0f) _barHeightOrig = cur;
                    if (cur != UnitBarHeight) _fBarHeight.SetValue(null, UnitBarHeight);
                }
                else if (_barHeightOrig >= 0f)
                {
                    _fBarHeight.SetValue(null, _barHeightOrig);
                    _barHeightOrig = -1f;
                }
            }
            catch (Exception e) { Log.Error("Skin299Mission.BarHeight", e); _fBarHeight = null; }
        }

        private static void RbmOff(string why)
        {
            bool had = UnitOn || _unitBars.Count > 0 || _colored.Count > 0;
            UnitOn = false;
            foreach (var kv in _unitBars)
            {
                try
                {
                    var p = kv.Key;
                    for (int i = p.ChildCount - 1; i >= 0; i--) { var c = p.GetChild(i); if (c is UnitFrame299) p.RemoveChild(c); }
                }
                catch { }
            }
            _unitBars.Clear();
            BarHeight(false);
            var inst = _lastUnitVm != null ? _lastUnitVm.Target : null;
            var map = inst != null && _fMap != null ? _fMap.GetValue(inst) as IDictionary : null;
            if (map != null && _fTeamColor != null && _pTeamColor != null)
                foreach (DictionaryEntry e in map)
                {
                    var agent = e.Key as Agent;
                    if (e.Value == null || agent == null || agent.Team == null || !_colored.Contains(e.Value)) continue;
                    try { _fTeamColor.SetValue(e.Value, 0u); _pTeamColor.SetValue(e.Value, agent.Team.Color, null); } catch { }   // setter RBM liczy kolory od nowa
                }
            _colored.Clear();
            _los.Clear();
            _lastUnitVm = null;
            if (had && _rbmPatched) Log.Info(P + "paski RBM nad glowami: wyglad RBM (" + why + ").");
        }
    }

    /// <summary>299r5 R4-27: rama 1 j. wokol grupy paskow RBM nad glowa (zycie + postawa + stamina). Rozmiar co klatke po ukladzie RBM
    /// (OnLateUpdate): szerokosc paska + 2, wysokosc = widoczne paski x wysokosc paska + 2, przesuniecie -1/-1. Alfa ramy kopiowana
    /// z paska zycia co klatke (zanik RBM ustawia alfe tylko przy zmianie, rama dodana pozniej by jej nie dostala).</summary>
    internal sealed class UnitFrame299 : Widget
    {
        internal UnitFrame299(UIContext context) : base(context) { }

        internal void Build(Sprite white, Color c)
        {
            WidthSizePolicy = SizePolicy.Fixed; HeightSizePolicy = SizePolicy.Fixed;
            HorizontalAlignment = HorizontalAlignment.Left; VerticalAlignment = VerticalAlignment.Top;
            Line(white, c, -1, 1, VerticalAlignment.Top, HorizontalAlignment.Left);
            Line(white, c, -1, 1, VerticalAlignment.Bottom, HorizontalAlignment.Left);
            Line(white, c, 1, -1, VerticalAlignment.Top, HorizontalAlignment.Left);
            Line(white, c, 1, -1, VerticalAlignment.Top, HorizontalAlignment.Right);
        }

        private void Line(Sprite white, Color c, float w, float h, VerticalAlignment va, HorizontalAlignment ha)
        {
            var x = new Widget(Context) { DoNotAcceptEvents = true, Sprite = white, Color = c };
            Skin299Mission.Lay(x, w, h, ha, va, 0, 0, 0, 0);
            AddChild(x);
        }

        protected override void OnLateUpdate(float dt)
        {
            base.OnLateUpdate(dt);
            try
            {
                var p = ParentWidget;
                var b0 = p != null ? p.GetChild(0) : null;
                if (b0 == null || ReferenceEquals(b0, this)) return;
                int n = 1;
                for (int i = 1; i <= 2 && i < p.ChildCount; i++) { var b = p.GetChild(i); if (b != null && !ReferenceEquals(b, this) && b.IsVisible) n++; }
                float w = b0.SuggestedWidth + 2f, h = b0.SuggestedHeight * n + 2f;
                if (SuggestedWidth != w) SuggestedWidth = w;
                if (SuggestedHeight != h) SuggestedHeight = h;
                if (PositionXOffset != -1f) PositionXOffset = -1f;
                if (PositionYOffset != -1f) PositionYOffset = -1f;
                // r5b (recenzja p. 4): zanik RBM (SetGlobalAlphaRecursively) wolany tylko przy zmianie alfy - rama dodana pozniej miala 1,0
                // przy przygaszonych paskach (ciemne prostokaty); alfa ramy i jej linii = alfa paska zycia, co klatke
                float a = b0.AlphaFactor;
                if (AlphaFactor != a)
                {
                    AlphaFactor = a;
                    for (int i = 0; i < ChildCount; i++) { var c = GetChild(i); if (c != null) c.AlphaFactor = a; }
                }
            }
            catch { }
        }
    }
}
