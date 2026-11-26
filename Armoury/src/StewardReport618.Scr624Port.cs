using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Helpers;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 624 - ZDJECIA EKRANU PORTU (etapy 210-216 bazy, StewardReport618.Scr624.cs): otwarcie floty jak ikona statku w pasku nawigacji
    /// (PortStateHelper.OpenAsManageFleet - PortState z gry, ekran GauntletPortScreen z NavalDLC), tylko gdy gracz ma statki, NavalDLC jest wczytany
    /// (typ GauntletPortScreen w domenie) i nie trwa bitwa; inaczej POMINIETE z powodem. Zdjecia: raport618-ekran624-port, -port-off (baza) oraz
    /// -port-czesc: pierwszy slot statku zaznaczony (panel ulepszen rozwiniety - lewa kolumna szersza); -port-dymek: pierwsza dostepna czesc
    /// "najechana" (dymek czesci InspectionPanel na papierze). VM ekranu odbiciem (pole _dataSource, bez referencji do DLL NavalDLC).
    /// Recenzja: sam VM nie pokazuje dymku - PortPieceInspectionWidget ma alfe 1 tylko przy _targetPiece (ustawianym z myszy nad czescia),
    /// wiec krok dymku wskazuje widzetowi pierwsza widoczna czesc (SetTargetPiece, a gdy nie przyjmie - pole _targetPiece). Osobny krok, bo
    /// widzety czesci powstaja dopiero po zaznaczeniu slotu.
    /// Zamkniecie: odznaczenie slotu, koniec najechania, potem baza (PopState stanu portu - jak Cancel bez zmian).
    /// </summary>
    internal static partial class StewardReport618
    {
        private static int _portNaval624;   // 0 - nie sprawdzano, 1 - NavalDLC jest, 2 - brak

        static partial void ScrOpenPort624(ref string why)
        {
            try
            {
                if (!PortNaval624()) { why = "brak NavalDLC (ekran portu)"; return; }
                var main = PartyBase.MainParty;
                if (main == null || main.Ships == null || main.Ships.Count == 0) { why = "gracz bez statkow"; return; }
                if (MobileParty.MainParty != null && MobileParty.MainParty.MapEvent != null) { why = "trwa bitwa"; return; }
                PortStateHelper.OpenAsManageFleet(new MBReadOnlyList<Ship>());
                why = null;
            }
            catch (Exception e) { why = "otwarcie nie powiodlo sie (" + e.GetType().Name + ": " + e.Message + ")"; }
        }

        static partial void ScrExtraPort624(int step, ref string shot, ref float wait)
        {
            if (step > 1) { PortUndo624(); return; }   // shot = null - koniec zdjec ekranu
            try
            {
                var vm = PortVm624();
                var slot = PortFirst624(PortGet624(PortGet624(PortGet624(vm, "SelectedShip"), "Upgrades"), "UpgradeSlots"));
                if (slot == null) { Log.Info(P + "ekran port (624): brak VM statku albo slotow - bez zdjec -czesc/-dymek."); PortUndo624(); return; }
                if (step == 0)
                {
                    PortCall624(slot, "ExecuteSelect");
                    shot = "czesc";
                    wait = 1.2f;
                    return;
                }
                var avail = PortFirst624(PortGet624(slot, "AvailablePieces"));
                var piece = avail ?? PortGet624(slot, "SelectedPiece");
                if (piece == null) { Log.Info(P + "ekran port (624): slot bez czesci - bez zdjecia -dymek."); PortUndo624(); return; }
                PortCall624(piece, "ExecuteInspectBegin");
                if (!PortTarget624(avail != null ? "UpgradesInnerPanel" : "SlotsInnerPanel"))
                    Log.Info(P + "ekran port (624): dymek bez widzetu czesci (PortPieceInspectionWidget/PortInspectionParentWidget) - zdjecie -dymek moze byc bez dymku.");
                shot = "dymek";
                wait = 1.0f;
                _scrTips624 = true;   // 299r3: dymek czesci to tresc zdjecia - bramka bez gaszenia dymka i ruszania kursora
            }
            catch (Exception e) { Log.Info(P + "ekran port (624): krok " + step + " nie powiodl sie (" + e.GetType().Name + ": " + e.Message + ")."); PortUndo624(); }
        }

        /// <summary>Dymek czesci wskazuje pierwsza widoczna czesc (PortInspectionParentWidget) w panelu area - jak mysz nad czescia. true - wskazane.</summary>
        private static bool PortTarget624(string area)
        {
            var c = ScreenSkin624.Ctx(Scr624.Port);
            var root = c != null ? c.Root : null;
            if (root == null) return false;
            Widget insp = null, box = null, target = null;
            var q = new List<Widget> { root };
            for (int i = 0; i < q.Count && q.Count < 8000; i++)
            {
                var w = q[i];
                if (insp == null && w.GetType().Name == "PortPieceInspectionWidget") insp = w;
                if (box == null && w.Id == area) box = w;
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null) q.Add(ch); }
            }
            if (insp == null || box == null) return false;
            q.Clear();
            q.Add(box);
            for (int i = 0; i < q.Count && target == null && q.Count < 8000; i++)
            {
                var w = q[i];
                if (!w.IsVisible) continue;
                if (w.GetType().Name == "PortInspectionParentWidget") { target = w; break; }
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null) q.Add(ch); }
            }
            if (target == null) return false;
            var m = insp.GetType().GetMethod("SetTargetPiece", PortBf624);
            if (m != null && m.GetParameters().Length == 1) m.Invoke(insp, new object[] { target });
            var f = insp.GetType().GetField("_targetPiece", PortBf624);
            if (f != null && f.GetValue(insp) == null && f.FieldType.IsInstanceOfType(target)) f.SetValue(insp, target);
            return f == null || f.GetValue(insp) != null;
        }

        static partial void ScrClosePort624(ref bool done)
        {
            PortUndo624();
            done = false;   // zamkniecie bazy: PopState stanu portu (bez zmian floty)
        }

        /// <summary>Odznaczenie slotu i koniec najechania czesci (VM ekranu); bez VM - nic.</summary>
        private static void PortUndo624()
        {
            try
            {
                var vm = PortVm624();
                if (vm == null) return;
                var insp = PortGet624(vm, "InspectedUpgrade");
                if (insp != null) PortCall624(insp, "ExecuteInspectEnd");
                PortCall624(vm, "ExecuteDeselectSlot");
            }
            catch (Exception e) { Log.Info(P + "ekran port (624): odznaczenie slotu - " + e.GetType().Name + ": " + e.Message + "."); }
        }

        private static bool PortNaval624()
        {
            if (_portNaval624 == 0)
            {
                _portNaval624 = 2;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type t = null;
                    try { t = asm.GetType("NavalDLC.GauntletUI.Screens.GauntletPortScreen", false); } catch { }
                    if (t != null) { _portNaval624 = 1; break; }
                }
            }
            return _portNaval624 == 1;
        }

        /// <summary>PortVM ekranu portu na wierzchu (pole _dataSource GauntletPortScreen) - null, gdy na wierzchu nie port.</summary>
        private static object PortVm624()
        {
            var top = ScreenManager.TopScreen;
            if (top == null || top.GetType().Name != "GauntletPortScreen") return null;
            return PortGet624(top, "_dataSource");
        }

        private const BindingFlags PortBf624 = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static object PortGet624(object o, string member)
        {
            if (o == null) return null;
            for (var t = o.GetType(); t != null; t = t.BaseType)
            {
                var p = t.GetProperty(member, PortBf624 | BindingFlags.DeclaredOnly);
                if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(o, null);
                var f = t.GetField(member, PortBf624 | BindingFlags.DeclaredOnly);
                if (f != null) return f.GetValue(o);
            }
            return null;
        }

        private static object PortFirst624(object list)
        {
            var l = list as IList;
            return l != null && l.Count > 0 ? l[0] : null;
        }

        private static void PortCall624(object o, string method)
        {
            if (o == null) return;
            var m = o.GetType().GetMethod(method, PortBf624, null, Type.EmptyTypes, null);
            if (m != null) m.Invoke(o, null);
        }
    }
}
