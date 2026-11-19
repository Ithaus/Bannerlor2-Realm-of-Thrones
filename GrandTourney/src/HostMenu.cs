using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace GrandTourney
{
    internal static class HostMenu
    {
        // ------------------------------------------------------------ 624m-d: wybor nagrody na karcie Armoury
        // "Proclaim a Tourney" idzie na wspolna karte okienek Armoury (Armoury.Card5Ask.ShowMultiSelectionInquiry - ten sam podpis co
        // MBInformationManager.ShowMultiSelectionInquiry, public static w klasie internal, przez refleksje - bez twardej zaleznosci). Armoury sam decyduje
        // (klucz Card5Popups622, zapas = to samo okno gry). Recenzja 624m-d: przez InquiryDivert624.ShowMultiSelectionInquiry624 - klucz
        // ForeignInquiryCard624 NIE = okno gry (uklad 623). Bez Armoury, bez metody albo przy bledzie odbicia - okno gry jak dotad.
        private static bool _askTried;
        private static System.Reflection.MethodInfo _ask;

        private static void AskMany(MultiSelectionInquiryData data, bool pause)
        {
            if (!_askTried)
            {
                _askTried = true;
                try
                {
                    foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (a.GetName().Name != "Armoury") continue;
                        var t = a.GetType("Armoury.InquiryDivert624", false);
                        if (t != null) _ask = t.GetMethod("ShowMultiSelectionInquiry624", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static, null,
                                                           new[] { typeof(MultiSelectionInquiryData), typeof(bool), typeof(bool) }, null);
                        break;
                    }
                }
                catch (Exception e) { Log.Error("HostMenu.AskMany (624m-d)", e); _ask = null; }
                Log.Info("Oglaszanie turnieju (624m-d): " + (_ask != null ? "wybor nagrody na karcie Armoury (InquiryDivert624.ShowMultiSelectionInquiry624 - klucze ForeignInquiryCard624 i Card5Popups622)." : "brak Armoury.InquiryDivert624 - okno gry jak dotad."));
            }
            if (_ask != null)
            {
                try { _ask.Invoke(null, new object[] { data, pause, false }); return; }
                catch (Exception e) { Log.Error("HostMenu.AskMany (624m-d) - okno gry", e); _ask = null; }
            }
            MBInformationManager.ShowMultiSelectionInquiry(data, pause);
        }

        internal static void Add(CampaignGameStarter starter)
        {
            starter.AddGameMenuOption("town", "gt_proclaim_tourney",
                "{=!}Proclaim a tourney",
                Condition, Consequence, false, 4);
        }

        private static bool Condition(MenuCallbackArgs args)
        {
            try
            {
                args.optionLeaveType = GameMenuOption.LeaveType.Submenu;
                var town = Settlement.CurrentSettlement != null ? Settlement.CurrentSettlement.Town : null;
                var b = TourneyBehavior.Instance;
                if (town == null || b == null) return false;
                string reason;
                if (!b.CanHost(town, out reason))
                {
                    if (reason == "disabled" || reason == "You do not hold this town.") return false;
                    args.IsEnabled = false;
                    args.Tooltip = new TextObject(reason);
                    return true;
                }
                args.Tooltip = new TextObject("Call the knights of the realm to your lists. Fee: " + b.HostFee(town) + " gold, plus the prize you put up.");
                return true;
            }
            catch (Exception e) { Log.Error("HostMenu.Condition", e); return false; }
        }

        private static void Consequence(MenuCallbackArgs args)
        {
            try
            {
                var town = Settlement.CurrentSettlement.Town;
                var b = TourneyBehavior.Instance;
                var s = Settings.Current;
                int fee = b.HostFee(town);

                var options = new List<InquiryElement>
                {
                    new InquiryElement("modest",   "A modest purse - " + s.PrizeModest + " gold", null, Hero.MainHero.Gold >= fee + s.PrizeModest,
                        "Word travels to the nearest holdings."),
                    new InquiryElement("worthy",   "A worthy purse - " + s.PrizeWorthy + " gold", null, Hero.MainHero.Gold >= fee + s.PrizeWorthy,
                        "Word travels across the region."),
                    new InquiryElement("princely", "A princely purse - " + s.PrizePrincely + " gold", null, Hero.MainHero.Gold >= fee + s.PrizePrincely,
                        "Word travels to every hall worth the name.")
                };

                AskMany(new MultiSelectionInquiryData(
                    "Proclaim a Tourney",
                    "The heralds await your word. The fee for the lists, trestles and guards is " + fee +
                    " gold. The purse is yours to set - the richer it is, the further the summons carries.",
                    options, true, 1, 1, "Proclaim it", "Not now",
                    delegate (List<InquiryElement> selected)
                    {
                        try
                        {
                            if (selected == null || selected.Count == 0) return;
                            var id = selected[0].Identifier as string;
                            int prize = id == "princely" ? s.PrizePrincely : (id == "worthy" ? s.PrizeWorthy : s.PrizeModest);
                            b.HostTournament(town, prize);
                        }
                        catch (Exception ex) { Log.Error("HostMenu.Selected", ex); }
                    },
                    delegate (List<InquiryElement> _) { }), true);
            }
            catch (Exception e) { Log.Error("HostMenu.Consequence", e); }
        }
    }
}
