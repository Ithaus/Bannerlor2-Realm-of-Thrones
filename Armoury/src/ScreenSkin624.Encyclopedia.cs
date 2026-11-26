using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>
    /// 624 - ekran: ENCYKLOPEDIA (plan 624 pkt 3.7). Warstwa "EncyclopediaBar" (SandBox EncyclopediaData) ma kilka filmow w jednym UIContext.Root:
    /// film paska (ROT EncyclopediaBar: czarne tlo #000000CC -&gt; ramka Encyclopedia.Frame 1500x960 wysrodkowana, naglowek 150 z tabliczka
    /// tabbar_popup/@PageName i PathBarTextWidget; obok ramki szukajka SearchButton, wyniki, Popup.CloseButton - wszystko liczone od SRODKA ekranu)
    /// i film strony (EncyclopediaHome / EncyclopediaItemList / podstrony: BrushWidget Encyclopedia.Page.SoundBrush -&gt; kontener Fixed, wysrodkowany,
    /// wysokosc z Encyclopedia.Canvas). Strona zmienia sie bez zmiany ramki (stary film zwolniony, nowy dolozony) - Tick wykrywa nowy film i prosi o przeglad.
    /// MIEJSCE NAD PASKIEM (Room, takze bez wygladu): ramka konczy sie na BottomLine624 - najpierw w gore (gora ramki najwyzej do 40 j.), reszta przez
    /// zmniejszenie wysokosci. Ta sama przesuniecie dla rodzenstwa ramki (szukajka, wyniki, zamkniecie zostaja w rogu naglowka) i dla kontenerow stron
    /// (te dodatkowo nizsze o tyle samo co ramka - tresc konczy sie w ramce). Tylko marginesy i SuggestedHeight z zapisem, wyrownanie bez zmian
    /// (srodek: MT += dy, MB -= dy przesuwa; SH -= dh, MB += dh skraca od dolu).
    /// WYGLAD (klucz ScreenSkin624 + ScreenSkin624Encyclopedia, pasek w stylu 1): ramka -&gt; pergamin "sheet" (warstwy pedzla ramki przezroczyste we
    /// wlasnym klonie), naglowek -&gt; pas arrasu top_arras, tabliczka tytulu -&gt; wstega band_title, pasek sciezki -&gt; sort_bar (linki zostaja w kolorze
    /// gry), szukajka -&gt; search_field + icon_lens, wyniki na tip_paper, wiersze wynikow (Encyclopedia.ListButton) - klon z row_hover. Jasne napisy
    /// pasa i stron -&gt; atrament (linki jasne -&gt; rubryka). RightSideList, StatsGrid, EnemiesGrid, InformationText i wstawki BK/Diplomacy/ROT/AIInfluence
    /// nietkniete poza kolorem pisma. Wyjatki atramentu (ciemne tlo): kafle strony glownej (EncyclopediaHomeList), lewa kolumna bohatera
    /// (character_creation_background_gradient z modelem). Lista (ItemsListPanel, setki/tysiace wierszy) - nie klon na wiersz, tylko dwa wspolne klony
    /// pedzli nazwy (InfoAvailableItemNameBrush / InfoUnvailableItemNameBrush wiersza - gra przypisuje je napisom co klatke) z zapisem.
    /// Gradient Encyclopedia.Scroll.Shadow (ciemny pas pod naglowkami list) - przezroczysty we wlasnym klonie.
    /// </summary>
    internal static partial class ScreenSkin624
    {
        private const float EncTop = 40f;          // najwyzsza gora ramki (jednostki od gory ekranu)
        private const float EncMaxShrink = 320f;   // najwiecej o tyle ramka moze byc nizsza niz w grze

        private static int _encN = -1;
        private static Widget _encLast;
        private static readonly List<Widget> _encPages = new List<Widget>();
        private static readonly List<Widget> _encWalk = new List<Widget>();
        private static readonly Action<Scr624Ctx, Widget, int> _encListRow = EncListRow;
        private static readonly Action<Scr624Ctx, Widget, int> _encSearchRow = EncSearchRow;

        static partial void ForgetEncyclopedia624(Scr624Ctx c)
        {
            _encN = -1;
            _encLast = null;
            _encPages.Clear();
            _encWalk.Clear();
        }

        /// <summary>Co klatke: nowy film strony (inna liczba filmow albo inny ostatni) - przeglad w nastepnej klatce.</summary>
        static partial void TickEncyclopedia624(Scr624Ctx c)
        {
            var r = c.Root;
            if (r == null) return;
            int n = r.ChildCount;
            var last = n > 0 ? r.GetChild(n - 1) : null;
            if (n != _encN || !ReferenceEquals(last, _encLast))
            {
                if (_encN >= 0) c.Resweep = true;
                _encN = n;
                _encLast = last;
            }
        }

        /// <summary>Drzewo to naprawde pasek encyklopedii (znacznik = pedzel Encyclopedia.Frame, ktory maja tez okna innych modow): w filmie ramki jest PathBarTextWidget.</summary>
        private static Widget EncBar(Scr624Ctx c)
        {
            var frame = c.Mark;
            var bar = frame != null ? frame.ParentWidget : null;
            if (bar == null) return null;
            if (c.FindById(bar, "PathBarTextWidget") == null) { c.Miss("PathBarTextWidget przy ramce Encyclopedia.Frame (to nie pasek encyklopedii)"); return null; }
            return bar;
        }

        /// <summary>Filmy stron: BrushWidget z pedzlem Encyclopedia.Page.SoundBrush do 4 poziomow pod korzeniem warstwy (poza filmem ramki).</summary>
        private static void EncFindPages(Scr624Ctx c, Widget bar)
        {
            _encPages.Clear();
            _encWalk.Clear();
            var root = c.Root;
            if (root == null) return;
            _encWalk.Add(root);
            int depthEnd = 1, depth = 0;
            for (int i = 0; i < _encWalk.Count && depth <= 4; i++)
            {
                if (i == depthEnd) { depth++; depthEnd = _encWalk.Count; if (depth > 4) break; }
                var w = _encWalk[i];
                if (ReferenceEquals(w, bar)) continue;
                var bw = w as BrushWidget;
                if (bw != null && Scr624Ctx.BaseName(c.GameBrush(bw)) == "Encyclopedia.Page.SoundBrush") { _encPages.Add(w); continue; }
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) _encWalk.Add(ch); }
            }
            _encWalk.Clear();
        }

        /// <summary>Przesuniecie w pionie o dy (ujemne - w gore) i skrocenie od dolu o dh (tylko Fixed), wedlug wyrownania; wartosci gry z zapisu.</summary>
        private static void EncShift(Scr624Ctx c, Widget w, float dy, float dh)
        {
            bool fixedH = w.HeightSizePolicy == SizePolicy.Fixed;
            if (!fixedH) dh = 0f;
            switch (w.VerticalAlignment)
            {
                case VerticalAlignment.Top:
                    c.Put(w, F624.MT, c.Orig(w, F624.MT) + dy);
                    if (fixedH) c.Put(w, F624.SH, c.Orig(w, F624.SH) - dh);
                    break;
                case VerticalAlignment.Bottom:
                    c.Put(w, F624.MB, c.Orig(w, F624.MB) - dy + dh);
                    break;
                default:
                    c.Put(w, F624.MT, c.Orig(w, F624.MT) + dy);
                    c.Put(w, F624.MB, c.Orig(w, F624.MB) - dy + dh);
                    if (fixedH) c.Put(w, F624.SH, c.Orig(w, F624.SH) - dh);
                    break;
            }
        }

        /// <summary>Ramka nad linia: gora najwyzej do 40 j., reszta przez nizsza ramke; to samo przesuniecie dla szukajki/zamkniecia i kontenerow stron.</summary>
        static partial void RoomEncyclopedia624(Scr624Ctx c)
        {
            var frame = c.Mark;
            var bar = EncBar(c);
            if (frame == null || bar == null || c.Root == null || c.Ctx == null || !Geom624.Ok || c.Line <= 0f) return;
            if (frame.VerticalAlignment != VerticalAlignment.Center || frame.HeightSizePolicy != SizePolicy.Fixed)
            {
                c.Miss("ramka Encyclopedia.Frame wysrodkowana o stalej wysokosci (inny uklad paska)");
                return;
            }
            float S = c.ScreenHU;   // 624z-baza: ekran w j. ze strony UI (Size korzenia * k = 2160 przy 1080 j. - ramka wypychana nad gore ekranu)
            if (S < 200f) return;   // jeszcze bez ukladu
            float h0 = c.Orig(frame, F624.SH), mt0 = c.Orig(frame, F624.MT), mb0 = c.Orig(frame, F624.MB);
            float top0 = mt0 + (S - mt0 - mb0 - h0) * 0.5f;
            float bot0 = S - top0 - h0;
            float need = c.Line - bot0, dy = 0f, dh = 0f;
            if (need > 0f)
            {
                float up = Math.Min(need, Math.Max(0f, top0 - EncTop));
                dy = -up;
                dh = Math.Min(need - up, EncMaxShrink);
            }
            EncShift(c, frame, dy, dh);
            c.WatchClear("ramka", frame);
            for (int i = 0; i < bar.ChildCount; i++)
            {
                var w = bar.GetChild(i);
                if (w == null || ReferenceEquals(w, frame) || Scr624Ctx.IsOurs(w) || w.GetType().Name.IndexOf("Targeter", StringComparison.Ordinal) >= 0) continue;
                EncShift(c, w, dy, 0f);   // szukajka, wyniki, suwak wynikow, zamkniecie - jada z naglowkiem ramki
            }
            EncFindPages(c, bar);
            for (int p = 0; p < _encPages.Count; p++)
            {
                var page = _encPages[p];
                for (int i = 0; i < page.ChildCount; i++)
                {
                    var w = page.GetChild(i);
                    if (w == null || Scr624Ctx.IsOurs(w) || w.HeightSizePolicy != SizePolicy.Fixed) continue;
                    EncShift(c, w, dy, dh);
                    c.WatchClear("strona", w);
                }
            }
        }

        static partial void ApplyEncyclopedia624(Scr624Ctx c)
        {
            var a = c.A;
            var frame = c.Mark as BrushWidget;
            var bar = EncBar(c);
            if (a == null || frame == null || bar == null) return;

            // ramka -> pergamin (pedzel ramki przezroczysty we wlasnym klonie; tlo pod naglowkiem i strona)
            var fb = c.Own(frame);
            if (fb != null) Scr624Ctx.HideLayers(fb);
            c.InsertBg(frame, "sheet", "sheet");

            // naglowek 150 -> pas arrasu (miedzy wezlami w rogach karty)
            var path = c.FindById(bar, "PathBarTextWidget");
            Widget head = path;
            while (head != null && !ReferenceEquals(head.ParentWidget, frame)) head = head.ParentWidget;
            if (head != null && !(head is ListPanel)) c.InsertBg(head, "arras", "top_arras", 48f, 12f, 48f, 0f);
            else c.Miss("naglowek ramki (rodzic PathBarTextWidget)");

            // tabliczka tytulu -> wstega (napis @PageName: srodek ok. 53 j. od gory tabliczki 150)
            var title = c.FindBySprite(bar, "StdAssets\\tabbar_popup");
            if (title != null && !(title is ListPanel))
            {
                c.PutSpr(title, null);
                c.InsertBg(title, "band", "band_title", 40f, 21f, 40f, 65f);
            }
            else c.Miss("tabliczka tytulu StdAssets\\tabbar_popup");

            // pasek sciezki -> pas pergaminu ze sznurem, pelna jasnosc (napis atramentem nizej, linki w kolorze gry)
            var nav = path != null ? path.ParentWidget : null;
            if (nav != null && !(nav is BrushWidget))
            {
                var sb = a.Get("sort_bar");
                if (sb != null) c.PutSpr(nav, sb);
                c.Put(nav, F624.Alpha, 1f);
                c.Put(nav, F624.ColF, 1f);
            }

            // szukajka -> pole z wcieciem i lupa
            var search = c.FindById(bar, "SearchButton") as BrushWidget;
            if (search != null)
            {
                var sbb = c.Own(search);
                if (sbb != null) Scr624Ctx.HideLayers(sbb);
                c.InsertBg(search, "search", "search_field", 34f, 25f, 26f, 25f);
                var icon = c.FindBySprite(search, "Encyclopedia\\icon_search");
                var lens = a.Get("icon_lens");
                if (icon != null && lens != null) c.PutSpr(icon, lens);
            }
            else c.Miss("SearchButton");
            var results = c.FindById(bar, "SearchResultListScrollablePanel");
            if (results != null && !(results is BrushWidget))
            {
                var tip = a.Get("tip_paper");
                if (tip != null) c.PutSpr(results, tip);
            }
            var resList = c.FindById(bar, "SearchResultList");
            if (resList != null) c.Rows("szukaj", resList, _encSearchRow);

            // napisy paska (tytul, sciezka, pole szukania, wyniki)
            EncInk(c, bar);

            // strony
            EncFindPages(c, bar);
            for (int p = 0; p < _encPages.Count; p++)
            {
                var page = _encPages[p];
                EncInk(c, page);
                var items = c.FindById(page, "ItemsListPanel");
                if (items != null) c.Rows("lista", items, _encListRow);
            }
        }

        /// <summary>Jasne pismo -&gt; atrament (style "Link*" -&gt; rubryka), gradient Scroll.Shadow przezroczysty; wyjatki na ciemnym tle i lista (wiersze osobno).</summary>
        private static void EncInk(Scr624Ctx c, Widget root)
        {
            _encWalk.Clear();
            _encWalk.Add(root);
            for (int i = 0; i < _encWalk.Count && _encWalk.Count < 6000; i++)
            {
                var w = _encWalk[i];
                string id = w.Id;
                if (id == "EncyclopediaHomeList" || id == "ItemsListPanel") continue;
                var bw = w as BrushWidget;
                if (bw == null)
                {
                    var spr = c.OrigSprite(w);
                    if (spr != null && spr.Name == "General\\CharacterCreation\\character_creation_background_gradient") { EncHeroTop(c, w); continue; }   // kolumna bohatera z modelem
                    // 624z: ciemny gradient dolu strony (strona jednostki: drzewo i zestaw "Set 1/1") - na pergaminie zbedny, atrament na nim nieczytelny
                    if (spr != null && spr.Name == "StdAssets\\scroll_hide") c.PutSpr(w, null);
                    // 624z: biale kropki listy wydarzen - atrament opisow
                    else if (spr != null && spr.Name == "Encyclopedia\\subpage_ball") c.PutCol(w, Ink624.Desc);
                }
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) _encWalk.Add(ch); }
                if (bw == null || c.SeenNow(w)) continue;
                if (EncStatIcon(c, bw)) continue;
                var game = c.GameBrush(bw);
                if (game == null) continue;
                string gn = Scr624Ctx.BaseName(game);
                if (gn == "Encyclopedia.Bookmark.Button") { EncBookmark(c, bw); continue; }
                if (w is TextWidget || w is RichTextWidget || w is EditableTextWidget)
                {
                    // 624y: "Set 1/1" strony jednostki stoi na modelu postaci (gradient scroll_hide schowany w 624z) - zostaje jasny jak w grze
                    if (gn == "Encyclopedia.EquipmentSet.Text") continue;
                    if (!PzNeeds(game, true)) continue;
                    if (EncOnSolidButton(c, w) && !EncPlate(c, (ButtonWidget)w.ParentWidget)) continue;
                    var b = c.Own(bw);
                    if (b != null)
                    {
                        PzInkBrush(b, game, true);
                        // 624x: ScrollingTextWidget (podpisy filtrow listy: Met Before, Female, kultury...) - jego OnBrushChanged nie wola bazy
                        // (BrushWidget.RegisterUpdateBrushes), renderer pisma zostawal przy pedzlu gry (#E1E1E1), gdy nasz klon przyszedl po pierwszym
                        // UpdateBrushes widzetu; odswiezenie tylko, gdy renderer ma inny pedzel niz widzet (jak nazwa rodu 624y-rod)
                        if (Scr624Ctx.IsType(w.GetType(), "ScrollingTextWidget")) ClanBrushRefresh(bw);
                    }
                }
                else if (Scr624Ctx.BaseName(game) == "Encyclopedia.Scroll.Shadow")
                {
                    var b = c.Own(bw);
                    if (b != null) Scr624Ctx.HideLayers(b);
                }
            }
            _encWalk.Clear();
        }

        /// <summary>624y: gora kolumny bohatera (gradient character_creation_background_gradient jest u gory przezroczysty - stoi tam pergamin arkusza):
        /// imie (Encyclopedia.SubPage.Title.Text) i podtytul (Info.Text #E1BE8F) atramentem - byly jasnozlote/bladopomaranczowe na pergaminie; gwiazdka
        /// ulubionych przyciemniona. Dol kolumny (Skills, wartosci na ciemnym gradiencie z modelem) zostaje jasny jak w grze.</summary>
        private static void EncHeroTop(Scr624Ctx c, Widget col)
        {
            for (int i = 0; i < col.ChildCount; i++)
            {
                var ch = col.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch) || !(ch is ListPanel) || ch.VerticalAlignment == VerticalAlignment.Bottom) continue;
                PzInk(c, ch, null, true);
            }
            EncBookmark(c, c.FindById(col, "BookmarkButton") as BrushWidget);
        }

        /// <summary>624y: gwiazdka ulubionych (Encyclopedia.Bookmark.Button: zarys i pelna gwiazda #FEC157) - zarys atramentem, pelna rubryka (na
        /// pergaminie zolta gwiazdka ledwo widoczna).</summary>
        private static void EncBookmark(Scr624Ctx c, BrushWidget w)
        {
            if (w == null) return;
            var b = c.Own(w);
            if (b == null) return;
            Scr624Ctx.LayerColor(b, "Default", Ink624.Desc);
            Scr624Ctx.LayerColor(b, "Selected", Ink624.Rubric);
        }

        /// <summary>Recenzja 624-encyclopedia: napis wprost w pelnym przycisku gry (pedzel ButtonBrush* albo obrazek General\Button\...) lezy na ciemnym
        /// kamieniu przycisku, nie na pergaminie - zostaje jasny (wstawki Diplomacy: ButtonBrush2 ROT szary + Kingdom.GeneralButtons.Text #FFFFFF).
        /// Napisy glebiej w przycisku (koszt poslanca obok przycisku) dalej atramentem.</summary>
        private static bool EncOnSolidButton(Scr624Ctx c, Widget text)
        {
            var p = text.ParentWidget as ButtonWidget;
            if (p == null) return false;
            var g = c.GameBrush(p);
            if (g == null) return false;
            string n = Scr624Ctx.BaseName(g);
            if (n != null && n.StartsWith("ButtonBrush", StringComparison.Ordinal)) return true;
            var l = g.GetLayer("Default");
            var spr = l != null ? l.Sprite : null;
            return spr != null && spr.Name != null && spr.Name.StartsWith("General\\Button\\", StringComparison.Ordinal);
        }

        /// <summary>624z: pelny przycisk gry na stronie (np. "Factions" pod herbem frakcji, przyciski Diplomacy) - tabliczka pergaminu (jak przyciski
        /// krolestwa), napis w nim atramentem. false - brak grafiki, przycisk zostaje jak w grze z jasnym napisem.</summary>
        private static bool EncPlate(Scr624Ctx c, ButtonWidget btn)
        {
            var a = c.A;
            if (a == null || btn == null) return false;
            var n = a.Get("btn_parch_normal");
            if (n == null) return false;
            var b = c.Own(btn);
            if (b == null) return false;
            KdPlate(b, n, a.Get("btn_parch_hover"), a.Get("btn_parch_pressed"), a.Get("btn_parch_hover"), a.Get("btn_parch_disabled"), null);
            return true;
        }

        private static bool EncAnyLight(Brush b)
        {
            foreach (var st in b.Styles) if (st != null && Ink624.Lum(st.FontColor) > 0.6f) return true;
            return false;
        }

        /// <summary>624z: wpis listy bez wiedzy gracza (EncyclopediaList.Item.InfoUnavailable.Name.Text: #E1E1E1, alfa pisma 0,6) - brunat z pelna
        /// alfa, bez obrysu. 624y: #5C4936 zamiast Ink624.Faded #76624C (zdjecie 623z4: litery ok. 95-99 jasnosci na tle 234 - slaby kontrast);
        /// dalej jasniejszy niz atrament wpisow znanych (#2B1D12), wiec roznica znany/nieznany zostaje.</summary>
        private static readonly Color EncFadedColDef = Color.ConvertStringToColor("#5C4936FF");
        private static Color EncFadedCol { get { return Ink624.Pal("enc_faded", EncFadedColDef); } }   // 299: z manifestu stylu ekranow

        private static void EncFaded(Brush b)
        {
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                var f = EncFadedCol;
                var nc = new Color(f.Red, f.Green, f.Blue, st.FontColor.Alpha);
                if (st.FontColor != nc) st.FontColor = nc;
                if (st.TextAlphaFactor < 1f) st.TextAlphaFactor = 1f;
            }
            PzStrip(b);
        }

        private static PropertyInfo _encAvail, _encUnavail;
        private static Type _encRowType;

        /// <summary>Wiersz listy (EncyclopediaListItemButtonWidget): pedzle nazwy, ktore gra przypisuje napisom co klatke, podmienione na wspolne klony z atramentem.</summary>
        private static void EncListRow(Scr624Ctx c, Widget row, int index)
        {
            var t = row.GetType();
            if (!ReferenceEquals(t, _encRowType))
            {
                if (!Scr624Ctx.IsType(t, "EncyclopediaListItemButtonWidget")) return;
                _encRowType = t;
                const BindingFlags F = BindingFlags.Instance | BindingFlags.Public;
                _encAvail = t.GetProperty("InfoAvailableItemNameBrush", F);
                _encUnavail = t.GetProperty("InfoUnvailableItemNameBrush", F);
                if (_encAvail == null || _encUnavail == null) c.Miss("EncyclopediaListItemButtonWidget.Info*ItemNameBrush");
            }
            EncRowBrush(c, row, _encAvail);
            EncRowBrush(c, row, _encUnavail);
            EncRowTexts(c, row);
        }

        private static PropertyInfo _encNameTw, _encValueTw, _encIsAvail;
        private static Type _encTextsType;

        /// <summary>624x: gra przypisuje pedzel nazwy napisom wiersza JEDEN raz (EncyclopediaListItemButtonWidget: AddLateUpdateAction w konstruktorze -
        /// akcja jednorazowa w pierwszym LateUpdate po utworzeniu wiersza), wiec podmiana Info*ItemNameBrush po tej klatce nic nie zmieniala (lista biala
        /// #E1E1E1 na pergaminie, at-623z5). Nasz klon wprost w napisie nazwy i porownania (setter Brush: ScrollingTextWidget odswieza renderer przez
        /// getter pedzla), z zapisem - wylaczenie przywraca pedzel gry.</summary>
        private static void EncRowTexts(Scr624Ctx c, Widget row)
        {
            var t = row.GetType();
            if (!ReferenceEquals(t, _encTextsType))
            {
                _encTextsType = t;
                const BindingFlags F = BindingFlags.Instance | BindingFlags.Public;
                _encNameTw = t.GetProperty("ListItemNameTextWidget", F);
                _encValueTw = t.GetProperty("ListComparedValueTextWidget", F);
                _encIsAvail = t.GetProperty("IsInfoAvailable", F);
                if (_encNameTw == null || _encIsAvail == null) c.Miss("EncyclopediaListItemButtonWidget.ListItemNameTextWidget/IsInfoAvailable");
            }
            if (_encNameTw == null || _encIsAvail == null) return;
            object av = _encIsAvail.GetValue(row, null);
            var pi = av is bool && (bool)av ? _encAvail : _encUnavail;
            var want = pi != null ? pi.GetValue(row, null) as Brush : null;
            if (want == null || !c.Ours(want)) return;
            // recenzja 624x: zapis z pedzlem GRY wiersza (Info*ItemNameBrush sprzed podmiany), nie z tym, co napis ma teraz - przed jednorazowa akcja
            // gry napis ma DefaultBrush, po niej (gdy nasz klon wiersza byl juz w polu) nasz klon; wylaczenie wygladu oddaje pedzel gry w obu
            var game = c.OrigMember(row, pi.Name) as Brush;
            if (game == null) return;
            EncRowText(c, _encNameTw.GetValue(row, null) as BrushWidget, want, game);
            if (_encValueTw != null) EncRowText(c, _encValueTw.GetValue(row, null) as BrushWidget, want, game);
        }

        private static void EncRowText(Scr624Ctx c, BrushWidget tw, Brush want, Brush game)
        {
            if (tw == null) return;
            c.PutMember(tw, "Brush", want, game);   // przypisany juz nasz - bez zmiany (Get Brush = _originalBrush)
        }

        /// <summary>624x: ikony statystyk osady (EncyclopediaSettlementPageStats: IconBrushWidget w LeftSideProperties/RightSideProperties, IconID = Wall,
        /// Garrison, Militia, Food, Prosperity, Loyalty, Security, Shipyard). Pedzli Encyclopedia.Settlement.Description.Type.BaseBrush/.Brush w grze NIE MA:
        /// ROT-Content/GUI/Brushes/Encyclopedia.xml (69 pedzli, bez nich) zastepuje plik SandBox o tej samej sciezce (ResourceDepot.CollectResources -
        /// klucz to sciezka wzgledna, pozniejszy modul nadpisuje), wiec widzet ma pedzel domyslny, IconBrush.GetLayer(IconID) = null i UpdateIcon gry
        /// zeruje obrazek - ikon nie ma takze w wygladzie gry (624y kolorowal pedzel po nazwie, ktora nigdy nie pasowala). Obrazki jak w SandBox
        /// (ui_group1; Shipyard ui_naval_common) w naszym klonie, atrament opisow. Brak obrazka w SpriteData - widzet zostaje jak w grze.</summary>
        private static readonly Dictionary<string, string> EncStatSprites = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Wall", "SPGeneral\\MapOverlay\\Settlement\\icon_wall_big" },
            { "Shipyard", "Map\\Shipyard" },
            { "Garrison", "General\\Icons\\Garrison" },
            { "Militia", "General\\Icons\\Militia" },
            { "Food", "General\\Icons\\Food" },
            { "Prosperity", "General\\Icons\\Prosperity" },
            { "Loyalty", "SPGeneral\\MapOverlay\\Settlement\\icon_loyalty" },
            { "Security", "SPGeneral\\MapOverlay\\Settlement\\icon_security" },
        };

        private static Type _encIconType;
        private static PropertyInfo _encIconId;

        /// <summary>true - widzet to ikona statystyki osady (obsluzona albo zostawiona jak w grze).</summary>
        private static bool EncStatIcon(Scr624Ctx c, BrushWidget w)
        {
            var item = w.ParentWidget;
            var list = item != null ? item.ParentWidget : null;
            if (list == null || (list.Id != "LeftSideProperties" && list.Id != "RightSideProperties")) return false;
            var t = w.GetType();
            if (!Scr624Ctx.IsType(t, "IconBrushWidget")) return false;
            if (!ReferenceEquals(t, _encIconType))
            {
                _encIconType = t;
                _encIconId = t.GetProperty("IconID", BindingFlags.Instance | BindingFlags.Public);
                if (_encIconId == null) c.Miss("IconBrushWidget.IconID");
            }
            string id = _encIconId != null ? _encIconId.GetValue(w, null) as string : null;
            string sn;
            if (id == null || !EncStatSprites.TryGetValue(id, out sn)) return true;
            Sprite s = null;
            try { s = UIResourceManager.SpriteData != null ? UIResourceManager.SpriteData.GetSprite(sn) : null; } catch { s = null; }
            if (s == null) return true;
            var b = c.Own(w);
            if (b == null) return true;
            Scr624Ctx.LayerSprite(b, "Default", s);
            Scr624Ctx.LayerColor(b, "Default", Ink624.Desc);
            return true;
        }

        private static void EncRowBrush(Scr624Ctx c, Widget row, PropertyInfo pi)
        {
            if (pi == null || pi.PropertyType != typeof(Brush)) return;
            var cur = pi.GetValue(row, null) as Brush;
            if (cur == null || c.Ours(cur) || !EncAnyLight(cur)) return;
            var mine = c.CloneOf(cur);
            if (ReferenceEquals(pi, _encUnavail)) EncFaded(mine);   // 624z: wpis bez wiedzy (alfa pisma 0,6) - wyblakly brunat, pelna alfa
            else PzInkBrush(mine, cur, true);
            c.PutMember(row, pi.Name, mine);
        }

        /// <summary>Wiersz wynikow szukania (Encyclopedia.ListButton): najechany - cieply wiersz pergaminu zamiast poswiaty gry.</summary>
        private static void EncSearchRow(Scr624Ctx c, Widget row, int index)
        {
            var bw = row as BrushWidget;
            if (bw == null || Scr624Ctx.BaseName(c.GameBrush(bw)) != "Encyclopedia.ListButton") return;
            // recenzja 624-encyclopedia: napis wyniku atramentem od razu (RowWatcher co klatke), nie dopiero w przegladzie co 0,5 s - wyniki
            // pojawiaja sie przy pisaniu, bez tego pol sekundy jasnego pisma na papierze dymku
            for (int k = 0; k < row.ChildCount; k++)
            {
                var t = row.GetChild(k) as BrushWidget;
                if (t == null || !(t is TextWidget || t is RichTextWidget)) continue;
                var g = c.GameBrush(t);
                if (g == null || !PzNeeds(g, true)) continue;
                var tb = c.Own(t);
                if (tb != null) PzInkBrush(tb, g, true);
            }
            var hover = c.A != null ? c.A.Get("row_hover") : null;
            if (hover == null) return;
            var b = c.Own(bw);
            if (b == null) return;
            Scr624Ctx.LayerSprite(b, "Default", hover, true);
            var st = b.GetStyle("Hovered");
            var l = st != null ? st.GetLayer("Default") : null;
            if (l != null && l.AlphaFactor < 0.9f) l.AlphaFactor = 0.9f;
        }
    }
}
