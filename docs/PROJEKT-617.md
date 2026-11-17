# Paczka 617 - kuznia bez limitu, nazwy wlasne = unikat, klingi rodowe

Polecenia Jeffa 17.11. Galaz `noc/617-unikaty-kuznia-vs`. Kod: Armoury (UniqueForged617, RotUniques617, UniqueCanon, UniqueCensus, UniqueLaw,
UniqueTemplates616, ValyrianBlades.House617, Forge, Perk511Smithy), CrashScribe (Mends617). Szczegoly techniczne: CHANGELOG ### 617a/617b/617c.

## A. Twoja kuznia (617a)

Jeff: "Ja moge wykuc wiecej rzeczy - jak rozbiore oryginal, przetopie go lub naucze sie wzoru, moge kuc wiecej."

Co widzisz w grze:
- Gdy opanujesz wzor unikatu (nauka, rozebranie oryginalu, przetop), kujesz tyle sztuk, ile chcesz - takze wtedy, gdy oryginal nadal nosi jego wlasciciel.
- Kazda sztuka, ktora wykujesz, jest legalna na zawsze: mozesz ja nosic, dac towarzyszowi, sprzedac albo podarowac. Codzienny spis unikatow jej nie zabierze -
  swiat moze miec tyle sztuk, ile bylo na poczatku, plus wszystkie, ktore wykules.
- Kopie, ktore powstaly "z niczego" (nie w twojej kuzni), dalej znikaja jak w 616 - oryginal zostaje u wlasciciela.
- Stal valyrianska bez zmian: tylko Qohor i Legendarny Kowal (275), przetop jak dotad.

Ustawienie: "Unique Forge One Of A Kind" (nowe, domyslnie wylaczone = kujesz bez limitu). Stare "Unique Forge Only If None" juz nic nie robi -
Twoje zapisane ustawienia mialy je wlaczone, dlatego jest nowa nazwa.

## B. Nazwy wlasne = unikat (617b)

Jeff: "Wszystko ma byc unikatem co ma nazwy wlasne - zabierz zolnierzom i usun, a daj im zamienniki."

Regula (rozstrzyga nazwa, ktora widzisz w grze):
- **Imie osoby** - jedna sztuka na swiat: zbroja Harrasa Harlawa, Vardisa Egena, Vargo Hoata, Marlona Manderly'ego, helm Dunca (do tego to, co bylo w 616).
- **Zakon o stalej liczbie czlonkow** - tyle sztuk, ilu czlonkow: Gwardia Krolewska 7 (wszystko "Kingsguard ..." i "Targaryen Kingsguard ..."),
  Teczowa Gwardia Renly'ego 7, Zmijowe Bekarcice 8. Najpierw zatrzymuja je czlonkowie z ksiazek (Barristan, Jaime, Arys Oakheart, Meryn Trant, Boros Blount...).
- **Nazwa rodu** - jedna sztuka: Stark Helmet, Lannister Shield, Clegane Armor, Dayne Plate, Grafton Spear... (402 rzeczy w 33 rodach).
  Najpierw zatrzymuja je panowie tego rodu.
- **Nie sa unikatem:** rzeczy z imieniem tylko w pliku gry (Northern Leather Boots - Twoja decyzja z 05.10), nazwy miejsc (Casterly Rock, Dragonstone),
  ludy i rasy (olbrzymy, Inni - "White Walker ..."), Straz Miejska (zlote plaszcze), luki z czardrzewa / smoczej kosci / zlotego serca, smoki.

Co sie dzieje w swiecie:
- Zolnierze, rekruci, dzieci w edukacji i nowi lordowie z szablonow dostaja zwykly odpowiednik tej samej klasy (bez nazwy wlasnej, tier nie wyzszy, ich kultury).
  Jednostki z linii Gwardii Krolewskiej i Burzowych Krain (rekawice "Kingsguard Gloves") tez - to rzeczy siedmiu bialych plaszczy.
- Magazyny, zbrojownie, tabory i targi: nadmiar ponad limit zamienia sie na zwykly sprzet przy wczytaniu i raz na dobe (pierwszy raz na Twoim zapisie bedzie duzo).
- Lord z nazwa obcego rodu na zbroi oddaje ja (dostaje zwykla); jesli ma ja wlasciciel albo swoj - u Ciebie to kopia. Zdobyta uczciwie od nich zostaje u Ciebie.
- AI ma dokladnie te same zasady.

Ustawienia: "Unique Proper Names" (osoby i zakony), "Unique House Gear" (rody) - oba wlaczone. Wylaczenie rodow przywraca rzeczy rodow jako zwykly sprzet
(dziala od nastepnego wczytania).

## C. Wiecej stali valyrianskiej (617c)

Jeff: "mieczy valyrianskiej stali bylo wiecej w Westeros niz 17, mowi o tym ksiazka, i to samo w Essos."

- Kazdy wielki rod Westeros (tier 4 i wyzej) i kazdy rod Wolnego Miasta (tier 3 i wyzej - stara krew Valyrii: Volantis, Lys, Myr, Tyrosh, Pentos,
  Norvos, Qohor, Lorath, Braavos) dostaje JEDNA bezimienna klinge rodowa dla glowy rodu, jesli nie ma jeszcze zadnej (Starkowie z Lodem, Tarly
  z Heartsbane itd. nie dostaja drugiej).
- Bez kling: Dothrakowie, Qarth, Ibben, Sarnor, Yi Ti, Wyspy Letnie, Ghis, Wolni Ludzie, Nocna Straz, Skagos, wygnancy Targaryenow.
- Ok. 120 kling (ok. 2/3 Westeros, 1/3 Essos) - dokladna lista rodow i suma w logu.
- To zwykle "Valyrian Steel Sword" (nie maja imion). Wchodza do spisu stali: pilnowane, dziedziczone po poleglym, cenione jak kazda klinga.
- Nowa kampania: przy starcie. Twoj zapis: raz, przy pierwszym wczytaniu (potem juz nigdy).
- Twoj rod dostaje klinge na tej samej zasadzie (gdy ma tier 4+ w Westeros).

Ustawienie: "Valyrian House Blades" (wlaczone).

## Do sprawdzenia w autotescie
Wczytanie kopii zapisu: linia 617c (rody, suma, rejestr 17 -> N), spis stali zgodny z rejestrem (bez "Z NICZEGO", bez ERROR bilansu), drugie wczytanie
bez nowego nadania; linie 617b (podmiany u zolnierzy i w naprawie); kucie unikatu przy zyjacym oryginale przechodzi i sztuka zostaje po spisie.
