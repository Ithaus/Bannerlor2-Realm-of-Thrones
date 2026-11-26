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
    /// </summary>
    internal static partial class Skin299New
    {
        private const string MenuStripSprite = "General\\InitialMenu\\main_menu_texture";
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
                HorizontalAlignment.Left, VerticalAlignment.Top, 15f, 90f, 0f);

            var hover = a.Get("menu_hover");
            Walk(strip, _menuWalk, 3000);
            for (int i = 0; i < _menuWalk.Count; i++)
            {
                var bw = _menuWalk[i] as BrushWidget;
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
        }

        /// <summary>Nasz widzet-obrazek bez myszy jako PIERWSZE dziecko parent (pod trescia); ten sam klucz - ten sam widzet (przeglad nic nie dubluje).</summary>
        private static void Own(Widget parent, string key, Sprite s, SizePolicy wp, float w, SizePolicy hp, float h,
                                HorizontalAlignment ha, VerticalAlignment va, float ml, float mt, float mr)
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
                HorizontalAlignment = ha, VerticalAlignment = va, MarginLeft = ml, MarginTop = mt, MarginRight = mr,
            };
            parent.AddChildAtIndex(x, 0);
            _menu.Own.Add(x);
        }
    }
}
