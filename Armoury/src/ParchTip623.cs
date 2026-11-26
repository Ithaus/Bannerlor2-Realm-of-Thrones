using System;
using System.IO;
using TaleWorlds.Core;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using EngineTex = TaleWorlds.Engine.Texture;
using UiTex = TaleWorlds.TwoDimension.Texture;

namespace Armoury
{
    /// <summary>623e: klucz typu dymka pergaminowego w rejestrze dymkow gry (InformationManager.RegisterTooltip) - sam znacznik, tekst idzie w args[0].</summary>
    public sealed class ParchHint623
    {
    }

    /// <summary>623e: VM dymka pergaminowego - jak HintVM gry (Text z args[0], IsActive od razu). Konstruktor (Type, object[]) publiczny - wola go
    /// Activator.CreateInstance w GauntletInformationView.OnShowTooltip.</summary>
    public sealed class ParchHintVM : TooltipBaseVM
    {
        private string _text = "";
        private string _paper = "";

        public ParchHintVM(Type invokedType, object[] invokedArgs) : base(invokedType, invokedArgs)
        {
            try { Text = invokedArgs != null && invokedArgs.Length > 0 ? (invokedArgs[0] as string ?? "") : ""; } catch { }
            string paper = "";
            try { paper = ParchTip623.Paper(); } catch { }
            PaperSprite = paper.Length > 0 ? paper : "BlankWhiteSquare_9";
            PaperTint = paper.Length > 0 ? new Color(1f, 1f, 1f, 1f) : Color.FromUint(0xFFEFE3C2u);
            // Recenzja 624z: dymek obok kursora (FixedMouse, 30 w prawo i w dol) tylko nad pasem mapy - przy dolnym brzegu ekranu (przyciski Army/Fleet/Ledger/Camp,
            // Details zbiorki) FixedMouse dosuwa dymek na kursor i wskazany przycisk; tam polozenie gry (FixedMouseMirrored - dymek nad przyciskiem).
            bool beside = true;
            try { beside = TaleWorlds.InputSystem.Input.MousePositionRanged.y < BarZone624; } catch { }
            BesideCursor = beside;
            IsActive = true;
        }

        /// <summary>Recenzja 624z: dolny pas ekranu (czesc wysokosci od gory), w ktorym dymek zostaje lustrzany jak w grze - pasek mapy od ok. 990/1080.</summary>
        internal const float BarZone624 = 0.9f;

        private bool _beside = true;

        /// <summary>Recenzja 624z: widoczny TooltipWidget FixedMouse (true) albo FixedMouseMirrored (Mirrored) w ArmParchHint623.xml.</summary>
        [DataSourceProperty]
        public bool BesideCursor
        {
            get { return _beside; }
            set { if (value != _beside) { _beside = value; OnPropertyChangedWithValue(value, "BesideCursor"); OnPropertyChangedWithValue(!value, "Mirrored"); } }
        }

        [DataSourceProperty]
        public bool Mirrored { get { return !_beside; } }

        [DataSourceProperty]
        public string Text
        {
            get { return _text; }
            set { if (value != _text) { _text = value ?? ""; OnPropertyChangedWithValue(_text, "Text"); } }
        }

        /// <summary>623k: sprite papieru (Images/Card5/card5_tip_paper.png, kolor bialy) albo BlankWhiteSquare_9 w kolorze #EFE3C2 (gladki pergamin jak 623e).</summary>
        [DataSourceProperty]
        public string PaperSprite
        {
            get { return _paper; }
            set { if (value != _paper) { _paper = value ?? ""; OnPropertyChangedWithValue(_paper, "PaperSprite"); } }
        }

        private Color _tint = new Color(1f, 1f, 1f, 1f);

        [DataSourceProperty]
        public Color PaperTint
        {
            get { return _tint; }
            set { if (!value.Equals(_tint)) { _tint = value; OnPropertyChangedWithValue(_tint, "PaperTint"); } }
        }

        protected override void OnFinalizeInternal() { IsActive = false; }
    }

    /// <summary>
    /// 623e - DYMEK NA PERGAMINIE dla kart stylu 5 (wiersze, sekcje, przyciski, wiersze decyzji Card5Ask, opcje i fakty karty menu ArmCampCard5) i przyciskow
    /// paska mapy (Army/Fleet/Ledger/Camp MapBarLaunch619, Details zbiorki armii). Zamiast czarnego dymka gry (MBInformationManager.ShowHint = HintTooltip)
    /// wlasny typ dymka w rejestrze gry: RegisterTooltip&lt;ParchHint623, ParchHintVM&gt;(.., "ArmParchHint623") raz na proces, prefab GUI/Prefabs/ArmParchHint623.xml
    /// (TooltipWidget gry: polozenie przy myszce jak dymek gry, lustrzane przy brzegu - nigdy poza ekranem, wejscie z zanikaniem; pergamin, ramka atramentem,
    /// pismo kart Kingdom.Voter.TupleName.Text, szerokosc do 420). Gaszenie bez zmian: MBInformationManager.HideInformations (HideTooltip gasi kazdy dymek) -
    /// koniec najechania (zjechanie myszy), zamkniecie karty (Card5.Close) albo nowy dymek - jak czarny dymek gry (zmiana ekranu sama go nie gasi).
    /// Klucz MCM ParchmentTooltip623 (od razu, bez restartu); NIE albo brak prefabu / prefab nieznany fabryce widzetow / nieudana rejestracja = czarny dymek
    /// gry dokladnie jak dotad. Bledny XML znanego prefabu nie ma zapasu (ShowTooltip gry nie rzuca).
    /// Bez zmian (dymek gry): bogate dymki przedmiotow (lup z rabunku wsi na karcie menu - ExecuteBeginTooltip przedmiotu gry).
    /// </summary>
    internal static class ParchTip623
    {
        internal const string Movie = "ArmParchHint623";
        private static bool _registered, _tried;
        private static int _stumbles;
        private static string _status = "nie rejestrowany";

        internal static string StatusText { get { return _status; } }
        internal static bool Registered { get { return _registered; } }

        /// <summary>Raz na proces (SubModuleMain.OnBeforeInitialModuleScreenSetAsRoot). Bez pliku prefabu - bez rejestracji (zapas: dymek gry).</summary>
        internal static void Register()
        {
            if (_tried) return;
            _tried = true;
            try
            {
                string prefab = MapVillageTooltip.ModulePath("GUI", "Prefabs", Movie + ".xml");
                if (prefab == null || !System.IO.File.Exists(prefab))
                {
                    _status = "BRAK prefabu GUI/Prefabs\\" + Movie + ".xml - zapas (czarny dymek gry)";
                    Log.Info("Dymek pergaminowy (623e): " + _status + ".");
                    return;
                }
                Action<ParchHintVM, object[]> cb = (vm, args) => { };
                InformationManager.RegisterTooltip<ParchHint623, ParchHintVM>(cb, Movie);
                _registered = true;
                _status = "zarejestrowany";
                Log.Info("Dymek pergaminowy (623e): " + Movie + " zarejestrowany (prefab " + prefab + ").");
            }
            catch (Exception e) { _registered = false; _status = "rejestracja nieudana (" + e.GetType().Name + ") - zapas"; Log.Error("ParchTip623.Register", e); }
        }

        internal static void Unregister()
        {
            try { if (_registered) InformationManager.UnregisterTooltip<ParchHint623>(); } catch { }
            _registered = false;
        }

        /// <summary>Recenzja 623e: ShowTooltip gry nie rzuca (GauntletInformationView sam lapie blad LoadMovie), wiec catch w Show nie jest zapasem.
        /// Przed pierwszym pergaminem (raz, juz po zaladowaniu GUI) sprawdzamy, czy fabryka widzetow zna prefab; nie zna = czarny dymek gry na cala sesje.
        /// Bledny XML znanego prefabu dalej nie ma zapasu (gra zglasza asercje, dymka brak).</summary>
        private static int _known; // 0 nie sprawdzano, 1 znany, -1 nieznany

        private static bool PrefabKnown()
        {
            if (_known != 0) return _known > 0;
            bool ok = false;
            try
            {
                var p = typeof(TaleWorlds.Engine.GauntletUI.UIResourceManager).GetProperty("WidgetFactory", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                var wf = p != null ? p.GetValue(null, null) : null;
                var m = wf != null ? wf.GetType().GetMethod("IsCustomType", new[] { typeof(string) }) : null;
                ok = m != null && (bool)m.Invoke(wf, new object[] { Movie });
            }
            catch { ok = false; }
            _known = ok ? 1 : -1;
            if (!ok) { _status = "prefab " + Movie + " nieznany fabryce widzetow - zapas (czarny dymek gry)"; Log.Info("Dymek pergaminowy (623e): " + _status + "."); }
            return ok;
        }

        internal static bool On
        {
            get { try { var s = Settings.Current; return _registered && s != null && s.ParchmentTooltip623 && PrefabKnown(); } catch { return false; } }
        }

        /// <summary>Podpowiedz przy najechaniu: pergamin (klucz TAK i zarejestrowany) albo czarny dymek gry. Pusty tekst - nic.</summary>
        internal static void Show(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (On)
            {
                try { InformationManager.ShowTooltip(typeof(ParchHint623), text); return; }
                catch (Exception e)
                {
                    _stumbles++;
                    if (_stumbles <= 3) Log.Error("ParchTip623.Show (potkniecie " + _stumbles + ") - dymek gry", e);
                }
            }
            try { MBInformationManager.ShowHint(text); } catch { }
        }

        // ------------------------------------------------------------ 623k: papier dymka (ziarno pergaminu)
        // Wlasny magazyn, NIE StoryPictures.Acquire (tam w pamieci zostaje jeden obrazek - dymek nad otwarta karta zwolnilby jej pergamin). Plik wczytany raz na
        // proces (512x256, ok. 0,5 MB w pamieci karty), tekstura do konca procesu; wpis w SpriteData przy kazdym dymku (SpriteData.Reload wymienia slownik).
        // Brak / zly plik = "" (gladki kolor pod tekstem, jak 623e), linia logu raz. 623s1: plik musi byc PNG RGBA (RGB = blekit, patrz nizej).
        internal const string PaperStem = "card5_tip_paper";
        internal const string PaperName = "arm_tip623_paper";
        // 299: [0] styl 1 (Images/Card5), [1] styl B (Images/Card5/6_leather_iron) - ta sama nazwa sprite'a, w SpriteData papier biezacego stylu
        private static readonly EngineTex[] _paperEngine = new EngineTex[2];
        private static readonly UiTex[] _paperUi = new UiTex[2];
        private static readonly ArmFileSprite[] _paperSprite = new ArmFileSprite[2];
        private static readonly bool[] _paperTried = new bool[2];

        private static int _paperLast = -1;
        private static int _paperSwitchAt;

        /// <summary>299 recenzja: papier drugiego stylu zwolniony 10 s po przelaczeniu stylu (dymki rysowane starym papierem zdaza zniknac);
        /// _paperTried drugiego stylu kasowane - powrot do niego wczyta papier od nowa.</summary>
        private static void PaperDropOther(int k)
        {
            if (k != _paperLast) { _paperLast = k; _paperSwitchAt = Environment.TickCount | 1; return; }
            int o = 1 - k;
            if (_paperSprite[o] == null || _paperSwitchAt == 0 || unchecked(Environment.TickCount - _paperSwitchAt) < 10000) return;
            _paperSwitchAt = 0;
            try { if (_paperUi[o] != null && (object)_paperEngine[o] != null && !_paperEngine[o].IsReleased) _paperUi[o].PlatformTexture.Release(); } catch { }
            _paperSprite[o] = null; _paperUi[o] = null; _paperEngine[o] = null; _paperTried[o] = false;
            Log.Info("Dymek pergaminowy (623k): papier stylu " + (o == 0 ? "1" : "B") + " zwolniony po zmianie stylu (299).");
        }

        internal static string Paper()
        {
            var data = UIResourceManager.SpriteData;
            if (data == null) return "";
            string sub = StylB299.Sub("Card5", PaperStem);
            int k = sub == "Card5" ? 0 : 1;
            PaperDropOther(k);
            if (_paperSprite[k] == null)
            {
                if (_paperTried[k]) return "";
                _paperTried[k] = true;
                string why = null;
                try
                {
                    string file = StoryPictures.FindFile(sub, PaperStem);
                    if (file == null) why = "brak pliku Images/Card5/" + PaperStem + ".png";
                    else
                    {
                        byte[] b = File.ReadAllBytes(file);
                        int w, h;
                        why = StoryPictures.Validate(b, out w, out h);
                        // 623s1: PNG RGB (typ 2) odrzuca Validate (zamiana R/B w silniku, blekit) - wtedy gladki kolor pergaminu zamiast blekitu
                        if (why == null)
                        {
                            var tex = EngineTex.CreateFromMemory(b);
                            if ((object)tex == null || !tex.IsValid) why = "silnik nie odczytal obrazka";
                            else
                            {
                                try { tex.Name = PaperName; } catch { }
                                _paperEngine[k] = tex;
                                _paperUi[k] = new UiTex(new EngineTexture(tex));
                                _paperSprite[k] = new ArmFileSprite(PaperName, _paperUi[k], w, h);
                                Log.Info("Dymek pergaminowy (623k): papier " + Path.GetFileName(file) + " " + w + "x" + h + " wczytany.");
                            }
                        }
                    }
                }
                catch (Exception e) { why = "blad " + e.GetType().Name; }
                if (_paperSprite[k] == null) { Log.Info("Dymek pergaminowy (623k): papier NIE wczytany - " + why + "; dymek na gladkim kolorze."); return ""; }
            }
            TaleWorlds.TwoDimension.Sprite cur;
            if (!data.Sprites.TryGetValue(PaperName, out cur) || !ReferenceEquals(cur, _paperSprite[k])) data.Sprites[PaperName] = _paperSprite[k];
            return PaperName;
        }

        /// <summary>Koniec najechania - gasi kazdy dymek (jak dotad).</summary>
        internal static void Hide() { try { MBInformationManager.HideInformations(); } catch { } }
    }
}
