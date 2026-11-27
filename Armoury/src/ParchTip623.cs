using System;
using System.IO;
using TaleWorlds.Core;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using EngineTex = TaleWorlds.Engine.Texture;
using UiTex = TaleWorlds.TwoDimension.Texture;

namespace Armoury
{
    /// <summary>623e: klucz typu dymka pergaminowego w rejestrze dymkow gry (InformationManager.RegisterTooltip) - sam znacznik, tekst idzie w args[0].</summary>
    public sealed class ParchHint623
    {
    }

    /// <summary>623e: VM dymka pergaminowego - jak HintVM gry (Text z args[0], IsActive od razu). Konstruktor (Type, object[]) publiczny - wola go
    /// Activator.CreateInstance w GauntletInformationView.OnShowTooltip.</summary>
    public sealed class ParchHintVM : TooltipBaseVM
    {
        private string _text = "";
        private string _paper = "";

        public ParchHintVM(Type invokedType, object[] invokedArgs) : base(invokedType, invokedArgs)
        {
            try { Text = invokedArgs != null && invokedArgs.Length > 0 ? (invokedArgs[0] as string ?? "") : ""; } catch { }
            string paper = "";
            try { paper = ParchTip623.Paper(); } catch { }
            PaperSprite = paper.Length > 0 ? paper : "BlankWhiteSquare_9";
            PaperTint = paper.Length > 0 ? new Color(1f, 1f, 1f, 1f) : Color.FromUint(0xFFEFE3C2u);
            // Recenzja 624z: dymek obok kursora (FixedMouse, 30 w prawo i w dol) tylko nad pasem mapy - przy dolnym brzegu ekranu (przyciski Army/Fleet/Ledger/Camp,
            // Details zbiorki) FixedMouse dosuwa dymek na kursor i wskazany przycisk; tam polozenie gry (FixedMouseMirrored - dymek nad przyciskiem).
            bool beside = true;
            try { beside = TaleWorlds.InputSystem.Input.MousePositionRanged.y < BarZone624; } catch { }
            BesideCursor = beside;
            IsActive = true;
        }

        /// <summary>Recenzja 624z: dolny pas ekranu (czesc wysokosci od gory), w ktorym dymek zostaje lustrzany jak w grze - pasek mapy od ok. 990/1080.</summary>
        internal const float BarZone624 = 0.9f;

        private bool _beside = true;

        /// <summary>Recenzja 624z: widoczny TooltipWidget FixedMouse (true) albo FixedMouseMirrored (Mirrored) w ArmParchHint623.xml.</summary>
        [DataSourceProperty]
        public bool BesideCursor
        {
            get { return _beside; }
            set { if (value != _beside) { _beside = value; OnPropertyChangedWithValue(value, "BesideCursor"); OnPropertyChangedWithValue(!value, "Mirrored"); } }
        }

        [DataSourceProperty]
        public bool Mirrored { get { return !_beside; } }

        [DataSourceProperty]
        public string Text
        {
            get { return _text; }
            set { if (value != _text) { _text = value ?? ""; OnPropertyChangedWithValue(_text, "Text"); } }
        }

        /// <summary>623k: sprite papieru (Images/Card5/card5_tip_paper.png, kolor bialy) albo BlankWhiteSquare_9 w kolorze #EFE3C2 (gladki pergamin jak 623e).</summary>
        [DataSourceProperty]
        public string PaperSprite
        {
            get { return _paper; }
            set { if (value != _paper) { _paper = value ?? ""; OnPropertyChangedWithValue(_paper, "PaperSprite"); } }
        }

        private Color _tint = new Color(1f, 1f, 1f, 1f);

        [DataSourceProperty]
        public Color PaperTint
        {
            get { return _tint; }
            set { if (!value.Equals(_tint)) { _tint = value; OnPropertyChangedWithValue(_tint, "PaperTint"); } }
        }

        protected override void OnFinalizeInternal() { IsActive = false; }
    }

    /// <summary>
    /// 623e - DYMEK NA PERGAMINIE dla kart stylu 5 (wiersze, sekcje, przyciski, wiersze decyzji Card5Ask, opcje i fakty karty menu ArmCampCard5) i przyciskow
    /// paska mapy (Army/Fleet/Ledger/Camp MapBarLaunch619, Details zbiorki armii). Zamiast czarnego dymka gry (MBInformationManager.ShowHint = HintTooltip)
    /// wlasny typ dymka w rejestrze gry: RegisterTooltip&lt;ParchHint623, ParchHintVM&gt;(.., "ArmParchHint623") raz na proces, prefab GUI/Prefabs/ArmParchHint623.xml
    /// (TooltipWidget gry: polozenie przy myszce jak dymek gry, lustrzane przy brzegu - nigdy poza ekranem, wejscie z zanikaniem; pergamin, ramka atramentem,
    /// pismo kart Kingdom.Voter.TupleName.Text, szerokosc do 420). Gaszenie bez zmian: MBInformationManager.HideInformations (HideTooltip gasi kazdy dymek) -
    /// koniec najechania (zjechanie myszy), zamkniecie karty (Card5.Close) albo nowy dymek - jak czarny dymek gry (zmiana ekranu sama go nie gasi).
    /// Klucz MCM ParchmentTooltip623 (od razu, bez restartu); NIE albo brak prefabu / prefab nieznany fabryce widzetow / nieudana rejestracja = czarny dymek
    /// gry dokladnie jak dotad. Bledny XML znanego prefabu nie ma zapasu (ShowTooltip gry nie rzuca).
    /// Bez zmian (dymek gry): bogate dymki przedmiotow (lup z rabunku wsi na karcie menu - ExecuteBeginTooltip przedmiotu gry).
    /// </summary>
    internal static class ParchTip623
    {
        internal const string Movie = "ArmParchHint623";
        private static bool _registered, _tried;
        private static int _stumbles;
        private static string _status = "nie rejestrowany";

        internal static string StatusText { get { return _status; } }
        internal static bool Registered { get { return _registered; } }

        /// <summary>Raz na proces (SubModuleMain.OnBeforeInitialModuleScreenSetAsRoot). Bez pliku prefabu - bez rejestracji (zapas: dymek gry).</summary>
        internal static void Register()
        {
            if (_tried) return;
            _tried = true;
            try
            {
                string prefab = MapVillageTooltip.ModulePath("GUI", "Prefabs", Movie + ".xml");
                if (prefab == null || !System.IO.File.Exists(prefab))
                {
                    _status = "BRAK prefabu GUI/Prefabs\\" + Movie + ".xml - zapas (czarny dymek gry)";
                    Log.Info("Dymek pergaminowy (623e): " + _status + ".");
                    return;
                }
                Action<ParchHintVM, object[]> cb = (vm, args) => { };
                InformationManager.RegisterTooltip<ParchHint623, ParchHintVM>(cb, Movie);
                _registered = true;
                _status = "zarejestrowany";
                Log.Info("Dymek pergaminowy (623e): " + Movie + " zarejestrowany (prefab " + prefab + ").");
            }
            catch (Exception e) { _registered = false; _status = "rejestracja nieudana (" + e.GetType().Name + ") - zapas"; Log.Error("ParchTip623.Register", e); }
        }

        internal static void Unregister()
        {
            try { if (_registered) InformationManager.UnregisterTooltip<ParchHint623>(); } catch { }
            _registered = false;
        }

        /// <summary>Recenzja 623e: ShowTooltip gry nie rzuca (GauntletInformationView sam lapie blad LoadMovie), wiec catch w Show nie jest zapasem.
        /// Przed pierwszym pergaminem (raz, juz po zaladowaniu GUI) sprawdzamy, czy fabryka widzetow zna prefab; nie zna = czarny dymek gry na cala sesje.
        /// Bledny XML znanego prefabu dalej nie ma zapasu (gra zglasza asercje, dymka brak).</summary>
        private static int _known; // 0 nie sprawdzano, 1 znany, -1 nieznany

        private static bool PrefabKnown()
        {
            if (_known != 0) return _known > 0;
            bool ok = false;
            try
            {
                var p = typeof(TaleWorlds.Engine.GauntletUI.UIResourceManager).GetProperty("WidgetFactory", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                var wf = p != null ? p.GetValue(null, null) : null;
                var m = wf != null ? wf.GetType().GetMethod("IsCustomType", new[] { typeof(string) }) : null;
                ok = m != null && (bool)m.Invoke(wf, new object[] { Movie });
            }
            catch { ok = false; }
            _known = ok ? 1 : -1;
            if (!ok) { _status = "prefab " + Movie + " nieznany fabryce widzetow - zapas (czarny dymek gry)"; Log.Info("Dymek pergaminowy (623e): " + _status + "."); }
            return ok;
        }

        internal static bool On
        {
            get { try { var s = Settings.Current; return _registered && s != null && s.ParchmentTooltip623 && PrefabKnown(); } catch { return false; } }
        }

        /// <summary>Podpowiedz przy najechaniu: pergamin (klucz TAK i zarejestrowany) albo czarny dymek gry. Pusty tekst - nic.</summary>
        internal static void Show(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (On)
            {
                try { InformationManager.ShowTooltip(typeof(ParchHint623), text); return; }
                catch (Exception e)
                {
                    _stumbles++;
                    if (_stumbles <= 3) Log.Error("ParchTip623.Show (potkniecie " + _stumbles + ") - dymek gry", e);
                }
            }
            try { MBInformationManager.ShowHint(text); } catch { }
        }

        // ------------------------------------------------------------ 623k: papier dymka (ziarno pergaminu)
        // Wlasny magazyn, NIE StoryPictures.Acquire (tam w pamieci zostaje jeden obrazek - dymek nad otwarta karta zwolnilby jej pergamin). Plik wczytany raz na
        // proces (512x256, ok. 0,5 MB w pamieci karty), tekstura do konca procesu; wpis w SpriteData przy kazdym dymku (SpriteData.Reload wymienia slownik).
        // Brak / zly plik = "" (gladki kolor pod tekstem, jak 623e), linia logu raz. 623s1: plik musi byc PNG RGBA (RGB = blekit, patrz nizej).
        internal const string PaperStem = "card5_tip_paper";
        internal const string PaperName = "arm_tip623_paper";
        // 299: [0] styl 1 (Images/Card5), [1] styl B (Images/Card5/6_leather_iron) - ta sama nazwa sprite'a, w SpriteData papier biezacego stylu
        private static readonly EngineTex[] _paperEngine = new EngineTex[2];
        private static readonly UiTex[] _paperUi = new UiTex[2];
        private static readonly ArmFileSprite[] _paperSprite = new ArmFileSprite[2];
        private static readonly bool[] _paperTried = new bool[2];

        private static int _paperLast = -1;
        private static int _paperSwitchAt;

        /// <summary>299 recenzja: papier drugiego stylu zwolniony 10 s po przelaczeniu stylu (dymki rysowane starym papierem zdaza zniknac);
        /// _paperTried drugiego stylu kasowane - powrot do niego wczyta papier od nowa.</summary>
        private static void PaperDropOther(int k)
        {
            if (k != _paperLast) { _paperLast = k; _paperSwitchAt = Environment.TickCount | 1; return; }
            int o = 1 - k;
            if (_paperSprite[o] == null || _paperSwitchAt == 0 || unchecked(Environment.TickCount - _paperSwitchAt) < 10000) return;
            _paperSwitchAt = 0;
            try { if (_paperUi[o] != null && (object)_paperEngine[o] != null && !_paperEngine[o].IsReleased) _paperUi[o].PlatformTexture.Release(); } catch { }
            _paperSprite[o] = null; _paperUi[o] = null; _paperEngine[o] = null; _paperTried[o] = false;
            Log.Info("Dymek pergaminowy (623k): papier stylu " + (o == 0 ? "1" : "B") + " zwolniony po zmianie stylu (299).");
        }

        internal static string Paper()
        {
            var data = UIResourceManager.SpriteData;
            if (data == null) return "";
            string sub = StylB299.Sub("Card5", PaperStem);
            int k = sub == "Card5" ? 0 : 1;
            PaperDropOther(k);
            if (_paperSprite[k] == null)
            {
                if (_paperTried[k]) return "";
                _paperTried[k] = true;
                string why = null;
                try
                {
                    string file = StoryPictures.FindFile(sub, PaperStem);
                    if (file == null) why = "brak pliku Images/Card5/" + PaperStem + ".png";
                    else
                    {
                        byte[] b = File.ReadAllBytes(file);
                        int w, h;
                        why = StoryPictures.Validate(b, out w, out h);
                        // 623s1: PNG RGB (typ 2) odrzuca Validate (zamiana R/B w silniku, blekit) - wtedy gladki kolor pergaminu zamiast blekitu
                        if (why == null)
                        {
                            var tex = EngineTex.CreateFromMemory(b);
                            if ((object)tex == null || !tex.IsValid) why = "silnik nie odczytal obrazka";
                            else
                            {
                                try { tex.Name = PaperName; } catch { }
                                _paperEngine[k] = tex;
                                _paperUi[k] = new UiTex(new EngineTexture(tex));
                                _paperSprite[k] = new ArmFileSprite(PaperName, _paperUi[k], w, h);
                                Log.Info("Dymek pergaminowy (623k): papier " + Path.GetFileName(file) + " " + w + "x" + h + " wczytany.");
                            }
                        }
                    }
                }
                catch (Exception e) { why = "blad " + e.GetType().Name; }
                if (_paperSprite[k] == null) { Log.Info("Dymek pergaminowy (623k): papier NIE wczytany - " + why + "; dymek na gladkim kolorze."); return ""; }
            }
            TaleWorlds.TwoDimension.Sprite cur;
            if (!data.Sprites.TryGetValue(PaperName, out cur) || !ReferenceEquals(cur, _paperSprite[k])) data.Sprites[PaperName] = _paperSprite[k];
            return PaperName;
        }

        /// <summary>Koniec najechania - gasi kazdy dymek (jak dotad).</summary>
        internal static void Hide() { try { MBInformationManager.HideInformations(); } catch { } }
    }

    /// <summary>
    /// 299r4 (kryt-r3 R3-17): POLOZENIE DYMKOW. Dymki gry i nasze (TooltipWidget: pergamin 623e/623n, wlasciwosci, rozliczenie) stawaly w stalym miejscu
    /// (kursor + 30 albo lustrzanie z rogiem na kursorze) i zaslanialy nazwy i wartosci karty stylu 5 (okienko wyboru, rachunek, okup, Kronika) - przy zdjeciach
    /// kursor stal na srodku ekranu, wiec dymek lezal na srodku karty. Teraz postfiks na TooltipWidget.UpdatePosition (gra wola go co klatke po animacji):
    ///  - kotwica = polozenie kursora w chwili pokazania dymka (nowy widzet dymka = nowa kotwica; zmiana rozmiaru, np. Alt - ta sama kotwica);
    ///  - dymek 12 px w prawo i w dol od kotwicy; nie miesci sie - odbicie na druga strone kotwicy (w lewo / w gore), zawsze 12 px od brzegu ekranu;
    ///  - prostokat karty (Card5 - warstwa ArmCard5 - i karta menu po lewej - warstwa MapMenuView): dymek, ktory by na nia wszedl, staje 12 px na prawo od karty
    ///    (brak miejsca - na lewo, potem pod/nad karta), w pionie przy kotwicy (wiersz, nad ktorym stoi kursor) - nigdy na tresci karty;
    ///  - szerokosc najmniej 300 j. (lancuch pierwszych dzieci ramki z CoverChildren - ramka i papier rosna razem, napis zostaje do lewej).
    /// Klucz MCM ParchmentTooltip623 (NIE = polozenie gry). Brak typu/metody - log raz, polozenie gry. Potkniecia: po 20 - wylaczone do konca sesji.
    /// </summary>
    internal static class TipPlace299
    {
        internal const float Gap = 12f, MinW = 300f;
        // 299r5 (R4-77..R4-79): odstep od brzegu ekranu i od gory paska mapy 16 j. (bylo 12); kotwica = prostokat widzetu zrodlowego (najechany)
        internal const float Edge = 16f;
        private static bool _ok;
        private static int _st, _placed;
        private static object _last;
        private static float _ax, _ay;
        private static bool _src;                     // kotwica z widzetu zrodlowego (prostokat _sl.._sb), inaczej z kursora
        private static float _sl, _st2, _sr, _sb;
        private static float _floor = -1f;            // gora paska mapy w px (dol dymka <= _floor - 16 j.); -1 brak paska
        private static int _floorAt = Environment.TickCount - 100000;
        private static readonly float[] _card = new float[32];
        private static int _cards, _cardAt = Environment.TickCount - 100000;
        private static Func<Widget, float> _px, _py, _sx, _sy;

        internal static string Status { get { return _ok ? "wpiete (ustawien " + _placed + ")" : "nie wpiete"; } }

        internal static void Install(HarmonyLib.Harmony h)
        {
            if (_ok || h == null) return;
            try
            {
                var t = HarmonyLib.AccessTools.TypeByName("TaleWorlds.GauntletUI.ExtraWidgets.TooltipWidget");
                var m = t != null ? HarmonyLib.AccessTools.Method(t, "UpdatePosition") : null;
                if (m == null) { Log.Info("Dymki (299r4): brak TooltipWidget.UpdatePosition - polozenie gry."); return; }
                _px = Make("GlobalPosition", "X"); _py = Make("GlobalPosition", "Y"); _sx = Make("Size", "X"); _sy = Make("Size", "Y");
                h.Patch(m, postfix: new HarmonyLib.HarmonyMethod(typeof(TipPlace299), nameof(Post)));
                _ok = true;
                Log.Info("Dymki (299r4): postfiks TooltipWidget.UpdatePosition - dymek 12 px od kursora, poza karta, min. 300 j.");
            }
            catch (Exception e) { _ok = false; Log.Error("TipPlace299.Install", e); }
        }

        private static Func<Widget, float> Make(string prop, string field)
        {
            var p = System.Linq.Expressions.Expression.Parameter(typeof(Widget), "w");
            var v = System.Linq.Expressions.Expression.Property(p, prop);
            var x = System.Linq.Expressions.Expression.PropertyOrField(v, field);
            return System.Linq.Expressions.Expression.Lambda<Func<Widget, float>>(x, p).Compile();
        }

        /// <summary>Wymiar strony UI w pikselach (korzen ma SuggestedWidth/Height = strona; zapas - Size razy odwrotnosc skali, jak Geom624.PageH).</summary>
        private static float PageDim(Widget root, bool wide)
        {
            float v = wide ? root.SuggestedWidth : root.SuggestedHeight;
            if (v >= 100f) return v;
            var ctx = root.Context;
            float inv = ctx != null && ctx.CustomInverseScale > 0f ? ctx.CustomInverseScale : 1f;
            return (wide ? _sx(root) : _sy(root)) * inv;
        }

        public static void Post(object __instance)
        {
            if (!_ok) return;
            try
            {
                var w = __instance as Widget;
                if (w == null) return;
                // recenzja r5 (1): gra uzywa tego samego widzetu dymka dla kolejnych podpowiedzi (IsVisible="@IsActive") - ukryty dymek zeruje kotwice
                if (!w.IsVisible) { if (ReferenceEquals(w, _last)) _last = null; return; }
                // recenzja r4: dymek zagniezdzony (np. PropertyBasedTooltipWidget porownania przedmiotow w InventoryTooltipInnerContent) albo
                // PositioningType None - polozenie zostawia gra (nasze przesuniecie od ekranu rozjechaloby dymki ekwipunku i handlu)
                if (Nested(w) || PosType(w) == "None") return;
                var s = Settings.Current;
                if (s == null || !s.ParchmentTooltip623) return;
                var em = w.EventManager;
                var root = em != null ? em.Root : null;
                if (root == null) return;
                float W = PageDim(root, true), H = PageDim(root, false);
                if (W < 100f || H < 100f) return;
                float k = H / 1080f;   // piksele na jednostke (ekran 1080 j.)
                MinWidth(w);
                float tw = _sx(w), th = _sy(w);
                if (tw < 2f || th < 2f) return;   // przed pierwszym ukladem
                bool follow = Follows(w);
                // recenzja r5 (1): nowa kotwica takze po przerwie w wolaniach (dymek byl schowany - gra nie wola UpdatePosition niewidocznego widzetu)
                // i po zmianie najechanego widzetu w warstwach ekranu / pasku (ten sam obiekt dymka, inna podpowiedz)
                int now = Environment.TickCount;
                bool gap = unchecked(now - _seenAt) > 150;
                _seenAt = now;
                long hs = HoverSig(em);
                bool hov = hs != 0 && hs != _hov;
                if (hs != 0) _hov = hs;
                if (gap || hov) _last = null;
                if (!ReferenceEquals(w, _last) || follow)   // dymek "za myszka" gry (FollowMouse*) - kotwica co klatke
                {
                    bool fresh = !ReferenceEquals(w, _last);
                    _last = w;
                    var mp = TaleWorlds.InputSystem.Input.MousePositionRanged;
                    _ax = mp.x * W; _ay = mp.y * H;
                    if (fresh) _src = !follow && Source(em, _ax, _ay, H);
                    else _src = false;
                }
                RowLines(w);   // 299r5 (R4-77): separatory wierszy dymka rozliczenia na cala szerokosc kolumny
                TableCols(w);  // recenzja r5 (R4-78): kolumna nazw dymka wlasciwosci jednej szerokosci - wartosci w jednej linii pionowej
                float g = Gap * k, e = Edge * k;
                float bottom = H - e;
                Floor(H);
                if (_floor > 0f && _floor - e > th + e) bottom = Math.Min(bottom, _floor - e);   // R4-78: dol dymka nad paskiem mapy
                float x, y;
                if (_src)
                {
                    // R4-77/R4-79: dymek przy widzecie zrodlowym - zrodlo w dolnej polowie ekranu: nad nim, w gornej: pod nim (12 j.); brak miejsca - druga strona;
                    // w poziomie srodek dymka na srodku zrodla
                    x = (_sl + _sr) * 0.5f - tw * 0.5f;
                    float below = _sb + g, above = _st2 - g - th;
                    bool up = (_st2 + _sb) * 0.5f > H * 0.5f;
                    if (up) y = above >= e ? above : (below + th <= bottom ? below : above);
                    else y = below + th <= bottom ? below : (above >= e ? above : below);
                }
                else
                {
                    x = _ax + g; y = _ay + g;
                    if (x + tw > W - e) x = _ax - g - tw;
                    if (y + th > bottom) y = _ay - g - th;
                }
                x = Clamp(x, e, W - e - tw);
                y = Clamp(y, e, bottom - th);
                Cards(H);
                if (_cards > 0 && Overlap(x, y, tw, th, g) > 0f)
                {
                    // recenzja r4: kandydaci (prawo / lewo od kazdej karty przy kotwicy, pod / nad karta, brzegi ekranu) - pierwszy bez kolizji z ZADNA karta
                    // (dymek odsuniety od karty menu nie wchodzi na Card5); brak wolnego miejsca - kandydat z najmniejsza czescia wspolna
                    float yy = Clamp(_ay - th * 0.5f, e, bottom - th), xx = Clamp(_ax - tw * 0.5f, e, W - e - tw);
                    int n = 0;
                    for (int i = 0; i < _cards && n + 4 <= Cand.Length / 2 - 4; i++)
                    {
                        float l = _card[i * 4], t = _card[i * 4 + 1], r = _card[i * 4 + 2], b = _card[i * 4 + 3];
                        Cand[n * 2] = r + g; Cand[n * 2 + 1] = yy; n++;
                        Cand[n * 2] = l - g - tw; Cand[n * 2 + 1] = yy; n++;
                        Cand[n * 2] = xx; Cand[n * 2 + 1] = b + g; n++;
                        Cand[n * 2] = xx; Cand[n * 2 + 1] = t - g - th; n++;
                    }
                    Cand[n * 2] = W - e - tw; Cand[n * 2 + 1] = yy; n++;
                    Cand[n * 2] = e; Cand[n * 2 + 1] = yy; n++;
                    Cand[n * 2] = W - e - tw; Cand[n * 2 + 1] = e; n++;
                    Cand[n * 2] = e; Cand[n * 2 + 1] = bottom - th; n++;
                    float bx = x, by = y, best = float.MaxValue;
                    for (int c = 0; c < n; c++)
                    {
                        float cx = Clamp(Cand[c * 2], e, W - e - tw), cy = Clamp(Cand[c * 2 + 1], e, bottom - th);
                        float ov = Overlap(cx, cy, tw, th, g);
                        if (ov <= 0f) { bx = cx; by = cy; break; }
                        if (ov < best) { best = ov; bx = cx; by = cy; }
                    }
                    x = bx; y = by;
                }
                if (w.HorizontalAlignment != HorizontalAlignment.Left) w.HorizontalAlignment = HorizontalAlignment.Left;
                if (w.VerticalAlignment != VerticalAlignment.Top) w.VerticalAlignment = VerticalAlignment.Top;
                float ox = x - em.LeftUsableAreaStart, oy = y - em.TopUsableAreaStart;
                if (Math.Abs(w.ScaledPositionXOffset - ox) > 0.5f) w.ScaledPositionXOffset = ox;
                if (Math.Abs(w.ScaledPositionYOffset - oy) > 0.5f) w.ScaledPositionYOffset = oy;
                _placed++;
            }
            catch (Exception e)
            {
                _st++;
                if (_st <= 3) Log.Error("TipPlace299.Post (potkniecie " + _st + ")", e);
                if (_st >= 20) { _ok = false; Log.Info("Dymki (299r4): 20 potkniec - polozenie gry do konca sesji."); }
            }
        }

        private static readonly float[] Cand = new float[48];
        private static int _seenAt = Environment.TickCount - 100000;
        private static long _hov;

        /// <summary>Recenzja r5 (1): podpis najechanych widzetow (warstwy ekranu na wierzchu poza warstwa dymka + pasek mapy); 0 - nic nie najechane.
        /// Zmiana podpisu przy tym samym obiekcie dymka = inna podpowiedz, kotwica liczona od nowa.</summary>
        private static long HoverSig(EventManager own)
        {
            long sig = 0;
            try
            {
                var top = TaleWorlds.ScreenSystem.ScreenManager.TopScreen;
                if (top != null)
                    foreach (var l in top.Layers)
                    {
                        var gl = l as GauntletLayer;
                        var em = gl != null && gl.UIContext != null ? gl.UIContext.EventManager : null;
                        if (em == null || ReferenceEquals(em, own) || em.HoveredWidget == null) continue;
                        sig = sig * 31 + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(em.HoveredWidget) + 1;
                    }
                var bh = MapBarSkin623.BarHovered299();
                if (bh != null && !ReferenceEquals(bh.EventManager, own)) sig = sig * 31 + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(bh) + 1;
            }
            catch { sig = 0; }
            return sig;
        }

        /// <summary>299r5 (R4-77, R4-79): widzet zrodlowy dymka = najechany widzet (EventManager.HoveredWidget) warstw ekranu na wierzchu i paska mapy
        /// (warstwa globalna), inny niz warstwa dymka, ktorego prostokat zawiera kursor (najmniejszy). Brak (dymek pokazany z kodu, kursor gdzie indziej) - false,
        /// kotwica z kursora jak dotad. Zrodlo na karcie (Card5 / menu po lewej) - false: polozenie jak dotad (obok karty, nie na jej tresci).</summary>
        private static bool Source(EventManager own, float mx, float my, float H)
        {
            Widget best = null;
            float ba = float.MaxValue;
            try
            {
                var top = TaleWorlds.ScreenSystem.ScreenManager.TopScreen;
                if (top != null)
                    foreach (var l in top.Layers)
                    {
                        var gl = l as GauntletLayer;
                        var em = gl != null && gl.UIContext != null ? gl.UIContext.EventManager : null;
                        if (em == null || ReferenceEquals(em, own)) continue;
                        Pick(em.HoveredWidget, mx, my, ref best, ref ba);
                    }
                var bh = MapBarSkin623.BarHovered299();
                if (bh != null && !ReferenceEquals(bh.EventManager, own)) Pick(bh, mx, my, ref best, ref ba);
            }
            catch { best = null; }
            if (best == null) return false;
            _sl = _px(best); _st2 = _py(best); _sr = _sl + _sx(best); _sb = _st2 + _sy(best);
            _cardAt = Environment.TickCount - 100000;
            Cards(H);
            for (int i = 0; i < _cards; i++)
                if (_sl >= _card[i * 4] - 1f && _sr <= _card[i * 4 + 2] + 1f && _st2 >= _card[i * 4 + 1] - 1f && _sb <= _card[i * 4 + 3] + 1f) return false;
            return true;
        }

        private static void Pick(Widget h, float mx, float my, ref Widget best, ref float ba)
        {
            if (h == null || !h.IsVisible) return;
            float x = _px(h), y = _py(h), ww = _sx(h), hh = _sy(h);
            if (ww < 2f || hh < 2f) return;
            if (mx < x - 2f || mx > x + ww + 2f || my < y - 2f || my > y + hh + 2f) return;
            float a = ww * hh;
            if (a < ba) { ba = a; best = h; }
        }

        /// <summary>299r5 (R4-78): gora paska mapy w px (MapBarSkin623.BarRects624, co 0,25 s); -1 - brak paska (inny ekran, misja).</summary>
        private static void Floor(float H)
        {
            if (unchecked(Environment.TickCount - _floorAt) < 250) return;
            _floorAt = Environment.TickCount;
            _floor = -1f;
            try
            {
                float lt, rt, lr, rl, sh;
                if (MapBarSkin623.BarRects624(out lt, out rt, out lr, out rl, out sh) && sh > 1f)
                {
                    float t = Math.Max(lt, rt);
                    if (t > 1f && t < sh * 0.4f) _floor = H - t * (H / sh);
                }
            }
            catch { _floor = -1f; }
        }

        private static object _rowsFor;
        private static Widget _rowsGrid;

        /// <summary>299r5 (R4-77), recenzja r5 (2, 3): dymek rozliczenia (RundownTooltipWidget) - wiersz = Row (nazwa + wartosc) i pod nim kreska RowLine 1 j.
        /// jednolitym kolorem. Szerokosc kreski = najdluzsza NATURALNA tresc wiersza (nazwa + wartosc, bez przesuniecia wartosci od gry) + 24 j. przerwy -
        /// liczona od nowa co klatke, wiec rosnie i maleje z lista (nie zalezy od szerokosci kolumny - brak sprzezenia). Kolumna = kreska + marginesy wiersza,
        /// a gra przesuwa wartosc tak, ze jej prawa krawedz staje na koncu kreski.</summary>
        private static void RowLines(Widget tip)
        {
            if (!ReferenceEquals(tip, _rowsFor))
            {
                _rowsFor = tip;
                _rowsGrid = tip.GetType().Name == "RundownTooltipWidget" ? tip.FindChild("Lines", true) : null;
            }
            var grid = _rowsGrid;
            if (grid == null || grid.ChildCount == 0) return;
            float sc = grid.Context != null && grid.Context.Scale > 0.01f ? grid.Context.Scale : 1f;
            float nat = 0f;
            for (int i = 0; i < grid.ChildCount; i++)
            {
                var r = grid.GetChild(i);
                if (r == null || !r.IsVisible) continue;
                var row = r.ChildCount > 0 ? r.GetChild(0) : null;
                if (row == null || row.ChildCount < 2) return;   // inny uklad wiersza (stary prefab) - nic
                float wv = (_sx(row.GetChild(0)) + _sx(row.GetChild(1))) / sc;
                if (wv > nat) nat = wv;
            }
            if (nat < 2f) return;
            float want = (float)Math.Ceiling(nat) + 24f;
            for (int i = 0; i < grid.ChildCount; i++)
            {
                var r = grid.GetChild(i);
                var line = r != null && r.ChildCount > 1 ? r.GetChild(1) : null;
                if (line == null) continue;
                if (Math.Abs(line.SuggestedWidth - want) > 0.5f) line.SuggestedWidth = want;
            }
        }

        private static object _tabFor;
        private static Widget _tabList;

        /// <summary>Recenzja r5 (R4-78): dymek wlasciwosci (PropertyBasedTooltipWidget) jako tabela - wiersze z nazwa i wartoscia (bez tla: nie tytul, nie
        /// separator; bez wielu linii) dostaja kontener nazwy MinWidth = najdluzsza NATURALNA nazwa (etykieta, nie kontener - brak sprzezenia) + 10 j. przerwy;
        /// nazwa stoi do prawej (prefab), wartosci zaczynaja sie w jednej kolumnie. Pozostale wiersze - MinWidth 0. Pas naglowka sekcji ma szerokosc listy
        /// z kodu gry (TooltipPropertyWidget.OnLateUpdate: tlo = szerokosc rodzica minus marginesy) - bez zmian.</summary>
        private static void TableCols(Widget tip)
        {
            if (!ReferenceEquals(tip, _tabFor))
            {
                _tabFor = tip;
                _tabList = tip.GetType().Name == "PropertyBasedTooltipWidget" ? tip.FindChild("PropertyList", true) : null;
            }
            var list = _tabList;
            if (list == null || list.ChildCount == 0) return;
            float sc = list.Context != null && list.Context.Scale > 0.01f ? list.Context.Scale : 1f;
            float max = 0f;
            for (int pass = 0; pass < 2; pass++)
            {
                float want = (float)Math.Ceiling(max) + 10f;
                for (int i = 0; i < list.ChildCount; i++)
                {
                    var r = list.GetChild(i);
                    var lp = r != null && r.IsVisible && r.ChildCount > 0 ? r.GetChild(0) : null;
                    var bg = lp != null && lp.ChildCount > 0 ? lp.GetChild(0) : null;
                    if (bg == null || bg.ChildCount < 2) continue;
                    var dc = bg.GetChild(0); var vc = bg.GetChild(1);
                    var dl = dc != null && dc.ChildCount > 0 ? dc.GetChild(0) : null;
                    var vl = vc != null && vc.ChildCount > 0 ? vc.GetChild(0) : null;
                    bool cell = bg.Sprite == null && dl != null && vl != null && dc.IsVisible && vc.IsVisible && _sx(dl) > 1f && _sx(vl) > 1f
                                && dl.WidthSizePolicy == SizePolicy.CoverChildren;
                    if (pass == 0) { if (cell) { float d = _sx(dl) / sc; if (d > max) max = d; } continue; }
                    float tgt = cell && max > 1f ? want : 0f;
                    if (Math.Abs(dc.MinWidth - tgt) > 0.5f) dc.MinWidth = tgt;
                }
            }
        }

        /// <summary>Suma pol czesci wspolnych dymku z kartami powiekszonymi o odstep g; 0 - dymek nie dotyka zadnej karty.</summary>
        private static float Overlap(float x, float y, float tw, float th, float g)
        {
            float sum = 0f;
            for (int i = 0; i < _cards; i++)
            {
                float l = _card[i * 4] - g, t = _card[i * 4 + 1] - g, r = _card[i * 4 + 2] + g, b = _card[i * 4 + 3] + g;
                float ow = Math.Min(x + tw, r) - Math.Max(x, l), oh = Math.Min(y + th, b) - Math.Max(y, t);
                if (ow > 0f && oh > 0f) sum += ow * oh;
            }
            return sum;
        }

        /// <summary>Dymek wewnatrz innego dymku (przodek tez *TooltipWidget) - np. porownanie przedmiotow w ekwipunku.</summary>
        private static bool Nested(Widget w)
        {
            var p = w.ParentWidget;
            for (int i = 0; i < 40 && p != null; i++, p = p.ParentWidget)
                if (p.GetType().Name.EndsWith("TooltipWidget", StringComparison.Ordinal)) return true;
            return false;
        }

        private static string PosType(Widget w)
        {
            if (_pPos == null) _pPos = w.GetType().GetProperty("PositioningType");
            var v = _pPos != null ? _pPos.GetValue(w, null) : null;
            return v != null ? v.ToString() : "";
        }

        private static System.Reflection.PropertyInfo _pPos;

        /// <summary>TooltipWidget.PositioningType = FollowMouse / FollowMouseMirrored (dymek idzie za kursorem) - wtedy kotwica z biezacej myszy.</summary>
        private static bool Follows(Widget w)
        {
            return PosType(w).StartsWith("Follow", StringComparison.Ordinal);
        }

        private static float Clamp(float v, float a, float b) { return b < a ? a : v < a ? a : v > b ? b : v; }

        /// <summary>Lancuch pierwszych dzieci (ramka, papier) z szerokoscia CoverChildren: MinWidth tak, zeby zewnetrzna ramka miala co najmniej MinW j.
        /// (kazde kolejne dziecko mniej o swoje marginesy). Napis, lista albo inna polityka szerokosci - koniec lancucha.</summary>
        private static void MinWidth(Widget tip)
        {
            float acc = 0f;
            var c = tip.ChildCount > 0 ? tip.GetChild(0) : null;
            for (int i = 0; i < 6 && c != null; i++)
            {
                if (c is TextWidget || c is ListPanel || c.WidthSizePolicy != SizePolicy.CoverChildren) break;
                acc += c.MarginLeft + c.MarginRight;
                float want = MinW - acc;
                if (want < 40f) break;
                if (c.MinWidth < want) c.MinWidth = want;
                c = c.ChildCount > 0 ? c.GetChild(0) : null;
            }
        }

        /// <summary>Prostokaty kart w pikselach (co 0,25 s), do 8 kart: warstwy ArmCard5 i MapMenuView. Recenzja r4: karta = widzet z Id ArmCard5Box /
        /// GameMenuParent albo rodzic znacznika A299frame (pudlo karty w prefabach Card5, obozu, armii, lupow, menu Esc) - szerokosc z wiazan (@CardW)
        /// nie ma znaczenia. Brak znacznika w warstwie - zapas: pierwszy widzet o szerokosci 0,38-0,6 i wysokosci 0,35-1,02 ekranu (jak 299r4).</summary>
        private static void Cards(float H)
        {
            if (unchecked(Environment.TickCount - _cardAt) < 250) return;
            _cardAt = Environment.TickCount;
            _cards = 0;
            var top = TaleWorlds.ScreenSystem.ScreenManager.TopScreen;
            if (top == null) return;
            CardOf(top.FindLayer<GauntletLayer>("ArmCard5"), H);
            CardOf(top.FindLayer<GauntletLayer>("MapMenuView"), H);
        }

        private static readonly System.Collections.Generic.List<Widget> _q = new System.Collections.Generic.List<Widget>();

        private static void Add(Widget w)
        {
            if (_cards * 4 + 4 > _card.Length) return;
            float ww = _sx(w), hh = _sy(w);
            if (ww < 40f || hh < 40f) return;
            float x = _px(w), y = _py(w);
            for (int i = 0; i < _cards; i++) if (_card[i * 4] == x && _card[i * 4 + 1] == y) return;   // ta sama karta drugi raz
            int o = _cards * 4;
            _card[o] = x; _card[o + 1] = y; _card[o + 2] = x + ww; _card[o + 3] = y + hh;
            _cards++;
        }

        private static void CardOf(GauntletLayer gl, float H)
        {
            if (gl == null || _cards * 4 + 4 > _card.Length) return;
            var ctx = gl.UIContext;
            var root = ctx != null ? ctx.Root : null;
            if (root == null || !root.IsVisible) return;
            int before = _cards;
            Widget guess = null;
            _q.Clear();
            _q.Add(root);
            for (int i = 0; i < _q.Count && _q.Count < 3000; i++)
            {
                var w = _q[i];
                if (i > 0)
                {
                    string id = w.Id;
                    if (id == "ArmCard5Box" || id == "GameMenuParent") Add(w);
                    else if (id == "A299frame" && w.ParentWidget != null) Add(w.ParentWidget);
                    else if (guess == null)
                    {
                        float ww = _sx(w), hh = _sy(w);
                        if (ww >= 0.38f * H && ww <= 0.6f * H && hh >= 0.35f * H && hh <= 1.02f * H) guess = w;
                    }
                }
                for (int c = 0; c < w.ChildCount; c++) { var ch = w.GetChild(c); if (ch != null && ch.IsVisible) _q.Add(ch); }
            }
            _q.Clear();
            if (_cards == before && guess != null) Add(guess);
        }
    }
}
