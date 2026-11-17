using TaleWorlds.Core;

namespace Armoury
{
    /// <summary>
    /// SPRZET IMIENNYCH BOHATEROW LORE (Jeff 30.08: "jesli pokonam i przekuje
    /// pancerz, to moge potem go tworzyc - inaczej nie da sie tego nauczyc").
    /// 616b (Jeff 17.11: "czy nie mamy unikatow x10 - usuwaj takie rzeczy jak Brienne armor, jesli jest wiecej niz 1"): dotad 23 prefiksy
    /// + zestaw Gory (Loras, Mace, Lyanna, Blackfish, Bronn, Podrick, Jaime, Ned, Renly, Ygritte, Margaery przechodzily bez kontroli).
    /// Teraz JEDNA lista: UniqueCanon (limit 1) bez stali valyrianskiej (te pilnuje ValyrianBlades - rejestr). Tym samym drzwi DTE
    /// (UniqueLaw.IntakePlayer/IntakeAi), czystka magazynow i taborow, zdejmowanie z cudzych bohaterow, kuznia (PatternGate), filtry
    /// zamiennikow i puli. Ta sama lista w CrashScribe/Mends.cs (UniqueIds + korony) - AKTUALIZUJ OBIE RAZEM
    /// (Armoury sprawdza zgodnosc przy starcie sesji: linia "UniqueCanon: Mends ...").
    /// </summary>
    internal static class UniqueGear
    {
        internal static bool Is(ItemObject it)
        {
            return it != null && UniqueCanon.IsCensusId(it.StringId);
        }
    }
}
