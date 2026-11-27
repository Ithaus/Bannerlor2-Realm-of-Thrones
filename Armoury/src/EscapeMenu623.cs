using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade.ViewModelCollection.EscapeMenu;
using EngineTex = TaleWorlds.Engine.Texture;
using UiTex = TaleWorlds.TwoDimension.Texture;

namespace Armoury
{
    /// <summary>623x: VM menu Esc mapy kampanii na pergaminie - dziedziczy EscapeMenuVM (te same pozycje, wylaczenia, podpowiedzi i wskazowki gry),
    /// dodaje tylko pergamin, herb rodu gracza, nazwe rodu, date i papier wskazowki dla prefabu ArmEscapeMenu623.</summary>
    public sealed class EscapeMenu623VM : EscapeMenuVM
    {
        private readonly string _sprite;
        private BannerImageIdentifierVM _banner;
        private readonly string _clan, _date, _paper;
        private readonly Color _paperTint;

        public EscapeMenu623VM(IEnumerable<EscapeMenuItemVM> items, TextObject title, string sprite, BannerImageIdentifierVM banner, string paper)
            : base(items, title)
        {
            _sprite = sprite ?? "";
            _banner = banner;
            string c = "";
            try { c = Clan.PlayerClan != null && Clan.PlayerClan.Name != null ? Clan.PlayerClan.Name.ToString() : ""; } catch { }
            _clan = c;
            string d = "";
            try { d = CampMenuCard619.DateText() ?? ""; } catch { }
            _date = d;
            _paper = string.IsNullOrEmpty(paper) ? "BlankWhiteSquare_9" : paper;
            _paperTint = string.IsNullOrEmpty(paper) ? Color.FromUint(0xFFEFE3C2u) : new Color(1f, 1f, 1f, 1f);
        }

        // 299r3 (R2-68): menu Esc w stylu B (CardDress299 po CreateLayout) - rama B, kartusz herbu, karta tak wysoka jak przyciski (bez 70 j. pustki
        // pod Exit), przyciski ze skory B, Game Tips w ramie B z tabliczka tytulu i plakietkami klawiszy.
        private bool _b;
        internal void SetB299(bool b)
        {
            if (b == _b) return;
            _b = b;
            foreach (var n in new[] { "IsB", "NotB", "CardH", "BodyH", "CardTop", "ShowCrest", "TitleTop", "DateTop", "BannerTop", "ClanNameShown", "ShowEmblemCrown", "CrestInitial", "ShowCrestInitial" }) OnPropertyChanged(n);
        }
        private int Items { get { try { return MenuItems != null ? MenuItems.Count : 9; } catch { return 9; } } }
        [DataSourceProperty] public bool IsB { get { return _b; } }
        [DataSourceProperty] public bool NotB { get { return !_b; } }
        /// <summary>Karta B: naglowek 224 j. + przyciski po 58 j. + 36 j. (rama 12 + 24 pod ostatnim przyciskiem); najwyzej 800 (dalej przewijanie).</summary>
        [DataSourceProperty] public float CardH { get { return _b ? Math.Min(800f, 250f + Items * 58f) : 800f; } }
        [DataSourceProperty] public float BodyH { get { return _b ? CardH - 224f - 26f : 498f; } }
        /// <summary>Gora karty jak dotad (y ok. 170 pod imionami notabli): przy nizszej karcie przesuniecie srodka o polowe roznicy.</summary>
        [DataSourceProperty] public float CardTop { get { return 60f - (800f - CardH); } }
        /// <summary>299r4 (R3-78): kartusz zawsze w B - herb gracza z godlem albo znak korony (nigdy pusty proporzec).</summary>
        [DataSourceProperty] public bool ShowCrest { get { return _b; } }
        [DataSourceProperty] public bool ShowEmblemCrown { get { return _b && _banner == null; } }
        /// <summary>299r5 (R4-73: "pusty czerwony herb"): herb rodu gracza bez godla - inicjal rodu w mosiadzu na polu herbu.</summary>
        [DataSourceProperty] public string CrestInitial { get { return _b && _banner != null ? CardDress299.InitialFor(_banner.Id) : ""; } }
        [DataSourceProperty] public bool ShowCrestInitial { get { return CrestInitial.Length > 0; } }
        [DataSourceProperty] public float BannerTop { get { return _b ? 44f : 45f; } }
        [DataSourceProperty] public float TitleTop { get { return _b ? 140f : 133f; } }
        [DataSourceProperty] public float DateTop { get { return _b ? 178f : 166f; } }
        [DataSourceProperty] public string ClanNameShown { get { return _b ? (_clan ?? "").ToUpperInvariant() : _clan; } }

        [DataSourceProperty] public string ParchmentSprite { get { return _sprite; } }
        [DataSourceProperty] public bool ShowBanner { get { return _banner != null; } }
        [DataSourceProperty] public BannerImageIdentifierVM Banner { get { return _banner; } }
        [DataSourceProperty] public string ClanName { get { return _clan; } }
        [DataSourceProperty] public string DateLine { get { return _date; } }
        [DataSourceProperty] public string TipPaper { get { return _paper; } }
        [DataSourceProperty] public Color TipPaperTint { get { return _paperTint; } }

        public override void OnFinalize()
        {
            base.OnFinalize();
            var b = _banner;
            _banner = null;
            try { if (b != null) b.OnFinalize(); } catch { }
        }
    }

    /// <summary>
    /// 623x (Jeff: "menu nie w naszym stylu") - MENU ESC MAPY KAMPANII NA PERGAMINIE. Dotad kamienna tablica ROT (ROT-Content/GUI/PreFabs/EscapeMenu.xml nadpisuje
    /// prefab gry EscapeMenu, przyciski ButtonBrush2 z metalowymi okuciami). Teraz: waski pergamin kart 623o (Images/Card5/card5_heraldic_tall(_wolf).png,
    /// 500 x 880, rogi celtyckie, choragwie), herb rodu gracza pod drazkiem, nazwa rodu i data, przyciski atramentem w ramce jak ArmCard5Button623 (stany: zwykly,
    /// najechany - tlo atramentem 12% i kreska pod napisem, wcisniety - 24%, wylaczony - przygaszony atrament, podpowiedz powodu jak w grze), wskazowki gry
    /// po lewej na papierze dymka 623k.
    /// DROGA (dekompilacja 1.4.x): menu Esc mapy buduje tylko SandBox.GauntletUI.Map.GauntletMapEscapeMenuView.CreateLayout - new EscapeMenuVM(pozycje, null)
    /// i LoadMovie("EscapeMenu") na wlasnej warstwie "MapEscapeMenu". Transpiler TYLKO tej metody: newobj EscapeMenuVM -> MakeVM (przy kluczu MCM
    /// EscapeMenuParchment623 i gotowym prefabie / pergaminie / pedzlach - EscapeMenu623VM, inaczej dokladnie VM gry) i ldstr "EscapeMenu" -> Movie()
    /// (ArmEscapeMenu623 tylko, gdy VM jest nasz). Prefab EscapeMenu gry/ROT nietkniety - menu pauzy w misjach (bitwy, sceny), menu glowne i inne mody
    /// widza go jak dotad; pozycje menu (takze dodane przez inne mody) i ich akcje to te same obiekty gry. Klucz NIE = od nastepnego otwarcia menu gry/ROT.
    /// Pedzle ArmEsc623.* (stany Default/Hovered/Pressed/Selected/Disabled) tworzone raz w slowniku BrushFactory (bez plikow GUI/Brushes, jak 623n); pergamin we
    /// wlasnym magazynie (NIE StoryPictures.Acquire - tam zostaje jeden obrazek, menu Esc nad karta menu zwolniloby jej pergamin), tekstura do konca procesu.
    /// Brak transpilera (inna wersja gry) = menu gry, linia logu raz.
    /// </summary>
    internal static class EscapeMenu623
    {
        internal const string Movie623 = "ArmEscapeMenu623";
        private const string GameMovie = "EscapeMenu";
        private const string P = "Menu Esc na pergaminie (623x): ";

        private static bool _patched, _brushTried, _brushOk, _ours;
        private static string _status = "nie wpieta";
        private static int _shown, _fallbacks, _stumbles;
        private static string _lastWhy;

        /// <summary>Autotest zdjec (StewardReport618 etapy 195-199): -1 wedlug MCM, 0 wymuszone NIE, 1 wymuszone TAK. Klucz MCM nietkniety.</summary>
        internal static int PhotoMode = -1;

        internal static string StatusText { get { return _status + " (pokazan na pergaminie " + _shown + ", menu gry " + _fallbacks + (_lastWhy != null ? ", ostatni zapas: " + _lastWhy : "") + ")"; } }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 6) Log.Error("EscapeMenu623." + where + " (potkniecie " + _stumbles + ")", e);
        }

        private static bool Enabled
        {
            get
            {
                if (PhotoMode >= 0) return PhotoMode == 1;
                try { var s = Settings.Current; return s != null && s.EscapeMenuParchment623; } catch { return false; }
            }
        }

        // ------------------------------------------------------------ latka

        /// <summary>Raz na proces (SubModuleMain, obok ParchGameTip623.Install).</summary>
        internal static void Install(Harmony h)
        {
            if (_patched || h == null) return;
            try
            {
                var t = AccessTools.TypeByName("SandBox.GauntletUI.Map.GauntletMapEscapeMenuView");
                var m = t != null ? AccessTools.Method(t, "CreateLayout") : null;
                var fin = t != null ? AccessTools.Method(t, "OnFinalize") : null;
                if (m == null)
                {
                    _status = "NIE wpieta (brak GauntletMapEscapeMenuView.CreateLayout) - menu gry";
                    Log.Info(P + _status + ".");
                    return;
                }
                h.Patch(m, transpiler: new HarmonyMethod(typeof(EscapeMenu623), nameof(Transpiler)));
                if (!_patched)
                {
                    if (_status == "nie wpieta") _status = "NIE wpieta (transpiler nie znalazl wywolan) - menu gry";
                    Log.Info(P + _status + ".");
                    return;
                }
                if (fin != null) h.Patch(fin, postfix: new HarmonyMethod(typeof(EscapeMenu623), nameof(FinPost)));
                h.Patch(m, postfix: new HarmonyMethod(typeof(EscapeMenu623), nameof(CreatePost)));   // 299r3: rama B po LoadMovie
                _status = "wpieta";
                Log.Info(P + "transpiler GauntletMapEscapeMenuView.CreateLayout wpiety (VM i film " + Movie623 + " przy kluczu EscapeMenuParchment623; menu Esc w misjach bez zmian).");
            }
            catch (Exception e) { _patched = false; _status = "NIE wpieta (" + e.GetType().Name + ") - menu gry"; Log.Error("EscapeMenu623.Install", e); }
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = new List<CodeInstruction>(instructions);
            var ctor = AccessTools.Constructor(typeof(EscapeMenuVM), new[] { typeof(IEnumerable<EscapeMenuItemVM>), typeof(TextObject) });
            int iNew = -1, iStr = -1;
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                if (iNew < 0 && c.opcode == OpCodes.Newobj && ctor != null && Equals(c.operand, ctor)) iNew = i;
                else if (iStr < 0 && c.opcode == OpCodes.Ldstr && c.operand as string == GameMovie) iStr = i;
            }
            if (iNew < 0 || iStr < 0 || iStr < iNew)
            {
                _status = "NIE wpieta (" + (iNew < 0 ? "brak new EscapeMenuVM" : iStr < 0 ? "brak \"EscapeMenu\"" : "zla kolejnosc") + ") - menu gry";
                return list;   // bez zmian - dokladnie kod gry
            }
            list[iNew] = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(EscapeMenu623), nameof(MakeVM))).MoveLabelsFrom(list[iNew]).MoveBlocksFrom(list[iNew]);
            list[iStr] = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(EscapeMenu623), nameof(Movie))).MoveLabelsFrom(list[iStr]).MoveBlocksFrom(list[iStr]);
            _patched = true;
            return list;
        }

        /// <summary>Zamiast new EscapeMenuVM(items, title) w CreateLayout menu Esc mapy.</summary>
        public static EscapeMenuVM MakeVM(IEnumerable<EscapeMenuItemVM> items, TextObject title)
        {
            _ours = false;
            _lastOurs = false;
            if (Enabled)
            {
                BannerImageIdentifierVM banner = null;
                try
                {
                    string why = Ready();
                    if (why == null)
                    {
                        banner = Card5.MakeBanner();
                        string sprite = Parchment(banner != null ? Card5.StemTall : Card5.StemTall + "_wolf", out why);
                        if (sprite == null && banner != null)
                        {
                            try { banner.OnFinalize(); } catch { }
                            banner = null;
                            sprite = Parchment(Card5.StemTall + "_wolf", out why);
                        }
                        if (sprite != null)
                        {
                            string paper = "";
                            try { paper = ParchTip623.Paper(); } catch { }
                            var vm = Track(new EscapeMenu623VM(items, title, sprite, banner, paper));
                            _ours = true;
                            _lastOurs = true;
                            _shown++;
                            if (_shown == 1 || _shown % 50 == 0)
                                Log.Info(P + "menu Esc na pergaminie (" + (banner != null ? "herb rodu gracza" : "wilk - brak herbu") + ", pozycji " + vm.MenuItems.Count + ") | pokazan w sesji " + _shown + ".");
                            return vm;
                        }
                    }
                    try { if (banner != null) banner.OnFinalize(); } catch { }
                    Fallback(why);
                }
                catch (Exception e)
                {
                    try { if (banner != null) banner.OnFinalize(); } catch { }
                    Stumble("MakeVM", e);
                    Fallback("wyjatek " + e.GetType().Name);
                }
            }
            return new EscapeMenuVM(items, title);
        }

        /// <summary>Zamiast "EscapeMenu" w LoadMovie menu Esc mapy - nasz prefab tylko dla naszego VM (z MakeVM tuz przed).</summary>
        public static string Movie()
        {
            bool o = _ours;
            _ours = false;
            return o ? Movie623 : GameMovie;
        }

        private static void Fallback(string why)
        {
            _fallbacks++;
            if (why != _lastWhy) Log.Info(P + "menu gry zamiast pergaminu - " + why + ".");
            _lastWhy = why;
        }

        /// <summary>299r3 (R2-68): po CreateLayout (film juz zaladowany) - znaczniki A299* menu Esc (rama B, kartusz, przyciski B, Game Tips w ramie).</summary>
        private static void CreatePost(object __instance)
        {
            try
            {
                var vm = _live;
                if (vm == null || !_lastOurs || __instance == null) return;
                GauntletLayer gl = null;
                for (var t = __instance.GetType(); t != null && gl == null; t = t.BaseType)
                    foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                        if (typeof(GauntletLayer).IsAssignableFrom(f.FieldType)) { gl = f.GetValue(__instance) as GauntletLayer; if (gl != null) break; }
                var root = gl != null && gl.UIContext != null ? gl.UIContext.Root : null;
                vm.SetB299(CardDress299.Dress(root));
            }
            catch (Exception e) { Stumble("CreatePost", e); }
        }

        private static void FinPost()
        {
            // widok gry nie wola OnFinalize VM menu - herb (tekstura z dostawcy) zwalniamy tu; pole VM juz wyzerowane, wiec przez wlasny slad
            try
            {
                var vm = _live;
                _live = null;
                if (vm != null) vm.OnFinalize();
            }
            catch (Exception e) { Stumble("FinPost", e); }
        }

        private static EscapeMenu623VM _live;

        // ------------------------------------------------------------ gotowosc

        private static string Ready()
        {
            if (UIResourceManager.SpriteData == null) return "brak SpriteData";
            if (!PrefabKnown()) return "brak prefabu " + Movie623;
            if (!Brushes()) return "pedzle ArmEsc623 nieudane";
            return null;
        }

        private static int _prefab;   // 0 nie sprawdzano, 1 jest, -1 brak

        private static bool PrefabKnown()
        {
            if (_prefab != 0) return _prefab > 0;
            try
            {
                var p = typeof(UIResourceManager).GetProperty("WidgetFactory", BindingFlags.Public | BindingFlags.Static);
                var wf = p != null ? p.GetValue(null, null) : null;
                var m = wf != null ? wf.GetType().GetMethod("IsCustomType", new[] { typeof(string) }) : null;
                _prefab = m != null && (bool)m.Invoke(wf, new object[] { Movie623 }) ? 1 : -1;
            }
            catch { _prefab = -1; }
            return _prefab > 0;
        }

        // ------------------------------------------------------------ pergamin (wlasny magazyn, do konca procesu)

        private sealed class Tex
        {
            public EngineTex Engine;   // silna referencja - bez niej finalizer zwolni teksture
            public UiTex Ui;
            public ArmFileSprite Sprite;
        }

        private static readonly Dictionary<string, Tex> _tex = new Dictionary<string, Tex>(StringComparer.Ordinal);
        private static readonly HashSet<string> _texBad = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>299 recenzja: pergaminy drugiego stylu (klucze z/bez "_b299") zwolnione przy otwarciu menu w nowym stylu - widzety starego
        /// menu juz nie istnieja (nowy film przy kazdym otwarciu); wpis w SpriteData usuniety, tekstura zwolniona.</summary>
        private static void DropOtherStyle(TaleWorlds.TwoDimension.SpriteData data, bool b)
        {
            List<string> drop = null;
            foreach (var kv in _tex) if (kv.Key.EndsWith("_b299", StringComparison.Ordinal) != b) (drop ?? (drop = new List<string>())).Add(kv.Key);
            if (drop == null) return;
            foreach (var key in drop)
            {
                var t = _tex[key];
                _tex.Remove(key);
                try
                {
                    TaleWorlds.TwoDimension.Sprite cur;
                    string nm = "arm_esc623_" + key;
                    if (data.Sprites.TryGetValue(nm, out cur) && ReferenceEquals(cur, t.Sprite)) data.Sprites.Remove(nm);
                    if (t.Ui != null && (object)t.Engine != null && !t.Engine.IsReleased) t.Ui.PlatformTexture.Release();
                }
                catch { }
                Log.Info(P + "pergamin " + key + " zwolniony (zmiana stylu, 299).");
            }
        }

        private static string Parchment(string stem, out string why)
        {
            why = null;
            var data = UIResourceManager.SpriteData;
            if (data == null) { why = "brak SpriteData"; return null; }
            string sub = StylB299.Sub(Card5.Dir, stem);   // 299: styl B - Card5/6_leather_iron (osobny sprite i tekstura)
            string key = sub == Card5.Dir ? stem : stem + "_b299";
            string name = "arm_esc623_" + key;
            DropOtherStyle(data, key.EndsWith("_b299", StringComparison.Ordinal));
            Tex t;
            if (!_tex.TryGetValue(key, out t))
            {
                if (_texBad.Contains(key)) { why = "pergamin " + key + " nieudany wczesniej"; return null; }
                try
                {
                    string file = StoryPictures.FindFile(sub, stem);
                    if (file == null) why = "brak pliku Images/Card5/" + stem + ".png";
                    else
                    {
                        byte[] b = File.ReadAllBytes(file);
                        int w, h;
                        why = StoryPictures.Validate(b, out w, out h);
                        if (why == null)
                        {
                            var tex = EngineTex.CreateFromMemory(b);
                            if ((object)tex == null || !tex.IsValid) why = "silnik nie odczytal obrazka";
                            else
                            {
                                try { tex.Name = name; } catch { }
                                var ui = new UiTex(new EngineTexture(tex));
                                t = new Tex { Engine = tex, Ui = ui, Sprite = new ArmFileSprite(name, ui, w, h) };
                                _tex[key] = t;
                                Log.Info(P + "pergamin " + Path.GetFileName(file) + " " + w + "x" + h + " wczytany (do konca gry).");
                            }
                        }
                    }
                }
                catch (Exception e) { why = "blad " + e.GetType().Name; }
                if (t == null) { _texBad.Add(key); why = "pergamin " + key + " - " + why; return null; }
            }
            data.Sprites[name] = t.Sprite;   // SpriteData.Reload wymienia slownik - wpis przy kazdym otwarciu
            return name;
        }

        // ------------------------------------------------------------ pedzle ArmEsc623.*

        private static readonly string[] States = { "Default", "Hovered", "Pressed", "Selected", "Disabled" };
        private static readonly Color Ink = Color.ConvertStringToColor("#4A2E18FF");

        private static Dictionary<string, Brush> BrushDict()
        {
            var bf = UIResourceManager.BrushFactory;
            if (bf == null) return null;
            var f = typeof(BrushFactory).GetField("_brushes", BindingFlags.NonPublic | BindingFlags.Instance);
            return f != null ? f.GetValue(bf) as Dictionary<string, Brush> : null;
        }

        /// <summary>Raz na proces; przy kazdym otwarciu tylko sprawdzenie, czy sa w slowniku (przeladowanie pedzli gry = odtworzenie).</summary>
        private static bool Brushes()
        {
            var dict = BrushDict();
            if (dict == null) return false;
            if (_brushOk && dict.ContainsKey("ArmEsc623.Text.Positive")) return true;
            if (_brushTried && !_brushOk) return false;
            _brushTried = true;
            _brushOk = false;
            try
            {
                var bf = UIResourceManager.BrushFactory;
                Brush src = null;
                try { src = bf.GetBrush("Kingdom.Voter.TupleName.Text"); } catch { }
                if (src == null) { Log.Info(P + "brak pedzla gry Kingdom.Voter.TupleName.Text - menu gry."); return false; }
                TaleWorlds.TwoDimension.Sprite white = null;
                try { white = UIResourceManager.SpriteData.GetSprite("BlankWhiteSquare_9"); } catch { }
                if (white == null) { Log.Info(P + "brak sprite'u BlankWhiteSquare_9 - menu gry."); return false; }
                // tlo przycisku: atrament przezroczysty / 12% / 24%; dzwiek kliku jak przyciski gry
                var bg = Fill("ArmEsc623.Button", white, Ink, new[] { 0f, 0.12f, 0.24f, 0.12f, 0f });
                try { var gb = bf.GetBrush("ButtonBrush2"); if (gb != null) bg.SoundProperties.FillFrom(gb.SoundProperties); } catch { }
                dict[bg.Name] = bg;
                dict["ArmEsc623.Frame"] = Fill("ArmEsc623.Frame", white, Ink, new[] { 0.88f, 1f, 1f, 1f, 0.5f });           // ramka 2 px
                dict["ArmEsc623.FrameThin"] = Fill("ArmEsc623.FrameThin", white, Ink, new[] { 0.56f, 0.7f, 0.8f, 0.7f, 0f });  // wewnetrzne kreski 1 px
                dict["ArmEsc623.Underline"] = Fill("ArmEsc623.Underline", white, Ink, new[] { 0f, 0.82f, 0.82f, 0.82f, 0f });  // kreska pod napisem
                dict["ArmEsc623.Text"] = Text("ArmEsc623.Text", src, 24, new[] { "#4A2E18FF", "#2E1A0CFF", "#1E1006FF", "#2E1A0CFF", "#8A7458FF" });
                dict["ArmEsc623.Text.Positive"] = Text("ArmEsc623.Text.Positive", src, 24, new[] { "#2F5A22FF", "#1F4416FF", "#15320EFF", "#1F4416FF", "#8A7458FF" });
                _brushOk = true;
                return true;
            }
            catch (Exception e) { Stumble("Brushes", e); return false; }
        }

        private static Brush Fill(string name, TaleWorlds.TwoDimension.Sprite sprite, Color col, float[] alpha)
        {
            var b = new Brush();
            b.Name = name;
            Styles(b);
            for (int i = 0; i < States.Length; i++)
            {
                var st = b.GetStyle(States[i]);
                var l = st != null ? st.GetLayer("Default") : null;
                if (l == null) continue;
                l.Sprite = sprite;
                l.Color = col;
                l.AlphaFactor = alpha[i];
                l.ColorFactor = 1f;
            }
            return b;
        }

        private static Brush Text(string name, Brush src, int size, string[] colors)
        {
            var b = src.Clone();
            b.Name = name;
            Styles(b);
            b.TextHorizontalAlignment = TaleWorlds.TwoDimension.TextHorizontalAlignment.Center;
            b.TextVerticalAlignment = TaleWorlds.TwoDimension.TextVerticalAlignment.Center;
            for (int i = 0; i < States.Length; i++)
            {
                var st = b.GetStyle(States[i]);
                if (st == null) continue;
                st.FontColor = Color.ConvertStringToColor(colors[i]);
                st.FontSize = size;
                if (src.Font != null) st.Font = src.Font;
                st.TextAlphaFactor = 1f;
                st.TextColorFactor = 1f;
                st.TextShadowOffset = 0f;
            }
            return b;
        }

        /// <summary>Brakujace style stanow przycisku jako kopie Default (ButtonWidget ustawia dzieciom stan Hovered/Pressed/Selected/Disabled).</summary>
        private static void Styles(Brush b)
        {
            foreach (var n in States)
            {
                if (b.GetStyle(n) != null) continue;
                var st = new Style(b.Layers);
                st.DefaultStyle = b.DefaultStyle;
                st.FillFrom(b.DefaultStyle);
                st.Name = n;
                b.AddStyle(st);
            }
        }

        // ------------------------------------------------------------ autotest

        /// <summary>Autotest zdjec: otwiera menu Esc mapy prawdziwa droga gry (MapScreen.OpenEscapeMenu). null = otwarte; inaczej powod.</summary>
        internal static string PhotoOpen()
        {
            try
            {
                var ms = SandBox.View.Map.MapScreen.Instance;
                if (ms == null) return "brak MapScreen";
                if (!ms.IsEscapeMenuOpened) ms.OpenEscapeMenu();
                return ms.IsEscapeMenuOpened ? null : "menu sie nie otworzylo";
            }
            catch (Exception e) { Stumble("PhotoOpen", e); return "wyjatek " + e.GetType().Name; }
        }

        internal static void PhotoClose()
        {
            try
            {
                var ms = SandBox.View.Map.MapScreen.Instance;
                if (ms != null && ms.IsEscapeMenuOpened) ms.CloseEscapeMenu();
            }
            catch (Exception e) { Stumble("PhotoClose", e); }
        }

        /// <summary>623z: ostatnie otwarcie menu Esc mapy dalo nasz VM (pergamin). Dawniej _live != null - FinPost zeruje _live przy zamknieciu, wiec menu
        /// zamkniete przed zdjeciem (at-623z: autotest CrashScribe zamyka menu Esc po 1 s) dawalo etykiete "MENU GRY", choc pokazal sie pergamin.</summary>
        internal static bool LastWasOurs { get { return _lastOurs; } }

        private static bool _lastOurs;

        /// <summary>623z: menu Esc mapy teraz otwarte (MapScreen.IsEscapeMenuOpened).</summary>
        internal static bool PhotoIsOpen
        {
            get
            {
                try { var ms = SandBox.View.Map.MapScreen.Instance; return ms != null && ms.IsEscapeMenuOpened; }
                catch { return false; }
            }
        }

        /// <summary>Wolane z MakeVM przez Track - slad naszego VM do zwolnienia herbu po zamknieciu menu.</summary>
        private static EscapeMenu623VM Track(EscapeMenu623VM vm)
        {
            var old = _live;
            _live = vm;
            if (old != null && !ReferenceEquals(old, vm)) { try { old.OnFinalize(); } catch { } }
            return vm;
        }
    }
}
