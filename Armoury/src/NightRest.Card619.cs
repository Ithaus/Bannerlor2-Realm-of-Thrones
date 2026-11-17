using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 619b - PYTANIA OBOZOWE NA KARCIE STYLU 5 (katalog A4: "Night falls / Make camp here"): pytanie Night Falls (zmierzch w marszu) i panel obozowy klawisza O
    /// jako karta decyzji (Card5 - pergamin z herbem, wiersze decyzji z opisem, Enter = pierwszy wybor "Make camp", Esc = Later/Cancel). TE SAME opcje (ta sama lista
    /// InquiryElement) i TEN SAM wybor (ten sam delegat co w starym oknie) - karta tylko inaczej je pokazuje. Mapa stoi, dopoki karta otwarta (stare okno Night Falls
    /// pauzowalo gre); po zamknieciu wraca poprzedni tryb czasu, potem biegnie wybor. Pytanie zmierzchu przychodzi z ticku godzinowego - karta otwiera sie w nastepnej
    /// klatce mapy (MapScreen), nie z ticku kampanii; gdy wtedy gracz juz nie stoi na czystej mapie - stare okno jak dotad.
    /// Klucz MCM NightfallCard619 (NIE, albo karta nie weszla: brak prefabu/pergaminu, inna karta otwarta, okno wyboru gry na ekranie - stare okno wyboru jak dotad).
    /// </summary>
    internal static partial class NightRest
    {
        private static bool _card619;                 // karta decyzji otwarta (blokuje klawisz O)
        private static string _card619Key;
        private static Action _card619Cleanup;        // sprzatanie przy zamknieciu (panel O: _askOpen = false)
        private static bool _card619TimeSaved;
        private static CampaignTimeControlMode _card619Time;
        private static bool _nightfallPending619;     // pytanie zmierzchu czeka na klatke mapy
        private static bool _mapFrame619;             // klatka MapScreen wpieta (NightRest.ApplyAll)

        /// <summary>Odpoczynek doby w godzinach (karta obozu 619b - tylko odczyt).</summary>
        internal static float RestTodayHours619 { get { return _restTonight; } }

        private static bool DecisionCardOn619 { get { var s = Settings.Current; return s != null && s.NightfallCard619; } }

        /// <summary>Wolane z NightfallAsk (tick godzinowy): przy kluczu karta otworzy sie w nastepnej klatce mapy.</summary>
        private static bool NightfallDefer619()
        {
            if (!DecisionCardOn619 || !_mapFrame619) return false;
            _nightfallPending619 = true;
            return true;
        }

        /// <summary>Co klatke mapy (OnTickCore): pauza mapy przy otwartej karcie, bezpiecznik zamkniecia, odlozone pytanie zmierzchu.</summary>
        private static void DecisionCardFrame619(Settings s)
        {
            try
            {
                if (_card619)
                {
                    if (!Card5.IsOpen || Card5.Key != _card619Key) DecisionClosed619("karta zamknieta poza decyzja");
                    else
                    {
                        var c = Campaign.Current;
                        if (c != null && c.TimeControlMode != CampaignTimeControlMode.Stop) c.TimeControlMode = CampaignTimeControlMode.Stop;
                    }
                }
            }
            catch (Exception e) { Log.Error("NightRest.DecisionCardFrame619", e); }
        }

        /// <summary>MapFramePostfix (klatka MapScreen, nie tick kampanii): odlozone pytanie zmierzchu - karta albo, gdy mapa juz nie czysta, stare okno.</summary>
        private static void NightfallPendingFrame619()
        {
            if (!_nightfallPending619) return;
            _nightfallPending619 = false;
            try { NightfallAskCore(true, false); }
            catch (Exception e) { Log.Error("NightRest.NightfallPendingFrame619", e); }
        }

        /// <summary>Czysta mapa w klatce MapScreen: kampania, stan mapy bez menu, bez misji, spotkania, bitwy i okna wyboru gry.</summary>
        private static string MapNotReady619()
        {
            var c = Campaign.Current;
            var mp = MobileParty.MainParty;
            if (c == null || mp == null) return "brak kampanii";
            var st = GameStateManager.Current != null ? GameStateManager.Current.ActiveState as MapState : null;
            if (st == null || st.AtMenu) return "nie czysta mapa";
            if (Mission.Current != null) return "misja";
            var top = ScreenManager.TopScreen;
            if (top == null || top.GetType().Name != "MapScreen") return "na wierzchu nie mapa";
            if (PlayerEncounter.Current != null || mp.MapEvent != null) return "spotkanie albo bitwa";
            if (InformationManager.IsAnyInquiryActive()) return "okno wyboru gry na ekranie";
            if (Card5.IsOpen) return "inna karta otwarta (" + Card5.Key + ")";
            if (SpoilsWindow.Busy) return "okno lupu";                 // 619e: jak karta konca rabunku (RaidCard619.ScreenNotReady)
            if (StewardReport618.IsOpen) return "okno raportu 618";
            return null;
        }

        private static bool NightfallCard619(string text, List<InquiryElement> opts, Action<List<InquiryElement>> pick, bool photo)
        {
            return OpenDecision619("zmierzch", "Night Falls", text, opts, 0, "Later", pick, null, photo);
        }

        private static bool CampPanelCard619(List<InquiryElement> opts, Action<List<InquiryElement>> pick, bool photo)
        {
            string cancel;
            try { cancel = GameTexts.FindText("str_cancel").ToString(); } catch { cancel = "Cancel"; }
            return OpenDecision619("oboz-panel", "Camp", "Pitch the tents - or set the standing orders for nightfall.", opts, 0, cancel, pick,
                delegate { _askOpen = false; }, photo);
        }

        /// <summary>true - karta otwarta (stare okno nie); false - stare okno wyboru jak dotad.</summary>
        private static bool OpenDecision619(string key, string title, string intro, List<InquiryElement> opts, int defaultId, string cancelText,
                                            Action<List<InquiryElement>> pick, Action cleanup, bool photo)
        {
            if (!DecisionCardOn619 || opts == null || opts.Count == 0 || pick == null) return false;
            Card5VM vm = null;
            try
            {
                string why = MapNotReady619();
                if (why != null) { Log.Info(Card5.P + "karta " + key + " (619b) nie otwarta (" + why + ") - stare okno wyboru."); return false; }
                vm = new Card5VM(title, CampMenuCard619.DateText());
                vm.IntroText = intro;
                foreach (var o in opts)
                {
                    if (o == null) continue;
                    var el = o;
                    int id = el.Identifier is int ? (int)el.Identifier : -1;
                    Action act = null;
                    if (!photo) act = delegate { pick(new List<InquiryElement> { el }); };
                    var b = new Card5ButtonVM(el.Title, act, true, el.Hint, el.IsEnabled, el.Hint);
                    b.DetailText = el.Hint;
                    vm.AddChoice(b, id == defaultId && el.IsEnabled);
                }
                vm.AddButton(new Card5ButtonVM(cancelText, null, true, "Close without choosing."), false, true);
                vm.FooterText = CampMenuCard619.StatusLine();
                var c = Campaign.Current;
                _card619TimeSaved = c != null;
                if (c != null) _card619Time = c.TimeControlMode;
                _card619 = true; _card619Key = key; _card619Cleanup = cleanup;
                string err = Card5.Open(vm, null, key, DecisionClosed619);
                if (err != null)
                {
                    _card619 = false; _card619Key = null; _card619Cleanup = null; _card619TimeSaved = false;
                    try { vm.OnFinalize(); } catch { }
                    Log.Info(Card5.P + "karta " + key + " (619b) nie weszla (" + err + ") - stare okno wyboru.");
                    return false;
                }
                if (c != null) c.TimeControlMode = CampaignTimeControlMode.Stop;
                Log.Info(Card5.P + "karta decyzji " + key + " (619b" + (photo ? ", autotest zdjec" : "") + ") - wyborow " + vm.ChoiceCount + ", mapa stoi do zamkniecia.");
                return true;
            }
            catch (Exception e)
            {
                Log.Error("NightRest.OpenDecision619", e);
                if (_card619 && !Card5.IsOpen) { _card619 = false; _card619Key = null; _card619Cleanup = null; _card619TimeSaved = false; }
                return _card619;
            }
        }

        /// <summary>Zamkniecie karty decyzji (przed akcja wyboru - Card5.Press): czas jak przed karta, sprzatanie (panel O).</summary>
        private static void DecisionClosed619(string why)
        {
            if (!_card619) return;
            _card619 = false;
            string key = _card619Key;
            _card619Key = null;
            try
            {
                var c = Campaign.Current;
                if (_card619TimeSaved && c != null) c.TimeControlMode = _card619Time;
            }
            catch (Exception e) { Log.Error("NightRest.DecisionClosed619.time", e); }
            _card619TimeSaved = false;
            var cb = _card619Cleanup;
            _card619Cleanup = null;
            if (cb != null) { try { cb(); } catch (Exception e) { Log.Error("NightRest.DecisionClosed619.cleanup", e); } }
            Log.Info(Card5.P + "karta decyzji " + (key ?? "-") + " zamknieta (" + why + ").");
        }

        // ------------------------------------------------------------ 619e: przycisk "Camp" na pasku mapy (MapBarLaunch619)
        /// <summary>619e: powod, czemu przycisk "Camp" jest teraz wylaczony (null - mozna): te same warunki co klawisz O (OnTickCore) - czysta mapa, poza osada,
        /// na ladzie, bez spotkania i bitwy, panel jeszcze nie otwarty. Klucz klawisza (QuickCampKey) nie jest wymagany - przycisk ma wlasny klucz MapBarButtons619.</summary>
        internal static string CampBlocked619()
        {
            try
            {
                if (_askOpen || _card619) return "The camp question is already open.";
                var mp = MobileParty.MainParty;
                if (Campaign.Current == null || mp == null) return "No campaign is running.";
                var st = Game.Current != null && Game.Current.GameStateManager != null ? Game.Current.GameStateManager.ActiveState as MapState : null;
                if (st == null || st.AtMenu) return "Only on the open map, not in a menu.";
                if (mp.CurrentSettlement != null) return "Not inside a settlement.";
                if (mp.IsCurrentlyAtSea) return "At sea there is nowhere to drive in a tent peg.";
                if (PlayerEncounter.Current != null || mp.MapEvent != null) return "Not during an encounter or a battle.";
                return null;
            }
            catch (Exception e) { Log.Error("NightRest.CampBlocked619", e); return "Not now."; }
        }

        /// <summary>619e: klik "Camp" (z klatki aplikacji) - to samo co klawisz O: panel obozu (karta decyzji 619b albo dawne okno wyboru).</summary>
        internal static void CampFromBar619()
        {
            if (CampBlocked619() != null) return;
            CampPanelAsk(false);
        }

        // ------------------------------------------------------------ autotest zdjec (StewardReport618)

        /// <summary>Otwiera karte do zdjecia z prawdziwymi danymi (wybory nic nie robia). which: "zmierzch" albo "oboz-panel". null - otwarta; inaczej powod.</summary>
        internal static string PhotoDecision619(string which)
        {
            if (!DecisionCardOn619) return "klucz Nightfall Card NIE";
            if (_card619) return "karta decyzji juz otwarta";
            string why = MapNotReady619();
            if (why != null) return why;
            if (which == "zmierzch") NightfallAskCore(true, true);
            else
            {
                if (_askOpen) return "panel O juz otwarty";
                CampPanelAsk(true);
            }
            return _card619 && Card5.IsOpen && Card5.Key == which ? null : "karta nie weszla (szczegoly wyzej w logu)";
        }

        /// <summary>619e (autotest klik Camp): karta nie weszla i stoi dawne okno wyboru panelu - zamkniecie bez wyboru i odblokowanie klawisza O (_askOpen).</summary>
        internal static void PhotoPanelCleanup619()
        {
            try
            {
                if (_card619 || !_askOpen) return;
                if (InformationManager.IsAnyInquiryActive()) InformationManager.HideInquiry();
                _askOpen = false;
            }
            catch (Exception e) { Log.Error("NightRest.PhotoPanelCleanup619", e); }
        }

        internal static bool PhotoDecisionOpen619 { get { return _card619 && Card5.IsOpen; } }

        internal static void PhotoDecisionClose619()
        {
            try { if (_card619 && Card5.IsOpen) Card5.Close("autotest zdjec"); } catch (Exception e) { Log.Error("NightRest.PhotoDecisionClose619", e); }
        }
    }
}
