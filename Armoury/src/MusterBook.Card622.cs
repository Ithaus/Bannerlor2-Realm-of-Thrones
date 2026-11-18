using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace Armoury
{
    /// <summary>
    /// 622c - KSIEGA MUSZTRY NA KARCIE (ShopCards622, klucz ShopCards622). Zakladka Kit karty przegladu armii (619d) pokazuje tylko podglad nastepnego
    /// rozdania sprzetu, nie przypisania - ksiega ma wiec wlasna karte. Zamiast dwoch pierwszych okienek (kompanie -> miejsca na sprzet): lista kompanii
    /// z portretami (ta sama co dawne okienko: rodzaj, tier, liczba ludzi, doswiadczenie do awansu), fakty wybranej kompanii i jej miejsca na sprzet jako wiersze
    /// wyboru (napis i dopisek [ASSIGNED] jak dotad). Klik w miejsce = dawne okienko wyboru przedmiotu z magazynu (OpenSlot - wszystkie jego sprawdzenia i przenosiny
    /// bez zmian; karta ustepuje okienku i wraca po nim na tej kompanii). Close / Esc - karta zamknieta, menu jak dotad. Klucz NIE / karta nie wejdzie - dawne okienka.
    /// </summary>
    internal sealed partial class MusterBook
    {
        internal static ShopCards622.Spec CardSpec622(CharacterObject ch)
        {
            return new ShopCards622.Spec
            {
                Key = ShopCards622.KeyPrefix + "musztra", Title = "The muster book", Sel = ch != null ? ch.StringId : null,
                Fill = FillCard622
            };
        }

        /// <summary>Zdjecie autotestu: null - mozna (ksiega wlaczona, sa szeregowi); inaczej powod.</summary>
        internal static string PhotoBlocked622()
        {
            var s = Settings.Current;
            if (s == null || !s.MusterBookEnabled) return "ksiega musztry wylaczona (Muster Book Enabled)";
            var r = MobileParty.MainParty != null ? MobileParty.MainParty.MemberRoster : null;
            return r != null && r.TotalRegulars > 0 ? null : "brak szeregowych w druzynie";
        }

        private static void FillCard622(Card5VM vm, ShopCards622.Spec s)
        {
            var mp = MobileParty.MainParty;
            var roster = mp != null ? mp.MemberRoster : null;
            vm.BodyTextValue = "Pick a company, then the piece of its kit you want to set. The quartermaster issues the assigned piece to every man of that troop, as the stores allow.";
            CharacterObject pick = null;
            TaleWorlds.CampaignSystem.Roster.TroopRosterElement pickEl = default(TaleWorlds.CampaignSystem.Roster.TroopRosterElement);
            string sel = s.Sel as string;
            if (roster != null)
            {
                for (int i = 0; i < roster.Count; i++)
                {
                    var el = roster.GetElementCopyAtIndex(i);
                    var ch = el.Character;
                    if (ch == null || ch.IsHero || el.Number <= 0) continue;
                    bool hit = sel != null && ch.StringId == sel;
                    if (pick == null || hit) { pick = ch; pickEl = el; }
                    if (hit) break;
                }
            }
            s.Sel = pick != null ? pick.StringId : null;
            if (roster != null)
            {
                for (int i = 0; i < roster.Count; i++)
                {
                    var el = roster.GetElementCopyAtIndex(i);
                    var ch = el.Character;
                    if (ch == null || ch.IsHero || el.Number <= 0) continue;
                    string title = "[" + ArmName(ch) + " t" + ch.Tier + "] " + ch.Name + "  x" + el.Number;
                    TaleWorlds.Core.ImageIdentifiers.ImageIdentifier img = null;
                    try { img = new TaleWorlds.Core.ImageIdentifiers.CharacterImageIdentifier(CharacterCode.CreateFrom(ch)); } catch { img = null; }
                    var ie = new InquiryElement(ch, title, img, true, XpLine(el));
                    string id = ch.StringId;
                    var spec = s;
                    var row = new Card5ItemVM(ie, false, delegate (Card5ItemVM r) { ShopCards622.Run(spec, delegate { spec.Sel = id; }); });
                    if (pick != null && ch == pick) row.SetSelected(true);
                    vm.AddItem(row);
                }
            }
            if (pick == null)
            {
                vm.BodyTextValue = "You have no soldiers to muster.";
            }
            else
            {
                ShopCards622.Head(vm, pick.Name + " - " + ArmName(pick) + ", tier " + pick.Tier);
                ShopCards622.Fact(vm, "Men", pickEl.Number + (pickEl.WoundedNumber > 0 ? " (" + pickEl.WoundedNumber + " wounded)" : ""));
                string xp = XpLine(pickEl);
                if (!string.IsNullOrEmpty(xp)) ShopCards622.Fact(vm, "Experience", pickEl.Xp.ToString(), Card5RowVM.Plain, xp);
                Equipment eq = null; foreach (var e in pick.BattleEquipments) { eq = e; break; }
                int pinned = 0;
                foreach (var sl in Slots)
                {
                    var pin = PinFor(pick, sl);
                    var cur = pin ?? (eq != null ? eq[(EquipmentIndex)sl].Item : null);
                    if (pin != null) pinned++;
                    string label = SlotName(sl) + ": " + (cur != null ? cur.Name.ToString() : "-") + (pin != null ? "  [ASSIGNED]" : "");
                    var c3 = pick; int slot = sl;
                    ShopCards622.Choice(vm, s, label, delegate { OpenSlot(c3, slot); }, true, null,
                                        pin != null ? "Assigned by you - the quartermaster issues this piece." : "From the company pattern.");
                }
                ShopCards622.Fact(vm, "Pieces you assigned", pinned.ToString(), pinned > 0 ? Card5RowVM.Gain : Card5RowVM.Plain);
            }
            ShopCards622.CloseButton(vm, s, "Close", null);
            vm.FooterText = "Click a piece of kit to assign it from the company stores.      Esc - Close";
        }
    }
}
