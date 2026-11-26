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
    /// Dymek stoi przy myszce (tam, gdzie akurat jest). Klucz ParchmentTooltip623 NIE albo latka niewpieta - zdjecia i tak (czarne dymki gry - widac zapas) z linia.
    /// Na koniec dalej okno 618 jak po 623i.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static readonly string[] TipGameNames623n = { "wlasciwosci", "zloto", "podpowiedz" };
        private static int _tipGameIdx623n, _tipGameKeep623n;
        private static bool _tipGameRetry623n;

        /// <summary>299r2 recenzja (2): co klatke w etapie 171 (az do zdjecia) - gdy dymek zgasl (gra gasi go bez kursora), pokazany od nowa.
        /// Nie co klatke bezwarunkowo: ShowTooltip laduje film od nowa i dymek nie zdazylby sie narysowac.</summary>
        private static void TipGameKeep623n()
        {
            try
            {
                if (_tipGameIdx623n < 0 || _tipGameIdx623n >= TipGameNames623n.Length) return;
                if (InformationManager.IsAnyTooltipActiveInternal == null || InformationManager.GetIsAnyTooltipActive()) return;
                _tipGameKeep623n++;
                TipGameShow623n(_tipGameIdx623n);
            }
            catch (Exception e) { Stumble("TipGameKeep623n", e); }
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
                        TipGameShow623n(0);
                        _shotStage = 172; _shotAt = _shotClock + 1.1f;
                        return;
                    case 172:
                        // 299r2 (kryt-r1 A1: dymek623n-wlasciwosci i -podpowiedz bez dymka): dymek pokazany jeszcze raz 0,4 s przed zdjeciem - gra gasi
                        // dymek/podpowiedz, gdy pod kursorem nic nie ma (brak hover), a Shot czysci komunikaty; stan dymka w logu
                        {
                            bool act = false;
                            try { act = InformationManager.IsAnyTooltipActiveInternal == null || InformationManager.GetIsAnyTooltipActive(); } catch { }
                            if (!act) Log.Info(P + "dymek gry 623n (" + TipGameNames623n[_tipGameIdx623n] + ") zgasl przed zdjeciem - pokazany ponownie.");
                            TipGameShow623n(_tipGameIdx623n);
                        }
                        _tipGameKeep623n = 0; _tipGameRetry623n = false;
                        _shotStage = 171; _shotAt = _shotClock + 0.4f;
                        return;
                    case 171:
                        {
                            // 299r2 recenzja (2): wszystkie trzy (takze podpowiedz - MBInformationManager.ShowHint to ShowTooltip(typeof(string)),
                            // GauntletInformationView.OnGetIsAnyTooltipActive = IsActive jej HintVM); zgasly - jeszcze jedno pokazanie i 0,4 s
                            bool act = true;
                            try { act = InformationManager.IsAnyTooltipActiveInternal == null || InformationManager.GetIsAnyTooltipActive(); } catch { act = true; }
                            if (!act && !_tipGameRetry623n)
                            {
                                _tipGameRetry623n = true;
                                TipGameShow623n(_tipGameIdx623n);
                                _shotAt = _shotClock + 0.4f;
                                return;
                            }
                            if (_tipGameKeep623n > 0) Log.Info(P + "dymek gry 623n (" + TipGameNames623n[_tipGameIdx623n] + ") pokazany ponownie w " + _tipGameKeep623n + " klatkach przed zdjeciem.");
                            if (!act) SkipK299("dymek623n-" + TipGameNames623n[_tipGameIdx623n], "dymek gry nie stoi przed zdjeciem (GetIsAnyTooltipActive NIE po ponownym pokazaniu) - bez zdjecia samej mapy");
                            else Log.Info(P + "zdjecie dymka gry 623n (" + TipGameNames623n[_tipGameIdx623n] + "): " + Shot("dymek623n-" + TipGameNames623n[_tipGameIdx623n]) + ".");
                        }
                        MBInformationManager.HideInformations();
                        try { InformationManager.HideTooltip(); } catch { }
                        _tipGameIdx623n++;
                        if (_tipGameIdx623n < TipGameNames623n.Length)
                        {
                            TipGameShow623n(_tipGameIdx623n);
                            _shotStage = 172; _shotAt = _shotClock + 1.1f;
                            return;
                        }
                        _shotStage = 174; _shotAt = _shotClock + 0.2f;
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
