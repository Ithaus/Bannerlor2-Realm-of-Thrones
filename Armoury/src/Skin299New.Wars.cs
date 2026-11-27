using System;
using System.Collections;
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
    /// <summary>
    /// 299r2-nowe (N3, kryt-r1): LISTA WOJEN FABULARNYCH ROT ("Edit Storyline Wars": ROT.Screens.StorylinePopupLayer - WARSTWA GLOBALNA
    /// "StorylinePopupLayer", prefab ROT-Core StorylineWarsPopup.xml). Znacznik: ListPanel Id MultiSelectionContentList (uklad od dolu do gory).
    ///   - tytul przeniesiony z dolu (kolizja z Done, takze w wygladzie gry) na gore okna (kolejnosc rodzenstwa), Done sam w pasie akcji 74 j.
    ///     u dolu (Search 84 j. nad dolem), lista do Search (margines 100 j. -> 10 j. - bez pustej skory pod lista);
    ///   - wiersze (Popup.SelectionElement.Tuple, 747 x 65 j.): zewnetrzny pedzel przezroczysty, przycisk wiersza - sw_row_* z Nowe299 (ciemna
    ///     skora B w ramie zelaza z mosiezna listwa; wojna wlaczona = wybrany: waska emaliowana listwa wojny z lewej; zamiast pelnej czerwieni ROT);
    ///   - pola portretu/herbu (tuple_portrait_slot - czarne puste kwadraty) -> sw_slot (wglebiona skora, mosiezna obwodka, tloczona tarcza;
    ///     portret i herb gry, gdy sa, rysuja sie na niej); ciemny gradient u dolu listy schowany.
    /// Okno jest modalne (gra pauzuje, MCM niedostepne) i drzewo ginie przy zamknieciu (ReleaseMovie) - warstwa globalna nie jest na ekranie, wiec
    /// zwykly test warstw ekranu nie dziala: przebieg bez niego (RunGlobal), a Scr624Ctx.GlobalTree - LayerLive = ten sam korzen warstwy globalnej
    /// (recenzja 299r2: wylaczenie stylu przy otwartym oknie przywraca wyglad gry od razu; po zamknieciu okna zapisy porzucane z drzewem). Rama i tlo okna, Search, Done, X -
    /// warstwa globalna GlobalSkin299.
    /// 299r3 (kryt-r2 R2-24): tlo okna (StdAssets\Popup\canvas - pikowana skora z nitami pod trescia) -> gladka skora B (bk_leather), tlo listy
    /// (scrollable_field_9) zdjete; pola herbow wezsze (86 -> 70 j., sw_slot70), w polu herb frakcji z gry (Kingdom/Clan o nazwie z wiersza,
    /// ImageIdentifierWidget z BannerImageTextureProvider) - tylko gdy gra nie ma portretu wodza; srodkowa kolumna 175 -> 206 j.: daty 13 j.
    /// w stalych kolumnach (Start Day 64 j., liczba 30 j., ikona 26 j., End Day 52 j., liczba 30 j.); nazwy frakcji 184 j. w 1 linii (pismo 20/17/15 j.
    /// wedlug dlugosci); Search - wglebiona skora B (sw_search, 3 czesci), 22 j. od bokow (16 j. od ramy), napis kosc.
    /// 299r4 (kryt-r3 R3-32): daty pismem 15 j. (13-14 px) w stalych kolumnach (srodek 195 j., nazwy 182 j.); nazwa frakcji w 1 linii z wielokropkiem -
    /// NASZ napis (TextWidget, 20/17 j.) na polu nazwy gry, napis gry przezroczysty (RichTextWidget gry trzyma czcionke w pamieci podrecznej pedzla -
    /// zmiana rozmiaru po pierwszym rysowaniu nie dzialala, nazwy wychodzily w 2 liniach); tekstu gry (powiazanego z VM) nie zmieniamy.
    /// Wybrany wiersz (wojna wlaczona) - sw_row_on (mosiezna obwodka i poswiata, bez szkarlatnej listwy). Tytul na kartuszu B (cartouche grafiki
    /// ekranow B: mosiadz z woskowymi pieczeciami) z ciemnym grawerem; rama okna B - ev_iron (czarne zelazo 12 j. z mosiezna listwa i kutymi rogami)
    /// zamiast frame_9 (naroza 623).
    /// </summary>
    internal sealed partial class Scr624Ctx
    {
        /// <summary>299r2-nowe: drzewo warstwy globalnej (RunGlobal) - LayerLive bez listy warstw ekranu.</summary>
        internal bool GlobalTree;
    }

    internal static partial class Skin299New
    {
        private const string WarsLayerName = "StorylinePopupLayer";
        private static readonly View _wars = new View("wojny fabularne ROT");
        private static readonly string[] SwTuple = { "Popup.SelectionElement.Tuple" };
        private static readonly string[] SwTitle = { "Popup.Title.Text" };
        private static readonly string[] SwSearch = { "SaveLoad.Search.Button" };
        private const string SwSlotSprite = "StdAssets\\Popup\\tuple_portrait_slot";
        private const string SwGradient = "StdAssets\\Popup\\scrollable_field_gradient";
        private const float SwMidW = 175f;         // srodkowa kolumna wiersza (daty, ikona, opis) - w grze
        private const float SwMidW3 = 195f;        // 299r4: daty 15 j. (bylo 191 j.)        // 299r3: srodkowa kolumna po zwezeniu pol herbow (recenzja: 206 j. dawalo wiersz 730 j. przy 715 j. miejsca)
        private const float SwSlotW = 70f;         // 299r3: pole herbu (gra 86 j.)
        private const float SwNameW = 182f;        // 299r4: nazwa frakcji (gra 180 j.; r3 184 j.) - 2 x 182 + 16 + 195 + 2 x 70 = 715 j. wiersza
        private const string SwCanvas = "StdAssets\\Popup\\canvas";
        // 299r4 (R3-32): Start Day, liczba, ikona pokoju, ikona wojny, End Day, liczba (pismo 15 j.; widoczna jedna ikona - suma 193 j.)
        private static readonly float[] SwDateW = { 56f, 31f, 26f, 26f, 48f, 32f };
        private const int SwDateFont = 15;
        // 299r5 (R4-17): kolumna 'od - do' - etykiety "Start Day:"/"End Day:" schowane, liczby 19 j. (ok. 14 px) po bokach ikony pokoju/wojny
        // (84 + 26 + 84 = 194 j. w kolumnie 195 j.; widoczna jedna ikona - druga IsVisible z VM)
        private const float SwNumW = 84f;
        private const int SwNumFont = 19;
        private static readonly Color SwNameInk = Color.ConvertStringToColor("#EAD6A2FF");
        private static object _swBannerFor;      // kampania, dla ktorej zapamietano herby (recenzja 299r3: pamiec czyszczona miedzy kampaniami)
        private static readonly Dictionary<string, string> _swBanner = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<Widget> _swWalk = new List<Widget>();
        private static FieldInfo _fGlobalLayers;
        private static bool _fGlobalTried;
        private static GauntletLayer _warsLayer;   // warstwa globalna ROT tworzona raz na sesje

        /// <summary>Warstwa Gauntlet warstwy globalnej o tej nazwie (ScreenManager._globalLayers). null - brak (bez ROT albo inna wersja gry).</summary>
        internal static GauntletLayer FindGlobalLayer(string name)
        {
            if (!_fGlobalTried)
            {
                _fGlobalTried = true;
                _fGlobalLayers = typeof(ScreenManager).GetField("_globalLayers", BindingFlags.Static | BindingFlags.NonPublic);
                if (_fGlobalLayers == null) Log.Info(P + "pole ScreenManager._globalLayers nie istnieje - lista wojen fabularnych ROT w wygladzie gry.");
            }
            if (_fGlobalLayers == null) return null;
            var list = _fGlobalLayers.GetValue(null) as IEnumerable;
            if (list == null) return null;
            foreach (var o in list)
            {
                var gl = o as GlobalLayer;
                var g = gl != null ? gl.Layer as GauntletLayer : null;
                if (g != null && string.Equals(g.Name, name, StringComparison.Ordinal)) return g;
            }
            return null;
        }

        private static GauntletLayer WarsLayer()
        {
            if (_warsLayer != null && _warsLayer.UIContext != null) return _warsLayer;
            _warsLayer = FindGlobalLayer(WarsLayerName);
            return _warsLayer;
        }

        /// <summary>Tani test co klatke: okno otwarte (korzen warstwy ma dzieci) albo zmiana drzewa od ostatniego przegladu.</summary>
        private static bool WarsFresh()
        {
            var l = _warsLayer;
            if (l == null || _wars.C.Dead) return false;
            var root = l.UIContext != null ? l.UIContext.Root : null;
            var first = root != null && root.ChildCount > 0 ? root.GetChild(0) : null;
            return !ReferenceEquals(root, _wars.SeenRoot) || !ReferenceEquals(first, _wars.Tag0);
        }

        private static void WarsTick(bool styleB)
        {
            var v = _wars;
            var c = v.C;
            if (c.Dead) return;
            var real = WarsLayer();
            var layer = styleB ? real : null;
            Widget mark = null;
            var root = layer != null && layer.UIContext != null ? layer.UIContext.Root : null;
            if (root != null && root.ChildCount > 0)
            {
                if (c.HasTree && c.Mark != null && ReferenceEquals(c.Layer, layer) && c.Alive(c.Mark)) mark = c.Mark;
                else
                {
                    Walk(root, _swWalk, 3000);
                    for (int i = 0; i < _swWalk.Count && mark == null; i++)
                        if (_swWalk[i] is ListPanel && string.Equals(_swWalk[i].Id, "MultiSelectionContentList", StringComparison.Ordinal)) mark = _swWalk[i];
                    _swWalk.Clear();
                }
            }
            if (mark != null && (B() == null || Art() == null)) mark = null;
            RunGlobal(v, layer, mark, _b, ApplyWars);
            Seen(v, real);
        }

        /// <summary>Jak Run, ale dla warstwy globalnej (nie ma jej na liscie warstw ekranu): nowe drzewo = inny znacznik albo znacznik poza korzeniem.
        /// Drop przy martwym drzewie tylko zapomina zapisy (drzewo ROT zwolnione przy zamknieciu okna).</summary>
        private static void RunGlobal(View v, GauntletLayer layer, Widget mark, ScreenSkinAssets624 a, Action<Scr624Ctx> apply)
        {
            var c = v.C;
            if (c.Dead) return;
            if (layer == null || mark == null)
            {
                if (c.HasTree || c.HasRecords) Drop(v, v.Name + " zamkniete");
                return;
            }
            if (!ReferenceEquals(c.Mark, mark) || !c.Alive(mark))
            {
                if (c.HasTree || c.HasRecords) Drop(v, v.Name + ": nowe drzewo");
                c.SetTree(null, layer, mark);
                v.Logged = false;
            }
            c.GlobalTree = true;   // przywracanie (RestoreAll) bez testu warstw ekranu - wystarczy zywy korzen warstwy globalnej
            c.A = a;
            c.BeginSweep();
            try { apply(c); }
            catch (Exception e) { c.Stumble(v.Name, e); }
            c.EndSweep();
            if (!v.Logged && c.Changes > 0)
            {
                v.Logged = true;
                Log.Info(P + v.Name + ": styl B nalozony - " + c.Summary() + ".");
            }
        }

        /// <summary>Pedzel Popup.SelectionElement.Tuple chowa warstwe Default w stylu Selected (IsHidden z warstwy pedzla; wybrany wiersz rysuje warstwa
        /// Selected, ktora PlateBrush chowa) - w naszym klonie warstwa Default widoczna we wszystkich stylach (obrazek stanu daje PlateBrush).</summary>
        private static void ShowDefaultLayer(Brush b)
        {
            var l = b.GetLayer("Default");
            if (l != null && l.IsHidden) l.IsHidden = false;
            foreach (var st in b.Styles)
            {
                var sl = st != null ? st.GetLayer("Default") : null;
                if (sl != null && sl.IsHidden) sl.IsHidden = false;
            }
        }

        private static void ApplyWars(Scr624Ctx c)
        {
            var list = c.Mark;
            var art = Art();
            if (list == null || art == null) return;
            Widget title = null, search = null, field = null;
            for (int i = 0; i < list.ChildCount; i++)
            {
                var ch = list.GetChild(i);
                var bw = ch as BrushWidget;
                if (bw != null && bw is RichTextWidget && title == null && NamedAny(c.GameBrush(bw), SwTitle)) title = ch;
                else if (bw != null && search == null && NamedAny(c.GameBrush(bw), SwSearch)) search = ch;
                else if (ch is ListPanel && field == null) field = ch;
            }
            // uklad od dolu do gory: ostatnie dziecko = na gorze okna
            if (title != null)
            {
                c.PutSibling(title, list.ChildCount - 1);
                c.Put(title, F624.MT, 14f);
                // 299r4 (R3-32): ciemny grawer na mosieznym kartuszu
                var tb = c.Own(title as BrushWidget);
                if (tb != null)
                {
                    Scr624Ctx.Ink(tb, Ink624.Text, 0);
                    foreach (var st in tb.Styles) { if (st == null) continue; st.TextGlowColor = Clear; st.TextOutlineAmount = 0f; st.TextShadowOffset = 0f; }
                }
            }
            else c.Miss("tytul listy wojen (Popup.Title.Text)");
            if (search != null)
            {
                c.Put(search, F624.MB, 84f);
                // 299r3: wglebiona skora B 16 j. od ramy (gra 10 j. od brzegu plotna = 4 j. od ramy)
                c.Put(search, F624.ML, 22f);
                c.Put(search, F624.MR, 22f);
                var sb = c.Own(search as BrushWidget);
                if (sb != null) Scr624Ctx.HideLayers(sb);
                OwnThree(_wars, search, "sw_search", "sw_search", 24f, 24f, 0);
                for (int i = 0; i < search.ChildCount; i++)
                {
                    var et = search.GetChild(i) as BrushWidget;
                    if (et == null || Scr624Ctx.IsOurs(et)) continue;
                    var eb = c.Own(et);
                    if (eb != null) { InkOnLeather(eb); FontAll(eb, 18); }
                }
            }
            if (field != null) { c.Put(field, F624.MB, 10f); c.PutSpr(field, null); }
            // 299r3: plotno okna bez pikowania i nitow pod trescia - gladka skora B
            var box = list.ParentWidget;
            var leather = art.Get("bk_leather");
            for (int i = 0; box != null && leather != null && i < box.ChildCount; i++)
            {
                var ch = box.GetChild(i);
                if (ch == null || ch is BrushWidget || Scr624Ctx.IsOurs(ch)) continue;
                var os = c.OrigSprite(ch);
                if (os != null && string.Equals(os.Name, SwCanvas, StringComparison.Ordinal)) c.PutSpr(ch, leather);
            }

            SwFrameAndTitle(c, box, list, title);

            if (field == null) { c.Miss("lista wojen (ListPanel)"); return; }
            Sprite rn = art.Get("sw_row_normal"), rh = art.Get("sw_row_hover"), rs = art.Get("sw_row_on") ?? art.Get("sw_row_selected"), slot = art.Get("sw_slot70") ?? art.Get("sw_slot");
            Walk(field, _swWalk, 4000);
            for (int i = 1; i < _swWalk.Count; i++)
            {
                var w = _swWalk[i];
                if (w == null || Scr624Ctx.IsOurs(w)) continue;   // 299r5: nasze napisy nazw (rodzenstwo napisu gry) pomijane
                var bw = w as BrushWidget;
                if (bw != null)
                {
                    // recenzja 299r2 (nit): opis wojny (@FlavorText, CoverChildren w kolumnie 175 j.) wylewal sie na nazwy frakcji - szerokosc kolumny,
                    // zawijanie, srodek
                    var par = bw.ParentWidget as ListPanel;
                    if (bw is RichTextWidget && par != null && par.WidthSizePolicy == SizePolicy.Fixed && Math.Abs(c.Orig(par, F624.SW) - SwMidW) < 1f)
                    {
                        c.Put(par, F624.SW, SwMidW3);
                        c.PutWP(bw, SizePolicy.Fixed);
                        c.Put(bw, F624.SW, SwMidW3);
                        var fb = c.Own(bw);
                        if (fb != null && fb.TextHorizontalAlignment != TextHorizontalAlignment.Center) fb.TextHorizontalAlignment = TextHorizontalAlignment.Center;
                        continue;
                    }
                    // 299r3: daty w stalych kolumnach 13 j. (ListPanel poziomy w srodkowej kolumnie)
                    var dl = bw.ParentWidget as ListPanel;
                    var mid = dl != null ? dl.ParentWidget as ListPanel : null;
                    if (bw is RichTextWidget && mid != null && Math.Abs(c.Orig(mid, F624.SW) - SwMidW) < 1f)
                    {
                        int k = dl.GetChildIndex(bw);
                        // 299r5 (R4-17): etykiety (0 "Start Day:", 4 "End Day:") schowane - kolumna 'od - do': liczba od (do prawej), ikona, liczba do
                        if (k == 0 || k == 4) { c.PutVis(bw, false); continue; }
                        if (k == 1 || k == 5) c.Put(bw, F624.SW, SwNumW);
                        else if (k >= 0 && k < SwDateW.Length) c.Put(bw, F624.SW, SwDateW[k]);
                        var db = c.Own(bw);
                        if (db != null)
                        {
                            FontAll(db, k == 1 || k == 5 ? SwNumFont : SwDateFont);
                            // 299r5 (recenzja): liczby przy ikonie - od do prawej, do do lewej
                            var al = k == 1 ? TextHorizontalAlignment.Right : k == 5 ? TextHorizontalAlignment.Left : db.TextHorizontalAlignment;
                            if (db.TextHorizontalAlignment != al) db.TextHorizontalAlignment = al;
                            // RichText trzyma stare pismo (_lastFontBrush) - bez odswiezenia FontAll nie dzialal (daty 9-10 px na zdjeciu r4)
                            RtFontRefresh((RichTextWidget)bw);
                        }
                        continue;
                    }
                    // 299r3: nazwa frakcji w 1 linii - szerokosc 184 j., pismo wedlug dlugosci
                    if (bw is RichTextWidget && par != null && Math.Abs(c.Orig(bw, F624.SW) - 180f) < 1f)
                    {
                        SwName(c, (RichTextWidget)bw);
                        continue;
                    }
                    if (rn == null || !NamedAny(c.GameBrush(bw), SwTuple)) continue;
                    var b = c.Own(bw);
                    if (b == null) continue;
                    if (bw is ButtonWidget)
                    {
                        PlateBrush(b, rn, rh ?? rn, rh ?? rn, rs ?? rn, rn);
                        Scr624Ctx.ZeroOffsets(b);
                        ShowDefaultLayer(b);
                    }
                    else Scr624Ctx.HideLayers(b);
                    continue;
                }
                var osn = c.OrigSprite(w);
                string sn = osn != null ? osn.Name : null;
                if (slot != null && string.Equals(sn, SwSlotSprite, StringComparison.Ordinal))
                {
                    c.PutSpr(w, slot);
                    c.Put(w, F624.SW, SwSlotW);
                    SwBanner(c, w);
                }
                else if (string.Equals(sn, SwGradient, StringComparison.Ordinal)) c.PutVis(w, false);
                else if (w is ListPanel && w.WidthSizePolicy == SizePolicy.Fixed && Math.Abs(c.Orig(w, F624.SW) - SwMidW) < 1f) c.Put(w, F624.SW, SwMidW3);
            }
            _swWalk.Clear();
        }

        // ------------------------------------------------------------ 299r4 (R3-32): nazwa w 1 linii, tytul na kartuszu, rama B

        /// <summary>299r5 (R4-17 - REGRESJA r4: nazwa rysowana dwa razy, takze z -off): napis gry przezroczysty klonem pedzla NIE znikal (RichTextWidget
        /// gry dalej rysowal nazwe pelnym kolorem), a nasz napis byl jego dzieckiem - dwa teksty w jednym prostokacie. Teraz: napis gry SCHOWANY
        /// (IsVisible=false z zapisem - wiersz ListPanel go pomija), na jego miejscu w wierszu NASZ TextWidget (rodzenstwo zaraz za napisem gry,
        /// 182 x 30 j., marginesy i wyrownanie napisu gry), 1 linia: pismo 22/19/17 j., potem wielokropek. Tekst czytany co przeglad z napisu gry
        /// (VM nietkniete). Zdjecie: DetachOwn widoku; Off/zamkniecie - napis gry wraca z zapisu.</summary>
        private static void SwName(Scr624Ctx c, RichTextWidget bw)
        {
            var row = bw.ParentWidget;
            var game = c.GameBrush(bw);
            if (row == null || game == null) return;
            string id = OurId + "sw_nm";
            int gi = row.GetChildIndex(bw);
            TextWidget t = gi + 1 < row.ChildCount ? row.GetChild(gi + 1) as TextWidget : null;
            if (t != null && t.Id != id) t = null;
            string full = SwPlain(bw.Text);
            int size;
            string shown = SwFit(full, out size);
            if (t == null)
            {
                t = new TextWidget(row.Context) { DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
                t.Id = id;
                var br = game.Clone();
                br.TextHorizontalAlignment = game.TextHorizontalAlignment;   // pedzel widzetu (Brush.TextHorizontalAlignment z prefabu: frakcja 2 do prawej)
                br.TextVerticalAlignment = TextVerticalAlignment.Center;
                foreach (var st in br.Styles)
                {
                    if (st == null) continue;
                    st.FontColor = SwNameInk;
                    st.TextGlowRadius = 0f; st.TextBlur = 0f; st.TextShadowOffset = 0f; st.TextOutlineAmount = 0f;
                    st.TextAlphaFactor = 1f;
                }
                t.Brush = br;
                t.WidthSizePolicy = SizePolicy.Fixed; t.HeightSizePolicy = SizePolicy.Fixed;
                t.SuggestedWidth = SwNameW; t.SuggestedHeight = 30f;
                t.VerticalAlignment = VerticalAlignment.Center;
                t.HorizontalAlignment = bw.HorizontalAlignment;
                t.MarginLeft = bw.MarginLeft; t.MarginRight = bw.MarginRight;
                row.AddChildAtIndex(t, gi + 1);
                _wars.Own.Add(t);
                c.Changes++;
            }
            var tb = t.ReadOnlyBrush;
            if (tb != null) foreach (var st in tb.Styles) if (st != null && st.FontSize != size) st.FontSize = size;
            Scr624Ctx.BSetText(t, shown);
            c.PutVis(bw, false);
        }

        /// <summary>Tekst bez znacznikow RichText (np. &lt;b&gt;) i bez spacji na koncach.</summary>
        private static string SwPlain(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new System.Text.StringBuilder(s.Length);
            bool tag = false;
            foreach (char ch in s)
            {
                if (ch == '<') { tag = true; continue; }
                if (ch == '>') { tag = false; continue; }
                if (!tag) sb.Append(ch);
            }
            return sb.ToString().Trim();
        }

        /// <summary>Nazwa w 1 linii 182 j. (pismo 20/17/15 j., potem wielokropek) - szczegoly w komentarzu ponizej; pomiar zdjecia 1080p: "House Baratheon" 20 j. =
        /// 162 px / 15 znakow.</summary>
        private static string SwFit(string s, out int size)
        {
            // popr. (recenzja pkt 4): szerokosc znaku 0,54 wysokosci (zmierzone: "House Baratheon" 20 j. = 162 px / 15 znakow; szacunek, nie pomiar
            // tekstu); kolejnosc: 20 j. -> 17 j. -> bez "House " 17 j. -> 15 j. (jak daty) -> wielokropek na granicy slowa przy 15 j., bez wiszacego
            // "of"/"the"/"and" na koncu ("House Baratheon of King's Landing" -> "Baratheon of King's..." zamiast "House Baratheon...")
            const float cw = 0.54f;
            // 299r5: 22 -> 19 -> bez "House " 19 -> 17 + wielokropek (nazwy nad datami 19 j.)
            float room = SwNameW - 8f;
            size = 22;
            if (s.Length * cw * 22f <= room) return s;
            size = 19;
            if (s.Length * cw * 19f <= room) return s;
            if (s.StartsWith("House ", StringComparison.OrdinalIgnoreCase)) s = s.Substring(6).TrimStart();
            if (s.Length * cw * 19f <= room) return s;
            size = 17;
            room = SwNameW - 2f;
            int max = (int)Math.Floor(room / (cw * 17f));
            if (s.Length <= max) return s;
            int cut = Math.Max(4, max - 3);
            string head = s.Substring(0, Math.Min(cut, s.Length));
            int sp = head.LastIndexOf(' ');
            if (sp >= cut / 2 && cut < s.Length && s[cut] != ' ') head = head.Substring(0, sp);   // nie urywac slowa w polowie
            head = head.TrimEnd(' ', ',', '-');
            foreach (var w in SwTail)
                if (head.EndsWith(w, StringComparison.OrdinalIgnoreCase) && head.Length > w.Length + 3) { head = head.Substring(0, head.Length - w.Length).TrimEnd(' ', ','); break; }
            return head + "...";
        }

        private static readonly string[] SwTail = { " of", " the", " and" };

        /// <summary>Tytul na kartuszu B (cartouche: 3 wycinki, 68 j.) pod lista (rodzenstwo listy w oknie 800 x 645 j. - lista ma uklad od dolu,
        /// wiec kartusz jako dziecko okna przed lista, nie w liscie) i rama okna B (ev_iron) w miejsce frame_9 z narozami 623.</summary>
        private static void SwFrameAndTitle(Scr624Ctx c, Widget box, Widget list, Widget title)
        {
            if (box == null || list == null) return;
            if (title != null)
            {
                string tx = SwPlain((title as RichTextWidget) != null ? ((RichTextWidget)title).Text : null);
                float w = Math.Max(360f, Math.Min(680f, tx.Length * 15f + 2f * (70f + 16f)));   // 299r5 (R4-18): tekst + 2 x (pieczec + 16 j.)
                var cart = c.InsertBg(box, "sw_title_cart", "cartouche", 0f, 0f, 0f, 0f, 1f, Math.Max(0, box.GetChildIndex(list)));
                if (cart != null)
                {
                    if (cart.WidthSizePolicy != SizePolicy.Fixed) cart.WidthSizePolicy = SizePolicy.Fixed;
                    if (cart.HeightSizePolicy != SizePolicy.Fixed) cart.HeightSizePolicy = SizePolicy.Fixed;
                    if (cart.SuggestedWidth != w) cart.SuggestedWidth = w;
                    if (cart.SuggestedHeight != 68f) cart.SuggestedHeight = 68f;
                    if (cart.HorizontalAlignment != HorizontalAlignment.Center) cart.HorizontalAlignment = HorizontalAlignment.Center;
                    if (cart.VerticalAlignment != VerticalAlignment.Top) cart.VerticalAlignment = VerticalAlignment.Top;
                    if (cart.MarginTop != SwTitleCartTop) cart.MarginTop = SwTitleCartTop;   // tytul: MarginTop 14 j., wysokosc min. 50 j. - srodek ok. 39 j.
                }
                else c.Miss("kartusz tytulu (cartouche grafiki ekranow B)");
            }
            // rama: frame_9 gry (ostatnie dziecko okna, Extend 18 j.) schowana, nasza ev_iron 14 j. poza oknem, na wierzchu
            Widget frame = null;
            for (int i = box.ChildCount - 1; i >= 0 && frame == null; i--)
            {
                var ch = box.GetChild(i);
                if (ch == null || ch is BrushWidget || Scr624Ctx.IsOurs(ch)) continue;
                var os = c.OrigSprite(ch);
                if (os != null && string.Equals(os.Name, "frame_9", StringComparison.Ordinal)) frame = ch;
            }
            if (frame == null) { c.Miss("rama okna wojen (frame_9)"); return; }
            c.PutVis(frame, false);
            // popr. (recenzja pkt 3): rama tuz za schowana frame_9 gry (jej miejsce w kolejnosci rysowania), nie na sam koniec okna - przycisk X jest
            // rodzenstwem okna (rysuje sie pozniej), a widzety dopiete na koniec przez inne skorki (warstwa globalna) zostaja nad rama bez przestawiania
            // co przeglad; przestawiamy tylko, gdy rama trafila PRZED frame_9 (np. po wstawieniu przez gre/inna skorke nowego dziecka)
            int at = box.GetChildIndex(frame) + 1;
            var fr = NineBg(_wars, box, "sw_frame", "ev_iron", 32f, -14f, -14f, -14f, -14f, at);
            if (fr != null && box.GetChildIndex(fr) < box.GetChildIndex(frame)) fr.SetSiblingIndex(box.GetChildIndex(frame) + 1);
        }

        private const float SwTitleCartTop = 5f;

        // ------------------------------------------------------------ 299r3: herb frakcji w polu wiersza

        private static readonly string[] SwPrefix = { "the kingdom of ", "kingdom of the ", "kingdom of ", "the ", "house " };

        /// <summary>Nazwa bez przedrostkow ("The", "House", "Kingdom of"...) i znakow innych niz litery - do porownania nazw z wiersza z nazwami gry.</summary>
        private static string SwKey(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            string t = name.Trim().ToLowerInvariant();
            for (int r = 0; r < 2; r++)
                foreach (var p in SwPrefix) if (t.StartsWith(p, StringComparison.Ordinal)) t = t.Substring(p.Length);
            var sb = new System.Text.StringBuilder(t.Length);
            foreach (char ch in t) if (char.IsLetter(ch)) sb.Append(ch);
            return sb.ToString();
        }

        /// <summary>Kod herbu frakcji o tej nazwie: krolestwo, potem rod (nazwy z wiersza ROT, np. "The North", "House Targaryen"). null - brak.
        /// Wynik (takze brak) zapamietany na sesje okna.</summary>
        private static string SwBannerCode(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var camp = TaleWorlds.CampaignSystem.Campaign.Current;
            if (!ReferenceEquals(camp, _swBannerFor)) { _swBanner.Clear(); _swBannerFor = camp; }
            if (camp == null) return null;
            string code;
            if (_swBanner.TryGetValue(name, out code)) return code;
            code = null;
            try
            {
                // recenzja 299r3 (pkt 4): najpierw nazwa dokladna, potem klucz bez przedrostkow ("The North" = "North", "House Stark" = "Stark");
                // krolestwo przed rodem
                string key = SwKey(name);
                for (int pass = 0; pass < 2 && code == null; pass++)
                {
                    if (pass == 1 && key.Length < 3) break;
                    foreach (var k in TaleWorlds.CampaignSystem.Kingdom.All)
                    {
                        if (k == null || k.Banner == null || k.Name == null) continue;
                        string kn = k.Name.ToString();
                        if (pass == 0 ? string.Equals(kn, name, StringComparison.OrdinalIgnoreCase) : SwKey(kn) == key) { code = k.Banner.BannerCode; break; }
                    }
                    if (code != null) break;
                    foreach (var cl in TaleWorlds.CampaignSystem.Clan.All)
                    {
                        if (cl == null || cl.Banner == null || cl.Name == null) continue;
                        string cn = cl.Name.ToString();
                        if (pass == 0 ? string.Equals(cn, name, StringComparison.OrdinalIgnoreCase) : SwKey(cn) == key) { code = cl.Banner.BannerCode; break; }
                    }
                }
            }
            catch (Exception e) { Log.Error("Skin299New.SwBannerCode", e); code = null; }
            _swBanner[name] = code;
            return code;
        }

        // ImageIdentifierWidget (TaleWorlds.MountAndBlade.GauntletUI.Widgets - bez referencji): typ i wlasnosci z odbicia, raz na sesje
        private static Type _iiType;
        private static System.Reflection.PropertyInfo _iiId, _iiArgs, _iiProv;
        private static bool _iiTried;

        private static bool IiReady()
        {
            if (_iiTried) return _iiType != null;
            _iiTried = true;
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    var t = asm.GetType("TaleWorlds.MountAndBlade.GauntletUI.Widgets.ImageIdentifierWidget", false);
                    if (t != null) { _iiType = t; break; }
                }
                if (_iiType != null)
                {
                    _iiId = _iiType.GetProperty("ImageId");
                    _iiArgs = _iiType.GetProperty("AdditionalArgs");
                    _iiProv = _iiType.GetProperty("TextureProviderName");
                    if (_iiId == null || _iiArgs == null || _iiProv == null) _iiType = null;
                }
            }
            catch (Exception e) { Log.Error("Skin299New.IiReady", e); _iiType = null; }
            if (_iiType == null) Log.Info(P + "typ ImageIdentifierWidget niedostepny - wojny fabularne bez herbow frakcji.");
            return _iiType != null;
        }

        private static string IiGet(Widget w)
        {
            if (!IiReady() || w == null || !_iiType.IsInstanceOfType(w)) return null;
            try { return _iiId.GetValue(w, null) as string; } catch { return null; }
        }

        private static Widget IiNew(UIContext ctx)
        {
            if (!IiReady()) return null;
            try { return Activator.CreateInstance(_iiType, ctx) as Widget; }
            catch (Exception e) { Log.Error("Skin299New.IiNew", e); _iiType = null; return null; }
        }

        /// <summary>Herb frakcji w polu wiersza (tarcza sw_slot70): nasz ImageIdentifierWidget 40 x 40 j. na srodku pola. Recenzja 299r3 (pkt 4): herb
        /// zawsze, gdy nazwa frakcji pasuje do krolestwa/rodu - portret wodza gry schowany (z zapisem, wraca po zamknieciu/Off); bez herbu - portret
        /// gry. Nazwa frakcji z wiersza: pole po lewej - nazwa 1, po prawej - nazwa 2.</summary>
        private static void SwBanner(Scr624Ctx c, Widget slot)
        {
            var row = slot.ParentWidget as ListPanel;
            if (row == null) return;
            int idx = row.GetChildIndex(slot);
            // 299r5: nazwa po stronie pola - pierwszy/ostatni napis gry (RichTextWidget) wiersza (nasze napisy nazw przesuwaja indeksy)
            RichTextWidget nameW = null;
            bool left = idx < row.ChildCount / 2;
            for (int i = 0; i < row.ChildCount; i++)
            {
                var r = row.GetChild(i) as RichTextWidget;
                if (r == null || Scr624Ctx.IsOurs(r)) continue;
                if (left) { nameW = r; break; }
                nameW = r;
            }
            string code = nameW != null ? SwBannerCode(nameW.Text) : null;
            Widget ours = null;
            string id = OurId + "sw_ban";
            for (int i = 0; i < slot.ChildCount; i++)
            {
                var ch = slot.GetChild(i);
                if (ch == null) continue;
                if (ch.Id == id) { ours = ch; continue; }
                if (ch.GetType().Name == "ImageIdentifierWidget") c.PutVis(ch, code == null);
            }
            if (code == null)
            {
                if (ours != null && ours.IsVisible) ours.IsVisible = false;
                return;
            }
            var iw = ours;
            if (iw == null)
            {
                iw = IiNew(slot.Context);
                if (iw == null) return;
                iw.Id = id; iw.DoNotAcceptEvents = true; iw.DoNotPassEventsToChildren = true;
                iw.WidthSizePolicy = SizePolicy.Fixed; iw.HeightSizePolicy = SizePolicy.Fixed; iw.SuggestedWidth = 40f; iw.SuggestedHeight = 40f;
                iw.HorizontalAlignment = HorizontalAlignment.Center; iw.VerticalAlignment = VerticalAlignment.Center;
                _iiProv.SetValue(iw, "BannerImageTextureProvider", null);
                _iiArgs.SetValue(iw, "", null);
                slot.AddChild(iw);
                _wars.Own.Add(iw);
            }
            if (!iw.IsVisible) iw.IsVisible = true;
            if (!string.Equals(IiGet(iw), code, StringComparison.Ordinal)) _iiId.SetValue(iw, code, null);
        }
    }
}
