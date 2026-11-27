using System;
using System.Collections.Generic;
using System.Globalization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu;
using TaleWorlds.Core;

namespace Armoury
{
    /// <summary>Wpis rejestru kart menu (622e): ktore menu, pod jakim kluczem MCM, tytul, podtytul i liczby u gory karty.</summary>
    internal sealed class MenuCardEntry622
    {
        public string Name;                                       // do logu
        public Func<string, bool> Match;                          // id menu gry -> nasze?
        public Func<bool> On;                                     // klucz MCM grupy
        public Func<string> Block;                                // 622f: dodatkowe wylaczenie (powod; null = karta wolno), np. spotkanie przy oblezeniu
        public bool Camp;                                         // 619b: menu obozu (bez wylaczenia w oblezeniu, bez obrazka, pelny rozmiar)
        public bool Picture = true;                               // obrazek menu gry (Background) w pasku pod tytulem
        public Func<string, GameMenuVM, string> Title;
        public Func<string, GameMenuVM, string> Subtitle;
        public Func<string, List<Card5RowVM>> Facts;
    }

    /// <summary>
    /// 622e - MENU-CARD DLA WIELU MENU (katalog docs/WIDOKI-STYL5-KATALOG.md, partia 4 czesc 1). Jeden rejestr menu (to miejsce) dla techniki z 619b (CampMenuCard619):
    /// w warstwie gry "MapMenuView" film "GameMenu" podmieniony na nasz "ArmCampCard5" dla menu z rejestru - ten sam GameMenuVM, wiec zostaja wszystkie opcje (takze
    /// dopisane przez inne mody), ich warunki i szarosc z powodem, znaczniki zadan, Esc gry (MapScreen - GetLeaveMenuOption), pasek postepu menu oczekiwania
    /// (ProgressItemList) i siatka lupu przy rabunku (PlunderItems); dlugi opis menu przewija sie w karcie. Pasek portretow osady / spotkania (osobny widok gry
    /// GauntletMenuOverlayBaseView, warstwa 202) zostaje widoczny: przy menu z nakladka karta jest mniejsza i nizej (nie zaslania paska), obrazek menu gry
    /// (Background, np. widok miasta) - pasek pod tytulem karty.
    /// Grupy i klucze MCM (domyslnie TAK; NIE = menu gry dokladnie jak dotad, przelaczenie w nastepnej klatce):
    ///  - CampMenuCard619 (619b): arm_camp_wait - bez zmian;
    ///  - MenuCardVillage622: village, village_looted, village_hostile_action, raiding_village;
    ///  - MenuCardTown622: town, castle;
    ///  - MenuCardOurMenus622: podmenu arm_tm_* / arm_vm_* / arm_cm_* (TownMenus/VillageMenus/CastleMenus) i nasze menu oczekiwania arm_work_wait,
    ///    arm_project_wait (SmithMenu), arm_qohor_wait (QohorMasters), arm_hideout_search_wait (HideoutPurge).
    /// Menu oblezenia - NIGDY: gdy gracz jest w oblezeniu (PlayerSiege) albo osada jest oblegana, wszystkie wpisy poza obozem daja menu gry (nakladka oblezenia
    /// MapSiegeOverlay rysuje sie w miejscu karty). Rozmowa na mapie - podmiana czeka do jej konca (warstwa menu jest wtedy wstrzymana).
    /// Liczby karty licza sie przy wejsciu w menu, przy zmianie menu i po opcji (znaczniki widoku gry), najczesciej raz na sekunde - nigdy co klatke.
    /// Zadnych SwitchToMenu/ExitToLast: karta tylko rysuje menu gry.
    /// </summary>
    internal static partial class MenuCard622
    {
        internal const string P = "Karta menu (622e): ";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly List<MenuCardEntry622> _all = new List<MenuCardEntry622>();
        private static int _stumbles;

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 10) Log.Error("MenuCard622." + where + " (potkniecie " + _stumbles + ")", e);
        }

        internal static bool VillageOn { get { var s = Settings.Current; return s != null && s.MenuCardVillage622; } }
        internal static bool TownOn { get { var s = Settings.Current; return s != null && s.MenuCardTown622; } }
        internal static bool OursOn { get { var s = Settings.Current; return s != null && s.MenuCardOurMenus622; } }

        private static readonly HashSet<string> VillageIds = new HashSet<string>(StringComparer.Ordinal) { "village", "village_looted", "village_hostile_action", "raiding_village" };
        private static readonly HashSet<string> TownIds = new HashSet<string>(StringComparer.Ordinal) { "town", "castle" };
        private static readonly HashSet<string> OurWaitIds = new HashSet<string>(StringComparer.Ordinal) { "arm_work_wait", "arm_project_wait", QohorMasters.WaitMenu, "arm_hideout_search_wait" };

        private static void Ensure()
        {
            if (_all.Count > 0) return;
            _all.Add(new MenuCardEntry622
            {
                Name = "oboz", Camp = true, Picture = false,
                Match = delegate (string id) { return id == CampMenuCard619.MenuId; },
                On = delegate { var s = Settings.Current; return s != null && s.CampMenuCard619; },
                Title = delegate { return PartyWords.NoTroops ? "Your Camp" : "The Camp"; },
                Subtitle = delegate { return CampMenuCard619.DateText(); },
                Facts = delegate { return CampMenuCard619.BuildFacts(); },
            });
            _all.Add(new MenuCardEntry622
            {
                Name = "wies",
                Match = delegate (string id) { return id != null && VillageIds.Contains(id); },
                On = delegate { return VillageOn; },
                Title = SettlementTitle,
                Subtitle = VillageSubtitle,
                Facts = VillageFacts,
            });
            _all.Add(new MenuCardEntry622
            {
                Name = "miasto",
                Match = delegate (string id) { return id != null && TownIds.Contains(id); },
                On = delegate { return TownOn; },
                Title = SettlementTitle,
                Subtitle = MenuSubtitle,
                Facts = delegate { return SettlementFacts(Settlement.CurrentSettlement); },
            });
            _all.Add(new MenuCardEntry622
            {
                Name = "nasze",
                Match = delegate (string id) { return id != null && (Hub(id) || OurWaitIds.Contains(id)); },
                On = delegate { return OursOn; },
                Title = OurTitle,
                Subtitle = OurSubtitle,
                Facts = OurFacts,
            });
            Ensure622f();   // 622f: spotkanie i kryjowka, niewola i praca RC, inne mody (BannerKings, Spoils of War)
            Ensure623();    // 623a: regula ogolna - wszystkie pozostale menu poza lista wyjatkow (zawsze ostatnia)
        }

        private static bool Hub(string id)
        {
            return (id.StartsWith("arm_tm_", StringComparison.Ordinal) || id.StartsWith("arm_vm_", StringComparison.Ordinal) || id.StartsWith("arm_cm_", StringComparison.Ordinal))
                   && id.EndsWith("_menu", StringComparison.Ordinal);
        }

        /// <summary>Wpis rejestru dla menu (null - menu nie nasze, zostaje menu gry).</summary>
        internal static MenuCardEntry622 Find(string menuId)
        {
            if (string.IsNullOrEmpty(menuId)) return null;
            try
            {
                Ensure();
                foreach (var e in _all) if (e.Match(menuId)) return e;
            }
            catch (Exception e) { Stumble("Find", e); }
            return null;
        }

        /// <summary>Karta ma stac dla tego menu teraz (klucz grupy TAK, poza obozem: bez oblezenia).</summary>
        internal static bool Wanted(MenuCardEntry622 e)
        {
            if (e == null) return false;
            try
            {
                if (!e.On()) return false;
                if (e.Camp) return true;
                if (SiegeNow() != null) return false;
                return e.Block == null || e.Block() == null;
            }
            catch (Exception ex) { Stumble("Wanted", ex); return false; }
        }

        /// <summary>622f: powod, dla ktorego karta wpisu nie stoi (do logu); null - brak powodu poza kluczem MCM.</summary>
        internal static string BlockReason(MenuCardEntry622 e)
        {
            try
            {
                string s = SiegeNow();
                if (s != null || e == null || e.Camp || e.Block == null) return s;
                return e.Block();
            }
            catch { return null; }
        }

        /// <summary>Oblezenie gracza albo oblegana osada - menu oblezenia i nakladka MapSiegeOverlay; null = brak.</summary>
        internal static string SiegeNow()
        {
            if (PlayerSiege.PlayerSiegeEvent != null) return "gracz w oblezeniu";
            var st = Settlement.CurrentSettlement;
            if (st != null && st.SiegeEvent != null) return "osada oblegana";
            var mp = MobileParty.MainParty;
            if (mp != null && mp.BesiegerCamp != null) return "oboz oblezniczy";
            return null;
        }

        /// <summary>Rozmowa na mapie - warstwa menu wstrzymana; podmiana filmu czeka.</summary>
        internal static bool Talking()
        {
            try
            {
                var c = Campaign.Current;
                var cm = c != null ? c.ConversationManager : null;
                return cm != null && (cm.IsConversationInProgress || cm.IsConversationFlowActive);
            }
            catch { return false; }
        }

        // ------------------------------------------------------------ uklad karty (nakladka gry u gory)

        /// <summary>Skala karty i przesuniecie w dol: menu bez nakladki - jak karta obozu (900x1040 na srodku); z paskiem osady albo spotkania - mniejsza
        /// i nizej, gora karty pod paskiem (osada ok. 175 px, spotkanie 200 px przy 1080).</summary>
        internal static void Layout(MenuCardEntry622 e, GameMenu.MenuOverlayType ov, out float scale, out float y)
        {
            scale = 1f; y = 0f;
            if (e == null || e.Camp) return;
            float top;
            switch (ov)
            {
                case GameMenu.MenuOverlayType.SettlementWithBoth:
                case GameMenu.MenuOverlayType.SettlementWithCharacters:
                case GameMenu.MenuOverlayType.SettlementWithParties:
                    scale = 0.84f; top = 178f; break;
                case GameMenu.MenuOverlayType.Encounter:
                    scale = 0.80f; top = 202f; break;
                default:
                    return;
            }
            float h = 1040f * scale;
            y = top - (1080f - h) / 2f;
        }

        // ------------------------------------------------------------ tytuly

        private static string Name(Settlement s)
        {
            try { return s != null && s.Name != null ? s.Name.ToString() : null; } catch { return null; }
        }

        private static string MenuTitle(GameMenuVM g)
        {
            try { string t = g != null ? g.TitleText : null; return string.IsNullOrEmpty(t) ? null : t; } catch { return null; }
        }

        private static string Join(string a, string b)
        {
            if (string.IsNullOrEmpty(a)) return b ?? "";
            if (string.IsNullOrEmpty(b)) return a;
            return a + "   -   " + b;
        }

        private static string SettlementTitle(string id, GameMenuVM g)
        {
            return Name(Settlement.CurrentSettlement) ?? MenuTitle(g) ?? "";
        }

        private static string MenuSubtitle(string id, GameMenuVM g)
        {
            string t = MenuTitle(g);
            if (t != null && t == Name(Settlement.CurrentSettlement)) t = null;
            return Join(t, CampMenuCard619.DateText());
        }

        private static string VillageSubtitle(string id, GameMenuVM g)
        {
            string what;
            switch (id)
            {
                case "village_hostile_action": what = "A hostile act"; break;
                case "raiding_village": what = "The raid"; break;
                case "village_looted": what = "After the raid"; break;
                default: what = MenuTitle(g); break;
            }
            return Join(what, CampMenuCard619.DateText());
        }

        private static string OurTitle(string id, GameMenuVM g)
        {
            switch (id)
            {
                case "arm_work_wait": return "At the workbench";
                case "arm_project_wait": return "At the anvil";
                case "arm_hideout_search_wait": return "Searching the hideout";
            }
            if (id == QohorMasters.WaitMenu) return "The masters of Qohor";
            return MenuTitle(g) ?? Name(Settlement.CurrentSettlement) ?? "";
        }

        private static string OurSubtitle(string id, GameMenuVM g)
        {
            return Join(Name(Settlement.CurrentSettlement), CampMenuCard619.DateText());
        }

        // ------------------------------------------------------------ liczby (prawdziwe dane biezacej gry; przy wejsciu, zmianie menu i po opcji)

        private static string I(float v) { return ((int)Math.Round(v)).ToString("N0", Inv); }

        private static void Add(List<Card5RowVM> list, string what, Func<Card5RowVM> make)
        {
            try { var r = make(); if (r != null) list.Add(r); }
            catch (Exception e) { Stumble("Facts." + what, e); }
        }

        private static string Holder(Settlement s)
        {
            var c = s != null ? s.OwnerClan : null;
            if (c == null || c.Name == null) return null;
            string n = Card5Deal.ClanTitle(c);   // 623v: rod jednej postaci bez 'Nazwisko,Imie'
            var k = c.Kingdom;
            if (k != null && k.Name != null && !CardDress299.On) n += ", " + k.Name.ToString();   // recenzja r5 pkt 1: poza B zapis jak dotad
            else if (k != null && k.Name != null)
            {
                // 299r5 (R4-69): 'Karda (Baratheon)' zamiast 'Karda, House Baratheon' - krotsze, w jednej linii; rod = krolestwo - sam rod
                string kn = k.Name.ToString();
                if (kn.StartsWith("House ", StringComparison.OrdinalIgnoreCase)) kn = kn.Substring(6).Trim();
                if (kn.Length > 0 && !string.Equals(kn, n, StringComparison.OrdinalIgnoreCase)) n += " (" + kn + ")";
            }
            return n;
        }

        private static void HolderRows(List<Card5RowVM> list, Settlement s)
        {
            Add(list, "Holder", delegate
            {
                string h = Holder(s);
                return h == null ? null : new Card5RowVM("Held by", h, Card5RowVM.Plain, "The house that holds this place and the realm it serves.");
            });
            Add(list, "Relation", delegate
            {
                var c = s != null ? s.OwnerClan : null;
                var lord = c != null ? c.Leader : null;
                if (lord == null || Hero.MainHero == null || lord == Hero.MainHero || c == Clan.PlayerClan) return null;
                int r = Hero.MainHero.GetRelation(lord);
                return new Card5RowVM("Its lord and you", (r > 0 ? "+" : "") + r.ToString(Inv), r < 0 ? Card5RowVM.Loss : (r > 0 ? Card5RowVM.Gain : Card5RowVM.Plain),
                    "How " + (lord.Name != null ? lord.Name.ToString() : "the lord") + " regards you (relation, -100 to 100).");
            });
        }

        private static void GoldRow(List<Card5RowVM> list)
        {
            Add(list, "Gold", delegate
            {
                var h = Hero.MainHero;
                return h == null ? null : new Card5RowVM("Your gold", ShopCards622.Gold(h.Gold), Card5RowVM.Plain, "The gold you carry.");
            });
        }

        private static void HourRow(List<Card5RowVM> list)
        {
            Add(list, "Hour", delegate
            {
                var now = CampaignTime.Now;
                return new Card5RowVM("Hour", now.GetHourOfDay.ToString("00", Inv) + ":00, " + (Night299(now, now.GetHourOfDay) ? "night" : "day"), Card5RowVM.Plain, "The hour of the day.");
            });
        }

        /// <summary>299r4 (R3-74: "Hour 21:00, day" przy menu snu): noc = noc gry (CampaignTime.IsNightTime) albo godzina snu moda (NightRest/CampDrill -
        /// od zmierzchu 21:00 do switu), zeby karta nie przeczyla tekstowi menu.</summary>
        internal static bool Night299(CampaignTime now, int h)
        {
            try { return now.IsNightTime || !CampDrill.DayHour(h); } catch { return now.IsNightTime; }
        }

        private static void PartyRows(List<Card5RowVM> list, bool food)
        {
            var mp = MobileParty.MainParty;
            if (mp == null) return;
            Add(list, "Men", delegate
            {
                var ro = mp.MemberRoster;
                if (ro == null) return null;
                int total = ro.TotalManCount, wounded = ro.TotalWounded;
                return new Card5RowVM("Fit to fight", Card5.N(Math.Max(0, total - wounded)) + " of " + Card5.N(total), Card5RowVM.Plain,
                    "Men in your party able to fight, you and your companions included. Wounded: " + (wounded == 0 ? "none" : Card5.N(wounded)) + ".");
            });
            if (!food) return;
            Add(list, "Food", delegate
            {
                int fd = mp.GetNumDaysForFoodToLast();
                bool none = mp.TotalFoodAtInventory <= 0;
                return new Card5RowVM("Food", none ? "none left" : CampMenuCard619.Days(fd), none || fd < 3 ? Card5RowVM.Loss : Card5RowVM.Plain,
                    "How many days the food in your baggage lasts at the present rate of eating.");
            });
        }

        private static string StateName(Village v, out int tone)
        {
            tone = Card5RowVM.Plain;
            switch (v.VillageState)
            {
                case Village.VillageStates.Looted: tone = Card5RowVM.Loss; return "looted";
                case Village.VillageStates.BeingRaided: tone = Card5RowVM.Loss; return "being raided";
                case Village.VillageStates.ForcedForVolunteers:
                case Village.VillageStates.ForcedForSupplies: tone = Card5RowVM.Loss; return "pressed";
                default: return "at peace";
            }
        }

        /// <summary>Liczby osady (miasto, zamek, wies): kto trzyma, relacja z panem, zapasy z dobowa zmiana (miasto/zamek), z kim handluje i stan (wies), zloto gracza.
        /// Dobrobytu, lojalnosci, bezpieczenstwa, milicji, zalogi i ognisk nie powtarzamy - pokazuje je pasek osady gry nad karta.</summary>
        internal static List<Card5RowVM> SettlementFacts(Settlement s)
        {
            var list = new List<Card5RowVM>();
            if (Campaign.Current == null || s == null) { GoldRow(list); return list; }
            HolderRows(list, s);
            var t = s.Town;
            if (t != null)
            {
                Add(list, "Food", delegate
                {
                    float st = t.FoodStocks, ch = t.FoodChange;
                    string sign = ch >= 0f ? "+" : "-";
                    return new Card5RowVM("Food in store", I(st) + " (" + sign + Math.Abs(ch).ToString("0.#", Inv) + " a day)", st <= 0f || (ch < 0f && st < -ch * 10f) ? Card5RowVM.Loss : Card5RowVM.Plain,
                        "Food in the stores and how it changes each day. Empty stores mean hunger and falling loyalty.");
                });
            }
            var v = s.Village;
            if (v != null)
            {
                Add(list, "Bound", delegate
                {
                    var b = v.Bound;
                    return b == null || b.Name == null ? null : new Card5RowVM("Trades with", b.Name.ToString(), Card5RowVM.Plain, "The town or castle this village sends its goods and taxes to.");
                });
                Add(list, "State", delegate { int tone; string st = StateName(v, out tone); return new Card5RowVM("State", st, tone, "Whether the village is at peace, being raided or still lies looted."); });
            }
            GoldRow(list);
            return list;
        }

        private static List<Card5RowVM> VillageFacts(string id)
        {
            var s = Settlement.CurrentSettlement;
            if (id == "village_hostile_action" || id == "raiding_village")
            {
                var list = new List<Card5RowVM>();
                if (Campaign.Current == null) return list;
                if (s != null)
                {
                    HolderRows(list, s);
                    var v = s.Village;
                    if (v != null) Add(list, "Hearths", delegate { return new Card5RowVM("Hearths", I(v.Hearth), Card5RowVM.Plain, "Households of the village: more hearths, more to take - and more to lose for its lord."); });
                    Add(list, "Militia", delegate { return new Card5RowVM("Militia", I(s.Militia), Card5RowVM.Plain, "Villagers who take up arms against you."); });
                }
                PartyRows(list, id == "raiding_village");
                return list;
            }
            return SettlementFacts(s);
        }

        private static List<Card5RowVM> OurFacts(string id)
        {
            if (Hub(id)) return SettlementFacts(Settlement.CurrentSettlement);
            var list = new List<Card5RowVM>();
            if (Campaign.Current == null) return list;
            HourRow(list);
            if (id == "arm_work_wait" || id == "arm_project_wait")
            {
                Add(list, "Smithing", delegate
                {
                    var h = Hero.MainHero;
                    return h == null ? null : new Card5RowVM("Your smithing", h.GetSkillValue(DefaultSkills.Crafting).ToString(Inv), Card5RowVM.Plain, "Your smithing skill.");
                });
                if (id == "arm_project_wait")
                    Add(list, "Anvil", delegate
                    {
                        bool sleep = SmithMenu.AnvilSleeping;
                        return new Card5RowVM("At the anvil", sleep ? "asleep" : "working", Card5RowVM.Plain, "After a long shift at the anvil the smith sleeps, then goes back to the work.");
                    });
                GoldRow(list);
                return list;
            }
            if (id == QohorMasters.WaitMenu) { GoldRow(list); PartyRows(list, true); return list; }
            PartyRows(list, true);   // przeszukanie kryjowki
            return list;
        }
    }
}
