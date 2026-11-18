using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;

namespace Armoury
{
    /// <summary>622h: odczyty dla ksiegi rodu i ksiegi floty (tylko odczyt, bez zmian logiki).</summary>
    internal static partial class CaravanSettle
    {
        /// <summary>Podglad modelu finansow do karty ksiegi rodu (622h): liczniki podgladu 305a ('podpowiedz zlota') przywrocone po wywolaniu - jak sonda 306b,
        /// karta nie liczy sie jak najechanie na zloto.</summary>
        internal static T Quiet622<T>(Func<T> f)
        {
            int sv, ss, sn, sd; long sw; float sm;
            lock (_lk) { sv = _pViewN; ss = _pSplitN; sn = _pNoLineN; sd = _pDiffN; sw = _pViewWage; sm = _pDiffMax; }
            try { return f(); }
            finally { lock (_lk) { _pViewN = sv; _pSplitN = ss; _pNoLineN = sn; _pDiffN = sd; _pViewWage = sw; _pDiffMax = sm; } }
        }
    }

    internal static partial class ShipMarket606
    {
        /// <summary>622h: utrzymanie statku na dobe wedlug (4) - 5% wartosci kadluba na rok (Zelazni x0.5); 0 przy kluczu ShipUpkeep NIE. Tylko odczyt.</summary>
        internal static double UpkeepDay622(MobileParty mp, Ship sh)
        {
            if (!UpkeepOn || sh == null || sh.ShipHull == null) return 0;
            double due = sh.ShipHull.Value * UpkeepPerYear / DaysInYear;
            var clan = mp != null ? mp.ActualClan : null;
            if (IronOn && clan != null && IsIron(clan.Kingdom)) due *= IronUpkeep;
            return due;
        }

        internal static int DaysInYear622 { get { return DaysInYear; } }
    }

    internal static partial class ShipSpeed605
    {
        /// <summary>622h: premia kadluba 605 z tabeli (0 - brak w tabeli albo klucz NIE).</summary>
        internal static float HullBonus622(Ship sh) { return On(Settings.Current) ? HullBonus(sh) : 0f; }
        internal static int FleetCount622(MobileParty mp) { try { return mp != null ? FleetCount(mp) : 0; } catch { return 0; } }
        /// <summary>Recenzja 622: mnoznik kary za wielkosc floty z perkow (Shore, Fleet Commander) - ten sam co FleetPostfix.</summary>
        internal static float PerkMul622(MobileParty mp) { try { return mp != null ? PerkMul(mp) : 1f; } catch { return 1f; } }
    }
}
