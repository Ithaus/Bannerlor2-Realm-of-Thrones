using System;

namespace Armoury
{
    /// <summary>
    /// 622g - okno lupu a RAPORT BITWY (BattleReport622): raport bitwy idzie PRZED raportem lupu, ta sama bramka (Gate) i ten sam 1 s spokoju (Step622);
    /// przycisk "Loot" raportu bitwy otwiera karte/okno lupu od razu (LootNow622 - ta sama droga Show co po 1 s, te same SkipWhy i progi). Zamkniecie raportu
    /// bez "Loot" - okno lupu pokazuje sie samo jak dotad (Step). Klucz BattleReport622 NIE: Step622 nic nie robi - okno lupu dokladnie jak przed 622g.
    /// </summary>
    internal static partial class SpoilsWindow
    {
        /// <summary>Z Step (4 razy na sekunde): true - raport bitwy czeka albo wlasnie sie otworzyl (raport lupu czeka na nastepny krok).</summary>
        private static bool Step622(TaleWorlds.CampaignSystem.Campaign c, long t)
        {
            bool waiting;
            try { waiting = BattleReport622.StepWaiting(); }
            catch (Exception e) { Stumble("Step622", e); return false; }
            if (!waiting) return false;
            string why = Gate(c);
            if (why != null) { _okSince = 0; return true; }
            if (_okSince == 0) { _okSince = t; return true; }
            if ((t - _okSince) / (double)System.Diagnostics.Stopwatch.Frequency < StableSec) return true;
            _okSince = 0;
            try { BattleReport622.ShowNow(Autotest()); }
            catch (Exception e) { Stumble("Step622.Show", e); }
            return true;
        }

        /// <summary>Powod, czemu "Loot" raportu bitwy jest wylaczony (po angielsku, dla gracza); null - raport lupu czeka i pokaze sie.</summary>
        internal static string LootWhy622()
        {
            try
            {
                if (_layer != null || _cardOpen || _spec != null) return "The account of the spoils is already open.";
                var r = SpoilsReport.NextReady();
                if (r == null) return "No account of spoils waits for this battle: nothing was taken, the spoils are still being gathered, or the account is switched off.";
                if (SkipWhy(r) != null) return "The spoils of this battle are too small to show, or the account of the spoils is switched off in the mod settings.";
                return null;
            }
            catch (Exception e) { Stumble("LootWhy622", e); return "Not now."; }
        }

        /// <summary>"Loot" (po zamknieciu karty raportu): raport lupu od razu - ta sama droga Show co po bramce. Nie da sie - nic (okno lupu przyjdzie samo).</summary>
        internal static void LootNow622()
        {
            try
            {
                if (LootWhy622() != null) return;
                var r = SpoilsReport.NextReady();
                if (r == null) return;
                if (!ReferenceEquals(r, _rep)) { _rep = r; _blocks.Clear(); TakeWhy(r); }
                _okSince = 0;
                Log.Info(BattleReport622.P + "przycisk Loot - raport lupu " + r.Id + " od razu.");
                Show(r);
            }
            catch (Exception e) { Stumble("LootNow622", e); }
        }
    }
}
