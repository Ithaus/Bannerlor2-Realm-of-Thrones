using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 593 BEZ KARY SNU W UCIECZCE (decyzja B Jeffa 16.11, "A i B zapisz, zrobie to na drugim koncie"; regula 25.10 "AI walczy o zycie - jak zywy czlowiek
    /// robi wszystko, by przetrwac"). Klucz NoSleepPenaltyWhenFleeing (true).
    /// Przyczyna (audyt wf_826d0f68, punkt D; log Jeffa 16.11 linia 35410): kara predkosci za dlug snu (SpeedCore, SpdPenalty -25/-40/-90%) dzialala
    /// takze na lorda AI, ktory ucieka przed silniejszym - Charlotte Darry uciekala zmeczona (np. 2.46 -> 1.85) i gracz ja dogonil.
    /// Zmiana: partia lorda AI (nie gracz - gracz sam wybiera, dalej ma kare; nie czlonek doczepiony do armii - jedzie z wodzem), ktora UCIEKA w rozumieniu gry
    /// (MobileParty.IsFleeing: ShortTermBehavior albo DefaultBehavior FleeToPoint / FleeToGate / FleeToParty - takze ucieczki ustawione przez 590/591/592,
    /// bo te podaja grze FleeToPoint), nie dostaje kary PREDKOSCI za dlug snu ("adrenalina"). Dlug snu zostaje w ksiedze i liczy sie dalej (ucieczka noca
    /// to dalej noc bez snu), morale i musztra bez zmian. Adrenalina trzyma jeszcze AdrenalineHoldH h po koncu ucieczki - bez tego wahadlo: gra liczy promien
    /// zagrozenia z predkosci partii (DefaultMobilePartyAIModel :557 - wolniejszy od wroga widzi go z dalszej odleglosci), wiec szybsza w ucieczce partia
    /// mogla po chwili przestac uciekac, zwolnic od kary i znow zaczac uciekac.
    /// Watki: predkosc liczona rownolegle (CampaignTickCacheDataStore -> TWParallel) - SpeedCore czyta tylko zbior _fleeFree, podmieniany w calosci w watku glownym
    /// (klatka OnTickCore, tylko gdy czas gry plynie i tylko dla dluznikow z _aiPenalty). Pamiec predkosci gry (MobileParty._lastCalculatedSpeed) odswieza sie
    /// przez UpdateVersionNo (VersionNo wchodzi do GetVersionNoForBaseSpeedCalculation) - Touch przy kazdej zmianie zbioru.
    /// Rozpiska: ExplainedNumber.Add pomija wpisy 0, wiec bez linii w tooltipie (partia AI - tooltip predkosci widzi tylko gracz dla siebie).
    /// </summary>
    internal static partial class NightRest
    {
        private const double AdrenalineHoldH = 1.0;
        // migawka dla watkow predkosci: nigdy nie zmieniana po publikacji (wzor _aiPenalty)
        private static volatile HashSet<MobileParty> _fleeFree = new HashSet<MobileParty>();
        // tylko watek glowny: koniec adrenaliny (godzina gry) dla partii, ktora uciekala
        private static readonly Dictionary<MobileParty, double> _fleeUntil = new Dictionary<MobileParty, double>();
        private static readonly List<MobileParty> _fleeScratch = new List<MobileParty>();
        private static double _fleeLastH = -1.0;
        // licznik doby (watek glowny): ile razy kara zdjeta (nowe wejscie do zbioru), ile roznych partii, przyklady, wyjatki per partia
        private static int _ffOn, _ffStumbles;
        private static readonly HashSet<MobileParty> _ffParties = new HashSet<MobileParty>();
        private static readonly List<string> _ffExamples = new List<string>();

        /// <summary>593: SpeedCore (dowolny watek) - partia AI z dlugiem snu uciekajaca teraz (albo w adrenalinie po ucieczce) - bez kary predkosci.</summary>
        private static bool FleeFree(MobileParty mp)
        {
            var ff = _fleeFree;
            return ff.Count > 0 && ff.Contains(mp);
        }

        /// <summary>593: klatka (watek glowny, OnTickCore) - przeglad dluznikow AI, podmiana zbioru tylko przy zmianie (bez alokacji w zwyklej klatce).</summary>
        private static void FleeFreeFrame(Settings s)
        {
            if (Campaign.Current == null) return;
            bool on = s.NoSleepPenaltyWhenFleeing && s.NightRestEnabled;
            if (!on)
            {
                if (_fleeFree.Count > 0 || _fleeUntil.Count > 0) FleeFreeClear();
                return;
            }
            double now = CampaignTime.Now.ToHours;
            if (now == _fleeLastH) return;   // pauza - czas stoi, zachowania sie nie zmieniaja
            _fleeLastH = now;
            var pen = _aiPenalty;
            var cur = _fleeFree;
            if (pen.Count == 0 && cur.Count == 0 && _fleeUntil.Count == 0) return;

            _fleeScratch.Clear();
            foreach (var kv in pen)
            {
                var mp = kv.Key;
                try
                {
                    if (mp == null || kv.Value < 1 || mp == MobileParty.MainParty || !mp.IsActive) continue;
                    if (mp.AttachedTo != null || mp.CurrentSettlement != null) continue;   // doczepiony jedzie z wodzem; w osadzie nie maszeruje
                    if (mp.IsFleeing()) _fleeUntil[mp] = now + AdrenalineHoldH;
                    double until;
                    if (_fleeUntil.TryGetValue(mp, out until) && now < until) _fleeScratch.Add(mp);
                }
                catch (Exception e) { _ffStumbles++; if (_ffStumbles <= 3) Log.Error("NoSleepPenaltyWhenFleeing: partia " + FfName(mp), e); }
            }
            // sprzatanie pamieci adrenaliny: wygasle albo partia bez dlugu / zniszczona
            if (_fleeUntil.Count > 0)
            {
                List<MobileParty> drop = null;
                foreach (var kv in _fleeUntil)
                    if (kv.Value <= now || kv.Key == null || !kv.Key.IsActive || !pen.ContainsKey(kv.Key)) (drop ?? (drop = new List<MobileParty>())).Add(kv.Key);
                if (drop != null) foreach (var mp in drop) _fleeUntil.Remove(mp);
            }

            bool same = _fleeScratch.Count == cur.Count;
            if (same) foreach (var mp in _fleeScratch) if (!cur.Contains(mp)) { same = false; break; }
            if (same) return;

            var neu = new HashSet<MobileParty>(_fleeScratch);
            _fleeFree = neu;
            foreach (var mp in neu)
                if (!cur.Contains(mp))
                {
                    _ffOn++;
                    Touch(mp);   // przed odczytem predkosci do przykladu - pamiec predkosci gry odswiezona
                    if (_ffParties.Add(mp) && _ffExamples.Count < 4)
                    {
                        int d; pen.TryGetValue(mp, out d);
                        _ffExamples.Add(FfName(mp) + " (dlug " + d + ", predkosc bez kary " + mp.Speed.ToString("0.00", CultureInfo.InvariantCulture) + ")");
                    }
                }
            foreach (var mp in cur) if (!neu.Contains(mp)) Touch(mp);
        }

        private static void FleeFreeClear()
        {
            var cur = _fleeFree;
            _fleeFree = new HashSet<MobileParty>();
            _fleeUntil.Clear();
            foreach (var mp in cur) Touch(mp);
        }

        private static string FfName(MobileParty mp)
        {
            try { return mp != null && mp.Name != null ? mp.Name.ToString() : "?"; } catch { return "?"; }
        }

        /// <summary>593: linia doby (o swicie, z LogDawn) - ile razy kara predkosci zdjeta w ucieczce.</summary>
        private static void FleeFreeLogDay(Settings s)
        {
            try
            {
                var sb = new StringBuilder(256);
                sb.Append("NocnyMarsz (593): doba | klucz NoSleepPenaltyWhenFleeing ").Append(s != null && s.NoSleepPenaltyWhenFleeing ? "TAK" : "NIE")
                  .Append(" | kara predkosci za dlug snu zdjeta w ucieczce: ").Append(_ffOn).Append(" razy, partii ").Append(_ffParties.Count)
                  .Append(" (adrenalina ").Append(AdrenalineHoldH.ToString("0.0", CultureInfo.InvariantCulture)).Append(" h po ucieczce); teraz bez kary ").Append(_fleeFree.Count);
                if (_ffExamples.Count > 0) sb.Append(" | przyklady: ").Append(string.Join("; ", _ffExamples));
                if (_ffStumbles > 0) sb.Append(" | potkniecia ").Append(_ffStumbles);
                sb.Append('.');
                Log.Info(sb.ToString());
            }
            catch (Exception e) { Log.Error("NocnyMarsz.FleeFreeLogDay", e); }
            _ffOn = 0; _ffStumbles = 0; _ffParties.Clear(); _ffExamples.Clear();
        }

        /// <summary>593: wyczyszczenie przy nowej / wczytanej kampanii (ResetAi).</summary>
        private static void FleeFreeReset()
        {
            _fleeFree = new HashSet<MobileParty>();
            _fleeUntil.Clear(); _fleeScratch.Clear(); _fleeLastH = -1.0;
            _ffOn = 0; _ffStumbles = 0; _ffParties.Clear(); _ffExamples.Clear();
        }
    }
}
