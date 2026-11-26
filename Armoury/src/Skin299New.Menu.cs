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
            Own(strip, "menu_corner_tl", a.Get("menu_corner_tl"), SizePolicy.Fixed, 48f, SizePolicy.Fixed, 48f, HorizontalAlignment.Left, VerticalAlignment.Top, 10f, 0f, 0f);
            Own(strip, "menu_corner_bl", a.Get("menu_corner_bl"), SizePolicy.Fixed, 48f, SizePolicy.Fixed, 48f, HorizontalAlignment.Left, VerticalAlignment.Bottom, 10f, 0f, 0f);
            Own(strip, "menu_corner_tr", a.Get("menu_corner_tr"), SizePolicy.Fixed, 48f, SizePolicy.Fixed, 48f, HorizontalAlignment.Right, VerticalAlignment.Top, 0f, 0f, 0f);
            Own(strip, "menu_corner_br", a.Get("menu_corner_br"), SizePolicy.Fixed, 48f, SizePolicy.Fixed, 48f, HorizontalAlignment.Right, VerticalAlignment.Bottom, 0f, 0f, 0f);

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
                    c.Put(w, F624.SW, 360f);
                    c.Put(w, F624.SH, 97f);
                    c.Put(w, F624.ML, 0f);
                    c.Put(w, F624.MT, 108f);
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
            // rycina w dolnej pustce - pod kolumna opcji (srodek ok. 247 j. pasa). Recenzja 299r2: warunek liczby opcji (n <= 8) przepuszczal 8 opcji
            // (z "Continue" lista konczy sie ok. 840 j., medalion stal od 776 j.) - teraz zmierzony dol ostatniej opcji (polozenie + rozmiar + margines
            // 16 j. szablonu) i medalion tylko przy wolnym miejscu powyzej 260 j., wysrodkowany w pustce (najwyzej 240 j., min. 20 j. od opcji i dolu)
            MenuEmblem(c, strip, items, n, a.Get("menu_emblem"));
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
    }
}
