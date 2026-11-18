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
    ///  1. ZDJECIE PRZY OKAZJI: gdy flaga jest, a karta menu z rejestru stoi (gracz/autotest wszedl do miasta, wsi, podmenu...), raz na id menu w sesji, 1,5 s po
    ///     zaladowaniu - plik raport618-karta5-menu-[id menu].png. Nic nie klika i nie zmienia.
    ///  2. ETAP 120 (po zdjeciach 622c/d): gdy karta menu stoi teraz - zdjecie (jak wyzej); inaczej linia "POMINIETA" z powodem (gracz na mapie, nie w menu z rejestru).
    /// Menu obozu (619b) ma wlasne zdjecie (raport618-karta5-oboz-menu, etap 24-26) - tu pomijane.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static bool _menuShots622;
        private static readonly HashSet<string> _menuShot622 = new HashSet<string>(StringComparer.Ordinal);
        private static string _menuSeen622;
        private static int _menuSeenAt622;

        /// <summary>Z ticku widoku menu gry (CampMenuCard619.TickPrefix), gdy nasza karta stoi. Bez flagi - nic (jedno porownanie po pierwszym sprawdzeniu).</summary>
        internal static void MenuCardPhotoTick622(string menu)
        {
            try
            {
                if (string.IsNullOrEmpty(menu) || menu == CampMenuCard619.MenuId) return;
                if (!ShotWanted()) return;
                if (_menuShot622.Contains(menu)) return;
                if (!string.Equals(_menuSeen622, menu, StringComparison.Ordinal)) { _menuSeen622 = menu; _menuSeenAt622 = Environment.TickCount; return; }
                if (unchecked(Environment.TickCount - _menuSeenAt622) < 1500) return;
                if (Card5.IsOpen || Card5Ask.AnyActive()) return;   // inna karta nad menu - zdjecie pozniej
                _menuShot622.Add(menu);
                Log.Info(P + "zdjecie karty menu (622e) - " + menu + ": " + Shot("karta5-menu-" + menu) + ".");
            }
            catch (Exception e) { Stumble("MenuCardPhotoTick622", e); }
        }

        private static void MenuShotStep622()
        {
            string menu = CampMenuCard619.LoadedMenu;
            if (menu != null && menu != CampMenuCard619.MenuId)
            {
                if (_menuShot622.Add(menu)) Log.Info(P + "zdjecie karty menu (622e) - " + menu + ": " + Shot("karta5-menu-" + menu) + ".");
                else Log.Info(P + "karta menu (622e) - " + menu + " juz sfotografowana w tej sesji.");
            }
            else
            {
                string where = "gracz na mapie";
                try
                {
                    var st = Settlement.CurrentSettlement;
                    var c = Campaign.Current;
                    string cur = c != null && c.CurrentMenuContext != null && c.CurrentMenuContext.GameMenu != null ? c.CurrentMenuContext.GameMenu.StringId : null;
                    if (cur != null) where = "menu " + cur + (MenuCard622.Find(cur) == null ? " (spoza rejestru)" : " (karta nie stoi: " + (MenuCard622.BlockReason(MenuCard622.Find(cur)) ?? "klucz MCM NIE albo menu gry") + ")");
                    else if (st != null) where = "gracz w " + st.StringId + " bez menu";
                }
                catch { }
                Log.Info(P + "karty menu (622e: wies, miasto/zamek, podmenu, menu oczekiwania; 622f: spotkanie, kryjowka, niewola, praca RC, oboz BK, lup Spoils of War) POMINIETE: " + where
                         + " - otwarcie wymagaloby wjazdu do osady, spotkania, bitwy albo niewoli (czas, skutki); zdjecia robia sie same przy wejsciu w te menu (raport618-karta5-menu-[id])"
                         + (_menuShot622.Count > 0 ? ", juz zrobione: " + string.Join(", ", new List<string>(_menuShot622).ToArray()) : "") + ".");
            }
            _shotStage = 99; _shotAt = _shotClock + 1.0f;
        }
    }
}
