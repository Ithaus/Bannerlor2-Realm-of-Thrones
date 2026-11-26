using System;
using System.Collections;
using System.Reflection;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 624 - zdjecia autotestu ekranu ekwipunku (etapy 210-216 bazy, StewardReport618.Scr624.cs). Otwarcie i zamkniecie - baza
    /// (InventoryScreenHelper.OpenScreenAsInventory / CloseScreen). Dodatkowe zdjecia (plan 624 pkt 4.2):
    ///   -szukaj      prawe pole Search z tekstem "a" (VM SPInventoryVM.RightSearchText) - pole nad lista, lista przefiltrowana;
    ///   -rozwiniety  pierwszy niefiltrowany wiersz prawej listy zaznaczony (SPItemVM.IsSelected) - rozwiniecie z suwakiem;
    ///   -styl3       pasek w stylu 3 (MapBarSkin623.PhotoStyle) - wyglad gry ekranu z sama linia nad innym paskiem.
    /// VM odbiciem (pole typu SPInventoryVM na GauntletInventoryScreen) - bez referencji do nazw prywatnych pol; brak - zdjecie pominiete z logiem.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static bool _invStyle624;
        private static int _invStep624;   // wlasny licznik krokow (pominiety krok nie powtarza nastepnego zdjecia)

        static partial void ScrExtraInventory624(int step, ref string shot, ref float wait)
        {
            if (step == 0) _invStep624 = 0;
            // 299r3 (R2-69): -styl3 wylaczone z serii - pasek stylu 3 to stary wyglad (warstwa B na nim nie dziala, zdjecie bez wartosci);
            // style paska do wyboru to 6-9 (zdjecia pasek623-6..9)
            while (_invStep624 < 2)
            {
                int s = _invStep624++;
                if (s == 0)
                {
                    if (InvVmSet624("RightSearchText", "a")) { shot = "szukaj"; wait = 1.2f; return; }
                    Log.Info(P + "ekran ekwipunek (624): zdjecie -szukaj POMINIETE (brak SPInventoryVM.RightSearchText).");
                }
                else if (s == 1)
                {
                    InvVmSet624("RightSearchText", "");
                    if (InvSelectFirst624()) { shot = "rozwiniety"; wait = 1.5f; return; }
                    Log.Info(P + "ekran ekwipunek (624): zdjecie -rozwiniety POMINIETE (pusta prawa lista albo brak VM).");
                }
                else
                {
                    _invStyle624 = true;
                    MapBarSkin623.PhotoStyle(3);
                    shot = "styl3"; wait = 1.5f;
                    return;
                }
            }
            if (_invStyle624) { _invStyle624 = false; MapBarSkin623.PhotoStyle(-1); }
            // shot null - koniec dodatkowych zdjec
        }

        static partial void ScrCloseInventory624(ref bool done)
        {
            if (_invStyle624) { _invStyle624 = false; MapBarSkin623.PhotoStyle(-1); }   // przerwany krok -styl3 - pasek z powrotem
            // done zostaje false - zamyka baza (InventoryScreenHelper.CloseScreen)
        }

        private static object InvVm624()
        {
            var top = ScreenManager.TopScreen;
            if (top == null) return null;
            for (Type t = top.GetType(); t != null; t = t.BaseType)
                foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (f.FieldType.Name == "SPInventoryVM") return f.GetValue(top);
            return null;
        }

        private static bool InvVmSet624(string prop, object value)
        {
            try
            {
                var vm = InvVm624();
                var p = vm != null ? vm.GetType().GetProperty(prop, BindingFlags.Instance | BindingFlags.Public) : null;
                if (p == null || !p.CanWrite) return false;
                p.SetValue(vm, value, null);
                return true;
            }
            catch (Exception e) { Stumble("Scr624 ekwipunek " + prop, e); return false; }
        }

        private static bool InvSelectFirst624()
        {
            try
            {
                var vm = InvVm624();
                var lp = vm != null ? vm.GetType().GetProperty("RightItemListVM", BindingFlags.Instance | BindingFlags.Public) : null;
                var list = lp != null ? lp.GetValue(vm, null) as IEnumerable : null;
                if (list == null) return false;
                foreach (var it in list)
                {
                    if (it == null) continue;
                    var t = it.GetType();
                    var fp = t.GetProperty("IsFiltered", BindingFlags.Instance | BindingFlags.Public);
                    if (fp != null && fp.GetValue(it, null) is bool && (bool)fp.GetValue(it, null)) continue;
                    var sp = t.GetProperty("IsSelected", BindingFlags.Instance | BindingFlags.Public);
                    if (sp == null || !sp.CanWrite) return false;
                    sp.SetValue(it, true, null);
                    return true;
                }
                return false;
            }
            catch (Exception e) { Stumble("Scr624 ekwipunek zaznaczenie", e); return false; }
        }
    }
}
