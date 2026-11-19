using System;
using TaleWorlds.CampaignSystem;

namespace Armoury
{
    /// <summary>
    /// 624m-t0 - UMOWY INTERFEJSOW PACZKI 624m "porzadek menu osad" (projekt ekrany624/projekt-menu-osad.md rozdz. 4).
    /// Ten plik powstal w T0, zeby rownolegle zadania B (drzewo menu), C (karty z zakladkami) i D (cudze okna na karcie) nie edytowaly wspolnych plikow.
    /// Zasady umowy:
    /// - Klucze MCM 624m (Settings.cs, grupa "Settlement affairs") czyta sie przez wlasciwosci ponizej - dzialaja od nastepnego wczytania, jak TownMenuTidy.
    /// - C rejestruje opcje o id z umowy (stale Books*, Purse*, DistrictVillage) w podmenu Affairs: implementuje metody czesciowe RegisterBooks624 /
    ///   RegisterPurse624 / RegisterDistrict624 we WLASNYCH plikach (Books624.cs, Purse624.cs, District624.cs) jako "static partial void ..." w tej klasie.
    ///   Menu Affairs istnieja dopiero po TownMenus/CastleMenus/VillageMenus.Apply (OnAfterGameInitializationFinished), dlatego rejestracje wola B
    ///   (SettleMenus624) jednym wywolaniem Settle624.RegisterCards(starter) - po utworzeniu menu Affairs, przed ustawianiem kolejnosci po id.
    ///   Bez implementacji C metody czesciowe znikaja przy kompilacji (B buduje sie sam).
    /// - B ustawia kolejnosc i chowa stare wejscia po id z umowy; C nie przestawia opcji.
    /// - D: flage zakresu "okno cudzego modu z naszego menu osady" ustawia B przez InquiryDivert624.Scope(...) (nizej); D czyta InquiryDivert624.InScope
    ///   w swoim pliku InquiryDivert624.cs (ta sama klasa czesciowa) i tam trzyma latki Harmony.
    /// </summary>
    internal static partial class Settle624
    {
        // ------------------------------------------------------------ id opcji (umowa B <-> C)
        internal const string BooksTown = "arm624_books_town";
        internal const string BooksCastle = "arm624_books_castle";
        internal const string BooksVillage = "arm624_books_village";
        internal const string PurseTown = "arm624_purse_town";
        internal const string PurseCastle = "arm624_purse_castle";
        internal const string DistrictVillage = "arm624_district_village";

        /// <summary>Wszystkie id opcji z umowy (log "nic nie zginelo" w B).</summary>
        internal static readonly string[] CardOptionIds = { BooksTown, BooksCastle, BooksVillage, PurseTown, PurseCastle, DistrictVillage };

        // ------------------------------------------------------------ klucze MCM 624m (Settings.Current; bez ustawien = domyslne TAK)
        private static Settings S { get { return Settings.Current; } }
        internal static bool AffairsOn { get { var s = S; return s == null || s.SettleAffairs624; } }
        internal static bool HideDeadBee { get { var s = S; return s == null || s.HideDeadBee624; } }
        internal static bool HideBeeProjects { get { var s = S; return s == null || s.HideBeeProjects624; } }
        internal static bool MergeCouncil { get { var s = S; return s == null || s.MergeCouncil624; } }
        internal static bool LedgerTabs { get { var s = S; return s == null || s.LedgerTabs624; } }
        internal static bool DistrictCard { get { var s = S; return s == null || s.DistrictCard624; } }
        internal static bool HideBkGuard { get { var s = S; return s == null || s.HideBkGuard624; } }
        internal static bool BkArmoryRefuse { get { var s = S; return s == null || s.BkArmoryRefuse624; } }
        internal static bool ForeignInquiryCard { get { var s = S; return s == null || s.ForeignInquiryCard624; } }
        internal static bool BkWindowsParchment { get { var s = S; return s == null || s.BkWindowsParchment624; } }

        // ------------------------------------------------------------ rejestracja kart (C implementuje, B wola)

        /// <summary>B (SettleMenus624) wola raz na sesje, po utworzeniu menu Affairs (TownMenus.MenuAffairs, CastleMenus.MenuAffairs, VillageMenus.MenuAffairs).
        /// Kazda czesc w osobnej ochronie - blad jednej karty nie zatrzymuje pozostalych.</summary>
        internal static void RegisterCards(CampaignGameStarter starter)
        {
            if (starter == null) return;
            try { RegisterBooks624(starter); } catch (Exception e) { Log.Error("Settle624.RegisterBooks624", e); }
            try { RegisterPurse624(starter); } catch (Exception e) { Log.Error("Settle624.RegisterPurse624", e); }
            try { RegisterDistrict624(starter); } catch (Exception e) { Log.Error("Settle624.RegisterDistrict624", e); }
        }

        /// <summary>C (Books624.cs): opcje BooksTown / BooksCastle / BooksVillage w menu Affairs miasta, zamku i wsi.</summary>
        static partial void RegisterBooks624(CampaignGameStarter starter);

        /// <summary>C (Purse624.cs): opcje PurseTown / PurseCastle w menu Affairs miasta i zamku.</summary>
        static partial void RegisterPurse624(CampaignGameStarter starter);

        /// <summary>C (District624.cs): opcja DistrictVillage w menu Affairs wsi.</summary>
        static partial void RegisterDistrict624(CampaignGameStarter starter);
    }

    /// <summary>
    /// 624m-t0 - umowa B <-> D: zakres, w ktorym okna gry otwierane przez cudze mody (InformationManager.ShowInquiry,
    /// MBInformationManager.ShowMultiSelectionInquiry) ida na karte Card5Ask (klucz ForeignInquiryCard624). Poza zakresem okna gry bez zmian.
    /// B owija skutek opcji w naszych menu osad: using (InquiryDivert624.Scope("bee_town_policy")) { oryginalny skutek }.
    /// D owija tak samo zwrotne wywolania Card5Ask (lancuch wyborow) i trzyma latki w InquiryDivert624.cs (ta sama klasa czesciowa).
    /// Tylko watek gry; zakresy moga sie zagniezdzac (licznik).
    /// </summary>
    internal static partial class InquiryDivert624
    {
        private static int _depth;
        private static string _where;

        /// <summary>True wewnatrz co najmniej jednego zakresu Scope.</summary>
        internal static bool InScope { get { return _depth > 0; } }

        /// <summary>Opis najbardziej zewnetrznego zakresu (do logu D), null poza zakresem.</summary>
        internal static string Where { get { return _depth > 0 ? _where : null; } }

        /// <summary>Otwiera zakres przekierowania okien; Dispose zamyka (dokladnie raz, takze przy wyjatku w using).</summary>
        internal static IDisposable Scope(string where)
        {
            if (_depth++ == 0) _where = where;
            return new Closer();
        }

        private sealed class Closer : IDisposable
        {
            private bool _done;
            public void Dispose()
            {
                if (_done) return;
                _done = true;
                if (_depth > 0 && --_depth == 0) _where = null;
            }
        }
    }
}
