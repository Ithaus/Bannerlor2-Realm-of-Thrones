using System;
using TaleWorlds.Core;
using TaleWorlds.Library;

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

        public ParchHintVM(Type invokedType, object[] invokedArgs) : base(invokedType, invokedArgs)
        {
            try { Text = invokedArgs != null && invokedArgs.Length > 0 ? (invokedArgs[0] as string ?? "") : ""; } catch { }
            IsActive = true;
        }

        [DataSourceProperty]
        public string Text
        {
            get { return _text; }
            set { if (value != _text) { _text = value ?? ""; OnPropertyChangedWithValue(_text, "Text"); } }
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

        /// <summary>Koniec najechania - gasi kazdy dymek (jak dotad).</summary>
        internal static void Hide() { try { MBInformationManager.HideInformations(); } catch { } }
    }
}
