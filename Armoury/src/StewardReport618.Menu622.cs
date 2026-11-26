using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace Armoury
{
    /// <summary>
    /// 622e - zdjecia kart menu (MenuCard622) pod ta sama flaga co 618/619/622a-d (CrashScribe\armoury-raport618.flag, autotest LogGate 1/2).
    /// Karty menu wsi, miasta, zamku, podmenu i naszych menu oczekiwania stoja tylko w osadzie albo w trakcie czynnosci - z czystej mapy nie da sie ich otworzyc
    /// bez wjazdu do osady (spotkanie, czas, skutki), wiec:
    ///  1. ZDJECIE PRZY OKAZJI: gdy flaga jest, a karta menu z rejestru stoi (gracz/autotest wszedl do miasta, wsi, podmenu... - takze menu otwarte juz przy
    ///     starcie testu), raz na id menu w sesji, 1,5 s po zaladowaniu. 623a: DWA zdjecia - w ukladzie, w ktorym karta stoi, potem (chwilowo, bez zmiany klucza
    ///     MCM) w drugim ukladzie i powrot do klucza: raport618-karta5-menu-lewo-[id menu].png i raport618-karta5-menu-srodek-[id menu].png. Nic nie klika,
    ///     zadnej opcji menu (skutku) nie wola; menu zmienione w trakcie - drugie zdjecie przepada, uklad wraca do klucza.
    ///  2. ETAP 120 (po zdjeciach 622c/d): gdy karta menu stoi teraz i nie ma jeszcze zdjec - zdjecia jak wyzej (do 6 s); inaczej linia "POMINIETA" z powodem.
    /// Menu obozu (619b) ma wlasne zdjecia (etap 24-27, te same nazwy z arm_camp_wait) - tu pomijane.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static bool _menuShots622;
        private static readonly HashSet<string> _menuShot622 = new HashSet<string>(StringComparer.Ordinal);
        private static string _menuSeen622;
        private static int _menuSeenAt622;
        // 623a: drugie zdjecie w drugim ukladzie
        private static string _pairMenu623;
        private static bool _pairFirstLeft623;
        private static int _pairAt623, _pairWait623;
        private static readonly Steady623 _menuDrawn623 = new Steady623();   // 623u: zdjecie po wyrenderowaniu ukladu karty
        // 299r3 (R2-71 "brak -off dla karta5-menu-*"): trzecie zdjecie pary - pierwszy uklad, warstwa globalna wylaczona (GlobalSkin299(0))
        internal static string _menuOff623;
        private static bool _menuOffLeft623;
        private static int _menuOffAt623;

        /// <summary>623u: klucz stanu ekranu dla zdjecia karty menu - menu, uklad, polozenie, karta nad menu, nakladka chwilowo bez stylu (zdjecie 623p -off).</summary>
        private static string MenuShotKey623(string menu, bool left, bool ready)
        {
            // Recenzja 623u: z pionem karty (Rebox623 dosuwa karte na srodku pod nakladke do ok. 0,5 s po jej pomiarze)
            return menu + "|" + (left ? "L" : "C") + (ready ? "1" : "0") + CampMenuCard619.BoxKey623() + ((Card5.IsOpen || Card5Ask.AnyActive()) ? "k" : "-") + (_goraOffKind623 != null ? "o" : "-");
        }

        internal static string Placement623(bool left) { return left ? "lewo" : "srodek"; }

        /// <summary>Z ticku widoku menu gry (CampMenuCard619.TickPrefix), gdy nasza karta stoi. Bez flagi - nic (jedno porownanie po pierwszym sprawdzeniu).</summary>
        internal static void MenuCardPhotoTick622(string menu)
        {
            try
            {
                if (string.IsNullOrEmpty(menu) || menu == CampMenuCard619.MenuId) return;
                if (!ShotWanted()) return;
                if (_menuOff623 != null) { MenuOffStep623(menu); return; }
                if (_pairMenu623 != null) { PairStep623(menu); return; }
                if (_menuShot622.Contains(menu)) return;
                if (!string.Equals(_menuSeen622, menu, StringComparison.Ordinal))
                {
                    _menuSeen622 = menu; _menuSeenAt622 = Environment.TickCount;
                    if (menu == "encounter") CsAttackHold299("menu622", 12000);   // 299r4 (R3-82): od pierwszej klatki menu spotkania - CrashScribe klika Attack po 1 s
                    return;
                }
                if (unchecked(Environment.TickCount - _menuSeenAt622) < 1500) return;
                bool ready;
                bool left = CampMenuCard619.PlacedLeft(out ready);
                // 623u: stan dopiero po wyrenderowaniu (3 spokojne klatki od zmiany) - w at-623t zdjecie "lewo-town" mialo jeszcze mape bez menu
                bool drawn = _menuDrawn623.Drawn(MenuShotKey623(menu, left, ready));
                if (Card5.IsOpen || Card5Ask.AnyActive()) return;   // inna karta nad menu - zdjecie pozniej
                if (_goraOffKind623 != null) return;   // 623u: nakladka chwilowo bez stylu (zdjecie 623p -off) - zdjecie karty po powrocie stylu
                if (!ready || !drawn) return;
                if (_gs299Owners > 0) return;   // 299r3: warstwa globalna chwilowo wylaczona przez inne zdjecie (widok 299) - zdjecie w stylu pozniej
                // 299r4 (R3-82 "-off w innym stanie: liczebnosc, kamera"): czas STOP, CrashScribe nie klika Attack w menu spotkania, kamera stoi
                PairFreeze299("menu622");
                if (menu == "encounter") CsAttackHold299("menu622", 12000);
                if (!CamStill299()) return;
                if (!Prime299("k|" + menu)) return;   // 299r3 (R2-70): czysta klatka - kursor, dymki gry nad karta, logi, zwoje
                _menuShot622.Add(menu);
                Log.Info(P + "zdjecie karty menu (623a, uklad " + Placement623(left) + ")" + _menuDrawn623.Note + " - " + menu + ": " + Shot("karta5-menu-" + Placement623(left) + "-" + menu) + ".");
                // 299r4 (R3-82): -off OD RAZU po pierwszym zdjeciu (ten sam uklad, stan i kamera), drugi uklad dopiero po -off (EndMenuOff623)
                if (Off299)
                {
                    _menuOff623 = menu; _menuOffLeft623 = left; _menuOffAt623 = Environment.TickCount; _menuOffThenPair623 = true;
                    _menuDrawn623.Reset();
                    GlobalSkin299(0);
                    return;
                }
                MenuPairStart623(menu, left);
            }
            catch (Exception e) { Stumble("MenuCardPhotoTick622", e); CampMenuCard619.PhotoPlacement623(0); _pairMenu623 = null; }
        }

        /// <summary>623a: drugie zdjecie - gdy karta stoi w drugim ukladzie od 1,2 s; po 9 s (recenzja 623u, dawniej 6) bez tego albo przy zmianie menu - bez zdjecia, uklad z klucza.</summary>
        private static void PairStep623(string menu)
        {
            int el = unchecked(Environment.TickCount - _pairAt623);
            if (!string.Equals(menu, _pairMenu623, StringComparison.Ordinal))
            {
                Log.Info(P + "karta menu (623a) - " + _pairMenu623 + ": zdjecie w drugim ukladzie przepadlo (menu zmienione na " + menu + ").");
                EndPair623();
                return;
            }
            bool ready;
            bool left = CampMenuCard619.PlacedLeft(out ready);
            bool drawn = _menuDrawn623.Drawn(MenuShotKey623(menu, left, ready));   // 623u: drugi uklad na zdjeciu dopiero po wyrenderowaniu
            if (!ready || left == _pairFirstLeft623)
            {
                if (el > 9000) { Log.Info(P + "karta menu (623a) - " + menu + ": drugi uklad nie stanal w 9 s - bez drugiego zdjecia."); EndPair623(); }
                return;
            }
            if (el < 1200) return;
            if (Card5.IsOpen || Card5Ask.AnyActive() || _goraOffKind623 != null || !drawn)
            {
                if (el > 9000) { Log.Info(P + "karta menu (623a) - " + menu + ": drugi uklad nie narysowany w 9 s (karta nad menu, zdjecie nakladki albo dlugie klatki) - bez drugiego zdjecia."); EndPair623(); }
                return;
            }
            if (_gs299Owners > 0) return;
            if (!Prime299("kp|" + menu)) return;   // 299r3 (R2-70): czysta klatka
            Log.Info(P + "zdjecie karty menu (623a, uklad " + Placement623(left) + ")" + _menuDrawn623.Note + " - " + menu + ": " + Shot("karta5-menu-" + Placement623(left) + "-" + menu) + ".");
            EndPair623();   // 299r4: -off zrobione juz po pierwszym zdjeciu
        }

        private static bool _menuOffThenPair623;

        /// <summary>299r4: drugi uklad karty (para 623a) - po zdjeciu -off pierwszego ukladu.</summary>
        private static void MenuPairStart623(string menu, bool left)
        {
            _pairMenu623 = menu; _pairFirstLeft623 = left; _pairAt623 = Environment.TickCount;
            CampMenuCard619.PhotoPlacement623(left ? 2 : 1);   // chwilowo drugi uklad (klucz MCM bez zmian)
        }

        /// <summary>299r3: zdjecie -off karty menu - pierwszy uklad, warstwa globalna wylaczona; po 1,2 s, wyrenderowaniu i czystej klatce; zmiana menu
        /// albo 9 s bez tego - bez zdjecia (linia w logu), warstwa jak w MCM.</summary>
        private static void MenuOffStep623(string menu)
        {
            int el = unchecked(Environment.TickCount - _menuOffAt623);
            if (!string.Equals(menu, _menuOff623, StringComparison.Ordinal))
            {
                Log.Info(P + "karta menu (299r3) - " + _menuOff623 + ": zdjecie -off przepadlo (menu zmienione na " + menu + ").");
                EndMenuOff623(false);
                return;
            }
            bool ready;
            bool left = CampMenuCard619.PlacedLeft(out ready);
            bool drawn = _menuDrawn623.Drawn(MenuShotKey623(menu, left, ready) + "|off");
            if (!ready || left != _menuOffLeft623 || el < 1200 || !drawn || Card5.IsOpen || Card5Ask.AnyActive() || _goraOffKind623 != null)
            {
                if (el > 9000) { Log.Info(P + "karta menu (299r3) - " + menu + ": stan -off nie stanal w 9 s - bez zdjecia -off."); EndMenuOff623(); }
                return;
            }
            if (!Prime299("ko|" + menu)) return;
            Log.Info(P + "zdjecie karty menu -off (299r3, uklad " + Placement623(left) + ", warstwa globalna wylaczona)" + _menuDrawn623.Note + " - " + menu + ": " + Shot("karta5-menu-" + Placement623(left) + "-" + menu + "-off") + ".");
            EndMenuOff623();
        }

        private static void EndMenuOff623(bool pair = true)
        {
            if (_menuOff623 == null) return;
            string menu = _menuOff623;
            _menuOff623 = null;
            GlobalSkin299(-1);
            bool then = _menuOffThenPair623;
            _menuOffThenPair623 = false;
            if (then && pair) MenuPairStart623(menu, _menuOffLeft623);   // 299r4: drugi uklad po -off
            else { CsAttackFree299("menu622"); PairThaw299("menu622"); }
        }

        private static void EndPair623()
        {
            _pairMenu623 = null;
            CampMenuCard619.PhotoPlacement623(0);
            CsAttackFree299("menu622");   // 299r4: CrashScribe moze klikac Attack (wpis karty menu)
            PairThaw299("menu622");      // 299r4 recenzja (7): tryb czasu sprzed pary z powrotem
        }

        /// <summary>623a: karta zdjeta w trakcie pary zdjec (CampMenuCard619.Drop) - uklad juz wrocil do klucza, para przepada.</summary>
        internal static void MenuCardGone623()
        {
            if (_menuOff623 != null) { Log.Info(P + "karta menu (299r3) - " + _menuOff623 + ": karta zdjeta przed zdjeciem -off."); EndMenuOff623(false); }
            if (_pairMenu623 == null) return;
            Log.Info(P + "karta menu (623a) - " + _pairMenu623 + ": karta zdjeta przed drugim zdjeciem.");
            _pairMenu623 = null;
        }

        private static void MenuShotStep622()
        {
            string menu = CampMenuCard619.LoadedMenu;
            if (_shotStage == 121)
            {
                // 623a: czekamy na pare zdjec z ticku widoku menu (recenzja 623u: najwyzej 20 s - zdjecie -off nakladki do 9 s, potem para do 2 x 9 s)
                if ((_pairMenu623 != null || _menuOff623 != null || (menu != null && !_menuShot622.Contains(menu))) && ++_pairWait623 < 40) { _shotAt = _shotClock + 0.5f; return; }
                EndMenuOff623(false);
                if (_pairMenu623 != null) { Log.Info(P + "karta menu (623a) - para zdjec nie skonczona w 20 s."); EndPair623(); }
                _shotStage = 99; _shotAt = _shotClock + 1.0f;
                return;
            }
            if (menu != null && menu != CampMenuCard619.MenuId)
            {
                if (!_menuShot622.Contains(menu))
                {
                    // zdjecia robi tick widoku menu (oba uklady) - bez czekania 1,5 s
                    _menuSeen622 = menu; _menuSeenAt622 = unchecked(Environment.TickCount - 1600);
                    _pairWait623 = 0;
                    _shotStage = 121; _shotAt = _shotClock + 0.5f;
                    return;
                }
                Log.Info(P + "karta menu (622e/623a) - " + menu + " juz sfotografowana w tej sesji.");
            }
            else
            {
                string where = "gracz na mapie";
                try
                {
                    var st = Settlement.CurrentSettlement;
                    var c = Campaign.Current;
                    string cur = c != null && c.CurrentMenuContext != null && c.CurrentMenuContext.GameMenu != null ? c.CurrentMenuContext.GameMenu.StringId : null;
                    if (cur != null) where = "menu " + cur + (MenuCard622.Find(cur) == null ? " (spoza rejestru: " + (MenuCard622.Skip623(cur) ?? "-") + ")" : " (karta nie stoi: " + (MenuCard622.BlockReason(MenuCard622.Find(cur)) ?? "klucz MCM NIE albo menu gry") + ")");
                    else if (st != null) where = "gracz w " + st.StringId + " bez menu";
                }
                catch { }
                Log.Info(P + "karty menu (622e/622f/623a: wszystkie menu z rejestru) POMINIETE: " + where
                         + " - otwarcie wymagaloby wjazdu do osady, spotkania, bitwy albo niewoli (czas, skutki); zdjecia robia sie same przy wejsciu w te menu"
                         + " (raport618-karta5-menu-lewo-[id] i -srodek-[id])"
                         + (_menuShot622.Count > 0 ? ", juz zrobione: " + string.Join(", ", new List<string>(_menuShot622).ToArray()) : "") + ".");
            }
            _shotStage = 99; _shotAt = _shotClock + 1.0f;
        }
    }
}
