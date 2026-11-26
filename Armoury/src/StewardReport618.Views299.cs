using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 299 - ZDJECIE KAZDEGO WIDOKU KAMPANII, do ktorego da sie dojsc z kodu (spis: test/zdjecia-299.txt, sprawdzenie: test/sprawdz-zdjecia-299.py).
    /// Pod ta sama flaga co reszta (CrashScribe\armoury-raport618.flag, autotest LogGate 1/2), slowo "kampania299" (Refl299.cs). Etapy 240-247:
    ///  240 nastepny widok: wyjazd/wjazd do osady, gdy widok jej wymaga (Place: town/castle/village/hideout - wjazd autotestu jak 624m-g: druzyna pod
    ///      brama, spotkanie jak przy wjezdzie gracza), kontrola mapy, otwarcie (Open: null - otwarte, inaczej powod -> linia "POMINIETE nazwa: powod");
    ///  241 czekanie na menu osady (12 s, menu czekania - jak "Stop waiting"), inaczej POMINIETE wszystkie widoki tej osady;
    ///  242 czekanie na widok (Ready, czas Wait, 5 spokojnych klatek - Steady623) -&gt; raport618-&lt;grupa&gt;-&lt;widok&gt;; okna, ktore autotest CrashScribe zamyka
    ///      po 1 s (Quick: okienka gry, okno wydarzenia ROT) - zdjecie najpozniej po 0,85 s od otwarcia; limit 10 s, potem POMINIETE;
    ///  243 -off: warstwa globalna wylaczona (GlobalSkin299, Refl299.cs; bez klucza albo przy "bezoff" - bez zdjecia), zdjecie, warstwa jak w MCM;
    ///  244 dodatkowe zdjecia widoku (Extras: akcja, zdjecie raport618-&lt;grupa&gt;-&lt;widok&gt;-&lt;dodatek&gt;; limit 8 s kazde);
    ///  245 zamkniecie (Close), 246 kontrola: mapa na wierzchu (PopScreen / PopState do 4 razy) albo menu osady z powrotem; 247 koniec: wyjazd z osady,
    ///      druzyna z powrotem na miejsce sprzed testu, linia podsumowania, dalej lancuch (etap 99).
    /// Kazdy krok w try (wyjatek = POMINIETE z nazwa wyjatku, dalej nastepny widok); caly etap 240-247 najwyzej 15 min (potem reszta POMINIETA).
    /// Wyglad gry nie jest zmieniany poza chwilowym wylaczeniem warstwy globalnej na zdjecie -off (zawsze cofane, takze przy wyjatku i koncu kampanii).
    /// </summary>
    internal static partial class StewardReport618
    {
        internal sealed class View299
        {
            public string Group, Name;
            public string Place;              // null - mapa; town / castle / village / hideout - w osadzie
            public Func<string> Open;         // null - otwarte; inaczej powod pominiecia
            public Func<bool> Ready;          // null - wystarczy czas i klatki
            public float Wait = 1.5f;
            public bool Quick, NoOff;
            public Action Close;
            public readonly List<Extra299> Extras = new List<Extra299>();
            internal string Kind { get { return Group + "-" + Name; } }
        }

        internal sealed class Extra299
        {
            public string Name;
            public Func<string> Act;          // null - zrobione; inaczej powod pominiecia
            public float Wait = 1.2f;
        }

        private static bool _v299Shots, _v299Run, _v299Ok, _v299OffOn, _v299ExtraDone;
        private static List<View299> _v299List;
        private static int _v299I = -1, _v299Wait, _v299Extra, _v299Pop, _v299Shot, _v299Skip, _v299OpenTick, _v299OpenFrame;
        private static float _v299At, _v299Begin;
        private static string _v299Place;
        private static readonly HashSet<string> _v299PlaceBad = new HashSet<string>();
        private static readonly Steady623 _v299Drawn = new Steady623();
        private const float V299Budget = 900f;   // 15 min na caly etap

        private static View299 V299(string group, string name, string place, Func<string> open, Action close, float wait = 1.5f, Func<bool> ready = null, bool quick = false)
        {
            return new View299 { Group = group, Name = name, Place = place, Open = open, Close = close, Wait = wait, Ready = ready, Quick = quick, NoOff = quick };
        }

        private static void ViewsGameEnd299()
        {
            if (_v299OffOn) GlobalSkin299(-1);
            _v299OffOn = false;
            _v299Shots = false; _v299Run = false; _v299Ok = false; _v299List = null; _v299I = -1; _v299Place = null; _v299PlaceBad.Clear();
            _v299Shot = 0; _v299Skip = 0;
            _v299Drawn.Reset();
            OkazjaGameEnd299();
            MissionGameEnd299();
        }

        /// <summary>Co klatke z AppTick: stan widoku do zdjecia (5 spokojnych klatek od ostatniej zmiany).</summary>
        private static void ViewFrame299()
        {
            if (!_v299Run) return;
            string key;
            try
            {
                var gsm = Game.Current != null ? Game.Current.GameStateManager : null;
                key = _shotStage + "|" + _v299I + "|" + _v299Extra + "|" + (_v299OffOn ? "off" : "on") + "|" + TopNote299() + "|"
                      + (gsm != null && gsm.ActiveState != null ? gsm.ActiveState.GetType().Name : "-") + "|" + (InformationManager.IsAnyInquiryActive() ? "q" : "-") + "|" + (Cur624() ?? "-");
            }
            catch { key = "?"; }
            _v299Ok = _v299Drawn.Drawn(key);
        }

        /// <summary>Wejscie z lancucha (StewardReport618.cs): start etapow 240-247.</summary>
        private static void ViewsBegin299()
        {
            _v299Shots = true;
            _v299Run = true;
            _v299List = null;
            _v299I = -1;
            _v299Shot = 0; _v299Skip = 0;
            _v299Place = null;
            _v299PlaceBad.Clear();
            _v299Begin = _shotClock;
            GlobalSkin299Find();
            _shotStage = 240; _shotAt = _shotClock + 1.0f;
        }

        private static void Skip299(View299 v, string why) { SkipK299(v != null ? v.Kind : "?", why); }

        /// <summary>Linia "POMINIETE &lt;nazwa&gt;: powod" - nazwa jak w nazwie zdjecia (bez raport618-), czyta ja test/sprawdz-zdjecia-299.py.</summary>
        internal static void SkipK299(string kind, string why)
        {
            _v299Skip++;
            Log.Info(P299 + "POMINIETE " + kind + ": " + why + ".");
        }

        private static string PlaceMenu299(string place)
        {
            switch (place)
            {
                case "town": return "town";
                case "castle": return "castle";
                case "village": return "village";
                case "hideout": return "hideout_place";
            }
            return null;
        }

        private static void ViewShotStep299()
        {
            var gsm = Game.Current != null ? Game.Current.GameStateManager : null;
            if (_v299List == null)
            {
                try { _v299List = Views299(); }
                catch (Exception e) { Stumble("Views299", e); _v299List = new List<View299>(); }
                Log.Info(P299 + "start widokow kampanii (etapy 240-247): " + _v299List.Count + " widokow, warstwa globalna " + (GlobalSkin299Find() ?? "BRAK") + (Want299("bezoff") ? " (bezoff)" : "") + ".");
            }
            View299 v = _v299I >= 0 && _v299I < _v299List.Count ? _v299List[_v299I] : null;
            if (Mission.Current != null)
            {
                // misja w srodku etapu (np. scena) - czekamy, limit calego etapu i tak pilnuje
                if (_shotClock - _v299Begin > V299Budget) { FinishViews299("limit 15 min (misja w toku)"); return; }
                _shotAt = _shotClock + 1.0f;
                return;
            }
            try
            {
                switch (_shotStage)
                {
                    case 240: Next299(gsm); return;
                    case 241: WaitPlace299(v); return;
                    case 242: Take299(v); return;
                    case 243: TakeOff299(v); return;
                    case 244: Extras299(v); return;
                    case 245:
                        if (_v299OffOn) { GlobalSkin299(-1); _v299OffOn = false; }
                        try { if (v != null && v.Close != null) v.Close(); }
                        catch (Exception e) { Stumble("Views299 zamkniecie " + (v != null ? v.Kind : "?"), e); }
                        _v299Pop = 0;
                        _shotStage = 246; _shotAt = _shotClock + 1.0f;
                        return;
                    case 246: Verify299(gsm, v); return;
                    default: FinishViews299(null); return;
                }
            }
            catch (Exception e)
            {
                Stumble("ViewShotStep299 etap " + _shotStage + " " + (v != null ? v.Kind : "?"), e);
                if (_v299OffOn) { GlobalSkin299(-1); _v299OffOn = false; }
                if (_shotStage >= 242 && _shotStage <= 244) { Skip299(v, "wyjatek " + e.GetType().Name + " w etapie " + _shotStage); _shotStage = 245; }
                else if (_shotStage == 245 || _shotStage == 246) { _shotStage = 240; }
                else { Skip299(v, "wyjatek " + e.GetType().Name); _shotStage = 240; }
                _shotAt = _shotClock + 0.5f;
            }
        }

        private static void Next299(GameStateManager gsm)
        {
            if (_shotClock - _v299Begin > V299Budget) { FinishViews299("limit 15 min"); return; }
            _v299I++;
            if (_v299I >= _v299List.Count) { FinishViews299(null); return; }
            var v = _v299List[_v299I];
            _v299Wait = 0; _v299Extra = 0; _v299ExtraDone = false;
            _v299Drawn.Reset();
            // osada: wyjazd z innej, wjazd do potrzebnej
            if (v.Place != _v299Place)
            {
                if (_v299Place != null) { Leave624(); _v299Place = null; _v299I--; _shotAt = _shotClock + 1.5f; return; }
                if (v.Place != null)
                {
                    if (_v299PlaceBad.Contains(v.Place)) { Skip299(v, "osada " + v.Place + " niedostepna (patrz linia wjazdu)"); _shotAt = _shotClock + 0.1f; return; }
                    string why = EnterPlace299(v.Place);
                    if (why != null)
                    {
                        _v299PlaceBad.Add(v.Place);
                        Log.Info(P299 + "wjazd do osady " + v.Place + " NIEUDANY: " + why + " - widoki tej osady POMINIETE.");
                        Skip299(v, "brak osady " + v.Place + " (" + why + ")");
                        _shotAt = _shotClock + 0.5f;
                        return;
                    }
                    _v299Place = v.Place;
                    _v299I--;   // ten sam widok po wjezdzie
                    _shotStage = 241; _shotAt = _shotClock + 1.0f;
                    return;
                }
            }
            if (v.Place == null)
            {
                if (gsm == null || !(gsm.ActiveState is MapState) || !(ScreenManager.TopScreen is SandBox.View.Map.MapScreen))
                {
                    if (++_v299Pop <= 4) { PopToMap299(gsm); _v299I--; _shotAt = _shotClock + 1.0f; return; }
                    _v299Pop = 0;
                    Skip299(v, "mapa nie wraca na wierzch (" + (gsm != null && gsm.ActiveState != null ? gsm.ActiveState.GetType().Name : "-") + ", ekran " + TopNote299() + ")");
                    _shotAt = _shotClock + 0.5f;
                    return;
                }
            }
            else
            {
                string menu = PlaceMenu299(v.Place);
                if (Cur624() != menu && !Go624(menu))
                {
                    Skip299(v, "menu " + menu + " nie wraca (teraz " + (Cur624() ?? "-") + ")");
                    _shotAt = _shotClock + 0.5f;
                    return;
                }
            }
            _v299Pop = 0;
            string r;
            try { r = v.Open != null ? v.Open() : null; }
            catch (Exception e) { Stumble("Views299 otwarcie " + v.Kind, e); r = "wyjatek " + e.GetType().Name + " przy otwarciu"; try { if (v.Close != null) v.Close(); } catch { } }
            if (r != null) { Skip299(v, r); _shotAt = _shotClock + 0.5f; return; }
            _v299At = _shotClock;
            _v299OpenTick = Environment.TickCount; _v299OpenFrame = _frame623;
            _shotStage = 242; _shotAt = _shotClock + (v.Quick ? 0.1f : 0.5f);
        }

        private static string EnterPlace299(string place)
        {
            switch (place)
            {
                case "town": return Enter624(s => s.IsTown, "town");
                case "castle": return Enter624(s => s.IsCastle, "castle");
                case "village": return Enter624(s => s.IsVillage, "village");
                case "hideout": return EnterHideout299();
            }
            return "nieznana osada " + place;
        }

        /// <summary>Kryjowka (Enter624 pomija wrogie frakcje - bandyci zawsze wrodzy): najblizsza zasiedlona kryjowka, druzyna pod wejsciem, spotkanie jak gracz.</summary>
        private static string EnterHideout299()
        {
            var mp = MobileParty.MainParty;
            if (mp == null || Hero.MainHero == null) return "brak druzyny gracza";
            if (mp.CurrentSettlement != null || PlayerEncounter.Current != null) Leave624();
            if (mp.MapEvent != null || mp.SiegeEvent != null || mp.Army != null && mp.Army.LeaderParty != mp) return "druzyna w bitwie, oblezeniu albo w cudzej armii";
            Vec2 at = mp.Position.ToVec2();
            Settlement best = null;
            float bd = float.MaxValue;
            bool bestSpot = false;
            foreach (var s in Settlement.All)
            {
                try
                {
                    if (s == null || !s.IsHideout || s.Hideout == null || !s.Hideout.IsInfested) continue;
                    bool spot = s.Hideout.IsSpotted;
                    float d = s.GatePosition.ToVec2().DistanceSquared(at);
                    if (best == null || (spot && !bestSpot) || (spot == bestSpot && d < bd)) { best = s; bd = d; bestSpot = spot; }
                }
                catch { }
            }
            if (best == null) return "brak zasiedlonej kryjowki";
            if (!_s624Moved) { _s624From = mp.Position; _s624Moved = true; }
            mp.Position = best.GatePosition;
            EncounterManager.StartSettlementEncounter(mp, best);
            _s624Entered = true;
            Log.Info(P299 + "wjazd autotestu do kryjowki " + best.Name + " (" + best.StringId + (bestSpot ? ", wykryta" : ", NIEwykryta") + ").");
            return null;
        }

        private static void WaitPlace299(View299 v)
        {
            string menu = PlaceMenu299(_v299Place);
            string cur = Cur624();
            if (cur == menu) { _shotStage = 240; _v299Wait = 0; _shotAt = _shotClock + 1.5f; return; }   // ten sam widok (Next299 cofnal licznik)
            _v299Wait++;
            if (_v299Wait == 3 && cur != null && cur != menu && cur.IndexOf("wait", StringComparison.Ordinal) >= 0)
            {
                try { GameMenu299(menu); Log.Info(P299 + "menu " + cur + " (czekanie) -> " + menu + " (jak Stop waiting)."); } catch (Exception e) { Stumble("Views299 WaitPlace", e); }
            }
            if (_v299Wait < 24) { _shotAt = _shotClock + 0.5f; return; }
            Log.Info(P299 + "menu " + menu + " nie stanelo w 12 s (teraz " + (cur ?? "brak menu") + ") - widoki osady " + _v299Place + " POMINIETE.");
            _v299PlaceBad.Add(_v299Place);
            Leave624();
            _v299Place = null;
            _v299Wait = 0;
            _shotStage = 240; _shotAt = _shotClock + 1.0f;   // ten sam widok - Next299 pominie go (osada zla)
            _v299I--;
        }

        private static void GameMenu299(string menu)
        {
            TaleWorlds.CampaignSystem.GameMenus.GameMenu.SwitchToMenu(menu);
        }

        private static void Take299(View299 v)
        {
            float el = _shotClock - _v299At;
            if (v.Quick)
            {
                int ms = unchecked(Environment.TickCount - _v299OpenTick);
                int frames = unchecked(_frame623 - _v299OpenFrame);
                bool shown = v.Ready == null || v.Ready();
                if (!shown)
                {
                    if (ms < 1500) { _shotAt = _shotClock + 0.05f; return; }
                    Skip299(v, "okno zamkniete albo nie pokazane po " + ms + " ms (autotest CrashScribe zamyka okna gry po 1 s)");
                    _shotStage = 245; _shotAt = _shotClock + 0.1f;
                    return;
                }
                if ((frames < DrawnFrames623 || ms < DrawnMinMs623) && ms < 850) { _shotAt = _shotClock + 0.05f; return; }
                Log.Info(P299 + "zdjecie " + v.Kind + " (po " + ms + " ms, " + frames + " klatek od otwarcia, ekran " + TopNote299() + "): " + Shot(v.Kind) + ".");
                _v299Shot++;
                _shotStage = 244; _v299Extra = 0; _v299ExtraDone = false; _shotAt = _shotClock + 0.3f;
                return;
            }
            bool ready = el >= v.Wait && (v.Ready == null || v.Ready()) && _v299Ok;
            if (!ready)
            {
                if (el < v.Wait + 10f) { _shotAt = _shotClock + 0.25f; return; }
                Skip299(v, "widok nie stanal w " + (int)(v.Wait + 10f) + " s (gotowy " + (v.Ready == null || v.Ready() ? "TAK" : "NIE") + ", klatki " + (_v299Ok ? "TAK" : "NIE") + ", ekran " + TopNote299() + ")");
                _shotStage = 245; _shotAt = _shotClock + 0.25f;
                return;
            }
            Log.Info(P299 + "zdjecie " + v.Kind + _v299Drawn.Note + " (ekran " + TopNote299() + "): " + Shot(v.Kind) + ".");
            _v299Shot++;
            if (!v.NoOff && !Want299("bezoff") && GlobalSkin299Find() != null)
            {
                GlobalSkin299(0);
                _v299OffOn = true;
                _v299Drawn.Reset();
                _v299At = _shotClock;
                _shotStage = 243; _shotAt = _shotClock + 1.2f;
                return;
            }
            _shotStage = 244; _v299Extra = 0; _v299ExtraDone = false; _shotAt = _shotClock + 0.3f;
        }

        private static void TakeOff299(View299 v)
        {
            float el = _shotClock - _v299At;
            if (!_v299Ok && el < 8f) { _shotAt = _shotClock + 0.25f; return; }
            if (_v299Ok)
            {
                Log.Info(P299 + "zdjecie " + v.Kind + "-off (warstwa globalna wylaczona: " + GlobalSkin299Find() + ")" + _v299Drawn.Note + ": " + Shot(v.Kind + "-off") + ".");
                _v299Shot++;
            }
            else SkipK299(v.Kind + "-off", "widok bez warstwy nie stanal w 8 s");
            GlobalSkin299(-1);
            _v299OffOn = false;
            _v299Drawn.Reset();
            _shotStage = 244; _v299Extra = 0; _v299ExtraDone = false; _shotAt = _shotClock + 0.8f;
        }

        private static void Extras299(View299 v)
        {
            if (_v299Extra >= v.Extras.Count) { _shotStage = 245; _shotAt = _shotClock + 0.2f; return; }
            var x = v.Extras[_v299Extra];
            if (!_v299ExtraDone)
            {
                string r;
                try { r = x.Act != null ? x.Act() : null; }
                catch (Exception e) { Stumble("Views299 dodatek " + v.Kind + "-" + x.Name, e); r = "wyjatek " + e.GetType().Name; }
                if (r != null) { SkipK299(v.Kind + "-" + x.Name, r); _v299Extra++; _shotAt = _shotClock + 0.3f; return; }
                _v299ExtraDone = true;
                _v299At = _shotClock;
                _v299Drawn.Reset();
                _shotAt = _shotClock + Math.Max(0.3f, x.Wait);
                return;
            }
            float el = _shotClock - _v299At;
            if (!_v299Ok && el < x.Wait + 8f) { _shotAt = _shotClock + 0.25f; return; }
            if (_v299Ok)
            {
                Log.Info(P299 + "zdjecie " + v.Kind + "-" + x.Name + _v299Drawn.Note + " (ekran " + TopNote299() + "): " + Shot(v.Kind + "-" + x.Name) + ".");
                _v299Shot++;
            }
            else SkipK299(v.Kind + "-" + x.Name, "stan nie stanal w " + (int)(x.Wait + 8f) + " s");
            _v299Extra++;
            _v299ExtraDone = false;
            _shotAt = _shotClock + 0.3f;
        }

        private static void Verify299(GameStateManager gsm, View299 v)
        {
            if (v != null && v.Place == null)
            {
                bool map = gsm != null && gsm.ActiveState is MapState && ScreenManager.TopScreen is SandBox.View.Map.MapScreen;
                if (!map && ++_v299Pop <= 4)
                {
                    Log.Info(P299 + "po " + v.Kind + " na wierzchu " + (gsm != null && gsm.ActiveState != null ? gsm.ActiveState.GetType().Name : "-") + ", ekran " + TopNote299() + " - powrot na mape.");
                    PopToMap299(gsm);
                    _shotAt = _shotClock + 1.0f;
                    return;
                }
                if (!map) Log.Info(P299 + "po " + v.Kind + " mapa NIE wrocila po 4 probach (" + TopNote299() + ") - dalej mimo to.");
            }
            else if (v != null && _v299Place != null)
            {
                bool inSettle = gsm != null && gsm.ActiveState is MapState;
                if (!inSettle && ++_v299Pop <= 4) { PopToMap299(gsm); _shotAt = _shotClock + 1.0f; return; }
                string menu = PlaceMenu299(_v299Place);
                if (Cur624() != menu) Go624(menu);
            }
            _v299Pop = 0;
            _shotStage = 240; _shotAt = _shotClock + 0.8f;
        }

        /// <summary>Jeden krok powrotu: ekran wypchniety na stan mapy (PopScreen) albo stan nad mapa (PopState).</summary>
        private static void PopToMap299(GameStateManager gsm)
        {
            try
            {
                if (gsm != null && gsm.ActiveState is MapState)
                {
                    var top = ScreenManager.TopScreen;
                    if (top != null && !(top is SandBox.View.Map.MapScreen)) ScreenManager.PopScreen();
                    return;
                }
                if (gsm != null && gsm.ActiveState != null && !(gsm.ActiveState is MapState)) gsm.PopState();
            }
            catch (Exception e) { Stumble("PopToMap299", e); }
        }

        private static void FinishViews299(string why)
        {
            if (_v299OffOn) { GlobalSkin299(-1); _v299OffOn = false; }
            if (why != null && _v299List != null)
                for (int i = Math.Max(0, _v299I); i < _v299List.Count; i++) Skip299(_v299List[i], why);
            try { CloseCards624(); } catch { }
            if (_v299Place != null) { Leave624(); _v299Place = null; }
            if (_s624Moved)
            {
                try
                {
                    var mp = MobileParty.MainParty;
                    if (mp != null && mp.CurrentSettlement == null) { mp.Position = _s624From; mp.SetMoveModeHold(); }
                    Log.Info(P299 + "druzyna z powrotem na miejscu sprzed testu.");
                }
                catch (Exception e) { Stumble("Views299 powrot druzyny", e); }
                _s624Moved = false;
            }
            Log.Info(P299 + "widoki kampanii gotowe: zdjec " + _v299Shot + ", pominietych " + _v299Skip + " (CrashScribe\\zdjecia\\raport618: raport618-<grupa>-<widok>[-off][-<dodatek>]; spis test/zdjecia-299.txt).");
            _v299Run = false;
            _v299List = null;
            _shotStage = 99; _shotAt = _shotClock + 1.0f;
        }
    }
}
