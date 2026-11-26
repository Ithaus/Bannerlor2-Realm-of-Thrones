using System;
using System.Collections.Generic;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace Armoury
{
    /// <summary>
    /// 299r1-nowe (1): MENU GLOWNE ROT (ROT-Content/GUI/PreFabs/InitialScreen.xml). Znacznik: widzet z obrazkiem General\InitialMenu\main_menu_texture
    /// (lewy pas 445 j., alfa 0,7). Pas -> menu_strip (pikowana skora B + szyna zelaza z mosiezna listwa i nitami), alfa 1; nasze widzety bez myszy:
    /// cien szyny na scenie (16 j. za prawa krawedzia) i mosiezna kreska pod herbem. Napisy opcji (pedzel InitialMenuButtonBrush, tylko w pasie) -
    /// kosc / jasny mosiadz / mosiadz sredni, bez pomaranczowej poswiaty. Znaczniki najechania (HoverIndicatorBrush[Flipped]) - mosiezny grot
    /// (warstwa pedzla, stany alfy z gry: widac tylko przy najechaniu). Herb, uklad, lista opcji (takze opcje innych modow) i klikniecia - bez zmian.
    /// Menu glowne gry bez ROT (Native) nie ma tego obrazka - zostaje jak w grze.
    /// 299r2-nowe (kryt-r1 N9): herb ROT (main_menu_logo 418 x 113 j., miecz wystawal poza pas i kartusz) zmniejszony do 360 x 97 j. i wysrodkowany
    /// w kartuszu (MarginLeft 50 -> 0, MarginTop 100 -> 108); kute naroza czarnego zelaza (menu_corner_*, 48 j.) w czterech rogach pasa;
    /// separatory opcji - mosiezna kreska 1 j. wygaszona ku koncom (menu_sep) w polowie odstepu miedzy opcjami (nad kazda opcja poza pierwsza);
    /// w dolnej pustce pod lista - rycina: medalion w reliefie (menu_emblem: Zelazny Tron na wachlarzu mieczy w pierscieniu z nitami, swiatlo
    /// z lewej-gory, przetarte zloto na wypuklosciach; do 240 j.) - tylko gdy zmierzona pustka pod ostatnia opcja ma ponad 260 j.
    /// 299r3 (kryt-r2 R2-26): herb ROT 320 x 86 j. (miecz wystawal z kartusza 400 x 132 j.) - 40 j. od bokow kartusza; najechanie opcji - mosiezna
    /// listwa (menu_hbar: dwie kreski 1 j. z rombem i ciepla poswiata, 340 x 40 j.) widoczna przy stanie Hovered/Pressed przycisku opcji
    /// (MenuFrame co klatke); pas symetryczny - szyna zelaza z mosiezna listwa i nitami takze z lewej (menu_strip), kute naroza 64 j. (byly 48 j.);
    /// log startowy modow (dziennik gry - ChatLogWidget warstwy globalnej: CrashScribe, RBM, Diplomacy, Dismemberment) w menu glownym nad prawym
    /// dolnym rogiem sceny (HorizontalAlignment Right, 24 j. od prawej, 72 j. nad dolem - nad numerem wersji), nie na panelu menu; po wyjsciu
    /// z menu glownego (albo Off) marginesy i wyrownanie gry z powrotem (MapChatLog rusza dziennik tylko na mapie kampanii).
    /// 299r4 (kryt-r3 R3-31): herb 300 x 81 j. (miecz z dala od nitow kartusza), dolne kute naroza 16 j. nad dolem ekranu (pas wystaje pod ekran -
    /// naroza byly uciete), listwa najechania takze przy IsHovered/IsPressed przycisku.
    /// </summary>
    internal static partial class Skin299New
    {
        private const string MenuStripSprite = "General\\InitialMenu\\main_menu_texture";
        private const string MenuLogoSprite = "General\\InitialMenu\\main_menu_logo";
        private static readonly string[] MenuText = { "InitialMenuButtonBrush" };
        private static readonly string[] MenuHover = { "HoverIndicatorBrush", "HoverIndicatorBrushFlipped" };
        private static readonly List<Widget> _menuWalk = new List<Widget>();
        private static ScreenBase _menuTop;
        private static int _menuSearchAt;

        private static void MenuTick(ScreenBase top)
        {
            var v = _menu;
            var c = v.C;
            if (c.Dead) return;
            // drzewo zywe (takze pod ekranem opcji/zapisow nad menu) - dalej ten sam znacznik
            if (c.HasTree && c.Mark != null && c.LayerLive() && c.Alive(c.Mark))
            {
                Run(v, c.Owner, c.Layer, c.Mark, null, ApplyMenu);
                return;
            }
            GauntletLayer layer = null;
            Widget mark = null;
            // szukamy tylko na ekranie menu glownego (typ ...InitialScreen), najwyzej co 1 s albo przy zmianie ekranu
            if (top != null && top.GetType().Name.IndexOf("InitialScreen", StringComparison.Ordinal) >= 0
                && (!ReferenceEquals(top, _menuTop) || unchecked(Environment.TickCount - _menuSearchAt) >= 1000))
            {
                _menuTop = top;
                _menuSearchAt = Environment.TickCount;
                var ls = top.Layers;
                for (int i = 0; ls != null && i < ls.Count && mark == null; i++)
                {
                    var g = ls[i] as GauntletLayer;
                    var root = g != null && g.UIContext != null ? g.UIContext.Root : null;
                    if (root == null) continue;
                    Walk(root, _menuWalk, 3000);
                    for (int k = 0; k < _menuWalk.Count; k++)
                        if (string.Equals(SpriteName(_menuWalk[k]), MenuStripSprite, StringComparison.Ordinal)) { mark = _menuWalk[k]; layer = g; break; }
                }
                _menuWalk.Clear();
            }
            if (mark == null)
            {
                if (c.HasTree || c.HasRecords) Drop(v, v.Name + " zamkniete");
                return;
            }
            if (Art() == null) return;
            Run(v, top, layer, mark, null, ApplyMenu);
        }

        private static void ApplyMenu(Scr624Ctx c)
        {
            var a = Art();
            var strip = c.Mark;
            if (a == null || strip == null) return;
            var tex = a.Get("menu_strip");
            if (tex == null) { c.Miss("obrazek menu_strip"); return; }
            c.PutSpr(strip, tex);
            c.Put(strip, F624.Alpha, 1f);
            c.Put(strip, F624.ColF, 1f);

            // cien szyny na scenie (poza pasem - dziecko z ujemnym marginesem, bez myszy) i kreska pod herbem (herb ROT: 418x113 j., MarginTop 100)
            Own(strip, "menu_shadow", a.Get("menu_shadow"), SizePolicy.Fixed, 16f, SizePolicy.StretchToParent, 0f,
                HorizontalAlignment.Right, VerticalAlignment.Top, 0f, 0f, -16f);
            Own(strip, "menu_rule", a.Get("menu_rule"), SizePolicy.Fixed, 360f, SizePolicy.Fixed, 14f,
                HorizontalAlignment.Center, VerticalAlignment.Top, 50f, 238f, 0f);
            // recenzja 299r1 / kryt-a1 N1: kartusz pod herbem (herb ROT 418 x 113 j. od 100 j.) - ciemna skora w mosieznej obwodce, 400 x 132 j.
            // na srodku pasa bez szyny (431 j.); pierwsze dziecko pasa - pod herbem i napisami
            Own(strip, "menu_cartouche", a.Get("menu_cartouche"), SizePolicy.Fixed, 400f, SizePolicy.Fixed, 132f,
                HorizontalAlignment.Left, VerticalAlignment.Top, 22f, 90f, 0f);   // 299r2: srodek 222 j. = srodek herbu

            // 299r2-nowe: kute naroza pasa (pas ma MarginLeft -10 - lewe naroza 10 j. od lewej krawedzi pasa, prawe na szynie)
            Own(strip, "menu_corner_tl", a.Get("menu_corner_tl"), SizePolicy.Fixed, MenuCorner, SizePolicy.Fixed, MenuCorner, HorizontalAlignment.Left, VerticalAlignment.Top, 10f, 0f, 0f);
            Own(strip, "menu_corner_bl", a.Get("menu_corner_bl"), SizePolicy.Fixed, MenuCorner, SizePolicy.Fixed, MenuCorner, HorizontalAlignment.Left, VerticalAlignment.Bottom, 10f, 0f, 0f);
            Own(strip, "menu_corner_tr", a.Get("menu_corner_tr"), SizePolicy.Fixed, MenuCorner, SizePolicy.Fixed, MenuCorner, HorizontalAlignment.Right, VerticalAlignment.Top, 0f, 0f, 0f);
            Own(strip, "menu_corner_br", a.Get("menu_corner_br"), SizePolicy.Fixed, MenuCorner, SizePolicy.Fixed, MenuCorner, HorizontalAlignment.Right, VerticalAlignment.Bottom, 0f, 0f, 0f);

            var hover = a.Get("menu_hover");
            var sep = a.Get("menu_sep");
            Widget items = null;
            Walk(strip, _menuWalk, 3000);
            for (int i = 0; i < _menuWalk.Count; i++)
            {
                var w = _menuWalk[i];
                if (items == null && string.Equals(w.Id, "MenuItems", StringComparison.Ordinal)) items = w;
                if (!(w is BrushWidget) && string.Equals(SpriteName(w), MenuLogoSprite, StringComparison.Ordinal))
                {
                    // herb w obrysie kartusza (400 x 132 j. od 15/90 j. pasa; srodek kolumny 0..445 j. = 222 j.)
                    // 299r4 (R3-31): 300 x 81 j. - miecz (ok. 95% szerokosci herbu) ok. 40 j. od nitow kartusza, srodek kartusza 90 + 66 = 156 j.
                    c.Put(w, F624.SW, MenuLogoW);
                    c.Put(w, F624.SH, MenuLogoH);
                    c.Put(w, F624.ML, 0f);
                    c.Put(w, F624.MT, (float)Math.Round(156f - MenuLogoH / 2f));
                    continue;
                }
                var bw = w as BrushWidget;
                if (bw == null) continue;
                var game = c.GameBrush(bw);
                if (NamedAny(game, MenuText))
                {
                    var b = c.Own(bw);
                    if (b != null) InkOnLeather(b);
                }
                else if (hover != null && NamedAny(game, MenuHover))
                {
                    var b = c.Own(bw);
                    if (b != null) Scr624Ctx.LayerSprite(b, "Default", hover, true);
                }
            }
            _menuWalk.Clear();

            // separatory opcji: polowa odstepu (napis ma MarginBottom 20, opcje MarginTop/Bottom 16 - kreska 27 j. nad kolejna opcja)
            int n = items != null ? items.ChildCount : 0;
            if (sep != null)
                for (int i = 1; i < n; i++)
                {
                    var it = items.GetChild(i);
                    if (it != null && !Scr624Ctx.IsOurs(it))
                        Own(it, "menu_sep", sep, SizePolicy.Fixed, 300f, SizePolicy.Fixed, 2f, HorizontalAlignment.Center, VerticalAlignment.Top, 0f, -27f, 0f);
                }
            // 299r3: mosiezna listwa najechania pod napisem kazdej opcji (widocznosc - MenuFrame co klatke)
            var hbar = a.Get("menu_hbar");
            _menuItems = items;
            for (int i = 0; hbar != null && i < n; i++)
            {
                var it = items.GetChild(i);
                if (it == null || Scr624Ctx.IsOurs(it)) continue;
                Own(it, "menu_hbar", hbar, SizePolicy.Fixed, 340f, SizePolicy.Fixed, 40f, HorizontalAlignment.Center, VerticalAlignment.Top, 0f, -9f, 0f);
            }
            // rycina w dolnej pustce - pod kolumna opcji (srodek ok. 247 j. pasa). Recenzja 299r2: warunek liczby opcji (n <= 8) przepuszczal 8 opcji
            // (z "Continue" lista konczy sie ok. 840 j., medalion stal od 776 j.) - teraz zmierzony dol ostatniej opcji (polozenie + rozmiar + margines
            // 16 j. szablonu) i medalion tylko przy wolnym miejscu powyzej 260 j., wysrodkowany w pustce (najwyzej 240 j., min. 20 j. od opcji i dolu)
            MenuEmblem(c, strip, items, n, a.Get("menu_emblem"));
            MenuCornersBottom(c, strip);
        }

        private const float MenuLogoW = 300f, MenuLogoH = 81f;
        private const float MenuCornerGap = 16f;

        /// <summary>299r4 (R3-31): dolne kute naroza pasa 16 j. nad dolna krawedzia EKRANU - pas siega pod dol ekranu (naroza byly uciete).
        /// Wystawanie pasa = dol pasa (Geom624, px * K) - wysokosc ekranu w j. (ScreenHU); bez pomiaru - 16 j.</summary>
        private static void MenuCornersBottom(Scr624Ctx c, Widget strip)
        {
            float over = 0f;
            if (Geom624.Ok)
            {
                float sh = Geom624.SizeY(strip), scr = c.ScreenHU;
                if (sh > 0f && scr > 100f) over = (Geom624.PosY(strip) + sh) * c.K - scr;
            }
            float mb = (float)Math.Round(Math.Max(0f, MenuCornerGap + over));
            for (int i = 0; i < strip.ChildCount; i++)
            {
                var ch = strip.GetChild(i);
                if (ch == null || (ch.Id != OurId + "menu_corner_bl" && ch.Id != OurId + "menu_corner_br")) continue;
                if (ch.MarginBottom != mb) ch.MarginBottom = mb;
            }
        }

        private const float EmblemMinGap = 260f;
        private const float EmblemMax = 240f;

        private static void MenuEmblem(Scr624Ctx c, Widget strip, Widget items, int n, Sprite s)
        {
            if (strip == null || s == null) return;
            float gap = -1f;
            Widget last = null;
            for (int i = n - 1; i >= 0 && last == null; i--)
            {
                var it = items.GetChild(i);
                if (it != null && !Scr624Ctx.IsOurs(it) && it.IsVisible) last = it;
            }
            if (last != null && Geom624.Ok)
            {
                float k = c.K;
                float lastH = Geom624.SizeY(last), stripH = Geom624.SizeY(strip);
                if (lastH > 0f && stripH > 0f)
                {
                    float lastBottom = (Geom624.PosY(last) + lastH) * k + last.MarginBottom;
                    float stripBottom = (Geom624.PosY(strip) + stripH) * k;
                    gap = stripBottom - lastBottom;
                }
            }
            string id = OurId + "menu_emblem";
            Widget em = null;
            for (int i = 0; i < strip.ChildCount && em == null; i++)
            {
                var ch = strip.GetChild(i);
                if (ch != null && ch.Id == id) em = ch;
            }
            if (gap < EmblemMinGap)
            {
                if (em != null && em.IsVisible) em.IsVisible = false;   // nasz widzet - bez zapisu
                return;
            }
            float size = (float)Math.Floor(Math.Min(EmblemMax, gap - 40f));
            float mb = (float)Math.Floor((gap - size) / 2f);
            if (em == null)
            {
                Own(strip, "menu_emblem", s, SizePolicy.Fixed, size, SizePolicy.Fixed, size, HorizontalAlignment.Left, VerticalAlignment.Bottom,
                    247f - size / 2f, 0f, 0f, mb);
                return;
            }
            if (!em.IsVisible) em.IsVisible = true;
            if (em.SuggestedWidth != size) { em.SuggestedWidth = size; em.SuggestedHeight = size; em.MarginLeft = 247f - size / 2f; }
            if (em.MarginBottom != mb) em.MarginBottom = mb;
        }

        /// <summary>Nasz widzet-obrazek bez myszy jako PIERWSZE dziecko parent (pod trescia); ten sam klucz - ten sam widzet (przeglad nic nie dubluje).</summary>
        private static void Own(Widget parent, string key, Sprite s, SizePolicy wp, float w, SizePolicy hp, float h,
                                HorizontalAlignment ha, VerticalAlignment va, float ml, float mt, float mr, float mb = 0f)
        {
            if (parent == null || s == null) return;
            string id = OurId + key;
            for (int i = 0; i < parent.ChildCount; i++)
            {
                var ch = parent.GetChild(i);
                if (ch != null && ch.Id == id) return;
            }
            var x = new Widget(parent.Context)
            {
                Id = id, Sprite = s, DoNotAcceptEvents = true, DoNotPassEventsToChildren = true,
                WidthSizePolicy = wp, SuggestedWidth = w, HeightSizePolicy = hp, SuggestedHeight = h,
                HorizontalAlignment = ha, VerticalAlignment = va, MarginLeft = ml, MarginTop = mt, MarginRight = mr, MarginBottom = mb,
            };
            parent.AddChildAtIndex(x, 0);
            _menu.Own.Add(x);
        }

        // ------------------------------------------------------------ 299r3 (kryt-r2 R2-26): listwa najechania i log startowy

        private const float MenuCorner = 64f;      // kute naroza pasa (obrazek 128 px)
        private static Widget _menuItems;           // NavigatableListPanel MenuItems biezacego drzewa

        /// <summary>Co klatke: listwa najechania widoczna tylko przy opcji w stanie Hovered/Pressed (stan przycisku opcji z gry).</summary>
        private static void MenuFrame()
        {
            var c = _menu.C;
            var items = _menuItems;
            if (c.Dead || !c.HasTree || items == null) return;
            try
            {
                if (!c.Alive(items)) { _menuItems = null; return; }
                string id = OurId + "menu_hbar";
                for (int i = 0; i < items.ChildCount; i++)
                {
                    var it = items.GetChild(i);
                    if (it == null || Scr624Ctx.IsOurs(it)) continue;
                    Widget bar = null, btn = null;
                    for (int k = 0; k < it.ChildCount; k++)
                    {
                        var ch = it.GetChild(k);
                        if (ch == null) continue;
                        if (ch.Id == id) bar = ch;
                        else if (btn == null && ch is ButtonWidget) btn = ch;
                    }
                    if (bar == null) continue;
                    string st = btn != null ? btn.CurrentState : null;
                    // 299r4 (R3-31): takze IsHovered/IsPressed (stan przycisku bywa ustawiany dopiero w nastepnej klatce)
                    bool on = st == "Hovered" || st == "Pressed" || (btn != null && (btn.IsHovered || btn.IsPressed));
                    if (bar.IsVisible != on) bar.IsVisible = on;
                }
            }
            catch (Exception e) { Stumble("MenuFrame", e); }
        }

        // log startowy: ChatLogWidget warstwy globalnej dziennika gry
        private static Widget _chatW, _chatRoot;
        private static bool _chatMoved;
        private static HorizontalAlignment _chatHA;
        private static float _chatML, _chatMR, _chatMB;
        private static int _chatSearchAt;
        private const float ChatRight = 24f, ChatBottom = 72f;

        private static bool ChatAlive()
        {
            if (_chatW == null || _chatRoot == null) return false;
            Widget p = _chatW;
            for (int i = 0; i < 32 && p != null; i++, p = p.ParentWidget) if (ReferenceEquals(p, _chatRoot)) return true;
            return false;
        }

        /// <summary>ChatLogWidget w warstwach globalnych (ScreenManager._globalLayers) - najwyzej raz na sekunde.</summary>
        private static void ChatFind()
        {
            if (ChatAlive()) return;
            _chatW = null; _chatRoot = null; _chatMoved = false;
            if (unchecked(Environment.TickCount - _chatSearchAt) < 1000) return;
            _chatSearchAt = Environment.TickCount;
            if (!_fGlobalTried) FindGlobalLayer("-");
            if (_fGlobalLayers == null) return;
            var list = _fGlobalLayers.GetValue(null) as System.Collections.IEnumerable;
            if (list == null) return;
            foreach (var o in list)
            {
                var gl = o as GlobalLayer;
                var g = gl != null ? gl.Layer as GauntletLayer : null;
                var root = g != null && g.UIContext != null ? g.UIContext.Root : null;
                var w = root != null ? root.FindChild("ChatLogWidget", true) : null;
                if (w == null) continue;
                _chatW = w; _chatRoot = root;
                return;
            }
        }

        /// <summary>Menu glowne ROT ze skorka na wierzchu - dziennik gry nad prawym dolnym rogiem sceny; inaczej - uklad gry z powrotem.</summary>
        private static void MenuChatLog(ScreenBase top)
        {
            try
            {
                bool want = _menu.C.HasTree && !_menu.C.Dead && MenuOnTop(top);
                if (!want) { ChatLogRestore(); return; }
                ChatFind();
                var w = _chatW;
                if (w == null) return;
                if (!_chatMoved)
                {
                    _chatHA = w.HorizontalAlignment; _chatML = w.MarginLeft; _chatMR = w.MarginRight; _chatMB = w.MarginBottom;
                    _chatMoved = true;
                    Log.Info(P + "menu glowne: log startowy modow nad prawym dolnym rogiem sceny (dziennik gry " + _chatML.ToString("0") + "/" + _chatMB.ToString("0") + " j. -> prawa " + ChatRight.ToString("0") + "/" + ChatBottom.ToString("0") + " j.).");
                }
                if (w.HorizontalAlignment != HorizontalAlignment.Right) w.HorizontalAlignment = HorizontalAlignment.Right;
                if (w.MarginLeft != 0f) w.MarginLeft = 0f;
                if (w.MarginRight != ChatRight) w.MarginRight = ChatRight;
                if (w.MarginBottom != ChatBottom) w.MarginBottom = ChatBottom;
            }
            catch (Exception e) { Stumble("MenuChatLog", e); }
        }

        /// <summary>Menu glowne (InitialScreen) na wierzchu.</summary>
        private static bool MenuOnTop(ScreenBase top)
        {
            return top != null && top.GetType().Name.IndexOf("InitialScreen", StringComparison.Ordinal) >= 0;
        }

        /// <summary>Dziennik gry z powrotem w ukladzie prefabu (wyjscie z menu glownego, Off, potkniecia, wyjscie z gry).</summary>
        private static void ChatLogRestore()
        {
            if (!_chatMoved) return;
            _chatMoved = false;
            try
            {
                var w = _chatW;
                if (w == null || !ChatAlive()) return;
                w.HorizontalAlignment = _chatHA;
                w.MarginLeft = _chatML;
                w.MarginRight = _chatMR;
                w.MarginBottom = _chatMB;
            }
            catch (Exception e) { Log.Error("Skin299New.ChatLogRestore", e); }
        }
    }
}
