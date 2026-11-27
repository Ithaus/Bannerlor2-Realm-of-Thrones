using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.GauntletUI.Layout;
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
            _encTxt.Clear();
            _encCtx = null;
            _encLit.Clear(); _encSps.Clear(); _encBlank.Clear(); _encL.Clear(); _encFootW = null; _encIniN = 0;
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
            _encDh = dh;   // 299r3 (R2-38): strona jednostki - kamera modelu o tyle nizej skrocona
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
            _encCtx = c;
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
            bool b6 = KdS(c, "rule") != null;   // 299r3: grafika B paczki krolestwa/encyklopedii (styl 6)
            if (nav != null && !(nav is BrushWidget))
            {
                var sb = a.Get("sort_bar");
                if (sb != null) c.PutSpr(nav, sb);
                c.Put(nav, F624.Alpha, 1f);
                c.Put(nav, F624.ColF, 1f);
                if (b6)
                {
                    // 299r3 (R2-38): pas okruszkow na pelna szerokosc naglowka (gra: CoverChildren, MinWidth 508 - pol pasa, linki niewidoczne na skorze)
                    c.PutWP(nav, SizePolicy.StretchToParent);
                    c.Put(nav, F624.MR, c.Orig(nav, F624.ML));
                    EncCrumbs(c, path as BrushWidget);
                }
            }

            // szukajka -> pole z wcieciem i lupa
            var search = c.FindById(bar, "SearchButton") as BrushWidget;
            if (search != null)
            {
                var sbb = c.Own(search);
                if (sbb != null) Scr624Ctx.HideLayers(sbb);
                // 299r3 (R2-39): pole wglebiona skora z 1 j. mosiadzu (krolestwo/search_well), wpisany tekst jasny #ead6a2
                c.InsertBg(search, "search", b6 ? "krolestwo/search_well" : "search_field", 34f, 25f, 26f, 25f);
                var icon = c.FindBySprite(search, "Encyclopedia\\icon_search");
                var lens = a.Get("icon_lens");
                if (icon != null && lens != null) { c.PutSpr(icon, lens); if (b6) c.PutCol(icon, EncLight); }
                if (b6) EncSearchText(c, c.FindById(search, "SearchInputWidget") as BrushWidget);
            }
            else c.Miss("SearchButton");
            var results = c.FindById(bar, "SearchResultListScrollablePanel");
            if (results != null && !(results is BrushWidget))
            {
                var tip = a.Get("tip_paper");
                if (tip != null) c.PutSpr(results, tip);
                // 299r4 (kryt-r3 R3-56): lista podpowiedzi co najmniej 360 j. (nazwy rodow/osad byly uciete bez wielokropka)
                if (b6 && results.WidthSizePolicy == SizePolicy.Fixed) c.Put(results, F624.SW, Math.Max(c.Orig(results, F624.SW), 360f));
                // 299r3 (R2-39): lista podpowiedzi rysowana PO filmach stron (strona jest pozniejszym filmem w tym samym korzeniu - przykrywala wyniki)
                c.PutMember(results, "RenderLate", true);
                var rsb = c.FindById(bar, "SearchResultListScrollbar");
                if (rsb != null) c.PutMember(rsb, "RenderLate", true);
            }
            if (b6) { try { EncBarR5(c, frame, bar, results); } catch (Exception e) { c.Stumble("encyklopedia pasek r5", e); } }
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
                if (b6) { try { EncPageB(c, page, p); } catch (Exception e) { c.Stumble("encyklopedia B strona", e); } }
            }
        }

        // ------------------------------------------------------------ 299r3 (kryt-r2 R2-38, R2-39): encyklopedia w stylu B

        private static float _encDh;
        private static readonly Color EncLight = Color.ConvertStringToColor("#EAD6A2FF");
        private static readonly Color EncBone = Color.ConvertStringToColor("#E8D9B0FF");     // okruszki - linki
        private static readonly Color EncBoneHover = Color.ConvertStringToColor("#FFF0C8FF");
        private static readonly Color EncCrumbOn = Color.ConvertStringToColor("#D9A441FF");  // okruszki - strona biezaca
        private static readonly Color EncCost = Color.ConvertStringToColor("#3A2A18FF");     // koszty Send Raven/Messenger
        private static readonly List<Widget> _encB = new List<Widget>();
        private static readonly HashSet<string> _encBLogged = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>R2-38: okruszki na pasie skory pelnej szerokosci - linki kosc #E8D9B0 (najechane #FFF0C8), strona biezaca (styl Default) zloto #D9A441,
        /// bez obrysu; wlasny klon pedzla PathBarTextWidget (EncInk go pomija).</summary>
        private static void EncCrumbs(Scr624Ctx c, BrushWidget path)
        {
            var b = path != null ? c.Own(path) : null;
            if (b == null) return;
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                Color col;
                if (st.Name != null && st.Name.StartsWith("Link", StringComparison.Ordinal))
                    col = st.Name.IndexOf("Over", StringComparison.Ordinal) >= 0 || st.Name.IndexOf("Hover", StringComparison.Ordinal) >= 0 || st.Name.IndexOf("Press", StringComparison.Ordinal) >= 0 ? EncBoneHover : EncBone;
                else col = EncCrumbOn;
                if (st.FontColor != col) st.FontColor = col;
                if (st.TextAlphaFactor < 1f) st.TextAlphaFactor = 1f;
            }
            PzStrip(b);
        }

        /// <summary>R2-39: wpisany tekst szukania jasny #ead6a2 na wglebionej skorze (EncInk go pomija).</summary>
        private static void EncSearchText(Scr624Ctx c, BrushWidget t)
        {
            var b = t != null ? c.Own(t) : null;
            if (b == null) return;
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                if (st.FontColor != EncLight) st.FontColor = EncLight;
                if (st.TextAlphaFactor < 1f) st.TextAlphaFactor = 1f;
            }
            PzStrip(b);
        }

        private static void EncLogB(string key, string msg)
        {
            if (_encBLogged.Add(key)) Log.Info(P + "encyklopedia: " + msg + " (299r3).");
        }

        private static void EncSub(Widget w)
        {
            _encB.Clear();
            if (w == null) return;
            _encB.Add(w);
            for (int i = 0; i < _encB.Count && _encB.Count < 6000; i++)
            {
                var x = _encB[i];
                if (i > 0 && x.Id == "ItemsListPanel") continue;   // 299r5 (R4-54): tysiace wierszy listy - limit 6000 ucinal filtry i Sort By (wiersze: Rows)
                for (int k = 0; k < x.ChildCount; k++) { var ch = x.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) _encB.Add(ch); }
            }
        }

        /// <summary>Strona encyklopedii w stylu B (R2-38): stopka 48 j. pod Previous/Next (tresc konczy sie nad nia), koszty Send Raven/Messenger
        /// atramentem #3A2A18, pusty owal nad jednostka ukryty i model jednostki wyzej (nogi w kadrze), kafle osad bez obrazka - drzeworyt zamku,
        /// komorki siatek +22 j. na podpis, lista: Sort By i filtry przez sprite'y B.</summary>
        private static void EncPageB(Scr624Ctx c, Widget page, int pi)
        {
            var castle = KdS(c, "castle_tile");
            // 299r5 (kryt-r4 R4-54: pola wyboru brazowe kwadraty, Sort By plaski): kontrolki B warstwy globalnej (Arm299 check_*, dropdown -
            // glob-material R4-11/R4-12), bez nich lokalne krolestwo/chk_* i drop_b
            var chk = KeG299(@"Arm299\check_empty") ?? KdS(c, "chk_box");
            var mark = KeG299(@"Arm299\check_full") ?? KdS(c, "chk_mark");
            var dn = KeG299(@"Arm299\dropdown") ?? KdS(c, "drop_b");
            var dh = KeG299(@"Arm299\dropdown_hover") ?? KdS(c, "drop_b_h") ?? dn;
            var foot = KdS(c, "footer") != null;
            Widget tableau = null;
            BrushWidget setText = null;
            _encSps.Clear(); _encBlank.Clear();
            _encFootW = null;
            EncSub(page);
            for (int i = 1; i < _encB.Count; i++)
            {
                var w = _encB[i];
                var bw = w as BrushWidget;
                string bn = bw != null ? Scr624Ctx.BaseName(c.GameBrush(bw)) : null;
                var s = bw == null ? c.OrigSprite(w) : null;
                string sn = s != null ? s.Name : null;
                // stopka Previous/Next: napis nawigacji -> korzen EncyclopediaQuickNavigation (4 poziomy wyzej)
                if (foot && bn == "Encyclopedia.QuickNavigation.Button.Text" && w.ParentWidget != null && w.ParentWidget.ParentWidget is ButtonWidget)
                {
                    var row = w.ParentWidget.ParentWidget.ParentWidget;
                    var root = row != null ? row.ParentWidget : null;
                    if (root != null && !(root is ListPanel) && !(root is BrushWidget)) EncFooter(c, root);
                    continue;
                }
                // koszty poslanca (tekst obok ikony monety/wplywu)
                if ((w is TextWidget || w is RichTextWidget) && EncNearCoin(c, w)) { EncCostInk(c, (BrushWidget)w); continue; }
                // filtry listy
                // 299r4 (kryt-r3 R3-56): pole wyboru B 20 j. (jasna wneka z obwodka atramentu - krolestwo/chk_box), nie czarny kwadrat 28 j.
                if (sn == "Encyclopedia\\list_filters_checkbox" && chk != null) { c.PutSpr(w, chk); c.Put(w, F624.SW, 20f); c.Put(w, F624.SH, 20f); c.Put(w, F624.ML, 8f); continue; }
                if (sn == "Encyclopedia\\list_filters_checkbox_full" && mark != null) { c.PutSpr(w, mark); continue; }
                // 299r4 (R3-56): strzalki zwijania grup filtrow (blade na pergaminie) - atrament
                if (bn == "SPOptions.GameKeysgroup.ExpandIndicator") { var eb = c.Own(bw); if (eb != null) TintAll(eb, Ink624.Text); continue; }
                // Sort By (lista rozwijana gry, flat) - skora B, wybrana pozycja jasna
                if (w.Id == "DropdownButton" && bw != null && dn != null && EncUnderId(w, "EncyclopediaSortButton"))
                {
                    var b = c.Own(bw);
                    if (b != null) KdPlate(b, dn, dh, dh, dh, dn, null);
                    var sel = c.FindById(w, "SelectedTextWidget") as BrushWidget;
                    if (sel != null) EncSearchText(c, sel);
                    continue;
                }
                // kafel osady bez obrazka (ROT: warstwa SpriteBrush o nazwie pliku nie istnieje) - recenzja r3 pkt 8: drzeworyt zamku byl prymitywny
                // (4/10); R2-38 "kafle z obrazem albo ukryte" - pusty obrazek ukryty (podpis zostaje), z obrazkiem bez zmian
                if (castle != null && bw != null && Scr624Ctx.IsType(w.GetType(), "DefaultLayerSpriteChangerBrushWidget"))
                {
                    // 299r5 (kryt-r4 R4-53: na stronie rodu puste szare kwadraty - ramka gry bez obrazu): ROT nie ma warstw pedzla SpriteBrush, wiec
                    // obrazek po nazwie warstwy wprost z SpriteData (szkice osad gry, gdy wczytane), a bez niego kafel ukryty (recenzja r5 pkt 6)
                    EncSettleTile(c, bw, castle);
                    continue;
                }
                // 299r5 (R4-53): linie drzewa jednostek (jasnoszare) - tusz, linie ulepszenia alternatywnego - mosiadz
                if (bn == "Encyclopedia.CharacterTree.Line" || bn == "Encyclopedia.CharacterTree.Line.Alternative")
                {
                    var lb = c.Own(bw);
                    if (lb != null) TintAll(lb, bn.EndsWith("Alternative", StringComparison.Ordinal) ? EncBrassLine : EncInkLine);
                    continue;
                }
                if (bn == "Encyclopedia.EquipmentSet.Text") { setText = bw; continue; }
                if (w is ScrollablePanel) _encSps.Add((ScrollablePanel)w);
                var mtw = w as MaskedTextureWidget;
                if (mtw != null && mtw.IsVisible && KeBlankBanner(mtw)) _encBlank.Add(mtw);
                // komorki siatek +22 j. (podpis pod kaflem w 2 liniach)
                var g = w as GridWidget;
                if (g != null && w.Id != null && w.Id.EndsWith("Grid", StringComparison.Ordinal) && w.Id != "SkillsGrid" && w.Id != "StatsGrid")
                {
                    object o = c.OrigMember(g, "DefaultCellHeight");
                    float h0 = o is float ? (float)o : g.DefaultCellHeight;
                    if (h0 >= 60f) c.PutMember(g, "DefaultCellHeight", h0 + 22f);
                    continue;
                }
                if (tableau == null && Scr624Ctx.IsType(w.GetType(), "CharacterTableauWidget") && !Scr624Ctx.IsType(w.GetType(), "EncyclopediaCharacterTableauWidget")) tableau = w;
            }
            _encB.Clear();
            if (tableau != null) EncUnitB(c, page, tableau);
            try { EncPageR5(c, page, setText); } catch (Exception e) { c.Stumble("encyklopedia r5", e); }
            EncFullRows(c, c.FindById(page, "ItemsListPanel"));   // 299r4 (R3-56): lista bez ucietego ostatniego wiersza
            EncHomeB(c, c.FindById(page, "EncyclopediaHomeList"));
        }

        private static bool EncUnderId(Widget w, string id)
        {
            for (var x = w; x != null; x = x.ParentWidget) if (x.Id == id) return true;
            return false;
        }

        /// <summary>Napis obok ikony monety/wplywu (rodzenstwo bez pedzla tekstu ze sprite'em/pedzlem "coin", "Gold", "influence").</summary>
        private static bool EncNearCoin(Scr624Ctx c, Widget t)
        {
            // 299r5 (kryt-r4 R4-52, REGRESJA): Diplomacy (EncyclopediaHeroPageInject) ma ikone monety jako DZIECKO napisu kosztu, nie rodzenstwo -
            // koszt Send Raven/Messenger zostawal jasny #FFFFFF / #D1D1D1 x0,6 na pergaminie (niewidoczny)
            if (EncCoinIn(c, t, t)) return true;
            var par = t.ParentWidget;
            return par != null && EncCoinIn(c, par, t);
        }

        private static bool EncCoinIn(Scr624Ctx c, Widget par, Widget t)
        {
            for (int i = 0; i < par.ChildCount; i++)
            {
                var s = par.GetChild(i);
                if (s == null || ReferenceEquals(s, t) || s is TextWidget || s is RichTextWidget) continue;
                string n = null;
                var bw = s as BrushWidget;
                if (bw != null)
                {
                    var g = c.GameBrush(bw);
                    n = Scr624Ctx.BaseName(g);
                    var l = g != null ? g.GetLayer("Default") : null;
                    if (l != null && l.Sprite != null) n = (n ?? "") + "|" + l.Sprite.Name;
                }
                else { var sp = c.OrigSprite(s); n = sp != null ? sp.Name : null; }
                if (n == null) continue;
                if (n.IndexOf("coin", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Gold", StringComparison.Ordinal) >= 0
                    || n.IndexOf("influence", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        /// <summary>Koszt atramentem #3A2A18 z pelna alfa we wszystkich stylach (takze Disabled - gra przygaszala do niewidocznego), bez obrysu.</summary>
        private static void EncCostInk(Scr624Ctx c, BrushWidget t)
        {
            var b = c.Own(t);
            if (b == null) return;
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                if (st.FontColor != EncCost) st.FontColor = EncCost;
                if (st.TextAlphaFactor != 1f) st.TextAlphaFactor = 1f;
            }
            PzStrip(b);
        }

        /// <summary>Stopka 48 j. pod Previous/Next: pas ciemniejszego pergaminu z linia 1 j. pod przyciskami (nasze tlo w korzeniu EncyclopediaQuickNavigation),
        /// a lista tresci obok (ListPanel CoverChildren w tym samym oknie) ma 56 j. wiecej na dole - koniec tresci da sie przewinac nad stopke.</summary>
        private static void EncFooter(Scr624Ctx c, Widget root)
        {
            const string key = "enc_foot";   // recenzja r3 pkt 7: jeden staly klucz (widoczna jest jedna strona) - InsertBg przenosi tlo, slownik nie rosnie
            // 299r4 (kryt-r3 R3-49, REGRESJA): korzen EncyclopediaQuickNavigation ma wysokosc z dzieci (CoverChildren) - tlo StretchToParent w nim
            // bralo cala wysokosc strony (Gauntlet mierzy dziecko Stretch rodzica Cover dostepnym miejscem), a korzen jest PO tresci strony, wiec
            // pergamin stopki przykrywal cala tresc (bohater, jednostka, frakcja, osada, rod). Stopka ma stala wysokosc 53 j. (pas 48 + margines 5)
            // przy dolnej krawedzi - nigdy wyzej niz przyciski Previous/Next.
            var fw = c.InsertBg(root, key, "krolestwo/footer", 0f, 0f, 0f, 0f, 1f, 0);
            _encFootW = fw;
            if (fw != null)
            {
                if (fw.HeightSizePolicy != SizePolicy.Fixed) fw.HeightSizePolicy = SizePolicy.Fixed;
                if (fw.SuggestedHeight != 53f) fw.SuggestedHeight = 53f;
                if (fw.VerticalAlignment != VerticalAlignment.Bottom) fw.VerticalAlignment = VerticalAlignment.Bottom;
                if (!fw.DoNotAcceptEvents) fw.DoNotAcceptEvents = true;
            }
            var par = root.ParentWidget;
            if (par == null) return;
            for (int i = 0; i < par.ChildCount; i++)
            {
                var lp = par.GetChild(i) as ListPanel;
                if (lp == null || lp.HeightSizePolicy != SizePolicy.CoverChildren || Scr624Ctx.IsOurs(lp)) continue;
                bool vertical = lp.StackLayout != null && (lp.StackLayout.LayoutMethod == LayoutMethod.VerticalTopToBottom || lp.StackLayout.LayoutMethod == LayoutMethod.VerticalBottomToTop);
                Widget last = null;
                for (int j = 0; j < lp.ChildCount; j++)
                {
                    var ch = lp.GetChild(j);
                    if (ch == null || Scr624Ctx.IsOurs(ch) || !ch.IsVisible) continue;
                    if (vertical) last = ch; else c.Put(ch, F624.MB, c.Orig(ch, F624.MB) + 56f);
                }
                if (last != null) c.Put(last, F624.MB, c.Orig(last, F624.MB) + 56f);
                EncLogB("stopka", "stopka 48 j. pod Previous/Next, tresc +56 j. na dole");
                break;
            }
        }

        /// <summary>Strona jednostki: model w kolumnie (CharacterTableauWidget, rozciagniety, okno przyciete) wyzszy o 80 j. + polowe skrocenia ramki
        /// od gory (MarginTop ujemny, dol zostaje) - kamera tableau wysrodkowana wyzej, nogi w kadrze; pusty owal (ciemny widzet 90-260 x 20-50 j.
        /// bez napisu, nie przycisk) w kolumnie ukryty, log co ukryto.</summary>
        private static void EncUnitB(Scr624Ctx c, Widget page, Widget tableau)
        {
            float extra = 80f + _encDh * 0.5f;
            if (tableau.HeightSizePolicy == SizePolicy.StretchToParent) c.Put(tableau, F624.MT, c.Orig(tableau, F624.MT) - extra);
            var col = tableau.ParentWidget != null ? tableau.ParentWidget.ParentWidget : null;   // kolumna 370 j. (okno modelu, nazwa, ikony)
            if (col == null || !Geom624.Ok) return;
            float k = c.K;
            // recenzja r3 pkt 4: zawezone - tylko LISC (bez dzieci), w gornych 45% kolumny (pod nazwa jednostki, nad modelem), pedzel bez
            // Name/Title/Culture/Banner w nazwie, najwyzej jeden element (pierwszy pasujacy); log mowi, co ukryto - po zdjeciu z gry do zawezenia po Id
            EncSub(col);
            float colY = Geom624.PosY(col) * k, colH = Geom624.SizeY(col) * k;
            for (int i = 1; i < _encB.Count; i++)
            {
                var w = _encB[i];
                if (!w.IsVisible || w is ButtonWidget || w is TextWidget || w is RichTextWidget || KdUnderW(w, tableau.ParentWidget)) continue;
                // 299r5 (kryt-r4 R4-53: pusta pigulka tieru): ciemna pigulka Z napisem (tier) zostaje, napis w niej jasny #ead6a2 (byl atramentem -
                // niewidoczny na ciemnym); bez napisu i bez dzieci - jak dotad schowana
                if (w.ChildCount > 0 && !EncHasText(w)) continue;
                float ww = Geom624.SizeX(w) * k, hh = Geom624.SizeY(w) * k;
                if (ww < 90f || ww > 260f || hh < 20f || hh > 50f) continue;
                if (colH > 1f && (Geom624.PosY(w) * k - colY) > colH * 0.45f) continue;
                bool dark = false;
                var bw = w as BrushWidget;
                string bnm = bw != null ? Scr624Ctx.BaseName(c.GameBrush(bw)) ?? "" : "";
                if (bnm.IndexOf("Name", StringComparison.Ordinal) >= 0 || bnm.IndexOf("Title", StringComparison.Ordinal) >= 0
                    || bnm.IndexOf("Culture", StringComparison.Ordinal) >= 0 || bnm.IndexOf("Banner", StringComparison.Ordinal) >= 0) continue;
                if (bw != null) { var l = bw.ReadOnlyBrush != null ? bw.ReadOnlyBrush.GetLayer("Default") : null; dark = l != null && l.Sprite != null && l.AlphaFactor > 0.05f; }
                else dark = w.Sprite != null;
                if (!dark) continue;
                if (w.ChildCount > 0) { KdLightText(c, w, 0); _encLit.Add(w); EncLogB("pigulka", "strona jednostki - napis w ciemnej pigulce jasny"); break; }
                c.PutVis(w, false);
                EncLogB("owal", "strona jednostki - ukryty pusty element " + w.GetType().Name + " " + (w.Id ?? "-") + " " + (bw != null ? Scr624Ctx.BaseName(c.GameBrush(bw)) : (w.Sprite != null ? w.Sprite.Name : "-"))
                                + " " + ww.ToString("0") + "x" + hh.ToString("0") + " j.");
                break;
            }
            _encB.Clear();
        }

        private static bool KdUnderW(Widget w, Widget anc)
        {
            for (var x = w; x != null; x = x.ParentWidget) if (ReferenceEquals(x, anc)) return true;
            return false;
        }

        private static bool EncHasText(Widget w)
        {
            for (int i = 0; i < w.ChildCount; i++)
            {
                var ch = w.GetChild(i);
                if (ch == null) continue;
                var t = ch as TextWidget;
                if (t != null && !string.IsNullOrEmpty(t.Text)) return true;
                var r = ch as RichTextWidget;
                if (r != null && !string.IsNullOrEmpty(r.Text)) return true;
                if (EncHasText(ch)) return true;
            }
            return false;
        }

        /// <summary>Jasne pismo -&gt; atrament (style "Link*" -&gt; rubryka), gradient Scroll.Shadow przezroczysty; wyjatki na ciemnym tle i lista (wiersze osobno).</summary>
        private static void EncInk(Scr624Ctx c, Widget root)
        {
            bool b6 = KdS(c, "rule") != null;
            _encWalk.Clear();
            _encWalk.Add(root);
            for (int i = 0; i < _encWalk.Count && _encWalk.Count < 6000; i++)
            {
                var w = _encWalk[i];
                string id = w.Id;
                if (id == "EncyclopediaHomeList" || id == "ItemsListPanel") continue;
                // 299r3: w stylu B okruszki, pole szukania i lista rozwijana Sort By maja wlasne kolory (EncCrumbs/EncSearchText) - bez atramentu
                if (b6 && (id == "PathBarTextWidget" || id == "SearchInputWidget" || id == "SelectedTextWidget" || id == "DropdownClipWidget")) continue;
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
                    if (EncOnSolidButton(c, w))
                    {
                        // 299r5 (kryt-r4 R4-52: Send Raven/Messenger wygladaly na nieaktywne - szara plyta z szarym napisem): w stylu B przycisk
                        // wtorny B (Arm299 btn_secondary albo skora B), napis jasny #ead6a2 (nieaktywny #b89a70)
                        if (b6 && EncPlateB(c, (ButtonWidget)w.ParentWidget)) continue;
                        if (!EncPlate(c, (ButtonWidget)w.ParentWidget)) continue;
                    }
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
            if (KdS(c, "rule") != null) { try { EncHeroClip(c, col); } catch (Exception e) { c.Stumble("encyklopedia bohater kadr", e); } }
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
        private static Color EncFadedCol { get { return KdS(_encCtx, "rule") != null ? EncFadedB : Ink624.Pal("enc_faded", EncFadedColDef); } }   // 299: z manifestu stylu ekranow
        // 299r4 (kryt-r3 R3-56): w stylu B wpis bez wiedzy #6b5a40 (ok. 4:1 na pergaminie) - wyraznie jasniejszy niz znany (#2B1D12), czytelny
        // 299r5 (kryt-r4 R4-54: szare nazwy) - #6b5a40 na pergaminie #c4a46b to ok. 3:1; #4a3926 = 4,6:1, wciaz jasniejszy niz znany #2b1d12
        private static readonly Color EncFadedB = Color.ConvertStringToColor("#4A3926FF");
        private static Scr624Ctx _encCtx;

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
            EncRowFallback(c, row);
        }

        /// <summary>299r4 (kryt-r3 R3-56: szare nazwy 2:1 - czesc wierszy zostala przy pedzlu gry #E1E1E1 z alfa 0,6): napis nazwy, ktory po
        /// podmianie nadal ma pedzel gry, dostaje wlasny klon - znany atramentem, bez wiedzy #6b5a40 - pelna alfa.</summary>
        private static void EncRowFallback(Scr624Ctx c, Widget row)
        {
            if (_encNameTw == null || _encIsAvail == null || !ReferenceEquals(row.GetType(), _encTextsType)) return;
            var tw = _encNameTw.GetValue(row, null) as BrushWidget;
            if (tw == null || tw.ReadOnlyBrush == null || c.Ours(tw.ReadOnlyBrush)) return;
            var g = c.GameBrush(tw);
            if (g == null || !EncAnyLight(g)) return;
            object av = _encIsAvail.GetValue(row, null);
            var b = c.Own(tw);
            if (b == null) return;
            if (av is bool && (bool)av) PzInkBrush(b, g, true); else EncFaded(b);
            if (Scr624Ctx.IsType(tw.GetType(), "ScrollingTextWidget")) ClanBrushRefresh(tw);
        }

        private static readonly Dictionary<BrushWidget, string> _encTxt = new Dictionary<BrushWidget, string>();

        /// <summary>299r4 (R3-56): pelne wiersze listy - margines dolny okna przewijania (ScrollablePanel nad ItemsListPanel) dopelnia wysokosc do
        /// wielokrotnosci wiersza (wiersze rowne, z pomiaru; wartosc gry z zapisu, bez narastania).</summary>
        private static void EncFullRows(Scr624Ctx c, Widget items)
        {
            if (items == null || !Geom624.Ok) return;
            ScrollablePanel sp = null;
            for (var x = items.ParentWidget; x != null && sp == null; x = x.ParentWidget) sp = x as ScrollablePanel;
            if (sp == null || sp.ClipRect == null || sp.HeightSizePolicy != SizePolicy.StretchToParent) return;
            float k = c.K, rh = 0f;
            int seen = 0;
            for (int i = 0; i < items.ChildCount && seen < 2; i++)
            {
                var r = items.GetChild(i);
                if (r == null || !r.IsVisible || Scr624Ctx.IsOurs(r)) continue;
                float h = Geom624.SizeY(r) * k;
                if (h < 16f || h > 160f) return;
                if (seen == 1 && Math.Abs(h - rh) > 1f) return;
                rh = h; seen++;
            }
            if (seen < 2) return;
            float mb0 = c.Orig(sp, F624.MB);
            float nat = Geom624.SizeY(sp.ClipRect) * k + (sp.MarginBottom - mb0);
            if (nat < rh) return;
            float rest = nat - (float)Math.Floor(nat / rh) * rh;
            if (rest > rh - 2f) rest = 0f;
            float want = (float)Math.Round(mb0 + rest);
            if (Math.Abs(sp.MarginBottom - want) > 1f) c.Put(sp, F624.MB, want);
        }

        /// <summary>299r4 (R3-56): strona glowna - napis kategorii (bialy na jasnym obrazie) na ciemnej tabliczce B 56 j. u gory kafla (tlo w kaflu,
        /// pod napisem), pismo #ead6a2 bez obrysu.</summary>
        private static void EncHomeB(Scr624Ctx c, Widget home)
        {
            if (home == null || KdS(c, "dark_plate") == null) return;
            int n = 0;
            for (int i = 0; i < home.ChildCount; i++)
            {
                var tile = home.GetChild(i);
                if (tile == null || Scr624Ctx.IsOurs(tile) || tile is ListPanel) continue;
                BrushWidget t = null;
                for (int j = 0; j < tile.ChildCount && t == null; j++) t = tile.GetChild(j) as TextWidget;
                if (t == null) continue;
                // recenzja r4: tabliczka tuz POD napisem (indeks napisu), nie na indeksie 0 - gdyby obraz kategorii byl dzieckiem kafla (inny prefab),
                // a nie pedzlem przycisku (SandBox: Brush="@ImageID"), tabliczka nie schowa sie pod nim
                int ti = tile.GetChildIndex(t);
                var bg = c.InsertBg(tile, "enc_home_" + n, "krolestwo/dark_plate", 0f, 0f, 0f, 0f, 0.92f, ti < 0 ? 0 : ti);
                n++;
                if (bg != null)
                {
                    if (bg.HeightSizePolicy != SizePolicy.Fixed) bg.HeightSizePolicy = SizePolicy.Fixed;
                    if (bg.SuggestedHeight != 56f) bg.SuggestedHeight = 56f;
                    if (bg.VerticalAlignment != VerticalAlignment.Top) bg.VerticalAlignment = VerticalAlignment.Top;
                    if (bg.MarginTop != 12f) bg.MarginTop = 12f;
                    if (bg.WidthSizePolicy == SizePolicy.StretchToParent && bg.MarginLeft != 14f) bg.MarginLeft = 14f;
                    if (bg.WidthSizePolicy == SizePolicy.StretchToParent && bg.MarginRight != 14f) bg.MarginRight = 14f;
                }
                c.Put(t, F624.SH, 80f);
                var b = c.Own(t);
                if (b == null) continue;
                foreach (var st in b.Styles)
                {
                    if (st == null) continue;
                    if (st.FontColor != EncLight) st.FontColor = EncLight;
                    if (st.TextAlphaFactor < 1f) st.TextAlphaFactor = 1f;
                }
                PzStrip(b);
                EncHomeFit(c, tile, (TextWidget)t, b, bg);
            }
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

        /// <summary>299r4 (R3-56): nazwa w wierszu podpowiedzi w jednej linii szerokosci listy - dluzsza z wielokropkiem (PutMember z zapisem).</summary>
        private static void EncSearchFit(Scr624Ctx c, Widget row)
        {
            if (!Geom624.Ok || KdS(c, "rule") == null) return;
            float w = Geom624.SizeX(row) * c.K - 8f;
            if (w < 60f) return;
            for (int k = 0; k < row.ChildCount; k++)
            {
                var t = row.GetChild(k) as RichTextWidget;
                if (t == null) continue;
                var orig = c.OrigMember(t, "Text") as string;
                string ours;
                if (orig != null && _encTxt.TryGetValue(t, out ours) && !string.Equals(t.Text, ours, StringComparison.Ordinal)) { orig = t.Text; c.MemberOrig(t, "Text", orig); }
                if (orig == null) orig = t.Text;
                if (string.IsNullOrEmpty(orig)) continue;
                // 299r5 (R4-54: podpowiedzi bez wielokropka): wynik z wyroznieniem (znaczniki) - za dlugi skracany jako czysty tekst
                string plain = orig.IndexOf('<') >= 0 ? System.Text.RegularExpressions.Regex.Replace(orig, "<[^>]*>", "") : orig;
                string put = TextUnitsW624(t, plain) <= w ? orig : KdCut(t, plain, w);
                if (!string.Equals(t.Text, put, StringComparison.Ordinal) || c.OrigMember(t, "Text") != null) c.PutMember(t, "Text", put);
                if (c.OrigMember(t, "Text") != null) _encTxt[t] = put;
            }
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
            EncSearchFit(c, row);
            var hover = c.A != null ? c.A.Get("row_hover") : null;
            if (hover == null) return;
            var b = c.Own(bw);
            if (b == null) return;
            Scr624Ctx.LayerSprite(b, "Default", hover, true);
            var st = b.GetStyle("Hovered");
            var l = st != null ? st.GetLayer("Default") : null;
            if (l != null && l.AlphaFactor < 0.9f) l.AlphaFactor = 0.9f;
        }

        // ------------------------------------------------------------ 299r5 (kryt-r4 R4-52..R4-54, paczka r5-s624-krol-encyk)

        private static readonly Color EncInkLine = Color.ConvertStringToColor("#3A2A18FF");     // linie drzewa jednostek - tusz
        private static readonly Color EncBrassLine = Color.ConvertStringToColor("#8A6A30FF");   // linie ulepszenia alternatywnego - mosiadz
        private const float EncFrameIn = 16f;   // wewnetrzna linia ramy arkusza encyklopedii od brzegu ramki (j.)
        private static readonly List<ScrollablePanel> _encSps = new List<ScrollablePanel>();
        private static readonly List<MaskedTextureWidget> _encBlank = new List<MaskedTextureWidget>();
        private static readonly HashSet<Widget> _encLit = new HashSet<Widget>();   // przyciski/pigulki z jasnym pismem (bez atramentu w EncLightSweep)
        private static readonly List<Widget> _encL = new List<Widget>();
        private static Widget _encFootW;
        private static int _encIniN;
        private static PropertyInfo _encSbLayer;
        private static Type _encSbType;

        /// <summary>R4-52: pelny przycisk gry na stronie (Send Raven/Messenger, przyciski Diplomacy) jako przycisk wtorny B (KeBtn), napis jasny.</summary>
        private static bool EncPlateB(Scr624Ctx c, ButtonWidget btn)
        {
            if (btn == null) return false;
            float ins;
            if (!KeBtn(c, btn, 1, out ins)) return false;
            if (_encLit.Count > 400) _encLit.Clear();
            _encLit.Add(btn);
            if (ins > 0f)
                for (int i = 0; i < btn.ChildCount; i++)
                {
                    var t = btn.GetChild(i) as TextWidget;
                    if (t != null && !Scr624Ctx.IsOurs(t) && t.WidthSizePolicy == SizePolicy.StretchToParent) c.Put(t, F624.ML, Math.Max(c.Orig(t, F624.ML), ins));
                }
            return true;
        }

        /// <summary>R4-53: kafel osady (DefaultLayerSpriteChangerBrushWidget) - obrazek gry, gdy jest; inaczej sprite o nazwie warstwy (SpriteBrushLayerName)
        /// z SpriteData z wczytana tekstura; inaczej ukryty (R2-38, recenzja r5 pkt 6 - bez drzeworytu zamku).</summary>
        private static void EncSettleTile(Scr624Ctx c, BrushWidget bw, Sprite castle)
        {
            var rb = bw.ReadOnlyBrush;
            var l = rb != null ? rb.GetLayer("Default") : null;
            if (l == null || l.Sprite != null) { c.PutVis(bw, true); return; }   // obrazek jest (gry albo nasz z poprzedniego przegladu)
            Sprite s = null;
            var t = bw.GetType();
            if (!ReferenceEquals(t, _encSbType)) { _encSbType = t; _encSbLayer = t.GetProperty("SpriteBrushLayerName", BindingFlags.Instance | BindingFlags.Public); }
            string name = null;
            try { name = _encSbLayer != null ? _encSbLayer.GetValue(bw, null) as string : null; } catch { name = null; }
            if (!string.IsNullOrEmpty(name))
            {
                var g = GameSprite624(name);
                try { if (g != null && g.Texture != null) s = g; } catch { s = null; }
            }
            // recenzja r5 pkt 6 (R2-38 "z obrazem albo ukryte"): bez szkicu osady kafel ukryty jak dotad, drzeworyt zamku juz nie
            if (s == null) { c.PutVis(bw, false); return; }
            var b = c.Own(bw);
            if (b == null) return;
            Scr624Ctx.LayerSprite(b, "Default", s, true);
            c.PutVis(bw, true);
        }

        /// <summary>Strona w stylu B po przegladzie (R4-52, R4-53): okna przewijania koncza sie na stopce (+ zanik 24 j.), "Set 1/1" nad stopka na
        /// ciemnej tabliczce, herby bez godla z inicjalem, a na koniec zaden jasny napis na pergaminie.</summary>
        private static void EncPageR5(Scr624Ctx c, Widget page, BrushWidget setText)
        {
            float k = c.K;
            var fw = _encFootW;
            float footH = fw != null ? Math.Max(fw.SuggestedHeight, 48f) : 0f;
            // a) okna przewijania nie wchodza pod stopke (RightSideRect jednostki ma MarginBottom -85 - drzewo i "Workshops" pod stopka)
            if (fw != null && Geom624.Ok && fw.IsVisible && Geom624.SizeY(fw) > 1f)
            {
                float footTop = Geom624.PosY(fw) * k;
                Widget wide = null;
                for (int i = 0; i < _encSps.Count; i++)
                {
                    var sp = _encSps[i];
                    var clip = sp != null ? sp.ClipRect : null;
                    if (clip == null || !sp.IsVisible || clip.HeightSizePolicy != SizePolicy.StretchToParent) continue;
                    float mb0 = c.Orig(clip, F624.MB);
                    float nat = (Geom624.PosY(clip) + Geom624.SizeY(clip)) * k + (clip.MarginBottom - mb0);
                    float want = (float)Math.Round(mb0 + Math.Max(0f, nat - footTop));
                    if (Math.Abs(clip.MarginBottom - want) > 1f) c.Put(clip, F624.MB, want);
                    // recenzja r5 pkt 3: zanik tylko nad pergaminowym oknem przewijania (nie na ciemnej kolumnie bohatera)
                    if (Geom624.SizeX(clip) > 1f && !EncOnGradient(c, clip, fw.ParentWidget) && (wide == null || Geom624.SizeX(clip) > Geom624.SizeX(wide))) wide = clip;
                }
                var root = fw.ParentWidget;
                if (root != null && !(root is ListPanel) && wide != null && Geom624.SizeX(root) > 1f)
                {
                    // recenzja r5 pkt 3: zanik NAD trescia - ostatnie dziecko korzenia + RenderLate (indeks 1 rysowal sie pod tekstem),
                    // szerokosc = okno przewijania (marginesy z pomiaru poprzedniej klatki)
                    float ml = (float)Math.Round(Math.Max(0f, (Geom624.PosX(wide) - Geom624.PosX(root)) * k));
                    float mr = (float)Math.Round(Math.Max(0f, (Geom624.PosX(root) + Geom624.SizeX(root) - Geom624.PosX(wide) - Geom624.SizeX(wide)) * k));
                    var fade = c.InsertBg(root, "enc_fade", "fade_b", ml, 0f, mr, footH, 1f, int.MaxValue);
                    if (fade != null)
                    {
                        c.PutMember(fade, "RenderLate", true);
                        if (fade.HeightSizePolicy != SizePolicy.Fixed) fade.HeightSizePolicy = SizePolicy.Fixed;
                        if (fade.SuggestedHeight != 24f) fade.SuggestedHeight = 24f;
                        if (fade.VerticalAlignment != VerticalAlignment.Bottom) fade.VerticalAlignment = VerticalAlignment.Bottom;
                        if (!fade.DoNotAcceptEvents) fade.DoNotAcceptEvents = true;
                    }
                }
            }
            // b) "Set 1/1" (strona jednostki) nad stopka, na ciemnej tabliczce (stoi na modelu - jasne pismo zostaje)
            if (setText != null && fw != null)
            {
                var row = setText.ParentWidget;
                var holder = row != null ? row.ParentWidget : null;
                if (holder != null && holder.VerticalAlignment == VerticalAlignment.Bottom && holder.HeightSizePolicy == SizePolicy.Fixed)
                {
                    c.Put(holder, F624.MB, c.Orig(holder, F624.MB) + footH + 4f);
                    if (row is ListPanel && !(holder is ListPanel)) c.InsertBgSibling(row, "enc_set_plate", "krolestwo/dark_plate", 4f);
                }
            }
            // c) herby bez godla - medalion z inicjalem
            int n = 0;
            for (int i = 0; i < _encBlank.Count; i++)
            {
                var m = _encBlank[i];
                var nt = EncNameNear(m);
                string nm = nt is TextWidget ? ((TextWidget)nt).Text : nt is RichTextWidget ? ((RichTextWidget)nt).Text : null;
                KeInitial(c, m, "enc_ini" + n, nm, nt != null ? c.GameBrush(nt) : null, true);
                n++;
            }
            for (int i = n; i < _encIniN; i++) { var o = c.OurBg("enc_ini" + i); if (o != null && o.IsVisible) o.IsVisible = false; }
            _encIniN = n;
            _encBlank.Clear(); _encSps.Clear();
            // d) zaden jasny napis na pergaminie
            EncLightSweep(c, page);
        }

        /// <summary>recenzja r5 pkt 8: widzet na ciemnej, nieprzezroczystej plycie - nasz przycisk (pedzel ubrany przez skorke) z obrazkiem w warstwie Default (poza
        /// pergaminowym btn_parch), widzet z nasza plyta (dziecko "...plate...") albo z nasza plyta-rodzenstwem tuz przed nim. Jasny napis w nim zostaje.</summary>
        private static bool EncDarkHost(Scr624Ctx c, Widget w)
        {
            var btn = w as ButtonWidget;
            if (btn != null)
            {
                var rb = btn.ReadOnlyBrush;
                var l = rb != null ? rb.GetLayer("Default") : null;
                // plyta pergaminowa (EncPlate - btn_parch_*) jest jasna: tam atrament
                var pn = c.A != null ? c.A.Get("btn_parch_normal") : null;
                if (c.Ours(rb) && l != null && l.Sprite != null && !ReferenceEquals(l.Sprite, pn) && !l.IsHidden && l.AlphaFactor > 0.5f && rb.GlobalAlphaFactor > 0.5f) return true;
            }
            for (int j = 0; j < w.ChildCount; j++)
            {
                var ch = w.GetChild(j);
                if (ch != null && ch.IsVisible && Scr624Ctx.IsOurs(ch) && ch.Id != null && ch.Id.IndexOf("plate", StringComparison.Ordinal) >= 0) return true;
            }
            var par = w.ParentWidget;
            if (par != null)
            {
                int wi = par.GetChildIndex(w);
                var pr = wi > 0 ? par.GetChild(wi - 1) : null;
                if (pr != null && pr.IsVisible && Scr624Ctx.IsOurs(pr) && pr.Id != null && pr.Id.IndexOf("plate", StringComparison.Ordinal) >= 0) return true;
            }
            return false;
        }

        /// <summary>recenzja r5 pkt 3: widzet na ciemnej kolumnie bohatera (przodek do korzenia strony z gradientem postaci gry).</summary>
        private static bool EncOnGradient(Scr624Ctx c, Widget w, Widget root)
        {
            for (var x = w; x != null && !ReferenceEquals(x, root); x = x.ParentWidget)
            {
                var ps = c.OrigSprite(x);
                if (ps != null && ps.Name == "General\\CharacterCreation\\character_creation_background_gradient") return true;
            }
            return false;
        }

        /// <summary>Napis z nazwa przy herbie: do 4 przodkow w gore, pierwszy niepusty napis (najpierw tytul strony Encyclopedia.SubPage.Title.Text).</summary>
        private static BrushWidget EncNameNear(Widget m)
        {
            var x = m != null ? m.ParentWidget : null;
            for (int d = 0; x != null && d < 4; d++, x = x.ParentWidget)
            {
                _encL.Clear();
                _encL.Add(x);
                BrushWidget first = null, title = null;
                for (int i = 0; i < _encL.Count && _encL.Count < 300; i++)
                {
                    var w = _encL[i];
                    for (int j = 0; j < w.ChildCount; j++) { var ch = w.GetChild(j); if (ch != null && !Scr624Ctx.IsOurs(ch)) _encL.Add(ch); }
                    var bw = w as BrushWidget;
                    string s = w is TextWidget ? ((TextWidget)w).Text : w is RichTextWidget ? ((RichTextWidget)w).Text : null;
                    if (bw == null || string.IsNullOrEmpty(s)) continue;
                    if (first == null) first = bw;
                    if (title == null && Scr624Ctx.BaseName(bw.ReadOnlyBrush) == "Encyclopedia.SubPage.Title.Text") title = bw;
                }
                _encL.Clear();
                if (title != null) return title;
                if (first != null) return first;
            }
            return null;
        }

        /// <summary>R4-52 ("przemapowac wszystkie jasne TextWidget na pergaminie"): po wszystkich przebiegach kazdy napis strony, ktorego styl ma jasne
        /// pismo (jasnosc &gt; 0,6), dostaje atrament #3a2a18 (style Link* - rubryka), pelna alfa, bez obrysu. Pomija: liste wpisow i strone glowna (wlasne
        /// kolory), dol ciemnej kolumny bohatera (Skills na gradiencie), przyciski B i pigulki (_encLit), "Set 1/1", listy rozwijane i nasze widzety.</summary>
        private static void EncLightSweep(Scr624Ctx c, Widget page)
        {
            int fixedN = 0;
            _encL.Clear();
            _encL.Add(page);
            for (int i = 0; i < _encL.Count && _encL.Count < 6000; i++)
            {
                var w = _encL[i];
                if (i > 0)
                {
                    string id = w.Id;
                    if (id == "EncyclopediaHomeList" || id == "ItemsListPanel" || id == "SelectedTextWidget" || id == "DropdownClipWidget" || id == "SearchInputWidget") continue;
                    if (_encLit.Contains(w)) continue;
                    var par = w.ParentWidget;
                    if (par != null && w.VerticalAlignment == VerticalAlignment.Bottom && !(par is BrushWidget))
                    {
                        var ps = c.OrigSprite(par);
                        if (ps != null && ps.Name == "General\\CharacterCreation\\character_creation_background_gradient") continue;
                    }
                    if (Scr624Ctx.IsType(w.GetType(), "DropdownWidget")) continue;
                    if (EncDarkHost(c, w)) continue;   // recenzja r5 pkt 8: jasne pismo na ciemnej plycie zostaje
                }
                for (int j = 0; j < w.ChildCount; j++) { var ch = w.GetChild(j); if (ch != null && !Scr624Ctx.IsOurs(ch)) _encL.Add(ch); }
                var bw = w as BrushWidget;
                if (bw == null || !(w is TextWidget || w is RichTextWidget)) continue;
                var rb = bw.ReadOnlyBrush;
                if (rb == null || Scr624Ctx.BaseName(c.GameBrush(bw)) == "Encyclopedia.EquipmentSet.Text") continue;
                bool light = false;
                foreach (var st in rb.Styles) if (st != null && Ink624.Lum(st.FontColor) > 0.6f) { light = true; break; }
                if (!light) continue;
                var b = c.Own(bw);
                if (b == null) continue;
                foreach (var st in b.Styles)
                {
                    if (st == null || Ink624.Lum(st.FontColor) <= 0.6f) continue;
                    var col = PzLink(st) ? Ink624.Rubric : EncCost;
                    st.FontColor = new Color(col.Red, col.Green, col.Blue, st.FontColor.Alpha);
                    if (st.TextAlphaFactor < 1f) st.TextAlphaFactor = 1f;
                }
                PzStrip(b);
                fixedN++;
            }
            _encL.Clear();
            if (fixedN > 0) EncLogB("jasne", "strona - jasne napisy na pergaminie przemapowane na atrament (" + fixedN + ")");
        }

        /// <summary>R4-52: model bohatera przyciety ponizej tytulu ("Vassal of...", cechy) - okno modelu (ClipContents) zaczyna sie pod gornym blokiem
        /// kolumny, model o tyle samo wyzej (rozmiar i kadr bez zmian, tylko gorna czesc - drzewce - odcieta).</summary>
        private static void EncHeroClip(Scr624Ctx c, Widget col)
        {
            if (!Geom624.Ok) return;
            Widget top = null, clip = null;
            for (int i = 0; i < col.ChildCount; i++)
            {
                var ch = col.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (top == null && ch is ListPanel && ch.VerticalAlignment != VerticalAlignment.Bottom) top = ch;
                else if (clip == null && !(ch is ListPanel) && ch.ClipContents && ch.HeightSizePolicy == SizePolicy.StretchToParent) clip = ch;
            }
            if (top == null || clip == null || !top.IsVisible) return;
            Widget tab = null;
            for (int i = 0; i < clip.ChildCount && tab == null; i++) { var ch = clip.GetChild(i); if (ch != null && Scr624Ctx.IsType(ch.GetType(), "EncyclopediaCharacterTableauWidget")) tab = ch; }
            float k = c.K;
            float y = (float)Math.Round((Geom624.PosY(top) + Geom624.SizeY(top) - Geom624.PosY(col)) * k + 4f);
            if (y < 40f || y > 420f) return;
            c.Put(clip, F624.MT, c.Orig(clip, F624.MT) + y);
            if (tab != null && tab.HeightSizePolicy == SizePolicy.StretchToParent) c.Put(tab, F624.MT, c.Orig(tab, F624.MT) - y);
            EncLogB("kadr", "bohater - model przyciety " + y.ToString("0") + " j. od gory kolumny (pod tytulem)");
        }

        /// <summary>Pasek (R4-52, R4-54): zamkniecie X 12 j. wewnatrz linii ramy (bylo na ramie); lista podpowiedzi z cieniem arkusza (tlo-rodzenstwo
        /// rysowane poznie jak lista - nad okruszkami i strona).</summary>
        private static void EncBarR5(Scr624Ctx c, Widget frame, Widget bar, Widget results)
        {
            if (Geom624.Ok && frame != null)
            {
                ButtonWidget close = null;
                for (int i = 0; i < bar.ChildCount && close == null; i++)
                {
                    var b = bar.GetChild(i) as ButtonWidget;
                    if (b != null && !Scr624Ctx.IsOurs(b) && Scr624Ctx.BaseName(c.GameBrush(b)) == "Popup.CloseButton") close = b;
                }
                if (close != null && close.IsVisible && Geom624.SizeX(close) > 1f)
                {
                    float k = c.K, inset = EncFrameIn + 12f;
                    float fr = (Geom624.PosX(frame) + Geom624.SizeX(frame)) * k, ft = Geom624.PosY(frame) * k;
                    float br = (Geom624.PosX(close) + Geom624.SizeX(close)) * k, bt = Geom624.PosY(close) * k;
                    float dx = fr - inset - br, dy = ft + inset - bt;
                    if (Math.Abs(dx) > 1f) c.Put(close, F624.PX, (float)Math.Round(close.PositionXOffset + dx));
                    if (Math.Abs(dy) > 1f) c.Put(close, F624.PY, (float)Math.Round(close.PositionYOffset + dy));
                }
            }
            if (results != null && results.ParentWidget != null && !(results.ParentWidget is ListPanel))
            {
                var sh = c.InsertBgSibling(results, "enc_res_shadow", "frame_b_shadow", 36f, 0.9f);
                if (sh != null) c.PutMember(sh, "RenderLate", true);
            }
        }

        /// <summary>R4-54: napis kategorii strony glownej miesci sie w kaflu (pismo mniejsze, pole 20 j.), tabliczka szerokosci napisu + 2 x 24 j.</summary>
        private static void EncHomeFit(Scr624Ctx c, Widget tile, TextWidget t, Brush b, Widget bg)
        {
            if (bg == null || t == null || b == null || !Geom624.Ok) return;
            float tw0 = Geom624.SizeX(tile) * c.K;
            var g0 = c.GameBrush(t);
            int gs = g0 != null && g0.FontSize > 0 ? g0.FontSize : b.FontSize;
            string txt = t.Text;
            if (tw0 < 60f || string.IsNullOrEmpty(txt) || gs <= 0) return;
            float wAtGs = TextUnitsW624(t, txt) * gs / Math.Max(1f, b.FontSize);
            float room = tw0 - 16f - 40f;
            int fs = wAtGs > room ? Math.Max(16, (int)Math.Floor(gs * room / wAtGs)) : gs;
            foreach (var st in b.Styles) if (st != null && st.FontSize != fs) st.FontSize = fs;
            float pw = (float)Math.Round(Math.Min(tw0 - 16f, wAtGs * fs / gs + 48f));
            if (bg.WidthSizePolicy != SizePolicy.Fixed) bg.WidthSizePolicy = SizePolicy.Fixed;
            if (Math.Abs(bg.SuggestedWidth - pw) > 0.5f) bg.SuggestedWidth = pw;
            if (bg.HorizontalAlignment != HorizontalAlignment.Center) bg.HorizontalAlignment = HorizontalAlignment.Center;
            if (bg.MarginLeft != 0f) bg.MarginLeft = 0f;
            if (bg.MarginRight != 0f) bg.MarginRight = 0f;
        }
    }
}
