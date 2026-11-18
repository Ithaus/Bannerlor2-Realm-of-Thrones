using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem.Party;

namespace Armoury
{
    /// <summary>
    /// 622a - autotest zdjec wspolnego okienka na karcie (Card5Ask, etapy 70-79 StewardReport618): dawne okienka przegladu armii z prawdziwymi danymi biezacej
    /// gry - lista "Review the army" (OpenMainOld, wybor jednego) i strona tekstu "Your men" (ShowPages - dwa przyciski). Ta sama funkcja co okno gracza;
    /// karta zdjecia ma przyciski bez akcji (Card5Ask.PhotoNext), a wiersze listy liczone tylko do odczytu (bez linii raportu, bez licznikow sesji).
    /// </summary>
    internal static partial class ArmyReview
    {
        /// <summary>which: "lista" (Review the army) albo "strona" (Your men). null - karta czeka w kolejce Card5Ask; inaczej powod.</summary>
        internal static string PhotoAsk622(string which)
        {
            try
            {
                string why;
                if (!Can(out why)) return why;
                Card5Ask.PhotoNext(which == "lista" ? "lista-jeden" : "strona");
                try
                {
                    if (which == "lista") OpenMainOld(false);
                    else
                    {
                        var mp = MobileParty.MainParty;
                        var fit = new int[5];
                        var wnd = new int[5];
                        CountMen(mp, fit, wnd);
                        var pairs = SaddleLaw.Pairs(mp);
                        KitPreview.Result next = null;
                        try { next = KitPreview.Get(false); } catch (Exception e) { Stumble("Ask622.KitPreview", e); }
                        List<string> pages = Paginate(MenText(mp, fit, wnd, pairs, next));
                        if (pages == null || pages.Count == 0) return "strona Your men pusta";   // ShowPages bez stron wraca do przegladu - nie w zdjeciu
                        ShowPages("Your men", pages, 0);
                    }
                }
                finally { Card5Ask.PhotoNextClear(); }
                return Card5Ask.PhotoPending ? null : "karta nie w kolejce (szczegoly wyzej w logu)";
            }
            catch (Exception e) { Stumble("PhotoAsk622", e); Card5Ask.PhotoNextClear(); return "wyjatek " + e.GetType().Name; }
        }
    }
}
