using System;
using System.Collections.Generic;
using System.Threading;
using System.Xml;
using Bannerlord.UIExtenderEx;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using Bannerlord.UIExtenderEx.ViewModels;
using TaleWorlds.CampaignSystem.ViewModelCollection.Map.MapBar;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 619e: jedyne typy przyciskow paska zalezne od Bannerlord.UIExtenderEx (rejestracja przez metode NoInlining w SubModuleMain - brak zestawu UIExtenderEx = linia
    /// w logu, reszta modulu bez zmian). Osobny UIExtender "Armoury.Launch619" - niezalezny od przyciskow biegu (MapSpeedUi, u Jeffa nierejestrowane przez Better Time)
    /// i od MarchHudUi. Rejestracja TYLKO, gdy klucz MapBarButtons619 TAK przy starcie gry (plik MCM ma pierwszenstwo, jak MapSpeedUi.ButtonsAtStart) - przy NIE
    /// prefab MapBar i MapBarVM sa dokladnie jak przed 619.
    /// MIEJSCE: wstawka jako SIOSTRA (przed) lewego paska nawigacji ListPanel Id="MapBar" - nie w srodkowym panelu: Better Time zmienia MapCurrentTimeVisualWidget,
    /// AIInfluence dokleja wlasny przycisk do listy NavigationItems lewego paska (z VM, nie z prefabu), BannerKings dopisuje pozycje prawego paska (MapInfoVM).
    /// Pas 430 x 28 wysrodkowany jak panel zegara, tuz nad nim (MarginBottom 59) - jak pas przyciskow biegu, ale przyciski po LEWEJ (x 36..168; bieg stoi po prawej
    /// x 278..386, kolo pory dnia x 176..254). Pas bez zdarzen (klik obok przyciskow idzie do mapy).
    /// </summary>
    internal static class MapBarLaunchUi619
    {
        private static bool _done;

        internal static void Register()
        {
            if (_done) return;
            _done = true;
            string src;
            if (!ButtonsAtStart(out src))
            {
                MapBarLaunch619.UiState = "NIE rejestrowane - Map Bar Buttons wylaczone przy starcie gry (" + src + "); pasek mapy jak przed 619, wlaczenie w MCM - po ponownym uruchomieniu gry";
                Log.Info(MapBarLaunch619.P + "UIExtenderEx - " + MapBarLaunch619.UiState + ".");
                return;
            }
            var ext = UIExtender.Create("Armoury.Launch619");
            ext.Register(new[] { typeof(MapBarLaunchExtension619), typeof(MapBarLaunchMixin619) });
            ext.Enable();
            MapBarLaunch619.UiState = "wstawka MapBar (przed ListPanel Id=MapBar) i mixin MapBarVM zarejestrowane (" + src + ")";
            Log.Info(MapBarLaunch619.P + "UIExtenderEx - " + MapBarLaunch619.UiState + ".");
        }

        /// <summary>Klucz przy starcie gry: plik MCM (wpis "MapBarButtons619"), bez wpisu albo pliku - Settings.Current (domyslnie TAK). Tylko odczyt. Nie rzuca.</summary>
        private static bool ButtonsAtStart(out string src)
        {
            // 622h: pas rejestrowany takze, gdy wlaczona tylko ksiega rodu albo floty (Army/Camp dalej pod MapBarButtons619 - IsShown)
            bool on = Settings.Current == null || Settings.Current.MapBarButtons619 || Settings.Current.ClanLedger622 || Settings.Current.FleetLedger622;
            src = "ustawienia modulu / domyslne: " + (on ? "TAK" : "NIE");
            try
            {
                string doc = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (string.IsNullOrEmpty(doc)) return on;
                string f = System.IO.Path.Combine(doc, "Mount and Blade II Bannerlord", "Configs", "ModSettings", "Global", "Armoury", "Armoury.json");
                if (!System.IO.File.Exists(f)) return on;
                string txt = System.IO.File.ReadAllText(f);
                bool any = false, all = true, onAny = false;
                foreach (var key in new[] { "MapBarButtons619", "ClanLedger622", "FleetLedger622" })
                {
                    var m = System.Text.RegularExpressions.Regex.Match(txt, "\"" + key + "\"\\s*:\\s*(true|false)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (!m.Success) { all = false; continue; }
                    any = true;
                    if (string.Equals(m.Groups[1].Value, "true", StringComparison.OrdinalIgnoreCase)) onAny = true;
                }
                if (!any) { src = "plik MCM bez wpisu, " + src; return on; }
                if (all || onAny) on = onAny;   // 622h: stary plik bez wpisu nowych kluczy (domyslnie TAK) i 619 NIE - pas zostaje dla Ledger/Fleet
                src = "plik MCM: " + (on ? "TAK" : "NIE") + " (Map Bar Buttons / Clan Ledger / Fleet Ledger)";
            }
            catch (Exception e) { src = "plik MCM nieczytelny (" + e.GetType().Name + "), " + src; }
            return on;
        }
    }

    /// <summary>619e: pas z dwoma przyciskami na pergaminie (ramka atramentem jak przyciski karty 5, kreska pod napisem przy najechaniu, wylaczony - jasniejszy
    /// atrament i powod w podpowiedzi). Getter Nodes UIExtenderEx wola dopiero po trafieniu xpath - licznik MapBarLaunch619.Applied dowodzi nalozenia.</summary>
    [PrefabExtension("MapBar", "descendant::ListPanel[@Id='MapBar']")]
    internal sealed class MapBarLaunchExtension619 : PrefabExtensionInsertPatch
    {
        private readonly List<XmlNode> _nodes;
        public override InsertType Type => InsertType.Prepend;

        [PrefabExtensionXmlNodes]
        public IEnumerable<XmlNode> Nodes
        {
            get
            {
                Interlocked.Increment(ref MapBarLaunch619.Applied);
                return _nodes;
            }
        }

        private const string Ink = "#4A2E18";

        private static string Line(string pos, string color)
        {
            return "<Widget DoNotAcceptEvents=\"true\" Sprite=\"BlankWhiteSquare_9\" Color=\"" + color + "\" " + pos + " />";
        }

        private static string Button(string name)
        {
            string on = name + "On", off = name + "Off";
            const string text = "WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"StretchToParent\" Brush=\"Kingdom.Voter.TupleName.Text\" Brush.FontSize=\"18\" "
                              + "Brush.TextHorizontalAlignment=\"Center\" Brush.TextVerticalAlignment=\"Center\" DoNotAcceptEvents=\"true\" ";
            return "<ButtonWidget WidthSizePolicy=\"Fixed\" HeightSizePolicy=\"Fixed\" SuggestedWidth=\"64\" SuggestedHeight=\"26\" MarginRight=\"4\" DoNotPassEventsToChildren=\"true\" "
                 + "Command.Click=\"Execute" + name + "\" Command.HoverBegin=\"Execute" + name + "HoverBegin\" Command.HoverEnd=\"Execute" + name + "HoverEnd\"><Children>"
                 // pergamin
                 + "<Widget DoNotAcceptEvents=\"true\" WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"StretchToParent\" Sprite=\"BlankWhiteSquare_9\" Color=\"#E6D5ADF2\" />"
                 // czynny: ramka 2 px atramentem, napis ciemnym atramentem
                 + "<Widget DoNotAcceptEvents=\"true\" WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"StretchToParent\" IsVisible=\"@" + on + "\"><Children>"
                 + Line("WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"Fixed\" SuggestedHeight=\"2\" VerticalAlignment=\"Top\"", Ink + "E0")
                 + Line("WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"Fixed\" SuggestedHeight=\"2\" VerticalAlignment=\"Bottom\"", Ink + "E0")
                 + Line("WidthSizePolicy=\"Fixed\" SuggestedWidth=\"2\" HeightSizePolicy=\"StretchToParent\" HorizontalAlignment=\"Left\"", Ink + "E0")
                 + Line("WidthSizePolicy=\"Fixed\" SuggestedWidth=\"2\" HeightSizePolicy=\"StretchToParent\" HorizontalAlignment=\"Right\"", Ink + "E0")
                 + "<TextWidget " + text + "Brush.FontColor=\"" + Ink + "FF\" Text=\"@" + name + "Text\" />"
                 + "</Children></Widget>"
                 // wylaczony: ramka 1 px, jasniejszy atrament
                 + "<Widget DoNotAcceptEvents=\"true\" WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"StretchToParent\" IsVisible=\"@" + off + "\"><Children>"
                 + Line("WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"Fixed\" SuggestedHeight=\"1\" VerticalAlignment=\"Top\"", Ink + "60")
                 + Line("WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"Fixed\" SuggestedHeight=\"1\" VerticalAlignment=\"Bottom\"", Ink + "60")
                 + Line("WidthSizePolicy=\"Fixed\" SuggestedWidth=\"1\" HeightSizePolicy=\"StretchToParent\" HorizontalAlignment=\"Left\"", Ink + "60")
                 + Line("WidthSizePolicy=\"Fixed\" SuggestedWidth=\"1\" HeightSizePolicy=\"StretchToParent\" HorizontalAlignment=\"Right\"", Ink + "60")
                 + "<TextWidget " + text + "Brush.FontColor=\"#9C8466FF\" Text=\"@" + name + "Text\" />"
                 + "</Children></Widget>"
                 // kreska pod napisem przy najechaniu
                 + "<Widget DoNotAcceptEvents=\"true\" WidthSizePolicy=\"Fixed\" HeightSizePolicy=\"Fixed\" SuggestedWidth=\"40\" SuggestedHeight=\"1\" HorizontalAlignment=\"Center\" "
                 + "VerticalAlignment=\"Bottom\" MarginBottom=\"4\" Sprite=\"BlankWhiteSquare_9\" Color=\"" + Ink + "D0\" IsVisible=\"@" + name + "Hover\" />"
                 + "</Children></ButtonWidget>";
        }

        public MapBarLaunchExtension619()
        {
            var xml =
                // 622m (Jeff): symetrycznie wokol kola pory dnia (srodek pasa 355, kolo ok. 316..394) - Army i Fleet na lewo od slonca (do x 312), Ledger i Camp na prawo (od x 402)
                "<Widget Id=\"ArmLaunch619\" DataSource=\"{ArmLaunch619}\" DoNotAcceptEvents=\"true\" WidthSizePolicy=\"Fixed\" HeightSizePolicy=\"Fixed\" "
              + "SuggestedWidth=\"710\" SuggestedHeight=\"28\" HorizontalAlignment=\"Center\" VerticalAlignment=\"Bottom\" MarginBottom=\"59\"><Children>"
              + "<ListPanel DoNotAcceptEvents=\"true\" WidthSizePolicy=\"CoverChildren\" HeightSizePolicy=\"Fixed\" SuggestedHeight=\"26\" "
              + "HorizontalAlignment=\"Right\" VerticalAlignment=\"Bottom\" MarginRight=\"398\" StackLayout.LayoutMethod=\"HorizontalLeftToRight\"><Children>"
              + "<Widget IsVisible=\"@IsShown\" DoNotAcceptEvents=\"true\" WidthSizePolicy=\"CoverChildren\" HeightSizePolicy=\"CoverChildren\"><Children>" + Button("Army") + "</Children></Widget>"
              + "<Widget IsVisible=\"@FleetShown\" DoNotAcceptEvents=\"true\" WidthSizePolicy=\"CoverChildren\" HeightSizePolicy=\"CoverChildren\"><Children>" + Button("Fleet") + "</Children></Widget>"
              + "</Children></ListPanel>"
              + "<ListPanel DoNotAcceptEvents=\"true\" WidthSizePolicy=\"CoverChildren\" HeightSizePolicy=\"Fixed\" SuggestedHeight=\"26\" "
              + "HorizontalAlignment=\"Left\" VerticalAlignment=\"Bottom\" MarginLeft=\"402\" StackLayout.LayoutMethod=\"HorizontalLeftToRight\"><Children>"
              + "<Widget IsVisible=\"@LedgerShown\" DoNotAcceptEvents=\"true\" WidthSizePolicy=\"CoverChildren\" HeightSizePolicy=\"CoverChildren\"><Children>" + Button("Ledger") + "</Children></Widget>"
              + "<Widget IsVisible=\"@IsShown\" DoNotAcceptEvents=\"true\" WidthSizePolicy=\"CoverChildren\" HeightSizePolicy=\"CoverChildren\"><Children>" + Button("Camp") + "</Children></Widget>"
              + "</Children></ListPanel>"
              + "</Children></Widget>";
            var doc = new XmlDocument();
            doc.LoadXml(xml);
            _nodes = new List<XmlNode> { doc };
        }
    }

    /// <summary>619e: mixin MapBarVM - jedna wlasciwosc ArmLaunch619 (VM przyciskow). Pasywny (bez metody odswiezania co klatke); konstruktor w try - biegnie
    /// wewnatrz konstruktora VM paska, wyjatek wywrocilby pasek mapy. Stan przyciskow wpisuje MapBarLaunch619.AppTick co 0,25 s.</summary>
    [ViewModelMixin]
    internal sealed class MapBarLaunchMixin619 : BaseViewModelMixin<MapBarVM>
    {
        private readonly ArmLaunch619VM _vm = new ArmLaunch619VM();

        public MapBarLaunchMixin619(MapBarVM vm) : base(vm)
        {
            try { MapBarLaunch619.Attach(vm, _vm); } catch (Exception e) { MapBarLaunch619.Stumble("Mixin", e); }
        }

        [DataSourceProperty]
        public ArmLaunch619VM ArmLaunch619 => _vm;

        public override void OnFinalize()
        {
            base.OnFinalize();
            try { MapBarLaunch619.Detach(_vm); _vm.OnFinalize(); } catch (Exception e) { MapBarLaunch619.Stumble("Mixin.OnFinalize", e); }
        }
    }
}
