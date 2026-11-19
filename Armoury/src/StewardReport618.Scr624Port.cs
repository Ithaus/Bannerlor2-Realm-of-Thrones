using System;
using System.Collections;
using System.Reflection;
using Helpers;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 624 - ZDJECIA EKRANU PORTU (etapy 210-216 bazy, StewardReport618.Scr624.cs): otwarcie floty jak ikona statku w pasku nawigacji
    /// (PortStateHelper.OpenAsManageFleet - PortState z gry, ekran GauntletPortScreen z NavalDLC), tylko gdy gracz ma statki, NavalDLC jest wczytany
    /// (typ GauntletPortScreen w domenie) i nie trwa bitwa; inaczej POMINIETE z powodem. Zdjecia: raport618-ekran624-port, -port-off (baza) oraz
    /// -port-czesc: pierwszy slot statku zaznaczony (panel ulepszen rozwiniety - lewa kolumna szersza) i pierwsza dostepna czesc "najechana"
    /// (dymek czesci InspectionPanel na papierze). Wszystko przez VM ekranu odbiciem (pole _dataSource, bez referencji do DLL NavalDLC).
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
            if (step != 0) { PortUndo624(); return; }   // shot = null - koniec zdjec ekranu
            try
            {
                var vm = PortVm624();
                var slot = PortFirst624(PortGet624(PortGet624(PortGet624(vm, "SelectedShip"), "Upgrades"), "UpgradeSlots"));
                if (slot == null) { Log.Info(P + "ekran port (624): brak VM statku albo slotow - bez zdjecia -czesc."); return; }
                PortCall624(slot, "ExecuteSelect");
                var piece = PortFirst624(PortGet624(slot, "AvailablePieces")) ?? PortGet624(slot, "SelectedPiece");
                if (piece != null) PortCall624(piece, "ExecuteInspectBegin");
                shot = "czesc";
                wait = 1.2f;
            }
            catch (Exception e) { Log.Info(P + "ekran port (624): zaznaczenie slotu nie powiodlo sie (" + e.GetType().Name + ": " + e.Message + ") - bez zdjecia -czesc."); }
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
