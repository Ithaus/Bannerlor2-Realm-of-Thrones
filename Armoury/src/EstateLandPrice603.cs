using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace Armoury
{
    /// <summary>
    /// 603 - ZIEMIA W CENIE MAJATKU BK (klucz BkEstateLandPrice; Jeff 16.11 "zrob to: ... ziemia w ogole nie wchodzi do ceny majatku").
    /// [K BK, dekompilacja BannerKings.dll, BKEstatesModel.cs :455-505] CalculateEstatePrice(Estate, bool) = 500 + (dzialka BetterEconomy
    ///   30 000 x Quality x Size, gdy majatek ma BoundEstateId i rekord BE istnieje; inaczej AddLegacyAcrePrice) + TaxAccumulated + LastIncome x DaysInYear.
    ///   AddLegacyAcrePrice(ExplainedNumber result, Settlement, Estate) dodaje cene akra (CalculateAcrePrice: 100 + 0.1 x hearth + dobrobyt miasta / 50)
    ///   x (Farmland + 0.5 x Pastureland + 0.15 x Woodland) - ale result to struct przekazany PRZEZ WARTOSC (ExplainedNumber.cs :7 'public struct', parametr
    ///   bez ref), wiec suma zostaje w kopii. Objasnienie (StatExplainer) jest klasa wspolna dla kopii, wiec w okienku ceny BK widac wiersze Farmlands /
    ///   Pasturelands / Woodlands z kwotami, a cena (ResultNumber) ich nie ma - okno pokazuje skladniki wieksze niz suma.
    ///   Opis BK ceny: "Estate Value is the estate's monetary price, according to its acreage, income and local economy" - akry mialy byc w cenie.
    /// Zmiana: prefiks na AddLegacyAcrePrice zapamietuje (watek) majatek i wies - to znak, ze BK poszedl sciezka akrow (bez dzialki BE); postfiks na
    ///   CalculateEstatePrice dolicza do wyniku dokladnie to, co BK chcial dodac: CalculateAcrePrice(wies) BK (ta sama metoda, z cudzymi latkami) x
    ///   (Farmland + 0.5 x Pastureland + 0.15 x Woodland). Bez nowego wiersza objasnienia - wiersze BK juz tam sa (wspolny StatExplainer), teraz suma sie
    ///   zgadza. Sciezka dzialki BE - bez zmian (BK nie wola AddLegacyAcrePrice, nie podwajamy). Kotwice: kazda z 3 metod BK dokladnie 1 raz w klasie
    ///   deklarujacej, pierwszy parametr AddLegacyAcrePrice to ExplainedNumber NIE przez ref (gdy BK kiedys poprawi na ref - latka sie nie wpina, log BRAK).
    /// Skutki (dekompilacja): cena czytana tylko przez Estate.EstateValue: GetBuy (gracz z okna BK: zakup od wlasciciela = cena, wolny = max(500, 10% ceny)
    ///   - 323a placi to panu wsi), GetReclaim (gracz: zloto >= cena, wplyw = cena / 2000), okna BK, BKGentryBehavior (nowy rod szlachty: 50% ceny - nasze
    ///   E5/A8 1a zeruje te cene). AI BK nie kupuje majatkow (GetBuy tylko z EstateVM gracza). Podatek, dziedziczenie, dochod (187), udzial 307c - nie
    ///   czytaja ceny.
    /// Linie: "Cena majatku BK (603)" przy wpieciu, raz na sesje spis wszystkich majatkow (pierwsza doba: ile sciezka akrow / dzialka BE, srednia przed/po,
    ///   przyklad) i raz na dobe, gdy byly wyceny (okno, zakup). Wyjatek = potkniecie (licznik), cena BK zostaje. Nic do zapisu.
    /// </summary>
    internal static class EstateLandPrice603
    {
        private static bool On { get { var s = Settings.Current; return s != null && s.BkEstateLandPrice; } }

        private static bool _tried, _wired;
        private static string _state = "nie probowano";
        private static MethodInfo _acre;
        private static PropertyInfo _farm, _past, _wood, _owner, _edProp, _estProp;

        [ThreadStatic] private static object _pendEstate;
        [ThreadStatic] private static Settlement _pendSet;
        [ThreadStatic] private static bool _inPrice;

        // spis sesji
        private static bool _sweepDone, _sweeping;
        private static int _swLegacy, _swParcel, _swFree;
        private static double _swBefore, _swAfter, _swParcelSum;
        private static string _swExample = "-";
        private static float _swExampleLand;

        // doba (wyceny poza spisem; majatek liczony raz - ostatnia wycena)
        private sealed class RefEq : IEqualityComparer<object>
        {
            public new bool Equals(object x, object y) { return ReferenceEquals(x, y); }
            public int GetHashCode(object o) { return RuntimeHelpers.GetHashCode(o); }
        }
        private sealed class Seen { public float Before, After; }
        private static readonly Dictionary<object, Seen> _day = new Dictionary<object, Seen>(new RefEq());
        private static int _dCalls, _dParcel, _dFree, _calls, _stumbles, _dStumbles;
        private static string _dExample = "-";
        private static float _dExampleLand;

        /// <summary>Seal31.EnsureHooks (kampania, raz na proces).</summary>
        internal static void EnsureHooks()
        {
            if (_tried) return;
            _tried = true;
            try
            {
                var t = AccessTools.TypeByName("BannerKings.Models.BKModels.BKEstatesModel");
                var esT = AccessTools.TypeByName("BannerKings.Managers.Populations.Estates.Estate");
                var pd = AccessTools.TypeByName("BannerKings.Managers.Populations.PopulationData");
                var edT = AccessTools.TypeByName("BannerKings.Managers.Populations.Estates.EstateData");
                if (t == null || esT == null) { _state = "BRAK (BannerKings nie znaleziony)"; Log.Info("Cena majatku BK (603): latka " + _state + "."); return; }
                MethodInfo price = One(t, "CalculateEstatePrice"), legacy = One(t, "AddLegacyAcrePrice");
                _acre = One(t, "CalculateAcrePrice");
                _farm = AccessTools.DeclaredProperty(esT, "Farmland");
                _past = AccessTools.DeclaredProperty(esT, "Pastureland");
                _wood = AccessTools.DeclaredProperty(esT, "Woodland");
                _owner = AccessTools.DeclaredProperty(esT, "Owner");
                if (pd != null && edT != null) { _edProp = AccessTools.DeclaredProperty(pd, "EstateData"); _estProp = AccessTools.DeclaredProperty(edT, "Estates"); }
                string bad = null;
                if (price == null || price.ReturnType != typeof(ExplainedNumber) || price.GetParameters().Length != 2 || price.GetParameters()[0].ParameterType != esT) bad = "CalculateEstatePrice";
                else if (legacy == null || legacy.GetParameters().Length != 3) bad = "AddLegacyAcrePrice";
                else if (legacy.GetParameters()[0].ParameterType != typeof(ExplainedNumber)) bad = "AddLegacyAcrePrice - wynik przez ref (BK poprawiony?)";
                else if (legacy.GetParameters()[1].ParameterType != typeof(Settlement) || legacy.GetParameters()[2].ParameterType != esT) bad = "AddLegacyAcrePrice (parametry)";
                else if (_acre == null || _acre.ReturnType != typeof(ExplainedNumber) || _acre.GetParameters().Length != 2 || _acre.GetParameters()[0].ParameterType != typeof(Settlement)) bad = "CalculateAcrePrice";
                else if (!IsFloat(_farm) || !IsFloat(_past) || !IsFloat(_wood)) bad = "Farmland/Pastureland/Woodland";
                if (bad != null) { _state = "BRAK (" + bad + ")"; Log.Info("Cena majatku BK (603): latka " + _state + " - BK bez zmian."); return; }
                int before = Seal31.Wired.Count;
                Seal31.Patch("ziemia w cenie majatku BK - znak sciezki akrow (BKEstatesModel.AddLegacyAcrePrice)", legacy, typeof(EstateLandPrice603), nameof(LegacyPrefix), null, null);
                bool a = Seal31.Wired.Count > before;
                before = Seal31.Wired.Count;
                if (a) Seal31.Patch("ziemia w cenie majatku BK (BKEstatesModel.CalculateEstatePrice)", price, typeof(EstateLandPrice603), nameof(PricePrefix), nameof(PricePostfix), null, Priority.First, Priority.First);
                _wired = a && Seal31.Wired.Count > before;
                _state = _wired ? "wpieta" : "BRAK (Harmony nie wpial)";
            }
            catch (Exception e) { _state = "BRAK (" + e.GetType().Name + ")"; Stumble(e); }
            Log.Info("Cena majatku BK (603): latka " + _state + " | klucz Bk Estate Land Price " + (On ? "TAK" : "NIE")
                     + " - sciezka akrow BK (majatek bez dzialki BetterEconomy): do ceny cena akra x (pola + 0.5 x pastwiska + 0.15 x las), jak w AddLegacyAcrePrice; dzialka BE bez zmian.");
        }

        private static MethodInfo One(Type t, string name)
        {
            MethodInfo found = null; int n = 0;
            foreach (var m in AccessTools.GetDeclaredMethods(t)) if (m.Name == name) { n++; found = m; }
            return n == 1 ? found : null;
        }

        private static bool IsFloat(PropertyInfo p) { return p != null && p.PropertyType == typeof(float) && p.GetGetMethod(true) != null; }

        /// <summary>Prefiks CalculateEstatePrice: czysci znak sciezki akrow tego watku.</summary>
        public static void PricePrefix() { _pendEstate = null; _pendSet = null; _inPrice = true; }

        /// <summary>Prefiks AddLegacyAcrePrice (__1 = wies, __2 = majatek): BK liczy cene z akrow - zapamietaj.</summary>
        public static void LegacyPrefix(Settlement __1, object __2)
        {
            if (!_inPrice) return;
            _pendEstate = __2; _pendSet = __1;
        }

        /// <summary>Postfiks CalculateEstatePrice: sciezka akrow -> dolicz ziemie (wiersze objasnienia dodal juz BK).</summary>
        public static void PricePostfix(object __instance, object __0, ref ExplainedNumber __result)
        {
            object est = _pendEstate; Settlement st = _pendSet;
            _pendEstate = null; _pendSet = null; _inPrice = false;
            try
            {
                _calls++;
                if (!_sweeping) _dCalls++;
                if (est == null || st == null || !ReferenceEquals(est, __0))
                {
                    // dzialka BetterEconomy (BK nie wolal AddLegacyAcrePrice) - bez zmian
                    if (_sweeping) { _swParcel++; _swParcelSum += __result.ResultNumber; } else _dParcel++;
                    return;
                }
                var acreN = (ExplainedNumber)_acre.Invoke(__instance, new object[] { st, false });
                float acre = acreN.ResultNumber;
                float land = acre * F(_farm, est) + acre * F(_past, est) * 0.5f + acre * F(_wood, est) * 0.15f;
                if (float.IsNaN(land) || float.IsInfinity(land) || land < 0f) land = 0f;
                // Recenzja 603: wolny majatek (bez wlasciciela) - kupujacy go nie dostaje z ta ziemia: BK EstateAction.TakeAction po zakupie wolnego
                // wola ResetToFreshClaim (zostaje maly zagon), a cena wolnego to max(500, 10% ceny) = oplata za zgloszenie. Ziemi nie doliczamy.
                Hero owner = null;
                try { owner = _owner != null ? _owner.GetValue(est, null) as Hero : null; } catch { }
                if (owner == null)
                {
                    if (_sweeping) _swFree++; else _dFree++;
                    return;
                }
                float before = __result.ResultNumber;
                if (On && land > 0f) __result.Add(land);   // bez opisu: wiersze Farmlands/Pasturelands/Woodlands BK juz sa w objasnieniu
                float after = On ? __result.ResultNumber : before + land;
                Note(est, st, before, after, land, acre);
            }
            catch (Exception e) { Stumble(e); }
        }

        private static float F(PropertyInfo p, object o) { object v = p.GetValue(o, null); return v is float f ? f : 0f; }

        private static void Note(object est, Settlement st, float before, float after, float land, float acre)
        {
            string ex = null;
            if (_sweeping ? land > _swExampleLand : land > _dExampleLand)
            {
                Hero owner = null;
                try { owner = _owner != null ? _owner.GetValue(est, null) as Hero : null; } catch { }
                ex = (st.Name != null ? st.Name.ToString() : "?") + " (" + (owner != null && owner.Name != null ? owner.Name.ToString() : "?") + "): pola " + F(_farm, est).ToString("0")
                     + ", pastwiska " + F(_past, est).ToString("0") + ", las " + F(_wood, est).ToString("0") + " akrow x " + acre.ToString("0") + " zl/akr = ziemia " + land.ToString("0")
                     + " | cena " + before.ToString("0") + " -> " + after.ToString("0");
            }
            if (_sweeping)
            {
                _swLegacy++; _swBefore += before; _swAfter += after;
                if (ex != null) { _swExample = ex; _swExampleLand = land; }
            }
            else
            {
                Seen s;
                if (!_day.TryGetValue(est, out s)) { if (_day.Count >= 20000) return; s = new Seen(); _day[est] = s; }
                s.Before = before; s.After = after;
                if (ex != null) { _dExample = ex; _dExampleLand = land; }
            }
        }

        private static void Stumble(Exception e)
        {
            _stumbles++; _dStumbles++;
            if (_stumbles <= 3 || _stumbles % 100 == 0) Log.Error("EstateLandPrice603 (potkniecie " + _stumbles + ")", e);
        }

        /// <summary>Spis raz na sesje: kazdy majatek kazdej wsi przez Estate.EstateValue (BK + nasza latka) - ile sciezka akrow, srednia przed/po.</summary>
        private static void Sweep()
        {
            _sweepDone = true;
            if (!_wired || _edProp == null || _estProp == null) return;
            PropertyInfo val = null;
            _sweeping = true;
            int villages = 0;
            try
            {
                foreach (var st in Settlement.All)
                {
                    if (st == null || !st.IsVillage) continue;
                    object pd = null;
                    try { pd = Buildings338.PopData(st); } catch { }
                    var ed = pd != null ? _edProp.GetValue(pd, null) : null;
                    var list = ed != null ? _estProp.GetValue(ed, null) as IEnumerable : null;
                    if (list == null) continue;
                    villages++;
                    foreach (var e in list)
                    {
                        if (e == null) continue;
                        try
                        {
                            if (val == null) val = AccessTools.Property(e.GetType(), "EstateValue");
                            if (val == null) return;
                            val.GetValue(e, null);
                        }
                        catch (Exception x) { Stumble(x); }
                    }
                }
            }
            finally { _sweeping = false; }
            int n = _swLegacy;
            Log.Info("Cena majatku BK (603): spis sesji | klucz " + (On ? "TAK" : "NIE") + " | wsie " + villages + ", majatki " + (_swLegacy + _swParcel)
                     + " - sciezka akrow (bez dzialki BE, z wlascicielem) " + _swLegacy + ", wolne (ziemia nie doliczana, kupujacy dostaje nowy zagon) " + _swFree + ", dzialka BE " + _swParcel + (_swParcel > 0 ? " (srednia cena " + (_swParcelSum / _swParcel).ToString("0") + ", bez zmian)" : "")
                     + " | sciezka akrow: srednia cena BK (bez ziemi) " + (n > 0 ? (_swBefore / n).ToString("0") : "-") + " -> " + (On ? "z ziemia " : "z ziemia byloby ") + (n > 0 ? (_swAfter / n).ToString("0") : "-")
                     + " | przyklad (najwiecej ziemi): " + _swExample + " | potkniecia " + _stumbles + ".");
        }

        /// <summary>Raz na dobe (ArmouryBehavior, przy 307c): spis sesji przy pierwszej dobie, potem linia doby, gdy byly wyceny.</summary>
        internal static void Daily()
        {
            if (!_tried) return;
            if (!_sweepDone) { try { Sweep(); } catch (Exception e) { Stumble(e); } }
            if (_dCalls > 0 || _dStumbles > 0)
            {
                double b = 0, a = 0; foreach (var s in _day.Values) { b += s.Before; a += s.After; }
                int n = _day.Count;
                Log.Info("Cena majatku BK (603): doba | latka " + _state + ", klucz " + (On ? "TAK" : "NIE") + " | wycen " + _dCalls + " (okna BK, zakup, nowy rod szlachty), majatkow sciezka akrow " + n
                         + ", wolne " + _dFree + " wycen, dzialka BE " + _dParcel + " wycen | srednia przed " + (n > 0 ? (b / n).ToString("0") : "-") + ", po " + (n > 0 ? (a / n).ToString("0") : "-")
                         + " | przyklad: " + _dExample + " | w sesji wycen " + _calls + ", potkniecia " + _stumbles + " (doba " + _dStumbles + ").");
            }
            _day.Clear(); _dCalls = _dParcel = _dFree = _dStumbles = 0; _dExample = "-"; _dExampleLand = 0f;
        }

        /// <summary>Nowa sesja: liczniki i spis od nowa (latka zostaje - raz na proces).</summary>
        internal static void Reset()
        {
            _day.Clear(); _dCalls = _dParcel = _dFree = _dStumbles = _calls = _stumbles = 0; _dExample = "-"; _dExampleLand = 0f;
            _sweepDone = false; _swLegacy = _swParcel = _swFree = 0; _swBefore = _swAfter = _swParcelSum = 0; _swExample = "-"; _swExampleLand = 0f;
        }
    }
}
