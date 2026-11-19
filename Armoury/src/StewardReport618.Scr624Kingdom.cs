using System;
using System.Reflection;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;

namespace Armoury
{
    /// <summary>
    /// 624k - zdjecia autotestu ekranu krolestwa (etapy 210-216 bazy, StewardReport618.Scr624.cs). Otwarcie i zamkniecie - baza (KingdomState, tylko gdy
    /// gracz ma krolestwo, inaczej POMINIETE). Dodatkowe zdjecia: kazda zakladka klikiem w jej przycisk (ButtonWidget.HandleClick odbiciem - ta sama droga
    /// co klik gracza, takze dla wstawek BK i bez znajomosci ich VM): raport618-ekran624-krolestwo-klany, -lenna, -polityka, -armie, -dyplomacja, -bk.
    /// Factions (Diplomacy) otwiera osobne okno - bez zdjecia. Brak przycisku (np. bez BK) - zakladka pominieta, log raz.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static readonly string[] KdShotIds = { "ClanTabButton", "FiefsTabButton", "PoliciesTabButton", "ArmiesTabButton", "DiplomacyTabButton", "BannerKingsButton" };
        private static readonly string[] KdShotNames = { "klany", "lenna", "polityka", "armie", "dyplomacja", "bk" };
        private static int _kdShotNext;
        private static MethodInfo _kdClick;
        private static bool _kdClickTried;

        static partial void ScrExtraKingdom624(int step, ref string shot, ref float wait)
        {
            if (step == 0) _kdShotNext = 0;
            var c = ScreenSkin624.Ctx(Scr624.Kingdom);
            var root = c != null ? c.Root : null;
            if (root == null) return;
            for (; _kdShotNext < KdShotIds.Length; _kdShotNext++)
            {
                var w = root.FindChild(KdShotIds[_kdShotNext], true);
                var b = w as ButtonWidget;
                if (b == null && w != null)
                    for (int i = 0; i < w.ChildCount && b == null; i++) b = w.GetChild(i) as ButtonWidget;
                if (b == null || !b.IsVisible || !b.IsEnabled)
                {
                    Log.Info(P + "krolestwo (624): zakladka " + KdShotNames[_kdShotNext] + " - brak przycisku " + KdShotIds[_kdShotNext] + " albo nieaktywny, bez zdjecia.");
                    continue;
                }
                if (!KdClick(b)) return;
                shot = KdShotNames[_kdShotNext];
                wait = 1.5f;
                _kdShotNext++;
                return;
            }
        }

        private static bool KdClick(ButtonWidget b)
        {
            if (!_kdClickTried)
            {
                _kdClickTried = true;
                _kdClick = typeof(ButtonWidget).GetMethod("HandleClick", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (_kdClick == null) Log.Info(P + "krolestwo (624): ButtonWidget.HandleClick nie istnieje - bez zdjec zakladek.");
            }
            if (_kdClick == null) return false;
            try { _kdClick.Invoke(b, null); return true; }
            catch (Exception e) { Log.Info(P + "krolestwo (624): klik zakladki nieudany - " + (e.InnerException ?? e).GetType().Name + "."); return false; }
        }
    }
}
