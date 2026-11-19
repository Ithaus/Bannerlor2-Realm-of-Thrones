namespace Armoury
{
    /// <summary>
    /// 627: porownanie statystyk broni na ekranie kuzni (ForgeView ForgeCompare - postfiks WeaponDesignVM.RefreshStats, napis +/- i wskaznik gry w Free Build).
    /// Armoury daje tylko klucze MCM: ForgeView czyta ScreenMode przez refleksje przy kazdym odswiezeniu listy statystyk (bez twardej zaleznosci).
    /// </summary>
    internal static class ForgeCompare627
    {
        /// <summary>-1 = klucz Forge Compare Stats NIE; 0 = projekt sprzed ostatniej zmiany, 1 = przypiety, 2 = najlepsze w tej wizycie (przyciete do 0..2).</summary>
        public static int ScreenMode()
        {
            var s = Settings.Current;
            if (s == null) return 0;
            if (!s.ForgeCompareStats) return -1;
            int m = s.ForgeCompareMode;
            return m < 0 ? 0 : m > 2 ? 2 : m;
        }
    }
}
