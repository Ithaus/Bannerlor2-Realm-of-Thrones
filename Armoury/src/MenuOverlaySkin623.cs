using System;
using System.Collections.Generic;
using System.Reflection;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>
    /// 623p - GORNA NAKLADKA MENU W STYLU 1 PASKA (pergamin z arrasem z Bayeux). Klucz MCM MenuOverlaySkin623 ("Top Menu Overlay In Bar Style", domyslnie TAK);
    /// dziala tylko, gdy pasek mapy ma styl 1 (MapBarStyle623 = 1) i bierze ozdobniki z MapBarOrnaments623 (None / Cord only = pergamin bez arrasu, Tapestry = z arrasem).
    /// Obrazki: Images/Gora623/1_parchment (TopSkinAssets623).
    /// DROGA - SAM KOD, BEZ WSTAWEK PREFABU (jak MapBarSkin623): warstwa "MapMenuOverlay" ekranu mapy (GauntletMenuOverlayBaseView - tworzona od nowa przy kazdym
    /// menu z nakladka), film SettlementOverlay (osada) albo EncounterOverlay (spotkanie, oblezenie, armia). Co 0,5 s (i od razu przy nowym drzewie, nowych
    /// pozycjach list portretow albo zmianie klucza) przeglad drzewa:
    ///  - tla: lewy pas osady (sprite settlement_info_header zdjety, nasze tlo z 3 wycinkow jako pierwsze dziecko - jedzie z wysuwaniem gry; ekran szerszy niz
    ///    16:9 - pergamin bez arrasu rozciagany + arras w stalym rozmiarze po lewej), prawy panel (sprite podmieniony, Extend gry zostaje), polowy spotkania
    ///    (sprite army_bar zdjety, nasze tlo obok - bez odbicia, obrazek lewej polowy jest juz odwrocony), srodek spotkania, ikona wojny, ramki portretow,
    ///    rama paska postaci - zawsze Widget.Sprite KONKRETNEGO widzetu z zapisem (sprite'y gry w SpriteData nietkniete);
    ///  - ikony wiersza osady i kolumny oblezenia: Widget.Sprite + zerowane Extend (ikony stylu sa wysrodkowane w polu 40x40), mury - klon pedzla widzetu;
    ///  - przyciski (plus, strzalki stron) - wlasny klon pedzla w miejscu klonu widzetu (BrushWidget._clonedBrush), strzalki z odbiciem liczonym od pedzla gry;
    ///  - pasek miniatur postaci/oddzialow: wlasciwosci CharacterListButtonBrush / PartyListButtonBrush (gra wpisuje je do Brush co klatke) = nasze klony;
    ///  - napisy: atrament na pergaminie (klony pedzli widzetow; zmiany dzienne - prywatne pola _positiveBrush / _negativeBrush ChangeAmountTextWidget = nasze
    ///    klony: dodatnie ciemna zielen, ujemne ciemna czerwien; ostrzezenie zalogi/lojalnosci miga atramentem i czerwienia); imiona pod portretami wedlug koloru
    ///    gry (gracz, sojusznik, wrog, neutralny). Liczebnosc w rogu portretu zostaje jasna (ciemne okno portretu); tlo okna portretu - klony
    ///    PartyBackgroundBrush / CharacterBackgroundBrush (portrait_bg); ikona statkow na srodku spotkania - Widget.Color atramentem.
    /// Nasze widzety nie przyjmuja myszy; portrety, choragwie, podpowiedzi, klikniecia i strony - widzety gry, nietkniete. Off (klucz, inny styl paska,
    /// koniec gry, 8 potkniec) - kazda zmiana z zapisu z powrotem, nasze widzety usuniete: dokladnie wyglad gry. Grafika zostaje jeszcze 30 s po Off
    /// (krotkie Off -&gt; TAK bez ponownego wczytywania PNG); potem przy Off nic nie szukamy.
    /// Brak plikow - wyglad gry, log raz. Bez alokacji co klatke (co klatke tylko porownanie korzenia warstwy i liczby pozycji list).
    /// </summary>
    internal static class MenuOverlaySkin623
    {
        internal const string P = "Gorna nakladka (623p): ";

        // ------------------------------------------------------------ klucz (z MCM na zywo)
        private static bool _liveOn = true;
        private static int _liveAt = Environment.TickCount - 100000;
        private static bool _mcmBroken;
        private static int _photo = -1;             // autotest zdjec: -1 klucz gracza, 0 wymuszone Off, 1 wymuszone TAK

        internal static bool KeyOn
        {
            get
            {
                if (_photo >= 0) return _photo == 1;
                Refresh();
                return _liveOn;
            }
        }

        private static void Refresh()
        {
            if (unchecked(Environment.TickCount - _liveAt) < 500) return;
            _liveAt = Environment.TickCount;
            var s = Settings.Current;
            bool v = s == null || s.MenuOverlaySkin623;
            if (!_mcmBroken)
            {
                try { McmKey(ref v); }
                catch (Exception e) { _mcmBroken = true; Stumble("KeyOn (MCM)", e); }
            }
            _liveOn = v;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void McmKey(ref bool v)
        {
            var i = McmSettings.Instance;
            if (i == null) return;
            v = i.MenuOverlaySkin623;
        }

        /// <summary>Autotest zdjec: -1 klucz gracza, 0 nakladka chwilowo jak w grze, 1 chwilowo w stylu (klucz MCM nietkniety).</summary>
        internal static void PhotoSkin(int v) { _photo = v < 0 ? -1 : v == 0 ? 0 : 1; _acc = 1f; }

        // ------------------------------------------------------------ stan
        private static TopSkinAssets623 _cur;
        private static readonly List<KeyValuePair<TopSkinAssets623, int>> _old = new List<KeyValuePair<TopSkinAssets623, int>>();
        private static int _applied, _appliedOrn, _lastKey = -1, _stumbles, _loadFail = -1, _gen = 1;
        private static float _acc = 1f;
        private static bool _dead;
        private static string _kind;               // osada / spotkanie / armia / null (brak nakladki)
        private static string _lastNote = "-";
        private static int _applyLogs;
        private static TopSkinAssets623 _loggedAsset;

        private static Widget _root, _sow, _leftPanel, _rightPanel, _bgLeft, _arras;
        private static Widget _bgRight;                                          // 299r3: prawy panel B w trzech wycinkach (dziecko 0 RightPanel)
        private static readonly List<Widget> _added = new List<Widget>();          // 299r3: nasze widzety dodatkowe (rama paska sil) - usuwane przy Forget
        private static readonly List<BrushWidget> _bars = new List<BrushWidget>(); // 299r3: paski sil spotkania (kolor co przeglad - wiazanie gry wpisuje swoj)
        private static readonly Dictionary<TextWidget, string[]> _names = new Dictionary<TextWidget, string[]>();   // 299r3: imie pod portretem [0] gry, [1] nasze; 299r5: [2] != null - jeszcze bez pomiaru
        private static readonly Dictionary<Widget, float> _shields = new Dictionary<Widget, float>();   // 299r5 (R4-76): tarcze spotkania - OverlayTextureScale gry
        private static Widget _encHeader, _encOuter, _encAtt, _encDef;   // 299r5 (R4-76): srodek spotkania (battle_header), jego rodzic (cala nakladka), listy stron
        private static int _fitN = -1;
        private static bool _wide, _wideGuess;
        private static int _measureTries;
        private static readonly List<Widget> _halves = new List<Widget>();     // pary: polowa gry, nasze tlo
        private static readonly Widget[] _watch = new Widget[6];
        private static readonly int[] _watchN = new int[6];
        private static int _watchCount;

        private sealed class Snap
        {
            public Sprite Spr; public float EL, ER, ET, EB;
            public float SW, SH; public SizePolicy WP, HP;
            public Color Col;
            public bool Vis;
            public float PX;
            public float MT;   // 299r4 (R3-18): MarginTop (nakladka osady 16 j. od gory)
            public HorizontalAlignment HA;   // recenzja r5 (7): wyrownanie w poziomie (nakladka spotkania)
            public int Mask;
        }

        private const int MSpr = 1, MExt = 2, MSize = 4, MCol = 8, MVis = 16, MPos = 32, MTop = 64, MAlign = 128;

        // 623s4: pasek miniatur pod nakladka osady (ToggleButton gry) - pusty = ukryty (rama zwoju nie wisi pusta nad mapa)
        private static Widget _toggle, _chParties, _chChars;
        private static bool _stripHidden;
        private static readonly Dictionary<Widget, Snap> _snaps = new Dictionary<Widget, Snap>();
        private static readonly Dictionary<BrushWidget, Brush[]> _swapped = new Dictionary<BrushWidget, Brush[]>();   // [0] klon gry, [1] nasz
        private static readonly Dictionary<Widget, Brush[]> _amount = new Dictionary<Widget, Brush[]>();             // [0] _positiveBrush, [1] _negativeBrush gry
        private static readonly Dictionary<Widget, Brush[]> _strip = new Dictionary<Widget, Brush[]>();              // [0] PartyListButtonBrush, [1] CharacterListButtonBrush gry
        private static readonly Dictionary<Widget, Brush[]> _pbg = new Dictionary<Widget, Brush[]>();                // [0] PartyBackgroundBrush, [1] CharacterBackgroundBrush gry (okno portretu)
        private static readonly Dictionary<Brush, Brush> _clones = new Dictionary<Brush, Brush>();                   // pedzel gry -> nasz klon (zmiany dzienne, pasek miniatur)
        private static readonly HashSet<Brush> _mine = new HashSet<Brush>();
        private static readonly Dictionary<Widget, int> _seen = new Dictionary<Widget, int>();

        private static int _nIcons, _nTexts, _nSlots, _nButtons, _nAmount;

        internal static int Applied { get { return _applied; } }
        internal static string Kind { get { return _kind; } }
        internal static string Note { get { return _lastNote; } }

        internal static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 8) Log.Error("MenuOverlaySkin623." + where + " (potkniecie " + _stumbles + ")", e);
            if (_stumbles >= 8 && !_dead)
            {
                _dead = true;
                Log.Info(P + "8 potkniec - styl gornej nakladki wycofany do konca sesji (nakladka jak w grze).");
                try { RestoreAll("potkniecia"); } catch { }
            }
        }

        // ------------------------------------------------------------ klatka (SubModuleMain.Card5Tick, po MapBarSkin623)

        internal static void AppTick(float dt)
        {
            if (_dead) return;
            try
            {
                int bar = MapBarSkin623.Wanted;
                bool on = Campaign.Current != null && StylB299.Skinned(bar) && KeyOn;   // 299: styl 1 albo 6 (B)
                // 299: kod grafiki = styl * 10 + ozdobniki (styl B bez ozdobnikow - zawsze 0: bez arrasu na szeroki ekran)
                int orn = on ? (StylB299.IsB(bar) ? StylB299.Style * 10 : 10 + MapBarSkin623.WantedOrn(1)) : 0;   // 299r1: rodzina B (6..9)
                int key = on ? 100 + orn : 0;
                bool look = on || (_photo >= 0 && Campaign.Current != null);
                _acc += dt;
                if (!look && _applied == 0 && _cur == null && _snaps.Count == 0 && _swapped.Count == 0)
                {
                    _kind = null;
                    _root = null;
                    ReleaseOld(false);
                    StewardReport618.GoraPhotoTick623(null, false);
                    return;
                }
                bool now = key != _lastKey || _acc >= 0.5f;
                if (!now && look)
                {
                    // co klatke tylko porownania: nowy korzen warstwy (nowe menu) albo nowe pozycje list portretow - przeglad od razu, bez mrugniecia wygladem gry
                    var r = FindRoot();
                    if (!ReferenceEquals(r, _root)) now = true;
                    else if (_applied != 0)
                    {
                        for (int i = 0; i < _watchCount; i++)
                            if (_watch[i].ChildCount != _watchN[i]) { now = true; break; }
                        if (!now && _toggle != null && (StripEmpty() || (IsB() && CentreCard())) != _stripHidden) now = true;   // gra przelaczyla liste paska (klikniecie); 299r4: karta na srodku
                    }
                }
                if (now)
                {
                    _acc = 0f;
                    _lastKey = key;
                    Sweep(on, orn);
                }
                ReleaseOld(false);
                StewardReport618.GoraPhotoTick623(_kind, _applied != 0);
            }
            catch (Exception e) { Stumble("AppTick", e); }
        }

        internal static void GameEnd()
        {
            try { RestoreAll("koniec gry"); } catch (Exception e) { Stumble("GameEnd", e); }
            _photo = -1;
            _kind = null;
            if (_cur != null) { _old.Add(new KeyValuePair<TopSkinAssets623, int>(_cur, Environment.TickCount)); _cur = null; }
            ReleaseOld(true);
            _clones.Clear(); _mine.Clear();
            try { StewardReport618.GoraGameEnd623(); } catch { }
        }

        private static void DropCur()
        {
            _offAt = 0;
            if (_cur == null) return;
            _old.Add(new KeyValuePair<TopSkinAssets623, int>(_cur, Environment.TickCount));
            _cur = null;
        }

        private static int _offAt;   // TickCount poczatku Off z wczytana grafika (0 = nie Off)
        private const int OffKeepMs = 30000;

        /// <summary>Off (klucz, zdjecie autotestu bez stylu, inny styl paska) - grafika zostaje w pamieci 30 s: krotkie Off -&gt; TAK (zdjecie -off, przelaczenie
        /// w MCM, styl paska tam i z powrotem) bez ponownego wczytywania kilku MB PNG w watku gry. Dluzsze Off albo koniec kampanii - grafika zwolniona
        /// (potem AppTick wraca do wyjscia bez szukania).</summary>
        private static void OffDrop(bool on)
        {
            if (on) { _offAt = 0; return; }
            if (_cur == null) return;
            if (Campaign.Current == null) { DropCur(); return; }
            if (_offAt == 0) { _offAt = Environment.TickCount | 1; return; }
            if (unchecked(Environment.TickCount - _offAt) >= OffKeepMs) DropCur();
        }

        private static void Sweep(bool on, int orn)
        {
            OffDrop(on);
            var root = FindRoot();
            if (root == null || root.ChildCount == 0)
            {
                // nakladka zamknieta (warstwa usunieta razem z drzewem) - nic do przywracania, zapisy dawnych widzetow bez znaczenia
                if (_root != null) Forget();
                _kind = null;
                return;
            }
            if (!ReferenceEquals(root, _root) || (_sow != null && !Alive(_sow)))
            {
                Forget();
                _root = root;
            }
            if (_sow == null) _sow = root.FindChild("SettlementOverlayWidget", true);
            var mp = MobileParty.MainParty;
            _kind = _sow != null ? "osada" : mp != null && mp.Army != null ? "armia" : "spotkanie";
            if (!on)
            {
                if (_applied != 0 || Records() > 0) RestoreAll(_photo == 0 ? "zdjecie bez stylu" : "klucz Off albo inny styl paska");
                return;   // grafika zostaje do 30 s (OffDrop)
            }
            if (_cur == null || _cur.Code != orn)
            {
                if (_loadFail == orn)
                {
                    if (_applied != 0 || Records() > 0) RestoreAll("brak grafiki");
                    return;
                }
                string why;
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                var a = TopSkinAssets623.Load(orn % 10, orn / 10, out why);
                double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                if (a == null)
                {
                    _loadFail = orn;
                    Log.Info(P + "grafika (styl " + (orn / 10) + ", ozdobniki " + (orn % 10) + ") NIE wczytana - " + why + "; gorna nakladka jak w grze.");
                    if (_applied != 0 || Records() > 0) RestoreAll("brak grafiki");
                    DropCur();
                    return;
                }
                DropCur();
                _cur = a;
                _gen++;
                Log.Info(P + "grafika wczytana - " + a.Note + ", " + ms.ToString("0") + " ms.");
            }
            var cur = _cur;
            bool first = _applied == 0 || _appliedOrn != cur.Code;
            if (first) _gen++;
            if (_sow != null) ApplySettlement(cur);
            ApplyTree(cur);
            if (_sow != null && IsB()) TopGap();   // 299r4 (R3-18): nakladka osady 16 j. od gory (glowy notabli w calosci)
            if (_sow == null && IsB()) { try { Encounter(); } catch (Exception e) { Stumble("Encounter", e); } }   // 299r5 (R4-76): panel spotkania na szerokosc tresci
            if (_sow != null) StripVisibility();
            if (_sow != null) RightPanelVisibility();   // 299r1: pusty panel notabli bez pergaminu
            SlotVisibility();   // 624z: puste ramki portretow niewidoczne jak w grze
            NamesTick();
            BarsTick();
            Shadows();   // 299r4 (R3-18): cien pod panelami B
            MeasureBottom();   // 299r4 (R3-19): faktyczny dol nakladki dla kart
            Prune();
            if (_dead) return;
            _applied = 1;
            _appliedOrn = cur.Code;
            for (int i = 0; i < _watchCount; i++) _watchN[i] = _watch[i].ChildCount;
            if (first)
            {
                for (int i = 0; i < _old.Count; i++) _old[i] = new KeyValuePair<TopSkinAssets623, int>(_old[i].Key, Environment.TickCount);
                _lastNote = Summary();
                // nakladka powstaje od nowa przy kazdym menu - pelna linia przy pierwszych 6 drzewach i przy kazdej zmianie ozdobnikow/grafiki
                if (++_applyLogs <= 6 || _loggedAsset != cur)
                    Log.Info(P + "styl nalozony (" + _kind + ", ozdobniki: " + BarSkinAssets623.OrnNames[cur.Orn] + ") - " + _lastNote + (_applyLogs == 6 ? " (dalej bez tej linii dla kolejnych menu)" : "") + ".");
                _loggedAsset = cur;
            }
        }

        private static int Records() { return _snaps.Count + _swapped.Count + _amount.Count + _strip.Count + _pbg.Count + _halves.Count + _names.Count + _added.Count + _shields.Count + (_bgLeft != null ? 1 : 0) + (_bgRight != null ? 1 : 0); }

        private static Widget FindRoot()
        {
            var ms = MapScreen.Instance;
            if (ms == null) return null;
            var gl = ms.FindLayer<GauntletLayer>("MapMenuOverlay");
            var ctx = gl != null ? gl.UIContext : null;
            return ctx != null ? ctx.Root : null;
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

        /// <summary>Nowe drzewo (nowe menu) albo nakladka zamknieta: zapisy dawnych widzetow bez znaczenia (drzewo zniknelo z warstwa).</summary>
        private static void Forget()
        {
            Detach(_bgLeft); Detach(_arras); Detach(_bgRight);
            for (int i = 1; i < _halves.Count; i += 2) Detach(_halves[i]);
            for (int i = 0; i < _added.Count; i++) Detach(_added[i]);
            _added.Clear(); _bars.Clear(); _names.Clear(); _fitN = -1;
            _shields.Clear(); _encHeader = _encOuter = _encAtt = _encDef = null; _encW = -1f;
            _root = _sow = _leftPanel = _rightPanel = _bgLeft = _arras = _bgRight = null;
            _toggle = _chParties = _chChars = null;
            _stripHidden = false;
            _wide = false;
            _measureTries = 0;
            _halves.Clear();
            _watchCount = 0;
            for (int i = 0; i < _watch.Length; i++) _watch[i] = null;
            _snaps.Clear(); _swapped.Clear(); _amount.Clear(); _strip.Clear(); _pbg.Clear(); _seen.Clear();
            _applied = 0;
        }

        private static void Detach(Widget w)
        {
            try { if (w != null && w.ParentWidget != null) w.ParentWidget.RemoveChild(w); } catch { }
        }

        private static readonly List<Widget> _gone = new List<Widget>();

        private static void Prune()
        {
            PruneMap(_snaps); PruneMap(_swapped); PruneMap(_amount); PruneMap(_strip); PruneMap(_pbg); PruneMap(_seen);
        }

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
                Spr = w is BrushWidget ? null : w.Sprite, EL = w.ExtendLeft, ER = w.ExtendRight, ET = w.ExtendTop, EB = w.ExtendBottom,
                SW = w.SuggestedWidth, SH = w.SuggestedHeight, WP = w.WidthSizePolicy, HP = w.HeightSizePolicy, Col = w.Color, Vis = w.IsVisible, PX = w.PositionXOffset, MT = w.MarginTop, HA = w.HorizontalAlignment, Mask = mask,
            };
            _snaps[w] = s;
            return s;
        }

        private static void Put(Widget w, Snap s)
        {
            if ((s.Mask & MSpr) != 0 && !(w is BrushWidget)) w.Sprite = s.Spr;
            if ((s.Mask & MExt) != 0) { w.ExtendLeft = s.EL; w.ExtendRight = s.ER; w.ExtendTop = s.ET; w.ExtendBottom = s.EB; }
            if ((s.Mask & MSize) != 0) { w.SuggestedWidth = s.SW; w.SuggestedHeight = s.SH; w.WidthSizePolicy = s.WP; w.HeightSizePolicy = s.HP; }
            if ((s.Mask & MCol) != 0) w.Color = s.Col;
            if ((s.Mask & MVis) != 0) w.IsVisible = s.Vis;
            if ((s.Mask & MPos) != 0) w.PositionXOffset = s.PX;
            if ((s.Mask & MTop) != 0) w.MarginTop = s.MT;
            if ((s.Mask & MAlign) != 0) w.HorizontalAlignment = s.HA;
        }

        /// <summary>Sprite gry tego widzetu (z zapisu, gdy juz podmieniony).</summary>
        private static Sprite OrigSprite(Widget w)
        {
            Snap s;
            return _snaps.TryGetValue(w, out s) && (s.Mask & MSpr) != 0 ? s.Spr : w.Sprite;
        }

        private static void SetSprite(Widget w, Sprite s, bool zeroExt)
        {
            if (w == null || s == null || w is BrushWidget) return;
            Save(w, MSpr | (zeroExt ? MExt : 0));
            if (!ReferenceEquals(w.Sprite, s)) w.Sprite = s;
            if (zeroExt)
            {
                if (w.ExtendLeft != 0f) w.ExtendLeft = 0f;
                if (w.ExtendRight != 0f) w.ExtendRight = 0f;
                if (w.ExtendTop != 0f) w.ExtendTop = 0f;
                if (w.ExtendBottom != 0f) w.ExtendBottom = 0f;
            }
        }

        private static void HideSprite(Widget w)
        {
            if (w == null || w is BrushWidget) return;
            Save(w, MSpr);
            if (w.Sprite != null) w.Sprite = null;
        }

        private static FieldInfo _fCloned;
        private static bool _clonedTried;

        /// <summary>Wlasny klon pedzla w miejscu klonu widzetu (jak MapBarSkin623.Own). null - pole niedostepne albo pedzel bez warstwy "Default".</summary>
        private static Brush Own(BrushWidget w)
        {
            if (w == null) return null;
            if (!_clonedTried)
            {
                _clonedTried = true;
                _fCloned = typeof(BrushWidget).GetField("_clonedBrush", BindingFlags.Instance | BindingFlags.NonPublic);
                if (_fCloned == null || _fCloned.FieldType != typeof(Brush)) { _fCloned = null; Log.Info(P + "pole BrushWidget._clonedBrush nie istnieje - napisy i przyciski nakladki bez stylu."); }
            }
            if (_fCloned == null) return null;
            Brush[] rec;
            if (_swapped.TryGetValue(w, out rec))
            {
                if (ReferenceEquals(_fCloned.GetValue(w), rec[1])) return rec[1];
                _swapped.Remove(w);   // gra podmienila pedzel widzetu - nowy klon od nowa
            }
            var cur = w.Brush;
            if (cur == null) return null;
            var mine = cur.Clone();
            if (!HasDefault(mine))
            {
                var src = cur.ClonedFrom;
                mine = src != null && HasDefault(src) ? src.Clone() : null;
                if (mine == null) return null;
            }
            _fCloned.SetValue(w, mine);
            _swapped[w] = new[] { cur, mine };
            try { w.OnBrushChanged(); } catch { }
            return mine;
        }

        private static Brush GameBrush(BrushWidget w)
        {
            Brush[] rec;
            return _swapped.TryGetValue(w, out rec) ? rec[0] : w.ReadOnlyBrush;
        }

        private static bool HasDefault(Brush b)
        {
            var st = b != null ? b.DefaultStyle : null;
            return st != null && st.GetLayer("Default") != null;
        }

        private static string BaseName(Brush b)
        {
            for (int i = 0; i < 10 && b != null && b.ClonedFrom != null; i++) b = b.ClonedFrom;
            return b != null ? b.Name : null;
        }

        private static void SetAllSprite(Brush b, string layer, Sprite s, bool white)
        {
            if (b == null || s == null) return;
            var l = b.GetLayer(layer);
            if (l != null)
            {
                if (!ReferenceEquals(l.Sprite, s)) l.Sprite = s;
                if (white) l.Color = Color.White;
            }
            foreach (var st in b.Styles)
            {
                var sl = st != null ? st.GetLayer(layer) : null;
                if (sl == null) continue;
                if (!ReferenceEquals(sl.Sprite, s)) sl.Sprite = s;
                if (white) sl.Color = Color.White;
            }
        }

        private static void SetAllFlip(Brush b, string layer, bool flip)
        {
            var l = b.GetLayer(layer);
            if (l != null && l.HorizontalFlip != flip) l.HorizontalFlip = flip;
            foreach (var st in b.Styles)
            {
                var sl = st != null ? st.GetLayer(layer) : null;
                if (sl != null && sl.HorizontalFlip != flip) sl.HorizontalFlip = flip;
            }
        }

        /// <summary>Przesuniecia i poszerzenia warstw zerowane we WLASNYM klonie (obrazki stylu sa wysrodkowane w swoim polu).</summary>
        private static void ZeroOffsets(Brush b)
        {
            if (b == null) return;
            foreach (var l in b.Layers) Zero(l);
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                foreach (var l in st.GetLayers()) Zero(l);
            }
        }

        private static void Zero(IBrushLayerData l)
        {
            if (l == null) return;
            if (l.XOffset != 0f) l.XOffset = 0f;
            if (l.YOffset != 0f) l.YOffset = 0f;
            if (l.ExtendLeft != 0f) l.ExtendLeft = 0f;
            if (l.ExtendRight != 0f) l.ExtendRight = 0f;
            if (l.ExtendTop != 0f) l.ExtendTop = 0f;
            if (l.ExtendBottom != 0f) l.ExtendBottom = 0f;
        }

        /// <summary>Kolor pisma we wszystkich stylach pedzla; warn != null - klatki koloru animacji (ostrzezenie): pierwsza = kolor, reszta = warn.</summary>
        private static void Ink(Brush b, Color c, Color? warn)
        {
            if (b == null) return;
            foreach (var st in b.Styles)
                if (st != null && st.FontColor != c) st.FontColor = c;
            if (warn == null) return;
            foreach (var an in b.GetAnimations())
            {
                var sa = an != null ? an.StyleAnimation : null;
                if (sa == null) continue;
                foreach (var pr in sa.Collections)
                {
                    if (pr == null || pr.PropertyType != BrushAnimationProperty.BrushAnimationPropertyType.FontColor) continue;
                    int i = 0;
                    foreach (var kf in pr.KeyFrames) { kf.InitializeAsColor(kf.Time, i == 0 ? c : warn.Value); i++; }
                }
            }
        }

        private static Brush Clone(Brush game)
        {
            Brush c;
            if (_clones.TryGetValue(game, out c)) return c;
            c = game.Clone();
            _clones[game] = c;
            _mine.Add(c);
            return c;
        }

        // ------------------------------------------------------------ typy widzetow gry (refleksja - zestaw Widgets nie jest referencja)

        private static readonly Dictionary<string, Dictionary<Type, Type>> _isCache = new Dictionary<string, Dictionary<Type, Type>>(StringComparer.Ordinal);

        private static bool Is(Type t, string name, out Type found)
        {
            Dictionary<Type, Type> c;
            if (!_isCache.TryGetValue(name, out c)) { c = new Dictionary<Type, Type>(); _isCache[name] = c; }
            if (c.TryGetValue(t, out found)) return found != null;
            found = null;
            for (Type x = t; x != null && found == null; x = x.BaseType) if (x.Name == name) found = x;
            c[t] = found;
            return found != null;
        }

        private static readonly Dictionary<Type, bool> _popup = new Dictionary<Type, bool>();

        private static bool IsPopup(Widget w)
        {
            if (w.Id == "PopupParent") return true;
            bool p;
            var t = w.GetType();
            if (!_popup.TryGetValue(t, out p)) { p = t.Name.IndexOf("Popup", StringComparison.Ordinal) >= 0; _popup[t] = p; }
            return p;
        }

        private static FieldInfo _fPos, _fNeg, _fDirty;
        private static bool _amountTried;
        private static PropertyInfo _pParty, _pChar;
        private static bool _stripTried;
        private static PropertyInfo _pPBg, _pCBg, _pBgImg;
        private static bool _pbgTried;

        private static readonly List<Widget> _walk = new List<Widget>();

        /// <summary>Drzewo nakladki bez okienek (menu kontekstowe postaci, wybor kart klanu) - te maja wlasne tla i napisy gry.</summary>
        private static List<Widget> All(Widget root)
        {
            _walk.Clear();
            if (root == null) return _walk;
            _walk.Add(root);
            for (int i = 0; i < _walk.Count && _walk.Count < 4000; i++)
            {
                var w = _walk[i];
                for (int k = 0; k < w.ChildCount; k++)
                {
                    var c = w.GetChild(k);
                    if (c != null && !IsPopup(c)) _walk.Add(c);
                }
            }
            return _walk;
        }

        private static bool InPartyItem(Widget w)
        {
            Type t;
            Widget p = w.ParentWidget;
            for (int i = 0; i < 6 && p != null; i++, p = p.ParentWidget)
                if (Is(p.GetType(), "GameMenuPartyItemButtonWidget", out t)) return true;
            return false;
        }

        // ------------------------------------------------------------ nakladanie

        private const string SprLeft = "SPGeneral\\MapOverlay\\Settlement\\settlement_info_header";
        private const string SprRight = "SPGeneral\\MapOverlay\\Settlement\\settlement_parties_characters_header";
        private const string SprHalf = "SPGeneral\\MapOverlay\\army_bar";
        private const string SprCentre = "SPGeneral\\MapOverlay\\Encounter\\battle_header";
        private const string SprWalls = "General\\Icons\\Walls";
        private const string SprShip = "SPGeneral\\Ships\\ship_icon_medium";

        /// <summary>sprite gry -&gt; obrazek stylu (atlas); true = ikona (Extend zerowane - obrazek wysrodkowany optycznie w polu widzetu).</summary>
        private static readonly Dictionary<string, KeyValuePair<string, bool>> Map = new Dictionary<string, KeyValuePair<string, bool>>(StringComparer.Ordinal)
        {
            { "General\\Icons\\Garrison", new KeyValuePair<string, bool>("icon_garrison", true) },
            { "General\\Icons\\Militia", new KeyValuePair<string, bool>("icon_militia", true) },
            { "General\\Icons\\Food", new KeyValuePair<string, bool>("icon_food", true) },
            { "General\\Icons\\Prosperity", new KeyValuePair<string, bool>("icon_prosperity", true) },
            { "General\\Icons\\Morale", new KeyValuePair<string, bool>("icon_loyalty", true) },
            { "General\\Icons\\Morale@2x", new KeyValuePair<string, bool>("icon_siege_morale", true) },
            { "SPGeneral\\MapOverlay\\Settlement\\icon_security", new KeyValuePair<string, bool>("icon_security", true) },
            { "SPGeneral\\MapOverlay\\Settlement\\icon_crime", new KeyValuePair<string, bool>("icon_crime", true) },
            { "Map\\anchor_stroked", new KeyValuePair<string, bool>("icon_shipyard", true) },
            { SprWalls, new KeyValuePair<string, bool>("icon_walls_lvl3", true) },
            { "SPGeneral\\MapOverlay\\army_bar_portrait_slot", new KeyValuePair<string, bool>("portrait_slot", false) },
            { "SPGeneral\\MapOverlay\\Settlement\\parties_characters_group_frame", new KeyValuePair<string, bool>("strip_frame", false) },
            { "SPGeneral\\MapOverlay\\Encounter\\WarIcon", new KeyValuePair<string, bool>("war_icon", true) },
        };

        private static void ApplySettlement(TopSkinAssets623 a)
        {
            var ctx = _sow.Context;
            if (_leftPanel == null || !Alive(_leftPanel))
            {
                _leftPanel = null;
                var top = _sow.FindChild("TopListPanel", true);
                if (top != null)
                    for (int i = 0; i < top.ChildCount; i++)
                    {
                        var c = top.GetChild(i);
                        var s = c != null && !(c is BrushWidget) ? OrigSprite(c) : null;
                        if (s != null && s.Name == SprLeft) { _leftPanel = c; break; }
                    }
            }
            if (_leftPanel != null)
            {
                HideSprite(_leftPanel);
                bool wide = false;
                if (a.ArrasLayer != null && a.TopLeftPlain != null)
                {
                    float wu = WidthUnits(_leftPanel);
                    if (wu == 0f)
                    {
                        // nowe drzewo jeszcze bez ukladu (Size.X = 0): wariant z ostatniego pomiaru (ekran sie nie zmienia miedzy menu), przeglad znowu w nastepnej klatce
                        wide = _wideGuess;
                        if (++_measureTries <= 20) _acc = 0.5f;
                    }
                    else if (wu > 0f) { wide = wu > a.ArrasW * 1.2f; _wideGuess = wide; }
                }
                var sl = wide ? a.TopLeftPlain : a.TopLeft;
                float l = wide ? a.TopLeftPlainL : a.TopLeftL, r = wide ? a.TopLeftPlainR : a.TopLeftR;
                if (_bgLeft == null || !ReferenceEquals(_bgLeft.ParentWidget, _leftPanel))
                {
                    Detach(_bgLeft);
                    _bgLeft = Slices(ctx, sl, l, r);
                    _bgLeft.Id = "ArmTop623Left";
                    _bgLeft.WidthSizePolicy = SizePolicy.StretchToParent; _bgLeft.HeightSizePolicy = SizePolicy.StretchToParent;
                    _leftPanel.AddChildAtIndex(_bgLeft, 0);   // pierwsze dziecko - pod choragwia, nazwa i liczbami; jedzie z wysuwaniem gry
                }
                else SetSlices(_bgLeft, sl, l, r);
                // 299r5 (R4-75: "(+268)" ciete dolna krawedzia pasa): tlo B 8 j. w dol pod liczbami (lewy pas konczy sie nad karta - karta od 114,5)
                float mbB = IsB() ? -LeftBandExtra : 0f;
                if (_bgLeft.MarginBottom != mbB) _bgLeft.MarginBottom = mbB;
                if (wide)
                {
                    if (_arras == null || !ReferenceEquals(_arras.ParentWidget, _leftPanel))
                    {
                        Detach(_arras);
                        _arras = new Widget(ctx)
                        {
                            Id = "ArmTop623Arras", DoNotAcceptEvents = true, DoNotPassEventsToChildren = true,
                            WidthSizePolicy = SizePolicy.Fixed, HeightSizePolicy = SizePolicy.Fixed,
                            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                        };
                        _leftPanel.AddChildAtIndex(_arras, _leftPanel.GetChildIndex(_bgLeft) + 1);
                    }
                    if (!ReferenceEquals(_arras.Sprite, a.ArrasLayer)) _arras.Sprite = a.ArrasLayer;
                    if (_arras.SuggestedWidth != a.ArrasW) _arras.SuggestedWidth = a.ArrasW;
                    if (_arras.SuggestedHeight != a.ArrasH) _arras.SuggestedHeight = a.ArrasH;
                }
                else if (_arras != null) { Detach(_arras); _arras = null; }
                _wide = wide;
            }
            if (_rightPanel == null || !Alive(_rightPanel)) _rightPanel = _sow.FindChild("RightPanel", true);
            // 623s4: Extend 11 gry zostaje - gra rysuje sprite w prostokacie 967x168 (x 953, y -6 przy 1920x1080; widzet 956x157 + Extend), obrazek ma
            // dokladnie ten rozmiar (wczesniej 978x179 - sciskany o 6 % w pionie: pas imion konczyl sie nad 2. linia imienia). Widoczny pergamin do y 149
            // jak panel gry, nizej przezroczysto.
            if (_rightPanel != null)
            {
                if (a.TopRightS != null && !(_rightPanel is BrushWidget))
                {
                    // 299r3 (R2-13): styl B - panel z trzech wycinkow jako dziecko 0 (szerokosc panelu zmienia FitRightPanel); rysowany prostokat jak u gry
                    // (Extend z zapisu - ujemne marginesy)
                    var rs = Save(_rightPanel, MSpr | MExt);
                    HideSprite(_rightPanel);
                    if (_bgRight == null || !ReferenceEquals(_bgRight.ParentWidget, _rightPanel))
                    {
                        Detach(_bgRight);
                        _bgRight = Slices(ctx, a.TopRightS, a.TopRightL, a.TopRightR);
                        _bgRight.Id = "ArmTop623Right";
                        _bgRight.WidthSizePolicy = SizePolicy.StretchToParent; _bgRight.HeightSizePolicy = SizePolicy.StretchToParent;
                        _bgRight.MarginLeft = -rs.EL; _bgRight.MarginBottom = -rs.EB; _bgRight.MarginRight = -rs.ER; _bgRight.MarginTop = -rs.ET;
                        _rightPanel.AddChildAtIndex(_bgRight, 0);
                    }
                    else SetSlices(_bgRight, a.TopRightS, a.TopRightL, a.TopRightR);
                }
                else SetSprite(_rightPanel, a.TopRight, false);
            }
            if (_toggle == null || !Alive(_toggle))
            {
                _toggle = _sow.FindChild("ToggleButton", true);
                _chParties = _toggle != null ? _toggle.FindChild("ChildPartiesList", true) : null;
                _chChars = _toggle != null ? _toggle.FindChild("ChildCharactersList", true) : null;
                if (_chParties == null || _chChars == null) _toggle = null;   // inny prefab - pasek jak w grze
            }
        }

        /// <summary>623s4: pasek miniatur (ToggleButton: przycisk gry + nasza rama zwoju) pokazuje liste "drugiej strony" (oddzialy, gdy panel ma postacie, i odwrotnie) -
        /// gra wybiera Brush przycisku z widocznej listy (SettlementMenuPartyCharacterListsButtonWidget.OnLateUpdate). Pusta lista (brak oddzialow w osadzie,
        /// lista jeszcze niewybrana) = pusty pasek z rama wiszacy nad mapa pod nakladka: wtedy caly ToggleButton ukryty (klikniecie przelaczyloby panel na
        /// pusta liste - nic nie ginie); lista z miniaturami - widoczny jak w grze. Off/nowe menu - widocznosc z zapisu.</summary>
        private static bool StripEmpty()
        {
            if (_toggle == null) return false;
            Widget l = _chParties.IsVisible ? _chParties : _chChars.IsVisible ? _chChars : null;
            if (l == null) return true;
            for (int i = 0; i < l.ChildCount; i++)
            {
                var c = l.GetChild(i);
                if (c != null && c.IsVisible) return false;
            }
            return true;
        }

        private static void StripVisibility()
        {
            if (_toggle == null) return;
            // 299r4 (R3-19): przy karcie na srodku (menu osady na srodku albo karta stylu 5) pasek miniatur nachodzil na jej gorny rog - schowany jak pusty
            bool empty = StripEmpty() || (IsB() && CentreCard());
            Snap s;
            if (empty)
            {
                Save(_toggle, MVis);
                if (_toggle.IsVisible) _toggle.IsVisible = false;
            }
            else if (_snaps.TryGetValue(_toggle, out s) && (s.Mask & MVis) != 0 && _toggle.IsVisible != s.Vis) _toggle.IsVisible = s.Vis;
            _stripHidden = empty;
        }

        /// <summary>624z (at-623z2 karta5-menu-lewo-castle/village/smithy: 4-6 pustych ciemnych ramek bez twarzy): gra rysuje 6 stalych tel slotow (army_bar_portrait_slot)
        /// pod lista portretow (CharacterList / PartyList obok w tym samym rodzicu) - w grze puste tlo slotu prawie nie odcina sie od panelu, nasze portrait_slot
        /// (ciemny atrament) tak. Slot o numerze >= liczby widocznych portretow listy obok: kolor przezroczysty (bez zmiany ukladu - ListPanel nie skacze);
        /// znowu zajety - kolor z zapisu. Off/nowe menu - kolor z zapisu (Put). Lista obok nieznaleziona (inny prefab) - ramki jak dotad.</summary>
        private static void SlotVisibility()
        {
            if (_snaps.Count == 0) return;
            _slotTmp.Clear();
            foreach (var kv in _snaps)
                if ((kv.Value.Mask & MSpr) != 0 && kv.Value.Spr != null && kv.Value.Spr.Name == SprSlot) _slotTmp.Add(kv.Key);
            for (int k = 0; k < _slotTmp.Count; k++)
            {
                var w = _slotTmp[k];
                var row = w.ParentWidget;
                var box = row != null ? row.ParentWidget : null;
                if (box == null) continue;
                Widget list = null;
                for (int i = 0; i < box.ChildCount && list == null; i++)
                {
                    var c = box.GetChild(i);
                    if (c != null && !ReferenceEquals(c, row) && c is ListPanel
                        && (c.Id == "CharacterList" || c.Id == "PartyList" || c.Id == "AttackerPartyList" || c.Id == "DefenderArmyList")) list = c;   // 299r3 (R2-14): takze spotkanie
                }
                if (list == null) continue;
                int n = 0;
                for (int i = 0; i < list.ChildCount; i++) { var c = list.GetChild(i); if (c != null && c.IsVisible) n++; }
                if (!list.IsVisible) n = 0;
                int idx = row.GetChildIndex(w);
                if (idx < 0) continue;
                var s = Save(w, MCol);
                var want = idx < n ? s.Col : new Color(s.Col.Red, s.Col.Green, s.Col.Blue, 0f);
                if (w.Color != want) w.Color = want;
                if ((list.Id == "AttackerPartyList" || list.Id == "DefenderArmyList") && !_centreRows.ContainsKey(row)) _centreRows[row] = new KeyValuePair<Widget, int>(list, n);
            }
            _slotTmp.Clear();
            foreach (var kv in _centreRows) { try { CentreRow(kv.Key, kv.Value.Key, kv.Value.Value); } catch (Exception e) { Stumble("CentreRow", e); } }
            _centreRows.Clear();
        }

        private static readonly Dictionary<Widget, KeyValuePair<Widget, int>> _centreRows = new Dictionary<Widget, KeyValuePair<Widget, int>>();

        /// <summary>299r3 (R2-14, recenzja): spotkanie - widoczne ramki (pierwsze n slotow) i portrety listy wysrodkowane w rzedzie ramek: rzad i lista
        /// przesuniete o (srodek rzedu - srodek n slotow) (PositionXOffset z zapisu; pomiar z ukladu poprzedniej klatki, roznica nie zalezy od przesuniecia
        /// rzedu). n = 0 albo wszystkie - bez przesuniecia. Off - zapis oddaje polozenie gry.</summary>
        private static void CentreRow(Widget row, Widget list, int n)
        {
            if (row == null || list == null) return;
            int total = 0;
            float sx0 = float.MaxValue, sx1 = float.MinValue;
            for (int i = 0; i < row.ChildCount; i++)
            {
                var c = row.GetChild(i);
                if (c == null) continue;
                total++;
                float x, y, r, b;
                if (i < n && GlobalSkin299.RectOf(c, out x, out y, out r, out b)) { sx0 = Math.Min(sx0, x); sx1 = Math.Max(sx1, r); }
            }
            var rs = Save(row, MPos);
            var ls = Save(list, MPos);
            float dx = 0f;
            float rx, ry, rr, rb;
            if (n > 0 && n < total && sx1 > sx0 && GlobalSkin299.RectOf(row, out rx, out ry, out rr, out rb) && rr - rx > 1f)
            {
                float sc = row.Context != null && row.Context.Scale > 0.01f ? row.Context.Scale : 1f;
                dx = (float)Math.Round(((rx + rr) * 0.5f - (sx0 + sx1) * 0.5f) / sc);
            }
            float rp = rs.PX + dx, lp = ls.PX + dx;
            if (Math.Abs(row.PositionXOffset - rp) > 0.5f) row.PositionXOffset = rp;
            if (Math.Abs(list.PositionXOffset - lp) > 0.5f) list.PositionXOffset = lp;
        }

        private const string SprSlot = "SPGeneral\\MapOverlay\\army_bar_portrait_slot";
        private static readonly List<Widget> _slotTmp = new List<Widget>();

        /// <summary>299r1 (krytyka A1 P1): w podmenu osady (Smithy, Arena...) prawy panel notabli (RightPanel) nie ma zadnego portretu, a nasz pergamin
        /// TopRight wisial nad mapa jako pusty jasny pas 960x145. Gdy w RightPanel jest lista CharacterList/PartyList i zadna nie ma widocznego dziecka
        /// (albo lista schowana) - sprite panelu schowany (zapis; nastepny przeglad z portretami - pergamin z powrotem przez ApplySettlement).
        /// Inny prefab (brak list) - bez zmian.</summary>
        private static void RightPanelVisibility()
        {
            if (_rightPanel == null || _rightPanel is BrushWidget) return;
            _rpTmp.Clear();
            _rpTmp.Add(_rightPanel);
            bool found = false, any = false;
            int count = 0;
            for (int i = 0; i < _rpTmp.Count && _rpTmp.Count < 600; i++)
            {
                var w = _rpTmp[i];
                if (i > 0 && !w.IsVisible) continue;   // schowane poddrzewo - jego portrety nie sa widoczne
                if (ReferenceEquals(w, _toggle)) continue;   // pasek miniatur ma wlasna widocznosc (StripVisibility)
                // 299r2 (kryt-r1 E15, zdjecia karta5-*-port_menu / castle_dungeon: pusty pergamin 960x145 z samym "+"): w prefabie gry Id "CharacterList"
                // i "PartyList" maja DWA widzety - ContainerPageControlWidget (strony, z widocznymi dziecmi-strzalkami) i w nim ListPanel z portretami.
                // Dotad liczyl sie pierwszy (strzalki = "jest portret") - panel nigdy nie znikal. Teraz tylko ListPanel; kontener - schodzimy nizej.
                if ((w.Id == "CharacterList" || w.Id == "PartyList") && w is ListPanel)
                {
                    found = true;
                    int vis = 0;
                    for (int k = 0; k < w.ChildCount; k++) { var c = w.GetChild(k); if (c != null && c.IsVisible) vis++; }
                    if (vis > 0) { any = true; count = Math.Max(count, vis); }
                    continue;
                }
                for (int k = 0; k < w.ChildCount; k++) { var c = w.GetChild(k); if (c != null) _rpTmp.Add(c); }
            }
            _rpTmp.Clear();
            if (found && !any) HideSprite(_rightPanel);
            if (_bgRight != null && _bgRight.IsVisible != (!found || any)) _bgRight.IsVisible = !found || any;   // 299r3: ukryty przy 0 portretow
            FitRightPanel(found ? count : -1);
        }

        // 299r3 (R2-13): krok portretu 125 + 12 (CharacterPanels.Margin), lewy margines list 60, przycisk "+" 52 + 15, odstep za ostatnim portretem 48
        private const float PortraitStep = 137f, ListLeft = 60f, PlusArea = 67f, FitGap = 48f;

        /// <summary>299r3 (R2-13, kryt-r2: panel notabli 960 px przy 1 portrecie - 800 px pustki): w stylu B szerokosc prawego panelu = lewy margines list
        /// + portrety x krok + 48 + miejsce na "+" (1..5 portretow; 6 i wiecej - strony gry, szerokosc gry). Panel wyrownany do prawej, wiec zweza sie od lewej;
        /// pasek miniatur (ToggleButton, PositionXOffset liczony od szerokosci gry) jedzie razem z lewa krawedzia. Zapis rozmiaru i przesuniecia - Off oddaje gre.</summary>
        private static void FitRightPanel(int n)
        {
            if (_rightPanel == null || _bgRight == null) return;   // styl 1 albo inny prefab - szerokosc gry
            var s = Save(_rightPanel, MSize);
            float full = s.SW;
            float want = full;
            if (n >= 1 && n <= 5) want = Math.Min(full, ListLeft + n * PortraitStep - 12f + FitGap + PlusArea);
            if (_rightPanel.SuggestedWidth != want) _rightPanel.SuggestedWidth = want;
            if (_toggle != null)
            {
                var t = Save(_toggle, MPos);
                float px = t.PX + (full - want);
                if (_toggle.PositionXOffset != px) _toggle.PositionXOffset = px;
            }
            if (n != _fitN) { _fitN = n; if (_applyLogs <= 6) Log.Info(P + "panel notabli: portretow " + n + ", szerokosc " + want.ToString("0") + " (gry " + full.ToString("0") + ")."); }
        }

        private static readonly List<Widget> _rpTmp = new List<Widget>();

        private static void ApplyTree(TopSkinAssets623 a)
        {
            var ctx = _root.Context;
            _nIcons = _nTexts = _nSlots = _nButtons = _nAmount = 0;
            foreach (var w in All(_root))
            {
                try
                {
                    int seen;
                    if (_seen.TryGetValue(w, out seen) && seen == _gen) { Count(w); continue; }
                    var bw = w as BrushWidget;
                    if (bw == null)
                    {
                        if (w is ListPanel) Watch(w);
                        else PlainWidget(w, a, ctx);
                        _seen[w] = _gen;
                        Count(w);
                        continue;
                    }
                    Type t;
                    var wt = w.GetType();
                    if (w.Id == "AttackerSidePowerLevel" || w.Id == "DefenderSidePowerLevel") { PowerBar(bw, a); _seen[w] = _gen; continue; }
                    if (Is(wt, "ChangeAmountTextWidget", out t)) { Amount(w, t, a); _seen[w] = _gen; continue; }
                    if (Is(wt, "SettlementMenuPartyCharacterListsButtonWidget", out t)) { Strip(w, t, a); _seen[w] = _gen; continue; }
                    if (Is(wt, "GameMenuPartyItemButtonWidget", out t)) PortraitBg(w, t, a);   // dalej zwykla sciezka (pedzel przycisku bez zmian)
                    string bn = BaseName(GameBrush(bw));
                    switch (bn)
                    {
                        case "SettlementWallsIconBrush":
                            {
                                var b = Own(bw);
                                if (b != null)
                                {
                                    SetAllSprite(b, "1", a.Get("icon_walls_lvl1"), false);
                                    SetAllSprite(b, "2", a.Get("icon_walls_lvl2"), false);
                                    SetAllSprite(b, "3", a.Get("icon_walls_lvl3"), false);
                                    ZeroOffsets(b);
                                }
                                break;
                            }
                        case "SettlementAddCompanionButton":
                            {
                                var b = Own(bw);
                                if (b != null) { SetAllSprite(b, "Default", a.Get("plus_button"), false); ZeroOffsets(b); }
                                break;
                            }
                        case "EncounterDefenderPageButton":
                        case "EncounterAttackerPageButton":
                            {
                                // strzalka stylu (page_arrow) wskazuje w lewo jak arrow_pointing_left gry - odbicie jak w pedzlu gry (obronca/nastepna strona z odbiciem = w prawo)
                                var g = GameBrush(bw);
                                var gl = g != null ? g.GetLayer("Default") : null;
                                bool flip = gl != null && gl.HorizontalFlip;
                                var b = Own(bw);
                                if (b != null) { SetAllSprite(b, "Default", a.Get("page_arrow"), false); SetAllFlip(b, "Default", flip); ZeroOffsets(b); }
                                break;
                            }
                        case "SettlementValuesTextBrush":
                            {
                                var b = Own(bw);
                                Ink(b, a.Text, a.Warning);
                                MinFont(b, ValuesFontMin);   // 299r3 (R2-13): liczby nakladki min. 14 px (1080p) - czcionka 22 j.
                                break;
                            }
                        case "MapTextBrushGal":
                        case "GameMenu.Text":
                            Ink(Own(bw), a.Text, null);
                            break;
                        case "EncounterTextBrush":
                            if (!(w is TextWidget)) break;
                            if (InPartyItem(w))
                            {
                                if (w.Id != "NameTextWidget") break;   // liczebnosc i statki na ciemnym oknie portretu - jasne jak w grze
                                Ink(Own(bw), NameColour(GameBrush(bw), a), null);
                                OneLine((TextWidget)w);
                            }
                            else Ink(Own(bw), a.Text, null);   // "1/2" stron, kolumna oblezenia
                            break;
                    }
                    _seen[w] = _gen;
                    Count(w);
                }
                catch (Exception e)
                {
                    _widgetFails++;
                    if (_widgetFails <= 3) Log.Info(P + "widzet pominiety (" + _widgetFails + ") - " + (w.Id ?? w.GetType().Name) + ": " + e.GetType().Name + " " + e.Message);
                }
            }
        }

        private static int _widgetFails;

        private static void Count(Widget w)
        {
            var bw = w as BrushWidget;
            if (bw != null)
            {
                if (_swapped.ContainsKey(bw)) { if (w is TextWidget) _nTexts++; else _nButtons++; }
                else if (_amount.ContainsKey(w)) _nAmount++;
                return;
            }
            Snap s;
            if (!_snaps.TryGetValue(w, out s) || (s.Mask & MSpr) == 0 || s.Spr == null) return;
            if (s.Spr.Name == "SPGeneral\\MapOverlay\\army_bar_portrait_slot") _nSlots++;
            else if ((s.Mask & MExt) != 0) _nIcons++;
        }

        private static void PlainWidget(Widget w, TopSkinAssets623 a, UIContext ctx)
        {
            var s = OrigSprite(w);
            if (s == null) return;
            string n = s.Name;
            if (n == null) return;
            if (n == SprCentre) { SetSprite(w, a.EncCentre, false); _encHeader = w; return; }
            if (n == SprHalf) { Half(w, a, ctx); return; }
            if (n == SprShip)
            {
                // liczba statkow na srodku spotkania (Naval): ikona atramentem jak liczba obok; na ciemnym oknie portretu jasna jak w grze
                if (!InPartyItem(w))
                {
                    Save(w, MCol);
                    if (w.Color != a.Text) w.Color = a.Text;
                }
                return;
            }
            KeyValuePair<string, bool> m;
            if (!Map.TryGetValue(n, out m)) return;
            var art = a.Get(m.Key);
            if (art == null) return;
            SetSprite(w, art, m.Value);
            if (n == SprWalls && (w.SuggestedWidth != art.Width || w.SuggestedHeight != art.Height))
            {
                // mury oblezenia: wieza stylu ma proporcje 28x36 - widzet w tym rozmiarze (wyrownanie gry: srodek, gora)
                Save(w, MSize);
                w.WidthSizePolicy = SizePolicy.Fixed; w.HeightSizePolicy = SizePolicy.Fixed;
                w.SuggestedWidth = art.Width; w.SuggestedHeight = art.Height;
            }
        }

        /// <summary>Polowa spotkania: sprite army_bar zdjety, nasze tlo (3 wycinki, bez odbicia) zaraz za nia w rodzicu, te same marginesy (zakladka 25 w srodku).</summary>
        private static void Half(Widget w, TopSkinAssets623 a, UIContext ctx)
        {
            var p = w.ParentWidget;
            if (p == null) return;
            bool left = w.HorizontalFlip;
            var sl = left ? a.EncL : a.EncR;
            float l = left ? a.EncLL : a.EncRL, r = left ? a.EncLR : a.EncRR;
            HideSprite(w);
            Widget bg = null;
            for (int i = 0; i < _halves.Count; i += 2) if (ReferenceEquals(_halves[i], w)) { bg = _halves[i + 1]; break; }
            if (bg == null || !ReferenceEquals(bg.ParentWidget, p))
            {
                Detach(bg);
                for (int i = 0; i < _halves.Count; i += 2) if (ReferenceEquals(_halves[i], w)) { _halves.RemoveAt(i); _halves.RemoveAt(i); break; }
                bg = Slices(ctx, sl, l, r);
                bg.Id = left ? "ArmTop623EncL" : "ArmTop623EncR";
                bg.WidthSizePolicy = SizePolicy.StretchToParent; bg.HeightSizePolicy = SizePolicy.StretchToParent;
                bg.MarginLeft = w.MarginLeft; bg.MarginRight = w.MarginRight; bg.MarginTop = w.MarginTop; bg.MarginBottom = w.MarginBottom;
                if (IsB()) bg.MarginBottom = w.MarginBottom + EncCut;   // 299r5 (R4-76): pas B 160 j. (pole 190 gry - portrety z imionami koncza sie na 155)
                p.AddChildAtIndex(bg, p.GetChildIndex(w) + 1);   // nad zdjetym tlem gry, pod kolumnami i portretami
                _halves.Add(w); _halves.Add(bg);
            }
            else SetSlices(bg, sl, l, r);
        }

        private static void Watch(Widget w)
        {
            string id = w.Id;
            if (id != "CharacterList" && id != "PartyList" && id != "AttackerPartyList" && id != "DefenderArmyList" && id != "ChildPartiesList" && id != "ChildCharactersList") return;
            for (int i = 0; i < _watchCount; i++) if (ReferenceEquals(_watch[i], w)) return;
            if (_watchCount >= _watch.Length) return;
            _watch[_watchCount] = w; _watchN[_watchCount] = w.ChildCount; _watchCount++;
        }

        private static readonly Color NameInkB = Color.ConvertStringToColor("#3A2A18FF");

        private static Color NameColour(Brush game, TopSkinAssets623 a)
        {
            if (IsB()) return NameInkB;   // 299r5 (R4-75: imie 'Amanda' zielone): w stylu B jeden kolor imion - strona widac z herbu i polozenia
            if (game == null) return a.NameNeutral;
            var c = game.DefaultStyle != null ? game.DefaultStyle.FontColor : game.FontColor;
            if (Near(c, 0x8C, 0xDB, 0xB5)) return a.NamePlayer;
            if (Near(c, 0xDD, 0x54, 0x54)) return a.NameEnemy;
            if (Near(c, 0x4E, 0xE0, 0x4C)) return a.NameAlly;
            return a.NameNeutral;
        }

        private static bool Near(Color c, int r, int g, int b)
        {
            return Math.Abs(c.Red * 255f - r) < 14f && Math.Abs(c.Green * 255f - g) < 14f && Math.Abs(c.Blue * 255f - b) < 14f;
        }

        /// <summary>Zmiany dzienne "(+4)" / "(-2)": gra wpisuje do Brush prywatne pola _positiveBrush / _negativeBrush przy kazdej zmianie liczby - pola = nasze klony
        /// (ciemna zielen / ciemna czerwien), _isVisualsDirty = false - gra wpisze pedzel w najblizszej klatce.</summary>
        private static void Amount(Widget w, Type t, TopSkinAssets623 a)
        {
            if (!_amountTried)
            {
                _amountTried = true;
                var f = BindingFlags.Instance | BindingFlags.NonPublic;
                _fPos = t.GetField("_positiveBrush", f); _fNeg = t.GetField("_negativeBrush", f); _fDirty = t.GetField("_isVisualsDirty", f);
                if (_fPos == null || _fNeg == null || _fDirty == null || _fPos.FieldType != typeof(Brush) || _fNeg.FieldType != typeof(Brush) || _fDirty.FieldType != typeof(bool))
                {
                    _fPos = _fNeg = _fDirty = null;
                    Log.Info(P + "pola ChangeAmountTextWidget nie istnieja (inna wersja gry) - zmiany dzienne w kolorach gry.");
                }
            }
            if (_fPos == null) return;
            Brush[] rec;
            if (!_amount.TryGetValue(w, out rec))
            {
                var pos = _fPos.GetValue(w) as Brush; var neg = _fNeg.GetValue(w) as Brush;
                if (pos == null || neg == null || _mine.Contains(pos) || _mine.Contains(neg)) return;
                rec = new[] { pos, neg };
                _amount[w] = rec;
            }
            var mp = Clone(rec[0]); var mn = Clone(rec[1]);
            Ink(mp, a.Positive, null); Ink(mn, a.Negative, null);
            if (IsB()) { MinFont(mp, ChangeFontMin); MinFont(mn, ChangeFontMin); }   // 299r4 (R3-18): zmiany dzienne "(+13)" min. 14 px (byly 10-11 px)
            bool ch = false;
            if (!ReferenceEquals(_fPos.GetValue(w), mp)) { _fPos.SetValue(w, mp); ch = true; }
            if (!ReferenceEquals(_fNeg.GetValue(w), mn)) { _fNeg.SetValue(w, mn); ch = true; }
            if (ch) _fDirty.SetValue(w, false);
        }

        /// <summary>Przycisk paska miniatur (postacie / oddzialy): gra co klatke wpisuje do Brush wlasciwosc CharacterListButtonBrush albo PartyListButtonBrush -
        /// te wlasciwosci = nasze klony (obrazek stylu, bez zabarwienia ROT #f76868 / #595959; stany jasnosci najechania i wcisniecia gry zostaja).</summary>
        private static void Strip(Widget w, Type t, TopSkinAssets623 a)
        {
            if (!_stripTried)
            {
                _stripTried = true;
                _pParty = t.GetProperty("PartyListButtonBrush"); _pChar = t.GetProperty("CharacterListButtonBrush");
                if (_pParty == null || _pChar == null || _pParty.PropertyType != typeof(Brush) || _pChar.PropertyType != typeof(Brush) || !_pParty.CanWrite || !_pChar.CanWrite)
                {
                    _pParty = _pChar = null;
                    Log.Info(P + "wlasciwosci przycisku paska miniatur nie istnieja (inna wersja gry) - pasek miniatur jak w grze.");
                }
            }
            if (_pParty == null) return;
            Brush[] rec;
            if (!_strip.TryGetValue(w, out rec))
            {
                var pb = _pParty.GetValue(w, null) as Brush; var cb = _pChar.GetValue(w, null) as Brush;
                if (pb == null || cb == null || _mine.Contains(pb) || _mine.Contains(cb)) return;
                rec = new[] { pb, cb };
                _strip[w] = rec;
            }
            var mp = Clone(rec[0]); var mc = Clone(rec[1]);
            SetAllSprite(mp, "Default", a.Get("strip_parties"), true);
            SetAllSprite(mc, "Default", a.Get("strip_chars"), true);
            if (!ReferenceEquals(_pParty.GetValue(w, null), mp)) _pParty.SetValue(w, mp, null);
            if (!ReferenceEquals(_pChar.GetValue(w, null), mc)) _pChar.SetValue(w, mc, null);
            _nButtons++;
        }

        /// <summary>Tlo okna portretu (GameMenuPartyItemButtonWidget): gra wpisuje PartyBackgroundBrush / CharacterBackgroundBrush do BackgroundImageWidget.Brush
        /// raz, przy pierwszej klatce widzetu - wlasciwosci = nasze klony (sprite portrait_bg - ciemny atrament zamiast czerni ROT, alfa stanow 0.5/0.4/0.3 gry
        /// zostaje); gdy gra juz wpisala swoj pedzel - BackgroundImageWidget.Brush = nasz klon od razu. Off: wlasciwosci i pedzel tla z powrotem.</summary>
        private static void PortraitBg(Widget w, Type t, TopSkinAssets623 a)
        {
            if (!_pbgTried)
            {
                _pbgTried = true;
                _pPBg = t.GetProperty("PartyBackgroundBrush"); _pCBg = t.GetProperty("CharacterBackgroundBrush"); _pBgImg = t.GetProperty("BackgroundImageWidget");
                if (_pPBg == null || _pCBg == null || _pBgImg == null || _pPBg.PropertyType != typeof(Brush) || _pCBg.PropertyType != typeof(Brush)
                    || !_pPBg.CanWrite || !_pCBg.CanWrite || !typeof(BrushWidget).IsAssignableFrom(_pBgImg.PropertyType))
                {
                    _pPBg = _pCBg = _pBgImg = null;
                    Log.Info(P + "wlasciwosci tla portretu nie istnieja (inna wersja gry) - tlo portretow jak w grze.");
                }
            }
            if (_pPBg == null) return;
            var spr = a.Get("portrait_bg");
            if (spr == null) return;
            Brush[] rec;
            if (!_pbg.TryGetValue(w, out rec))
            {
                var pb = _pPBg.GetValue(w, null) as Brush; var cb = _pCBg.GetValue(w, null) as Brush;
                if (pb == null || cb == null || Ours(pb) || Ours(cb)) return;
                rec = new[] { pb, cb };
                _pbg[w] = rec;
            }
            var mp = Clone(rec[0]); var mc = Clone(rec[1]);
            SetAllSprite(mp, "Default", spr, true);   // kolor warstwy bialy (ROT: #000000) - kolor daje obrazek, AlphaFactor stanow gry zostaje
            SetAllSprite(mc, "Default", spr, true);
            if (!ReferenceEquals(_pPBg.GetValue(w, null), mp)) _pPBg.SetValue(w, mp, null);
            if (!ReferenceEquals(_pCBg.GetValue(w, null), mc)) _pCBg.SetValue(w, mc, null);
            var img = _pBgImg.GetValue(w, null) as BrushWidget;
            var cur = img != null ? img.ReadOnlyBrush : null;
            if (cur == null || Ours(cur)) return;
            string bn = BaseName(cur);
            if (bn == null) return;
            if (bn == BaseName(rec[0])) img.Brush = mp;
            else if (bn == BaseName(rec[1])) img.Brush = mc;
        }

        /// <summary>Pedzel nasz albo klon naszego (lancuch ClonedFrom).</summary>
        private static bool Ours(Brush b)
        {
            for (int i = 0; i < 10 && b != null; i++, b = b.ClonedFrom) if (_mine.Contains(b)) return true;
            return false;
        }

        private static void RestorePortraitBg(Widget w, Brush[] rec)
        {
            _pPBg.SetValue(w, rec[0], null); _pCBg.SetValue(w, rec[1], null);
            var img = _pBgImg.GetValue(w, null) as BrushWidget;
            var cur = img != null ? img.ReadOnlyBrush : null;
            if (cur == null || !Ours(cur)) return;
            string bn = BaseName(cur);
            img.Brush = bn == BaseName(rec[1]) ? rec[1] : rec[0];
        }

        // ------------------------------------------------------------ 299r3: imiona w 1 linii, liczby, pasek sil

        private const int ValuesFontMin = 22;
        // 299r4 (R3-18): zmiany dzienne "(+13)" min. 20 j. (byly 10-11 px); liczby zostaja 22 j. - 24 j. wypychaly 9 kolumn twierdzy poza lewy pas 960 j.
        private const int ChangeFontMin = 22;   // 299r5 (R4-75: liczby 10-11 px): 22 j. jak liczby
        private const int NameMaxChars = 15;

        private static void MinFont(Brush b, int min)
        {
            if (b == null) return;
            foreach (var st in b.Styles)
                if (st != null && st.FontSize < min) st.FontSize = min;
        }

        /// <summary>299r3 (R2-13) / 299r5 (kryt-r4 R4-75, R4-76): imie pod portretem - najwyzej 2 linie wedlug szerokosci zmierzonej czcionka widzetu
        /// (pole 125 j. ma wysokosc 45 = 2 linie pisma 16). Miesci sie w 2 liniach (zawijanie po slowach jak w TextWidget) - imie bez zmian; nie - 1. linia
        /// po slowach, 2. linia ucieta z wielokropkiem ("Przemyslaw's" / "Party" zamiast "Przemyslaw's..."). Bez pomiaru (widzet bez ukladu: nowe drzewo,
        /// ukryty wariant imienia gry) - imie gry zostaje, pomiar w nastepnym przegladzie (dotad: ciecie wedlug liczby znakow - 'Clayton the W...' mimo miejsca).
        /// Napis gry pamietany; gra wpisze nowe imie - od nowa. Off - imie gry.</summary>
        private static void OneLine(TextWidget tw)
        {
            if (tw == null) return;
            string cur = tw.Text ?? "";
            string[] rec;
            if (_names.TryGetValue(tw, out rec) && cur == rec[1] && rec[2] == null) return;
            if (rec != null && cur == rec[1]) cur = rec[0];   // ponowny pomiar imienia jeszcze nieprzycietego
            float x, y, r, b;
            var rb = tw.ReadOnlyBrush;
            float fs = rb != null && rb.FontSize > 4 ? rb.FontSize : 16f;
            float sc = tw.Context != null && tw.Context.Scale > 0.01f ? tw.Context.Scale : 1f;
            float avail = tw.IsVisible && tw.WidthSizePolicy != SizePolicy.CoverChildren && GlobalSkin299.RectOf(tw, out x, out y, out r, out b) && r - x > 20f * sc ? (r - x) / sc - 4f : 0f;
            string shown = null;
            if (avail > 0f && TextW(tw, rb, "W", fs) > 0f) shown = Fit2(tw, rb, cur, fs, avail);
            if (shown == null) { _names[tw] = new[] { cur, cur, "?" }; return; }   // bez pomiaru - imie gry, ponowienie w NamesTick
            _names[tw] = new[] { cur, shown, null };
            if (shown != cur) tw.Text = shown;
        }

        /// <summary>299r5: napis w najwyzej 2 liniach o szerokosci avail (jednostki) - zawijanie po slowach; za dlugi - 2. linia z wielokropkiem.</summary>
        private static string Fit2(TextWidget tw, Brush rb, string text, float fs, float avail)
        {
            if (TextW(tw, rb, text, fs) <= avail) return text;
            var words = text.Split(' ');
            string l1 = "";
            int i = 0;
            for (; i < words.Length; i++)
            {
                string t = l1.Length == 0 ? words[i] : l1 + " " + words[i];
                if (TextW(tw, rb, t, fs) > avail && l1.Length > 0) break;
                l1 = t;
                if (TextW(tw, rb, l1, fs) > avail) { i++; break; }   // jedno slowo szersze niz pole - samo w 1. linii (ciete nizej)
            }
            if (TextW(tw, rb, l1, fs) > avail) l1 = Cut(tw, rb, l1, fs, avail);
            if (i >= words.Length) return l1;
            string l2 = string.Join(" ", words, i, words.Length - i);
            if (TextW(tw, rb, l2, fs) > avail) l2 = Cut(tw, rb, l2, fs, avail);
            return l1 + "\n" + l2;
        }

        private static string Cut(TextWidget tw, Brush rb, string t, float fs, float avail)
        {
            int n = t.Length - 1;
            while (n > 2 && TextW(tw, rb, t.Substring(0, n).TrimEnd() + "...", fs) > avail) n--;
            return t.Substring(0, n).TrimEnd() + "...";
        }

        /// <summary>299r4: szerokosc napisu w jednostkach (czcionka pedzla albo domyslna, mapowana jak w TextWidget); 0 - brak czcionki.</summary>
        private static float TextW(TextWidget tw, Brush rb, string text, float fs)
        {
            try
            {
                var ff = tw.Context != null ? tw.Context.FontFactory : null;
                if (ff == null) return 0f;
                var f = rb != null && rb.Font != null ? rb.Font : ff.DefaultFont;
                if (f == null) return 0f;
                var mf = ff.GetMappedFontForLocalization(f.Name) ?? f;
                if (mf.Size <= 0) return 0f;
                return mf.GetWordWidth(text, 0f) * fs / mf.Size;
            }
            catch { return 0f; }
        }

        private static readonly List<TextWidget> _nameTmp = new List<TextWidget>();

        private static void NamesTick()
        {
            if (_names.Count == 0) return;
            _nameTmp.Clear();
            foreach (var kv in _names) { if (!Alive(kv.Key)) continue; if (kv.Key.Text != kv.Value[1] || kv.Value[2] != null) _nameTmp.Add(kv.Key); }
            for (int i = 0; i < _nameTmp.Count; i++) OneLine(_nameTmp[i]);
            _nameTmp.Clear();
        }

        private static readonly Color BarWax = Color.ConvertStringToColor("#7A1E14FF"), BarOchre = Color.ConvertStringToColor("#A8823AFF");
        private static readonly Color BarIron = Color.ConvertStringToColor("#2B2724FF"), BarBrass = Color.ConvertStringToColor("#B68A32FF");

        /// <summary>299r3 (R2-14): pasek sil spotkania - plaski wosk (atakujacy) i ochra (obroncy) zamiast czerwieni i brazu gry, w ramce zelaza z mosiezna
        /// linia (nasz widzet za PowerLevelComparerWidget). Kolor co przeglad (gra wiaze Brush.Color z VM).</summary>
        private static void PowerBar(BrushWidget w, TopSkinAssets623 a)
        {
            var b = Own(w);
            if (b == null) return;
            Sprite blank = null;
            try { var sd = UIResourceManager.SpriteData; blank = sd != null ? sd.GetSprite("BlankWhiteSquare_9") : null; } catch { }
            if (blank != null) SetAllSprite(b, "Default", blank, false);
            if (!_bars.Contains(w)) _bars.Add(w);
            // rama za porownaniem sil: PowerLevelComparerWidget = rodzic listy PowerListPanel
            Widget cmp = w;
            for (int i = 0; i < 6 && cmp != null && cmp.Id != "PowerListPanel"; i++) cmp = cmp.ParentWidget;
            cmp = cmp != null ? cmp.ParentWidget : null;
            var par = cmp != null ? cmp.ParentWidget : null;
            if (par == null || blank == null) return;
            for (int i = 0; i < _added.Count; i++) if (ReferenceEquals(_added[i].ParentWidget, par) && _added[i].Id == "ArmTop623PowerFrame") return;
            int at = par.GetChildIndex(cmp);
            var ctx = par.Context;
            var outer = new Widget(ctx)
            {
                Id = "ArmTop623PowerFrame", DoNotAcceptEvents = true, Sprite = blank, Color = BarIron,
                WidthSizePolicy = SizePolicy.Fixed, HeightSizePolicy = SizePolicy.Fixed,
                SuggestedWidth = cmp.SuggestedWidth + 10f, SuggestedHeight = cmp.SuggestedHeight + 10f,
                HorizontalAlignment = cmp.HorizontalAlignment, VerticalAlignment = cmp.VerticalAlignment,
                MarginBottom = cmp.MarginBottom - 5f, MarginTop = cmp.MarginTop - 5f, PositionXOffset = cmp.PositionXOffset, PositionYOffset = cmp.PositionYOffset,
            };
            outer.AddChild(new Widget(ctx)
            {
                DoNotAcceptEvents = true, Sprite = blank, Color = BarBrass, WidthSizePolicy = SizePolicy.StretchToParent, HeightSizePolicy = SizePolicy.StretchToParent,
                MarginLeft = 3f, MarginRight = 3f, MarginTop = 3f, MarginBottom = 3f,
            });
            outer.AddChild(new Widget(ctx)
            {
                DoNotAcceptEvents = true, Sprite = blank, Color = BarIron, WidthSizePolicy = SizePolicy.StretchToParent, HeightSizePolicy = SizePolicy.StretchToParent,
                MarginLeft = 4f, MarginRight = 4f, MarginTop = 4f, MarginBottom = 4f,
            });
            par.AddChildAtIndex(outer, Math.Max(0, at));
            _added.Add(outer);
        }

        private static void BarsTick()
        {
            for (int i = _bars.Count - 1; i >= 0; i--)
            {
                var w = _bars[i];
                if (!Alive(w)) { _bars.RemoveAt(i); continue; }
                Brush[] rec;
                if (!_swapped.TryGetValue(w, out rec)) continue;
                var c = w.Id == "AttackerSidePowerLevel" ? BarWax : BarOchre;
                var b = rec[1];
                foreach (var st in b.Styles)
                {
                    var l = st != null ? st.GetLayer("Default") : null;
                    if (l != null && l.Color != c) l.Color = c;
                }
                var bl = b.GetLayer("Default");
                if (bl != null && bl.Color != c) bl.Color = c;
                // 299r4 (R3-18: pasek sil jaskrawy czerwien/zolc): klon powstaje z pedzla po zmianach warstwy globalnej (nasycenie, jasnosc, nakladka kamienia) -
                // w naszym klonie czynniki neutralne, kolor daje sam wosk/ochra
                Neutral(bl);
                foreach (var st in b.Styles) { var l = st != null ? st.GetLayer("Default") : null; Neutral(l); }
            }
        }

        private static void Neutral(IBrushLayerData l)
        {
            if (l == null) return;
            if (l.ColorFactor != 1f) l.ColorFactor = 1f;
            if (l.SaturationFactor != 0f) l.SaturationFactor = 0f;
            if (l.ValueFactor != 0f) l.ValueFactor = 0f;
            if (l.HueFactor != 0f) l.HueFactor = 0f;
            if (l.OverlayMethod != BrushOverlayMethod.None) l.OverlayMethod = BrushOverlayMethod.None;
        }


        // ------------------------------------------------------------ 299r4 (kryt-r3 R3-18, R3-19)

        internal const float TopGap299 = 16f;

        private static bool IsB() { return StylB299.IsB(MapBarSkin623.Wanted); }

        /// <summary>R3-19: karta na srodku - menu osady na srodku (CampMenuCard619 bez dokowania po lewej) albo karta stylu 5.</summary>
        private static bool CentreCard()
        {
            try { return (CampMenuCard619.Loaded && !CampMenuCard619.LeftDocked) || Card5.IsOpen; } catch { return false; }
        }

        /// <summary>R3-18 (glowy notabli uciete gorna krawedzia ekranu): gorny pas osady (TopListPanel) i pasek miniatur (ToggleButton) 16 j. nizej -
        /// MarginTop (PositionYOffset animuje gra przy wjezdzie). Zapis MarginTop - Off/inny styl oddaje gre. Karta po lewej zaczyna sie 114,5 - lewy pas
        /// (ok. 80 j.) dalej nad nia.</summary>
        private static void TopGap()
        {
            for (int i = 0; i < _sow.ChildCount; i++)
            {
                var c = _sow.GetChild(i);
                if (c == null || (c.Id != "TopListPanel" && c.Id != "ToggleButton")) continue;
                var sn = Save(c, MTop);
                float want = sn.MT + TopGap299 + (c.Id == "ToggleButton" ? LeftBandExtra + 4f : 0f);   // 299r5: pasek miniatur pod wydluzonym pasem, nie na nim
                if (c.MarginTop != want) c.MarginTop = want;
            }
        }

        private static Sprite _blank;

        // ------------------------------------------------------------ 299r5 (kryt-r4 R4-76): spotkanie w stylu B

        private const float EncCut = 30f, LeftBandExtra = 8f;
        private static float _encW = -1f;

        /// <summary>R4-76 (REGRESJA gora623p-spotkanie: pas pergaminu na cala szerokosc przy y 0, 70% pusty, przecina plakietke osady, nazwy stron uciete):
        /// cala nakladka spotkania (rodzic srodka battle_header - Widget StretchToParent gry) dostaje szerokosc tresci: 280 + 140 j. na portret najliczniejszej
        /// strony (2..5 - strona gry ma 5 portretow; 2 portrety = 1120 j.) i 16 j. od gory; wiecej niz szerokosc ekranu bez 32 j. - szerokosc gry. Polowy
        /// (StretchToParent) dziela ja po rowno, portrety i ramki wysrodkowane jak dotad (CentreRow). Tlo polowek 160 j. (Half). Tarcze stron: OverlayTextureScale
        /// 0,6 (gra 1 = herb powiekszony 2,5 raza - na tarczy samo tlo herbu, bez godla) - caly herb (BannerCode tej strony) na tarczy. Zapisy - Off oddaje gre.</summary>
        private static void Encounter()
        {
            if (_encHeader == null || !Alive(_encHeader)) return;
            var outer = _encHeader.ParentWidget;
            if (outer == null || ReferenceEquals(outer, _root)) return;
            _encOuter = outer;
            if (_encAtt == null || !Alive(_encAtt)) _encAtt = _root.FindChild("AttackerPartyList", true);
            if (_encDef == null || !Alive(_encDef)) _encDef = _root.FindChild("DefenderArmyList", true);
            int n = Math.Max(Visible(_encAtt), Visible(_encDef));
            if (n < 2) n = 2;
            if (n > 5) n = 5;
            float want = 280f + 140f * n;
            want *= 2f;
            float page = _root.SuggestedWidth > 100f ? _root.SuggestedWidth : 1920f;
            var s = Save(outer, MSize | MTop | MAlign);   // recenzja r5 (7): takze wyrownanie - Off oddaje gre w calosci
            if (want > page - 32f)
            {
                if (outer.WidthSizePolicy != s.WP) outer.WidthSizePolicy = s.WP;
                if (outer.SuggestedWidth != s.SW) outer.SuggestedWidth = s.SW;
                if (outer.HorizontalAlignment != s.HA) outer.HorizontalAlignment = s.HA;
            }
            else
            {
                if (outer.WidthSizePolicy != SizePolicy.Fixed) outer.WidthSizePolicy = SizePolicy.Fixed;
                if (outer.SuggestedWidth != want) outer.SuggestedWidth = want;
                if (outer.HorizontalAlignment != HorizontalAlignment.Center) outer.HorizontalAlignment = HorizontalAlignment.Center;   // prefab gry: Center
            }
            float mt = s.MT + TopGap299;
            if (outer.MarginTop != mt) outer.MarginTop = mt;
            if (want != _encW) { _encW = want; if (_applyLogs <= 6) Log.Info(P + "spotkanie (299r5): portretow strony " + n + ", szerokosc nakladki " + (want > page - 32f ? "gry" : want.ToString("0")) + ", 16 j. od gory."); }
            Shield(_root.FindChild("AttackerPartyBanner", true));
            Shield(_root.FindChild("DefenderPartyBanner", true));
        }

        private static int Visible(Widget list)
        {
            if (list == null || !list.IsVisible) return 0;
            int v = 0;
            for (int i = 0; i < list.ChildCount; i++) { var c = list.GetChild(i); if (c != null && c.IsVisible) v++; }
            return v;
        }

        private const float ShieldScale = 0.6f;

        private static void Shield(Widget w)
        {
            if (w == null) return;
            float cur = GetScale(w);
            if (cur < 0f) return;
            if (!_shields.ContainsKey(w)) _shields[w] = cur;
            if (Math.Abs(cur - ShieldScale) > 0.001f) SetScale(w, ShieldScale);
        }

        private static PropertyInfo _pOverlay;
        private static bool _overlayTried;

        private static float GetScale(Widget w)
        {
            if (!_overlayTried) { _overlayTried = true; _pOverlay = typeof(MaskedTextureWidget).GetProperty("OverlayTextureScale"); }
            var m = w as MaskedTextureWidget;
            if (m == null || _pOverlay == null) return -1f;
            return (float)_pOverlay.GetValue(m, null);
        }

        private static void SetScale(Widget w, float v)
        {
            var m = w as MaskedTextureWidget;
            if (m == null || _pOverlay == null) return;
            _pOverlay.SetValue(m, v, null);
        }

        /// <summary>R3-18: cien pod panelami stylu B (lewy pas osady, panel notabli, polowy spotkania) jako pierwsze dzieci panelu, pod naszym tlem.
        /// Recenzja r4 (twardy klocek pod ozdobnymi narozami): cien tylko pod dolna krawedzia, wciety 20 j. z obu bokow (naroza ramy go nie odslaniaja),
        /// miekki - 5 pasow po 2 j. z alfa 0,07 nalozonych na siebie (przy krawedzi ok. 0,30, na koncu 0,07). Nasze widzety (_added) - usuwane przy Forget/Off.</summary>
        private static void Shadows()
        {
            if (!IsB()) return;
            if (_blank == null) { try { var sd = UIResourceManager.SpriteData; _blank = sd != null ? sd.GetSprite("BlankWhiteSquare_9") : null; } catch { } }
            if (_blank == null) return;
            Shade(_leftPanel, _bgLeft);
            Shade(_rightPanel, _bgRight);
            for (int i = 1; i < _halves.Count; i += 2) Shade(_halves[i].ParentWidget, _halves[i]);
        }

        private static void Shade(Widget panel, Widget bg)
        {
            if (panel == null || bg == null || !ReferenceEquals(bg.ParentWidget, panel)) return;
            for (int i = 0; i < _added.Count; i++) if (_added[i].Id == "ArmTop299Shadow" && ReferenceEquals(_added[i].Tag, bg)) { if (_added[i].IsVisible != bg.IsVisible) _added[i].IsVisible = bg.IsVisible; return; }
            int at = panel.GetChildIndex(bg);
            var sh = new Widget(panel.Context)
            {
                Id = "ArmTop299Shadow", DoNotAcceptEvents = true, DoNotPassEventsToChildren = true,
                WidthSizePolicy = SizePolicy.StretchToParent, HeightSizePolicy = SizePolicy.StretchToParent,
                MarginLeft = bg.MarginLeft + 20f, MarginRight = bg.MarginRight + 20f, MarginTop = bg.MarginTop + 20f, MarginBottom = bg.MarginBottom - 10f,
                Tag = bg, IsVisible = bg.IsVisible,
            };
            for (int k = 0; k < 5; k++)
                sh.AddChild(new Widget(panel.Context)
                {
                    DoNotAcceptEvents = true, Sprite = _blank, Color = new Color(0.03f, 0.02f, 0.01f, 0.07f),
                    WidthSizePolicy = SizePolicy.StretchToParent, HeightSizePolicy = SizePolicy.StretchToParent,
                    MarginLeft = k * 2f, MarginRight = k * 2f, MarginBottom = k * 2f,   // nizsze pasy wezsze i krotsze - miekki brzeg
                });
            panel.AddChildAtIndex(sh, Math.Max(0, at));
            _added.Add(sh);
        }

        private static float _bottom299 = -1f;

        /// <summary>R3-19: faktyczny dol gornej nakladki w jednostkach ekranu 1080 (lewy pas, panel notabli, pasek miniatur, polowy i srodek spotkania; uklad
        /// poprzedniej klatki); -1 - brak nakladki albo pomiaru. Dla kart na srodku (zespol kart moze brac ten pomiar zamiast wlasnego przegladu drzewa).</summary>
        internal static float Bottom299 { get { return _root != null && _applied != 0 ? _bottom299 : -1f; } }

        private static void MeasureBottom()
        {
            float best = -1f;
            float sc = _root != null && _root.Context != null && _root.Context.Scale > 0.01f ? _root.Context.Scale : 1f;
            Low(_bgLeft, sc, ref best); Low(_bgRight, sc, ref best);
            if (_toggle != null && _toggle.IsVisible) Low(_toggle, sc, ref best);
            for (int i = 1; i < _halves.Count; i += 2) Low(_halves[i], sc, ref best);
            _bottom299 = best;
        }

        private static void Low(Widget w, float sc, ref float best)
        {
            float x, y, r, b;
            if (w == null || !w.IsVisible || !GlobalSkin299.RectOf(w, out x, out y, out r, out b) || b - y < 1f) return;
            float u = b / sc;
            if (u > best && u < 400f) best = u;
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

        private static void SetSlices(Widget box, Sprite[] s, float l, float r)
        {
            if (box.ChildCount < 3) return;
            var a = box.GetChild(0); var m = box.GetChild(1); var b = box.GetChild(2);
            if (!ReferenceEquals(a.Sprite, s[0])) a.Sprite = s[0];
            if (!ReferenceEquals(m.Sprite, s[1])) m.Sprite = s[1];
            if (!ReferenceEquals(b.Sprite, s[2])) b.Sprite = s[2];
            if (a.SuggestedWidth != l) a.SuggestedWidth = l;
            if (m.MarginLeft != l) m.MarginLeft = l;
            if (m.MarginRight != r) m.MarginRight = r;
            if (b.SuggestedWidth != r) b.SuggestedWidth = r;
        }

        // ------------------------------------------------------------ szerokosc lewego pasa w jednostkach gry (Size to System.Numerics.Vector2 - wyrazenie)

        private static Func<Widget, float> _sizeX;
        private static bool _sizeXTried;

        private static float WidthUnits(Widget w)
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
                catch (Exception e) { _sizeX = null; Log.Info(P + "Size.X niedostepne (" + e.GetType().Name + ") - lewy pas zawsze jak na 16:9."); }
            }
            if (_sizeX == null) return -1f;   // pomiar niedostepny - zawsze jak na 16:9 (bez ponawiania)
            if (w.SuggestedHeight <= 0f) return 0f;
            float scale = w.ScaledSuggestedHeight / w.SuggestedHeight;
            return scale > 0.01f ? _sizeX(w) / scale : 0f;
        }

        // ------------------------------------------------------------ przywracanie

        private static void RestoreAll(string why)
        {
            int n = Records();
            bool alive = _root != null && ReferenceEquals(FindRoot(), _root);
            if (alive)
            {
                foreach (var kv in _snaps) { try { Put(kv.Key, kv.Value); } catch { } }
                if (_fCloned != null)
                    foreach (var kv in _swapped)
                    {
                        try
                        {
                            if (!ReferenceEquals(_fCloned.GetValue(kv.Key), kv.Value[1])) continue;   // gra juz podmienila pedzel - jej zostaje
                            _fCloned.SetValue(kv.Key, kv.Value[0]);
                            kv.Key.OnBrushChanged();
                        }
                        catch { }
                    }
                if (_fPos != null)
                    foreach (var kv in _amount)
                    {
                        try { _fPos.SetValue(kv.Key, kv.Value[0]); _fNeg.SetValue(kv.Key, kv.Value[1]); _fDirty.SetValue(kv.Key, false); } catch { }
                    }
                if (_pParty != null)
                    foreach (var kv in _strip)
                    {
                        try { _pParty.SetValue(kv.Key, kv.Value[0], null); _pChar.SetValue(kv.Key, kv.Value[1], null); } catch { }
                    }
                if (_pPBg != null)
                    foreach (var kv in _pbg) { try { RestorePortraitBg(kv.Key, kv.Value); } catch { } }
                foreach (var kv in _names) { try { if (kv.Key.Text == kv.Value[1]) kv.Key.Text = kv.Value[0]; } catch { } }
                foreach (var kv in _shields) { try { SetScale(kv.Key, kv.Value); } catch { } }
            }
            var root = _root;
            Forget();   // usuwa nasze tla (lewy pas, arras, polowy spotkania)
            if (alive) _root = root;   // to samo drzewo - przy ponownym TAK nakladane od nowa bez czekania na nowe menu
            if (n > 0 && (_applyLogs <= 6 || why != "zdjecie bez stylu")) Log.Info(P + "nakladka jak w grze (" + why + ") - przywrocone zapisy: " + n + (alive ? "" : " (drzewo juz zamkniete)") + ".");
            _applied = 0;
            _appliedOrn = 0;
            _gen++;
        }

        private static void ReleaseOld(bool all)
        {
            if (!all && _old.Count > 0 && _applied != 0 && (_cur == null || _appliedOrn != _cur.Code)) return;
            for (int i = _old.Count - 1; i >= 0; i--)
            {
                if (!all && unchecked(Environment.TickCount - _old[i].Value) < 3000) continue;
                try { _old[i].Key.Release(); } catch (Exception e) { Stumble("ReleaseOld", e); }
                _old.RemoveAt(i);
            }
            if (all) _loadFail = -1;
        }

        private static string Summary()
        {
            return (_sow != null ? "osada: lewy pas " + (_leftPanel != null ? (_wide ? "TAK (szeroki ekran: pergamin + arras " + (_cur != null ? _cur.ArrasW.ToString("0") : "-") + ")" : "TAK") : "NIE")
                                   + ", prawy panel " + (_rightPanel != null ? "TAK" : "NIE")
                                   + ", pasek miniatur " + (_toggle == null ? "jak w grze" : _stripHidden ? "pusty - ukryty" : "widoczny")
                                 : "spotkanie: polowy " + (_halves.Count / 2))
                   + ", ikony " + _nIcons + ", ramki portretow " + _nSlots + ", napisy " + _nTexts + ", zmiany dzienne " + _nAmount + ", przyciski " + _nButtons
                   + ", listy portretow " + _watchCount + (_widgetFails > 0 ? ", widzety pominiete " + _widgetFails : "");
        }

        internal static string PhotoNote()
        {
            return "klucz " + (KeyOn ? "TAK" : "NIE") + ", styl paska " + MapBarSkin623.Wanted + ", nakladka " + (_kind ?? "brak") + ", " + (_applied != 0 ? "w stylu (" + _lastNote + ")" : "jak w grze");
        }
    }
}
