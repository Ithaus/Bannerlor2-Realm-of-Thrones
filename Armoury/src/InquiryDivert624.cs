using System;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Armoury
{
    /// <summary>
    /// 624m-d - OKNA CUDZYCH MODOW Z NASZYCH MENU OSAD NA KARCIE (projekt ekrany624/projekt-menu-osad.md rozdz. 3, wiersz "Zwykle okna gry z cudzych modow").
    /// Zwykle okna gry (InquiryData, MultiSelectionInquiryData), ktore BEE, BK i inne mody otwieraja w skutku opcji z naszych podmenu Affairs, ida na karte
    /// Card5Ask (pergamin 622a/623) - TYLKO w zakresie InquiryDivert624.Scope (umowa w Settle624.Contract.cs: B owija skutki opcji, Card5Ask owija akcje
    /// przyciskow przechwyconego okna - lancuch wyborow zostaje na karcie). Poza zakresem okna gry bez zmian (mapa, rozmowy, wydarzenia, nasze zapasy).
    /// TECHNIKA: prefiksy na odbiorcy zdarzen okienek gry - GauntletQueryManager.CreateQuery / CreateMultiSelectionQuery (prywatne, wolane przez zdarzenie
    /// InformationManager.OnShowInquiry / MBInformationManager.OnShowMultiSelectionInquiry, wiec nigdy nie wstawiane w wywolujacego). Celowo NIE na malych
    /// metodach statycznych InformationManager.ShowInquiry / ShowMultiSelectionInquiry (wstawianie JIT w cudze DLL i zawieszenie GC na malej metodzie z
    /// detourem - pamiec 19.10). Okno tekstu (TextInquiry) - bez zmian.
    /// ZAPAS = DOKLADNIE STARE OKNO: klucz ForeignInquiryCard624 NIE (czytany przy wczytaniu zapisu) albo Card5Popups622 NIE, brak typu/metody gry, lista
    /// z wyszukiwaniem dluzsza niz 20 wierszy (karta nie ma pola szukania), wyjatek - prefiks przepuszcza okno gry. Kazdy zapas Card5Ask (autotest, okno
    /// z czasem, karta zamknieta bez wyboru, blad karty) otwiera to samo okno gry przez InformationManager - Card5Ask.InVanilla, prefiks je przepuszcza.
    /// Latki wpinane raz na proces, leniwie - przy pierwszym takcie kart w kampanii z kluczem TAK (Card5Ask.AppTick -> Tick); klucz NIE od startu = zero latek.
    /// Linie "Okna innych modow na karcie (624m-d): ..." - wpiecie, zmiana klucza przy wczytaniu, pierwsze 20 przekierowan i zapasow, potem co 50.
    /// </summary>
    internal static partial class InquiryDivert624
    {
        internal const string P = "Okna innych modow na karcie (624m-d): ";
        private const int SearchListMax = 20;

        private static bool _patchTried, _patched;
        private static bool _sessionOn;
        private static object _session;
        private static int _diverted, _passed;

        // ------------------------------------------------------------ pomoc dla B (SettleMenus624)

        /// <summary>Skutek opcji menu owiniety zakresem: okna cudzego modu otwarte w nim ida na karte. null - null.</summary>
        internal static GameMenuOption.OnConsequenceDelegate Wrap(GameMenuOption.OnConsequenceDelegate inner, string where)
        {
            if (inner == null) return null;
            return delegate (MenuCallbackArgs args) { using (Scope(where)) inner(args); };
        }

        // ------------------------------------------------------------ wejscie dla RC i GT (nasze zrodla, refleksja - Homes.cs, HostMenu.cs)

        /// <summary>Recenzja 624m-d: RC (dom) i GT (turniej) woluja to zamiast Card5Ask wprost, zeby klucz ForeignInquiryCard624 NIE dawal uklad 623
        /// (okno gry). Klucz jak przy wczytaniu zapisu (Tick); przed pierwszym taktem - biezaca wartosc ustawien. TAK - karta Card5Ask (dalej klucz 622).</summary>
        public static void ShowInquiry624(InquiryData data, bool pauseGameActiveState, bool prioritize)
        {
            if (CardOn) Card5Ask.ShowInquiry(data, pauseGameActiveState, prioritize);
            else InformationManager.ShowInquiry(data, pauseGameActiveState, prioritize);
        }

        /// <summary>Jak ShowInquiry624, dla listy wyboru (GT "Proclaim a Tourney").</summary>
        public static void ShowMultiSelectionInquiry624(MultiSelectionInquiryData data, bool pauseGameActiveState, bool prioritize)
        {
            if (CardOn) Card5Ask.ShowMultiSelectionInquiry(data, pauseGameActiveState, prioritize);
            else MBInformationManager.ShowMultiSelectionInquiry(data, pauseGameActiveState, prioritize);
        }

        private static bool CardOn
        {
            get
            {
                var c = Campaign.Current;
                return c != null && ReferenceEquals(c, _session) ? _sessionOn : Settle624.ForeignInquiryCard;
            }
        }

        // ------------------------------------------------------------ takt (Card5Ask.AppTick, co klatke)

        /// <summary>Klucz czytany raz na wczytany zapis (nowy Campaign.Current); przy pierwszym TAK - wpiecie latek (raz na proces).</summary>
        internal static void Tick()
        {
            var c = Campaign.Current;
            if (ReferenceEquals(c, _session)) return;
            _session = c;
            if (c == null) { _sessionOn = false; return; }
            _sessionOn = Settle624.ForeignInquiryCard;
            if (_sessionOn) EnsurePatched();
            Log.Info(P + "klucz ForeignInquiryCard624 " + (_sessionOn ? "TAK" : "NIE") + " dla tego zapisu" + (_sessionOn && !_patched ? " - latki niewpiete, okna gry jak dotad." : "."));
        }

        private static void EnsurePatched()
        {
            if (_patchTried) return;
            _patchTried = true;
            try
            {
                var t = AccessTools.TypeByName("TaleWorlds.MountAndBlade.GauntletUI.GauntletQueryManager");
                if (t == null) { Log.Info(P + "brak GauntletQueryManager - okna gry jak dotad."); return; }
                var one = AccessTools.DeclaredMethod(t, "CreateQuery", new[] { typeof(InquiryData), typeof(bool), typeof(bool) });
                var many = AccessTools.DeclaredMethod(t, "CreateMultiSelectionQuery", new[] { typeof(MultiSelectionInquiryData), typeof(bool), typeof(bool) });
                if (one == null || many == null)
                {
                    Log.Info(P + "brak GauntletQueryManager." + (one == null ? "CreateQuery" : "CreateMultiSelectionQuery") + "(dane, bool, bool) - okna gry jak dotad.");
                    return;
                }
                var h = new Harmony("com.jeff.armoury.inquiry624");
                h.Patch(one, prefix: new HarmonyMethod(typeof(InquiryDivert624), nameof(PreOne)));
                h.Patch(many, prefix: new HarmonyMethod(typeof(InquiryDivert624), nameof(PreMany)));
                _patched = true;
                Log.Info(P + "wpiete prefiksy GauntletQueryManager.CreateQuery i CreateMultiSelectionQuery (dzialaja tylko w zakresie Scope z menu osad).");
            }
            catch (Exception e) { _patched = false; Log.Error("InquiryDivert624.EnsurePatched", e); }
        }

        // ------------------------------------------------------------ prefiksy (true = okno gry jak dotad)

        private static bool Want()
        {
            return _sessionOn && _depth > 0 && !Card5Ask.InVanilla && Card5Ask.On && Campaign.Current != null;
        }

        private static bool PreOne(InquiryData __0, bool __1, bool __2)
        {
            try
            {
                if (__0 == null || !Want()) return true;
                Card5Ask.Divert(__0, null, __1, __2, _where);
                Said(true, "\"" + __0.TitleText + "\" (tak/nie) z " + _where);
                return false;
            }
            catch (Exception e) { Log.Error("InquiryDivert624.PreOne", e); return true; }
        }

        private static bool PreMany(MultiSelectionInquiryData __0, bool __1, bool __2)
        {
            try
            {
                if (__0 == null || !Want()) return true;
                int n = __0.InquiryElements != null ? __0.InquiryElements.Count : 0;
                if (__0.IsSeachAvailable && n > SearchListMax)
                {
                    Said(false, "\"" + __0.TitleText + "\" - lista z wyszukiwaniem (" + n + " wierszy), karta bez pola szukania - okno gry");
                    return true;
                }
                Card5Ask.Divert(null, __0, __1, __2, _where);
                Said(true, "\"" + __0.TitleText + "\" (lista " + n + ", wybor " + __0.MinSelectableOptionCount + "-" + __0.MaxSelectableOptionCount + ") z " + _where);
                return false;
            }
            catch (Exception e) { Log.Error("InquiryDivert624.PreMany", e); return true; }
        }

        private static void Said(bool diverted, string what)
        {
            int n = diverted ? ++_diverted : ++_passed;
            if (n <= 20 || n % 50 == 0) Log.Info(P + (diverted ? "na karte: " : "bez karty: ") + what + " (razem " + n + ").");
        }
    }
}
