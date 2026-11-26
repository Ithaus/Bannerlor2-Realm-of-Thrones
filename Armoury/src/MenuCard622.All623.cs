using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu;

namespace Armoury
{
    /// <summary>
    /// 623a - MENU-CARD DLA WSZYSTKICH MENU + KARTA PO LEWEJ.
    /// 1. Regula ogolna (ostatni wpis rejestru MenuCard622, klucz MCM MenuCardAllMenus623, domyslnie TAK): kazde menu gry/modu, ktorego nie zlapal wczesniejszy wpis
    ///    (grupy 619b/622e/622f maja dalej wlasne klucze - menu z grupy z kluczem NIE zostaje menu gry, regula ogolna go nie przejmuje), z wyjatkiem listy ponizej.
    ///    Przyklady: town_keep (dwor pana - "wejscie do keep wrzuca na stary widok"), town_keep_dungeon, castle_dungeon, town_arena, town_backstreet,
    ///    town_wait_menus / village_wait_menus / settlement_wait (menu oczekiwania w osadzie), town_outside / castle_outside / castle_guard (wjazd), port_menu,
    ///    army_wait, menu BannerKings (bannerkings*), DTE (army_armory_submenu), ROT (enlistment_*), nasze (arm_*, armoury_*).
    ///    WYJATKI (zawsze menu gry): oblezenie (menu_siege_*, assault_town*, siege_*, break_in_*, break_out_*, menu_settlement_taken*, join_siege_event,
    ///    join_sally_out, continue_siege_after_attack, player_blockade_got_attacked, besiegers_lift_the_blockade, encounter_interrupted_siege_preparations,
    ///    request_meeting_with_besiegers) - nakladka oblezenia i opcje szturmu; menu przekazania do rozmowy (encounter_meeting, request_meeting*,
    ///    game_menu_army_talk_to_other_members, *_conversation_menu) - stoja jedna klatke przed rozmowa (karta tylko by mignela); menu fabularne ze skryptem
    ///    (naval_storyline_*, narrative_*, red_wedding_*, nk_* - pojedynek ROT) - ich wlasne sterowanie widokiem.
    ///    624m-t0: "bee_" zdjete z wyjatkow - opis "Better Exchange (bee_*) - Armoury je zamyka" byl pomylka (takiego modu nie ma; bee_town_menu,
    ///    bee_castle_menu, bee_village_menu to menu Living Economy / BEE, audyt 624 pkt A) - menu BEE dostaja karte jak inne menu modow.
    ///    Do tego jak w 622f: bitwa/spotkanie zwiazane z oblezeniem (EncounterSiege) i oblezenie gracza/osady (SiegeNow w Wanted).
    /// 2. Uklad karty (klucz MenuCardPlacement623): 0 = po lewej, w miejscu menu gry (waski wysoki pergamin card5_heraldic_tall*.png, 500 x 891, przy pasku
    ///    spotkania 500 x 825 nizej - jak menu gry), 1 = na srodku - 623o: ta sama waska karta co po lewej (rozmiar, pion, uklad), tylko wysrodkowana w poziomie (duza karta 622 tylko bez pliku
    ///    card5_heraldic_tall). Przelaczenie dziala od razu (CampMenuCard619 sprawdza w ticku widoku).
    /// 3. 623o: CardBox623 - rozmiar i pion karty po lewej dla kazdej karty stylu 5 na srodku (Card5).
    /// </summary>
    internal static partial class MenuCard622
    {
        internal static bool AllOn { get { Live623(); return _liveAll; } }

        /// <summary>623a: uklad karty z klucza MenuCardPlacement623 (0 = po lewej).</summary>
        internal static bool PlacementLeft { get { Live623(); return _liveLeft; } }

        // 623a: klucze 623 czytane z MCM na zywo (najwyzej 2 razy na sekunde) - Settings.Current dostaje je dopiero przy McmSettings.Apply (co godzine gry,
        // a w menu czas zwykle stoi); bez MCM - Settings.Current
        private static bool _liveAll = true, _liveLeft = true;
        private static int _liveAt = Environment.TickCount - 100000;
        private static bool _mcmBroken;

        private static void Live623()
        {
            if (unchecked(Environment.TickCount - _liveAt) < 500) return;
            _liveAt = Environment.TickCount;
            var s = Settings.Current;
            bool all = s != null && s.MenuCardAllMenus623, left = s != null && s.MenuCardPlacement623 == 0;
            if (!_mcmBroken)
            {
                try { McmKeys623(ref all, ref left); }
                catch (Exception e) { _mcmBroken = true; Stumble("Live623 (MCM)", e); }
            }
            _liveAll = all; _liveLeft = left;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void McmKeys623(ref bool all, ref bool left)
        {
            var i = McmSettings.Instance;
            if (i == null) return;
            all = i.MenuCardAllMenus623;
            var d = i.MenuCardPlacement623;
            if (d != null) left = d.SelectedIndex != 1;
        }

        internal const float LeftX = 27f;           // menu gry: GameMenuParent MarginLeft 27
        internal const float LeftW = 500f;          // szerokosc karty po lewej (27 + 500 <= 560 - dziennik MapChatLog obok menu)
        internal const float LeftDesignH = 880f;    // wysokosc pergaminu w jednostkach projektu (tools/raport618 style_heraldic_tall)
        internal const float BarTopFallback = 1015f;   // 299r4: gora dolnego paska mapy (j. ekranu 1080) bez pomiaru - pasek stylu 6 na zdjeciach foto-r3a/c

        private static float _barTop = -1f;
        private static int _barTopAt = Environment.TickCount - 100000;

        /// <summary>Recenzja 299r4 pkt 6: gora lewej czesci dolnego paska mapy (j. ekranu 1080) z ukladu poprzedniej klatki (MapBarSkin623.BarRects624 -
        /// kazdy z 4 stylow paska ma inna wysokosc), odswiezana najczesciej co 0,5 s; brak pomiaru (pierwsza klatka, pasek schowany) - ostatni pomiar,
        /// a bez niego 1015.</summary>
        internal static float BarTopB
        {
            get
            {
                if (_barTop < 0f || unchecked(Environment.TickCount - _barTopAt) >= 500)
                {
                    _barTopAt = Environment.TickCount;
                    try
                    {
                        float lt, rt, lr, rl, sh;
                        if (MapBarSkin623.BarRects624(out lt, out rt, out lr, out rl, out sh) && sh > 1f && lt > 1f)
                        {
                            float top = 1080f - lt * 1080f / sh;
                            if (top > 860f && top < 1080f) _barTop = top;
                        }
                    }
                    catch { }
                }
                return _barTop > 0f ? _barTop : BarTopFallback;
            }
        }

        private static readonly string[] SkipPrefixes623 =
        {
            "menu_siege_", "assault_town", "siege_", "break_in_", "break_out_", "menu_settlement_taken",
            "naval_storyline_", "narrative_", "red_wedding_", "nk_", "request_meeting",
        };

        private static readonly HashSet<string> SkipIds623 = new HashSet<string>(StringComparer.Ordinal)
        {
            "join_siege_event", "join_sally_out", "continue_siege_after_attack", "player_blockade_got_attacked", "besiegers_lift_the_blockade",
            "encounter_interrupted_siege_preparations", "encounter_meeting", "game_menu_army_talk_to_other_members",
        };

        /// <summary>Menu wylaczone z reguly ogolnej (powod do logu) - null: regula moze je wziac.</summary>
        internal static string Skip623(string id)
        {
            if (string.IsNullOrEmpty(id)) return "brak id";
            if (SkipIds623.Contains(id)) return "lista wyjatkow";
            foreach (var p in SkipPrefixes623) if (id.StartsWith(p, StringComparison.Ordinal)) return "wyjatek " + p + "*";
            if (id.EndsWith("_conversation_menu", StringComparison.Ordinal)) return "menu rozmowy";
            return null;
        }

        private static void Ensure623()
        {
            _all.Add(new MenuCardEntry622
            {
                Name = "ogolne",
                Match = delegate (string id) { return id != null && Skip623(id) == null; },
                On = delegate { return AllOn; },
                Block = EncounterSiege,
                Title = AllTitle,
                Subtitle = AllSubtitle,
                Facts = AllFacts,
            });
        }

        private static string AllTitle(string id, GameMenuVM g)
        {
            return Name(Settlement.CurrentSettlement) ?? MenuTitle(g) ?? "";
        }

        private static string AllSubtitle(string id, GameMenuVM g)
        {
            if (Settlement.CurrentSettlement != null) return MenuSubtitle(id, g);
            return CampMenuCard619.DateText();
        }

        private static List<Card5RowVM> AllFacts(string id)
        {
            var s = Settlement.CurrentSettlement;
            if (s != null) return SettlementFacts(s);
            var list = new List<Card5RowVM>();
            if (Campaign.Current == null) return list;
            HourRow(list);
            PartyRows(list, true);
            GoldRow(list);
            return list;
        }

        /// <summary>623a: karta po lewej - wysokosc i przesuniecie w pionie jak menu gry (GameMenu.xml: nakladka na srodku +20, panel 891 wysoki; przy pasku
        /// spotkania 825 i 66 nizej). y - PositionYOffset przy VerticalAlignment Center (ekran 1080).</summary>
        internal static void LayoutLeft(GameMenu.MenuOverlayType ov, out float h, out float y)
        {
            float top;
            if (ov == GameMenu.MenuOverlayType.Encounter) { h = 825f; top = 180.5f; }
            else { h = 891f; top = 114.5f; }
            // 299r4 (R3-71): karta B po lewej konczy sie 24 j. nad gora dolnego paska mapy (ok. 1015 j. przy 1080) - dlugie listy maja zanik i suwak B
            if (CardDress299.On) h = Math.Min(h, BarTopB - 24f - top);
            y = top - (1080f - h) / 2f;
        }

        /// <summary>623o: rozmiar kazdej karty na srodku = karta menu po lewej (LayoutLeft wedlug nakladki biezacego menu gry: 891, przy pasku spotkania 825
        /// i nizej; bez menu - 891). Szerokosc zawsze LeftW (500).</summary>
        internal static void CardBox623(out float h, out float y)
        {
            CentreBox623(Overlay623(), out h, out y);   // 623s3: przy nakladce menu - od jej prawdziwego dolu (MenuCard622.Centre623s3.cs)
        }

        /// <summary>623x: nakladka biezacego menu gry (None - bez menu).</summary>
        private static GameMenu.MenuOverlayType Overlay623()
        {
            var ov = GameMenu.MenuOverlayType.None;
            try
            {
                var c = Campaign.Current;
                var mc = c != null ? c.CurrentMenuContext : null;
                if (mc != null && mc.GameMenu != null) ov = mc.GameMenu.OverlayType;
            }
            catch { }
            return ov;
        }

        /// <summary>623x (Jeff: "wszystkie 4 widoki Army, Fleet, Ledger, Camp otwieraja sie po lewej stronie tak jak miasto"): rozmiar i pion karty widoku
        /// z przycisku paska mapy - left: jak karta menu miasta po lewej (LayoutLeft wedlug nakladki biezacego menu: 891 od 114,5, przy pasku spotkania 825
        /// od 180,5); inaczej karta na srodku jak dotad (CardBox623).</summary>
        internal static void ViewBox623(bool left, out float h, out float y)
        {
            if (left) LayoutLeft(Overlay623(), out h, out y);
            else CardBox623(out h, out y);
        }

        /// <summary>623x: wspolny uklad w poziomie karty po lewej (karta menu CampMenuCard619 i widoki Card5 z paska mapy): w miejscu menu gry
        /// (GameMenuParent: HorizontalAlignment Left, MarginLeft 27) albo na srodku. Wyrownania nie wiazemy z VM - ustawiane na widgecie filmu.</summary>
        internal static void PlaceH623(TaleWorlds.GauntletUI.BaseTypes.Widget w, bool left)
        {
            if (w == null) return;
            var ha = left ? TaleWorlds.GauntletUI.HorizontalAlignment.Left : TaleWorlds.GauntletUI.HorizontalAlignment.Center;
            float ml = left ? LeftX : 0f;
            if (w.HorizontalAlignment != ha) w.HorizontalAlignment = ha;
            if (w.MarginLeft != ml) w.MarginLeft = ml;
        }
    }
}
