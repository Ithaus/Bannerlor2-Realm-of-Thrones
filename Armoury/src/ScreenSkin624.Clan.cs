using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>
    /// 624 - EKRAN RODU (plan 624 pkt 3.4; GauntletClanScreen / NavalGauntletClanScreen, korzen ClanScreenWidget) w stylu 623: len 0,85 na calym ekranie,
    /// pas arrasu w TopPanel (zamiast top_header, jedzie z animacja panelu), nazwa rodu na kartuszu, lider w ramce ze sznura, zakladki gry i BK (Court,
    /// Demesne) jako proporce (wybrana czerwienia), renoma - sznur i czerwony lak; Finance przeniesiony do prawej kolumny pod pasem (Right/Top, 210 j.
    /// od gory, MarginRight 24, szer. 300) na pergaminie z palety (dochod zielenia, wydatki czerwienia, monety drzeworytem); listy Frame1Brush (Members,
    /// Parties Naval, Fiefs, Other, BK Court) - ramka gry schowana (wlasny klon pedzla w BrushListPanel._clonedBrush), pod spodem nasz pergamin "sheet"
    /// jako dziecko najblizszego zwyklego widzetu nad lista (rodzic listy to ListPanel - tlo-rodzenstwo niedozwolone), polozenie i rozmiar kopiowane
    /// co klatke z prostokata listy (animacja wysuwania); ML list 24 (po animacji wejscia); wiersze (Clan.Item.Tuple, LeftTupleLocked, Finance.LeftTuple)
    /// row_* z naprzemiennym row_alt, naglowki sortowania sort_bar, zwijacze Family/Companions/... - sznur section_rule; panele szczegolow (MR 290 w grze:
    /// Members, Fiefs, Other-warsztat, Naval Parties; Other-zwolennicy/zaulki 650 j.) - MarginRight 336 (miejsce na Finance) i karta "sheet", tekst
    /// atramentem (InkPass; przyciski i listy rozwijane zostaja jasne na swoim tle). Model 3D, cien portretu, herb, ikony umiejetnosci i cech bez zmian.
    /// Rozszerzenia BK (Court, Demesne, Estates, BkSetCaravanOrdersButton), RC (Houses), Naval, ALA nietkniete - szukanie po Id/typie/pedzlu, nie po
    /// pozycji; BK Demesne (bez Frame1Brush) zostaje na lnie w kolorach gry. Zmiana zakladki (stan przyciskow zakladek albo widocznosc zakladek dolnej
    /// polowy) - przeglad od razu. Off/koniec/potkniecia: zapisy bazy z powrotem, listy odswiezaja pedzel (OnBrushChanged).
    /// </summary>
    internal static partial class ScreenSkin624
    {
        // ------------------------------------------------------------ stan ekranu (czyszczony w ForgetClan624)
        private const int ClanMaxFollow = 16, ClanMaxTabs = 12;
        private static readonly Widget[] _clanFollowBg = new Widget[ClanMaxFollow];
        private static readonly Widget[] _clanFollowList = new Widget[ClanMaxFollow];
        private static readonly Widget[] _clanFollowHost = new Widget[ClanMaxFollow];
        private static int _clanFollowN;
        private static readonly BrushListPanel[] _clanLists = new BrushListPanel[ClanMaxFollow];
        private static int _clanListsN;
        private static readonly ButtonWidget[] _clanTabs = new ButtonWidget[ClanMaxTabs];
        private static int _clanTabsN, _clanTabMask = -1, _clanLowerMask = -1;
        private static Widget _clanLower;
        private static readonly Dictionary<Brush, int> _clanPlated = new Dictionary<Brush, int>();

        // listy robocze przegladu (bez alokacji co przeglad)
        private static readonly List<Widget> _clanW = new List<Widget>();
        private static readonly List<Widget> _clanTuples = new List<Widget>();
        private static readonly List<Widget> _clanFrames = new List<Widget>();
        private static readonly List<Widget> _clanSorts = new List<Widget>();
        private static readonly List<Widget> _clanToggles = new List<Widget>();
        private static readonly List<Widget> _clanIndicators = new List<Widget>();
        private static readonly List<Widget> _clanHeaders = new List<Widget>();
        private static readonly List<Widget> _clanDividers = new List<Widget>();
        private static readonly List<Widget> _clanDetails = new List<Widget>();
        private static readonly List<Widget> _clanRowLists = new List<Widget>();
        private static readonly List<Widget> _clanCreate = new List<Widget>();
        private const int ClanMaxNameTexts = 4;
        private static readonly BrushWidget[] _clanNameTexts = new BrushWidget[ClanMaxNameTexts];
        private static int _clanNameTextsN;
        private static bool _clanCloseLogged;

        private static readonly string[] ClanKeys = ClanMakeKeys("clan_", 32);
        private static readonly Func<Widget, bool> _clanInkExcept = ClanInkExcept;
        private static readonly Action<Scr624Ctx, Widget, int> _clanStyleRow = ClanStyleRow;

        private static string[] ClanMakeKeys(string p, int n)
        {
            var a = new string[n];
            for (int i = 0; i < n; i++) a[i] = p + i;
            return a;
        }

        private const float ClanListLeft = 24f;      // lewa krawedz list (po animacji)
        private const float ClanDetailRight = 336f;  // panele szczegolow: miejsce na kolumne Finance (24 + 300 + 12)
        private const float ClanFinanceTop = 210f, ClanFinanceRight = 24f, ClanFinanceWidth = 300f;
        private const float ClanListPad = 8f;

        // ------------------------------------------------------------ wyglad

        static partial void ApplyClan624(Scr624Ctx c)
        {
            var a = c.A;
            var root = c.Mark;   // ClanScreenWidget
            if (a == null || root == null) return;

            // 1. tlo ekranu: len 0,85 zaraz po Standard.Background gry (scena dymu/czastek zostaje pod lnem)
            int bgIdx = 0;
            for (int i = 0; i < root.ChildCount; i++)
            {
                var ch = root.GetChild(i);
                if (ch != null && Scr624Ctx.IsType(ch.GetType(), "ScreenBackgroundBrushWidget")) { bgIdx = i + 1; break; }
            }
            c.InsertBg(root, "linen", "screen_linen", 0f, 0f, 0f, 0f, c.LinenAlpha(0.85f), bgIdx);   // 299: styl B - 1,0

            // 2. gora: arras, kartusz, lider, zakladki, renoma
            var top = c.FindById(root, "TopPanel");
            if (top != null) ClanTop(c, top);
            else c.Miss("TopPanel");

            // 3. Finance
            var fin = c.FindById(root, "FinancePanelWidget");
            if (fin != null) ClanFinance(c, fin);
            else c.Miss("FinancePanelWidget");

            // 4. dolna polowa: listy, wiersze, szczegoly
            var lower = ClanFindLower(c, root);
            if (lower != null) { _clanLower = lower; ClanLower(c, lower); }
            else c.Miss("Lower Half (rodzic ClanMembersWidget)");
        }

        private static readonly string[] ClanLowerIds = { "ClanMembersWidget", "ClanPartiesWidget", "ClanFiefsWidget", "ClanIncomeWidget" };
        private static bool _clanLowerShapeLogged;

        /// <summary>624z: "Lower Half" (zwykly widzet z ClanMembers/ClanParties/ClanFiefs/ClanIncome). Autotest 623z2: Id ClanMembersWidget w drzewie
        /// NIE znalezione ("brak Lower Half") - cala dolna polowa zostala w kolorach gry (ciemne listy, zapisy 49). Najpierw rodzic ktoregokolwiek z
        /// czterech Id zakladek, potem po ukladzie: dziecko korzenia (do 2 poziomow), zwykly Widget, MarginTop gry 188, rozciagniety, min. 3 dzieci.</summary>
        private static Widget ClanFindLower(Scr624Ctx c, Widget root)
        {
            // recenzja 624z: znaleziona juz dolna polowa (nadal w drzewie) - bez szukania od nowa; FindById nie zapamietuje braku, wiec bez tego
            // 4 nieudane FindChild(id, true) (lista calego drzewa) co przeglad 0,5 s, gdy Id zakladek nie ma
            if (_clanLower != null && c.Alive(_clanLower)) return _clanLower;
            for (int i = 0; i < ClanLowerIds.Length; i++)
            {
                var w = c.FindById(root, ClanLowerIds[i]);
                if (w != null && w.ParentWidget != null) return w.ParentWidget;
            }
            for (int i = 0; i < root.ChildCount; i++)
            {
                var ch = root.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                var hit = ClanLowerShape(c, ch);
                for (int k = 0; hit == null && k < ch.ChildCount; k++) { var g = ch.GetChild(k); if (g != null && !Scr624Ctx.IsOurs(g)) hit = ClanLowerShape(c, g); }
                if (hit == null) continue;
                if (!_clanLowerShapeLogged)
                {
                    _clanLowerShapeLogged = true;
                    Log.Info(P + "rod: Lower Half znaleziony po ukladzie (MarginTop 188, dzieci " + hit.ChildCount + ") - Id zakladek (ClanMembersWidget...) nie ma w drzewie; miejsce nad paskiem daje RoomClan624 (624y-rod).");
                }
                return hit;
            }
            return null;
        }

        private static Widget ClanLowerShape(Scr624Ctx c, Widget w)
        {
            if (w.GetType() != typeof(Widget) || w.ChildCount < 3) return null;
            if (w.WidthSizePolicy != SizePolicy.StretchToParent || w.HeightSizePolicy != SizePolicy.StretchToParent) return null;
            return Math.Abs(c.Orig(w, F624.MT) - 188f) < 0.5f ? w : null;
        }

        private static void ClanTop(Scr624Ctx c, Widget top)
        {
            var a = c.A;
            // pas arrasu jako pierwsze dziecko TopPanel (196 j.; dol 8 j. nad dolna polowa, ktora zaczyna sie od 188) - sprite top_header schowany
            c.PutSpr(top, null);
            c.InsertBg(top, "top_arras", "top_arras", 0f, 0f, 0f, 8f, 1f, 0);

            // nazwa rodu: tabbar_long -> kartusz pod nazwa (887x150, nazwa 10..57 od gory)
            var name = c.FindBySprite(top, "StdAssets\\tabbar_long");
            if (name != null)
            {
                c.PutSpr(name, null);
                float side = Math.Max(0f, (name.SuggestedWidth - 540f) * 0.5f);
                c.InsertBg(name, "cartouche", "cartouche", side, -2f, side, Math.Max(0f, name.SuggestedHeight - 68f), 1f, 0);
                // 624z: przycisk zmiany nazwy (Kingdom.Name.Edit.Button, czarne pole tabbar_long_namebox 440x47) lezal na kartuszu jako czarna
                // plyta pod nazwa atramentem - pole przezroczyste, najechany/wcisniety cieply wash (przycisk dziala jak w grze)
                var nb = c.FindByBrush(name, "Kingdom.Name.Edit.Button") as BrushWidget;
                var hov = a.Get("row_hover");
                if (nb != null && hov != null)
                {
                    var b = c.Own(nb);
                    if (b != null) RowBrush(b, hov, hov);
                }
            }
            else c.Miss("tabbar_long (nazwa rodu)");

            // lider: ramka ze sznura pod portretem (portret ma marginesy 17/18 w przycisku)
            var img = c.FindByType(top, "ImageIdentifierWidget");
            var leader = img != null ? img.ParentWidget : null;
            if (leader != null && !(leader is ListPanel)) c.InsertBg(leader, "leader", "frame_cord", 5f, 5f, 5f, 5f, 1f, 0);

            // renoma: tlo paska bar_empty, wypelnienie czerwonym lakiem, ramka gry i blask schowane
            var back = c.FindById(top, "RenownProgressBackground");
            if (back != null)
            {
                var s = a.Get("bar_empty");
                if (s != null) { c.PutSpr(back, s); c.PutCol(back, Color.White); c.Put(back, F624.Alpha, 1f); }
            }
            var fill = c.FindById(top, "FillWidget");
            if (fill != null)
            {
                var s = a.Get("fill_red");
                if (s != null) c.PutSpr(fill, s);
                for (int i = 0; i < fill.ChildCount; i++) { var g = fill.GetChild(i); if (g != null && !Scr624Ctx.IsOurs(g)) c.PutVis(g, false); }
            }
            var frame = c.FindById(top, "ContainerWidget");
            if (frame != null) c.PutSpr(frame, null);

            // napisy na arrasie: atrament (nazwa, LEADER, renoma, zakladki); 624z: bez czarnego obrysu gry (nazwa rodu: obrys 0,5)
            c.InkPass(top);
            NoHaloOurs624(c, top);
            // 624y-rod: nazwa rodu to ScrollingTextWidget - jego OnBrushChanged nie wola bazy (BrushWidget.RegisterUpdateBrushes), wiec renderer
            // pisma zostaje przy starym pedzlu az do zmiany stanu; odswiezenie po naszym klonie (styl) i po przywroceniu (ForgetClan624)
            _clanNameTextsN = 0;
            if (name != null) ClanCollectScrolling(name, 0);
            for (int i = 0; i < _clanNameTextsN; i++) ClanBrushRefresh(_clanNameTexts[i]);

            // zakladki gry i BK: proporce, napis wybranej czerwienia
            var tn = a.Get("tab_normal"); var th = a.Get("tab_hover"); var ts = a.Get("tab_selected");
            _clanTabsN = 0;
            var all = c.All(top);
            _clanW.Clear();
            for (int i = 0; i < all.Count; i++) _clanW.Add(all[i]);
            for (int i = 0; i < _clanW.Count; i++)
            {
                var bw = _clanW[i] as ButtonWidget;
                if (bw == null) continue;
                string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                if (bn == null || !bn.StartsWith("Header.Tab.", StringComparison.Ordinal)) continue;
                if (_clanTabsN < ClanMaxTabs) _clanTabs[_clanTabsN++] = bw;
                if (tn != null && ts != null)
                {
                    var b = c.Own(bw);
                    if (b != null) ClanPlateBrush(b, 0, tn, th ?? tn, ts, ts, tn);
                }
                for (int k = 0; k < bw.ChildCount; k++)
                {
                    var tw = bw.GetChild(k) as TextWidget;
                    if (tw == null) continue;
                    var tb = c.Own(tw);
                    if (tb == null) continue;
                    foreach (var st in tb.Styles)
                    {
                        if (st == null) continue;
                        var want = st.Name == "Selected" ? Ink624.Rubric : Ink624.Text;
                        if (st.FontColor != want) st.FontColor = want;
                    }
                }
            }
            _clanW.Clear();

            // 299r1: styl B - pas u gory to ciemna skora: LEADER, Clan Tier i liczby paska renomy jasne (InkPass dal atrament - niewidoczne)
            _clanSkipName = name;
            c.LeatherPass(top, _clanLeatherSkip);
            _clanSkipName = null;
        }

        private static Widget _clanSkipName;
        private static readonly Func<Widget, bool> _clanLeatherSkip = ClanLeatherSkip;

        /// <summary>299r1: LeatherPass gory rodu - kartusz z nazwa i CALY pasek zakladek zostaja (recenzja: zakladka Court BK albo innego modu moze miec
        /// inny pedzel niz Header.Tab.* - pomijany jest rodzic kazdej znalezionej zakladki, z wszystkimi dziecmi). Do tego kazdy przycisk, ktorego
        /// pedzel gry ma w nazwie "Tab" (zakladka poza paskiem).</summary>
        private static bool ClanLeatherSkip(Widget w)
        {
            if (_clanSkipName != null && ReferenceEquals(w, _clanSkipName)) return true;
            for (int i = 0; i < _clanTabsN; i++)
            {
                var t = _clanTabs[i];
                if (t == null) continue;
                if (ReferenceEquals(w, t) || ReferenceEquals(w, t.ParentWidget)) return true;
            }
            var bw = w as ButtonWidget;
            if (bw == null) return false;
            string bn = Scr624Ctx.BaseName(bw.ReadOnlyBrush);
            return bn != null && bn.IndexOf("Tab", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void ClanFinance(Scr624Ctx c, Widget fin)
        {
            var a = c.A;
            // tlo gry (canvas, gradient, kopia wysokosci, ramka Popup.Frame) schowane, nasz pergamin pod trescia
            c.PutSpr(fin, null);
            for (int i = 0; i < fin.ChildCount; i++)
            {
                var ch = fin.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (Scr624Ctx.IsType(ch.GetType(), "DimensionSyncWidget")) { c.PutVis(ch, false); continue; }
                var bw = ch as BrushWidget;
                if (bw != null && Scr624Ctx.BaseName(c.GameBrush(bw)) == "Popup.Frame") { c.PutVis(ch, false); continue; }
                var sp = c.OrigSprite(ch);
                if (sp != null && sp.Name == "StdAssets\\Popup\\canvas_gradient") c.PutVis(ch, false);
            }
            c.InsertBg(fin, "finance", "sheet", -6f, -6f, -6f, -6f, 1f, 0);

            // uklad (po animacji wejscia; PositionXOffset animuje VisualDefinition RightPanel - nietkniety; PositionYOffset 55 gry wliczony)
            if (c.IntroDone)
            {
                c.PutVA(fin, VerticalAlignment.Top);
                // 624y-rod: na zakladce Fiefs prawy gorny rog zajmuje blok namiestnika (ClanFiefs) - Finance 16 j. pod nim (dol bloku zmierzony).
                // 624z-baza szukal zakladki po Id ClanFiefsWidget, ktorego w drzewie NIE ma (log at-623z4: "Lower Half znaleziony po ukladzie") -
                // Finance zostawal na 210 j. i portret namiestnika lezal na "Finance"/"Total Income" (623z4 rod-lenna). Blok szukany po Id przycisku
                // AssignGovernorButton (Id wewnatrz prefabu ClanFiefs - te dzialaja), widocznosc sprawdzana do korzenia ekranu.
                c.Put(fin, F624.MT, Math.Max(0f, ClanFinanceGovernorTop(c, fin) - fin.PositionYOffset));
                c.Put(fin, F624.MR, ClanFinanceRight);
                c.Put(fin, F624.SW, ClanFinanceWidth);
            }

            // dzielnik i monety drzeworytem, napisy w kolorach palety
            var div = c.FindById(fin, "TitleDivider");
            var di = a.Get("divider_ink");
            if (div != null && di != null) c.PutSpr(div, di);
            var coin = a.Get("icon_coin");
            c.InkPass(fin);
            var all = c.All(fin);
            _clanW.Clear();
            for (int i = 0; i < all.Count; i++) _clanW.Add(all[i]);
            for (int i = 0; i < _clanW.Count; i++)
            {
                var w = _clanW[i];
                if (coin != null && !(w is BrushWidget))
                {
                    var sp = c.OrigSprite(w);
                    if (sp != null && sp.Name == "General\\Icons\\Coin@2x") c.PutSpr(w, coin);
                }
                var tw = w as TextWidget;
                if (tw == null) continue;
                string bn = Scr624Ctx.BaseName(c.GameBrush(tw));
                Color col;
                if (bn == "Clan.Finance.TotalIncome.Text") col = Ink624.Green;
                else if (bn == "Clan.Finance.TotalExpenses.Text") col = Ink624.Rubric;
                else continue;
                var b = c.Own(tw);
                if (b != null) Scr624Ctx.Ink(b, col);
            }
            _clanW.Clear();
            c.WatchClear("Finance", fin);
        }

        /// <summary>624z: gora kolumny Finance (jednostki od gory rodzica). Zakladka Fiefs: w prawym gornym rogu dolnej polowy stoi blok namiestnika
        /// (ListPanel 115 j., MarginRight 165: "Governor", portret AssignGovernorButton, imie) - w grze Finance (Center, +55) stal pod nim; nasza
        /// kolumna od 210 j. lezala na nim (portret na "Finance"/"Total Income", imie na "Total Expenses"). Gdy blok widac - Finance 16 j. pod nim.</summary>
        private static float ClanFinanceGovernorTop(Scr624Ctx c, Widget fin)
        {
            float top = ClanFinanceTop;
            var root = c.Mark;
            if (root == null || !Geom624.Ok || c.Ctx == null) return top;
            var btn = c.FindById(root, "AssignGovernorButton");
            var block = btn != null && btn.ParentWidget != null ? btn.ParentWidget.ParentWidget : null;
            if (block == null || !(block is ListPanel)) return top;
            for (var w = block; w != null && !ReferenceEquals(w, root); w = w.ParentWidget) if (!w.IsVisible) return top;   // inna zakladka albo brak lenna
            float k = c.Ctx.CustomInverseScale > 0f ? c.Ctx.CustomInverseScale : 1f;
            float h = Geom624.SizeY(block);
            var p = fin.ParentWidget;
            if (h < 1f || p == null) return top;
            float bottom = (Geom624.PosY(block) + h - Geom624.PosY(p)) * k;   // dol bloku wzgledem rodzica Finance
            return Math.Max(top, (float)Math.Ceiling(bottom) + 16f);
        }

        private static void ClanLower(Scr624Ctx c, Widget lower)
        {
            var a = c.A;
            _clanTuples.Clear(); _clanFrames.Clear(); _clanSorts.Clear(); _clanToggles.Clear(); _clanIndicators.Clear();
            _clanHeaders.Clear(); _clanDividers.Clear(); _clanDetails.Clear(); _clanRowLists.Clear(); _clanCreate.Clear();

            // jeden przeglad drzewa dolnej polowy - rozdzielenie na grupy (All - lista wspolna bazy: skopiowac przed innymi Find*)
            var all = c.All(lower);
            for (int i = 0; i < all.Count; i++)
            {
                var w = all[i];
                var bw = w as BrushWidget;
                if (bw != null)
                {
                    string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                    if (bn == "Clan.Item.Tuple" || bn == "Clan.Management.LeftTupleLocked" || bn == "Clan.Finance.LeftTuple") _clanTuples.Add(w);
                    else if (bn == "Clan.Management.LeftTuple" && w is ButtonWidget && ClanIsCreateTuple(c, w)) _clanCreate.Add(w);
                    else if (bn == "Clan.Management.Collapser") _clanToggles.Add(w);
                    else if (bn == "Party.Toggle.ExpandIndicator") _clanIndicators.Add(w);
                    else if (Scr624Ctx.IsType(w.GetType(), "SortButtonWidget")) _clanSorts.Add(w);
                    continue;
                }
                var blp = w as BrushListPanel;
                if (blp != null)
                {
                    if (Scr624Ctx.BaseName(ClanListBrush(c, blp)) == "Frame1Brush") _clanFrames.Add(w);
                    continue;
                }
                if (w is ListPanel) continue;
                var sp = c.OrigSprite(w);
                if (sp != null)
                {
                    if (sp.Name == "StdAssets\\scroll_header" || sp.Name == "Clan\\header") _clanHeaders.Add(w);
                    else if (sp.Name == "Clan\\divider_mid") _clanDividers.Add(w);
                }
                if (w.GetType() == typeof(Widget))
                {
                    float mr = c.Orig(w, F624.MR), ml = c.Orig(w, F624.ML), sw = c.Orig(w, F624.SW);
                    if (mr == 290f || (sw == 650f && ml == 200f)) _clanDetails.Add(w);
                }
            }

            // listy Frame1Brush: ramka gry schowana, pergamin pod lista (dziecko najblizszego zwyklego widzetu nad lista), ML 24 po animacji
            _clanFollowN = 0;
            _clanListsN = 0;
            for (int i = 0; i < _clanFrames.Count && i < ClanMaxFollow; i++)
            {
                var list = (BrushListPanel)_clanFrames[i];
                ClanHideFrame(c, list);
                _clanLists[_clanListsN++] = list;
                Widget host = list.ParentWidget;
                for (int k = 0; k < 8 && host is ListPanel; k++) host = host.ParentWidget;
                if (host == null || host is ListPanel) continue;
                var bg = c.InsertBg(host, ClanKeys[i], "sheet", 0f, 0f, 0f, 0f, 1f, 0);
                if (bg != null)
                {
                    if (bg.WidthSizePolicy != SizePolicy.Fixed) bg.WidthSizePolicy = SizePolicy.Fixed;
                    if (bg.HeightSizePolicy != SizePolicy.Fixed) bg.HeightSizePolicy = SizePolicy.Fixed;
                    if (bg.HorizontalAlignment != HorizontalAlignment.Left) bg.HorizontalAlignment = HorizontalAlignment.Left;
                    if (bg.VerticalAlignment != VerticalAlignment.Top) bg.VerticalAlignment = VerticalAlignment.Top;
                    _clanFollowBg[_clanFollowN] = bg; _clanFollowList[_clanFollowN] = list; _clanFollowHost[_clanFollowN] = host;
                    _clanFollowN++;
                    ClanFollow(c, bg, list, host);
                }
                if (c.IntroDone)
                {
                    // VisualDefinition LeftPanel konczy na PositionXOffset -27 (gra i BK Court) - lewa krawedz 24 = ML - PX; w trakcie animacji (PX daleko) bez zmian
                    float px = list.PositionXOffset;
                    if (px > -60f && px < 60f) c.Put(list, F624.ML, ClanListLeft - px);
                }
                c.InkPass(list, _clanInkExcept);
                NoHaloOurs624(c, list);   // 624y-rod: naglowki Family/Companions/Parties... z czarna poswiata gry pod atramentem (623z4)
            }

            // 624y-rod: "Create New Party" (zakladka Parties: BrushWidget Kingdom.Item.Tuple + ButtonWidget Clan.Management.LeftTuple, napis
            // Clan.Tuple.Name.Text) - napis dostawal atrament (pedzel przycisku bez "Button" w nazwie), a tlo zostawalo czarne (623z4 rod-partie:
            // ciemnoczerwony napis na czarnym pasie). Tlo jak wiersz listy: plyta row_light, ramka Kingdom.Item.Tuple schowana.
            for (int i = 0; i < _clanCreate.Count; i++)
            {
                var t = _clanCreate[i];
                ClanPlateRow(c, t, 0);
                c.InkPass(t);
                NoHaloOurs624(c, t);   // Recenzja 624y-rod: Clan.Tuple.Name.Text z poswiata gry pod atramentem (jak wiersze listy)
                var holder = t.ParentWidget as BrushWidget;
                if (holder != null)
                {
                    var hb = c.Own(holder);
                    if (hb != null) Scr624Ctx.HideLayers(hb);
                }
            }
            _clanCreate.Clear();

            // naglowki sortowania i paski nad suwakiem
            var sb = a.Get("sort_bar"); var rh = a.Get("row_hover");
            if (sb != null)
            {
                for (int i = 0; i < _clanSorts.Count; i++)
                {
                    var b = c.Own((BrushWidget)_clanSorts[i]);
                    if (b != null) ClanPlateBrush(b, 1, sb, rh ?? sb, rh ?? sb, sb, sb);
                }
                for (int i = 0; i < _clanHeaders.Count; i++) c.PutSpr(_clanHeaders[i], sb);
            }

            // zwijacze sekcji (Family, Companions, Castles, Workshops, Supporters...): sznur z wezlem u dolu, strzalka atramentem
            for (int i = 0; i < _clanToggles.Count && i < 16; i++)
            {
                var t = _clanToggles[i];
                var b = c.Own((BrushWidget)t);
                if (b != null) Scr624Ctx.HideLayers(b);
                var r = c.InsertBg(t, ClanKeys[16 + i], "section_rule", 16f, 0f, 16f, 2f, 1f, 0);
                if (r != null)
                {
                    if (r.HeightSizePolicy != SizePolicy.Fixed) r.HeightSizePolicy = SizePolicy.Fixed;
                    if (r.SuggestedHeight != 16f) r.SuggestedHeight = 16f;
                    if (r.VerticalAlignment != VerticalAlignment.Bottom) r.VerticalAlignment = VerticalAlignment.Bottom;
                }
            }
            for (int i = 0; i < _clanIndicators.Count; i++)
            {
                var b = c.Own((BrushWidget)_clanIndicators[i]);
                if (b != null) { foreach (var l in b.Layers) if (l != null) l.Color = Ink624.Text; foreach (var st in b.Styles) if (st != null) foreach (var l in st.GetLayers()) if (l != null) l.Color = Ink624.Text; }
            }

            // dzielniki
            var dv = a.Get("divider_ink");
            if (dv != null) for (int i = 0; i < _clanDividers.Count; i++) c.PutSpr(_clanDividers[i], dv);

            // wiersze: plyty row_* (co drugi row_alt), listy wierszy pilnowane (nowe wiersze od razu)
            for (int i = 0; i < _clanTuples.Count; i++)
            {
                var t = _clanTuples[i];
                var p = t.ParentWidget;
                // wiersz bywa owiniety w zwykly widzet szablonu: lista = najblizszy ListPanel nad wierszem
                Widget row = t;
                for (int k = 0; k < 3 && p != null && !(p is ListPanel); k++) { row = p; p = p.ParentWidget; }
                if (p == null || !(p is ListPanel)) { ClanPlateRow(c, t, 0); continue; }
                if (!_clanRowLists.Contains(p)) _clanRowLists.Add(p);
            }
            for (int i = 0; i < _clanRowLists.Count && i < 32; i++) c.Rows(ClanKeys[i], _clanRowLists[i], _clanStyleRow);

            // panele szczegolow: miejsce na Finance i karta pergaminu
            for (int i = 0; i < _clanDetails.Count && i < 8; i++)
            {
                var d = _clanDetails[i];
                if (c.IntroDone && c.Orig(d, F624.MR) == 290f) c.Put(d, F624.MR, ClanDetailRight);
                var host = ClanCardHost(c, d);
                if (host == null) continue;
                // recenzja 624-clan: prawa krawedz karty nie dalej niz ClanDetailRight od prawej (kolumna Finance 324 j. + pergamin 6 j.; dolna polowa
                // jest rysowana PO Finance - karta zachodzilaby na kolumne)
                c.InsertBg(host, "card" + i, "sheet", -24f, -4f, ClanCardRight(c, host, d), 0f, 1f, 0);
                c.InkPass(host, _clanInkExcept);
                if (a.Style == StylB299.Style) ClanHeroPlate(c, host, i);   // 299r1: imie na mosieznej tabliczce, cechy blizej imienia
                NoHaloOurs624(c, host);   // 624y-rod: liczby Skills (136 jak 186) i naglowki kart z czarna poswiata gry pod atramentem
            }
        }

        private const float ClanPlateH = 56f;      // 299r1: wysokosc tabliczki band_title (game_h manifestu)
        private const float ClanPlateSide = 44f;   // 299r1: tabliczka wystaje poza imie (z piorem) rowno z obu stron - koncowki 3 wycinkow
        private const float ClanPlateTop = 32f;    // 299r1: gora tabliczki od gory arkusza: rama zelaza ok. 16 j. + 16 j. odstepu (siatka 8 j.)
        private const float ClanSheetTop = 4f;     // arkusz karty wystaje 4 j. nad gospodarza (InsertBg "card" mt -4)

        /// <summary>299r1 (krytyka A1 E1, C1 E3; recenzja 299r1 pkt 1-2): imie czlonka rodu (Members: HeroNameParent = ScrollingTextWidget + pioro
        /// zmiany imienia; Parties: TextWidget + ikona zmiany dowodcy) lezalo blado na gornej ramie arkusza. Teraz na mosieznej tabliczce band_title
        /// jako NASZYM tle 3-wycinkowym (koncowki stale, srodek rozciagany - sprite wprost na ListPanel znieksztalcal koncowki): HeroNameParent i
        /// kolumna to ListPanele, wiec tlo idzie do pierwszego zwyklego widzetu nad kolumna (Members: "Stats Vertical Container", Parties:
        /// RightPanelContents) jako pierwsze dziecko (pod trescia), z marginesami z pomiaru imienia (+44 j. z obu stron rowno, wysokosc 56 j.).
        /// Kolumna nizej (MarginTop), tak by gora tabliczki byla 32 j. pod gora arkusza (rama + 16 j.); MarginBottom imienia + pol nadmiaru
        /// tabliczki (cechy/relacja nie wchodza pod nia). Napis atramentem (grawer na mosiadzu). Pusty odstep gry glownego bohatera (Widget MarginTop
        /// 90) - 24 j. Wartosci gry z zapisu (Off/zmiana stylu).</summary>
        private static void ClanHeroPlate(Scr624Ctx c, Widget host, int idx)
        {
            var hnp = c.FindById(host, "HeroNameParent");
            if (hnp == null) return;
            for (int i = 0; i < hnp.ChildCount; i++)
            {
                var ch = hnp.GetChild(i) as BrushWidget;
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (!(ch is TextWidget) && !Scr624Ctx.IsType(ch.GetType(), "ScrollingTextWidget")) continue;
                var b = c.Own(ch);
                if (b != null) { Scr624Ctx.Ink(b, Ink624.Text); PzStrip(b); }
                if (_clanNameTextsN < ClanMaxNameTexts) _clanNameTexts[_clanNameTextsN++] = ch;
                ClanBrushRefresh(ch);
            }
            var col = hnp.ParentWidget;
            if (col == null) return;
            for (int i = 0; i < col.ChildCount; i++)
            {
                var w = col.GetChild(i);
                if (w == null || w.GetType() != typeof(Widget) || w.ChildCount != 0 || Scr624Ctx.IsOurs(w)) continue;
                if (Math.Abs(c.Orig(w, F624.MT) - 90f) < 0.5f) c.Put(w, F624.MT, 24f);
            }
            var box = col.ParentWidget;
            if (box == null || box is ListPanel || !c.IntroDone || !Geom624.Ok || !hnp.IsVisible) return;
            float k = c.K;
            float hx = Geom624.PosX(hnp), hy = Geom624.PosY(hnp), hw = Geom624.SizeX(hnp), hh = Geom624.SizeY(hnp);
            float bx = Geom624.PosX(box), by = Geom624.PosY(box), bw = Geom624.SizeX(box), bh = Geom624.SizeY(box);
            if (hw < 1f || hh < 1f || bw < 1f || bh < 1f) return;
            float padV = Math.Max(4f, (float)Math.Ceiling((ClanPlateH - hh * k) * 0.5f));
            // kolumna nizej: odleglosc gory imienia od gory gospodarza w ukladzie gry (bez naszego MarginTop) -> brakujace j. do ClanPlateTop
            float mt0 = c.Orig(col, F624.MT);
            float offBase = (hy - Geom624.PosY(host)) * k - (col.MarginTop - mt0);
            float wantMt = mt0 + Math.Max(0f, (float)Math.Ceiling(ClanPlateTop - ClanSheetTop + padV - offBase));
            if (Math.Abs(wantMt - col.MarginTop) > 1f) c.Put(col, F624.MT, wantMt);
            c.Put(hnp, F624.MB, c.Orig(hnp, F624.MB) + padV);
            float ml = (hx - bx) * k - ClanPlateSide, mr = (bx + bw - hx - hw) * k - ClanPlateSide;
            float mt = (hy - by) * k - padV, mb = (by + bh - hy - hh) * k - padV;
            c.InsertBg(box, "hero_plate" + idx, "band_title", ml, mt, mr, mb, 1f, Math.Max(0, box.GetChildIndex(col)));   // tuz przed kolumna: nad arkuszem karty (Parties: box = gospodarz karty), pod imieniem
        }

        /// <summary>Karta szczegolow: panel z modelem 3D (Members, Parties Naval) - karta tylko pod kolumna danych (Id RightPanelContents albo widzet
        /// z VisualDefinition RightPanel), model zostaje na lnie; inaczej caly panel.</summary>
        private static Widget ClanCardHost(Scr624Ctx c, Widget d)
        {
            Widget model = null, data = null;
            _clanW.Clear();
            _clanW.Add(d);
            for (int i = 0; i < _clanW.Count && i < 400; i++)
            {
                var w = _clanW[i];
                if (i > 0)
                {
                    if (model == null && Scr624Ctx.IsType(w.GetType(), "CharacterTableauWidget")) model = w;
                    if (data == null && !(w is ListPanel) && (w.Id == "RightPanelContents" || (w.VisualDefinition != null && w.VisualDefinition.Name == "RightPanel"))) data = w;
                }
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) _clanW.Add(ch); }
            }
            _clanW.Clear();
            if (model == null) return d;
            return data;
        }

        /// <summary>Recenzja 624-clan: prawy margines karty. Kolumna danych przy modelu (Members: RightPanel bez MarginRight - prawa krawedz = panel,
        /// 336 j. od prawej; Naval: RightPanelContents MR 25) - 0. Panel bez modelu (Fiefs 800 j., Other 650 j.) stoi w ListPanel LeftToRight za lista:
        /// jego MarginRight nic nie przesuwa, prawa krawedz zalezy od szerokosci listy (Fiefs ok. 24 + 610 + 150 + 800 = 336 j. od prawej) -
        /// karta wystaje najwyzej 24 j., ale nie za linie ClanDetailRight (zmierzone po animacji wejscia; wczesniej 0).</summary>
        private static float ClanCardRight(Scr624Ctx c, Widget host, Widget d)
        {
            if (!ReferenceEquals(host, d) || !c.IntroDone || !Geom624.Ok || c.Root == null) return 0f;
            var ctx = d.Context;
            float k = ctx != null ? (d.DoNotUseCustomScale ? ctx.InverseScale : ctx.CustomInverseScale) : 1f;
            if (k <= 0f) k = 1f;
            float sw = Geom624.PageW(c.Root) * k, dw = Geom624.SizeX(d);   // 624z-baza: strona UI w px, nie Size korzenia
            if (sw < 1f || dw < 1f) return 0f;
            float room = sw - ClanDetailRight - (Geom624.PosX(d) + dw) * k;   // od prawej krawedzi panelu do linii ClanDetailRight
            return (float)Math.Round(Math.Min(200f, -Math.Min(24f, room)));
        }

        /// <summary>InkPass: przyciski z wlasnym tlem (pedzle *Button*, listy rozwijane) zostaja w kolorach gry - jasny napis na ciemnym przycisku.</summary>
        private static bool ClanInkExcept(Widget w)
        {
            if (Scr624Ctx.IsType(w.GetType(), "DropdownWidget")) return true;
            var bw = w as ButtonWidget;
            if (bw == null) return false;
            string bn = Scr624Ctx.BaseName(bw.ReadOnlyBrush);
            return bn != null && (bn.IndexOf("Button", StringComparison.Ordinal) >= 0 || bn.IndexOf("Dropdown", StringComparison.Ordinal) >= 0);
        }

        private static void ClanStyleRow(Scr624Ctx c, Widget row, int index)
        {
            var t = ClanFindTuple(c, row, 0);
            if (t == null) return;
            ClanPlateRow(c, t, index);
            c.InkPass(row, _clanInkExcept);
            NoHaloOurs624(c, row);
        }

        private static Widget ClanFindTuple(Scr624Ctx c, Widget w, int depth)
        {
            var bw = w as BrushWidget;
            if (bw != null)
            {
                string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                if (bn == "Clan.Item.Tuple" || bn == "Clan.Management.LeftTupleLocked" || bn == "Clan.Finance.LeftTuple") return w;
            }
            if (depth >= 2) return null;
            for (int i = 0; i < w.ChildCount; i++)
            {
                var ch = w.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                var r = ClanFindTuple(c, ch, depth + 1);
                if (r != null) return r;
            }
            return null;
        }

        private static void ClanPlateRow(Scr624Ctx c, Widget t, int index)
        {
            var a = c.A;
            if (a == null) return;
            var light = a.Get((index & 1) == 1 ? "row_alt" : "row_light");
            var hover = a.Get("row_hover"); var sel = a.Get("row_sel");
            if (light == null || sel == null) return;
            var b = c.Own((BrushWidget)t);
            if (b != null) ClanPlateBrush(b, 2 + (index & 1), light, hover ?? light, hover ?? light, sel, light);
        }

        /// <summary>Plyta pedzla we WLASNYM klonie: glowna warstwa (Default albo pierwsza) z naszym obrazkiem wedlug stanu, bialym kolorem i bez
        /// przesuniec/poszerzen/zmian koloru gry; pozostale warstwy przezroczyste. kind - rodzaj (ten sam klon nie przerabiany drugi raz).</summary>
        private static void ClanPlateBrush(Brush b, int kind, Sprite normal, Sprite hover, Sprite pressed, Sprite selected, Sprite disabled)
        {
            int k;
            if (_clanPlated.TryGetValue(b, out k) && k == kind) return;
            _clanPlated[b] = kind;
            string main = b.GetLayer("Default") != null ? "Default" : null;
            if (main == null) foreach (var l in b.Layers) { if (l != null) { main = l.Name; break; } }
            if (main == null) return;
            foreach (var l in b.Layers) { if (l == null) continue; if (l.Name == main) ClanPlateLayer(l, normal); else l.AlphaFactor = 0f; }
            foreach (var st in b.Styles)
            {
                if (st == null) continue;
                Sprite s = normal;
                switch (st.Name)
                {
                    case "Hovered": s = hover; break;
                    case "Pressed": s = pressed; break;
                    case "Selected": s = selected; break;
                    case "Disabled": s = disabled; break;
                }
                foreach (var l in st.GetLayers()) { if (l == null) continue; if (l.Name == main) ClanPlateLayer(l, s ?? normal); else l.AlphaFactor = 0f; }
            }
            Scr624Ctx.ZeroOffsets(b);
        }

        private static void ClanPlateLayer(IBrushLayerData l, Sprite s)
        {
            l.Sprite = s;
            l.Color = Color.White;
            l.ColorFactor = 1f; l.AlphaFactor = 1f;
            l.HueFactor = 0f; l.SaturationFactor = 0f; l.ValueFactor = 0f;
            l.OverlaySprite = null;
        }

        /// <summary>Pedzel gry listy (z zapisu, gdy juz nasz klon).</summary>
        private static Brush ClanListBrush(Scr624Ctx c, BrushListPanel l)
        {
            var o = c.OrigMember(l, "_clonedBrush") as Brush;
            return o ?? l.ReadOnlyBrush;
        }

        /// <summary>Ramka Frame1Brush listy schowana: nasz klon (wszystkie warstwy przezroczyste) w BrushListPanel._clonedBrush z zapisem (PutMember),
        /// renderer pedzla odswiezony (OnBrushChanged) - przy przywroceniu ForgetClan624 odswieza go znowu.</summary>
        private static void ClanHideFrame(Scr624Ctx c, BrushListPanel l)
        {
            var cur = l.ReadOnlyBrush;
            if (cur == null) return;
            if (c.Ours(cur)) return;
            var mine = c.CloneOf(cur);
            if (mine == null) return;
            Scr624Ctx.HideLayers(mine);
            if (c.PutMember(l, "_clonedBrush", mine)) { try { l.OnBrushChanged(); } catch { } }
        }

        /// <summary>Tlo listy w zwyklym widzecie nad lista: polozenie i rozmiar z prostokata listy (jednostki rodzica), widocznosc i alfa listy.</summary>
        private static void ClanFollow(Scr624Ctx c, Widget bg, Widget list, Widget host)
        {
            if (!Geom624.Ok || bg.ParentWidget == null) return;
            var ctx = list.Context;
            float k = ctx != null ? (list.DoNotUseCustomScale ? ctx.InverseScale : ctx.CustomInverseScale) : 1f;
            if (k <= 0f) k = 1f;
            float sx = Geom624.SizeX(list), sy = Geom624.SizeY(list);
            bool vis = list.IsVisible && list.ParentWidget != null && list.ParentWidget.IsVisible && sx > 1f && sy > 1f;
            if (bg.IsVisible != vis) bg.IsVisible = vis;
            if (!vis) return;
            float ml = (float)Math.Round((Geom624.PosX(list) - Geom624.PosX(host)) * k - ClanListPad, 1);
            float mt = (float)Math.Round((Geom624.PosY(list) - Geom624.PosY(host)) * k - ClanListPad, 1);
            float w = (float)Math.Round(sx * k + 2f * ClanListPad, 1), h = (float)Math.Round(sy * k + 2f * ClanListPad, 1);
            if (bg.MarginLeft != ml) bg.MarginLeft = ml;
            if (bg.MarginTop != mt) bg.MarginTop = mt;
            if (bg.MarginRight != 0f) bg.MarginRight = 0f;
            if (bg.MarginBottom != 0f) bg.MarginBottom = 0f;
            if (bg.SuggestedWidth != w) bg.SuggestedWidth = w;
            if (bg.SuggestedHeight != h) bg.SuggestedHeight = h;
            float al = list.AlphaFactor;
            if (bg.AlphaFactor != al) bg.AlphaFactor = al;
        }

        // ------------------------------------------------------------ miejsce nad paskiem (po ApplyRoomBase: "Lower Half" i Done)

        static partial void RoomClan624(Scr624Ctx c)
        {
            var root = c.Root;
            if (root == null) return;
            var fin = c.FindById(root, "FinancePanelWidget");
            if (fin != null && fin.IsVisible) c.WatchClear("Finance", fin);

            // 624y-rod: dolna polowa ("Lower Half", MarginBottom 75 w grze) nad linia. RoomTable bazy szuka jej jako rodzica ^ClanMembersWidget,
            // a tych Id w drzewie nie ma (at-623z4: "Lower Half znaleziony po ukladzie") - nic jej nie podnosilo: podpisy wsi (Hook, Eastpoint)
            // i dolna ramka panelu lenna pod prawym paskiem. Tu po tym samym wyszukaniu co wyglad (Id zakladek albo uklad), takze bez stylu.
            var lower = c.Mark != null ? ClanFindLower(c, c.Mark) : null;
            if (lower != null)
            {
                _clanLower = lower;
                if (c.ParentAtBottom(lower)) c.RoomAbove("dolna polowa", lower, 0f);
            }
            ClanFiefsFit(c);

            // 624y-rod: Done ekranu rodu stoi w grze na srodku dolu (x ok. 815-1105 przy 1920) - miedzy lewa nawigacja a prawym panelem liczb, wiec
            // nie koliduje z paskiem. Podniesiony przez baze (linia + 6) lezal na tresci panelu lenna (623z4 rod-lenna: obrazek wsi Massey pod Done).
            // Zasada 624: przycisk niekolidujacy z paskiem zostaje w miejscu gry; tresc nad nim konczy sie na linii (dolna polowa wyzej).
            var close = FindCloseButtons(c, root);
            float l, r;
            if (close != null && ClanCloseBetweenBars(c, close, out l, out r))
            {
                // 299r1: styl B - 16 j. nad krawedzia ekranu (na zdjeciu Done uciety dolem), inaczej miejsce gry
                if (!CloseLowB(c, close)) c.Put(close, F624.MB, c.Orig(close, F624.MB));
                c.Unwatch624(close);
                if (!_clanCloseLogged)
                {
                    _clanCloseLogged = true;
                    Log.Info(P + "rod: przyciski zamkniecia w miejscu gry (x " + l.ToString("0") + "-" + r.ToString("0") + " j. miedzy paskami) - bez podnoszenia nad linie (624y-rod).");
                }
            }
        }

        // 624x-rod: odstepy pionowe tresci lenna (prefab ClanFiefs gry): ktory widzet, pole, wartosc najmniejsza - w kolejnosci zabierania
        private const int ClanFitN = 7;
        private static readonly Widget[] _clanFitW = new Widget[ClanFitN];
        private static readonly F624[] ClanFitF = { F624.MB, F624.MB, F624.MT, F624.MB, F624.MT, F624.MB, F624.MT };
        private static readonly float[] ClanFitMin = { 0f, 4f, 6f, 4f, 6f, 6f, 2f };
        private static bool _clanFitLogged;

        /// <summary>624x-rod: zakladka Fiefs - tresc srodkowego panelu w panelu. Przyczyna (at-623z5 rod-lenna): RoomClan624 (624y-rod) podnosi dolna
        /// polowe nad linie (MarginBottom 75 gry -> linia, ok. 35 j. nizej), a tresc lenna to ListPanel CoverChildren od gory (ClanFiefs.xml: nazwa,
        /// obraz 212x400 z lista statystyk, Notables/Members 30+110, kreska, "Villages", wsie, kreska) o stalej wysokosci - w grze dol (kreska pod wsiami)
        /// juz wystawal za panel; po podniesieniu podpisy wsi (Massey, Hook, Eastpoint) wypadly pod karte na ciemne tlo i pod pasek. Tu: o ile tresc
        /// (wysokosc z odstepami gry) wystaje za dol panelu - 10 j. (ramka karty), o tyle mniejsze odstepy pionowe (kreska pod wsiami MB 15, lista wsi MB 20, rzad
        /// Notables MT 30, nazwa MB 15, kreska nad Villages MT 15, "Villages" MB 15 i MT 10 - do najmniejszych), obrazy i liczby bez zmian. Pomiar co
        /// przeglad (uklad z poprzedniego przegladu = obecne odstepy, wiec wysokosc gry = zmierzona + juz zabrane). Takze bez wygladu (dolna polowa
        /// podnoszona i wtedy); zapisy z powrotem z RestoreAll.</summary>
        private static void ClanFiefsFit(Scr624Ctx c)
        {
            if (c.Mark == null || !Geom624.Ok) return;
            var vil = c.FindById(c.Mark, "VillagesOwnedList");
            var cl = vil != null ? vil.ParentWidget as ListPanel : null;
            var host = cl != null ? cl.ParentWidget : null;
            if (host == null) return;
            for (var w = (Widget)cl; w != null && !ReferenceEquals(w, c.Mark); w = w.ParentWidget) if (!w.IsVisible) return;   // inna zakladka albo brak lenna

            // widzety odstepow po ukladzie prefabu (wartosci gry z zapisu), nie po indeksie
            for (int i = 0; i < ClanFitN; i++) _clanFitW[i] = null;
            Widget lastDiv = null, firstDiv = null, nameText = null, villText = null, notables = null;
            int vilIdx = -1;
            for (int i = 0; i < cl.ChildCount; i++)
            {
                var ch = cl.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (ReferenceEquals(ch, vil)) { vilIdx = i; continue; }
                float mt = c.Orig(ch, F624.MT), mb = c.Orig(ch, F624.MB);
                bool div = ch.HeightSizePolicy == SizePolicy.Fixed && Math.Abs(c.Orig(ch, F624.SH) - 4f) < 0.5f;
                if (nameText == null && ch is TextWidget && Math.Abs(mb - 15f) < 0.5f && Math.Abs(mt) < 0.5f) nameText = ch;
                else if (notables == null && ch is ListPanel && Math.Abs(mt - 30f) < 0.5f) notables = ch;
                else if (div && vilIdx < 0 && Math.Abs(mt - 15f) < 0.5f) firstDiv = ch;
                else if (ch is TextWidget && vilIdx < 0 && Math.Abs(mt - 10f) < 0.5f && Math.Abs(mb - 15f) < 0.5f) villText = ch;
                else if (div && vilIdx >= 0 && Math.Abs(mb - 15f) < 0.5f) lastDiv = ch;
            }
            _clanFitW[0] = lastDiv; _clanFitW[1] = vil; _clanFitW[2] = notables; _clanFitW[3] = nameText;
            _clanFitW[4] = firstDiv; _clanFitW[5] = villText; _clanFitW[6] = villText;

            float k = c.K;
            float hostH = Geom624.SizeY(host), curH = Geom624.SizeY(cl);
            if (hostH < 1f || curH < 1f) return;
            float saved = 0f;
            for (int i = 0; i < ClanFitN; i++) { var w = _clanFitW[i]; if (w != null) saved += c.Orig(w, ClanFitF[i]) - (ClanFitF[i] == F624.MT ? w.MarginTop : w.MarginBottom); }
            float avail = (Geom624.PosY(host) + hostH - Geom624.PosY(cl)) * k - 10f;
            float excess = (float)Math.Ceiling(curH * k + saved - avail);   // wysokosc z odstepami gry ponad miejsce w panelu

            float take = Math.Max(0f, excess);
            for (int i = 0; i < ClanFitN; i++)
            {
                var w = _clanFitW[i];
                if (w == null) continue;
                float o = c.Orig(w, ClanFitF[i]);
                float cut = Math.Min(take, Math.Max(0f, o - ClanFitMin[i]));
                take -= cut;
                float want = o - cut;
                float now = ClanFitF[i] == F624.MT ? w.MarginTop : w.MarginBottom;
                if (Math.Abs(now - want) > 0.5f) c.Put(w, ClanFitF[i], want);
            }
            if (!_clanFitLogged && excess > 0f)
            {
                _clanFitLogged = true;
                Log.Info(P + "rod: lenna - tresc o " + excess.ToString("0") + " j. wyzsza niz panel nad linia; odstepy pionowe mniejsze o " + (Math.Max(0f, excess) - take).ToString("0") + " j."
                    + (take > 0.5f ? " (brakuje " + take.ToString("0") + " j. - odstepy juz najmniejsze)" : "") + " (624x-rod).");
            }
            for (int i = 0; i < ClanFitN; i++) _clanFitW[i] = null;
        }

        /// <summary>624y-rod: przyciski zamkniecia (caly ListPanel, CoverChildren) leza poziomo miedzy prawa krawedzia lewej nawigacji a lewa krawedzia
        /// prawego panelu paska (+ Gap z obu stron)? Pomiar z tej klatki (MapBarSkin623.BarRects624, px); brak pomiaru albo ukladu - false (baza
        /// podnosi jak dotad). l, r - krawedzie przyciskow w jednostkach UI.</summary>
        private static bool ClanCloseBetweenBars(Scr624Ctx c, Widget close, out float l, out float r)
        {
            l = r = 0f;
            if (!Geom624.Ok || c.Root == null || !close.IsVisible) return false;
            float lt, rt, lr, rl, h;
            if (!MapBarSkin623.BarRects624(out lt, out rt, out lr, out rl, out h)) return false;
            float k = c.K;
            float x = Geom624.PosX(close), w = Geom624.SizeX(close), sw = Geom624.PageW(c.Root);
            if (w < 1f || sw < 1f) return false;
            float gap = Gap / k;
            float leftEdge = lt > 0f ? lr : 0f;
            float rightEdge = rt > 0f && rl > 0f ? rl : sw;
            l = x * k; r = (x + w) * k;
            return x >= leftEdge + gap && x + w <= rightEdge - gap;
        }

        private static MethodInfo _clanRegBrush;
        private static bool _clanRegTried;

        /// <summary>624y-rod: BrushWidget.RegisterUpdateBrushes (chroniona) - renderer pedzla bierze ReadOnlyBrush w nastepnej klatce. Dla widzetow,
        /// ktorych OnBrushChanged nie wola bazy (ScrollingTextWidget).</summary>
        private static void ClanBrushRefresh(BrushWidget w)
        {
            if (w == null) return;
            // Recenzja 624y-rod: tylko gdy renderer ma inny pedzel niz widzet - EventManager.RegisterWidgetForEvent nie sprawdza powtorzen
            // (WidgetContainer.Add), a ClanTop idzie co przeglad (0,5 s): bez warunku lista UpdateBrushes rosla o wpis na kazdy przeglad
            try { var br = w.BrushRenderer; if (br != null && ReferenceEquals(br.Brush, w.ReadOnlyBrush)) return; } catch { return; }
            if (!_clanRegTried)
            {
                _clanRegTried = true;
                _clanRegBrush = typeof(BrushWidget).GetMethod("RegisterUpdateBrushes", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (_clanRegBrush == null) Log.Info(P + "rod: BrushWidget.RegisterUpdateBrushes nie istnieje - nazwa rodu odswiezy pedzel dopiero przy zmianie stanu.");
            }
            if (_clanRegBrush == null) return;
            try { _clanRegBrush.Invoke(w, null); } catch { }
        }

        private static void ClanCollectScrolling(Widget w, int depth)
        {
            if (w == null || depth > 5 || _clanNameTextsN >= ClanMaxNameTexts) return;
            if (depth > 0 && Scr624Ctx.IsType(w.GetType(), "ScrollingTextWidget") && w is BrushWidget) _clanNameTexts[_clanNameTextsN++] = (BrushWidget)w;
            for (int i = 0; i < w.ChildCount; i++) { var ch = w.GetChild(i); if (ch != null && !Scr624Ctx.IsOurs(ch)) ClanCollectScrolling(ch, depth + 1); }
        }

        /// <summary>624y-rod: przycisk "Create New Party" - ButtonWidget Clan.Management.LeftTuple w BrushWidget Kingdom.Item.Tuple (prefab
        /// ClanPartiesLeftPanel gry i NavalDLC).</summary>
        private static bool ClanIsCreateTuple(Scr624Ctx c, Widget w)
        {
            var p = w.ParentWidget as BrushWidget;
            return p != null && Scr624Ctx.BaseName(c.GameBrush(p)) == "Kingdom.Item.Tuple";
        }

        // ------------------------------------------------------------ co klatke

        static partial void TickClan624(Scr624Ctx c)
        {
            // tla list za lista (animacja wysuwania, przewijanie zakladek)
            for (int i = 0; i < _clanFollowN; i++)
            {
                var bg = _clanFollowBg[i];
                if (bg == null || bg.ParentWidget == null) continue;
                ClanFollow(c, bg, _clanFollowList[i], _clanFollowHost[i]);
            }
            // zmiana zakladki: stan przyciskow zakladek (gra i BK) albo widocznosc zakladek dolnej polowy -> przeglad od razu
            int m = 0;
            for (int i = 0; i < _clanTabsN; i++) { var t = _clanTabs[i]; if (t != null && t.IsSelected) m |= 1 << i; }
            int lm = 0;
            var lw = _clanLower;
            if (lw != null) for (int i = 0; i < lw.ChildCount && i < 30; i++) { var ch = lw.GetChild(i); if (ch != null && ch.IsVisible) lm |= 1 << i; }
            if ((_clanTabMask >= 0 && m != _clanTabMask) || (_clanLowerMask >= 0 && lm != _clanLowerMask)) c.Resweep = true;
            _clanTabMask = m; _clanLowerMask = lm;
        }

        static partial void ForgetClan624(Scr624Ctx c)
        {
            // zapisy juz z powrotem (RestoreAll) albo drzewo zamkniete: renderer list bierze pedzel gry od nowa
            for (int i = 0; i < _clanListsN; i++) { var l = _clanLists[i]; if (l != null) { try { l.OnBrushChanged(); } catch { } } _clanLists[i] = null; }
            _clanListsN = 0;
            for (int i = 0; i < ClanMaxFollow; i++) { _clanFollowBg[i] = null; _clanFollowList[i] = null; _clanFollowHost[i] = null; }
            _clanFollowN = 0;
            for (int i = 0; i < ClanMaxTabs; i++) _clanTabs[i] = null;
            _clanTabsN = 0; _clanTabMask = -1; _clanLowerMask = -1;
            _clanLower = null;
            _clanPlated.Clear();
            // 624y-rod: zapisy juz z powrotem - renderer nazwy rodu (ScrollingTextWidget) bierze pedzel gry (623z4 rod-off: nazwa atramentem na czarnym)
            for (int i = 0; i < _clanNameTextsN; i++) { ClanBrushRefresh(_clanNameTexts[i]); _clanNameTexts[i] = null; }
            _clanNameTextsN = 0;
            _clanCloseLogged = false;
            _clanFitLogged = false;
            _clanW.Clear(); _clanTuples.Clear(); _clanFrames.Clear(); _clanSorts.Clear(); _clanToggles.Clear(); _clanIndicators.Clear();
            _clanHeaders.Clear(); _clanDividers.Clear(); _clanDetails.Clear(); _clanRowLists.Clear(); _clanCreate.Clear();
        }
    }

    internal sealed partial class Scr624Ctx
    {
        /// <summary>624y-rod: widzet zdjety z listy kontroli kolizji (np. przyciski zostawione w miejscu gry miedzy paskami - CheckClear patrzy tylko
        /// na wysokosc, nie na poziome polozenie paska).</summary>
        internal void Unwatch624(Widget w)
        {
            for (int i = _watches.Count - 1; i >= 0; i--) if (ReferenceEquals(_watches[i].W, w)) _watches.RemoveAt(i);
        }
    }
}
