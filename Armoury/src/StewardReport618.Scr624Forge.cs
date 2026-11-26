using System;
using System.Reflection;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting;
using TaleWorlds.CampaignSystem.ViewModelCollection.WeaponCrafting.WeaponDesign;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection;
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
    /// -wynik-uklad (okno wyniku "Weapon Crafted!" z danymi biezacego projektu - 624z FgFillResult624: VM okna gry z podgladem, bez kucia, bez wyplaty,
    /// bez przedmiotu w sakwach; gdy sie nie da - jak dotad sam widzet bez danych, z linia w logu).
    /// Zamkniecie: okienka zamkniete, okno wyniku z powrotem ukryte, ExecuteCancel na VM ekranu (do 4 prob - najpierw zamyka okienka), inaczej PopState.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static int _fgStep624;
        private static Widget _fgResShown624;
        private static FieldInfo _fgVmField624;
        private static Type _fgVmFieldOwner624;

        private static readonly string[] FgShots624 = { "wytapianie", "oczyszczanie", "zbroja-bk", "zlecenia", "kowal", "wynik-uklad", "historia", "szablon" };   // 299: + okna historii i wyboru szablonu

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
                        var wd5 = vm.WeaponDesign;
                        if (pop.IsVisible || (wd5 != null && wd5.IsInFinalCraftingStage)) return "okno wyniku juz otwarte (kucie w toku)";
                        // 624z: okno z DANYMI biezacego projektu (bez kucia, bez wyplaty, bez przedmiotu w sakwach) - wczesniej sam widzet bez VM:
                        // puste okno (DataSource {CraftingResultPopup} = null), zdjecie niczego nie dowodzilo
                        // recenzja 624z: wyjatek VM gry (konstruktor okna, podglad) - powrot do stanu sprzed i zdjecie samego ukladu, nie POMINIETE
                        string why5;
                        try { why5 = FgFillResult624(wd5); }
                        catch (Exception e5) { FgResUndo624(); why5 = "wyjatek " + e5.GetType().Name; Stumble("FgFillResult624", e5); }
                        if (why5 == null) return null;
                        Log.Info(P + "kuznia (624): okno wyniku bez danych (" + why5 + ") - zdjecie samego ukladu.");
                        pop.IsVisible = true;   // sam widzet: VM bez zmian - zdjecie ukladu okna
                        _fgResShown624 = pop;
                        return null;
                    }
                case 6:
                    {
                        // 299: okno historii projektow (przycisk History) - najpierw okno wyniku z powrotem jak przed zdjeciem
                        FgResUndo624();
                        if (_fgResShown624 != null) { try { _fgResShown624.IsVisible = false; } catch { } _fgResShown624 = null; }
                        var hist = Get624(vm.WeaponDesign, "CraftingHistory");
                        if (hist == null) return "brak CraftingHistory";
                        if (!Call624(hist, "ExecuteOpen")) return "brak ExecuteOpen okna historii";
                        return null;
                    }
                case 7:
                    {
                        // 299: okno wyboru szablonu broni (Free build -> klasa broni) - zamkniecie bez wyboru w FgUndo624
                        var hist = Get624(vm.WeaponDesign, "CraftingHistory");
                        if (hist != null && Equals(Get624(hist, "IsVisible"), true)) Call624(hist, "ExecuteCancel");
                        var cls = Get624(vm.WeaponDesign, "WeaponClassSelectionPopup");
                        if (cls == null) return "brak WeaponClassSelectionPopup";
                        if (!Call624(cls, "ExecuteOpenPopup")) return "brak ExecuteOpenPopup okna szablonu";
                        return null;
                    }
            }
            return "nieznany krok";
        }

        /// <summary>Po zdjeciach: okno wyniku z powrotem ukryte, okienka zamkniete, zakladka CRAFT.</summary>
        private static void FgUndo624(CraftingVM vm)
        {
            FgResUndo624();
            if (_fgResShown624 != null) { try { _fgResShown624.IsVisible = false; } catch { } _fgResShown624 = null; }
            if (vm == null) return;
            var wd = Get624(vm, "WeaponDesign");
            var op = Get624(wd, "CraftingOrderPopup");
            if (op != null && Equals(Get624(op, "IsVisible"), true)) Call624(op, "ExecuteCloseWithoutSelection");
            var hp = Get624(vm, "CraftingHeroPopup");
            if (hp != null && Equals(Get624(hp, "IsVisible"), true)) Call624(hp, "ExecuteClosePopup");
            var hist = Get624(wd, "CraftingHistory");   // 299: okno historii i wyboru szablonu
            if (hist != null && Equals(Get624(hist, "IsVisible"), true)) Call624(hist, "ExecuteCancel");
            var cls = Get624(wd, "WeaponClassSelectionPopup");
            if (cls != null && Equals(Get624(cls, "IsVisible"), true)) Call624(cls, "ExecuteClosePopup");
        }

        private static WeaponDesignVM _fgResWd624;
        private static WeaponDesignResultPopupVM _fgResVm624, _fgResPrev624;

        /// <summary>624z: okno wyniku na zdjecie z danymi biezacego projektu: WeaponDesignResultPopupVM gry z podgladem przedmiotu (Crafting.GetCurrentCraftedItemObject
        /// - przedmiot podgladu, NIE rejestrowany, nic nie trafia do sakw), statystyki z PrimaryPropertyList projektu, model z zarejestrowanej broni tego samego
        /// szablonu (podglad nie jest w MBObjectManager - ItemTableau by go nie znalazl). _crafting = null: przez latki CraftPopup (RefreshUsages z przedmiotu,
        /// Done/ExecuteCancel = tylko nasze zamkniecie - zadnego SetCraftedWeaponName ani CompleteOrder). Widocznosc okna przez IsInFinalCraftingStage (wiazanie
        /// prefabu). null - pokazane, inaczej powod.</summary>
        private static string FgFillResult624(WeaponDesignVM wd)
        {
            if (wd == null) return "brak WeaponDesign";
            var st = Game.Current != null ? Game.Current.GameStateManager.ActiveState as CraftingState : null;
            var crafting = st != null ? st.CraftingLogic : null;
            if (crafting == null) return "brak Crafting w stanie kuzni";
            var item = crafting.GetCurrentCraftedItemObject(false);
            if (item == null) return "brak przedmiotu podgladu";
            var props = new MBBindingList<WeaponDesignResultPropertyItemVM>();
            var pl = wd.PrimaryPropertyList;
            if (pl != null)
                foreach (var p in pl)
                    if (p != null && p.Description != null)
                        props.Add(new WeaponDesignResultPropertyItemVM(p.Description, p.PropertyValue, 0f, p.Type == CraftingTemplate.CraftingStatTypes.Weight));
            var visual = new ItemCollectionElementViewModel();
            var model = FgModelItem624(crafting.CurrentCraftingTemplate);
            if (model != null) { try { visual.FillFrom(new EquipmentElement(model, null), null); } catch { visual = new ItemCollectionElementViewModel(); } }
            var name = crafting.CraftedWeaponName ?? item.Name;
            var popup = new WeaponDesignResultPopupVM(item, name, FgResUndo624, null, null, visual,
                wd.WeaponFlagIconsList ?? new MBBindingList<TaleWorlds.CampaignSystem.ViewModelCollection.Inventory.ItemFlagVM>(),
                delegate { return props; }, delegate { });
            popup.DesignResultPropertyList = props;
            popup.CanConfirm = true;
            _fgResPrev624 = wd.CraftingResultPopup;
            _fgResVm624 = popup;
            _fgResWd624 = wd;
            wd.CraftingResultPopup = popup;
            wd.IsInFinalCraftingStage = true;
            Log.Info(P + "kuznia (624): okno wyniku z danymi projektu (statystyk " + props.Count + ", model " + (model != null ? model.StringId : "brak - bez broni tego szablonu") + ").");
            return null;
        }

        /// <summary>Zarejestrowana bron z kuzni tego samego szablonu (tylko do modelu w oknie wyniku na zdjeciu).</summary>
        private static ItemObject FgModelItem624(CraftingTemplate tpl)
        {
            if (tpl == null) return null;
            ItemObject any = null;
            foreach (var it in TaleWorlds.ObjectSystem.MBObjectManager.Instance.GetObjectTypeList<ItemObject>())
            {
                if (it == null || !it.IsCraftedWeapon || it.WeaponDesign == null || it.WeaponDesign.Template != tpl) continue;
                if (!it.NotMerchandise) return it;
                if (any == null) any = it;
            }
            return any;
        }

        /// <summary>Okno wyniku ze zdjecia zamkniete: stary VM okna z powrotem, etap kucia wylaczony (Done, ExecuteCancel i koniec zdjec - ta sama droga).</summary>
        private static void FgResUndo624()
        {
            var wd = _fgResWd624;
            var vm = _fgResVm624;
            _fgResWd624 = null; _fgResVm624 = null;
            if (wd == null) { _fgResPrev624 = null; return; }
            try
            {
                if (wd.IsInFinalCraftingStage) wd.IsInFinalCraftingStage = false;
                if (ReferenceEquals(wd.CraftingResultPopup, vm)) wd.CraftingResultPopup = _fgResPrev624;
                if (Game.Current != null) Game.Current.EventManager.TriggerEvent(new CraftingWeaponResultPopupToggledEvent(false));
            }
            catch (Exception e) { Stumble("FgResUndo624", e); }
            _fgResPrev624 = null;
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
