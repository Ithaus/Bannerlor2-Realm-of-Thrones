using System;
using System.Globalization;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace Armoury
{
    /// <summary>
    /// 619e - RAPORT Z POBYTU (618) NA WSPOLNEJ KARCIE STYLU 5 (Card5, prefab bazowy ArmCard5): ta sama rama co lup, oboz, rabunek i przeglad armii - pergamin
    /// Images/Card5, herb gracza, tytul, sekcje rozwijane, stopka, przyciski. Tylko styl 5 (bez przelacznika Scroll/Heraldic); pliki stylu 4 (Images/Raport618,
    /// ArmStewardReport618.xml, StewardReport618VM) zostaja - to zapas przy kluczu StewardCard619 NIE albo gdy karta nie wejdzie (brak prefabu/pergaminu, inna
    /// karta otwarta, wyjatek): wtedy dawne okno 618 dokladnie jak dotad.
    /// DANE te same co w oknie 618 (Collect): PRAWDZIWE - miasto, dni w murach, sakiewka przy bramie i teraz (albo przy wyjezdzie); PRZYKLADOWE (stale prototypu) -
    /// chleb/piwo/nocleg, zold, naprawy, bron i zbroje (rozwiniecie sumuje sie do wiersza), konie, lup. Liczone raz przy otwarciu.
    /// Enter = Close, Esc = Close; "Earlier stays" - komunikat (karta zostaje). Karta zamyka sie sama przy zmianie menu/ekranu i starcie misji (Card5).
    /// </summary>
    internal static partial class StewardReport618
    {
        internal const string CardKey619 = "rachunek-zarzadcy";
        private static readonly string[] ArmsNames619 = { "Swords and axes, 14", "Spears and pikes, 22", "Mail hauberks, 6", "Shields, 9", "Arrows, 12 sheaves" };
        private static readonly int[] ArmsCost619 = { 1540, 880, 2400, 450, 360 };
        private static int _cardOpens619;
        private static bool _cardPhoto619;

        internal static bool CardOn619 { get { var s = Settings.Current; return s != null && s.StewardCard619; } }
        internal static bool CardOpen619 { get { return Card5.IsOpen && Card5.Key == CardKey619; } }

        /// <summary>true - karta otwarta (dawne okno nie); false - klucz NIE albo karta nie weszla (wolajacy otwiera dawne okno 618).</summary>
        internal static bool OpenCard619(string why, bool photo = false)
        {
            if (!CardOn619) return false;
            Card5VM vm = null;
            try
            {
                if (Card5.IsOpen && !CardOpen619) { Log.Info(P + "karta 5 (619e) nie otwarta (" + why + "): inna karta " + Card5.Key + " - dawne okno."); return false; }
                if (_layer != null) Close("karta 5");
                var d = Collect();
                vm = Build619(d);
                _cardPhoto619 = photo;
                string err = Card5.Open(vm, null, CardKey619, delegate (string r) { _cardPhoto619 = false; });
                if (err != null)
                {
                    try { vm.OnFinalize(); } catch { }
                    Log.Info(P + "karta 5 (619e) nie weszla (" + why + "): " + err + " - dawne okno 618.");
                    return false;
                }
                _cardOpens619++;
                Log.Info(P + "karta 5 otwarta (" + why + ") | " + d.Town + ", dni " + d.Days + (d.Seen ? "" : " (od wczytania)") + ", sakiewka " + d.Gate + " -> " + d.Now
                         + (d.InTown ? "" : " | poza miastem") + " | otwarc karty w sesji " + _cardOpens619 + ".");
                return true;
            }
            catch (Exception e)
            {
                Stumble("OpenCard619", e);
                if (CardOpen619) return true;
                try { if (vm != null) vm.OnFinalize(); } catch { }
                return false;
            }
        }

        private static string Signed(int v) { return (v > 0 ? "+ " : v < 0 ? "- " : "") + N(Math.Abs(v)); }

        private static Card5VM Build619(Data d)
        {
            var vm = new Card5VM("The steward's account", d.Town + ", " + d.From + " to " + d.To);   // 624z: bez "of the stay in" - miesci sie w linii naglowka (dawniej skrocony "..." i powtorzony w tresci)
            var stay = vm.AddSection(new Card5SectionVM("The stay", d.Days + (d.Days == 1 ? " day" : " days") + " within the walls", true));
            stay.Add("Days within the walls", d.Days.ToString(CultureInfo.InvariantCulture));
            stay.Add("Bread, ale and lodging", N(412));
            stay.Add("Wages paid", N(1860));
            stay.Add("Mending of mail and blades", N(238));
            int armsSum = 0;
            foreach (var c in ArmsCost619) armsSum += c;
            var arms = stay.Add("Arms and armour bought", N(armsSum));
            for (int i = 0; i < ArmsNames619.Length; i++) arms.Add(ArmsNames619[i], N(ArmsCost619[i]));
            stay.Add("Horses bought, 3", N(2700));
            stay.Add("Loot sold to merchants", "+ " + N(3950), Card5RowVM.Gain);
            bool closed = _left && !d.InTown;
            int diff = d.Now - d.Gate;
            var purse = vm.AddSection(new Card5SectionVM("The purse", Signed(diff), true, diff > 0 ? Card5RowVM.Gain : diff < 0 ? Card5RowVM.Loss : Card5RowVM.Plain));
            purse.Add("At the gate", N(d.Gate));
            purse.Add(closed ? "On leaving" : "Now", N(d.Now));
            purse.Add("Difference", Signed(diff), diff > 0 ? Card5RowVM.Gain : diff < 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
            vm.FooterText = d.Note;
            vm.AddButton(new Card5ButtonVM("Earlier stays", delegate
            {
                try { InformationManager.DisplayMessage(new InformationMessage("The steward has written down no earlier stays yet (prototype).")); } catch { }
            }, false, "Stays in other towns, once the steward keeps a full ledger."));
            vm.AddButton(new Card5ButtonVM("Close", null, true, "Close the account."), true, true);
            return vm;
        }

        // ------------------------------------------------------------ autotest zdjec (etapy 60-63; po nich etap 5 - karty 619a-d)

        /// <summary>Etap 0 autotestu przy kluczu TAK: karta zamiast dawnego okna (styl 4 i 5). false - karta nie weszla (dalej dawne zdjecia 618).</summary>
        private static bool CardShotOpen619()
        {
            if (!CardOn619) return false;
            if (!OpenCard619("autotest zdjec", true)) { Log.Info(P + "autotest zdjec - karta 5 rachunku nie weszla, dawne okno 618."); return false; }
            return true;
        }

        private static void StewardShotStep()
        {
            switch (_shotStage)
            {
                case 60:
                    if (!CardOpen619) { Log.Info(P + "karta 5 rachunku zamknieta przed zdjeciem."); _shotStage = 5; return; }
                    Log.Info(P + "zdjecie karty 5 rachunku (sekcje jak przy otwarciu): " + Shot("karta5-rachunek") + ".");
                    try { if (Card5.Current != null) Card5.Current.ExpandAll(true); } catch (Exception e) { Stumble("StewardShot.Expand", e); }
                    _shotStage = 61; _shotAt = _shotClock + 2.0f;
                    return;
                case 61:
                    if (!CardOpen619) { Log.Info(P + "karta 5 rachunku zamknieta przed drugim zdjeciem."); _shotStage = 5; return; }
                    Log.Info(P + "zdjecie karty 5 rachunku (wszystko rozwiniete): " + Shot("karta5-rachunek-rozwiniety") + ".");
                    _shotStage = 62; _shotAt = _shotClock + (TipShotBegin623() ? 1.5f : 1.0f);   // 623e: dymek na pergaminie (raz)
                    return;
                default:
                    TipShotTake623();
                    if (CardOpen619) Card5.Close("autotest zdjec");
                    _shotRun = false;
                    Log.Info(P + "autotest zdjec - karta 5 rachunku gotowa (raport618-karta5-rachunek, -rozwiniety); dalej karty 619a-d.");
                    _shotStage = 5; _shotAt = _shotClock + 1.0f;
                    return;
            }
        }

        private static int _barWait;

        /// <summary>Etapy 50-55 (50 przerwa, 55 zdjecie, 51-54 kliki): zdjecie paska mapy z przyciskami Army/Camp, potem klik Army i klik Camp ta sama droga co gracz (karta otwarta - zamkniecie
        /// bez wyboru). Nie da sie (klucz NIE, wstawka niepodpieta, menu, przycisk wylaczony, karta wylaczona kluczem) - linia logu i dalej.</summary>
        private static void BarShotStep()
        {
            string why;
            switch (_shotStage)
            {
                case 50:
                    _shotStage = 55; _shotAt = _shotClock + 1.5f;   // poprzednia karta dopiero zamknieta - pasek bez niej na zdjeciu
                    return;
                case 55:
                    why = MapBarLaunch619.PhotoReady();
                    if (why != null) { Log.Info(P + "przyciski paska (619e) - zdjecie POMINIETE: " + why + "."); _shotStage = 99; return; }
                    if (!Calm299("karta5-pasek", true)) { _shotAt = _shotClock + 0.1f; return; }   // 299r4 (R3-80): kursor w neutralnym miejscu, bez dymka osady
                    if (CalmSkip299 == null) Log.Info(P + "zdjecie paska mapy z przyciskami (" + MapBarLaunch619.PhotoNote() + "): " + Shot("karta5-pasek") + ".");   // 299r4 recenzja (8)
                    _shotStage = 51; _shotAt = _shotClock + 0.5f;
                    return;
                case 51:
                    {
                        var s = Settings.Current;
                        if (s == null || !s.ArmyReviewCard619 || !ArmyReview.On) { Log.Info(P + "klik Army (619e) POMINIETY: karta przegladu wylaczona kluczem (dawne okienka - autotest ich nie zamyka)."); _shotStage = 53; return; }
                        if (!MapBarLaunch619.PhotoClick("army")) { Log.Info(P + "klik Army (619e) POMINIETY: przycisk wylaczony (" + MapBarLaunch619.PhotoNote() + ")."); _shotStage = 53; return; }
                        _barWait = 0;
                        _shotStage = 52; _shotAt = _shotClock + 1.5f;
                        return;
                    }
                case 52:
                    if (!ArmyReview.CardOpen619 && ++_barWait < 6) { _shotAt = _shotClock + 0.5f; return; }
                    if (ArmyReview.CardOpen619)
                    {
                        Log.Info(P + "klik Army otworzyl karte przegladu armii: TAK (uklad " + Card5.PlaceNote623 + ") - zdjecie " + Shot("karta5-pasek-armia") + ".");
                        ArmyReview.PhotoClose619();
                    }
                    else
                    {
                        Log.Info(P + "klik Army otworzyl karte przegladu armii: NIE (szczegoly wyzej w logu).");
                        try { if (Card5Ask.AnyActive()) Card5Ask.Hide(); } catch { }   // dawne okienko zapasu - zamkniete bez wyboru
                    }
                    _shotStage = 53; _shotAt = _shotClock + 1.5f;
                    return;
                case 53:
                    {
                        var s = Settings.Current;
                        if (s == null || !s.NightfallCard619) { Log.Info(P + "klik Camp (619e) POMINIETY: karta panelu O wylaczona kluczem (dawne okno - autotest go nie zamyka)."); _shotStage = 99; return; }
                        if (!MapBarLaunch619.PhotoClick("camp")) { Log.Info(P + "klik Camp (619e) POMINIETY: przycisk wylaczony (" + MapBarLaunch619.PhotoNote() + ")."); _shotStage = 99; return; }
                        _barWait = 0;
                        _shotStage = 54; _shotAt = _shotClock + 1.5f;
                        return;
                    }
                case 54:
                    if (!NightRest.PhotoDecisionOpen619 && ++_barWait < 6) { _shotAt = _shotClock + 0.5f; return; }
                    if (NightRest.PhotoDecisionOpen619)
                    {
                        Log.Info(P + "klik Camp otworzyl panel obozu: TAK (uklad " + Card5.PlaceNote623 + ") - zdjecie " + Shot("karta5-pasek-oboz") + ".");
                        NightRest.PhotoDecisionClose619();
                    }
                    else
                    {
                        Log.Info(P + "klik Camp otworzyl panel obozu: NIE (szczegoly wyzej w logu).");
                        NightRest.PhotoPanelCleanup619();
                    }
                    _shotStage = 99; _shotAt = _shotClock + 1.0f;
                    return;
                default:
                    _shotStage = 99;
                    return;
            }
        }
    }
}
