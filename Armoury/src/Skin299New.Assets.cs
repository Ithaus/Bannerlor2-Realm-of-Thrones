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
    /// 299r1-nowe: grafika nowych skorek stylu B z Modules\Armoury\Images\Nowe299\6_leather_iron (generator tools/stylB/nowe/nowe.py): osobne pliki PNG
    /// w 4K (2 px = 1 j. gry) + manifest.json ("images": file, game_w, game_h). Kazdy obrazek to CALA tekstura (Nine299Sprite - UV 0..1), rysowana
    /// rozciagnieta na widzet BEZ 9-slice silnika: silnik rysuje brzegi 9-slice w pikselach tekstury razy skala ekranu (TwoDimensionEnginePlatform),
    /// wiec brzeg tekstury 2x wyszedlby 2x grubszy i rozmyty - obrazki maja rozmiar docelowy (karta BK 200 x 500 j. = ok. 1:1 w 4K). Tekstury trzyma worek BarSkinAssets623 (LoadTex z walidacja bajtow - dysk C
    /// zeruje pliki). Pliki wczytywane przy pierwszym uzyciu; brak albo zly plik - null (element zostaje jak w grze, log raz).
    /// </summary>
    internal sealed class Skin299NewAssets
    {
        internal const string Folder = "Nowe299";
        private string _dir;
        private readonly BarSkinAssets623 _bag = new BarSkinAssets623();
        private readonly Dictionary<string, Dictionary<string, object>> _info = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        private readonly Dictionary<string, Sprite> _s = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private readonly HashSet<string> _failed = new HashSet<string>(StringComparer.Ordinal);
        internal string Note = "";

        internal static Skin299NewAssets Load(out string why)
        {
            why = null;
            string dir = StoryPictures.Dir(Path.Combine(Folder, StylB299.Folder));
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) { why = "brak katalogu " + dir; return null; }
            string mf = Path.Combine(dir, "manifest.json");
            if (!File.Exists(mf)) { why = "brak manifest.json w " + dir; return null; }
            try
            {
                var root = MiniJson623.Parse(File.ReadAllText(mf, Encoding.UTF8)) as Dictionary<string, object>;
                var images = root != null ? MiniJson623.Obj(root, "images") : null;
                if (images == null) { why = "manifest.json bez 'images'"; return null; }
                var a = new Skin299NewAssets { _dir = dir };
                foreach (var kv in images)
                {
                    var d = kv.Value as Dictionary<string, object>;
                    if (d != null && MiniJson623.Str(d, "file") != null) a._info[kv.Key] = d;
                }
                foreach (var need in new[] { "menu_strip", "menu_hover", "card_normal" })
                    if (!a._info.ContainsKey(need)) { why = "manifest bez '" + need + "'"; return null; }
                a.Note = Folder + "/" + StylB299.Folder + ": " + a._info.Count + " obrazkow (pliki przy pierwszym uzyciu)";
                return a;
            }
            catch (Exception e) { why = "blad " + e.GetType().Name + ": " + e.Message; return null; }
        }

        /// <summary>Obrazek jako sprite w rozmiarze gry (game_w x game_h), bez 9-slice. null - brak/zly plik.</summary>
        internal Sprite Get(string name)
        {
            Sprite s;
            if (name == null) return null;
            if (_s.TryGetValue(name, out s)) return s;
            if (_failed.Contains(name)) return null;
            Dictionary<string, object> d;
            if (!_info.TryGetValue(name, out d)) { _failed.Add(name); return null; }
            int tw, th; string why;
            var tex = BarSkinAssets623.LoadTex(_bag, Path.Combine(_dir, MiniJson623.Str(d, "file")), out tw, out th, out why);
            if (tex == null) { _failed.Add(name); Log.Info(Skin299New.P + "obrazek '" + name + "' NIE wczytany - " + why + "."); return null; }
            int gw = Math.Max(1, (int)Math.Round(MiniJson623.Num(d, "game_w", tw / 2.0)));
            int gh = Math.Max(1, (int)Math.Round(MiniJson623.Num(d, "game_h", th / 2.0)));
            s = new Nine299Sprite("arm_n299_" + name, tex, gw, gh, SpriteNinePatchParameters.Empty);
            _s[name] = s;
            return s;
        }

        internal bool Has(Sprite s)
        {
            foreach (var kv in _s) if (ReferenceEquals(kv.Value, s)) return true;
            return false;
        }

        internal void Release()
        {
            _bag.Release();
            _s.Clear();
        }
    }

    /// <summary>299r1-nowe: sprite z CALEJ tekstury (UV 0..1), rozmiar w jednostkach gry (tekstura 2x - ostra w 4K).</summary>
    internal sealed class Nine299Sprite : Sprite
    {
        private readonly UiTex _texture;
        private static readonly Vec2 Min = new Vec2(0f, 0f), Max = new Vec2(1f, 1f);

        public Nine299Sprite(string name, UiTex texture, int width, int height, SpriteNinePatchParameters nine) : base(name, width, height, nine)
        {
            _texture = texture;
        }

        public override UiTex Texture { get { return _texture; } }
        public override Vec2 GetMinUvs() { return Min; }
        public override Vec2 GetMaxUvs() { return Max; }
    }
}
