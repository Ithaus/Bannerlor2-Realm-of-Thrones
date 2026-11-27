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
    /// Kazdy krok w try (wyjatek = POMINIETE z nazwa wyjatku, dalej nastepny widok); caly etap 240-247 najwyzej 15 min albo do miekkiego limitu biegu bez 4 min (potem reszta POMINIETA);
    /// co 25 s postoju czasu kampanii pchniecie na 1,5 s (NudgeTime299 - CrashScribe nie wyrzuca z osady i nie konczy biegu).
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
            // 299r3: Before - warunek otwarcia (np. ksiega BEE po dobie gry), czekanie najwyzej BeforeMax s, potem otwarcie mimo to;
            // NoShot - widok bez wlasnego zdjecia (misja otwarta przez widok - zdjecia robi Mission299 pod nazwami <rodzaj>-<krok>)
            public Func<bool> Before;
            public float BeforeMax = 60f;
            public bool NoShot;
            public readonly List<Extra299> Extras = new List<Extra299>();
            internal string Kind { get { return Group + "-" + Name; } }
        }

        internal sealed class Extra299
        {
            public string Name;
            public Func<string> Act;          // null - zrobione; inaczej powod pominiecia
            public Func<bool> Ready;          // 299r1: null - wystarczy czas i klatki; inaczej stan musi sie potwierdzic (np. wlasciwosc mixinu BK)
            public float Wait = 1.2f;
            public bool NoOff;                // 299r1: bez pary -off (domyslnie kazdy dodatek ma -off)
        }

        private static bool _v299Shots, _v299Run, _v299Ok, _v299OffOn, _v299ExtraDone, _v299CurShot, _v299QuickOff, _v299ExtraOff;
        private static List<View299> _v299List;
        private static int _v299I = -1, _v299Wait, _v299Extra, _v299Pop, _v299Shot, _v299Skip, _v299OpenTick, _v299OpenFrame, _v299Nudge;
        private static float _v299At, _v299Begin, _v299TimeAt;
        private static double _v299Ticks;
        private static string _v299Place;
        // 299r3 (R2-69): misja otwarta przez widok (arena - walka cwiczebna, karczma) - autotest CrashScribe dalej wstrzymany, misje konczy etap widokow
        internal static bool _v299MisWant;
        private static string _v299Mis;
        private static bool _v299MisEnd, _v299MisSeen;
        private static float _v299MisAt, _v299MisEndAt;
        private static int _v299MisEndTries;
        // 299r3 recenzja (6): z 110 s - misje areny i karczmy (kroki: hud, rbm-status, esc, opcje z -off) mieszcza sie w ok. 40 s, a 2 x 110 s
        // wypychaly z budzetu etapu inne widoki
        private const float V299MisMax = 80f;
        private static int _v299BeforeFor = -1;
        private static float _v299BeforeAt;
        private static readonly HashSet<string> _v299PlaceBad = new HashSet<string>();
        private static readonly Steady623 _v299Drawn = new Steady623();
        // recenzja 299: budzet etapu liczony od miekkiego limitu biegu CrashScribe (Autotest.LimitS, Refl299.cs LimitLeft299) - najwyzej 15 min,
        // zapas 4 min na wyjazd z osady, zapis i wyjscie; bez limitu (bieg bez autotestu) 15 min
        private const float V299BudgetMax = 900f;
        private static float _v299Budget = V299BudgetMax;
        private const float V299StillMax = 25f;   // czas kampanii stoi tyle s - pchniecie (CrashScribe po 60 s postoju klika wyjscie z menu, po 10 min konczy bieg)

        private static View299 V299(string group, string name, string place, Func<string> open, Action close, float wait = 1.5f, Func<bool> ready = null, bool quick = false)
        {
            // 299r1: -off takze dla okien szybkich (ponowne otwarcie z warstwa wylaczona, etap 248)
            return new View299 { Group = group, Name = name, Place = place, Open = open, Close = close, Wait = wait, Ready = ready, Quick = quick };
        }

        private static void ViewsGameEnd299()
        {
            if (_v299OffOn) GlobalSkin299(-1);
            _v299OffOn = false; _v299QuickOff = false; _v299ExtraOff = false;
            KeepQuick299 = false;
            GlobalSkin299Reset();   // 299r3: licznik wlascicieli warstwy globalnej od zera
            _v299Mis = null; _v299MisEnd = false; _v299MisWant = false; _bee299Day = -1;
            CursorShow299();                 // 299r3: kursor ukryty na zdjecie - zawsze z powrotem
            Kit299Back("koniec gry");        // 299r3 (R2-73): ekwipunek bohatera sprzed zdjec
            PartyExtraBack624("koniec gry"); // 299r3: dolozone na zdjecie oddzialy zdjete
            if (_v299Run) HangDone299();
            CsRelease299("koniec gry");
            _v299Nudge = 0;
            _v299Shots = false; _v299Run = false; _v299Ok = false; _v299List = null; _v299I = -1; _v299Place = null; _v299PlaceBad.Clear();
            _v299Shot = 0; _v299Skip = 0;
            _v299Drawn.Reset();
            OkazjaGameEnd299();
            MissionGameEnd299();
            // 299r4: podsumowanie kontroli pikselowej, kolumna powiadomien i latki CrashScribe z powrotem
            PixSummary299("koniec gry");
            NoticeShow299 = false; NoticesBack299();
            CsAttackFreeAll299(); CsEscFree299(); PairThawAll299("koniec gry");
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
            _v299Nudge = 0; _v299TimeAt = _shotClock; _v299Ticks = -1;
            float left = LimitLeft299();
            _v299Budget = Math.Max(60f, Math.Min(V299BudgetMax, left - 240f));
            Log.Info(P299 + "budzet etapu widokow: " + (int)_v299Budget + " s (do miekkiego limitu biegu " + (left >= float.MaxValue / 2 ? "brak limitu" : (int)left + " s") + ", zapas 240 s).");
            GlobalSkin299Find();
            HangLoad299();
            CsHold299();
            Kit299Apply("widoki 299");   // 299r3 (R2-73): bohater w pelnym ekwipunku bojowym (druzyna, ekwipunek, BK postac)
            _v299QuickOff = false; _v299ExtraOff = false;
            _shotStage = 240; _shotAt = _shotClock + 1.0f;
        }

        private static void Skip299(View299 v, string why) { if (v != null && _v299List != null && _v299I >= 0 && _v299I < _v299List.Count && ReferenceEquals(v, _v299List[_v299I])) _v299CurShot = true; SkipK299(v != null ? v.Kind : "?", why); }

        /// <summary>Linia "POMINIETE &lt;nazwa&gt;: powod" - nazwa jak w nazwie zdjecia (bez raport618-), czyta ja test/sprawdz-zdjecia-299.py.</summary>
        internal static void SkipK299(string kind, string why)
        {
            if (_v299Run) _v299Skip++;   // 299r2 recenzja (9): pominiecia innych etapow (623n, menu glowne) nie licza sie do etapu widokow
            Log.Info(P299 + "POMINIETE " + kind + ": " + why + ".");
        }

        private static string PlaceMenu299(string place)
        {
            switch (place)
            {
                case "town": return "town";
                case "town-arena": return "town";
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
                // slowa "pol1" / "pol2" - pierwsza albo druga polowa spisu (dwa krotsze biegi A1/A2, gdy jeden nie miesci sie w limicie)
                bool p1 = Want299("pol1"), p2 = Want299("pol2");
                if (p1 != p2 && _v299List.Count > 1)
                {
                    int half = _v299List.Count / 2;
                    _v299List = p1 ? _v299List.GetRange(0, half) : _v299List.GetRange(half, _v299List.Count - half);
                    Log.Info(P299 + "slowo " + (p1 ? "pol1" : "pol2") + " - tylko " + (p1 ? "pierwsza" : "druga") + " polowa spisu (" + _v299List.Count + " widokow, od " + _v299List[0].Kind + ").");
                }
                Log.Info(P299 + "start widokow kampanii (etapy 240-247): " + _v299List.Count + " widokow, warstwa globalna " + (GlobalSkin299Find() ?? "BRAK") + (Want299("bezoff") ? " (bezoff)" : "") + ".");
            }
            View299 v = _v299I >= 0 && _v299I < _v299List.Count ? _v299List[_v299I] : null;
            if (Mission.Current != null && _v299Mis != null)
            {
                OwnMission299();
                return;
            }
            if (Mission.Current != null)
            {
                // misja w srodku etapu (np. scena) - czekamy, limit calego etapu i tak pilnuje; misje prowadzi CrashScribe (wznowiony do jej konca)
                CsRelease299("misja w toku");
                if (_shotClock - _v299Begin > _v299Budget) { FinishViews299("limit " + (int)_v299Budget + " s (misja w toku)", _v299CurShot ? _v299I + 1 : _v299I); return; }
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
                        _v299Pop = 0; _v299QuickOff = false; _v299ExtraOff = false;
                        KeepQuick299 = false;
                        _v299Mis = null; _v299MisWant = false;
                        _shotStage = 246; _shotAt = _shotClock + 0.5f;   // 299r1: krocej (Verify i tak ponawia powrot)
                        return;
                    case 246: Verify299(gsm, v); return;
                    case 248: QuickOffOpen299(v); return;
                    default: FinishViews299(null, 0); return;
                }
            }
            catch (Exception e)
            {
                Stumble("ViewShotStep299 etap " + _shotStage + " " + (v != null ? v.Kind : "?"), e);
                if (_v299OffOn) { GlobalSkin299(-1); _v299OffOn = false; }
                _v299QuickOff = false; _v299ExtraOff = false;
                if (_shotStage >= 242 && _shotStage <= 244 || _shotStage == 248) { Skip299(v, "wyjatek " + e.GetType().Name + " w etapie " + _shotStage); _shotStage = 245; }
                else if (_shotStage == 245 || _shotStage == 246) { _shotStage = 240; }
                else { Skip299(v, "wyjatek " + e.GetType().Name); _shotStage = 240; }
                _shotAt = _shotClock + 0.5f;
            }
        }

        private static void Next299(GameStateManager gsm)
        {
            // biezacy widok (_v299I) juz zrobiony albo pominiety - limit pomija od nastepnego
            if (_shotClock - _v299Begin > _v299Budget) { FinishViews299("limit " + (int)_v299Budget + " s etapu widokow", _v299I + 1); return; }
            CsHold299();   // 299r1: po misji w srodku etapu - CrashScribe znow wstrzymany
            // 299r1 recenzja (1, 9): druzyna w osadzie, ktorej nie wybral etap widokow (CrashScribe: town_wait_menus z czasem x4) - wyjazd i czas STOP,
            // zanim pojdzie nastepny widok (mapa bez menu miasta pod spodem; Enter624 nie bierze cudzej osady za swoja)
            if (CsHeld299 && _v299Place == null && LeaveForeign299()) { _shotAt = _shotClock + 1.0f; return; }
            // 299r1: pchniecie czasu tylko, gdy CrashScribe dziala (jego "STOI" / wyjscie z menu po 60 s); wstrzymany - bez straty 2,3 s co 25 s
            if (!CsHeld299 && NudgeTime299(gsm)) return;
            _v299I++;
            if (_v299I >= _v299List.Count) { FinishViews299(null, 0); return; }
            var v = _v299List[_v299I];
            _v299Wait = 0; _v299Extra = 0; _v299ExtraDone = false; _v299CurShot = false; _v299QuickOff = false; _v299ExtraOff = false;
            _v299RsKind = null; _v299RsRedo = false;
            _v299Drawn.Reset();
            _prime299 = null;
            // 299r1: widok, na ktorym gra zawisla w poprzednim biegu (armoury-zdjecia299-pomijane.txt) - pominiety bez otwierania
            string hung = HangSkip299(v.Kind);
            if (hung != null) { Skip299(v, hung); _shotAt = _shotClock + 0.1f; return; }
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
            // 299r3: warunek otwarcia (np. ksiega BEE po dobie gry ze sledzonymi miastami) - czekanie najwyzej BeforeMax s
            if (v.Before != null)
            {
                if (_v299BeforeFor != _v299I) { _v299BeforeFor = _v299I; _v299BeforeAt = _shotClock; }
                bool go = false;
                try { go = v.Before(); } catch (Exception e) { Stumble("Views299 warunek otwarcia " + v.Kind, e); go = true; }
                if (!go && _shotClock - _v299BeforeAt < v.BeforeMax) { _v299I--; _shotAt = _shotClock + 0.5f; return; }
                Log.Info(P299 + v.Kind + ": warunek otwarcia " + (go ? "spelniony" : "NIE spelniony w " + (int)v.BeforeMax + " s - otwarcie mimo to") + " po " + (int)(_shotClock - _v299BeforeAt) + " s.");
                StopTime299();
            }
            // 299r3 (R2-70): zwoj szybkiej informacji zostaje tylko na zdjeciu samej szybkiej informacji
            KeepQuick299 = v.Name == "szybkie-info" || v.Kind == "kampania-powiadomienie";   // 299r5 (R4-83): powiadomienie z wymuszonym zwojem
            // 299r1: kursor poza okna (dymki), czyste komunikaty, znacznik zawieszenia
            MouseAway299();
            ClearMsgs299();
            HangStart299(v.Kind);
            string r;
            try { r = v.Open != null ? v.Open() : null; }
            catch (Exception e) { Stumble("Views299 otwarcie " + v.Kind, e); r = "wyjatek " + e.GetType().Name + " przy otwarciu"; try { if (v.Close != null) v.Close(); } catch { } }
            if (r != null) { Skip299(v, r); HangDone299(); _shotAt = _shotClock + 0.3f; return; }
            _v299At = _shotClock;
            _v299OpenTick = Environment.TickCount; _v299OpenFrame = _frame623;
            _shotStage = 242; _shotAt = _shotClock + (v.Quick ? 0.1f : 0.5f);
        }

        private static string _v299MisKind;

        /// <summary>299r3: start misji z widoku (arena, karczma): misja ma zachowanie zdjec (MissionInit299 - _v299MisWant), etap widokow czeka na nia.</summary>
        private static void MisStart299(string kind)
        {
            _v299MisWant = true;
            _v299Mis = kind;
            _v299MisKind = kind;
            _v299MisEnd = false; _v299MisSeen = false;
            _v299MisAt = _shotClock; _v299MisEndTries = 0;
        }

        /// <summary>299r3: misja otwarta przez widok - autotest CrashScribe zostaje wstrzymany (w biegu B scena konczyla sie po 3-7 s, zanim
        /// powstaly scena-esc / scena-hud-off), zdjecia robi Mission299; gdy kroki misji skonczone (albo V299MisMax s) - koniec misji jak gracz:
        /// rozmowa zamknieta, na arenie w walce "Give up" (Mission.OnEndMissionResult), inaczej Mission.EndMission.</summary>
        private static void OwnMission299()
        {
            var m = Mission.Current;
            _v299MisSeen = true;
            _shotAt = _shotClock + 0.5f;
            if (_shotClock - _v299Begin > _v299Budget + 60f) { if (!_v299MisEnd) { _v299MisEnd = true; MisEnd299(m, "limit etapu widokow"); } else MisEndAgain299(m); return; }
            if (_v299MisEnd) { MisEndAgain299(m); return; }
            bool steps = _m299 != null && _m299Steps != null && _m299I >= _m299Steps.Count && _m299Phase == 0 && _m299Watching == null;
            bool noShots = _m299 == null && _shotClock - _v299MisAt > 40f;
            bool late = _shotClock - _v299MisAt > V299MisMax;
            // 299r4 (R3-84): arena - lista zabitych po 2 zabiciach; walka cwiczebna trwa do zabic (najwyzej do limitu misji)
            if (steps && !late && _m299Kind == "arena" && !_m299Done.Contains("arena-zabici") && !_m299Tried.Contains("arena-zabici")) return;
            if (!steps && !noShots && !late) return;
            _v299MisEnd = true;
            MisEnd299(m, steps ? "kroki zdjec skonczone" : noShots ? "misja bez zachowania zdjec w 40 s" : "limit " + (int)V299MisMax + " s");
        }

        /// <summary>299r3 recenzja (3): misja nie wyszla 10 s po koncu (np. "Give up" na arenie konczy walke, ale nie misje) - EndMission jeszcze raz,
        /// najwyzej 3 razy co 10 s.</summary>
        private static void MisEndAgain299(Mission m)
        {
            if (m == null || _shotClock - _v299MisEndAt < 10f || _v299MisEndTries >= 3) return;
            _v299MisEndTries++;
            _v299MisEndAt = _shotClock;
            try
            {
                Log.Info(P299 + "misja widoku " + _v299Mis + " (" + m.SceneName + ") nie wyszla 10 s po koncu - EndMission ponownie (" + _v299MisEndTries + "/3).");
                if (Campaign.Current != null && Campaign.Current.ConversationManager != null && Campaign.Current.ConversationManager.IsConversationInProgress)
                    Campaign.Current.ConversationManager.EndConversation();
                m.EndMission();
            }
            catch (Exception e) { Stumble("Views299 ponowny koniec misji widoku", e); }
        }

        private static void MisEnd299(Mission m, string why)
        {
            _v299MisEndAt = _shotClock;
            try
            {
                if (m == null) return;
                if (Campaign.Current != null && Campaign.Current.ConversationManager != null && Campaign.Current.ConversationManager.IsConversationInProgress)
                    Campaign.Current.ConversationManager.EndConversation();
                object ctrl = null;
                foreach (var b in m.MissionBehaviors) if (b != null && b.GetType().Name == "ArenaPracticeFightMissionController") { ctrl = b; break; }
                bool practice = ctrl != null && Equals(RGet299(ctrl, "IsPlayerPracticing"), true);
                Log.Info(P299 + "misja widoku " + _v299Mis + " (" + m.SceneName + ") konczona: " + why + (practice ? " - walka cwiczebna trwa: poddanie (OnEndMissionResult)" : " - wyjscie (EndMission)") + ".");
                if (practice) m.OnEndMissionResult(); else m.EndMission();
            }
            catch (Exception e) { Stumble("Views299 koniec misji widoku", e); }
        }

        /// <summary>299r3: opcja menu gry kliknieta jak przez gracza (warunek i dostepnosc jak w menu) - null; inaczej powod z lista opcji.</summary>
        internal static string ClickOption299(string optionId)
        {
            var c = Campaign.Current;
            var ctx = c != null ? c.CurrentMenuContext : null;
            if (ctx == null || ctx.GameMenu == null) return "brak menu";
            var gm = c.GameMenuManager;
            int n = gm.GetVirtualMenuOptionAmount(ctx);
            var seen = new List<string>();
            for (int i = 0; i < n; i++)
            {
                var o = gm.GetVirtualGameMenuOption(ctx, i);
                if (o == null) continue;
                bool hold = gm.GetVirtualMenuOptionConditionsHold(ctx, i), en = hold && gm.GetVirtualMenuOptionIsEnabled(ctx, i);
                seen.Add(o.IdString + (en ? "" : "(-)"));
                if (o.IdString != optionId) continue;
                if (!en) return "opcja " + optionId + " niedostepna w menu " + ctx.GameMenu.StringId;
                ctx.InvokeConsequence(i);
                return null;
            }
            return "brak opcji " + optionId + " w menu " + ctx.GameMenu.StringId + " (opcje " + string.Join(", ", seen.ToArray()) + ")";
        }

        private static string EnterPlace299(string place)
        {
            switch (place)
            {
                case "town": return Enter624(s => s.IsTown, "town");
                // 299r3 (R2-69): miasto bez turnieju (w biegu B 26.11 "Practice fight" niedostepne - w Qarth trwal turniej)
                case "town-arena": return Enter624(s => s.IsTown && s.Town != null && !s.Town.HasTournament, "town");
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
                string qk = _v299QuickOff ? v.Kind + "-off" : v.Kind;
                if (!shown)
                {
                    if (ms < 1500) { _shotAt = _shotClock + 0.05f; return; }
                    if (_v299QuickOff) SkipK299(qk, "okno nie pokazane ponownie po " + ms + " ms");
                    else Skip299(v, "okno zamkniete albo nie pokazane po " + ms + " ms (autotest CrashScribe zamyka okna gry po 1 s)");
                    QuickOffBack299();
                    _shotStage = 245; _shotAt = _shotClock + 0.1f;
                    return;
                }
                if ((frames < DrawnFrames623 || ms < DrawnMinMs623) && ms < 850) { _shotAt = _shotClock + 0.05f; return; }
                if (!Prime299("q|" + qk, true, true)) { _shotAt = _shotClock + 0.05f; return; }   // 299r1: komunikaty i kursor tuz przed zdjeciem, zdjecie w nastepnym kroku
                Log.Info(P299 + "zdjecie " + qk + " (po " + ms + " ms, " + frames + " klatek od otwarcia, ekran " + TopNote299() + (_v299QuickOff ? ", warstwa globalna wylaczona" : "") + "): " + Shot(qk) + ".");
                _v299Shot++;
                _v299CurShot = true;
                // 299r1: para -off okna szybkiego - zamkniecie, warstwa globalna wylaczona, ponowne otwarcie (etap 248)
                if (!_v299QuickOff && !v.NoOff && Off299)
                {
                    try { if (v.Close != null) v.Close(); } catch (Exception e) { Stumble("Views299 zamkniecie przed -off " + v.Kind, e); }
                    GlobalSkin299(0);
                    _v299OffOn = true;
                    _v299QuickOff = true;
                    _shotStage = 248; _shotAt = _shotClock + 0.6f;
                    return;
                }
                QuickOffBack299();
                _shotStage = 244; _v299Extra = 0; _v299ExtraDone = false; _shotAt = _shotClock + 0.3f;
                return;
            }
            // 299r4 recenzja (2, R3-84): po zdjeciu -on czekamy (do 4 s) na kontrole pikselowa; napis ReShade przy dobrym ReShade.ini - plik odrzucony
            // (".reshade-odrzucone") i TO SAMO zdjecie jeszcze raz (raz), gdy napis zniknie (bramka Prime299 czeka na ReshadeOk299)
            if (_v299RsKind != null)
            {
                int st = PixRsState299(_v299RsKind);
                if (st == 0 && _shotClock - _v299RsAt < 4f) { _shotAt = _shotClock + 0.2f; return; }
                string rk = _v299RsKind;
                _v299RsKind = null;
                if (st == 2 && PixRsRetake299 && !_v299RsRedo)
                {
                    _v299RsRedo = true;
                    _v299Shot--;
                    string bad = ShotFull299(rk);
                    try { if (bad != null && System.IO.File.Exists(bad)) System.IO.File.Move(bad, bad + ".reshade-odrzucone"); } catch (Exception e) { Stumble("Views299 odrzucenie zdjecia z napisem ReShade", e); }
                    Log.Info(P299 + "zdjecie " + rk + " z napisem ReShade - odrzucone, powtorka po zniknieciu napisu (R3-84).");
                    _prime299 = null;
                    _shotAt = _shotClock + 0.25f;
                    return;
                }
                if (st == 0) Log.Info(P299 + "kontrola zdjecia " + rk + " nie skonczyla sie w 4 s - bez czekania na wynik ReShade.");
                Take299After(v);
                return;
            }
            // 299r1: widok z warunkiem gotowosci (Ready) - zdjecie juz po 2 s, gdy warunek i 5 spokojnych klatek (dotad pelne Wait 1,5-4 s);
            // recenzja (5): nie 1 s - okna BK i ekrany z portretami / herbami / animacja wejscia potrzebuja co najmniej 2 s (Steady623 mierzy klatki, nie tresc)
            if (v.NoShot)
            {
                // 299r5 (R4-84 "misja-arena: widok nie stanal w 35 s"): misja trwa dluzej niz Wait + 10 s (walka cwiczebna do 2 zabic) - limit liczony od
                // konca misji (Ready = misja byla i juz jej nie ma), nie od otwarcia; bez misji w Wait + 10 s - POMINIETE jak dotad
                bool done = v.Ready == null || v.Ready();
                if (!done && (el < v.Wait + 10f || _v299MisSeen)) { _shotAt = _shotClock + 0.25f; return; }
                if (!done)
                {
                    Skip299(v, "misja widoku nie wystartowala w " + (int)(v.Wait + 10f) + " s (ekran " + TopNote299() + ")");
                    _shotStage = 245; _shotAt = _shotClock + 0.25f;
                    return;
                }
                Log.Info(P299 + v.Kind + ": misja skonczona po " + (int)el + " s - zdjecia w misji pod nazwami " + (_v299MisKind ?? "?") + "-*.");
                _v299CurShot = true;
                _shotStage = 245; _shotAt = _shotClock + 0.3f;
                return;
            }
            float need = v.Ready != null && v.Wait <= 2.5f ? Math.Min(v.Wait, 2.0f) : v.Wait;   // sceny 3D (rozmowa 3 s, wyglad 4 s) - pelne Wait
            // 299r4 (R3-82 "-off w innym stanie: kamera, liczebnosc"): czas kampanii STOP i kamera mapy stojaca od 0,6 s przed zdjeciem -on -
            // para -off powstaje zaraz potem w tym samym stanie
            PairFreeze299();
            bool cam = CamStill299();
            bool ready = el >= need && (v.Ready == null || v.Ready()) && _v299Ok && cam && _menuOff623 == null && _goraOffKind623 == null;   // 299r3: nie w trakcie -off karty menu / nakladki
            if (!ready)
            {
                if (el < v.Wait + 10f) { _shotAt = _shotClock + 0.25f; return; }
                bool rd = v.Ready == null || v.Ready();
                Skip299(v, "widok nie stanal w " + (int)(v.Wait + 10f) + " s (gotowy " + (rd ? "TAK" : "NIE" + (_bk299Why != null && v.Group == "bk" ? ": " + _bk299Why : "")) + ", klatki " + (_v299Ok ? "TAK" : "NIE") + (cam ? "" : ", kamera mapy w ruchu") + ", ekran " + TopNote299() + ")");
                _shotStage = 245; _shotAt = _shotClock + 0.25f;
                return;
            }
            if (v.NoShot)
            {
                // 299r3: widok misji - zdjecia zrobila Mission299 (raport618-<rodzaj>-<krok>); tu tylko koniec widoku
                Log.Info(P299 + v.Kind + ": misja skonczona po " + (int)el + " s - zdjecia w misji pod nazwami " + (_v299MisKind ?? "?") + "-*.");
                _v299CurShot = true;
                _shotStage = 245; _shotAt = _shotClock + 0.3f;
                return;
            }
            // 299r1 recenzja (8): komunikaty z otwarcia (np. bledy UIExtenderEx) czyszczone, gdy widok gotowy - zdjecie w nastepnym kroku
            if (!Prime299("v|" + v.Kind)) { _shotAt = _shotClock + 0.1f; return; }
            Log.Info(P299 + "zdjecie " + v.Kind + _v299Drawn.Note + " (ekran " + TopNote299() + "): " + Shot(v.Kind) + ".");
            _v299Shot++;
            _v299CurShot = true;
            // 299r5 (R4-85): para -off OD RAZU po -on w tym samym stanie (czas STOP, kamera stoi, menu bez zmian) - dawniej do 4 s czekania na wynik
            // kontroli ReShade miedzy zdjeciami (w tym czasie CrashScribe / gra zmienialy stan: castle-off z Esc, kryjowka - inna karta);
            // powtorka z powodu napisu ReShade tylko dla widokow bez pary (napisu ReShade nie oceniamy - Jeff)
            if (!v.NoOff && Off299) { Take299After(v); return; }
            _v299RsKind = v.Kind; _v299RsAt = _shotClock;   // 299r4 recenzja (2): wynik ReShade tego zdjecia
            _shotAt = _shotClock + 0.2f;
        }

        private static string _v299RsKind;
        private static float _v299RsAt;
        private static bool _v299RsRedo;

        /// <summary>Po zdjeciu -on widoku (i jego kontroli ReShade): para -off albo dodatki.</summary>
        private static void Take299After(View299 v)
        {
            if (!v.NoOff && Off299)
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

        /// <summary>299r1, etap 248: okno szybkie otwarte ponownie przy wylaczonej warstwie globalnej (zdjecie -off w Take299).</summary>
        private static void QuickOffOpen299(View299 v)
        {
            if (v == null) { QuickOffBack299(); _shotStage = 245; return; }
            MouseAway299();
            ClearMsgs299();
            string r;
            try { r = v.Open != null ? v.Open() : null; }
            catch (Exception e) { Stumble("Views299 ponowne otwarcie " + v.Kind, e); r = "wyjatek " + e.GetType().Name + " przy ponownym otwarciu"; }
            if (r != null)
            {
                SkipK299(v.Kind + "-off", r);
                QuickOffBack299();
                _shotStage = 245; _shotAt = _shotClock + 0.2f;
                return;
            }
            _v299At = _shotClock;
            _v299OpenTick = Environment.TickCount; _v299OpenFrame = _frame623;
            _v299Drawn.Reset();
            _shotStage = 242; _shotAt = _shotClock + 0.1f;
        }

        private static void QuickOffBack299()
        {
            if (!_v299QuickOff) return;
            _v299QuickOff = false;
            if (_v299OffOn) { GlobalSkin299(-1); _v299OffOn = false; }
        }

        private static void TakeOff299(View299 v)
        {
            float el = _shotClock - _v299At;
            if (!_v299Ok && el < 8f) { _shotAt = _shotClock + 0.25f; return; }
            if (_v299Ok && !Prime299("o|" + v.Kind)) { _shotAt = _shotClock + 0.1f; return; }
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
            string xk = v.Kind + "-" + x.Name;
            if (!_v299ExtraDone)
            {
                string hung = HangSkip299(xk);
                if (hung != null) { SkipK299(xk, hung); _v299Extra++; _shotAt = _shotClock + 0.1f; return; }
                // 299r1: kursor poza okna i czyste komunikaty przed akcja dodatku; znacznik zawieszenia na dodatek
                MouseAway299();
                ClearMsgs299();
                HangStart299(xk);
                string r;
                try { r = x.Act != null ? x.Act() : null; }
                catch (Exception e) { Stumble("Views299 dodatek " + xk, e); r = "wyjatek " + e.GetType().Name; }
                if (r != null) { SkipK299(xk, r); HangStart299(v.Kind); _v299Extra++; _shotAt = _shotClock + 0.3f; return; }
                _v299ExtraDone = true;
                _v299ExtraOff = false;
                _v299At = _shotClock;
                _v299Drawn.Reset();
                _shotAt = _shotClock + Math.Max(0.3f, x.Wait);
                return;
            }
            float el = _shotClock - _v299At;
            if (_v299ExtraOff)
            {
                // 299r1: para -off dodatku (warstwa globalna wylaczona; jak TakeOff299 - 1,2 s na odczyt klucza, potem 5 spokojnych klatek, najwyzej 8 s)
                if (el < 1.2f || !_v299Ok && el < 8f) { _shotAt = _shotClock + 0.25f; return; }
                if (_v299Ok && !Prime299("xo|" + xk)) { _shotAt = _shotClock + 0.1f; return; }
                if (_v299Ok) { Log.Info(P299 + "zdjecie " + xk + "-off (warstwa globalna wylaczona)" + _v299Drawn.Note + ": " + Shot(xk + "-off") + "."); _v299Shot++; }
                else SkipK299(xk + "-off", "stan bez warstwy nie stanal w 8 s");
                if (_v299OffOn) { GlobalSkin299(-1); _v299OffOn = false; }
                _v299ExtraOff = false;
                NextExtra299(v);
                return;
            }
            bool ok = _v299Ok && (x.Ready == null || x.Ready());
            if (!ok && el < x.Wait + 8f) { _shotAt = _shotClock + 0.25f; return; }
            if (ok && !Prime299("x|" + xk)) { _shotAt = _shotClock + 0.1f; return; }
            if (ok)
            {
                Log.Info(P299 + "zdjecie " + xk + _v299Drawn.Note + " (ekran " + TopNote299() + "): " + Shot(xk) + ".");
                _v299Shot++;
                if (!x.NoOff && Off299)
                {
                    GlobalSkin299(0);
                    _v299OffOn = true;
                    _v299ExtraOff = true;
                    _v299Drawn.Reset();
                    _v299At = _shotClock;
                    _shotAt = _shotClock + 1.2f;
                    return;
                }
            }
            else SkipK299(xk, x.Ready != null && _v299Ok ? "stan nie potwierdzony w " + (int)(x.Wait + 8f) + " s (komenda bez skutku)" : "stan nie stanal w " + (int)(x.Wait + 8f) + " s");
            NextExtra299(v);
        }

        private static void NextExtra299(View299 v)
        {
            HangStart299(v.Kind);   // dalej znacznik widoku (zamkniecie) - dodatek skonczony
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
            HangDone299();
            _shotStage = 240; _shotAt = _shotClock + 0.4f;   // 299r1: krocej
        }

        /// <summary>Recenzja 299: czas kampanii w etapie widokow prawie stoi (ekrany, menu osady bez czekania). CrashScribe po 60 s postoju klika
        /// wyjscie z menu osady (wyrzucilby nas z miasta), a po 10 min konczy bieg. Miedzy widokami: gdy czas stoi V299StillMax s - pchniecie na ok. 1,5 s
        /// (mapa: TimeControlMode StoppablePlay; osada: menu czekania osady i StartWait, jak "Wait here"), potem Stop i menu osady z powrotem.
        /// true - krok zajety (Next299 wraca pozniej do tego samego miejsca).</summary>
        private static bool NudgeTime299(GameStateManager gsm)
        {
            var c = Campaign.Current;
            if (c == null) return false;
            if (_v299Nudge == 1)
            {
                NudgeStop299();
                Log.Info(P299 + "czas kampanii pchniety (" + (_v299Place ?? "mapa") + ", " + CampaignTime.Now + ").");
                _shotAt = _shotClock + 0.8f;
                return true;
            }
            double now = CampaignTime.Now.ToMilliseconds;
            if (now != _v299Ticks) { _v299Ticks = now; _v299TimeAt = _shotClock; return false; }
            if (_shotClock - _v299TimeAt < V299StillMax) return false;
            _v299TimeAt = _shotClock;   // jedna proba na V299StillMax s, takze gdy pchniecie nic nie da
            try
            {
                if (_v299Place == null)
                {
                    if (gsm == null || !(gsm.ActiveState is MapState) || !(ScreenManager.TopScreen is SandBox.View.Map.MapScreen)) return false;
                    if (MobileParty.MainParty != null) MobileParty.MainParty.SetMoveModeHold();   // druzyna stoi - czas plynie bez marszu
                    c.TimeControlMode = CampaignTimeControlMode.StoppablePlay;
                }
                else
                {
                    string wait = _v299Place == "town" || _v299Place == "town-arena" ? "town_wait_menus" : _v299Place == "castle" ? "castle_wait_menus" : _v299Place == "village" ? "village_wait_menus" : null;
                    if (wait == null || c.GameMenuManager.GetGameMenu(wait) == null || !Go624(wait)) return false;
                    var mc = c.CurrentMenuContext;
                    if (mc != null && mc.GameMenu != null && mc.GameMenu.IsWaitMenu && !mc.GameMenu.IsWaitActive) mc.GameMenu.StartWait();
                    c.TimeControlMode = CampaignTimeControlMode.StoppablePlay;
                }
            }
            catch (Exception e) { Stumble("Views299 pchniecie czasu", e); return false; }
            _v299Nudge = 1;
            _shotAt = _shotClock + 1.5f;
            return true;
        }

        private static void NudgeStop299()
        {
            if (_v299Nudge == 0) return;
            _v299Nudge = 0;
            try
            {
                var c = Campaign.Current;
                if (c != null) c.TimeControlMode = CampaignTimeControlMode.Stop;
                if (_v299Place != null) { string menu = PlaceMenu299(_v299Place); if (Cur624() != menu) Go624(menu); }
            }
            catch (Exception e) { Stumble("Views299 koniec pchniecia", e); }
            _v299Ticks = -1;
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

        /// <summary>Koniec etapu: why != null - widoki od indeksu "from" (jeszcze nie zrobione) POMINIETE z tym powodem.</summary>
        private static void FinishViews299(string why, int from)
        {
            if (_v299OffOn) { GlobalSkin299(-1); _v299OffOn = false; }
            NudgeStop299();
            PixSummary299("koniec widokow kampanii");   // 299r4 (R3-79)
            if (why != null && _v299List != null)
                for (int i = Math.Max(0, from); i < _v299List.Count; i++) SkipK299(_v299List[i].Kind, why);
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
            HangDone299();
            KeepQuick299 = false;
            _v299Mis = null; _v299MisWant = false;
            Kit299Back("koniec widokow 299");   // 299r3 (R2-73): ekwipunek bohatera jak przed zdjeciami, zanim CrashScribe wznowi bieg
            CsRelease299(why ?? "wszystkie widoki");
            Log.Info(P299 + "widoki kampanii gotowe w " + (int)(_shotClock - _v299Begin) + " s: zdjec " + _v299Shot + ", pominietych " + _v299Skip + " (CrashScribe\\zdjecia\\raport618: raport618-<grupa>-<widok>[-<dodatek>][-off]; spis test/zdjecia-299.txt).");
            _v299Run = false;
            _v299List = null;
            _shotStage = 99; _shotAt = _shotClock + 1.0f;
        }
    }
}
