using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace Armoury
{
    /// <summary>
    /// 619a - WSPOLNA KARTA STYLU 5 ("karta herbowa" z prototypu 618; katalog docs/WIDOKI-STYL5-KATALOG.md, "Shared components"): jedno miejsce, ktore otwiera
    /// i zamyka wszystkie karty na pergaminie. Prefab bazowy GUI/Prefabs/ArmCard5.xml (pergamin, herb gracza pod drazkiem, naglowek, pasek zakladek,
    /// przewijana tresc z sekcjami i wierszami rozwijanymi - znak [+]/[-] w ramce, wiersz podsumowania, 1-4 przyciski z podpowiedzia, wylaczone z powodem);
    /// karta konkretnego okna moze miec wlasny prefab, ktory wstawia &lt;ArmCard5 /&gt; (np. ArmSpoilsCard5.xml).
    /// VM ogolny (Card5VM): tytul, podtytul, wstep, zakladki, sekcje z wierszami (wartosc + wiersze dzieci), stopka, przyciski z akcja (Action).
    /// OKNO (wzor StewardReport618/SpoilsWindow): GauntletLayer 4500, LoadMovie, ograniczenia wejscia, fokus. Pergamin = Images/Card5/card5_heraldic(_wolf).png
    /// przez StoryPictures.Acquire (sprite zarejestrowany od nowa przy kazdym otwarciu; zwolnienie po zamknieciu - StoryPictures.Drop, a AppTick obrazkow
    /// czeka, dopoki karta otwarta). Herb: BannerImageIdentifierVM(Clan.PlayerClan.Banner, nineGrid: true) - jak ekran rodu gry (ClanManagementVM);
    /// bez nineGrid pedzel Clan.TornBanner wycinal z obrazka sam drazek/tlo (ciemnoczerwony proporzec zamiast herbu - uwaga do 618).
    /// ZAMKNIECIE: przycisk, Esc (= akcja Cancel karty albo zamkniecie), Enter (= przycisk domyslny, gdy wlaczony), zmiana ekranu (TopScreen to nie ekran
    /// karty), zmiana menu gry (id menu inne niz przy otwarciu), start misji, koniec kampanii. Klawisz dziala w NASTEPNEJ klatce (jak okno lupu - Esc nie
    /// przechodzi do mapy). Zadnego SwitchToMenu/ExitToLast - karta tylko zdejmuje swoja warstwe; akcje przyciskow wola kod okna PO zamknieciu karty.
    /// Liczby karta dostaje gotowe (przy otwarciu i po przycisku) - nic nie liczy co klatke.
    /// </summary>
    internal static class Card5
    {
        internal const string P = "Karta 5 (619): ";
        internal const string BaseMovie = "ArmCard5";
        internal const string Dir = "Card5";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static GauntletLayer _layer;
        private static object _movie;
        private static ScreenBase _screen;
        private static Card5VM _vm;
        private static string _sprite, _key, _menuAtOpen, _pendingKey;
        private static bool _missionAtOpen, _closing;
        private static Action<string> _closed;
        private static int _stumbles, _opens;

        internal static bool IsOpen { get { return _layer != null; } }
        internal static Card5VM Current { get { return _vm; } }
        internal static string Key { get { return _key; } }
        internal static int Stumbles { get { return _stumbles; } }

        internal static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 8) Log.Error("Card5." + where + " (potkniecie " + _stumbles + ")", e);
        }

        internal static string N(long v) { return v.ToString("N0", Inv); }

        // ------------------------------------------------------------ sprawdzenia

        private static bool IsCustomType(string name)
        {
            try
            {
                var p = typeof(UIResourceManager).GetProperty("WidgetFactory", BindingFlags.Public | BindingFlags.Static);
                var wf = p != null ? p.GetValue(null, null) : null;
                var m = wf != null ? wf.GetType().GetMethod("IsCustomType", new[] { typeof(string) }) : null;
                return m != null && (bool)m.Invoke(wf, new object[] { name });
            }
            catch { return false; }
        }

        /// <summary>null - karta moze sie otworzyc (prefab bazowy, prefab okna i plik pergaminu sa); inaczej powod (do zapasu = stare okno).</summary>
        internal static string Unavailable(string movie)
        {
            try
            {
                if (UIResourceManager.SpriteData == null) return "brak SpriteData";
                if (!IsCustomType(BaseMovie)) return "brak prefabu " + BaseMovie;
                if (!string.IsNullOrEmpty(movie) && movie != BaseMovie && !IsCustomType(movie)) return "brak prefabu " + movie;
                if (StoryPictures.FindFile(Dir, "card5_heraldic") == null && StoryPictures.FindFile(Dir, "card5_heraldic_wolf") == null) return "brak pergaminu Images/Card5";
                return null;
            }
            catch (Exception e) { Stumble("Unavailable", e); return "blad sprawdzenia"; }
        }

        /// <summary>Herb rodu gracza jako VM (nineGrid jak ekran rodu gry); null - brak herbu albo wyjatek (wtedy pergamin z lbem wilka).</summary>
        internal static BannerImageIdentifierVM MakeBanner()
        {
            try
            {
                var b = Clan.PlayerClan != null ? Clan.PlayerClan.Banner : null;
                if (b == null || string.IsNullOrEmpty(b.BannerCode)) return null;
                return new BannerImageIdentifierVM(b, true);
            }
            catch (Exception e) { Stumble("MakeBanner", e); return null; }
        }

        private static string MenuId()
        {
            try
            {
                var c = Campaign.Current;
                var mc = c != null ? c.CurrentMenuContext : null;
                var gm = mc != null ? mc.GameMenu : null;
                return gm != null ? gm.StringId : null;
            }
            catch { return null; }
        }

        // ------------------------------------------------------------ otwarcie i zamkniecie

        /// <summary>Otwiera karte (jedna naraz - poprzednia zamknieta). movie - prefab okna (null = ArmCard5). key - nazwa karty do logu. closed - wolane
        /// raz po zamknieciu (z powodem). Zwraca null, gdy otwarte; inaczej powod (karta nie weszla - okno wola swoj zapas).</summary>
        internal static string Open(Card5VM vm, string movie, string key, Action<string> closed)
        {
            if (vm == null) return "brak VM";
            if (string.IsNullOrEmpty(movie)) movie = BaseMovie;
            try
            {
                if (_layer != null) Close("nastepna karta");
                var top = ScreenManager.TopScreen;
                if (top == null) return "brak ekranu";
                string why = Unavailable(movie);
                if (why != null) return why;
                var bvm = MakeBanner();
                string stem = bvm != null ? "card5_heraldic" : "card5_heraldic_wolf";
                if (StoryPictures.FindFile(Dir, stem) == null) { try { if (bvm != null) bvm.OnFinalize(); } catch { } bvm = null; stem = "card5_heraldic_wolf"; }
                string how;
                string sprite = StoryPictures.Acquire(Dir, stem, out how);
                if (sprite == null)
                {
                    try { if (bvm != null) bvm.OnFinalize(); } catch { }
                    return "pergamin " + stem + " - " + how;
                }
                vm.Attach(sprite, bvm);
                var layer = new GauntletLayer("ArmCard5", 4500);
                _vm = vm; _layer = layer; _screen = top; _sprite = sprite; _key = key ?? "-"; _closed = closed; _pendingKey = null;
                _menuAtOpen = MenuId(); _missionAtOpen = Mission.Current != null;
                _movie = layer.LoadMovie(movie, vm);
                if (_movie == null) { _vm = null; Close("brak prefabu " + movie, false); return "LoadMovie " + movie + " = null"; }
                layer.InputRestrictions.SetInputRestrictions();
                layer.IsFocusLayer = true;
                top.AddLayer(layer);
                ScreenManager.TrySetFocus(layer);
                _opens++;
                Log.Info(P + "karta " + _key + " otwarta (" + movie + ", " + (bvm != null ? "herb gracza" : "wilk - brak herbu") + ", pergamin " + how
                         + (_menuAtOpen != null ? ", menu " + _menuAtOpen : "") + ") | sekcji " + vm.Sections.Count + ", przyciskow " + vm.Buttons.Count + " | otwarc w sesji " + _opens + ".");
                return null;
            }
            catch (Exception e) { Stumble("Open", e); if (ReferenceEquals(_vm, vm)) _vm = null; Close("blad otwarcia", false); return "wyjatek " + e.GetType().Name; }
        }

        internal static void Close(string why) { Close(why, true); }

        private static void Close(string why, bool notify)
        {
            if (_closing) return;
            _closing = true;
            var l = _layer; var scr = _screen; var cb = _closed; var vm = _vm; string key = _key;
            _layer = null; _screen = null; _closed = null; _pendingKey = null;
            try
            {
                try { MBInformationManager.HideInformations(); } catch { }
                if (l != null)
                {
                    try { l.InputRestrictions.ResetInputRestrictions(); } catch { }
                    try { l.IsFocusLayer = false; ScreenManager.TryLoseFocus(l); } catch { }
                    try { if (_movie is GauntletMovieIdentifier m) l.ReleaseMovie(m); } catch (Exception e) { Stumble("Close.ReleaseMovie", e); }
                    if (scr != null && scr.HasLayer(l)) scr.RemoveLayer(l);
                    else if (ScreenManager.TopScreen != null && ScreenManager.TopScreen.HasLayer(l)) ScreenManager.TopScreen.RemoveLayer(l);
                }
            }
            catch (Exception e) { Stumble("Close", e); }
            _movie = null;
            _vm = null;
            try { if (vm != null) vm.OnFinalize(); } catch (Exception e) { Stumble("Close.OnFinalize", e); }
            if (_sprite != null) { try { StoryPictures.Drop(_sprite); } catch { } _sprite = null; }
            _closing = false;
            if (vm != null) Log.Info(P + "karta " + key + " zamknieta (" + why + ").");
            if (notify && cb != null && vm != null)
            {
                try { cb(why); } catch (Exception e) { Stumble("Close.callback", e); }
            }
        }

        internal static void GameEnd() { Close("wyjscie z kampanii"); }

        /// <summary>Przycisk karty: zamkniecie (gdy przycisk tak mowi) i akcja okna PO zdjeciu warstwy.</summary>
        internal static void Press(Card5ButtonVM b, string how)
        {
            if (b == null || !IsOpen) return;
            if (!b.Enabled)
            {
                try { if (!string.IsNullOrEmpty(b.Reason)) InformationManager.DisplayMessage(new InformationMessage(b.Reason)); } catch { }
                return;
            }
            var act = b.Act;
            if (b.Closes) Close(how + " " + b.Text);
            if (act != null)
            {
                try { act(); } catch (Exception e) { Stumble("Press." + b.Text, e); }
            }
        }

        // ------------------------------------------------------------ takt (SubModuleMain.OnApplicationTick - co klatke)

        internal static void AppTick()
        {
            if (_layer == null) return;
            try { FrameTick(); }
            catch (Exception e) { Stumble("FrameTick", e); Close("blad ticku"); }
        }

        private static void FrameTick()
        {
            var l = _layer;
            if (_screen == null || !ReferenceEquals(ScreenManager.TopScreen, _screen) || !_screen.HasLayer(l)) { Close("zmiana ekranu"); return; }
            var cvm = _vm;
            bool keep = cvm != null && cvm.KeepOnMenuChange;
            if (!keep && !_missionAtOpen && Mission.Current != null) { Close("start misji"); return; }
            string menu = keep ? _menuAtOpen : MenuId();
            if (!string.Equals(menu, _menuAtOpen, StringComparison.Ordinal)) { Close("zmiana menu (" + (_menuAtOpen ?? "-") + " -> " + (menu ?? "-") + ")"); return; }
            if (_pendingKey != null)
            {
                string k = _pendingKey; _pendingKey = null;
                var vm = _vm;
                if (vm == null) return;
                if (k == "Esc")
                {
                    var c = vm.CancelButton;
                    if (c != null && c.Enabled) Press(c, "Esc");
                    else if (!vm.EscKeepsOpen) Close("Esc");   // 619c: karta decyzji bez wyboru pod Esc (stare okienko: Esc nic nie robi)
                }
                else
                {
                    var d = vm.DefaultButton;
                    if (d != null && d.Enabled) Press(d, "Enter");
                }
                return;
            }
            var inp = l.Input;
            if (inp == null) return;
            if (inp.IsKeyReleased(InputKey.Escape)) { _pendingKey = "Esc"; return; }
            if (inp.IsKeyReleased(InputKey.Enter) || inp.IsKeyReleased(InputKey.NumpadEnter)) _pendingKey = "Enter";
        }
    }

    // ------------------------------------------------------------ VM karty (wiazanie Gauntlet przez odbicie - wlasciwosci publiczne)

    /// <summary>619a: wiersz karty - etykieta, wartosc (zwykla / zysk zielonkawo / strata czerwonawo), wiersze dzieci (rozwijane znakiem w ramce).</summary>
    internal sealed class Card5RowVM : ViewModel
    {
        internal const int Plain = 0, Gain = 1, Loss = 2;
        private readonly MBBindingList<Card5RowVM> _children = new MBBindingList<Card5RowVM>();
        private readonly string _label;
        private string _value, _hint;
        private readonly int _tone;
        private bool _open;

        /// <summary>Recenzja 622: wartosc dluzsza niz max znakow - ucieta z "...", pelna na poczatku podpowiedzi (siatka liczb karty menu: wiersz ma stala wysokosc).</summary>
        internal void ClipValue(int max)
        {
            if (_head || _note || max < 4 || _value == null || _value.Length <= max) return;
            string full = _value;
            _value = full.Substring(0, max - 3).TrimEnd() + "...";
            _hint = string.IsNullOrEmpty(_hint) ? full : full + "\n\n" + _hint;
        }

        internal Card5RowVM(string label, string value, int tone = Plain, string hint = null)
        {
            _label = label ?? ""; _value = value ?? ""; _tone = tone; _hint = hint;
        }

        /// <summary>619d: wiersz notatki - akapit tekstu na cala szerokosc (zawijany), bez wartosci i bez dzieci. Pokazuje go tylko prefab, ktory zna IsNote
        /// (ArmArmyCard5.xml); w prefabie bazowym wyglada jak zwykly wiersz (etykieta ucieta).</summary>
        internal static Card5RowVM Note(string text) { var r = new Card5RowVM(text, ""); r._note = true; return r; }
        private bool _note;
        [DataSourceProperty] public bool IsNote { get { return _note; } }
        [DataSourceProperty] public bool IsLine { get { return !_note; } }

        /// <summary>622b: naglowek grupy faktow karty decyzji (Card5VM.Facts) - napis wiekszym pismem z kreska, bez wartosci.</summary>
        internal static Card5RowVM Head(string text) { var r = new Card5RowVM(text, ""); r._head = true; return r; }
        private bool _head;
        [DataSourceProperty] public bool IsHead { get { return _head; } }
        [DataSourceProperty] public bool NotHead { get { return !_head; } }
        /// <summary>622b: wysokosc wiersza faktow (naglowek 36, wiersz 29).</summary>
        [DataSourceProperty] public float FactHeight { get { return _head ? 36f : 29f; } }

        /// <summary>622e: skala wiersza liczb karty menu (ArmCampCard5.xml - mniejsza karta pod paskiem osady); 1 = szerokosci 619b. Inne prefaby jej nie wiaza.</summary>
        private float _scale = 1f;
        internal void SetScale(float s) { _scale = s > 0f ? s : 1f; }
        [DataSourceProperty] public float RowW { get { return 338f * _scale; } }
        [DataSourceProperty] public float ValueW { get { return 190f * _scale; } }
        [DataSourceProperty] public float LabelRight { get { return 150f * _scale; } }

        internal Card5RowVM Add(Card5RowVM c) { if (c != null) _children.Add(c); return this; }
        internal Card5RowVM Add(string label, string value, int tone = Plain) { _children.Add(new Card5RowVM(label, value, tone)); return this; }

        [DataSourceProperty] public string Label { get { return _label; } }
        [DataSourceProperty] public string Value { get { return _value; } }
        [DataSourceProperty] public bool IsGain { get { return _tone == Gain; } }
        [DataSourceProperty] public bool IsLoss { get { return _tone == Loss; } }
        [DataSourceProperty] public bool IsPlain { get { return _tone != Gain && _tone != Loss; } }
        [DataSourceProperty] public bool HasChildren { get { return _children.Count > 0; } }
        [DataSourceProperty] public bool NoChildren { get { return _children.Count == 0; } }
        [DataSourceProperty] public bool IsExpanded { get { return _open && _children.Count > 0; } }
        /// <summary>Kreska pionowa znaku [+] - widoczna, gdy wiersz zwiniety.</summary>
        [DataSourceProperty] public bool ShowPlusBar { get { return !_open && _children.Count > 0; } }
        [DataSourceProperty] public MBBindingList<Card5RowVM> Children { get { return _children; } }

        internal void SetOpen(bool v)
        {
            if (_open == v) return;
            _open = v;
            OnPropertyChanged("IsExpanded"); OnPropertyChanged("ShowPlusBar");
        }

        public void ExecuteToggle() { if (_children.Count > 0) SetOpen(!_open); }
        /// <summary>623e: podpowiedz przy najechaniu (zdjecie dymka autotestu).</summary>
        internal string HintText { get { return _hint; } }
        public void ExecuteHoverBegin() { if (!string.IsNullOrEmpty(_hint)) { try { ParchTip623.Show(_hint); } catch { } } }
        public void ExecuteHoverEnd() { if (!string.IsNullOrEmpty(_hint)) { try { MBInformationManager.HideInformations(); } catch { } } }

        public override void OnFinalize()
        {
            base.OnFinalize();
            foreach (var c in _children) { try { c.OnFinalize(); } catch { } }
        }
    }

    /// <summary>619a: sekcja karty - naglowek (znak [+]/[-], tytul, wartosc podsumowania) i wiersze widoczne po rozwinieciu.</summary>
    internal sealed class Card5SectionVM : ViewModel
    {
        private readonly MBBindingList<Card5RowVM> _rows = new MBBindingList<Card5RowVM>();
        private readonly string _title, _value, _hint;
        private readonly int _tone;
        private bool _open;

        internal Card5SectionVM(string title, string value = "", bool open = false, int tone = Card5RowVM.Plain, string hint = null)
        {
            _title = title ?? ""; _value = value ?? ""; _open = open; _tone = tone; _hint = hint;
        }

        internal Card5SectionVM Add(Card5RowVM r) { if (r != null) _rows.Add(r); return this; }
        internal Card5RowVM Add(string label, string value, int tone = Card5RowVM.Plain, string hint = null)
        {
            var r = new Card5RowVM(label, value, tone, hint);
            _rows.Add(r);
            return r;
        }

        internal int Count { get { return _rows.Count; } }

        [DataSourceProperty] public string Title { get { return _title; } }
        [DataSourceProperty] public string Value { get { return _value; } }
        [DataSourceProperty] public bool IsGain { get { return _tone == Card5RowVM.Gain; } }
        [DataSourceProperty] public bool IsLoss { get { return _tone == Card5RowVM.Loss; } }
        [DataSourceProperty] public bool IsPlain { get { return _tone != Card5RowVM.Gain && _tone != Card5RowVM.Loss; } }
        [DataSourceProperty] public bool HasRows { get { return _rows.Count > 0; } }
        [DataSourceProperty] public bool IsExpanded { get { return _open && _rows.Count > 0; } }
        [DataSourceProperty] public bool ShowPlusBar { get { return !_open && _rows.Count > 0; } }
        [DataSourceProperty] public MBBindingList<Card5RowVM> Rows { get { return _rows; } }

        internal void SetOpen(bool v, bool deep = false)
        {
            if (deep) foreach (var r in _rows) r.SetOpen(v);
            if (_open == v) return;
            _open = v;
            OnPropertyChanged("IsExpanded"); OnPropertyChanged("ShowPlusBar");
        }

        public void ExecuteToggle() { if (_rows.Count > 0) SetOpen(!_open); }
        /// <summary>623e: podpowiedz przy najechaniu (zdjecie dymka autotestu).</summary>
        internal string HintText { get { return _hint; } }
        public void ExecuteHoverBegin() { if (!string.IsNullOrEmpty(_hint)) { try { ParchTip623.Show(_hint); } catch { } } }
        public void ExecuteHoverEnd() { if (!string.IsNullOrEmpty(_hint)) { try { MBInformationManager.HideInformations(); } catch { } } }

        public override void OnFinalize()
        {
            base.OnFinalize();
            foreach (var r in _rows) { try { r.OnFinalize(); } catch { } }
        }
    }

    /// <summary>619a: zakladka karty (pasek pod naglowkiem); wybor wola Card5VM.OnTab (okno buduje sekcje zakladki od nowa).</summary>
    internal sealed class Card5TabVM : ViewModel
    {
        private readonly Card5VM _owner;
        private readonly int _index;
        private readonly string _text;
        private bool _sel;

        internal Card5TabVM(Card5VM owner, int index, string text) { _owner = owner; _index = index; _text = text ?? ""; }

        [DataSourceProperty] public string Text { get { return _text; } }
        [DataSourceProperty] public bool IsSelected { get { return _sel; } }
        [DataSourceProperty] public bool NotSelected { get { return !_sel; } }

        internal void SetSelected(bool v) { if (_sel == v) return; _sel = v; OnPropertyChanged("IsSelected"); OnPropertyChanged("NotSelected"); }

        public void ExecuteSelect() { if (_owner != null) _owner.SelectTab(_index); }
    }

    /// <summary>619a: przycisk karty - napis, akcja (po zamknieciu karty, gdy Closes), podpowiedz przy najechaniu, wylaczony z powodem (podpowiedz = powod).</summary>
    internal sealed class Card5ButtonVM : ViewModel
    {
        private string _text;
        private readonly string _tip;
        private string _reason;
        private bool _enabled, _hover;
        internal readonly Action Act;
        internal readonly bool Closes;

        internal Card5ButtonVM(string text, Action act, bool closes = true, string tooltip = null, bool enabled = true, string reason = null)
        {
            _text = text ?? ""; Act = act; Closes = closes; _tip = tooltip; _enabled = enabled; _reason = reason;
        }

        internal bool Enabled { get { return _enabled; } }
        internal string Reason { get { return _reason; } }
        internal string Tip { get { return _tip; } }   // 623e: zdjecie dymka autotestu
        /// <summary>619c: zmiana napisu przycisku (przelacznik widoku karty, np. Show goods / Show summary).</summary>
        internal string TextValue { get { return _text; } set { _text = value ?? ""; OnPropertyChanged("Text"); } }

        // 619b: wiersz decyzji (Card5VM.AddChoice) - opis pod napisem i podpowiedz klawisza (Enter/Esc) po prawej
        private string _detail = "", _keyHint = "";
        internal string DetailText { get { return _detail; } set { _detail = value ?? ""; OnPropertyChanged("Detail"); OnPropertyChanged("HasDetail"); OnPropertyChanged("RowHeight"); } }
        internal string KeyHintText { get { return _keyHint; } set { _keyHint = value ?? ""; OnPropertyChanged("KeyHint"); } }
        [DataSourceProperty] public string Detail { get { return _detail; } }
        [DataSourceProperty] public bool HasDetail { get { return _detail.Length > 0; } }
        [DataSourceProperty] public string KeyHint { get { return _keyHint; } }
        /// <summary>619b: wysokosc wiersza decyzji - z opisem dwie linie drobnym pismem.</summary>
        [DataSourceProperty] public float RowHeight { get { return _detail.Length > 0 ? (_detail.Length > 74 ? 84f : 64f) : 42f; } }

        internal void SetEnabled(bool v, string reason)
        {
            _enabled = v; _reason = reason;
            OnPropertyChanged("IsEnabled"); OnPropertyChanged("IsDisabled");
        }

        [DataSourceProperty] public string Text { get { return _text; } }
        [DataSourceProperty] public bool IsEnabled { get { return _enabled; } }
        [DataSourceProperty] public bool IsDisabled { get { return !_enabled; } }
        [DataSourceProperty] public bool IsHover { get { return _hover && _enabled; } }

        public void ExecuteClick() { Card5.Press(this, "przycisk"); }

        public void ExecuteHoverBegin()
        {
            _hover = true; OnPropertyChanged("IsHover");
            string t = _enabled ? _tip : (string.IsNullOrEmpty(_reason) ? _tip : _reason);
            if (!string.IsNullOrEmpty(t)) { try { ParchTip623.Show(t); } catch { } }
        }

        public void ExecuteHoverEnd()
        {
            _hover = false; OnPropertyChanged("IsHover");
            try { MBInformationManager.HideInformations(); } catch { }
        }
    }

    /// <summary>619a: VM ogolny karty stylu 5. Okno wypelnia go przed Card5.Open (tytul, podtytul, wstep, sekcje, stopka, przyciski) i - przy zakladkach -
    /// w OnTab (SetSections). Pergamin i herb dokleja Card5.Open (Attach).</summary>
    internal sealed class Card5VM : ViewModel
    {
        private readonly MBBindingList<Card5SectionVM> _sections = new MBBindingList<Card5SectionVM>();
        private readonly MBBindingList<Card5TabVM> _tabs = new MBBindingList<Card5TabVM>();
        private readonly MBBindingList<Card5ButtonVM> _buttons = new MBBindingList<Card5ButtonVM>();
        private readonly MBBindingList<Card5ButtonVM> _choices = new MBBindingList<Card5ButtonVM>();   // 619b: wiersze decyzji (pionowo, pod wstepem)
        private readonly MBBindingList<Card5ItemVM> _items = new MBBindingList<Card5ItemVM>();         // 622a: wiersze wyboru listy (okienko Card5Ask - znaczek, obrazek)
        private readonly MBBindingList<Card5RowVM> _facts = new MBBindingList<Card5RowVM>();           // 622b: fakty karty decyzji (pod tekstem, przed wyborem)
        private BannerImageIdentifierVM _other;                                                        // 622b: herb drugiej strony (prawy gorny rog)
        private string _otherName = "";
        private string _title = "", _subtitle = "", _intro = "", _footer = "", _sprite = "", _body = "";
        private BannerImageIdentifierVM _banner;
        private int _tab = -1;

        /// <summary>Wybor zakladki: okno buduje sekcje od nowa (SetSections). Indeks od 0.</summary>
        internal Action<Card5VM, int> OnTab;
        internal Card5ButtonVM DefaultButton;   // Enter
        internal Card5ButtonVM CancelButton;    // Esc (null - Esc zamyka karte)
        /// <summary>619c: Esc bez wlaczonego przycisku anulowania NIE zamyka karty (karta decyzji kroku rabunku bez nastepnej osady - jak stare okienko).</summary>
        internal bool EscKeepsOpen;
        /// <summary>Recenzja 619: karta zamyka sie tylko przy zmianie ekranu (jak dawne okno lupu) - zmiana menu i start misji jej nie zamykaja.</summary>
        internal bool KeepOnMenuChange;

        internal Card5VM(string title, string subtitle = null)
        {
            _title = title ?? ""; _subtitle = subtitle ?? "";
        }

        internal void Attach(string sprite, BannerImageIdentifierVM banner)
        {
            _sprite = sprite ?? "";
            if (_banner != null && !ReferenceEquals(_banner, banner)) { try { _banner.OnFinalize(); } catch { } }
            _banner = banner;
            OnPropertyChanged("ParchmentSprite"); OnPropertyChanged("ShowBanner"); OnPropertyChanged("Banner");
        }

        internal string TitleText { get { return _title; } set { _title = value ?? ""; OnPropertyChanged("Title"); } }
        internal string SubtitleText { get { return _subtitle; } set { _subtitle = value ?? ""; OnPropertyChanged("Subtitle"); } }
        internal string IntroText { get { return _intro; } set { _intro = value ?? ""; OnPropertyChanged("Intro"); OnPropertyChanged("HasIntro"); } }
        internal string FooterText { get { return _footer; } set { _footer = value ?? ""; OnPropertyChanged("Footer"); OnPropertyChanged("HasFooter"); OnPropertyChanged("BodyHeight"); } }
        /// <summary>622a: tekst okienka do lewej (akapity, przewijany razem z lista) - Intro zostaje wysrodkowanym wstepem kart 619.</summary>
        internal string BodyTextValue { get { return _body; } set { _body = value ?? ""; OnPropertyChanged("Body"); OnPropertyChanged("HasBody"); } }

        /// <summary>622a: wiersz wyboru listy (Card5Ask): zaznaczanie robi okienko (Card5ItemVM.OnClick).</summary>
        internal Card5ItemVM AddItem(Card5ItemVM i) { if (i != null) { _items.Add(i); OnPropertyChanged("HasItems"); } return i; }
        internal int ItemCount { get { return _items.Count; } }
        internal Card5ItemVM ItemAt(int i) { return i >= 0 && i < _items.Count ? _items[i] : null; }

        internal Card5SectionVM AddSection(Card5SectionVM s) { if (s != null) _sections.Add(s); return s; }

        /// <summary>622b: wiersz faktow karty decyzji (etykieta i wartosc albo Card5RowVM.Head).</summary>
        internal Card5RowVM AddFact(Card5RowVM r) { if (r != null) { _facts.Add(r); OnPropertyChanged("HasFacts"); } return r; }

        /// <summary>622b: herb drugiej strony decyzji (null - bez) i podpis pod nim.</summary>
        internal void SetOther(BannerImageIdentifierVM banner, string name)
        {
            if (_other != null && !ReferenceEquals(_other, banner)) { try { _other.OnFinalize(); } catch { } }
            _other = banner; _otherName = name ?? "";
            OnPropertyChanged("ShowOther"); OnPropertyChanged("OtherBanner"); OnPropertyChanged("OtherName");
        }

        internal void SetSections(IList<Card5SectionVM> list)
        {
            foreach (var s in _sections) { try { s.OnFinalize(); } catch { } }
            _sections.Clear();
            if (list != null) foreach (var s in list) if (s != null) _sections.Add(s);
        }

        /// <summary>Przycisk karty (najwyzej 4 - nadmiar pominiety z linia logu). isDefault - Enter, isCancel - Esc.</summary>
        internal Card5ButtonVM AddButton(Card5ButtonVM b, bool isDefault = false, bool isCancel = false)
        {
            if (b == null) return null;
            if (_buttons.Count >= 4) { Log.Info(Card5.P + "przycisk " + b.Text + " pominiety - karta ma juz 4."); return b; }
            _buttons.Add(b);
            if (isDefault) DefaultButton = b;
            if (isCancel) CancelButton = b;
            return b;
        }

        /// <summary>619d: przyciski od nowa (karta z zakladkami - kazda zakladka ma swoje przyciski). Enter/Esc zdjete - okno ustawia je znowu przez AddButton.</summary>
        internal void ClearButtons()
        {
            foreach (var b in _buttons) { try { b.OnFinalize(); } catch { } }
            _buttons.Clear();
            DefaultButton = null; CancelButton = null;
        }

        /// <summary>619b: wiersz decyzji (pionowa lista pod wstepem - bez limitu 4). isDefault - Enter, isCancel - Esc; podpowiedz klawisza dopisana.</summary>
        internal Card5ButtonVM AddChoice(Card5ButtonVM b, bool isDefault = false, bool isCancel = false)
        {
            if (b == null) return null;
            _choices.Add(b);
            if (isDefault) { DefaultButton = b; b.KeyHintText = "Enter"; }
            if (isCancel) { CancelButton = b; b.KeyHintText = "Esc"; }
            OnPropertyChanged("HasChoices");
            return b;
        }

        internal int ChoiceCount { get { return _choices.Count; } }

        /// <summary>622c: tresc karty od nowa (karta sklepu / ksiegi po przycisku - ta sama karta, nowe liczby): sekcje, wiersze decyzji, wiersze listy, fakty,
        /// przyciski, tekst, stopka, herb drugiej strony. Tytul, zakladki i pergamin zostaja. Karty 619/622a/b tego nie wolaja - bez zmian.</summary>
        internal void ClearContent()
        {
            SetSections(null);
            ClearButtons();
            foreach (var b in _choices) { try { b.OnFinalize(); } catch { } }
            _choices.Clear();
            foreach (var it in _items) { try { it.OnFinalize(); } catch { } }
            _items.Clear();
            foreach (var f in _facts) { try { f.OnFinalize(); } catch { } }
            _facts.Clear();
            SetOther(null, "");
            BodyTextValue = ""; FooterText = ""; IntroText = "";
            OnPropertyChanged("HasChoices"); OnPropertyChanged("HasItems"); OnPropertyChanged("HasFacts");
        }

        internal void SetTabs(IList<string> names, int selected)
        {
            _tabs.Clear();
            if (names != null) for (int i = 0; i < names.Count; i++) _tabs.Add(new Card5TabVM(this, i, names[i]));
            _tab = -1;
            OnPropertyChanged("HasTabs"); OnPropertyChanged("BodyTop"); OnPropertyChanged("BodyHeight");
            if (_tabs.Count > 0) SelectTab(Math.Max(0, Math.Min(_tabs.Count - 1, selected)), false);
        }

        internal int TabIndex { get { return _tab; } }

        internal void SelectTab(int i, bool notify = true)
        {
            if (i < 0 || i >= _tabs.Count || i == _tab) return;
            _tab = i;
            for (int k = 0; k < _tabs.Count; k++) _tabs[k].SetSelected(k == i);
            if (notify && OnTab != null)
            {
                try { OnTab(this, i); } catch (Exception e) { Card5.Stumble("OnTab", e); }
            }
        }

        /// <summary>Rozwija albo zwija wszystko (autotest zdjec).</summary>
        internal void ExpandAll(bool v) { foreach (var s in _sections) s.SetOpen(v, true); }

        [DataSourceProperty] public string ParchmentSprite { get { return _sprite; } }
        [DataSourceProperty] public bool ShowBanner { get { return _banner != null; } }
        [DataSourceProperty] public BannerImageIdentifierVM Banner { get { return _banner; } }
        [DataSourceProperty] public string Title { get { return _title; } }
        [DataSourceProperty] public string Subtitle { get { return _subtitle; } }
        [DataSourceProperty] public string Intro { get { return _intro; } }
        [DataSourceProperty] public bool HasIntro { get { return _intro.Length > 0; } }
        [DataSourceProperty] public string Footer { get { return _footer; } }
        [DataSourceProperty] public bool HasFooter { get { return _footer.Length > 0; } }
        [DataSourceProperty] public bool HasTabs { get { return _tabs.Count > 0; } }
        /// <summary>Gora przewijanej tresci: pod zawijasem tekstury (y 313); z zakladkami nizej o pasek.</summary>
        [DataSourceProperty] public float BodyTop { get { return _tabs.Count > 0 ? 374f : 330f; } }
        /// <summary>Wysokosc tresci: do y 790 (ze stopka) albo 846 (bez) - przyciski od y 868.</summary>
        [DataSourceProperty] public float BodyHeight { get { return (_footer.Length > 0 ? 790f : 846f) - BodyTop; } }
        [DataSourceProperty] public MBBindingList<Card5SectionVM> Sections { get { return _sections; } }
        [DataSourceProperty] public MBBindingList<Card5TabVM> Tabs { get { return _tabs; } }
        [DataSourceProperty] public MBBindingList<Card5ButtonVM> Buttons { get { return _buttons; } }
        [DataSourceProperty] public MBBindingList<Card5ButtonVM> Choices { get { return _choices; } }
        [DataSourceProperty] public bool HasChoices { get { return _choices.Count > 0; } }
        [DataSourceProperty] public string Body { get { return _body; } }
        [DataSourceProperty] public bool HasBody { get { return _body.Length > 0; } }
        [DataSourceProperty] public MBBindingList<Card5ItemVM> Items { get { return _items; } }
        [DataSourceProperty] public bool HasItems { get { return _items.Count > 0; } }
        [DataSourceProperty] public MBBindingList<Card5RowVM> Facts { get { return _facts; } }
        [DataSourceProperty] public bool HasFacts { get { return _facts.Count > 0; } }
        [DataSourceProperty] public bool ShowOther { get { return _other != null; } }
        [DataSourceProperty] public BannerImageIdentifierVM OtherBanner { get { return _other; } }
        [DataSourceProperty] public string OtherName { get { return _otherName; } }

        public override void OnFinalize()
        {
            base.OnFinalize();
            foreach (var s in _sections) { try { s.OnFinalize(); } catch { } }
            foreach (var b in _buttons) { try { b.OnFinalize(); } catch { } }
            foreach (var b in _choices) { try { b.OnFinalize(); } catch { } }
            foreach (var it in _items) { try { it.OnFinalize(); } catch { } }
            foreach (var f in _facts) { try { f.OnFinalize(); } catch { } }
            try { if (_other != null) _other.OnFinalize(); } catch { }
            _other = null;
            foreach (var t in _tabs) { try { t.OnFinalize(); } catch { } }
            try { if (_banner != null) _banner.OnFinalize(); } catch { }
            _banner = null;
        }
    }
}
