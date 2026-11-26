using System;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 624 - zdjecia ekranu ZADAN (szkielet w StewardReport618.Scr624.cs, etapy 210-216): otwarcie i zamkniecie bazy (QuestsState), zdjecie
    /// w stylu i -off robi baza. Dodatkowe: -stare - pierwsze zadanie z listy Old Quests wybrane przez VM (QuestItemVM.ExecuteSelection - to samo, co klik
    /// wiersza): wiersz wybrany (row_sel), stare teksty #6B5640, etapy starego zadania w kolumnie. Bez starych zadan - drugie aktywne; bez obu - bez zdjecia.
    /// </summary>
    internal static partial class StewardReport618
    {
        static partial void ScrExtraQuests624(int step, ref string shot, ref float wait)
        {
            if (step != 0) return;   // jedno dodatkowe zdjecie - shot null konczy
            var vm = ScreenSkin624.QuestsVm624(ScreenManager.TopScreen);
            if (vm == null) { Log.Info(P + "ekran zadania (624): brak QuestsVM na ekranie - bez zdjecia -stare."); return; }
            try
            {
                // 299r4 (R3-83 "zadania-stare = duplikat"): zadanie INNE niz wybrane na zdjeciu bazy (stare, potem inne aktywne), wybor sprawdzony
                // (SelectedQuest po ExecuteSelection) - bez zmiany wyboru bez zdjecia
                var old = vm.OldQuestsList;
                var act = vm.ActiveQuestsList;
                var sel = vm.SelectedQuest;
                TaleWorlds.CampaignSystem.ViewModelCollection.Quests.QuestItemVM pick = null;
                if (old != null) foreach (var q in old) if (q != null && !ReferenceEquals(q, sel)) { pick = q; break; }
                if (pick == null && act != null) foreach (var q in act) if (q != null && !ReferenceEquals(q, sel)) { pick = q; break; }
                if (pick == null) { Log.Info(P + "ekran zadania (624): brak innego zadania niz wybrane - bez zdjecia -stare."); return; }
                pick.ExecuteSelection();
                if (!ReferenceEquals(vm.SelectedQuest, pick)) { Log.Info(P + "ekran zadania (624): wybor innego zadania bez skutku (SelectedQuest bez zmiany) - bez zdjecia -stare."); return; }
                Log.Info(P + "ekran zadania (624): -stare - wybrane zadanie '" + (pick.Name ?? "?") + "' (" + (old != null && old.Contains(pick) ? "stare" : "aktywne") + "), na zdjeciu bazy '" + (sel != null ? sel.Name : "-") + "'.");
            }
            catch (Exception e) { Log.Info(P + "ekran zadania (624): wybor zadania nieudany (" + e.GetType().Name + ") - bez zdjecia -stare."); return; }
            shot = "stare";
            wait = 1.2f;
        }
    }
}
