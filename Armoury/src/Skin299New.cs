using System;
using System.Collections.Generic;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>
    /// 299r1-nowe - NOWE SKORKI STYLU B dla widokow, ktore dotad nie mialy zadnej (krytyka b299 kryt-a1 N1/N2, kryt-c1 N2):
    ///   (1) menu glowne ROT (InitialScreen ROT-Content): lewy pas z pikowanej skory B z szyna czarnego zelaza i mosiezna listwa (zamiast szaro-niebieskiej
    ///       tekstury z alfa 0,7), cien szyny na scenie, mosiezna kreska pod herbem; napisy opcji w kolorze kosci bez pomaranczowej poswiaty (ciemna
    ///       poswiata dla czytelnosci), najechanie - jasny mosiadz i mosiezne groty po bokach (zamiast zoltych znacznikow ROT). Herb (logo) bez zmian.
    ///       Skorka Skin299New.Menu.cs.
    ///   (2) okna Banner Kings na warstwie "BannerKingsMapView": nasze kopie Arm624Bk* (Demesne management, hierarchia tytulow, majatki, kultura) - rama
    ///       zelazo+mosiadz z kutymi narozami i pergamin B (arkusz "sheet" wspolnej grafiki ekranow stylu B - ta sama co ekrany 624), zakladki i przyciski
    ///       akcji w skorze z mosiezna obwodka z jasnym napisem, X 44 j. na narozu; okno startu kampanii BK - karty w skorze B z mosiezna obwodka
    ///       (wybrana: szersza obwodka i poswiata mosiadzu, bez pomaranczu). Skin299New.Bk.cs.
    ///   299r2-nowe (kryt-r1 N1/N3/N4/N9): (4) okno wydarzenia ROT (EventScreen) - arkusz B zamiast kamienia, tekst atramentem, okno bez obrazu
    ///       krotsze; (5) lista wojen fabularnych ROT (warstwa globalna) - tytul na gorze, wiersze w skorze B z listwa wojny, pola herbu;
    ///       (6) ksiega Living Economy (BEE_Ledger) - arkusz B, zakladki i Close w skorze, tabela atramentem; menu - logo w kartuszu, naroza,
    ///       separatory opcji, rycina w dolnej pustce.
    ///   299r3-nowe-skorki (kryt-r2 R2-21..R2-26): (7) okno rozmowy na mapie i w scenie (Skin299New.Conv.cs), (8) barter (Skin299New.Barter.cs);
    ///       okno wydarzenia ROT-Content (Standard.ROTPanel - prefab ROT-Core byl nadpisany, skorka r2 nie dzialala), wojny fabularne (herby frakcji,
    ///       daty, Search), ksiega Living Economy (kartusz, zakladka wybrana, naglowki, Close B), menu glowne (log startowy, listwa najechania).
    ///   (3) dziennik kampanii (ArmParchLog623, warstwa "ArmParchLog623"): arkusz B bez narozy, naglowek na skorzanej belce z jasnym napisem, kute
    ///       (mosiezne) ikony zwin/zamknij, zamkniety "Log" jako plakietka skory z mosiezna obwodka. Skin299New.Log.cs.
    /// DROGA jak ScreenSkin624: tylko zmiany w czasie dzialania na zywym drzewie widzetow z zapisem (Scr624Ctx: Sprite, Color, IsVisible, rozmiar,
    /// wlasne klony pedzli w BrushWidget._clonedBrush) + nasze widzety-tla bez myszy (Id "ArmScr624_..."). Prefaby, pedzle gry, Id i VM nietkniete.
    /// Klucz MCM NewSkins299 (domyslnie TAK; okna BK i dziennik dodatkowo tylko przy pasku mapy w stylu B). Off, zamkniecie widoku, wyjscie z gry -
    /// kazda zmiana z zapisu z powrotem, nasze widzety usuniete. 8 potkniec jednego widoku - ten widok w wygladzie gry do konca sesji (Scr624Ctx.Dead);
    /// 8 potkniec calosci - wszystko z powrotem i koniec do konca sesji.
    /// Wpiecie: SubModuleMain.Global299Tick (watek glowny, takze w menu glownym) i OnSubModuleUnloaded (Shutdown).
    /// </summary>
    internal static partial class Skin299New
    {
        internal const string P = "Nowe skorki B (299r1): ";
        internal const string OurId = Scr624Ctx.OurPrefix + "n299_";   // nasze widzety (All() bazy je pomija)

        // paleta B (projekt-291 pkt 2 i 5)
        internal static readonly Color Bone = Color.ConvertStringToColor("#EAD6A2FF");      // napis na skorze/zelazie
        internal static readonly Color BrassLight = Color.ConvertStringToColor("#F6E3A8FF"); // najechanie
        internal static readonly Color Brass = Color.ConvertStringToColor("#D9B464FF");
        internal static readonly Color BrassMid = Color.ConvertStringToColor("#A8833EFF");  // wcisniete, separatory
        internal static readonly Color Soot = Color.ConvertStringToColor("#120C06B0");      // ciemna poswiata napisow na skorze
        internal static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

        /// <summary>Stan jednego widoku: zapisy zmian (Scr624Ctx bazy 624) + pierwszy widzet korzenia warstwy (wykrycie nowego drzewa) + log raz.</summary>
        private sealed class View
        {
            internal readonly Scr624Ctx C = new Scr624Ctx(Scr624.None);
            internal readonly string Name;
            internal Widget Tag0, SeenRoot;
            internal bool Logged;
            internal readonly List<Widget> Own = new List<Widget>();   // nasze widzety spoza Scr624Ctx.InsertBg (cien, kreska, kartusz, belki 3-czesciowe)
            internal View(string name) { Name = name; }
        }

        private static readonly View _menu = new View("menu glowne");
        private static readonly View _bk = new View("okna Banner Kings");
        private static readonly View _log = new View("dziennik");
        // 299r2-nowe: okno wydarzenia ROT (Skin299New.Event.cs), wojny fabularne ROT (Skin299New.Wars.cs), ksiega Living Economy (Skin299New.Ledger.cs)

        private static Skin299NewAssets _art;      // Nowe299 (menu, karty)
        private static int _artFail;               // 0 - nie probowano, 1 - zle pliki, 2 - wczytane
        private static ScreenSkinAssets624 _b;     // wspolna grafika ekranow stylu B (arkusz, przyciski, zakladki)
        private static int _bFail;
        private static bool _dead, _mcmBroken, _lastOn = true;
        private static int _stumbles;
        private static float _acc = 1f;

        // ------------------------------------------------------------ klucz

        private static bool Key()
        {
            var s = Settings.Current;
            bool on = s == null || s.NewSkins299;
            if (!_mcmBroken)
            {
                try { McmKey(ref on); }
                catch (Exception e) { _mcmBroken = true; Log.Error("Skin299New.Key (MCM)", e); }
            }
            return on;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void McmKey(ref bool on)
        {
            var i = McmSettings.Instance;
            if (i != null) on = i.NewSkins299;
        }

        private static bool StyleB()
        {
            try { return StylB299.On; } catch { return false; }
        }

        internal static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 8) Log.Error("Skin299New." + where + " (potkniecie " + _stumbles + ")", e);
            if (_stumbles >= 8 && !_dead)
            {
                _dead = true;
                Log.Info(P + "8 potkniec - nowe skorki wycofane do konca sesji (wyglad gry).");
                DropAll("potkniecia");
                ReleaseArt();
            }
        }

        // ------------------------------------------------------------ klatka (SubModuleMain.Global299Tick)

        internal static void AppTick(float dt)
        {
            if (_dead) return;
            try
            {
                _acc += dt;
                // okno BK / dziennik: nowe drzewo widac co klatke (tani test warstw ekranu) - skorka od razu, bez blysku wygladu gry
                var top = ScreenManager.TopScreen;
                // recenzja 299r3 (pkt 2): dziennik gry z powrotem w ukladzie prefabu w PIERWSZEJ klatce po zejsciu menu glownego z wierzchu (nie w takcie
                // 0,5 s) - MapChatLog nie zdazy zapamietac przesunietych marginesow jako ukladu prefabu
                if (_chatMoved && !MenuOnTop(top)) ChatLogRestore();
                bool fresh = _lastOn && (Fresh(_bk, top, BkLayer) || Fresh(_log, top, LogLayer) || Fresh(_event, top, EventLayer)
                                         || Fresh(_ledger, top, LedgerLayer) || WarsFresh() || LedgerFresh()
                                         || Fresh(_conv, top, ConvLayer) || BarterFresh(top) || EvTextChanged());
                if (_log.C.HasTree && !_log.C.Dead) { _log.C.Frame(); if (_lastOn) LogFrame(); }   // 299r2: arkusz dziennika za panelem co klatke; 299r5: groty przyciskow
                // 299r3: rozmowa (tabliczka imienia, wiersze odpowiedzi - gra ustawia pedzel wiersza w pierwszej klatce) i listwa najechania menu co klatke
                if (_lastOn) { ConvFrame(); MenuFrame(); BarterFrame(); }
                if (_lastOn || _lgHintRow != null) LedgerFrame();   // 299r5 (R4-22): dymek skroconych komorek ksiegi BEE   // 299r4: BarterFrame - pigulka postepu, "Brak" pustych kolumn
                if (_acc < 0.5f && !fresh) return;
                _acc = 0f;
                bool on = Key();
                if (on != _lastOn) { Log.Info(P + (on ? "wlaczone." : "wylaczone - wyglad gry.")); _lastOn = on; }
                if (!on) { DropAll("Off"); return; }
                MenuTick(top);
                MenuChatLog(top);
                bool b = StyleB();
                BkTick(top, b);
                LogTick(top, b);
                EventTick(top, b);
                WarsTick(b);
                LedgerTick(top, b);
                ConvTick(top, b);
                BarterTick(top, b);
            }
            catch (Exception e) { Stumble("AppTick", e); }
        }

        /// <summary>Wyjscie z gry modulu: wszystko z zapisu z powrotem, tekstury zwolnione.</summary>
        internal static void Shutdown()
        {
            DropAll("wyjscie");
            ReleaseArt();
        }

        private static void DropAll(string why)
        {
            Drop(_menu, why);
            Drop(_bk, why);
            Drop(_log, why);
            Drop(_event, why);
            Drop(_wars, why);
            Drop(_ledger, why);
            Drop(_conv, why);
            Drop(_barter, why);
            ChatLogRestore();
        }

        private static void Drop(View v, string why)
        {
            try
            {
                DetachOwn(v);
                if (v.C.HasTree || v.C.HasRecords) v.C.Drop(why);
            }
            catch (Exception e) { Log.Error("Skin299New.Drop (" + why + ")", e); }
        }

        private static void DetachOwn(View v)
        {
            for (int i = 0; i < v.Own.Count; i++)
            {
                try { var w = v.Own[i]; if (w != null && w.ParentWidget != null) w.ParentWidget.RemoveChild(w); } catch { }
            }
            v.Own.Clear();
        }

        /// <summary>Nasza belka z trzech obrazkow Nowe299 (art_l, art_m, art_r - konce l i r j. nierozciagane, srodek rysowany ok. 1:1) jako dziecko
        /// parent na pozycji index, StretchToParent, bez myszy. Ten sam klucz - ten sam widzet. Zdjecie z widokiem (DetachOwn).</summary>
        private static Widget OwnThree(View v, Widget parent, string key, string art, float l, float r, int index)
        {
            if (parent == null) return null;
            string id = OurId + key;
            for (int i = 0; i < parent.ChildCount; i++)
            {
                var ch = parent.GetChild(i);
                if (ch != null && ch.Id == id) return ch;
            }
            var a = Art();
            if (a == null) return null;
            Sprite sl = a.Get(art + "_l"), sm = a.Get(art + "_m"), sr = a.Get(art + "_r");
            if (sl == null || sm == null || sr == null) return null;
            var box = Scr624Ctx.Slices3(parent.Context, new[] { sl, sm, sr }, l, r);
            box.Id = id;
            box.WidthSizePolicy = SizePolicy.StretchToParent;
            box.HeightSizePolicy = SizePolicy.StretchToParent;
            parent.AddChildAtIndex(box, Math.Max(0, Math.Min(index, parent.ChildCount)));
            v.Own.Add(box);
            return box;
        }

        private static void ReleaseArt()
        {
            try { if (_art != null) _art.Release(); } catch { }
            try { if (_b != null) _b.Release(); } catch { }
            _art = null; _b = null;
            _artFail = 0; _bFail = 0;
        }

        private static Skin299NewAssets Art()
        {
            if (_art != null || _artFail == 1) return _art;
            string why;
            _art = Skin299NewAssets.Load(out why);
            _artFail = _art != null ? 2 : 1;
            Log.Info(P + (_art != null ? "grafika wczytana - " + _art.Note + "." : "grafika NIE wczytana - " + why + "; menu i karty BK w wygladzie gry."));
            return _art;
        }

        private static ScreenSkinAssets624 B()
        {
            if (_b != null || _bFail == 1) return _b;
            string why;
            var a = ScreenSkinAssets624.Load(StylB299.Style, out why);
            if (a != null && a.Style != StylB299.Style) { a.Release(); a = null; why = "brak grafiki ekranow stylu B (" + why + ")"; }
            _b = a;
            _bFail = a != null ? 2 : 1;
            Log.Info(P + (a != null ? "grafika ekranow B wczytana - " + a.Note + "." : "grafika ekranow B NIE wczytana - " + why + "; okna BK i dziennik w wygladzie gry."));
            return _b;
        }

        // ------------------------------------------------------------ wspolne: drzewo widoku

        private delegate GauntletLayer LayerOf(ScreenBase top);

        /// <summary>Nowe drzewo warstwy (inny korzen albo inny pierwszy widzet korzenia niz przy ostatnim przegladzie) albo znacznik wypadl z drzewa -
        /// przeglad od razu (tani test co klatke: petla po warstwach ekranu). Brak warstwy przy zapamietanej - tez zmiana.</summary>
        private static bool Fresh(View v, ScreenBase top, LayerOf find)
        {
            var c = v.C;
            if (c.Dead || top == null) return false;
            var l = find(top);
            var root = l != null && l.UIContext != null ? l.UIContext.Root : null;
            var first = root != null && root.ChildCount > 0 ? root.GetChild(0) : null;
            if (!ReferenceEquals(root, v.SeenRoot) || !ReferenceEquals(first, v.Tag0)) return true;
            return c.HasTree && c.Mark != null && !c.Alive(c.Mark);
        }

        /// <summary>Stan warstwy po przegladzie (takze, gdy okna z nasza skorka nie bylo) - Fresh nie wola przegladu co klatke.</summary>
        private static void Seen(View v, GauntletLayer l)
        {
            var root = l != null && l.UIContext != null ? l.UIContext.Root : null;
            v.SeenRoot = root;
            v.Tag0 = root != null && root.ChildCount > 0 ? root.GetChild(0) : null;
        }

        internal static GauntletLayer FindLayer(ScreenBase top, string name)
        {
            if (top == null) return null;
            var ls = top.Layers;
            if (ls == null) return null;
            for (int i = 0; i < ls.Count; i++)
            {
                var g = ls[i] as GauntletLayer;
                if (g != null && string.Equals(g.Name, name, StringComparison.Ordinal)) return g;
            }
            return null;
        }

        /// <summary>Wspolny przebieg widoku: brak widoku albo klucz - zapisy z powrotem; nowy znacznik - stare drzewo porzucone; przeglad z zapisem.</summary>
        private static void Run(View v, ScreenBase owner, GauntletLayer layer, Widget mark, ScreenSkinAssets624 a, Action<Scr624Ctx> apply)
        {
            var c = v.C;
            string what = v.Name;
            if (c.Dead) return;
            if (layer == null || mark == null)
            {
                if (c.HasTree || c.HasRecords) Drop(v, what + " zamkniete");
                return;
            }
            if (!ReferenceEquals(c.Mark, mark) || !c.LayerLive())
            {
                if (c.HasTree || c.HasRecords) Drop(v, what + ": nowe drzewo");
                c.SetTree(owner, layer, mark);
                v.Logged = false;
            }
            c.A = a;
            c.BeginSweep();
            try { apply(c); }
            catch (Exception e) { c.Stumble(what, e); }
            c.EndSweep();
            if (!v.Logged && c.Changes > 0)
            {
                v.Logged = true;
                Log.Info(P + what + ": styl B nalozony - " + c.Summary() + ".");
            }
        }

        // ------------------------------------------------------------ wspolne: pedzle

        /// <summary>Pedzel (lub ktorykolwiek w lancuchu klonow) ma te nazwe - pedzle Arm624Bk.* to klony pedzli gry z nowa nazwa.</summary>
        internal static bool Named(Brush b, string name)
        {
            for (int i = 0; i < 12 && b != null; i++, b = b.ClonedFrom) if (string.Equals(b.Name, name, StringComparison.Ordinal)) return true;
            return false;
        }

        internal static bool NamedAny(Brush b, string[] names)
        {
            for (int i = 0; i < names.Length; i++) if (Named(b, names[i])) return true;
            return false;
        }

        /// <summary>Napis na skorze B: kosc (najechanie - jasny mosiadz, wcisniety - mosiadz sredni), bez obrysu i rozmycia, ciemna miekka poswiata
        /// zamiast kolorowej (czytelnosc na ciemnej skorze). Alfa stylu Disabled zostaje z gry.</summary>
        internal static void InkOnLeather(Brush b)
        {
            if (b == null) return;
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                Color c = Bone;
                if (st.Name == "Hovered") c = BrassLight;
                else if (st.Name == "Pressed") c = BrassMid;
                if (st.FontColor != c) st.FontColor = new Color(c.Red, c.Green, c.Blue, st.FontColor.Alpha > 0f ? st.FontColor.Alpha : 1f);
                st.TextGlowColor = Soot;
                st.TextOutlineAmount = 0f;
                st.TextBlur = 0f;
            }
        }

        /// <summary>Warstwa Default pedzla przycisku w stylu B: obrazek wedlug stanu, kolor bialy, pelna alfa i kolor (ROT przyciemnia i odbarwia),
        /// pozostale warstwy przezroczyste. Disabled - alfa 0,55.</summary>
        internal static void PlateBrush(Brush b, Sprite normal, Sprite hover, Sprite pressed, Sprite selected, Sprite disabled)
        {
            if (b == null || normal == null) return;
            var others = new List<string>();
            foreach (var l in b.Layers) if (l != null && l.Name != "Default") others.Add(l.Name);
            if (others.Count > 0) Scr624Ctx.HideLayers(b, others.ToArray());
            Scr624Ctx.StyleStates(b, "Default", normal, hover ?? normal, pressed ?? hover ?? normal, selected, disabled ?? normal);
            var dl = b.GetLayer("Default");
            if (dl != null) { dl.ColorFactor = 1f; dl.SaturationFactor = 0f; dl.AlphaFactor = 1f; dl.Color = Color.White; }
            foreach (var st in b.Styles)
            {
                var sl = st != null ? st.GetLayer("Default") : null;
                if (sl == null) continue;
                sl.ColorFactor = 1f;
                sl.SaturationFactor = 0f;
                sl.AlphaFactor = st.Name == "Disabled" ? 0.55f : 1f;
                sl.Color = Color.White;
            }
        }

        /// <summary>Drzewo od w (bez naszych widzetow) do listy - wlasna lista (nie zagniezdza All() z Scr624Ctx).</summary>
        internal static void Walk(Widget w, List<Widget> into, int max = 6000)
        {
            into.Clear();
            if (w == null) return;
            into.Add(w);
            for (int i = 0; i < into.Count && into.Count < max; i++)
            {
                var x = into[i];
                for (int k = 0; k < x.ChildCount; k++)
                {
                    var ch = x.GetChild(k);
                    if (ch != null && !Scr624Ctx.IsOurs(ch)) into.Add(ch);
                }
            }
        }

        internal static string SpriteName(Widget w)
        {
            var s = w != null ? w.Sprite : null;
            return s != null ? s.Name : null;
        }

        // ------------------------------------------------------------ 299r3: wspolne pomocnicze

        private static readonly string[] States5 = { "Hovered", "Pressed", "Selected", "Disabled" };

        /// <summary>Brakujace style stanow (Hovered/Pressed/Selected/Disabled) jako kopie Default w NASZYM klonie pedzla - stan widzetu bez stylu
        /// rysuje sie jak Default (299r3: zakladka wybrana ksiegi nie miala stylu Selected w Encyclopedia.FilterListButton - wygladala jak zwykla).</summary>
        internal static void EnsureStyles(Brush b)
        {
            if (b == null || b.DefaultStyle == null) return;
            foreach (var n in States5)
            {
                if (b.GetStyle(n) != null) continue;
                var st = new Style(b.Layers);
                st.DefaultStyle = b.DefaultStyle;
                st.FillFrom(b.DefaultStyle);
                st.Name = n;
                b.AddStyle(st);
            }
        }

        private static System.Reflection.FieldInfo _fRtLastBrush;
        private static System.Reflection.MethodInfo _mRtDirty;
        private static bool _rtTried;

        /// <summary>299r5: RichTextWidget trzyma czcionki i rozmiary stylow w pamieci (UpdateFontData: _lastFontBrush == ReadOnlyBrush - koniec) -
        /// zmiana rozmiaru/kroju w NASZYM klonie po Own nie trafiala do ukladu tekstu (napis mierzony starym pismem). Zapomnienie _lastFontBrush +
        /// SetMeasureAndLayoutDirty = pismo z pedzla od nastepnej klatki. Brak pol (inna wersja gry) - nic.</summary>
        internal static void RtFontRefresh(RichTextWidget w)
        {
            if (w == null) return;
            if (!_rtTried)
            {
                _rtTried = true;
                const System.Reflection.BindingFlags bf = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                _fRtLastBrush = typeof(RichTextWidget).GetField("_lastFontBrush", bf);
                _mRtDirty = typeof(Widget).GetMethod("SetMeasureAndLayoutDirty", bf, null, Type.EmptyTypes, null);
                if (_fRtLastBrush == null) Log.Info(P + "pole RichTextWidget._lastFontBrush niedostepne - rozmiar pisma napisow RichText dopiero przy zmianie pedzla.");
            }
            try
            {
                if (_fRtLastBrush != null && _fRtLastBrush.GetValue(w) != null) _fRtLastBrush.SetValue(w, null);
                if (_mRtDirty != null) _mRtDirty.Invoke(w, null);
            }
            catch { }
        }

        /// <summary>Rozmiar pisma we wszystkich stylach pedzla.</summary>
        internal static void FontAll(Brush b, int size)
        {
            if (b == null || size <= 0) return;
            foreach (var st in b.Styles) if (st != null && st.FontSize != size) st.FontSize = size;
        }

        /// <summary>Nasz panel z 9 wycinkow Nowe299 (art_tl.._br, rogi corner j.) jako dziecko parent na pozycji index, StretchToParent z marginesami
        /// (ujemne - wystaje), bez myszy. Ten sam klucz - ten sam widzet (marginesy odswiezane). Zdjecie z widokiem (DetachOwn).</summary>
        private static Widget NineBg(View v, Widget parent, string key, string art, float corner, float ml, float mt, float mr, float mb, int index = 0)
        {
            if (parent == null) return null;
            string id = OurId + key;
            Widget box = null;
            for (int i = 0; i < parent.ChildCount && box == null; i++)
            {
                var ch = parent.GetChild(i);
                if (ch != null && ch.Id == id) box = ch;
            }
            if (box == null)
            {
                var a = Art();
                if (a == null) return null;
                var parts = new[] { "tl", "t", "tr", "l", "c", "r", "bl", "b", "br" };
                var spr = new Sprite[9];
                for (int i = 0; i < 9; i++) { spr[i] = a.Get(art + "_" + parts[i]); if (spr[i] == null) return null; }
                box = Scr624Ctx.Slices9(parent.Context, spr, corner, corner, corner, corner);
                box.Id = id;
                box.WidthSizePolicy = SizePolicy.StretchToParent;
                box.HeightSizePolicy = SizePolicy.StretchToParent;
                parent.AddChildAtIndex(box, Math.Max(0, Math.Min(index, parent.ChildCount)));
                v.Own.Add(box);
            }
            if (box.MarginLeft != ml) box.MarginLeft = ml;
            if (box.MarginTop != mt) box.MarginTop = mt;
            if (box.MarginRight != mr) box.MarginRight = mr;
            if (box.MarginBottom != mb) box.MarginBottom = mb;
            return box;
        }

        /// <summary>Nasz obrazek Nowe299 (cala tekstura) jako dziecko parent, StretchToParent z marginesami, bez myszy; ten sam klucz - ten sam widzet.</summary>
        private static Widget OwnImg(View v, Widget parent, string key, Sprite s, float ml = 0f, float mt = 0f, float mr = 0f, float mb = 0f, int index = 0)
        {
            if (parent == null || s == null) return null;
            string id = OurId + key;
            Widget x = null;
            for (int i = 0; i < parent.ChildCount && x == null; i++)
            {
                var ch = parent.GetChild(i);
                if (ch != null && ch.Id == id) x = ch;
            }
            if (x == null)
            {
                x = new Widget(parent.Context)
                {
                    Id = id, Sprite = s, DoNotAcceptEvents = true, DoNotPassEventsToChildren = true,
                    WidthSizePolicy = SizePolicy.StretchToParent, HeightSizePolicy = SizePolicy.StretchToParent,
                };
                parent.AddChildAtIndex(x, Math.Max(0, Math.Min(index, parent.ChildCount)));
                v.Own.Add(x);
            }
            if (x.MarginLeft != ml) x.MarginLeft = ml;
            if (x.MarginTop != mt) x.MarginTop = mt;
            if (x.MarginRight != mr) x.MarginRight = mr;
            if (x.MarginBottom != mb) x.MarginBottom = mb;
            return x;
        }

        /// <summary>Pierwszy widzet o nazwie typu (typy gry bez referencji, np. ConversationItemImageWidget). null - brak.</summary>
        internal static Widget ChildOfType(Widget root, string typeName, List<Widget> buf, int max = 400)
        {
            Walk(root, buf, max);
            Widget r = null;
            for (int i = 0; i < buf.Count && r == null; i++) if (buf[i].GetType().Name == typeName) r = buf[i];
            buf.Clear();
            return r;
        }
    }
}

