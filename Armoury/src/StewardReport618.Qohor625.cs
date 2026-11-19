using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 625a - zdjecia sekretu Qohoru pod ta sama flaga co 618/619/622/623 (CrashScribe\armoury-raport618.flag, autotest LogGate 1/2), etapy 230-239, po zdjeciach 623p
    /// (czysta mapa): 230 dymek perku Legendary Smith prawdziwa droga gry (CampaignUIHelper.GetPerkEffectText + InformationManager.ShowTooltip - z naszym postfiksem:
    /// opis w kilku wierszach, blok "Valyrian steel" pod spodem, wiersz stanu partii) -> raport618-dymek625-legendary-smith; 231-232 karty zadania (QohorLore.Photo -
    /// karty zdjecia Card5Ask: przyciski bez akcji, zadnego zlota ani stanu): wiesc, nauka (gracz jako uczen), nauka bez perku (przycisk wylaczony z powodem),
    /// proba zdana -> raport618-karta5-qohor625-*. Nie da sie (brak Qohoru, karta nie w kolejce) - linia POMINIETA i dalej.
    /// </summary>
    internal static partial class StewardReport618
    {
        private static bool _qohorShots625;
        private static int _qohorIdx625, _qohorWait625;

        private static void QohorShotStep625()
        {
            try
            {
                switch (_shotStage)
                {
                    case 230:
                        {
                            var perk = DefaultPerks.Crafting.LegendarySmith;
                            List<TooltipProperty> props = perk != null ? CampaignUIHelper.GetPerkEffectText(perk, true) : null;
                            if (props != null && props.Count > 0) InformationManager.ShowTooltip(typeof(List<TooltipProperty>), props);
                            Log.Info(P + "dymek perku Legendary Smith (625a): wierszy " + (props != null ? props.Count : 0) + ".");
                            _shotStage = 231; _shotAt = _shotClock + 1.5f;
                            return;
                        }
                    case 231:
                        Log.Info(P + "zdjecie dymka perku (625a): " + Shot("dymek625-legendary-smith") + ".");
                        MBInformationManager.HideInformations();
                        _qohorIdx625 = 0;
                        _shotStage = 232; _shotAt = _shotClock + 1.0f;
                        return;
                    case 232:
                        {
                            Card5Ask.PhotoClose();
                            if (_qohorIdx625 >= QohorLore.PhotoNames.Length) { _shotStage = 239; _shotAt = _shotClock + 0.5f; return; }
                            string what = QohorLore.PhotoNames[_qohorIdx625];
                            string why = QohorLore.Photo(_qohorIdx625);
                            if (why != null)
                            {
                                Log.Info(P + "karta sekretu Qohoru (625a) - " + what + " POMINIETA: " + why + ".");
                                _qohorIdx625++; _shotAt = _shotClock + 0.5f;
                                return;
                            }
                            _qohorWait625 = 0;
                            _shotStage = 233; _shotAt = _shotClock + 2.0f;
                            return;
                        }
                    case 233:
                        {
                            string what = QohorLore.PhotoNames[_qohorIdx625];
                            if (!Card5Ask.PhotoOpen)
                            {
                                if (Card5Ask.PhotoPending && ++_qohorWait625 < 8) { _shotAt = _shotClock + 0.5f; return; }
                                Log.Info(P + "karta sekretu Qohoru (625a) - " + what + " nie otwarta (szczegoly wyzej w logu).");
                                _qohorIdx625++; _shotStage = 232; _shotAt = _shotClock + 0.5f;
                                return;
                            }
                            Log.Info(P + "zdjecie karty sekretu Qohoru (625a) - " + what + ": " + Shot("karta5-qohor625-" + what) + ".");
                            _qohorIdx625++; _shotStage = 232; _shotAt = _shotClock + 1.0f;
                            return;
                        }
                    default:
                        Card5Ask.PhotoClose();
                        try { MBInformationManager.HideInformations(); } catch { }
                        Log.Info(P + "zdjecia sekretu Qohoru 625a gotowe (raport618-dymek625-legendary-smith, -karta5-qohor625-wiesc/-nauka/-nauka-bez-perku/-nauka-zdana).");
                        _shotStage = 99; _shotAt = _shotClock + 1.0f;
                        return;
                }
            }
            catch (Exception e)
            {
                Stumble("QohorShot625", e);
                try { Card5Ask.PhotoClose(); MBInformationManager.HideInformations(); } catch { }
                _shotStage = 99; _shotAt = _shotClock + 1.0f;
            }
        }
    }
}
