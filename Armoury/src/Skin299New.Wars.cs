using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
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
        private const float SwMidW = 175f;         // srodkowa kolumna wiersza (daty, ikona, opis)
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
            }
            else c.Miss("tytul listy wojen (Popup.Title.Text)");
            if (search != null) c.Put(search, F624.MB, 84f);
            if (field != null) c.Put(field, F624.MB, 10f);

            if (field == null) { c.Miss("lista wojen (ListPanel)"); return; }
            Sprite rn = art.Get("sw_row_normal"), rh = art.Get("sw_row_hover"), rs = art.Get("sw_row_selected"), slot = art.Get("sw_slot");
            Walk(field, _swWalk, 4000);
            for (int i = 1; i < _swWalk.Count; i++)
            {
                var w = _swWalk[i];
                var bw = w as BrushWidget;
                if (bw != null)
                {
                    // recenzja 299r2 (nit): opis wojny (@FlavorText, CoverChildren w kolumnie 175 j.) wylewal sie na nazwy frakcji - szerokosc kolumny,
                    // zawijanie, srodek
                    var par = bw.ParentWidget as ListPanel;
                    if (bw is RichTextWidget && par != null && par.WidthSizePolicy == SizePolicy.Fixed && Math.Abs(par.SuggestedWidth - SwMidW) < 1f)
                    {
                        c.PutWP(bw, SizePolicy.Fixed);
                        c.Put(bw, F624.SW, SwMidW);
                        var fb = c.Own(bw);
                        if (fb != null && fb.TextHorizontalAlignment != TextHorizontalAlignment.Center) fb.TextHorizontalAlignment = TextHorizontalAlignment.Center;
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
                string sn = SpriteName(w);
                if (slot != null && string.Equals(sn, SwSlotSprite, StringComparison.Ordinal)) c.PutSpr(w, slot);
                else if (string.Equals(sn, SwGradient, StringComparison.Ordinal)) c.PutVis(w, false);
            }
            _swWalk.Clear();
        }
    }
}
