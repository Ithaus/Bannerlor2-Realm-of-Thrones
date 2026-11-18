using System;
using System.Collections.Generic;
using System.Threading;
using System.Xml;
using Bannerlord.UIExtenderEx;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;
using Bannerlord.UIExtenderEx.ViewModels;
using TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu.Overlay;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 622g: jedyne typy zbiorki armii zalezne od Bannerlord.UIExtenderEx (rejestracja przez metode NoInlining w SubModuleMain - brak UIExtenderEx = linia w logu,
    /// reszta modulu bez zmian). Osobny UIExtender "Armoury.Muster622". Rejestracja TYLKO, gdy klucz ArmyMuster622 TAK przy starcie gry (plik MCM ma pierwszenstwo,
    /// jak MapBarLaunchUi619) - przy NIE prefab ArmyOverlay i ArmyMenuOverlayVM sa dokladnie jak w grze. Wylaczenie w trakcie gry chowa przycisk (Bridge co 0,5 s).
    /// MIEJSCE: maly przycisk "Details" 74 x 26 jako SIOSTRA przycisku rozwijania (ExtendButtonWidget) w OverlayWidget nakladki armii, przy prawej krawedzi
    /// i NAD gornym brzegiem tekstury (PositionYOffset -30) - jak zakladka: nie wchodzi w rzad przyciskow gry (zarzadzanie armia, spojnosc, jedzenie, ludzie),
    /// ktorego szerokosc zalezy od liczb; przesuwa sie z nakladka (zwiniecie/rozwiniecie). Ekranu zarzadzania armia gry nie ruszamy (NavalDLC ma wlasne pliki).
    /// </summary>
    internal static class ArmyMusterUi622
    {
        private static bool _done;

        internal static void Register()
        {
            if (_done) return;
            _done = true;
            string src;
            if (!KeyAtStart(out src))
            {
                ArmyMusterUi622Bridge.State = "NIE rejestrowane - Army Muster Card wylaczone przy starcie gry (" + src + "); nakladka armii jak w grze, wlaczenie w MCM - po ponownym uruchomieniu gry";
                Log.Info(ArmyMuster622.P + "UIExtenderEx - " + ArmyMusterUi622Bridge.State + ".");
                return;
            }
            var ext = UIExtender.Create("Armoury.Muster622");
            ext.Register(new[] { typeof(ArmyMusterExtension622), typeof(ArmyMusterMixin622) });
            ext.Enable();
            ArmyMusterUi622Bridge.State = "wstawka ArmyOverlay (siostra ExtendButtonWidget) i mixin ArmyMenuOverlayVM zarejestrowane (" + src + ")";
            Log.Info(ArmyMuster622.P + "UIExtenderEx - " + ArmyMusterUi622Bridge.State + ".");
        }

        private static bool KeyAtStart(out string src)
        {
            bool on = Settings.Current == null || Settings.Current.ArmyMuster622;
            src = "ustawienia modulu / domyslne: " + (on ? "TAK" : "NIE");
            try
            {
                string doc = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (string.IsNullOrEmpty(doc)) return on;
                string f = System.IO.Path.Combine(doc, "Mount and Blade II Bannerlord", "Configs", "ModSettings", "Global", "Armoury", "Armoury.json");
                if (!System.IO.File.Exists(f)) return on;
                var m = System.Text.RegularExpressions.Regex.Match(System.IO.File.ReadAllText(f), "\"ArmyMuster622\"\\s*:\\s*(true|false)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (!m.Success) { src = "plik MCM bez wpisu, " + src; return on; }
                on = string.Equals(m.Groups[1].Value, "true", StringComparison.OrdinalIgnoreCase);
                src = "plik MCM: " + (on ? "TAK" : "NIE");
            }
            catch (Exception e) { src = "plik MCM nieczytelny (" + e.GetType().Name + "), " + src; }
            return on;
        }
    }

    /// <summary>622g: przycisk "Details" nad nakladka armii (pergamin, ramka atramentem, kreska przy najechaniu; wylaczony - jasniejszy atrament i powod w podpowiedzi).</summary>
    [PrefabExtension("ArmyOverlay", "descendant::ButtonWidget[@Id='ExtendButtonWidget']")]
    internal sealed class ArmyMusterExtension622 : PrefabExtensionInsertPatch
    {
        private readonly List<XmlNode> _nodes;
        public override InsertType Type => InsertType.Append;

        [PrefabExtensionXmlNodes]
        public IEnumerable<XmlNode> Nodes
        {
            get
            {
                Interlocked.Increment(ref ArmyMusterUi622Bridge.Applied);
                return _nodes;
            }
        }

        private const string Ink = "#4A2E18";

        private static string Line(string pos, string color)
        {
            return "<Widget DoNotAcceptEvents=\"true\" Sprite=\"BlankWhiteSquare_9\" Color=\"" + color + "\" " + pos + " />";
        }

        public ArmyMusterExtension622()
        {
            const string text = "WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"StretchToParent\" Brush=\"Kingdom.Voter.TupleName.Text\" Brush.FontSize=\"18\" "
                              + "Brush.TextHorizontalAlignment=\"Center\" Brush.TextVerticalAlignment=\"Center\" DoNotAcceptEvents=\"true\" ";
            var xml =
                "<Widget Id=\"ArmMuster622\" DataSource=\"{ArmMuster622}\" WidthSizePolicy=\"Fixed\" HeightSizePolicy=\"Fixed\" SuggestedWidth=\"74\" SuggestedHeight=\"26\" "
              + "HorizontalAlignment=\"Right\" VerticalAlignment=\"Top\" MarginRight=\"14\" PositionYOffset=\"-30\" IsVisible=\"@IsShown\"><Children>"
              + "<ButtonWidget WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"StretchToParent\" DoNotPassEventsToChildren=\"true\" "
              + "Command.Click=\"ExecuteDetails\" Command.HoverBegin=\"ExecuteDetailsHoverBegin\" Command.HoverEnd=\"ExecuteDetailsHoverEnd\"><Children>"
              + "<Widget DoNotAcceptEvents=\"true\" WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"StretchToParent\" Sprite=\"BlankWhiteSquare_9\" Color=\"#E6D5ADF2\" />"
              + "<Widget DoNotAcceptEvents=\"true\" WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"StretchToParent\" IsVisible=\"@DetailsOn\"><Children>"
              + Line("WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"Fixed\" SuggestedHeight=\"2\" VerticalAlignment=\"Top\"", Ink + "E0")
              + Line("WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"Fixed\" SuggestedHeight=\"2\" VerticalAlignment=\"Bottom\"", Ink + "E0")
              + Line("WidthSizePolicy=\"Fixed\" SuggestedWidth=\"2\" HeightSizePolicy=\"StretchToParent\" HorizontalAlignment=\"Left\"", Ink + "E0")
              + Line("WidthSizePolicy=\"Fixed\" SuggestedWidth=\"2\" HeightSizePolicy=\"StretchToParent\" HorizontalAlignment=\"Right\"", Ink + "E0")
              + "<TextWidget " + text + "Brush.FontColor=\"" + Ink + "FF\" Text=\"@DetailsText\" />"
              + "</Children></Widget>"
              + "<Widget DoNotAcceptEvents=\"true\" WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"StretchToParent\" IsVisible=\"@DetailsOff\"><Children>"
              + Line("WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"Fixed\" SuggestedHeight=\"1\" VerticalAlignment=\"Top\"", Ink + "60")
              + Line("WidthSizePolicy=\"StretchToParent\" HeightSizePolicy=\"Fixed\" SuggestedHeight=\"1\" VerticalAlignment=\"Bottom\"", Ink + "60")
              + Line("WidthSizePolicy=\"Fixed\" SuggestedWidth=\"1\" HeightSizePolicy=\"StretchToParent\" HorizontalAlignment=\"Left\"", Ink + "60")
              + Line("WidthSizePolicy=\"Fixed\" SuggestedWidth=\"1\" HeightSizePolicy=\"StretchToParent\" HorizontalAlignment=\"Right\"", Ink + "60")
              + "<TextWidget " + text + "Brush.FontColor=\"#9C8466FF\" Text=\"@DetailsText\" />"
              + "</Children></Widget>"
              + "<Widget DoNotAcceptEvents=\"true\" WidthSizePolicy=\"Fixed\" HeightSizePolicy=\"Fixed\" SuggestedWidth=\"44\" SuggestedHeight=\"1\" HorizontalAlignment=\"Center\" "
              + "VerticalAlignment=\"Bottom\" MarginBottom=\"4\" Sprite=\"BlankWhiteSquare_9\" Color=\"" + Ink + "D0\" IsVisible=\"@DetailsHover\" />"
              + "</Children></ButtonWidget>"
              + "</Children></Widget>";
            var doc = new XmlDocument();
            doc.LoadXml(xml);
            _nodes = new List<XmlNode> { doc };
        }
    }

    /// <summary>622g: mixin ArmyMenuOverlayVM - jedna wlasciwosc ArmMuster622 (VM przycisku). Pasywny (bez metody odswiezania co klatke); konstruktor w try -
    /// biegnie wewnatrz konstruktora VM nakladki, wyjatek wywrocilby nakladke.</summary>
    [ViewModelMixin]
    internal sealed class ArmyMusterMixin622 : BaseViewModelMixin<ArmyMenuOverlayVM>
    {
        private readonly ArmMuster622VM _vm = new ArmMuster622VM();

        public ArmyMusterMixin622(ArmyMenuOverlayVM vm) : base(vm)
        {
            try { ArmyMusterUi622Bridge.Attach(_vm); } catch (Exception e) { Log.Error("ArmyMusterMixin622", e); }
        }

        [DataSourceProperty]
        public ArmMuster622VM ArmMuster622 => _vm;

        public override void OnFinalize()
        {
            base.OnFinalize();
            try { ArmyMusterUi622Bridge.Detach(_vm); _vm.OnFinalize(); } catch (Exception e) { Log.Error("ArmyMusterMixin622.OnFinalize", e); }
        }
    }
}
