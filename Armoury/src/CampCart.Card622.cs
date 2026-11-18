using System;
using System.Globalization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace Armoury
{
    /// <summary>
    /// 622c - fakty karty wozowni (ShopCards622, karta nad menu arm_cartwright): wozy, zwierzeta juczne, wozy w zaprzegu i bez zwierzecia, siodla transportowe
    /// w taborze i na wolnych zwierzetach, dodatek udzwigu wozow i siodel, udzwig i ladunek druzyny teraz, kara predkosci, warsztaty miasta i szacunek ceny.
    /// Te same wzory co udzwig (One) i tekst menu (MenuText) - tylko odczyt.
    /// </summary>
    internal static partial class CampCart
    {
        internal static void Facts622(Card5VM vm)
        {
            var s = Settings.Current;
            var mp = MobileParty.MainParty;
            var st = Settlement.CurrentSettlement;
            int packs = mp != null && mp.Party != null ? mp.Party.NumberOfPackAnimals : 0;
            int saddles = 0;
            var roster = mp != null ? mp.ItemRoster : null;
            if (roster != null && _saddles != null) foreach (var it in _saddles) saddles += roster.GetItemNumber(it);
            int pulled = Pulled();
            int idleCarts = Math.Max(0, _carts - pulled);
            int saddled = Math.Min(saddles, Math.Max(0, packs - pulled));
            ShopCards622.Head(vm, "Your baggage train");
            if (s != null && s.CampCartEnabled)
            {
                ShopCards622.Fact(vm, "Supply carts", _carts.ToString(CultureInfo.InvariantCulture));
                ShopCards622.Fact(vm, "Carts in harness", pulled + " of " + _carts, pulled > 0 ? Card5RowVM.Gain : Card5RowVM.Plain, "One pack animal pulls one cart.");
                if (idleCarts > 0) ShopCards622.Fact(vm, "Carts with no animal", idleCarts.ToString(CultureInfo.InvariantCulture), Card5RowVM.Loss, "They stand in the train and carry nothing.");
            }
            ShopCards622.Fact(vm, "Pack animals", packs.ToString(CultureInfo.InvariantCulture));
            if (s != null && s.PackSaddleEnabled)
            {
                ShopCards622.Fact(vm, "Pack saddles in the baggage", saddles.ToString(CultureInfo.InvariantCulture));
                ShopCards622.Fact(vm, "Pack saddles in use", saddled + (saddles > saddled ? " (" + (saddles - saddled) + " without a free animal)" : ""), saddled > 0 ? Card5RowVM.Gain : Card5RowVM.Plain,
                                  "Only on a pack animal that does not pull a cart.");
            }
            ShopCards622.Head(vm, "What it carries");
            if (s != null && s.CampCartEnabled && pulled > 0)
                ShopCards622.Fact(vm, "Carts add", "+" + ShopCards622.Kg(pulled * (CartLoad(s) - GamePackKg)), Card5RowVM.Gain,
                                  CartLoad(s) + " kg for each animal in harness instead of " + GamePackKg + " kg.");
            if (s != null && s.PackSaddleEnabled && saddled > 0)
                ShopCards622.Fact(vm, "Pack saddles add", "+" + ShopCards622.Kg(saddled * SaddleKg(s)), Card5RowVM.Gain, SaddleKg(s) + " kg for each saddled animal (the saddle carries its own weight).");
            try
            {
                if (mp != null)
                {
                    float cap = 0f, load = 0f;
                    try { cap = mp.InventoryCapacity; } catch { }
                    try { load = mp.TotalWeightCarried; } catch { }
                    ShopCards622.Fact(vm, "Your party can carry", ShopCards622.Kg(cap));
                    ShopCards622.Fact(vm, "It carries now", ShopCards622.Kg(load), load > cap ? Card5RowVM.Loss : Card5RowVM.Plain, load > cap ? "Overloaded - the column slows down." : null);
                }
            }
            catch { }
            if (s != null && s.CampCartEnabled && pulled > 0)
                ShopCards622.Fact(vm, "The carts' pace", SlowPct(s).ToString("0", CultureInfo.InvariantCulture) + "% slower", Card5RowVM.Loss, "One cart or many - the column keeps the carts' pace.");
            ShopCards622.Head(vm, "In this town");
            var cw = ShopOf(st, CartShop);
            var tn = ShopOf(st, SaddleShop);
            ShopCards622.Fact(vm, "Carpenter's yard", cw == null ? "none" : (cw.Owner == Hero.MainHero ? "yours - no fee" : "yes"), cw == null ? Card5RowVM.Loss : Card5RowVM.Plain);
            ShopCards622.Fact(vm, "Tannery", tn == null ? "none" : (tn.Owner == Hero.MainHero ? "yours - no fee" : "yes"), tn == null ? Card5RowVM.Loss : Card5RowVM.Plain);
            if (st != null && _wood != null && _tools != null && cw != null && s != null && s.CampCartEnabled)
                ShopCards622.Fact(vm, "A cart costs about", ShopCards622.Gold(Estimate(st, _wood, CartWood, _tools, CartTools, Labor(cw, CartLabor))), Card5RowVM.Plain,
                                  CartWood + " hardwood and " + CartTools + " tools from the market, plus the carpenter's fee.");
            if (st != null && _leather != null && _wood != null && tn != null && s != null && s.PackSaddleEnabled)
                ShopCards622.Fact(vm, "A pack saddle costs about", ShopCards622.Gold(Estimate(st, _leather, SaddleLeather, _wood, SaddleWood, Labor(tn, SaddleLabor))), Card5RowVM.Plain,
                                  SaddleLeather + " leather and " + SaddleWood + " hardwood, plus the tanner's fee.");
            ShopCards622.Fact(vm, "Your purse", ShopCards622.Gold(ShopCards622.PlayerGold()));
        }
    }
}
