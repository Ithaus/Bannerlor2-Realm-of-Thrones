using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>624: paleta (plan pkt 0.5) - atrament, opisy, wyblakly, rubryka, zielen arrasu, ochra, zloto sznura, jasny tekst na ciemnym.
    /// 299: wartosci z "colours" manifestu stylu ekranow (Apply przy wczytaniu grafiki; 1_parchment = te same co stale ponizej, 6_leather_iron = paleta B
    /// z kontrastem min. 4,5:1 na pergaminie #c9aa74 - liczy tools/stylB/sprawdz.py); brak klucza - stala. Pal - dodatkowe kolory ekranow (klucze manifestu).</summary>
    internal static class Ink624
    {
        private static readonly Color DText = Color.ConvertStringToColor("#2B1D12FF");
        private static readonly Color DDesc = Color.ConvertStringToColor("#4A3520FF");
        private static readonly Color DFaded = Color.ConvertStringToColor("#76624CFF");
        private static readonly Color DRubric = Color.ConvertStringToColor("#7A1F17FF");
        private static readonly Color DGreen = Color.ConvertStringToColor("#3E6B2EFF");
        private static readonly Color DOchre = Color.ConvertStringToColor("#A8742AFF");
        private static readonly Color DGold = Color.ConvertStringToColor("#B08A3EFF");
        private static readonly Color DLight = Color.ConvertStringToColor("#F2E6CFFF");
        internal static Color Text = DText;
        internal static Color Desc = DDesc;
        internal static Color Faded = DFaded;
        internal static Color Rubric = DRubric;
        internal static Color Green = DGreen;
        internal static Color Ochre = DOchre;
        internal static Color Gold = DGold;
        internal static Color Light = DLight;
        // 299 recenzja: napisy na klikalnej skorze stylu B (przyciski zwykle, zakladki nieaktywne, naglowki kolumn) - Scr624Ctx.PlatePass, tylko styl 6
        internal static Color Plate = DLight, PlateHover = DLight, PlateFaded = DFaded, PlateRubric = DRubric, PlateGreen = DGreen;
        private static ScreenSkinAssets624 _pal;

        /// <summary>299: paleta z manifestu wczytanej grafiki ekranow (null - stale stylu 1).</summary>
        internal static void Apply(ScreenSkinAssets624 a)
        {
            _pal = a;
            Text = a != null ? a.Col("ink", DText) : DText;
            Desc = a != null ? a.Col("ink_desc", DDesc) : DDesc;
            Faded = a != null ? a.Col("faded", DFaded) : DFaded;
            Rubric = a != null ? a.Col("rubric", DRubric) : DRubric;
            Green = a != null ? a.Col("green", DGreen) : DGreen;
            Ochre = a != null ? a.Col("ochre", DOchre) : DOchre;
            Gold = a != null ? a.Col("gold", DGold) : DGold;
            Light = a != null ? a.Col("light", DLight) : DLight;
            Plate = a != null ? a.Col("plate", Light) : Light;
            PlateHover = a != null ? a.Col("plate_hover", Plate) : Plate;
            PlateFaded = a != null ? a.Col("plate_faded", Faded) : Faded;
            PlateRubric = a != null ? a.Col("plate_rubric", Rubric) : Rubric;
            PlateGreen = a != null ? a.Col("plate_green", Green) : Green;
        }

        /// <summary>299: kolor ekranu z manifestu stylu (klucz "colours"), brak - def (stala z kodu ekranu).</summary>
        internal static Color Pal(string key, Color def)
        {
            var a = _pal;
            return a != null ? a.Col(key, def) : def;
        }

        /// <summary>Jasnosc wzgledna (0..1) - InkPass: tekst jasniejszy niz 0,6 na pergaminie dostaje atrament.</summary>
        internal static float Lum(Color c) { return 0.2126f * c.Red + 0.7152f * c.Green + 0.0722f * c.Blue; }
    }

    /// <summary>Wlasciwosci widzetu zmieniane z zapisem (Scr624Ctx.Put). PX/PY tylko tam, gdzie plan pozwala (nie dla widzetow z VisualDefinition).</summary>
    internal enum F624 { SW, SH, ML, MR, MT, MB, Alpha, MaxH, ColF, SatF, PX, PY }

    /// <summary>
    /// 624: STAN JEDNEGO EKRANU + POMOCNIKI ZMIAN Z ZAPISEM (wydzielone z MenuOverlaySkin623/MapBarSkin623 - kopia, 623 bez zmian).
    /// Kazda zmiana wartosci widzetu gry ma zapis pierwszej wartosci (Snap), kazdy pedzel - wlasny klon w BrushWidget._clonedBrush z zapisem klonu gry,
    /// kazde pole/wlasnosc (PutMember) - zapis; nasze widzety-tla maja Id "ArmScr624_..." i znikaja przy przywroceniu. RestoreAll = dokladnie wyglad gry.
    /// Zapisy widzetow, ktore wypadly z drzewa, usuwane co przeglad (Prune). Bez alokacji co klatke (Frame: tla-rodzenstwo, liczniki wierszy).
    /// </summary>
    internal sealed partial class Scr624Ctx
    {
        internal readonly Scr624 Screen;
        internal readonly string Name;
        internal ScreenBase Owner;            // ekran gry, na ktorym jest warstwa
        internal GauntletLayer Layer;
        internal UIContext Ctx;
        internal Widget Root;                 // UIContext.Root warstwy
        internal Widget Mark;                 // znacznik drzewa ekranu (Id/typ/pedzel) - nowy znacznik = nowe drzewo
        internal ScreenSkinAssets624 A;       // grafika wspolna (null - bez wygladu)
        internal bool Skin, Room, SkinApplied, Dead;
        /// <summary>Ekran prosi o przeglad w nastepnej klatce (np. zmiana zakladki wykryta w Tick).</summary>
        internal bool Resweep;
        internal float Line;                  // BottomLine624 z histereza (jednostki od dolu ekranu)
        internal int TreeAt, Sweeps, Changes, ChangesTotal, Stumbles, Collisions;
        internal string LastNote = "-";

        internal Scr624Ctx(Scr624 s) { Screen = s; Name = ScreenSkin624.Names[(int)s]; }

        internal bool HasTree { get { return Mark != null; } }
        /// <summary>Jednostki UI na piksel (CustomInverseScale kontekstu; 0,5 przy 3840x2160 i skali 2).</summary>
        internal float K { get { return Ctx != null && Ctx.CustomInverseScale > 0f ? Ctx.CustomInverseScale : 1f; } }
        /// <summary>624z-baza: wysokosc/szerokosc ekranu w jednostkach UI (1080 przy 16:9) - ze strony UI, NIE z Size korzenia (Geom624.PageH).</summary>
        internal float ScreenHU { get { return Geom624.PageH(Root) * K; } }
        internal float ScreenWU { get { return Geom624.PageW(Root) * K; } }
        /// <summary>Animacja wejscia ekranu minela (0,5 s od nowego drzewa) - uklad (marginesy, rozmiary) dopiero wtedy.</summary>
        internal bool IntroDone { get { return Mark != null && unchecked(Environment.TickCount - TreeAt) >= 500; } }
        internal bool HasRecords { get { return _snaps.Count + _swapped.Count + _members.Count + _bgs.Count > 0; } }
        internal int Records { get { return _snaps.Count + _swapped.Count + _members.Count + _bgs.Count; } }

        internal void SetTree(ScreenBase owner, GauntletLayer layer, Widget mark)
        {
            Owner = owner; Layer = layer; Ctx = layer != null ? layer.UIContext : mark.Context; Root = Ctx != null ? Ctx.Root : null; Mark = mark;
            TreeAt = Environment.TickCount;
            Line = 0f;
            _logged = false;
        }

        /// <summary>Nowe drzewo albo ekran zamkniety: zapisy bez znaczenia (wczesniej RestoreAll, gdy drzewo zyje), nasze tla zdjete.</summary>
        internal void Forget()
        {
            foreach (var kv in _bgs) Detach(kv.Value.W);
            _bgs.Clear();
            _snaps.Clear(); _swapped.Clear(); _members.Clear(); _seen.Clear(); _rowSeen.Clear(); _find.Clear(); _watches.Clear(); _clear.Clear();
            for (int i = 0; i < _rows.Count; i++) _rows[i].List = null;
            _rows.Clear();
            Owner = null; Layer = null; Ctx = null; Root = null; Mark = null; A = null;
            SkinApplied = false; Skin = false; Resweep = false;
            Line = 0f;
            try { ScreenSkin624.CallForget(this); } catch (Exception e) { Stumble("Forget ekranu", e); }
        }

        internal void EndSession()
        {
            Forget();
            Dead = false; Stumbles = 0; Collisions = 0;
            _missing.Clear(); _revertLogged.Clear(); _clones.Clear(); _mine.Clear();
        }

        internal void Stumble(string where, Exception e)
        {
            Stumbles++;
            if (Stumbles <= 8) Log.Error("ScreenSkin624[" + Name + "]." + where + " (potkniecie " + Stumbles + ")", e);
            if (Stumbles >= 8 && !Dead)
            {
                Dead = true;
                Log.Info(ScreenSkin624.P + Name + ": 8 potkniec - ekran w wygladzie gry do konca sesji.");
                try { RestoreAll("potkniecia"); Forget(); } catch { }
            }
        }

        private readonly HashSet<string> _missing = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Brak widzetu/pola (inna wersja gry albo modu) - jedna linia logu na sesje, bez wywrotki.</summary>
        internal void Miss(string what)
        {
            if (_missing.Add(what)) Log.Info(ScreenSkin624.P + Name + ": brak " + what + " - ten element zostaje jak w grze.");
        }

        /// <summary>Recenzja 624-baza: warstwa drzewa nadal na ekranie wlasciciela i z tym samym korzeniem (znacznik bywa zywy w drzewie juz zdjetej
        /// warstwy - lancuch rodzicow do starego Root zostaje). Petla po kilku warstwach ekranu, bez alokacji.</summary>
        internal bool LayerLive()
        {
            // 299r2-nowe: drzewo warstwy GLOBALNEJ (nie ma jej na liscie warstw ekranu) - zywa, gdy warstwa ma nadal ten sam korzen
            if (GlobalTree) return Layer != null && Root != null && ReferenceEquals(Layer.UIContext != null ? Layer.UIContext.Root : null, Root);
            if (Owner == null || Layer == null || Root == null) return false;
            if (!ReferenceEquals(Layer.UIContext != null ? Layer.UIContext.Root : null, Root)) return false;
            var ls = Owner.Layers;
            if (ls == null) return false;
            for (int i = 0; i < ls.Count; i++) if (ReferenceEquals(ls[i], Layer)) return true;
            return false;
        }

        /// <summary>Drzewo porzucane (nowy znacznik, znacznik zniknal, ekran zamkniety): zapisy z powrotem, gdy warstwa jeszcze zyje, potem Forget.</summary>
        internal void Drop(string why)
        {
            if (HasRecords) RestoreAll(why);
            Forget();
        }

        internal bool Alive(Widget w)
        {
            if (w == null || Root == null) return false;
            Widget p = w;
            for (int i = 0; i < 64 && p != null; i++)
            {
                if (ReferenceEquals(p, Root)) return true;
                p = p.ParentWidget;
            }
            return false;
        }

        internal void UpdateLine(float line)
        {
            if (Line <= 0f || Math.Abs(line - Line) > 2f) Line = line;   // histereza 2 j. - uklad nie skacze przy drobnych zmianach paska
        }

        // ------------------------------------------------------------ przeglad (ScreenSkin624.Sweep)

        private bool _logged;

        internal void BeginSweep()
        {
            Sweeps++;
            Changes = 0;
            _gen++;
            _watches.Clear();
            Prune();
        }

        internal void EndSweep()
        {
            ChangesTotal += Changes;
            LastNote = Summary();
            if (!_logged && SkinApplied && IntroDone)
            {
                _logged = true;
                Log.Info(ScreenSkin624.P + Name + ": styl nalozony - " + LastNote + ".");
            }
        }

        internal string Summary()
        {
            return "linia " + Line.ToString("0") + " j., zapisy " + Records + " (widzety " + _snaps.Count + ", pedzle " + _swapped.Count + ", pola " + _members.Count
                   + ", tla " + _bgs.Count + "), zmiany w ostatnim przegladzie " + Changes + ", kolizje " + Collisions;
        }

        // ------------------------------------------------------------ zapisy wartosci widzetow

        private sealed class Snap
        {
            public int Mask;
            public readonly float[] F = new float[12];
            public readonly float[] Want = new float[12];
            public readonly byte[] Rev = new byte[12];
            public SizePolicy WP, HP;
            public HorizontalAlignment HA;
            public VerticalAlignment VA;
            public bool Vis;
            public Sprite Spr;
            public Color Col;
            public int Sib, Gni;
        }

        private const int BitWP = 1 << 12, BitHP = 1 << 13, BitHA = 1 << 14, BitVA = 1 << 15, BitVis = 1 << 16, BitSpr = 1 << 17, BitCol = 1 << 18, BitSib = 1 << 19, BitGni = 1 << 20;

        private readonly Dictionary<Widget, Snap> _snaps = new Dictionary<Widget, Snap>();
        private readonly HashSet<string> _revertLogged = new HashSet<string>(StringComparer.Ordinal);

        private Snap S(Widget w)
        {
            Snap s;
            if (!_snaps.TryGetValue(w, out s)) { s = new Snap(); _snaps[w] = s; }
            return s;
        }

        private static float GetF(Widget w, F624 f)
        {
            switch (f)
            {
                case F624.SW: return w.SuggestedWidth;
                case F624.SH: return w.SuggestedHeight;
                case F624.ML: return w.MarginLeft;
                case F624.MR: return w.MarginRight;
                case F624.MT: return w.MarginTop;
                case F624.MB: return w.MarginBottom;
                case F624.Alpha: return w.AlphaFactor;
                case F624.MaxH: return w.MaxHeight;
                case F624.ColF: return w.ColorFactor;
                case F624.SatF: return w.SaturationFactor;
                case F624.PX: return w.PositionXOffset;
                case F624.PY: return w.PositionYOffset;
            }
            return 0f;
        }

        private static void SetF(Widget w, F624 f, float v)
        {
            switch (f)
            {
                case F624.SW: w.SuggestedWidth = v; break;
                case F624.SH: w.SuggestedHeight = v; break;
                case F624.ML: w.MarginLeft = v; break;
                case F624.MR: w.MarginRight = v; break;
                case F624.MT: w.MarginTop = v; break;
                case F624.MB: w.MarginBottom = v; break;
                case F624.Alpha: w.AlphaFactor = v; break;
                case F624.MaxH: w.MaxHeight = v; break;
                case F624.ColF: w.ColorFactor = v; break;
                case F624.SatF: w.SaturationFactor = v; break;
                case F624.PX: w.PositionXOffset = v; break;
                case F624.PY: w.PositionYOffset = v; break;
            }
        }

        /// <summary>Liczba z zapisem pierwszej wartosci gry. Gra cofnela nasza wartosc (animacja, odswiezenie VM) - ponowne ustawienie najwyzej 3 razy,
        /// potem log raz i wartosc gry zostaje (AfterIntro z planu). true - wartosc jest nasza.</summary>
        internal bool Put(Widget w, F624 f, float v)
        {
            if (w == null) return false;
            var s = S(w);
            int bit = 1 << (int)f, i = (int)f;
            float cur = GetF(w, f);
            if ((s.Mask & bit) == 0) { s.Mask |= bit; s.F[i] = cur; }
            else if (s.Want[i] != v) s.Rev[i] = 0;              // nowa wartosc docelowa - licznik cofniec od nowa
            else if (cur != v)
            {
                if (s.Rev[i] >= 3)
                {
                    string k = (w.Id ?? w.GetType().Name) + "." + f;
                    if (_revertLogged.Add(k)) Log.Info(ScreenSkin624.P + Name + ": gra cofa " + k + " (" + cur.ToString("0.#") + " zamiast " + v.ToString("0.#") + ") - zostaje wartosc gry.");
                    return false;
                }
                s.Rev[i]++;
            }
            s.Want[i] = v;
            if (cur != v) { SetF(w, f, v); Changes++; }
            return true;
        }

        /// <summary>Pierwsza wartosc gry tej wlasciwosci (z zapisu, gdy juz zmieniona).</summary>
        internal float Orig(Widget w, F624 f)
        {
            Snap s;
            return w != null && _snaps.TryGetValue(w, out s) && (s.Mask & (1 << (int)f)) != 0 ? s.F[(int)f] : (w != null ? GetF(w, f) : 0f);
        }

        internal void PutWP(Widget w, SizePolicy p) { if (w == null) return; var s = S(w); if ((s.Mask & BitWP) == 0) { s.Mask |= BitWP; s.WP = w.WidthSizePolicy; } if (w.WidthSizePolicy != p) { w.WidthSizePolicy = p; Changes++; } }
        internal void PutHP(Widget w, SizePolicy p) { if (w == null) return; var s = S(w); if ((s.Mask & BitHP) == 0) { s.Mask |= BitHP; s.HP = w.HeightSizePolicy; } if (w.HeightSizePolicy != p) { w.HeightSizePolicy = p; Changes++; } }
        internal void PutHA(Widget w, HorizontalAlignment a) { if (w == null) return; var s = S(w); if ((s.Mask & BitHA) == 0) { s.Mask |= BitHA; s.HA = w.HorizontalAlignment; } if (w.HorizontalAlignment != a) { w.HorizontalAlignment = a; Changes++; } }
        internal void PutVA(Widget w, VerticalAlignment a) { if (w == null) return; var s = S(w); if ((s.Mask & BitVA) == 0) { s.Mask |= BitVA; s.VA = w.VerticalAlignment; } if (w.VerticalAlignment != a) { w.VerticalAlignment = a; Changes++; } }
        internal void PutVis(Widget w, bool v) { if (w == null) return; var s = S(w); if ((s.Mask & BitVis) == 0) { s.Mask |= BitVis; s.Vis = w.IsVisible; } if (w.IsVisible != v) { w.IsVisible = v; Changes++; } }
        internal void PutCol(Widget w, Color c) { if (w == null) return; var s = S(w); if ((s.Mask & BitCol) == 0) { s.Mask |= BitCol; s.Col = w.Color; } if (w.Color != c) { w.Color = c; Changes++; } }
        internal void PutGni(Widget w, int i) { if (w == null) return; var s = S(w); if ((s.Mask & BitGni) == 0) { s.Mask |= BitGni; s.Gni = w.GamepadNavigationIndex; } if (w.GamepadNavigationIndex != i) { w.GamepadNavigationIndex = i; Changes++; } }

        /// <summary>Sprite KONKRETNEGO widzetu (nie BrushWidget - ten rysuje pedzel; wtedy Own + LayerSprite). Sprite'y gry w SpriteData nietkniete.</summary>
        internal bool PutSpr(Widget w, Sprite spr)
        {
            if (w == null || w is BrushWidget) return false;
            var s = S(w);
            if ((s.Mask & BitSpr) == 0) { s.Mask |= BitSpr; s.Spr = w.Sprite; }
            if (!ReferenceEquals(w.Sprite, spr)) { w.Sprite = spr; Changes++; }
            return true;
        }

        /// <summary>Sprite gry tego widzetu (z zapisu, gdy juz podmieniony).</summary>
        internal Sprite OrigSprite(Widget w)
        {
            Snap s;
            return w != null && _snaps.TryGetValue(w, out s) && (s.Mask & BitSpr) != 0 ? s.Spr : (w != null ? w.Sprite : null);
        }

        /// <summary>Kolejnosc wsrod rodzenstwa (plan: TYLKO Search ekwipunku). Przywracanie - dawny indeks.</summary>
        internal void PutSibling(Widget w, int index)
        {
            if (w == null || w.ParentWidget == null) return;
            var s = S(w);
            if ((s.Mask & BitSib) == 0) { s.Mask |= BitSib; s.Sib = w.GetSiblingIndex(); }
            if (w.GetSiblingIndex() != index) { w.SetSiblingIndex(index); Changes++; }
        }

        private static void PutBack(Widget w, Snap s)
        {
            for (int i = 0; i < 12; i++) if ((s.Mask & (1 << i)) != 0) SetF(w, (F624)i, s.F[i]);
            if ((s.Mask & BitWP) != 0) w.WidthSizePolicy = s.WP;
            if ((s.Mask & BitHP) != 0) w.HeightSizePolicy = s.HP;
            if ((s.Mask & BitHA) != 0) w.HorizontalAlignment = s.HA;
            if ((s.Mask & BitVA) != 0) w.VerticalAlignment = s.VA;
            if ((s.Mask & BitVis) != 0) w.IsVisible = s.Vis;
            if ((s.Mask & BitSpr) != 0 && !(w is BrushWidget)) w.Sprite = s.Spr;
            if ((s.Mask & BitCol) != 0) w.Color = s.Col;
            if ((s.Mask & BitGni) != 0) w.GamepadNavigationIndex = s.Gni;
            if ((s.Mask & BitSib) != 0 && w.ParentWidget != null) w.SetSiblingIndex(Math.Min(s.Sib, w.ParentWidget.ChildCount - 1));
        }

        // ------------------------------------------------------------ pedzle: wlasny klon w miejscu klonu widzetu

        private static FieldInfo _fCloned;
        private static bool _clonedTried;
        private readonly Dictionary<BrushWidget, Brush[]> _swapped = new Dictionary<BrushWidget, Brush[]>();   // [0] klon gry, [1] nasz
        private readonly Dictionary<Brush, Brush> _clones = new Dictionary<Brush, Brush>();                   // pedzel gry -> nasz klon (pola typu Brush)
        private readonly HashSet<Brush> _mine = new HashSet<Brush>();

        /// <summary>Wlasny klon pedzla widzetu (klonujemy Z WIDZETU - juz z ROT/BK - nigdy z fabryki), wstawiony w BrushWidget._clonedBrush, ze wszystkimi
        /// stanami i warstwami. null - pole niedostepne albo pedzel bez warstwy "Default" (element zostaje jak w grze). Gra podmienila pedzel - nowy klon.</summary>
        internal Brush Own(BrushWidget w)
        {
            if (w == null) return null;
            if (!_clonedTried)
            {
                _clonedTried = true;
                _fCloned = typeof(BrushWidget).GetField("_clonedBrush", BindingFlags.Instance | BindingFlags.NonPublic);
                if (_fCloned == null || _fCloned.FieldType != typeof(Brush)) { _fCloned = null; Log.Info(ScreenSkin624.P + "pole BrushWidget._clonedBrush nie istnieje - pedzle ekranow jak w grze."); }
            }
            if (_fCloned == null) return null;
            Brush[] rec;
            if (_swapped.TryGetValue(w, out rec))
            {
                if (ReferenceEquals(_fCloned.GetValue(w), rec[1])) return rec[1];
                _swapped.Remove(w);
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
            _mine.Add(mine);
            Changes++;
            try { w.OnBrushChanged(); } catch { }
            return mine;
        }

        /// <summary>Pedzel gry widzetu (z zapisu, gdy juz nasz klon).</summary>
        internal Brush GameBrush(BrushWidget w)
        {
            Brush[] rec;
            return w == null ? null : _swapped.TryGetValue(w, out rec) ? rec[0] : w.ReadOnlyBrush;
        }

        /// <summary>Nasz klon pedzla (pola typu Brush: TrueBrush/FalseBrush, _positiveBrush...) - ten sam klon dla tego samego pedzla gry.</summary>
        internal Brush CloneOf(Brush game)
        {
            if (game == null) return null;
            Brush c;
            if (_clones.TryGetValue(game, out c)) return c;
            c = game.Clone();
            _clones[game] = c;
            _mine.Add(c);
            return c;
        }

        /// <summary>Pedzel nasz albo klon naszego (lancuch ClonedFrom).</summary>
        internal bool Ours(Brush b)
        {
            for (int i = 0; i < 10 && b != null; i++, b = b.ClonedFrom) if (_mine.Contains(b)) return true;
            return false;
        }

        internal static bool HasDefault(Brush b)
        {
            var st = b != null ? b.DefaultStyle : null;
            return st != null && st.GetLayer("Default") != null;
        }

        /// <summary>Nazwa pedzla fabryki (poczatek lancucha klonow).</summary>
        internal static string BaseName(Brush b)
        {
            for (int i = 0; i < 10 && b != null && b.ClonedFrom != null; i++) b = b.ClonedFrom;
            return b != null ? b.Name : null;
        }

        /// <summary>Kolor pisma we wszystkich stylach; size &gt; 0 - rozmiar pisma we wszystkich stylach.</summary>
        internal static void Ink(Brush b, Color c, int size = 0)
        {
            if (b == null) return;
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                if (st.FontColor != c) st.FontColor = c;
                if (size > 0 && st.FontSize != size) st.FontSize = size;
            }
        }

        /// <summary>Kolor pisma tylko w stylach jasnych (luminancja &gt; prog) - linki i kolory znaczeniowe zostaja. Zwraca liczbe zmienionych stylow.</summary>
        internal static int InkLight(Brush b, Color c, float threshold = 0.6f)
        {
            if (b == null) return 0;
            int n = 0;
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                if (Ink624.Lum(st.FontColor) > threshold) { st.FontColor = new Color(c.Red, c.Green, c.Blue, st.FontColor.Alpha); n++; }
            }
            return n;
        }

        /// <summary>Warstwy pedzla przezroczyste (names null/puste - wszystkie) we wszystkich stylach - tylko we WLASNYM klonie.</summary>
        internal static void HideLayers(Brush b, params string[] names)
        {
            if (b == null) return;
            bool all = names == null || names.Length == 0;
            foreach (var l in b.Layers) if (l != null && (all || Array.IndexOf(names, l.Name) >= 0) && l.AlphaFactor != 0f) l.AlphaFactor = 0f;
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                foreach (var l in st.GetLayers()) if (l != null && (all || Array.IndexOf(names, l.Name) >= 0) && l.AlphaFactor != 0f) l.AlphaFactor = 0f;
            }
        }

        /// <summary>Sprite warstwy we wszystkich stylach (white - kolor warstwy bialy: kolor daje obrazek).</summary>
        internal static void LayerSprite(Brush b, string layer, Sprite s, bool white = false)
        {
            if (b == null || s == null) return;
            var l = b.GetLayer(layer);
            if (l != null) { if (!ReferenceEquals(l.Sprite, s)) l.Sprite = s; if (white) l.Color = Color.White; }
            foreach (var st in b.Styles)
            {
                var sl = st != null ? st.GetLayer(layer) : null;
                if (sl == null) continue;
                if (!ReferenceEquals(sl.Sprite, s)) sl.Sprite = s;
                if (white) sl.Color = Color.White;
            }
        }

        /// <summary>Kolor warstwy we wszystkich stylach.</summary>
        internal static void LayerColor(Brush b, string layer, Color c)
        {
            if (b == null) return;
            var l = b.GetLayer(layer);
            if (l != null) l.Color = c;
            foreach (var st in b.Styles) { var sl = st != null ? st.GetLayer(layer) : null; if (sl != null) sl.Color = c; }
        }

        /// <summary>Sprite warstwy wedlug stanu (Default/Hovered/Pressed/Selected/Disabled); null - styl bez zmian. Brak stylu w pedzlu - pominiety.</summary>
        internal static void StyleStates(Brush b, string layer, Sprite normal, Sprite hover, Sprite pressed, Sprite selected, Sprite disabled)
        {
            if (b == null) return;
            if (normal != null) LayerSprite(b, layer, normal, true);
            StyleOne(b, "Hovered", layer, hover);
            StyleOne(b, "Pressed", layer, pressed);
            StyleOne(b, "Selected", layer, selected);
            StyleOne(b, "Disabled", layer, disabled);
        }

        private static void StyleOne(Brush b, string style, string layer, Sprite s)
        {
            if (s == null) return;
            var st = b.GetStyle(style);
            var sl = st != null ? st.GetLayer(layer) : null;
            if (sl == null) return;
            if (!ReferenceEquals(sl.Sprite, s)) sl.Sprite = s;
            sl.Color = Color.White;
        }

        /// <summary>Przesuniecia i poszerzenia warstw zerowane we WLASNYM klonie (obrazki stylu sa wysrodkowane w swoim polu).</summary>
        internal static void ZeroOffsets(Brush b)
        {
            if (b == null) return;
            foreach (var l in b.Layers) Zero(l);
            foreach (var st in b.Styles) { if (st == null) continue; foreach (var l in st.GetLayers()) Zero(l); }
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

        // ------------------------------------------------------------ pola i wlasnosci widzetow (TrueBrush/FalseBrush, _positiveBrush...) z zapisem

        private sealed class Member { public object Target; public MemberInfo M; public object Orig; public object Want; }
        private readonly Dictionary<string, Member> _members = new Dictionary<string, Member>(StringComparer.Ordinal);
        private static readonly Dictionary<string, MemberInfo> _memberCache = new Dictionary<string, MemberInfo>(StringComparer.Ordinal);

        /// <summary>Pole albo wlasnosc (takze prywatne) widzetu z zapisem pierwszej wartosci. Brak - Miss (log raz), false.</summary>
        internal bool PutMember(Widget w, string member, object value, object orig = null)
        {
            if (w == null) return false;
            var t = w.GetType();
            string ck = t.FullName + "." + member;
            MemberInfo mi;
            if (!_memberCache.TryGetValue(ck, out mi))
            {
                const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                for (Type x = t; x != null && mi == null; x = x.BaseType)
                {
                    var p = x.GetProperty(member, F | BindingFlags.DeclaredOnly);
                    if (p != null && p.CanRead && p.CanWrite) { mi = p; break; }
                    var f = x.GetField(member, F | BindingFlags.DeclaredOnly);
                    if (f != null) mi = f;
                }
                _memberCache[ck] = mi;
            }
            if (mi == null) { Miss(t.Name + "." + member); return false; }
            string key = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(w) + "|" + member;
            Member m;
            object cur = Get(mi, w);
            if (!_members.TryGetValue(key, out m) || !ReferenceEquals(m.Target, w))
            {
                m = new Member { Target = w, M = mi, Orig = orig ?? cur };
                _members[key] = m;
            }
            m.Want = value;
            if (!Equals(cur, value)) { Set(mi, w, value); Changes++; }
            return true;
        }

        /// <summary>Wartosc gry pola/wlasnosci (z zapisu, gdy juz nasza).</summary>
        internal object OrigMember(Widget w, string member)
        {
            Member m;
            string key = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(w) + "|" + member;
            return _members.TryGetValue(key, out m) && ReferenceEquals(m.Target, w) ? m.Orig : null;
        }

        /// <summary>299r1b: nowa wartosc gry dla juz zapisanego pola (np. pedzel rodzica tarczy perka - gra zmienia go z kazdym stanem perka,
        /// przywrocenie ma dac pedzel gry BIEZACEGO stanu). Brak zapisu - nic.</summary>
        internal void MemberOrig(Widget w, string member, object orig)
        {
            Member m;
            string key = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(w) + "|" + member;
            if (_members.TryGetValue(key, out m) && ReferenceEquals(m.Target, w)) m.Orig = orig;
        }

        private static object Get(MemberInfo mi, object o)
        {
            var p = mi as PropertyInfo;
            if (p == null) return ((FieldInfo)mi).GetValue(o);
            // recenzja 624x: BrushWidget.Brush - getter oddaje KLON (_clonedBrush), nie przypisany pedzel: porownanie z Want nigdy nie pasowalo
            // (RestoreAll pomijal zapis, PutMember ustawial co przeglad). Przypisany pedzel z pola _originalBrush.
            if (p.Name == "Brush" && ReferenceEquals(p.DeclaringType, typeof(BrushWidget)))
            {
                if (!_origBrushTried)
                {
                    _origBrushTried = true;
                    _fOrigBrush = typeof(BrushWidget).GetField("_originalBrush", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (_fOrigBrush != null && _fOrigBrush.FieldType != typeof(Brush)) _fOrigBrush = null;
                }
                if (_fOrigBrush != null) return _fOrigBrush.GetValue(o);
            }
            return p.GetValue(o, null);
        }

        private static FieldInfo _fOrigBrush;
        private static bool _origBrushTried;
        private static void Set(MemberInfo mi, object o, object v) { var p = mi as PropertyInfo; if (p != null) p.SetValue(o, v, null); else ((FieldInfo)mi).SetValue(o, v); }

        // ------------------------------------------------------------ nasze widzety-tla

        private sealed class Bg { public Widget W, Parent, Target; public bool Sibling; }
        private readonly Dictionary<string, Bg> _bgs = new Dictionary<string, Bg>(StringComparer.Ordinal);
        internal const string OurPrefix = "ArmScr624_";

        /// <summary>Nasze tlo jako PIERWSZE dziecko zwyklego widzetu (rysowane pod trescia, jedzie z animacja rodzica), StretchToParent z marginesami,
        /// bez myszy. art - nazwa w grafice (9 wycinkow, 3 wycinki albo jeden obrazek; "ekran/nazwa" - podfolder ekranu). Rodzic ListPanel - odmowa
        /// (ListPanel ukladalby tlo jak wiersz): uzyc InsertBgSibling. Ten sam klucz - ten sam widzet (przeglad co 0,5 s nic nie dubluje).</summary>
        internal Widget InsertBg(Widget parent, string key, string art, float ml = 0f, float mt = 0f, float mr = 0f, float mb = 0f, float alpha = 1f, int index = 0)
        {
            if (parent == null || A == null) return null;
            if (parent is ListPanel) { Miss("tlo '" + key + "' w ListPanel " + (parent.Id ?? "-") + " (uzyc InsertBgSibling)"); return null; }
            Bg b;
            if (_bgs.TryGetValue(key, out b) && b.W != null && ReferenceEquals(b.W.ParentWidget, parent) && !b.Sibling)
            {
                Margins(b.W, ml, mt, mr, mb);
                if (b.W.AlphaFactor != alpha) b.W.AlphaFactor = alpha;
                return b.W;
            }
            if (b != null) Detach(b.W);
            var w = Build(parent.Context, art);
            if (w == null) { Miss("obrazek '" + art + "'"); _bgs.Remove(key); return null; }
            w.Id = OurPrefix + key;
            w.WidthSizePolicy = SizePolicy.StretchToParent; w.HeightSizePolicy = SizePolicy.StretchToParent;
            Margins(w, ml, mt, mr, mb);
            w.AlphaFactor = alpha;
            parent.AddChildAtIndex(w, Math.Max(0, Math.Min(index, parent.ChildCount)));
            _bgs[key] = new Bg { W = w, Parent = parent };
            Changes++;
            return w;
        }

        /// <summary>Tlo jako RODZENSTWO widzetu (np. ListPanel albo panel, ktorego dzieci uklada gra): wstawione w rodzica tuz PRZED nim (rysowane pod nim);
        /// wyrownanie, marginesy, przesuniecia, rozmiar, widocznosc i ALFA kopiowane z widzetu co klatke (Frame - panele przyciemniane przez gre).
        /// pad - o ile tlo wystaje poza widzet z kazdej strony. Rodzic ListPanel - odmowa (log raz).</summary>
        internal Widget InsertBgSibling(Widget target, string key, string art, float pad = 0f, float alpha = 1f)
        {
            if (target == null || A == null) return null;
            var parent = target.ParentWidget;
            if (parent == null) return null;
            if (parent is ListPanel) { Miss("tlo-rodzenstwo '" + key + "' (rodzic " + (parent.Id ?? "-") + " to ListPanel)"); return null; }
            Bg b;
            if (_bgs.TryGetValue(key, out b) && b.W != null && ReferenceEquals(b.W.ParentWidget, parent) && b.Sibling && ReferenceEquals(b.Target, target))
            {
                b.W.Tag = pad;
                _bgAlpha[key] = alpha;
                int ti = parent.GetChildIndex(target), wi = parent.GetChildIndex(b.W);
                if (wi > ti) b.W.SetSiblingIndex(ti);
                return b.W;
            }
            if (b != null) Detach(b.W);
            var w = Build(parent.Context, art);
            if (w == null) { Miss("obrazek '" + art + "'"); _bgs.Remove(key); return null; }
            w.Id = OurPrefix + key;
            w.Tag = pad;
            parent.AddChildAtIndex(w, parent.GetChildIndex(target));
            _bgs[key] = new Bg { W = w, Parent = parent, Target = target, Sibling = true };
            _bgAlpha[key] = alpha;
            CopyLayout(w, target, pad, alpha);
            Changes++;
            return w;
        }

        /// <summary>Tlo calego ekranu (plan pkt 0.6): przygaszony len (screen_linen, alfa 0,85) na calym rodzicu i pas arrasu z Bayeux 150 j. u gory
        /// (top_arras) - oba bez myszy, wstawione w rodzica od pozycji index (np. zaraz PO Standard.Background gry, ktory jest nieprzezroczysty).
        /// Modele 3D, sceny i miniatury zostaja nad tlem (sa pozniej w drzewie albo na innej warstwie).</summary>
        internal void Backdrop(Widget parent, int index = 0, float linenAlpha = 0.85f, bool arras = true)
        {
            if (parent == null || A == null) return;
            linenAlpha = LinenAlpha(linenAlpha);
            if (linenAlpha <= 0f) RemoveBg("linen");   // 291: ekran z komnata 3D gry (ekwipunek) - bez lnu, scena widoczna
            else InsertBg(parent, "linen", "screen_linen", 0f, 0f, 0f, 0f, linenAlpha, index);
            if (!arras) { RemoveBg("top_arras"); return; }
            var t = InsertBg(parent, "top_arras", "top_arras", 0f, 0f, 0f, 0f, 1f, index + 1);
            if (t == null) return;
            if (t.HeightSizePolicy != SizePolicy.Fixed) t.HeightSizePolicy = SizePolicy.Fixed;
            if (t.SuggestedHeight != TopBand) t.SuggestedHeight = TopBand;
            if (t.VerticalAlignment != VerticalAlignment.Top) t.VerticalAlignment = VerticalAlignment.Top;
        }

        /// <summary>299: alfa tla ekranu - w stylu B skora kryje calkiem (1,0; przygaszenie jest w obrazku), 0 zostaje 0 (ekwipunek: komnata 3D gry widoczna, 291).</summary>
        internal float LinenAlpha(float a) { return A != null && A.Style == StylB299.Style && a > 0f ? 1f : a; }

        /// <summary>Wysokosc pasa arrasu u gory ekranu (jednostki) - tresc ekranow zaczyna sie pod nim.</summary>
        internal const float TopBand = 150f;

        private readonly Dictionary<string, float> _bgAlpha = new Dictionary<string, float>(StringComparer.Ordinal);

        /// <summary>Nasze tlo (po kluczu) - null, gdy nie ma.</summary>
        internal Widget OurBg(string key) { Bg b; return _bgs.TryGetValue(key, out b) ? b.W : null; }

        /// <summary>Nasze tlo zdjete (np. ekran nie potrzebuje go w tej zakladce).</summary>
        internal void RemoveBg(string key)
        {
            Bg b;
            if (!_bgs.TryGetValue(key, out b)) return;
            Detach(b.W);
            _bgs.Remove(key);
            _bgAlpha.Remove(key);
        }

        private void CopyLayout(Widget w, Widget t, float pad, float alpha)
        {
            if (w.HorizontalAlignment != t.HorizontalAlignment) w.HorizontalAlignment = t.HorizontalAlignment;
            if (w.VerticalAlignment != t.VerticalAlignment) w.VerticalAlignment = t.VerticalAlignment;
            float ml = t.MarginLeft - pad, mr = t.MarginRight - pad, mt = t.MarginTop - pad, mb = t.MarginBottom - pad;
            Margins(w, ml, mt, mr, mb);
            if (w.PositionXOffset != t.PositionXOffset) w.PositionXOffset = t.PositionXOffset;
            if (w.PositionYOffset != t.PositionYOffset) w.PositionYOffset = t.PositionYOffset;
            float k = t.Context != null ? (t.DoNotUseCustomScale ? t.Context.InverseScale : t.Context.CustomInverseScale) : 1f;
            SizeFrom(w, t, true, pad, k);
            SizeFrom(w, t, false, pad, k);
            bool vis = t.IsVisible;
            if (w.IsVisible != vis) w.IsVisible = vis;
            float a = t.AlphaFactor * alpha;
            if (w.AlphaFactor != a) w.AlphaFactor = a;
        }

        private static void SizeFrom(Widget w, Widget t, bool horiz, float pad, float k)
        {
            var pol = horiz ? t.WidthSizePolicy : t.HeightSizePolicy;
            SizePolicy want;
            float v = 0f;
            if (pol == SizePolicy.StretchToParent) want = SizePolicy.StretchToParent;
            else if (pol == SizePolicy.Fixed) { want = SizePolicy.Fixed; v = (horiz ? t.SuggestedWidth : t.SuggestedHeight) + 2 * pad; }
            else { want = SizePolicy.Fixed; v = (horiz ? Geom624.SizeX(t) : Geom624.SizeY(t)) * k + 2 * pad; }   // CoverChildren - zmierzony rozmiar z ukladu
            if (horiz)
            {
                if (w.WidthSizePolicy != want) w.WidthSizePolicy = want;
                if (want == SizePolicy.Fixed && w.SuggestedWidth != v) w.SuggestedWidth = v;
            }
            else
            {
                if (w.HeightSizePolicy != want) w.HeightSizePolicy = want;
                if (want == SizePolicy.Fixed && w.SuggestedHeight != v) w.SuggestedHeight = v;
            }
        }

        private static void Margins(Widget w, float ml, float mt, float mr, float mb)
        {
            if (w.MarginLeft != ml) w.MarginLeft = ml;
            if (w.MarginTop != mt) w.MarginTop = mt;
            if (w.MarginRight != mr) w.MarginRight = mr;
            if (w.MarginBottom != mb) w.MarginBottom = mb;
        }

        /// <summary>Widzet z obrazka grafiki: 9 wycinkow (nine_slice z top/bottom), 3 wycinki (left/right) albo jeden obrazek.</summary>
        internal Widget Build(UIContext ctx, string art)
        {
            if (A == null || ctx == null) return null;
            float l, r, t, b;
            var n9 = A.Nine(art, out l, out r, out t, out b);
            if (n9 != null) return Slices9(ctx, n9, l, r, t, b, A.FillInset(art));
            var n3 = A.Three(art, out l, out r);
            if (n3 != null) return Slices3(ctx, n3, l, r);
            var crop = A.Crop(art);   // 299r1: pergamin 4K przycinany 1:1
            if (crop != null) return new ArmCropWidget624(ctx, crop) { DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
            var one = A.Get(art);
            if (one == null) return null;
            return new Widget(ctx) { Sprite = one, DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
        }

        /// <summary>Trzy wycinki poziome (lewy rog, srodek rozciagany, prawy rog) - jak MenuOverlaySkin623.Slices.</summary>
        internal static Widget Slices3(UIContext ctx, Sprite[] s, float l, float r)
        {
            var box = new Widget(ctx) { DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
            box.AddChild(Piece(ctx, s[0], SizePolicy.Fixed, l, SizePolicy.StretchToParent, 0f, HorizontalAlignment.Left, VerticalAlignment.Top, 0, 0, 0, 0));
            box.AddChild(Piece(ctx, s[1], SizePolicy.StretchToParent, 0f, SizePolicy.StretchToParent, 0f, HorizontalAlignment.Left, VerticalAlignment.Top, l, 0, r, 0));
            box.AddChild(Piece(ctx, s[2], SizePolicy.Fixed, r, SizePolicy.StretchToParent, 0f, HorizontalAlignment.Right, VerticalAlignment.Top, 0, 0, 0, 0));
            return box;
        }

        /// <summary>Dziewiec wycinkow (rogi stale, boki rozciagane w jednym kierunku, srodek w obu) - s: TL, T, TR, L, C, R, BL, B, BR.</summary>
        // 299r1: inset >= 0 - srodek (pergamin) od inset j. od brzegu, pod bokami (boki B to przezroczysta winieta nad nim); srodek
        // ArmCropSprite624 - widzet przycinany 1:1 (pergamin 4K bez rozciagania).
        internal static Widget Slices9(UIContext ctx, Sprite[] s, float l, float r, float t, float b, float inset = -1f)
        {
            var box = new Widget(ctx) { DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
            var F = SizePolicy.Fixed; var S = SizePolicy.StretchToParent;
            var L = HorizontalAlignment.Left; var R = HorizontalAlignment.Right; var T = VerticalAlignment.Top; var B = VerticalAlignment.Bottom;
            float cl = l, ct = t, cr = r, cb = b;
            if (inset >= 0f) { cl = ct = cr = cb = inset; }
            var crop = s[4] as ArmCropSprite624;
            if (crop != null)
                box.AddChild(new ArmCropWidget624(ctx, crop)
                {
                    DoNotAcceptEvents = true, DoNotPassEventsToChildren = true, WidthSizePolicy = S, HeightSizePolicy = S,
                    HorizontalAlignment = L, VerticalAlignment = T, MarginLeft = cl, MarginTop = ct, MarginRight = cr, MarginBottom = cb,
                });
            else box.AddChild(Piece(ctx, s[4], S, 0, S, 0, L, T, cl, ct, cr, cb));        // srodek najpierw (pod brzegami)
            box.AddChild(Piece(ctx, s[1], S, 0, F, t, L, T, l, 0, r, 0));
            box.AddChild(Piece(ctx, s[7], S, 0, F, b, L, B, l, 0, r, 0));
            box.AddChild(Piece(ctx, s[3], F, l, S, 0, L, T, 0, t, 0, b));
            box.AddChild(Piece(ctx, s[5], F, r, S, 0, R, T, 0, t, 0, b));
            box.AddChild(Piece(ctx, s[0], F, l, F, t, L, T, 0, 0, 0, 0));
            box.AddChild(Piece(ctx, s[2], F, r, F, t, R, T, 0, 0, 0, 0));
            box.AddChild(Piece(ctx, s[6], F, l, F, b, L, B, 0, 0, 0, 0));
            box.AddChild(Piece(ctx, s[8], F, r, F, b, R, B, 0, 0, 0, 0));
            return box;
        }

        private static Widget Piece(UIContext ctx, Sprite s, SizePolicy wp, float w, SizePolicy hp, float h, HorizontalAlignment ha, VerticalAlignment va, float ml, float mt, float mr, float mb)
        {
            return new Widget(ctx)
            {
                Sprite = s, DoNotAcceptEvents = true, DoNotPassEventsToChildren = true,
                WidthSizePolicy = wp, SuggestedWidth = w, HeightSizePolicy = hp, SuggestedHeight = h,
                HorizontalAlignment = ha, VerticalAlignment = va, MarginLeft = ml, MarginTop = mt, MarginRight = mr, MarginBottom = mb,
            };
        }

        private static void Detach(Widget w)
        {
            try { if (w != null && w.ParentWidget != null) w.ParentWidget.RemoveChild(w); } catch { }
        }

        internal static bool IsOurs(Widget w) { return w != null && w.Id != null && w.Id.StartsWith(OurPrefix, StringComparison.Ordinal); }

        // ------------------------------------------------------------ szukanie (z zapamietaniem)

        private readonly Dictionary<string, Widget> _find = new Dictionary<string, Widget>(StringComparer.Ordinal);

        internal Widget FindById(Widget root, string id)
        {
            if (root == null || id == null) return null;
            string k = "i|" + id + "|" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(root);
            Widget w;
            if (_find.TryGetValue(k, out w) && w != null && Alive(w) && w.Id == id) return w;
            w = root.FindChild(id, true);
            _find[k] = w;
            return w;
        }

        /// <summary>Pierwszy BrushWidget z pedzlem fabryki o tej nazwie (pedzel gry - takze gdy juz nasz klon).</summary>
        internal Widget FindByBrush(Widget root, string brush)
        {
            if (root == null || brush == null) return null;
            string k = "b|" + brush + "|" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(root);
            Widget w;
            if (_find.TryGetValue(k, out w) && w != null && Alive(w)) return w;
            w = null;
            foreach (var x in All(root)) { var bw = x as BrushWidget; if (bw != null && BaseName(GameBrush(bw)) == brush) { w = x; break; } }
            _find[k] = w;
            return w;
        }

        /// <summary>Pierwszy zwykly widzet ze sprite'em gry o tej nazwie (z zapisu, gdy juz podmieniony).</summary>
        internal Widget FindBySprite(Widget root, string sprite)
        {
            if (root == null || sprite == null) return null;
            string k = "s|" + sprite + "|" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(root);
            Widget w;
            if (_find.TryGetValue(k, out w) && w != null && Alive(w)) return w;
            w = null;
            foreach (var x in All(root)) { if (x is BrushWidget) continue; var s = OrigSprite(x); if (s != null && s.Name == sprite) { w = x; break; } }
            _find[k] = w;
            return w;
        }

        /// <summary>Pierwszy widzet typu o tej nazwie (lub pochodnego) - typy Widgets/SandBox.GauntletUI bez referencji.</summary>
        internal Widget FindByType(Widget root, string typeName)
        {
            if (root == null || typeName == null) return null;
            string k = "t|" + typeName + "|" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(root);
            Widget w;
            if (_find.TryGetValue(k, out w) && w != null && Alive(w)) return w;
            w = null;
            foreach (var x in All(root)) if (IsType(x.GetType(), typeName)) { w = x; break; }
            _find[k] = w;
            return w;
        }

        /// <summary>Wszystkie BrushWidget z pedzlem fabryki o tej nazwie (do listy wywolujacego, bez czyszczenia).</summary>
        internal void FindAllByBrush(Widget root, string brush, List<Widget> into)
        {
            if (root == null || into == null) return;
            foreach (var x in All(root)) { var bw = x as BrushWidget; if (bw != null && BaseName(GameBrush(bw)) == brush) into.Add(x); }
        }

        private static readonly Dictionary<string, Dictionary<Type, bool>> _isCache = new Dictionary<string, Dictionary<Type, bool>>(StringComparer.Ordinal);

        internal static bool IsType(Type t, string name)
        {
            Dictionary<Type, bool> c;
            if (!_isCache.TryGetValue(name, out c)) { c = new Dictionary<Type, bool>(); _isCache[name] = c; }
            bool r;
            if (c.TryGetValue(t, out r)) return r;
            r = false;
            for (Type x = t; x != null && !r; x = x.BaseType) if (x.Name == name) r = true;
            c[t] = r;
            return r;
        }

        private readonly List<Widget> _walk = new List<Widget>();

        /// <summary>Drzewo od root (bez naszych widzetow), najwyzej 6000 widzetow. Lista wspolna - nie zagniezdzac petli All.</summary>
        internal List<Widget> All(Widget root)
        {
            _walk.Clear();
            if (root == null) return _walk;
            _walk.Add(root);
            for (int i = 0; i < _walk.Count && _walk.Count < 6000; i++)
            {
                var w = _walk[i];
                for (int k = 0; k < w.ChildCount; k++)
                {
                    var c = w.GetChild(k);
                    if (c != null && !IsOurs(c)) _walk.Add(c);
                }
            }
            return _walk;
        }

        // ------------------------------------------------------------ InkPass: jasne napisy na pergaminie -> atrament

        private readonly Dictionary<Widget, int> _seen = new Dictionary<Widget, int>();
        private int _gen = 1;
        private readonly List<Widget> _inkWalk = new List<Widget>();

        /// <summary>Kazdy TextWidget/RichTextWidget pod root, ktorego styl pedzla ma jasne pismo (luminancja &gt; 0,6), dostaje wlasny klon z atramentem
        /// w TYCH stylach (linki i kolory znaczeniowe zostaja). except - widzety (i ich poddrzewa) na ciemnym tle (nazwy na arrasie, opisy nad modelem).
        /// Lapie teksty BK, Diplomacy, ROT, Naval bez znajomosci ich pedzli. Widzet raz na przeglad. Zwraca liczbe zmienionych napisow.</summary>
        internal int InkPass(Widget root, Func<Widget, bool> except = null)
        {
            if (root == null) return 0;
            int n = 0;
            _inkWalk.Clear();
            _inkWalk.Add(root);
            for (int i = 0; i < _inkWalk.Count && _inkWalk.Count < 6000; i++)
            {
                var w = _inkWalk[i];
                if (except != null && except(w)) continue;
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null && !IsOurs(ch)) _inkWalk.Add(ch); }
                if (!(w is TextWidget) && !(w is RichTextWidget)) continue;
                int g;
                if (_seen.TryGetValue(w, out g) && g == _gen) continue;
                _seen[w] = _gen;
                var bw = (BrushWidget)w;
                var game = GameBrush(bw);
                if (game == null || !AnyLight(game)) continue;
                var b = Own(bw);
                if (b != null && InkLight(b, Ink624.Text) > 0) n++;
            }
            _inkWalk.Clear();
            return n;
        }

        // ------------------------------------------------------------ 299 recenzja: PlatePass - jasny napis na klikalnej skorze stylu B

        private sealed class PlateRec { public Widget Rect, Scope; public BrushWidget Host; }
        private readonly List<PlateRec> _plates = new List<PlateRec>();
        private readonly List<Widget> _plWalk = new List<Widget>();
        private readonly List<Widget> _plSub = new List<Widget>();

        /// <summary>Rodzaj obrazka: 1 - klikalna skora B (jasny napis), 2 - inny nasz obrazek (pergamin, mosiadz z grawerem - napis zostaje ciemny), 0 - nie nasz.
        /// Po nazwie sprite'a ScreenSkinAssets624 ("arm624_" + klucz, wycinki z przyrostkiem) - bez wczytywania obrazkow.</summary>
        private static int PlateKind(Sprite s)
        {
            string n = s != null ? s.Name : null;
            if (n == null || !n.StartsWith("arm624_", StringComparison.Ordinal)) return 0;
            if (n.StartsWith("arm624_btn_parch_", StringComparison.Ordinal) || n.StartsWith("arm624_tab_normal", StringComparison.Ordinal)
                || n.StartsWith("arm624_tab_hover", StringComparison.Ordinal) || n.StartsWith("arm624_sort_bar", StringComparison.Ordinal)
                || n.StartsWith("arm624_port/btn_side", StringComparison.Ordinal) || n.StartsWith("arm624_postac/name_btn", StringComparison.Ordinal)
                || n.StartsWith("arm624_btn_b_cancel", StringComparison.Ordinal)) return 1;   // 299r3: Cancel B - bordowa skora (jasny napis); btn_b_main - mosiadz (ciemny)
            return 2;
        }

        private static int StyleKind(Brush b, string style)
        {
            if (b == null) return 0;
            var st = style != null ? b.GetStyle(style) : null;
            if (st != null) foreach (var l in st.GetLayers()) { int k = l != null ? PlateKind(l.Sprite) : 0; if (k != 0) return k; }
            var d = b.DefaultStyle;
            if (d != null && !ReferenceEquals(d, st)) foreach (var l in d.GetLayers()) { int k = l != null ? PlateKind(l.Sprite) : 0; if (k != 0) return k; }
            foreach (var l in b.Layers) { int k = l != null ? PlateKind(l.Sprite) : 0; if (k != 0) return k; }
            return 0;
        }

        private static bool AnyPlate(Brush b)
        {
            if (b == null) return false;
            foreach (var l in b.Layers) if (l != null && PlateKind(l.Sprite) == 1) return true;
            foreach (var st in b.Styles) { if (st == null) continue; foreach (var l in st.GetLayers()) if (l != null && PlateKind(l.Sprite) == 1) return true; }
            return false;
        }

        /// <summary>Ciemny atrament ekranu -&gt; odpowiednik jasny na skorze (alfa zostaje); jasne kolory bez zmian.</summary>
        private static Color PlateCol(Color c, string style)
        {
            if (Ink624.Lum(c) > 0.6f) return c;
            Color to;
            if (style == "Disabled" || c == Ink624.Faded) to = Ink624.PlateFaded;
            else if (c == Ink624.Rubric || (c.Red > c.Green * 1.5f && c.Red > c.Blue * 1.5f && c.Red > 0.2f)) to = Ink624.PlateRubric;
            else if (c == Ink624.Green || (c.Green > c.Red * 1.2f && c.Green > c.Blue * 1.2f && c.Green > 0.2f)) to = Ink624.PlateGreen;
            else to = style == "Hovered" ? Ink624.PlateHover : Ink624.Plate;
            return new Color(to.Red, to.Green, to.Blue, c.Alpha);
        }

        private static bool Inside(Widget w, Widget rect)
        {
            float cx = Geom624.PosX(w) + Geom624.SizeX(w) * 0.5f, cy = Geom624.PosY(w) + Geom624.SizeY(w) * 0.5f;
            float x = Geom624.PosX(rect), y = Geom624.PosY(rect), sx = Geom624.SizeX(rect), sy = Geom624.SizeY(rect);
            return sx > 1f && sy > 1f && cx >= x && cx <= x + sx && cy >= y && cy <= y + sy;
        }

        /// <summary>Styl B (6): napisy i ikony w atramencie na klikalnej skorze (btn_parch_*, tab_normal/hover, sort_bar, port/btn_side,
        /// postac/name_btn*) dostaja jasne kolory "plate*" manifestu - we WLASNYCH klonach pedzli (Own/PutCol, z zapisem: zmiana stylu i Off
        /// przywracaja gre). Wola Sweep PO ekranie (nadpisuje Ink/InkPass ekranu w tym samym przegladzie). Tabliczka z pedzla (przycisk) - napisy
        /// w jej poddrzewie, stan po stanie (stan z tab_selected = pergamin - zostaje ciemny); nasze tlo (InsertBg sort_bar) - napisy rodzica,
        /// ktorych srodek lezy w tle. Zwraca liczbe zmienionych napisow.</summary>
        internal int PlatePass()
        {
            if (Root == null || A == null || A.Style != StylB299.Style) return 0;
            _plates.Clear();
            _plWalk.Clear();
            _plWalk.Add(Root);
            for (int i = 0; i < _plWalk.Count && _plWalk.Count < 8000; i++)
            {
                var w = _plWalk[i];
                for (int k = 0; k < w.ChildCount; k++)
                {
                    var ch = w.GetChild(k);
                    if (ch == null) continue;
                    if (IsOurs(ch))
                    {
                        int kind = PlateKind(ch.Sprite);
                        if (kind == 0 && ch.ChildCount > 0) kind = PlateKind(ch.GetChild(0).Sprite);
                        if (kind == 1 && Geom624.Ok) _plates.Add(new PlateRec { Rect = ch, Scope = w });
                        continue;
                    }
                    _plWalk.Add(ch);
                }
                var bw = w as BrushWidget;
                if (bw != null && !(w is TextWidget) && !(w is RichTextWidget) && AnyPlate(bw.Brush)) _plates.Add(new PlateRec { Rect = w, Scope = w, Host = bw });
            }
            _plWalk.Clear();
            int n = 0;
            foreach (var p in _plates)
            {
                _plSub.Clear();
                _plSub.Add(p.Scope);
                for (int i = 0; i < _plSub.Count && _plSub.Count < 400; i++)
                {
                    var w = _plSub[i];
                    for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null && !IsOurs(ch)) _plSub.Add(ch); }
                    if (ReferenceEquals(w, p.Host) || ReferenceEquals(w, p.Scope) && p.Host == null) continue;
                    if (p.Host == null && !Inside(w, p.Rect)) continue;
                    if (w is TextWidget || w is RichTextWidget)
                    {
                        var cur = ((BrushWidget)w).Brush;
                        if (cur == null || !NeedsPlate(cur, p.Host)) continue;
                        var b = Own((BrushWidget)w);
                        if (b == null) continue;
                        bool changed = false;
                        foreach (var st in b.Styles)
                        {
                            if (st == null) continue;
                            if (p.Host != null && StyleKind(p.Host.Brush, st.Name) != 1) continue;
                            var to = PlateCol(st.FontColor, st.Name);
                            if (st.FontColor != to) { st.FontColor = to; changed = true; }
                        }
                        if (changed) n++;
                    }
                    else if (w.Color == Ink624.Text || w.Color == Ink624.Desc) PutCol(w, Ink624.Plate);   // strzalki/ikony atramentem (kolor widzetu)
                    else
                    {
                        var ib = w as BrushWidget;
                        if (ib == null || ib.Brush == null || !InkLayers(ib.Brush)) continue;
                        var b = Own(ib);
                        if (b == null) continue;
                        foreach (var l in b.Layers) if (l != null && (l.Color == Ink624.Text || l.Color == Ink624.Desc)) l.Color = Ink624.Plate;
                        foreach (var st in b.Styles) { if (st == null) continue; foreach (var l in st.GetLayers()) if (l != null && (l.Color == Ink624.Text || l.Color == Ink624.Desc)) l.Color = Ink624.Plate; }
                    }
                }
            }
            _plSub.Clear();
            _plates.Clear();
            return n;
        }

        /// <summary>299r1: styl B - napisy lezace na ciemnej skorze ekranu (pas u gory: LEADER, Clan Tier, liczby paska renomy), ktore InkPass zrobil
        /// atramentem (ciemny na ciemnym - na zdjeciach niewidoczne), dostaja jasne kolory "plate*" manifestu we wlasnym klonie pedzla. skip - poddrzewa
        /// na jasnym tle (kartusz z nazwa, zakladki, przyciski z wlasna plyta). Tylko styl B; zwraca liczbe zmienionych napisow.</summary>
        internal int LeatherPass(Widget root, Func<Widget, bool> skip)
        {
            if (root == null || A == null || A.Style != StylB299.Style) return 0;
            int n = 0;
            _plSub.Clear();
            _plSub.Add(root);
            for (int i = 0; i < _plSub.Count && _plSub.Count < 2000; i++)
            {
                var w = _plSub[i];
                if (i > 0 && skip != null && skip(w)) continue;
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null && !IsOurs(ch)) _plSub.Add(ch); }
                if (!(w is TextWidget) && !(w is RichTextWidget)) continue;
                var cur = ((BrushWidget)w).Brush;
                if (cur == null || !NeedsPlate(cur, null)) continue;
                var b = Own((BrushWidget)w);
                if (b == null) continue;
                bool changed = false;
                foreach (var st in b.Styles)
                {
                    if (st == null) continue;
                    var to = PlateCol(st.FontColor, st.Name);
                    if (st.FontColor != to) { st.FontColor = to; changed = true; }
                }
                if (changed) n++;
            }
            _plSub.Clear();
            return n;
        }

        private static bool NeedsPlate(Brush b, BrushWidget host)
        {
            foreach (var st in b.Styles)
            {
                if (st == null || Ink624.Lum(st.FontColor) > 0.6f) continue;
                if (host == null || StyleKind(host.Brush, st.Name) == 1) return true;
            }
            return false;
        }

        private static bool InkLayers(Brush b)
        {
            foreach (var l in b.Layers) if (l != null && (l.Color == Ink624.Text || l.Color == Ink624.Desc)) return true;
            foreach (var st in b.Styles) { if (st == null) continue; foreach (var l in st.GetLayers()) if (l != null && (l.Color == Ink624.Text || l.Color == Ink624.Desc)) return true; }
            return false;
        }

        private static bool AnyLight(Brush b)
        {
            foreach (var st in b.Styles) if (st != null && Ink624.Lum(st.FontColor) > 0.6f) return true;
            return false;
        }

        /// <summary>Widzet przegladany w tym przegladzie juz byl (dla wlasnych petli ekranu) - true i oznaczenie.</summary>
        internal bool SeenNow(Widget w)
        {
            int g;
            if (_seen.TryGetValue(w, out g) && g == _gen) return true;
            _seen[w] = _gen;
            return false;
        }

        // ------------------------------------------------------------ RowWatcher: nowe wiersze list bez alokacji co klatke

        internal sealed class RowWatcher
        {
            internal string Key;
            internal Widget List;
            internal int N = -1;
            internal Action<Scr624Ctx, Widget, int> Style;
        }

        private readonly List<RowWatcher> _rows = new List<RowWatcher>();
        private readonly Dictionary<Widget, int> _rowSeen = new Dictionary<Widget, int>();

        /// <summary>Lista wierszy (dzieci list) pilnowana co klatke: zmiana liczby dzieci (sortowanie, filtr, przewijanie, transfer) - kazdy jeszcze nie
        /// stylowany wiersz przez style(c, wiersz, indeks) od razu (bez czekania 0,5 s). Przy przegladzie wszystkie wiersze jeszcze raz (gen).
        /// style - delegat trzymany w polu statycznym ekranu (bez alokacji co przeglad).</summary>
        internal RowWatcher Rows(string key, Widget list, Action<Scr624Ctx, Widget, int> style)
        {
            if (list == null || style == null) return null;
            RowWatcher r = null;
            for (int i = 0; i < _rows.Count; i++) if (_rows[i].Key == key) { r = _rows[i]; break; }
            if (r == null) { r = new RowWatcher { Key = key }; _rows.Add(r); }
            if (!ReferenceEquals(r.List, list)) { r.List = list; r.N = -1; }
            r.Style = style;
            StyleRows(r, true);
            return r;
        }

        private void StyleRows(RowWatcher r, bool all)
        {
            var l = r.List;
            int n = l.ChildCount;
            for (int i = 0; i < n; i++)
            {
                var row = l.GetChild(i);
                if (row == null || IsOurs(row)) continue;
                int g;
                if (!all && _rowSeen.TryGetValue(row, out g) && g == _gen) continue;
                _rowSeen[row] = _gen;
                try { r.Style(this, row, i); }
                catch (Exception e) { Stumble("wiersz " + r.Key, e); return; }
            }
            r.N = n;
        }

        // ------------------------------------------------------------ co klatke

        /// <summary>Co klatke: tla-rodzenstwo kopiuja uklad i alfe widzetu, listy wierszy - nowe wiersze od razu.</summary>
        internal void Frame()
        {
            foreach (var kv in _bgs)
            {
                var b = kv.Value;
                if (!b.Sibling || b.W == null || b.Target == null) continue;
                float a;
                if (!_bgAlpha.TryGetValue(kv.Key, out a)) a = 1f;
                CopyLayout(b.W, b.Target, b.W.Tag is float ? (float)b.W.Tag : 0f, a);
            }
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                if (r.List == null) continue;
                if (r.List.ChildCount != r.N) StyleRows(r, false);
            }
        }

        // ------------------------------------------------------------ porzadki i przywracanie

        private readonly List<Widget> _gone = new List<Widget>();
        private readonly List<string> _goneK = new List<string>();

        private void Prune()
        {
            PruneMap(_snaps); PruneMap(_swapped); PruneMap(_seen); PruneMap(_rowSeen);
            _goneK.Clear();
            foreach (var kv in _members) { var w = kv.Value.Target as Widget; if (w == null || !Alive(w)) _goneK.Add(kv.Key); }
            for (int i = 0; i < _goneK.Count; i++) _members.Remove(_goneK[i]);
            _goneK.Clear();
            foreach (var kv in _bgs) if (kv.Value.W == null || !Alive(kv.Value.W) || (kv.Value.Sibling && !Alive(kv.Value.Target))) _goneK.Add(kv.Key);
            for (int i = 0; i < _goneK.Count; i++) { Detach(_bgs[_goneK[i]].W); _bgs.Remove(_goneK[i]); _bgAlpha.Remove(_goneK[i]); }
            _goneK.Clear();
            for (int i = _rows.Count - 1; i >= 0; i--) if (_rows[i].List == null || !Alive(_rows[i].List)) _rows.RemoveAt(i);
        }

        private void PruneMap<TK, TV>(Dictionary<TK, TV> d) where TK : Widget
        {
            if (d.Count == 0) return;
            _gone.Clear();
            foreach (var k in d.Keys) if (!Alive(k)) _gone.Add(k);
            for (int i = 0; i < _gone.Count; i++) d.Remove((TK)_gone[i]);
            _gone.Clear();
        }

        /// <summary>Kazda zmiana z zapisu z powrotem (drzewo zywe), nasze widzety usuniete; drzewo zostaje (ponowny TAK naklada od nowa).</summary>
        internal void RestoreAll(string why)
        {
            int n = Records;
            // recenzja 624-baza: warstwa zywa wystarcza (znacznik mogl wypasc z drzewa przy przebudowie czesci ekranu, a zmienione widzety zostaly)
            bool alive = LayerLive();
            if (alive)
            {
                foreach (var kv in _snaps) { try { PutBack(kv.Key, kv.Value); } catch { } }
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
                foreach (var kv in _members)
                {
                    try { var m = kv.Value; if (Equals(Get(m.M, m.Target), m.Want)) Set(m.M, m.Target, m.Orig); } catch { }
                }
            }
            foreach (var kv in _bgs) Detach(kv.Value.W);
            _bgs.Clear(); _bgAlpha.Clear();
            _snaps.Clear(); _swapped.Clear(); _members.Clear(); _seen.Clear(); _rowSeen.Clear(); _watches.Clear();
            for (int i = 0; i < _rows.Count; i++) _rows[i].List = null;
            _rows.Clear();
            SkinApplied = false;
            _logged = false;
            _gen++;
            if (n > 0) Log.Info(ScreenSkin624.P + Name + ": wyglad gry (" + why + ") - przywrocone zapisy: " + n + (alive ? "" : " (drzewo juz zamkniete)") + ".");
            try { ScreenSkin624.CallForget(this); } catch (Exception e) { Stumble("Forget ekranu", e); }
        }
    }

    /// <summary>624: polozenie i rozmiar widzetu w pikselach ekranu (GlobalPosition, Size to System.Numerics.Vector2 - zestaw bez referencji w projekcie;
    /// raz skompilowane wyrazenia, bez pakowania co klatke - jak MapBarSkin623.SizeX).</summary>
    internal static class Geom624
    {
        private static Func<Widget, float> _px, _py, _sx, _sy;
        private static bool _tried;

        private static void Init()
        {
            _tried = true;
            try
            {
                _px = Make("GlobalPosition", "X"); _py = Make("GlobalPosition", "Y");
                _sx = Make("Size", "X"); _sy = Make("Size", "Y");
            }
            catch (Exception e) { _px = _py = _sx = _sy = null; Log.Info(ScreenSkin624.P + "GlobalPosition/Size bez wyrazenia (" + e.GetType().Name + ") - pomiar linii niedostepny (linia gry)."); }
        }

        private static Func<Widget, float> Make(string prop, string field)
        {
            var p = System.Linq.Expressions.Expression.Parameter(typeof(Widget), "w");
            var v = System.Linq.Expressions.Expression.Property(p, prop);
            var x = System.Linq.Expressions.Expression.PropertyOrField(v, field);
            return System.Linq.Expressions.Expression.Lambda<Func<Widget, float>>(x, p).Compile();
        }

        internal static bool Ok { get { if (!_tried) Init(); return _py != null; } }
        internal static float PosX(Widget w) { if (!_tried) Init(); return _px != null ? _px(w) : 0f; }
        internal static float PosY(Widget w) { if (!_tried) Init(); return _py != null ? _py(w) : 0f; }
        internal static float SizeX(Widget w) { if (!_tried) Init(); return _sx != null ? _sx(w) : 0f; }
        internal static float SizeY(Widget w) { if (!_tried) Init(); return _sy != null ? _sy(w) : 0f; }

        /// <summary>624z-baza: wysokosc STRONY UI w pikselach (ekran). PULAPKA (jak 623q): Size korzenia UIContext jest wiekszy od ekranu o skale
        /// (3840x2160, skala 2: korzen 7680x4320 px) - korzen ma SuggestedHeight = strona w pikselach wpisana jako jednostki. Wczesniej linia i ekrany
        /// liczyly z Size korzenia: linia 1186 j. zamiast ok. 106 j. przy ekranie 1080 j. (ekran postaci i encyklopedia poza gora, Cancel/Done pod paskiem).
        /// Zapas (korzen bez SuggestedHeight): Size razy odwrotnosc skali kontekstu.</summary>
        internal static float PageH(Widget root)
        {
            if (root == null) return 0f;
            float h = root.SuggestedHeight;
            if (h >= 100f) return h;
            return SizeY(root) * RootInv(root);
        }

        /// <summary>Szerokosc strony UI w pikselach (patrz PageH).</summary>
        internal static float PageW(Widget root)
        {
            if (root == null) return 0f;
            float w = root.SuggestedWidth;
            if (w >= 100f) return w;
            return SizeX(root) * RootInv(root);
        }

        private static float RootInv(Widget root)
        {
            var ctx = root.Context;
            return ctx != null && ctx.CustomInverseScale > 0f ? ctx.CustomInverseScale : 1f;
        }
    }

    // ================================================================ 299r4 (R3-64): JEDEN PAS AKCJI wszystkich ekranow 624

    /// <summary>
    /// 299r4 (kryt-r3 R3-64: "pas akcji w 4 wersjach" - Postac osobne Cancel/Done przy pasku mapy, Druzyna/Ekwipunek/Port zrosniety pas
    /// przyklejony do paneli, Zadania sam Done; Cancel plaski czerwony, Done plaski zolty, nieaktywny DONE 1,5:1): jeden komponent dla
    /// przyciskow zamkniecia KAZDEGO ekranu 624 (Standard.TripleDialogCloseButtons / Standard.DialogCloseButtons - Postac, Druzyna, Ekwipunek,
    /// Port, Zadania, Krolestwo, Rod, Encyklopedia; Kuznia ma wlasne przyciski gry), nakladany centralnie z ScreenSkin624.CloseButtonsB PO
    /// obsludze ekranu (ostatni zapis wygrywa - paczki ekranow nie rysuja wlasnych pasow):
    ///  - Cancel wtorny: ciemna skora, mosiezny rant 2 j. (postac/kit_cancel); Done glowny: czarne zelazo, mosiezny rant 3 j., napis #ead6a2
    ///    (postac/kit_done); nieaktywny Done - przygaszone zelazo (ciemniejsze niz aktywny - recenzja r4 pkt 5: jasne zloto wygladalo na
    ///    wazniejsze) z napisem #8a7656 (4,1:1, kontrola w tools/stylB/ekrany.py kit_images; #6b5a40 na zelazie mialby ok. 2,3:1); Reset - kuty medalion
    ///    (postac/kit_reset) z ikona gry; 160 | 16 | 290 | 16 | 50 j., napisy pismem B wersalikami (PismoFont);
    ///  - polozenie: Done ZAWSZE w tym samym miejscu ekranu - os pasa 48 j. nad dolem (dol przycisku 22 j. nad krawedzia), srodek pasa na srodku
    ///    wneki miedzy lewa nawigacja paska mapy i panelem liczb (jak makieta-postac); bez wneki (inny pasek, brak pomiaru) - srodek ekranu,
    ///    dol 16 j. nad linia paska. Bez Cancel / bez Reset pas sie nie przesuwa (Done w tym samym miejscu);
    ///  - margines w poziomie/pionie liczony z prostokata RODZICA (wyrownanie Center/Bottom), nie przyrostowo - inne zapisy w tym samym
    ///    przegladzie (Room ekranu) nie psuja wyniku; rodzic ListPanel (recenzja r4 pkt 1) - X przez PositionXOffset (BottomMenu animuje
    ///    tylko Y), Y przez MarginBottom z pomiaru (punkt staly, limit 200 j.); przycinajacy przodek, w ktorym pas by zniknal - tylko wyglad (log raz).
    ///    Encyklopedia gry nie ma Done/Cancel (tylko X w ramce) - pasa tam nie ma; Kuznia - przyciski gry bez DialogButtons, wyglad przez
    ///    KitSkinButtons (do wywolania z ScreenSkin624.Forge.cs, zespol rod-kuznia);
    ///  - panele ekranu (RoomTable) nachodzace w poziomie na pas koncza sie >= 24 j. nad nim (Room.cs ApplyRoomBase), kontrola w logu.
    /// Wszystko przez zapis (Put/PutMember/Own) - wylacznik MCM i styl inny niz B przywracaja gre. Brak grafiki kit_* - false (stary wyglad 299r3).
    /// </summary>
    internal static partial class ScreenSkin624
    {
        internal const float KitCancelW = 160f, KitDoneW = 290f, KitBtnH = 52f, KitResetD = 50f, KitGap = 16f, KitBoxH = 56f;
        internal const float KitBarW = KitCancelW + KitGap + KitDoneW + KitGap + KitResetD;   // 532 j.
        internal const float KitAxisUp = 48f;       // os pasa nad dolem ekranu
        internal const float KitPanelGap = 24f;     // panele ekranu nad pasem
        internal const float KitStatsW = 730f;      // panel liczb paska B od prawej krawedzi (jak postac B, BBarPanelW)
        private static readonly Color KitText = Color.ConvertStringToColor("#EAD6A2FF"), KitTextOff = Color.ConvertStringToColor("#8A7656FF"),
                                       KitCancelOff = Color.ConvertStringToColor("#8A7656FF"), KitIcon = Color.ConvertStringToColor("#E8C870FF");

        internal struct KitGeo { internal bool InBar; internal float L, R, CX, AxisY, Top, Bottom, W, H; }

        /// <summary>Grafika pasa w stylu B jest (postac/kit_done, kit_cancel) - pas nalezy do komponentu (Room bazy nie podnosi przyciskow).</summary>
        internal static bool KitOwns(Scr624Ctx c)
        {
            return c != null && c.Skin && c.A != null && c.A.Style == StylB299.Style && c.A.Get("postac/kit_done") != null && c.A.Get("postac/kit_cancel") != null;
        }

        /// <summary>Geometria pasa w j. ekranu: wneka paska mapy (lewa nawigacja .. panel liczb, pomiar MapBarSkin623.BarRects624; brak pomiaru -
        /// 624 .. W-708 jak postac B), srodek, os, gora i dol przyciskow. false - brak ukladu.</summary>
        internal static bool KitBarGeom(Scr624Ctx c, out KitGeo g)
        {
            g = default(KitGeo);
            if (c == null || c.Root == null || !Geom624.Ok) return false;
            float W = c.ScreenWU, H = c.ScreenHU;
            if (W < 800f || H < 500f) return false;
            float lt, rt, lr, rl, h;
            bool got = MapBarSkin623.BarRects624(out lt, out rt, out lr, out rl, out h);
            float k = c.K;
            float l = got && lr > 0f ? lr * k : 624f, r = got && rl > 0f ? rl * k : W - 708f;
            r = Math.Min(r, W - KitStatsW);
            l = Math.Max(l, 0f);
            g.W = W; g.H = H; g.L = l; g.R = r;
            g.InBar = r - l >= KitBarW + 2f * KitGap;
            if (g.InBar) { g.CX = (float)Math.Round((l + r) * 0.5f); g.AxisY = H - KitAxisUp; }
            else { g.CX = (float)Math.Round(W * 0.5f); g.AxisY = H - Math.Max(c.Line, GameLine) - 16f - KitBtnH * 0.5f; }
            g.Top = g.AxisY - KitBtnH * 0.5f;
            g.Bottom = g.AxisY + KitBtnH * 0.5f;
            return true;
        }

        private static readonly List<Widget> _kitAll = new List<Widget>();
        private static readonly HashSet<int> _kitLogged = new HashSet<int>();
        private const int KitLogListPanel = 1, KitLogClip = 2, KitLogBottom = 3, KitLogBar = 4, KitLogLpY = 5, KitLogPanel = 16;

        /// <summary>Log raz na ekran i rodzaj (recenzja r4 pkt 6: klucz liczbowy - napis skladany dopiero po sprawdzeniu, bez alokacji co przeglad).</summary>
        private static bool KitLogOnce(Scr624Ctx c, int code)
        {
            return _kitLogged.Add(((int)c.Screen << 12) | code);
        }

        private static void KitLog(Scr624Ctx c, string what)
        {
            Log.Info(P + "pas akcji 624 (" + c.Name + "): " + what + " (R3-64).");
        }

        /// <summary>299r4 recenzja pkt 1 (Kuznia R3-63 - przyciski gry bez DialogButtonsParentWidget): sam WYGLAD pasa (Done glowny zelazo,
        /// Cancel wtorny skora, Reset medalion, napisy pismem B) dla przyciskow podanych przez ekran; polozenie zostaje ekranowi. false - brak grafiki.</summary>
        internal static bool KitSkinButtons(Scr624Ctx c, ButtonWidget done, ButtonWidget cancel, ButtonWidget reset)
        {
            if (!KitOwns(c)) return false;
            var a = c.A;
            KitButton(c, done, a.Get("postac/kit_done"), a.Get("postac/kit_done_h"), a.Get("postac/kit_done_p"), a.Get("postac/kit_done_d"), KitDoneW, KitBtnH, KitTextOff);
            KitButton(c, cancel, a.Get("postac/kit_cancel"), a.Get("postac/kit_cancel_h"), a.Get("postac/kit_cancel_p"), a.Get("postac/kit_cancel_d"), KitCancelW, KitBtnH, KitCancelOff);
            var rn = a.Get("postac/kit_reset");
            if (reset != null && rn != null) KitButton(c, reset, rn, a.Get("postac/kit_reset_h"), a.Get("postac/kit_reset_p"), a.Get("postac/kit_reset_d") ?? rn, KitResetD, KitResetD, KitCancelOff);
            return true;
        }

        /// <summary>Wyglad i polozenie pasa akcji (patrz opis klasy). true - pas obsluzony (takze gdy polozenie czeka na uklad).</summary>
        internal static bool KitBar624(Scr624Ctx c, Widget close)
        {
            if (close == null || !KitOwns(c)) return false;
            var a = c.A;
            Sprite dn = a.Get("postac/kit_done"), cn = a.Get("postac/kit_cancel");
            Sprite dh = a.Get("postac/kit_done_h"), dp = a.Get("postac/kit_done_p"), dd = a.Get("postac/kit_done_d");
            Sprite ch = a.Get("postac/kit_cancel_h"), cp = a.Get("postac/kit_cancel_p"), cd = a.Get("postac/kit_cancel_d");
            Sprite rn = a.Get("postac/kit_reset"), rh = a.Get("postac/kit_reset_h"), rp = a.Get("postac/kit_reset_p"), rd = a.Get("postac/kit_reset_d");
            ButtonWidget done = null, cancel = null, reset = null;
            _kitAll.Clear();
            var all = c.All(close);
            for (int i = 0; i < all.Count; i++) _kitAll.Add(all[i]);
            for (int i = 0; i < _kitAll.Count; i++)
            {
                var bw = _kitAll[i] as ButtonWidget;
                if (bw == null) continue;
                string bn = Scr624Ctx.BaseName(c.GameBrush(bw)) ?? "";
                string id = bw.Id ?? "";
                bool isDone = bn.EndsWith("DoneButton", StringComparison.Ordinal) || bn.EndsWith("ConfirmButton", StringComparison.Ordinal) || id == "ConfirmButton" || id == "DoneButton";
                bool isCancel = !isDone && (bn.EndsWith("CancelButton", StringComparison.Ordinal) || id == "CancelButton");
                bool isReset = !isDone && !isCancel && (bn.IndexOf("Reset", StringComparison.Ordinal) >= 0 || id == "ResetButton");
                if (isDone && done == null) done = bw;
                else if (isCancel && cancel == null) cancel = bw;
                else if (isReset && reset == null) reset = bw;
            }
            _kitAll.Clear();
            if (done == null && cancel == null) return false;
            // dawne ozdoby: zrosniety pas gry (triple_button_frame), tlo kontenera, pieczec 299r2
            for (int i = 0; i < close.ChildCount; i++)
            {
                var chw = close.GetChild(i);
                if (chw == null || chw is BrushWidget || Scr624Ctx.IsOurs(chw)) continue;
                var spr = c.OrigSprite(chw);
                if (spr != null && ChShort(spr.Name) == "triple_button_frame") c.PutSpr(chw, null);
            }
            var cb = close as BrushWidget;
            if (cb != null) { var b0 = c.Own(cb); if (b0 != null) Scr624Ctx.HideLayers(b0); }
            for (int i = 0; i < 4; i++) c.RemoveBg("done_seal" + i);

            KitButton(c, done, dn, dh, dp, dd, KitDoneW, KitBtnH, KitTextOff);
            KitButton(c, cancel, cn, ch, cp, cd, KitCancelW, KitBtnH, KitCancelOff);
            if (reset != null && rn != null) KitButton(c, reset, rn, rh, rp, rd ?? rn, KitResetD, KitResetD, KitCancelOff);

            // uklad w kontenerze: Cancel | 16 | Done | 16 | Reset; Done zawsze 176 j. od lewej krawedzi pasa
            bool triple = Scr624Ctx.IsType(close.GetType(), "DialogButtonsParentWidget");
            if (triple)
            {
                c.Put(close, F624.SW, KitBarW);
                c.Put(close, F624.SH, KitBoxH);
                KitSlot(c, cancel, KitCancelW, KitBtnH, 0f);
                var dpar = done != null ? done.ParentWidget : null;
                if (dpar != null && !ReferenceEquals(dpar, close))
                {
                    KitSlot(c, dpar, KitDoneW, KitBtnH, KitCancelW + KitGap);
                    c.PutHA(done, HorizontalAlignment.Center); c.PutVA(done, VerticalAlignment.Center);
                    c.Put(done, F624.ML, 0f); c.Put(done, F624.MR, 0f); c.Put(done, F624.MT, 0f); c.Put(done, F624.MB, 0f);
                }
                else KitSlot(c, done, KitDoneW, KitBtnH, KitCancelW + KitGap);
                KitSlot(c, reset, KitResetD, KitResetD, KitBarW - KitResetD);
            }
            else if (close is ListPanel)
            {
                bool canVis = cancel != null && cancel.IsVisible;
                if (cancel != null) { c.Put(cancel, F624.ML, 0f); c.Put(cancel, F624.MR, 0f); c.PutVA(cancel, VerticalAlignment.Center); }
                if (done != null) { c.Put(done, F624.ML, canVis ? KitGap : 0f); c.Put(done, F624.MR, 0f); c.PutVA(done, VerticalAlignment.Center); }
                if (reset != null) { c.Put(reset, F624.ML, KitGap); c.Put(reset, F624.MR, 0f); c.PutVA(reset, VerticalAlignment.Center); }
            }
            KitPlace(c, close, done, cancel);
            return true;
        }

        private static void KitSlot(Scr624Ctx c, Widget w, float sw, float sh, float ml)
        {
            if (w == null) return;
            c.Put(w, F624.SW, sw); c.Put(w, F624.SH, sh);
            c.PutHA(w, HorizontalAlignment.Left); c.PutVA(w, VerticalAlignment.Center);
            c.Put(w, F624.ML, ml); c.Put(w, F624.MR, 0f); c.Put(w, F624.MT, 0f); c.Put(w, F624.MB, 0f);
            c.Put(w, F624.PX, 0f); c.Put(w, F624.PY, 0f);
        }

        /// <summary>Przycisk pasa: obrazek wedlug stanu (BarPlate - warstwa Default, inne ukryte), rozmiar staly, napis pismem B wersalikami
        /// (kolor #ead6a2, nieaktywny off), wysrodkowany (bez PositionYOffset gry 4/13 - ozdoba u gory sprite gry), ikona resetu w mosiadzu.</summary>
        private static void KitButton(Scr624Ctx c, ButtonWidget bw, Sprite n, Sprite h, Sprite p, Sprite d, float sw, float sh, Color off)
        {
            if (bw == null || n == null) return;
            c.Put(bw, F624.SW, sw); c.Put(bw, F624.SH, sh);
            var b = c.Own(bw);
            if (b != null) BarPlate(b, n, h, p, d ?? n);
            for (int k = 0; k < bw.ChildCount; k++)
            {
                var chw = bw.GetChild(k);
                if (chw == null || Scr624Ctx.IsOurs(chw)) continue;
                var tw = chw as TextWidget;
                if (tw == null)
                {
                    // ikona resetu gry (Widget ze Sprite icon_reset 41x36) - mniejsza, mosiezna, na srodku medalionu
                    if (!(chw is BrushWidget) && chw.Sprite != null && sw <= KitResetD + 0.5f)
                    {
                        c.Put(chw, F624.SW, 26f); c.Put(chw, F624.SH, 23f); c.Put(chw, F624.PY, 0f);
                        c.PutCol(chw, KitIcon);
                    }
                    continue;
                }
                var tb = c.Own(tw);
                if (tb == null) continue;
                Scr624Ctx.Ink(tb, KitText, 20);
                ChBSerif(tb);
                foreach (var st in tb.Styles)
                {
                    if (st == null) continue;
                    if (st.Name == "Disabled" && st.FontColor != off) st.FontColor = off;
                    st.TextGlowRadius = 0f; st.TextBlur = 0f; st.TextOutlineAmount = 0f;
                    st.TextShadowOffset = st.Name == "Disabled" ? 0f : 1f;
                }
                c.Put(tw, F624.PY, 0f); c.Put(tw, F624.MT, 0f); c.Put(tw, F624.MB, 0f);
                c.PutVA(tw, VerticalAlignment.Center);
                // wersaliki (makieta: CANCEL / DONE) - napis gry z zapisem; gra zmienila napis (np. Confirm/Buy w porcie) - nowe zrodlo
                string orig = c.OrigMember(tw, "Text") as string, cur = tw.Text ?? "";
                if (orig != null && cur != BUpper(orig)) { c.MemberOrig(tw, "Text", cur); orig = cur; }
                string up = BUpper(orig ?? cur);
                if (up.Length > 0) c.PutMember(tw, "Text", up);
            }
        }

        /// <summary>Polozenie pasa: Done (albo sam Cancel) na stalym miejscu ekranu (KitBarGeom); margines z prostokata rodzica, wyrownanie
        /// Center/Bottom. Po animacji wejscia (PositionYOffset BottomMenu liczony z pomiaru odjety).</summary>
        private static void KitPlace(Scr624Ctx c, Widget close, Widget done, Widget cancel)
        {
            KitGeo g;
            Widget anchor = done ?? cancel;
            if (anchor == null || !KitBarGeom(c, out g)) return;
            var par = close.ParentWidget;
            if (par == null) return;
            bool inList = par is ListPanel;
            float k = c.K;
            if (!c.IntroDone || Geom624.SizeX(par) < 1f || Geom624.SizeY(par) < 1f || Geom624.SizeX(close) < 1f || Geom624.SizeX(anchor) < 1f) return;
            float bl = g.CX - KitBarW * 0.5f;
            float wantAnchorX = ReferenceEquals(anchor, done) ? bl + KitCancelW + KitGap + KitDoneW * 0.5f : bl + KitCancelW * 0.5f;
            float closeCx = (Geom624.PosX(close) + Geom624.SizeX(close) * 0.5f) * k;
            float anchorCx = (Geom624.PosX(anchor) + Geom624.SizeX(anchor) * 0.5f) * k;
            float wantCx = wantAnchorX - (anchorCx - closeCx);
            float pl = Geom624.PosX(par) * k, pw = Geom624.SizeX(par) * k, pt = Geom624.PosY(par) * k, ph = Geom624.SizeY(par) * k;
            float chh = Geom624.SizeY(close) * k;
            float wantBottom = g.AxisY + chh * 0.5f;
            // przodek przycinajacy (ramka encyklopedii, okno) - pas poza nim by zniknal: tylko wyglad
            for (var w = par; w != null && !ReferenceEquals(w, c.Root); w = w.ParentWidget)
            {
                if (!w.ClipContents) continue;
                float wl = Geom624.PosX(w) * k, wt = Geom624.PosY(w) * k, wr = wl + Geom624.SizeX(w) * k, wb = wt + Geom624.SizeY(w) * k;
                if (wantCx - KitBarW * 0.5f < wl - 0.5f || wantCx + KitBarW * 0.5f > wr + 0.5f || wantBottom - chh < wt - 0.5f || wantBottom > wb + 0.5f)
                {
                    if (KitLogOnce(c, KitLogClip)) KitLog(c, "przodek " + (w.Id ?? w.GetType().Name) + " przycina - pas zostaje w miejscu gry");
                    return;
                }
            }
            if (inList)
            {
                // recenzja r4 pkt 1: rodzic ListPanel (uklad wyznacza lista) - X przesunieciem (z pomiaru: obecne przesuniecie + roznica srodkow),
                // Y marginesem dolnym z pomiaru (punkt staly: po zmianie dol = cel, margines stoi); limit +-200 j. od gry, gdy lista margines ignoruje
                if (KitLogOnce(c, KitLogListPanel)) KitLog(c, "rodzic pasa to ListPanel - polozenie przesunieciem X i marginesem z pomiaru");
                float curPx = close.PositionXOffset;
                float px = (float)Math.Round(curPx + (wantCx - closeCx));
                if (Math.Abs(px - curPx) > 0.5f) c.Put(close, F624.PX, px);
                if (Math.Abs(close.PositionYOffset) <= 0.5f)
                {
                    float curBot = (Geom624.PosY(close) + Geom624.SizeY(close)) * k;
                    float mb0 = c.Orig(close, F624.MB);
                    float mb = (float)Math.Round(close.MarginBottom + (curBot - wantBottom));
                    if (mb > mb0 + 200f || mb < mb0 - 200f)
                    {
                        if (KitLogOnce(c, KitLogLpY)) KitLog(c, "ListPanel nie przyjmuje marginesu dolnego - Y gry");
                    }
                    else if (Math.Abs(mb - close.MarginBottom) > 0.5f) c.Put(close, F624.MB, mb);
                }
                KitCheck(c, close, g);
                return;
            }
            c.PutHA(close, HorizontalAlignment.Center);
            c.PutVA(close, VerticalAlignment.Bottom);
            c.Put(close, F624.ML, (float)Math.Round(2f * (wantCx - (pl + pw * 0.5f))));
            c.Put(close, F624.MR, 0f);
            c.Put(close, F624.MB, (float)Math.Round(pt + ph - wantBottom));
            KitCheck(c, close, g);
        }

        /// <summary>Kontrola (log raz na ekran, Collisions dla zdjec): pas >= 16 j. nad dolem, w wnece paska, panele z RoomTable >= 24 j. nad nim.</summary>
        private static void KitCheck(Scr624Ctx c, Widget close, KitGeo g)
        {
            if (Math.Abs(close.PositionYOffset) > 0.5f) return;   // animacja wejscia (VisualDefinition BottomMenu) - pomiar po niej
            float k = c.K;
            float top = Geom624.PosY(close) * k, bot = top + Geom624.SizeY(close) * k, l = Geom624.PosX(close) * k, r = l + Geom624.SizeX(close) * k;
            if (bot > g.H - 16f + 0.5f && KitLogOnce(c, KitLogBottom)) { c.Collisions++; KitLog(c, "KOLIZJA 624: pas dol=" + bot.ToString("0") + " < 16 j. nad krawedzia " + g.H.ToString("0")); }
            if (g.InBar && (l < g.L - 0.5f || r > g.R + 0.5f) && KitLogOnce(c, KitLogBar)) { c.Collisions++; KitLog(c, "KOLIZJA 624: pas x " + l.ToString("0") + ".." + r.ToString("0") + " poza wneka " + g.L.ToString("0") + ".." + g.R.ToString("0")); }
            var t = RoomTable[(int)c.Screen];
            if (t == null) return;
            for (int i = 0; i < t.Length; i++)
            {
                string id = t[i].Id;
                bool parent = id[0] == '^';
                var w = c.FindById(c.Root, parent ? id.Substring(1) : id);
                if (w != null && parent) w = w.ParentWidget;
                if (w == null || !w.IsVisible || Geom624.SizeY(w) < 1f) continue;
                float wl = Geom624.PosX(w) * k, wr = wl + Geom624.SizeX(w) * k, wb = (Geom624.PosY(w) + Geom624.SizeY(w)) * k;
                if (wr <= l || wl >= r) continue;
                if (wb > top - KitPanelGap + 0.5f && KitLogOnce(c, KitLogPanel + i)) { c.Collisions++; KitLog(c, "KOLIZJA 624: panel " + id + " dol=" + wb.ToString("0") + " < 24 j. nad pasem (gora " + top.ToString("0") + ")"); }
            }
        }

        /// <summary>Dodatek do linii dla panelu z RoomTable (Room.cs): panel nachodzacy w poziomie na pas konczy sie 24 j. nad gora pasa -
        /// takze bez wneki paska (recenzja r4 pkt 3: inny styl paska, np. 9 "stara skora", albo brak pomiaru - pas na srodku ekranu nad linia).
        /// 0 - bez pasa komponentu albo bez ukladu panelu.</summary>
        internal static float KitPanelExtra(Scr624Ctx c, Widget panel)
        {
            KitGeo g;
            if (panel == null || !KitOwns(c) || !KitBarGeom(c, out g) || Geom624.SizeX(panel) < 1f) return 0f;
            float k = c.K;
            float wl = Geom624.PosX(panel) * k, wr = wl + Geom624.SizeX(panel) * k;
            float bl = g.CX - KitBarW * 0.5f, br = g.CX + KitBarW * 0.5f;
            if (wr <= bl || wl >= br) return 0f;
            return Math.Max(0f, g.H - (g.Top - KitPanelGap) - c.Line);
        }
    }
}
