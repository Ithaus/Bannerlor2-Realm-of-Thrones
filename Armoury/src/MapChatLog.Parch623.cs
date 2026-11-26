using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>
    /// 623i - DZIENNIK NA PERGAMINIE PO PRAWEJ (klucz MCM ParchmentLog623, domyslnie TAK). Jeff: dziennik wiadomosci kampanii (lewy dolny rog, zaslanial karte menu po
    /// lewej) w stylu pergaminu kart 5, po PRAWEJ, tuz nad prawym paskiem liczb. Trzy stany: zwiniety (ostatnie 5 wiadomosci), rozwiniety (cala historia gry -
    /// do 250 linii - przewijana kolkiem i paskiem), zamkniety (tylko maly przycisk "Log" nad paskiem, z liczba nowych wiadomosci). Stan zapamietany w pliku
    /// Dokumenty\Mount and Blade II Bannerlord\Configs\Armoury-dziennik623.txt (0/1/2) - miedzy sesjami.
    /// TECHNIKA (po dekompilacji 1.4.8): wlasna warstwa Gauntlet na MapScreen (ArmParchLog623, rzad 203 - nad paskiem mapy 202, pod oknami 300+ i kartami 4500),
    /// zasilana z TYCH SAMYCH danych co dziennik gry: MPChatVM.MessageHistory (GauntletChatLogView._dataSource, MBBindingList&lt;MPChatLineVM&gt;, ChatLine + Color;
    /// w SP pojemnosc 250, najstarsza wypada). Nic nie przechwytujemy - gra dalej dodaje linie do swojej listy (InformationManager -> kolejka MPChatVM), a my co
    /// 0,25 s porownujemy referencje linii (dopisane na koncu, wypadle z poczatku; inna zmiana = przebudowa). Dziennik gry (ChatLogWidget) jest wtedy schowany
    /// (IsVisible), tylko na mapie kampanii bez okien (MapChatLog.NoWindows) i bez okna wydarzenia; gdy gracz przeglada albo pisze w dzienniku gry
    /// (IsInspectingMessages / IsTypingText) - pokazany jak zawsze. Przesuwanie ChatLogWidget gry na prawo odrzucone: jego linie gasna po 10 s (Alpha),
    /// przewijanie tylko w trybie przegladania z klawisza, rozmiar i tlo z prefabu gry - nie da sie z niego zrobic trzech stanow bez podmiany prefabu.
    /// W misjach, innych ekranach i oknach na mapie - dziennik gry dokladnie jak dotad (z zachowaniem m105, MapChatLog). NIE = dziennik gry jak przed 623i.
    /// POLOZENIE: prawa krawedz i szerokosc jak InfoBarWidget paska mapy (warstwa GauntletMapBarGlobalLayer); dol nad najwyzszym widocznym widzetem paska mapy
    /// w pasie panelu (pasek liczb, przycisk zbiorki armii, wstawki innych modow w tej warstwie) + 8; od gory odejmujemy biezace PositionYOffset paska liczb
    /// (36 zwiniety -> 0 rozwiniety), wiec panel stoi tam, gdzie konczy sie ROZWINIETY pasek - nie skacze przy rozwijaniu. Bez paska - dol 170.
    /// 623q: ekran = strona UI w pikselach (Root.SuggestedWidth/Height), NIE rozmiar korzenia (ten jest wiekszy o skale - przy 3840x2160 2x); panel zawsze
    /// przyciety do ekranu i sprawdzany po ukladzie (ParchVerify): poza ekranem - miejsce zapasowe, potem dziennik gry.
    /// Ramka w kolorze stylu paska 623c (MapBarStyle623: 0/1 atrament, 2 dab, 3 kamien, 4 mosiadz, 5 zloto na czarnym zelazie); pergamin zawsze ten sam.
    /// Kolory wiadomosci gry: jasne ciemniejsze (luminancja do 0,33), szare i biale - atrament.
    /// Bledy: licznik potkniec, po 6 dziennik na pergaminie wylaczony do konca sesji (warstwa zdjeta, dziennik gry wraca).
    /// </summary>
    internal static partial class MapChatLog
    {
        internal const string ParchMovie = "ArmParchLog623";
        private const string PP = "Dziennik na pergaminie (623i): ";
        private const int ParchRecent = 5;
        private const string ParchStateFile = "Armoury-dziennik623.txt";

        private static bool _kParch = true;
        private static bool _hiddenOurs;
        private static int _oursLogs;

        private static GauntletLayer _pLayer;
        private static GauntletMovieIdentifier _pMovie;
        private static MapScreen _pScreen;
        private static ParchLog623VM _pVm;
        private static bool _pShown, _pDead, _pDirty, _pHover;
        private static int _pState = -1, _pPhoto = -1, _pSt, _pBuilds, _pUnread, _pShownLogs, _pLastN;
        private static object _pLastSrc;
        private static PropertyInfo _pColor;
        private static bool _pColorTried;

        // pasek mapy (inna warstwa - tylko odczyt polozenia)
        private static FieldInfo _pGlobal;
        private static bool _pGlobalTried;
        private static Widget _barRoot, _barInfo, _barGather, _pHead;
        private static int _barFindAt = Environment.TickCount - 100000;
        private static string _placeNote = "-";
        private static float _plB = -1f, _plR = -1f, _plW = -1f;
        private static int _plKind = -1;

        // 623j: przewijanie rozwinietego dziennika - nowe linie na dole widoku (jak ChatLogWidget gry: ValueFloat = MaxValue)
        private static ScrollbarWidget _pBar;
        private static bool _pFollow = true;
        private static int _pToBottom;

        // 623j: powiadomienia gry (warstwa MapNotification, rzad 100 - pod nasza 203) - przesuwane, gdy panel by je zaslonil
        private static Widget _nW, _nRoot, _pPanel;
        private static float _nOrigR, _nOrigB;
        private static bool _nMoved;
        private static int _nFindAt = Environment.TickCount - 100000, _nLogs;
        private static string _nNote = "-", _nHow;

        /// <summary>Panel pergaminu (albo przycisk Log) stoi teraz na mapie - dziennik gry schowany; karta menu po lewej ma pelna wysokosc (CampMenuCard619.FitLog623).</summary>
        internal static bool ParchShown623 { get { return _pShown; } }

        private static int ParchState { get { return _pPhoto >= 0 ? _pPhoto : (_pState < 0 ? 0 : _pState); } }

        private static void ParchStumble(string where, Exception e)
        {
            _pSt++;
            if (_pSt <= 3 || _pSt % 200 == 0) Log.Error("MapChatLog.Parch623." + where + " (potkniecie " + _pSt + ")", e);
            if (_pSt >= 6 && !_pDead)
            {
                _pDead = true;
                Log.Info(PP + "6 potkniec - dziennik na pergaminie wylaczony do konca sesji, dziennik gry jak dotad.");
                try { ParchDrop(true); } catch { }
            }
        }

        // ------------------------------------------------------------ takt (z MapChatLog.Step, 4 razy na sekunde)

        /// <summary>can = mapa kampanii na wierzchu, bez okien i bez okna wydarzenia. true = panel (albo przycisk Log) pokazany - dziennik gry ma byc schowany.</summary>
        private static bool ParchStep(MapScreen ms, bool can)
        {
            if (_pDead) return false;
            try
            {
                if (_pScreen != null && !ReferenceEquals(_pScreen, MapScreen.Instance)) ParchDrop(false);   // inny MapScreen (nowa kampania bez OnGameEnd) - stara warstwa zapomniana
                if (_plGaveUp) ParchGaveUpRetry();   // Recenzja 623q: poddanie tylko do zmiany rozmiaru strony (albo nowej warstwy)
                bool want = _kParch && can && ms != null && _viewOk && _vmOk && !_plGaveUp;   // 623q: dziennik poza ekranem nawet w miejscu zapasowym - dziennik gry
                IList hist = null;
                if (want)
                {
                    object view = _pCurrent.GetValue(null, null);
                    object vm = view != null ? _fData.GetValue(view) : null;
                    hist = vm != null ? _pHist.GetValue(vm, null) as IList : null;
                    if (hist == null) want = false;
                }
                if (!want) { ParchHide(); return false; }
                if (_pLayer == null && !ParchBuild(ms)) return false;
                ParchScroll();
                ParchSync(hist);
                ParchPlace(ms);
                if (!_pVm.IsShown)
                {
                    _pVm.IsShown = true;
                    if (++_pShownLogs <= 3) Log.Info(PP + "pokazany (" + StateName(ParchState) + ", " + _placeNote + ", linii gry " + hist.Count + ") - dziennik gry schowany (" + _pShownLogs + ". raz w sesji).");
                }
                _pShown = true;
                return true;
            }
            catch (Exception e) { ParchStumble("Step", e); ParchHide(); return false; }
        }

        private static void ParchHide()
        {
            _pShown = false;
            var vm = _pVm;
            if (vm != null && vm.IsShown) vm.IsShown = false;
            if (_pHover) { _pHover = false; ParchTip623.Hide(); }
            NotifRestore();
        }

        private static string StateName(int s) { return s == 1 ? "rozwiniety" : s == 2 ? "zamkniety" : "zwiniety"; }

        // ------------------------------------------------------------ warstwa

        private static bool ParchBuild(MapScreen ms)
        {
            string prefab = MapVillageTooltip.ModulePath("GUI", "Prefabs", ParchMovie + ".xml");
            if (prefab == null || !File.Exists(prefab))
            {
                _pDead = true;
                Log.Info(PP + "BRAK prefabu GUI\\Prefabs\\" + ParchMovie + ".xml - dziennik gry jak dotad do konca sesji.");
                return false;
            }
            if (_pState < 0) _pState = LoadParchState();
            var vm = new ParchLog623VM();
            var layer = new GauntletLayer("ArmParchLog623", 203, false);
            GauntletMovieIdentifier movie;
            try
            {
                layer.InputRestrictions.SetInputRestrictions(false, InputUsageMask.Mouse);
                ms.AddLayer(layer);
                movie = layer.LoadMovie(ParchMovie, vm);
            }
            catch
            {
                try { if (ms.HasLayer(layer)) ms.RemoveLayer(layer); } catch { }
                try { vm.OnFinalize(); } catch { }
                throw;
            }
            if (movie == null)
            {
                try { if (ms.HasLayer(layer)) ms.RemoveLayer(layer); } catch { }
                try { vm.OnFinalize(); } catch { }
                _pDead = true;
                Log.Info(PP + "LoadMovie " + ParchMovie + " = null - dziennik gry jak dotad do konca sesji.");
                return false;
            }
            _pLayer = layer; _pMovie = movie; _pScreen = ms; _pVm = vm;
            _pLastSrc = null; _pLastN = -1; _pUnread = 0; _pDirty = true;
            _barRoot = null; _barInfo = null; _barGather = null; _barFindAt = Environment.TickCount - 100000;
            _pBar = null; _pPanel = null; _pOpen = null; _pFollow = true; _pToBottom = 2; _plKind = -1;
            _pLines = null; _pFitU = -1f;   // 623v
            _plSafe = false; _plOff = 0; _plRectKey = null; _plGaveUp = false; _plKeyOk = false;   // 623q: nowa warstwa - znow miejsce z pomiaru paska (Recenzja 623q: i bez poddania)
            vm.SetState(ParchState);
            ParchStyle();
            _pBuilds++;
            Log.Info(PP + "warstwa " + ParchMovie + " na mapie (" + _pBuilds + ". raz w sesji), stan " + StateName(ParchState) + " (plik stanu " + ParchStateFile + ").");
            return true;
        }

        /// <summary>Zdejmuje warstwe (koniec kampanii, wylaczenie po potknieciach). screenAlive - ekran mapy jeszcze zyje (usuwamy z niego warstwe).</summary>
        private static void ParchDrop(bool screenAlive)
        {
            var layer = _pLayer; var movie = _pMovie; var vm = _pVm; var scr = _pScreen;
            _pLayer = null; _pMovie = null; _pVm = null; _pScreen = null; _pShown = false;
            _barRoot = null; _barInfo = null; _barGather = null; _pHead = null; _pBar = null; _pPanel = null; _pOpen = null; _pLines = null;
            _pRos.Clear(); _pRosRoot = null;
            if (_pHover) { _pHover = false; ParchTip623.Hide(); }
            try { NotifRestore(); } catch (Exception e) { Log.Error("MapChatLog.Parch623.Drop (powiadomienia)", e); }
            _nW = null; _nRoot = null; _nFindAt = Environment.TickCount - 100000;
            try
            {
                if (layer != null && screenAlive && scr != null && ReferenceEquals(MapScreen.Instance, scr) && !layer.IsFinalized)
                {
                    if (movie != null) layer.ReleaseMovie(movie);
                    if (scr.HasLayer(layer)) scr.RemoveLayer(layer);
                }
            }
            catch (Exception e) { Log.Error("MapChatLog.Parch623.Drop", e); }
            try { if (vm != null) vm.OnFinalize(); } catch { }
        }

        // ------------------------------------------------------------ linie

        private static void ParchSync(IList hist)
        {
            var vm = _pVm;
            int n = hist.Count;
            object last = n > 0 ? hist[n - 1] : null;
            int st = ParchState;
            if (vm.State != st)
            {
                vm.SetState(st); _pDirty = true;
                if (st == 1) { _pFollow = true; _pToBottom = 2; }   // 623j: rozwiniecie - widok na najnowszych liniach (dwa takty: po ukladzie MaxValue juz nowy)
            }
            if (!_pDirty && n == _pLastN && ReferenceEquals(last, _pLastSrc)) return;
            // nowe linie od ostatniego taktu (do licznika przycisku Log)
            if (_pLastSrc != null && !ReferenceEquals(last, _pLastSrc))
            {
                int j = -1;
                for (int i = n - 1; i >= 0; i--) if (ReferenceEquals(hist[i], _pLastSrc)) { j = i; break; }
                // 623j: ostatniej znanej linii nie ma (gra wyczyscila i napelnila historie - SetMessageHistoryCapacity, ChatHistoryFilterToggled) - liczymy tylko przyrost
                int added = 0;
                if (j >= 0) { for (int i = j + 1; i < n; i++) if (!ParchHidden(hist[i])) added++; }   // 623v: linie debugowe BEE nie licza sie jako nowe
                else if (_pLastN >= 0 && n > _pLastN) added = n - _pLastN;
                if (st == 2) _pUnread += added;
            }
            if (st != 2) _pUnread = 0;
            _pLastSrc = last; _pLastN = n;
            _pDirty = false;
            // 623v: nasz widok bez linii debugowych innego moda ("[BEE INFO] ..." z Bannerlord Expanded) - historia gry i dziennik gry bez zmian
            var view = _pView;
            view.Clear();
            int hid = 0;
            for (int i = 0; i < n; i++) { object o = hist[i]; if (ParchHidden(o)) hid++; else view.Add(o); }
            _pHidBee = hid;
            hist = view; n = view.Count;
            vm.OpenText = _pUnread > 0 ? "Log " + (_pUnread > 99 ? "99+" : _pUnread.ToString()) : "Log";   // 623s2: przycisk szerokosci tabliczki zbiorki (69)
            vm.IsEmpty = n == 0;
            // zwiniety: ostatnie 5 (male - przebudowa przy kazdej zmianie)
            var rec = vm.Recent;
            int from = Math.Max(0, n - ParchRecent);
            bool same = rec.Count == n - from;
            for (int i = 0; same && i < rec.Count; i++) if (!ReferenceEquals(rec[i].Src, hist[from + i])) same = false;
            if (!same)
            {
                rec.Clear();
                for (int i = from; i < n; i++) rec.Add(MakeLine(hist[i]));
            }
            // rozwiniety: cala historia gry tylko w tym stanie (inaczej lista pusta - bez 250 ukrytych napisow)
            var all = vm.All;
            if (st != 1) { if (all.Count > 0) all.Clear(); return; }
            int c0 = all.Count;
            object l0 = c0 > 0 ? all[c0 - 1].Src : null;
            int p = -1;
            if (all.Count > 0 && n > 0)
                for (int i = 0; i < all.Count; i++) if (ReferenceEquals(all[i].Src, hist[0])) { p = i; break; }
            bool ok = all.Count == 0 || p >= 0;
            if (ok && p > 0) for (int i = 0; i < p; i++) all.RemoveAt(0);
            if (ok)
                for (int i = 0; i < all.Count; i++)
                    if (i >= n || !ReferenceEquals(all[i].Src, hist[i])) { ok = false; break; }
            if (!ok) all.Clear();
            for (int i = all.Count; i < n; i++) all.Add(MakeLine(hist[i]));
            // 623j: nowa linia na koncu, a gracz byl na dole listy - po ukladzie (nastepny takt) widok znow na dole
            object l1 = all.Count > 0 ? all[all.Count - 1].Src : null;
            if (_pFollow && !ReferenceEquals(l0, l1) && _pToBottom < 1) _pToBottom = 1;
        }

        /// <summary>623j: przewijanie rozwinietego dziennika. ScrollablePanel z InnerPanel VerticalAlignment=Bottom: przesuniecie = MaxValue - ValueFloat, wiec
        /// ValueFloat 0 = najstarsze linie, a nowa linia podnosi MaxValue i zostaje pod widokiem. Jak ChatLogWidget gry: ValueFloat = MaxValue - w takcie PO
        /// ukladzie (MaxValue liczy ScrollablePanel w OnLateUpdate; ustawienie w tym samym wywolaniu dotyczyloby starego MaxValue). Gracz przewinal w gore - zostaje.</summary>
        private static void ParchScroll()
        {
            var vm = _pVm;
            if (vm == null || vm.State != 1 || ParchState != 1) return;
            var ctx = _pLayer != null ? _pLayer.UIContext : null;
            Widget root = ctx != null ? ctx.Root : null;
            if (root == null) return;
            var bar = _pBar;
            if (bar == null || !IsUnder(bar, root)) { bar = root.FindChild("ArmLog623Bar", true) as ScrollbarWidget; _pBar = bar; }
            if (bar == null) return;
            if (_pToBottom > 0)
            {
                _pToBottom--;
                if (bar.IsVisible && bar.MaxValue > 0f) bar.ValueFloat = bar.MaxValue;
                _pFollow = true;
                return;
            }
            // pasek schowany (AutoHideScrollBars) = cala historia miesci sie w widoku - nowa linia, ktora go wlaczy, ma byc widoczna
            _pFollow = !bar.IsVisible || bar.ValueFloat >= bar.MaxValue - 2f;
        }

        // 623v: linie dziennika gry pomijane w dzienniku na pergaminie (tylko nasz widok)
        private const string BeeTag623 = "[BEE INFO]";
        private static readonly List<object> _pView = new List<object>();
        private static int _pHidBee;

        /// <summary>623v: linia debugowa BEE ("[BEE INFO] ...", Bannerlord Expanded) - nie pokazujemy jej na pergaminie.</summary>
        private static bool ParchHidden(object src)
        {
            if (src == null || _pLine == null) return false;
            string t;
            try { t = _pLine.GetValue(src, null) as string; } catch { return false; }
            if (t == null) return false;
            int i = 0;
            while (i < t.Length && char.IsWhiteSpace(t[i])) i++;
            if (t.Length - i >= BeeTag623.Length && string.CompareOrdinal(t, i, BeeTag623, 0, BeeTag623.Length) == 0) return true;
            // 623w (Jeff: "ukryj"): ostrzezenie ROT o kolejnosci modow ("Game Model Error: Please move ROT below ...") - znane z audytu 14.10 (AM, kosmetyka,
            // lancuchy modeli laczy Armoury); tylko nasz widok
            return t.Length - i >= RotOrderTag623.Length && string.CompareOrdinal(t, i, RotOrderTag623, 0, RotOrderTag623.Length) == 0
                && t.IndexOf("move ROT below", i, StringComparison.Ordinal) >= 0;
        }

        private const string RotOrderTag623 = "Game Model Error:";

        private static ParchLog623LineVM MakeLine(object src)
        {
            string text = null;
            Color c = new Color(1f, 1f, 1f, 1f);
            try
            {
                if (_pLine != null) text = _pLine.GetValue(src, null) as string;
                if (!_pColorTried)
                {
                    _pColorTried = true;
                    var pc = src != null ? AccessTools2Color(src.GetType()) : null;
                    _pColor = pc != null && pc.PropertyType == typeof(Color) ? pc : null;
                }
                if (_pColor != null) c = (Color)_pColor.GetValue(src, null);
            }
            catch (Exception e) { ParchStumble("MakeLine", e); }
            return new ParchLog623LineVM(src, text ?? "", Ink(c));
        }

        private static PropertyInfo AccessTools2Color(Type t)
        {
            return t.GetProperty("Color", BindingFlags.Public | BindingFlags.Instance);
        }

        /// <summary>Kolor gry na pergamin: szary i bialy (mala roznica kanalow) - atrament #3B2614; kolorowy - ten sam odcien, przyciemniony do luminancji 0,33.</summary>
        internal static Color Ink(Color c)
        {
            float r = c.Red, g = c.Green, b = c.Blue;
            float mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b));
            if (mx - mn < 0.15f) return new Color(0x3B / 255f, 0x26 / 255f, 0x14 / 255f, 1f);
            float lum = 0.299f * r + 0.587f * g + 0.114f * b;
            float f = lum > 0.33f ? 0.33f / lum : 1f;
            if (mx * f > 0.8f) f = 0.8f / mx;   // czysta czerwien i blekit - nie jaskrawe na pergaminie
            return new Color(r * f, g * f, b * f, 1f);
        }

        // ------------------------------------------------------------ polozenie (nad paskiem liczb)

        // 623q: pilnowanie, ze dziennik jest NA EKRANIE (zdjecia 3840x2160 z 19.11: dol 1187 i prawy brzeg 1924 jednostek - panel nad gorna krawedzia ekranu)
        private const float SafeRight = 4f, SafeBottom = 170f, PanelMinU = 260f;
        private static int _plOff, _plRectLogs;
        private static bool _plSafe, _plGaveUp;
        private static string _plRect = "-", _plRectKey;
        // Recenzja 623q: ostatni prostokat jako liczby (napisy tylko przy zmianie) i rozmiar strony przy poddaniu
        private static bool _plKeyOk;
        private static int _plKState, _plKL, _plKR, _plKB, _plKW, _plKH;
        private static float _plGaveW, _plGaveH;

        /// <summary>Recenzja 623q: po poddaniu (dziennik gry) - gdy strona UI zmienila rozmiar (rozdzielczosc, okno), probujemy znow od pomiaru paska.</summary>
        private static void ParchGaveUpRetry()
        {
            var ctx = _pLayer != null ? _pLayer.UIContext : null;
            Widget root = ctx != null ? ctx.Root : null;
            float W, H; string src;
            if (root == null || !PagePx(root, out W, out H, out src)) return;
            if (Math.Abs(W - _plGaveW) < 1f && Math.Abs(H - _plGaveH) < 1f) return;
            _plGaveUp = false; _plSafe = false; _plOff = 0; _plRectKey = null; _plKeyOk = false;
            Log.Info(PP + "623q: strona UI ma nowy rozmiar (" + F0(W) + "x" + F0(H) + " px, przy poddaniu " + F0(_plGaveW) + "x" + F0(_plGaveH) + ") - dziennik na pergaminie znow probuje.");
        }

        /// <summary>623q: rozmiar strony UI w PIKSELACH - przestrzen, w ktorej leza nasze widzety i widzety paska mapy. PULAPKA (dekompilacja 1.4.8): korzen
        /// UIContext (ctx.Root) ma SuggestedWidth/Height = TwoDimensionContext.Width/Height, czyli PIKSELE strony wpisane jako JEDNOSTKI, a rozmiar Fixed
        /// liczy sie razy skala - korzen jest wiekszy od ekranu o skale (3840x2160, skala 2: 7680x4320; 2560x1440: 3413x1920; 1080p: bez roznicy). Filmy
        /// (GauntletMovie._movieRootNode) maja ScaledSuggestedWidth = strona w pikselach i to jest ekran. Strona = Root.SuggestedWidth/Height; zapas -
        /// rozdzielczosc ekranu razy UsableArea (TwoDimensionEnginePlatform tak liczy strone).</summary>
        private static bool PagePx(Widget root, out float W, out float H, out string src)
        {
            W = root.SuggestedWidth; H = root.SuggestedHeight; src = "strona UI";
            if (W >= 100f && H >= 100f) return true;
            try
            {
                var ua = ScreenManager.UsableArea;
                W = TaleWorlds.Engine.Screen.RealScreenResolutionWidth * ua.X;
                H = TaleWorlds.Engine.Screen.RealScreenResolutionHeight * ua.Y;
                src = "rozdzielczosc ekranu";
            }
            catch { W = 0f; H = 0f; }
            return W >= 100f && H >= 100f;
        }

        private static void ParchPlace(MapScreen ms)
        {
            var vm = _pVm;
            var ctx = _pLayer != null ? _pLayer.UIContext : null;
            Widget root = ctx != null ? ctx.Root : null;
            if (root == null) return;
            float W, H; string pageSrc;
            if (!PagePx(root, out W, out H, out pageSrc)) return;
            float k = UnitPx(root, ctx);
            if (k < 0.05f) k = 1f;
            float Wu = W / k, Hu = H / k;   // ekran w jednostkach UI (1920x1080 przy 16:9 i UIScale 1, takze przy 2560x1440 i 3840x2160)
            if (_barRoot == null || !BarAlive())
            {
                _barRoot = null; _barInfo = null; _barGather = null;
                if (unchecked(Environment.TickCount - _barFindAt) >= 2000)
                {
                    _barFindAt = Environment.TickCount;
                    _barRoot = FindBarRoot();
                    _barInfo = _barRoot != null ? _barRoot.FindChild("InfoBarWidget", true) : null;
                    _barGather = _barRoot != null ? _barRoot.FindChild("MapGatherArmyButton", true) : null;   // jedzie razem z paskiem liczb (VisualDefinition GatherArmyButton)
                }
            }
            float width = 500f, right = SafeRight, bottom = SafeBottom;
            float infoOff = 0f;
            int kind = 0;
            if (_plSafe) kind = 4;
            else if (_barRoot != null)
            {
                // pasek mapy: ta sama strona w pikselach (warstwa globalna, ten sam ekran i skala) - polozenia z sumy Left/Top od widzetu do korzenia
                float barX = 0f, barY = 0f;
                for (Widget p = _barRoot.ParentWidget; p != null; p = p.ParentWidget) { barX += p.Left; barY += p.Top; }
                if (_barInfo != null && _barInfo.IsVisible)
                {
                    float ix = 0f; int n = 0;
                    for (Widget p = _barInfo; p != null && n < 64; p = p.ParentWidget, n++) ix += p.Left;
                    float iw = _barInfo.Right - _barInfo.Left;
                    width = Clamp(iw / k, 420f, 560f);
                    right = Math.Max(0f, (W - (ix + iw)) / k);   // 623s2: prawy brzeg = prawy brzeg paska liczb i tabliczki zbiorki (bez +4)
                    infoOff = Math.Max(0f, _barInfo.PositionYOffset);
                }
                float spanL = W - (right + width) * k;
                float top = H;
                int seen = 0;
                Widget topW = null;
                _scanR = W;
                Scan(_barRoot, barX, barY, spanL, W, H, 0, ref top, ref seen, ref topW);
                // 623w (Jeff: "log przesun w lewo i nizej, wypelnic miejsce na lewo od znacznika z mieczami"): zwiniety i rozwiniety dziennik stoi NA LEWO
                // od tabliczki zbiorki armii (prawy brzeg = lewy brzeg tabliczki + 6), dol z pasa bez tabliczki - zwykle gora paska liczb, wiec nizej o wysokosc
                // tabliczki. Najpierw przesuniecie calego panelu w lewo; gdy w nowym pasie stoi cos wyzszego niz pasek liczb (np. ramka zegara) - ta sama lewa
                // krawedz co dotad i wezszy panel (min. 360). Przycisk Log zamknietego dziennika zostaje na tabliczce.
                _plBeside = false;
                float plL, plR;
                if (ParchState != 2 && top < H && GatherPlateX(out plL, out plR) && plR > W - right * k - 2f)
                {
                    float nr = (W - plL) / k + 6f;
                    float shift = nr - right;
                    if (shift > 0f && shift < 200f)
                    {
                        float[] widths = { width, width - shift };
                        foreach (float tw in widths)
                        {
                            if (tw < 360f) continue;
                            float t2 = H; int s2 = 0; Widget w2 = null;
                            _scanR = W - nr * k;
                            Scan(_barRoot, barX, barY, W - (nr + tw) * k, W, H, 0, ref t2, ref s2, ref w2);
                            bool r2 = w2 != null && _barInfo != null && IsUnder(w2, _barInfo);
                            if (t2 < H && r2 && t2 >= top - 0.5f)
                            {
                                right = nr; width = tw; top = t2; topW = w2; _plBeside = true;
                                break;
                            }
                        }
                    }
                }
                _scanR = W;
                if (top < H)
                {
                    // 623j: zapas na rozwiniecie tylko, gdy najwyzszy jest pasek liczb albo przycisk zbiorki (jada razem); inny widzet (wstawka, skora 623c) stoi
                    bool rides = topW != null && ((_barInfo != null && IsUnder(topW, _barInfo)) || (_barGather != null && IsUnder(topW, _barGather)));
                    float reserveTop = top - (rides ? infoOff : 0f) * k;
                    bottom = (H - reserveTop) / k + 16f;   // 299r3 (R2-16): 16 j. nad paskiem (bylo 8)
                    kind = rides ? 1 : 2;
                }
                else kind = 3;
            }
            // 623q: zawsze caly na ekranie - szerokosc najwyzej ekran - 8, prawy brzeg 0..(ekran - szerokosc), dol 0..(ekran - 260: zwiniety panel i najnizszy
            // rozwiniety - naglowek 30 + lista 160 + ramka - mieszcza sie nad nim)
            string clamp = "";
            float maxW = Math.Max(200f, Wu - 8f);
            if (width > maxW) { width = maxW; clamp += " szerokosc"; }
            float rMax = Math.Max(0f, Wu - width);
            if (right > rMax || right < 0f) { right = Clamp(right, 0f, rMax); clamp += " prawy brzeg"; }
            float bMax = Math.Max(0f, Hu - PanelMinU);
            if (bottom > bMax || bottom < 0f) { bottom = Clamp(bottom, 0f, bMax); clamp += " dol"; }
            // 623u (zdjecie at-623t dziennik623-zamkniety: tabliczka "Log" wisiala nad mapa ok. 8 jednostek nad zakladka z mieczami - zapas 8 i zapas na
            // rozwiniecie paska liczb liczone jak dla panelu): zamkniety dziennik - przycisk Log stoi NA tabliczce zbiorki, dol = jej gora z ukladu poprzedniej
            // klatki (co 0,25 s, takze gdy pasek liczb sie rozwija i tabliczka jedzie w gore). Bez widocznej tabliczki - jak dotad.
            bool docked = false;
            float plateTop;
            if (ParchState == 2 && (kind == 1 || kind == 2) && GatherPlateTop(out plateTop))
            {
                float pb = (H - plateTop) / k;
                if (pb >= 0f && pb <= bMax) { bottom = pb; docked = true; }
            }
            if (kind != _plKind || Math.Abs(bottom - _plB) >= 1f || Math.Abs(right - _plR) >= 1f || Math.Abs(width - _plW) >= 1f)
            {
                _plKind = kind; _plB = bottom; _plR = right; _plW = width;
                _placeNote = (kind == 1 || kind == 2
                    ? "nad paskiem mapy (dol " + F0(bottom) + (docked ? " - przycisk Log na tabliczce zbiorki" : _plBeside ? " - na lewo od tabliczki zbiorki" : kind == 1 ? " z zapasem na rozwiniecie" : " nad widzetem stalym") + ", prawy brzeg " + F0(right) + ", szerokosc " + F0(width) + ")"
                    : kind == 3 ? "pasek mapy bez widzetow w pasie panelu - dol " + F0(bottom)
                    : kind == 4 ? "miejsce zapasowe (dol " + F0(bottom) + ", prawy brzeg " + F0(right) + ") - pomiar paska dal miejsce poza ekranem"
                    : "bez paska mapy - dol " + F0(bottom))
                    + "; ekran " + F0(Wu) + "x" + F0(Hu) + " jedn. = " + F0(W) + "x" + F0(H) + " px (" + pageSrc + ", skala " + k.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ")"
                    + (clamp.Length > 0 ? ", przyciete do ekranu:" + clamp : "");
            }
            // 623s2: rozwiniety panel zostawia nad soba miejsce na powiadomienia gry (prawy brzeg, NAD dziennikiem - nie w lewo nad mapa): co najmniej 130,
            // a przy kilku powiadomieniach ich zajeta wysokosc + 16 (z pomiaru poprzedniego taktu, ParchNotif)
            float topRoom = ParchState == 1 ? Math.Max(130f, _nOccU + 16f) : 130f;
            float avail = Hu - bottom - topRoom;
            vm.OpenWidth = GatherTileU(k);
            vm.PanelWidth = width;
            vm.RightMargin = right;
            vm.BottomMargin = bottom;
            float maxBody = Clamp(avail - 44f, 160f, 560f);
            vm.BodyHeight = ParchState == 1 ? ParchFitBody(root, k, maxBody) : maxBody;
            ParchStyle();
            ParchNotif(ms, root, k, H, right, ParchState == 2 ? vm.OpenWidth : width);
            ParchVerify(root, k, W, H);
        }

        private static Widget _pOpen;

        // 623v: rozwiniety dziennik wysoki jak jego tresc (od jednej linii do wysokosci z miejsca nad paskiem) - przy kilku wiadomosciach bez pustego pergaminu nad nimi
        private const float BodyMinU = 40f, BodyPadU = 13f;   // ScrollablePanel MarginTop 5 + MarginBottom 6 + 2 zapasu (bez paska przewijania przy zaokragleniu)
        private static Widget _pLines;
        private static float _pFitU = -1f;

        /// <summary>623v: wysokosc listy rozwinietego dziennika = wysokosc linii (ArmLog623Lines, CoverChildren - mierzona z ukladu poprzedniej klatki, nie zalezy
        /// od wysokosci okna) + marginesy, najwyzej maxBody (dotychczasowa stala wysokosc). Dol panelu stoi (VerticalAlignment Bottom), rosnie gora. Bez pomiaru
        /// (pierwsza klatka po rozwinieciu) - ostatni pomiar, a bez niego maxBody jak dotad.</summary>
        private static float ParchFitBody(Widget root, float k, float maxBody)
        {
            var vm = _pVm;
            if (vm == null) return maxBody;
            if (vm.All.Count == 0) return BodyMinU;
            var w = _pLines;
            if (w == null || !IsUnder(w, root)) { w = root.FindChild("ArmLog623Lines", true); _pLines = w; }
            if (w != null)
            {
                float h = w.Bottom - w.Top;
                if (h > 2f) _pFitU = h / k;
            }
            if (_pFitU <= 0f) return maxBody;
            return Clamp(_pFitU + BodyPadU, BodyMinU, maxBody);
        }

        /// <summary>623q: rzeczywisty prostokat panelu (albo przycisku "Log" w stanie zamknietym) z ukladu poprzedniej klatki, w pikselach strony. Poza ekranem
        /// przez 3 takty (0,75 s) - miejsce zapasowe (prawy brzeg 4, dol 170 jednostek); poza ekranem takze tam - dziennik na pergaminie schowany do konca
        /// sesji i dziennik gry z powrotem (nigdy bez zadnego dziennika). Log prostokata w jednostkach i pikselach przy kazdej zmianie miejsca (do 8 razy).</summary>
        private static void ParchVerify(Widget root, float k, float W, float H)
        {
            Widget w;
            if (ParchState == 2)
            {
                w = _pOpen;
                if (w == null || !IsUnder(w, root)) { w = root.FindChild("ArmLog623Open", true); _pOpen = w; }
            }
            else
            {
                w = _pPanel;
                if (w == null || !IsUnder(w, root)) { w = root.FindChild("ArmLog623Panel", true); _pPanel = w; }
            }
            if (w == null || !w.IsVisible) return;
            float ww = w.Right - w.Left, hh = w.Bottom - w.Top;
            if (ww < 2f || hh < 2f) return;   // jeszcze bez ukladu
            float x = 0f, y = 0f; int n = 0;
            for (Widget p = w; p != null && n < 64; p = p.ParentWidget, n++) { x += p.Left; y += p.Top; }
            bool on = x >= -2f && y >= -2f && x + ww <= W + 2f && y + hh <= H + 2f;
            if (on)
            {
                _plOff = 0;
                // klucz bez gory panelu (wysokosc zwinietego zmienia sie z dlugoscia wiadomosci); Recenzja 623q: porownanie liczb, napisy tylko przy zmianie
                int kl = (int)Math.Round(x / k), kr = (int)Math.Round((x + ww) / k), kb = (int)Math.Round((y + hh) / k), kw = (int)Math.Round(W), kh = (int)Math.Round(H);
                if (_plKeyOk && _plKState == ParchState && _plKL == kl && _plKR == kr && _plKB == kb && _plKW == kw && _plKH == kh) return;
                _plKeyOk = true; _plKState = ParchState; _plKL = kl; _plKR = kr; _plKB = kb; _plKW = kw; _plKH = kh;
                string rect = ParchRectText(x, y, ww, hh, k, W, H);
                _plRect = rect;
                string key = ParchState + "|" + kl + "|" + kr + "|" + kb + "|" + kw + "|" + kh;
                if (key != _plRectKey)
                {
                    _plRectKey = key;
                    if (++_plRectLogs <= 8) Log.Info(PP + "623q: na ekranie - " + rect + ", " + _placeNote + ".");
                }
                return;
            }
            _plKeyOk = false;
            string rectOff = ParchRectText(x, y, ww, hh, k, W, H);
            _plRect = rectOff;
            if (++_plOff < 3) return;
            _plOff = 0;
            if (!_plSafe)
            {
                _plSafe = true;
                Log.Info(PP + "623q: POZA EKRANEM (" + rectOff + "; " + _placeNote + ") - miejsce zapasowe: prawy brzeg " + F0(SafeRight) + ", dol " + F0(SafeBottom) + " jednostek.");
                return;
            }
            _plGaveUp = true; _plGaveW = W; _plGaveH = H;
            Log.Info(PP + "623q: POZA EKRANEM takze w miejscu zapasowym (" + rectOff + ") - dziennik na pergaminie schowany do zmiany rozmiaru strony albo nowej warstwy, dziennik gry z powrotem.");
        }

        private static string ParchRectText(float x, float y, float ww, float hh, float k, float W, float H)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return (ParchState == 2 ? "przycisk Log" : "panel") + " x " + F0(x / k) + ".." + F0((x + ww) / k) + " y " + F0(y / k) + ".." + F0((y + hh) / k)
                   + " jedn. = x " + F0(x) + ".." + F0(x + ww) + " y " + F0(y) + ".." + F0(y + hh) + " px (ekran " + F0(W) + "x" + F0(H) + " px, skala " + k.ToString("0.###", inv) + ")";
        }

        // ------------------------------------------------------------ powiadomienia gry (prawy brzeg, nad paskiem) - 623j

        /// <summary>Kolumna powiadomien gry (SandBox MapNotificationUI: ListPanel MapNotificationWidget, prawa krawedz, MarginBottom 310, szerokosc 300) w warstwie
        /// "MapNotification" (rzad 100) lezy POD naszym panelem (203) - bez tego panel by ja zaslanial i lapal klikniecia. 623s2: we WSZYSTKICH stanach kolumna
        /// zostaje przy prawej krawedzi i idzie NAD dziennik (zwiniety, rozwiniety, przycisk Log), gdy jego gora siega ponad jej dol - nigdy w lewo nad mape
        /// (623j przesuwal ja przy rozwinietym w lewo od panelu: medalion na tabliczkach osad). Dol kolumny przyciety tak, zeby zajete powiadomienia (pomiar
        /// dzieci "Notifications", nie stala wysokosc 560 listy) mieszcily sie pod gora ekranu; rozwiniety panel zostawia na nie miejsce (ParchPlace, _nOccU).</summary>
        private static void ParchNotif(MapScreen ms, Widget root, float k, float H, float right, float width)
        {
            Widget nw = NotifWidget(ms);
            if (nw == null) { _nNote = "powiadomienia gry: bez widzetu (nic nie ruszane)"; _nOccU = 0f; return; }
            int st = ParchState;
            float Hu = H / k;
            _nOccU = NotifOccupiedU(nw, k);
            float wantR = _nOrigR, wantB = _nOrigB;
            string how = "na swoim miejscu";
            Widget pan;
            if (st != 2)
            {
                pan = _pPanel;
                if (pan == null || !IsUnder(pan, root)) { pan = root.FindChild("ArmLog623Panel", true); _pPanel = pan; }
            }
            else
            {
                pan = _pOpen;
                if (pan == null || !IsUnder(pan, root)) { pan = root.FindChild("ArmLog623Open", true); _pOpen = pan; }
            }
            if (pan != null && pan.IsVisible && pan.Bottom - pan.Top > 2f)
            {
                float y = 0f; int n = 0;
                for (Widget p = pan; p != null && n < 64; p = p.ParentWidget, n++) y += p.Top;
                float topU = (H - y) / k;                               // gora panelu (przycisku), jednostki od dolu ekranu
                float colW = Math.Max(300f, (nw.Right - nw.Left) / k);
                bool overX = right + width > _nOrigR && right < _nOrigR + colW;
                if (overX && topU > _nOrigB + 1f)
                {
                    wantB = topU + 8f;
                    how = st == 1 ? "nad rozwinietym dziennikiem" : st == 2 ? "nad przyciskiem Log" : "nad zwinietym dziennikiem";
                    float maxB = Hu - _nOccU - 4f;                      // zajete powiadomienia caly czas pod gora ekranu
                    if (wantB > maxB) { wantB = Math.Max(_nOrigB, maxB); how += " (przyciete do gory ekranu)"; }
                }
            }
            if (Math.Abs(nw.MarginRight - wantR) > 0.5f) nw.MarginRight = wantR;
            if (Math.Abs(nw.MarginBottom - wantB) > 0.5f) nw.MarginBottom = wantB;
            _nMoved = Math.Abs(wantR - _nOrigR) > 0.5f || Math.Abs(wantB - _nOrigB) > 0.5f;
            if (how != _nHow)
            {
                _nHow = how;
                _nNote = "powiadomienia gry " + how + " (prawy " + F0(wantR) + ", dol " + F0(wantB) + ", zajete " + F0(_nOccU) + "; w grze " + F0(_nOrigR) + "/" + F0(_nOrigB) + ")";
                if (++_nLogs <= 8) Log.Info(PP + _nNote + ".");
            }
        }

        private static float _nOccU;

        /// <summary>623s2: wysokosc zajeta przez widoczne powiadomienia (jednostki): od dolu kolumny do gory najwyzszego widocznego dziecka listy "Notifications"
        /// (uklada od dolu, stala wysokosc 560) albo napisu "+N" nad nia. Bez powiadomien 0.</summary>
        private static float NotifOccupiedU(Widget nw, float k)
        {
            float top = 0f; int n = 0;
            for (Widget p = nw; p != null && n < 64; p = p.ParentWidget, n++) top += p.Top;
            float bottom = top + (nw.Bottom - nw.Top), minTop = bottom;
            for (int i = 0; i < nw.ChildCount; i++)
            {
                var c = nw.GetChild(i);
                if (c == null || !c.IsVisible) continue;
                float cy = top + c.Top;
                if (c.Id == "Notifications")
                {
                    for (int j = 0; j < c.ChildCount; j++)
                    {
                        var it = c.GetChild(j);
                        if (it == null || !it.IsVisible || it.Bottom - it.Top < 2f) continue;
                        if (cy + it.Top < minTop) minTop = cy + it.Top;
                    }
                }
                else if (c.Bottom - c.Top >= 2f && cy < minTop) minTop = cy;
            }
            return Math.Max(0f, (bottom - minTop) / k);
        }

        /// <summary>623u: gora tabliczki zbiorki armii (przycisk w MapGatherArmyButton - przy stylu paska zadokowany na sznurze, MapBarSkin623.ArmyPlate)
        /// w pikselach strony z ukladu poprzedniej klatki (suma Top do korzenia - Top zawiera PositionYOffset). false - brak widocznej tabliczki.</summary>
        private static bool GatherPlateTop(out float top)
        {
            top = 0f;
            var g = _barGather;
            if (g == null || !g.IsVisible) return false;
            // Recenzja 623u: przycisk w ukladzie gry siedzi +2/+2 w tle 95x70 ze skosna podstawka (MapBar.xml) - puste tlo tylko w stylu paska.
            // W wygladzie gry dol przycisku Log = gora tla zbiorki, nie przycisku (inaczej Log wchodzi ok. 26 jedn. w podstawke).
            if (!MapBarSkin623.ArmyPlateHidden623)
            {
                if (g.Bottom - g.Top < 2f) return false;
                int m = 0;
                for (Widget p = g; p != null && m < 64; p = p.ParentWidget, m++) top += p.Top;
                return true;
            }
            for (int i = 0; i < g.ChildCount; i++)
            {
                var b = g.GetChild(i) as ButtonWidget;
                if (b == null || !b.IsVisible || b.Bottom - b.Top < 2f) continue;
                int n = 0;
                for (Widget p = b; p != null && n < 64; p = p.ParentWidget, n++) top += p.Top;
                return true;
            }
            return false;
        }

        /// <summary>623s2: szerokosc przycisku "Log" = szerokosc tabliczki zbiorki armii (przycisk w MapGatherArmyButton, gra 69), te same krawedzie.</summary>
        private static float GatherTileU(float k)
        {
            var g = _barGather;
            if (g != null)
            {
                for (int i = 0; i < g.ChildCount; i++)
                {
                    var b = g.GetChild(i) as ButtonWidget;
                    if (b == null) continue;
                    float w = b.Right - b.Left;
                    if (w > 2f) return Clamp(w / k, 56f, 120f);
                    if (b.SuggestedWidth > 2f) return Clamp(b.SuggestedWidth, 56f, 120f);
                }
            }
            return 69f;
        }

        private static Widget NotifWidget(MapScreen ms)
        {
            var w = _nW;
            if (w != null)
            {
                var layer = ms.FindLayer<GauntletLayer>("MapNotification");
                var r = layer != null && layer.UIContext != null ? layer.UIContext.Root : null;
                if (r != null && ReferenceEquals(r, _nRoot) && IsUnder(w, r)) return w;
                NotifRestore();
                _nW = null; _nRoot = null; _nHow = null;
            }
            if (unchecked(Environment.TickCount - _nFindAt) < 2000) return null;
            _nFindAt = Environment.TickCount;
            var gl = ms.FindLayer<GauntletLayer>("MapNotification");
            var root = gl != null && gl.UIContext != null ? gl.UIContext.Root : null;
            w = root != null ? root.FindChild("MapNotificationWidget", true) : null;
            if (w == null) return null;
            _nW = w; _nRoot = root; _nOrigR = w.MarginRight; _nOrigB = w.MarginBottom; _nMoved = false; _nHow = null;
            return w;
        }

        /// <summary>Powiadomienia gry z powrotem na miejsce z prefabu gry (panel schowany, zamkniety, klucz NIE, koniec kampanii).</summary>
        private static void NotifRestore()
        {
            var w = _nW;
            if (w == null || !_nMoved) return;
            _nMoved = false;
            w.MarginRight = _nOrigR;
            w.MarginBottom = _nOrigB;
            if (_nHow != null && _nHow != "na swoim miejscu" && ++_nLogs <= 6) Log.Info(PP + "powiadomienia gry z powrotem na miejscu z gry (" + F0(_nOrigR) + "/" + F0(_nOrigB) + ").");
            _nHow = "na swoim miejscu";
            _nNote = "powiadomienia gry na swoim miejscu";
        }

        private static float Clamp(float v, float lo, float hi) { return v < lo ? lo : v > hi ? hi : v; }

        /// <summary>Piksele na jednostke UI: z naglowka panelu (Fixed 30) - ScaledSuggestedHeight / SuggestedHeight; zapas CustomScale.</summary>
        private static float UnitPx(Widget root, UIContext ctx)
        {
            var head = _pHead;
            if (head == null || !IsUnder(head, root)) { head = root.FindChild("ArmLog623Head", true); _pHead = head; }
            if (head != null && head.SuggestedHeight > 1f && head.ScaledSuggestedHeight > 1f) return head.ScaledSuggestedHeight / head.SuggestedHeight;
            float sc = ctx.CustomScale;
            return sc > 0.05f ? sc : 1f;
        }

        /// <summary>Najwyzsza gorna krawedz widocznego widzetu paska mapy w pasie panelu [spanL, W] i w dolnej czesci ekranu (gora ponizej 45% wysokosci,
        /// wysokosc ponizej polowy ekranu). Kontenery na caly ekran tylko przechodzimy.</summary>
        private static void Scan(Widget w, float px, float py, float spanL, float W, float H, int depth, ref float top, ref int seen, ref Widget topW)
        {
            if (w == null || !w.IsVisible || seen > 3000) return;
            // Recenzja 623m: choragwie stylu 1 to ozdoba pod widzetami gry - nie podnosza dziennika (ekrany wezsze niz 16:9 przy konflikcie przesuniecia srodka)
            string wid = w.Id;
            if (wid != null && wid.StartsWith("ArmBar623Pennant", StringComparison.Ordinal)) return;
            seen++;
            float gx = px + w.Left, gy = py + w.Top;
            float ww = w.Right - w.Left, hh = w.Bottom - w.Top;
            // 623q: przy stylu paska tlo zbiorki armii (95x70) jest bez obrazka - liczy sie tabliczka-przycisk w nim, nie puste tlo
            bool skipSelf = wid == "MapGatherArmyButton" && MapBarSkin623.ArmyPlateHidden623;
            if (!skipSelf && ww > 2f && hh > 2f && hh < 0.5f * H && gy > 0.45f * H && gy < H && gx + ww > spanL && gx < _scanR && gy < top) { top = gy; topW = w; }
            if (depth >= 10) return;
            int cc = w.ChildCount;
            for (int i = 0; i < cc; i++)
            {
                var c = w.GetChild(i);
                // Recenzja 623q: w pustym tle zbiorki tylko tabliczka-przycisk - HintWidget gry rozciagniety na cale tlo 95x70 dawal gore tla
                if (skipSelf && !(c is ButtonWidget)) continue;
                Scan(c, gx, gy, spanL, W, H, depth + 1, ref top, ref seen, ref topW);
            }
        }

        private static bool BarAlive()
        {
            if (_barRoot == null) return false;
            try
            {
                Widget r = FindBarRootCached();
                return r != null && ReferenceEquals(r, _barRoot) && (_barInfo == null || IsUnder(_barInfo, _barRoot));
            }
            catch { return false; }
        }

        private static float _scanR = float.MaxValue;
        private static bool _plBeside;

        /// <summary>623w: lewy i prawy brzeg tabliczki zbiorki armii w pikselach strony (przycisk w MapGatherArmyButton; w wygladzie gry cale tlo).</summary>
        private static bool GatherPlateX(out float left, out float right)
        {
            left = 0f; right = 0f;
            var g = _barGather;
            if (g == null || !g.IsVisible) return false;
            Widget t = g;
            if (MapBarSkin623.ArmyPlateHidden623)
            {
                t = null;
                for (int i = 0; i < g.ChildCount; i++)
                {
                    var b = g.GetChild(i) as ButtonWidget;
                    if (b != null && b.IsVisible && b.Right - b.Left > 2f) { t = b; break; }
                }
                if (t == null) return false;
            }
            float w = t.Right - t.Left;
            if (w < 2f) return false;
            int n = 0;
            for (Widget p = t; p != null && n < 64; p = p.ParentWidget, n++) left += p.Left;
            right = left + w;
            return true;
        }

        private static bool IsUnder(Widget w, Widget root)
        {
            Widget p = w;
            for (int i = 0; i < 48 && p != null; i++) { if (ReferenceEquals(p, root)) return true; p = p.ParentWidget; }
            return false;
        }

        private static GlobalLayer _barLayer;

        private static Widget FindBarRootCached()
        {
            var gl = _barLayer;
            var layer = gl != null ? gl.Layer as GauntletLayer : null;
            var ctx = layer != null ? layer.UIContext : null;
            return ctx != null ? ctx.Root : null;
        }

        /// <summary>Korzen warstwy paska mapy (GauntletMapBarGlobalLayer albo pochodna - Naval) z ScreenManager._globalLayers - jak MapBarSkin623.FindRoot.</summary>
        private static Widget FindBarRoot()
        {
            _barLayer = null;
            if (!_pGlobalTried)
            {
                _pGlobalTried = true;
                _pGlobal = typeof(ScreenManager).GetField("_globalLayers", BindingFlags.Static | BindingFlags.NonPublic);
                if (_pGlobal == null) Log.Info(PP + "pole ScreenManager._globalLayers nie istnieje - panel bez pomiaru paska (dol 170).");
            }
            if (_pGlobal == null) return null;
            var list = _pGlobal.GetValue(null) as IEnumerable;
            if (list == null) return null;
            foreach (var o in list)
            {
                var gl = o as GlobalLayer;
                if (gl == null) continue;
                bool bar = false;
                Type t = gl.GetType();
                for (int i = 0; i < 8 && t != null && !bar; i++, t = t.BaseType) bar = t.Name == "GauntletMapBarGlobalLayer";
                if (!bar) continue;
                _barLayer = gl;
                return FindBarRootCached();
            }
            return null;
        }

        /// <summary>Kolor ramki wedlug stylu paska mapy 623c (zdjecie stylu autotestu tez).</summary>
        // 623j: kolory ramek liczone raz (indeks = styl 623c; 0 i 1 - Off i pergamin heraldyczny, 2 dab i zelazo, 3 kamien zamkowy, 4 skora i mosiadz, 5 czarne zelazo i zloto)
        private static readonly Color[] FrameColors623 =
        {
            Color.ConvertStringToColor("#4A2E18FF"), Color.ConvertStringToColor("#4A2E18FF"), Color.ConvertStringToColor("#5B3A1EFF"),
            Color.ConvertStringToColor("#4A4844FF"), Color.ConvertStringToColor("#6A4322FF"), Color.ConvertStringToColor("#1C1A18FF"),
            Color.ConvertStringToColor("#2B2724FF"),  // 299: styl B - czarne zelazo (6 C1: ramy czarnego zelaza)
            Color.ConvertStringToColor("#0D0D11FF"), Color.ConvertStringToColor("#1C1A18FF"), Color.ConvertStringToColor("#2B2724FF")   // 299r1: 7 B4 obsydian, 8 B2 dab i zelazo, 9 skora i zelazo
        };
        private static readonly Color[] LineColors623 =
        {
            Color.ConvertStringToColor("#4A2E1848"), Color.ConvertStringToColor("#4A2E1848"), Color.ConvertStringToColor("#3A241070"),
            Color.ConvertStringToColor("#4A484470"), Color.ConvertStringToColor("#A07A30B0"), Color.ConvertStringToColor("#B08A3AC0"),
            Color.ConvertStringToColor("#3A2814A0"),  // 299r1: 6 C1 - ciemna linia atramentu (jak listwa makiety C1)
            Color.ConvertStringToColor("#C9A23FC0"), Color.ConvertStringToColor("#7A5C2CB0"), Color.ConvertStringToColor("#8A6A2EB0")   // 7 zlota intarsja, 8 mosiadz ciemny, 9 mosiezna listwa
        };

        // 623s2: styl 1 jak panele paska - ciemny obrys, zloty sznur, brazowa linia wewnatrz, rozety w rogach (kolory z tla zbiorki stylu 1, army_bg.png)
        private static readonly Color Ink1 = Color.ConvertStringToColor("#2E1C0EFF"), Cord1 = Color.ConvertStringToColor("#C9A453FF"), Line1 = Color.ConvertStringToColor("#705639C8");
        private static readonly List<Widget> _pRos = new List<Widget>();
        private static Widget _pRosRoot;
        private static int _pRosFindAt = Environment.TickCount - 100000;
        private static readonly Color Paper623 = Color.ConvertStringToColor("#EBDDB6FC");
        private static readonly string[] RosIds623 = { "ArmLog623RosTL", "ArmLog623RosTR", "ArmLog623RosBL", "ArmLog623RosBR", "ArmLog623OpenRosTL", "ArmLog623OpenRosTR", "ArmLog623OpenRosBL", "ArmLog623OpenRosBR" };

        private static void ParchStyle()
        {
            var vm = _pVm;
            if (vm == null) return;
            int s;
            try { s = MapBarSkin623.Wanted; } catch { s = 1; }
            if (s < 0 || s >= FrameColors623.Length) s = 0;
            Sprite ros = null;
            try { ros = s == 1 ? MapBarSkin623.LogRosette623 : null; } catch { ros = null; }
            if (s == 1)
            {
                vm.FrameColor = Ink1; vm.CordColor = Cord1; vm.LineColor = Line1;
            }
            else
            {
                // Recenzja 623s2: w stylach 2-5 warstwa sznura w kolorze papieru - ramka stylu 2 jedn. i linia na starym miejscu, jak przed 623s2.
                vm.FrameColor = FrameColors623[s]; vm.CordColor = Paper623; vm.LineColor = LineColors623[s];
            }
            ParchRosettes(ros);
            vm.ShowRosettes = ros != null;
        }

        /// <summary>623s2: rozety rogow (ArmLog623Ros* w panelu i przycisku Log) - sprite z atlasu stylu 1 (MapBarSkin623.LogRosette623); przy innym stylu schowane
        /// (ShowRosettes), sprite zostaje do nastepnego stylu 1.</summary>
        private static void ParchRosettes(Sprite ros)
        {
            if (ros == null) return;
            var ctx = _pLayer != null ? _pLayer.UIContext : null;
            Widget root = ctx != null ? ctx.Root : null;
            if (root == null) return;
            // Recenzja 623s2: nowe szukanie tylko przy zmianie korzenia; pusta lista ponawiana najwyzej co 2 s (bez 8 rekurencyjnych FindChild co takt).
            if (!ReferenceEquals(root, _pRosRoot) || (_pRos.Count == 0 && unchecked(Environment.TickCount - _pRosFindAt) >= 2000))
            {
                _pRos.Clear(); _pRosRoot = root; _pRosFindAt = Environment.TickCount;
                foreach (var id in RosIds623)
                {
                    var w = root.FindChild(id, true);
                    if (w != null) _pRos.Add(w);
                }
            }
            for (int i = 0; i < _pRos.Count; i++) if (!ReferenceEquals(_pRos[i].Sprite, ros)) _pRos[i].Sprite = ros;
        }

        // ------------------------------------------------------------ przyciski (z VM, w ticku UI gry)

        internal static void ParchSet(int state, string how)
        {
            try
            {
                if (_pPhoto >= 0) return;   // zdjecia autotestu - stan wymuszony
                if (state == _pState) return;
                int was = ParchState;
                _pState = state;
                _pDirty = true;
                SaveParchState(state);
                Log.Info(PP + StateName(was) + " -> " + StateName(state) + " (" + how + ").");
                ParchNow();
            }
            catch (Exception e) { ParchStumble("Set", e); }
        }

        /// <summary>Od razu po kliknieciu (bez czekania na takt): lista i stan w VM.</summary>
        private static void ParchNow()
        {
            if (_pVm == null || !_viewOk || !_vmOk) return;
            object view = _pCurrent.GetValue(null, null);
            object vm = view != null ? _fData.GetValue(view) : null;
            var hist = vm != null ? _pHist.GetValue(vm, null) as IList : null;
            if (hist != null) ParchSync(hist);
        }

        internal static void ParchHover(string text)
        {
            if (string.IsNullOrEmpty(text)) { if (_pHover) { _pHover = false; ParchTip623.Hide(); } return; }
            _pHover = true;
            ParchTip623.Show(text);
        }

        // ------------------------------------------------------------ plik stanu (Dokumenty, nie folder gry)

        private static string ParchStatePath()
        {
            var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            return Path.Combine(Path.Combine(Path.Combine(docs, "Mount and Blade II Bannerlord"), "Configs"), ParchStateFile);
        }

        private static int LoadParchState()
        {
            try
            {
                string p = ParchStatePath();
                if (!File.Exists(p)) return 0;
                string t = File.ReadAllText(p).Trim();
                int v;
                if (int.TryParse(t, out v) && v >= 0 && v <= 2) return v;
            }
            catch (Exception e) { Log.Info(PP + "plik stanu nieczytelny (" + e.GetType().Name + ") - zwiniety."); }
            return 0;
        }

        private static int _saveFails;

        private static void SaveParchState(int v)
        {
            try
            {
                string p = ParchStatePath();
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                File.WriteAllText(p, v.ToString());
            }
            catch (Exception e) { if (++_saveFails <= 3) Log.Info(PP + "zapis stanu do pliku nieudany (" + e.GetType().Name + ") - stan tylko do konca sesji."); }
        }

        // ------------------------------------------------------------ autotest zdjec (StewardReport618.Log623)

        /// <summary>Zdjecia: stan wymuszony 0/1/2 bez zapisu do pliku; -1 = stan gracza.</summary>
        internal static void ParchPhotoState623(int s)
        {
            _pPhoto = s;
            _pDirty = true;
            try { ParchNow(); } catch (Exception e) { ParchStumble("PhotoState", e); }
        }

        internal static string ParchPhotoNote623()
        {
            var vm = _pVm;
            return "klucz ParchmentLog623 " + (_kParch ? "TAK" : "NIE") + ", " + (_pDead ? "WYLACZONY (potkniecia/brak prefabu)" : _pShown ? "pokazany" : "niepokazany")
                   + ", stan " + StateName(ParchState) + ", linii zwinietych " + (vm != null ? vm.Recent.Count : 0) + ", rozwinietych " + (vm != null ? vm.All.Count : 0)
                   + " (623v: wysokosc listy " + (vm != null ? F0(vm.BodyHeight) : "-") + ", tresc " + F0(_pFitU) + ", linii BEE pominietych teraz " + _pHidBee + ")"
                   + ", " + _placeNote + ", 623q: " + _plRect + (_plGaveUp ? " - PODDANY (dziennik gry)" : _plSafe ? " - miejsce zapasowe" : "")
                   + ", dziennik gry " + (_hiddenOurs ? "schowany" : "widoczny") + ", " + _nNote;
        }

        internal static bool ParchOn623 { get { return _kParch && !_pDead; } }

        private static void ParchReset()
        {
            _pPhoto = -1;
            ParchDrop(true);
            _pShownLogs = 0; _oursLogs = 0;
        }
    }

    /// <summary>623i: jedna wiadomosc dziennika na pergaminie (tekst gry i kolor przyciemniony na pergamin). Src - linia gry (MPChatLineVM), tylko do porownan.</summary>
    public sealed class ParchLog623LineVM : ViewModel
    {
        internal readonly object Src;
        private readonly string _text;
        private readonly Color _color;

        internal ParchLog623LineVM(object src, string text, Color color) { Src = src; _text = text; _color = color; }

        [DataSourceProperty] public string Text { get { return _text; } }
        [DataSourceProperty] public Color Color { get { return _color; } }
    }

    /// <summary>623i: VM warstwy ArmParchLog623 (MapChatLog.Parch623).</summary>
    public sealed class ParchLog623VM : ViewModel
    {
        private bool _shown, _collapsed = true, _expanded, _closed, _empty = true;
        private float _w = 500f, _r = 4f, _b = 150f, _h = 360f;
        private string _open = "Log";
        private float _ow = 69f;
        private bool _ros;
        private Color _cord = Color.ConvertStringToColor("#4A2E18FF");
        private Color _frame = Color.ConvertStringToColor("#4A2E18FF"), _line = Color.ConvertStringToColor("#4A2E1848");
        private readonly MBBindingList<ParchLog623LineVM> _recent = new MBBindingList<ParchLog623LineVM>();
        private readonly MBBindingList<ParchLog623LineVM> _all = new MBBindingList<ParchLog623LineVM>();

        internal int State { get { return _closed ? 2 : _expanded ? 1 : 0; } }

        internal void SetState(int s)
        {
            IsCollapsed = s == 0; IsExpanded = s == 1; IsClosed = s == 2;
            OnPropertyChangedWithValue(IsPanelOpen, "IsPanelOpen");
        }

        [DataSourceProperty] public MBBindingList<ParchLog623LineVM> Recent { get { return _recent; } }
        [DataSourceProperty] public MBBindingList<ParchLog623LineVM> All { get { return _all; } }

        [DataSourceProperty] public bool IsShown { get { return _shown; } set { if (value != _shown) { _shown = value; OnPropertyChangedWithValue(value, "IsShown"); } } }
        [DataSourceProperty] public bool IsCollapsed { get { return _collapsed; } set { if (value != _collapsed) { _collapsed = value; OnPropertyChangedWithValue(value, "IsCollapsed"); } } }
        [DataSourceProperty] public bool IsExpanded { get { return _expanded; } set { if (value != _expanded) { _expanded = value; OnPropertyChangedWithValue(value, "IsExpanded"); } } }
        [DataSourceProperty] public bool IsClosed { get { return _closed; } set { if (value != _closed) { _closed = value; OnPropertyChangedWithValue(value, "IsClosed"); } } }
        [DataSourceProperty] public bool IsPanelOpen { get { return !_closed; } }
        [DataSourceProperty] public bool IsEmpty { get { return _empty; } set { if (value != _empty) { _empty = value; OnPropertyChangedWithValue(value, "IsEmpty"); } } }
        [DataSourceProperty] public string OpenText { get { return _open; } set { if (value != _open) { _open = value ?? "Log"; OnPropertyChangedWithValue(_open, "OpenText"); } } }

        [DataSourceProperty] public float PanelWidth { get { return _w; } set { if (Math.Abs(value - _w) > 0.5f) { _w = value; OnPropertyChangedWithValue(value, "PanelWidth"); } } }
        [DataSourceProperty] public float RightMargin { get { return _r; } set { if (Math.Abs(value - _r) > 0.5f) { _r = value; OnPropertyChangedWithValue(value, "RightMargin"); } } }
        [DataSourceProperty] public float BottomMargin { get { return _b; } set { if (Math.Abs(value - _b) > 0.5f) { _b = value; OnPropertyChangedWithValue(value, "BottomMargin"); } } }
        [DataSourceProperty] public float BodyHeight { get { return _h; } set { if (Math.Abs(value - _h) > 0.5f) { _h = value; OnPropertyChangedWithValue(value, "BodyHeight"); } } }
        [DataSourceProperty] public Color FrameColor { get { return _frame; } set { if (value != _frame) { _frame = value; OnPropertyChangedWithValue(value, "FrameColor"); } } }
        [DataSourceProperty] public Color CordColor { get { return _cord; } set { if (value != _cord) { _cord = value; OnPropertyChangedWithValue(value, "CordColor"); } } }
        [DataSourceProperty] public bool ShowRosettes { get { return _ros; } set { if (value != _ros) { _ros = value; OnPropertyChangedWithValue(value, "ShowRosettes"); } } }
        [DataSourceProperty] public float OpenWidth { get { return _ow; } set { if (Math.Abs(value - _ow) > 0.5f) { _ow = value; OnPropertyChangedWithValue(value, "OpenWidth"); } } }
        [DataSourceProperty] public Color LineColor { get { return _line; } set { if (value != _line) { _line = value; OnPropertyChangedWithValue(value, "LineColor"); } } }

        public void ExecuteToggle() { MapChatLog.ParchSet(_expanded ? 0 : 1, _expanded ? "przycisk zwin" : "przycisk rozwin"); MapChatLog.ParchHover(null); }
        public void ExecuteClose() { MapChatLog.ParchSet(2, "przycisk zamknij"); MapChatLog.ParchHover(null); }
        public void ExecuteOpen() { MapChatLog.ParchSet(0, "przycisk Log"); MapChatLog.ParchHover(null); }
        public void ExecuteHoverToggle() { MapChatLog.ParchHover(_expanded ? "Fold the log back to the last few messages." : "Unfold the whole log - scroll with the mouse wheel or the bar on the right."); }
        public void ExecuteHoverClose() { MapChatLog.ParchHover("Close the log. A small Log button stays above the bar; it counts the new messages."); }
        public void ExecuteHoverOpen() { MapChatLog.ParchHover("Open the message log."); }
        public void ExecuteHoverEnd() { MapChatLog.ParchHover(null); }
    }
}
