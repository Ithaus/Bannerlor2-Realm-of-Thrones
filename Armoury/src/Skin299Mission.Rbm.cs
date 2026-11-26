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
        private static readonly uint UMoss = U("#3F6B2AFF"), UBlood = U("#8E2A1AFF"), UEmpty = U("#5A5048EB"), UPosture = U("#6E8A3EFF"), UStamina = U("#A8833EFF");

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

        /// <summary>Obrazki warstw pedzli paskow (co 0,2 s, nowe widzety listy RBM): EmptyFill - ciemne wnetrze w ramie, DefaultFill/ChangeFill -
        /// wypelnienie w ramie (9-slice 1 texel).</summary>
        private static void RbmBarsSweep()
        {
            if (!UnitOn) return;
            var l = Skin299New.FindLayer(ScreenManager.TopScreen, "AgentStatusLayer");
            var root = l != null && l.UIContext != null ? l.UIContext.Root : null;
            if (root == null)
            {
                if (!_rbmMissLogged && _missionAge > 3f) { _rbmMissLogged = true; Log.Info(P + "paski RBM: brak warstwy AgentStatusLayer na ekranie misji - obrazki paskow jak w RBM."); }
                return;
            }
            Sprite e9 = Spr("unit_empty9"), f9 = Spr("unit_fill9");
            if (e9 == null || f9 == null) return;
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
                var w = _scan[i] as BrushWidget;
                if (w == null || _unitBars.ContainsKey(w) || !Scr624Ctx.IsType(w.GetType(), "FillBar")) continue;
                if (w.ParentWidget == null || !Scr624Ctx.IsType(w.ParentWidget.GetType(), "AgentStatusWidget")) continue;
                var b = w.Brush;
                if (b == null) continue;
                var le = b.GetLayer("EmptyFill"); var ld = b.GetLayer("DefaultFill"); var lc = b.GetLayer("ChangeFill");
                _unitBars[w] = new[] { le != null ? le.Sprite : null, ld != null ? ld.Sprite : null, lc != null ? lc.Sprite : null };
                if (le != null) Scr624Ctx.LayerSprite(b, "EmptyFill", e9);
                if (ld != null) Scr624Ctx.LayerSprite(b, "DefaultFill", f9);
                if (lc != null) Scr624Ctx.LayerSprite(b, "ChangeFill", f9);
                added++;
            }
            if (added > 0 && !_rbmLogged)
            {
                _rbmLogged = true;
                Log.Info(P + "paski RBM nad glowami: styl B nalozony na " + added + " paskach (rama zelaza 1 j., wypelnienie matowe).");
            }
        }

        private static void RbmOff(string why)
        {
            bool had = UnitOn || _unitBars.Count > 0 || _colored.Count > 0;
            UnitOn = false;
            foreach (var kv in _unitBars)
            {
                try
                {
                    var b = ((BrushWidget)kv.Key).Brush;
                    if (b == null) continue;
                    if (kv.Value[0] != null) Scr624Ctx.LayerSprite(b, "EmptyFill", kv.Value[0]);
                    if (kv.Value[1] != null) Scr624Ctx.LayerSprite(b, "DefaultFill", kv.Value[1]);
                    if (kv.Value[2] != null) Scr624Ctx.LayerSprite(b, "ChangeFill", kv.Value[2]);
                }
                catch { }
            }
            _unitBars.Clear();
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
}
