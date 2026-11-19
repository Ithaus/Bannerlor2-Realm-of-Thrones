namespace Armoury
{
    /// <summary>
    /// 624 - ekran: encyklopedia (Scr624.Encyclopedia). PLIK ZADANIA EKRANU (noc/624-encyklopedia) - baza zostawia tu tylko pusta klase; zadanie ekranu dopisuje implementacje
    /// metod czesciowych zadeklarowanych w ScreenSkin624.cs (kazda opcjonalna, niezaimplementowana znika przy kompilacji):
    ///   static partial void ApplyEncyclopedia624(Scr624Ctx c)  - wyglad (klucz ScreenSkin624 + ScreenSkin624Encyclopedia, pasek w stylu 1); c.A - grafika, c.Line - linia;
    ///   static partial void RoomEncyclopedia624(Scr624Ctx c)   - miejsce nad paskiem wlasne ekranu (po ogolnym ApplyRoom bazy; uklad tylko gdy c.IntroDone);
    ///   static partial void TickEncyclopedia624(Scr624Ctx c)   - co klatke, tanio (zmiana zakladki/trybu -&gt; c.Resweep = true);
    ///   static partial void ForgetEncyclopedia624(Scr624Ctx c) - nowe drzewo albo przywrocenie: wyczyscic wlasne pola statyczne ekranu.
    /// Zdjecia autotestu (etapy 210-216) w StewardReport618.Scr624Encyclopedia.cs: ScrOpenEncyclopedia624(ref string why), ScrExtraEncyclopedia624(int step, ref string shot,
    /// ref float wait), ScrCloseEncyclopedia624(ref bool done) - patrz StewardReport618.Scr624.cs. Pomocniki zmian z zapisem: Scr624Ctx (ScreenSkin624.Kit.cs).
    /// Potrzeba zmiany w bazie - notatka "DO BAZY" w docs/zmiany624/encyklopedia.md, nie edycja plikow bazy.
    /// </summary>
    internal static partial class ScreenSkin624
    {
    }
}
