# 624 - ekran zadan (noc/624-quests)

Opis zmian: CHANGELOG.md ### 624q.

## DO BAZY

- Tlo karty, gdy rodzicem panelu jest ListPanel (lewa karta LeftListParent i prawa kolumna zadan): InsertBg i InsertBgSibling odmawiaja. Lokalnie w ScreenSkin624.Quests.cs: tlo jako dziecko korzenia ekranu (InsertBg w QuestsScreenWidget), co klatke prostokat celu z GlobalPosition/Size (Pin), dol przyciety do linii. Ten sam problem maja pewnie inne ekrany - warto przeniesc Pin do Scr624Ctx (np. InsertBgPinned(host, key, art, target, pady, przyciecie do linii) z obsluga w Frame).
- BrushListPanel (Frame1Brush lewej karty) nie jest BrushWidget - Own nie dziala. Lokalnie: PutMember(panel, "_clonedBrush", klon) + OnBrushChanged; po przywroceniu bazy OnBrushChanged w ForgetQuests624. Do bazy: Own(BrushListPanel) z OnBrushChanged takze przy RestoreAll.
