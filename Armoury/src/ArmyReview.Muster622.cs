using System;

namespace Armoury
{
    /// <summary>622g: przejscia miedzy karta przegladu armii 619 a karta zbiorki armii (ArmyMuster622). Przycisk "Army muster" na zakladce Men tylko przy kluczu
    /// ArmyMuster622 TAK (przy NIE przyciski zakladki dokladnie jak w 619d); "Back" karty zbiorki wraca tu ta sama droga co opcja menu (OpenSafe).</summary>
    internal static partial class ArmyReview
    {
        internal static void OpenFromMuster622()
        {
            if (BarBlocked619() != null) return;
            OpenSafe();
        }

        private static void MusterButton622(Card5VM vm)
        {
            try
            {
                if (!ArmyMuster622.On) return;
                string why = ArmyMuster622.Blocked();
                vm.AddButton(new Card5ButtonVM("Army muster", delegate { ArmyMuster622.Request("przeglad"); }, true,
                                               "Every party of the army you march with: men, wounded, food, horses and harness, and the army's cohesion. Back returns here.",
                                               why == null, why));
            }
            catch (Exception e) { Stumble("Muster622", e); }
        }
    }
}
