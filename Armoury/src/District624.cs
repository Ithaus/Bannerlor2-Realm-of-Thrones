using System;
using System.Collections.Generic;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Settlements;

namespace Armoury
{
    /// <summary>
    /// 624m-c - OKREG I JEGO PRACE NA JEDNEJ KARCIE (klucz DistrictCard624; wspolne czesci kart w Books624.cs). "The district and its works" w Village Affairs,
    /// zakladki (kazda tylko, gdy stara opcja bylaby widoczna):
    ///  - District: ksiega wiosek okregu (VillageBook.DistrictView - ten sam naglowek i wiersze co okno "Villages of the X district", ZC2 DailyLife.DistrictLine);
    ///    przycisk = stara opcja arm_district_village (lista wiosek z "Hear more").
    ///  - Works: DistrictWorks.HeadText i podpowiedz starej opcji; przycisk = stara opcja arm_works_village (okno czesci okregu, odbudowy, wplaty).
    ///  - Gear fund: VillageGear.HeadText / FundHeadText i oferta z warunku starej opcji (QuoteText albo powod); przycisk = stara opcja arm_gear_fund (Pay / Back).
    /// Wszystkie wplaty, odbudowy i czynsze ida dawna droga (te same funkcje) - karta tylko czyta i otwiera.
    /// </summary>
    internal static partial class Settle624
    {
        internal static bool DistrictCardOn { get { return AffairsOn && DistrictCard && ShopCards622.On; } }

        private const string OptDistrict = "arm_district_village", OptWorks = "arm_works_village", OptGear = "arm_gear_fund";

        private static CardSt DistrictOf(Settlement st)
        {
            var c = new CardSt { Place = st };
            if (st == null || !st.IsVillage) return c;
            if (ProbeOption(OptDistrict).Shown) AddTab(c, "District", OptDistrict, FillDistrict);
            if (ProbeOption(OptWorks).Shown) AddTab(c, "Works", OptWorks, FillWorks);
            if (ProbeOption(OptGear).Shown) AddTab(c, "Gear fund", OptGear, FillGear);
            return c;
        }

        static partial void RegisterDistrict624(CampaignGameStarter starter)
        {
            KeepConditions(OptDistrict, OptWorks, OptGear);
            bool ok = AddCardOption(starter, VillageMenus.MenuAffairs, DistrictVillage, "The district and its works", DistrictCond, DistrictCons);
            Log.Info(PC + "okreg i prace: opcja " + (ok ? "wpieta" : "NIEWPIETA") + " (klucz District Card 624 " + (AffairsOn && DistrictCard ? "TAK" : "NIE")
                     + ", karty ShopCards622 " + (ShopCards622.On ? "TAK" : "NIE") + ").");
        }

        private static bool DistrictCond(MenuCallbackArgs a)
        {
            try
            {
                a.optionLeaveType = GameMenuOption.LeaveType.Manage;
                if (!DistrictCardOn) return false;
                var st = Settlement.CurrentSettlement;
                if (st == null || !st.IsVillage) return false;
                var c = DistrictOf(st);
                if (c.Tabs.Count == 0) return false;
                a.Tooltip = Tip("The villages of this district and what you can put into them, on one parchment: " + Names(c) + ".");
                return true;
            }
            catch (Exception e) { CStumble("DistrictCond", e); return false; }
        }

        private static void DistrictCons(MenuCallbackArgs a)
        {
            try
            {
                var st = Settlement.CurrentSettlement;
                var c = DistrictOf(st);
                if (c.Tabs.Count == 0) return;
                OpenCard("okreg-prace", "The district of " + (st.Name != null ? st.Name.ToString() : "this village"), c, 0);
            }
            catch (Exception e) { CStumble("DistrictCons", e); }
        }

        private static void Line(StringBuilder sb, string t)
        {
            if (string.IsNullOrEmpty(t)) return;
            if (sb.Length > 0) sb.Append('\n');
            sb.Append(t.Trim());
        }

        private static void FillDistrict(Card5VM vm, ShopCards622.Spec s, CardSt c)
        {
            var st = c.Place;
            var sb = new StringBuilder();
            var rows = new List<VillageBook.DistRow>();
            string name, head;
            if (VillageBook.DistrictView(st, out name, out head, rows))
            {
                Line(sb, head);
                try { Line(sb, DailyLife.DistrictLine(st)); } catch (Exception e) { CStumble("DistrictLine", e); }
                foreach (var r in rows)
                {
                    if (r == null) continue;
                    sb.Append("\n\n").Append(r.Title ?? r.Name ?? "?");
                    string l = ((r.Line ?? "") + " " + (r.Share ?? "")).Trim();
                    if (l.Length > 0) sb.Append("\n      ").Append(l);
                }
            }
            else sb.Append("The villages of this district are not known yet.");
            OptionTab(vm, s, OptDistrict, sb.ToString(), "Hear more about a village");
        }

        private static void FillWorks(Card5VM vm, ShopCards622.Spec s, CardSt c)
        {
            var sb = new StringBuilder();
            try { Line(sb, DistrictWorks.HeadText(c.Place)); } catch (Exception e) { CStumble("Works.HeadText", e); }
            if (sb.Length == 0) sb.Append("Your works here: none.");
            OptionTab(vm, s, OptWorks, sb.ToString(), "Invest in the works");
        }

        private static void FillGear(Card5VM vm, ShopCards622.Spec s, CardSt c)
        {
            var sb = new StringBuilder();
            try { Line(sb, VillageGear.HeadText(c.Place)); } catch (Exception e) { CStumble("Gear.HeadText", e); }
            try { Line(sb, VillageGear.FundHeadText(c.Place)); } catch (Exception e) { CStumble("Gear.FundHeadText", e); }
            OptionTab(vm, s, OptGear, sb.ToString(), "Fund gear");
        }
    }
}
