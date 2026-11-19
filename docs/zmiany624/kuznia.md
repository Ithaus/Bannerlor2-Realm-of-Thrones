# 624k - kuznia (noc/624-forge)

Pliki ekranu: `Armoury/src/ScreenSkin624.Forge.cs`, `Armoury/src/StewardReport618.Scr624Forge.cs`. Grafika: tylko wspolna `Ekrany624/1_parchment` (bez podfolderu ekranu). Opis zmian: CHANGELOG `### 624k`.

## DO BAZY

1. **Okno wyniku CraftPopup poza ekranem kuzni** (Armoury `CraftPopup.cs`, wlasna warstwa z prefabem NewCraftedWeaponPopup na ekranie mapy) nie jest objete stylem: `ScreenSkin624.Detect` zna tylko `GauntletCraftingScreen`. Propozycja: w bazie drugi znacznik dla Scr624.Forge - warstwa CraftPopup (CraftPopup moglby wystawic `internal static GauntletLayer Layer`), wtedy `FgResult` z pliku kuzni zadziala bez zmian (szuka po Id `PopupParent`, `FinalActionButtonWidget`, typie `ItemTableauWidget`).
2. **Petla zdjec 624 a ForgeBillTest:** gdy test ForgeBillTest ma otwarty ekran kucia, etap 210 bazy widzi stan inny niz mapa i robi PopState (do 4 razy) - zamknie ekran testu bez ExecuteCancel. Do sprawdzenia, czy oba biegi moga sie nalozyc w czasie (ForgeBillTest startuje 30 s po rachunkach).
3. `FindBySprite` bazy pomija BrushWidget (ImageWidget z atrybutem Sprite w oknach ROT) - plik kuzni ma wlasny `FgFindSprite`.
