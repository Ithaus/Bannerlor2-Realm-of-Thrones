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
    /// 299r3-nowe-skorki (kryt-r2 R2-21): OKNO ROZMOWY - prefab gry Native SPConversation.xml, na mapie w warstwie "MapConversation" (MapScreen,
    /// film MapConversation z SPConversation w srodku), w scenie w warstwie "MissionConversation". Znacznik: ConversationScreenButtonWidget.
    ///   - panel kwestii rozmowcy (npc_dialogue_panel_9, alfa 0,65 - szary polprzezroczysty): obrazek gry zdjety, alfa 1, pod tekstem nasz panel
    ///     ciemnej skory B w ramie czarnego zelaza z mosiezna listwa 6 j. (conv_panel, 9 wycinkow); tekst kosc 22 j. z paddingiem 28/22 j.;
    ///     panel 24 j. od srodka ekranu (byl 10 j. - z panelem odpowiedzi zostaje 28 j. przerwy);
    ///   - imie: tabliczka skory B w mosieznej obwodce (btn_parch_normal wspolnej grafiki B) z herbem rodu po lewej, 16 j. NAD panelem
    ///     (DimensionSyncWidget.PaddingAmount 55 -> 81 - wczesniej imie stalo na linii ramy), szerokosc z tresci (imie + herb), napis kosc 24 j.;
    ///   - odpowiedzi: pod lista ten sam panel skory (782 j. = wiersz 750 + 2 x 16), wiersze bez szarych pastylek: spoczynek - sama skora z mosiezna
    ///     kreska u dolu, najechanie - pas pergaminu B z ciemnym napisem, wcisniecie - ciemniejszy pergamin (conv_row_*); tekst 22 j., padding 18/8 j.;
    ///     strzalka najechania gry schowana. Bez odpowiedzi (Click to continue) - panel odpowiedzi schowany;
    ///   - "Click to continue": plakietka B (btn_parch_normal) 340 x 56 j., 32 j. nad dolem ekranu, napis kosc 28 j. (gra: 45 j. na cieniu);
    ///   - zloto gracza: medalion (conv_gold - tabliczka skory z mosieznym pierscieniem pod monete gry).
    /// Wiersze odpowiedzi: gra ustawia pedzel wiersza (ConversationItemImageWidget.NormalBrush) w pierwszej klatce po utworzeniu - nasz klon
    /// sprawdzany co klatke (ConvFrame) i nakladany od nowa, gdy gra go podmienila. Tresc, klikniecia, perswazja i VM bez zmian.
    /// </summary>
    internal static partial class Skin299New
    {
        private static readonly View _conv = new View("okno rozmowy");
        private static readonly List<Widget> _cvWalk = new List<Widget>();
        // recenzja 299r3 (pkt 5): wiersz -> jego ConversationItemImageWidget i pedzel, ktory juz ostylowalismy - co klatke tylko porownanie pedzla
        private static readonly Dictionary<Widget, BrushWidget> _cvRowImg = new Dictionary<Widget, BrushWidget>();
        private static readonly Dictionary<BrushWidget, Brush> _cvStyled = new Dictionary<BrushWidget, Brush>();
        private static Widget _cvAnswers, _cvAnsBg, _cvAnsC, _cvDlg, _cvDlgBg;
        private const float CvLeatherAlpha = 0.85f;   // 299r4 (R3-29): skora panelu alfa 0,85 (rama 1,0) - scena przeswituje
        private const int CvFont = 20;        // recenzja 299r3: krytyka R2-21 - tekst 18 px (pismo 20 j. = linia ok. 18 px w 1080p)
        private const float CvRowW = 750f;
        private const float CvPad = 16f;
        // 299r5 (R4-20): panel 32 j. nad dolem ekranu (gra 20), padding tekstu 24 j., "Click to continue" - podpowiedz serif kosc 18 j. w pasie
        // panelu (bez plakietki, bez obrysu), zloto 16 j. pod gora ekranu
        private const float CvBottom = 32f;
        private const float CvTextPad = 24f;
        private const int CvHintFont = 18;
        private const float CvHintW = 420f;
        private static Widget _cvGold;
        private static float _cvGoldExtra, _cvGoldPrevY = -9999f;

        private static GauntletLayer ConvLayer(ScreenBase top)
        {
            return FindLayer(top, "MapConversation") ?? FindLayer(top, "MissionConversation");
        }

        private static void ConvTick(ScreenBase top, bool styleB)
        {
            var v = _conv;
            var c = v.C;
            if (c.Dead) return;
            var real = ConvLayer(top);
            var layer = styleB ? real : null;
            Widget mark = null;
            var root = layer != null && layer.UIContext != null ? layer.UIContext.Root : null;
            if (root != null && root.ChildCount > 0)
            {
                if (c.HasTree && c.Mark != null && ReferenceEquals(c.Layer, layer) && c.LayerLive() && c.Alive(c.Mark)) mark = c.Mark;
                else mark = ChildOfType(root, "ConversationScreenButtonWidget", _cvWalk, 600);
            }
            if (mark != null && (B() == null || Art() == null)) mark = null;
            if (mark == null || !ReferenceEquals(mark, c.Mark)) { _cvAnswers = null; _cvAnsBg = null; _cvAnsC = null; _cvDlg = null; _cvDlgBg = null; _cvGold = null; _cvStyled.Clear(); _cvRowImg.Clear(); }
            Run(v, top, layer, mark, _b, ApplyConv);
            Seen(v, real);
        }

        private static void ApplyConv(Scr624Ctx c)
        {
            var root = c.Mark;
            if (root == null || c.A == null) return;

            // ---- panel kwestii rozmowcy
            var dlgC = c.FindById(root, "DialogueContainer");
            Widget dlg = null;
            for (int i = 0; dlgC != null && i < dlgC.ChildCount && dlg == null; i++)
            {
                var ch = dlgC.GetChild(i);
                if (ch != null && !Scr624Ctx.IsOurs(ch)) dlg = ch;
            }
            if (dlg == null) { c.Miss("panel kwestii rozmowy (DialogueContainer)"); return; }
            c.PutSpr(dlg, null);
            c.Put(dlg, F624.Alpha, 1f);
            c.Put(dlg, F624.MR, 24f);
            // 299r4 (R3-29, REGRESJA r3): tlo NIE moze byc StretchToParent - rodzic ma HeightSizePolicy=CoverChildren, a Gauntlet mierzy dziecko
            // StretchToParent pelna dostepna wysokoscia (DefaultLayout.MeasureChildren) - panel rosl na cala wysokosc ekranu i zaslanial rozmowce.
            // Teraz wysokosc Fixed z tresci gry (FitBg co klatke w ConvFrame), szerokosc zostaje z rodzica (Fixed 720 j.).
            _cvDlg = dlg;
            _cvDlgBg = FitPanel(NineBg(_conv, dlg, "cv_dlg", "conv_panel", 32f, 0f, 0f, 0f, 0f, 0));
            for (int i = 0; i < dlg.ChildCount; i++)
            {
                var rt = dlg.GetChild(i) as RichTextWidget;
                if (rt == null) continue;
                c.Put(rt, F624.ML, CvTextPad);
                c.Put(rt, F624.MR, CvTextPad);
                c.Put(rt, F624.MT, CvTextPad);
                c.Put(rt, F624.MB, CvTextPad);
                var b = c.Own(rt);
                if (b != null) { InkOnLeather(b); FontAll(b, CvFont); RtFontRefresh(rt); }
            }
            // 299r4 popr. (recenzja pkt 1): DimensionSyncWidget panelu kwestii kopiuje wysokosc AnswerListContainer - + 2 x CvPad, wiec panel kwestii
            // jest zawsze o odstep wyzszy od listy odpowiedzi; panel odpowiedzi dostaje w ConvFrame dokladnie wysokosc panelu kwestii (oba rowne).
            for (int i = 0; i < dlg.ChildCount; i++)
            {
                var ds = dlg.GetChild(i);
                if (ds != null && !Scr624Ctx.IsOurs(ds) && ds.GetType().Name == "DimensionSyncWidget") c.PutMember(ds, "PaddingAmount", (int)(2f * CvPad));
            }

            // 299r5 (R4-20): panele 32 j. nad dolem ekranu
            var bottom = c.FindById(root, "BottomPanelsContainer");
            if (bottom != null) c.Put(bottom, F624.MB, CvBottom);

            // ---- imie na tabliczce z herbem, 16 j. nad panelem
            var nameC = c.FindById(root, "CharacterNameContainer");
            var nameBtn = c.FindById(root, "CharacterNameIdParent");
            var listP = nameC != null ? nameC.ParentWidget as ListPanel : null;
            var sync = listP != null ? listP.ParentWidget : null;
            if (nameC != null && listP != null && sync != null && sync.GetType().Name == "DimensionSyncWidget")
            {
                c.PutSpr(nameC, null);
                c.PutWP(nameC, SizePolicy.CoverChildren);
                c.PutWP(listP, SizePolicy.CoverChildren);
                c.PutHA(listP, HorizontalAlignment.Left);
                c.PutVA(listP, VerticalAlignment.Top);
                // DimensionSync: wysokosc = DialogueContainer + PaddingAmount, dol przy dole ekranu, panel 20 j. wyzej (BottomPanelsContainer MarginBottom 20)
                c.PutMember(sync, "PaddingAmount", (int)((bottom != null ? CvBottom : 20f) + CvPad + 45f));
                for (int i = 0; nameBtn != null && i < nameBtn.ChildCount; i++)
                {
                    var t = nameBtn.GetChild(i) as TextWidget;
                    if (t == null) continue;
                    c.Put(t, F624.SH, 45f);
                    c.Put(t, F624.ML, 16f);
                    c.Put(t, F624.MR, 22f);
                    var b = c.Own(t);
                    if (b != null) { EnsureStyles(b); InkOnLeather(b); FontAll(b, 24); }
                }
                var ban = c.FindById(root, "ConversedHeroBanner");
                if (ban != null && ban.ParentWidget != null) c.Put(ban.ParentWidget, F624.PX, 8f);
                c.InsertBgSibling(listP, "cv_name", "btn_parch_normal", 0f, 1f);
            }
            else c.Miss("imie rozmowcy (CharacterNameContainer w DimensionSyncWidget)");

            // ---- odpowiedzi: panel skory pod lista, wiersze
            var ansC = c.FindById(root, "AnswerListContainer");
            var ans = c.FindById(root, "AnswerList");
            if (ansC != null && ans != null)
            {
                var bg = FitPanel(NineBg(_conv, ansC, "cv_ans", "conv_panel", 32f, -CvPad, -CvPad, 0f, -CvPad, 0));
                if (bg != null)
                {
                    if (bg.WidthSizePolicy != SizePolicy.Fixed) bg.WidthSizePolicy = SizePolicy.Fixed;
                    if (bg.SuggestedWidth != CvRowW + 2f * CvPad) bg.SuggestedWidth = CvRowW + 2f * CvPad;
                    if (bg.HorizontalAlignment != HorizontalAlignment.Left) bg.HorizontalAlignment = HorizontalAlignment.Left;
                }
                _cvAnswers = ans;
                _cvAnsC = ansC;
                _cvAnsBg = bg;
                c.Rows("cv_rows", ans, _cvRowStyle);
            }
            else c.Miss("lista odpowiedzi (AnswerListContainer/AnswerList)");

            // ---- 299r5 (R4-20): "Click to continue" - podpowiedz, nie przycisk: serif kosc 18 j. bez obrysu i poswiaty, bez plakietki; w pasie
            // panelu: na prawo od srodka ekranu (tam, gdzie panel odpowiedzi - przy "Click to continue" schowany), 24 j. od srodka, dol napisu
            // 24 j. nad dolem panelu (32 + 24 = 56 j. nad dolem ekranu). Klik w dowolne miejsce ekranu dalej dziala (ContinueButton gry).
            var cont = c.FindById(root, "ContinueButton");
            BrushWidget cbox = null;
            for (int i = 0; cont != null && i < cont.ChildCount && cbox == null; i++) cbox = cont.GetChild(i) as BrushWidget;
            if (cbox != null)
            {
                var b = c.Own(cbox);
                if (b != null) Scr624Ctx.HideLayers(b);
                c.PutSpr(cbox, null);
                c.Put(cbox, F624.SW, CvHintW);
                c.Put(cbox, F624.SH, 30f);
                c.Put(cbox, F624.MB, CvBottom + CvTextPad);
                c.PutHA(cbox, HorizontalAlignment.Center);
                c.Put(cbox, F624.MR, 0f);
                c.Put(cbox, F624.ML, 2f * (CvTextPad + CvHintW / 2f));   // srodek ekranu + 24 j. (Center: przesuniecie = (ML - MR) / 2)
                for (int i = 0; i < cbox.ChildCount; i++)
                {
                    var rt = cbox.GetChild(i) as RichTextWidget;
                    if (rt == null) continue;
                    var tb = c.Own(rt);
                    if (tb == null) continue;
                    EnsureStyles(tb);
                    ScreenSkin624.ChBSerif(tb);
                    foreach (var st in tb.Styles)
                    {
                        if (st == null) continue;
                        st.FontSize = CvHintFont;
                        st.FontColor = st.Name == "Hovered" || st.Name == "Pressed" ? BrassLight : Bone;
                        st.TextGlowColor = Clear; st.TextGlowRadius = 0f; st.TextOutlineAmount = 0f; st.TextShadowOffset = 0f; st.TextBlur = 0f;
                        st.TextAlphaFactor = 1f;
                    }
                    if (tb.TextVerticalAlignment != TextVerticalAlignment.Bottom) tb.TextVerticalAlignment = TextVerticalAlignment.Bottom;
                    if (tb.TextHorizontalAlignment != TextHorizontalAlignment.Left) tb.TextHorizontalAlignment = TextHorizontalAlignment.Left;
                    RtFontRefresh(rt);
                }
            }

            // ---- zloto gracza w medalionie
            var gold = c.FindByBrush(root, "Conversation.Gold.Background") as BrushWidget;
            var gs = Art() != null ? Art().Get("conv_gold") : null;
            if (gold != null && gs != null)
            {
                var b = c.Own(gold);
                if (b != null) Scr624Ctx.HideLayers(b);
                c.Put(gold, F624.SW, 190f);
                c.Put(gold, F624.SH, 52f);
                c.Put(gold, F624.MT, 16f + _cvGoldExtra);   // 299r5 (R4-20): 16 j. pod gora ekranu (+ korekta z pomiaru w ConvFrame)
                if (!ReferenceEquals(_cvGold, gold)) { _cvGold = gold; _cvGoldExtra = 0f; _cvGoldPrevY = -9999f; }
                c.Put(gold, F624.MR, 16f);
                OwnImg(_conv, gold, "cv_gold", gs, 0f, 0f, 0f, 0f, 0);
                for (int i = 0; i < gold.ChildCount; i++)
                {
                    var lp = gold.GetChild(i) as ListPanel;
                    if (lp == null) continue;
                    c.Put(lp, F624.MR, 18f);
                    for (int k = 0; k < lp.ChildCount; k++)
                    {
                        var t = lp.GetChild(k) as TextWidget;
                        var tb = t != null ? c.Own(t) : null;
                        if (tb != null) InkOnLeather(tb);
                    }
                }
            }
        }

        private static readonly Action<Scr624Ctx, Widget, int> _cvRowStyle = ConvRow;

        /// <summary>Wiersz odpowiedzi (ConversationOptionListPanel): pedzel tla wiersza - conv_row_* (stany), tekst kosc/atrament wedlug stanu.</summary>
        private static void ConvRow(Scr624Ctx c, Widget row, int index)
        {
            var art = Art();
            if (art == null || row == null) return;
            BrushWidget iw;
            if (!_cvRowImg.TryGetValue(row, out iw) || iw == null || iw.ParentWidget == null)
            {
                iw = ChildOfType(row, "ConversationItemImageWidget", _cvWalk, 40) as BrushWidget;
                if (iw == null) return;
                if (_cvRowImg.Count > 64) { _cvRowImg.Clear(); _cvStyled.Clear(); }   // stare wiersze (lista przebudowana) - pamiec bez wzrostu
                _cvRowImg[row] = iw;
            }
            Brush done;
            if (_cvStyled.TryGetValue(iw, out done) && ReferenceEquals(done, iw.ReadOnlyBrush)) return;   // juz ostylowany - nic
            var b = c.Own(iw);
            if (b == null) return;
            Sprite n = art.Get("conv_row_normal"), h = art.Get("conv_row_hover"), p = art.Get("conv_row_pressed");
            if (n == null || h == null) return;
            EnsureStyles(b);
            PlateBrush(b, n, h, p ?? h, h, n);
            Scr624Ctx.ZeroOffsets(b);
            c.Put(iw, F624.MT, 3f);
            c.Put(iw, F624.MB, 3f);
            for (int i = 0; i < iw.ChildCount; i++)
            {
                var ch = iw.GetChild(i);
                var rt = ch as RichTextWidget;
                if (rt == null)
                {
                    if (ch is ImageWidget) c.PutVis(ch, false);   // strzalka najechania gry - najechanie pokazuje pergamin
                    continue;
                }
                c.Put(rt, F624.ML, 18f);
                c.Put(rt, F624.MR, 16f);
                c.Put(rt, F624.MT, 12f);   // recenzja 299r3: padding pionowy 16 j. (12 + 3 margines wiersza + 1 krawedz)
                c.Put(rt, F624.MB, 12f);
                var tb = c.Own(rt);
                if (tb == null) continue;
                EnsureStyles(tb);
                FontAll(tb, CvFont);
                foreach (var st in tb.Styles)
                {
                    if (st == null) continue;
                    bool lit = st.Name == "Hovered" || st.Name == "Pressed" || st.Name == "Selected";
                    var col = lit ? Ink624.Text : Bone;
                    float a = st.Name == "Disabled" ? 0.5f : 1f;
                    st.FontColor = new Color(col.Red, col.Green, col.Blue, a);
                    st.TextGlowColor = lit ? Clear : Soot;
                    st.TextOutlineAmount = 0f;
                    st.TextBlur = 0f;
                }
            }
            _cvStyled[iw] = b;
        }

        /// <summary>299r4 (R3-29): tlo panelu rozmowy - wysokosc Fixed (ustawiana co klatke przez FitBg), wyrownanie do gory, skora (srodek 9 wycinkow,
        /// dziecko 0 Slices9) alfa 0,85, rama 1,0. Szerokosc bez zmian (StretchToParent albo Fixed ustawiane przez wolajacego).</summary>
        private static Widget FitPanel(Widget bg)
        {
            if (bg == null) return null;
            if (bg.HeightSizePolicy != SizePolicy.Fixed) { bg.HeightSizePolicy = SizePolicy.Fixed; bg.SuggestedHeight = 0f; }
            if (bg.VerticalAlignment != VerticalAlignment.Top) bg.VerticalAlignment = VerticalAlignment.Top;
            var mid = bg.ChildCount > 0 ? bg.GetChild(0) : null;
            if (mid != null && mid.AlphaFactor != CvLeatherAlpha) mid.AlphaFactor = CvLeatherAlpha;
            return bg;
        }

        /// <summary>299r4 (R3-29): wysokosc naszego tla = wysokosc tresci rodzica (dzieci gry: Size po ukladzie + marginesy, bez naszych widzetow) + gora/dol;
        /// marginesy -gora/-dol, wiec wklad tla w CoverChildren rodzica = dokladnie tresc (bez sprzezenia - panel nie rosnie sam z siebie).
        /// minH - MinHeight rodzica (j.), panel nie krotszy niz rodzic gry.</summary>
        private static void FitBg(Widget bg, Widget parent, float padT, float padB, float minH)
        {
            float sc = parent.Context != null ? parent.Context.CustomScale : 1f;
            if (sc <= 0.01f) sc = 1f;
            float h = 0f;
            for (int i = 0; i < parent.ChildCount; i++)
            {
                var ch = parent.GetChild(i);
                if (ch == null || !ch.IsVisible || Scr624Ctx.IsOurs(ch)) continue;
                float y = Geom624.SizeY(ch) + ch.ScaledMarginTop + ch.ScaledMarginBottom;   // Size po ukladzie (px) - MeasuredSize to System.Numerics, bez referencji
                if (y > h) h = y;
            }
            h = Math.Max(h / sc, minH);
            float want = (float)Math.Round(h + padT + padB);
            if (Math.Abs(bg.SuggestedHeight - want) > 0.5f) bg.SuggestedHeight = want;
            if (bg.MarginTop != -padT) bg.MarginTop = -padT;
            if (bg.MarginBottom != -padB) bg.MarginBottom = -padB;
            var mid = bg.ChildCount > 0 ? bg.GetChild(0) : null;
            if (mid != null && mid.AlphaFactor != CvLeatherAlpha) mid.AlphaFactor = CvLeatherAlpha;
        }

        /// <summary>Co klatke: tabliczka imienia (rodzenstwo listy - rozmiar z tresci), nowe wiersze odpowiedzi, wiersz z pedzlem podmienionym przez gre,
        /// panel odpowiedzi tylko przy odpowiedziach.</summary>
        private static void ConvFrame()
        {
            var c = _conv.C;
            if (c.Dead || !c.HasTree) return;
            try
            {
                c.Frame();
                var ans = _cvAnswers;
                if (ans == null || !c.Alive(ans)) return;
                int vis = 0;
                for (int i = 0; i < ans.ChildCount; i++)
                {
                    var row = ans.GetChild(i);
                    if (row == null || Scr624Ctx.IsOurs(row) || !row.IsVisible) continue;
                    vis++;
                    ConvRow(c, row, i);   // nowy wiersz albo pedzel podmieniony przez gre (Own - nowy klon) - styl od razu; juz stylowany - nic
                }
                var bg = _cvAnsBg;
                if (bg != null && bg.IsVisible != (vis > 0)) bg.IsVisible = vis > 0;
                // 299r4 (R3-29): wysokosc paneli z tresci gry (bez naszych tel) - panel tylko tak wysoki jak kwestia/odpowiedzi
                // popr. (recenzja pkt 1): panel odpowiedzi = wysokosc panelu kwestii. Oba kontenery stoja w poziomym BottomPanelsContainer: kwestia
                // od gory (wysokosc = rodzic), odpowiedzi wysrodkowane - odstep gora/dol = polowa roznicy (najmniej CvPad).
                if (bg != null && _cvAnsC != null && c.Alive(_cvAnsC))
                {
                    float pad = CvPad;
                    if (_cvDlg != null && c.Alive(_cvDlg))
                    {
                        float sc = _cvAnsC.Context != null ? _cvAnsC.Context.CustomScale : 1f;
                        if (sc <= 0.01f) sc = 1f;
                        float dH = Geom624.SizeY(_cvDlg) / sc, aH = Geom624.SizeY(_cvAnsC) / sc;
                        if (dH > 1f && aH > 1f) pad = Math.Max(CvPad, (float)Math.Floor((dH - aH) / 2f));
                    }
                    FitBg(bg, _cvAnsC, pad, pad, 0f);
                }
                if (_cvDlgBg != null && _cvDlg != null && c.Alive(_cvDlg)) FitBg(_cvDlgBg, _cvDlg, 0f, 0f, _cvDlg.MinHeight);
                // 299r5 (R4-20): tabliczka zlota - gorna krawedz zmierzona po ulozeniu (stala 2 klatki), 16 j. pod gora ekranu
                var g = _cvGold;
                if (g != null && c.Alive(g) && Geom624.Ok && Geom624.SizeY(g) > 1f)
                {
                    float inv = g.Context != null && g.Context.CustomInverseScale > 0f ? g.Context.CustomInverseScale : 1f;
                    float y = Geom624.PosY(g);
                    if (Math.Abs(y - _cvGoldPrevY) > 0.5f) _cvGoldPrevY = y;
                    else
                    {
                        float need = 16f - y * inv;
                        float extra = Math.Max(0f, Math.Min(60f, _cvGoldExtra + need));
                        if (Math.Abs(need) > 0.75f && Math.Abs(extra - _cvGoldExtra) >= 0.25f)
                        {
                            _cvGoldExtra = extra;
                            c.Put(g, F624.MT, 16f + extra);
                            _cvGoldPrevY = -9999f;
                        }
                    }
                }
            }
            catch (Exception e) { c.Stumble("ConvFrame", e); }
        }
    }
}
