using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.Library;
using TaleWorlds.TwoDimension;
using UiTex = TaleWorlds.TwoDimension.Texture;

namespace Armoury
{
    /// <summary>
    /// 624: wspolna grafika ekranow z Modules\Armoury\Images\Ekrany624\1_parchment (generator tools/ekrany624/rysuj_wspolne624.py): atlas.png +
    /// manifest.json (wycinki atlasu: "atlas" {x,y,w,h}; osobne pliki: "file" - screen_linen, top_arras; "nine_slice" {left,right[,top,bottom]} w px PNG -
    /// 3 albo 9 wycinkow; "fill" - obrazek srodka 9 wycinkow; game_w/game_h - jednostki gry). Podfoldery ekranow (&lt;ekran&gt;/atlas.png + manifest.json
    /// tego samego ksztaltu, generator tools/ekrany624/&lt;ekran&gt;.py) wczytywane przy pierwszym Get("&lt;ekran&gt;/nazwa"); brak - log raz, element jak w grze.
    /// Osobne pliki tez dopiero przy pierwszym uzyciu (screen_linen 1920x1080 tylko, gdy ekran go chce). Tekstury trzyma worek BarSkinAssets623
    /// (LoadTex z walidacja bajtow - dysk C zeruje pliki; Release). Wycinki bez 9-slice silnika (ArmAtlasSprite623) - 9 wycinkow to 9 widzetow.
    /// </summary>
    internal sealed class ScreenSkinAssets624
    {
        internal const string Folder = StylB299.FolderA;
        internal int Style = 1;                  // 299: 1 - 1_parchment, 6 - 6_leather_iron (styl B)
        internal string Note = "";
        private string _dir;
        private readonly BarSkinAssets623 _bag = new BarSkinAssets623();
        private readonly Dictionary<string, ArmAtlasSprite623> _s = new Dictionary<string, ArmAtlasSprite623>(StringComparer.Ordinal);
        private readonly Dictionary<string, Dictionary<string, object>> _info = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        private readonly Dictionary<string, Sprite[]> _cut = new Dictionary<string, Sprite[]>(StringComparer.Ordinal);
        private readonly Dictionary<string, float[]> _cutSize = new Dictionary<string, float[]>(StringComparer.Ordinal);
        private readonly Dictionary<string, Color> _cols = new Dictionary<string, Color>(StringComparer.Ordinal);
        private readonly HashSet<string> _subTried = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _failed = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, KeyValuePair<UiTex, int[]>> _atlases = new Dictionary<string, KeyValuePair<UiTex, int[]>>(StringComparer.Ordinal);
        private readonly Dictionary<string, ArmCropSprite624> _crops = new Dictionary<string, ArmCropSprite624>(StringComparer.Ordinal);
        private readonly Dictionary<string, float> _inset = new Dictionary<string, float>(StringComparer.Ordinal);

        /// <summary>299: styl 6 - Ekrany624/6_leather_iron; brak albo zly katalog B - 1_parchment z dopiskiem w Note (log u wolajacego).</summary>
        internal static ScreenSkinAssets624 Load(int style, out string why)
        {
            if (StylB299.IsB(style))
            {
                style = StylB299.Style;   // 299r1: rodzina B (6..9)
                var b = LoadFolder(StylB299.Folder, style, out why);
                if (b != null) return b;
                string whyB = why;
                var a1 = LoadFolder(Folder, 1, out why);
                if (a1 != null) a1.Note += " (styl B NIE wczytany - " + whyB + "; grafika stylu 1)";
                return a1;
            }
            return LoadFolder(Folder, 1, out why);
        }

        private static ScreenSkinAssets624 LoadFolder(string folder, int style, out string why)
        {
            why = null;
            string dir = StoryPictures.Dir(Path.Combine("Ekrany624", folder));
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) { why = "brak katalogu " + dir; return null; }
            var a = new ScreenSkinAssets624 { _dir = dir, Style = style };
            try
            {
                int n;
                if (!a.LoadManifest("", dir, out n, out why)) { a.Release(); return null; }
                foreach (var need in new[] { "sheet", "sheet_fill", "band_title", "cartouche", "btn_parch_normal", "row_light" })
                    if (!a._info.ContainsKey(need)) { why = "manifest bez '" + need + "'"; a.Release(); return null; }
                why = null;
                a.Note = "Ekrany624/" + folder + ": " + n + " obrazkow (atlas + pliki przy pierwszym uzyciu)";
                return a;
            }
            catch (Exception e)
            {
                why = "blad " + e.GetType().Name + ": " + e.Message;
                a.Release();
                return null;
            }
        }

        /// <summary>Manifest + atlas jednego katalogu; prefix "" (wspolne) albo "ekran/".</summary>
        private bool LoadManifest(string prefix, string dir, out int n, out string why)
        {
            n = 0; why = null;
            string mf = Path.Combine(dir, "manifest.json");
            if (!File.Exists(mf)) { why = "brak manifest.json w " + dir; return false; }
            var root = MiniJson623.Parse(File.ReadAllText(mf, Encoding.UTF8)) as Dictionary<string, object>;
            var images = root != null ? MiniJson623.Obj(root, "images") : null;
            if (images == null) { why = "manifest.json bez 'images' (" + dir + ")"; return false; }
            var cols = MiniJson623.Obj(root, "colours");
            if (cols != null)
                foreach (var kv in cols)
                {
                    var s = kv.Value as string;
                    if (s == null || s.Length < 7 || s[0] != '#') continue;
                    try { _cols[prefix + kv.Key] = Color.ConvertStringToColor(s.Length == 7 ? s + "FF" : s); } catch { }
                }
            var atlasInfo = MiniJson623.Obj(root, "atlas");
            if (atlasInfo != null)
            {
                int aw, ah;
                var tex = BarSkinAssets623.LoadTex(_bag, Path.Combine(dir, MiniJson623.Str(atlasInfo, "file") ?? "atlas.png"), out aw, out ah, out why);
                if (tex == null) return false;
                _atlases[prefix] = new KeyValuePair<UiTex, int[]>(tex, new[] { aw, ah });
            }
            foreach (var kv in images)
            {
                var img = kv.Value as Dictionary<string, object>;
                if (img == null) continue;
                _info[prefix + kv.Key] = img;
                n++;
            }
            return true;
        }

        private static readonly char[] Slash = { '/' };

        /// <summary>Prefiks podfolderu ekranu ("inv/" dla "inv/row") - przy pierwszym uzyciu wczytany manifest i atlas podfolderu.</summary>
        private string Prefix(string name)
        {
            int i = name.IndexOf('/');
            if (i <= 0) return "";
            string sub = name.Substring(0, i);
            string p = sub + "/";
            if (_subTried.Add(sub))
            {
                int n; string why = null;
                string d = Path.Combine(_dir, sub);
                bool ok = false;
                try { ok = Directory.Exists(d) && LoadManifest(p, d, out n, out why); if (!ok && Directory.Exists(d)) Log.Info(ScreenSkin624.P + "grafika ekranu '" + sub + "' NIE wczytana - " + why + "."); }
                catch (Exception e) { Log.Info(ScreenSkin624.P + "grafika ekranu '" + sub + "' NIE wczytana - " + e.GetType().Name + ": " + e.Message + "."); }
                if (ok) Note += ", " + sub;
            }
            return p;
        }

        /// <summary>Caly obrazek (wycinek atlasu albo plik) jako sprite w rozmiarze game_w x game_h; null - brak (log raz u wywolujacego: Scr624Ctx.Miss).</summary>
        internal ArmAtlasSprite623 Get(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            ArmAtlasSprite623 s;
            if (_s.TryGetValue(name, out s)) return s;
            if (_failed.Contains(name)) return null;
            UiTex tex; int tw, th; double x, y, w, h, gw, gh;
            if (!Rect(name, out tex, out tw, out th, out x, out y, out w, out h, out gw, out gh)) { _failed.Add(name); return null; }
            s = Sub("arm624_" + name, tex, tw, th, x, y, w, h, gw, gh);
            _s[name] = s;
            return s;
        }

        /// <summary>Kolor z manifestu ("ink", "rubric"... albo "ekran/klucz"); brak - def.</summary>
        internal Color Col(string name, Color def)
        {
            Prefix(name);
            Color c;
            return _cols.TryGetValue(name, out c) ? c : def;
        }

        /// <summary>Trzy wycinki poziome (nine_slice left/right) - l, r w jednostkach gry. null - obrazek bez nine_slice albo brak.</summary>
        internal Sprite[] Three(string name, out float l, out float r)
        {
            l = r = 0f;
            Sprite[] c;
            float[] sz;
            if (_cut.TryGetValue("3|" + name, out c)) { sz = _cutSize["3|" + name]; l = sz[0]; r = sz[1]; return c; }
            if (_failed.Contains("3|" + name)) return null;
            UiTex tex; int tw, th; double x, y, w, h, gw, gh;
            Dictionary<string, object> ns;
            if (!Rect(name, out tex, out tw, out th, out x, out y, out w, out h, out gw, out gh) || (ns = MiniJson623.Obj(_info[name], "nine_slice")) == null)
            { _failed.Add("3|" + name); return null; }
            double pl = MiniJson623.Num(ns, "left", 0), pr = MiniJson623.Num(ns, "right", 0);
            double k = gw / w;
            l = (float)(pl * k); r = (float)(pr * k);
            string nm = "arm624_" + name;
            c = new Sprite[]
            {
                Sub(nm + "_l", tex, tw, th, x, y, pl, h, l, gh),
                Sub(nm + "_m", tex, tw, th, x + pl, y, w - pl - pr, h, Math.Max(1, gw - l - r), gh),
                Sub(nm + "_r", tex, tw, th, x + w - pr, y, pr, h, r, gh),
            };
            _cut["3|" + name] = c;
            _cutSize["3|" + name] = new[] { l, r };
            return c;
        }

        /// <summary>Dziewiec wycinkow (nine_slice z top i bottom): TL, T, TR, L, C, R, BL, B, BR; srodek z obrazka "fill", gdy jest (pergamin bez szwu).
        /// Brzegi w jednostkach gry. null - obrazek bez top/bottom w nine_slice albo brak.</summary>
        internal Sprite[] Nine(string name, out float l, out float r, out float t, out float b)
        {
            l = r = t = b = 0f;
            Sprite[] c;
            float[] sz;
            if (_cut.TryGetValue("9|" + name, out c)) { sz = _cutSize["9|" + name]; l = sz[0]; r = sz[1]; t = sz[2]; b = sz[3]; return c; }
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
            string nm = "arm624_" + name;
            Sprite fill = null;
            string fn = MiniJson623.Str(_info[name], "fill");
            string pre = Prefix(name);
            if (fn != null) fn = pre.Length > 0 && fn.IndexOf('/') < 0 ? pre + fn : fn;
            if (fn != null) fill = (Sprite)Crop(fn) ?? Get(fn);
            // 299r1 (styl B): pergamin spod ramy (fill_inset px od brzegu obrazka) - boki i rogi B sa przezroczysta winieta nad nim;
            // brak pliku 4K - kafel zapasowy (fill_fallback) w tym samym miejscu, bez dziury
            double fi = MiniJson623.Num(_info[name], "fill_inset", -1);
            if (fi >= 0)
            {
                if (fill == null)
                {
                    string fb = MiniJson623.Str(_info[name], "fill_fallback");
                    if (fb != null) fill = Get(pre.Length > 0 && fb.IndexOf('/') < 0 ? pre + fb : fb);
                }
                if (fill != null) _inset["9|" + name] = (float)(fi * kx);
            }
            c = new Sprite[]
            {
                Sub(nm + "_tl", tex, tw, th, x, y, pl, pt, l, t),
                Sub(nm + "_t", tex, tw, th, x + pl, y, mw, pt, Math.Max(1, gw - l - r), t),
                Sub(nm + "_tr", tex, tw, th, x + w - pr, y, pr, pt, r, t),
                Sub(nm + "_l", tex, tw, th, x, y + pt, pl, mh, l, Math.Max(1, gh - t - b)),
                fill ?? Sub(nm + "_c", tex, tw, th, x + pl, y + pt, mw, mh, Math.Max(1, gw - l - r), Math.Max(1, gh - t - b)),
                Sub(nm + "_r", tex, tw, th, x + w - pr, y + pt, pr, mh, r, Math.Max(1, gh - t - b)),
                Sub(nm + "_bl", tex, tw, th, x, y + h - pb, pl, pb, l, b),
                Sub(nm + "_b", tex, tw, th, x + pl, y + h - pb, mw, pb, Math.Max(1, gw - l - r), b),
                Sub(nm + "_br", tex, tw, th, x + w - pr, y + h - pb, pr, pb, r, b),
            };
            _cut["9|" + name] = c;
            _cutSize["9|" + name] = new[] { l, r, t, b };
            return c;
        }

        /// <summary>299r1: odstep pergaminu od brzegu arkusza (jednostki gry) dla obrazka 9 wycinkow z "fill_inset"; -1 - srodek jak zawsze
        /// (miedzy wycinkami). Wazne dopiero po Nine(name).</summary>
        internal float FillInset(string name)
        {
            float v;
            return name != null && _inset.TryGetValue("9|" + name, out v) ? v : -1f;
        }

        /// <summary>299r1: obrazek z "crop" (osobny plik, np. pergamin 4K sheet_fill4k): wzor sprite'a przycinanego 1:1 do rozmiaru widzetu
        /// (ArmCropWidget624) - bez rozciagania malej tekstury na duzy arkusz. null - obrazek bez "crop" albo brak pliku.</summary>
        internal ArmCropSprite624 Crop(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            ArmCropSprite624 c;
            if (_crops.TryGetValue(name, out c)) return c;
            if (_failed.Contains("c|" + name)) return null;
            Dictionary<string, object> img;
            Prefix(name);
            double ppu = 0;
            UiTex tex; int tw, th; double x, y, w, h, gw, gh;
            if (!_info.TryGetValue(name, out img) || (ppu = MiniJson623.Num(img, "crop", 0)) <= 0 || MiniJson623.Obj(img, "atlas") != null
                || !Rect(name, out tex, out tw, out th, out x, out y, out w, out h, out gw, out gh))
            { _failed.Add("c|" + name); return null; }
            c = new ArmCropSprite624("arm624_" + name, tex, tw, th, (float)ppu);
            _crops[name] = c;
            return c;
        }

        private readonly Dictionary<long, ArmCropSprite624> _rowFill = new Dictionary<long, ArmCropSprite624>();

        /// <summary>299r1b: pergamin 4K dla tla wiersza listy (pedzel gry - nie nasz widzet): osobny sprite na (lista, indeks), wycinek 1:1 o
        /// rozmiarze wiersza z miejsca (ux, indeks * wysokosc) - wiersze listy to ciagly arkusz, listy obok siebie maja rozne plamy. null - brak
        /// pliku 4K (wolajacy bierze kafel sheet_fill). gw/gh &lt;= 0 - rozmiar jeszcze nieznany (wiersz gry Party 627 x 66 j.).</summary>
        internal ArmCropSprite624 RowFill(string name, int list, int index, float gw, float gh, float ux)
        {
            var tpl = Crop(name);
            if (tpl == null) return null;
            long key = ((long)list << 20) ^ (index & 0xFFFFF);
            ArmCropSprite624 s;
            if (!_rowFill.TryGetValue(key, out s)) { s = tpl.Copy(); _rowFill[key] = s; }
            if (gw <= 0f || gh <= 0f) { if (s.Fitted) return s; gw = 627f; gh = 66f; }
            s.Fit(gw, gh, ux, 37f + index * gh);
            return s;
        }

        /// <summary>Prostokat obrazka w teksturze (atlas albo osobny plik - plik wczytany przy pierwszym uzyciu).</summary>
        private bool Rect(string name, out UiTex tex, out int tw, out int th, out double x, out double y, out double w, out double h, out double gw, out double gh)
        {
            tex = null; tw = th = 0; x = y = w = h = gw = gh = 0;
            string p = Prefix(name);
            Dictionary<string, object> img;
            if (!_info.TryGetValue(name, out img)) return false;
            var r = MiniJson623.Obj(img, "atlas");
            if (r != null)
            {
                KeyValuePair<UiTex, int[]> at;
                if (!_atlases.TryGetValue(p, out at)) return false;
                tex = at.Key; tw = at.Value[0]; th = at.Value[1];
                x = MiniJson623.Num(r, "x"); y = MiniJson623.Num(r, "y"); w = MiniJson623.Num(r, "w"); h = MiniJson623.Num(r, "h");
            }
            else
            {
                string file = MiniJson623.Str(img, "file");
                if (file == null) return false;
                KeyValuePair<UiTex, int[]> ft;
                string key = "file|" + p + file;
                if (!_atlases.TryGetValue(key, out ft))
                {
                    int fw, fh; string why;
                    string dir = p.Length > 0 ? Path.Combine(_dir, p.TrimEnd(Slash)) : _dir;
                    var t = BarSkinAssets623.LoadTex(_bag, Path.Combine(dir, file), out fw, out fh, out why);
                    if (t == null) { Log.Info(ScreenSkin624.P + "obrazek '" + name + "' NIE wczytany - " + why + "."); return false; }
                    ft = new KeyValuePair<UiTex, int[]>(t, new[] { fw, fh });
                    _atlases[key] = ft;
                }
                tex = ft.Key; tw = ft.Value[0]; th = ft.Value[1];
                x = 0; y = 0; w = tw; h = th;
            }
            gw = MiniJson623.Num(img, "game_w", w / 2); gh = MiniJson623.Num(img, "game_h", h / 2);
            return w > 0 && h > 0;
        }

        /// <summary>Wycinek tekstury (piksele PNG) jako sprite w rozmiarze gry; pol piksela do srodka - filtrowanie nie bierze sasiada z atlasu.</summary>
        private static ArmAtlasSprite623 Sub(string name, UiTex tex, int tw, int th, double x, double y, double w, double h, double gw, double gh)
        {
            var min = new Vec2((float)((x + 0.5) / tw), (float)((y + 0.5) / th));
            var max = new Vec2((float)((x + w - 0.5) / tw), (float)((y + h - 0.5) / th));
            return new ArmAtlasSprite623(name, tex, Math.Max(1, (int)Math.Round(gw)), Math.Max(1, (int)Math.Round(gh)), min, max);
        }

        // ------------------------------------------------------------ 299r3 (recenzja pkt 3): jedna wspolna instancja dla ekranow 624 i kart B

        private static ScreenSkinAssets624 _shared;
        private int _refs, _req;

        /// <summary>Wspolna grafika (ekrany 624 + karty B CardDress299): ta sama instancja, gdy juz wczytana dla tego stylu (pergamin 4K ok. 33 MB
        /// i atlas raz w pamieci); kazde Acquire = jedno Drop. Inne miejsca (Load/Release) bez zmian.</summary>
        internal static ScreenSkinAssets624 Acquire(int style, out string why)
        {
            why = null;
            int req = StylB299.IsB(style) ? StylB299.Style : 1;
            var s = _shared;
            if (s != null && s._req == req && s._refs > 0) { s._refs++; return s; }
            var a = Load(style, out why);
            if (a == null) return null;
            a._req = req; a._refs = 1;
            _shared = a;
            return a;
        }

        /// <summary>Oddanie wspolnej grafiki: zwolnienie tekstur dopiero, gdy nikt jej nie trzyma.</summary>
        internal void Drop()
        {
            if (_refs > 1) { _refs--; return; }
            _refs = 0;
            if (ReferenceEquals(_shared, this)) _shared = null;
            Release();
        }

        internal void Release()
        {
            _bag.Release();
            _s.Clear(); _cut.Clear(); _cutSize.Clear(); _atlases.Clear(); _crops.Clear(); _inset.Clear(); _rowFill.Clear();
        }
    }

    /// <summary>
    /// 299r1: sprite duzej tekstury (pergamin 4K) przycinany do rozmiaru widzetu: ppu pikseli tekstury na jednostke gry, wycinek ze srodka
    /// tekstury o rozmiarze widzetu (w jednostkach gry) - na ekranie 4K 1 piksel tekstury = 1 piksel ekranu, ostro i bez smug. Widzet wiekszy
    /// niz tekstura - cala tekstura z zachowaniem proporcji. Kazdy widzet ma wlasna kopie (UV zalezy od rozmiaru) - ArmCropWidget624.
    /// </summary>
    internal sealed class ArmCropSprite624 : Sprite
    {
        private readonly UiTex _tex;
        private readonly int _tw, _th;
        private readonly float _ppu;
        private Vec2 _min, _max;
        private float _gw = -1f, _gh = -1f, _ux, _uy;

        internal ArmCropSprite624(string name, UiTex tex, int tw, int th, float ppu)
            : base(name, Math.Max(1, (int)(tw / (ppu > 0 ? ppu : 2f))), Math.Max(1, (int)(th / (ppu > 0 ? ppu : 2f))), SpriteNinePatchParameters.Empty)
        {
            _tex = tex; _tw = Math.Max(1, tw); _th = Math.Max(1, th); _ppu = ppu > 0 ? ppu : 2f;
            _min = new Vec2(0.5f / _tw, 0.5f / _th); _max = new Vec2(1f - 0.5f / _tw, 1f - 0.5f / _th);
        }

        internal ArmCropSprite624 Copy() { return new ArmCropSprite624(Name, _tex, _tw, _th, _ppu); }

        public override UiTex Texture { get { return _tex; } }
        public override Vec2 GetMinUvs() { return _min; }
        public override Vec2 GetMaxUvs() { return _max; }

        /// <summary>299r1b: wycinek dla widzetu gw x gh jednostek gry z miejsca (ux, uy) w jednostkach - polozenie widzetu na ekranie, wiec arkusze
        /// obok siebie to jeden pergamin ekranu (rozne plamy), a nie ten sam srodek tekstury. Poza tekstura - zawiniete/przyciete do brzegu.
        /// Liczony tylko przy zmianie rozmiaru albo miejsca (wolajacy decyduje, kiedy kotwiczyc).</summary>
        internal void Fit(float gw, float gh, float ux, float uy)
        {
            if (gw <= 0f || gh <= 0f) return;
            if (Math.Abs(gw - _gw) < 0.25f && Math.Abs(gh - _gh) < 0.25f && Math.Abs(ux - _ux) < 0.5f && Math.Abs(uy - _uy) < 0.5f) return;
            _gw = gw; _gh = gh; _ux = ux; _uy = uy;
            float pw = gw * _ppu, ph = gh * _ppu;
            float k = Math.Max(1f, Math.Max(pw / _tw, ph / _th));
            pw /= k; ph /= k;
            float x0 = Wrap(ux * _ppu, _tw - pw), y0 = Wrap(uy * _ppu, _th - ph);
            _min = new Vec2((x0 + 0.5f) / _tw, (y0 + 0.5f) / _th);
            _max = new Vec2((x0 + pw - 0.5f) / _tw, (y0 + ph - 0.5f) / _th);
        }

        /// <summary>Polozenie w zakresie 0..span: w teksturze bez zmian, poza nia odbite (ping-pong) - ciagle przy przesuwaniu, bez skoku.</summary>
        private static float Wrap(float v, float span)
        {
            if (span <= 0.5f) return Math.Max(0f, span * 0.5f);
            float p = 2f * span;
            v %= p;
            if (v < 0f) v += p;
            return v > span ? p - v : v;
        }

        internal bool Fitted { get { return _gw > 0f; } }
    }

    /// <summary>299r1: widzet z pergaminem 4K przycinanym 1:1 (ArmCropSprite624) - przed rysowaniem dopasowuje wycinek do swojego rozmiaru.</summary>
    internal sealed class ArmCropWidget624 : Widget
    {
        private readonly ArmCropSprite624 _own;

        internal ArmCropWidget624(UIContext ctx, ArmCropSprite624 template) : base(ctx)
        {
            _own = template.Copy();
            Sprite = _own;
        }

        private float _ax = float.NaN, _ay, _aw, _ah;

        protected override void OnRender(TwoDimensionContext twoDimensionContext, TwoDimensionDrawContext drawContext)
        {
            try
            {
                float sc = _scaleToUse;
                if (sc > 0f)
                {
                    // 299r1b: kotwica = miejsce widzetu na ekranie przy pierwszym rysowaniu i przy kazdej zmianie rozmiaru (Size i GlobalPosition
                    // przez Geom624 - bez referencji System.Numerics). Przesuwanie bez zmiany rozmiaru (wysuwana karta, przewijanie) - wzor jedzie
                    // z arkuszem (nie "plywa" pod rama).
                    float gw = Geom624.SizeX(this) / sc, gh = Geom624.SizeY(this) / sc;
                    if (float.IsNaN(_ax) || Math.Abs(gw - _aw) >= 0.25f || Math.Abs(gh - _ah) >= 0.25f)
                    {
                        _ax = Geom624.PosX(this) / sc; _ay = Geom624.PosY(this) / sc; _aw = gw; _ah = gh;
                    }
                    _own.Fit(gw, gh, _ax, _ay);
                }
            }
            catch { }
            base.OnRender(twoDimensionContext, drawContext);
        }
    }
}
