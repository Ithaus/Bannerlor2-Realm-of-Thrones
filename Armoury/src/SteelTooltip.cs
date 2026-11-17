using System;
using HarmonyLib;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;

namespace Armoury
{
    /// <summary>
    /// 177: linia o stali w podpowiedzi przedmiotu - w obu oknach gry: podpowiedz (RefreshItemTooltip - kuznia, mapa) i panel
    /// przedmiotu na ekranie ekwipunku i targu (ItemMenuVM.SetItem - tam gra nie wola RefreshItemTooltip; krytyka 177 pkt 10).
    /// Osobne postfiksy obok TooltipCondition (ten sam cel, niezalezne).
    /// </summary>
    internal static class SteelTooltip
    {
        /// <summary>(nazwa wiersza, tresc) albo null - nic do dopisania.</summary>
        internal static string[] LineFor(ItemObject item)
        {
            try
            {
                if (item == null) return null;
                if (item == Recipes.MaterialItem(CraftingMaterials.Iron6))
                    return new[] { "Steel", "The finest steel of the castle forges - good steel, but not Valyrian." };
                // 177-2: klinga ze spisu stali valyrianskiej - ile stali niesie i kto moze ja przekuc; 563c: w kg (masa klingi)
                if (ValyrianBlades.Is(item))
                    return new[] { "Valyrian steel", ValyrianBlades.KgText(ValyrianBlades.SteelG(item.StringId))
                                   + " kg of Valyrian steel in its blade. No smith alive can make more; only the masters of Qohor"
                                   + (Settings.Current != null && Settings.Current.ValyrianIngots ? (Settings.Current.ValyrianNeedsLegendarySmith ? " and a Legendary Smith" : " and a smith at your forge") : "") + " can rework it."
                                   // 614: przetop na sztaby - kazdy kowal
                                   + (Settings.Current != null && Settings.Current.ValyrianIngots ? " Any smith can melt it into ingots." : "") };
            }
            catch { }
            return null;
        }
    }

    [HarmonyPatch(typeof(TooltipRefresherCollection), "RefreshItemTooltip")]
    internal static class SteelTooltipPatch
    {
        private static void Postfix(PropertyBasedTooltipVM propertyBasedTooltipVM, object[] args)
        {
            try
            {
                var elN = args != null && args.Length > 0 ? args[0] as EquipmentElement? : null;
                if (elN == null || propertyBasedTooltipVM == null) return;
                // 426b: zlota linia "Unique" (ten sam predykat co zdobycz - UniqueSpoils.Is); null - nic
                var gold = UniqueGold.LineFor(elN.Value.Item);
                if (gold != null) propertyBasedTooltipVM.AddColoredProperty("", gold, UniqueGold.Gold);
                var line = SteelTooltip.LineFor(elN.Value.Item);
                if (line == null) return;
                propertyBasedTooltipVM.AddProperty(" ", " ");
                propertyBasedTooltipVM.AddProperty("", line[1], 0, TooltipProperty.TooltipPropertyFlags.MultiLine);
            }
            catch (Exception e) { Log.Error("SteelTooltip", e); }
        }
    }

    [HarmonyPatch(typeof(TaleWorlds.CampaignSystem.ViewModelCollection.Inventory.ItemMenuVM), "SetItem")]
    internal static class SteelItemMenuPatch
    {
        private static System.Reflection.FieldInfo _targetField;

        private static void Postfix(TaleWorlds.CampaignSystem.ViewModelCollection.Inventory.ItemMenuVM __instance)
        {
            try
            {
                if (_targetField == null)
                    _targetField = AccessTools.Field(typeof(TaleWorlds.CampaignSystem.ViewModelCollection.Inventory.ItemMenuVM), "_targetItem");
                var itemVm = _targetField != null ? _targetField.GetValue(__instance) as TaleWorlds.Core.ViewModelCollection.ItemVM : null;
                if (itemVm == null) return;
                var list = __instance.TargetItemProperties;
                if (list == null) return;
                // 426b: zlota linia "Unique" na koncu panelu (na koncu, nie na gorze: wiersze panelu i panelu porownania ida obok siebie)
                var gold = UniqueGold.LineFor(itemVm.ItemRosterElement.EquipmentElement.Item);
                if (gold != null)
                    list.Add(new TaleWorlds.CampaignSystem.ViewModelCollection.Inventory.ItemMenuTooltipPropertyVM("", gold, 0, UniqueGold.Gold, false, null, TooltipProperty.TooltipPropertyFlags.None, null, false));
                var line = SteelTooltip.LineFor(itemVm.ItemRosterElement.EquipmentElement.Item);
                if (line == null) return;
                list.Add(new TaleWorlds.CampaignSystem.ViewModelCollection.Inventory.ItemMenuTooltipPropertyVM(" ", " ", 0, false, null, null, false));
                list.Add(new TaleWorlds.CampaignSystem.ViewModelCollection.Inventory.ItemMenuTooltipPropertyVM(line[0], line[1], 0, false, null, null, false));
            }
            catch (Exception e) { Log.Error("SteelItemMenu", e); }
        }
    }
}
