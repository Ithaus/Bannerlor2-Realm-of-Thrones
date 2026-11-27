using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.GauntletUI.Layout;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>
    /// 623c - DOLNY PASEK MAPY W 5 STYLACH (klucz MCM MapBarStyle623: 0 = Off - wyglad gry, 1 pergamin heraldyczny - domyslnie, 2 dab i zelazo, 3 kamien
    /// zamkowy, 4 skora i mosiadz, 5 czarne zelazo i zloto). Obrazki: Images/Pasek623 (krok 623b, BarSkinAssets623).
    /// DROGA - SAM KOD, BEZ WSTAWEK PREFABU I BEZ MIXINOW (jak ramka dziennika MapChatLog): co 0,5 s szukamy warstwy paska (ScreenManager._globalLayers, typ
    /// GauntletMapBarGlobalLayer albo pochodny - Naval), a w jej drzewie widzetow po Id: MapBar (lewa nawigacja), CenterPanel (zegar - takze TimePanel Better
    /// Time, ten sam Id), InfoBarWidget (prawe liczby), ArmLaunch619 (nasze przyciski, wstawka 619e), MapGatherArmyButton. Zmiany:
    ///  - tla: nowe widzety-tla z trzech wycinkow (rog, srodek rozciagany, rog) wstawione PRZED lewa nawigacja i pasem 619 (rysowane pod nimi) oraz jako pierwsze
    ///    dziecko InfoBarWidget (jedzie z jego animacja rozwijania); stare sprite'y tla (mapbar_left_canvas, mapbar_left_frame, mapbar_center_frame,
    ///    mapbar_right_frame) zdjete z widzetow i zapamietane;
    ///  - ikony: warstwy pedzli fabryki MapBar.Left.Icons / MapBar.Left.Button.Backgrounds / MapBar.Right.Icons dostaja sprite'y stylu (tla przyciskow z rozmiarem
    ///    ORYGINALU - IconOffsetButtonWidget co klatke bierze z nich rozmiar przycisku, wiec przyciski nie zmieniaja wielkosci), potem prywatne UpdateIcon kazdego
    ///    IconBrushWidget (kopiuje sprite do wlasnego pedzla). Warstwy, ktorych styl nie zna (przyciski i liczby innych modow), zostaja z wlasna ikona; tlo
    ///    przycisku nawigacji dostaje kazdy przycisk (takze AI Influence i flota Naval). Komendy, podpowiedzi, kropki powiadomien - nietkniete (te same widzety);
    ///  - pedzle sklonowane w widzetach (przyciski biegu, obwodka tarczy, data, strzalka, zbiorka armii, przyciski nawigacji - stany najechany/wcisniety): wlasny
    ///    klon WSTAWIONY w miejsce klonu widzetu (pole BrushWidget._clonedBrush); Off = dawny klon z powrotem (atrybuty prefabu jak Brush.FontSize zostaja);
    ///  - liczby prawego paska: NormalColor / WarningColor widzetu (pergamin - ciemny atrament);
    ///  - uklad srodka: data po lewej od tarczy, bieg czasu po prawej, a nasze przyciski Army/Fleet i Ledger/Camp jako dwie kolumny po bokach - symetrycznie wokol
    ///    tarczy (pas 619 przesuniety i ulozony pionowo). Tarcza (dzien i noc gry) zostaje na srodku, na niej obwodka stylu.
    /// Kazda zmieniona wartosc ma zapis; Off (albo koniec gry) przywraca dokladnie stan gry i usuwa nasze widzety. Przy Off kod nic nie szuka i nic nie zmienia.
    /// Przeladowanie filmu (AI Influence, nowy MapScreen) - zapamietane widzety odpinaja sie od korzenia: zapomniane, styl nakladany na nowe drzewo.
    /// Bledy: licznik potkniec, po 8 styl sie wycofuje (Off do konca sesji).
    /// </summary>
    internal static class MapBarSkin623
    {
        internal const string P = "Pasek mapy (623c): ";

        // ------------------------------------------------------------ klucz (z MCM na zywo, jak 623a)
        private static int _live = 1;
        private static int _liveAt = Environment.TickCount - 100000;
        private static bool _mcmBroken;
        private static int _photo = -1;            // autotest zdjec: wymuszony styl (-1 = ustawienie gracza)
        private static int _liveOrn = 2;           // 623m: ozdobniki stylu 1 (klucz MapBarOrnaments623): 0 brak, 1 sam sznur, 2 arras + sznur (domyslnie), 3 arras + sznur + choragwie
        private static int _photoOrn = -1;         // 623m: autotest zdjec - wymuszone ozdobniki (-1 = ustawienie gracza)

        internal static int Wanted
        {
            get
            {
                // 299r5 (kryt-r4 R4-80): style 1-5 i ich ozdobniki wycofane CALKIEM - takze wymuszone przez autotest zdjec (pasek623-1..5, -orn0..3 pokazywaly
                // obce materialy); 1-5 rysowane jak 6 (C1, domyslny). Zostaja 0 (Off) i 6-9.
                if (_photo >= 0) return _photo >= 1 && _photo < StylB299.Style ? StylB299.Style : _photo;
                Refresh();
                return _live;
            }
        }

        /// <summary>623m: ozdobniki stylu 1 (0..3). Inne style ich nie maja - dla nich zawsze 0 (zmiana klucza przy stylu 2-5 niczego nie przeladowuje).</summary>
        internal static int WantedOrn(int style)
        {
            if (style != 1) return 0;
            if (_photoOrn >= 0) return _photoOrn;
            Refresh();
            return _liveOrn;
        }

        private static void Refresh()
        {
            if (unchecked(Environment.TickCount - _liveAt) < 500) return;
            _liveAt = Environment.TickCount;
            var s = Settings.Current;
            int v = s != null ? s.MapBarStyle623 : 1;
            int o = s != null ? s.MapBarOrnaments623 : 2;
            if (!_mcmBroken)
            {
                try { McmKey(ref v, ref o); }
                catch (Exception e) { _mcmBroken = true; Stumble("Wanted (MCM)", e); }
            }
            _live = v < 0 || v > StylB299.LastB ? 0 : v;   // 299r1: 6..9 = rodzina B
            // 299r3 (kryt-r2 R2-16): style 1-5 (cienkie nowoczesne ikony, tapiseria) wycofane z wyboru - Jeff wybiera z czterech stylow B (6 C1 domyslny,
            // 7 B4, 8 B2, 9 stara skora); zapisany 1-5 dziala jak 6. Autotest (PhotoStyle) dalej moze wymusic 1-5 do porownan.
            if (_live >= 1 && _live < StylB299.Style)
            {
                if (!_retiredLogged) { _retiredLogged = true; Log.Info(P + "styl paska " + _live + " wycofany z wyboru (299r3) - pasek w stylu " + StylB299.Style + "."); }
                _live = StylB299.Style;
            }
            _liveOrn = o < 0 || o > 3 ? 2 : o;
        }

        private static bool _retiredLogged;

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void McmKey(ref int v, ref int o)
        {
            var i = McmSettings.Instance;
            if (i == null) return;
            var d = i.MapBarStyle623;
            if (d != null) v = d.SelectedIndex;
            var e = i.MapBarOrnaments623;
            if (e != null) o = e.SelectedIndex;
        }

        /// <summary>Autotest zdjec: styl wymuszony na chwile (0..9; 6..9 = rodzina B, 299r1), -1 = z powrotem ustawienie gracza. 623m: orn - ozdobniki stylu 1 (0..3, -1 = gracza).</summary>
        internal static void PhotoStyle(int style, int orn = -1) { _photo = style; _photoOrn = style < 0 ? -1 : orn; _acc = 1f; }

        // ------------------------------------------------------------ stan
        private static int _applied;               // styl nalozony (0 = nic nie zmienione)
        private static int _appliedOrn;            // 623m: ozdobniki nalozone razem ze stylem (styl 2-5: 0)
        private static Widget _penL, _penR;        // 623m: choragwie na gornych rogach tla srodka (styl 1, ozdobniki 3)
        private static BarSkinAssets623 _cur;
        private static readonly List<KeyValuePair<BarSkinAssets623, int>> _old = new List<KeyValuePair<BarSkinAssets623, int>>();
        private static float _acc = 1f;
        private static int _stumbles, _loadFailStyle = -1, _gen = 1, _lastWant = -1;
        private static bool _dead;
        private static string _lastNote = "-";

        private static Widget _root, _mapBar, _leftFrame, _center, _info, _launch, _army, _armyBtn, _infoContent, _mock;
        private static float _shiftU;     // 623k: przesuniecie srodka w poziomie (jednostki gry, ujemne = w lewo), gdy prawe liczby szersze niz zwykle (BannerKings)
        private static int _framesHidden; // 623k: ramki gry z arkusza MapBar zdjete przegladem drzewa (poza czterema znanymi); 623l: zerowany w Forget
        private static bool _shiftConflictLogged; // 623l: konflikt przesuniecia srodka (lewa nawigacja i prawe liczby naraz) - log raz na drzewo
        private static Widget _bgLeft, _bgCentre, _bgRight;
        private static readonly List<LaunchBtn> _launchBtns = new List<LaunchBtn>();

        private sealed class LaunchBtn { public Widget B, Parch, OnBox; }

        private sealed class Snap
        {
            public HorizontalAlignment HA; public VerticalAlignment VA;
            public float PX, PY, SW, SH, ML, MR, MT, MB;
            public SizePolicy WP, HP; public bool Vis; public Sprite Spr; public Color Col;
            public bool HasLM; public LayoutMethod LM;
            public bool NAE;   // 623k: DoNotAcceptEvents
            public int Mask;   // co przywracac: tylko to, co zmienilismy (IsVisible / PositionYOffset bywaja wiazane albo animowane przez gre)
        }

        private const int MLayout = 1, MVis = 2, MSpr = 4, MCol = 8, MEvt = 16, MPosX = 32, MAlign = 64;   // 623m: MAlign - tylko wyrownanie i marginesy (ikona nawigacji: przesuniecie przy wcisnieciu robi gra)

        private static readonly Dictionary<Widget, Snap> _snaps = new Dictionary<Widget, Snap>();
        private static readonly Dictionary<BrushWidget, Brush> _swapped = new Dictionary<BrushWidget, Brush>();
        private static readonly Dictionary<Widget, int> _iconSeen = new Dictionary<Widget, int>();
        private static readonly Dictionary<Widget, Color[]> _valueCols = new Dictionary<Widget, Color[]>();

        private sealed class LayerOrig { public Sprite Spr; public float X, Y, L, R, T, B; }
        private static readonly Dictionary<BrushLayer, LayerOrig> _layerOrig = new Dictionary<BrushLayer, LayerOrig>();

        internal static int Applied { get { return _applied; } }
        /// <summary>299r4 (R3-20): korzen warstwy paska (gdy styl nalozony) - prostokaty paneli dla NameplateDim; null bez stylu.</summary>
        internal static Widget BarRoot299 { get { return _applied != 0 && !_rootHid ? _root : null; } }
        internal static string Note { get { return _lastNote; } }

        internal static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 8) Log.Error("MapBarSkin623." + where + " (potkniecie " + _stumbles + ")", e);
            if (_stumbles >= 8 && !_dead)
            {
                _dead = true;
                Log.Info(P + "8 potkniec - styl paska wycofany do konca sesji (pasek jak w grze).");
                try { RestoreAll("potkniecia"); } catch { }
            }
        }

        // ------------------------------------------------------------ klatka (SubModuleMain.Card5Tick)

        internal static void AppTick(float dt)
        {
            if (_dead) return;
            try
            {
                int want = Campaign.Current != null ? Wanted : 0;
                int orn = WantedOrn(want);
                int key = want * 10 + orn;   // 623m: zmiana ozdobnikow = jak zmiana stylu (od razu)
                _acc += dt;
                if (want == 0 && _applied == 0 && _cur == null) { ReleaseOld(false); return; }   // Off: nic nie szukamy, nic nie zmieniamy
                if (_acc >= 0.5f || key != _lastWant)
                {
                    _acc = 0f;
                    _lastWant = key;
                    Sweep(want, orn);
                }
                if (_applied != 0) Frame();
                FullHide(_applied != 0 && StylB299.IsB(_applied) && FullScreen299);   // 299r4 (R3-21): nad ekranem pelnym pasek schowany
                ReleaseOld(false);
            }
            catch (Exception e) { Stumble("AppTick", e); }
        }

        internal static void GameEnd()
        {
            try { RestoreAll("koniec gry"); } catch (Exception e) { Stumble("GameEnd", e); }
            _photo = -1; _photoOrn = -1;
            ReleaseOld(true);
        }

        private static void Sweep(int want, int orn)
        {
            if (want != 0 && (_cur == null || _cur.Style != want || _cur.Orn != orn))
            {
                if (_loadFailStyle == want * 10 + orn) want = 0;
                else
                {
                    string why;
                    long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                    var a = BarSkinAssets623.Load(want, orn, out why);
                    double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                    if (a == null)
                    {
                        _loadFailStyle = want * 10 + orn;
                        Log.Info(P + "styl " + want + " (" + BarSkinAssets623.Names[want] + ", ozdobniki " + orn + ") NIE wczytany - " + why + "; pasek jak w grze.");
                        want = 0;
                    }
                    else
                    {
                        if (_cur != null) _old.Add(new KeyValuePair<BarSkinAssets623, int>(_cur, Environment.TickCount));
                        _cur = a;
                        _gen++;
                        Log.Info(P + "styl " + want + " (" + BarSkinAssets623.Names[want] + ") wczytany - " + a.Note + ", " + ms.ToString("0") + " ms.");
                    }
                }
            }
            if (want == 0)
            {
                // drzewo paska chwilowo poza ekranem (misja) - przywrocenie, gdy wroci (inaczej zmieniony pasek zostalby po powrocie)
                if (_root != null && (_snaps.Count > 0 || _swapped.Count > 0) && FindRoot() == null) return;
                if (_applied != 0 || _snaps.Count > 0 || _swapped.Count > 0 || _layerOrig.Count > 0) RestoreAll("klucz Off");
                if (_cur != null) { _old.Add(new KeyValuePair<BarSkinAssets623, int>(_cur, Environment.TickCount)); _cur = null; }
                return;
            }
            var cur = _cur;
            if (ApplyBrushes(cur)) _gen++;
            var root = FindRoot();
            // warstwa chwilowo niewidoczna (misja, inny ekran) - zapisy zostaja (to samo drzewo moze wrocic); nowy korzen albo odpiete widzety = nowy film
            if (root != null && (!ReferenceEquals(root, _root) || (_mapBar != null && !Alive(_mapBar)) || (_center != null && !Alive(_center))))
            {
                Forget();
                _root = root;
            }
            if (root == null) return;
            bool first = _applied != want || _appliedOrn != cur.Orn;
            if (_root != null) { ApplyTree(cur); Prune(); }
            if (_dead) return;   // 623g: wycofanie w trakcie ApplyTree (RestoreAll + Forget) - nie piszemy "nalozony" z pustymi polami
            _applied = want;
            _appliedOrn = cur.Orn;
            if (first)
            {
                if (_root != null && (_mapBar == null || _center == null || _info == null)) DumpTree();
                // 623d: stare obrazki zwalniane dopiero 3 s PO przestylowaniu drzewa (wczesniej pedzle widzetow i tla wskazywaly na nie - np. zmiana stylu
                // w opcjach MCM nad mapa trwala dluzej niz 3 s, a po powrocie pasek rysowal zwolniona teksture)
                for (int i = 0; i < _old.Count; i++) _old[i] = new KeyValuePair<BarSkinAssets623, int>(_old[i].Key, Environment.TickCount);
                _lastNote = Summary();
                Log.Info(P + "styl " + want + (want == 1 ? " (ozdobniki: " + BarSkinAssets623.OrnNames[cur.Orn] + ")" : "") + " nalozony - " + _lastNote + ".");
            }
        }

        // ------------------------------------------------------------ warstwa paska i drzewo

        private static FieldInfo _fGlobal;
        private static bool _globalTried;

        private static Widget FindRoot()
        {
            if (!_globalTried)
            {
                _globalTried = true;
                _fGlobal = typeof(ScreenManager).GetField("_globalLayers", BindingFlags.Static | BindingFlags.NonPublic);
                if (_fGlobal == null) Log.Info(P + "pole ScreenManager._globalLayers nie istnieje (inna wersja gry) - styl paska bez skutku.");
            }
            if (_fGlobal == null) return null;
            var list = _fGlobal.GetValue(null) as IEnumerable;
            if (list == null) return null;
            foreach (var o in list)
            {
                var gl = o as GlobalLayer;
                if (gl == null || !IsMapBarLayer(gl.GetType())) continue;
                var layer = gl.Layer as GauntletLayer;
                var ctx = layer != null ? layer.UIContext : null;
                return ctx != null ? ctx.Root : null;
            }
            return null;
        }

        private static bool IsMapBarLayer(Type t)
        {
            for (int i = 0; i < 8 && t != null; i++, t = t.BaseType)
                if (t.Name == "GauntletMapBarGlobalLayer") return true;
            return false;
        }

        private static bool Alive(Widget w)
        {
            if (w == null || _root == null) return false;
            Widget p = w;
            for (int i = 0; i < 48 && p != null; i++)
            {
                if (ReferenceEquals(p, _root)) return true;
                p = p.ParentWidget;
            }
            return false;
        }

        /// <summary>Drzewo zniknelo (nowy film) - zapisy dawnych widzetow bez znaczenia; zapisy pedzli fabryki zostaja.</summary>
        private static void Forget()
        {
            FullHide(false);   // 299r4 (R3-21): schowany korzen paska z powrotem (ten sam korzen moze wrocic)
            InfoRestore();   // 624a: panel liczb schowany poza mapa wraca (ten sam widzet moze trafic do nowego drzewa)
            _root =_mapBar = _leftFrame = _center = _info = _launch = _army = _armyBtn = _infoContent = _mock = null;
            _shiftU = 0f;
            _framesHidden = 0; _shiftConflictLogged = false; _iconsCentred = 0;
            // Recenzja 623m: nasze tla i choragwie zdjete z rodzica, jesli jeszcze zyje (gra wymienila MapBar/CenterPanel przy tym samym korzeniu) -
            // inaczej zostalyby w drzewie na ostatniej pozycji, nieprzesuwane, a nowe powstalyby obok
            Detach(_bgLeft); Detach(_bgCentre); Detach(_bgRight); Detach(_penL); Detach(_penR);
            _bgLeft = _bgCentre = _bgRight = null;
            _penL = _penR = null;
            _launchBtns.Clear();
            _snaps.Clear(); _swapped.Clear(); _iconSeen.Clear(); _valueCols.Clear();
        }

        /// <summary>623d: zapisy widzetow, ktorych gra juz nie ma w drzewie (pozycje list przebudowane: lad/morze Naval, BannerKings, MarchHud) - usuwane
        /// co 0,5 s, zeby nie rosly przez cala sesje i zeby Off nie pisal w martwe widzety.</summary>
        private static void Prune()
        {
            PruneMap(_iconSeen); PruneMap(_valueCols); PruneMap(_snaps); PruneMap(_swapped);
        }

        private static readonly List<Widget> _gone = new List<Widget>();

        private static void PruneMap<TK, TV>(Dictionary<TK, TV> d) where TK : Widget
        {
            if (d.Count == 0) return;
            _gone.Clear();
            foreach (var k in d.Keys) if (!Alive(k)) _gone.Add(k);
            for (int i = 0; i < _gone.Count; i++) d.Remove((TK)_gone[i]);
            _gone.Clear();
        }

        // ------------------------------------------------------------ zapisy

        private static Snap Save(Widget w, int mask)
        {
            Snap s;
            if (_snaps.TryGetValue(w, out s)) { s.Mask |= mask; return s; }
            s = new Snap
            {
                HA = w.HorizontalAlignment, VA = w.VerticalAlignment, PX = w.PositionXOffset, PY = w.PositionYOffset,
                SW = w.SuggestedWidth, SH = w.SuggestedHeight, ML = w.MarginLeft, MR = w.MarginRight, MT = w.MarginTop, MB = w.MarginBottom,
                WP = w.WidthSizePolicy, HP = w.HeightSizePolicy, Vis = w.IsVisible, Spr = w is BrushWidget ? null : w.Sprite, Col = w.Color,
                NAE = w.DoNotAcceptEvents,
            };
            var lp = w as ListPanel;
            if (lp != null && lp.StackLayout != null) { s.HasLM = true; s.LM = lp.StackLayout.LayoutMethod; }
            s.Mask = mask;
            _snaps[w] = s;
            return s;
        }

        private static void Put(Widget w, Snap s)
        {
            if ((s.Mask & MLayout) != 0)
            {
                w.HorizontalAlignment = s.HA; w.VerticalAlignment = s.VA; w.PositionXOffset = s.PX; w.PositionYOffset = s.PY;
                w.SuggestedWidth = s.SW; w.SuggestedHeight = s.SH; w.MarginLeft = s.ML; w.MarginRight = s.MR; w.MarginTop = s.MT; w.MarginBottom = s.MB;
                w.WidthSizePolicy = s.WP; w.HeightSizePolicy = s.HP;
                var lp = w as ListPanel;
                if (s.HasLM && lp != null && lp.StackLayout != null) lp.StackLayout.LayoutMethod = s.LM;
            }
            else
            {
                if ((s.Mask & MPosX) != 0) w.PositionXOffset = s.PX;   // 623k: tylko przesuniecie w poziomie (PositionYOffset panelu zegara animuje gra)
                if ((s.Mask & MAlign) != 0)
                {
                    w.HorizontalAlignment = s.HA; w.VerticalAlignment = s.VA;
                    w.MarginLeft = s.ML; w.MarginRight = s.MR; w.MarginTop = s.MT; w.MarginBottom = s.MB;
                }
            }
            if ((s.Mask & MEvt) != 0) w.DoNotAcceptEvents = s.NAE;
            if ((s.Mask & MVis) != 0) w.IsVisible = s.Vis;
            if ((s.Mask & MCol) != 0) w.Color = s.Col;
            if ((s.Mask & MSpr) != 0 && !(w is BrushWidget)) w.Sprite = s.Spr;
        }

        private static void HideSprite(Widget w)
        {
            if (w == null || w is BrushWidget) return;
            Save(w, MSpr);
            if (w.Sprite != null) w.Sprite = null;
        }

        private static FieldInfo _fCloned;
        private static bool _clonedTried;

        /// <summary>Wlasny klon pedzla w miejscu klonu widzetu (zapis dawnego do przywrocenia). null - pole niedostepne (styl tego widzetu pominiety).</summary>
        private static Brush Own(BrushWidget w)
        {
            if (w == null) return null;
            if (!_clonedTried)
            {
                _clonedTried = true;
                _fCloned = typeof(BrushWidget).GetField("_clonedBrush", BindingFlags.Instance | BindingFlags.NonPublic);
                if (_fCloned == null || _fCloned.FieldType != typeof(Brush)) { _fCloned = null; Log.Info(P + "pole BrushWidget._clonedBrush nie istnieje - przyciski biegu, tarcza i data bez stylu."); }
            }
            if (_fCloned == null) return null;
            if (_swapped.ContainsKey(w)) return w.Brush;
            var cur = w.Brush;
            if (cur == null) return null;
            var mine = cur.Clone();
            // 623g: autotest at-623 - IconBrushWidget z UseStylesFromSourceIcon przy kazdym UpdateIcon robi BrushLayer.FillFrom(warstwa ikony), co zmienia NAZWE
            // warstwy "Default" klonu widzetu na IconID (klucz slownika zostaje "Default"). Brush.Clone() takiego klonu buduje slownik po nowych nazwach - nasz klon
            // nie mial warstwy "Default", a Brush.Sprite (DefaultStyle.DefaultLayer) w UpdateIcon rzucal KeyNotFoundException (8 potkniec, styl wycofany).
            // Klon bez "Default" - nowy klon z pedzla wzoru (ClonedFrom: pedzel prefabu, nietkniety); UpdateIcon zaraz potem wpisuje ikone jak gra.
            if (!HasDefault(mine))
            {
                var src = cur.ClonedFrom;
                mine = src != null && HasDefault(src) ? src.Clone() : null;
                if (mine == null) { _ownSkipped++; return null; }
                _ownRebased++;
            }
            _fCloned.SetValue(w, mine);
            _swapped[w] = cur;
            try { w.OnBrushChanged(); } catch { }
            return mine;
        }

        private static int _ownRebased, _ownSkipped;

        private static bool HasDefault(Brush b)
        {
            var st = b != null ? b.DefaultStyle : null;
            return st != null && st.GetLayer("Default") != null;
        }

        /// <summary>623g: widzet, ktorego ikona nie weszla - z powrotem dawny klon gry (bez stylu, ale caly i dzialajacy).</summary>
        private static void Unown(Widget w)
        {
            var bw = w as BrushWidget;
            Brush old;
            if (bw == null || _fCloned == null || !_swapped.TryGetValue(bw, out old)) return;
            try { _fCloned.SetValue(bw, old); bw.OnBrushChanged(); } catch { }
            _swapped.Remove(bw);
        }

        private static void LayerSprite(Brush b, string layer, Sprite s)
        {
            var l = b != null && s != null ? b.GetLayer(layer) : null;
            if (l != null && !ReferenceEquals(l.Sprite, s)) l.Sprite = s;
        }

        /// <summary>623m: ikona na srodku swojego slotu/przycisku - zerowane przesuniecia i poszerzenia warstw (XOffset/YOffset/Extend*) we WLASNYM klonie pedzla
        /// widzetu (domyslne warstwy i warstwy stanow). Pedzle gry mialy je pod swoje obrazki (np. ExtendTop -3, YOffset 1); obrazki stylu sa juz wysrodkowane
        /// optycznie w swoim polu. Off - dawny klon wraca w calosci, wiec nie ma czego zapisywac.</summary>
        private static void ZeroOffsets(Brush b)
        {
            if (b == null) return;
            foreach (var l in b.Layers)
            {
                if (l == null) continue;
                if (l.XOffset != 0f) l.XOffset = 0f;
                if (l.YOffset != 0f) l.YOffset = 0f;
                if (l.ExtendLeft != 0f) l.ExtendLeft = 0f;
                if (l.ExtendRight != 0f) l.ExtendRight = 0f;
                if (l.ExtendTop != 0f) l.ExtendTop = 0f;
                if (l.ExtendBottom != 0f) l.ExtendBottom = 0f;
            }
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                foreach (var l in st.GetLayers())
                {
                    if (l == null) continue;
                    if (l.XOffset != 0f) l.XOffset = 0f;
                    if (l.YOffset != 0f) l.YOffset = 0f;
                    if (l.ExtendLeft != 0f) l.ExtendLeft = 0f;
                    if (l.ExtendRight != 0f) l.ExtendRight = 0f;
                    if (l.ExtendTop != 0f) l.ExtendTop = 0f;
                    if (l.ExtendBottom != 0f) l.ExtendBottom = 0f;
                }
            }
        }

        /// <summary>623m: widzet ikony wysrodkowany na rodzicu (slot/przycisk): wyrownanie Center/Center, marginesy 0; opcjonalnie rozmiar = obrazek stylu.
        /// Zapis (maska) do przywrocenia przy Off.</summary>
        private static void CentreIcon(Widget w, int mask, Sprite art)
        {
            if (w == null) return;
            bool size = art != null && (w.SuggestedWidth != art.Width || w.SuggestedHeight != art.Height || w.WidthSizePolicy != SizePolicy.Fixed || w.HeightSizePolicy != SizePolicy.Fixed);
            if (w.HorizontalAlignment == HorizontalAlignment.Center && w.VerticalAlignment == VerticalAlignment.Center && w.MarginLeft == 0f && w.MarginRight == 0f
                && w.MarginTop == 0f && w.MarginBottom == 0f && !size) return;
            Save(w, mask);
            w.HorizontalAlignment = HorizontalAlignment.Center; w.VerticalAlignment = VerticalAlignment.Center;
            w.MarginLeft = 0f; w.MarginRight = 0f; w.MarginTop = 0f; w.MarginBottom = 0f;
            if (size && (mask & MLayout) != 0)
            {
                w.WidthSizePolicy = SizePolicy.Fixed; w.HeightSizePolicy = SizePolicy.Fixed;
                w.SuggestedWidth = art.Width; w.SuggestedHeight = art.Height;
            }
            _iconsCentred++;
        }

        private static int _iconsCentred;

        private static void StyleSprite(Brush b, string style, string layer, Sprite s, bool neutral)
        {
            var st = b != null ? b.GetStyle(style) : null;
            var l = st != null ? st.GetLayer(layer) : null;
            if (l == null) return;
            if (s != null && !ReferenceEquals(l.Sprite, s)) l.Sprite = s;
            if (neutral)
            {
                l.Color = new Color(1f, 1f, 1f, 1f);
                l.ColorFactor = 1f;
            }
        }

        // ------------------------------------------------------------ pedzle fabryki (ikony i tla przyciskow)

        private static Brush BF(string name)
        {
            var bf = UIResourceManager.BrushFactory;
            return bf != null ? bf.GetBrush(name) : null;
        }

        private static bool SetLayer(BrushLayer l, Sprite s, bool zero)
        {
            if (l == null || s == null) return false;
            LayerOrig o;
            if (!_layerOrig.TryGetValue(l, out o))
            {
                if (l.Sprite is ArmAtlasSprite623) return false;   // nie nasz zapis (inny klucz) - nie zapisujemy naszego jako oryginalu
                o = new LayerOrig { Spr = l.Sprite, X = l.XOffset, Y = l.YOffset, L = l.ExtendLeft, R = l.ExtendRight, T = l.ExtendTop, B = l.ExtendBottom };
                _layerOrig[l] = o;
            }
            bool ch = false;
            if (!ReferenceEquals(l.Sprite, s)) { l.Sprite = s; ch = true; }
            if (zero && (l.XOffset != 0f || l.YOffset != 0f || l.ExtendLeft != 0f || l.ExtendRight != 0f || l.ExtendTop != 0f || l.ExtendBottom != 0f))
            {
                l.XOffset = 0f; l.YOffset = 0f; l.ExtendLeft = 0f; l.ExtendRight = 0f; l.ExtendTop = 0f; l.ExtendBottom = 0f;
                ch = true;
            }
            return ch;
        }

        private static Sprite OrigOf(BrushLayer l)
        {
            LayerOrig o;
            return l != null && _layerOrig.TryGetValue(l, out o) ? o.Spr : l != null ? l.Sprite : null;
        }

        private static string SlotKey(Sprite orig)
        {
            int w = orig != null ? orig.Width : 76;
            return w <= 50 ? "navslot_34" : w >= 84 ? "navslot_90" : "navslot_76";
        }

        private static int _layersStyled;

        /// <summary>true - cos sie zmienilo (ikony do odswiezenia).</summary>
        private static bool ApplyBrushes(BarSkinAssets623 a)
        {
            bool ch = false;
            int n = 0;
            var li = BF("MapBar.Left.Icons");
            if (li != null)
                foreach (var l in li.Layers)
                {
                    var s = l != null ? a.Get("nav_" + l.Name) : null;
                    if (s == null) continue;
                    ch |= SetLayer(l, s, true); n++;
                }
            var bg = BF("MapBar.Left.Button.Backgrounds");
            if (bg != null)
                foreach (var l in bg.Layers)
                {
                    var orig = OrigOf(l);
                    if (l == null || orig == null) continue;
                    var s = a.Sized(SlotKey(orig) + "_normal", orig.Width, orig.Height);
                    ch |= SetLayer(l, s, false); n++;
                }
            var ri = BF("MapBar.Right.Icons");
            if (ri != null)
                foreach (var l in ri.Layers)
                {
                    var s = l != null ? a.Get("info_" + l.Name) : null;
                    if (s == null) continue;
                    ch |= SetLayer(l, s, true); n++;
                }
            _layersStyled = n;
            return ch;
        }

        private static void RestoreBrushes()
        {
            foreach (var kv in _layerOrig)
            {
                var l = kv.Key; var o = kv.Value;
                if (l.Sprite is ArmAtlasSprite623 || l.Sprite == null) l.Sprite = o.Spr;
                l.XOffset = o.X; l.YOffset = o.Y; l.ExtendLeft = o.L; l.ExtendRight = o.R; l.ExtendTop = o.T; l.ExtendBottom = o.B;
            }
            _layerOrig.Clear();
        }

        // ------------------------------------------------------------ typy widzetow gry (refleksja - zestaw Widgets nie jest referencja)

        private static Type _tIcon, _tValue;
        private static PropertyInfo _pIconBrush, _pIconId, _pNormal, _pWarning;
        private static MethodInfo _mUpdateIcon;

        private static readonly Dictionary<string, Dictionary<Type, Type>> _isCache = new Dictionary<string, Dictionary<Type, Type>>();

        private static bool Is(Type t, string name, out Type found)
        {
            Dictionary<Type, Type> c;
            if (!_isCache.TryGetValue(name, out c)) { c = new Dictionary<Type, Type>(); _isCache[name] = c; }
            if (c.TryGetValue(t, out found)) return found != null;
            found = Walk(t, name);
            c[t] = found;
            return found != null;
        }

        private static Type Walk(Type t, string name)
        {
            for (int i = 0; i < 10 && t != null; i++, t = t.BaseType)
                if (t.Name == name) return t;
            return null;
        }

        private static bool IsIcon(Widget w)
        {
            Type t;
            if (!Is(w.GetType(), "IconBrushWidget", out t)) return false;
            if (_tIcon == null)
            {
                _tIcon = t;
                _pIconBrush = t.GetProperty("IconBrush");
                _pIconId = t.GetProperty("IconID");
                _mUpdateIcon = t.GetMethod("UpdateIcon", BindingFlags.Instance | BindingFlags.NonPublic);
                if (_mUpdateIcon == null) Log.Info(P + "IconBrushWidget.UpdateIcon nie istnieje - ikony odswiezane dopiero przy zmianie pozycji.");
            }
            return _pIconBrush != null && _pIconId != null;
        }

        private static bool IsValue(Widget w)
        {
            Type t;
            if (!Is(w.GetType(), "MapBarCustomValueTextWidget", out t)) return false;
            if (_tValue == null)
            {
                _tValue = t;
                _pNormal = t.GetProperty("NormalColor");
                _pWarning = t.GetProperty("WarningColor");
            }
            return _pNormal != null && _pWarning != null && _pNormal.PropertyType == typeof(Color);
        }

        private static int _iconFails, _iconSkips;

        /// <summary>623g: odswiezenie ikony bez potkniec - IconID spoza pedzla ikon albo pedzel widzetu bez warstwy "Default" = widzet pominiety (UpdateIcon gry
        /// wpisalby pusta ikone albo rzucil wyjatek); wyjatek = widzet pominiety i liczony osobno (pierwsze 3 do logu), styl reszty paska zostaje.</summary>
        private static bool UpdateIcon(Widget w)
        {
            if (_mUpdateIcon == null) return false;
            var ib = _pIconBrush.GetValue(w, null) as Brush;
            string id = _pIconId.GetValue(w, null) as string;
            var bw = w as BrushWidget;
            if (ib == null || string.IsNullOrEmpty(id) || ib.GetLayer(id) == null || bw == null || !HasDefault(bw.Brush)) { _iconSkips++; return false; }
            try { _mUpdateIcon.Invoke(w, null); return true; }
            catch (Exception e)
            {
                _iconFails++;
                Exception x = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                if (_iconFails <= 3) Log.Info(P + "ikona pominieta (" + _iconFails + ") - widzet " + (w.Id ?? "-") + ", IconID " + id + ", pedzel " + (bw.Brush != null ? bw.Brush.Name : "-") + ": " + x.GetType().Name + " " + x.Message);
                Unown(w);
                return false;
            }
        }

        private static readonly List<Widget> _walk = new List<Widget>();

        private static List<Widget> All(Widget root)
        {
            _walk.Clear();
            if (root == null) return _walk;
            _walk.Add(root);
            for (int i = 0; i < _walk.Count && _walk.Count < 4000; i++)
            {
                var w = _walk[i];
                for (int k = 0; k < w.ChildCount; k++) { var c = w.GetChild(k); if (c != null) _walk.Add(c); }
            }
            return _walk;
        }

        // ------------------------------------------------------------ nakladanie stylu na drzewo

        // srodek (jednostki gry 1920x1080 - przy 2560x1440 i 3840x2160 te same jednostki, skala 1,333 / 2; x wzgledem srodka tarczy):
        // 623k (zdjecia 3840x2160 z 18.11): prawe liczby (2 rzedy, 9 + 8 pozycji z BannerKings) zaczynaly sie ok. 240 od srodka ekranu, a tlo srodka 588
        // (do +294) wchodzilo pod nie - Ledger/Camp schowane. Teraz tlo 472 (-236..+236): Army/Fleet -226..-162 | data 118 (-159..-41) | tarcza 78 (-39..+39) |
        // bieg: pauza 44..62, gra 67..87, szybko 91,5..118,5, bardzo szybko 123,5..158,5 | Ledger/Camp 162..226. Symetrycznie wokol tarczy.
        // Gdy prawe liczby i tak siegaja dalej (wiecej pozycji modow, dluzsze liczby) - Frame przesuwa caly srodek (tarcza z nim) w lewo, nie dalej niz do
        // lewej nawigacji (odstep Gap). Mysz: panel zegara Better Time ma 500 szerokosci (-250..+250) i lezy w drzewie po pasie 619 - przy stylu nie przyjmuje
        // zdarzen (DoNotAcceptEvents; dzieci - data, bieg, tarcza - dalej tak); klik w puste tlo srodka bierze nasze tlo (nie mapa pod paskiem).
        private const float CW = 472f, CH = 86f, StripW = 452f, StripH = 60f, DateX = -100f, DateW = 118f, DateH = 44f, RowY = -8f, DateFont = 15f;
        private const float Gap = 6f, LeftPad = 16f;   // 299r3 (R2-16): pierwsza ikona nawigacji 16 j. od brzegu ekranu (bylo 10 - uciete przy x=0)
        private static readonly string[] SpeedIds = { "PauseButton", "PlayButton", "FastForwardButton", "FastFastForwardButton" };
        private static readonly string[] SpeedArt = { "speed_pause", "speed_play", "speed_fast", "speed_faster" };
        private static readonly float[] SpeedX = { 53f, 77f, 105f, 141f };
        // 299r3 (R2-16): w stylach B znaki biegu wieksze (x1.2 - znak ok. 18 j., pole 29 j.), srodki rozsuniete w tym samym pasie 39..162
        // 299r4 (kryt-r3 R3-22: znaki biegu 14 px szare): w stylach B znaki x1.5 (znak ok. 22-24 px przy 1080p, mosiadz - obrazki speed_* stylu 6 z mosiadzu
        // stylu 9, aktywny jasny), srodki wedlug szerokosci znakow (odstep ok. 4 j.) w pasie 34..156 - przed kolumna Ledger/Camp (od 158)
        private static readonly float[] SpeedXB = { 52f, 74f, 101f, 137f };
        private const float SpeedScaleB = 1.5f;
        // 299r4 (R3-22): data 16 px (pismo 16 j., bylo 15 - ok. 13 px), pole 120 j. miedzy kolumna Army/Fleet (do -158) a tarcza (od -36)
        // 299r5 (R4-81: data ~15 px): pismo 17 j. (cyfry ok. 16 px przy 1080p), pole 122 j. (-158..-36)
        private const float DateXB = -97f, DateWB = 122f, DateFontB = 17f;
        // 299r5 (R4-81): chevron rozwijania liczb 16 j. WEWNATRZ ramy prawego panelu (rama ok. 6 j. + 16; pole znaku 41 j. ma ok. 7 j. marginesu)
        private const float ChevronInB = 16f;
        // 299r5 (R4-81: miecze poza rama): tabliczka zbiorki armii odsunieta od prawego brzegu panelu o grubosc ramy + 10 j. - stoi nad rama, nie na naroznym okuciu
        private const float ArmyInsetB = 16f;
        // 299r4 (R3-22): pasek B 16 j. od lewego, prawego i dolnego brzegu ekranu (lewa nawigacja dotykala dolu i stala 5 px od brzegu); tlo nawigacji 58 j.
        // (recenzja r4: 56 j. - gora 1008, 2,5 j. pod dolem karty po lewej 1005,5; bylo 58 = 0,5 j.); plakietki Army/Fleet/Ledger/Camp min. 68 x 32 j. (byly 60 x 24)
        internal const float EdgeB = 16f;
        private const float LeftBgHB = 56f, LaunchWB = 68f, LaunchHB = 32f, StripHB = 74f;

        private static int _navStyled, _iconsUpdated, _valuesStyled, _widgetFails;
        private static bool _fff;

        private static void ApplyTree(BarSkinAssets623 a)
        {
            var root = _root;
            // ---- lewa nawigacja
            if (_mapBar == null) _mapBar = root.FindChild("MapBar", true);
            if (_mapBar != null)
            {
                HideSprite(_mapBar);
                if (_leftFrame == null) _leftFrame = FindLeftFrame(_mapBar.ParentWidget);
                HideSprite(_leftFrame);
                // 623k: lewy margines nawigacji - pierwszy przycisk (menu gry) nie przy samym brzegu ekranu, lewy rog tla stylu widoczny w calosci;
                // lista kropek powiadomien (MockNavigationButton gry) przesunieta tak samo, zeby kropki zostaly nad swoimi przyciskami
                Save(_mapBar, MLayout);
                if (_mapBar.MarginLeft != LeftPad) _mapBar.MarginLeft = LeftPad;
                if (_mock == null || !Alive(_mock)) _mock = MockList(_mapBar.ParentWidget);
                if (_mock != null)
                {
                    Save(_mock, MLayout);
                    if (_mock.MarginLeft != LeftPad) _mock.MarginLeft = LeftPad;
                }
            }
            // ---- srodek
            if (_center == null) _center = root.FindChild("CenterPanel", true);
            if (_launch == null) _launch = root.FindChild("ArmLaunch619", true);
            var parent = _mapBar != null ? _mapBar.ParentWidget : null;
            if (_center != null)
            {
                HideSprite(_center);
                if (parent != null && (_bgCentre == null || !ReferenceEquals(_bgCentre.ParentWidget, parent)))
                {
                    _bgCentre = Slices(root.Context, a.Centre, a.CentreL, a.CentreR);
                    _bgCentre.Id = "ArmBar623Centre";
                    _bgCentre.WidthSizePolicy = SizePolicy.Fixed; _bgCentre.HeightSizePolicy = SizePolicy.Fixed;
                    _bgCentre.SuggestedWidth = CW; _bgCentre.SuggestedHeight = CH;
                    _bgCentre.HorizontalAlignment = HorizontalAlignment.Center; _bgCentre.VerticalAlignment = VerticalAlignment.Bottom;
                    _bgCentre.DoNotAcceptEvents = false;   // 623k: zastepuje panel zegara jako cel myszy (klik w tlo nie idzie na mape)
                    int at = _launch != null && ReferenceEquals(_launch.ParentWidget, parent) ? parent.GetChildIndex(_launch) : parent.GetChildIndex(_mapBar);
                    parent.AddChildAtIndex(_bgCentre, Math.Max(0, at));
                }
                else if (_bgCentre != null) SetSlices(_bgCentre, a.Centre, a.CentreL, a.CentreR);
                StyleCentre(a);
            }
            Pennants(a, parent, root.Context);   // 623m: choragwie (styl 1, ozdobniki 3) albo ich usuniecie
            if (_mapBar != null && parent != null)
            {
                if (_bgLeft == null || !ReferenceEquals(_bgLeft.ParentWidget, parent))
                {
                    _bgLeft = Slices(root.Context, a.Left, a.LeftL, a.LeftR);
                    _bgLeft.Id = "ArmBar623Left";
                    _bgLeft.WidthSizePolicy = SizePolicy.Fixed; _bgLeft.HeightSizePolicy = SizePolicy.Fixed;
                    _bgLeft.SuggestedHeight = StylB299.IsB(Wanted) ? LeftBgHB : 62f;
                    _bgLeft.HorizontalAlignment = HorizontalAlignment.Left; _bgLeft.VerticalAlignment = VerticalAlignment.Bottom;
                    _bgLeft.DoNotAcceptEvents = false;   // 623k: margines nawigacji tez zaslania mape
                    parent.AddChildAtIndex(_bgLeft, parent.GetChildIndex(_mapBar));   // przed nawigacja - rysowane pod przyciskami
                }
                else SetSlices(_bgLeft, a.Left, a.LeftL, a.LeftR);
            }
            if (_launch != null) StyleLaunch(a);
            // 299r4 (R3-22): caly pasek B 16 j. od brzegow (kontener nawigacji, zegara, liczb i zbiorki - rodzic MapBar); zapis marginesow - Off oddaje gre
            if (parent != null && StylB299.IsB(Wanted))
            {
                var ps = Save(parent, MAlign);
                if (parent.MarginLeft != ps.ML + EdgeB) parent.MarginLeft = ps.ML + EdgeB;
                if (parent.MarginRight != ps.MR + EdgeB) parent.MarginRight = ps.MR + EdgeB;
                if (parent.MarginBottom != ps.MB + EdgeB) parent.MarginBottom = ps.MB + EdgeB;
            }
            // ---- prawe liczby
            if (_info == null) _info = root.FindChild("InfoBarWidget", true);
            if (_info != null)
            {
                HideSprite(_info);
                if (_bgRight == null || !ReferenceEquals(_bgRight.ParentWidget, _info))
                {
                    _bgRight = Slices(root.Context, a.Right, a.RightL, a.RightR);
                    _bgRight.Id = "ArmBar623Right";
                    // szerokosc NIE StretchToParent: InfoBarWidget ma CoverChildren - rozciagniete dziecko zrobiloby pasek na cala szerokosc ekranu;
                    // Frame przepisuje szerokosc z listy liczb (tresc paska), wysokosc - z paska (Fixed 99)
                    _bgRight.WidthSizePolicy = SizePolicy.Fixed; _bgRight.SuggestedWidth = 540f; _bgRight.HeightSizePolicy = SizePolicy.StretchToParent;
                    _bgRight.HorizontalAlignment = HorizontalAlignment.Right;
                    _info.AddChildAtIndex(_bgRight, 0);   // pierwsze dziecko - pod liczbami, jedzie z animacja rozwijania
                }
                else SetSlices(_bgRight, a.Right, a.RightL, a.RightR);
                if (_infoContent == null || !ReferenceEquals(_infoContent.ParentWidget, _info))
                {
                    _infoContent = null;
                    for (int i = 0; i < _info.ChildCount; i++) { var c = _info.GetChild(i) as ListPanel; if (c != null) { _infoContent = c; break; } }
                }
                var ext = _info.FindChild("ExtendButtonWidget", true) as BrushWidget;
                var extb = Own(ext);
                LayerSprite(extb, "Default", a.Get("extend_arrow"));
                ZeroOffsets(extb);
                if (ext != null && StylB299.IsB(Wanted))
                {
                    // 299r3 (R2-16): chevron 16 j. od prawego brzegu (znak w polu 41 j. ma ok. 7 j. marginesu - pole 8 j. od brzegu), gorny rzad liczb tyle samo w lewo
                    Save(ext, MLayout);
                    if (ext.MarginRight != ChevronInB) ext.MarginRight = ChevronInB;
                    var top = _info.FindChild("TopInfoBar", true);
                    if (top != null)
                    {
                        var ts = Save(top, MLayout);
                        float mr = ts.MR + ChevronInB;
                        if (top.MarginRight != mr) top.MarginRight = mr;
                    }
                }
            }
            // ---- zbiorka armii
            if (_army == null) _army = root.FindChild("MapGatherArmyButton", true);
            var armyBg = _army as BrushWidget;
            if (armyBg != null)
            {
                // 623q: JEDNA tabliczka. Gra ma tu dwa obrazki: tlo 95x70 (u gry skosna podstawka) i przycisk 69x46 w jego prawym dolnym rogu, przesuniety
                // o +2/+2. Ze stylem tlo bylo pusta tabliczka z rozetami, a przycisk z mieczami mniejsza tabliczka wystajaca z jej rogu (2 w prawo i w dol)
                // i wchodzaca 13 jednostek w sznur prawego panelu (gra trzyma dol tla 50/86 nad dolem ekranu, a gora paska liczb jest 63/99). Teraz tlo bez
                // obrazka (wszystkie warstwy przezroczyste we wlasnym klonie pedzla - Off oddaje klon gry), przycisk przy prawym brzegu tla (= prawy brzeg
                // panelu liczb), a jego dol co klatke nad sznurem (ArmyPlate we Frame). Miecze na srodku przycisku (623m).
                // 623s2: tabliczka zadokowana - dol 1 jednostke w sznurze, prawy brzeg = prawy brzeg panelu (ArmyPlate), obrazek = zakladka z tla zbiorki stylu.
                var ob = Own(armyBg);
                LayerSprite(ob, "Default", a.Get("army_bg"));
                HideLayers(ob);
                for (int k = 0; k < armyBg.ChildCount; k++)
                {
                    var bw = armyBg.GetChild(k) as ButtonWidget;
                    if (bw == null) continue;
                    var b = Own(bw);
                    LayerSprite(b, "Default", a.Get("army_front_normal"));
                    StyleSprite(b, "Hovered", "Default", a.Get("army_front_hover"), true);
                    StyleSprite(b, "Pressed", "Default", a.Get("army_front_pressed"), true);
                    ZeroOffsets(b);
                    Save(bw, MLayout);
                    if (bw.HorizontalAlignment != HorizontalAlignment.Right) bw.HorizontalAlignment = HorizontalAlignment.Right;
                    if (bw.VerticalAlignment != VerticalAlignment.Bottom) bw.VerticalAlignment = VerticalAlignment.Bottom;
                    _armyBtn = bw;
                    break;
                }
                // Recenzja 623q: HintWidget gry rozciagniety na cale tlo 95x70 - przy pustym tle niewidoczna strefa podpowiedzi zbiorki nad i obok tabliczki.
                // Schowany (Off oddaje widocznosc); podpowiedz zostaje na samej tabliczce (jej wlasny HintWidget).
                for (int k = 0; k < armyBg.ChildCount; k++)
                {
                    var hw = armyBg.GetChild(k);
                    if (hw == null || hw is ButtonWidget || hw.GetType().Name != "HintWidget") continue;
                    Save(hw, MVis);
                    if (hw.IsVisible) hw.IsVisible = false;
                }
                var armyIcon = armyBg.FindChild("ArmyIcon", true) as BrushWidget;
                var aib = Own(armyIcon);
                LayerSprite(aib, "Default", a.Get("army_icon"));
                // 623m: prefab gry ma MarginLeft 15 / MarginTop 3 (pod skosny przycisk gry) - przy stylu miecze na srodku przycisku, rozmiar obrazka stylu
                if (aib != null) { ZeroOffsets(aib); CentreIcon(armyIcon, MLayout, a.Get("army_icon")); }
            }
            // ---- ikony, tla przyciskow nawigacji, kolory liczb (cale drzewo - nowe pozycje list BK / MarchHud / morze-lad)
            var li = BF("MapBar.Left.Icons"); var bgb = BF("MapBar.Left.Button.Backgrounds"); var ri = BF("MapBar.Right.Icons");
            int nav = 0, icons = 0, vals = 0;
            foreach (var w in All(root))
            {
              try
              {
                if (IsIcon(w))
                {
                    var ib = _pIconBrush.GetValue(w, null) as Brush;
                    if (ib == null || !(ReferenceEquals(ib, li) || ReferenceEquals(ib, bgb) || ReferenceEquals(ib, ri))) continue;
                    int seen;
                    if (_iconSeen.TryGetValue(w, out seen) && seen == _gen) continue;
                    string id = _pIconId.GetValue(w, null) as string;
                    if (ReferenceEquals(ib, bgb) && w.Id == "NavigationButton" && w is BrushWidget)
                    {
                        var orig = OrigOf(bgb.GetLayer(id ?? ""));
                        if (orig != null)
                        {
                            string key = SlotKey(orig);
                            var b = Own((BrushWidget)w);
                            StyleSprite(b, "Hovered", "Default", a.Sized(key + "_hover", orig.Width, orig.Height), true);
                            StyleSprite(b, "Pressed", "Default", a.Sized(key + "_pressed", orig.Width, orig.Height), true);
                            StyleSprite(b, "Selected", "Default", a.Sized(key + "_pressed", orig.Width, orig.Height), true);
                            nav++;
                        }
                    }
                    else if (ReferenceEquals(ib, li) && w is BrushWidget && id != null && a.Get("nav_" + id) != null)
                    {
                        var b = Own((BrushWidget)w);
                        var hv = a.Get("nav_" + id + "_hover") ?? a.Get("nav_" + id);
                        StyleSprite(b, "Hovered", "Default", hv, true);
                        StyleSprite(b, "Pressed", "Default", hv, true);
                        StyleSprite(b, "Selected", "Default", hv, true);
                        CentreIcon(w, MAlign, null);   // 623m: znak na srodku slotu (prefab gry: Center/Center bez marginesow; przyciski modow - tak samo)
                    }
                    bool upd = UpdateIcon(w);
                    if (upd) icons++;
                    // 623m: po UpdateIcon (kopiuje warstwe ikony do pedzla widzetu) - zadnych resztek przesuniec gry w naszym klonie
                    var obw = w as BrushWidget;
                    if (upd && obw != null && _swapped.ContainsKey(obw) && ReferenceEquals(ib, li)) ZeroOffsets(obw.Brush);
                    _iconSeen[w] = _gen;
                }
                else if (IsValue(w))
                {
                    if (!_valueCols.ContainsKey(w)) _valueCols[w] = new[] { (Color)_pNormal.GetValue(w, null), (Color)_pWarning.GetValue(w, null) };
                    var nc = (Color)_pNormal.GetValue(w, null);
                    if (!nc.Equals(a.Text)) _pNormal.SetValue(w, a.Text, null);
                    var wc = (Color)_pWarning.GetValue(w, null);
                    if (!wc.Equals(a.Warning)) _pWarning.SetValue(w, a.Warning, null);
                    vals++;
                }
                else if (!(w is BrushWidget) && w.Sprite != null && !(w.Sprite is ArmAtlasSprite623) && w.Sprite.Name != null
                         && w.Sprite.Name.StartsWith(FramePrefix, StringComparison.Ordinal)
                         && (w.Sprite.Name.EndsWith("_frame", StringComparison.Ordinal) || w.Sprite.Name.EndsWith("_canvas", StringComparison.Ordinal)))
                {
                    // 623k: kazda pozostala ramka gry z arkusza MapBar (mody wstawiaja wlasne kopie ramek srodka/lewej - ciemny prostokat pod stylem)
                    Snap fs;
                    if (!_snaps.TryGetValue(w, out fs) || (fs.Mask & MSpr) == 0)
                    {
                        _framesHidden++;
                        // 623l: ktora ramka (id widzetu, rodzic, sprite) - do namierzenia ciemnego prostokata
                        if (_framesHidden <= 6)
                            Log.Info(P + "ramka gry zdjeta dodatkowo: " + (w.Id ?? w.GetType().Name) + " w " + (w.ParentWidget != null ? (w.ParentWidget.Id ?? w.ParentWidget.GetType().Name) : "-") + ", " + w.Sprite.Name + ".");
                    }
                    HideSprite(w);
                }
              }
              catch (Exception e)
              {
                  // 623g: jeden zly widzet nie wycofuje stylu calego paska - pominiety (licznik osobno), reszta dalej
                  _widgetFails++;
                  if (_widgetFails <= 3) Log.Info(P + "widzet pominiety (" + _widgetFails + ") - " + (w.Id ?? w.GetType().Name) + ": " + e.GetType().Name + " " + e.Message);
                  _iconSeen[w] = _gen;
                  Unown(w);
              }
            }
            if (icons > 0) { _navStyled = nav; _iconsUpdated = icons; }
            _valuesStyled = vals;
        }

        private static readonly string FramePrefix = "MapBar" + '\\' + "mapbar_";

        private static Widget FindLeftFrame(Widget parent)
        {
            if (parent == null) return null;
            for (int i = 0; i < parent.ChildCount; i++)
            {
                var c = parent.GetChild(i);
                if (c == null) continue;
                for (int k = 0; k < c.ChildCount; k++)
                {
                    var g = c.GetChild(k);
                    if (g != null && !(g is BrushWidget) && g.Sprite != null && g.Sprite.Name == "MapBar\\mapbar_left_frame") return g;
                }
            }
            return null;
        }

        private static Widget Slices(UIContext ctx, Sprite[] s, float l, float r)
        {
            var box = new Widget(ctx) { DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
            box.AddChild(new Widget(ctx)
            {
                WidthSizePolicy = SizePolicy.Fixed, SuggestedWidth = l, HeightSizePolicy = SizePolicy.StretchToParent,
                HorizontalAlignment = HorizontalAlignment.Left, Sprite = s[0], DoNotAcceptEvents = true
            });
            box.AddChild(new Widget(ctx)
            {
                WidthSizePolicy = SizePolicy.StretchToParent, HeightSizePolicy = SizePolicy.StretchToParent, MarginLeft = l, MarginRight = r,
                Sprite = s[1], DoNotAcceptEvents = true
            });
            box.AddChild(new Widget(ctx)
            {
                WidthSizePolicy = SizePolicy.Fixed, SuggestedWidth = r, HeightSizePolicy = SizePolicy.StretchToParent,
                HorizontalAlignment = HorizontalAlignment.Right, Sprite = s[2], DoNotAcceptEvents = true
            });
            return box;
        }

        /// <summary>623m: choragwie na gornych rogach tla srodka (orn/orn.json: drzewce na rozecie rogu, plat nad panelem do srodka). Widzety bez myszy, w drzewie
        /// zaraz PO tle srodka (nad tlem, pod wszystkimi widzetami gry i pasem 619). Polozenie co klatke w Frame (przesuniecie srodka, wysuwanie zegara).
        /// Bez choragwi w stylu (inne ozdobniki, inny styl) - usuniete.</summary>
        private static void Pennants(BarSkinAssets623 a, Widget parent, UIContext ctx)
        {
            bool want = a.PenL != null && a.PenR != null && parent != null && _bgCentre != null && ReferenceEquals(_bgCentre.ParentWidget, parent);
            if (!want) { DropPennants(); return; }
            _penL = Pennant(ctx, parent, _penL, a.PenL, "ArmBar623PennantL", a);
            _penR = Pennant(ctx, parent, _penR, a.PenR, "ArmBar623PennantR", a);
        }

        private static Widget Pennant(UIContext ctx, Widget parent, Widget w, Sprite s, string id, BarSkinAssets623 a)
        {
            if (w == null || !ReferenceEquals(w.ParentWidget, parent))
            {
                try { if (w != null && w.ParentWidget != null) w.ParentWidget.RemoveChild(w); } catch { }
                w = new Widget(ctx)
                {
                    Id = id, DoNotAcceptEvents = true, DoNotPassEventsToChildren = true,
                    WidthSizePolicy = SizePolicy.Fixed, HeightSizePolicy = SizePolicy.Fixed,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
                };
                parent.AddChildAtIndex(w, parent.GetChildIndex(_bgCentre) + 1);
            }
            if (!ReferenceEquals(w.Sprite, s)) w.Sprite = s;
            if (w.SuggestedWidth != a.PenW) w.SuggestedWidth = a.PenW;
            if (w.SuggestedHeight != a.PenH) w.SuggestedHeight = a.PenH;
            float mb = CH - a.PenY;   // spod (drzewce) PenY ponizej gornej krawedzi tla srodka
            if (w.MarginBottom != mb) w.MarginBottom = mb;
            return w;
        }

        private static void DropPennants()
        {
            if (_penL == null && _penR == null) return;
            Detach(_penL); Detach(_penR);
            _penL = _penR = null;
        }

        private static void Detach(Widget w)
        {
            try { if (w != null && w.ParentWidget != null) w.ParentWidget.RemoveChild(w); } catch { }
        }

        private static void SetSlices(Widget box, Sprite[] s, float l, float r)
        {
            if (box.ChildCount < 3) return;
            var a = box.GetChild(0); var m = box.GetChild(1); var b = box.GetChild(2);
            if (!ReferenceEquals(a.Sprite, s[0])) a.Sprite = s[0];
            if (!ReferenceEquals(m.Sprite, s[1])) m.Sprite = s[1];
            if (!ReferenceEquals(b.Sprite, s[2])) b.Sprite = s[2];
            a.SuggestedWidth = l; m.MarginLeft = l; m.MarginRight = r; b.SuggestedWidth = r;
        }

        private static void StyleCentre(BarSkinAssets623 a)
        {
            var c = _center;
            _fff = false;
            Save(c, MEvt | MPosX);
            if (!c.DoNotAcceptEvents) c.DoNotAcceptEvents = true;
            // data: pierwszy TextWidget panelu (gra i Better Time)
            var date = FirstText(c);
            if (date != null)
            {
                Save(date, MLayout);
                date.HorizontalAlignment = HorizontalAlignment.Center; date.VerticalAlignment = VerticalAlignment.Center;
                bool db = StylB299.IsB(Wanted);
                date.PositionXOffset = db ? DateXB : DateX; date.PositionYOffset = RowY; date.SuggestedWidth = db ? DateWB : DateW; date.SuggestedHeight = DateH;
                date.WidthSizePolicy = SizePolicy.Fixed; date.HeightSizePolicy = SizePolicy.Fixed;
                var b = Own(date);
                if (b != null)
                {
                    b.FontColor = a.Text;
                    b.FontSize = (int)(db ? DateFontB : DateFont);
                    b.TextHorizontalAlignment = TextHorizontalAlignment.Center;
                    b.TextVerticalAlignment = TextVerticalAlignment.Center;
                }
            }
            // tarcza: obwodka stylu na dniu i nocy gry
            for (int i = 0; i < c.ChildCount; i++)
            {
                var btn = c.GetChild(i) as ButtonWidget;
                if (btn == null || Array.IndexOf(SpeedIds, btn.Id) >= 0) continue;
                for (int k = 0; k < btn.ChildCount; k++)
                {
                    var ring = btn.GetChild(k) as BrushWidget;
                    var rb = ring != null ? ring.ReadOnlyBrush : null;
                    string n = rb != null ? rb.Name : null;   // klon: "MapBar.Center.Button(Clone)", nasz: "...(Clone)(Clone)"
                    if (n == null || !n.StartsWith("MapBar.Center.Button", StringComparison.Ordinal)) continue;
                    var rbo = Own(ring);
                    LayerSprite(rbo, "Default", a.Get("dial_ring"));
                    ZeroOffsets(rbo);
                }
            }
            // bieg czasu: po prawej od tarczy, w jednym rzedzie z data
            for (int i = 0; i < SpeedIds.Length; i++)
            {
                var w = c.FindChild(SpeedIds[i], false) as BrushWidget ?? c.FindChild(SpeedIds[i], true) as BrushWidget;
                if (w == null) continue;
                if (i == 3) _fff = true;
                Save(w, MLayout);
                w.HorizontalAlignment = HorizontalAlignment.Center; w.VerticalAlignment = VerticalAlignment.Center;
                bool bigB = StylB299.IsB(Wanted);
                w.PositionXOffset = bigB ? SpeedXB[i] : SpeedX[i]; w.PositionYOffset = RowY;
                // 623m: bez marginesow prefabu (Better Time) i rozmiar = obrazek stylu - znak na srodku miejsca SpeedX, bez rozciagania
                w.MarginLeft = 0f; w.MarginRight = 0f; w.MarginTop = 0f; w.MarginBottom = 0f;
                var art = a.Get(SpeedArt[i]);
                if (art != null)
                {
                    w.WidthSizePolicy = SizePolicy.Fixed; w.HeightSizePolicy = SizePolicy.Fixed;
                    float kz = bigB ? SpeedScaleB : 1f;
                    float aw = (float)Math.Round(art.Width * kz), ah = (float)Math.Round(art.Height * kz);
                    if (w.SuggestedWidth != aw) w.SuggestedWidth = aw;
                    if (w.SuggestedHeight != ah) w.SuggestedHeight = ah;
                }
                var b = Own(w);
                LayerSprite(b, "Default", art);
                LayerSprite(b, "Selected", a.Get(SpeedArt[i] + "_selected"));
                StyleSprite(b, "Hovered", "Default", a.Get(SpeedArt[i] + "_hover"), true);
                StyleSprite(b, "Pressed", "Default", a.Get(SpeedArt[i] + "_hover"), true);
                ZeroOffsets(b);
            }
        }

        private static TextWidget FirstText(Widget c)
        {
            for (int i = 0; i < c.ChildCount; i++) { var t = c.GetChild(i) as TextWidget; if (t != null) return t; }
            return null;
        }

        /// <summary>Pas 619 (Army/Fleet | Ledger/Camp): przesuniety w srodkowy panel - dwie kolumny po bokach tarczy; przyciski na obrazkach stylu.</summary>
        private static void StyleLaunch(BarSkinAssets623 a)
        {
            var s = _launch;
            Save(s, MLayout);
            bool lb = StylB299.IsB(Wanted);
            s.SuggestedWidth = StripW; s.SuggestedHeight = lb ? StripHB : StripH; s.MarginBottom = 2f;
            bool rebuild = _launchBtns.Count == 0;
            for (int g = 0; g < s.ChildCount && g < 2; g++)
            {
                var lp = s.GetChild(g) as ListPanel;
                if (lp == null) continue;
                Save(lp, MLayout);
                if (lp.StackLayout != null) lp.StackLayout.LayoutMethod = LayoutMethod.VerticalTopToBottom;
                lp.HeightSizePolicy = SizePolicy.CoverChildren;
                lp.VerticalAlignment = VerticalAlignment.Center;
                lp.HorizontalAlignment = g == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right;
                lp.MarginLeft = 0f; lp.MarginRight = 0f;
                for (int k = 0; k < lp.ChildCount; k++)
                {
                    var wrap = lp.GetChild(k);
                    if (wrap == null) continue;
                    Save(wrap, MLayout);
                    wrap.MarginTop = 2f; wrap.MarginBottom = 2f;
                    var btn = wrap.ChildCount > 0 ? wrap.GetChild(0) as ButtonWidget : null;
                    if (btn == null || btn.ChildCount < 4) continue;
                    Save(btn, MLayout);
                    btn.MarginRight = 0f;
                    if (lb)
                    {
                        // 299r4 (R3-22): plakietka min. 68 x 32 j. (napis Army/Fleet czytelny, cel myszy wiekszy)
                        btn.WidthSizePolicy = SizePolicy.Fixed; btn.HeightSizePolicy = SizePolicy.Fixed;
                        if (btn.SuggestedWidth < LaunchWB) btn.SuggestedWidth = LaunchWB;
                        if (btn.SuggestedHeight < LaunchHB) btn.SuggestedHeight = LaunchHB;
                        wrap.MarginTop = 1f; wrap.MarginBottom = 1f;
                    }
                    var parch = btn.GetChild(0);
                    Save(parch, MSpr | MCol);
                    parch.Color = new Color(1f, 1f, 1f, 1f);
                    for (int box = 1; box <= 2; box++)
                    {
                        var cont = btn.GetChild(box);
                        for (int q = 0; q < cont.ChildCount; q++)
                        {
                            var x = cont.GetChild(q);
                            var tw = x as TextWidget;
                            if (tw != null)
                            {
                                var b = Own(tw);
                                if (b != null) b.FontColor = box == 1 ? a.Launch : a.LaunchOff;   // 623d: kolor wylaczonego z manifestu (styl 2-4 jasny)
                                if (b != null && lb) { var sf = SerifFont299(); if (sf != null && !ReferenceEquals(b.Font, sf)) b.Font = sf; }   // 299r5 (R4-81): serif kart, nie sans gry
                            }
                            else { Save(x, MVis); x.IsVisible = false; }   // ramki atramentem z 619 - obrazek stylu ma wlasna
                        }
                    }
                    var under = btn.GetChild(3);
                    Save(under, MCol);
                    under.Color = a.Launch;
                    if (rebuild) _launchBtns.Add(new LaunchBtn { B = btn, Parch = parch, OnBox = btn.GetChild(1) });
                }
            }
        }

        /// <summary>Co klatke: szerokosc tla nawigacji (liczba przyciskow zmienna), tlo srodka i pas 619 jada z animacja panelu zegara, przyciski 619 wedlug stanu.</summary>
        private static void Frame()
        {
            var a = _cur;
            if (a == null) return;
            bool onMap = OnMap();
            InfoOffMap(onMap);
            if (_bgLeft != null && _mapBar != null)
            {
                float w = 0f;   // szerokosc nawigacji w jednostkach gry: przyciski (rozmiar z warstwy tla, co klatke) + odstepy
                for (int i = 0; i < _mapBar.ChildCount; i++)
                {
                    var it = _mapBar.GetChild(i);
                    if (it == null || !it.IsVisible) continue;
                    float bw = 0f;
                    for (int k = 0; k < it.ChildCount; k++) { var c = it.GetChild(k); if (c != null && c.Id == "NavigationButton") { bw = c.SuggestedWidth; break; } }
                    w += bw + it.MarginLeft + it.MarginRight;
                }
                _bgLeft.SuggestedWidth = LeftPad + w + 16f;
                _bgLeft.IsVisible = _mapBar.IsVisible;
                // 624: poza mapa (ekrany pelnoekranowe) lewy panel "sam sznur" - bez arrasu i choragwi (plan 624 pkt 0.4); na mapie wedlug ozdobnikow
                if (a.LeftPlain != null) SetSlices(_bgLeft, onMap ? a.Left : a.LeftPlain, onMap ? a.LeftL : a.LeftPlainL, onMap ? a.LeftR : a.LeftPlainR);
            }
            if (_info != null && StylB299.IsB(_applied))
            {
                // 299r4 (R3-22): pasek B podniesiony o EdgeB - zwiniety panel liczb (gra chowa 36 j. pod dolem ekranu, stan Default PositionYOffset 36)
                // pokazywalby gorna czesc drugiego rzedu; zejscie o EdgeB proporcjonalnie do zwiniecia (rozwiniety 0 -> 16 j. nad dolem, zwiniety -> jak u gry)
                var isn = Save(_info, MAlign);
                float t = Math.Max(0f, Math.Min(1f, _info.PositionYOffset / 36f));
                float mb = isn.MB - EdgeB * t;
                if (Math.Abs(_info.MarginBottom - mb) > 0.25f) _info.MarginBottom = mb;
            }
            if (_bgRight != null && _infoContent != null)
            {
                float sx = SizeX(_infoContent);
                if (sx > 0f) _bgRight.ScaledSuggestedWidth = sx;
            }
            if (_center != null)
            {
                float y = _center.PositionYOffset - 6f;
                if (_bgCentre != null) { _bgCentre.PositionYOffset = y; _bgCentre.IsVisible = _center.IsVisible && onMap; }   // 624a: poza mapa bez tla zegara i choragwi
                if (_launch != null) _launch.PositionYOffset = y;
                Shift();
                // 623m: choragwie jada z tlem srodka (przesuniecie w lewo, wysuwanie zegara); x = srodek choragwi wzgledem srodka ekranu
                bool vis = _bgCentre != null && _bgCentre.IsVisible;
                PlacePennant(_penL, y, _shiftU - CW * 0.5f + a.PenLX + a.PenW * 0.5f, vis);
                PlacePennant(_penR, y, _shiftU + CW * 0.5f + a.PenRX - a.PenW * 0.5f, vis);
            }
            ArmyPlate();
            for (int i = 0; i < _launchBtns.Count; i++)
            {
                var l = _launchBtns[i];
                bool on = l.OnBox.IsVisible;
                string k = !on ? "btn_launch_disabled" : l.B.IsPressed ? "btn_launch_pressed" : l.B.IsHovered ? "btn_launch_hover" : "btn_launch_normal";
                var s = a.Get(k);
                if (s != null && !ReferenceEquals(l.Parch.Sprite, s)) l.Parch.Sprite = s;
            }
        }


        // ------------------------------------------------------------ 299r4 (kryt-r3 R3-21): ekrany pelne bez paska mapy

        private static readonly string[] FullTypes =
        {
            "GauntletCharacterDeveloperScreen", "GauntletInventoryScreen", "GauntletPartyScreen", "GauntletQuestsScreen", "GauntletClanScreen",
            "NavalGauntletClanScreen", "GauntletKingdomScreen", "GauntletPortScreen", "GauntletCraftingScreen",
        };
        private static readonly string[] FullLayers = { "BannerKingsMapView", "BannerKingsScreen" };
        private static readonly Dictionary<Type, bool> _fullType = new Dictionary<Type, bool>();
        private static int _fullAt = Environment.TickCount - 100000, _fullLogs;
        private static bool _full, _rootHid, _rootVisBefore;
        private static Widget _rootHidW;

        /// <summary>299r4 (R3-21): na wierzchu ekran pelny - postac, ekwipunek, druzyna, zadania, rod, krolestwo, port, kuznia (typ TopScreen po nazwie, jak
        /// ScreenSkin624.ScreenOf), encyklopedia albo okna Banner Kings (warstwy BannerKingsMapView / BannerKingsScreen na mapie). Co 0,15 s.</summary>
        internal static bool FullScreen299
        {
            get
            {
                if (unchecked(Environment.TickCount - _fullAt) < 150) return _full;
                _fullAt = Environment.TickCount;
                bool f = false;
                try
                {
                    var top = ScreenManager.TopScreen;
                    if (top != null)
                    {
                        var t = top.GetType();
                        if (!_fullType.TryGetValue(t, out f))
                        {
                            for (Type x = t; x != null && !f; x = x.BaseType) f = Array.IndexOf(FullTypes, x.Name) >= 0;
                            _fullType[t] = f;
                        }
                        var ms = top as SandBox.View.Map.MapScreen;
                        if (!f && ms != null)
                        {
                            var em = ms.EncyclopediaScreenManager;
                            if (em != null && em.IsEncyclopediaOpen) f = true;
                            for (int i = 0; i < FullLayers.Length && !f; i++)
                            {
                                var gl = ms.FindLayer<TaleWorlds.Engine.GauntletUI.GauntletLayer>(FullLayers[i]);
                                var r = gl != null && gl.UIContext != null ? gl.UIContext.Root : null;
                                if (r != null && r.IsVisible && Shown(r)) f = true;   // recenzja r4: widoczne dziecko, nie sama liczba dzieci (ukryty film BK w warstwie)
                            }
                        }
                    }
                }
                catch (Exception e) { Stumble("FullScreen299", e); f = false; }
                _full = f;
                return f;
            }
        }

        /// <summary>Recenzja r4: korzen warstwy ma widoczne dziecko o niezerowym rozmiarze (do 3 poziomow) - okno naprawde na ekranie.</summary>
        private static bool Shown(Widget w, int depth = 0)
        {
            for (int i = 0; i < w.ChildCount; i++)
            {
                var c = w.GetChild(i);
                if (c == null || !c.IsVisible) continue;
                float x, y, r, b;
                if ((c.ChildCount == 0 || depth >= 2) && GlobalSkin299.RectOf(c, out x, out y, out r, out b) && r - x > 1f && b - y > 1f) return true;
                if (depth < 2 && Shown(c, depth + 1)) return true;
            }
            return false;
        }

        /// <summary>299r4 (R3-21): korzen warstwy paska (nawigacja, zegar, liczby, zbiorka, nasze tla) niewidoczny nad ekranem pelnym - gra wlacza warstwe
        /// paska nad tymi ekranami, a jej wiazania (IsInfoBarEnabled) przywracaly panel liczb po InfoOffMap. Korzen UIContext nie ma wiazan gry - zapis
        /// widocznosci i powrot po zamknieciu ekranu, przy Off, nowym drzewie i koncu gry. Pomiar BarRects624 widzi wtedy brak paska (linia gry).</summary>
        private static void FullHide(bool hide)
        {
            if (hide && _root != null)
            {
                if (!_rootHid || !ReferenceEquals(_rootHidW, _root))
                {
                    if (_rootHid) FullHide(false);
                    _rootHid = true; _rootHidW = _root; _rootVisBefore = _root.IsVisible;
                    if (_fullLogs < 3) { _fullLogs++; Log.Info(P + "299r4: ekran pelny (" + (ScreenManager.TopScreen != null ? ScreenManager.TopScreen.GetType().Name : "?") + ") - pasek mapy schowany do jego zamkniecia."); }
                }
                if (_root.IsVisible) _root.IsVisible = false;
                return;
            }
            if (!_rootHid) return;
            _rootHid = false;
            try { if (_rootHidW != null) _rootHidW.IsVisible = _rootVisBefore; } catch { }
            _rootHidW = null;
        }

        private static bool _infoHid, _infoVisBefore;
        private static int _offMapLogged;

        /// <summary>624a: na wierzchu mapa (MapScreen). Warstwa paska gry jest globalna (GauntletMapBarGlobalLayer, rzad 202): gra wlacza ja takze nad
        /// pelnoekranowymi ekranami otwieranymi z nawigacji (postac, ekwipunek, druzyna, zadania, rod, krolestwo - INavigationHandler.IsAnyElementActive),
        /// wtedy MapTimeControl.IsInMap = false, panel zegara zjezdza w dol (stan Disabled +100), zbiorka armii znika (GetIsGatherArmyVisible).</summary>
        private static bool OnMap()
        {
            return ScreenManager.TopScreen is SandBox.View.Map.MapScreen;
        }

        /// <summary>624a: prawy panel liczb (InfoBarWidget gry 541x99 z naszym tlem stylu) schowany, gdy na wierzchu nie jest mapa - na ekranach pelnoekranowych
        /// zaslanial dol prawej kolumny (pole Search ekwipunku, naglowek Prisoners druzyny, dolne wiersze list), bo te ekrany zostawiaja na dole tylko ok.
        /// 70 jednostek (SidePanel.MarginBottom ekwipunku), a rozwiniety panel ma 99 (plus sznur stylu). Na ekranie zostaje tylko lewa nawigacja (przyciski 52,
        /// nasze tlo 62 - miesci sie w 70). Widocznosc wiaze gra (@IsInfoBarEnabled, zmiana tylko przy smierci bohatera) - dlatego zapamietana wartosc sprzed
        /// schowania i przywrocenie po powrocie na mape (oraz przy Off / nowym drzewie), z tym samym warunkiem co MapInfoVM (bohater zyje).</summary>
        private static void InfoOffMap(bool onMap)
        {
            if (_info == null) return;
            if (!onMap)
            {
                if (!_infoHid) { _infoHid = true; _infoVisBefore = _info.IsVisible; }
                if (_info.IsVisible) _info.IsVisible = false;
                if (_offMapLogged < 1)
                {
                    _offMapLogged++;
                    Log.Info(P + "624a: ekran pelnoekranowy nad mapa (" + (ScreenManager.TopScreen != null ? ScreenManager.TopScreen.GetType().Name : "?") + ") - prawy panel liczb schowany, zostaje lewa nawigacja (jak miejsce zostawione przez gre).");
                }
            }
            else InfoRestore();
        }

        // ------------------------------------------------------------ 624: prostokaty paska dla wspolnej dolnej linii ekranow (ScreenSkin624.BottomLine624)

        private static Widget _r624Root, _r624Nav, _r624Frame, _r624Info, _r624Army;
        private static int _r624At = Environment.TickCount - 100000;

        /// <summary>624: prostokaty paska mapy w pikselach ekranu z ukladu poprzedniej klatki: leftTop / rightTop - wysokosc od dolu ekranu do gory lewej
        /// czesci (tlo nawigacji stylu ArmBar623Left albo nawigacja i ramka gry) i prawej (panel liczb InfoBarWidget z animacja rozwijania, tabliczka zbiorki
        /// MapGatherArmyButton) - 0, gdy niewidoczna (624a: panel liczb schowany poza mapa); leftRight - prawa krawedz lewej czesci, rightLeft - lewa krawedz
        /// prawej (0 - brak); screenH - wysokosc ekranu. Pasek w wygladzie gry (styl Off albo drzewo bez stylu) - pomiar z widzetow gry (szukanie co 0,5 s).
        /// false - brak warstwy paska albo pasek wylaczony przez gre (np. kuznia - poza nawigacja) albo brak pomiaru.</summary>
        internal static bool BarRects624(out float leftTop, out float rightTop, out float leftRight, out float rightLeft, out float screenH)
        {
            leftTop = rightTop = leftRight = rightLeft = screenH = 0f;
            if (!Geom624.Ok) return false;
            Widget root, nav, frame, info, army, bg;
            if (_root != null && _applied != 0 && (_mapBar == null || Alive(_mapBar)))
            {
                root = _root; nav = _mapBar; frame = null; info = _info; army = _armyBtn ?? _army; bg = _bgLeft;
            }
            else
            {
                if (_r624Root == null || unchecked(Environment.TickCount - _r624At) >= 500)
                {
                    _r624At = Environment.TickCount;
                    var r = FindRoot();
                    if (!ReferenceEquals(r, _r624Root) || (_r624Nav != null && !InTree(_r624Nav, r)))
                    {
                        _r624Root = r;
                        _r624Nav = r != null ? r.FindChild("MapBar", true) : null;
                        _r624Frame = _r624Nav != null ? FindLeftFrame(_r624Nav.ParentWidget) : null;
                        _r624Info = r != null ? r.FindChild("InfoBarWidget", true) : null;
                        _r624Army = r != null ? r.FindChild("MapGatherArmyButton", true) : null;
                    }
                }
                root = _r624Root; nav = _r624Nav; frame = _r624Frame; info = _r624Info; army = _r624Army; bg = null;
            }
            if (root == null) return false;
            screenH = Geom624.PageH(root);   // 624z-baza: strona UI w px (Size korzenia jest 2x wiekszy przy skali 2 - linia wychodzila 1186 j.)
            if (screenH < 1f) return false;
            bool any = false;
            Up(root, bg, screenH, ref leftTop, ref leftRight, true, ref any);
            Up(root, nav, screenH, ref leftTop, ref leftRight, true, ref any);
            Up(root, frame, screenH, ref leftTop, ref leftRight, true, ref any);
            float rl = float.MaxValue;
            Up(root, info, screenH, ref rightTop, ref rl, false, ref any);
            Up(root, army, screenH, ref rightTop, ref rl, false, ref any);
            rightLeft = rl == float.MaxValue ? 0f : rl;
            return any;
        }

        private static void Up(Widget root, Widget w, float screenH, ref float top, ref float edge, bool left, ref bool any)
        {
            if (w == null || !VisibleIn(w, root)) return;
            float h = Geom624.SizeY(w);
            if (h < 1f) return;
            float y = Geom624.PosY(w);
            if (y >= screenH - 0.5f) return;   // wysuniety pod ekran (stan Disabled)
            float t = screenH - y;
            if (t > top) top = t;
            float x = Geom624.PosX(w);
            if (left) { float r = x + Geom624.SizeX(w); if (r > edge) edge = r; }
            else if (x < edge) edge = x;
            any = true;
        }

        /// <summary>624: widzet i wszyscy rodzice do korzenia widoczni (pasek wylaczony przez gre - IsVisible=@IsEnabled na kontenerze).</summary>
        private static bool VisibleIn(Widget w, Widget root)
        {
            Widget p = w;
            for (int i = 0; i < 48 && p != null; i++)
            {
                if (!p.IsVisible) return false;
                if (ReferenceEquals(p, root)) return true;
                p = p.ParentWidget;
            }
            return false;
        }

        private static bool InTree(Widget w, Widget root)
        {
            Widget p = w;
            for (int i = 0; i < 48 && p != null; i++) { if (ReferenceEquals(p, root)) return true; p = p.ParentWidget; }
            return false;
        }

        private static void InfoRestore()
        {
            if (!_infoHid) return;
            _infoHid = false;
            try
            {
                bool alive = Hero.MainHero != null && Hero.MainHero.IsAlive;
                if (_info != null) _info.IsVisible = _infoVisBefore && alive;
            }
            catch { }
        }

        /// <summary>623q: tlo zbiorki armii bez obrazka - wszystkie warstwy (domyslne i stanow) przezroczyste we WLASNYM klonie pedzla (Off oddaje klon gry).</summary>
        private static void HideLayers(Brush b)
        {
            if (b == null) return;
            foreach (var l in b.Layers) if (l != null && l.AlphaFactor != 0f) l.AlphaFactor = 0f;
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                foreach (var l in st.GetLayers()) if (l != null && l.AlphaFactor != 0f) l.AlphaFactor = 0f;
            }
        }

        /// <summary>623s2: rozeta z rogu tla zbiorki stylu 1 (wpis 'rosette' w manifest.json) - rogi dziennika na pergaminie; null poza stylem 1.</summary>
        internal static Sprite LogRosette623 { get { var a = _cur; return a != null && a.Style == 1 && _applied == 1 ? a.Get("rosette") : null; } }

        /// <summary>623q: tabliczka zbiorki (przycisk) stoi tlem tylko przy stylu - dziennik na pergaminie mierzy wtedy przycisk, nie puste tlo 95x70.</summary>
        internal static bool ArmyPlateHidden623 { get { return _armyBtn != null && _applied != 0; } }

        private static int _armyLiftLogged;

        /// <summary>623s2: co klatke tabliczka zbiorki ZADOKOWANA na prawym panelu liczb: dol 1 jednostke W sznurze (gora InfoBarWidget = sznur stylu, tlo stylu
        /// je wypelnia) - zadnej szczeliny mapy (623q: 1 jednostka NAD sznurem plus 1 przezroczystego marginesu obrazka = pas mapy 2-3 px), prawy brzeg = prawy
        /// brzeg panelu (tlo stylu ArmBar623Right albo pasek liczb). Obrazek tabliczki to zakladka z tla zbiorki stylu (dol bez ramki, bez marginesu - generator
        /// tools/pasek623/plytka_zbiorki623s2.py). Tlo zbiorki i pasek liczb animuje gra (zwiniety/rozwiniety, 0,2 i 0,45 s) - liczone z ukladu poprzedniej klatki,
        /// w pikselach, przez skale z tla; przesuniecia z polozenia TLA (gra go nie przesuwa w poziomie, my w ogole), nie przycisku - bez sprzezenia z wlasnym
        /// przesunieciem.</summary>
        private static void ArmyPlate()
        {
            var bg = _army; var b = _armyBtn; var info = _info;
            if (bg == null || b == null || !bg.IsVisible) return;
            float lift = 0f, dx = 0f;
            float hb = bg.Bottom - bg.Top;
            if (info != null && info.IsVisible && hb > 1f && bg.SuggestedHeight > 1f)
            {
                float k = hb / bg.SuggestedHeight;   // piksele na jednostke (tlo ma rozmiar Fixed)
                float by = GY(bg) + hb, iy = GY(info);
                float over = (by - iy) / k;          // o ile dol tla wchodzi w panel liczb (jednostki; ujemne - tlo konczy sie nad panelem)
                lift = over - DockIn;
                float maxLift = Math.Max(0f, hb / k - b.SuggestedHeight);
                if (lift > maxLift) lift = maxLift;  // przycisk zostaje w obrysie tla od gory
                if (lift < -DockMax) lift = -DockMax;
                lift = (float)Math.Round(lift * 2f) * 0.5f;   // pol jednostki - bez drgania przy animacji
                // prawy brzeg: tlo stylu prawego panelu (dziecko InfoBarWidget, do prawej) albo sam pasek liczb
                Widget edge = _bgRight != null && _bgRight.IsVisible && SizeX(_bgRight) > 1f ? _bgRight : info;
                float ew = SizeX(edge), bw = SizeX(bg);
                if (ew > 1f && bw > 1f)
                {
                    dx = (float)Math.Round(((PosX(edge) + ew) - (PosX(bg) + bw)) / k);   // przycisk do prawej w tle, marginesy zero
                    if (StylB299.IsB(_applied)) dx -= ArmyInsetB;   // 299r5 (R4-81): tabliczka w obrysie ramy panelu, nie na jej naroznym okuciu
                    if (dx > DockMax) dx = DockMax; else if (dx < -DockMax) dx = -DockMax;
                }
                if (_armyLiftLogged < 2 && (Math.Abs(lift - _armyLiftLast) >= 1f || Math.Abs(dx - _armyDxLast) >= 1f))
                {
                    _armyLiftLogged++; _armyLiftLast = lift; _armyDxLast = dx;
                    Log.Info(P + "623s2: tabliczka zbiorki zadokowana na sznurze - dol tla wchodzil w panel liczb o " + over.ToString("0.#") + " jednostek, przycisk podniesiony o "
                             + lift.ToString("0.#") + " (dol " + DockIn.ToString("0") + " jedn. w sznurze), przesuniety w poziomie o " + dx.ToString("0") + " do prawego brzegu panelu (skala " + k.ToString("0.###") + ").");
                }
            }
            if (b.PositionYOffset != -lift) b.PositionYOffset = -lift;
            if (b.PositionXOffset != dx) b.PositionXOffset = dx;
        }

        private const float DockIn = 1f, DockMax = 24f;

        private static TaleWorlds.TwoDimension.Font _serif;
        private static bool _serifTried;

        /// <summary>299r5 (R4-81): pismo kart (Galahad z pedzla Kingdom.Voter.TupleName.Text, jak dymki 623n) dla plakietek Army/Fleet/Ledger/Camp w stylu B;
        /// null - brak pedzla (pismo gry zostaje). Off oddaje klon pedzla gry (Unown/RestoreAll) - pismo wraca samo.</summary>
        private static TaleWorlds.TwoDimension.Font SerifFont299()
        {
            if (_serifTried) return _serif;
            _serifTried = true;
            try { var bf = UIResourceManager.BrushFactory; var k = bf != null ? bf.GetBrush("Kingdom.Voter.TupleName.Text") : null; _serif = k != null ? k.Font : null; } catch { _serif = null; }
            return _serif;
        }

        /// <summary>299r5 (R4-77): najechany widzet paska mapy (warstwa globalna - poza TopScreen.Layers) dla polozenia dymka przy zrodle; null - brak.</summary>
        internal static Widget BarHovered299()
        {
            var r = _root ?? _r624Root;
            var em = r != null ? r.EventManager : null;
            return em != null ? em.HoveredWidget : null;
        }
        private static float _armyLiftLast = -999f, _armyDxLast = -999f;

        private static float GY(Widget w)
        {
            float y = 0f; int n = 0;
            for (Widget p = w; p != null && n < 64; p = p.ParentWidget, n++) y += p.Top;
            return y;
        }

        private static void PlacePennant(Widget w, float y, float x, bool vis)
        {
            if (w == null) return;
            if (w.PositionYOffset != y) w.PositionYOffset = y;
            if (w.PositionXOffset != x) w.PositionXOffset = x;
            if (w.IsVisible != vis) w.IsVisible = vis;
        }

        /// <summary>623k: srodek (tlo, pas 619, panel zegara z tarcza) przesuniety w lewo, gdy prawe liczby zachodza na niego (odstep Gap). Piksele ekranu z ukladu
        /// poprzedniej klatki (GlobalPosition, Size); skala = szerokosc tla srodka / CW. Nie dalej niz do prawej krawedzi lewej nawigacji + Gap. Zmiana od 1 jednostki.</summary>
        private static void Shift()
        {
            if (_bgCentre == null || !_bgCentre.IsVisible) return;
            var par = _bgCentre.ParentWidget;
            float wpx = SizeX(_bgCentre), ppx = par != null ? SizeX(par) : 0f;
            if (wpx < 1f || ppx < 1f) return;
            float k = wpx / CW;
            float mid = PosX(par) + ppx * 0.5f, half = CW * 0.5f * k, gap = Gap * k;
            float shift = 0f;
            if (_info != null && _info.IsVisible && _bgRight != null)
            {
                float rx = SizeX(_bgRight) > 1f ? PosX(_bgRight) : PosX(_info);
                float over = mid + half + gap - rx;
                if (over > 0f) shift = -over;
            }
            if (_bgLeft != null && _bgLeft.IsVisible)
            {
                float minShift = PosX(_bgLeft) + SizeX(_bgLeft) + gap - (mid - half);
                if (shift < minShift)
                {
                    // 623l: lewa nawigacja nie pozwala przesunac dosc daleko (ekrany wezsze niz 16:9, np. 1920x1200) - srodek dalej zachodzi na prawe liczby
                    if (shift < 0f && !_shiftConflictLogged)
                    {
                        _shiftConflictLogged = true;
                        Log.Info(P + "konflikt przesuniecia srodka: potrzeba " + (shift / k).ToString("0") + ", lewa nawigacja pozwala na " + Math.Min(0f, minShift / k).ToString("0") + " jednostek - srodek zachodzi na prawy pasek liczb.");
                    }
                    shift = Math.Min(0f, minShift);
                }
            }
            float u = (float)Math.Round(shift / k);
            if (Math.Abs(u - _shiftU) >= 1f) _shiftU = u;   // prog 1 jednostki - liczby zmieniajace dlugosc nie trzesa srodkiem
            if (_center.PositionXOffset != _shiftU) _center.PositionXOffset = _shiftU;
            if (_bgCentre.PositionXOffset != _shiftU) _bgCentre.PositionXOffset = _shiftU;   // nowe tlo (nowy rodzic) dostaje biezace przesuniecie
            if (_launch != null && _launch.PositionXOffset != _shiftU) _launch.PositionXOffset = _shiftU;
        }

        private static Func<Widget, float> _posX;
        private static bool _posXTried;

        /// <summary>623k: Widget.GlobalPosition.X (piksele ekranu) - jak SizeX (raz skompilowane wyrazenie; bez niego refleksja).</summary>
        private static float PosX(Widget w)
        {
            if (!_posXTried)
            {
                _posXTried = true;
                try
                {
                    var p = System.Linq.Expressions.Expression.Parameter(typeof(Widget), "w");
                    var gp = System.Linq.Expressions.Expression.Property(p, "GlobalPosition");
                    var x = System.Linq.Expressions.Expression.PropertyOrField(gp, "X");
                    _posX = System.Linq.Expressions.Expression.Lambda<Func<Widget, float>>(x, p).Compile();
                }
                catch (Exception e) { _posX = null; Log.Info(P + "GlobalPosition.X bez wyrazenia (" + e.GetType().Name + ") - refleksja."); }
            }
            if (_posX != null) return _posX(w);
            var pi = typeof(Widget).GetProperty("GlobalPosition");
            object v = pi != null ? pi.GetValue(w, null) : null;
            var f = v != null ? v.GetType().GetField("X") : null;
            return f != null ? (float)f.GetValue(v) : 0f;
        }

        /// <summary>623k: lista kropek powiadomien nawigacji (DimensionSyncWidget z MockNavigationButton) - dziecko kontenera paska; null gdy brak.</summary>
        private static Widget MockList(Widget parent)
        {
            if (parent == null) return null;
            Widget p = parent.FindChild("MockNavigationButton", true);
            for (int i = 0; i < 12 && p != null; i++)
            {
                if (ReferenceEquals(p.ParentWidget, parent)) return ReferenceEquals(p, _mapBar) ? null : p;
                p = p.ParentWidget;
            }
            return null;
        }

        private static PropertyInfo _pSize;
        private static FieldInfo _fSizeX;
        private static Func<Widget, float> _sizeX;
        private static bool _sizeXTried;

        /// <summary>Widget.Size.X (piksele ekranu) - Vector2 z System.Numerics.Vectors, zestawu bez referencji w projekcie. 623d: raz skompilowane wyrazenie
        /// (bez pakowania Vector2 i refleksji co klatke); gdy kompilacja nie wyjdzie - refleksja jak dotad.</summary>
        private static float SizeX(Widget w)
        {
            if (!_sizeXTried)
            {
                _sizeXTried = true;
                try
                {
                    var p = System.Linq.Expressions.Expression.Parameter(typeof(Widget), "w");
                    var size = System.Linq.Expressions.Expression.Property(p, "Size");
                    var x = System.Linq.Expressions.Expression.PropertyOrField(size, "X");
                    _sizeX = System.Linq.Expressions.Expression.Lambda<Func<Widget, float>>(x, p).Compile();
                }
                catch (Exception e) { _sizeX = null; Log.Info(P + "Size.X bez wyrazenia (" + e.GetType().Name + ") - refleksja."); }
            }
            if (_sizeX != null) return _sizeX(w);
            if (_pSize == null) _pSize = typeof(Widget).GetProperty("Size");
            object v = _pSize != null ? _pSize.GetValue(w, null) : null;
            if (v == null) return 0f;
            if (_fSizeX == null) _fSizeX = v.GetType().GetField("X");
            return _fSizeX != null ? (float)_fSizeX.GetValue(v) : 0f;
        }

        // ------------------------------------------------------------ przywracanie

        private static void RestoreAll(string why)
        {
            int widgets = _snaps.Count, brushes = _swapped.Count, layers = _layerOrig.Count;
            bool alive = _root != null && (_mapBar == null || Alive(_mapBar));
            RestoreBrushes();
            if (alive)
            {
                foreach (var kv in _swapped)
                {
                    try { CopyFlips(kv.Key.Brush, kv.Value); _fCloned.SetValue(kv.Key, kv.Value); kv.Key.OnBrushChanged(); } catch { }
                }
                var li = BF("MapBar.Left.Icons"); var bgb = BF("MapBar.Left.Button.Backgrounds"); var ri = BF("MapBar.Right.Icons");
                foreach (var w in All(_root))
                {
                    if (IsIcon(w))
                    {
                        var ib = _pIconBrush.GetValue(w, null) as Brush;
                        if (ib != null && (ReferenceEquals(ib, li) || ReferenceEquals(ib, bgb) || ReferenceEquals(ib, ri))) UpdateIcon(w);
                    }
                }
                foreach (var kv in _valueCols)
                {
                    try { _pNormal.SetValue(kv.Key, kv.Value[0], null); _pWarning.SetValue(kv.Key, kv.Value[1], null); } catch { }
                }
                foreach (var kv in _snaps)
                {
                    try { Put(kv.Key, kv.Value); } catch { }
                }
                foreach (var bgw in new[] { _bgLeft, _bgCentre, _bgRight, _penL, _penR })
                {
                    try { if (bgw != null && bgw.ParentWidget != null) bgw.ParentWidget.RemoveChild(bgw); } catch { }
                }
            }
            Forget();
            if (_applied != 0 || widgets + brushes + layers > 0)
                Log.Info(P + "pasek jak w grze (" + why + ") - przywrocone: widzety " + widgets + ", pedzle widzetow " + brushes + ", warstwy ikon " + layers
                         + (alive ? "" : " (drzewo paska juz nieaktualne - tylko pedzle fabryki)") + ".");
            _applied = 0;
            _appliedOrn = 0;
            _gen++;
        }

        /// <summary>623d: odwrocenia warstw ustawione przez gre na naszym klonie (strzalka rozwijania - MapInfoBarWidget.RefreshVerticalVisual) przepisane
        /// na przywracany pedzel - po Off strzalka wskazuje tak jak stan paska.</summary>
        private static void CopyFlips(Brush from, Brush to)
        {
            if (from == null || to == null || ReferenceEquals(from, to)) return;
            foreach (var st in from.Styles)
            {
                var ts = st != null ? to.GetStyle(st.Name) : null;
                if (ts == null) continue;
                foreach (var l in st.GetLayers())
                {
                    var tl = l != null ? ts.GetLayer(l.Name) : null;
                    if (tl == null) continue;
                    if (tl.VerticalFlip != l.VerticalFlip) tl.VerticalFlip = l.VerticalFlip;
                    if (tl.HorizontalFlip != l.HorizontalFlip) tl.HorizontalFlip = l.HorizontalFlip;
                }
            }
        }

        private static void ReleaseOld(bool all)
        {
            // 623d: drzewo paska jeszcze w starym stylu (warstwa paska poza ekranem przy zmianie stylu) - nic nie zwalniamy, licznik 3 s rusza w Sweep po ApplyTree
            if (!all && _old.Count > 0 && _applied != 0 && (_cur == null || _applied != _cur.Style || _appliedOrn != _cur.Orn)) return;
            for (int i = _old.Count - 1; i >= 0; i--)
            {
                if (!all && unchecked(Environment.TickCount - _old[i].Value) < 3000) continue;
                try { _old[i].Key.Release(); } catch (Exception e) { Stumble("ReleaseOld", e); }
                _old.RemoveAt(i);
            }
            if (all && _cur != null) { try { _cur.Release(); } catch { } _cur = null; }
            if (all) _loadFailStyle = -1;
        }

        // ------------------------------------------------------------ autotest i log

        private static bool _dumped;

        /// <summary>623g: raz w sesji, gdy warstwa paska jest, a ktoras czesc (MapBar, CenterPanel, InfoBarWidget) nie - drzewo widzetow do logu (Id i typ, 4 poziomy).</summary>
        private static void DumpTree()
        {
            if (_dumped) return;
            _dumped = true;
            try
            {
                var sb = new System.Text.StringBuilder();
                Dump(_root, 0, sb);
                Log.Info(P + "drzewo warstwy paska (czesci BRAK - nazwy do poprawki): " + sb.ToString());
            }
            catch (Exception e) { Log.Info(P + "drzewo warstwy paska - blad zrzutu " + e.GetType().Name + "."); }
        }

        private static void Dump(Widget w, int depth, System.Text.StringBuilder sb)
        {
            if (w == null || sb.Length > 6000) return;
            sb.Append(" [").Append(depth).Append(' ').Append(w.Id ?? "-").Append(':').Append(w.GetType().Name).Append(']');
            if (depth >= 4) return;
            for (int i = 0; i < w.ChildCount && i < 24; i++) Dump(w.GetChild(i), depth + 1, sb);
        }

        private static string Summary()
        {
            return "warstwa paska " + (_root != null ? "TAK" : "BRAK") + ", nawigacja " + (_mapBar != null ? "TAK" : "BRAK") + " (ramka " + (_leftFrame != null ? "TAK" : "BRAK")
                   + "), zegar " + (_center != null ? (_center.GetType().Name + (_fff ? " z 4. biegiem Better Time" : "")) : "BRAK")
                   + ", liczby " + (_info != null ? "TAK" : "BRAK") + ", pas 619 " + (_launch != null ? "TAK (" + _launchBtns.Count + " przyciski)" : "BRAK")
                   + ", zbiorka armii " + (_army != null ? "TAK" : "BRAK") + ", warstwy ikon w pedzlach " + _layersStyled + ", ikony odswiezone " + _iconsUpdated
                   + " (przyciski nawigacji " + _navStyled + "), liczby " + _valuesStyled + ", pedzle widzetow " + _swapped.Count
                   + " | 623g: ikony pominiete " + _iconSkips + ", bledy ikon " + _iconFails + ", widzety pominiete " + _widgetFails
                   + ", pedzle odbudowane ze wzoru " + _ownRebased + ", pedzle bez stylu " + _ownSkipped
                   + " | 623k: srodek " + CW.ToString("0") + " (przesuniecie " + _shiftU.ToString("0") + "), lewy margines " + LeftPad.ToString("0") + ", kropki powiadomien "
                   + (_mock != null ? "TAK" : "BRAK") + ", ramki gry zdjete dodatkowo " + _framesHidden
                   + " | 623m: ozdobniki " + (_cur != null && _cur.Style == 1 ? BarSkinAssets623.OrnNames[_cur.Orn] + (_cur.PanelNote.Length > 0 ? " (" + _cur.PanelNote + ")" : "") : "-")
                   + ", choragwie " + (_penL != null && _penR != null ? "TAK" : "NIE") + ", ikony wysrodkowane (wyrownanie/marginesy) " + _iconsCentred
                   + " | 623q: zbiorka armii " + (_armyBtn != null ? "jedna tabliczka (tlo bez obrazka), 623s2: zadokowana - podniesienie " + (-_armyBtn.PositionYOffset).ToString("0.#") + ", w poziomie " + _armyBtn.PositionXOffset.ToString("0") : "bez przycisku");
        }

        internal static string PhotoNote()
        {
            var top = ScreenManager.TopScreen;
            return "styl " + _applied + (_applied > 0 && _applied < BarSkinAssets623.Names.Length ? " " + BarSkinAssets623.Names[_applied] : " (gra)")
                   + ", ekran=" + (top != null ? top.GetType().Name : "-") + (top != null && !OnMap() && _cur != null && _cur.LeftPlain != null ? " (lewy panel: sam sznur)" : "") + "; " + Summary();   // 624
        }
    }
}
