# 624k - ekran krolestwa: notatki dla scalenia i bazy

Pliki ekranu: `Armoury/src/ScreenSkin624.Kingdom.cs`, `Armoury/src/StewardReport618.Scr624Kingdom.cs`. Opis zmian: CHANGELOG `### 624k`.

## DO BAZY (lokalne odpowiedniki w pliku ekranu, do ewentualnego przeniesienia do Kit)

1. **Ramka `BrushListPanel` (Frame1Brush list).** `BrushListPanel` nie jest `BrushWidget`, wiec `Scr624Ctx.Own` jej nie obejmuje (rod, druzyna, zadania maja te same ramki). Lokalnie: `KdHideFrame` - wlasny klon w `BrushListPanel._clonedBrush` + `OnBrushChanged()`, zapis w `_kdBlp`, przywracanie w `ForgetKingdom624` (wolane z `RestoreAll` i `Forget`). Propozycja: `Scr624Ctx.OwnList(BrushListPanel)` z zapisem w `_swapped`-podobnej mapie i przywracaniem w `RestoreAll`.
2. **Plakietka pedzla `KdPlate`** (warstwa Default z obrazkiem wedlug stanu, pozostale warstwy ukryte, modyfikatory koloru gry i nakladka wyzerowane). `StyleStates` z Kit nie odkrywa warstwy ukrytej (`IsHidden`) ani nie zeruje `AlphaFactor`/`ColorFactor`/`ValueFactor` stylow gry - przy pedzlach typu `Header.Tab.*`, `Popup.Delete.Button`, `Standard.DialogCloseButtons.DoneButton` obrazek by nie byl widoczny w czesci stanow. Propozycja: przeniesc do Kit jako `Plate(...)`.
3. **Done w pieczeci zielonej** - zrobione lokalnie w krolestwie; dla spojnosci wszystkich ekranow lepiej w `ApplyRoomBase`/wspolnym przegladzie bazy (Cancel - `btn_wax_red`, Reset - `seal_round`).
4. **Znacznik krolestwa** (`KingdomNamePanel`) siedzi w TopPanel - zmiana zakladki go nie przebudowuje; bez uwag.
5. **Recenzja:** ROT Storyline Wars to wstawka Append za `KingdomNamePanel` (rodzenstwo w TopPanel); obce przyciski szukane w calym TopPanel. Plakietki woskowe (Done, Leave Kingdom) w stanie Disabled - szary wosk (`KdGreyDisabled`), bo napisy gry na nich sa jasne - do rozwazenia w bazie przy przenoszeniu Done.
