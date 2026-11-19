using System;
using System.Collections.Generic;
using System.Globalization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu;

namespace Armoury
{
    /// <summary>
    /// 622f - MENU-CARD, partia 4 czesc 2 (katalog docs/WIDOKI-STYL5-KATALOG.md). Kolejne wpisy rejestru MenuCard622 - ta sama technika (CampMenuCard619: podmiana filmu
    /// "GameMenu" na "ArmCampCard5" w tym samym GauntletMenuBaseView, ten sam GameMenuVM), wiec opcje gry i innych modow, ich warunki, Esc gry, pasek postepu menu
    /// oczekiwania zostaja; logika menu (inicjalizacja, ticki, przelaczenia) jest dalej w calosci gry / modu - karta tylko rysuje.
    /// Grupy i klucze MCM (domyslnie TAK; NIE = menu gry dokladnie jak dotad, przelaczenie w nastepnej klatce):
    ///  - MenuCardEncounter622: encounter (nakladka Encounter gry - pasek portretow obu stron i porownanie sil na warstwie 202 nad karta; karta mniejsza i nizej,
    ///    jak przy wrogiej akcji we wsi 622e), join_encounter i army_encounter (bez nakladki w grze - MenuViewContext zdejmuje ja przy None), menu kryjowki gry:
    ///    hideout_place, hideout_wait, hideout_after_*, hideout_send_troops_wait, hideout_send_troops_result_* (wybor ludzi to osobny widok gry MapTroopSelection,
    ///    warstwa 206 - nad karta). Spotkanie zwiazane z oblezeniem (bitwa: szturm, wypad, pod murami, blokada, zasadzka oblezenia, osada z oblezeniem) - menu gry.
    ///  - MenuCardCaptivity622: niewola gry (taken_prisoner, defeated_and_taken_prisoner, prisoner_wait, menu_captivity_*, menu_escape_captivity_during_battle,
    ///    menu_released_after_battle) i praca RealisticCaptivity (rc_work_labour, rc_work_guard - menu oczekiwania; ich tick sam przelacza menu, karta idzie za nim).
    ///  - MenuCardOtherMods622: oboz BannerKings (bk_camping_wait_menu, menu oczekiwania) i Spoils of War (realistic_loot_*: zbieranie, tabor, paser, kwatermistrz,
    ///    naprawa, niedobitki, udzial wasali) - logika zostaje ich, karta tylko rysuje.
    /// Wspolne dla wszystkich (MenuCard622.Wanted): oblezenie gracza / oblegana osada / oboz oblezniczy = menu gry (nakladka MapSiegeOverlay).
    /// Liczby: tylko odczyt wlasciwosci gry (zadnego RecalculateMemberCountOfSide ani innych liczacych od nowa), przy wejsciu, zmianie menu i po opcji.
    /// </summary>
    internal static partial class MenuCard622
    {
        internal static bool EncounterOn { get { var s = Settings.Current; return s != null && s.MenuCardEncounter622; } }
        internal static bool CaptivityOn { get { var s = Settings.Current; return s != null && s.MenuCardCaptivity622; } }
        internal static bool OtherModsOn { get { var s = Settings.Current; return s != null && s.MenuCardOtherMods622; } }

        private static readonly HashSet<string> EncounterIds = new HashSet<string>(StringComparer.Ordinal) { "encounter", "join_encounter", "army_encounter" };
        private static readonly HashSet<string> HideoutIds = new HashSet<string>(StringComparer.Ordinal) { "hideout_place", "hideout_wait", "hideout_send_troops_wait" };
        private static readonly HashSet<string> CaptivityIds = new HashSet<string>(StringComparer.Ordinal)
            { "taken_prisoner", "defeated_and_taken_prisoner", "prisoner_wait", "menu_escape_captivity_during_battle", "menu_released_after_battle" };
        private static readonly HashSet<string> RcWorkIds = new HashSet<string>(StringComparer.Ordinal) { "rc_work_labour", "rc_work_guard" };
        internal const string BkCamp = "bk_camping_wait_menu";
        private const string LootPrefix = "realistic_loot_";

        private static bool Pre(string id, string p) { return id.StartsWith(p, StringComparison.Ordinal); }

        private static bool IsHideout(string id)
        {
            return HideoutIds.Contains(id) || Pre(id, "hideout_after_") || Pre(id, "hideout_send_troops_result_");
        }

        private static bool IsCaptivity(string id)
        {
            return CaptivityIds.Contains(id) || RcWorkIds.Contains(id) || Pre(id, "menu_captivity_");
        }

        private static void Ensure622f()
        {
            _all.Add(new MenuCardEntry622
            {
                Name = "spotkanie",
                Match = delegate (string id) { return id != null && (EncounterIds.Contains(id) || IsHideout(id)); },
                On = delegate { return EncounterOn; },
                Block = EncounterSiege,
                Title = EncounterTitle,
                Subtitle = EncounterSubtitle,
                Facts = EncounterFacts,
            });
            _all.Add(new MenuCardEntry622
            {
                Name = "niewola",
                Match = delegate (string id) { return id != null && IsCaptivity(id); },
                On = delegate { return CaptivityOn; },
                Title = CaptivityTitle,
                Subtitle = CaptivitySubtitle,
                Facts = CaptivityFacts,
            });
            _all.Add(new MenuCardEntry622
            {
                Name = "inne mody",
                Match = delegate (string id) { return id != null && (id == BkCamp || Pre(id, LootPrefix)); },
                On = delegate { return OtherModsOn; },
                Title = OtherTitle,
                Subtitle = OtherSubtitle,
                Facts = OtherFacts,
            });
        }

        // ------------------------------------------------------------ wylaczenia (co klatke - tylko odczyt pol)

        /// <summary>Bitwa gracza / spotkanie zwiazane z oblezeniem albo blokada - menu gry (nakladka oblezenia, opcje szturmu). null = karta wolno.</summary>
        private static string EncounterSiege()
        {
            var mp = MobileParty.MainParty;
            MapEvent me = mp != null ? mp.MapEvent : null;
            var pe = PlayerEncounter.Current;
            if (me == null && pe != null) me = PlayerEncounter.Battle;
            if (me != null && (me.IsSiegeAssault || me.IsSallyOut || me.IsSiegeOutside || me.IsBlockade || me.IsBlockadeSallyOut || me.IsSiegeAmbush))
                return "bitwa oblezenia";
            var ep = pe != null ? PlayerEncounter.EncounteredParty : null;
            if (ep != null)
            {
                if (ep.IsSettlement && ep.SiegeEvent != null) return "spotkanie z oblegana osada";
                var em = ep.MobileParty;
                if (em != null && (em.BesiegerCamp != null || em.BesiegedSettlement != null)) return "spotkanie z oblegajacymi";
                var eme = ep.MapEvent;
                if (eme != null && (eme.IsSiegeAssault || eme.IsSallyOut || eme.IsSiegeOutside || eme.IsBlockade || eme.IsBlockadeSallyOut || eme.IsSiegeAmbush))
                    return "bitwa oblezenia (strona spotkana)";
            }
            return null;
        }

        // ------------------------------------------------------------ wspolne

        private static string PartyName(PartyBase p)
        {
            try { return p != null && p.Name != null ? p.Name.ToString() : null; } catch { return null; }
        }

        private static string WithFaction(PartyBase p)
        {
            string n = PartyName(p);
            if (n == null) return null;
            try
            {
                var f = p.MapFaction;
                if (f != null && f.Name != null)
                {
                    string fn = Card5Deal.Nm(f);   // 623v: rod przez ClanTitle
                    if (!string.IsNullOrEmpty(fn) && fn != n) n += ", " + fn;
                }
            }
            catch { }
            return n;
        }

        private static void RelationRow(List<Card5RowVM> list, string label, Hero other)
        {
            Add(list, "Relation." + label, delegate
            {
                if (other == null || Hero.MainHero == null || other == Hero.MainHero) return null;
                int r = Hero.MainHero.GetRelation(other);
                return new Card5RowVM(label, (r > 0 ? "+" : "") + r.ToString(Inv), r < 0 ? Card5RowVM.Loss : (r > 0 ? Card5RowVM.Gain : Card5RowVM.Plain),
                    "How " + (other.Name != null ? other.Name.ToString() : "they") + " regards you (relation, -100 to 100).");
            });
        }

        private static int SideMen(MapEventSide side, out int total)
        {
            int fit = 0; total = 0;
            if (side == null || side.Parties == null) return 0;
            foreach (var mep in side.Parties)
            {
                var p = mep != null ? mep.Party : null;
                if (p == null || p.MemberRoster == null) continue;
                fit += p.NumberOfHealthyMembers;
                total += p.NumberOfAllMembers;
            }
            return fit;
        }

        private static void HealthRow(List<Card5RowVM> list)
        {
            Add(list, "Health", delegate
            {
                var h = Hero.MainHero;
                if (h == null) return null;
                int hp = h.HitPoints, max = Math.Max(1, h.MaxHitPoints);
                return new Card5RowVM("Your health", hp.ToString(Inv) + " of " + max.ToString(Inv), hp * 3 < max ? Card5RowVM.Loss : Card5RowVM.Plain, "Your own hit points.");
            });
        }

        private static void MoraleRow(List<Card5RowVM> list)
        {
            Add(list, "Morale", delegate
            {
                var mp = MobileParty.MainParty;
                if (mp == null) return null;
                float m = mp.Morale;
                return new Card5RowVM("Morale", ((int)Math.Round(m)).ToString(Inv), m < 30f ? Card5RowVM.Loss : (m >= 70f ? Card5RowVM.Gain : Card5RowVM.Plain), "The party's morale (0 to 100).");
            });
        }

        // ------------------------------------------------------------ spotkanie i kryjowka (MenuCardEncounter622)

        private static string EncounterTitle(string id, GameMenuVM g)
        {
            if (IsHideout(id)) return Name(Settlement.CurrentSettlement) ?? "The Hideout";
            if (id == "join_encounter") return "A Battle Nearby";
            if (id == "army_encounter")
            {
                var em = PlayerEncounter.Current != null ? PlayerEncounter.EncounteredMobileParty : null;
                var a = em != null ? em.Army : null;
                if (a != null && a.Name != null) return a.Name.ToString();
                return "An Army";
            }
            var ep = PlayerEncounter.Current != null ? PlayerEncounter.EncounteredParty : null;
            return PartyName(ep) ?? "An Encounter";
        }

        private static string EncounterSubtitle(string id, GameMenuVM g)
        {
            string what;
            switch (id)
            {
                case "encounter": what = "An encounter"; break;
                case "join_encounter": what = "Join the fight?"; break;
                case "army_encounter": what = "An army on the road"; break;
                case "hideout_place": what = "Before the hideout"; break;
                case "hideout_wait": what = "Waiting for nightfall"; break;
                case "hideout_send_troops_wait": what = "Your men go in"; break;
                default: what = "After the fight"; break;
            }
            return Join(what, CampMenuCard619.DateText());
        }

        private static List<Card5RowVM> EncounterFacts(string id)
        {
            var list = new List<Card5RowVM>();
            if (Campaign.Current == null) return list;
            if (IsHideout(id)) { HideoutFacts(list); return list; }
            var pe = PlayerEncounter.Current;
            if (id == "join_encounter")
            {
                Add(list, "Attackers", delegate
                {
                    var ep = pe != null ? PlayerEncounter.EncounteredParty : null;
                    var me = ep != null ? ep.MapEvent : null;
                    if (me == null || me.AttackerSide == null) return null;
                    int all, fit = SideMen(me.AttackerSide, out all);
                    string n = WithFaction(me.AttackerSide.LeaderParty) ?? "unknown";
                    return new Card5RowVM("Attacking", n, Card5RowVM.Plain, "The side that attacked: its leader and the realm or band it belongs to.");
                });
                Add(list, "AttackerMen", delegate
                {
                    var ep = pe != null ? PlayerEncounter.EncounteredParty : null;
                    var me = ep != null ? ep.MapEvent : null;
                    if (me == null || me.AttackerSide == null) return null;
                    int all, fit = SideMen(me.AttackerSide, out all);
                    return new Card5RowVM("Their men", (all > fit ? Card5.N(fit) + " of " + Card5.N(all) : Card5.N(fit)), Card5RowVM.Plain,
                        "The side that attacked: men able to fight (of all, wounded included).");
                });
                Add(list, "Defenders", delegate
                {
                    var ep = pe != null ? PlayerEncounter.EncounteredParty : null;
                    var me = ep != null ? ep.MapEvent : null;
                    if (me == null || me.DefenderSide == null) return null;
                    int all, fit = SideMen(me.DefenderSide, out all);
                    string n = WithFaction(me.DefenderSide.LeaderParty) ?? "unknown";
                    return new Card5RowVM("Defending", n, Card5RowVM.Plain, "The side that was attacked: its leader and the realm or band it belongs to.");
                });
                Add(list, "DefenderMen", delegate
                {
                    var ep = pe != null ? PlayerEncounter.EncounteredParty : null;
                    var me = ep != null ? ep.MapEvent : null;
                    if (me == null || me.DefenderSide == null) return null;
                    int all, fit = SideMen(me.DefenderSide, out all);
                    return new Card5RowVM("Their men", (all > fit ? Card5.N(fit) + " of " + Card5.N(all) : Card5.N(fit)), Card5RowVM.Plain,
                        "The side that was attacked: men able to fight (of all, wounded included).");
                });
            }
            else if (id == "army_encounter")
            {
                Add(list, "Army", delegate
                {
                    var em = pe != null ? PlayerEncounter.EncounteredMobileParty : null;
                    var a = em != null ? em.Army : null;
                    if (a == null || a.LeaderParty == null) return null;
                    var lh = a.LeaderParty.LeaderHero;
                    if (lh != null && lh.Name != null) list.Add(new Card5RowVM("Led by", lh.Name.ToString(), Card5RowVM.Plain, "The lord who leads this army."));
                    list.Add(new Card5RowVM("Parties", Card5.N(a.LeaderPartyAndAttachedPartiesCount), Card5RowVM.Plain, "Parties marching in this army, the leader's own included."));
                    return new Card5RowVM("Its men", Card5.N(a.TotalHealthyMembers) + " of " + Card5.N(a.TotalManCount), Card5RowVM.Plain, "Men in the army able to fight (of all, wounded included).");
                });
                Add(list, "ArmyRel", delegate
                {
                    var em = pe != null ? PlayerEncounter.EncounteredMobileParty : null;
                    var a = em != null ? em.Army : null;
                    var lh = a != null && a.LeaderParty != null ? a.LeaderParty.LeaderHero : null;
                    if (lh == null || Hero.MainHero == null || lh == Hero.MainHero) return null;
                    int r = Hero.MainHero.GetRelation(lh);
                    return new Card5RowVM("Its leader and you", (r > 0 ? "+" : "") + r.ToString(Inv), r < 0 ? Card5RowVM.Loss : (r > 0 ? Card5RowVM.Gain : Card5RowVM.Plain), "How the leader of the army regards you (relation, -100 to 100).");
                });
            }
            else
            {
                Add(list, "Facing", delegate
                {
                    var ep = pe != null ? PlayerEncounter.EncounteredParty : null;
                    string n = WithFaction(ep);
                    return n == null ? null : new Card5RowVM("Facing", n, Card5RowVM.Plain, "The party you met and the realm or band it belongs to.");
                });
                Add(list, "TheirMen", delegate
                {
                    var ep = pe != null ? PlayerEncounter.EncounteredParty : null;
                    if (ep == null || ep.MemberRoster == null) return null;
                    var em = ep.MobileParty;
                    var a = em != null ? em.Army : null;
                    if (a != null && a.LeaderParty == em)
                        return new Card5RowVM("Their men", Card5.N(a.TotalHealthyMembers) + " of " + Card5.N(a.TotalManCount), Card5RowVM.Plain, "Men of their whole army able to fight (of all, wounded included).");
                    int fit = ep.NumberOfHealthyMembers, all = ep.NumberOfAllMembers;
                    return new Card5RowVM("Their men", all > fit ? Card5.N(fit) + " of " + Card5.N(all) : Card5.N(fit), Card5RowVM.Plain, "Men of that party able to fight (of all, wounded included).");
                });
                Add(list, "TheirLord", delegate
                {
                    var ep = pe != null ? PlayerEncounter.EncounteredParty : null;
                    var lh = ep != null ? ep.LeaderHero : null;
                    if (lh == null || Hero.MainHero == null || lh == Hero.MainHero) return null;
                    int r = Hero.MainHero.GetRelation(lh);
                    return new Card5RowVM("Their leader and you", (r > 0 ? "+" : "") + r.ToString(Inv), r < 0 ? Card5RowVM.Loss : (r > 0 ? Card5RowVM.Gain : Card5RowVM.Plain),
                        "How " + (lh.Name != null ? lh.Name.ToString() : "their leader") + " regards you (relation, -100 to 100).");
                });
            }
            PartyRows(list, true);
            MoraleRow(list);
            return list;
        }

        private static void HideoutFacts(List<Card5RowVM> list)
        {
            HourRow(list);
            var s = Settlement.CurrentSettlement;
            Add(list, "Bandits", delegate
            {
                if (s == null || s.Parties == null) return null;
                int men = 0, bands = 0;
                foreach (var p in s.Parties)
                {
                    if (p == null || !p.IsBandit || p.MemberRoster == null) continue;
                    bands++;
                    men += p.MemberRoster.TotalManCount - p.MemberRoster.TotalWounded;
                }
                if (bands == 0) return new Card5RowVM("Bandits inside", "none seen", Card5RowVM.Plain, "Outlaws hiding here as far as your scouts can tell.");
                return new Card5RowVM("Bandits inside", Card5.N(men) + (bands > 1 ? " in " + bands + " bands" : ""), Card5RowVM.Plain, "Outlaws hiding here able to fight, as far as your scouts can tell.");
            });
            Add(list, "Lead", delegate
            {
                var c = Campaign.Current;
                var bm = c != null && c.Models != null ? c.Models.BanditDensityModel : null;
                var mp = MobileParty.MainParty;
                if (bm == null || mp == null) return null;
                int sneak = bm.GetMaximumTroopCountForHideoutMission(mp, false), storm = bm.GetMaximumTroopCountForHideoutMission(mp, true);
                list.Add(new Card5RowVM("Sneak in with", Card5.N(sneak) + " men", Card5RowVM.Plain,
                    "How many of your men can go in with you when you creep in by night."));
                return new Card5RowVM("Storm with", Card5.N(storm) + " men", Card5RowVM.Plain,
                    "How many of your men can go in with you when you storm the place.");
            });
            PartyRows(list, true);
        }

        // ------------------------------------------------------------ niewola i praca RC (MenuCardCaptivity622)

        private static bool FreeMenu(string id)
        {
            if (id == "menu_escape_captivity_during_battle" || id == "menu_released_after_battle") return true;
            return Pre(id, "menu_captivity_end_") && !Pre(id, "menu_captivity_end_propose_ransom");
        }

        private static string CaptivityTitle(string id, GameMenuVM g)
        {
            if (id == "rc_work_labour") return "Day Labour";
            if (id == "rc_work_guard") return "The Night Watch";
            return FreeMenu(id) ? "Free Again" : "In Captivity";
        }

        private static string CaptivitySubtitle(string id, GameMenuVM g)
        {
            string where = null;
            try
            {
                if (!RcWorkIds.Contains(id) && PlayerCaptivity.IsCaptive) where = PartyName(PlayerCaptivity.CaptorParty);
            }
            catch { }
            return Join(where ?? Name(Settlement.CurrentSettlement), CampMenuCard619.DateText());
        }

        private static List<Card5RowVM> CaptivityFacts(string id)
        {
            var list = new List<Card5RowVM>();
            if (Campaign.Current == null) return list;
            if (RcWorkIds.Contains(id))
            {
                HourRow(list);
                HealthRow(list);
                GoldRow(list);
                return list;
            }
            bool captive = false;
            try { captive = PlayerCaptivity.IsCaptive; } catch { }
            if (captive)
            {
                Add(list, "Captor", delegate
                {
                    string n = WithFaction(PlayerCaptivity.CaptorParty);
                    return n == null ? null : new Card5RowVM("Held by", n, Card5RowVM.Plain, "Who holds you prisoner.");
                });
                Add(list, "Days", delegate
                {
                    int d = Math.Max(0, PlayerCaptivity.CaptiveTimeInDays);
                    return new Card5RowVM("Days held", d == 0 ? "since today" : CampMenuCard619.Days(d), Card5RowVM.Plain, "How long you have been a prisoner.");
                });
                Hero keeper = null;
                try
                {
                    var cp = PlayerCaptivity.CaptorParty;
                    if (cp != null)
                    {
                        keeper = cp.LeaderHero;
                        if (keeper == null && cp.IsSettlement && cp.Settlement != null && cp.Settlement.OwnerClan != null) keeper = cp.Settlement.OwnerClan.Leader;
                    }
                }
                catch { }
                RelationRow(list, "Your captor and you", keeper);
            }
            HealthRow(list);
            GoldRow(list);
            return list;
        }

        // ------------------------------------------------------------ inne mody (MenuCardOtherMods622)

        private static string OtherTitle(string id, GameMenuVM g)
        {
            if (id == BkCamp) return PartyWords.NoTroops ? "Your Camp" : "The Camp";
            return "The Spoils";
        }

        private static string OtherSubtitle(string id, GameMenuVM g)
        {
            string what = null;
            if (id != BkCamp)
            {
                string r = id.Length > LootPrefix.Length ? id.Substring(LootPrefix.Length) : "";
                switch (r)
                {
                    case "collecting": what = "Gathering the spoils"; break;
                    case "baggage_collecting": what = "Searching the enemy baggage"; break;
                    case "baggage_complete": what = "The enemy baggage"; break;
                    case "fence_offer": what = "A fence's offer"; break;
                    case "quartermaster": what = "The quartermaster"; break;
                    case "qm_repair": what = "Mending the gear"; break;
                    case "remnant":
                    case "remnant_complete": what = "The beaten remnant"; break;
                    case "subclan": what = "Your vassals' share"; break;
                    default: what = "After the battle"; break;
                }
            }
            return Join(what, CampMenuCard619.DateText());
        }

        private static List<Card5RowVM> OtherFacts(string id)
        {
            var list = new List<Card5RowVM>();
            var mp = MobileParty.MainParty;
            if (Campaign.Current == null || mp == null) return list;
            if (id == BkCamp)
            {
                HourRow(list);
                MoraleRow(list);
                PartyRows(list, true);
                return list;
            }
            PartyRows(list, true);
            Add(list, "Prisoners", delegate
            {
                var pr = mp.PrisonRoster;
                if (pr == null) return null;
                int n = pr.TotalManCount;
                return new Card5RowVM("Prisoners", n == 0 ? "none" : Card5.N(n), Card5RowVM.Plain, "Captives your party holds.");
            });
            Add(list, "Load", delegate
            {
                float w = mp.TotalWeightCarried;
                int cap = mp.InventoryCapacity;
                return new Card5RowVM("Baggage", I(w) + " of " + Card5.N(cap) + " kg", cap > 0 && w > cap ? Card5RowVM.Loss : Card5RowVM.Plain,
                    "What your party carries against what it can carry without slowing down.");
            });
            GoldRow(list);
            return list;
        }
    }
}
