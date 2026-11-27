using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.Library;
using EngineTex = TaleWorlds.Engine.Texture;
using UiTex = TaleWorlds.TwoDimension.Texture;

namespace Armoury
{
    /// <summary>623n: VM zwyklej podpowiedzi gry (HintVM, typ string - MBInformationManager.ShowHint) na pergaminie - dziedziczy HintVM (tekst ustawia ta sama
    /// funkcja odswiezania z rejestru gry, IsActive jak w grze), dodaje tylko papier dla prefabu ArmParchHint623 (te same wiazania co ParchHintVM 623e).</summary>
    public sealed class ParchGameHintVM : HintVM
    {
        private string _paper = "";
        private Color _tint = new Color(1f, 1f, 1f, 1f);

        public ParchGameHintVM(Type type, object[] args) : base(type, args)
        {
            string paper = "";
            try { paper = ParchTip623.Paper(); } catch { }
            PaperSprite = paper.Length > 0 ? paper : "BlankWhiteSquare_9";
            PaperTint = paper.Length > 0 ? new Color(1f, 1f, 1f, 1f) : Color.FromUint(0xFFEFE3C2u);
        }

        /// <summary>Recenzja 624z: zwykle dymki gry - polozenie gry (FixedMouseMirrored) w ArmParchHint623.xml, jak w HintTooltip gry.</summary>
        [DataSourceProperty]
        public bool BesideCursor { get { return false; } }

        [DataSourceProperty]
        public bool Mirrored { get { return true; } }

        [DataSourceProperty]
        public string PaperSprite
        {
            get { return _paper; }
            set { if (value != _paper) { _paper = value ?? ""; OnPropertyChangedWithValue(_paper, "PaperSprite"); } }
        }

        [DataSourceProperty]
        public Color PaperTint
        {
            get { return _tint; }
            set { if (!value.Equals(_tint)) { _tint = value; OnPropertyChangedWithValue(_tint, "PaperTint"); } }
        }
    }

    /// <summary>
    /// 623n - KAZDY ZWYKLY DYMEK GRY NA PERGAMINIE (klucz MCM ParchmentTooltip623, od razu w obie strony). 623e objal tylko nasze karty i przyciski paska; dymki gry
    /// (wartosci paska mapy - flota, zloto, zold, ludzie, jedzenie, morale; osady, druzyny, bohaterowie, krolestwa, encyklopedia) dalej byly czarne.
    /// DROGA (dekompilacja 1.4.x): InformationManager trzyma rejestr typ -> (typ VM, funkcja odswiezania, nazwa filmu); GauntletInformationView.OnShowTooltip
    /// (jedyny widok dymkow gry, zaden aktywny mod go nie lata) bierze wpis i robi Activator.CreateInstance(VM) + LoadMovie(nazwa filmu). Latka Harmony na
    /// OnShowTooltip: prefiks NA CZAS JEDNEGO POKAZANIA podmienia w rejestrze nazwe filmu (VM i funkcja odswiezania te same - wszystkie wiersze i dane jak w grze,
    /// takze dodatkowe wiersze innych modow), finalizer zawsze przywraca wpis oryginalny. Rejestr poza chwila pokazania jest nietkniety - mody rejestrujace swoje typy
    /// pozniej (kampania) i nadpisujace wpisy dzialaja jak dotad, a NIE = dokladnie dymek gry.
    ///   PropertyBasedTooltip (PropertyBasedTooltipVM i jego pochodne) -> ArmParchPropTooltip623 (kopia prefabu gry na pergaminie; kolory wierszy TextColor
    ///     zamieniane na ciemne: plus - ciemna zielen, minus - ciemna czerwien, zloto/ostrzezenie - ciemny bursztyn, biel/szarosc - atrament; takze wiersze dodane
    ///     pozniej - Alt, odswiezenie - przez ListChanged listy VM, bez alokacji na klatke);
    ///   RundownTooltip (RundownTooltipVM, ExplainedNumber - zloto paska mapy) -> ArmParchRundown623;
    ///   HintTooltip z VM dokladnie HintVM (zwykle podpowiedzi) -> ArmParchHint623 z VM ParchGameHintVM (pochodna HintVM - tekst z tej samej funkcji rejestru);
    ///   ArmMapVillageTooltip (nasz dymek wioski z herbem, gdy LedgerCards622 NIE) -> ArmMapVillageTooltip5 (ten sam na pergaminie 622d).
    /// Inne filmy (dymki przedmiotow z porownaniem w ekwipunku - ItemMenuVM, wlasne filmy modow) bez zmian. Pedzle ArmTip623.* (pismo kart Galahad, atrament)
    /// tworzone raz w BrushFactory gry jako klony pedzli Tooltip.* gry (bez nowych plikow w GUI/Brushes), sprite arm_tip623_clear (przezroczysty 4x4, tlo tytulu)
    /// i papier arm_tip623_paper (ParchTip623.Paper) - przed kazdym pokazaniem. Brak prefabu / prefab nieznany fabryce widzetow / pedzle nieudane = dymek gry
    /// dla tego rodzaju, linia logu raz. Brak latki = wszystko jak dotad.
    /// </summary>
    internal static class ParchGameTip623
    {
        internal const string PropMovie = "ArmParchPropTooltip623";
        internal const string RundownMovie = "ArmParchRundown623";
        private const string GamePropMovie = "PropertyBasedTooltip";
        private const string GameRundownMovie = "RundownTooltip";
        private const string GameHintMovie = "HintTooltip";
        internal const string ClearSprite = "arm_tip623_clear";

        private static bool _patched;
        private static string _status = "nie wpieta";
        private static Dictionary<Type, InformationManager.TooltipRegistry> _reg;
        private static FieldInfo _dsField;

        // stan jednego pokazania (OnShowTooltip nie jest wolany wspolbieznie)
        private static Type _swType;
        private static InformationManager.TooltipRegistry _swOrig;
        private static int _swKind;   // 0 nic, 1 wlasciwosci, 2 rozliczenie, 3 podpowiedz, 4 wioska
        private static int _shown, _stumbles;
        // Recenzja 623n: glebokosc zagniezdzonych pokazan (ShowTooltip wolane z konstruktora VM / funkcji odswiezania / OnFinalize poprzedniego VM) -
        // stan ustawia i przywraca tylko poziom zewnetrzny, wewnetrzne pokazanie nie podmienia rejestru
        private static int _depth;

        // gotowosc rodzajow: 0 nie sprawdzano, 1 gotowy, -1 zapas (dymek gry)
        private static int _okProp, _okRundown, _okHint, _okVillage;
        private static bool _brushTried, _brushOk;

        internal static string StatusText { get { return _status + (_patched ? " (wlasciwosci " + Ready(_okProp) + ", rozliczenie " + Ready(_okRundown) + ", podpowiedz " + Ready(_okHint) + "; pokazan " + _shown + ")" : ""); } }
        internal static bool Patched { get { return _patched; } }

        private static string Ready(int v) { return v > 0 ? "tak" : v < 0 ? "ZAPAS" : "-"; }

        private static readonly ListChangedEventHandler OnListChanged = ListChanged;
        private static readonly ListChangedEventHandler OnRundownChanged = RundownChanged;   // 623u

        /// <summary>Raz na proces (SubModuleMain, po ParchTip623.Register).</summary>
        internal static void Install(Harmony h)
        {
            if (_patched || h == null) return;
            try
            {
                var f = typeof(InformationManager).GetField("_registeredTypes", BindingFlags.NonPublic | BindingFlags.Static);
                _reg = f != null ? f.GetValue(null) as Dictionary<Type, InformationManager.TooltipRegistry> : null;
                var t = AccessTools.TypeByName("TaleWorlds.MountAndBlade.GauntletUI.GauntletInformationView");
                var m = t != null ? AccessTools.Method(t, "OnShowTooltip", new[] { typeof(Type), typeof(object[]) }) : null;
                _dsField = t != null ? AccessTools.Field(t, "_dataSource") : null;
                if (_reg == null || m == null)
                {
                    _status = "NIE wpieta (" + (_reg == null ? "brak rejestru dymkow" : "brak GauntletInformationView.OnShowTooltip") + ") - dymki gry jak dotad";
                    Log.Info("Dymki gry na pergaminie (623n): " + _status + ".");
                    return;
                }
                h.Patch(m, prefix: new HarmonyMethod(typeof(ParchGameTip623), nameof(Pre)), finalizer: new HarmonyMethod(typeof(ParchGameTip623), nameof(Fin)));
                _patched = true;
                try { TipPlace299.Install(h); } catch (Exception e) { Log.Error("TipPlace299.Install", e); }   // 299r4 (R3-17): polozenie dymkow poza karta
                _status = "wpieta";
                Log.Info("Dymki gry na pergaminie (623n): latka GauntletInformationView.OnShowTooltip wpieta (" + PropMovie + ", " + RundownMovie + ", " + ParchTip623.Movie + ").");
            }
            catch (Exception e) { _patched = false; _status = "NIE wpieta (" + e.GetType().Name + ") - dymki gry jak dotad"; Log.Error("ParchGameTip623.Install", e); }
        }

        private static bool Enabled
        {
            get { try { var s = Settings.Current; return s != null && s.ParchmentTooltip623; } catch { return false; } }
        }

        // ------------------------------------------------------------ latka

        private static void Pre(Type type)
        {
            if (_depth++ > 0) return;
            _swType = null; _swKind = 0;
            try
            {
                if (type == null || _reg == null || !Enabled) return;
                InformationManager.TooltipRegistry r;
                if (!_reg.TryGetValue(type, out r)) return;
                string mv = r.MovieName;
                if (mv == null) return;
                InformationManager.TooltipRegistry nr;
                int kind;
                if (mv == GamePropMovie && r.TooltipType != null && typeof(PropertyBasedTooltipVM).IsAssignableFrom(r.TooltipType))
                {
                    if (!Ok(ref _okProp, PropMovie, true)) return;
                    nr = new InformationManager.TooltipRegistry(r.TooltipType, r.OnRefreshData, PropMovie); kind = 1;
                }
                else if (mv == GameRundownMovie)
                {
                    if (!Ok(ref _okRundown, RundownMovie, true)) return;
                    nr = new InformationManager.TooltipRegistry(r.TooltipType, r.OnRefreshData, RundownMovie); kind = 2;
                }
                else if (mv == GameHintMovie && r.TooltipType == typeof(HintVM))
                {
                    if (!Ok(ref _okHint, ParchTip623.Movie, false)) return;
                    nr = new InformationManager.TooltipRegistry(typeof(ParchGameHintVM), r.OnRefreshData, ParchTip623.Movie); kind = 3;
                }
                else if (mv == MapVillageTooltip.Movie)
                {
                    if (!Ok(ref _okVillage, MapVillageTooltip.Movie5, false)) return;
                    nr = new InformationManager.TooltipRegistry(r.TooltipType, r.OnRefreshData, MapVillageTooltip.Movie5); kind = 4;
                }
                else return;
                if (kind == 1 || kind == 2)
                {
                    if (!Brushes()) return;   // po sprawdzeniu prefabu: pedzle jeszcze w slowniku gry (tanie ContainsKey; przeladowanie pedzli = odtworzenie)
                    Sprites();
                }
                _swOrig = r;
                _swType = type;
                _swKind = kind;
                _reg[type] = nr;
            }
            catch (Exception e) { _swType = null; _swKind = 0; Stumble("Pre", e); }
        }

        private static void Fin(object __instance)
        {
            if (_depth > 0) _depth--;
            if (_depth > 0) return;
            if (_swType == null) return;
            Type t = _swType;
            int kind = _swKind;
            _swType = null; _swKind = 0;
            try
            {
                InformationManager.TooltipRegistry cur;
                // wpis przywracany zawsze, chyba ze w trakcie ktos zarejestrowal typ od nowa (wtedy zostaje jego wpis)
                if (_reg.TryGetValue(t, out cur) && cur.MovieName != _swOrig.MovieName && (cur.MovieName == PropMovie || cur.MovieName == RundownMovie || cur.MovieName == ParchTip623.Movie || cur.MovieName == MapVillageTooltip.Movie5))
                    _reg[t] = _swOrig;
            }
            catch (Exception e) { Stumble("Fin.przywrocenie", e); }
            _swOrig = default(InformationManager.TooltipRegistry);
            _shown++;
            if (kind == 2 && _dsField != null && __instance != null)
            {
                // 623u: dlugie nazwy wierszy rozliczenia zawiniete (takze wiersze z odswiezenia co 1 s - ListChanged)
                try
                {
                    var rv = _dsField.GetValue(__instance) as TaleWorlds.Core.ViewModelCollection.Information.RundownTooltip.RundownTooltipVM;
                    var lines = rv != null ? rv.Lines : null;
                    if (lines != null)
                    {
                        for (int i = 0; i < lines.Count; i++) WrapLine(lines[i]);
                        lines.ListChanged -= OnRundownChanged;
                        lines.ListChanged += OnRundownChanged;
                    }
                }
                catch (Exception e) { Stumble("Fin.rozliczenie", e); }
                return;
            }
            if (kind != 1 || _dsField == null || __instance == null) return;
            try
            {
                var vm = _dsField.GetValue(__instance) as PropertyBasedTooltipVM;
                var list = vm != null ? vm.TooltipPropertyList : null;
                if (list == null) return;
                for (int i = 0; i < list.Count; i++) Recolor(list[i]);
                list.ListChanged -= OnListChanged;
                list.ListChanged += OnListChanged;
            }
            catch (Exception e) { Stumble("Fin.kolory", e); }
        }

        private static void ListChanged(object sender, ListChangedEventArgs e)
        {
            try
            {
                if (e == null || e.ListChangedType != ListChangedType.ItemAdded) return;
                var list = sender as MBBindingList<TooltipProperty>;
                if (list == null || e.NewIndex < 0 || e.NewIndex >= list.Count) return;
                Recolor(list[e.NewIndex]);
            }
            catch { }
        }

        // ------------------------------------------------------------ 623u: dlugie wiersze dymka rozliczenia

        /// <summary>623u (zdjecie at-623t dymek623n-zloto: wiersz rat czynszu ~170 znakow - dymek 1285 px szerokosci, wartosc "0" przyklejona do nawiasu):
        /// nazwa wiersza dluzsza niz RundownWrap znakow zawijana w kilka linii (po slowach, przy spacji) - szerokosc kolumny jak w zwyklym dymku gry
        /// (ok. 560 jednostek pismem 18), wiersz rosnie w pionie (siatka UseDynamicCellHeight w ArmParchRundown623). Tylko napis widoku; liczby bez zmian.</summary>
        internal const int RundownWrap = 62;

        private static void RundownChanged(object sender, ListChangedEventArgs e)
        {
            try
            {
                if (e == null || e.ListChangedType != ListChangedType.ItemAdded) return;
                var list = sender as MBBindingList<TaleWorlds.Core.ViewModelCollection.Information.RundownTooltip.RundownLineVM>;
                if (list == null || e.NewIndex < 0 || e.NewIndex >= list.Count) return;
                WrapLine(list[e.NewIndex]);
            }
            catch { }
        }

        private static void WrapLine(TaleWorlds.Core.ViewModelCollection.Information.RundownTooltip.RundownLineVM l)
        {
            if (l == null) return;
            string n = l.Name;
            if (n == null || n.Length <= RundownWrap) return;
            string w = Wrap(n, RundownWrap);
            if (w != n) l.Name = w;
        }

        /// <summary>Zawijanie po slowach: linie najwyzej max znakow (slowo dluzsze niz max - samo w linii); istniejace konce linii zostaja. Powtorne wywolanie nic nie zmienia.</summary>
        internal static string Wrap(string s, int max)
        {
            var sb = new System.Text.StringBuilder(s.Length + 8);
            var parts = s.Split('\n');
            for (int p = 0; p < parts.Length; p++)
            {
                if (p > 0) sb.Append('\n');
                string line = parts[p];
                int len = 0;
                var words = line.Split(' ');
                for (int i = 0; i < words.Length; i++)
                {
                    string word = words[i];
                    if (len > 0 && len + 1 + word.Length > max) { sb.Append('\n'); len = 0; }
                    else if (i > 0) { sb.Append(' '); len++; }
                    sb.Append(word);
                    len += word.Length;
                }
            }
            return sb.ToString();
        }

        private static void Recolor(TooltipProperty p)
        {
            if (p == null) return;
            FixRawId(p);
            Color c = p.TextColor;
            if (c.Alpha <= 0.001f) return;   // bez koloru - pedzel ArmTip623.* (atrament)
            Color n = Ink(c);
            if (n != c) p.TextColor = n;
        }

        // ------------------------------------------------------------ 623s1: surowe klucze napisow w wierszach

        // id -> napis (rozwiazany albo z klucza); slownik maly (kilka kluczy na sesje), tylko watek UI
        private static readonly Dictionary<string, string> _rawIds = new Dictionary<string, string>();

        /// <summary>623s1: wiersz z surowym kluczem napisu gry zamiast tekstu (dymek morale paska mapy: tytul 'str_party_morale' - CampaignUIHelper trzyma
        /// TextObject w polu statycznym, ktore w tej kampanii daje sam klucz). Etykieta albo wartosc, ktora jest calym kluczem 'str_[a-z0-9_]+', zamieniana na
        /// napis z GameTexts (klucz jest w Native module_strings.xml - 'Party Morale'); gdy i GameTexts nie da napisu innego niz klucz/ERROR - klucz czytelnie
        /// ('Party Morale' z 'str_party_morale'). Kazdy dymek wlasciwosci na pergaminie, takze wiersze dodane pozniej (ListChanged); zwykle napisy bez zmian.</summary>
        private static void FixRawId(TooltipProperty p)
        {
            try
            {
                string d = p.DefinitionLabel;
                if (IsRawId(d)) p.DefinitionLabel = Resolve(d);
                string v = p.ValueLabel;
                if (IsRawId(v)) p.ValueLabel = Resolve(v);
            }
            catch (Exception e) { Stumble("FixRawId", e); }
        }

        private static bool IsRawId(string s)
        {
            if (s == null || s.Length < 5 || s.Length > 64 || !s.StartsWith("str_", StringComparison.Ordinal)) return false;
            for (int i = 4; i < s.Length; i++)
            {
                char ch = s[i];
                if (!((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch == '_')) return false;
            }
            return true;
        }

        private static string Resolve(string id)
        {
            string r;
            if (_rawIds.TryGetValue(id, out r)) return r;
            r = null;
            string how = "GameTexts";
            try
            {
                TaleWorlds.Localization.TextObject t;
                if (TaleWorlds.Core.GameTexts.TryGetText(id, out t) && t != null)
                {
                    string s = t.ToString();
                    if (!string.IsNullOrEmpty(s) && s != id && !s.StartsWith("ERROR", StringComparison.Ordinal)) r = s;
                }
            }
            catch { }
            if (r == null)
            {
                how = "z klucza";
                var parts = id.Substring(4).Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++) parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i].Substring(1);
                r = parts.Length > 0 ? string.Join(" ", parts) : id;
            }
            _rawIds[id] = r;
            Log.Info("Dymki gry na pergaminie (623s1): wiersz z surowym kluczem '" + id + "' -> '" + r + "' (" + how + ").");
            return r;
        }

        private static void Stumble(string where, Exception e)
        {
            _stumbles++;
            if (_stumbles <= 3) Log.Error("ParchGameTip623." + where + " (potkniecie " + _stumbles + ") - dymek gry", e);
        }

        // ------------------------------------------------------------ kolory atramentu

        internal static readonly Color InkText = Color.FromUint(0xFF3B2614u);
        internal static readonly Color InkDark = Color.FromUint(0xFF2A180Au);
        internal static readonly Color InkSoft = Color.FromUint(0xFF5A4430u);
        internal static readonly Color InkGreen = Color.FromUint(0xFF2E5A1Cu);
        internal static readonly Color InkRed = Color.FromUint(0xFF8B1E14u);
        internal static readonly Color InkAmber = Color.FromUint(0xFF8A5A0Cu);
        internal static readonly Color InkBlue = Color.FromUint(0xFF1F3F73u);
        internal static readonly Color InkPurple = Color.FromUint(0xFF5A2364u);

        private static bool IsInk(Color c)
        {
            return SameRgb(c, InkText) || SameRgb(c, InkDark) || SameRgb(c, InkSoft) || SameRgb(c, InkGreen) || SameRgb(c, InkRed) || SameRgb(c, InkAmber) || SameRgb(c, InkBlue) || SameRgb(c, InkPurple);
        }

        private static bool SameRgb(Color a, Color b)
        {
            return Math.Abs(a.Red - b.Red) < 0.002f && Math.Abs(a.Green - b.Green) < 0.002f && Math.Abs(a.Blue - b.Blue) < 0.002f;
        }

        /// <summary>Kolor gry (pomyslany na czarne tlo) -> ciemny odpowiednik czytelny na jasnym papierze, ta sama przezroczystosc. Odcien decyduje: czerwien -
        /// ciemna czerwien, zloto/pomarancz/zolc - ciemny bursztyn, zielen - ciemna zielen, blekit - ciemny granat, fiolet - ciemny fiolet; biel/szarosc/czern - atrament.
        /// Nasze kolory zostaja (powtorne wywolanie nic nie zmienia).</summary>
        internal static Color Ink(Color c)
        {
            if (IsInk(c)) return c;
            float r = c.Red, g = c.Green, b = c.Blue;
            float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), sat = max - min;
            Color o;
            if (sat < 0.12f || max < 0.05f) o = InkText;
            else
            {
                float h;
                if (max == r) h = 60f * (((g - b) / sat) % 6f);
                else if (max == g) h = 60f * ((b - r) / sat + 2f);
                else h = 60f * ((r - g) / sat + 4f);
                if (h < 0f) h += 360f;
                if (h < 18f || h >= 335f) o = InkRed;
                else if (h < 70f) o = InkAmber;
                else if (h < 170f) o = InkGreen;
                else if (h < 260f) o = InkBlue;
                else o = InkPurple;
            }
            return new Color(o.Red, o.Green, o.Blue, c.Alpha);
        }

        // ------------------------------------------------------------ gotowosc: prefab, pedzle, sprite

        private static bool Ok(ref int state, string movie, bool needBrushes)
        {
            if (state != 0) return state > 0;
            string why = null;
            try
            {
                string prefab = MapVillageTooltip.ModulePath("GUI", "Prefabs", movie + ".xml");
                if (prefab == null || !System.IO.File.Exists(prefab)) why = "brak pliku GUI/Prefabs/" + movie + ".xml";
                else if (!MovieKnown(movie)) why = "prefab " + movie + " nieznany fabryce widzetow";
                else if (needBrushes && !Brushes()) why = "pedzle ArmTip623 nieudane";
            }
            catch (Exception e) { why = "blad " + e.GetType().Name; }
            state = why == null ? 1 : -1;
            Log.Info("Dymki gry na pergaminie (623n): " + movie + (why == null ? " gotowy." : " - " + why + "; zapas: dymek gry."));
            return state > 0;
        }

        private static bool MovieKnown(string movie)
        {
            try
            {
                var pi = typeof(UIResourceManager).GetProperty("WidgetFactory", BindingFlags.Public | BindingFlags.Static);
                var wf = pi != null ? pi.GetValue(null, null) : null;
                var m = wf != null ? wf.GetType().GetMethod("IsCustomType", new[] { typeof(string) }) : null;
                return m != null && (bool)m.Invoke(wf, new object[] { movie });
            }
            catch { return false; }
        }

        private static Dictionary<string, Brush> BrushDict()
        {
            var bf = UIResourceManager.BrushFactory;
            if (bf == null) return null;
            var f = typeof(BrushFactory).GetField("_brushes", BindingFlags.NonPublic | BindingFlags.Instance);
            return f != null ? f.GetValue(bf) as Dictionary<string, Brush> : null;
        }

        /// <summary>Pedzle ArmTip623.* - klony pedzli gry (wszystkie style), pismo kart (Galahad z Kingdom.Voter.TupleName.Text), atrament, bez cienia.
        /// Raz na proces; przy kazdym pokazaniu tylko sprawdzenie, czy sa w slowniku (przeladowanie pedzli gry = odtworzenie).</summary>
        private static bool Brushes()
        {
            var dict = BrushDict();
            if (dict == null) return false;
            if (_brushOk && dict.ContainsKey("ArmTip623.Rundown.Change")) return true;
            if (_brushTried && !_brushOk) return false;
            _brushTried = true;
            _brushOk = false;
            var bf = UIResourceManager.BrushFactory;
            TaleWorlds.TwoDimension.Font gal = null;
            try { var k = bf.GetBrush("Kingdom.Voter.TupleName.Text"); gal = k != null ? k.Font : null; } catch { }
            bool ok = true;
            // 299r5 (kryt-r4 R4-77, R4-78: tekst dymkow 12-13 px): pismo wierszy 22 j. (ok. 15-16 px przy 1080p), tytuly 28, wynik 26
            ok &= Make(dict, bf, "ArmTip623.Text", "Tooltip.Text", InkText, 22, gal, 1f);
            ok &= Make(dict, bf, "ArmTip623.Description.Text", "Tooltip.Description.Text", InkText, 22, gal, 1f);
            ok &= Make(dict, bf, "ArmTip623.ValueName.Text", "Tooltip.ValueName.Text", InkSoft, 22, gal, 1f);
            ok &= Make(dict, bf, "ArmTip623.Value.Text", "Tooltip.Value.Text", InkDark, 22, gal, 1f);
            ok &= Make(dict, bf, "ArmTip623.SubText.Text", "Tooltip.SubText.Text", InkSoft, 19, gal, 1f);
            ok &= Make(dict, bf, "ArmTip623.Title.Text", "Tooltip.Title.Text", InkDark, 28, gal, 1f);
            ok &= Make(dict, bf, "ArmTip623.EnemyTroop.Text", "Tooltip.EnemyTroop.Text", InkRed, 22, gal, 1f);
            ok &= Make(dict, bf, "ArmTip623.AllyTroop.Text", "Tooltip.AllyTroop.Text", InkGreen, 22, gal, 1f);
            ok &= Make(dict, bf, "ArmTip623.NeutralTroop.Text", "Tooltip.NeutralTroop.Text", InkAmber, 22, gal, 1f);
            ok &= Make(dict, bf, "ArmTip623.Rundown.Name", "RundownTooltip.ExplanationName.Text", InkText, 22, gal, 1f);
            // wartosc rozliczenia: kolor ustawia widzet gry (bialy -> zielony/czerwony); mnoznik 0.32 robi z niego ciemny atrament / ciemna zielen / ciemna czerwien
            ok &= Make(dict, bf, "ArmTip623.Rundown.Value", "Rundown.Tooltip.Value.Text", Color.FromUint(0xFFFFFFFFu), 22, gal, 0.32f);
            ok &= Make(dict, bf, "ArmTip623.Rundown.More", "RundownTooltip.MoreInfo.Text", InkSoft, 19, gal, 1f);
            // 299r5 (R4-78): naglowek sekcji dymka wlasciwosci na pasie skory - jasne pismo
            ok &= Make(dict, bf, "ArmTip299.Title.Band", "Tooltip.Title.Text", Color.FromUint(0xFFEAD6A2u), 24, gal, 1f);
            ok &= Make(dict, bf, "ArmTip623.Rundown.Change", "RundownTooltip.ExpectedChange.Text", InkDark, 26, gal, 1f);
            _brushOk = ok;
            if (!ok) Log.Info("Dymki gry na pergaminie (623n): czesc pedzli gry nie istnieje - zapas (dymek gry).");
            return ok;
        }

        private static bool Make(Dictionary<string, Brush> dict, BrushFactory bf, string name, string src, Color def, int size, TaleWorlds.TwoDimension.Font font, float colorFactor)
        {
            try
            {
                var b = bf.GetBrush(src);
                if (b == null) return false;
                var c = b.Clone();
                c.Name = name;
                var ds = c.DefaultStyle;
                int baseSize = Math.Max(1, ds.FontSize);
                float k = size / (float)baseSize;
                // style inne niz Default najpierw - ich wartosci odziedziczone czytamy, zanim zmieni sie Default
                foreach (var st in c.Styles)
                {
                    if (ReferenceEquals(st, ds)) continue;
                    st.FontColor = colorFactor < 1f ? st.FontColor : Ink(st.FontColor);
                    st.FontSize = Math.Max(8, (int)Math.Round(st.FontSize * k));
                    if (font != null) st.Font = font;
                    st.TextAlphaFactor = 1f;
                    st.TextColorFactor = colorFactor;
                    st.TextShadowOffset = 0f;
                }
                ds.FontColor = def;
                ds.FontSize = size;
                if (font != null) ds.Font = font;
                ds.TextAlphaFactor = 1f;
                ds.TextColorFactor = colorFactor;
                ds.TextShadowOffset = 0f;
                dict[name] = c;
                return true;
            }
            catch (Exception e) { Log.Error("ParchGameTip623.Make " + name, e); return false; }
        }

        // przezroczysty sprite tla tytulu (TooltipPropertyWidget wymaga sprite'u tytulu - bez niego nie stosuje pedzli wierszy)
        private static EngineTex _clearEngine;
        private static UiTex _clearUi;
        private static ArmFileSprite _clearSprite;
        private static bool _clearTried;

        /// <summary>Przed kazdym dymkiem wlasciwosci/rozliczenia: papier (ParchTip623.Paper; brak pliku - przezroczysty sprite pod ta nazwa) i przezroczysty sprite
        /// tytulu (zapas: pas tytulu gry) w SpriteData - SpriteData.Reload wymienia slownik, wiec wpis za kazdym razem (bez alokacji, gdy juz jest).</summary>
        private static void Sprites()
        {
            var data = UIResourceManager.SpriteData;
            if (data == null) return;
            string p = "";
            try { p = ParchTip623.Paper(); } catch { }
            TaleWorlds.TwoDimension.Sprite cur;
            if (_clearSprite == null && !_clearTried)
            {
                _clearTried = true;
                try
                {
                    var tex = EngineTex.CreateFromMemory(ClearPng());
                    if ((object)tex != null && tex.IsValid)
                    {
                        try { tex.Name = ClearSprite; } catch { }
                        _clearEngine = tex;
                        _clearUi = new UiTex(new EngineTexture(tex));
                        _clearSprite = new ArmFileSprite(ClearSprite, _clearUi, 4, 4);
                    }
                }
                catch (Exception e) { Log.Error("ParchGameTip623.ClearSprite", e); }
                if (_clearSprite == null) Log.Info("Dymki gry na pergaminie (623n): przezroczysty sprite tytulu nieudany - tytul na pasie gry.");
            }
            TaleWorlds.TwoDimension.Sprite want = _clearSprite;
            if (want == null) want = data.GetSprite("General\\TooltipHint\\tooltip_title_base");
            if (want != null && (!data.Sprites.TryGetValue(ClearSprite, out cur) || !ReferenceEquals(cur, want))) data.Sprites[ClearSprite] = want;
            // 299r5 (R4-77, R4-78): kreska wiersza rozliczenia i pas naglowka sekcji
            Extra(data);
            // Recenzja 623n: brak pliku papieru - pod nazwa papieru przezroczysty sprite (widac pergamin tla wedlug trybu), nie bialy kwadrat (prefaby kryja papierem)
            if (p.Length == 0 && _clearSprite != null && (!data.Sprites.TryGetValue(ParchTip623.PaperName, out cur) || !ReferenceEquals(cur, _clearSprite)))
                data.Sprites[ParchTip623.PaperName] = _clearSprite;
        }

        internal const string RowLineSprite = "arm_tip299_rowline", BandSprite = "arm_tip299_band";
        private static ArmFileSprite _rowLine, _band;
        private static readonly List<EngineTex> _extraTex = new List<EngineTex>();
        private static bool _extraTried;

        /// <summary>299r5: sprite'y z pamieci (bez plikow) - kreska wiersza (4x16: przezroczysto, ostatni rzad atrament #4A2E18 alfa 0x58 - rozciagany na
        /// wysokosc wiersza) i pas naglowka (4x4 bialy - prefab barwi tlo wiersza na #4A2E18 = ciemna skora). Wpis w SpriteData przy kazdym dymku (Reload wymienia slownik).</summary>
        private static void Extra(TaleWorlds.TwoDimension.SpriteData data)
        {
            if (!_extraTried)
            {
                _extraTried = true;
                try
                {
                    var line = new byte[4 * 16 * 4];
                    for (int x = 0; x < 4; x++) { int o = (15 * 4 + x) * 4; line[o] = 0x4A; line[o + 1] = 0x2E; line[o + 2] = 0x18; line[o + 3] = 0x58; }
                    _rowLine = Mem(RowLineSprite, 4, 16, line);
                    var band = new byte[4 * 4 * 4];
                    for (int i = 0; i < 16; i++) { band[i * 4] = 0xFF; band[i * 4 + 1] = 0xFF; band[i * 4 + 2] = 0xFF; band[i * 4 + 3] = 0xFF; }
                    _band = Mem(BandSprite, 4, 4, band);
                }
                catch (Exception e) { Log.Error("ParchGameTip623.Extra", e); }
            }
            TaleWorlds.TwoDimension.Sprite cur;
            if (_rowLine != null && (!data.Sprites.TryGetValue(RowLineSprite, out cur) || !ReferenceEquals(cur, _rowLine))) data.Sprites[RowLineSprite] = _rowLine;
            var band2 = (TaleWorlds.TwoDimension.Sprite)_band ?? _clearSprite;
            if (band2 != null && (!data.Sprites.TryGetValue(BandSprite, out cur) || !ReferenceEquals(cur, band2))) data.Sprites[BandSprite] = band2;
        }

        private static ArmFileSprite Mem(string name, int w, int h, byte[] rgba)
        {
            var tex = EngineTex.CreateFromMemory(Png(w, h, rgba));
            if ((object)tex == null || !tex.IsValid) return null;
            try { tex.Name = name; } catch { }
            _extraTex.Add(tex);
            return new ArmFileSprite(name, new UiTex(new EngineTexture(tex)), w, h);
        }

        /// <summary>PNG 4x4 RGBA, wszystkie piksele przezroczyste (zlib z blokiem bez kompresji).</summary>
        private static byte[] ClearPng() { return Png(4, 4, new byte[4 * 4 * 4]); }

        /// <summary>299r5: PNG RGBA w x h z pikseli (filtr 0, zlib z jednym blokiem bez kompresji - male obrazki).</summary>
        private static byte[] Png(int w, int h, byte[] rgba)
        {
            var raw = new byte[h * (1 + w * 4)];
            for (int y = 0; y < h; y++) Array.Copy(rgba, y * w * 4, raw, y * (1 + w * 4) + 1, w * 4);
            var z = new List<byte>();
            z.Add(0x78); z.Add(0x01);
            z.Add(0x01); z.Add((byte)(raw.Length & 0xFF)); z.Add((byte)(raw.Length >> 8)); z.Add((byte)(~raw.Length & 0xFF)); z.Add((byte)((~raw.Length >> 8) & 0xFF));
            z.AddRange(raw);
            uint a = 1, bb = 0;
            foreach (byte x in raw) { a = (a + x) % 65521; bb = (bb + a) % 65521; }
            uint ad = (bb << 16) | a;
            z.Add((byte)(ad >> 24)); z.Add((byte)(ad >> 16)); z.Add((byte)(ad >> 8)); z.Add((byte)ad);
            var o = new List<byte> { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
            var ihdr = new byte[] { 0, 0, 0, (byte)w, 0, 0, 0, (byte)h, 8, 6, 0, 0, 0 };
            Chunk(o, "IHDR", ihdr);
            Chunk(o, "IDAT", z.ToArray());
            Chunk(o, "IEND", new byte[0]);
            return o.ToArray();
        }

        private static void Chunk(List<byte> o, string type, byte[] d)
        {
            o.Add((byte)(d.Length >> 24)); o.Add((byte)(d.Length >> 16)); o.Add((byte)(d.Length >> 8)); o.Add((byte)d.Length);
            var td = new byte[4 + d.Length];
            for (int i = 0; i < 4; i++) td[i] = (byte)type[i];
            Array.Copy(d, 0, td, 4, d.Length);
            o.AddRange(td);
            uint crc = 0xFFFFFFFFu;
            foreach (byte x in td)
            {
                crc ^= x;
                for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
            crc ^= 0xFFFFFFFFu;
            o.Add((byte)(crc >> 24)); o.Add((byte)(crc >> 16)); o.Add((byte)(crc >> 8)); o.Add((byte)crc);
        }
    }
}
