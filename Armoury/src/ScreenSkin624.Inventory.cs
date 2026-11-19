namespace Armoury
{
    /// <summary>
    /// 624 - ekran: ekwipunek (Scr624.Inventory). PLIK ZADANIA EKRANU (noc/624-ekwipunek) - baza zostawia tu tylko pusta klase; zadanie ekranu dopisuje implementacje
    /// metod czesciowych zadeklarowanych w ScreenSkin624.cs (kazda opcjonalna, niezaimplementowana znika przy kompilacji):
    ///   static partial void ApplyInventory624(Scr624Ctx c)  - wyglad (klucz ScreenSkin624 + ScreenSkin624Inventory, pasek w stylu 1); c.A - grafika, c.Line - linia;
    ///   static partial void RoomInventory624(Scr624Ctx c)   - miejsce nad paskiem wlasne ekranu (po ogolnym ApplyRoom bazy; uklad tylko gdy c.IntroDone);
    ///   static partial void TickInventory624(Scr624Ctx c)   - co klatke, tanio (zmiana zakladki/trybu -&gt; c.Resweep = true);
    ///   static partial void ForgetInventory624(Scr624Ctx c) - nowe drzewo albo przywrocenie: wyczyscic wlasne pola statyczne ekranu.
    /// Zdjecia autotestu (etapy 210-216) w StewardReport618.Scr624Inventory.cs: ScrOpenInventory624(ref string why), ScrExtraInventory624(int step, ref string shot,
    /// ref float wait), ScrCloseInventory624(ref bool done) - patrz StewardReport618.Scr624.cs. Pomocniki zmian z zapisem: Scr624Ctx (ScreenSkin624.Kit.cs).
    /// Potrzeba zmiany w bazie - notatka "DO BAZY" w docs/zmiany624/ekwipunek.md, nie edycja plikow bazy.
    /// </summary>
    internal static partial class ScreenSkin624
    {
    }
}
