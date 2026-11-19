namespace Armoury
{
    /// <summary>
    /// 624 - ekran: krolestwo (Scr624.Kingdom). PLIK ZADANIA EKRANU (noc/624-krolestwo) - baza zostawia tu tylko pusta klase; zadanie ekranu dopisuje implementacje
    /// metod czesciowych zadeklarowanych w ScreenSkin624.cs (kazda opcjonalna, niezaimplementowana znika przy kompilacji):
    ///   static partial void ApplyKingdom624(Scr624Ctx c)  - wyglad (klucz ScreenSkin624 + ScreenSkin624Kingdom, pasek w stylu 1); c.A - grafika, c.Line - linia;
    ///   static partial void RoomKingdom624(Scr624Ctx c)   - miejsce nad paskiem wlasne ekranu (po ogolnym ApplyRoom bazy; uklad tylko gdy c.IntroDone);
    ///   static partial void TickKingdom624(Scr624Ctx c)   - co klatke, tanio (zmiana zakladki/trybu -&gt; c.Resweep = true);
    ///   static partial void ForgetKingdom624(Scr624Ctx c) - nowe drzewo albo przywrocenie: wyczyscic wlasne pola statyczne ekranu.
    /// Zdjecia autotestu (etapy 210-216) w StewardReport618.Scr624Kingdom.cs: ScrOpenKingdom624(ref string why), ScrExtraKingdom624(int step, ref string shot,
    /// ref float wait), ScrCloseKingdom624(ref bool done) - patrz StewardReport618.Scr624.cs. Pomocniki zmian z zapisem: Scr624Ctx (ScreenSkin624.Kit.cs).
    /// Potrzeba zmiany w bazie - notatka "DO BAZY" w docs/zmiany624/krolestwo.md, nie edycja plikow bazy.
    /// </summary>
    internal static partial class ScreenSkin624
    {
    }
}
