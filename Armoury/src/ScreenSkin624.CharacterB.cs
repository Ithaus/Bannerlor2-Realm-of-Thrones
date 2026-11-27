using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.GauntletUI.Layout;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;
using UiTex = TaleWorlds.TwoDimension.Texture;

namespace Armoury
{
    /// <summary>
    /// 299: grafika NOWEGO UKLADU EKRANU POSTACI w stylu B z Modules\Armoury\Images\Ekrany624\6_leather_iron\postacB (generator
    /// tools/stylB/postacB/postacB.py): atlas.png + manifest.json tego samego ksztaltu co podfoldery ScreenSkinAssets624 (atlas {x,y,w,h}, game_w/game_h,
    /// nine_slice, "file" - osobny plik: parch_fill, chamber_bg, chamber_arch). Wlasny wczytywacz, bo wspolna grafika ekranow (ScreenSkinAssets624) czyta
    /// dzis tylko folder 1_parchment, a folder stylu 6 dodaje inny zespol - jawne ladowanie z 6_leather_iron/postacB, niezalezne od wyboru folderu bazy.
    /// Tekstury w worku BarSkinAssets623 (LoadTex z walidacja bajtow - dysk C zeruje pliki). Brak pliku - log raz, ekran w wygladzie gry (bez wywrotki).
    /// </summary>
    internal sealed class ChAssetsB
    {
        internal const string Sub = "postacB";
        internal string Note = "";
        private string _dir;
        private readonly BarSkinAssets623 _bag = new BarSkinAssets623();
        private readonly Dictionary<string, ArmAtlasSprite623> _s = new Dictionary<string, ArmAtlasSprite623>(StringComparer.Ordinal);
        private readonly Dictionary<string, Dictionary<string, object>> _info = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        private readonly Dictionary<string, Sprite[]> _cut = new Dictionary<string, Sprite[]>(StringComparer.Ordinal);
        private readonly Dictionary<string, float[]> _cutSize = new Dictionary<string, float[]>(StringComparer.Ordinal);
        private readonly Dictionary<string, Color> _cols = new Dictionary<string, Color>(StringComparer.Ordinal);
        private readonly HashSet<string> _failed = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, KeyValuePair<UiTex, int[]>> _tex = new Dictionary<string, KeyValuePair<UiTex, int[]>>(StringComparer.Ordinal);

        internal static ChAssetsB Load(out string why)
        {
            why = null;
            string dir = StoryPictures.Dir(Path.Combine("Ekrany624", Path.Combine("6_leather_iron", Sub)));
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) { why = "brak katalogu " + dir; return null; }
            var a = new ChAssetsB { _dir = dir };
            try
            {
                string mf = Path.Combine(dir, "manifest.json");
                if (!File.Exists(mf)) { why = "brak manifest.json w " + dir; return null; }
                var root = MiniJson623.Parse(File.ReadAllText(mf, Encoding.UTF8)) as Dictionary<string, object>;
                var images = root != null ? MiniJson623.Obj(root, "images") : null;
                if (images == null) { why = "manifest.json bez 'images'"; return null; }
                var cols = MiniJson623.Obj(root, "colours");
                if (cols != null)
                    foreach (var kv in cols)
                    {
                        var s = kv.Value as string;
                        if (s == null || s.Length < 7 || s[0] != '#') continue;
                        try { a._cols[kv.Key] = Color.ConvertStringToColor(s.Length == 7 ? s + "FF" : s); } catch { }
                    }
                var at = MiniJson623.Obj(root, "atlas");
                if (at != null)
                {
                    int aw, ah;
                    var tex = BarSkinAssets623.LoadTex(a._bag, Path.Combine(dir, MiniJson623.Str(at, "file") ?? "atlas.png"), out aw, out ah, out why);
                    if (tex == null) { a.Release(); return null; }
                    a._tex[""] = new KeyValuePair<UiTex, int[]>(tex, new[] { aw, ah });
                }
                int n = 0;
                foreach (var kv in images)
                {
                    var img = kv.Value as Dictionary<string, object>;
                    if (img == null) continue;
                    a._info[kv.Key] = img;
                    n++;
                }
                foreach (var need in new[] { "frame_all", "parch_fill", "plate", "tile", "attr", "perk_brass" })
                    if (!a._info.ContainsKey(need)) { why = "manifest bez '" + need + "'"; a.Release(); return null; }
                why = null;
                a.Note = "Ekrany624/6_leather_iron/" + Sub + ": " + n + " obrazkow";
                return a;
            }
            catch (Exception e)
            {
                why = "blad " + e.GetType().Name + ": " + e.Message;
                a.Release();
                return null;
            }
        }

        internal Color Col(string name, Color def) { Color c; return _cols.TryGetValue(name, out c) ? c : def; }

        /// <summary>299r1b: rozmiar w jednostkach gry z manifestu (game_w/game_h) bez wczytywania obrazka.</summary>
        internal bool GameSize(string name, out float w, out float h)
        {
            w = h = 0f;
            Dictionary<string, object> img;
            if (string.IsNullOrEmpty(name) || !_info.TryGetValue(name, out img) || img == null) return false;
            object ow, oh;
            if (!img.TryGetValue("game_w", out ow) || !img.TryGetValue("game_h", out oh)) return false;
            try { w = Convert.ToSingle(ow, System.Globalization.CultureInfo.InvariantCulture); h = Convert.ToSingle(oh, System.Globalization.CultureInfo.InvariantCulture); }
            catch { return false; }
            return w > 0f && h > 0f;
        }

        internal ArmAtlasSprite623 Get(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            ArmAtlasSprite623 s;
            if (_s.TryGetValue(name, out s)) return s;
            if (_failed.Contains(name)) return null;
            UiTex tex; int tw, th; double x, y, w, h, gw, gh;
            if (!Rect(name, out tex, out tw, out th, out x, out y, out w, out h, out gw, out gh)) { _failed.Add(name); return null; }
            s = Sub2("arm299_" + name, tex, tw, th, x, y, w, h, gw, gh);
            _s[name] = s;
            return s;
        }

        internal Sprite[] Three(string name, out float l, out float r)
        {
            l = r = 0f;
            Sprite[] c;
            if (_cut.TryGetValue("3|" + name, out c)) { var sz = _cutSize["3|" + name]; l = sz[0]; r = sz[1]; return c; }
            if (_failed.Contains("3|" + name)) return null;
            UiTex tex; int tw, th; double x, y, w, h, gw, gh;
            Dictionary<string, object> ns;
            if (!Rect(name, out tex, out tw, out th, out x, out y, out w, out h, out gw, out gh) || (ns = MiniJson623.Obj(_info[name], "nine_slice")) == null || ns.ContainsKey("top"))
            { _failed.Add("3|" + name); return null; }
            double pl = MiniJson623.Num(ns, "left", 0), pr = MiniJson623.Num(ns, "right", 0), k = gw / w;
            l = (float)(pl * k); r = (float)(pr * k);
            string nm = "arm299_" + name;
            c = new Sprite[]
            {
                Sub2(nm + "_l", tex, tw, th, x, y, pl, h, l, gh),
                Sub2(nm + "_m", tex, tw, th, x + pl, y, w - pl - pr, h, Math.Max(1, gw - l - r), gh),
                Sub2(nm + "_r", tex, tw, th, x + w - pr, y, pr, h, r, gh),
            };
            _cut["3|" + name] = c;
            _cutSize["3|" + name] = new[] { l, r };
            return c;
        }

        internal Sprite[] Nine(string name, out float l, out float r, out float t, out float b)
        {
            l = r = t = b = 0f;
            Sprite[] c;
            if (_cut.TryGetValue("9|" + name, out c)) { var sz = _cutSize["9|" + name]; l = sz[0]; r = sz[1]; t = sz[2]; b = sz[3]; return c; }
            if (_failed.Contains("9|" + name)) return null;
            UiTex tex; int tw, th; double x, y, w, h, gw, gh;
            Dictionary<string, object> ns;
            if (!Rect(name, out tex, out tw, out th, out x, out y, out w, out h, out gw, out gh) || (ns = MiniJson623.Obj(_info[name], "nine_slice")) == null
                || !ns.ContainsKey("top") || !ns.ContainsKey("bottom"))
            { _failed.Add("9|" + name); return null; }
            double pl = MiniJson623.Num(ns, "left", 0), pr = MiniJson623.Num(ns, "right", 0), pt = MiniJson623.Num(ns, "top", 0), pb = MiniJson623.Num(ns, "bottom", 0);
            double kx = gw / w, ky = gh / h;
            l = (float)(pl * kx); r = (float)(pr * kx); t = (float)(pt * ky); b = (float)(pb * ky);
            double mw = w - pl - pr, mh = h - pt - pb;
            string nm = "arm299_" + name;
            c = new Sprite[]
            {
                Sub2(nm + "_tl", tex, tw, th, x, y, pl, pt, l, t),
                Sub2(nm + "_t", tex, tw, th, x + pl, y, mw, pt, Math.Max(1, gw - l - r), t),
                Sub2(nm + "_tr", tex, tw, th, x + w - pr, y, pr, pt, r, t),
                Sub2(nm + "_l", tex, tw, th, x, y + pt, pl, mh, l, Math.Max(1, gh - t - b)),
                Sub2(nm + "_c", tex, tw, th, x + pl, y + pt, mw, mh, Math.Max(1, gw - l - r), Math.Max(1, gh - t - b)),
                Sub2(nm + "_r", tex, tw, th, x + w - pr, y + pt, pr, mh, r, Math.Max(1, gh - t - b)),
                Sub2(nm + "_bl", tex, tw, th, x, y + h - pb, pl, pb, l, b),
                Sub2(nm + "_b", tex, tw, th, x + pl, y + h - pb, mw, pb, Math.Max(1, gw - l - r), b),
                Sub2(nm + "_br", tex, tw, th, x + w - pr, y + h - pb, pr, pb, r, b),
            };
            _cut["9|" + name] = c;
            _cutSize["9|" + name] = new[] { l, r, t, b };
            return c;
        }

        private bool Rect(string name, out UiTex tex, out int tw, out int th, out double x, out double y, out double w, out double h, out double gw, out double gh)
        {
            tex = null; tw = th = 0; x = y = w = h = gw = gh = 0;
            Dictionary<string, object> img;
            if (!_info.TryGetValue(name, out img)) return false;
            var r = MiniJson623.Obj(img, "atlas");
            if (r != null)
            {
                KeyValuePair<UiTex, int[]> at;
                if (!_tex.TryGetValue("", out at)) return false;
                tex = at.Key; tw = at.Value[0]; th = at.Value[1];
                x = MiniJson623.Num(r, "x"); y = MiniJson623.Num(r, "y"); w = MiniJson623.Num(r, "w"); h = MiniJson623.Num(r, "h");
            }
            else
            {
                string file = MiniJson623.Str(img, "file");
                if (file == null) return false;
                KeyValuePair<UiTex, int[]> ft;
                if (!_tex.TryGetValue("file|" + file, out ft))
                {
                    int fw, fh; string why;
                    var t = BarSkinAssets623.LoadTex(_bag, Path.Combine(_dir, file), out fw, out fh, out why);
                    if (t == null) { Log.Info(ScreenSkin624.P + "postac B: obrazek '" + name + "' NIE wczytany - " + why + "."); return false; }
                    ft = new KeyValuePair<UiTex, int[]>(t, new[] { fw, fh });
                    _tex["file|" + file] = ft;
                }
                tex = ft.Key; tw = ft.Value[0]; th = ft.Value[1];
                x = 0; y = 0; w = tw; h = th;
            }
            gw = MiniJson623.Num(img, "game_w", w / 2); gh = MiniJson623.Num(img, "game_h", h / 2);
            return w > 0 && h > 0;
        }

        private static ArmAtlasSprite623 Sub2(string name, UiTex tex, int tw, int th, double x, double y, double w, double h, double gw, double gh)
        {
            var min = new Vec2((float)((x + 0.5) / tw), (float)((y + 0.5) / th));
            var max = new Vec2((float)((x + w - 0.5) / tw), (float)((y + h - 0.5) / th));
            return new ArmAtlasSprite623(name, tex, Math.Max(1, (int)Math.Round(gw)), Math.Max(1, (int)Math.Round(gh)), min, max);
        }

        internal void Release()
        {
            _bag.Release();
            _s.Clear(); _cut.Clear(); _cutSize.Clear(); _tex.Clear();
        }
    }

    /// <summary>299: nasze widzety ukladu B (obrazki z ChAssetsB) - ten sam rejestr tel co InsertBg/InsertBgSibling (Id ArmScr624_, znikaja przy
    /// przywroceniu i przy Prune), wiec cofanie i animacje jak w bazie.</summary>
    internal sealed partial class Scr624Ctx
    {
        /// <summary>Nasz widzet z obrazka B jako dziecko widzetu gry albo naszego. w/h &gt; 0 - rozmiar staly z wyrownaniem ha/va i marginesami;
        /// inaczej StretchToParent z marginesami. Rodzic ListPanel - odmowa (log raz). Ten sam klucz - ten sam widzet.</summary>
        internal Widget BInsert(Widget parent, string key, ChAssetsB a, string art, float ml, float mt, float mr, float mb, float alpha = 1f, int index = 0,
                                float w = 0f, float h = 0f, HorizontalAlignment ha = HorizontalAlignment.Left, VerticalAlignment va = VerticalAlignment.Top)
        {
            if (parent == null || a == null) return null;
            if (parent is ListPanel) { Miss("tlo B '" + key + "' w ListPanel " + (parent.Id ?? "-")); return null; }
            Bg b;
            if (_bgs.TryGetValue(key, out b) && b.W != null && ReferenceEquals(b.W.ParentWidget, parent) && !b.Sibling)
            {
                BLayout(b.W, ml, mt, mr, mb, w, h, ha, va);
                if (b.W.AlphaFactor != alpha) b.W.AlphaFactor = alpha;
                return b.W;
            }
            if (b != null) Detach(b.W);
            var nw = BBuild(parent.Context, a, art);
            if (nw == null) { Miss("obrazek B '" + art + "'"); _bgs.Remove(key); return null; }
            nw.Id = OurPrefix + key;
            BLayout(nw, ml, mt, mr, mb, w, h, ha, va);
            nw.AlphaFactor = alpha;
            parent.AddChildAtIndex(nw, Math.Max(0, Math.Min(index, parent.ChildCount)));
            _bgs[key] = new Bg { W = nw, Parent = parent };
            Changes++;
            return nw;
        }

        /// <summary>299r5: gotowy nasz widzet (np. herb MaskedTextureWidget) wstawiony w parent pod index i zarejestrowany jak tlo (cofanie, Prune).</summary>
        internal bool BAdopt(Widget parent, string key, Widget w, int index)
        {
            if (parent == null || w == null || parent is ListPanel) return false;
            Bg b;
            if (_bgs.TryGetValue(key, out b) && b != null) Detach(b.W);
            w.Id = OurPrefix + key;
            parent.AddChildAtIndex(w, Math.Max(0, Math.Min(index, parent.ChildCount)));
            _bgs[key] = new Bg { W = w, Parent = parent };
            Changes++;
            return true;
        }

        /// <summary>Tlo B jako rodzenstwo widzetu gry (kopiuje uklad, przesuniecia animacji, rozmiar i alfe co klatke - Frame) - jak InsertBgSibling.</summary>
        internal Widget BInsertSibling(Widget target, string key, ChAssetsB a, string art, float pad = 0f, float alpha = 1f)
        {
            if (target == null || a == null) return null;
            var parent = target.ParentWidget;
            if (parent == null) return null;
            if (parent is ListPanel) { Miss("tlo-rodzenstwo B '" + key + "' (rodzic ListPanel)"); return null; }
            Bg b;
            if (_bgs.TryGetValue(key, out b) && b.W != null && ReferenceEquals(b.W.ParentWidget, parent) && b.Sibling && ReferenceEquals(b.Target, target))
            {
                b.W.Tag = pad;
                _bgAlpha[key] = alpha;
                int ti = parent.GetChildIndex(target), wi = parent.GetChildIndex(b.W);
                if (wi > ti) b.W.SetSiblingIndex(ti);
                return b.W;
            }
            if (b != null) Detach(b.W);
            var w = BBuild(parent.Context, a, art);
            if (w == null) { Miss("obrazek B '" + art + "'"); _bgs.Remove(key); return null; }
            w.Id = OurPrefix + key;
            w.Tag = pad;
            parent.AddChildAtIndex(w, parent.GetChildIndex(target));
            _bgs[key] = new Bg { W = w, Parent = parent, Target = target, Sibling = true };
            _bgAlpha[key] = alpha;
            CopyLayout(w, target, pad, alpha);
            Changes++;
            return w;
        }

        /// <summary>Nasz napis (TextWidget bez myszy) z klonem pedzla gry src: rozmiar, kolor, wyrownanie tekstu; cien/poswiata zdjete (pismo na
        /// pergaminie/mosiadzu), shade - ciemny obrys (jasne pismo na zelazie/skorze). Tekst ustawiany przez wywolujacego (BSetText).</summary>
        internal TextWidget BText(Widget parent, string key, Brush src, int size, Color col, float w, float h, HorizontalAlignment ha, VerticalAlignment va,
                                  float ml, float mt, float mr, float mb, TextHorizontalAlignment tha = TextHorizontalAlignment.Center, bool shade = false,
                                  bool serif = false)
        {
            if (parent == null || src == null) return null;
            if (parent is ListPanel) { Miss("napis B '" + key + "' w ListPanel"); return null; }
            Bg b;
            if (_bgs.TryGetValue(key, out b) && b.W is TextWidget && ReferenceEquals(b.W.ParentWidget, parent) && !b.Sibling)
            {
                BLayout(b.W, ml, mt, mr, mb, w, h, ha, va);
                if (serif) ScreenSkin624.ChBSerif(((TextWidget)b.W).ReadOnlyBrush);
                return (TextWidget)b.W;
            }
            if (b != null) Detach(b.W);
            var t = new TextWidget(parent.Context) { DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
            t.Id = OurPrefix + key;
            var br = src.Clone();
            _mine.Add(br);
            br.TextHorizontalAlignment = tha;
            br.TextVerticalAlignment = TextVerticalAlignment.Center;
            foreach (var st in br.Styles)
            {
                if (st == null) continue;
                st.FontSize = size;
                st.FontColor = col;
                st.TextGlowRadius = 0f;
                st.TextBlur = 0f;
                st.TextShadowOffset = shade ? 1f : 0f;
                st.TextOutlineAmount = shade ? 0.1f : 0f;
                if (shade) st.TextOutlineColor = new Color(0f, 0f, 0f, 1f);
                st.TextAlphaFactor = 1f;
            }
            if (serif) ScreenSkin624.ChBSerif(br);
            t.Brush = br;
            BLayout(t, ml, mt, mr, mb, w, h, ha, va);
            parent.AddChild(t);
            _bgs[key] = new Bg { W = t, Parent = parent };
            Changes++;
            return t;
        }

        private static FieldInfo _fBOrig;
        private static bool _fBOrigTried;

        /// <summary>299r1: pedzel PRZYPISANY widzetowi (pole BrushWidget._originalBrush; getter Brush oddaje klon) - null, gdy pola brak.</summary>
        internal static Brush AssignedBrush(BrushWidget w)
        {
            if (w == null) return null;
            if (!_fBOrigTried)
            {
                _fBOrigTried = true;
                _fBOrig = typeof(BrushWidget).GetField("_originalBrush", BindingFlags.Instance | BindingFlags.NonPublic);
                if (_fBOrig != null && _fBOrig.FieldType != typeof(Brush)) _fBOrig = null;
            }
            try { return _fBOrig != null ? _fBOrig.GetValue(w) as Brush : w.ReadOnlyBrush; } catch { return null; }
        }

        internal static void BSetText(TextWidget t, string s)
        {
            if (t == null) return;
            if (!string.Equals(t.Text, s, StringComparison.Ordinal)) t.Text = s ?? "";
        }

        private static void BLayout(Widget w, float ml, float mt, float mr, float mb, float sw, float sh, HorizontalAlignment ha, VerticalAlignment va)
        {
            if (sw > 0f)
            {
                if (w.WidthSizePolicy != SizePolicy.Fixed) w.WidthSizePolicy = SizePolicy.Fixed;
                if (w.SuggestedWidth != sw) w.SuggestedWidth = sw;
                if (w.HorizontalAlignment != ha) w.HorizontalAlignment = ha;
            }
            else if (w.WidthSizePolicy != SizePolicy.StretchToParent) w.WidthSizePolicy = SizePolicy.StretchToParent;
            if (sh > 0f)
            {
                if (w.HeightSizePolicy != SizePolicy.Fixed) w.HeightSizePolicy = SizePolicy.Fixed;
                if (w.SuggestedHeight != sh) w.SuggestedHeight = sh;
                if (w.VerticalAlignment != va) w.VerticalAlignment = va;
            }
            else if (w.HeightSizePolicy != SizePolicy.StretchToParent) w.HeightSizePolicy = SizePolicy.StretchToParent;
            Margins(w, ml, mt, mr, mb);
        }

        /// <summary>Widzet z obrazka B: "sheet:&lt;rama&gt;" - arkusz (pergamin parch_fill pod rama 9 wycinkow; rama z cieniem 6 j. poza prostokatem),
        /// "room" - komnata (tlo sceny, ostroluk, kuty cokol 40 j. przy dole), inaczej 9 wycinkow / 3 wycinki / jeden obrazek.</summary>
        internal static Widget BBuild(UIContext ctx, ChAssetsB a, string art)
        {
            if (a == null || ctx == null || art == null) return null;
            float l, r, t, b;
            if (art.StartsWith("sheet:", StringComparison.Ordinal))
            {
                // 299r1: "sheet:<rama>:<pergamin>" - pergamin arkusza w natywnej 4K z winieta wpieczona (parch_left / parch_center); bez - parch_fill
                string fn = art.Substring(6), pn = "parch_fill";
                int colon = fn.IndexOf(':');
                if (colon > 0) { pn = fn.Substring(colon + 1); fn = fn.Substring(0, colon); }
                var fr = a.Nine(fn, out l, out r, out t, out b);
                var parch = a.Get(pn) ?? a.Get("parch_fill");
                if (fr == null || parch == null) return null;
                var box = new Widget(ctx) { DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
                box.AddChild(new Widget(ctx)
                {
                    Sprite = parch, DoNotAcceptEvents = true, DoNotPassEventsToChildren = true, WidthSizePolicy = SizePolicy.StretchToParent,
                    HeightSizePolicy = SizePolicy.StretchToParent, MarginLeft = 8, MarginTop = 8, MarginRight = 8, MarginBottom = 8,
                });
                var f = Slices9(ctx, fr, l, r, t, b);
                f.WidthSizePolicy = SizePolicy.StretchToParent; f.HeightSizePolicy = SizePolicy.StretchToParent;
                f.MarginLeft = -6; f.MarginTop = -6; f.MarginRight = -6; f.MarginBottom = -6;
                box.AddChild(f);
                return box;
            }
            if (art == "room")
            {
                var bg = a.Get("chamber_bg");
                var arch = a.Nine("chamber_arch", out l, out r, out t, out b);
                if (bg == null || arch == null) return null;
                var box = new Widget(ctx) { DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
                box.AddChild(new Widget(ctx)
                {
                    Sprite = bg, DoNotAcceptEvents = true, DoNotPassEventsToChildren = true, WidthSizePolicy = SizePolicy.StretchToParent,
                    HeightSizePolicy = SizePolicy.StretchToParent, MarginLeft = 8, MarginTop = 8, MarginRight = 8, MarginBottom = 8,
                });
                var ar = Slices9(ctx, arch, l, r, t, b);
                ar.WidthSizePolicy = SizePolicy.StretchToParent; ar.HeightSizePolicy = SizePolicy.StretchToParent;
                box.AddChild(ar);
                var pl = a.Three("plinth", out l, out r);
                if (pl != null)
                {
                    var p = Slices3(ctx, pl, l, r);
                    p.WidthSizePolicy = SizePolicy.StretchToParent; p.HeightSizePolicy = SizePolicy.Fixed; p.SuggestedHeight = 40f;
                    p.VerticalAlignment = VerticalAlignment.Bottom; p.MarginLeft = 12; p.MarginRight = 12; p.MarginBottom = 12;
                    box.AddChild(p);
                }
                return box;
            }
            var n9 = a.Nine(art, out l, out r, out t, out b);
            if (n9 != null) return Slices9(ctx, n9, l, r, t, b);
            var n3 = a.Three(art, out l, out r);
            if (n3 != null) return Slices3(ctx, n3, l, r);
            var one = a.Get(art);
            if (one == null) return null;
            return new Widget(ctx) { Sprite = one, DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
        }
    }

    /// <summary>
    /// 299 - EKRAN POSTACI W STYLU B (nowy uklad z makiety ozdoby291/makieta-postac.jpg, plan b299/postac.md). Dziala, gdy pasek mapy jest w rodzinie B
    /// (styl 6-9: StylB299.IsB(MapBarSkin623.Wanted) - ChIsStyleB); styl 1 dalej rysuje
    /// ScreenSkin624.Character.cs (290). Tylko zmiany w czasie dzialania z zapisem (Put/PutSpr/PutMember/Own - Scr624Ctx), nasze widzety-tla i napisy
    /// z Id ArmScr624_; RestoreAll = wyglad gry. Wspolrzedne w j. 1920x1080 (makieta), liczone wzgledem rodzicow jak w 290:
    ///  - tlo: Backdrop bazy (skora B z folderu stylu - baza), komnata (tlo sceny + ostroluk + cokol) w korzeniu prefabu POD modelem, rama komnaty
    ///    (zelazo 15 j., kute naroza w kazdym rogu - frame_all) NAD modelem (cien modelu nie wychodzi na skore), oba W-392..W-16 x 152..dol arkuszy;
    ///  - lewa karta: arkusz B jako rodzenstwo karty (jedzie z animacja wysuwania), tabliczka SKILLS na ramie, liczniki ATTR./FOCUS lustrzanie
    ///    (os y 98), plytki atrybutow 54x106, kafle 149x106 w siatce 161x114 (DefaultCell* z zapisem, oba warianty 6/7 wierszy);
    ///  - srodek: arkusz B 648..W-408 jako dziecko srodka gry (jedzie z animacja), tytul umiejetnosci na tabliczce (napis gry ukryty, nasz napis
    ///    przepisywany co klatke), ikona 140 w ramie z gwozdziami, efekty obok ikony (co klatke, granica y 340), plansza perkow 675..W-434 od y 394
    ///    (loze, mosiezna linia postepu, igla, grot limitu, tarcze perkow wedlug stanu - pedzel na nowo po kazdej zmianie stanu), tabliczka poziomu
    ///    za liczba (co klatke), pasek XP 320x20 (y 704), przerywniki, oczka Focus 28 j. i okragly "+";
    ///  - gora: tabliczka imienia 500x46, pieczec wosku z poziomem, medaliony strzalek, pasek XP 448x26 w kutej obudowie z lancuchami;
    ///  - prawa kolumna: model PX/PY (rozmiar tableau bez zmian - kadr kamery), cechy w mosieznych krazkach (rzad przy zworniku; >= 3 cechy nizej,
    ///    na srodku), Party Role na tabliczce na cokole, lista rol nad cokolem; zakladki BK nad komnata (szerokosc wg napisow, suma 376);
    ///  - przyciski Cancel | Done | Reset w dolnym pasie miedzy czesciami paska mapy (gdy pasek zostawia wneke >= 560 j.), inaczej nad linia
    ///    na srodku arkusza; okna (atrybut, Education, Faith) na arkuszu B z rama, przyciski na tabliczkach.
    /// Grafika: Images/Ekrany624/6_leather_iron/postacB (tools/stylB/postacB/postacB.py). Zdjecia: StewardReport618.Scr624Character.cs.
    /// </summary>
    internal static partial class ScreenSkin624
    {
        /// <summary>299: styl B = pasek mapy w stylu 6 (ten sam klucz MCM MapBarStyle623, ktory dzis wybiera styl ekranow). Nazwa z prefiksem Ch -
        /// rownolegle zespoly moga dodac ogolne IsStyleB w bazie (bez kolizji nazw przy scalaniu).</summary>
        internal static bool ChIsStyleB() { return StylB299.IsB(MapBarSkin623.Wanted); }   // 299r1: rodzina B (6..9)

        // ------------------------------------------------------------ stale ukladu B (j. 1920x1080, makieta-postac.jpg)
        private const float BLeftX = 16f, BLeftW = 608f, BLeftY = 56f, BCenterX = 648f, BCenterRight = 408f, BCenterY = 136f, BSheetBottom = 954f;
        private const float BRoomLeft = 392f, BRoomRight = 16f, BRoomTop = 152f, BTabTop = 106f, BTabH = 44f, BRowPitch = 114f, BCellW = 161f, BCellH = 114f;
        private const float BSkillsPlateY = 16f;   // 299r4 (R3-68): gora tabliczki SKILLS od gory karty (dol 16 j. nad siatka)
        private const float BLvlAbove = 29f;   // 299r2: srodek liczby poziomu nad gora planszy perkow (makieta 365 vs 394)
        private const float BIconX = 686f, BIconY = 168f, BTextX = 862f, BPerkX = 675f, BPerkRight = 434f, BPerkY = 394f, BPerkH = 206f;
        private const float BXpSkillY = 704f, BLrY = 778f, BFocusHeadY = 824f, BEyeY = 883f, BEffMaxY = 340f, BTopXpY = 100f, BButtonsW = 538f;

        private static readonly Color BInk = Color.ConvertStringToColor("#24180CFF"), BInkBody = Color.ConvertStringToColor("#3A2A16FF"),
                                      BInkHead = Color.ConvertStringToColor("#2A1A0AFF"), BInkFaded = Color.ConvertStringToColor("#4F3C26FF"),
                                      BInkNum = Color.ConvertStringToColor("#3A2A1AFF"), BInkLabel = Color.ConvertStringToColor("#5A4128FF"),
                                      BOnIron = Color.ConvertStringToColor("#E6D2A0FF"), BOnIronNum = Color.ConvertStringToColor("#E8C870FF"),
                                      BOnWax = Color.ConvertStringToColor("#F4E6C8FF"), BXpText = Color.ConvertStringToColor("#F4EAD0FF"),
                                      BBrassSep = Color.ConvertStringToColor("#8A6A30FF"), BTileName = Color.ConvertStringToColor("#3E2A12FF"),
                                      BIconLight = Color.ConvertStringToColor("#E8C870FF"), BIconDim = Color.ConvertStringToColor("#A08850FF"),
                                      BRoleText = Color.ConvertStringToColor("#24160AFF"), BBtnText = Color.ConvertStringToColor("#EAD6A2FF"),
                                      BBtnTextOff = Color.ConvertStringToColor("#8A7656FF");

        // ------------------------------------------------------------ grafika B (raz na sesje stylu B; zwalniana, gdy ekran postaci bez stylu B)
        private static ChAssetsB _chBA;
        private static bool _chBAFail;

        private static ChAssetsB ChBAssets()
        {
            if (_chBA != null) return _chBA;
            if (_chBAFail) return null;
            string why;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            var a = ChAssetsB.Load(out why);
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (a == null)
            {
                _chBAFail = true;
                Log.Info(P + "postac B: grafika NIE wczytana - " + why + "; ekran postaci w wygladzie gry.");
                return null;
            }
            _chBA = a;
            Log.Info(P + "postac B: grafika wczytana - " + a.Note + ", " + ms.ToString("0") + " ms.");
            return a;
        }

        private static void ChBRelease(string why)
        {
            if (_chBA == null) { _chBAFail = false; return; }
            try { _chBA.Release(); } catch { }
            _chBA = null;
            _chBAFail = false;
            Log.Info(P + "postac B: grafika zwolniona (" + why + ").");
        }

        // ------------------------------------------------------------ widzety B (przeglad co 0,5 s, po ChScan)
        private static int _chBScanAt = -1;
        private static Widget _chBStick, _chBLimit, _chBHeadText, _chBFocusTitle, _chBLrText, _chBLevelBox, _chBLevelText, _chBTraits, _chBTraitsList,
                              _chBXpFillBar, _chBXpFillParent, _chBXpContainer, _chBSkFillParent, _chBSkText, _chBAddCont, _chBAddBg, _chBPtsRow, _chBDropBox,
                              _chBDropList, _chBTitleRow, _chBTitleName, _chBTitleAttr, _chBProps, _chBPtsL, _chBPtsR, _chBNumL, _chBNumR, _chBRoleTitle,
                              _chBRoleStats, _chBEffectsList, _chBPerksList;
        private static readonly List<Widget> _chBPerks = new List<Widget>(), _chBWalk = new List<Widget>(), _chBAttrWrap = new List<Widget>(),
                                             _chBTraitTitle = new List<Widget>();
        private static readonly Dictionary<Widget, int> _chBPerkState = new Dictionary<Widget, int>();
        private static readonly List<TextWidget> _chBTitleAttrs = new List<TextWidget>();   // 299r1: oba napisy atrybutu wiersza tytulu gry
        private static TextWidget _chBTitleText, _chBSkillsText, _chBRoleText, _chBFocusText, _chBAttrLbl, _chBFocusLbl;
        private static Widget _chBLvlPlate;
        private static string _chBTitleSrcA, _chBTitleSrcB, _chBTitleRaw0, _chBTitleRaw1;
        private static float _bCellH = BCellH;   // 299r1: wysokosc komorki siatki umiejetnosci (z liczby rzedow)
        private static float _bK = 1f, _bW = 1920f, _bH = 1080f, _bSB = BSheetBottom, _bLc = 650f, _bWc = 0f, _bSc = 1080f;
        private static bool _bInBar;
        private static float _bGapC;

        private static void ChBForget()
        {
            _chBScanAt = -1;
            ChBEduUnflip();   // 299r2: stosy okna Education BK wracaja do ukladu gry
            ChBFadeEnd();     // 299r3: alfa wejscia wraca do wartosci gry
            _chBRoomW = _chBRoomFrameW = null;
            _chBBan.Clear(); _chBHeroBan = null; _chBEduFitPop = null;   // 299r5
            _chBPn.Clear(); _chBBookSellers.Clear(); _chBCaps.Clear(); _chBTabs.Clear(); _chBDropOpenH = -1f;   // 299r3b
            _chBPeopleDirty.Clear();
            _chBStick = _chBLimit = _chBHeadText = _chBFocusTitle = _chBLrText = _chBLevelBox = _chBLevelText = _chBTraits = _chBTraitsList = null;
            _chBXpFillBar = _chBXpFillParent = _chBXpContainer = _chBSkFillParent = _chBSkText = _chBAddCont = _chBAddBg = _chBPtsRow = _chBDropBox = null;
            _chBDropList = _chBTitleRow = _chBTitleName = _chBTitleAttr = _chBProps = _chBPtsL = _chBPtsR = _chBNumL = _chBNumR = _chBRoleTitle = null;
            _chBRoleStats = _chBEffectsList = _chBPerksList = _chBAttrAdd = null;
            _chBPerks.Clear(); _chBWalk.Clear(); _chBAttrWrap.Clear(); _chBTraitTitle.Clear(); _chBPerkState.Clear(); _chBPerkWant.Clear(); _chBRod.Clear(); _chBTitleAttrs.Clear();
            _chBRodHost = null; _chBRodKeys.Clear();   // 299r5b
            _chBTitleText = _chBSkillsText = _chBRoleText = _chBFocusText = _chBAttrLbl = _chBFocusLbl = null;
            _chBLvlPlate = null;
            _chBTitleSrcA = _chBTitleSrcB = _chBRoleSrc = _chBTitleRaw0 = _chBTitleRaw1 = null;
            // autotest: rzeczy otwarte przez zdjecie zgasly z drzewem (_chBIntroWant zostaje - zdjecie wejscia czeka na nowe drzewo)
            _chBListOpen = _chBHintOn = false; _chBHint = null; _chBSearch = 0;
            _chBBarLogged = false;
            _chBPerkLogged = false; _chBPerkReady.Clear(); _chBPerkSet = 0;
            _chBLimPlate = null; _chBLimText = null; _chBLimVal = -1;
        }

        /// <summary>Recenzja 299: grafika B (ok. 30 MB) zwalniana, gdy ekranu postaci juz nie ma (Forget po zamknieciu, przykryciu, koniec gry) -
        /// zostaje tylko przy nowym drzewie tego samego ekranu (ponowne otwarcie przez autotest, przebudowa filmu). Ponowne otwarcie wczytuje od nowa.</summary>
        private static void ChBForgetAssets()
        {
            if (_chBA == null && !_chBAFail) return;
            bool still = false;
            try
            {
                var gsm = TaleWorlds.Core.Game.Current != null ? TaleWorlds.Core.Game.Current.GameStateManager : null;
                still = TaleWorlds.CampaignSystem.Campaign.Current != null && gsm != null && gsm.ActiveState is TaleWorlds.CampaignSystem.GameState.CharacterDeveloperState;
            }
            catch { still = false; }
            if (!still) ChBRelease("ekran postaci zamkniety");
        }

        private static void ChBScan(Scr624Ctx c)
        {
            if (_chBScanAt == c.Sweeps && _chMovie != null) return;
            _chBScanAt = c.Sweeps;
            ChBForgetFieldsOnly();   // stany perkow (_chBPerkState) zostaja - zmiana stanu wykrywana co klatke
            ChWalk(_chBWalk, _chMovie);
            for (int i = 0; i < _chBWalk.Count; i++)
            {
                var w = _chBWalk[i];
                string id = w.Id;
                if (id != null)
                    switch (id)
                    {
                        case "LearningLimitIndicator":
                            for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null && !Scr624Ctx.IsType(ch.GetType(), "HintWidget")) { _chBLimit = ch; break; } }
                            break;
                        case "DropdownContainerWidget": _chBDropBox = w; break;
                        case "PrimaryUsageSelectorList": if (_chBDropList == null) _chBDropList = w; break;
                        case "AddFocusPointContainer": _chBAddCont = w; break;
                        case "SkillPropertiesList": _chBProps = w; break;
                        case "PerksList":
                            // 299r2 (krytyka P4): okno BK EducationInspectPopup ma tez Id "PerksList" (3 perki) - wygrywalo ostatnie trafienie,
                            // tarcze B, preciki i stany szly do ukrytego okna, plansza ekranu zostawala w tarczach gry. Tylko lista pod paskiem perkow.
                            if (_chPerkBar != null ? Under(w, _chPerkBar) : _chBPerksList == null) _chBPerksList = w;
                            break;
                        case "SkillDescriptionAndEffects": _chBEffectsList = w; break;
                        case "CurrentLearningRateTextWidget": _chBLrText = w; break;
                        case "Traits": _chBTraits = w; break;
                        case "FillBarParent":
                            if (Under(w, _chLevelBg)) _chBXpFillParent = w; else if (Under(w, _chSkillBar)) _chBSkFillParent = w;
                            break;
                        case "ContainerWidget": if (Under(w, _chLevelBg)) _chBXpContainer = w; break;
                    }
                if (Scr624Ctx.IsType(w.GetType(), "PerkItemButtonWidget")) { if (_chPerkBar == null || Under(w, _chPerkBar)) _chBPerks.Add(w); }   // 299r2: bez perkow okna BK
                else if (Scr624Ctx.IsType(w.GetType(), "SkillPointsContainerListPanel") && _chFocus != null && Under(w, _chFocus)) _chBPtsRow = w.ParentWidget;
                else if (_chBXpFillBar == null && _chLevelBg != null && ReferenceEquals(w.ParentWidget, _chLevelBg) && Scr624Ctx.IsType(w.GetType(), "FillBarWidget")) _chBXpFillBar = w;
                var bw = w as BrushWidget;
                if (bw != null)
                {
                    string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                    if (bn == "CharacterDeveloper.RightPanel.Title.Text" && Under(w, _chLeft)) _chBHeadText = w;
                    else if (bn == "AddFocusButtonBrush") _chBAddBg = w;
                    else if (bn == "CharacterDeveloper.AddAttribute.Button") _chBAttrAdd = w;   // 299r2: "+" okna atrybutu
                    else if (bn == "CharacterDeveloper.LearningRate.Text" && _chFocus != null && Under(w, _chFocus) && w.Id != "CurrentLearningRateTextWidget") _chBFocusTitle = w;
                    else if (bn == "CharacterDeveloper.RightPanel.FreeFocus.Text.Prox" && Under(w, _chLeft))
                    {
                        Widget lp = w.ParentWidget;
                        for (int k = 0; k < 4 && lp != null && !(lp is ListPanel); k++) lp = lp.ParentWidget;
                        if (lp != null && lp.HorizontalAlignment == HorizontalAlignment.Right) { _chBNumR = w; _chBPtsR = lp; }
                        else if (lp != null) { _chBNumL = w; _chBPtsL = lp; }
                    }
                    else if (bn == "CharacterDeveloper.MainSkill.Name.Text" && _chTopList != null && Under(w, _chTopList) && w.ParentWidget is ListPanel && _chBTitleRow == null)
                    {
                        _chBTitleRow = w.ParentWidget; _chBTitleName = w;
                        _chBTitleAttrs.Clear();
                        for (int k = 0; k < w.ParentWidget.ChildCount; k++)
                        {
                            var t = w.ParentWidget.GetChild(k) as TextWidget;
                            if (t != null && Scr624Ctx.BaseName(c.GameBrush(t)) == "CharacterDeveloper.MainSkill.Attributes.Text") { if (_chBTitleAttr == null) _chBTitleAttr = t; _chBTitleAttrs.Add(t); }
                        }
                    }
                    continue;
                }
                var spr = c.OrigSprite(w);
                if (spr != null && ChShort(spr.Name) == "progress_bar_stick") _chBStick = w;
            }
            _chBWalk.Clear();
            ChBPrunePerkState();
            if (_chLevelIcon != null)
            {
                _chBLevelBox = _chLevelIcon.ParentWidget;
                if (_chBLevelBox != null)
                    for (int k = 0; k < _chBLevelBox.ChildCount; k++) if (_chBLevelBox.GetChild(k) is TextWidget) { _chBLevelText = _chBLevelBox.GetChild(k); break; }
            }
            if (_chSkillBar != null)
                for (int k = 0; k < _chSkillBar.ChildCount; k++) if (_chSkillBar.GetChild(k) is TextWidget) { _chBSkText = _chSkillBar.GetChild(k); break; }
            if (_chBTraits != null)
                for (int k = 0; k < _chBTraits.ChildCount; k++)
                {
                    var ch = _chBTraits.GetChild(k);
                    if (ch is TextWidget) _chBTraitTitle.Add(ch);
                    else if (ch is ListPanel) _chBTraitsList = ch;
                }
            if (_chRole != null)
                for (int k = 0; k < _chRole.ChildCount; k++)
                {
                    var ch = _chRole.GetChild(k);
                    if (ch is TextWidget && _chBRoleTitle == null) _chBRoleTitle = ch;
                    else if (ch is ListPanel) _chBRoleStats = ch;
                }
            for (int i = 0; i < _chAttrs.Count; i++)
            {
                var wrap = _chAttrs[i].ParentWidget != null ? _chAttrs[i].ParentWidget.ParentWidget : null;
                if (wrap != null && !_chBAttrWrap.Contains(wrap)) _chBAttrWrap.Add(wrap);
            }
        }

        private static readonly List<Widget> _chBPrune = new List<Widget>();

        /// <summary>Recenzja 299: pamiec stanow perkow tylko dla perkow obecnej planszy (PerksList) - perki poprzednio ogladanych umiejetnosci
        /// (gra buduje plansze od nowa) wypadaja przy przegladzie.</summary>
        private static void ChBPrunePerkState()
        {
            if (_chBPerkState.Count == 0) { _chBRod.Clear(); return; }
            _chBPrune.Clear();
            foreach (var kv in _chBPerkState) if (_chBPerksList == null || !ReferenceEquals(kv.Key.ParentWidget, _chBPerksList)) _chBPrune.Add(kv.Key);
            foreach (var kv in _chBRod) if (_chBPerksList == null || !ReferenceEquals(kv.Key.ParentWidget, _chBPerksList)) _chBPrune.Add(kv.Key);
            for (int i = 0; i < _chBPrune.Count; i++) { _chBPerkState.Remove(_chBPrune[i]); _chBPerkWant.Remove(_chBPrune[i]); _chBRod.Remove(_chBPrune[i]); }
            _chBPrune.Clear();
        }

        private static void ChBForgetFieldsOnly()
        {
            _chBStick = _chBLimit = _chBHeadText = _chBFocusTitle = _chBLrText = _chBLevelBox = _chBLevelText = _chBTraits = _chBTraitsList = null;
            _chBXpFillBar = _chBXpFillParent = _chBXpContainer = _chBSkFillParent = _chBSkText = _chBAddCont = _chBAddBg = _chBPtsRow = _chBDropBox = null;
            _chBDropList = _chBTitleRow = _chBTitleName = _chBTitleAttr = _chBProps = _chBPtsL = _chBPtsR = _chBNumL = _chBNumR = _chBRoleTitle = null;
            _chBRoleStats = _chBEffectsList = _chBPerksList = _chBAttrAdd = null;
            _chBPerks.Clear(); _chBAttrWrap.Clear(); _chBTraitTitle.Clear(); _chBTitleAttrs.Clear();
        }

        // ------------------------------------------------------------ geometria (j. ekranu)

        /// <summary>Wymiary ekranu, dol arkuszy i brzegi srodka gry. Dol arkuszy: makieta 954 przy 1080 (126 j. nad dolem), ale zawsze 24 j. nad
        /// linia paska; przyciski nad linia (pasek bez wneki) - arkusze koncza sie nad przyciskami. false - brak ukladu.</summary>
        private static bool ChBGeom(Scr624Ctx c)
        {
            _bK = ChK(c);
            _bW = c.ScreenWU; _bH = c.ScreenHU;
            if (!Geom624.Ok || _bW < 800f || _bH < 500f) { _bW = 1920f; _bH = 1080f; return false; }
            _bSc = (float)Math.Round((BCenterX + _bW - BCenterRight) * 0.5f);
            ChBBarMode(c);
            float room = Math.Max(_bH - BSheetBottom, c.Line + 24f);
            if (!_bInBar) room = Math.Max(room, c.Line + 6f + 56f + 10f);
            _bSB = (float)Math.Floor(Math.Max(BCenterY + 560f, _bH - room));
            _bWc = _chCenter != null ? Geom624.SizeX(_chCenter) * _bK : 0f;
            float wr = _chRightCol != null && Geom624.SizeX(_chRightCol) > 1f ? Geom624.SizeX(_chRightCol) * _bK : 255f;
            _bLc = _bW - wr - _bWc;
            _bSc = (float)Math.Round((BCenterX + _bW - BCenterRight) * 0.5f);
            return _bWc > 400f;
        }

        /// <summary>Przyciski w dolnym pasie, gdy pasek mapy zostawia miedzy czesciami wneke na 538 j. (+ 22 zapasu) - makieta: pas miedzy nawigacja
        /// i panelem liczb. Inaczej (pasek bez wneki, pasek gry, brak pomiaru) - nad linia na srodku arkusza (jak 290).</summary>
        private static void ChBBarMode(Scr624Ctx c)
        {
            _bInBar = false; _bGapC = _bSc;
            float lt, rt, lr, rl, h;
            bool got = MapBarSkin623.BarRects624(out lt, out rt, out lr, out rl, out h);
            float k = c.Ctx != null && c.Ctx.CustomInverseScale > 0f ? c.Ctx.CustomInverseScale : 1f;
            // 299r1: zdjecie - Done pod panelem liczb: pomiar paska brakowal (ekran postaci nad mapa), przyciski wracaly nad arkusz srodka,
            // a Done (ML 180 od Cancel) wchodzil pod panel liczb. Brak pomiaru jednej strony - polozenie z makiety (nawigacja do x 624,
            // panel liczb od W-708: ten sam uklad paska stylu B na kazdym ekranie 624).
            float l = got && lr > 0f ? lr * k : 624f, r = got && rl > 0f ? rl * k : _bW - 708f;
            // 299r2 (krytyka P1): pomiar prawej czesci dawal 1851/1926 j. (InfoBarWidget gry w stanie zwinietym / poza ekranem), a panel liczb
            // stylu B stoi od ok. W-730 j. - para Done/Reset wchodzila pod panel (na zdjeciu sam czerwony Cancel). Prawa krawedz wneki nie dalej
            // niz lewa krawedz panelu liczb stylu B (W-730); lewa - pomiar nawigacji (albo x 624 z makiety), tylko nie ujemna.
            // Przyczyna (do zespolu paska): BarRects624 w ekranach 624 bierze prawa czesc razem z ikona armii (MapGatherArmyButton, 1851).
            r = Math.Min(r, _bW - BBarPanelW);
            l = Math.Max(l, 0f);
            _bGapL = l; _bGapR = r;
            if (!_chBBarLogged)
            {
                _chBBarLogged = true;
                Log.Info(P + "postac B: pasek mapy - pomiar " + (got ? "tak" : "NIE") + " (lewa do " + (lr * k).ToString("0") + ", prawa od " + (rl * k).ToString("0")
                         + " j., panel liczb B od " + (_bW - BBarPanelW).ToString("0") + "), wneka " + l.ToString("0") + ".." + r.ToString("0") + " j. -> przyciski " + (r - l >= BButtonsW + BGapSpare ? "w pasie" : "nad linia") + ".");
            }
            if (r - l < BButtonsW + BGapSpare) return;
            _bInBar = true;
            _bGapC = (float)Math.Round((l + r) * 0.5f);
        }

        private static bool _chBBarLogged, _chBPerkLogged;
        private static float _bGapL, _bGapR;
        private static bool _chBGapLogged;
        private const float BGapSpare = 10f;   // 299r2: zapas wneki ponad szerokosc przyciskow (bylo 22 - przy wnece 568 j. ledwo mijalo)
        private const float BBarPanelW = 730f;   // 299r2: szerokosc panelu liczb paska stylu B (od prawej krawedzi ekranu, zdjecia foto-r1c)

        private static float BX(Widget w) { return Geom624.PosX(w) * _bK; }
        private static float BY(Widget w) { return Geom624.PosY(w) * _bK; }
        private static float BSX(Widget w) { return Geom624.SizeX(w) * _bK; }
        private static float BSY(Widget w) { return Geom624.SizeY(w) * _bK; }

        /// <summary>Przesuniecie widzetu tak, by jego pozycja (z ukladu ostatniej klatki) trafila w cel: f = PX albo PY (albo margines liczony
        /// wprost), tolerancja 0,5 j. Tylko po animacji wejscia (uklad stoi).</summary>
        private static void BNudge(Scr624Ctx c, Widget w, F624 f, float cur, float want)
        {
            if (w == null || !c.IntroDone) return;
            float d = want - cur;
            if (Math.Abs(d) < 0.5f) return;
            float now = f == F624.PX ? w.PositionXOffset : f == F624.PY ? w.PositionYOffset : f == F624.MT ? w.MarginTop : f == F624.ML ? w.MarginLeft : 0f;
            c.Put(w, f, (float)Math.Round(now + d, 1));
        }

        private static bool BHasLayout(Widget w) { return w != null && Geom624.SizeX(w) > 0.5f && Geom624.SizeY(w) > 0.5f; }

        // ------------------------------------------------------------ wyglad B

        private static void ApplyCharacterB(Scr624Ctx c)
        {
            ChScan(c);
            if (_chMovie == null) return;
            var a = ChBAssets();
            if (a == null) return;
            ChBScan(c);
            bool geo = ChBGeom(c);
            if (_chPrefab != null && c.A != null) c.Backdrop(_chPrefab, 1);
            ChBTop(c, a);
            ChBLeft(c, a, geo);
            ChBCenter(c, a, geo);
            ChBRight(c, a, geo);
            ChBBk(c, a);
            ChBButtons(c, a, geo);
            ChBPopups(c, a);
            ChBDrop(c, a);
        }

        private static readonly Func<Widget, bool> _chBInkExcept = ChBInkExcept;

        /// <summary>InkPass w B: jak 290 + plytki atrybutow (jasne pismo na zelazie) i nasze widzety.</summary>
        private static bool ChBInkExcept(Widget w)
        {
            return ChInkExcept(w) || w.Id == "AttributesList";
        }

        private static string BUpper(string s)
        {
            return string.IsNullOrEmpty(s) ? "" : s.ToUpper(System.Globalization.CultureInfo.CurrentCulture);
        }

        // 299r3 (krytyka R2-47): kroj B - szeryfowy Galahad gry w wersalikach (kapitaliki makiety) zamiast czcionki ROT "Game of Thrones"
        // (ozdobne "O" z poprzeczka w nazwach kafli, atrybutach i napisie XP) i bezszeryfowej Fira w tytulach tabliczek. Galahad ma znak 183 (kropka
        // srodkowa) - tytul "ONE HANDED · VIG" jak na makiecie. Brak czcionki - zostaje kroj gry (log raz).
        private static TaleWorlds.TwoDimension.Font _chBSerifFont;
        private static bool _chBSerifTried;

        internal static TaleWorlds.TwoDimension.Font ChBSerifFont()
        {
            if (_chBSerifTried) return _chBSerifFont;
            _chBSerifTried = true;
            // 299r4 (R3-65): najpierw kapitaliki szeryfowe B (PismoFont - Palatino Bold jak makieta), bez nich Galahad gry
            _chBSerifFont = PismoFont();
            if (_chBSerifFont == null)
            {
                try { _chBSerifFont = UIResourceManager.FontFactory != null ? UIResourceManager.FontFactory.GetFont("Galahad") : null; }
                catch { _chBSerifFont = null; }
            }
            if (_chBSerifFont == null) Log.Info(P + "postac B: czcionki Galahad brak - napisy B w kroju gry.");
            return _chBSerifFont;
        }

        /// <summary>299r3: kroj szeryfowy B we wszystkich stylach pedzla (tylko nasz klon / nasz pedzel). true - cos zmieniono.</summary>
        internal static bool ChBSerif(Brush b)
        {
            var f = ChBSerifFont();
            if (b == null || f == null) return false;
            bool ch = false;
            foreach (var st in b.Styles) if (st != null && !ReferenceEquals(st.Font, f)) { st.Font = f; ch = true; }
            return ch;
        }

        /// <summary>299r3: szerokosc napisu w jednostkach pisma (metryka czcionki, rozmiar size) - do skracania podpisow z wielokropkiem.</summary>
        private static float ChBTextW(TaleWorlds.TwoDimension.Font f, string s, float size)
        {
            if (f == null || string.IsNullOrEmpty(s) || f.Size <= 0) return 0f;
            float w = 0f;
            for (int i = 0; i < s.Length; i++) { try { w += f.GetCharacterWidth(s[i], 0f); } catch { w += f.Size * 0.5f; } }
            return w * size / f.Size;
        }

        // ------------------------------------------------------------ gora

        private static void ChBTop(Scr624Ctx c, ChAssetsB a)
        {
            if (_chTopTabbar != null)
            {
                c.PutSpr(_chTopTabbar, null);
                float sw = _chTopTabbar.SuggestedWidth > 0f ? _chTopTabbar.SuggestedWidth : 887f, sh = _chTopTabbar.SuggestedHeight > 0f ? _chTopTabbar.SuggestedHeight : 156f;
                float side = (sw - 500f) * 0.5f;
                c.BInsert(_chTopTabbar, "b_name", a, "name_plate", side, 7f, side, Math.Max(0f, sh - 53f), 1f, 0);
            }
            else c.Miss("tabliczka imienia (tabbar_long)");
            if (_chDropdown != null) { c.Put(_chDropdown, F624.SW, 420f); c.Put(_chDropdown, F624.MT, 7f); }
            var btn = _chDropBtn as BrushWidget;
            if (btn != null) { var b = c.Own(btn); if (b != null) { Flat(b); Scr624Ctx.HideLayers(b); } }
            var nt = _chName as BrushWidget;
            if (nt != null) { var b = c.Own(nt); Scr624Ctx.Ink(b, BInk, 26); Unshade624(b); ChBSerif(b); ChBCaps(c, nt as TextWidget, "b_namecap", 26, BInk, false, null); }   // 299r3b: imie wersalikami (makieta)
            if (_chBLevelBox != null) { c.Put(_chBLevelBox, F624.SW, 50f); c.Put(_chBLevelBox, F624.SH, 50f); c.Put(_chBLevelBox, F624.ML, 10f); }
            if (_chLevelIcon != null)
            {
                c.PutSpr(_chLevelIcon, a.Get("seal"));
                c.Put(_chLevelIcon, F624.SW, 50f); c.Put(_chLevelIcon, F624.SH, 50f); c.Put(_chLevelIcon, F624.Alpha, 1f);
            }
            var lt = _chBLevelText as BrushWidget;
            if (lt != null)
            {
                c.Put(lt, F624.ML, 0f); c.Put(lt, F624.SW, 50f);
                var b = c.Own(lt);
                if (b != null) { Scr624Ctx.Ink(b, BOnWax, 18); if (b.TextHorizontalAlignment != TextHorizontalAlignment.Center) b.TextHorizontalAlignment = TextHorizontalAlignment.Center; }
            }
            ChBArrow(c, a, _chPrev, -1f);
            ChBArrow(c, a, _chNext, 1f);
            if (_chProgPanel != null)
            {
                c.PutSpr(_chProgPanel, null);
                // panel postepu gry 650x76 (y 74..150): obudowa 470x40 na osi y 100, lancuchy maestera 130x24 j. po bokach (x 584..710 i 1210..1336)
                c.BInsert(_chProgPanel, "b_casing", a, "casing", 90f, 6f, 90f, 30f, 1f, 0);
                // 299r3b (recenzja: lancuch na liczbie FOCUS x 584) - lancuch maestera jak na makiecie: od krawedzi karty (x 629) do obudowy (x 725), 96x24 j.
                c.BInsert(_chProgPanel, "b_chain_l", a, "chain_l", -6f, 14f, 560f, 38f, 1f, 0);
                c.BInsert(_chProgPanel, "b_chain_r", a, "chain_r", 560f, 14f, -6f, 38f, 1f, 0);
            }
            if (_chLevelBg != null)
            {
                c.PutSpr(_chLevelBg, a.Get("groove"));
                c.PutCol(_chLevelBg, Color.White);
                c.Put(_chLevelBg, F624.Alpha, 1f);
                c.Put(_chLevelBg, F624.SW, 448f); c.Put(_chLevelBg, F624.SH, 26f);
                if (BHasLayout(_chLevelBg)) BNudge(c, _chLevelBg, F624.PY, BY(_chLevelBg) + BSY(_chLevelBg) * 0.5f, BTopXpY);
            }
            if (_chBXpFillBar != null) { c.Put(_chBXpFillBar, F624.SW, 448f); c.Put(_chBXpFillBar, F624.SH, 26f); }
            if (_chBXpFillParent != null) { c.Put(_chBXpFillParent, F624.SW, 436f); c.Put(_chBXpFillParent, F624.SH, 18f); c.Put(_chBXpFillParent, F624.ML, 6f); c.Put(_chBXpFillParent, F624.MR, 6f); }
            if (_chXpFill != null) { c.PutSpr(_chXpFill, a.Get("fill_brass")); c.Put(_chXpFill, F624.SH, 18f); }   // szerokosc wypelnienia liczy FillBarWidget
            if (_chBXpContainer != null) c.Put(_chBXpContainer, F624.Alpha, 0f);
            if (_chXpGlow != null) c.PutSpr(_chXpGlow, null);
            var xpT = _chXpText as BrushWidget;
            if (xpT != null)
            {
                var xb = c.Own(xpT);
                Scr624Ctx.Ink(xb, BXpText, 17);
                // 299r3 (R2-47): napis XP mial pedzel GridSkillName.Text = czcionka ROT (male ozdobne cyfry ok. 11 px) - Galahad 17
                if (ChBSerif(xb)) ChRichFontRefresh(xpT);
                if (xb != null)
                    foreach (var st in xb.Styles)
                    {
                        if (st == null) continue;
                        if (st.TextAlphaFactor != 1f) st.TextAlphaFactor = 1f;
                        if (st.TextOutlineAmount < 0.12f) st.TextOutlineAmount = 0.12f;
                        st.TextOutlineColor = new Color(0f, 0f, 0f, 1f);
                    }
                if (BHasLayout(xpT)) BNudge(c, xpT, F624.PY, BY(xpT) + BSY(xpT) * 0.5f, BTopXpY);
            }
        }

        private static void ChBArrow(Scr624Ctx c, ChAssetsB a, Widget w, float side)
        {
            var bw = w as BrushWidget;
            if (bw == null) return;
            float px = c.Orig(bw, F624.PX);
            c.Put(bw, F624.PX, (px < 0f ? -1f : px > 0f ? 1f : side) * 232f);
            c.Put(bw, F624.SW, 40f); c.Put(bw, F624.SH, 40f); c.Put(bw, F624.MT, 10f);
            var b = c.Own(bw);
            // recenzja 299: Next (strona dodatnia) - obrazek w prawo (arrow_r), nie ten sam co Prev
            bool right = (px < 0f ? -1f : px > 0f ? 1f : side) > 0f;
            Sprite n = a.Get(right ? "arrow_r" : "arrow"), h = a.Get(right ? "arrow_rh" : "arrow_h");
            if (b == null || n == null) return;
            Flat(b);
            // 299r1: zdjecie - prawa strzalka nadal w lewo: pedzel Next gry ma HorizontalFlip (odbija nasz arrow_r) - w naszym klonie bez odbicia
            foreach (var l in b.Layers) if (l != null && l.HorizontalFlip) l.HorizontalFlip = false;
            foreach (var sty in b.Styles) { if (sty == null) continue; foreach (var l in sty.GetLayers()) if (l != null && l.HorizontalFlip) l.HorizontalFlip = false; }
            Scr624Ctx.LayerSprite(b, "Default", n, true);
            Scr624Ctx.LayerSprite(b, "Disabled", n, true);
            Scr624Ctx.StyleStates(b, "Default", n, h ?? n, n, null, null);
            LayerAlpha(b, "Disabled", "Disabled", 0.35f);
            LayerAlpha(b, "Disabled", "Default", 0.35f);
        }

        // ------------------------------------------------------------ lewa karta

        private static readonly Action<Scr624Ctx, Widget, int> _chBTileStyle = ChBTile;
        private static readonly Action<Scr624Ctx, Widget, int> _chBAttrStyle = ChBAttr;

        private static void ChBLeft(Scr624Ctx c, ChAssetsB a, bool geo)
        {
            var lp = _chLeft as BrushWidget;
            if (lp == null) return;
            var b = c.Own(lp);
            if (b != null) Scr624Ctx.HideLayers(b);
            c.Put(lp, F624.ML, BLeftX);
            c.Put(lp, F624.MT, BLeftY);
            if (geo) c.Put(lp, F624.MB, (float)Math.Ceiling(_bH - _bSB));
            var sheet = c.BInsertSibling(lp, "b_left", a, "sheet:frame_all:parch_left", 0f);
            if (_chLeftHead != null) { c.PutSpr(_chLeftHead, null); c.Put(_chLeftHead, F624.SH, 84f); }
            if (_chBHeadText != null) c.PutVis(_chBHeadText, false);
            if (sheet != null)
            {
                // 299r4 (R3-68: kartusz SKILLS uciety nad panelem, y 55): tabliczka w calosci NA karcie, w osi wiersza ATTR./FOCUS, dol 16 j. nad
                // siatka umiejetnosci (siatka od y karty + 66: 16 + 34 + 16)
                var plate = c.BInsert(sheet, "b_skills", a, "plate", 0f, BSkillsPlateY, 0f, 0f, 1f, 99, 220f, 34f, HorizontalAlignment.Center, VerticalAlignment.Top);
                var head = _chBHeadText as TextWidget;
                if (plate != null && head != null)
                {
                    _chBSkillsText = c.BText(plate, "b_skills_t", c.GameBrush(head), 21, BInk, 0f, 0f, HorizontalAlignment.Center, VerticalAlignment.Center, 12f, 2f, 12f, 0f, TextHorizontalAlignment.Center, false, true);
                    Scr624Ctx.BSetText(_chBSkillsText, BUpper(head.Text));
                }
            }
            // punkty atrybutow / focus: ikona na zewnatrz, liczba atramentem, etykieta do srodka (os y 98 = srodek naglowka 84 j.)
            if (_chBPtsL != null) c.Put(_chBPtsL, F624.ML, 36f);
            if (_chBPtsR != null) c.Put(_chBPtsR, F624.MR, 36f);
            ChBPointIcons(c, _chBPtsL);
            ChBPointIcons(c, _chBPtsR);
            Brush numBrush = null;
            foreach (var nw in new[] { _chBNumL, _chBNumR })
            {
                var t = nw as BrushWidget;
                if (t == null) continue;
                var nb = c.Own(t);
                Scr624Ctx.Ink(nb, BInkNum, 32);
                Unshade624(nb);
                if (numBrush == null) numBrush = c.GameBrush(t);
            }
            if (sheet != null && numBrush != null)
            {
                float ml = 106f, mr = 110f;
                // 299r1: zdjecie - "FOC" pod ikona: etykieta od skrajnej krawedzi CALEJ grupy (ikona + liczba; w prawej grupie gra kladzie ikone
                // przed liczba, wiec do srodka karty wystaje ikona), 8 j. odstepu
                Widget gl = BHasLayout(_chBPtsL) ? _chBPtsL : _chBNumL, gr = BHasLayout(_chBPtsR) ? _chBPtsR : _chBNumR;
                if (c.IntroDone && BHasLayout(gl) && BHasLayout(lp)) ml = (float)Math.Round(BX(gl) + BSX(gl) - BX(lp) + 8f);
                if (c.IntroDone && BHasLayout(gr) && BHasLayout(lp)) mr = (float)Math.Round(BX(lp) + BSX(lp) - BX(gr) + 8f);
                _chBAttrLbl = c.BText(sheet, "b_lbl_attr", numBrush, 16, BInkLabel, 90f, 20f, HorizontalAlignment.Left, VerticalAlignment.Top, ml, 32f, 0f, 0f, TextHorizontalAlignment.Left, false, true);
                _chBFocusLbl = c.BText(sheet, "b_lbl_focus", numBrush, 16, BInkLabel, 90f, 20f, HorizontalAlignment.Right, VerticalAlignment.Top, 0f, 32f, mr, 0f, TextHorizontalAlignment.Right, false, true);
                Scr624Ctx.BSetText(_chBAttrLbl, "ATTR.");
                Scr624Ctx.BSetText(_chBFocusLbl, "FOCUS");
            }
            // siatka: InnerPanel od y 122 (MT 66 pod naglowkiem 56..122), wysokosc do dolu arkusza - 12 j. ramy
            if (_chInner != null)
            {
                c.Put(_chInner, F624.MT, 66f);
                c.Put(_chInner, F624.MB, 12f);
                float sh = geo ? Math.Max(300f, (float)Math.Floor(_bSB - BLeftY - 66f - 12f)) : 820f;
                c.Put(_chInner, F624.SH, sh);
                if (geo && sh < 7f * BRowPitch - 8f && !_chAttrLogged)
                {
                    _chAttrLogged = true;
                    Log.Info(P + "postac B: siatka " + sh.ToString("0") + " j. (mniej niz 7 wierszy) - siatka umiejetnosci przewija sie.");
                }
                // wyrownanie: kolumna atrybutow 36 j. od lewego brzegu karty (makieta x 52)
                Widget attr = null;
                for (int i = 0; i < _chAttrs.Count; i++) if (VisibleChain(_chAttrs[i]) && BHasLayout(_chAttrs[i])) { attr = _chAttrs[i]; break; }
                if (attr != null && BHasLayout(lp) && Math.Abs(lp.PositionXOffset) < 0.5f) BNudge(c, _chInner, F624.PX, BX(attr) - BX(lp), 36f);
                c.WatchClear("siatka umiejetnosci", _chInner);
            }
            for (int i = 0; i < _chBAttrWrap.Count; i++) c.Put(_chBAttrWrap[i], F624.MT, 0f);
            // 299r1: zdjecie - 8 rzedow (BK: Lordship/Scholarship/Theology + NavalDLC = 24 umiejetnosci), 8. rzad na ramie i suwak: wysokosc
            // komorki z liczby rzedow widocznej siatki tak, by wszystkie miescily sie w arkuszu (makieta 114 przy 7 rzedach; 8 rzedow ok. 101)
            int rows = 0;
            for (int i = 0; i < _chGrids.Count; i++)
                if (VisibleChain(_chGrids[i])) { int nn = 0; for (int k = 0; k < _chGrids[i].ChildCount; k++) if (_chGrids[i].GetChild(k) != null && _chGrids[i].GetChild(k).IsVisible) nn++; rows = Math.Max(rows, (nn + 2) / 3); }
            // 299r1b: wysokosc z POMIARU obszaru siatki (InnerPanel - przyciecie przewijania), dopiero bez pomiaru z ustawionej; 16 j. odstepu
            // od ramy (recenzja: stale 820 i -6 dawaly 8. rzad na krawedzi ramy)
            float gridH = _chInner != null && BHasLayout(_chInner) && BSY(_chInner) > 100f ? BSY(_chInner)
                        : _chInner != null && _chInner.SuggestedHeight > 100f ? _chInner.SuggestedHeight : 820f;
            float cellH = rows > 0 ? Math.Min(BCellH, (float)Math.Floor((gridH - 16f) / rows)) : BCellH;
            cellH = Math.Max(80f, cellH);
            _bCellH = cellH;
            for (int i = 0; i < _chGrids.Count; i++)
            {
                var g = _chGrids[i];
                bool ch = false;
                var gw = g as GridWidget;
                if (gw != null && (gw.DefaultCellWidth != BCellW || gw.DefaultCellHeight != cellH)) ch = true;
                c.PutMember(g, "DefaultCellWidth", BCellW);
                c.PutMember(g, "DefaultCellHeight", cellH);
                c.Put(g, F624.ML, 10f);
                c.Put(g, F624.MT, 0f);
                if (ch) ChBDirty(g);
                c.Rows("bgrid" + i, g, _chBTileStyle);
            }
            for (int i = 0; i < _chAttrs.Count; i++) c.Rows("battr" + i, _chAttrs[i], _chBAttrStyle);
            c.InkPass(lp, _chBInkExcept);
            ChUnshade(c, lp);
        }

        private static void ChBPointIcons(Scr624Ctx c, Widget list)
        {
            if (list == null) return;
            for (int k = 0; k < list.ChildCount; k++)
            {
                var ch = list.GetChild(k);
                if (ch == null || ch is BrushWidget || ch.ChildCount > 0 || c.OrigSprite(ch) == null) continue;
                c.Put(ch, F624.SW, 30f); c.Put(ch, F624.SH, 30f);
            }
        }

        private static MethodInfo _mBDirty;
        private static bool _mBDirtyTried;

        /// <summary>Siatka: setter DefaultCell* robi tylko OnPropertyChanged - miara od nowa (Widget.SetMeasureAndLayoutDirty, chroniona).</summary>
        private static void ChBDirty(Widget w)
        {
            if (!_mBDirtyTried)
            {
                _mBDirtyTried = true;
                _mBDirty = typeof(Widget).GetMethod("SetMeasureAndLayoutDirty", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (_mBDirty == null) Log.Info(P + "postac B: Widget.SetMeasureAndLayoutDirty niedostepne - siatka przeliczy sie przy nastepnej zmianie ukladu.");
            }
            try { if (_mBDirty != null) _mBDirty.Invoke(w, null); } catch { }
        }

        /// <summary>Kafel umiejetnosci B 149x106: karta pergaminu (hover jasniej, wybrany jasniej z mosiezna listwa 6 j.), nazwa 13 j. od gory, ikona 52
        /// we wglebieniu, liczba 30 (srodek x0+107, y0+62), kreski focus 8x16 mosiadz/wglebienie.</summary>
        private static void ChBTile(Scr624Ctx c, Widget row, int index)
        {
            var bw = row as BrushWidget;
            var a = _chBA;
            if (bw == null || a == null) return;
            Sprite n = a.Get("tile"), h = a.Get("tile_h"), s = a.Get("tile_s");
            var b = c.Own(bw);
            if (b != null && n != null)
            {
                Flat(b);
                Scr624Ctx.StyleStates(b, "Default", n, h ?? n, null, null, n);
                Scr624Ctx.LayerSprite(b, "Selected", s ?? n, true);
                LayerAlpha(b, "Default", "Default", 1f);
                LayerAlpha(b, "Hovered", "Default", 1f);
            }
            float th = _bCellH - 8f, k = th / 106f;   // 299r1: kafel nizszy przy 8 rzedach - polozenia w srodku skalowane
            c.Put(row, F624.SW, 149f);
            c.Put(row, F624.SH, th);
            for (int i = 0; i < row.ChildCount; i++)
            {
                var ch = row.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                var tw = ch as TextWidget;
                if (tw != null)
                {
                    string bn = Scr624Ctx.BaseName(c.GameBrush(tw));
                    if (bn == "CharacterDeveloper.GridSkillName.Text")
                    {
                        c.Put(tw, F624.ML, 13f); c.Put(tw, F624.MT, (float)Math.Round(13f * k)); c.Put(tw, F624.SH, 20f);
                        var nb = c.Own(tw);
                        Scr624Ctx.Ink(nb, BTileName, 15);
                        if (nb != null && nb.TextHorizontalAlignment != TextHorizontalAlignment.Left) nb.TextHorizontalAlignment = TextHorizontalAlignment.Left;
                        Unshade624(nb);
                        // 299r3 (R2-47): nazwa kafla kapitalikami B (Galahad, wersaliki) - napis gry (czcionka ROT z ozdobnym "O") przezroczysty,
                        // nasz napis w tym samym miejscu przepisywany przy przegladzie (nazwa umiejetnosci sie nie zmienia)
                        if (nb != null && ChBSerifFont() != null)
                        {
                            foreach (var st in nb.Styles) if (st != null && st.TextAlphaFactor != 0f) st.TextAlphaFactor = 0f;
                            string up = BUpper(tw.Text);
                            // 299r4 (R3-65): pismo B (kapitaliki szeryfowe) - rozmiar z miary napisu w polu kafla (149 - 13 - 6 j.), 16 -> najmniej 12 j.
                            int sz = 16;
                            while (sz > 12 && PismoW(up, sz) > 149f - 13f - 6f) sz--;
                            var ot = c.BText(row, "b_tn" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(row), c.GameBrush(tw), sz, BTileName, 0f, 20f,
                                             HorizontalAlignment.Left, VerticalAlignment.Top, 13f, (float)Math.Round(13f * k), 6f, 0f, TextHorizontalAlignment.Left, false, true);
                            if (ot != null)
                            {
                                var ob = ot.ReadOnlyBrush;
                                if (ob != null) foreach (var st in ob.Styles) if (st != null && st.FontSize != sz) st.FontSize = sz;
                                Scr624Ctx.BSetText(ot, up);
                            }
                        }
                    }
                    else if (bn == "CharacterDeveloper.GridSkillLevel.Text")
                    {
                        c.Put(tw, F624.SW, 60f); c.Put(tw, F624.SH, 34f); c.Put(tw, F624.ML, 65f); c.Put(tw, F624.MR, 0f); c.Put(tw, F624.MB, (float)Math.Round(29f * k));
                        var lb = c.Own(tw);
                        Scr624Ctx.Ink(lb, BInkNum, 30);
                        StyleFont(lb, "Disabled", BInkFaded);
                        Unshade624(lb);
                    }
                    continue;
                }
                if (Scr624Ctx.IsType(ch.GetType(), "SkillPointsContainerListPanel"))
                {
                    c.Put(ch, F624.MR, 16f); c.Put(ch, F624.MB, (float)Math.Max(6f, Math.Round(18f * k) - 7f));   // 299r1b: kropki 7 j. nizej (E30: liczba ich dotykala)
                    Sprite pe = a.Get("pip_e"), pf = a.Get("pip_f");
                    for (int p = 0; p < ch.ChildCount; p++)
                    {
                        var pw = ch.GetChild(p) as BrushWidget;
                        if (pw == null) continue;
                        c.Put(pw, F624.SW, 8f); c.Put(pw, F624.SH, 16f); c.Put(pw, F624.MR, 2f);
                        var pb = c.Own(pw);
                        if (pb != null && pe != null && pf != null) { Scr624Ctx.LayerSprite(pb, "Empty", pe, true); Scr624Ctx.LayerSprite(pb, "Full", pf, true); }
                    }
                    continue;
                }
                var spr = c.OrigSprite(ch);
                if (!(ch is BrushWidget) && spr != null && ChShort(spr.Name) == "skills_icon_shadow")
                {
                    c.PutSpr(ch, null);
                    float isz = (float)Math.Round(52f * Math.Min(1f, k));
                    c.Put(ch, F624.SW, isz); c.Put(ch, F624.SH, isz); c.Put(ch, F624.ML, 13f); c.Put(ch, F624.MT, (float)Math.Round(38f * k));
                    for (int q = 0; q < ch.ChildCount; q++)
                    {
                        var ic = ch.GetChild(q);
                        if (ic != null && Scr624Ctx.IsType(ic.GetType(), "SkillIconVisualWidget")) { c.Put(ic, F624.SW, isz); c.Put(ic, F624.SH, isz); }
                    }
                }
            }
        }

        /// <summary>Plytka atrybutu B 54x106 (zelazo z mosieznymi okuciami), skrot 15 kosc sloniowa, wartosc 30 mosiadz, odstep wierszy 8 (krok 114).</summary>
        private static void ChBAttr(Scr624Ctx c, Widget row, int index)
        {
            var bw = row as BrushWidget;
            var a = _chBA;
            if (bw == null || a == null || Scr624Ctx.BaseName(c.GameBrush(bw)) != "CharacterDeveloper.AttributeButtonBackground") return;
            Sprite n = a.Get("attr"), h = a.Get("attr_h"), s = a.Get("attr_s");
            var b = c.Own(bw);
            if (b != null && n != null)
            {
                Flat(b);
                Scr624Ctx.StyleStates(b, "Default", n, h ?? n, s ?? n, null, n);
                Scr624Ctx.LayerSprite(b, "Selected", s ?? n, true);
                LayerAlpha(b, "Default", "Default", 1f);
                LayerAlpha(b, "Hovered", "Default", 1f);
            }
            float ah = _bCellH - 8f, ak = ah / 106f;   // 299r1: plytka w kroku siatki (8 rzedow - nizsza)
            c.Put(row, F624.SW, 54f); c.Put(row, F624.SH, ah); c.Put(row, F624.MB, 8f);
            for (int i = 0; i < row.ChildCount; i++)
            {
                var tw = row.GetChild(i) as TextWidget;
                if (tw == null) continue;
                string bn = Scr624Ctx.BaseName(c.GameBrush(tw));
                if (bn == "CharacterDeveloper.GridAttributeName.Text") { c.Put(tw, F624.MT, (float)Math.Round(22f * ak)); var anb = c.Own(tw); Scr624Ctx.Ink(anb, BOnIron, 16); ChBSerif(anb); }   // 299r3: Galahad zamiast ROT
                else if (bn == "CharacterDeveloper.GridAttributeLevel.Text") { c.Put(tw, F624.MB, (float)Math.Round(12f * ak)); Scr624Ctx.Ink(c.Own(tw), BOnIronNum, 30); }
            }
        }

        // ------------------------------------------------------------ srodek

        private static readonly Action<Scr624Ctx, Widget, int> _chBEffectStyle = ChBEffect;

        private static void ChBCenter(Scr624Ctx c, ChAssetsB a, bool geo)
        {
            // napisy srodka
            for (int i = 0; i < _chTexts.Count; i++)
            {
                var bw = _chTexts[i] as BrushWidget;
                if (bw == null || !Under(bw, _chCenter)) continue;
                var game = c.GameBrush(bw);
                switch (Scr624Ctx.BaseName(game))
                {
                    case "CharacterDeveloper.Skill.Stats.Text": Scr624Ctx.Ink(c.Own(bw), BInkBody, 19); break;
                    case "CharacterDeveloper.MainSkill.Description.Text": Scr624Ctx.Ink(c.Own(bw), BInkHead, 22); break;
                    case "CharacterDeveloper.CurrentSkill.Value.Text": { var vb = c.Own(bw); Scr624Ctx.InkLight(vb, BInk); if (vb != null) foreach (var st in vb.Styles) if (st != null && st.FontSize != 22) st.FontSize = 22; } break;
                    case "CharacterDeveloper.LearningRate.Text": Scr624Ctx.Ink(c.Own(bw), BInk, 22); break;
                }
                var ob = bw.ReadOnlyBrush;
                if (ob != null && c.Ours(ob)) Unshade624(ob);
            }
            if (_chCenter == null) return;
            // arkusz srodka (dziecko srodka gry - jedzie z animacja wysuwania) i tytul na tabliczce
            float lc = _bLc, ct = BHasLayout(_chCenter) ? BY(_chCenter) : 0f;
            if (geo)
            {
                float right = _bW - BCenterRight;
                var sheet = c.BInsert(_chCenter, "b_center", a, "sheet:frame_all:parch_center", BCenterX - lc, BCenterY - ct, lc + _bWc - right, Math.Max(0f, (ct + BSY(_chCenter)) - _bSB), 1f, 0);
                var plate = c.BInsert(_chCenter, "b_title", a, "plate", _bSc - 190f - lc, BCenterY - 12f - ct, 0f, 0f, 1f, 1, 380f, 34f);
                var name = _chBTitleName as TextWidget;
                if (plate != null && name != null)
                    _chBTitleText = c.BText(plate, "b_title_t", c.GameBrush(name), 19, BInk, 0f, 0f, HorizontalAlignment.Center, VerticalAlignment.Center, 22f, 2f, 22f, 0f, TextHorizontalAlignment.Center, false, true);
                ChBTitleSync();
                // przerywniki: maly romb nad paskiem XP (y 664), "FOCUS POINTS" z gwiazdami (y 824)
                c.BInsert(_chCenter, "b_sec1", a, "rule_line", _bSc - 240f - lc, 662f - ct, 0f, 0f, 0.9f, 2, 480f, 4f);
                c.BInsert(_chCenter, "b_sec1s", a, "rule_star", _bSc - 8f - lc, 656f - ct, 0f, 0f, 1f, 3, 16f, 16f);
                c.BInsert(_chCenter, "b_sec2l", a, "rule_line", _bSc - 200f - lc, BFocusHeadY - 2f - ct, 0f, 0f, 0.9f, 2, 100f, 4f);
                c.BInsert(_chCenter, "b_sec2r", a, "rule_line", _bSc + 100f - lc, BFocusHeadY - 2f - ct, 0f, 0f, 0.9f, 2, 100f, 4f);
                c.BInsert(_chCenter, "b_sec2a", a, "rule_star", _bSc - 108f - lc, BFocusHeadY - 8f - ct, 0f, 0f, 1f, 3, 16f, 16f);
                c.BInsert(_chCenter, "b_sec2b", a, "rule_star", _bSc + 92f - lc, BFocusHeadY - 8f - ct, 0f, 0f, 1f, 3, 16f, 16f);
                var ft = _chBFocusTitle as TextWidget;
                if (ft != null)
                {
                    _chBFocusText = c.BText(_chCenter, "b_focus_t", c.GameBrush(ft), 17, BInkBody, 180f, 24f, HorizontalAlignment.Left, VerticalAlignment.Top, _bSc - 90f - lc, BFocusHeadY - 12f - ct, 0f, 0f, TextHorizontalAlignment.Center, false, true);
                    Scr624Ctx.BSetText(_chBFocusText, BUpper(ft.Text));
                }
                _chBLvlPlate = c.BInsert(_chCenter, "b_lvl", a, "plate", 0f, 0f, 0f, 0f, 1f, 1, 84f, 34f);
                ChBLevelPlate();
                // 299r1: tabliczka limitu nauki pod grotem (makieta "230"; brak na zdjeciu gry)
                _chBLimPlate = c.BInsert(_chCenter, "b_lim", a, "plate_dim", 0f, 0f, 0f, 0f, 1f, 1, 84f, 34f);
                var lvlNum = _chLvlNum as TextWidget;
                if (_chBLimPlate != null && lvlNum != null)
                {
                    var lt0 = c.BText(_chBLimPlate, "b_lim_t", c.GameBrush(lvlNum), 20, BInk, 0f, 0f, HorizontalAlignment.Center, VerticalAlignment.Center, 6f, 2f, 6f, 0f, TextHorizontalAlignment.Center, false, true);
                    if (!ReferenceEquals(lt0, _chBLimText)) { _chBLimText = lt0; _chBLimVal = -1; }
                }
                ChBLimitPlate();
                if (sheet == null) c.Miss("arkusz srodka B");
            }
            if (_chBTitleRow != null) c.PutVis(_chBTitleRow, false);
            for (int i = 0; i < _chDiv.Count; i++) if (Under(_chDiv[i], _chCenter)) c.Put(_chDiv[i], F624.Alpha, 0f);
            if (_chBFocusTitle != null) c.PutVis(_chBFocusTitle, false);
            // ikona w ramie zelaznej (x 686, y 168, 152 j.; ikona 140), kolumna tekstu x 862
            if (geo && _chTopList != null)
            {
                c.Put(_chTopList, F624.ML, (float)Math.Round(BIconX - lc));
                c.Put(_chTopList, F624.MT, BIconY - 8f - ct);
                c.Put(_chTopList, F624.MR, (float)Math.Max(0.0, Math.Round(lc + _bWc - (_bW - BCenterRight - 40f))));
            }
            if (_chSkillFrame != null)
            {
                c.PutSpr(_chSkillFrame, null);
                c.Put(_chSkillFrame, F624.SW, 152f); c.Put(_chSkillFrame, F624.SH, 152f);
                for (int k = 0; k < _chSkillFrame.ChildCount; k++)
                {
                    var ic = _chSkillFrame.GetChild(k);
                    if (ic == null || Scr624Ctx.IsOurs(ic)) continue;
                    c.Put(ic, F624.ML, 6f); c.Put(ic, F624.MR, 6f); c.Put(ic, F624.MT, 6f); c.Put(ic, F624.MB, 6f);
                }
                c.BInsert(_chSkillFrame, "b_iconframe", a, "icon_frame", 0f, 0f, 0f, 0f, 1f, 99);
            }
            if (_chBProps != null) { c.Put(_chBProps, F624.ML, BTextX - BIconX - 152f); c.Put(_chBProps, F624.MT, 20f); }
            if (_chBEffectsList != null) c.Put(_chBEffectsList, F624.ML, BTextX - BIconX);
            if (_chEffects != null) c.Rows("beffects", _chEffects, _chBEffectStyle);
            // plansza perkow 675..W-434, y 394..600
            if (geo && _chPerkBox != null && _chPerkBar != null)
            {
                float xl = BPerkX, xr = _bW - BPerkRight;
                float barMl = c.Orig(_chPerkBar, F624.ML);
                c.Put(_chPerkBox, F624.ML, (float)Math.Round(xl - barMl - lc));
                c.Put(_chPerkBox, F624.MR, (float)Math.Round(lc + _bWc - xr));
                c.Put(_chPerkBox, F624.SW, (float)Math.Round(xr - xl + barMl));
                c.Put(_chPerkBox, F624.SH, c.Orig(_chPerkBox, F624.SH) + (BPerkH - c.Orig(_chPerkBar, F624.SH)));
                c.Put(_chPerkBar, F624.SW, (float)Math.Round(xr - xl));
                c.Put(_chPerkBar, F624.SH, BPerkH);
                if (BHasLayout(_chPerkBar)) BNudge(c, _chPerkBox, F624.PY, BY(_chPerkBar), BPerkY);
                // 299r2 (krytyka P4): liczba poziomu "136" 77 j. nad plansza (gra: lista wskaznika PY -97: liczba, pod nia igla 240 j.) - makieta:
                // tabliczka tuz nad rama planszy (srodek 29 j. nad gora), tabliczka idzie za liczba (ChBLevelPlate). Przesuwana CALA lista (liczba
                // z igla razem - igla nie wchodzi na tabliczke), a igla krotsza o to samo przesuniecie - grot zostaje w tym samym miejscu planszy.
                var lvlList = _chLvlNum != null ? _chLvlNum.ParentWidget : null;
                if (lvlList != null && BHasLayout(_chLvlNum) && BHasLayout(_chPerkBar))
                {
                    BNudge(c, lvlList, F624.PY, BY(_chLvlNum) + BSY(_chLvlNum) * 0.5f, BY(_chPerkBar) - BLvlAbove);
                    if (_chBStick != null && ReferenceEquals(_chBStick.ParentWidget, lvlList))
                    {
                        float shift = lvlList.PositionYOffset - c.Orig(lvlList, F624.PY), sh0 = c.Orig(_chBStick, F624.SH);
                        if (shift > 0f && sh0 > shift + 40f) c.Put(_chBStick, F624.SH, (float)Math.Round(sh0 - shift, 1));
                    }
                }
            }
            if (_chPerkEmpty != null) c.PutSpr(_chPerkEmpty, a.Get("perk_bed"));
            var fill = _chPerkClip != null && _chPerkClip.ChildCount > 0 ? _chPerkClip.GetChild(0) : null;
            if (fill != null) { c.PutSpr(fill, a.Get("perk_line")); c.Put(fill, F624.Alpha, 1f); c.PutCol(fill, Color.White); }
            if (_chPerkGreen != null) c.Put(_chPerkGreen, F624.Alpha, 0f);
            if (_chSeps != null)
                for (int i = 0; i < _chSeps.ChildCount; i++) { var s = _chSeps.GetChild(i); c.PutCol(s, BBrassSep); c.Put(s, F624.Alpha, 0.6f); }
            if (_chBStick != null) { c.PutSpr(_chBStick, a.Get("stick")); c.Put(_chBStick, F624.ColF, 1f); }
            if (_chBLimit != null) { c.PutSpr(_chBLimit, a.Get("limit")); c.PutCol(_chBLimit, Color.White); }
            if (_chBPerksList != null)
            {
                c.Put(_chBPerksList, F624.MT, 12f);   // 299r1: pary perkow (5..177 j. od gory listy) na srodku planszy 206 j.
                ChBRodHostEnsure(c, _chBPerksList);   // 299r5b: nakladka precikow przed petla (indeksy perkow stale w przegladzie)
                c.Rows("bperks", _chBPerksList, _chBPerkStyle);   // nowe perki (zmiana umiejetnosci) od razu
                ChBRodSweep(c, _chBPerksList);
                if (!_chBPerkLogged && _chBPerksList.ChildCount > 0)
                {
                    _chBPerkLogged = true;
                    Log.Info(P + "postac B: plansza perkow - " + _chBPerksList.ChildCount + " perkow, pedzel stanu przypisany " + _chBPerkSet + " razy, klonow " + _chBPerkReady.Count + ".");
                }
            }
            // pasek XP umiejetnosci 320x20 na srodku arkusza, y 704
            if (_chXpWidget != null)
            {
                c.Put(_chXpWidget, F624.SW, 320f); c.Put(_chXpWidget, F624.SH, 20f);
                if (geo) c.Put(_chXpWidget, F624.MR, (float)Math.Round(_bWc + c.Orig(_chXpWidget, F624.ML) - 2f * (_bSc - lc)));
                if (BHasLayout(_chXpWidget)) BNudge(c, _chXpWidget, F624.PY, BY(_chXpWidget) + BSY(_chXpWidget) * 0.5f, BXpSkillY);
            }
            if (_chSkillBar != null) { c.PutSpr(_chSkillBar, a.Get("groove_s")); c.Put(_chSkillBar, F624.Alpha, 1f); c.Put(_chSkillBar, F624.SW, 320f); c.Put(_chSkillBar, F624.SH, 20f); }
            if (_chBSkFillParent != null) { c.Put(_chBSkFillParent, F624.SW, 312f); c.Put(_chBSkFillParent, F624.SH, 12f); c.Put(_chBSkFillParent, F624.ML, 4f); c.Put(_chBSkFillParent, F624.MR, 4f); }
            if (_chSkillFill != null) { c.PutSpr(_chSkillFill, a.Get("fill_brass")); c.Put(_chSkillFill, F624.Alpha, 1f); c.Put(_chSkillFill, F624.SH, 12f); }
            if (_chSkillGlow != null) c.PutSpr(_chSkillGlow, null);
            var skt = _chBSkText as BrushWidget;
            if (skt != null)
            {
                c.Put(skt, F624.PY, 40f);
                var sb = c.Own(skt);
                Scr624Ctx.Ink(sb, BInk, 21);
                if (sb != null) foreach (var st in sb.Styles) if (st != null && st.TextAlphaFactor != 1f) st.TextAlphaFactor = 1f;
                Unshade624(sb);
            }
            // blok Focus: Learning Rate y 778, oczka 28 j. (srodek y 883), "+" okragly 52 j.
            if (_chFocus != null)
            {
                if (geo) c.Put(_chFocus, F624.MR, (float)Math.Round(_bWc + c.Orig(_chFocus, F624.ML) - 2f * (_bSc - lc)));
                if (BHasLayout(_chBLrText)) BNudge(c, _chFocus, F624.PY, BY(_chBLrText) + BSY(_chBLrText) * 0.5f, BLrY);
            }
            Sprite ee = a.Get("eye_e"), ef = a.Get("eye_f");
            for (int i = 0; i < _chBigPts.Count; i++)
            {
                var pw = _chBigPts[i] as BrushWidget;
                if (pw == null) continue;
                c.Put(pw, F624.SW, 28f); c.Put(pw, F624.SH, 28f); c.Put(pw, F624.ML, 4f); c.Put(pw, F624.MR, 4f);
                var pb = c.Own(pw);
                if (pb != null && ee != null && ef != null) { Scr624Ctx.LayerSprite(pb, "Empty", ee, true); Scr624Ctx.LayerSprite(pb, "Full", ef, true); }
            }
            if (_chBAddCont != null) { c.Put(_chBAddCont, F624.SW, 52f); c.Put(_chBAddCont, F624.SH, 52f); c.Put(_chBAddCont, F624.ML, 58f); }
            var addBg = _chBAddBg as BrushWidget;
            if (addBg != null)
            {
                c.Put(addBg, F624.SW, 52f); c.Put(addBg, F624.SH, 52f);
                var ab = c.Own(addBg);
                Sprite pn = a.Get("plus"), ph = a.Get("plus_h"), pd = a.Get("plus_d");
                if (ab != null && pn != null)
                {
                    Flat(ab);
                    // 299r2 (krytyka P4): bez punktow fokusu "+" byl szarym krazkiem (plus_d) - makieta: mosiezny medalion; nieaktywny = ten sam
                    // mosiadz przygaszony (alfa 0,55), widac, ze to przycisk, ale nie do klikniecia
                    Scr624Ctx.StyleStates(ab, "Default", pn, ph ?? pn, pn, pn, pn);
                    foreach (var stn in new[] { "Default", "Hovered", "Pressed", "Selected" }) LayerAlpha(ab, stn, "Default", 1f);
                    LayerAlpha(ab, "Disabled", "Default", 0.85f);   // 299r3 (R2-47): zdjecie - przygaszony do 0,55 wygladal na szary krazek; mosiadz 0,85
                }
            }
            for (int i = 0; i < _chAddIcons.Count; i++)
            {
                var iw = _chAddIcons[i] as BrushWidget;
                if (iw == null) continue;
                c.Put(iw, F624.SW, 26f); c.Put(iw, F624.SH, 26f);
                var ib = c.Own(iw);
                if (ib != null)
                {
                    Flat(ib);   // 299r3 (R2-47): znak "+" bez szarego przygaszenia stylu Disabled - mosiezny, tylko lekko przezroczysty
                    Scr624Ctx.LayerColor(ib, "Default", BIconLight);
                    LayerAlpha(ib, "Disabled", "Default", 0.8f);
                }
            }
            if (_chBPtsRow != null)
            {
                c.Put(_chBPtsRow, F624.ML, 0f);
                Widget first = _chBigPts.Count > 0 ? _chBigPts[0] : null;
                // 299r1: pion nie zalezy od slizgu srodka (animacja tylko w X) - zdjecie bazy: FOCUS POINTS na oczkach przed koncem slizgu
                if (first != null && BHasLayout(first))
                {
                    BNudge(c, _chBPtsRow, F624.MT, BY(first) + BSY(first) * 0.5f, BEyeY);
                    if (Math.Abs(_chCenter.PositionXOffset) < 0.5f) BNudge(c, _chBPtsRow, F624.PX, BX(first), _bSc - 126f);
                }
            }
            c.InkPass(_chCenter, _chBInkExcept);
            ChUnshade(c, _chCenter);
        }

        /// <summary>Wiersz efektu umiejetnosci (obok ikony): atrament opisow 17.</summary>
        private static void ChBEffect(Scr624Ctx c, Widget row, int index)
        {
            var bw = row as BrushWidget;
            if (bw == null) return;
            var game = c.GameBrush(bw);
            if (Scr624Ctx.BaseName(game) != "CharacterDeveloper.Skill.Stats.Text") return;
            var b = c.Own(bw);
            Scr624Ctx.Ink(b, BInkBody, 18);   // 299r3 (R2-47): kolumna statystyk min. 15 px
            Unshade624(b);
        }

        /// <summary>Tytul umiejetnosci na tabliczce: nazwa + " - " + atrybut (wersaliki) z ukrytych napisow gry - przepisany tylko przy zmianie tekstu.</summary>
        private static void ChBTitleSync()
        {
            var t = _chBTitleText;
            var n = _chBTitleName as TextWidget;
            if (t == null || n == null || t.ParentWidget == null) return;
            // 299r1: zdjecie gry - tytul bez atrybutu ("ONE HANDED"): drugi napis atrybutu gry bywa pusty albo samym separatorem; skladamy
            // wszystkie niepuste, bez znakow spoza liter i cyfr na brzegach (separator gry "•"/"·")
            string sa = n.Text, sb = null;
            string r0 = _chBTitleAttrs.Count > 0 && _chBTitleAttrs[0] != null ? _chBTitleAttrs[0].Text : null;
            string r1 = _chBTitleAttrs.Count > 1 && _chBTitleAttrs[1] != null ? _chBTitleAttrs[1].Text : null;
            if (ReferenceEquals(sa, _chBTitleSrcA) && ReferenceEquals(r0, _chBTitleRaw0) && ReferenceEquals(r1, _chBTitleRaw1)) return;   // bez alokacji co klatke
            _chBTitleRaw0 = r0; _chBTitleRaw1 = r1;
            for (int i = 0; i < _chBTitleAttrs.Count; i++)
            {
                var at = _chBTitleAttrs[i];
                string x = at != null ? BTrimSep(at.Text) : null;
                if (string.IsNullOrEmpty(x)) continue;
                sb = sb == null ? x : sb + " " + x;
            }
            // 299r3 (R2-47): zdjecia r2 - napisy atrybutu gry puste (ROT), tytul bez " - VIG"; atrybut z umiejetnosci gry (SkillObject.Attributes,
            // skrot atrybutu), szukanej po nazwie z napisu
            if (string.IsNullOrEmpty(sb)) sb = ChBSkillAttr(sa);
            _chBTitleSrcA = sa; _chBTitleSrcB = sb;
            string s = BUpper(sa);
            bool dot = ChBSerifFont() != null;   // Galahad ma znak 183; czcionka ROT (Game of Thrones.fnt) - nie, wtedy "-"
            if (!string.IsNullOrEmpty(sb)) s += (dot ? " · " : " - ") + BUpper(sb);
            // dlugie nazwy (tlumaczenia) - mniejsze pismo zamiast wyjscia poza tabliczke 380 j.
            int size = s.Length > 30 ? 15 : s.Length > 24 ? 17 : 19;
            var br = t.ReadOnlyBrush;
            if (br != null) foreach (var st in br.Styles) if (st != null && st.FontSize != size) st.FontSize = size;
            Scr624Ctx.BSetText(t, s);
        }

        private static string _chBAttrFor, _chBAttrAbbr;

        /// <summary>299r3: skrot atrybutu umiejetnosci (np. "VIG") z obiektow gry - umiejetnosc po nazwie wyswietlanej; null - brak.</summary>
        private static string ChBSkillAttr(string skillName)
        {
            if (string.IsNullOrEmpty(skillName)) return null;
            if (string.Equals(skillName, _chBAttrFor, StringComparison.Ordinal)) return _chBAttrAbbr;
            _chBAttrFor = skillName; _chBAttrAbbr = null;
            try
            {
                var om = TaleWorlds.Core.Game.Current != null ? TaleWorlds.Core.Game.Current.ObjectManager : null;
                var all = om != null ? om.GetObjectTypeList<TaleWorlds.Core.SkillObject>() : null;
                if (all != null)
                    foreach (var sk in all)
                    {
                        if (sk == null || sk.Name == null || !string.Equals(sk.Name.ToString(), skillName, StringComparison.OrdinalIgnoreCase)) continue;
                        var at = sk.Attributes;
                        if (at != null && at.Length > 0 && at[0] != null && at[0].Abbreviation != null) _chBAttrAbbr = at[0].Abbreviation.ToString();
                        break;
                    }
            }
            catch (Exception e) { Log.Info(P + "postac B: atrybut umiejetnosci '" + skillName + "' - " + e.GetType().Name + ": " + e.Message); }
            return _chBAttrAbbr;
        }

        /// <summary>299r1: napis bez separatorow na brzegach (znaki niebedace litera ani cyfra) - null, gdy nic nie zostaje.</summary>
        private static string BTrimSep(string t)
        {
            if (string.IsNullOrEmpty(t)) return null;
            int a = 0, b = t.Length - 1;
            while (a <= b && !char.IsLetterOrDigit(t[a])) a++;
            while (b >= a && !char.IsLetterOrDigit(t[b])) b--;
            return a > b ? null : t.Substring(a, b - a + 1);
        }

        /// <summary>Tabliczka poziomu umiejetnosci za liczba "136" (liczba jedzie po planszy z poziomem) - polozenie z ukladu liczby, co klatke.</summary>
        private static void ChBLevelPlate()
        {
            var p = _chBLvlPlate;
            if (p == null || p.ParentWidget == null || _chLvlNum == null || _chCenter == null) return;
            bool vis = VisibleChain(_chLvlNum) && BHasLayout(_chLvlNum) && BHasLayout(_chCenter);
            if (p.IsVisible != vis) p.IsVisible = vis;
            if (!vis) return;
            float ml = (float)Math.Round(BX(_chLvlNum) + BSX(_chLvlNum) * 0.5f - BX(_chCenter) - 42f);
            float mt = (float)Math.Round(BY(_chLvlNum) + BSY(_chLvlNum) * 0.5f - BY(_chCenter) - 17f);
            if (p.MarginLeft != ml) p.MarginLeft = ml;
            if (p.MarginTop != mt) p.MarginTop = mt;
        }

        /// <summary>Efekty umiejetnosci obok ikony (kolumna tekstu x 862): gora efektow = dol opisu + 6 j., dol nie nizej niz y 340 (24 j. nad
        /// tabliczka poziomu); za dlugie - pod ikona jak w grze (MarginTop gry). Co klatke - bez skoku przy zmianie umiejetnosci.</summary>
        private static void ChBEffectsFit(Scr624Ctx c)
        {
            var e = _chBEffectsList;
            if (e == null || _chBProps == null || !BHasLayout(_chBProps) || !c.IntroDone) return;
            float orig = c.Orig(e, F624.MT);
            float propsBottom = BY(_chBProps) + BSY(_chBProps);
            float curTop = BY(e), h = BSY(e);
            float baseTop = curTop - (e.MarginTop - orig);        // gora efektow przy MarginTop gry
            float wantTop = propsBottom + 6f;
            float want = orig + (wantTop - baseTop);
            if (wantTop + h > BEffMaxY) want = orig;
            want = (float)Math.Round(want);
            if (Math.Abs(e.MarginTop - want) > 0.5f) c.Put(e, F624.MT, want);
        }

        private static PropertyInfo _pPerkState;
        private static readonly Action<Scr624Ctx, Widget, int> _chBPerkStyle = ChBPerkRow;

        private static void ChBPerkRow(Scr624Ctx c, Widget row, int index)
        {
            if (row != null && Scr624Ctx.IsType(row.GetType(), "PerkItemButtonWidget")) ChBPerk(c, _chBA, row, true, index);
        }

        /// <summary>Perk na planszy: tarcza wedlug stanu (0 niezdobyty - tloczenie 40%, 1 do wyboru - zelazo z mosieznym rantem, 2 wybrany - mosiadz,
        /// 3 niewybrany z pary - ciemniejsze zelazo, 4 kolejny niewybrany - tloczenie 60%), ikona jasna na zelazie, ciemna na mosiadzu.
        /// 299r1: zdjecie - tarcze gry (czarne / zolte) zamiast naszych: podmiana klonu pedzla rodzica obrazka nie trzymala sie. Teraz piec
        /// wlasnosci pedzli stanu na PerkItemButtonWidget (PutMember z zapisem) = nasze klony z obrazkami B, a obecny pedzel rodzica obrazka
        /// przypisany tak jak robi to gra (PerkVisualWidgetParent.Brush = pedzel stanu) - gra przy kazdej zmianie stanu bierze juz nasz.
        /// Pary (AlternativeType 1 nad 2): kuty precik od srodka gornej tarczy do srodka dolnej (gra: dolna 86 j. nizej).</summary>
        private static void ChBPerk(Scr624Ctx c, ChAssetsB a, Widget perk, bool force, int index = -1)
        {
            if (perk == null || a == null) return;
            var t = perk.GetType();
            if (_pPerkState == null) _pPerkState = t.GetProperty("PerkState", BindingFlags.Instance | BindingFlags.Public);
            if (_pPerkAlt == null) _pPerkAlt = t.GetProperty("AlternativeType", BindingFlags.Instance | BindingFlags.Public);
            int st = 0, alt = 0;
            try { if (_pPerkState != null) st = (int)_pPerkState.GetValue(perk, null); if (_pPerkAlt != null) alt = (int)_pPerkAlt.GetValue(perk, null); } catch { return; }
            var parent = perk.FindChild("PerkVisualWidgetParent") as BrushWidget;
            if (parent == null) return;
            // 299r4 (R3-66): precik pary takze na szybkiej sciezce - jego alfa zalezy od stanu OBU tarcz (zmiana stanu partnera)
            if ((alt == 1 || alt == 2) && index >= 0) ChBPerkRod(c, a, perk, alt, index, st);
            // 299r1b: szybka sciezka (recenzja: co 3 klatki 5x PutMember + OrigMember na perk) - stan bez zmian i przypisany pedzel juz nasz
            int last;
            Brush had;
            if (_chBPerkState.TryGetValue(perk, out last) && last == st && _chBPerkWant.TryGetValue(perk, out had) && had != null
                && ReferenceEquals(Scr624Ctx.AssignedBrush(parent), had)) return;
            Brush want = null, gameSt = null;
            for (int i = 0; i < BPerkProps.Length; i++)
            {
                var gb = c.OrigMember(perk, BPerkProps[i]) as Brush;
                if (gb == null)
                {
                    var pi = t.GetProperty(BPerkProps[i], BindingFlags.Instance | BindingFlags.Public);
                    gb = pi != null ? pi.GetValue(perk, null) as Brush : null;
                    if (gb != null && c.Ours(gb)) gb = null;
                }
                if (gb == null) continue;
                if (i == st) gameSt = gb;
                var cl = c.CloneOf(gb);
                ChBPerkBrush(cl, a, i);
                c.PutMember(perk, BPerkProps[i], cl);
                if (i == st) want = cl;
            }
            if (want != null)
            {
                // 299r1b: przypisanie pedzla rodzica obrazka Z ZAPISEM (recenzja: bez zapisu tarcze B zostawaly po wylaczeniu stylu do zmiany
                // stanu perka). Wartosc gry = pedzel gry dla BIEZACEGO stanu (aktualizowana przy kazdej zmianie stanu - MemberOrig).
                bool chg = !ReferenceEquals(Scr624Ctx.AssignedBrush(parent), want);
                try { c.PutMember(parent, "Brush", want, gameSt); } catch { }
                if (gameSt != null) c.MemberOrig(parent, "Brush", gameSt);
                if (chg) _chBPerkSet++;
            }
            _chBPerkWant[perk] = want;
            // precik pary (typ 1 nad typem 2, dolna 86 j. nizej): w tym perku pary, ktory jest PIERWSZY w liscie - rysowany pod obiema tarczami
            // (recenzja: precik w gornej przykrywal dolna tarcze, gdy dolna byla w liscie wczesniej)
            if (!force && _chBPerkState.TryGetValue(perk, out last) && last == st) return;
            _chBPerkState[perk] = st;
            var icon = parent.FindChild("PerkVisualWidget");
            if (icon != null)
            {
                bool light = st == 1 || st == 3;
                c.PutMember(icon, "ValueFactor", light ? 0f : (float)(c.OrigMember(icon, "ValueFactor") ?? icon.ValueFactor));
                c.PutCol(icon, light ? (st == 1 ? BIconLight : BIconDim) : Color.White);
                c.Put(icon, F624.Alpha, st == 0 ? 0.45f : st == 4 ? 0.6f : 1f);
            }
        }

        /// <summary>299r1b: precik pary w perku, ktory jest w liscie wczesniej (para = drugi typ alternatywy w tej samej kolumnie, PositionXOffset
        /// rowny w granicy 2 j.). Gorna tarcza: od jej srodka w dol 86 j.; dolna: od srodka gornej (43 j. nad gora dolnej) do wlasnego srodka.</summary>
        /// <summary>299r4 recenzja pkt 6: pamiec pary perka (partner, jego indeks, liczba dzieci listy, ostatni stan pary, precik) - pelne szukanie
        /// partnera (odbicie po rodzenstwie) tylko przy zmianie listy; precik wstawiany tylko przy zmianie stanu perka albo partnera.</summary>
        private sealed class RodMemo { internal Widget Partner, Rod; internal int Count, PI, Key, Index; internal float RX, RY; }
        private static readonly Dictionary<Widget, RodMemo> _chBRod = new Dictionary<Widget, RodMemo>();

        // 299r5b (recenzja: precik pod indeksem 0 LISTY przesuwal indeksy perkow - klucz z indeksu dawal kopie co przeglad, ostatnie perki
        // pomijane): preciki leza w JEDNEJ naszej nakladce (pusty Widget rozciagniety na liste, indeks 0 listy - pod tarczami), wstawianej raz
        // PRZED petlami po perkach (jedno przesuniecie na liste, potem liczba dzieci stala). Klucz precika = tozsamosc gornej tarczy pary;
        // preciki perkow, ktorych juz nie ma w liscie (inna umiejetnosc), zdejmowane w ChBRodSweep. Kontener gry bierze tylko PerkItemButtonWidget.
        private static Widget _chBRodHost;
        private static readonly Dictionary<string, Widget> _chBRodKeys = new Dictionary<string, Widget>(StringComparer.Ordinal);
        private static readonly List<string> _chBRodGone = new List<string>();

        /// <summary>Nakladka precikow OBOK listy perkow (rodzenstwo tuz przed lista w jej rodzicu = pod tarczami), wstawiana raz przed petla
        /// po perkach; rodzic ListPanel albo brak - bez nakladki (precik po staremu w tarczy).
        /// 299r5c (CRASH 27.11 02:32 w autotescie): PerkSelectionBarWidget.OnLateUpdate rzutuje KAZDE dziecko PerksList na
        /// PerkItemButtonWidget bez sprawdzenia (as + uzycie) - nasz widget w liscie = NullReferenceException co klatke. Do listy perkow
        /// nie wolno wstawiac zadnego widgetu.</summary>
        private static void ChBRodHostEnsure(Scr624Ctx c, Widget list)
        {
            var par = list != null ? list.ParentWidget : null;
            if (par == null || par is ListPanel) return;
            if (_chBRodHost != null && ReferenceEquals(_chBRodHost.ParentWidget, par)) return;
            int idx = 0;
            for (int i = 0; i < par.ChildCount; i++) if (ReferenceEquals(par.GetChild(i), list)) { idx = i; break; }
            var h = new Widget(list.Context) { DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
            h.WidthSizePolicy = SizePolicy.StretchToParent; h.HeightSizePolicy = SizePolicy.StretchToParent;
            if (c.BAdopt(par, "b_rodHost", h, idx)) _chBRodHost = h;
        }

        /// <summary>Nakladka precikow dla tej listy perkow (rodzenstwo listy) albo null.</summary>
        private static Widget ChBRodHostFor(Widget list)
        {
            return _chBRodHost != null && list != null && list.ParentWidget != null && ReferenceEquals(_chBRodHost.ParentWidget, list.ParentWidget) ? _chBRodHost : null;
        }

        /// <summary>Preciki perkow spoza obecnej listy (gra zbudowala plansze innej umiejetnosci) - zdjete.</summary>
        private static void ChBRodSweep(Scr624Ctx c, Widget list)
        {
            if (_chBRodKeys.Count == 0) return;
            _chBRodGone.Clear();
            foreach (var kv in _chBRodKeys) if (kv.Value == null || list == null || !ReferenceEquals(kv.Value.ParentWidget, list)) _chBRodGone.Add(kv.Key);
            for (int i = 0; i < _chBRodGone.Count; i++) { c.RemoveBg(_chBRodGone[i]); _chBRodKeys.Remove(_chBRodGone[i]); }
            _chBRodGone.Clear();
        }

        private static void ChBPerkRod(Scr624Ctx c, ChAssetsB a, Widget perk, int alt, int index, int st)
        {
            var list = perk.ParentWidget;
            if (list == null) return;
            int other = alt == 1 ? 2 : 1, pi = -1, pst = 0;
            RodMemo m;
            if (_chBRod.TryGetValue(perk, out m) && m.Count == list.ChildCount && m.Index == index
                && (m.Partner == null || ReferenceEquals(m.Partner.ParentWidget, list)))
            {
                if (m.Partner != null)
                {
                    try { pst = (int)_pPerkState.GetValue(m.Partner, null); } catch { pst = 0; }
                }
                int key = st | (pst << 4);
                bool rodOk = m.Rod == null || ReferenceEquals(m.Rod.ParentWidget, perk);
                if (!rodOk && _chBRodHost != null && ReferenceEquals(m.Rod.ParentWidget, _chBRodHost))
                {
                    // precik w nakladce: polozenie gornej tarczy bez zmian (uklad po zmianie umiejetnosci / przewinieciu)
                    var up = alt == 1 ? perk : m.Partner;
                    rodOk = up != null && BHasLayout(up) && Math.Abs(BRodX(up, _chBRodHost) - m.RX) < 0.5f && Math.Abs(BRodY(up, _chBRodHost) - m.RY) < 0.5f;
                }
                if (key == m.Key && rodOk) return;
                pi = m.PI;
                ChBPerkRodPut(c, a, perk, alt, index, st, pi, pst, m);
                return;
            }
            Widget partner = null;
            for (int i = 0; i < list.ChildCount; i++)
            {
                var w = list.GetChild(i);
                if (w == null || ReferenceEquals(w, perk) || Scr624Ctx.IsOurs(w) || Math.Abs(w.PositionXOffset - perk.PositionXOffset) > 2f) continue;
                int wa = 0;
                try { if (_pPerkAlt != null && _pPerkAlt.DeclaringType.IsInstanceOfType(w)) wa = (int)_pPerkAlt.GetValue(w, null); } catch { wa = 0; }
                if (wa == other)
                {
                    pi = i; partner = w;
                    try { if (_pPerkState != null && _pPerkState.DeclaringType.IsInstanceOfType(w)) pst = (int)_pPerkState.GetValue(w, null); } catch { pst = 0; }
                    break;
                }
            }
            if (m == null) { m = new RodMemo(); _chBRod[perk] = m; }
            m.Partner = partner; m.Count = list.ChildCount; m.PI = pi; m.Index = index;
            ChBPerkRodPut(c, a, perk, alt, index, st, pi, pst, m);
        }

        private static void ChBPerkRodPut(Scr624Ctx c, ChAssetsB a, Widget perk, int alt, int index, int st, int pi, int pst, RodMemo m)
        {
            m.Key = st | (pst << 4);
            m.Rod = null;
            if (pi >= 0 && pi < index) return;   // host = partner (wczesniej w liscie) - wstawia go jego wlasne przejscie
            // 299r4 (R3-66, zdjecia ekran624-postac-perk/-role: linie przechodzily przez zablokowane ikony): tarcze niezdobyte sa przejrzyste
            // (tloczenie 40-60%), wiec precik od srodka do srodka bylo widac PRZEZ obie ikony. Precik tylko w szczelinie miedzy tarczami
            // (tarcza w obrazku 86 j. zajmuje y 12..72,5): od 70 j. gornej do 100 j. (= 14 j. w dolnej), alfa jak ikona zablokowanego perka
            // (0,45 niezdobyty, 0,6 kolejny niewybrany) - najnizsza z pary.
            float al = Math.Min(BRodAlpha(st), pi >= 0 ? BRodAlpha(pst) : 1f);
            Widget rod = null;
            // 299r5 (R4-49: zdjecie ekran624-postac-lista - przy zdobytych parach precika nie ma): precik byl dzieckiem tarczy (indeks 0), a gra
            // dla zdobytych perkow przebudowuje pedzel/kolejnosc i przycina wnetrze tarczy - precik ginal. Teraz precik jest dzieckiem LISTY perkow
            // (indeks 0 = pod wszystkimi tarczami), polozenie z pomiaru gornej tarczy pary (srodek x, 70..100 j. od jej gory); bez ukladu albo
            // lista to ListPanel - po staremu w tarczy. Alfa wedlug stanu (zdobyte 1, niezdobyte 0,45 / 0,6), zawsze widoczny.
            Widget upper = alt == 1 ? perk : (pi >= 0 && m.Partner != null ? m.Partner : null);
            var list = perk.ParentWidget;
            var host = ChBRodHostFor(list);
            if (upper != null && host != null)
            {
                if (!BHasLayout(upper) || !BHasLayout(host)) { m.Key = -1; return; }   // uklad jeszcze nie policzony - nastepny przeglad
                c.RemoveBg("b_rod" + index);
                float rx = BRodX(upper, host), ry = BRodY(upper, host);   // wzgledem nakladki (rodzenstwo listy)
                string key = "b_rodL" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(upper);
                rod = c.BInsert(host, key, a, "perk_rod", rx, ry, 0f, 0f, al, 0, 8f, 30f, HorizontalAlignment.Left, VerticalAlignment.Top);
                if (rod != null) _chBRodKeys[key] = upper;
                m.Rod = rod; m.RX = rx; m.RY = ry;
                return;
            }
            if (alt == 1) rod = c.BInsert(perk, "b_rod" + index, a, "perk_rod", 0f, 70f, 0f, 0f, al, 0, 8f, 30f, HorizontalAlignment.Center, VerticalAlignment.Top);
            else if (pi > index) rod = c.BInsert(perk, "b_rod" + index, a, "perk_rod", 0f, -16f, 0f, 0f, al, 0, 8f, 30f, HorizontalAlignment.Center, VerticalAlignment.Top);
            m.Rod = rod;
        }

        private static float BRodAlpha(int st) { return st == 0 ? 0.45f : st == 4 ? 0.6f : 1f; }
        private static float BRodX(Widget upper, Widget list) { return (float)Math.Round(BX(upper) - BX(list) + BSX(upper) * 0.5f - 4f); }
        private static float BRodY(Widget upper, Widget list) { return (float)Math.Round(BY(upper) - BY(list) + 70f * BSY(upper) / 86f); }

        private static readonly Dictionary<Widget, Brush> _chBPerkWant = new Dictionary<Widget, Brush>();
        private static readonly string[] BPerkProps = { "NotEarnedPerkBrush", "EarnedNotSelectedPerkBrush", "EarnedActivePerkBrush", "EarnedNotActivePerkBrush", "EarnedPreviousPerkNotSelectedPerkBrush" };
        private static readonly HashSet<Brush> _chBPerkReady = new HashSet<Brush>();
        private static PropertyInfo _pPerkAlt;
        private static int _chBPerkSet;

        /// <summary>Nasz klon pedzla stanu perka (raz): KAZDA warstwa (gra ma po 3 warstwy "Default" w EarnedNotActive) i warstwy stylow - obrazek B,
        /// kolor bialy, ColorFactor 1, pierwsza widoczna, reszta alfa 0; przesuniecia zerowe; bez pulsowania jasnosci (makieta - tarcza stoi).</summary>
        private static void ChBPerkBrush(Brush b, ChAssetsB a, int st)
        {
            if (b == null || !_chBPerkReady.Add(b)) return;
            var spr = PerkSprite(a, st);
            if (spr == null) return;
            Scr624Ctx.ZeroOffsets(b);
            bool first = true;
            foreach (var l in b.Layers)
            {
                if (l == null) continue;
                l.Sprite = spr; l.Color = Color.White; l.ColorFactor = 1f; l.AlphaFactor = first ? 1f : 0f;
                first = false;
            }
            foreach (var sty in b.Styles)
            {
                if (sty == null) continue;
                sty.AnimationToPlayOnBegin = null;
                bool f2 = true;
                foreach (var l in sty.GetLayers())
                {
                    if (l == null) continue;
                    l.Sprite = spr; l.Color = Color.White; l.ColorFactor = 1f; l.AlphaFactor = f2 ? 1f : 0f;
                    f2 = false;
                }
            }
        }

        /// <summary>299r1: tabliczka limitu nauki ("230") pod grotem limitu (FullLearningRateLevel paska perkow gry - ta sama liczba co
        /// podpowiedz LearningLimitTooltip), co klatke za grotem; liczba przepisywana tylko przy zmianie.</summary>
        private static void ChBLimitPlate()
        {
            var p = _chBLimPlate;
            if (p == null || p.ParentWidget == null || _chBLimit == null || _chPerkBar == null || _chCenter == null) return;
            bool vis = VisibleChain(_chBLimit) && BHasLayout(_chBLimit) && BHasLayout(_chPerkBar) && BHasLayout(_chCenter);
            int lim = 0;
            if (vis)
            {
                if (_pFullLim == null) _pFullLim = _chPerkBar.GetType().GetProperty("FullLearningRateLevel", BindingFlags.Instance | BindingFlags.Public);
                try { lim = _pFullLim != null ? (int)_pFullLim.GetValue(_chPerkBar, null) : 0; } catch { lim = 0; }
                vis = lim > 0;
            }
            if (p.IsVisible != vis) p.IsVisible = vis;
            if (!vis) return;
            if (lim != _chBLimVal && _chBLimText != null) { _chBLimVal = lim; Scr624Ctx.BSetText(_chBLimText, lim.ToString(System.Globalization.CultureInfo.InvariantCulture)); }
            float ml = (float)Math.Round(BX(_chBLimit) + BSX(_chBLimit) * 0.5f - BX(_chCenter) - 42f);
            float mt = (float)Math.Round(BY(_chPerkBar) + BSY(_chPerkBar) + 4f - BY(_chCenter));
            if (p.MarginLeft != ml) p.MarginLeft = ml;
            if (p.MarginTop != mt) p.MarginTop = mt;
        }

        private static Widget _chBLimPlate;
        private static TextWidget _chBLimText;
        private static int _chBLimVal = -1;
        private static PropertyInfo _pFullLim;

        private static Sprite PerkSprite(ChAssetsB a, int st)
        {
            switch (st)
            {
                case 1: return a.Get("perk_iron");
                case 2: return a.Get("perk_brass");
                case 3: return a.Get("perk_iron_d");
                case 4: return a.Get("perk_emb6");
                default: return a.Get("perk_emb");
            }
        }

        // ------------------------------------------------------------ prawa kolumna: komnata, model, cechy, Party Role

        private static readonly Action<Scr624Ctx, Widget, int> _chBTraitStyle = ChBTrait;

        private static void ChBRight(Scr624Ctx c, ChAssetsB a, bool geo)
        {
            if (geo && _chPrefab != null)
            {
                float rl = _bW - BRoomLeft, mb = Math.Max(0f, _bH - _bSB);
                // tlo komnaty pod modelem: tuz PRZED ListPanelem srodka i prawej kolumny (po tlach Backdrop, pod modelem i panelami)
                var lp0 = _chRightCol != null ? _chRightCol.ParentWidget : null;
                int ri = lp0 != null && ReferenceEquals(lp0.ParentWidget, _chPrefab) ? _chPrefab.GetChildIndex(lp0) : 1;
                _chBRoomW = c.BInsert(_chPrefab, "b_room", a, "room", rl, BRoomTop, BRoomRight, mb, 1f, ri);
                // rama komnaty NAD modelem (cien postaci na ziemi nie wychodzi na skore miedzy arkuszem a komnata)
                var listPanel = _chRightCol != null ? _chRightCol.ParentWidget : null;
                int idx = listPanel != null && ReferenceEquals(listPanel.ParentWidget, _chPrefab) ? _chPrefab.GetChildIndex(listPanel) + 1 : _chPrefab.ChildCount;
                var frame = c.BInsert(_chPrefab, "b_roomframe", a, "frame_all", rl - 6f, BRoomTop - 6f, BRoomRight - 6f, mb - 6f, 1f, idx);
                _chBRoomFrameW = frame;
                // 299r1: zdjecie - "RTY ROLE": tabliczka lezala w komnacie POD modelem (nogi postaci ja zaslanialy) - teraz na ramie nad modelem,
                // na cokole (15 j. nad dolem komnaty)
                if (frame != null)
                {
                    var plate = c.BInsert(frame, "b_role_p", a, "plate", 0f, 0f, 0f, 21f, 1f, 99, 220f, 34f, HorizontalAlignment.Center, VerticalAlignment.Bottom);
                    var rt = _chBRoleTitle as TextWidget;
                    if (plate != null && rt != null)
                    {
                        _chBRoleText = c.BText(plate, "b_role_t", c.GameBrush(rt), 17, BRoleText, 0f, 0f, HorizontalAlignment.Center, VerticalAlignment.Center, 14f, 2f, 14f, 0f, TextHorizontalAlignment.Center, false, true);
                        _chBRoleSrc = rt.Text;
                        Scr624Ctx.BSetText(_chBRoleText, BUpper(_chBRoleSrc));
                    }
                }
            }
            if (_chRightCol != null && geo) c.Put(_chRightCol, F624.MB, (float)Math.Ceiling(_bH - _bSB + 12f));
            // 299r5 (R4-49: drzewce modelu do y 65, nad rama komnaty): kolumna gry (pionowy ListPanel: cechy, model, Party Role) zaczyna sie
            // przy gornej krawedzi wnetrza komnaty i przycina zawartosc (ClipContents z zapisem); cechy wracaja na swoje miejsce (MarginTop
            // mniejszy o to samo przesuniecie), model i lista rol leza za cechami w stosie - polozenie na ekranie bez zmian
            float clipDy = 0f;
            if (_chRightCol != null && geo && _chRightCol is ListPanel)
            {
                float top0 = c.Orig(_chRightCol, F624.MT);
                clipDy = Math.Min(Math.Max(0f, BRoomTop + 8f - top0), 151f);   // 299r5b: MarginTop cech (151 / 191 - clipDy) nigdy ujemny
                c.Put(_chRightCol, F624.MT, top0 + clipDy);
                c.PutMember(_chRightCol, "ClipContents", true);
            }
            // cechy: krazki 56 j., rzad obok zwornika (srodek y 238); >= 3 cechy - rzad nizej (y 278) na srodku komnaty
            int n = _chBTraitsList != null ? _chBTraitsList.ChildCount : 0;
            if (_chModel != null)
            {
                c.Put(_chModel, F624.PX, c.Orig(_chModel, F624.PX) + 2.5f);    // srodek x W-175 (makieta 1745)
                // 299r1: zdjecie - stopy na y ~930 (na tabliczce); makieta ~900 (na cokole). 299r1b: przy >= 3 cechach (rzad krazkow na y 278,
                // dol ok. 306) tylko 8 j. w gore - glowa (ok. y 302 przy -28) nie wchodzi na krazki
                c.Put(_chModel, F624.PY, c.Orig(_chModel, F624.PY) - (n >= 3 ? 8f : 28f));
            }
            if (_chBTraits != null)
            {
                c.Put(_chBTraits, F624.MT, (n >= 3 ? 191f : 151f) - clipDy);
                c.Put(_chBTraits, F624.MR, n >= 3 ? 30f : -22f);
            }
            for (int i = 0; i < _chBTraitTitle.Count; i++) c.PutVis(_chBTraitTitle[i], false);
            // 299r3 (R2-48): zdjecia r2 - 5 cech (krazki 62 j. na osi prawej kolumny gry) - piata ucieta prawa rama komnaty (x 1880-1920).
            // Krok krazka z liczby cech tak, by caly rzad miescil sie we wnetrzu komnaty z 16 j. odstepu od ram (do 3 cech jak dotad 62 j.,
            // wiecej - mniejsze, 44 j. przy 5); rzad wysrodkowany na osi komnaty (nie kolumny gry).
            float inner = BRoomLeft - BRoomRight - 2f * 12f - 2f * 16f;
            _bTraitStep = n <= 3 ? 62f : (float)Math.Floor(Math.Min(56f, inner / Math.Max(1, n)));
            if (_chBTraitsList != null) c.Rows("btraits", _chBTraitsList, _chBTraitStyle);
            // 299r4 (R3-66: ikony cech raz na srodku, raz przy prawej krawedzi komnaty): rzad ZAWSZE na osi komnaty (takze 1-2 cechy, pod zwornikiem)
            if (_chBTraits != null && n >= 1 && geo && BHasLayout(_chBTraitsList) && c.IntroDone)
                BNudge(c, _chBTraits, F624.PX, BX(_chBTraitsList) + BSX(_chBTraitsList) * 0.5f, (float)Math.Round(_bW - (BRoomLeft + BRoomRight) * 0.5f));
            // Party Role: tytul na tabliczce cokolu (nasz napis), lista rol nad cokolem (dol y = cokol - 6)
            if (_chBRoleTitle != null) c.PutVis(_chBRoleTitle, false);
            if (_chRole != null && BHasLayout(_chRole) && geo)
            {
                BNudge(c, _chRole, F624.PY, BY(_chRole) + BSY(_chRole), _bSB - 12f - 40f - 6f);
                // recenzja 299: lista rol na osi tabliczki PARTY ROLE (srodek komnaty), nie na osi kolumny gry (MR 30 - ok. 60 j. w prawo)
                BNudge(c, _chRole, F624.PX, BX(_chRole) + BSX(_chRole) * 0.5f, (float)Math.Round(_bW - (BRoomLeft + BRoomRight) * 0.5f));
            }
            if (_chRole != null) c.WatchClear("Party Role", _chRole);
        }

        private static float _bTraitStep = 62f;

        private static void ChBTrait(Scr624Ctx c, Widget row, int index)
        {
            if (row == null || _chBA == null) return;
            float step = _bTraitStep;
            if (step >= 62f)
            {
                c.Put(row, F624.ML, -6f); c.Put(row, F624.MR, -6f);
                float sw = c.Orig(row, F624.SW) > 0f ? c.Orig(row, F624.SW) : 74f, sh = c.Orig(row, F624.SH) > 0f ? c.Orig(row, F624.SH) : 75f;
                c.Put(row, F624.SW, sw); c.Put(row, F624.SH, sh);
                c.BInsert(row, "b_tr" + index, _chBA, "trait_ring", (sw - 56f) * 0.5f, (sh - 56f) * 0.5f, (sw - 56f) * 0.5f, (sh - 56f) * 0.5f, 1f, 99);
                return;
            }
            // 299r3 (R2-48): wiecej niz 3 cechy - widzet cechy (obrazek gry rozciagany na widzet) w kroku step, krazek o 6 j. mniejszy
            float ring = step - 6f, img = (float)Math.Round(ring * 74f / 56f);
            float m = (step - img) * 0.5f;
            c.Put(row, F624.SW, img); c.Put(row, F624.SH, img);
            c.Put(row, F624.ML, m); c.Put(row, F624.MR, m);
            float pad = (img - ring) * 0.5f;
            c.BInsert(row, "b_tr" + index, _chBA, "trait_ring", pad, pad, pad, pad, 1f, 99);
        }

        // ------------------------------------------------------------ zakladki Banner Kings (Decisions / Education / Faith) nad komnata

        private static void ChBBk(Scr624Ctx c, ChAssetsB a)
        {
            if (_chBk == null) return;
            c.Put(_chBk, F624.MT, BTabTop);
            c.Put(_chBk, F624.MR, BRoomRight);
            Sprite n = a.Get("tab"), h = a.Get("tab_h"), s = a.Get("tab_s");
            _bTabFs = BTabFont;
            // szerokosc wedlug napisu (14 j. marginesu z kazdej strony, ikona 20), suma + 5 j. odstepu na przycisk = szerokosc komnaty 376
            // recenzja 299: przycisk z pustym napisem (wiara wylaczona w BK) o szerokosci 0 i poza suma; marginesy 2,5 j. z obu stron KAZDEGO przycisku
            float sum = 0f;
            int cnt = 0;
            for (int i = 0; i < _chBk.ChildCount; i++)
            {
                var btn = _chBk.GetChild(i) as BrushWidget;
                if (btn == null || Scr624Ctx.BaseName(c.GameBrush(btn)) != "Header.Tab.Center") continue;
                if (BTabText(btn) == null) { c.Put(btn, F624.SW, 0f); c.Put(btn, F624.ML, 0f); c.Put(btn, F624.MR, 0f); continue; }   // szerokosc 0 zamiast IsVisible - wiara wlaczona pozniej wraca sama
                if (!btn.IsVisible) continue;
                sum += BTabWant(btn);
                cnt++;
            }
            if (cnt == 0) return;
            float avail = (BRoomLeft - BRoomRight) - 5f * cnt;
            // 299r4 (R3-65): padding 16 j. z obu stron - zamiast sciskania zakladek mniejsze pismo (18 -> najmniej 13 j.), dopiero potem k < 1
            while (_bTabFs > 13 && sum > avail)
            {
                _bTabFs--;
                sum = 0f;
                for (int i = 0; i < _chBk.ChildCount; i++)
                {
                    var btn = _chBk.GetChild(i) as BrushWidget;
                    if (btn == null || Scr624Ctx.BaseName(c.GameBrush(btn)) != "Header.Tab.Center" || !btn.IsVisible || BTabText(btn) == null) continue;
                    sum += BTabWant(btn);
                }
            }
            float k = sum > avail && sum > 1f ? avail / sum : 1f;
            int idx = 0;
            for (int i = 0; i < _chBk.ChildCount; i++)
            {
                var btn = _chBk.GetChild(i) as BrushWidget;
                if (btn == null || Scr624Ctx.BaseName(c.GameBrush(btn)) != "Header.Tab.Center" || !btn.IsVisible || BTabText(btn) == null) continue;
                float tw = (float)Math.Floor(BTabWant(btn) * k);
                c.Put(btn, F624.SW, tw);
                c.Put(btn, F624.SH, BTabH);
                c.Put(btn, F624.MT, 0f);
                c.Put(btn, F624.ML, 2.5f); c.Put(btn, F624.MR, 2.5f);
                var b = c.Own(btn);
                if (b != null && n != null)
                {
                    Flat(b);
                    Scr624Ctx.StyleStates(b, "Default", n, h ?? n, s ?? n, s ?? n, n);
                    Scr624Ctx.LayerSprite(b, "Selected", s ?? n, true);
                }
                // ikona wedlug napisu (Faith / Education / Decisions, takze tlumaczenia z tym rdzeniem); nieznany napis - wedlug miejsca OD KONCA
                // (XML BK: Faith, Education, Decisions - Decisions zawsze ostatni, Faith znika pierwszy)
                string icon = BTabIcon(BTabText(btn), cnt - 1 - idx);
                // 299r3 (R2-47): aktywna zakladka - jasniejsza skora (tab_s, nasz widzet pod napisem) i mosiezny trojkat pod nia (grot w dol na
                // komnate). 299r3b (recenzja): zakladki BK otwieraja okna (IsSelected nie wystarcza) - aktywna = ta, ktorej okno jest teraz
                // widoczne (Faith - siatki postaci, Education - okno z przewijanym panelem BK), Decisions i nieznane - IsSelected; ChBTabsSync co 10 klatek
                bool act = ChBTabActive(icon, btn);
                var actW = c.BInsert(btn, "b_bkact" + i, a, "tab_s", 0f, 0f, 0f, 0f, act ? 1f : 0f, 0);
                c.BInsert(btn, "b_bkic" + i, a, icon, BTabPad, 12f, 0f, 0f, 1f, 99, 20f, 20f);   // 299r4 (R3-65): ikona 16 j. od lewej krawedzi
                var triW = c.BInsert(btn, "b_bktri" + i, a, "tab_tri", 0f, 0f, 0f, -9f, act ? 1f : 0f, 99, 18f, 10f, HorizontalAlignment.Center, VerticalAlignment.Bottom);
                _chBTabs[btn] = new TabRec { Act = actW, Tri = triW, Icon = icon, On = act };
                for (int t = 0; t < btn.ChildCount; t++)
                {
                    var txt = btn.GetChild(t) as TextWidget;
                    if (txt == null || Scr624Ctx.IsOurs(txt)) continue;
                    var tb = c.Own(txt);
                    Scr624Ctx.Ink(tb, BOnIron, _bTabFs);   // 299r1: krytyka E30 - napis zakladki 13 j. za maly; 299r3 (R2-47): 18 j.; 299r4: pismo B 13-18 j.
                    ChBSerif(tb);
                    if (tb != null)
                        foreach (var st in tb.Styles)
                        {
                            if (st == null) continue;
                            st.TextGlowRadius = 0f; st.TextBlur = 0f;
                            st.TextOutlineAmount = 0.1f; st.TextOutlineColor = new Color(0f, 0f, 0f, 1f);
                        }
                    // 299r4 (R3-65): napis od ikony (16 + 20 + 6 j.) do 16 j. przed prawa krawedzia
                    c.Put(txt, F624.ML, BTabPad + 20f + BTabIconGap); c.Put(txt, F624.MR, BTabPad);
                    ChBCaps(c, txt, "b_bkcap" + i, _bTabFs, BOnIron, true, null);   // 299r3b (recenzja): DECISIONS / EDUCATION / FAITH jak na makiecie
                }
                idx++;
            }
        }

        private const int BTabFont = 18;
        private const float BTabPad = 16f, BTabIconGap = 6f;   // 299r4 (R3-65): padding zakladki 16 j., ikona 20 j. + 6 j. do napisu
        private static int _bTabFs = BTabFont;

        private static string BTabText(Widget btn)
        {
            for (int t = 0; t < btn.ChildCount; t++)
            {
                var txt = btn.GetChild(t) as TextWidget;
                if (txt != null && !Scr624Ctx.IsOurs(txt)) return string.IsNullOrEmpty(txt.Text) ? null : txt.Text;
            }
            return "?";   // przycisk bez napisu gry - liczony (nie ukrywany)
        }

        /// <summary>Ikona zakladki BK: napis zawiera rdzen (bez wielkosci liter) - "faith"/"relig"/"wiar" gwiazda, "educ"/"eduk" klepsydra,
        /// "decis"/"decyz" pieczec; inaczej wedlug miejsca od konca (0 Decisions, 1 Education, 2 Faith).</summary>
        private static string BTabIcon(string text, int fromEnd)
        {
            string t = text != null ? text.ToLowerInvariant() : "";
            if (t.Contains("faith") || t.Contains("relig") || t.Contains("wiar")) return "ic_star";
            if (t.Contains("educ") || t.Contains("eduk")) return "ic_book";
            if (t.Contains("decis") || t.Contains("decyz")) return "ic_seal";
            return fromEnd <= 0 ? "ic_seal" : fromEnd == 1 ? "ic_book" : "ic_star";
        }

        /// <summary>299r4 (R3-65): szerokosc zakladki = 16 + ikona 20 + 6 + napis wersalikami (metryka pisma B przy _bTabFs) + 16 j.</summary>
        private static float BTabWant(Widget btn)
        {
            string s = null;
            for (int t = 0; t < btn.ChildCount; t++) { var txt = btn.GetChild(t) as TextWidget; if (txt != null && !Scr624Ctx.IsOurs(txt) && txt.Text != null) { s = txt.Text; break; } }
            return BTabPad + 20f + BTabIconGap + PismoW(BUpper(s ?? "DECISION"), _bTabFs) + BTabPad;
        }

        /// <summary>299r4: szerokosc napisu w j. pismem B (ChBSerifFont) przy rozmiarze size - jak gra (XAdvance + 0,5 na znak) x size / Font.Size;
        /// bez czcionki - szacunek 0,63 rozmiaru na znak.</summary>
        internal static float PismoW(string s, float size)
        {
            if (string.IsNullOrEmpty(s)) return 0f;
            var f = ChBSerifFont();
            if (f == null || f.Size <= 0 || f.Characters == null) return s.Length * size * 0.63f;
            float w = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                TaleWorlds.TwoDimension.BitmapFontCharacter fc;
                if (!f.Characters.TryGetValue(s[i], out fc) && !f.Characters.TryGetValue(0, out fc)) { w += f.Size * 0.5f + 0.5f; continue; }
                w += fc.XAdvance + 0.5f;
            }
            return (float)Math.Ceiling(w * size / f.Size);
        }

        // ------------------------------------------------------------ przyciski Cancel | Done | Reset

        private static void ChBButtons(Scr624Ctx c, ChAssetsB a, bool geo)
        {
            // 299r4 (R3-64): pas akcji postaci = wspolny komponent ekranow 624 (KitBar624, wolany po ekranie z CloseButtonsB) - tu nic
            if (KitOwns(c)) return;
            var close = FindCloseButtons(c, c.Root);
            if (close == null || !Scr624Ctx.IsType(close.GetType(), "DialogButtonsParentWidget")) return;
            Widget cancel = close.FindChild("CancelButton"), confirmParent = close.FindChild("ConfirmButtonParent"), reset = close.FindChild("ResetButton");
            Widget confirm = confirmParent != null ? confirmParent.FindChild("ConfirmButton") : null;
            for (int i = 0; i < close.ChildCount; i++)
            {
                var ch = close.GetChild(i);
                var spr = ch != null && !(ch is BrushWidget) ? c.OrigSprite(ch) : null;
                if (spr != null && ChShort(spr.Name) == "triple_button_frame") c.PutSpr(ch, null);
            }
            var cb = close as BrushWidget;
            if (cb != null) { var b0 = c.Own(cb); if (b0 != null) Scr624Ctx.HideLayers(b0); }
            c.Put(close, F624.SW, BButtonsW);
            c.Put(close, F624.SH, 56f);
            if (geo && close.HorizontalAlignment == HorizontalAlignment.Center)
            {
                float cx = _bInBar ? _bGapC : _bSc;
                // 299r1: zdjecie - Cancel x 1010, Done pod panelem liczb: rodzic przyciskow to NIE caly ekran (panel srodka gry), wiec srodek
                // liczony od srodka rodzica z ukladu (po animacji wejscia; przed nia - zapisany margines zostaje)
                var par = close.ParentWidget;
                float pc = _bW * 0.5f;
                bool ok = true;
                if (par != null && BHasLayout(par))
                {
                    ok = c.IntroDone && Math.Abs(par.PositionXOffset) < 0.5f && Math.Abs(close.PositionXOffset) < 0.5f;
                    pc = BX(par) + BSX(par) * 0.5f;
                }
                if (ok)
                {
                    c.Put(close, F624.ML, (float)Math.Round(2f * (cx - pc)));
                    c.Put(close, F624.MR, 0f);
                }
                if (_bInBar && par != null && BHasLayout(par) && BHasLayout(close) && c.IntroDone)
                    BNudge(c, close, F624.PY, BY(close) + BSY(close) * 0.5f, _bH - 1080f + 1032f);   // os pasa przyciskow makiety (y 1005..1060)
                else if (_bInBar) c.Put(close, F624.MB, Math.Max(4f, _bH - 1060f));
            }
            // 299r3 (R2-47 / R2-3): jeden zestaw przyciskow B - Cancel wtorny (skora + mosiezny rant), Done glowny (czarne zelazo, rant 3 j.), napis
            // #ead6a2 Galahad; bez czerwonego laku i plaskiego mosiadzu
            ChBButton(c, a, cancel, "btn_leather", 160f, 52f, BBtnText, true);
            if (cancel != null) { c.PutHA(cancel, HorizontalAlignment.Left); c.Put(cancel, F624.ML, 0f); c.PutVA(cancel, VerticalAlignment.Center); }
            if (confirmParent != null)
            {
                c.Put(confirmParent, F624.SW, 290f); c.Put(confirmParent, F624.SH, 52f);
                c.PutHA(confirmParent, HorizontalAlignment.Left); c.Put(confirmParent, F624.ML, 180f); c.PutVA(confirmParent, VerticalAlignment.Center);
            }
            ChBButton(c, a, confirm, "btn_iron", 0f, 0f, BBtnText, true);
            ChBButton(c, a, reset, "btn_round", 50f, 50f, BInk);
            if (reset != null) { c.PutHA(reset, HorizontalAlignment.Right); c.Put(reset, F624.MR, 0f); c.Put(reset, F624.ML, 0f); c.PutVA(reset, VerticalAlignment.Center); }
            // 299r2: w pasie (wneka miedzy czesciami paska) przyciski stoja pod linia celowo - jak rod (624y-rod); kontrola nad linia tylko
            // poza pasem. W pasie - kontrola w poziomie: rzad przyciskow miedzy koncem nawigacji i panelem liczb B (W-730), inaczej KOLIZJA w logu.
            if (!_bInBar) c.WatchClear("przyciski zamkniecia", close);
            else if (c.IntroDone && BHasLayout(close) && close.IsVisible)
            {
                float bl = BX(close), br = bl + BSX(close);
                if (br > _bGapR + 0.5f || bl < _bGapL - 0.5f)
                {
                    c.Collisions++;
                    if (!_chBGapLogged)
                    {
                        _chBGapLogged = true;
                        Log.Info("KOLIZJA 624: postac/przyciski w pasie x " + bl.ToString("0.#") + ".." + br.ToString("0.#") + " poza wneka " + _bGapL.ToString("0") + ".." + _bGapR.ToString("0") + " j. (panel liczb B od " + (_bW - BBarPanelW).ToString("0") + ").");
                    }
                }
            }
        }

        private static void ChBButton(Scr624Ctx c, ChAssetsB a, Widget w, string art, float sw, float sh, Color text, bool caps = false)
        {
            var bw = w as BrushWidget;
            if (bw == null) return;
            if (sw > 0f) { c.Put(bw, F624.SW, sw); c.Put(bw, F624.SH, sh); }
            var b = c.Own(bw);
            Sprite n = a.Get(art), h = a.Get(art + "_h"), p = a.Get(art + "_p"), d = a.Get(art + "_d");
            if (b != null && n != null)
            {
                Flat(b);
                Scr624Ctx.StyleStates(b, "Default", n, h ?? n, p ?? n, null, d ?? n);
                foreach (var stn in new[] { "Default", "Hovered", "Pressed", "Disabled" }) LayerAlpha(b, stn, "Default", 1f);
                foreach (var st in b.Styles) if (st != null) { var l = st.GetLayer("Default"); if (l != null) { if (l.ValueFactor != 0f) l.ValueFactor = 0f; if (l.SaturationFactor != 0f) l.SaturationFactor = 0f; } }
            }
            for (int i = 0; i < w.ChildCount; i++)
            {
                var tw = w.GetChild(i) as TextWidget;
                if (tw == null || Scr624Ctx.IsOurs(tw)) continue;
                var tb = c.Own(tw);
                Scr624Ctx.Ink(tb, text);
                ChBSerif(tb);
                if (tb != null)
                    foreach (var st in tb.Styles)
                    {
                        if (st == null) continue;
                        if (st.Name == "Disabled") st.FontColor = BBtnTextOff;   // nieaktywny: tekst #8a7656 (R2-3 chce #6b5a40, ale na metalu 60% to ok. 2:1 - jasniej dla kontrastu min. 3:1)
                        st.TextGlowRadius = 0f; st.TextBlur = 0f;
                        bool light = Ink624.Lum(text) > 0.5f;
                        st.TextOutlineAmount = light ? 0.1f : 0f;
                        st.TextShadowOffset = light ? 1f : 0f;
                        if (light) st.TextOutlineColor = new Color(0f, 0f, 0f, 1f);
                    }
                // 299r3b (recenzja R2-47): CANCEL / DONE wersalikami jak na makiecie (nasz napis, nieaktywny przycisk - kolor nieaktywny)
                if (caps && tb != null)
                {
                    int fs = tb.DefaultStyle != null && tb.DefaultStyle.FontSize > 0 ? tb.DefaultStyle.FontSize : 20;
                    ChBCaps(c, tw, "b_btncap_" + (w.Id ?? "x"), fs, text, Ink624.Lum(text) > 0.5f, w, BBtnTextOff);
                }
            }
        }

        // ------------------------------------------------------------ 299r3b: napisy wersalikami (kapitaliki B) nad napisem gry

        private sealed class CapsRec { internal TextWidget Ours; internal string Src; internal Widget Btn; internal Color On, Off; internal bool Dis; }
        private static readonly Dictionary<TextWidget, CapsRec> _chBCaps = new Dictionary<TextWidget, CapsRec>();

        /// <summary>299r3b (recenzja R2-47): napis gry wersalikami Galahad - napis gry przezroczysty (alfa tekstu 0 w naszym pedzlu), nasz napis
        /// (dziecko napisu gry, ten sam prostokat i wyrownanie) z BUpper(tekst gry); tekst i kolor nieaktywnego przycisku (btn) przepisywane co
        /// klatke w ChBCapsSync (imie postaci zmienia sie strzalkami / lista). Bez czcionki Galahad - nic (zostaje napis gry).</summary>
        private static TextWidget ChBCaps(Scr624Ctx c, TextWidget tw, string key, int size, Color col, bool shade, Widget btn, Color off = default(Color))
        {
            if (tw == null || ChBSerifFont() == null) return null;
            var gb = c.GameBrush(tw);
            var own = c.Own(tw);
            if (gb == null || own == null) return null;
            foreach (var st in own.Styles) if (st != null && st.TextAlphaFactor != 0f) st.TextAlphaFactor = 0f;
            var ot = c.BText(tw, key, gb, size, col, 0f, 0f, HorizontalAlignment.Left, VerticalAlignment.Top, 0f, 0f, 0f, 0f, own.TextHorizontalAlignment, shade, true);
            if (ot == null) return null;
            CapsRec r;
            if (!_chBCaps.TryGetValue(tw, out r)) { r = new CapsRec(); _chBCaps[tw] = r; }
            r.Ours = ot; r.Btn = btn; r.On = col; r.Off = btn != null ? off : col; r.Src = null; r.Dis = !(btn != null && btn.IsDisabled);
            ChBCapsSync1(tw, r);
            return ot;
        }

        private static void ChBCapsSync1(TextWidget tw, CapsRec r)
        {
            if (r.Ours == null) return;
            if (!ReferenceEquals(tw.Text, r.Src)) { r.Src = tw.Text; Scr624Ctx.BSetText(r.Ours, BUpper(r.Src)); }
            bool dis = r.Btn != null && r.Btn.IsDisabled;
            if (dis == r.Dis) return;
            r.Dis = dis;
            var br = r.Ours.ReadOnlyBrush;
            if (br == null) return;
            Color want = dis ? r.Off : r.On;
            foreach (var st in br.Styles) if (st != null) st.FontColor = want;
        }

        private static void ChBCapsSync()
        {
            foreach (var kv in _chBCaps) if (kv.Key != null && kv.Key.ParentWidget != null) ChBCapsSync1(kv.Key, kv.Value);
        }

        // ------------------------------------------------------------ 299r3b: aktywna zakladka BK wedlug widocznego okna

        private sealed class TabRec { internal Widget Act, Tri; internal string Icon; internal bool On; }
        private static readonly Dictionary<Widget, TabRec> _chBTabs = new Dictionary<Widget, TabRec>();
        private static int _chBTabTick;

        private static bool ChBTabActive(string icon, Widget btn)
        {
            if (icon == "ic_star") return ChBFaithOpen();
            if (icon == "ic_book") return ChBEduOpen();
            var bb = btn as ButtonWidget;
            return bb != null && bb.IsSelected;
        }

        private static bool ChBFaithOpen()
        {
            for (int i = 0; i < _chPeopleGrids.Count; i++) if (_chPeopleGrids[i] != null && VisibleChain(_chPeopleGrids[i])) return true;
            return false;
        }

        /// <summary>Okno Education BK: widoczne okno (attribute_popup_canvas) z przewijanym panelem BK (EncyclopediaTroopScrollablePanel) i bez
        /// siatek postaci (te sa w oknie Faith).</summary>
        private static bool ChBEduOpen()
        {
            for (int i = 0; i < _chPopPanels.Count; i++)
            {
                var p = _chPopPanels[i];
                if (p == null || !VisibleChain(p)) continue;
                bool scroll = false;
                for (int k = 0; k < p.ChildCount && !scroll; k++) { var ch = p.GetChild(k); scroll = ch != null && Scr624Ctx.IsType(ch.GetType(), "EncyclopediaTroopScrollablePanel"); }
                if (!scroll) continue;
                bool faith = false;
                for (int g = 0; g < _chPeopleGrids.Count && !faith; g++)
                    for (var w = _chPeopleGrids[g]; w != null && !faith; w = w.ParentWidget) faith = ReferenceEquals(w, p);
                if (!faith) return true;
            }
            return false;
        }

        private static void ChBTabsSync()
        {
            if (_chBTabs.Count == 0 || ++_chBTabTick < 10) return;
            _chBTabTick = 0;
            foreach (var kv in _chBTabs)
            {
                var r = kv.Value;
                bool on = ChBTabActive(r.Icon, kv.Key);
                if (on == r.On) continue;   // alfa tylko przy zmianie (wejscie ChBIntroFade nie miga)
                r.On = on;
                if (r.Act != null) r.Act.AlphaFactor = on ? 1f : 0f;
                if (r.Tri != null) r.Tri.AlphaFactor = on ? 1f : 0f;
            }
        }

        // ------------------------------------------------------------ okna: atrybut gry, Education i Faith (BK)

        private static Widget _chBAttrAdd;
        private static Sprite _chBPlusGlyph;

        /// <summary>299r2: ikona "+" gry (przycisk Focus, CharacterDeveloper\add_focus_button_circle) ze SpriteData; null - brak.</summary>
        private static Sprite ChBPlusGlyph()
        {
            if (_chBPlusGlyph != null) return _chBPlusGlyph;
            try { _chBPlusGlyph = UIResourceManager.SpriteData != null ? UIResourceManager.SpriteData.GetSprite("CharacterDeveloper\\add_focus_button_circle") : null; }
            catch { _chBPlusGlyph = null; }
            return _chBPlusGlyph;
        }

        private static void ChBPopups(Scr624Ctx c, ChAssetsB a)
        {
            // 299r2 (krytyka P3): "+" okna atrybutu = czarny medalion gry z czerwonym krzyzykiem - w B ten sam mosiezny "+" co Focus (64 j.),
            // nieaktywny (brak wolnych punktow) przygaszony
            // recenzja 299r2: znak "+" jest wpieczony w obrazek gry plus_button, a nasze plus/plus_h to gladkie krazki (przy Focus znak daje
            // osobna ikona). Znak = ikona "+" gry z przycisku Focus (add_focus_button_circle) w BIconLight, 32 j. na srodku krazka 64; nieaktywny
            // przycisk - znak przygaszony jak krazek (Flat zeruje ColorFactor 0,5 stylu Disabled, zostaje sama alfa 0,55). Brak ikony gry -
            // przycisk zostaje w pedzlu gry (znak gry lepszy niz pusty krazek).
            var aadd = _chBAttrAdd as BrushWidget;
            var glyph = aadd != null ? ChBPlusGlyph() : null;
            if (aadd != null && glyph != null)
            {
                c.Put(aadd, F624.SW, 64f); c.Put(aadd, F624.SH, 64f);
                var ab = c.Own(aadd);
                Sprite pn = a.Get("plus"), ph = a.Get("plus_h");
                if (ab != null && pn != null)
                {
                    // pedzel gry: osobna warstwa na kazdy stan (Default / Hovered / Pressed, ukryte poza swoim stylem) - obrazek B w kazdej
                    Flat(ab);
                    Scr624Ctx.LayerSprite(ab, "Default", pn, true);
                    Scr624Ctx.LayerSprite(ab, "Hovered", ph ?? pn, true);
                    Scr624Ctx.LayerSprite(ab, "Pressed", pn, true);
                    LayerAlpha(ab, "Disabled", "Default", 0.85f);
                    var gw = c.BInsert(aadd, "b_attr_plus", a, "plus", 0f, 0f, 0f, 0f, aadd.IsDisabled ? 0.85f : 1f, 99, 32f, 32f,
                                       HorizontalAlignment.Center, VerticalAlignment.Center);
                    if (gw != null)
                    {
                        if (!ReferenceEquals(gw.Sprite, glyph)) gw.Sprite = glyph;
                        if (gw.Color != BIconLight) gw.Color = BIconLight;
                    }
                }
            }
            for (int i = 0; i < _chPopFrames.Count; i++)
            {
                var spr = c.OrigSprite(_chPopFrames[i]);
                if (spr != null && ChShort(spr.Name) == "scroll_hide") continue;   // 299r3: maska dolu tresci - ChBPopInside
                c.PutSpr(_chPopFrames[i], null);
            }
            var div = a.Get("rule_line");
            for (int i = 0; i < _chPopDiv.Count; i++) { c.PutSpr(_chPopDiv[i], div); c.PutCol(_chPopDiv[i], Color.White); }
            // 299r3 (R2-49): Choose Book / Language / Lifestyle - przycisk wtorny B (skora + mosiezny rant, napis #ead6a2 Galahad) zamiast
            // jasnozoltych tabliczek; napisy przycisku poza przejsciem atramentu (jasne pismo na skorze)
            _chBPopBtnSet.Clear();
            for (int i = 0; i < _chPopBtns.Count; i++)
            {
                var bw = _chPopBtns[i] as BrushWidget;
                if (bw == null) continue;
                var b = c.Own(bw);
                if (b == null) continue;
                Scr624Ctx.HideLayers(b);
                var bg = c.BInsert(bw, "b_popbtn" + i, a, "btn_leather", 0f, 0f, 0f, 0f, 1f, 0);
                if (bg != null) { float al = bw.IsDisabled ? 0.6f : 1f; if (bg.AlphaFactor != al) bg.AlphaFactor = al; }
                _chBPopBtnSet.Add(bw);
                for (int k = 0; k < bw.ChildCount; k++)
                {
                    var tw = bw.GetChild(k) as BrushWidget;
                    if (tw == null || Scr624Ctx.IsOurs(tw) || !(tw is TextWidget || tw is RichTextWidget)) continue;
                    var tb = c.Own(tw);
                    Scr624Ctx.Ink(tb, BBtnText);
                    if (tb != null)
                        foreach (var st in tb.Styles)
                        {
                            if (st == null) continue;
                            st.TextGlowRadius = 0f; st.TextBlur = 0f; st.TextOutlineAmount = 0.1f; st.TextOutlineColor = new Color(0f, 0f, 0f, 1f);
                        }
                    if (ChBSerif(tb)) ChRichFontRefresh(tw);
                }
            }
            for (int i = 0; i < _chPopPanels.Count; i++)
            {
                var p = _chPopPanels[i];
                c.PutSpr(p, null);
                var sh = c.BInsert(p, "b_pop" + i, a, "sheet:frame_all:parch_pop_e", -8f, -8f, -8f, -8f, 1f, 0);
                ChBPopParch(a, p, sh);
                var overlay = p.ParentWidget ?? p;
                c.InkPass(overlay, _chBPopInkExcept);
                ChUnshade(c, overlay);
                if (overlay.IsVisible && p.IsVisible) c.WatchClear("okno " + i, p);
                ChBEduFlip(p);
                if (VisibleChain(p))
                {
                    if (ChBIsEdu(p)) ChBEduFit(c, p);
                    else if (ChBIsFaith(p)) ChBFaithHead(c, a, p);
                    ChBPopInside(c, a, p);
                }
                if (Scr624Ctx.IsType(p.GetType(), "CharacterDeveloperAttributeInspectionPopupWidget")) ChBAttrFit(c, p);
            }
            ChBCloseX(c);
            for (int i = 0; i < _chPeopleGrids.Count && i < 4; i++)
            {
                var g = _chPeopleGrids[i];
                if (!VisibleChain(g)) continue;
                // 299r2 (krytyka P3/N8): komorka BK 100x120, portret 80 na srodku, podpis 30 j. pod portretem (PY 34) - podpis wychodzil 14 j.
                // pod komorke i byl przyciety przez portrety nastepnego rzedu. W B komorka 140, portret od gory komorki (6 j.), podpis miesci 2 linie.
                if (g is GridWidget && c.PutMember(g, "DefaultCellHeight", BPersonCellH) && Math.Abs(((GridWidget)g).DefaultCellHeight - BPersonCellH) < 0.01f && !_chBPeopleDirty.Contains(g))
                {
                    _chBPeopleDirty.Add(g);
                    ChBDirty(g);
                }
                c.Rows("bpeople" + i, g, _chBPersonStyle);
            }
            ChLifeFont(c);
        }

        /// <summary>299r4 (R3-67, zdjecie ekran624-postac-atrybut: 250 j. pustki pod ikonami umiejetnosci, naglowek "VIG" krojem gry): okno
        /// atrybutu (AttributeInspectPopup gry 533x627) - gorna czesc (ListPanel SuggestedHeight 450, lista umiejetnosci StretchToParent)
        /// wysokosci tresci (CoverChildren), okno = gora + 177 j. (25 nad gora + 20 + dolna czesc gry 132 j. liczona od dolu - kreska
        /// podzialu MarginBottom 125 zostaje na miejscu), najmniej 360 j.; nazwa atrybutu pismem B (kapitaliki szeryfowe).</summary>
        private static void ChBAttrFit(Scr624Ctx c, Widget pop)
        {
            Widget main = null;
            for (int i = 0; i < pop.ChildCount && main == null; i++) { var ch = pop.GetChild(i); if (ch is ListPanel && !Scr624Ctx.IsOurs(ch)) main = ch; }
            var upper = main != null && main.ChildCount > 0 ? main.GetChild(0) as ListPanel : null;
            if (upper == null) return;
            c.PutHP(upper, SizePolicy.CoverChildren);
            TextWidget head = null;
            for (int i = 0; i < upper.ChildCount; i++)
            {
                var ch = upper.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (head == null && ch is TextWidget) head = (TextWidget)ch;
                if (ch is ListPanel && ch.HeightSizePolicy == SizePolicy.StretchToParent) { c.PutHP(ch, SizePolicy.CoverChildren); c.Put(ch, F624.MB, 16f); }
                if (ch is TextWidget && Math.Abs(c.Orig(ch, F624.MB) - 40f) < 0.5f) c.Put(ch, F624.MB, 24f);   // tekst "Increasing ..." - 24 j. nad dolem gornej czesci
            }
            if (head != null)
            {
                var hb = c.Own(head);
                if (hb != null) { ChBSerif(hb); Scr624Ctx.Ink(hb, BInkHead); Unshade624(hb); }
            }
            if (!c.IntroDone || !BHasLayout(upper) || !VisibleChain(pop)) return;
            float want = (float)Math.Round(Math.Max(360f, BSY(upper) + 177f));
            if (Math.Abs(pop.SuggestedHeight - want) > 0.5f) c.Put(pop, F624.SH, want);
        }

        /// <summary>299r4 (R3-67: X okna atrybutu poza rama, na narozniku): krzyzyk zamkniecia okien postaci (Attribute.Close.Button,
        /// Popup.CloseButton), ktorego rodzic to okno z _chPopPanels - 40 j. w prawym gornym rogu, 12 j. wewnatrz ramy B (rama ok. 10 j.
        /// za krawedzia okna -8 + 18 j.). Inne krzyzyki (rodzic nie jest oknem) - bez zmian.</summary>
        private static void ChBCloseX(Scr624Ctx c)
        {
            for (int i = 0; i < _chCloseX.Count; i++)
            {
                var x = _chCloseX[i];
                var par = x != null ? x.ParentWidget : null;
                if (par == null) continue;
                if (_chPopPanels.Contains(par))
                {
                    c.Put(x, F624.SW, BCloseD); c.Put(x, F624.SH, BCloseD);
                    c.PutHA(x, HorizontalAlignment.Right); c.PutVA(x, VerticalAlignment.Top);
                    c.Put(x, F624.ML, 0f); c.Put(x, F624.MB, 0f);
                    c.Put(x, F624.MR, BCloseIn); c.Put(x, F624.MT, BCloseIn);
                    c.Put(x, F624.PX, 0f); c.Put(x, F624.PY, 0f);
                    ChBCloseLook(c, x);
                    continue;
                }
                // 299r5 (R4-48: X okna Faith na narozniku ramy): X Faith BK jest RODZENSTWEM okna (oba na srodku, X z MarginLeft = szerokosc okna,
                // MarginBottom = wysokosc) - srodek X w prawym gornym rogu WNETRZA okna (12 j. od ramy B jak w Education i atrybucie)
                Widget pop = null;
                for (int k = 0; k < par.ChildCount && pop == null; k++) { var ch = par.GetChild(k); if (ch != null && _chPopPanels.Contains(ch)) pop = ch; }
                if (pop == null || pop.WidthSizePolicy != SizePolicy.Fixed || pop.HeightSizePolicy != SizePolicy.Fixed) continue;
                float pw = pop.SuggestedWidth, ph = pop.SuggestedHeight;
                if (pw < 100f || ph < 100f) continue;
                c.Put(x, F624.SW, BCloseD); c.Put(x, F624.SH, BCloseD);
                c.PutHA(x, HorizontalAlignment.Center); c.PutVA(x, VerticalAlignment.Center);
                float off = BCloseIn + BCloseD * 0.5f;
                c.Put(x, F624.ML, (float)Math.Round(pw - 2f * off)); c.Put(x, F624.MR, 0f);
                c.Put(x, F624.MB, (float)Math.Round(ph - 2f * off)); c.Put(x, F624.MT, 0f);
                c.Put(x, F624.PX, 0f); c.Put(x, F624.PY, 0f);
                ChBCloseLook(c, x);
            }
        }

        private const float BCloseD = 40f, BCloseIn = 22f;   // medalion 40 j.; 22 j. od krawedzi okna = 12 j. wewnatrz ramy B (rama ok. 10 j. poza oknem)

        /// <summary>299r5 (R4-47/48: maly czarny X gry / czerwony X Faith): krzyzyk jako kuty medalion B (zelazo, mosiezny rant, grawerowany
        /// mosiezny X - postacB close_x / close_x_h), stany przez nasze obrazki; brak grafiki - wyglad gry.</summary>
        private static void ChBCloseLook(Scr624Ctx c, Widget x)
        {
            var a = _chBA;
            var bw = x as BrushWidget;
            if (a == null || bw == null) return;
            Sprite n = a.Get("close_x"), h = a.Get("close_x_h") ?? n;
            if (n == null) return;
            var b = c.Own(bw);
            if (b == null) return;
            Flat(b);
            Scr624Ctx.StyleStates(b, "Default", n, h, h, n, n);
            foreach (var stn in new[] { "Default", "Hovered", "Pressed", "Selected", "Disabled" }) LayerAlpha(b, stn, "Default", 1f);
        }

        // ------------------------------------------------------------ 299r5 (R4-47): okno Education do tresci

        private static Widget _chBEduFitPop;

        /// <summary>Okno Education BK: przewijany panel BK jest BEZPOSREDNIM dzieckiem okna (w Faith - wnuk, pod Widget z gradientami).</summary>
        private static bool ChBIsEdu(Widget p)
        {
            for (int k = 0; k < p.ChildCount; k++) { var ch = p.GetChild(k); if (ch != null && Scr624Ctx.IsType(ch.GetType(), "EncyclopediaTroopScrollablePanel")) return true; }
            return false;
        }

        private static bool ChBIsFaith(Widget p)
        {
            for (int g = 0; g < _chPeopleGrids.Count; g++)
                for (var w = _chPeopleGrids[g]; w != null; w = w.ParentWidget) if (ReferenceEquals(w, p)) return true;
            return false;
        }

        /// <summary>299r5 (R4-47: pusty pergamin 740x780): wysokosc okna z tresci - zapas gry pod trescia (2 x 100 j. MarginBottom) zdjety do
        /// 24 j., okno = tresc + 24 j. (przyciecie podniesione o 24 j. w ChBPopInside) + 8, najmniej 360 j., najwyzej wysokosc gry (dluzsza tresc
        /// przewija sie jak dotad, z maska dolu). Tresc miesci sie - suwak sam znika (AutoHideScrollBars gry), maska dolu ukryta.</summary>
        private static void ChBEduFit(Scr624Ctx c, Widget p)
        {
            var inner = c.FindById(p, "InnerPanel");
            if (inner == null) return;
            c.Put(inner, F624.MB, 0f);
            var box = inner.ChildCount > 0 ? inner.GetChild(0) : null;
            if (box != null && !Scr624Ctx.IsOurs(box)) c.Put(box, F624.MB, 24f);
            if (!c.IntroDone || !BHasLayout(inner)) return;
            float cap = c.Orig(p, F624.SH) > 100f ? c.Orig(p, F624.SH) : 800f;
            float want = (float)Math.Round(BSY(inner) + 24f + 8f);
            bool fits = want <= cap;
            want = Math.Max(360f, Math.Min(cap, want));
            if (Math.Abs(p.SuggestedHeight - want) > 0.5f) c.Put(p, F624.SH, want);
            _chBEduFitPop = fits ? p : null;
        }

        // ------------------------------------------------------------ 299r5 (R4-48): okno Faith - kartusz FAITH, linia opisu, herby pustych portretow

        private static readonly System.Text.RegularExpressions.Regex _bTags = new System.Text.RegularExpressions.Regex("<[^>]*>");
        private static readonly List<Widget> _chBFaithWalk = new List<Widget>();

        /// <summary>Kartusz (mosiezna tabliczka 260x36 j., napis zakladki Faith kapitalikami) 20 j. pod gorna krawedzia okna, pod nim linia opisu
        /// (wiara postaci z naglowka BK - HeroFaithText, bez niej nazwa wiary); przewijana tresc 84 j. nizej. Napisy pismem B.</summary>
        private static void ChBFaithHead(Scr624Ctx c, ChAssetsB a, Widget p)
        {
            Widget content = null;
            for (int k = 0; k < p.ChildCount && content == null; k++)
            {
                var ch = p.GetChild(k);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                for (int j = 0; j < ch.ChildCount; j++) { var g = ch.GetChild(j); if (g != null && Scr624Ctx.IsType(g.GetType(), "EncyclopediaTroopScrollablePanel")) { content = ch; break; } }
            }
            if (content == null) return;
            c.Put(content, F624.MT, Math.Max(c.Orig(content, F624.MT), BFaithTop));
            // napisy z drzewa okna (bez siatek postaci): pierwszy pedzel Clan.Leader.Text - zrodlo klonu, pierwsze dwa niepuste - wiara postaci i nazwa
            Brush src = null;
            string faith = null, rel = null;
            RichTextWidget faithW = null;
            _chBFaithWalk.Clear();
            _chBFaithWalk.Add(content);
            for (int i = 0; i < _chBFaithWalk.Count && i < 3000; i++)
            {
                var w = _chBFaithWalk[i];
                if (ChPeopleGrid(w)) continue;
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) _chBFaithWalk.Add(ch); }
                var rt = w as RichTextWidget;
                if (rt == null) continue;
                var gb = c.GameBrush(rt);
                if (Scr624Ctx.BaseName(gb) != "Clan.Leader.Text") continue;
                if (src == null) src = gb;
                string t = rt.Text != null ? _bTags.Replace(rt.Text, "").Trim() : "";
                if (t.Length == 0) continue;
                if (faith == null) { faith = t; faithW = rt; } else if (rel == null) { rel = t; break; }
            }
            _chBFaithWalk.Clear();
            if (src == null) for (int g = 0; g < _chPeopleGrids.Count && src == null; g++) src = ChBAnyTextBrush(c, _chPeopleGrids[g]);
            if (src == null) return;
            var plate = c.BInsert(p, "b_fplate", a, "plate", 0f, 20f, 0f, 0f, 1f, 99, 260f, 36f, HorizontalAlignment.Center, VerticalAlignment.Top);
            if (plate != null)
            {
                var tt = c.BText(plate, "b_fplate_t", src, 19, BInkHead, 0f, 0f, HorizontalAlignment.Center, VerticalAlignment.Center, 16f, 2f, 16f, 0f, TextHorizontalAlignment.Center, false, true);
                Scr624Ctx.BSetText(tt, ChBFaithWord());
            }
            // 299r5b (recenzja: linia opisu powtarzala pierwszy wiersz tresci): pierwszy napis tresci (wiara postaci) przeniesiony do linii
            // opisu - napis gry ukryty z zapisem, gdy lezy w stosie (ListPanel - bez dziury); inaczej linia opisu pusta (napis gry zostaje)
            string line = "";
            if (faithW != null && faithW.ParentWidget is ListPanel) { c.PutVis(faithW, false); line = faith; }
            var dt = c.BText(p, "b_fdesc", src, 18, BInkBody, 0f, 26f, HorizontalAlignment.Left, VerticalAlignment.Top, 48f, 58f, 48f, 0f, TextHorizontalAlignment.Center, false, false);
            if (dt != null)
            {
                if (dt.IsVisible != (line.Length > 0)) dt.IsVisible = line.Length > 0;
                Scr624Ctx.BSetText(dt, line);
            }
        }

        private const float BFaithTop = 84f;

        private static Brush ChBAnyTextBrush(Scr624Ctx c, Widget root)
        {
            if (root == null) return null;
            for (int i = 0; i < root.ChildCount && i < 4; i++)
            {
                var row = root.GetChild(i);
                if (row == null) continue;
                for (int k = 0; k < row.ChildCount; k++) { var tw = row.GetChild(k) as TextWidget; if (tw != null && !Scr624Ctx.IsOurs(tw)) return c.GameBrush(tw); }
            }
            return null;
        }

        /// <summary>Napis kartusza: napis zakladki Faith BK (tlumaczenie gry) wersalikami; brak - FAITH.</summary>
        private static string ChBFaithWord()
        {
            if (_chBk != null)
                for (int i = 0; i < _chBk.ChildCount; i++)
                {
                    var btn = _chBk.GetChild(i) as BrushWidget;
                    if (btn == null) continue;
                    string t = BTabText(btn);
                    if (t == null) continue;
                    string l = t.ToLowerInvariant();
                    if (l.Contains("faith") || l.Contains("relig") || l.Contains("wiar")) return BUpper(t);
                }
            return "FAITH";
        }

        // pusty portret = herb rodu postaci (nazwa podpisu -> bohater -> Clan.Banner), widoczny tylko, gdy portret gry nie ma tekstury
        private sealed class BanRec { internal Widget Row; internal TextureWidget Img; internal TextWidget Name; internal MaskedTextureWidget Ban; internal string Src; }
        private static readonly Dictionary<Widget, BanRec> _chBBan = new Dictionary<Widget, BanRec>();
        private static Dictionary<string, string> _chBHeroBan;
        private static int _chBBanTick;

        private static string ChBBannerOf(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (_chBHeroBan == null)
            {
                _chBHeroBan = new Dictionary<string, string>(StringComparer.Ordinal);
                try
                {
                    foreach (var list in new[] { TaleWorlds.CampaignSystem.Hero.AllAliveHeroes, TaleWorlds.CampaignSystem.Hero.DeadOrDisabledHeroes })
                    {
                        if (list == null) continue;
                        foreach (var h in list)
                        {
                            if (h == null || h.Name == null) continue;
                            var cl = h.Clan;
                            var ban = cl != null ? cl.Banner : null;
                            string code = ban != null ? ban.BannerCode : null;
                            if (string.IsNullOrEmpty(code)) continue;
                            string n = h.Name.ToString();
                            string had;
                            // 299r5b (recenzja: te same imiona = zly rod): imie wieloznaczne (rozne herby) - pusty kod, herbu nie ma
                            if (!_chBHeroBan.TryGetValue(n, out had)) _chBHeroBan[n] = code;
                            else if (had.Length > 0 && !string.Equals(had, code, StringComparison.Ordinal)) _chBHeroBan[n] = "";
                        }
                    }
                }
                catch (Exception e) { Log.Info(P + "postac B: herby okna Faith - lista bohaterow niedostepna (" + e.GetType().Name + ")."); }
            }
            string r, nm = name.Trim();
            if (_chBHeroBan.TryGetValue(nm, out r)) return r.Length > 0 ? r : null;
            // imie z tytulem ("Ser Jaime Lannister", "Lord ..."): kolejno bez pierwszego slowa (najwyzej 2 slowa tytulu)
            for (int k = 0; k < 2; k++)
            {
                int sp = nm.IndexOf(' ');
                if (sp <= 0 || sp >= nm.Length - 1) break;
                nm = nm.Substring(sp + 1).Trim();
                if (_chBHeroBan.TryGetValue(nm, out r)) return r.Length > 0 ? r : null;
            }
            return null;
        }

        /// <summary>Herb rodu pod portretem wiersza Faith (MaskedTextureWidget z dostawca herbow gry, pedzel maski herbu encyklopedii).</summary>
        private static void ChBPersonBanner(Scr624Ctx c, Widget row)
        {
            TextureWidget img = null;
            TextWidget name = null;
            for (int i = 0; i < row.ChildCount; i++)
            {
                var ch = row.GetChild(i);
                if (ch == null || Scr624Ctx.IsOurs(ch)) continue;
                if (img == null && ch is TextureWidget && Scr624Ctx.IsType(ch.GetType(), "ImageIdentifierWidget")) img = (TextureWidget)ch;
                else if (name == null && ch is TextWidget && Scr624Ctx.BaseName(c.GameBrush((TextWidget)ch)) == "TownManagement.GovernorPopup.Name.Text") name = (TextWidget)ch;
            }
            if (img == null || name == null) return;
            BanRec r;
            if (!_chBBan.TryGetValue(row, out r)) { r = new BanRec { Row = row }; _chBBan[row] = r; }
            r.Img = img; r.Name = name;
            if (r.Ban == null || r.Ban.ParentWidget == null)
            {
                Brush mb = null;
                try { mb = row.Context != null ? row.Context.GetBrush("Encyclopedia.Clan.Banner") : null; } catch { mb = null; }
                if (mb == null) return;
                var ban = new MaskedTextureWidget(row.Context) { DoNotAcceptEvents = true, DoNotPassEventsToChildren = true };
                try { ban.Brush = mb.Clone(); ban.TextureProviderName = "BannerImageTextureProvider"; ban.IsBig = false; ban.AdditionalArgs = ""; }
                catch (Exception e) { c.Stumble("herb Faith", e); return; }
                if (!c.BAdopt(row, "b_pban" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(row), ban, 1)) return;
                ban.WidthSizePolicy = SizePolicy.Fixed; ban.HeightSizePolicy = SizePolicy.Fixed;
                ban.SuggestedWidth = 44f; ban.SuggestedHeight = 56f;
                ban.HorizontalAlignment = HorizontalAlignment.Center; ban.VerticalAlignment = VerticalAlignment.Top; ban.MarginTop = 12f;
                ban.IsVisible = false;
                r.Ban = ban;
                r.Src = null;
            }
            ChBPersonBannerSync(r);
        }

        private static void ChBPersonBannerSync(BanRec r)
        {
            if (r.Ban == null || r.Name == null || r.Img == null) return;
            string nm = r.Name.Text ?? "";
            if (!string.Equals(nm, r.Src, StringComparison.Ordinal))
            {
                r.Src = nm;
                string code = ChBBannerOf(nm) ?? "";
                if (!string.Equals(r.Ban.ImageId, code, StringComparison.Ordinal)) r.Ban.ImageId = code;
            }
            bool vis = !string.IsNullOrEmpty(r.Ban.ImageId) && r.Img.Texture == null;
            if (r.Ban.IsVisible != vis) r.Ban.IsVisible = vis;
        }

        /// <summary>Co 6 klatek przy otwartym oknie Faith: herb tylko pod pustym portretem (portret gry wyrenderowany - herb ukryty).</summary>
        private static void ChBPersonBannerTick()
        {
            if (_chBBan.Count == 0 || ++_chBBanTick < 6) return;
            _chBBanTick = 0;
            foreach (var kv in _chBBan)
            {
                var r = kv.Value;
                if (r == null || r.Row == null || r.Row.ParentWidget == null || !r.Row.IsVisible) continue;
                try { ChBPersonBannerSync(r); } catch { }
            }
        }

        private static readonly HashSet<Widget> _chBPopBtnSet = new HashSet<Widget>();
        private static readonly Func<Widget, bool> _chBPopInkExcept = w => ChInkExcept(w) || _chBPopBtnSet.Contains(w);
        private static readonly List<Widget> _chBPopWalk = new List<Widget>();

        /// <summary>299r3 (R2-49, R2-50): wnetrze okien Education i Faith BK - suwaki przewijania B (rowek 8 j. + mosiezny uchwyt 14 j. zamiast
        /// szarych gry), tresc przycieta 24 j. nad dolem ramy (bylo przy samej ramie - "Invested focus" uciety) z maska pergaminu nad przycieciem
        /// (tekst gasnie), naglowki sekcji (Books, Languages, Lifestyle, tytul okna) kapitalikami B z mosieznym przerywnikiem, "Book Sellers"
        /// pod tytulem na osi okna (nie luzno w rogu).</summary>
        private static void ChBPopInside(Scr624Ctx c, ChAssetsB a, Widget p)
        {
            _chBPopWalk.Clear();
            for (int k = 0; k < p.ChildCount; k++) { var ch = p.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) _chBPopWalk.Add(ch); }
            Sprite bed = a.Get("sb_bed"), hnd = a.Get("sb_handle"), shade = a.Get("clip_shade"), rule = a.Get("rule_line");
            for (int i = 0; i < _chBPopWalk.Count && i < 3000; i++)
            {
                var w = _chBPopWalk[i];
                if (ChPeopleGrid(w)) continue;   // setki portretow - osobno (ChBPerson)
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) _chBPopWalk.Add(ch); }
                string id = w.Id;
                // 299r3b (recenzja): obrazek w warstwie pedzla / Sprite widzetu rozciaga sie caly (karby uchwytu i zaokraglone konce
                // rowka znieksztalcone przy innej wysokosci) - rowek i uchwyt jako nasze widzety 9 wycinkow (konce stale), karby uchwytu
                // osobnym obrazkiem o stalym rozmiarze na srodku
                if (id == "ScrollbarBed" && bed != null)
                {
                    c.PutSpr(w, null); c.Put(w, F624.SW, 8f);
                    c.BInsert(w, "b_sbb" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(w), a, "sb_bed", 0f, 0f, 0f, 0f, 1f, 0);
                    continue;
                }
                if (id == "ScrollbarHandle" && hnd != null && w is BrushWidget)
                {
                    var sb = w.ParentWidget as ScrollbarWidget;
                    if (sb == null || sb.AlignmentAxis == AlignmentAxis.Vertical)
                    {
                        var hb = c.Own((BrushWidget)w);
                        if (hb != null) { Flat(hb); Scr624Ctx.HideLayers(hb); }
                        c.Put(w, F624.SW, 14f);
                        int hk = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(w);
                        c.BInsert(w, "b_sbh" + hk, a, "sb_handle", 0f, 0f, 0f, 0f, 1f, 0);
                        c.BInsert(w, "b_sbg" + hk, a, "sb_grip", 0f, 0f, 0f, 0f, 1f, 99, 14f, 12f, HorizontalAlignment.Center, VerticalAlignment.Center);
                    }
                    continue;
                }
                if (id == "RightSideRect" && ChBClipRect(w)) { c.Put(w, F624.MB, c.Orig(w, F624.MB) + 24f); continue; }
                var spr = c.OrigSprite(w);
                if (spr != null && ChShort(spr.Name) == "scroll_hide" && shade != null)
                {
                    c.PutSpr(w, shade); c.PutCol(w, Color.White); c.Put(w, F624.Alpha, ReferenceEquals(p, _chBEduFitPop) ? 0f : 1f);   // 299r5: okno do tresci - bez maski
                    c.Put(w, F624.SH, 44f); c.Put(w, F624.MB, 24f); c.Put(w, F624.ML, 16f); c.Put(w, F624.MR, 30f);
                    continue;
                }
                var bw = w as BrushWidget;
                if (bw == null) continue;
                string bn = Scr624Ctx.BaseName(c.GameBrush(bw));
                if (bn == "SPOptions.CollapserLine" && rule != null)
                {
                    var lb = c.Own(bw);
                    if (lb != null) { Flat(lb); Scr624Ctx.LayerSprite(lb, "Default", rule, true); }
                    c.Put(w, F624.SH, 4f);
                }
                else if (bn == "Encyclopedia.SubPage.Header.Text" && w is TextWidget) ChBPopHead(c, (TextWidget)w);
            }
            _chBPopWalk.Clear();
        }

        /// <summary>Okno przewijane BK: RightSideRect przycinajacy tresc (rodzic ScrollablePanel) - tylko taki podnosimy o 24 j.</summary>
        private static bool ChBClipRect(Widget w) { return w.ClipContents && w.ParentWidget != null && Scr624Ctx.IsType(w.ParentWidget.GetType(), "ScrollablePanel"); }

        /// <summary>Naglowek sekcji okna BK kapitalikami B: napis gry przezroczysty, nasz (Galahad, wersaliki, 0,8 rozmiaru gry, atrament) w jego
        /// miejscu; "Book Sellers" (rodzenstwo tytulu okna wyrownane w prawo) - na osi okna pod tytulem.</summary>
        private static void ChBPopHead(Scr624Ctx c, TextWidget tw)
        {
            if (ChBSerifFont() == null) return;
            var gb = c.GameBrush(tw);
            var b = c.Own(tw);
            if (gb == null || b == null) return;
            foreach (var st in b.Styles) if (st != null && st.TextAlphaFactor != 0f) st.TextAlphaFactor = 0f;
            int size = Math.Max(18, (int)Math.Round((gb.DefaultStyle != null && gb.DefaultStyle.FontSize > 0 ? gb.DefaultStyle.FontSize : 32) * 0.8f));
            bool title = tw.WidthSizePolicy == SizePolicy.StretchToParent;
            // 299r5 (R4-47 REGRESJA, zdjecie ekran624-postac-edukacja: pusty pergamin z samym tytulem na srodku): nasz napis byl StretchToParent
            // w obie strony, a napis gry ma wysokosc (i szerokosc naglowkow sekcji) CoverChildren - rozmiar dziecka Stretch = caly dostepny obszar,
            // wiec tytul rozpychal sie na wysokosc okna (napis na srodku, reszta tresci pod dolem okna, suwak z malym uchwytem). Teraz staly rozmiar:
            // wysokosc linii (1,4 x rozmiar), szerokosc naglowka sekcji z metryki pisma B (tytul - szerokosc rodzica, ten jest Stretch).
            string up = BUpper(tw.Text);
            float lh = (float)Math.Ceiling(size * 1.4f);
            float tw0 = title ? 0f : (float)Math.Ceiling(ChBTextW(ChBSerifFont(), up, size) + 12f);
            if (!title && tw0 < 24f) tw0 = 24f;
            var ot = c.BText(tw, "b_ph" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(tw), gb, size, BInkHead, tw0, lh, HorizontalAlignment.Left, VerticalAlignment.Center,
                             0f, 0f, 0f, 0f, title ? TextHorizontalAlignment.Center : TextHorizontalAlignment.Left, false, true);
            Scr624Ctx.BSetText(ot, up);
            if (!title) return;
            var lp = tw.ParentWidget;
            if (lp == null) return;
            int ix = lp.GetChildIndex(tw);
            var next = ix >= 0 && ix + 1 < lp.ChildCount ? lp.GetChild(ix + 1) : null;
            if (next == null || Scr624Ctx.IsOurs(next) || next is TextWidget) return;
            if (next.HorizontalAlignment == HorizontalAlignment.Right || _chBBookSellers.Contains(next))
            {
                c.PutHA(next, HorizontalAlignment.Center);
                // 299r3b (recenzja): w pionowym ListPanelu przycisk jest juz pod tytulem; w zwyklym rodzicu (nakladanie) - zszedlby na tytul,
                // wiec margines gorny = wysokosc tytulu + 8 j.
                var vlp = lp as ListPanel;
                bool stacked = vlp != null && vlp.StackLayout != null && (vlp.StackLayout.LayoutMethod == LayoutMethod.VerticalTopToBottom || vlp.StackLayout.LayoutMethod == LayoutMethod.VerticalBottomToTop);
                if (!stacked)
                {
                    float th = BHasLayout(tw) ? BSY(tw) : (tw.SuggestedHeight > 0f ? tw.SuggestedHeight : 40f);
                    if (th > 4f) c.Put(next, F624.MT, (float)Math.Round(c.Orig(next, F624.MT) + th + 8f));
                }
                _chBBookSellers.Add(next);
            }
        }

        private static readonly HashSet<Widget> _chBBookSellers = new HashSet<Widget>();

        private const float BPersonCellH = 144f;   // 299r3 (R2-50): wiersz +24 j. (gra 120)
        private static readonly HashSet<Widget> _chBPeopleDirty = new HashSet<Widget>();
        private static readonly Action<Scr624Ctx, Widget, int> _chBPersonStyle = ChBPerson;

        /// <summary>299r2: wiersz siatki postaci okna Faith w B - podpis jak w 290 (ChPerson), portret przy gorze komorki.
        /// 299r3 (R2-50): zdjecia r2 - sasiednie podpisy stykaly sie (podpis 117 j. w komorce ok. 111 j.), dlugie zachodzily na nastepny rzad, puste
        /// kafle szare. Kafel 95 j. (odstep kolumn ok. 16 j.), wnek skory w mosieznej ramce z pusta sylwetka (portret gry przykrywa wnetrze),
        /// podpis 95 j. w najwyzej 2 liniach - dluzszy skrocony z wielokropkiem (nasz napis, napis gry przezroczysty), komorka 144 j. (+24).</summary>
        private static void ChBPerson(Scr624Ctx c, Widget row, int index)
        {
            ChPerson(c, row, index);
            c.PutVA(row, VerticalAlignment.Top);
            c.Put(row, F624.MT, 6f);
            c.Put(row, F624.SW, BPersonW);
            var a = _chBA;
            var rb = row as BrushWidget;
            Sprite tile = a != null ? a.Get("person_tile") : null;
            Sprite sel = a != null ? a.Get("person_tile_s") ?? tile : null;
            Sprite hov = a != null ? a.Get("person_tile_h") ?? sel : null;   // recenzja r4 pkt 5: najechany lzejszy niz wybrany
            if (rb != null && tile != null && Scr624Ctx.BaseName(c.GameBrush(rb)) == "Encyclopedia.SubPage.Element")
            {
                var b = c.Own(rb);
                // 299r4 (R3-68: zaznaczony kafel ciemny bez wyjasnienia): najechany / wcisniety / wybrany - mosiezna obwodka 3 j. (person_tile_s),
                // pelna jasnosc we wszystkich stanach (gra przyciemniala warstwe w stanie Selected)
                if (b != null)
                {
                    Flat(b);
                    Scr624Ctx.StyleStates(b, "Default", tile, hov, sel, sel, tile);
                    foreach (var stn in new[] { "Default", "Hovered", "Pressed", "Selected", "Disabled" }) LayerAlpha(b, stn, "Default", 1f);
                    foreach (var st in b.Styles) if (st != null) { var l = st.GetLayer("Default"); if (l != null) { if (l.ValueFactor != 0f) l.ValueFactor = 0f; if (l.SaturationFactor != 0f) l.SaturationFactor = 0f; if (l.ColorFactor != 1f) l.ColorFactor = 1f; } }
                }
            }
            for (int i = 0; i < row.ChildCount; i++)
            {
                var tw = row.GetChild(i) as TextWidget;
                if (tw == null || Scr624Ctx.IsOurs(tw)) continue;
                var gb = c.GameBrush(tw);
                if (gb == null || Scr624Ctx.BaseName(gb) != "TownManagement.GovernorPopup.Name.Text") continue;
                c.Put(tw, F624.SW, BPersonW); c.Put(tw, F624.SH, 36f); c.Put(tw, F624.PY, 40f);
                ChBPersonName(c, row, tw);
            }
            // 299r3b (recenzja: sylwetka w 9 wycinkach kafla znieksztalca sie) - pusta sylwetka osobnym obrazkiem o stalym rozmiarze pod portretem
            // (indeks 0 = pod wszystkimi dziecmi wiersza; portret gry ja przykrywa)
            if (a != null) c.BInsert(row, "b_psil" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(row), a, "person_sil", 0f, 10f, 0f, 0f, 1f, 0, 46f, 46f,
                                     HorizontalAlignment.Center, VerticalAlignment.Top);
            // 299r5 (R4-48: puste sylwetki): pusty portret = herb rodu postaci
            try { ChBPersonBanner(c, row); } catch (Exception e) { c.Stumble("herb wiersza Faith", e); }
        }

        private sealed class PnRec { internal TextWidget Ours; internal Widget Row; internal string Src; }
        private static readonly Dictionary<TextWidget, PnRec> _chBPn = new Dictionary<TextWidget, PnRec>();
        private static readonly List<TextWidget> _chBPnDead = new List<TextWidget>();
        private static int _chBPnTick;

        /// <summary>299r3b (recenzja R2-50): podpis postaci okna Faith - krotki (najwyzej 2 linie po symulacji lamania wyrazow) zostaje napisem gry
        /// (alfa 1, nasz napis ukryty), dluzszy - nasz napis skrocony z wielokropkiem (napis gry alfa 0). Wiersze BK sa uzywane ponownie z inna
        /// postacia - ChBPersonSync co 6 klatek porownuje napis gry z zapamietanym i liczy na nowo.</summary>
        private static void ChBPersonName(Scr624Ctx c, Widget row, TextWidget tw)
        {
            var gb = c.GameBrush(tw);
            var own = c.Own(tw);
            if (gb == null || own == null) return;
            var f = own.Font ?? (UIResourceManager.FontFactory != null ? UIResourceManager.FontFactory.DefaultFont : null);
            int size = own.DefaultStyle != null && own.DefaultStyle.FontSize > 0 ? own.DefaultStyle.FontSize : 16;
            string name = tw.Text ?? "";
            float wrap = BPersonW - 6f;
            PnRec r;
            if (!_chBPn.TryGetValue(tw, out r)) { r = new PnRec(); _chBPn[tw] = r; }
            r.Row = row; r.Src = name;
            bool fits = f == null || ChBLines(f, name, size, wrap) <= 2;
            if (fits)
            {
                foreach (var st in own.Styles) if (st != null && st.TextAlphaFactor != 1f) st.TextAlphaFactor = 1f;
                if (r.Ours != null && r.Ours.IsVisible) r.Ours.IsVisible = false;
                return;
            }
            string ell = f.Characters != null && f.Characters.ContainsKey('…') ? "…" : "...";
            string cut = name;
            while (cut.Length > 4 && ChBLines(f, cut.TrimEnd(' ', ',') + ell, size, wrap) > 2) cut = cut.Substring(0, cut.Length - 1);
            cut = cut.TrimEnd(' ', ',') + ell;
            foreach (var st in own.Styles) if (st != null && st.TextAlphaFactor != 0f) st.TextAlphaFactor = 0f;
            Color col = own.DefaultStyle != null ? own.DefaultStyle.FontColor : Ink624.Text;
            var ot = c.BText(row, "b_pn" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(row), gb, size, col, BPersonW, 36f,
                             HorizontalAlignment.Center, VerticalAlignment.Bottom, 0f, 0f, 0f, -40f, TextHorizontalAlignment.Center);
            r.Ours = ot;
            if (ot != null) { if (!ot.IsVisible) ot.IsVisible = true; Scr624Ctx.BSetText(ot, cut); }
        }

        /// <summary>299r3b: podpisy Faith po ponownym uzyciu wiersza (inna postac w tym samym widzecie) - co 6 klatek, tylko przy otwartym oknie.</summary>
        private static void ChBPersonSync(Scr624Ctx c)
        {
            if (_chBPn.Count == 0 || ++_chBPnTick < 6) return;
            _chBPnTick = 0;
            bool open = false;
            for (int i = 0; i < _chPeopleGrids.Count && !open; i++) open = _chPeopleGrids[i] != null && VisibleChain(_chPeopleGrids[i]);
            if (!open) return;
            _chBPnDead.Clear();
            _chBPnTodo.Clear();
            foreach (var kv in _chBPn)
            {
                var tw = kv.Key;
                if (tw == null || tw.ParentWidget == null) _chBPnDead.Add(tw);   // wiersz usuniety z siatki
                else if (!string.Equals(tw.Text ?? "", kv.Value.Src, StringComparison.Ordinal)) _chBPnTodo.Add(tw);
            }
            for (int i = 0; i < _chBPnDead.Count; i++) if (_chBPnDead[i] != null) _chBPn.Remove(_chBPnDead[i]);
            for (int i = 0; i < _chBPnTodo.Count; i++) { var tw = _chBPnTodo[i]; ChBPersonName(c, _chBPn[tw].Row, tw); }
            _chBPnDead.Clear();
            _chBPnTodo.Clear();
        }

        private static readonly List<TextWidget> _chBPnTodo = new List<TextWidget>();

        /// <summary>299r3b: liczba linii napisu po lamaniu wyrazow (zachlannie, jak TextWidget) w szerokosci width; wyraz dluzszy niz linia -
        /// lamany po znakach.</summary>
        private static int ChBLines(TaleWorlds.TwoDimension.Font f, string s, float size, float width)
        {
            if (string.IsNullOrEmpty(s)) return 1;
            float sp = ChBTextW(f, " ", size), x = 0f;
            int lines = 1;
            foreach (var word in s.Split(' '))
            {
                if (word.Length == 0) continue;
                float ww = ChBTextW(f, word, size);
                if (x > 0f && x + sp + ww <= width) { x += sp + ww; continue; }
                if (x > 0f) { lines++; x = 0f; }
                while (ww > width) { lines++; ww -= width; }
                x = ww;
            }
            return lines;
        }

        private const float BPersonW = 95f;

        // 299r2 (krytyka P3): okno Education BK (EducationInspectPopup) uklada sekcje stosami "od dolu" (VerticalBottomToTop) - naglowki
        // Lifestyle/Languages/Books pod trescia, nazwa stylu zycia (GLADIATOR, 30) pod opisem i na nim. W B stosy tego okna od gory (z zapisem
        // pierwotnej metody; ChBForget oddaje ja przy wylaczeniu wygladu / zamknieciu). Okno rozpoznane po przewijanym panelu BK w oknie atrybutu.
        private static readonly Dictionary<ListPanel, LayoutMethod> _chBFlip = new Dictionary<ListPanel, LayoutMethod>();
        private static readonly HashSet<Widget> _chBFlipDone = new HashSet<Widget>();
        private static readonly List<Widget> _chBFlipWalk = new List<Widget>();

        private static void ChBEduFlip(Widget p)
        {
            if (p == null || !p.IsVisible || _chBFlipDone.Contains(p)) return;
            bool edu = false;
            for (int k = 0; k < p.ChildCount && !edu; k++) { var ch = p.GetChild(k); edu = ch != null && Scr624Ctx.IsType(ch.GetType(), "EncyclopediaTroopScrollablePanel"); }
            _chBFlipDone.Add(p);
            if (!edu) return;
            _chBFlipWalk.Clear();
            _chBFlipWalk.Add(p);
            int n = 0;
            for (int i = 0; i < _chBFlipWalk.Count && i < 4000; i++)
            {
                var w = _chBFlipWalk[i];
                var lp = w as ListPanel;
                if (lp != null && lp.StackLayout != null && lp.StackLayout.LayoutMethod == LayoutMethod.VerticalBottomToTop && !_chBFlip.ContainsKey(lp))
                {
                    _chBFlip[lp] = LayoutMethod.VerticalBottomToTop;
                    lp.StackLayout.LayoutMethod = LayoutMethod.VerticalTopToBottom; ChBDirty(lp);
                    n++;
                }
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null && !Scr624Ctx.IsOurs(ch)) _chBFlipWalk.Add(ch); }
            }
            _chBFlipWalk.Clear();
            if (n > 0) Log.Info(P + "postac B: okno Education BK - " + n + " stosow od gory (naglowki nad trescia).");
        }

        private static void ChBEduUnflip()
        {
            foreach (var kv in _chBFlip)
            {
                try
                {
                    var lp = kv.Key;
                    if (lp.StackLayout != null && lp.StackLayout.LayoutMethod == LayoutMethod.VerticalTopToBottom) { lp.StackLayout.LayoutMethod = kv.Value; ChBDirty(lp); }
                }
                catch { }
            }
            _chBFlip.Clear(); _chBFlipDone.Clear();
        }

        private static readonly string[] BPopParch = { "parch_pop_a", "parch_pop_w", "parch_pop_e", "parch_pop_f" };

        /// <summary>299r1b: pergamin okna we wlasnych wymiarach (recenzja: okna Education/Faith rozciagaly pergamin srodka z wpieczona linia
        /// cienia ramy) - z czterech plikow 4K (atrybut gorny 540x480, atrybut dolny 540x160, Education 760x820, Faith 1060x720 j.) ten
        /// o najmniejszej roznicy skali do zmierzonego panelu; bez pomiaru zostaje Education. Podmiana obrazka dziecka naszego arkusza.</summary>
        private static void ChBPopParch(ChAssetsB a, Widget panel, Widget sheet)
        {
            if (a == null || panel == null || sheet == null || sheet.ChildCount == 0 || !BHasLayout(panel)) return;
            float pw = BSX(panel), ph = BSY(panel);
            string best = null;
            double bd = double.MaxValue;
            for (int i = 0; i < BPopParch.Length; i++)
            {
                float gw, gh;
                if (!a.GameSize(BPopParch[i], out gw, out gh) || gw < 1f || gh < 1f) continue;
                double d = Math.Abs(Math.Log(pw / gw)) + Math.Abs(Math.Log(ph / gh));
                if (d < bd) { bd = d; best = BPopParch[i]; }
            }
            var inner = sheet.GetChild(0);
            var want = best != null ? a.Get(best) : null;
            if (inner != null && want != null && !ReferenceEquals(inner.Sprite, want)) inner.Sprite = want;
        }

        // ------------------------------------------------------------ lista towarzyszy

        private static readonly Action<Scr624Ctx, Widget, int> _chBDropRowStyle = ChBDropRow;

        private static void ChBDrop(Scr624Ctx c, ChAssetsB a)
        {
            var box = _chBDropBox as BrushWidget;
            if (box == null) return;
            var b = c.Own(box);
            if (b != null) Scr624Ctx.HideLayers(b);
            // 299r3 (R2-51): zdjecie r2 - czarny prostokat: tlo rozciagniete na cale pudlo 380 j. (VA Bottom), a widoczna jest tylko dolna czesc
            // (przyciecie do wysokosci listy) - gorna rama i skora poza kadrem, zostawala czern. Tlo wysokosci listy (+ 20 j. marginesu gry
            // pod lista + 6 j. u gory), przyklejone do dolu pudla: skora z mosiezna obwodka 2 j. i cieniem, cale w kadrze.
            // 299r4 (R3-67, zdjecie ekran624-postac-lista: brak obwodki i cienia, pierwszy wiersz przy krawedzi, zaznaczenie szersze): ramka
            // przycinajaca (DropdownClipWidget, ClipContents) bierze wysokosc z panelu przewijania, wiec obwodka i odstep musza byc W panelu:
            // lista z marginesem 10 j. u gory i u dolu (2 j. obwodki + 8 j. odstepu), panel bez marginesu gry 20 j. pod spodem (widoczny obszar =
            // dokladnie lista z odstepami), tlo skory z mosiezna obwodka 2 j. na ten obszar; cien 8 j. jako rodzenstwo ramki przycinajacej
            // (poza przycieciem, kopiuje jej wysokosc co klatke - takze w animacji otwierania).
            var panel = _chBDropList != null && _chBDropList.ParentWidget != null ? _chBDropList.ParentWidget.ParentWidget : null;
            if (_chBDropList != null) { c.Put(_chBDropList, F624.MT, 10f); c.Put(_chBDropList, F624.MB, 10f); }
            if (panel != null) c.Put(panel, F624.MB, 0f);
            ChBDropBg(c, a, box);
            var clip = box.ParentWidget;
            if (clip != null && clip.ClipContents) c.BInsertSibling(clip, "b_dropsh", a, "drop_sh", 8f, 1f);
            if (_chBDropList != null) c.Rows("bdrop", _chBDropList, _chBDropRowStyle);
        }

        private static float _chBDropOpenH = -1f;

        /// <summary>299r3b (recenzja): do pierwszego pomiaru listy (wysokosc 0) tlo NIE na cale pudlo (stary czarny prostokat) - ukryte (alfa 0);
        /// po pomiarze tlo wysokosci listy. ChBDropSync poprawia je co klatke, gdy lista jest otwarta i jej wysokosc sie zmienia.</summary>
        private static void ChBDropBg(Scr624Ctx c, ChAssetsB a, BrushWidget box)
        {
            Widget panel = _chBDropList != null && _chBDropList.ParentWidget != null ? _chBDropList.ParentWidget.ParentWidget : null;
            float ph = panel != null && BHasLayout(panel) ? BSY(panel) : 0f;
            _chBDropOpenH = ph;
            float bw = Math.Max(40f, BSX(box) > 10f ? BSX(box) : 434f);
            // 299r4 (R3-67): tlo dokladnie na widoczny obszar (panel bez marginesu dolnego, lista z odstepami 10 j. w panelu)
            if (ph > 10f) c.BInsert(box, "b_drop", a, "drop_bg", 0f, 0f, 0f, 0f, 1f, 0, bw, (float)Math.Round(ph), HorizontalAlignment.Center, VerticalAlignment.Bottom);
            else c.BInsert(box, "b_drop", a, "drop_bg", 0f, 0f, 0f, 0f, 0f, 0, bw, 40f, HorizontalAlignment.Center, VerticalAlignment.Bottom);
        }

        private static void ChBDropSync(Scr624Ctx c)
        {
            var box = _chBDropBox as BrushWidget;
            if (box == null || _chBA == null || !VisibleChain(box)) return;
            Widget panel = _chBDropList != null && _chBDropList.ParentWidget != null ? _chBDropList.ParentWidget.ParentWidget : null;
            float ph = panel != null && BHasLayout(panel) ? BSY(panel) : 0f;
            if (Math.Abs(ph - _chBDropOpenH) > 0.5f) ChBDropBg(c, _chBA, box);
        }

        /// <summary>Wiersz listy towarzyszy (Standard.DropdownItem) - 299r3 (R2-51): wiersz 34 j., napis #ead6a2 Galahad 19, najechany - jasniejsza
        /// skora z mosiezna listwa, wybrany - ochra z mosiezna listwa.</summary>
        private static void ChBDropRow(Scr624Ctx c, Widget row, int index)
        {
            var a = _chBA;
            if (row == null || a == null) return;
            c.Put(row, F624.SH, 34f);
            // 299r4 (R3-67): wiersz 8 j. od obwodki listy (2 + 8 = 10 j. od brzegu tla), zaznaczenie na cala szerokosc wiersza
            c.Put(row, F624.ML, 10f); c.Put(row, F624.MR, 10f);
            Sprite hs = a.Get("row_h"), ss = a.Get("row_s") ?? hs;
            for (int i = 0; i < row.ChildCount; i++)
            {
                var iw = row.GetChild(i) as BrushWidget;
                if (iw == null) continue;
                string bn = Scr624Ctx.BaseName(c.GameBrush(iw));
                if (bn == "Standard.DropdownItem")
                {
                    c.Put(iw, F624.ML, 0f); c.Put(iw, F624.MR, 0f);
                    var b = c.Own(iw);
                    if (b != null && hs != null)
                    {
                        Scr624Ctx.StyleStates(b, "Default", null, hs, ss, ss, null);
                        // pedzel gry: najechany 0,2, wybrany 0,5 alfy (szara belka na zdjeciu) - w B pelne obrazki
                        LayerAlpha(b, "Hovered", "Default", 0.9f); LayerAlpha(b, "Pressed", "Default", 1f); LayerAlpha(b, "Selected", "Default", 1f);
                    }
                }
                else if (iw is TextWidget)
                {
                    var tb = c.Own(iw);
                    Scr624Ctx.Ink(tb, BBtnText, 19);
                    ChBSerif(tb);
                    if (tb != null)
                        foreach (var st in tb.Styles)
                        {
                            if (st == null) continue;
                            st.TextGlowRadius = 0f; st.TextBlur = 0f; st.TextOutlineAmount = 0.1f; st.TextOutlineColor = new Color(0f, 0f, 0f, 1f);
                        }
                }
            }
        }

        // ------------------------------------------------------------ 299r3 (R2-53): animacja wejscia

        private static Widget _chBRoomW, _chBRoomFrameW;
        private struct FadeRec { internal float Orig, Set; }
        private static readonly Dictionary<Widget, FadeRec> _chBFade = new Dictionary<Widget, FadeRec>();
        private static readonly List<Widget> _chBFadeWalk = new List<Widget>();
        private static int _chBFadeTree, _chBFadeMoveAt;
        private static bool _chBFadeDone;

        /// <summary>299r3 (R2-53): zdjecie wejscia (0,2 s po otwarciu) - pikowana skora z zakladkami BK i ikonami cech, bez paneli (panele gry
        /// wjezdzaja z boku, a zakladki, prawa kolumna i komnata stoja od razu). Teraz zakladki BK, prawa kolumna (cechy, role, model) i komnata
        /// (tlo + rama) wchodza tym samym tempem co lewa karta: alfa = postep jej wjazdu (PX od -630 do 0; bez karty - czas 0,5 s).
        /// 299r3b (recenzja): zanim karta ruszy (PX jeszcze 0 w pierwszych klatkach) postep z czasu (0 przez 0,25 s, potem 0,5 s) - prawa kolumna
        /// nie miga; na koncu alfa gry oddana tylko tam, gdzie nadal stoi nasza wartosc (zmiany gry w czasie wejscia, np. trojkat zakladki, zostaja).</summary>
        private static void ChBIntroFade(Scr624Ctx c)
        {
            if (c.TreeAt != _chBFadeTree) { ChBFadeEnd(); _chBFadeTree = c.TreeAt; _chBFadeDone = false; _chBFadeMoveAt = 0; }
            if (_chBFadeDone) return;
            int dt = unchecked(Environment.TickCount - c.TreeAt);
            float off = _chLeft != null ? Math.Abs(_chLeft.PositionXOffset) : 0f;
            if (off > 0.5f && _chBFadeMoveAt == 0) _chBFadeMoveAt = dt == 0 ? 1 : dt;
            float p;
            if (_chLeft != null && _chBFadeMoveAt != 0) p = 1f - Math.Min(1f, off / 630f);   // karta jedzie (albo juz dojechala)
            else p = Math.Max(0f, Math.Min(1f, (dt - 250) / 500f));                          // karta jeszcze stoi albo jej brak - czas
            if ((p >= 0.995f && c.IntroDone) || dt > 1500) { ChBFadeEnd(); _chBFadeDone = true; return; }   // bezpiecznik 1,5 s
            _chBFadeWalk.Clear();
            if (_chBk != null) _chBFadeWalk.Add(_chBk);
            if (_chRightCol != null) _chBFadeWalk.Add(_chRightCol);
            if (_chBRoomW != null) _chBFadeWalk.Add(_chBRoomW);
            if (_chBRoomFrameW != null) _chBFadeWalk.Add(_chBRoomFrameW);
            for (int i = 0; i < _chBFadeWalk.Count && i < 800; i++)
            {
                var w = _chBFadeWalk[i];
                FadeRec r;
                if (!_chBFade.TryGetValue(w, out r)) r.Orig = w.AlphaFactor;
                else if (Math.Abs(w.AlphaFactor - r.Set) > 0.001f) r.Orig = w.AlphaFactor;   // gra (albo nasz kod) zmienil alfe w czasie wejscia
                r.Set = r.Orig * p;
                if (Math.Abs(w.AlphaFactor - r.Set) > 0.001f) w.AlphaFactor = r.Set;
                _chBFade[w] = r;
                for (int k = 0; k < w.ChildCount; k++) { var ch = w.GetChild(k); if (ch != null) _chBFadeWalk.Add(ch); }
            }
            _chBFadeWalk.Clear();
        }

        private static void ChBFadeEnd()
        {
            foreach (var kv in _chBFade)
                try
                {
                    var w = kv.Key;
                    // tylko gdy alfa to nadal nasza wartosc - inaczej zmiana gry z czasu wejscia zostaje
                    if (w != null && Math.Abs(w.AlphaFactor - kv.Value.Set) <= 0.001f && Math.Abs(w.AlphaFactor - kv.Value.Orig) > 0.001f) w.AlphaFactor = kv.Value.Orig;
                }
                catch { }
            _chBFade.Clear();
        }

        // ------------------------------------------------------------ miejsce nad paskiem i co klatke

        private static void RoomCharacterB(Scr624Ctx c)
        {
            // uklad B liczy wyglad (ApplyCharacterB) - tu tylko kontrola miejsca nad linia
            if (_chLeft != null) c.WatchClear("lewa karta", _chLeft);
            if (_chRightCol != null) c.WatchClear("prawa kolumna", _chRightCol);
        }

        private static int _chBPerkTick;

        private static void TickCharacterB(Scr624Ctx c)
        {
            if (!c.SkinApplied || _chBA == null) return;
            ChBIntroFade(c);
            ChBCapsSync();       // 299r3b: wersaliki imienia / zakladek / przyciskow
            ChBTabsSync();       // 299r3b: aktywna zakladka wg okna
            ChBPersonSync(c);    // 299r3b: podpisy Faith po ponownym uzyciu wiersza
            ChBPersonBannerTick();   // 299r5 (R4-48): herb pod pustym portretem
            ChBDropSync(c);      // 299r3b: tlo listy postaci wg wysokosci listy
            ChBTitleSync();
            ChBLevelPlate();
            ChBLimitPlate();
            ChBEffectsFit(c);
            // stan perkow - co 3 klatki (gra podmienia pedzel przy zmianie stanu)
            if (++_chBPerkTick >= 3)
            {
                _chBPerkTick = 0;
                var pl = _chBPerksList;
                if (pl != null && pl.ParentWidget != null)
                {
                    ChBRodHostEnsure(c, pl);
                    for (int i = 0; i < pl.ChildCount; i++) { var p = pl.GetChild(i); if (p != null && !Scr624Ctx.IsOurs(p)) ChBPerk(c, _chBA, p, false, i); }
                    ChBRodSweep(c, pl);
                }
            }
            var rt = _chBRoleTitle as TextWidget;
            if (rt != null && _chBRoleText != null && !ReferenceEquals(rt.Text, _chBRoleSrc)) { _chBRoleSrc = rt.Text; Scr624Ctx.BSetText(_chBRoleText, BUpper(_chBRoleSrc)); }
        }

        private static string _chBRoleSrc;   // napis gry Party Role ostatnio przepisany (bez nowego napisu co klatke)

        // ------------------------------------------------------------ autotest zdjec B (StewardReport618.Scr624Character.cs)

        private static int _chBSearch, _chBSearchClicks, _chBSearchWait;
        private static bool _chBListOpen, _chBHintOn;
        private static Widget _chBHint;
        private static bool _chBIntroWant;
        private static int _chBIntroAt;
        private static MethodInfo _mEventFired;

        /// <summary>Szukanie postaci do zdjecia (1 - co najmniej 2 role w druzynie, 2 - co najmniej 3 cechy): co 4 klatki nastepna postac
        /// (NextCharacterButton), najwyzej 20 razy (ok. 1,4 s przy 60 FPS, czekanie autotestu 4,5 s); wynik w logu. Recenzja 299: wolane z
        /// TickCharacter624 w KAZDYM stylu - pola ukladu B (lista rol, cechy) zbiera tu ChBScan (tylko odczyt drzewa).</summary>
        private static void ChBSearchTick(Scr624Ctx c)
        {
            if (_chBSearch == 0) return;
            if (++_chBSearchWait < 4) return;
            _chBSearchWait = 0;
            ChScan(c);
            if (_chMovie != null) ChBScan(c);
            bool ok = _chBSearch == 1 ? (_chBRoleStats != null && ChBCountVisible(_chBRoleStats) >= 2) : (_chBTraitsList != null && _chBTraitsList.ChildCount >= 3);
            if (ok)
            {
                Log.Info(P + "postac B (autotest): " + (_chBSearch == 1 ? "postac z 2+ rolami" : "postac z 3+ cechami") + " - po " + _chBSearchClicks + " zmianach postaci.");
                _chBSearch = 0;
                return;
            }
            if (_chBSearchClicks >= 20 || _chNext == null || !ChClick(_chNext))
            {
                Log.Info(P + "postac B (autotest): " + (_chBSearch == 1 ? "brak postaci z 2+ rolami" : "brak postaci z 3+ cechami") + " (" + _chBSearchClicks + " zmian) - zdjecie ostatniej.");
                _chBSearch = 0;
                return;
            }
            _chBSearchClicks++;
            c.Resweep = true;
        }

        private static int ChBCountVisible(Widget list)
        {
            int n = 0;
            for (int i = 0; i < list.ChildCount; i++)
            {
                var ch = list.GetChild(i);
                if (ch != null && ch.IsVisible && Geom624.SizeY(ch) > 1f) n++;
            }
            return n;
        }

        /// <summary>Zdjecie animacji wejscia: wywolywane co klatke z TickCharacter624 - 0,2 s po nowym drzewie (ekran otwarty ponownie przez autotest).</summary>
        private static void ChBIntroTick(Scr624Ctx c)
        {
            if (!_chBIntroWant || !c.HasTree) return;
            if (unchecked(c.TreeAt - _chBIntroAt) < 0) return;                    // stare drzewo (przed ponownym otwarciem)
            if (unchecked(Environment.TickCount - c.TreeAt) < 200) return;
            _chBIntroWant = false;
            try { StewardReport618.ChIntroShot624(); } catch (Exception e) { Log.Info(P + "postac B (autotest): zdjecie wejscia - " + e.GetType().Name + ": " + e.Message); }
        }

        /// <summary>Dodatkowe zdjecia B: "role", "cechy" (szukanie postaci w Tick), "lista" (otwarta lista towarzyszy), "perk" (dymek pierwszego
        /// widocznego perka - HoverBegin podpowiedzi), "wejscie" (ponowne otwarcie ekranu; zdjecie 0,2 s po otwarciu robi Tick, nazwa zwracana to
        /// zdjecie po ustaniu animacji). Zwraca nazwe zdjecia albo null (why - powod pominiecia).</summary>
        internal static string CharacterPhotoB624(string act, out string why)
        {
            why = null;
            var c = Ctx(Scr624.Character);
            ChBCloseExtras(c);
            if (c == null || !c.HasTree || c.Root == null) { why = "brak drzewa ekranu"; return null; }
            ChScan(c);
            if (_chMovie != null) ChBScan(c);   // recenzja 299: lista perkow, rol i cech w kazdym stylu (sam odczyt drzewa)
            switch (act)
            {
                case "role":
                case "cechy":
                    if (!RoomOn(Scr624.Character)) { why = "wyglad i miejsce nad paskiem wylaczone - brak klatek ekranu (szukanie postaci)"; return null; }
                    if (_chNext == null || !(_chNext is ButtonWidget) || ((ButtonWidget)_chNext).IsDisabled) { why = "jedna postac (brak towarzyszy)"; return null; }
                    _chBSearch = act == "role" ? 1 : 2;
                    _chBSearchClicks = 0; _chBSearchWait = 0;
                    return act;
                case "lista":
                    if (_chDropBtn == null) { why = "brak przycisku listy postaci"; return null; }
                    if (!ChClick(_chDropBtn)) { why = "lista nieaktywna (jedna postac)"; return null; }
                    _chBListOpen = true;
                    return act;
                case "perk":
                    {
                        Widget hint = null;
                        for (int i = 0; i < _chBPerks.Count && hint == null; i++)
                        {
                            var p = _chBPerks[i];
                            if (!VisibleChain(p)) continue;
                            for (int k = 0; k < p.ChildCount; k++) if (Scr624Ctx.IsType(p.GetChild(k).GetType(), "HintWidget")) { hint = p.GetChild(k); break; }
                        }
                        if (hint == null) { why = "brak widocznego perka z podpowiedzia"; return null; }
                        // 299r3 (R2-52): zdjecie r2 - dymek w (20,20) na kartuszu SKILLS: dymek gry stoi przy KURSORZE, a autotest trzymal kursor
                        // w rogu okna (CharacterCursorAway). Kursor na srodek perka przed HoverBegin - dymek przy perku, nad drzewkiem.
                        try
                        {
                            var pw = hint.ParentWidget ?? hint;
                            if (BHasLayout(pw))
                                TaleWorlds.InputSystem.Input.SetMousePosition((int)Math.Round(Geom624.PosX(pw) + Geom624.SizeX(pw) * 0.5f), (int)Math.Round(Geom624.PosY(pw) + Geom624.SizeY(pw) * 0.5f));
                        }
                        catch (Exception e) { Log.Info(P + "postac B (autotest): kursor na perk - " + e.GetType().Name + ": " + e.Message); }
                        if (!ChBFire(hint, "HoverBegin")) { why = "Widget.EventFired niedostepne"; return null; }
                        _chBHint = hint; _chBHintOn = true;
                        return act;
                    }
                case "wejscie":
                    {
                        var gsm = TaleWorlds.Core.Game.Current != null ? TaleWorlds.Core.Game.Current.GameStateManager : null;
                        if (gsm == null || !(gsm.ActiveState is TaleWorlds.CampaignSystem.GameState.CharacterDeveloperState)) { why = "na wierzchu nie ekran postaci"; return null; }
                        gsm.PopState();
                        gsm.PushState(gsm.CreateState<TaleWorlds.CampaignSystem.GameState.CharacterDeveloperState>());
                        _chBIntroWant = true;
                        _chBIntroAt = Environment.TickCount;
                        return "wejscie-po";
                    }
                case "1440p":
                    why = "zmiana rozmiaru okna gry w autotescie niedostepna (zdjecie innej rozdzielczosci - recznie)";
                    return null;
            }
            why = "nieznana akcja " + act;
            return null;
        }

        /// <summary>299r1 (krytyka A1): kursor w neutralny rog okna (lewy gorny, nad skora tla) przed zdjeciem - na zdjeciach ekranu postaci
        /// wisial dymek perka Corps-a-corps (kursor gry na srodku ekranu = na planszy perkow). Tylko autotest.</summary>
        internal static void CharacterCursorAway()
        {
            try { TaleWorlds.InputSystem.Input.SetMousePosition(6, 6); }
            catch (Exception e) { Log.Info(P + "postac B (autotest): kursor w rog - " + e.GetType().Name + ": " + e.Message); }
        }

        /// <summary>Recenzja 299: zamkniecie dodatkow poprzedniego zdjecia - wolane przed KAZDA akcja zdjec postaci (takze edukacja, wiara,
        /// atrybut ze sciezki 624), zeby dymek perka i lista nie zostawaly na kolejnych zdjeciach.</summary>
        internal static void CharacterCloseB624()
        {
            try { ChBCloseExtras(Ctx(Scr624.Character)); } catch (Exception e) { Log.Info(P + "postac B (autotest): zamkniecie dodatkow - " + e.GetType().Name + ": " + e.Message); }
        }

        /// <summary>Zamkniecie rzeczy otwartych przez poprzednie zdjecie (lista towarzyszy, dymek perka) przed nastepnym.</summary>
        private static void ChBCloseExtras(Scr624Ctx c)
        {
            if (_chBListOpen) { _chBListOpen = false; if (_chDropBtn != null) ChClick(_chDropBtn); }
            if (_chBHintOn) { _chBHintOn = false; if (_chBHint != null) ChBFire(_chBHint, "HoverEnd"); _chBHint = null; }
            _chBSearch = 0;
        }

        private static bool ChBFire(Widget w, string ev)
        {
            try
            {
                if (_mEventFired == null) _mEventFired = typeof(Widget).GetMethod("EventFired", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(string), typeof(object[]) }, null);
                if (_mEventFired == null) return false;
                _mEventFired.Invoke(w, new object[] { ev, new object[0] });
                return true;
            }
            catch (Exception e) { Log.Info(P + "postac B (autotest): " + ev + " - " + e.GetType().Name + ": " + e.Message); return false; }
        }
    }
}
