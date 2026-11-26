using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;
using UiTex = TaleWorlds.TwoDimension.Texture;

namespace Armoury
{
    /// <summary>
    /// 623p: obrazki gornej nakladki menu (osada, spotkanie) w stylu 1 z Modules\Armoury\Images\Gora623\1_parchment (generator tools/pasek623/gora1/gora.py):
    /// atlas.png (ikony wiersza osady, ramka portretu, przyciski paska postaci, rama zwoju, strzalka strony, plus, ikona wojny) + duze panele jako osobne PNG
    /// (top_left, top_right, enc_half_l/r, enc_centre) + manifest.json. Warianty ozdobnikow w tym samym katalogu: &lt;nazwa&gt;_plain.png (Cord only),
    /// &lt;nazwa&gt;_bare.png (None); Tapestry (2, 3) = plik podstawowy. Tekstury trzyma worek BarSkinAssets623 (te same LoadTex / Release co pasek).
    /// Brak katalogu, manifestu, atlasu albo ktoregos panelu - null (nakladka jak w grze, log raz). Brak tylko wariantu ozdobnikow - panel podstawowy i dopisek.
    /// </summary>
    internal sealed class TopSkinAssets623
    {
        internal const string Folder = StylB299.FolderA;
        private static readonly string[] OrnSuffix = { "_bare", "_plain", "", "" };

        internal int Orn;
        internal int Style = 1;                                       // 299: 1 - 1_parchment, 6 - 6_leather_iron (styl B, ozdobniki zawsze 0)
        /// <summary>299: kod grafiki styl * 10 + ozdobniki (porownania w MenuOverlaySkin623 - zmiana stylu albo ozdobnikow = nowa grafika).</summary>
        internal int Code { get { return Style * 10 + Orn; } }
        internal string Note = "", VariantNote = "";
        internal readonly Dictionary<string, ArmAtlasSprite623> S = new Dictionary<string, ArmAtlasSprite623>(StringComparer.Ordinal);
        internal Sprite[] TopLeft, TopLeftPlain, EncL, EncR;          // trzy wycinki (lewy rog, srodek, prawy rog)
        internal float TopLeftL, TopLeftR, TopLeftPlainL, TopLeftPlainR, EncLL, EncLR, EncRL, EncRR;
        internal Sprite TopRight, EncCentre, ArrasLayer;              // pojedyncze obrazki (ArrasLayer: tylko ozdobniki 2-3, ekrany szersze niz 16:9)
        internal Sprite[] TopRightS;                                  // 299r3 (R2-13): prawy panel w trzech wycinkach (styl B - panel zwezany do liczby portretow)
        internal float TopRightL, TopRightR;
        internal float ArrasW = 953f, ArrasH = 100f;
        internal Color Text, TextDark, Positive, Negative, Warning, NamePlayer, NameAlly, NameEnemy, NameNeutral;
        private readonly BarSkinAssets623 _bag = new BarSkinAssets623();   // tylko tekstury (LoadTex/Release)

        internal ArmAtlasSprite623 Get(string name)
        {
            ArmAtlasSprite623 s;
            return name != null && S.TryGetValue(name, out s) ? s : null;
        }

        /// <summary>299: style 6 - Gora623/6_leather_iron (ozdobniki 0); brak albo zly katalog B - null z powodem (nakladka jak w grze, log raz u wolajacego).</summary>
        internal static TopSkinAssets623 Load(int orn, int style, out string why)
        {
            why = null;
            style = StylB299.IsB(style) ? StylB299.Style : 1;   // 299r1: rodzina B (6..9) - jedna grafika gory
            if (orn < 0 || orn > 3) orn = 2;
            if (style == StylB299.Style) orn = 0;
            string folder = StylB299.FolderOf(style);
            string dir = StoryPictures.Dir(Path.Combine("Gora623", folder));
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) { why = "brak katalogu " + dir; return null; }
            var a = new TopSkinAssets623 { Orn = orn, Style = style };
            try
            {
                string mf = Path.Combine(dir, "manifest.json");
                if (!File.Exists(mf)) { why = "brak manifest.json w " + dir; return null; }
                var root = MiniJson623.Parse(File.ReadAllText(mf, Encoding.UTF8)) as Dictionary<string, object>;
                var images = root != null ? MiniJson623.Obj(root, "images") : null;
                var atlasInfo = root != null ? MiniJson623.Obj(root, "atlas") : null;
                if (images == null || atlasInfo == null) { why = "manifest.json bez 'images' albo 'atlas'"; return null; }
                var cols = MiniJson623.Obj(root, "colours");
                var ink = Color.ConvertStringToColor("#4a2e18FF");
                a.Text = BarSkinAssets623.Col(cols, "text", ink);
                a.TextDark = BarSkinAssets623.Col(cols, "text_dark", a.Text);
                a.Positive = BarSkinAssets623.Col(cols, "change_positive", Color.ConvertStringToColor("#24491aFF"));
                a.Negative = BarSkinAssets623.Col(cols, "change_negative", Color.ConvertStringToColor("#7a1e14FF"));
                a.Warning = BarSkinAssets623.Col(cols, "warning_text", a.Negative);
                a.NamePlayer = BarSkinAssets623.Col(cols, "name_player", a.Text);
                a.NameAlly = BarSkinAssets623.Col(cols, "name_ally", a.Positive);
                a.NameEnemy = BarSkinAssets623.Col(cols, "name_enemy", a.Negative);
                a.NameNeutral = BarSkinAssets623.Col(cols, "name_neutral", a.Text);

                int aw, ah;
                UiTex atlas = BarSkinAssets623.LoadTex(a._bag, Path.Combine(dir, MiniJson623.Str(atlasInfo, "file") ?? "atlas.png"), out aw, out ah, out why);
                if (atlas == null) { a.Release(); return null; }
                int n = 0;
                foreach (var kv in images)
                {
                    var img = kv.Value as Dictionary<string, object>;
                    var r = img != null ? MiniJson623.Obj(img, "atlas") : null;
                    if (r == null) continue;
                    double x = MiniJson623.Num(r, "x"), y = MiniJson623.Num(r, "y"), w = MiniJson623.Num(r, "w"), h = MiniJson623.Num(r, "h");
                    int gw = (int)Math.Round(MiniJson623.Num(img, "game_w", w / 2)), gh = (int)Math.Round(MiniJson623.Num(img, "game_h", h / 2));
                    var min = new Vec2((float)((x + 0.5) / aw), (float)((y + 0.5) / ah));
                    var max = new Vec2((float)((x + w - 0.5) / aw), (float)((y + h - 0.5) / ah));
                    a.S[kv.Key] = new ArmAtlasSprite623("arm623p_" + kv.Key, atlas, gw, gh, min, max);
                    n++;
                }
                foreach (var need in new[] { "portrait_slot", "strip_chars", "strip_parties", "strip_frame", "page_arrow", "plus_button" })
                    if (a.Get(need) == null) { why = "atlas bez '" + need + "'"; a.Release(); return null; }
                string suf = OrnSuffix[orn];
                a.TopLeft = a.Panel(dir, images, "top_left", suf, out a.TopLeftL, out a.TopLeftR, out why);
                if (a.TopLeft == null) { a.Release(); return null; }
                a.EncL = a.Panel(dir, images, "enc_half_l", suf, out a.EncLL, out a.EncLR, out why);
                if (a.EncL == null) { a.Release(); return null; }
                a.EncR = a.Panel(dir, images, "enc_half_r", suf, out a.EncRL, out a.EncRR, out why);
                if (a.EncR == null) { a.Release(); return null; }
                a.TopRight = a.Single(dir, images, "top_right", suf, out why);
                if (a.TopRight == null) { a.Release(); return null; }
                if (style == StylB299.Style)
                {
                    string w3;
                    var trImg = MiniJson623.Obj(images, "top_right");
                    if (trImg != null && MiniJson623.Obj(trImg, "nine_slice") != null)
                        a.TopRightS = a.Panel(dir, images, "top_right", suf, out a.TopRightL, out a.TopRightR, out w3);
                    if (a.TopRightS == null) a.VariantNote += (a.VariantNote.Length > 0 ? "; " : "") + "prawy panel bez wycinkow (stala szerokosc)";
                }
                a.EncCentre = a.Single(dir, images, "enc_centre", suf, out why);
                if (a.EncCentre == null) { a.Release(); return null; }
                if (orn >= 2)
                {
                    // ekrany szersze niz 16:9: pergamin ze sznurem (bez arrasu) rozciagany + arras w stalym rozmiarze po lewej (bez znieksztalcenia); brak - zwykly panel
                    string w1;
                    a.TopLeftPlain = a.Panel(dir, images, "top_left", "_plain", out a.TopLeftPlainL, out a.TopLeftPlainR, out w1);
                    a.ArrasLayer = a.TopLeftPlain != null ? a.Single(dir, images, "top_left_arras_layer", "", out w1) : null;
                    if (a.ArrasLayer == null) { a.TopLeftPlain = null; a.VariantNote += (a.VariantNote.Length > 0 ? "; " : "") + "arras na szeroki ekran pominiety (" + (w1 ?? "-") + ")"; }
                    else { a.ArrasW = a.ArrasLayer.Width; a.ArrasH = a.ArrasLayer.Height; }
                }
                why = null;
                a.Note = "Gora623/" + folder + ": atlas " + aw + "x" + ah + ", " + n + " obrazkow, ozdobniki " + BarSkinAssets623.OrnNames[orn]
                         + (a.ArrasLayer != null ? ", arras na szeroki ekran" : "") + (a.VariantNote.Length > 0 ? " (" + a.VariantNote + ")" : "");
                return a;
            }
            catch (Exception e)
            {
                why = "blad " + e.GetType().Name + ": " + e.Message;
                a.Release();
                return null;
            }
        }

        /// <summary>Plik wariantu (key+suf) z manifestu, a gdy go nie ma albo jest zly - plik podstawowy (dopisek w VariantNote).</summary>
        private UiTex Tex(string dir, Dictionary<string, object> images, string key, string suf, out Dictionary<string, object> img, out int w, out int h, out string why)
        {
            w = h = 0; why = null;
            img = MiniJson623.Obj(images, key);
            if (img == null) { why = "manifest bez " + key; return null; }
            UiTex t = null;
            if (!string.IsNullOrEmpty(suf))
            {
                var v = MiniJson623.Obj(images, key + suf);
                string vf = v != null ? MiniJson623.Str(v, "file") : null;
                if (vf != null)
                {
                    t = BarSkinAssets623.LoadTex(_bag, Path.Combine(dir, vf), out w, out h, out why);
                    int ew = (int)MiniJson623.Num(img, "w", w), eh = (int)MiniJson623.Num(img, "h", h);
                    if (t != null && (w != ew || h != eh)) { why = "rozmiar " + w + "x" + h + " zamiast " + ew + "x" + eh; t = null; }
                }
                else why = "manifest bez " + key + suf;
                if (t == null) VariantNote += (VariantNote.Length > 0 ? "; " : "") + key + suf + " nieuzyty (" + why + ") - podstawowy";
            }
            if (t == null) t = BarSkinAssets623.LoadTex(_bag, Path.Combine(dir, MiniJson623.Str(img, "file") ?? key + ".png"), out w, out h, out why);
            return t;
        }

        private Sprite Single(string dir, Dictionary<string, object> images, string key, string suf, out string why)
        {
            Dictionary<string, object> img;
            int w, h;
            var t = Tex(dir, images, key, suf, out img, out w, out h, out why);
            if (t == null) return null;
            int gw = (int)Math.Round(MiniJson623.Num(img, "game_w", w / 2.0)), gh = (int)Math.Round(MiniJson623.Num(img, "game_h", h / 2.0));
            return new ArmAtlasSprite623("arm623p_" + key + suf, t, Math.Max(1, gw), Math.Max(1, gh), new Vec2(0.5f / w, 0.5f / h), new Vec2(1f - 0.5f / w, 1f - 0.5f / h));
        }

        /// <summary>Trzy wycinki poziome (jak BarSkinAssets623.Panel): rogi z nine_slice left/right (piksele PNG; w grze razy game_w/w), srodek rozciagany.</summary>
        private Sprite[] Panel(string dir, Dictionary<string, object> images, string key, string suf, out float l, out float r, out string why)
        {
            l = r = 0f;
            Dictionary<string, object> img;
            int w, h;
            var tex = Tex(dir, images, key, suf, out img, out w, out h, out why);
            if (tex == null) return null;
            var ns = MiniJson623.Obj(img, "nine_slice");
            double pl = ns != null ? MiniJson623.Num(ns, "left", 24) : 24, pr = ns != null ? MiniJson623.Num(ns, "right", 24) : 24;
            double gw = MiniJson623.Num(img, "game_w", w / 2.0), gh = MiniJson623.Num(img, "game_h", h / 2.0);
            double k = gw / w;
            l = (float)(pl * k); r = (float)(pr * k);
            float v0 = 0.5f / h, v1 = 1f - 0.5f / h;
            string nm = "arm623p_" + key + suf;
            return new Sprite[]
            {
                new ArmAtlasSprite623(nm + "_l", tex, Math.Max(1, (int)Math.Round(l)), (int)gh, new Vec2(0.5f / w, v0), new Vec2((float)(pl / w), v1)),
                new ArmAtlasSprite623(nm + "_m", tex, Math.Max(1, (int)Math.Round(gw - l - r)), (int)gh, new Vec2((float)((pl + 0.5) / w), v0), new Vec2((float)((w - pr - 0.5) / w), v1)),
                new ArmAtlasSprite623(nm + "_r", tex, Math.Max(1, (int)Math.Round(r)), (int)gh, new Vec2((float)((w - pr) / w), v0), new Vec2(1f - 0.5f / w, v1)),
            };
        }

        internal void Release() { _bag.Release(); }
    }
}
