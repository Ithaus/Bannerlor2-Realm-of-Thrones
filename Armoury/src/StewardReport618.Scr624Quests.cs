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
                var old = vm.OldQuestsList;
                var act = vm.ActiveQuestsList;
                if (old != null && old.Count > 0 && old[0] != null) old[0].ExecuteSelection();
                else if (act != null && act.Count > 1 && act[1] != null) act[1].ExecuteSelection();
                else { Log.Info(P + "ekran zadania (624): brak starych i drugiego aktywnego zadania - bez zdjecia -stare."); return; }
            }
            catch (Exception e) { Log.Info(P + "ekran zadania (624): wybor zadania nieudany (" + e.GetType().Name + ") - bez zdjecia -stare."); return; }
            shot = "stare";
            wait = 1.2f;
        }
    }
}
