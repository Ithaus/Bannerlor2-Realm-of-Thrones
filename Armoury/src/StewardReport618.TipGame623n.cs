using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 623n - zdjecia dymkow gry na pergaminie pod ta sama flaga co 618/619/622/623 (CrashScribe\armoury-raport618.flag), etapy 170-174, zaraz po zdjeciach
    /// dziennika 623i (ta sama czysta mapa). Dymki pokazywane programowo prawdziwa droga gry (InformationManager.ShowTooltip - ta sama, ktora wola pasek mapy):
    /// morale druzyny z paska (bogaty dymek wlasciwosci, PropertyBasedTooltip), zloto z paska (dymek rozliczenia, RundownTooltip - CampaignUIHelper.GetDenarTooltip)
    /// i zwykla podpowiedz (MBInformationManager.ShowHint). Po 1,5 s zdjecie raport618-dymek623n-wlasciwosci / -zloto / -podpowiedz, potem dymek zgaszony.
    /// 299r4 (R3-80): morale i zloto przez najechanie kursorem na pozycje paska mapy (HoverInfoBar299), zdjecie po 500 ms pelnej alfy (TipWait299).
    /// Dymek stoi przy myszce (tam, gdzie akurat jest). Klucz ParchmentTooltip623 NIE albo latka niewpieta - zdjecia i tak (czarne dymki gry - widac zapas) z linia.
    /// Na koniec dalej okno 618 jak po 623i.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static readonly string[] TipGameNames623n = { "wlasciwosci", "zloto", "podpowiedz" };
        private static int _tipGameIdx623n;

        private static readonly TipWait299 _tipWait623n = new TipWait299();
        private static bool _tipHover623n;

        /// <summary>299r4 (R3-80): start dymka i - najpierw prawdziwe najechanie kursorem na pozycje paska mapy (morale, zloto - gra sama pokazuje
        /// i trzyma dymek), bez niej pokazanie programowe; czekanie na pelna alfe od 500 ms robi TipWait299.</summary>
        private static void TipGameBegin623n(int i)
        {
            _tipWait623n.Reset();
            _tipHover623n = i < 2 && HoverInfoBar299(i == 0 ? "morale" : "gold");
            if (!_tipHover623n) TipGameShow623n(i);
            Log.Info(P + "dymek gry 623n (" + TipGameNames623n[i] + "): " + (_tipHover623n ? "kursor na pozycji paska mapy (najechanie jak gracz)" : "pokazanie programowe") + ".");
        }

        private static void TipGameShotStep623n()
        {
            try
            {
                switch (_shotStage)
                {
                    case 170:
                        _tipGameIdx623n = 0;
                        Log.Info(P + "zdjecia dymkow gry 623n: klucz ParchmentTooltip623 " + (Settings.Current != null && Settings.Current.ParchmentTooltip623 ? "TAK" : "NIE (czarne dymki gry)")
                                 + ", latka " + ParchGameTip623.StatusText + ".");
                        ClearMsgs299();
                        TipGameBegin623n(0);
                        _shotStage = 171; _shotAt = _shotClock + 0.3f;
                        return;
                    case 171:
                        {
                            // 299r4 (R3-80: dymek623n-podpowiedz / -zloto bez dymka albo w klatce animacji): zdjecie dopiero, gdy dymek stoi w pelnej alfie
                            // od 500 ms; dymek, ktory zgasl - pokazany ponownie (bez restartu animacji stojacego); 6 s bez tego - POMINIETE (bez zdjecia samej mapy)
                            int i = _tipGameIdx623n;
                            int st = _tipWait623n.Step(() => { if (_tipHover623n && HoverInfoBar299(i == 0 ? "morale" : "gold")) return; TipGameShow623n(i); });
                            if (st == 0) { _shotAt = _shotClock + 0.1f; return; }
                            string nm = "dymek623n-" + TipGameNames623n[i];
                            if (st < 0) SkipK299(nm, _tipWait623n.Note + " - bez zdjecia samej mapy");
                            else Log.Info(P + "zdjecie dymka gry 623n (" + TipGameNames623n[i] + ", " + _tipWait623n.Note + "): " + Shot(nm) + ".");
                        }
                        MBInformationManager.HideInformations();
                        try { InformationManager.HideTooltip(); } catch { }
                        MouseSpot299(0);
                        _tipGameIdx623n++;
                        if (_tipGameIdx623n < TipGameNames623n.Length)
                        {
                            _shotStage = 172; _shotAt = _shotClock + 0.6f;   // poprzedni dymek zgasl - dopiero nastepny
                            return;
                        }
                        _shotStage = 174; _shotAt = _shotClock + 0.2f;
                        return;
                    case 172:
                        TipGameBegin623n(_tipGameIdx623n);
                        _shotStage = 171; _shotAt = _shotClock + 0.3f;
                        return;
                    default:
                        try { MBInformationManager.HideInformations(); } catch { }
                        Log.Info(P + "zdjecia dymkow gry 623n gotowe (raport618-dymek623n-wlasciwosci, -zloto, -podpowiedz); dymek zgaszony; dalej menu Esc 623x.");
                        _shotStage = 195; _shotAt = _shotClock + 0.5f;   // 623x: menu Esc na pergaminie i w wygladzie gry (ta sama czysta mapa), potem okno 618
                        return;
                }
            }
            catch (Exception e)
            {
                Stumble("TipGameShot623n", e);
                try { MBInformationManager.HideInformations(); } catch { }
                _shotStage = 0; _shotRun = false; _shotAt = _shotClock + 2.0f; _shotReady = 0f; _shotNeed = 2f;
            }
        }

        /// <summary>299r4 (R3-80): kursor na srodku pozycji paska mapy (TopInfoBar / BottomInfoBar, ikona IconID z danym slowem: "morale", "gold"/"denar").
        /// true - kursor postawiony (gra pokaze dymek z najechania); false - brak pozycji (inny pasek, styl bez tych Id).</summary>
        internal static bool HoverInfoBar299(string word)
        {
            try
            {
                foreach (var root in Roots299())
                    foreach (var id in new[] { "TopInfoBar", "BottomInfoBar" })
                    {
                        var bar = FindId299(root, id);
                        if (bar == null || !bar.IsVisible) continue;
                        for (int c = 0; c < bar.ChildCount; c++)
                        {
                            var item = bar.GetChild(c);
                            if (item == null || !item.IsVisible || !IconIs299(item, word, 0)) continue;
                            float x = 0f, y = 0f, ww = item.Right - item.Left, hh = item.Bottom - item.Top;
                            if (ww < 4f || hh < 4f) continue;
                            for (var q = item; q != null; q = q.ParentWidget) { x += q.Left; y += q.Top; }   // Left/Top wzgledem rodzica - suma = polozenie na ekranie
                            TaleWorlds.InputSystem.Input.SetMousePosition((int)(x + ww / 2f), (int)(y + hh / 2f));
                            return true;
                        }
                    }
            }
            catch (Exception e) { Stumble("HoverInfoBar299", e); }
            return false;
        }

        private static bool IconIs299(TaleWorlds.GauntletUI.BaseTypes.Widget w, string word, int depth)
        {
            if (w == null || depth > 6) return false;
            var id = RGet299(w, "IconID") as string;
            if (!string.IsNullOrEmpty(id))
            {
                string l = id.ToLowerInvariant();
                if (l.Contains(word) || (word == "gold" && l.Contains("denar"))) return true;
            }
            for (int i = 0; i < w.ChildCount; i++) if (IconIs299(w.GetChild(i), word, depth + 1)) return true;
            return false;
        }

        private static void TipGameShow623n(int i)
        {
            try
            {
                if (i == 0)
                {
                    List<TooltipProperty> props = MobileParty.MainParty != null ? CampaignUIHelper.GetPartyMoraleTooltip(MobileParty.MainParty) : null;
                    if (props != null && props.Count > 0) InformationManager.ShowTooltip(typeof(List<TooltipProperty>), props);
                    else Log.Info(P + "dymek gry 623n (wlasciwosci): brak wierszy morale - zdjecie bez dymka.");
                }
                else if (i == 1)
                {
                    var trig = CampaignUIHelper.GetDenarTooltip();
                    if (trig != null) trig.ExecuteBeginHint();
                }
                else
                {
                    MBInformationManager.ShowHint("Recruit volunteers from the notables of this town. The better your standing with them, the more and the stronger the men they offer.");   // 299r2: tresc jak w grze (A7)
                }
            }
            catch (Exception e) { Stumble("TipGameShow623n", e); }
        }
    }
}
