using System;
using System.IO;

namespace Armoury
{
    /// <summary>
    /// 299 - STYL B "Leather and black iron" (zatwierdzony przez Jeffa): ciemna skora z tloczona krata, ramy czarnego zelaza z mosiezna listwa, pergamin p02,
    /// mosiezne tabliczki, wosk/emalia. Numer 6 klucza MCM MapBarStyle623 (pasek mapy) - ten sam numer wlacza grafike B wszystkich naszych skorek:
    /// Images/Pasek623/6_leather_iron, Ekrany624/6_leather_iron (+ postac/, port/), Gora623/6_leather_iron, Card5/6_leather_iron, Raport618/6_leather_iron
    /// (generator tools/stylB, te same nazwy, wymiary i klucze manifestu co 1_parchment). Ekrany 624 i gorna nakladka 623p dzialaja przy stylu 1 albo 6.
    /// Brak pliku/katalogu B - grafika stylu 1 (log raz u wolajacego). Wylacznik: MapBarStyle623 na 1 (pergamin jak dotad) albo Off.
    /// Migracja (raz): zapisany styl 1 -&gt; 6 przy pierwszym Apply ustawien z ta wersja (flaga w Configs), potem wybor gracza zostaje.
    /// 299r1 (decyzja Jeffa): RODZINA B = style paska 6..9 - 6 "C1 Pergamin w zelazie" (domyslny), 7 "B4 Obsydian Smoczej Skaly", 8 "B2 Czarny dab i zelazo",
    /// 9 "Skora i czarne zelazo" (dawny styl 6, Pasek623/9_leather_iron). Kazdy z nich wlacza te sama grafike B reszty UI (folder 6_leather_iron) - rozni sie
    /// tylko dolny pasek. Kazde sprawdzenie "styl B" idzie przez IsB / Family (nie "== 6"). Zapisany 6 zostaje 6 (C1).
    /// </summary>
    internal static class StylB299
    {
        internal const int Style = 6;
        internal const int LastB = 9;   // 299r1: ostatni styl rodziny B (6..9)
        internal const string Folder = "6_leather_iron";
        internal const string FolderA = "1_parchment";
        private const string P = "Styl B (299): ";

        /// <summary>299r1: styl paska z rodziny B (6..9) - reszta UI w grafice B.</summary>
        internal static bool IsB(int barStyle) { return barStyle >= Style && barStyle <= LastB; }

        /// <summary>299r1: styl grafiki reszty UI dla stylu paska: rodzina B -&gt; 6, inne bez zmian.</summary>
        internal static int Family(int barStyle) { return IsB(barStyle) ? Style : barStyle; }

        /// <summary>Styl paska wlacza skorki ekranow 624 i nakladki 623p (1 = pergamin, 6..9 = B).</summary>
        internal static bool Skinned(int barStyle) { return barStyle == 1 || IsB(barStyle); }

        /// <summary>Katalog stylu skorek ekranow/gory dla stylu paska (6..9 - B, kazdy inny - 1_parchment).</summary>
        internal static string FolderOf(int barStyle) { return IsB(barStyle) ? Folder : FolderA; }

        /// <summary>Styl B wlaczony (pasek mapy w stylu 6..9, takze w autotescie zdjec PhotoStyle).</summary>
        internal static bool On
        {
            get
            {
                try { return IsB(MapBarSkin623.Wanted); }
                catch { return false; }
            }
        }

        // 299 recenzja: wynik szukania pliku zapamietany na pare (zestaw, stem) - dymki i karty bez Directory/File.Exists przy kazdym otwarciu;
        // brak pliku B logowany raz NA PLIK (wczesniej jeden log na wszystkie braki).
        private static readonly System.Collections.Generic.Dictionary<string, bool> _subHas = new System.Collections.Generic.Dictionary<string, bool>(StringComparer.Ordinal);

        /// <summary>Podkatalog obrazkow kart (Card5, Raport618): przy stylu B "set\6_leather_iron", gdy jest w nim plik stem; inaczej "set" (styl 1).</summary>
        internal static string Sub(string set, string stem)
        {
            if (!On) return set;
            string sub = Path.Combine(set, Folder);
            string k = set + "|" + stem;
            bool has;
            if (!_subHas.TryGetValue(k, out has))
            {
                has = StoryPictures.FindFile(sub, stem) != null;
                _subHas[k] = has;
                if (!has) Log.Info(P + "brak " + set + "/" + Folder + "/" + stem + " - ten obrazek w stylu 1 (log raz na plik).");
            }
            return has ? sub : set;
        }

        // ------------------------------------------------------------ migracja 1 -> 6 (raz)

        private static bool _migrateDone;

        private static string FlagPath()
        {
            string doc = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            return Path.Combine(Path.Combine(Path.Combine(doc, "Mount and Blade II Bannerlord"), "Configs"), "armoury-styl-b-299.flag");
        }

        /// <summary>Raz na instalacje: zapisany w MCM styl paska 1 (pergamin) -&gt; 6 (B) i zapis pliku ustawien MCM; flaga w Configs, zeby pozniejszy
        /// wybor gracza (takze powrot do 1) zostal. Inne style (0, 2-5) bez zmian. Wola McmSettings.Apply (po wczytaniu ustawien MCM).</summary>
        internal static void Migrate(McmSettings i)
        {
            if (_migrateDone || i == null) return;
            _migrateDone = true;
            try
            {
                int mode = LogGate.Mode;
                if (mode == 1 || mode == 2)
                {
                    // 299 recenzja: autotest pracuje na prawdziwych Documents gracza - bez zapisu MCM i flagi (styl testu ustawia PhotoStyle)
                    Log.Info(P + "autotest - migracja 1 -> 6 pominieta (bez zapisu ustawien i flagi).");
                    return;
                }
                string flag = FlagPath();
                if (File.Exists(flag)) return;
                var d = i.MapBarStyle623;
                int was = d != null ? d.SelectedIndex : -1;
                if (d != null && was == 1)
                {
                    d.SelectedIndex = Style;
                    try { var pv = MCM.Abstractions.BaseSettingsProvider.Instance; if (pv != null) pv.SaveSettings(i); }
                    catch (Exception e) { Log.Error("StylB299.Migrate(zapis MCM)", e); }
                    var s = Settings.Current;
                    if (s != null) s.MapBarStyle623 = Style;
                }
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(flag));
                    File.WriteAllText(flag, "299: styl paska " + was + " -> " + (was == 1 ? Style : was) + " " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\n");
                }
                catch (Exception e) { Log.Error("StylB299.Migrate(flaga)", e); }
                Log.Info(P + (was == 1 ? "styl paska 1 (pergamin) przestawiony raz na 6 (C1 pergamin w zelazie, rodzina B) - Jeff zatwierdzil styl B; powrot: MCM Map Bar Style." :
                                          "migracja niepotrzebna (styl paska " + was + ") - flaga zapisana."));
            }
            catch (Exception e) { Log.Error("StylB299.Migrate", e); }
        }
    }
}
