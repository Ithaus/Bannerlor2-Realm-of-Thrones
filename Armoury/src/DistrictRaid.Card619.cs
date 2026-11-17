using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.Core;
using InformationManager = TaleWorlds.Library.InformationManager;

namespace Armoury
{
    /// <summary>
    /// 619c - KARTA KROKU RABUNKU W STYLU 5 (katalog A2; klucz RaidStepCard619). Zamiast okienka E7/R2 (ShowInquiry "Raid the next settlement" / "End the raid")
    /// karta herbowa Card5 z tymi samymi liczbami w sekcjach i TYMI SAMYMI wyborami: Enter = End raid (przycisk domyslny), Esc = Raid next settlement (gdy jest nastepna
    /// osada; bez niej Esc nic nie robi - jak stare okienko), do tego Show goods (towar w taborze od startu rabunku - nie zamyka karty). Jedna decyzja na krok: przyciski
    /// ustawiaja TYLKO ss.Choice (te same delegaty co okienko), wykonuje go prefiks kroku w ticku kampanii jak dotad.
    /// OTWARCIE: tick menu oczekiwania (MenuTickPostfix -> ShowStep) tylko zaznacza krok (_stepPending619) - karta otwiera sie w nastepnej klatce aplikacji
    /// (StepFrame619, z SubModuleMain po Card5.AppTick), nie z ticku menu. Nie weszla (inna karta, okno wyboru gry, brak prefabu/pergaminu, wyjatek) - stare okienko.
    /// PAUZA: jak okienko z pauza - GameStateManager.RegisterActiveStateDisableRequest (MapState dostaje OnIdleTick: ani menu, ani kampania nie tykaja); zdjeta przy
    /// zamknieciu karty z kazdego powodu. PONOWNA PROBA (AskFails): karta zamknieta bez wyboru (zmiana ekranu/menu, misja) zostawia _askOpen - nastepny tick menu liczy
    /// nieudana probe i otwiera znowu, po MaxStumbles koniec jak AI (ta sama logika co przy okienku zamknietym bez wyboru).
    /// </summary>
    internal static partial class DistrictRaid
    {
        private static Sess _stepPending619;     // krok czeka na klatke aplikacji (karta)
        private static Sess _stepCardSess619;    // sesja otwartej karty kroku
        private static bool _stepPaused619;
        private static int _stepPendingAt619, _frameSeen619;   // 619c: czas zaznaczenia kroku i ostatniej klatki StepFrame619 (Environment.TickCount)
        private static readonly object PauseToken619 = new object();

        private sealed class StepData619
        {
            public string Title, Village, Items, Lost, Ate, NextDays, NoMore;
            public int M, People, K, C, R, O, Standing, N, NextM;
            public long Gold, Take, Burn;
            public bool Next;
            public Action OnEnd, OnNext;
            public Card5ButtonVM Goods;
            public bool GoodsMode;
        }

        /// <summary>Tick menu: karta kroku tej sesji czeka albo jest otwarta - nie liczyc nieudanej proby.</summary>
        private static bool StepBusy619(Sess ss)
        {
            if (ss == null) return false;
            if (ReferenceEquals(_stepPending619, ss))
            {
                if (unchecked(Environment.TickCount - _stepPendingAt619) < 3000) return true;
                _stepPending619 = null;   // klatka aplikacji nie otworzyla karty w 3 s (takt karty nie biegnie) - tick menu liczy probe jak przy okienku
                return false;
            }
            return ReferenceEquals(_stepCardSess619, ss) && Card5.IsOpen && Card5.Key == RaidCard619.StepKey;
        }

        /// <summary>588/619c: migawka taboru rabunku gracza (karta konca i Show goods).</summary>
        private static void SnapNote619(Sess ss)
        {
            if (ss == null || !ss.Watch) return;
            try { RaidCard619.EnsureSnap(ss.Comp, ss.V != null ? ss.V.Settlement : null, ss.Restored); }
            catch (Exception e) { Stumble("Snap619", e); }
        }

        private static void Pause619(bool on)
        {
            try
            {
                var gsm = Game.Current != null ? Game.Current.GameStateManager : null;
                if (on && !_stepPaused619 && gsm != null) { gsm.RegisterActiveStateDisableRequest(PauseToken619); _stepPaused619 = true; }
                else if (!on && _stepPaused619) { _stepPaused619 = false; if (gsm != null) gsm.UnregisterActiveStateDisableRequest(PauseToken619); }
            }
            catch (Exception e) { _stepPaused619 = false; Stumble("Pause619", e); }
        }

        /// <summary>Co klatke aplikacji (RaidCard619.AppTick): bezpiecznik pauzy i odlozone otwarcie karty kroku.</summary>
        internal static void StepFrame619()
        {
            _frameSeen619 = Environment.TickCount;
            if (_stepCardSess619 != null && !(Card5.IsOpen && Card5.Key == RaidCard619.StepKey)) StepClosed619("karta zamknieta poza decyzja");
            if (_stepPaused619 && _stepCardSess619 == null) Pause619(false);
            var ss = _stepPending619;
            if (ss == null) return;
            _stepPending619 = null;
            if (!ReferenceEquals(_ask, ss) || !ss.Ask || ss.Done || ss.Choice != 0 || !Owns(ss.Comp)) { _askOpen = false; return; }
            var me = MapEvent.PlayerMapEvent;
            if (me == null || !ReferenceEquals(me.Component, ss.Comp) || me.DiplomaticallyFinished) { _askOpen = false; return; }
            try { ShowStepCore(ss, true); }
            catch (Exception e)
            {
                _askOpen = false;   // nastepny tick menu otworzy znowu (jak okienko, ktore zawiodlo)
                Stumble("R2.StepCard619", e);
            }
        }

        /// <summary>ShowStepCore (pierwsze wywolanie z ticku menu): przy kluczu karta odlozona do klatki aplikacji. true - odlozona.</summary>
        private static bool StepDefer619(Sess ss)
        {
            if (!RaidCard619.StepOn) return false;
            if (unchecked(Environment.TickCount - _frameSeen619) > 2000) return false;   // takt kart nie biegnie (blad ladowania) - stare okienko od razu
            _stepPending619 = ss; _stepPendingAt619 = Environment.TickCount;
            return true;
        }

        /// <summary>Otwiera karte kroku (klatka aplikacji). true - otwarta (okienka nie); false - stare okienko.</summary>
        private static bool StepCard619(Sess ss, StepData619 d, bool photo)
        {
            if (!RaidCard619.StepOn && !photo) return false;
            Card5VM vm = null;
            try
            {
                if (InformationManager.IsAnyInquiryActive()) { Log.Info(Card5.P + "karta kroku rabunku (619c) nie otwarta (okno wyboru gry) - stare okienko."); return false; }
                if (Card5.IsOpen) { Log.Info(Card5.P + "karta kroku rabunku (619c) nie otwarta (inna karta " + Card5.Key + ") - stare okienko."); return false; }
                vm = new Card5VM(d.Title, CampMenuCard619.DateText());
                FillStep619(vm, ss, d);
                Action next = photo ? null : d.OnNext;
                Action end = photo ? null : d.OnEnd;
                var bNext = new Card5ButtonVM("Raid next settlement", next, true,
                    d.Next ? (d.NextM >= 2 ? "Raid the next " + d.NextM + " settlements" : "Raid the next settlement") + " - about " + d.NextDays + " days. (Esc)" : null, d.Next, d.NoMore);
                vm.AddButton(bNext, false, d.Next);
                vm.AddButton(new Card5ButtonVM("End raid", end, true, "End the raid here: what is burned stays burned, the loot is yours. (Enter)"), true, false);
                d.Goods = vm.AddButton(new Card5ButtonVM("Show goods", delegate { ToggleGoods619(vm, ss, d); }, false, "Goods that came into your baggage since the raid began."));
                if (!d.Next) vm.EscKeepsOpen = true;
                vm.FooterText = d.Next ? "Enter - End raid      Esc - Raid next settlement" : "Enter - End raid";
                if (!photo) _stepCardSess619 = ss;
                string err = Card5.Open(vm, null, RaidCard619.StepKey, StepClosed619);
                if (err != null)
                {
                    _stepCardSess619 = null;
                    try { vm.OnFinalize(); } catch { }
                    Log.Info(Card5.P + "karta kroku rabunku (619c) nie weszla (" + err + ") - stare okienko.");
                    return false;
                }
                if (!photo) Pause619(true);
                Log.Info(Card5.P + "karta kroku rabunku " + d.Village + " (619c" + (photo ? ", autotest" : "") + ") - nastepna osada " + (d.Next ? "TAK" : "NIE") + ", gra stoi do decyzji.");
                return true;
            }
            catch (Exception e)
            {
                Stumble("R2.StepCard619.Open", e);
                if (!photo && ReferenceEquals(_stepCardSess619, ss) && !Card5.IsOpen) _stepCardSess619 = null;
                return ReferenceEquals(_stepCardSess619, ss) && Card5.IsOpen;
            }
        }

        /// <summary>Zamkniecie karty kroku (przed akcja przycisku - Card5.Press): pauza zdjeta. Bez wyboru _askOpen zostaje - tick menu policzy probe i otworzy znowu.</summary>
        private static void StepClosed619(string why)
        {
            var ss = _stepCardSess619;
            _stepCardSess619 = null;
            Pause619(false);
            if (ss != null) Log.Info(Card5.P + "karta kroku rabunku zamknieta (" + why + ").");
        }

        private static void FillStep619(Card5VM vm, Sess ss, StepData619 d)
        {
            string who = PartyWords.NoTroops ? "You have" : "Your men have";
            vm.IntroText = who + " searched and burned " + (d.M >= 2 ? d.M + " settlements of " : "a settlement of ") + d.Village + " (" + Card5.N(d.People) + " souls). "
                           + Card5.N(d.Standing) + " of " + Card5.N(d.N) + " settlements still stand." + (d.Next ? "" : " " + d.NoMore);
            vm.SetSections(StepSections619(ss, d));
        }

        private static List<Card5SectionVM> StepSections619(Sess ss, StepData619 d)
        {
            var list = new List<Card5SectionVM>();
            var s1 = new Card5SectionVM("People of the settlement", Card5.N(d.People) + " souls", true);
            s1.Add("Killed", Card5.N(d.K), d.K > 0 ? Card5RowVM.Loss : Card5RowVM.Plain);
            s1.Add("Taken captive", Card5.N(d.C));
            s1.Add("Fled to the castle and the neighbours", Card5.N(d.R));
            s1.Add("Gone to the woods", Card5.N(d.O));
            list.Add(s1);
            var s2 = new Card5SectionVM("Loot of this step", "+" + Card5.N(d.Gold) + " denars", true, Card5RowVM.Gain);
            s2.Add("From the villagers' purse", Card5.N(d.Gold), Card5RowVM.Gain);
            s2.Add("Goods taken", d.Items);
            if (d.Burn > 0) s2.Add("Burned for want of pack room", Card5.N(d.Burn), Card5RowVM.Loss);
            s2.Add("The granary lost", d.Lost + " days of food");
            s2.Add(PartyWords.NoTroops ? "You ate of it" : "Your men ate of it", d.Ate + " days");
            list.Add(s2);
            if (SummaryOn && ss.V != null)
            {
                long now = Math.Max(0, ss.V.Gold);
                double p0 = double.IsNaN(ss.Purse0) ? now + ss.TGold : ss.Purse0;
                var s3 = new Card5SectionVM("Village purse", Card5.N(now) + " denars left", false);
                s3.Add("Held at the start", N0(p0));
                s3.Add("You took so far", Card5.N(ss.TGold) + (p0 >= 1.0 ? " (" + Math.Round(100.0 * ss.TGold / p0).ToString("0", Inv) + "%)" : ""), Card5RowVM.Gain);
                if (ss.TPort > 0) s3.Add("From the port", Card5.N(ss.TPort), Card5RowVM.Gain);
                if (ss.Restored && !ss.SumsRestored) s3.Add("Counted", "since the game was loaded");
                list.Add(s3);
            }
            var s4 = new Card5SectionVM("Next", d.Next ? "about " + d.NextDays + " days" : "nothing in reach", true);
            if (d.Next) s4.Add(d.NextM >= 2 ? "Raid the next " + d.NextM + " settlements" : "Raid the next settlement", "about " + d.NextDays + " days");
            else s4.Add(d.NoMore, "");
            list.Add(s4);
            return list;
        }

        private static void ToggleGoods619(Card5VM vm, Sess ss, StepData619 d)
        {
            d.GoodsMode = !d.GoodsMode;
            if (d.Goods != null) d.Goods.TextValue = d.GoodsMode ? "Show summary" : "Show goods";
            if (!d.GoodsMode) { FillStep619(vm, ss, d); return; }
            bool known, sinceLoad;
            var items = RaidCard619.Gained(ss.Comp, out known, out sinceLoad);
            vm.IntroText = "Goods that came into your baggage since the raid on " + d.Village + " began.";
            vm.SetSections(RaidCard619.GoodsSections(items, 0, known, sinceLoad, false));
        }

        // ------------------------------------------------------------ autotest zdjec

        /// <summary>Karta kroku do zdjecia: tylko gdy jest naprawde otwarta (gracz w rabunku czeka na decyzje). null - otwarta; inaczej powod.</summary>
        internal static string PhotoStep619()
        {
            if (!RaidCard619.StepOn) return "klucz Raid Step Card NIE";
            if (Card5.IsOpen && Card5.Key == RaidCard619.StepKey) return null;
            if (_ask == null) return "gracz nie prowadzi rabunku czekajacego na decyzje";
            return "krok rabunku czeka, ale karta nie jest otwarta (stare okienko albo inna karta)";
        }
    }
}
