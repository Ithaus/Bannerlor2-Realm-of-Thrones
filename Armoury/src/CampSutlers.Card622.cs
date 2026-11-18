using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace Armoury
{
    /// <summary>
    /// 622c - fakty karty rzedu markietanow (ShopCards622, karta nad menu arm_camp_sutlers): obozowisko i kramy, miasto, z ktorego wiezie sie towar, ranni i ilu
    /// cyrulicy jeszcze dzis opatrza, morale i ostatnia zabawa, praczki, gotowka markietanow na skup. Te same liczby co warunki opcji menu - tylko odczyt.
    /// </summary>
    internal static partial class CampSutlers
    {
        internal static void Facts622(Card5VM vm)
        {
            Roll();
            int men, stalls; string why;
            bool can = Can(out men, out stalls, out why);
            ShopCards622.Head(vm, "The row");
            if (!can)
            {
                ShopCards622.Fact(vm, "Sutlers", "not here", Card5RowVM.Loss, why);
                ShopCards622.Fact(vm, "Your purse", ShopCards622.Gold(ShopCards622.PlayerGold()));
                return;
            }
            ShopCards622.Fact(vm, "Camp", CampText(men, stalls));
            ShopCards622.Fact(vm, "Stalls", stalls + " (one for every " + PerStall() + " men, at most " + MaxStalls() + ")");
            Settlement622(vm);
            ShopCards622.Fact(vm, "Their prices", "the town's +" + (Markup() * 100f).ToString("0", Inv) + "%", Card5RowVM.Plain, "The rest is for the cartage.");
            var mp = MobileParty.MainParty;
            if (mp != null && !PartyWords.NoTroops)
            {
                ShopCards622.Head(vm, "Your men");
                int price, wounded;
                int n = TreatPlan(stalls, out price, out wounded);
                ShopCards622.Fact(vm, "Wounded soldiers", wounded.ToString(Inv), wounded > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
                ShopCards622.Fact(vm, "Surgeons can tend today", n + " (of " + stalls * SurgeonPer() + " a day)", Card5RowVM.Plain,
                                  n > 0 ? "For " + price + " denars, the most seasoned first." : null);
                try { ShopCards622.Fact(vm, "Morale from recent events", mp.RecentEventsMorale.ToString("0", Inv) + " (a revel lifts it to " + RevelCap() + " at most)"); } catch { }
                double h = HoursSinceRevel();
                ShopCards622.Fact(vm, "Last revel", h >= 1e8 ? "none yet" : (int)h + " hours ago", Card5RowVM.Plain, "One revel in 24 hours.");
                double lh = LaundryLeftH();
                if (lh > 0) ShopCards622.Fact(vm, "Washerwomen paid for", Math.Ceiling(lh / 24.0).ToString("0", Inv) + " more days", Card5RowVM.Gain);
            }
            try
            {
                var src = Source();
                if (src != null && src.Town != null) ShopCards622.Fact(vm, "Their coin to buy from you today", ShopCards622.Gold(CashLeft(src.Town, stalls)));
            }
            catch { }
            ShopCards622.Fact(vm, "Your purse", ShopCards622.Gold(ShopCards622.PlayerGold()));
        }

        private static void Settlement622(Card5VM vm)
        {
            try
            {
                var src = Source();
                ShopCards622.Fact(vm, "Goods brought from", src != null && src.Name != null ? src.Name.ToString() : "no town near", Card5RowVM.Plain,
                                  "The nearest town not at war with you.");
            }
            catch { }
        }
    }
}
