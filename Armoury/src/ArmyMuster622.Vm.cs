using System;
using System.Collections.Generic;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>622g: stan przycisku "Details" nakladki armii (bez typow UIExtenderEx - wolane z AppTick takze, gdy UIExtenderEx brak). Zywe VM (mixin
    /// ArmyMenuOverlayVM - nakladka tworzona przy wejsciu do armii, niszczona przy wyjsciu) dopisuja sie w konstruktorze mixinu i wypisuja w OnFinalize.
    /// Co 0,5 s: widocznosc (klucz ArmyMuster622) i czynny / powod (ArmyMuster622.Blocked).</summary>
    internal static class ArmyMusterUi622Bridge
    {
        private static readonly List<ArmMuster622VM> _live = new List<ArmMuster622VM>();
        private static float _acc = 1f;
        internal static int Applied;   // wstawka prefabu nalozona (getter Nodes UIExtenderEx)
        internal static string State = "nierejestrowane";

        internal static void Attach(ArmMuster622VM vm) { if (vm != null && !_live.Contains(vm)) _live.Add(vm); _acc = 1f; }
        internal static void Detach(ArmMuster622VM vm) { _live.Remove(vm); }

        internal static void Tick(float dt)
        {
            if (_live.Count == 0) return;
            _acc += dt;
            if (_acc < 0.5f) return;
            _acc = 0f;
            bool on = ArmyMuster622.On;
            string why = on ? ArmyMuster622.Blocked() : "off";
            for (int i = _live.Count - 1; i >= 0; i--)
            {
                try { _live[i].Set(on, why); } catch { _live.RemoveAt(i); }
            }
        }
    }

    /// <summary>622g: VM przycisku "Details" (pergamin i atrament jak przyciski paska 619e). Klik - ArmyMuster622.Request (karta w nastepnej klatce).</summary>
    public sealed class ArmMuster622VM : ViewModel
    {
        private bool _shown, _on = true, _hover;
        private string _why;

        internal ArmMuster622VM()
        {
            try { _shown = ArmyMuster622.On; } catch { _shown = false; }
        }

        internal void Set(bool shown, string why)
        {
            if (_shown != shown) { _shown = shown; OnPropertyChanged(nameof(IsShown)); }
            bool on = why == null;
            _why = why;
            if (_on != on) { _on = on; OnPropertyChanged(nameof(DetailsOn)); OnPropertyChanged(nameof(DetailsOff)); OnPropertyChanged(nameof(DetailsHover)); }
        }

        [DataSourceProperty] public bool IsShown { get { return _shown; } }
        [DataSourceProperty] public string DetailsText { get { return "Details"; } }
        [DataSourceProperty] public bool DetailsOn { get { return _on; } }
        [DataSourceProperty] public bool DetailsOff { get { return !_on; } }
        [DataSourceProperty] public bool DetailsHover { get { return _hover && _on; } }

        public void ExecuteDetails()
        {
            try { ArmyMuster622.Request("nakladka armii"); } catch (Exception e) { Log.Error("ArmMuster622VM.ExecuteDetails", e); }
        }

        public void ExecuteDetailsHoverBegin()
        {
            _hover = true; OnPropertyChanged(nameof(DetailsHover));
            string t = _on ? "Army muster: every party of the army - men, wounded, food, horses and harness, and the army's cohesion." : (_why ?? "Not now.");
            try { MBInformationManager.ShowHint(t); } catch { }
        }

        public void ExecuteDetailsHoverEnd()
        {
            _hover = false; OnPropertyChanged(nameof(DetailsHover));
            try { MBInformationManager.HideInformations(); } catch { }
        }
    }
}
