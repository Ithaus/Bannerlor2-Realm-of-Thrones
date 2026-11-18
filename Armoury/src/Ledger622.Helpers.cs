using System;
using System.Collections.Generic;
using System.Text;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace Armoury
{
    /// <summary>622d: odczyty dla kart karczm, wiosek i ksiegi wsi (ShopCards622.Ledger622) - tylko odczyt, bez stanu.</summary>
    internal static partial class SideVillageVisit
    {
        /// <summary>Wioska poboczna otwartego menu arm_sidevil (tytul karty).</summary>
        internal static string CurrentUid622 { get { return _uid; } }
    }

    internal static partial class DailyLife
    {
        /// <summary>Zakladka "After the raid" ksiegi wsi: slad wojny (Dostatek przed i po, uchodzcy - WarViewText) i kto awansowal / spadl (MobilityText). null - nic.</summary>
        internal static string RaidText622(Settlement st)
        {
            Rec r;
            if (st == null || !ViewReady || !_byS.TryGetValue(st, out r) || r == null) return null;
            var sb = new StringBuilder(400);
            string wt = WarViewText(r);
            if (wt != null) sb.Append(wt.StartsWith("War: ", StringComparison.Ordinal) ? wt.Substring(5) : wt);
            string mt = MobilityText(r);
            if (mt != null) { if (sb.Length > 0) sb.Append("\n\n"); sb.Append(mt); }
            return sb.Length > 0 ? sb.ToString() : null;
        }
    }

    internal static partial class Rumours
    {
        /// <summary>Zdjecie autotestu (622d): strony plotek przy graczu - ta sama proba co linia doby (Build "proba", Paginate), bez lektora, bez HideoutSight.Heard.</summary>
        internal static List<string> PhotoPages622()
        {
            if (!On) return null;
            var mp = MobileParty.MainParty;
            if (mp == null) return null;
            var items = Build(mp.GetPosition2D, "proba");
            var lines = new List<int>();
            return Paginate("By the hearth, drovers, pilgrims and pedlars trade the news of the road:", items, lines);
        }
    }
}
