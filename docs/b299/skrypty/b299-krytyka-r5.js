export const meta = {
  name: 'b299-krytyka-r5',
  description: 'Krytyka 354 zdjec po rundzie 5 (biegi A, C, B) + podzial usterek na waskie paczki pracy na runde 6',
  phases: [{ title: 'Krytyka' }, { title: 'Synteza' }],
}
const S = 'C:/Users/GAME/AppData/Local/Temp/claude/5d18f27799668334/f35eb1e5-5522-43ca-a1d6-fa530b58d8b8/scratchpad'
const G = 'C:/Program Files (x86)/Steam/steamapps/common/Mount & Blade II Bannerlord'
const B = S + '/b299'
const FA = B + '/foto-r5a', FC = B + '/foto-r5c', FB = B + '/foto-r5b'
const LOGS = `__LOGS__`
const kctx = `Oceniasz zdjecia z gry (Bannerlord + Realm of Thrones + nasz mod Armoury) po RUNDZIE 5 poprawek wygladu UI "styl B" (zasady ${S}/ozdoby291/projekt-291.md; makiety-wzorce ${S}/ozdoby291/makieta-B-krolestwo.jpg, makieta-rod.jpg, makieta-ekwipunek.jpg, makieta-postac.jpg). Zdjecia 1080p (z 4K): ${FA} (bieg A: okna gry/modow, opcje, MCM, BK, edytory, osady, menu glowne), ${FC} (bieg C: 9 ekranow 624, karty, menu, pasek), ${FB} (bieg B: misja/arena/scena). <widok>-off.jpg = ten sam widok z WYLACZONA warstwa globalna. Poprzednia krytyka (runda 4): ${B}/kryt-r4.md (srednia 5.95; paczki rundy 5: ${B}/paczki-r5.json; raporty zespolow rundy 5 z lista "do sprawdzenia na zdjeciach": C:/Users/GAME/Bannerlor2-Realm-of-Thrones/docs/b299/raport-r5.md) - dla kazdej starej usterki z Twojej grupy powiedz: naprawiona / czesciowo / nie. Dolny pasek: domyslny styl 6 C1 (pasek623-6..9 = 4 style do wyboru). DECYZJA JEFFA 27.11: w kartach osad (wejscie do miasta, zamku, wsi itd.) ZOSTAJA ZDJECIA/obrazy menu gry w prostokacie - "zdjecia byly dobre", ryciny sepii "wygladaja slabo"; NIE proponuj zamiany zdjec na ryciny (rycina tylko gdy menu nie ma obrazu); oceniaj jakosc oprawy zdjecia (rama, proporcje), nie jego obecnosc. Karty karta5-* w biegu A zrobiono jeszcze ze starymi rycinami - ich ryciny pomin (bieg C ma juz zdjecia). Uwagi Jeffa: pergamin ostry 4K, nic w innym stylu, tekst min 16 px od linii. Cel: KAZDY widok 9/10 AAA, klimat Gry o Tron, spojnie. UWAGA: napis ReShade w lewym gornym rogu to nakladka programu zainstalowanego przez Jeffa - NIE oceniaj go (autotest moze najwyzej odczekac az zniknie). Szczegolnie szukaj REGRESJI rundy 5. Badz surowy ale sprawiedliwy: 9 = nie ma co poprawic poza drobiazgami. Obejrzyj (Read) WSZYSTKIE pliki swojej grupy. Perspektywy: art director AAA, projektant UX, tworca gier GoT, audytor spojnosci. Po polsku bez polskich znakow.`
const KS = { type: 'object', properties: {
  oceny: { type: 'array', items: { type: 'object', properties: { widok: { type: 'string' }, ocena: { type: 'number' } }, required: ['widok', 'ocena'] } },
  stare: { type: 'array', items: { type: 'object', properties: { id: { type: 'string' }, stan: { type: 'string', enum: ['naprawiona', 'czesciowo', 'nie'] } }, required: ['id', 'stan'] } },
  usterki: { type: 'array', items: { type: 'object', properties: { widoki: { type: 'string' }, co: { type: 'string' }, jak_naprawic: { type: 'string' }, waga: { type: 'string', enum: ['krytyczna', 'duza', 'srednia', 'mala'] }, obszar: { type: 'string', description: 'pliki/system odpowiedzialny, np. GlobalSkin299 przyciski, ScreenSkin624.Kingdom, Card5, Skin299New BK, MapBarSkin623, StewardReport618 autotest, tools/stylB grafika' } }, required: ['widoki', 'co', 'jak_naprawic', 'waga', 'obszar'] } } }, required: ['oceny', 'stare', 'usterki'] }
const groups = [
  { k: 'A1', p: `GRUPA: w ${FA} pliki bee-*, bk-*, dipl-*, druzyna-*, ekw-*.` },
  { k: 'A2', p: `GRUPA: w ${FA} pliki kampania-*, menu-*, okienko-*, mcm-*.` },
  { k: 'A3', p: `GRUPA: w ${FA} pliki gora623p*, karta5-*, osada-*, port-*, rot-*.` },
  { k: 'C1', p: `GRUPA: w ${FC} pliki ekran624-postac*, ekran624-ekwipunek*, ekran624-druzyna*, ekran624-zadania*, ekran624-port*.` },
  { k: 'C2', p: `GRUPA: w ${FC} pliki ekran624-encyklopedia*, ekran624-rod*, ekran624-krolestwo*, ekran624-kuznia*.` },
  { k: 'C3', p: `GRUPA: w ${FC} pliki karta5-*, gora623p*, menu62*, dymek*, dziennik*, pasek623-*.` },
  { k: 'B', p: `GRUPA: wszystkie pliki w ${FB}. Sprawdz tez ${LOGS} (linie RAPORT618/299, POMINIETE) czego brakuje.` },
]
phase('Krytyka')
const kr = await parallel(groups.map(g => () => agent(kctx + '\n\n' + g.p, { label: 'kryt:' + g.k, phase: 'Krytyka', schema: KS })))
const krOk = kr.filter(Boolean)
log('krytykow ' + krOk.length + '/' + groups.length)
phase('Synteza')
const PS = { type: 'object', properties: {
  srednia: { type: 'number' }, widokow: { type: 'number' }, ponizej9: { type: 'number' },
  paczki: { type: 'array', items: { type: 'object', properties: {
    k: { type: 'string', description: 'krotka nazwa a-z0-9, np. glob-przyciski' },
    zakres_plikow: { type: 'string', description: 'pliki/katalogi, ktore paczka moze zmieniac - rozlaczne z innymi paczkami' },
    zadanie: { type: 'string', description: 'pelny opis usterek do naprawy (id z kryt-r5.md), widoki, jak naprawic, kryterium gotowe' },
    zysk: { type: 'number', description: 'szacowany wzrost sumy ocen' } }, required: ['k', 'zakres_plikow', 'zadanie', 'zysk'] } } }, required: ['srednia', 'widokow', 'ponizej9', 'paczki'] }
const syn = await agent(kctx + '\n\nWyniki krytykow (JSON):\n' + JSON.stringify(krOk) + `\n\n1) Zapisz synteze do ${B}/kryt-r5.md: tabela ocen wszystkich widokow (widok, ocena r5, ocena r4 z kryt-r4.md jesli jest), srednia na grupe i ogolna; stan starych usterek; nowe usterki bez duplikatow z id (R5-1, R5-2...), waga, obszar, jak naprawic; lista widokow juz >= 9.
2) Podziel WSZYSTKIE usterki (krytyczne, duze, srednie; male tez jesli tanie) na 8-10 WASKICH paczek pracy dla rundy 6 - kazda paczka to jeden zespol, max ok. 8 usterek, ZAKRESY PLIKOW ROZLACZNE (zeby rownolegle galezie sie nie gryzly; zbadaj kod w ${S}/b299-razem/Armoury/src i tools/stylB, by przypisac pliki trafnie; CHANGELOG.md wspolny - dopuszczalny). Typowe obszary: warstwa globalna (podziel np. przyciski/tytuly vs listy/suwaki/pola vs HUD misji), ekrany 624 (podziel wedlug ekranow - pliki ScreenSkin624.<Ekran>.cs), postac, karty/gora/pasek, nowe skorki (BK, menu glowne, rozmowa, barter, Diplomacy), grafika tools/stylB, autotest StewardReport618 (w tym czyszczenie komunikatow gry i logow modow przed zdjeciem, zamykanie powiadomien). Zwroc JSON.`, { label: 'synteza', phase: 'Synteza', schema: PS })
return syn