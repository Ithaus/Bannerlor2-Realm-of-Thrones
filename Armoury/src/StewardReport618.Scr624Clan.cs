using System;
using System.Reflection;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 624 - zdjecia autotestu ekranu rodu (etapy 213/214 bazy, StewardReport618.Scr624.cs). Otwarcie i zamkniecie - baza (ClanState / PopState).
    /// Dodatkowe zdjecia: -partie, -lenna, -inne (ClanManagementVM.SetSelectedCategory 1..3 odbiciem, jak FiefsShotTest), -dwor i -domena (BK: komenda
    /// SelectCourt/SelectDemesne przez ViewModel.ExecuteCommand - mixin BK przez UIExtenderEx; zakladka niewidoczna albo komenda bez skutku -
    /// zdjecie pominiete z logiem), na koniec -czlonkowie (powrot na zakladke 0). Brak VM albo metody - log raz, bez wywrotki.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static int _clanShotNext624;

        static partial void ScrExtraClan624(int step, ref string shot, ref float wait)
        {
            if (step == 0) _clanShotNext624 = 0;
            while (_clanShotNext624 < 6)
            {
                int s = _clanShotNext624++;
                string name = null;
                try { name = ClanShotStep624(s); }
                catch (Exception e) { Log.Info(P + "ekran rod (624): krok zdjecia " + s + " - " + e.GetType().Name + ": " + e.Message + " - pominiety."); }
                if (name != null) { shot = name; wait = 1.2f; return; }
            }
            shot = null;
        }

        /// <summary>Akcja kroku; nazwa zdjecia albo null (krok pominiety).</summary>
        private static string ClanShotStep624(int s)
        {
            var vm = ClanVm624();
            if (vm == null) { if (s == 0) Log.Info(P + "ekran rod (624): brak ClanManagementVM na ekranie - bez zdjec zakladek."); return null; }
            switch (s)
            {
                case 0: return ClanCategory624(vm, 1) ? "partie" : null;
                case 1: return ClanCategory624(vm, 2) ? "lenna" : null;
                case 2: return ClanCategory624(vm, 3) ? "inne" : null;
                case 3: return ClanBk624(vm, "SelectCourt") ? "dwor" : null;
                case 4: return ClanBk624(vm, "SelectDemesne") ? "domena" : null;
                case 5: return ClanCategory624(vm, 0) ? "czlonkowie" : null;
            }
            return null;
        }

        private static object ClanVm624()
        {
            var scr = ScreenManager.TopScreen;
            if (scr == null) return null;
            const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            for (Type t = scr.GetType(); t != null; t = t.BaseType)
            {
                var pi = t.GetProperty("_dataSource", F | BindingFlags.DeclaredOnly);
                if (pi != null) { var v = pi.GetValue(scr, null); if (v != null) return v; }
                var fi = t.GetField("_dataSource", F | BindingFlags.DeclaredOnly);
                if (fi != null) { var v = fi.GetValue(scr); if (v != null) return v; }
            }
            return null;
        }

        private static bool ClanCategory624(object vm, int i)
        {
            var mi = vm.GetType().GetMethod("SetSelectedCategory", new[] { typeof(int) });
            if (mi == null) { Log.Info(P + "ekran rod (624): brak SetSelectedCategory(int) - zakladka " + i + " pominieta."); return false; }
            mi.Invoke(vm, new object[] { i });
            return true;
        }

        /// <summary>Zakladka BK przez komende mixinu (UIExtenderEx kieruje ExecuteCommand do mixinu). Skutek sprawdzony w drzewie: zakladki gry
        /// (Members/Parties/Fiefs/Other) schowane i jakis widoczny przycisk zakladki wybrany (zakladka BK wylaczona - przycisk niewidoczny) - inaczej
        /// zdjecie pominiete z logiem.</summary>
        private static bool ClanBk624(object vm, string command)
        {
            var v = vm as ViewModel;
            if (v == null) return false;
            var c = ScreenSkin624.Ctx(Scr624.Clan);
            var root = c != null ? c.Root : null;
            if (root == null) return false;
            v.ExecuteCommand(command, new object[0]);
            bool vanilla = ClanShown624(root.FindChild("ClanMembersWidget", true)) || ClanShown624(root.FindChild("ClanPartiesWidget", true))
                           || ClanShown624(root.FindChild("ClanFiefsWidget", true)) || ClanShown624(root.FindChild("ClanIncomeWidget", true));
            bool tab = false;
            var top = root.FindChild("TopPanel", true);
            if (top != null)
            {
                foreach (var w in c.All(top))
                {
                    var b = w as TaleWorlds.GauntletUI.BaseTypes.ButtonWidget;
                    if (b == null || !b.IsSelected || !ClanShown624(b)) continue;
                    string bn = Scr624Ctx.BaseName(c.GameBrush(b));
                    if (bn != null && bn.StartsWith("Header.Tab.", StringComparison.Ordinal)) { tab = true; break; }
                }
            }
            if (vanilla || !tab) { Log.Info(P + "ekran rod (624): " + command + " bez skutku (zakladka BK niewidoczna albo wylaczona) - zdjecie pominiete."); return false; }
            Log.Info(P + "ekran rod (624): " + command + " wykonane.");
            return true;
        }

        /// <summary>Widzet i wszyscy jego rodzice widoczni.</summary>
        private static bool ClanShown624(TaleWorlds.GauntletUI.BaseTypes.Widget w)
        {
            for (int i = 0; i < 64 && w != null; i++, w = w.ParentWidget) if (!w.IsVisible) return false;
            return true;
        }
    }
}
