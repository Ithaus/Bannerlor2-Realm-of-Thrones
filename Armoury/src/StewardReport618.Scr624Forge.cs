using System;
using System.Reflection;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting;
using TaleWorlds.Core;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 624k - ZDJECIA KUZNI (petla ekranow 624, etapy 210-216 bazy). Otwarcie tylko w menu miasta, bez misji/rozmowy/okna i bez roboty w tej kuzni
    /// (te same warunki co ForgeBillTest - wyjscie z ekranu nie otworzy paska ForgeJob), przez CraftingHelper.OpenCrafting (szablon OneHandedSword),
    /// inaczej POMINIETE z powodem. Zdjecia: raport618-ekran624-kuznia (CRAFT) i -off (baza), potem dodatkowe: -wytapianie, -oczyszczanie, -zbroja-bk
    /// (zakladka FORGE BannerKings przez polecenie VM ExecuteSwitchToArmor - mixin UIExtenderEx), -zlecenia (okno zlecen), -kowal (okno kowala),
    /// -wynik-uklad (okno wyniku "Weapon Crafted!" pokazane samym widzetem, bez kucia, bez wyplaty i bez danych - tylko uklad, ramy i pergamin).
    /// Zamkniecie: okienka zamkniete, okno wyniku z powrotem ukryte, ExecuteCancel na VM ekranu (do 4 prob - najpierw zamyka okienka), inaczej PopState.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static int _fgStep624;
        private static Widget _fgResShown624;
        private static FieldInfo _fgVmField624;
        private static Type _fgVmFieldOwner624;

        private static readonly string[] FgShots624 = { "wytapianie", "oczyszczanie", "zbroja-bk", "zlecenia", "kowal", "wynik-uklad" };

        static partial void ScrOpenForge624(ref string why)
        {
            _fgStep624 = 0;
            _fgResShown624 = null;
            why = FgBlocker624();
            if (why != null) return;
            CraftingTemplate tpl = null;
            foreach (var t in CraftingTemplate.All) { if (t != null && t.StringId == "OneHandedSword") { tpl = t; break; } }
            if (tpl == null && CraftingTemplate.All.Count > 0) tpl = CraftingTemplate.All[0];
            if (tpl == null) { why = "brak szablonu broni"; return; }
            Helpers.CraftingHelper.OpenCrafting(tpl);
            why = null;
        }

        /// <summary>Powod, dla ktorego teraz nie otwieramy kuzni (null - mozna). Jak ForgeBillTest.Blocker.</summary>
        private static string FgBlocker624()
        {
            if (Mission.Current != null) return "misja";
            var ms = ScreenManager.TopScreen as MapScreen;
            if (ms == null || !ms.IsInMenu) return "nie menu osady (kuznia tylko z menu miasta)";
            if (ms.IsEscapeMenuOpened || ms.IsInTownManagement || ms.IsInRecruitment || ms.IsInArmyManagement || ms.IsMapIncidentActive) return "okno na mapie";
            if (Card5Ask.AnyActive()) return "okno karty";
            var cm = Campaign.Current.ConversationManager;
            if (cm != null && cm.IsConversationInProgress) return "rozmowa";
            var st = Settlement.CurrentSettlement;
            if (st == null || !st.IsTown) return "nie w miescie";
            var beh = ArmouryBehavior.Instance;
            if (beh == null || beh.ProjectHoursLeftHere(st) > 0.01f) return "robota w tej kuzni";
            if (Hero.MainHero == null || Hero.MainHero.IsPrisoner) return "gracz";
            return null;
        }

        static partial void ScrExtraForge624(int step, ref string shot, ref float wait)
        {
            if (step == 0) _fgStep624 = 0;
            var vm = FgVm624();
            if (vm == null) { Log.Info(P + "kuznia (624): brak VM ekranu - bez zdjec dodatkowych."); return; }
            while (_fgStep624 < FgShots624.Length)
            {
                int k = _fgStep624++;
                string res = null;
                try { res = FgAction624(vm, k); }
                catch (Exception e) { res = "wyjatek " + e.GetType().Name; Stumble("ScrExtraForge624 " + FgShots624[k], e); }
                if (res == null) { shot = FgShots624[k]; wait = k == 5 ? 1.5f : 1.2f; return; }
                Log.Info(P + "kuznia (624): zdjecie -" + FgShots624[k] + " POMINIETE (" + res + ").");
            }
            try { FgUndo624(vm); } catch (Exception e) { Stumble("ScrExtraForge624 koniec", e); }
        }

        /// <summary>Akcja przed zdjeciem k (null - zrobione, inaczej powod pominiecia). Poprzednie okienko zamykane przed nastepnym.</summary>
        private static string FgAction624(CraftingVM vm, int k)
        {
            switch (k)
            {
                case 0: vm.ExecuteSwitchToSmelting(); return null;
                case 1: vm.ExecuteSwitchToRefinement(); return null;
                case 2:
                    {
                        var c = ScreenSkin624.Ctx(Scr624.Forge);
                        var root = c != null ? c.Mark : null;
                        if (root == null || root.FindChild("ArmorCraftingCategoryParent", true) == null) return "brak zakladki BannerKings";
                        vm.ExecuteCommand("ExecuteSwitchToArmor", new object[0]);
                        return null;
                    }
                case 3:
                    {
                        vm.ExecuteSwitchToCrafting();
                        var wd = Get624(vm, "WeaponDesign");
                        var op = Get624(wd, "CraftingOrderPopup");
                        if (op == null) return "brak CraftingOrderPopup";
                        if (!Call624(op, "ExecuteOpenPopup")) return "brak ExecuteOpenPopup okna zlecen";
                        return null;
                    }
                case 4:
                    {
                        var wd = Get624(vm, "WeaponDesign");
                        var op = Get624(wd, "CraftingOrderPopup");
                        if (op != null) Call624(op, "ExecuteCloseWithoutSelection");
                        var hp = Get624(vm, "CraftingHeroPopup");
                        if (hp == null) return "brak CraftingHeroPopup";
                        if (!Call624(hp, "ExecuteOpenPopup")) return "brak ExecuteOpenPopup okna kowala";
                        return null;
                    }
                case 5:
                    {
                        var hp = Get624(vm, "CraftingHeroPopup");
                        if (hp != null) Call624(hp, "ExecuteClosePopup");
                        var c = ScreenSkin624.Ctx(Scr624.Forge);
                        var root = c != null ? c.Mark : null;
                        var pop = root != null ? root.FindChild("NewCraftedWeaponPopupWidget", true) : null;
                        if (pop == null) return "brak NewCraftedWeaponPopupWidget";
                        if (pop.IsVisible) return "okno wyniku juz otwarte (kucie w toku)";
                        pop.IsVisible = true;   // sam widzet: VM bez zmian (bez kucia, bez wyplaty) - zdjecie ukladu okna
                        _fgResShown624 = pop;
                        return null;
                    }
            }
            return "nieznany krok";
        }

        /// <summary>Po zdjeciach: okno wyniku z powrotem ukryte, okienka zamkniete, zakladka CRAFT.</summary>
        private static void FgUndo624(CraftingVM vm)
        {
            if (_fgResShown624 != null) { try { _fgResShown624.IsVisible = false; } catch { } _fgResShown624 = null; }
            if (vm == null) return;
            var wd = Get624(vm, "WeaponDesign");
            var op = Get624(wd, "CraftingOrderPopup");
            if (op != null && Equals(Get624(op, "IsVisible"), true)) Call624(op, "ExecuteCloseWithoutSelection");
            var hp = Get624(vm, "CraftingHeroPopup");
            if (hp != null && Equals(Get624(hp, "IsVisible"), true)) Call624(hp, "ExecuteClosePopup");
        }

        static partial void ScrCloseForge624(ref bool done)
        {
            done = true;
            var gsm = Game.Current != null ? Game.Current.GameStateManager : null;
            var vm = FgVm624();
            try { FgUndo624(vm); } catch (Exception e) { Stumble("ScrCloseForge624 okienka", e); }
            if (gsm == null || !(gsm.ActiveState is CraftingState)) { Log.Info(P + "kuznia (624): ekran juz zamkniety."); return; }
            if (vm != null)
            {
                for (int i = 0; i < 4 && gsm.ActiveState is CraftingState; i++) vm.ExecuteCancel();
                if (!(gsm.ActiveState is CraftingState)) { Log.Info(P + "kuznia (624): zamknieta (ExecuteCancel)."); return; }
            }
            gsm.PopState();
            Log.Info(P + "kuznia (624): zamknieta (PopState" + (vm == null ? ", brak VM" : "") + ").");
        }

        /// <summary>VM ekranu kuzni: pole typu CraftingVM ekranu na wierzchu (GauntletCraftingScreen; nazwa pola bez znaczenia).</summary>
        private static CraftingVM FgVm624()
        {
            var top = ScreenManager.TopScreen;
            if (top == null) return null;
            var t = top.GetType();
            if (_fgVmField624 == null || _fgVmFieldOwner624 != t)
            {
                _fgVmField624 = null; _fgVmFieldOwner624 = t;
                for (Type x = t; x != null && _fgVmField624 == null; x = x.BaseType)
                    foreach (var f in x.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        if (typeof(CraftingVM).IsAssignableFrom(f.FieldType)) { _fgVmField624 = f; break; }
            }
            return _fgVmField624 != null ? _fgVmField624.GetValue(top) as CraftingVM : null;
        }

        private static object Get624(object o, string prop)
        {
            if (o == null) return null;
            var p = o.GetType().GetProperty(prop, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return p != null && p.CanRead && p.GetIndexParameters().Length == 0 ? p.GetValue(o, null) : null;
        }

        private static bool Call624(object o, string method)
        {
            if (o == null) return false;
            var m = o.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            if (m == null) return false;
            m.Invoke(o, null);
            return true;
        }
    }
}
